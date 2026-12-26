using System;
using System.Linq;

namespace Smoker.Client
{
    using Vec = CigaretteArt.V3;

    /// <summary>How the cigars left in a box lie, as a hand has emptied it: in a full layer side by side, and the more of a layer is gone the
    /// more of the others have rolled into the room, askew, down into the grooves of the layer under them, or (the lowest layer, with nothing
    /// above) one end up on a neighbour against the wall. No Unity calls, no physics: the box is emptied from full, one cigar at a time, and each
    /// of those that could move then did or didn't, by the box's own seed. So the same box always lies the same, and a smoke later all but a
    /// few lie where they lay.
    ///
    /// The one about to be taken always lies in its own slot (the clips take it there), and none comes nearer to it than in a full
    /// layer: the fingers go down either side of it. Heights aren't chosen: a cigar lies as low as what is under it lets it, on something
    /// either side of its middle (Settle).</summary>
    internal static class CigarRest
    {
        /// <summary>One cigar as it lies: where its two ends' middles are across the box and up, how far back its mouth end is, its roll (deg).</summary>
        public struct Lie
        {
            public float MouthX, FootX, MouthY, FootY, Z, Roll;

            /// <summary>Which end is up on its neighbour: 1 the foot, -1 the mouth end, 0 neither.</summary>
            public int Up;

            public Vec Mouth => new Vec(MouthX, MouthY, Z);

            /// <summary>From the mouth end to the foot (unit).</summary>
            public Vec Axis(float length)
            {
                float x = (FootX - MouthX) / length, y = (FootY - MouthY) / length;
                return new Vec(x, y, (float)Math.Sqrt(Math.Max(0f, 1f - x * x - y * y)));
            }
        }

        /// <summary>Left between two that lie against each other.</summary>
        private const float Gap = 0.0001f;

        /// <summary>The hand is this far to either side of the one it takes, above the layer: none has an end up there.</summary>
        public const float HandHalf = 0.045f;

        /// <summary>... but a foot end may be a little way up from here out: the back of the box is under the hand's knuckles, not its fingers.</summary>
        public const float HandNear = 0.030f, HandRise = 0.42f;

        /// <summary>Room this high above the lowest layer, or none in it has an end up.</summary>
        private const float Headroom = 0.012f;

        private const int Stations = 13;

        public static float Radius(CigarBoxDesign d) => CigarShape.Reach(d.Cigar);

        /// <summary>In its slot, as in a full box.</summary>
        public static Lie InSlot(CigarBoxDesign d, int slot)
        {
            var at = d.Slot(slot);
            return new Lie { MouthX = at.X, FootX = at.X, MouthY = at.Y, FootY = at.Y, Z = at.Z, Roll = CigarBoxDesign.Roll(slot) };
        }

        /// <summary>The slots filled with `left` in it, the one about to be taken counted (CigarBoxState.FillAround).</summary>
        public static bool[] Filled(CigarBoxDesign d, int left)
        {
            var filled = new bool[d.Capacity];
            if (left > 0)
            {
                var taken = d.TakenAt(left);
                filled[taken] = true;
                foreach (var i in d.KeepOrder(taken).Take(left - 1))
                {
                    filled[i] = true;
                }
            }

            return filled;
        }

        /// <summary>How they lie as a smoke starts, by slot (the empty ones' too, unused).</summary>
        public static Lie[] Before(CigarBoxDesign d, int left, int seed)
        {
            var lies = Enumerable.Range(0, d.Capacity).Select(i => InSlot(d, i)).ToArray();
            for (var k = d.Capacity; k > Math.Max(1, left); k--)
            {
                lies = After(d, lies, k, seed);
                Stirred(d, lies, k, seed);
                var next = d.TakenAt(k - 1);
                lies[next] = InSlot(d, next);
                Carried(d, lies, k - 1, seed);
            }

            return lies;
        }

        /// <summary>Two lie against each other when no further apart than this.</summary>
        private const float Touching = 0.0008f;

