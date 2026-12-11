using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using Comfort.Common;
using UnityEngine;
using UnityEngine.Audio;

namespace Smoker.Client
{
    /// <summary>The sounds of smoking: CC0 recordings (tools/audio/CREDITS.md), played on a few sources of our own through the
    /// game's Character mixer group, so the game's volume and headphone processing apply and a drag can be faded the moment
    /// it ends. Only played, never reported to the game: bots don't hear them. Your own are close and nearly centred; another
    /// player's are in the world and gone within a few metres. Other players are only ever heard from ObservedSmoke, you only
    /// from SmokeEvents / ArmedSmoke / ExhaleFx: nothing plays twice.</summary>
    internal sealed class SmokeAudio : MonoBehaviour
    {
        public SmokeAudio(System.IntPtr pointer) : base(pointer) { }

        private const int Voices = 8;
        private static SmokeAudio _host;
        private static bool _failed;
        private static readonly Dictionary<SmokeSound, List<AudioClip>> Clips = new Dictionary<SmokeSound, List<AudioClip>>();
        private static readonly SoundPick Picks = new SoundPick(() => UnityEngine.Random.value);

        private sealed class Voice
        {
            public AudioSource Source;
            public SmokeSound Kind;
            public Transform Follow;
            public Vector3 Offset;
            public bool Local;
            public float Level, Fade = -1f, FadeLength, HoldUntil = -1f;
        }

        private readonly Voice[] _voices = new Voice[Voices];

        private static float Master => SmokerPlugin.SoundVolume != null ? SmokerPlugin.SoundVolume.Value : 1f;

        /// <summary>The sounds loaded and the voices made now (SmokeWarmup, as a raid starts), not on the first cigarette.</summary>
        public static void Warm() => Host();

        private static SmokeAudio Host()
        {
            if (_host != null || _failed)
            {
                return _host;
            }

            try
            {
                Load();
                var go = new GameObject("SmokerAudio");
                DontDestroyOnLoad(go);
                var host = go.AddComponent<SmokeAudio>();
                for (var i = 0; i < Voices; i++)
                {
                    var child = new GameObject("Voice" + i);
                    child.transform.SetParent(go.transform, false);
                    var s = child.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.loop = false;
                    s.dopplerLevel = 0f;
                    s.rolloffMode = AudioRolloffMode.Linear;
                    host._voices[i] = new Voice { Source = s };
                }

                _host = host;
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: no smoking sounds: {ex.Message}");
            }

            return _host;
        }

        /// <summary>The decoded samples, kept: a clip made in code is emptied when Unity's audio is reset (AudioSettings.Reset,
        /// which the game or an audio mod can do as a raid loads: 1.0.0 made its clips in the raid-start warm-up, before that,
        /// and every sound played as 0 s of silence, 2026-12-08). The clips are made again from these.</summary>
        private static readonly Dictionary<SmokeSound, List<(float[] Data, int Rate)>> Samples = new Dictionary<SmokeSound, List<(float[], int)>>();
        private static bool _resetHooked, _stale;
        private static int _emptyRemakes;

        private static void Load()
        {
            if (Samples.Count == 0)
            {
                foreach (SmokeSound kind in Enum.GetValues(typeof(SmokeSound)))
                {
                    var list = new List<(float[], int)>();
                    for (var i = 1; i <= 8; i++)
                    {
                        var bytes = Sounds.Resource(kind, i);
                        if (bytes == null)
                        {
                            break;
                        }

                        var data = Wav.Read(bytes, out var rate);
                        list.Add((data, rate));
                    }

                    Samples[kind] = list;
                }
            }

            if (!_resetHooked)
            {
                _resetHooked = true;
                AudioSettings.OnAudioConfigurationChanged += OnAudioReset;
            }

            MakeClips();
            SmokerPlugin.Logger.LogInfo($"Smoker: {Count()} smoking sounds loaded");
        }

        private static void OnAudioReset(bool deviceChanged) => _stale = true;

        /// <summary>The plugin goes (hot reload): the audio-reset hook is taken off.</summary>
        public static void Unhook()
        {
            if (_resetHooked)
            {
                AudioSettings.OnAudioConfigurationChanged -= OnAudioReset;
                _resetHooked = false;
            }
        }

