using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>One grip per cigarette (Joel, 2026-11-28): chosen before it is first seen and kept through the light-up, every
    /// drag and the discard. Remembered by the cigarette (its pack and number: Ignition.GoldenKey), so a hands controller
    /// made again, a weapon drawn in between or an interrupted cigarette lit again never rerolls it. Pure, for tests.</summary>
    internal sealed class SessionGrip
    {
        public const int Count = 3;                 // V, pinch, cupped (GripChoice 1..3)
        public const int NotVFallback = 1;          // armed with the V forced: the pinch
        private const int Kept = 64;

        private readonly Dictionary<string, int> _chosen = new Dictionary<string, int>();
        private readonly Queue<string> _order = new Queue<string>();
        private readonly System.Random _random;
        private int _last = -1;

        public SessionGrip(System.Random random) => _random = random;

        /// <summary>The grip (0..2) of this cigarette; `forced` (0..2, the F12 test setting) wins and isn't remembered;
        /// `onlyV`: a light-up that exists in the V alone (the held-back matches). Never the last cigarette's again.
        /// `notV`: armed smoking (Joel 2026-12-04: the V "does not look good there"): pinch or cupped only; a forced V is the pinch, a V
        /// remembered for this cigarette (lit before without the weapon) is picked again. Chosen before the light-up: never begun in the V.</summary>
        public int For(string cigarette, int forced, bool onlyV, bool notV = false)
        {
            if (onlyV)
            {
                return 0;
            }

            if (forced >= 0 && forced < Count)
            {
                return notV && forced == 0 ? NotVFallback : forced;
            }

            if (cigarette != null && _chosen.TryGetValue(cigarette, out var known) && !(notV && known == 0))
            {
                return known;
            }

            var choices = new List<int>();
            for (var g = notV ? 1 : 0; g < Count; g++)
            {
                if (g != _last)
                {
                    choices.Add(g);
                }
            }

            var pick = choices[_random.Next(choices.Count)];

            _last = pick;
            if (cigarette != null)
            {
                _chosen[cigarette] = pick;
                _order.Enqueue(cigarette);
                while (_order.Count > Kept)
                {
                    _chosen.Remove(_order.Dequeue());
                }
            }

            return pick;
        }

        /// <summary>A clip's name in a grip: the V's are the plain names.</summary>
        public static string Clip(string name, int grip) => name + (grip == 1 ? "_pinch" : grip == 2 ? "_cupped" : "");
    }
}