        /// <summary>How they lie once the one taken with `left` in it is out. Seen, so only what it held moves (Joel 2026-12-26: "will move ones
        /// that probably wouldnt move"): the next one to go, if it lay against it, may roll into the room, and the one that leaned on that
        /// one may follow a little. Everything else stays as it lies; what the emptier box shakes loose does so unseen (Stirred).</summary>
        public static Lie[] After(CigarBoxDesign d, Lie[] before, int left, int seed)
        {
            var lies = (Lie[])before.Clone();
            var taken = d.TakenAt(left);
            if (left < 2 || d.TakenAt(left - 1) != taken)
            {
                return lies;            // (it lay alone on a full layer)
            }

            var filled = Filled(d, left);
            filled[taken] = false;
            var next = d.KeepOrder(taken)[left - 2];
            var share = Gone(d, filled, taken);
            if (!Against(d, before, next, taken) || Hash(seed, left, next, 1) >= 0.5f + 0.5f * share)
            {
                return lies;
            }

            Shift(d, lies, filled, next, taken, true, share, left, seed);
            var behind = next + Math.Sign(next - taken);
            if (SameLayer(d, behind, taken) && filled[behind] && !Alike(before[next], lies[next]) && Against(d, before, behind, next) &&
                Hash(seed, left, behind, 1) < 0.35f)
            {
                Shift(d, lies, filled, behind, taken, false, share * 0.5f, left, seed);
            }

            Settle(d, lies, filled, next);
            return lies;
        }

        /// <summary>The box shut and carried about until the next smoke: any of that layer may have moved, the likelier the more of it is gone. They
        /// stay clear of the place the next one is taken from.</summary>
        private static void Stirred(CigarBoxDesign d, Lie[] lies, int left, int seed)
        {
            var taken = d.TakenAt(left);
            if (left < 2 || d.TakenAt(left - 1) != taken)
            {
                return;
            }

            // the next one has gone to the taken one's place: one propped on it comes down
            var next = d.KeepOrder(taken)[left - 2];
            var filled = Filled(d, left - 1);
            lies[taken] = InSlot(d, taken);
            var over = next + Math.Sign(next - taken);
            if (SameLayer(d, over, taken) && filled[over])
            {
                lies[over].Up = 0;
            }

            int first = taken / d.Columns * d.Columns, side = Math.Sign(next - taken);
            for (var i = first; i < first + d.Columns; i++)
            {
                if (filled[i] && i != taken)
                {
                    Settle(d, lies, filled, i);
                }
            }

            var share = Gone(d, filled, taken) + 1f / d.Columns;
            for (var step = 1; step < d.Columns; step++)
            {
                for (var n = 0; n < 2; n++)
                {
                    var i = taken + (n == 0 ? side : -side) * step;
                    if (SameLayer(d, i, taken) && filled[i])
                    {
                        var moved = Math.Abs(lies[i].Z - d.Slot(i).Z) > 1e-6f;
                        if (Hash(seed, left, i, 1) < (0.2f + 0.75f * share) * (moved ? 0.65f : 1f))
                        {
                            Shift(d, lies, filled, i, taken, false, share, left, seed);
                        }
                    }
                }
            }

            for (var i = first; i < first + d.Columns; i++)
            {
                if (filled[i] && i != taken)
                {
                    Settle(d, lies, filled, i);
                }
            }
        }

        private static bool SameLayer(CigarBoxDesign d, int i, int j) => i >= 0 && i < d.Capacity && i / d.Columns == j / d.Columns;

        private static bool Alike(Lie a, Lie b) => a.MouthX == b.MouthX && a.FootX == b.FootX;

        /// <summary>How much of that one's layer is empty (0..1).</summary>
        private static float Gone(CigarBoxDesign d, bool[] filled, int slot)
        {
            var first = slot / d.Columns * d.Columns;
            return (float)Enumerable.Range(first, d.Columns).Count(i => !filled[i]) / d.Columns;
        }

        /// <summary>Whether they lie against each other, at either end.</summary>
        internal static bool Against(CigarBoxDesign d, Lie[] lies, int i, int j)
        {
            Lie a = lies[i], b = lies[j];
            return Math.Min(Math.Abs(a.MouthX - b.MouthX), Math.Abs(a.FootX - b.FootX)) <= Math.Max(d.Pitch, 2f * Radius(d)) + Touching;
        }