        private static int Count()
        {
            var n = 0;
            foreach (var list in Clips.Values)
            {
                n += list.Count;
            }

            return n;
        }

        private static void MakeClips()
        {
            foreach (var list in Clips.Values)
            {
                foreach (var old in list)
                {
                    if (old != null)
                    {
                        Destroy(old);
                    }
                }
            }

            Clips.Clear();
            foreach (var pair in Samples)
            {
                var list = new List<AudioClip>();
                for (var i = 0; i < pair.Value.Count; i++)
                {
                    var (data, rate) = pair.Value[i];
                    var clip = (AudioClip.Create($"smoker_{Sounds.FileName(pair.Key)}_{i + 1}", data.Length, 1, rate, false)).KeepLoaded();
                    clip.SetData(data, 0);
                    DontDestroyOnLoad(clip);
                    list.Add(clip);
                }

                Clips[pair.Key] = list;
            }

            _stale = false;
        }

        /// <summary>The clips made again if Unity's audio was reset since, or one has come back empty.</summary>
        private static void Fresh(AudioClip probe)
        {
            if (!_stale && probe != null && probe.samples > 0 && probe.length > 0f)
            {
                return;
            }

            if (!_stale && ++_emptyRemakes > 3)
            {
                Why("the clips keep coming back empty, even made again");
                return;             // (not all 45 made again on every sound)
            }

            var host = _host;
            if (host != null)
            {
                foreach (var v in host._voices)
                {
                    if (v?.Source != null)
                    {
                        v.Source.Stop();
                        v.Source.clip = null;
                    }
                }
            }

            MakeClips();
            SmokerPlugin.Logger.LogInfo($"Smoker: smoking sounds made again ({(_stale ? "the game's audio was reset" : "a clip had come back empty")}): " +
                                     $"{Count()}, first {(Clips.TryGetValue(SmokeSound.Draw, out var d) && d.Count > 0 ? d[0].length : 0f):0.00} s");
        }

        /// <summary>The game's Character group, looked up per sound (the audio system can be rebuilt between raids).</summary>
        private static AudioMixerGroup Mixer()
        {
            try
            {
                return Singleton<BetterAudio>.Instantiated
                    ? Singleton<BetterAudio>.Instance.SourceGroups[(int)BetterAudio.AudioSourceGroupType.Character]?.MixerGroup
                    : null;
            }
            catch (Exception)
            {
                return null;        // not set up yet: no sound rather than one outside the game's volume
            }
        }

        /// <summary>One sound at `at` (it follows it). local: yours. hold above 0: faded out after that many seconds.</summary>
        public static void Play(SmokeSound kind, Transform at, bool local, float level = 1f, float hold = -1f, Vector3 offset = default)
        {
            if (at == null || Master <= 0.001f || level <= 0f)
            {
                Why(at == null ? $"{kind}: nothing to play it at" : Master <= 0.001f ? "\"Smoking sounds\" is at 0" : null);
                return;
            }

            var host = Host();
            if (host != null && Clips.TryGetValue(kind, out var before) && before.Count > 0)
            {
                Fresh(before[0]);
            }

            if (host == null || !Clips.TryGetValue(kind, out var takes) || takes.Count == 0)
            {
                Why(host == null ? "the sound player couldn't be made" : $"{kind}: no clips for it");
                return;
            }

            var group = Mixer();
            if (group == null)
            {
                Why("the game's Character mixer group isn't there (BetterAudio " +
                    (Singleton<BetterAudio>.Instantiated ? "up, the group missing" : "not up") + ")");
                return;
            }

            Voice free = null;
            foreach (var v in host._voices)
            {
                if (!v.Source.isPlaying)
                {
                    free = v;
                    break;
                }
            }

            if (free == null)
            {
                Why("all eight voices busy");
                return;         // eight at once: this one isn't missed
            }

            var (loud, spread, range) = Sounds.Of(kind);
            var s = free.Source;
            s.clip = takes[Picks.Next((int)kind, takes.Count)];
            s.outputAudioMixerGroup = group;
            s.pitch = Picks.Pitch(spread);
            s.spatialBlend = local ? 0.45f : 1f;        // at your own face full panning would swing with every turn of the head
            s.minDistance = local ? 1f : 0.4f;
            s.maxDistance = local ? 20f : range;
            s.priority = local ? 90 : 160;
            s.reverbZoneMix = local ? 0.7f : 1f;       // the room is heard on the game's own item sounds too
            free.Kind = kind;
            free.Local = local;
            free.Follow = at;
            free.Offset = offset;
            free.Level = loud * level * Picks.Level();
            free.Fade = -1f;
            free.HoldUntil = hold > 0f ? Time.time + hold : -1f;
            s.transform.position = at.TransformPoint(offset);
            s.volume = UMath.Clamp01(free.Level * Master);
            s.Play();
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: sound {s.clip.name} ({s.clip.length:0.00} s) at {s.volume:0.00}{(local ? "" : ", another player's")}");
            }
        }

