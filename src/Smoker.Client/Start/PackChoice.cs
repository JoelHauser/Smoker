using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>Which pack the smoke shortcuts take (plain values: tested). The pack smoked from last, if it is still there; else in a fixed
    /// order: pockets, rig, backpack; then the pack with the fewest cigarettes left (an opened one is finished first), then by
    /// item kind and item id, which never change. Nothing is random.</summary>
    internal static class PackChoice
    {
        internal struct Candidate
        {
            public string Id, Template;
            public int Place;               // 0 pockets, 1 rig, 2 backpack
            public float Left;
        }

        /// <summary>The index of the pack to use, -1 for none.</summary>
        public static int Pick(IReadOnlyList<Candidate> packs, string lastUsed)
        {
            var best = -1;
            for (var i = 0; i < packs.Count; i++)
            {
                if (packs[i].Left <= 0f)
                {
                    continue;
                }

                if (lastUsed != null && packs[i].Id == lastUsed)
                {
                    return i;
                }

                if (best < 0 || Compare(packs[i], packs[best]) < 0)
                {
                    best = i;
                }
            }

            return best;
        }

        private static int Compare(Candidate a, Candidate b)
        {
            var c = a.Place.CompareTo(b.Place);
            c = c != 0 ? c : a.Left.CompareTo(b.Left);
            c = c != 0 ? c : string.CompareOrdinal(a.Template, b.Template);
            return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
        }
    }
}