        /// <summary>One of them moves toward the room if it can (`share` of its layer is gone; `next`: the next to be taken, which may lie in its place).</summary>
        private static void Shift(CigarBoxDesign d, Lie[] lies, bool[] filled, int i, int taken, bool next, float share, int left, int seed)
        {
            var was = lies[i];
            var way = i < taken ? 1 : -1;           // toward the middle
            // (one that holds another's end up, or has its own up, stays)
            var outer = i - way;
            if (was.Up != 0 || outer >= 0 && outer < lies.Length && outer / d.Columns == i / d.Columns && filled[outer] && lies[outer].Up != 0)
            {
                return;
            }

            float Dice(int n) => Hash(seed, left, i, n);
            float mouthRoom = Room(d, lies, filled, i, way, true, next ? -1 : taken), footRoom = Room(d, lies, filled, i, way, false, next ? -1 : taken);
            float r = Radius(d), length = d.Cigar.Length;

            for (var amount = 1f; amount > 0.1f; amount *= 0.65f)
            {
                float mouth, foot;
                var askew = (Dice(3) < 0.5f ? -1f : 1f) * (0.3f + 0.7f * Dice(8));
                if (i >= d.Columns)
                {
                    // down into the groove beside it, one end a little further than the other
                    var groove = way * d.Pitch * 0.5f;
                    if (Math.Abs(was.MouthX + was.FootX - 2f * d.Slot(i).X) > d.Pitch * 0.5f)
                    {
                        groove = way * Math.Max(0f, way * (d.Slot(i).X - (was.MouthX + was.FootX) * 0.5f) + d.Pitch * (Dice(4) < 0.5f * share ? 1.5f : 0.5f));
                    }

                    askew *= d.Pitch * (0.10f + 0.22f * share) * amount;
                    (mouth, foot) = (groove + askew, groove - askew);
                    if (amount < 0.99f || Dice(5) > (next ? 0.35f + share : 0.6f))
                    {
                        // no room for it, or it only starts to: the one end down in it, the other nearly where it was
                        var end = Math.Min(1f, amount * 1.1f);
                        (mouth, foot) = way * askew > 0f ? (groove * end, groove * 0.12f * amount) : (groove * 0.12f * amount, groove * end);
                    }
                }
                else
                {
                    var room = Math.Min(Math.Min(mouthRoom, footRoom), d.Pitch * 1.2f);
                    var shift = room * (0.20f + 0.55f * Dice(4)) * (0.5f + 0.5f * share) * amount;
                    askew *= length * (0.06f + 0.24f * share) * 0.5f * amount;
                    (mouth, foot) = (way * shift + askew, way * shift - askew);
                }

                var now = was;
                now.MouthX += way * Clamp(way * mouth, 0f, mouthRoom);
                now.FootX += way * Clamp(way * foot, 0f, footRoom);
                if (Math.Abs(now.MouthX - was.MouthX) + Math.Abs(now.FootX - was.FootX) < 0.0004f)
                {
                    return;
                }

                // it rolls as it goes, and slides down to the front wall: the box is held tipped toward the smoker
                now.Roll -= ((now.MouthX + now.FootX) - (was.MouthX + was.FootX)) * 0.5f / r * 57.2958f * (0.7f + 0.3f * Dice(6));
                now.Z = Forward(d, now, 0.0002f + 0.0003f * Dice(7));
                lies[i] = now;
                Settle(d, lies, filled, i);
                if (Fits(d, lies, filled, i))
                {
                    return;
                }

                lies[i] = was;
            }
        }