        private static readonly HashSet<string> Said = new HashSet<string>();

        /// <summary>A sound not played, and why: once per reason, so a silent raid says what silenced it.</summary>
        private static void Why(string reason)
        {
            if (reason != null && Said.Add(reason))
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: a sound wasn't played: {reason}");
            }
        }

        /// <summary>Your own sounds of this kind fade out now.</summary>
        public static void Fade(SmokeSound kind, float seconds)
        {
            if (_host == null)
            {
                return;
            }

            foreach (var v in _host._voices)
            {
                if (v.Local && v.Kind == kind && v.Fade < 0f && v.Source.isPlaying)
                {
                    v.Fade = Time.time;
                    v.FadeLength = UMath.Max(0.01f, seconds);
                    v.HoldUntil = -1f;
                }
            }
        }

        private static bool _drawing;

        /// <summary>Every frame while a cigarette of yours is in use: whether it is being drawn on. The sound starts with the draw
        /// and dies with it (the ember and the burn follow the same flag).</summary>
        public static void Drawing(bool drawing, Transform head, Vector3 mouth, float level = 1f)
        {
            if (drawing == _drawing)
            {
                return;
            }

            _drawing = drawing;
            if (drawing)
            {
                Fade(SmokeSound.Exhale, 0.08f);
                Play(SmokeSound.Draw, head, true, level, -1f, mouth);
            }
            else
            {
                Fade(SmokeSound.Draw, 0.18f);
            }
        }

        /// <summary>The smoke is over or cut short: the breath sounds go; a click just made rings out (0.2 s at most).</summary>
        public static void Breathless()
        {
            _drawing = false;
            Fade(SmokeSound.Draw, 0.12f);
            Fade(SmokeSound.Catch, 0.12f);
            Fade(SmokeSound.Exhale, 0.25f);
        }

        /// <summary>The raid is over or the plugin goes: silence, nothing held on to.</summary>
        public static void Silence()
        {
            _drawing = false;
            if (_host == null)
            {
                return;
            }

            foreach (var v in _host._voices)
            {
                if (v?.Source != null)
                {
                    v.Source.Stop();
                    v.Source.clip = null;
                    v.Source.outputAudioMixerGroup = null;
                    v.Follow = null;
                }
            }
        }

        private void LateUpdate()
        {
            var now = Time.time;
            foreach (var v in _voices)
            {
                if (v == null)
                {
                    continue;
                }

                if (!v.Source.isPlaying)
                {
                    v.Follow = null;            // (nothing held on to once it has played)
                    continue;
                }

                if (v.Follow != null)
                {
                    v.Source.transform.position = v.Follow.TransformPoint(v.Offset);
                }

                if (v.HoldUntil > 0f && now >= v.HoldUntil)
                {
                    v.Fade = now;
                    v.FadeLength = 0.22f;
                    v.HoldUntil = -1f;
                }

                var left = v.Fade >= 0f ? 1f - (now - v.Fade) / v.FadeLength : 1f;
                if (left <= 0f)
                {
                    v.Source.Stop();
                    continue;
                }

                v.Source.volume = UMath.Clamp01(v.Level * Master * left);
            }
        }
    }
}
