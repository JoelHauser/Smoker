using System;
using System.Collections.Generic;
using System.IO;

namespace Smoker.Client
{
    internal enum SmokeSound
    {
        Wheel, MetalWheel, Ignite, MetalIgnite, Release, Handle, LidOpen, LidClose, CapOpen, CapClose, Draw, Exhale, Catch, PackTap, PackOpen, PackClose, PackCrush,
        BoxOpen, BoxRest, BoxClose, Spit, Toast, CigPuff, CigBlow,
    }

    /// <summary>What each sound is (file, level, reach). Plain C#, for tests.</summary>
    internal static class Sounds
    {
        /// <summary>Set against the game's own clips (2026-11-29, loudest 50 ms, as played at volume 1): calm breathing -40 dB, drinks -35
        /// to -45, cloth -38. Lids at about -38, wheels -40, breaths -44 (a bolt is -28, a dry trigger -16).
        /// How loud at "Smoking sounds" 1, the pitch spread, and how far another player's carries (m).</summary>
        public static (float Level, float Pitch, float Range) Of(SmokeSound kind)
        {
            // one gain for all: the balance between them is the one heard when they were picked (tools/audio/master.py)
            const float gain = 0.19f;
            switch (kind)
            {
                case SmokeSound.Wheel:
                case SmokeSound.MetalWheel: return (gain, 0.03f, 10f);
                case SmokeSound.Ignite:
                case SmokeSound.MetalIgnite: return (gain, 0.03f, 8f);
                case SmokeSound.LidOpen:
                case SmokeSound.LidClose: return (gain, 0.02f, 12f);
                case SmokeSound.CapOpen:
                case SmokeSound.CapClose: return (gain, 0.02f, 10f);
                case SmokeSound.PackTap: return (gain, 0.04f, 6f);
                case SmokeSound.PackOpen:
                case SmokeSound.PackClose: return (gain, 0.03f, 5f);
                case SmokeSound.PackCrush: return (gain, 0.04f, 6f);
                case SmokeSound.BoxOpen:
                case SmokeSound.BoxClose: return (gain, 0.02f, 8f);
                case SmokeSound.BoxRest: return (gain, 0.03f, 5f);
                case SmokeSound.Toast: return (gain, 0.03f, 2.5f);
                case SmokeSound.Draw:
                case SmokeSound.Catch: return (gain, 0.03f, 2.5f);
                default: return (gain, 0.03f, 4f);
            }
        }

        public static string FileName(SmokeSound kind) =>
            kind == SmokeSound.MetalWheel ? "zwheel" : kind == SmokeSound.MetalIgnite ? "zignite" : kind.ToString().ToLowerInvariant();

        /// <summary>The embedded WAV, or null past the last take.</summary>
        public static byte[] Resource(SmokeSound kind, int take)
        {
            using (var s = typeof(Sounds).Assembly.GetManifestResourceStream($"Smoker.Audio.{FileName(kind)}_{take}.wav"))
            {
                if (s == null)
                {
                    return null;
                }

                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    return m.ToArray();
                }
            }
        }
    }

    /// <summary>Which take of a sound plays next: any but the last one, a little off in pitch and level each time.</summary>
    internal sealed class SoundPick
    {
        private readonly Dictionary<int, int> _last = new Dictionary<int, int>();
        private readonly Func<float> _roll;

        public SoundPick(Func<float> roll) => _roll = roll;

        public int Next(int kind, int count)
        {
            if (count <= 1)
            {
                return 0;
            }

            var pick = Math.Min((int)(_roll() * count), count - 1);
            if (_last.TryGetValue(kind, out var last) && pick == last)
            {
                pick = (pick + 1 + Math.Min((int)(_roll() * (count - 1)), count - 2)) % count;
            }

            return _last[kind] = pick;
        }

        public float Pitch(float spread) => 1f + spread * (2f * _roll() - 1f);

        public float Level() => 0.88f + 0.12f * _roll();
    }

    /// <summary>A 16-bit PCM mono WAV (tools/audio/cut.py writes nothing else).</summary>
    internal static class Wav
    {
        public static float[] Read(byte[] b, out int rate)
        {
            rate = 0;
            if (b == null || b.Length < 44 || BitConverter.ToUInt32(b, 0) != 0x46464952u)
            {
                throw new InvalidDataException("not a WAV");
            }

            var at = 12;
            while (at + 8 <= b.Length)
            {
                var id = BitConverter.ToUInt32(b, at);
                var size = BitConverter.ToInt32(b, at + 4);
                at += 8;
                if (size < 0 || at + size > b.Length)
                {
                    break;
                }

                if (id == 0x20746d66u)          // "fmt "
                {
                    if (BitConverter.ToInt16(b, at) != 1 || BitConverter.ToInt16(b, at + 2) != 1 || BitConverter.ToInt16(b, at + 14) != 16)
                    {
                        throw new InvalidDataException("not 16-bit mono PCM");
                    }

                    rate = BitConverter.ToInt32(b, at + 4);
                }
                else if (id == 0x61746164u)     // "data"
                {
                    var data = new float[size / 2];
                    for (var i = 0; i < data.Length; i++)
                    {
                        data[i] = BitConverter.ToInt16(b, at + 2 * i) / 32768f;
                    }

                    return data;
                }

                at += size + (size & 1);
            }

            throw new InvalidDataException("no data in the WAV");
        }
    }
}