        /// <summary>Between two smokes the box is carried about: with room above the lowest layer, the one along a side wall gets an end up between
        /// the wall and its neighbour. Only as far from the hand as HandHalf; once up it stays until the neighbour is taken.</summary>
        private static void Carried(CigarBoxDesign d, Lie[] lies, int left, int seed)
        {
            var taken = d.TakenAt(left);
            float r = Radius(d), above = d.BodyHeight - d.CleatDepth - (d.Floor + 2f * r);
            if (taken >= d.Columns || left >= d.Columns || above < Headroom)
            {
                return;
            }

            var filled = Filled(d, left);
            var share = (float)(d.Columns - left) / d.Columns;
            foreach (var way in new[] { 1, -1 })          // from the wall inward
            {
                int i = way > 0 ? 0 : d.Columns - 1, on = i + way, inner = on + way;
                if (!filled[i] || !filled[on] || on == taken || lies[i].Up != 0 || Hash(seed, 77, i, 1) > 0.15f + share)
                {
                    continue;
                }

                var wall = -way * (d.InnerWidth * 0.5f - r - Gap);
                var aside = Math.Abs(wall - d.Slot(taken).X) - r;
                if (aside < HandNear)
                {
                    continue;
                }

                var (was, under) = (lies[i], lies[on]);
                for (var rise = Math.Min(aside < HandHalf ? HandRise : 0.8f, above / (2f * r) * 0.85f) * (0.7f + 0.3f * Hash(seed, 77, i, 2)); rise > 0.22f; rise -= 0.06f)
                {
                    var up = aside < HandHalf || Hash(seed, 77, i, 3) < 0.7f ? 1 : -1;
                    var close = wall + way * 2f * r * (float)Math.Sqrt(1f - rise * rise);
                    var clear = wall + way * (2f * r + 4f * Gap);
                    // (the end it lies clear at goes in a little, as far as there is room)
                    var room = filled[inner] ? Math.Max(0f, Room(d, lies, filled, on, way, up > 0, taken) + way * ((up > 0 ? under.MouthX : under.FootX) - clear)) : 0.005f;
                    clear += way * Math.Min(room, 0.004f) * Hash(seed, 77, i, 4);
                    var (a, b) = (was, under);
                    (a.MouthX, a.FootX, a.Up) = (wall, wall, up);
                    (b.MouthX, b.FootX) = up > 0 ? (clear, close) : (close, clear);
                    a.Roll += (Hash(seed, 77, i, 5) - 0.5f) * 50f;
                    b.Roll -= (b.MouthX + b.FootX - under.MouthX - under.FootX) * 0.5f / r * 57.2958f;
                    b.Z = Forward(d, b, 0.0003f);
                    (lies[i], lies[on]) = (a, b);
                    Settle(d, lies, filled, on);
                    Settle(d, lies, filled, i);
                    lies[i].Z = Forward(d, lies[i], 0.0003f);
                    if (Fits(d, lies, filled, i) && Fits(d, lies, filled, on))
                    {
                        break;
                    }

                    (lies[i], lies[on]) = (was, under);
                }
            }
        }

        /// <summary>The mouth end's z with that end `off` the front wall, whichever way it is turned.</summary>
        private static float Forward(CigarBoxDesign d, Lie l, float off)
        {
            var a = l.Axis(d.Cigar.Length);
            return -d.InnerLength * 0.5f + off + Radius(d) * (float)Math.Sqrt(Math.Max(0f, 1f - a.Z * a.Z));
        }

        /// <summary>How far that end of it can go (`way` along x) before it meets the next one in its layer or the wall; `taken`: a slot it also keeps
        /// a full layer's distance from, or -1.</summary>
        public static float Room(CigarBoxDesign d, Lie[] lies, bool[] filled, int i, int way, bool mouth, int taken)
        {
            var r = Radius(d);
            var x = mouth ? lies[i].MouthX : lies[i].FootX;
            var room = d.InnerWidth * 0.5f - r - Gap - way * x;
            for (var j = i + way; j >= 0 && j < lies.Length && j / d.Columns == i / d.Columns; j += way)
            {
                if (filled[j])
                {
                    room = Math.Min(room, way * ((mouth ? lies[j].MouthX : lies[j].FootX) - x) - 2f * r - Gap);
                    break;
                }
            }

            if (taken >= 0 && way * (taken - i) > 0)
            {
                room = Math.Min(room, way * (d.Slot(taken).X - x) - d.Pitch);
            }

            return Math.Max(0f, room);
        }

        /// <summary>As low as it goes where it is across the box: on the floor, on the layer under it, or with an end up on a neighbour. Its middle
        /// (where its weight is) hangs between two places it touches; where it touches right under its middle it lies as level as that lets it.
        /// Moves its two heights only.</summary>
        public static void Settle(CigarBoxDesign d, Lie[] lies, bool[] filled, int i)
        {
            const int half = Stations / 2;
            var l = lies[i];
            float best = Under(d, lies, filled, i, 0f), least = float.MinValue, most = float.MaxValue;
            for (var a = 1; a <= half; a++)
            {
                most = Math.Min(most, (best - Under(d, lies, filled, i, -a / (float)half)) * half / a);
                least = Math.Max(least, (Under(d, lies, filled, i, a / (float)half) - best) * half / a);
            }

            var slope = Math.Max(least, Math.Min(most, 0f));

            for (var a = 1; a <= half; a++)
            {
                var ha = Under(d, lies, filled, i, -a / (float)half);
                for (var b = 1; b <= half; b++)
                {
                    var hb = Under(d, lies, filled, i, b / (float)half);
                    var at = (ha * b + hb * a) / (a + b);
                    if (at > best + 1e-7f)
                    {
                        (best, slope) = (at, (hb - ha) * half / (a + b));
                    }
                }
            }

            (l.MouthY, l.FootY) = (best - slope, best + slope);
            lies[i] = l;
        }

