using System;
using System.Collections.Generic;
using System.Reflection;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Smoker.Client
{
    /// <summary>Our clips on the snack's hands without an AnimatorOverrideController (SPT 5).
    ///
    /// EFT 1.3.5 can't create or edit an override controller (its Internal_Create and SetClip are engine functions the loader
    /// can't name), so the snack's controller keeps playing its own clips and this plays ours over them:
    /// - a PlayableGraph on the hands' Animator: per role (light-up, smoking, discard, lowered, empty) two clip playables, one
    ///   for the hands layer's current state and one for the state it is blending into (the smoking library crossfades USE
    ///   into itself), in a mixer, into an AnimationPlayableOutput at the weight of the states that have a clip of ours;
    /// - each frame the playables are set to where the controller is (the state's normalized time on our clip), so the
    ///   game's state machine stays in charge of what plays when;
    /// - Animator.speed is the pace SmokeEvents asks for (BaseSpeed) times the playing state's snack-length / our-length,
    ///   so every state lasts as long as our clip and the game's exit times (light-up 100%, smoking 90%, discard 94%) and
    ///   everything SmokeEvents reads off the state come out as they did with the override;
    /// - our clips' events (ClipEvents, cleared from the clips) are handed to SmokeEvents from here.
    /// What SmokeEvents asked of the override (which clip plays, a state's length, crossfade times in our clips' seconds)
    /// goes through ClipOf, StateLength, CrossFade and CrossFadeInFixedTime.</summary>
    internal static class VirtualOverride
    {
        private static readonly ClipRole[] Roles = { ClipRole.LightUp, ClipRole.Smoking, ClipRole.Discard, ClipRole.Lowered, ClipRole.Released, ClipRole.Empty };

        // the hands layer's states and the snack clip each plays (learned as they play; this is the start before that)
        private static readonly Dictionary<int, string> StateSuffix = new Dictionary<int, string>
        {
            [Animator.StringToHash("Hands.OUT TO USE")] = "_start",
            [Animator.StringToHash("Hands.USE")] = "_use_1",
            [Animator.StringToHash("Hands.USE 1")] = "_use_2",
            [Animator.StringToHash("Hands.ABORT 0")] = "_abort_1",
            [Animator.StringToHash("Hands.ABORT 1")] = "_abort_2",
            [Animator.StringToHash("Hands.ABORT 2")] = "_abort_3",
        };

        private static readonly string[] Suffixes = { "_start", "_use_1", "_use_2", "_abort_1", "_abort_2", "_abort_3" };

        // snack clip lengths by name, filled once per snack (its clips are in memory while its hands are)
        private static readonly Dictionary<string, float> SnackLengths = new Dictionary<string, float>();
        private static readonly HashSet<string> ScannedPrefixes = new HashSet<string>();

        private static readonly List<Entry> Entries = new List<Entry>();
        private static readonly Dictionary<string, MethodInfo> Receivers = new Dictionary<string, MethodInfo>();
        private static bool _tickFailed, _beginFailed;

        private sealed class Entry
        {
            public Animator Animator;
            public IntPtr AnimatorPtr;
            public SmokeEvents Target;
            public readonly Dictionary<ClipRole, AnimationClip> Ours = new Dictionary<ClipRole, AnimationClip>();
            public PlayableGraph Graph;
            public PlayableHandle Mixer;
            public PlayableOutputHandle Output;
            public readonly PlayableHandle[] Slots = new PlayableHandle[Roles.Length * 2];
            public readonly bool[] HasSlot = new bool[Roles.Length * 2];
            public float BaseSpeed;
            public string Prefix;
            public readonly Dictionary<int, string> Learned = new Dictionary<int, string>();

            // events: our-clip time last handed over for the current and the next state (NaN: none yet)
            public float LastCur = float.NaN, LastNext = float.NaN;
            public int CurHash;
            public string CurSnack;
            public bool WasInTransition;

            public bool SeenMapped;
            public float UnmappedSince = -1f;
            public int Frames, FramesMapped, Fired;
            public float MaxWeight;
            public bool Reported;
            public float LastSet = -1f, NextTrace, TraceUntil;
            public int Overridden;
        }

        /// <summary>The snack's controller plays ours from now on (one graph per hands; a new smoke replaces the last one's).</summary>
        public static void Begin(Animator animator, SmokeEvents target, Dictionary<ClipRole, AnimationClip> ours)
        {
            End(animator);
            if (animator == null)
            {
                return;
            }

            try
            {
                var e = new Entry
                {
                    Animator = animator,
                    AnimatorPtr = animator.Pointer,
                    Target = target,
                    BaseSpeed = animator.speed,
                };
                foreach (var pair in ours)
                {
                    if (pair.Value != null)
                    {
                        e.Ours[pair.Key] = pair.Value;
                    }
                }

                e.Graph = PlayableGraph.Create("Smoker");
                e.Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                e.Mixer = AnimationMixerPlayable.Create(e.Graph, Roles.Length * 2).GetHandle();
                for (var r = 0; r < Roles.Length; r++)
                {
                    if (!e.Ours.TryGetValue(Roles[r], out var clip))
                    {
                        continue;
                    }

                    for (var k = 0; k < 2; k++)
                    {
                        var i = r * 2 + k;
                        var slot = AnimationClipPlayable.Create(e.Graph, clip).GetHandle();
                        slot.SetSpeed(0.0);         // placed every frame (Tick), never run by the graph
                        e.Graph.ConnectInternal(slot, 0, e.Mixer, i);
                        e.Mixer.SetInputWeight(i, 0f);
                        e.Slots[i] = slot;
                        e.HasSlot[i] = true;
                    }
                }

                e.Output = AnimationPlayableOutput.Create(e.Graph, "SmokerHands", animator).GetHandle();
                e.Output.SetSourcePlayable(e.Mixer, 0);
                e.Output.SetWeight(0f);
                e.Graph.Play();
                Entries.Add(e);
                SmokerPlugin.Logger.LogInfo($"Smoker: hands play ours through a playable graph (valid {e.Graph.IsValid()}, animator enabled {animator.enabled}, " +
                                           $"update mode {animator.updateMode}, speed {e.BaseSpeed:0.###}): " +
                                           string.Join(", ", Describe(e.Ours)));
            }
            catch (Exception ex)
            {
                if (!_beginFailed)
                {
                    _beginFailed = true;
                    SmokerPlugin.Logger.LogError($"Smoker: couldn't build the hands' playable graph, the snack's animation plays: {ex}");
                }
            }
        }

        /// <summary>Our graph off these hands (the game's own animation again), if it has one.</summary>
        public static void End(Animator animator)
        {
            if (animator == null)
            {
                return;
            }

            var ptr = animator.Pointer;
            for (var i = Entries.Count - 1; i >= 0; i--)
            {
                if (Entries[i].AnimatorPtr == ptr)
                {
                    Dispose(Entries[i], "replaced or put back");
                    Entries.RemoveAt(i);
                }
            }
        }

        /// <summary>Every frame, before the animators run (RaidTracker.Update).</summary>
        public static void TickAll()
        {
            for (var i = Entries.Count - 1; i >= 0; i--)
            {
                var e = Entries[i];
                try
                {
                    if (!Tick(e))
                    {
                        Entries.RemoveAt(i);
                    }
                }
                catch (Exception ex)
                {
                    if (!_tickFailed)
                    {
                        _tickFailed = true;
                        SmokerPlugin.Logger.LogError($"Smoker: the hands' playable graph failed, back to the snack's animation: {ex}");
                    }

                    Dispose(e, "failed");
                    Entries.RemoveAt(i);
                }
            }
        }

        // ------------------------------------------------------------------ what SmokeEvents reads

        /// <summary>The clip the hands show for a snack clip the controller plays: ours while the graph runs, else the clip itself.</summary>
        public static AnimationClip ClipOf(Animator animator, AnimationClip snack)
        {
            var e = Find(animator);
            if (e == null || snack == null)
            {
                return snack;
            }

            return e.Ours.TryGetValue(ClipRoles.RoleOf(snack.name), out var ours) ? ours : snack;
        }

        /// <summary>The pace SmokeEvents set (Animator.speed is that times the playing state's length ratio while the graph runs).</summary>
        public static float BaseSpeed(Animator animator)
        {
            var e = Find(animator);
            return e != null ? e.BaseSpeed : animator.speed;
        }

        public static void SetBaseSpeed(Animator animator, float speed)
        {
            var e = Find(animator);
            if (e == null)
            {
                animator.speed = speed;
                return;
            }

            e.BaseSpeed = speed;
        }

        /// <summary>A hands-layer state's length as it was with our clip in it.</summary>
        public static float StateLength(Animator animator, AnimatorStateInfo state)
        {
            // AnimatorStateInfo.length already includes Animator.speed (seen 2026-12-09: the 0.83 s snack light-up at speed 0.084
            // read 9.03 s), and the speed carries the length ratio: the state's length IS our clip's, as with the override.
            // (Dividing by the ratio again made every length 1/ratio, ~14x, too long.)
            return state.length;
        }

        /// <summary>Animator.CrossFadeInFixedTime with the blend and the offset in our clip's seconds.</summary>
        public static void CrossFadeInFixedTime(Animator animator, int state, float seconds, int layer, float offsetSeconds)
        {
            var e = layer == HandsLayers.Of(animator) ? Find(animator) : null;
            var r = e != null ? Ratio(e, state) : 1f;
            animator.CrossFadeInFixedTime(state, seconds * r, layer, offsetSeconds * r);
        }

        /// <summary>Animator.CrossFade with the blend a share of the playing state as it was with our clip in it.</summary>
        public static void CrossFade(Animator animator, int state, float normalizedBlend, int layer, float normalizedOffset)
        {
            var e = layer == HandsLayers.Of(animator) ? Find(animator) : null;
            var scale = 1f;
            if (e != null)
            {
                var from = animator.GetCurrentAnimatorStateInfo(layer).fullPathHash;
                scale = Ratio(e, state) / Ratio(e, from);
            }

            animator.CrossFade(state, normalizedBlend * scale, layer, normalizedOffset);
        }

        // ------------------------------------------------------------------ per frame

        private static bool Tick(Entry e)
        {
            var animator = e.Animator;
            if (animator == null || !e.Graph.IsValid())
            {
                Dispose(e, "hands gone");
                return false;
            }

            if (!animator.isActiveAndEnabled)
            {
                if (e.SeenMapped)
                {
                    Dispose(e, "hands put away");
                    return false;
                }

                return true;
            }

            e.Frames++;
            Diagnose(e, animator);
            var cur = animator.GetCurrentAnimatorStateInfo(HandsLayers.Of(animator));
            var curSnack = FirstClip(animator.GetCurrentAnimatorClipInfo(HandsLayers.Of(animator)));
            var inTransition = animator.IsInTransition(HandsLayers.Of(animator));
            AnimatorStateInfo next = default;
            AnimationClip nextSnack = null;
            var blend = 0f;
            if (inTransition)
            {
                next = animator.GetNextAnimatorStateInfo(HandsLayers.Of(animator));
                nextSnack = FirstClip(animator.GetNextAnimatorClipInfo(HandsLayers.Of(animator)));
                blend = Clamp01(animator.GetAnimatorTransitionInfo(HandsLayers.Of(animator)).normalizedTime);
            }

            Learn(e, cur.fullPathHash, curSnack);
            if (inTransition)
            {
                Learn(e, next.fullPathHash, nextSnack);
            }

            var curRole = curSnack != null ? ClipRoles.RoleOf(curSnack.name) : ClipRole.None;
            var nextRole = nextSnack != null ? ClipRoles.RoleOf(nextSnack.name) : ClipRole.None;
            e.Ours.TryGetValue(curRole, out var curOurs);
            AnimationClip nextOurs = null;
            if (inTransition)
            {
                e.Ours.TryGetValue(nextRole, out nextOurs);
            }

            var dt = Time.deltaTime;
            var curRate = e.BaseSpeed * Math.Abs(cur.speed * cur.speedMultiplier);
            var nextRate = inTransition ? e.BaseSpeed * Math.Abs(next.speed * next.speedMultiplier) : 0f;
            // where this frame's evaluation will put each state: last frame's time plus this frame's advance
            var curTime = curOurs != null ? ClipTime(curOurs, cur.normalizedTime, dt * curRate) : 0f;
            if (inTransition && curOurs != null && e.WasInTransition && cur.fullPathHash == e.CurHash && !float.IsNaN(e.LastCur) &&
                string.Equals(e.CurSnack, curSnack?.name, StringComparison.Ordinal))
            {
                // (Joel 2026-12-19, weapon-up light-up: "the right hand kinda glitches out". Animator.speed is one number for the whole
                // layer and, in a blend, carries the ratio of the state being entered: the state being left then ran at the wrong ratio,
                // the light-up's 0.76 s snack clip under the lower's 1.33 = ~19x, and its last ~7 s of lighter stowing flashed past in
                // the 0.3 s blend. The state being left keeps its own clock here, at our pace, as an override controller plays it.)
                curTime = Advance(curOurs, e.LastCur, dt * curRate);
            }
            var nextTime = nextOurs != null ? ClipTime(nextOurs, next.normalizedTime, dt * nextRate) : 0f;

            var wCur = curOurs != null ? (inTransition ? 1f - blend : 1f) : 0f;
            var wNext = nextOurs != null ? blend : 0f;
            var weight = Math.Min(1f, wCur + wNext);
            for (var i = 0; i < e.Slots.Length; i++)
            {
                if (e.HasSlot[i])
                {
                    e.Mixer.SetInputWeight(i, 0f);
                }
            }

            if (weight > 0f)
            {
                var curSlot = SlotOf(curRole, 0);
                var nextSlot = SlotOf(nextRole, nextRole == curRole ? 1 : 0);
                if (curOurs != null && curSlot >= 0 && e.HasSlot[curSlot])
                {
                    e.Slots[curSlot].SetTime(curTime);
                    e.Mixer.SetInputWeight(curSlot, wCur / weight);
                }

                if (nextOurs != null && nextSlot >= 0 && e.HasSlot[nextSlot])
                {
                    e.Slots[nextSlot].SetTime(nextTime);
                    e.Mixer.SetInputWeight(nextSlot, wNext / weight);
                }
            }

            e.Output.SetWeight(weight);
            e.MaxWeight = Math.Max(e.MaxWeight, weight);

            // each state lasts as long as our clip: the speed of the state being entered once a blend has begun
            var ratio = inTransition && nextOurs != null ? RatioOf(e, nextSnack, nextOurs)
                : curOurs != null ? RatioOf(e, curSnack, curOurs) : 1f;
            var speed = e.BaseSpeed * ratio;
            var observed = animator.speed;
            if (e.LastSet >= 0f && Math.Abs(observed - e.LastSet) > 1e-3f)
            {
                e.Overridden++;                 // something else set the hands' speed since our last frame
            }

            if (Math.Abs(observed - speed) > 1e-4f)
            {
                animator.speed = speed;
            }

            e.LastSet = speed;
            Trace(e, cur, curSnack, curOurs, curTime, inTransition, nextOurs, observed, ratio);

            // events: a finished blend makes the next state the current one; a new state starts its own count
            if (e.WasInTransition && !inTransition)
            {
                e.LastCur = e.LastNext;
            }
            else if (cur.fullPathHash != e.CurHash || !string.Equals(e.CurSnack, curSnack?.name, StringComparison.Ordinal))
            {
                e.LastCur = float.NaN;          // (a jump without a blend)
            }

            if (!e.WasInTransition && inTransition)
            {
                e.LastNext = float.NaN;
            }

            e.CurHash = cur.fullPathHash;
            e.CurSnack = curSnack?.name;
            e.WasInTransition = inTransition;

            if (curOurs != null)
            {
                Fire(e, curOurs, e.LastCur, curTime, dt * curRate);
                e.LastCur = curTime;
            }

            if (nextOurs != null)
            {
                Fire(e, nextOurs, e.LastNext, nextTime, dt * nextRate);
                e.LastNext = nextTime;
            }

            if (weight > 0f)
            {
                e.SeenMapped = true;
                e.FramesMapped++;
                e.UnmappedSince = -1f;
            }
            else if (e.SeenMapped)
            {
                if (e.UnmappedSince < 0f)
                {
                    e.UnmappedSince = Time.time;
                }
                else if (Time.time - e.UnmappedSince > 0.5f)
                {
                    Dispose(e, "the hands left our states");
                    return false;
                }
            }

            if (!e.Reported && e.FramesMapped == 30)
            {
                e.Reported = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: playable graph running: {curSnack?.name} as {curOurs?.name} at {curTime:0.00}/{(curOurs != null ? curOurs.length : 0f):0.00} s, " +
                                           $"weight {weight:0.00}, animator speed {animator.speed:0.###} (pace {e.BaseSpeed:0.###} x {ratio:0.###}), " +
                                           $"snack lengths known: {SnackLengths.Count}, events so far {e.Fired}");
            }

            return true;
        }

        /// <summary>The first smoke's first seconds: every layer of the hands' Animator as it reports itself (state, time, clips),
        /// twice a second, and once more when our clips first show or after 6 s. (2026-12-09: the graph was built but no state
        /// on layer 1 ever played a snack clip it knew.)</summary>
        private static int _diagnosed;
        private static float _diagnoseAt = -1f;

        private static void Diagnose(Entry e, Animator animator)
        {
            if (_diagnosed >= 12 || e.FramesMapped > 0 && _diagnosed > 0 && e.FramesMapped != 1)
            {
                return;
            }

            if (_diagnoseAt >= 0f && Time.time - _diagnoseAt < 0.5f && e.FramesMapped != 1)
            {
                return;
            }

            _diagnoseAt = Time.time;
            _diagnosed++;
            var parts = new List<string>();
            try
            {
                var layers = animator.layerCount;
                for (var l = 0; l < layers; l++)
                {
                    var s = animator.GetCurrentAnimatorStateInfo(l);
                    var infos = animator.GetCurrentAnimatorClipInfo(l);
                    var names = new List<string>();
                    for (var i = 0; infos != null && i < infos.Length; i++)
                    {
                        var c = infos[i].clip;
                        names.Add($"{(c != null ? c.name : "null")} w{infos[i].weight:0.00}");
                    }

                    parts.Add($"L{l} {animator.GetLayerName(l)} w{animator.GetLayerWeight(l):0.00} state {s.fullPathHash} t{s.normalizedTime:0.00} " +
                              $"len {s.length:0.00} sp {s.speed:0.##}x{s.speedMultiplier:0.##} " +
                              $"{(animator.IsInTransition(l) ? "(blending) " : "")}clips [{string.Join(", ", names)}]");
                }
            }
            catch (Exception ex)
            {
                parts.Add($"read failed: {ex.Message}");
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: hands animator at {Time.time:0.00} (frame {e.Frames}, showing ours {e.FramesMapped}, " +
                                       $"controller {(animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "none")}, " +
                                       $"speed {animator.speed:0.###}): {string.Join(" | ", parts)}");
        }

        /// <summary>Every 2 s for a smoke's first 90 s: where the hands are in which clip and how fast (SPT 5 timing check,
        /// 2026-12-09: "the smoking speed is still not correct").</summary>
        private static void Trace(Entry e, AnimatorStateInfo cur, AnimationClip curSnack, AnimationClip curOurs, float curTime, bool inTransition,
            AnimationClip nextOurs, float observed, float ratio)
        {
            var now = Time.time;
            if (e.TraceUntil <= 0f)
            {
                e.TraceUntil = now + 90f;
            }

            if (now < e.NextTrace || now > e.TraceUntil || curOurs == null)
            {
                return;
            }

            e.NextTrace = now + 2f;
            SmokerPlugin.Logger.LogInfo($"Smoker: timing {curSnack?.name} as {curOurs.name} at {curTime:0.00}/{curOurs.length:0.00} s " +
                                       $"(state t {cur.normalizedTime:0.000}, len {cur.length:0.00}, sp {cur.speed:0.##}x{cur.speedMultiplier:0.##})" +
                                       $"{(inTransition ? $" blending into {nextOurs?.name}" : "")}; animator speed {observed:0.####} " +
                                       $"(pace {e.BaseSpeed:0.###} x ratio {ratio:0.###}), overridden {e.Overridden} frame(s), events {e.Fired}");
        }

        /// <summary>The clip time a state's normalized time stands for, plus this frame's advance (looping clips wrap, others hold
        /// their last frame, as a state does).</summary>
        /// <summary>Our clip's time `advance` seconds on from `from`: looped or held at its end.</summary>
        private static float Advance(AnimationClip clip, float from, float advance)
        {
            var length = clip.length;
            if (length <= 0f)
            {
                return 0f;
            }

            var t = from + advance;
            if (clip.isLooping)
            {
                t %= length;
                return t < 0f ? t + length : t;
            }

            return Math.Max(0f, Math.Min(t, length));
        }

        private static float ClipTime(AnimationClip clip, float normalized, float advance)
        {
            var length = clip.length;
            if (length <= 0f)
            {
                return 0f;
            }

            var t = normalized * length + advance;
            if (clip.isLooping)
            {
                t %= length;
                return t < 0f ? t + length : t;
            }

            return Math.Max(0f, Math.Min(t, length));
        }

        /// <summary>Hands SmokeEvents our clip's events from just after `from` up to `to` (both clip seconds). No `from` yet,
        /// a jump back or a big jump: only this frame's stretch.</summary>
        private static void Fire(Entry e, AnimationClip clip, float from, float to, float advance)
        {
            if (e.Target == null)
            {
                return;
            }

            if (float.IsNaN(from) || to < from || to - from > 1f)
            {
                from = to - Math.Max(advance, 0f);
                if (from <= 0f)
                {
                    from = -1f;                 // (an event at 0 belongs to the state's first frame)
                }
            }

            var list = ClipEvents.Of(clip);
            for (var i = 0; i < list.Count; i++)
            {
                var ev = list[i];
                var at = ev.time;
                if (at > to)
                {
                    break;
                }

                if (at > from)
                {
                    Send(e, ev);
                }
            }
        }

        private static void Send(Entry e, AnimationEvent ev)
        {
            var name = ev.functionName;
            if (!Receivers.TryGetValue(name, out var method))
            {
                method = typeof(SmokeEvents).GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
                Receivers[name] = method;
                if (method == null)
                {
                    SmokerPlugin.Logger.LogWarning($"Smoker: a clip event nothing receives: {name}");
                }
            }

            if (method == null)
            {
                return;
            }

            var parameters = method.GetParameters();
            object[] args;
            if (parameters.Length == 0)
            {
                args = null;
            }
            else
            {
                var type = parameters[0].ParameterType;
                args = new object[]
                {
                    type == typeof(int) ? ev.intParameter
                    : type == typeof(float) ? ev.floatParameter
                    : type == typeof(string) ? ev.stringParameter
                    : (object)ev,
                };
            }

            e.Fired++;
            try
            {
                method.Invoke(e.Target, args);
            }
            catch (TargetInvocationException ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: clip event {name} failed: {ex.InnerException ?? ex}");
            }
        }

        // ------------------------------------------------------------------ lengths

        /// <summary>Snack length / our length for a hands-layer state (1 when either isn't known).</summary>
        private static float Ratio(Entry e, int state)
        {
            string snack = null;
            if (!e.Learned.TryGetValue(state, out snack) && e.Prefix != null && StateSuffix.TryGetValue(state, out var suffix))
            {
                snack = e.Prefix + suffix;
            }

            if (snack == null || !SnackLengths.TryGetValue(snack, out var snackLength) ||
                !e.Ours.TryGetValue(ClipRoles.RoleOf(snack), out var ours) || ours.length <= 0f)
            {
                return 1f;
            }

            return snackLength / ours.length;
        }

        private static float RatioOf(Entry e, AnimationClip snack, AnimationClip ours)
        {
            var length = ours.length;
            return snack != null && length > 0f && snack.length > 0f ? snack.length / length : 1f;
        }

        /// <summary>Which snack clip a state plays, and (once per snack) the lengths of all its clips: a crossfade into a state
        /// not yet played needs its ratio.</summary>
        private static void Learn(Entry e, int state, AnimationClip snack)
        {
            if (snack == null || ClipRoles.RoleOf(snack.name) == ClipRole.None)
            {
                return;
            }

            var name = snack.name;
            e.Learned[state] = name;
            SnackLengths[name] = snack.length;
            if (e.Prefix != null)
            {
                return;
            }

            foreach (var suffix in Suffixes)
            {
                if (name.EndsWith(suffix))
                {
                    e.Prefix = name.Substring(0, name.Length - suffix.Length);
                    break;
                }
            }

            if (e.Prefix == null || !ScannedPrefixes.Add(e.Prefix))
            {
                return;
            }

            var found = new List<string>();
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<AnimationClip>()))
            {
                var clip = o != null ? o.TryCast<AnimationClip>() : null;
                if (clip == null)
                {
                    continue;
                }

                var n = clip.name;
                foreach (var suffix in Suffixes)
                {
                    if (n == e.Prefix + suffix)
                    {
                        SnackLengths[n] = clip.length;
                        found.Add($"{suffix} {clip.length:0.00} s");
                    }
                }
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: the snack's clips ({e.Prefix}): {string.Join(", ", found)}");
        }

        // ------------------------------------------------------------------ helpers

        private static Entry Find(Animator animator)
        {
            if (animator == null)
            {
                return null;
            }

            var ptr = animator.Pointer;
            for (var i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].AnimatorPtr == ptr)
                {
                    return Entries[i];
                }
            }

            return null;
        }

        private static int SlotOf(ClipRole role, int k)
        {
            var r = Array.IndexOf(Roles, role);
            return r < 0 ? -1 : r * 2 + k;
        }

        private static AnimationClip FirstClip(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<AnimatorClipInfo> infos) =>
            infos != null && infos.Length > 0 ? infos[0].clip : null;

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static IEnumerable<string> Describe(Dictionary<ClipRole, AnimationClip> ours)
        {
            foreach (var pair in ours)
            {
                yield return $"{pair.Key} {pair.Value.name} ({pair.Value.length:0.0} s, {ClipEvents.Of(pair.Value).Count} events)";
            }
        }

        private static void Dispose(Entry e, string why)
        {
            try
            {
                if (e.Graph.IsValid())
                {
                    e.Graph.Destroy();
                }

                if (e.Animator != null)
                {
                    e.Animator.speed = e.BaseSpeed;
                }
            }
            catch (Exception)
            {
                // the hands are already gone
            }

            if (SmokerPlugin.DebugLog.Value || e.FramesMapped == 0)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: playable graph off ({why}) after {e.Frames} frames, {e.FramesMapped} showing ours " +
                                           $"(max weight {e.MaxWeight:0.00}), {e.Fired} clip events");
            }
        }
    }
}