        /// <summary>The lowest its middle line can be at u (-1 its mouth end, 1 its foot) over what is under it there.</summary>
        private static float Under(CigarBoxDesign d, Lie[] lies, bool[] filled, int i, float u)
        {
            var r = Radius(d);
            var x = Mid(lies[i].MouthX, lies[i].FootX, u);
            var h = d.Floor + r;
            var column = i % d.Columns;
            for (var j = i - column - d.Columns; j >= 0 && j < i - column; j++)
            {
                h = Math.Max(h, Over(lies, filled, j, x, u, r));
            }

            // beside it only the one that has its end up
            if (lies[i].Up != 0)
            {
                h = Math.Max(h, Over(lies, filled, column == 0 ? i + 1 : i - 1, x, u, r));
            }

            return h;
        }

        private static float Over(Lie[] lies, bool[] filled, int j, float x, float u, float r)
        {
            if (j < 0 || j >= lies.Length || !filled[j])
            {
                return 0f;
            }

            var across = x - Mid(lies[j].MouthX, lies[j].FootX, u);
            var left = 4f * r * r - across * across;
            return left <= 0f ? 0f : Mid(lies[j].MouthY, lies[j].FootY, u) + (float)Math.Sqrt(left);
        }

        private static float Mid(float mouth, float foot, float u) => (mouth + foot + (foot - mouth) * u) * 0.5f;

        /// <summary>Clear of every other one, the walls and the shut lid (or, with no end up, no higher than in a full layer).</summary>
        private static bool Fits(CigarBoxDesign d, Lie[] lies, bool[] filled, int i)
        {
            var l = lies[i];
            float r = Radius(d), length = d.Cigar.Length, lid = l.Up != 0 ? d.BodyHeight - d.CleatDepth - r : d.Slot(i).Y + 0.0004f;
            var foot = l.Mouth + l.Axis(length) * length;
            if (Math.Max(l.MouthY, l.FootY) > lid || Math.Max(Math.Abs(l.MouthX), Math.Abs(l.FootX)) > d.InnerWidth * 0.5f - r ||
                foot.Z + r * (float)Math.Sqrt(Math.Max(0f, 1f - l.Axis(length).Z * l.Axis(length).Z)) > d.InnerLength * 0.5f)
            {
                return false;
            }

            for (var j = 0; j < lies.Length; j++)
            {
                if (j != i && filled[j] && PackFill.Segments(l.Mouth, foot, lies[j].Mouth, lies[j].Mouth + lies[j].Axis(length) * length) < 2f * r - 0.00015f)
                {
                    return false;
                }
            }

            return true;
        }

        private static float Clamp(float x, float lo, float hi) => x < lo ? lo : x > hi ? hi : x;

        /// <summary>0..1, the same for the same four.</summary>
        internal static float Hash(int seed, int a, int b, int c)
        {
            unchecked
            {
                var h = 2166136261u;
                foreach (var v in new[] { seed, a, b, c })
                {
                    h = (h ^ (uint)v) * 16777619u;
                    h ^= h >> 15;
                    h *= 0x5bd1e995u;
                }

                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (h & 0xffffff) / 16777216f;
            }
        }
    }

    /// <summary>One smoke's box, over time: as it lay (CigarRest.Before), the two beside the one taken giving a little as the fingers shut on it,
    /// and, once that is up clear of the others, those that give way rolling into the room it left (CigarRest.After). A function of the time
    /// alone; At makes nothing new, so it can run every frame.</summary>
    internal sealed class CigarGive
    {
        /// <summary>From the pull (s): the fingers begin to shut on it, are away from its neighbours, it is clear of them, and all lie still again. (Measured on the
        /// built light-ups, clip time 2.70 being the pull: the hand is out of the layer at 2.95, both of the cigar's ends above it at 3.15.)</summary>
        public const float Shutting = -0.25f, Away = 0.25f, Clear = 0.42f, Still = Clear + 1f;

        private const float Pace = 0.5f;            // the slide's own time: there in 0.23 s, 6% too far at 0.31
        private const float Decay = 4.5f, Swing = 5f;

        private readonly CigarBoxDesign _design;
        private readonly bool[] _filled;
        private readonly CigarRest.Lie[] _before, _after;
        private readonly float[] _give, _turn, _past;
        private readonly int _first;

        public CigarGive(CigarBoxDesign d, int left, int seed)
        {
            _design = d;
            _before = CigarRest.Before(d, left, seed);
            _after = left > 0 ? CigarRest.After(d, _before, left, seed) : _before;
            _filled = CigarRest.Filled(d, left);
            Lies = (CigarRest.Lie[])_before.Clone();
            (_give, _turn, _past) = (new float[d.Capacity], new float[d.Capacity], new float[d.Capacity]);
            if (left <= 0)
            {
                return;
            }

            var taken = d.TakenAt(left);
            _first = taken / d.Columns * d.Columns;
            _filled[taken] = false;
            for (var i = _first; i < _first + d.Columns; i++)
            {
                if (!_filled[i])
                {
                    continue;
                }

                // beside it: as far as there is room, a millimetre at most
                CigarRest.Lie a = _before[i], b = _after[i];
                var way = Math.Sign(i - taken);
                if (Math.Abs(i - taken) == 1 && a.Up == 0 && CigarRest.Against(d, _before, i, taken))
                {
                    _give[i] = way * Math.Min(0.001f, 0.8f * Room(_before, i, way));
                    _turn[i] = -way * (2f + 2f * CigarRest.Hash(seed, left, i, 9));
                }

                // how much of the swing past its place there is room for (its neighbour may want the other half)
                var move = Math.Max(Math.Abs(b.MouthX - a.MouthX), Math.Abs(b.FootX - a.FootX));
                if (move > 1e-5f && b.Up == 0)
                {
                    var room = Room(_after, i, Math.Sign(b.MouthX + b.FootX - a.MouthX - a.FootX));
                    _past[i] = Math.Min(1f, 0.45f * room / (0.06f * move));
                }
            }
        }

        /// <summary>How they lie now, by slot.</summary>
        public CigarRest.Lie[] Lies { get; }

        private float Room(CigarRest.Lie[] lies, int i, int way) => way == 0 ? 0f
            : Math.Min(CigarRest.Room(_design, lies, _filled, i, way, true, -1), CigarRest.Room(_design, lies, _filled, i, way, false, -1));

        /// <summary>Lies as they are this long after the pull (before it: negative).</summary>
        public void At(float since)
        {
            var pressed = Ease((since - Shutting) / -Shutting) * (1f - Ease((since - Away) / 0.25f));
            var gone = Slide(since);
            for (var i = _first; i < _first + _design.Columns; i++)
            {
                if (!_filled[i])
                {
                    continue;
                }

                CigarRest.Lie a = _before[i], b = _after[i];
                var w = gone > 1f ? 1f + (gone - 1f) * _past[i] : gone;
                a.MouthX += (b.MouthX - a.MouthX) * w + _give[i] * pressed;
                a.FootX += (b.FootX - a.FootX) * w + _give[i] * pressed;
                a.Z += (b.Z - a.Z) * Math.Min(1f, w);
                a.Roll += (b.Roll - a.Roll) * w + _turn[i] * pressed;
                Lies[i] = a;
            }

            // (the ones at the walls last: they may lie on their neighbours)
            for (var i = _first + 1; i < _first + _design.Columns - 1; i++)
            {
                Rest(i);
            }

            Rest(_first);
            Rest(_first + _design.Columns - 1);
        }

        private void Rest(int i)
        {
            if (_filled[i])
            {
                CigarRest.Settle(_design, Lies, _filled, i);
            }
        }

        /// <summary>0 until it is clear, 1 when they lie still: quick, a little too far, back.</summary>
        internal static float Slide(float since)
        {
            if (since <= Clear || since >= Still)
            {
                return since <= Clear ? 0f : 1f;
            }

            double u = (since - Clear) / Pace;
            return (float)(1.0 - Math.Exp(-Decay * u) * (Math.Cos(Swing * u) + Decay / Swing * Math.Sin(Swing * u)));
        }

        private static float Ease(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }
    }
}
