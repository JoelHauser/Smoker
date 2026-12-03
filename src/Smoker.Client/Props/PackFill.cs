using System;
using System.Collections.Generic;
using System.Linq;

namespace Smoker.Client
{
    /// <summary>What is inside the pack the hands open: as many cigarettes as the pack item really has left, never a phantom one.
    /// Pure (no Unity calls), for tests.
    ///
    /// COUNT: the pack's resource is in cigarettes (HpPercent; MaxResource = the pack size, 1-100 by variant). A smoke drains it
    /// from k to k - (1 - SmokePatch.Margin) over the use and the game floors it to k - 1 when the use ends, so Ignition.GoldenKey
    /// (rounded up, half the margin of slack) is k at every moment of that cigarette's smoke: before, during and after the drain
    /// started. k counts the one about to be taken. A part cigarette left over (a resource of 3.4) is a cigarette: the smoke takes
    /// it as one (SmokePatch.OneCigarette), so it is drawn as one. The box holds twenty (PackShape.Capacity): a bigger pack shows
    /// twenty until fewer than that are left; a smaller one only ever shows what it has.
    ///
    /// ARRANGEMENT: the one taken is always the draw slot's (the clips take it there). The others empty in a fixed order, nearest
    /// the draw slot first, so the ones left stand where they stood last time, whatever made the model again. Where neighbours are
    /// gone a cigarette leans into the gap until its filter end rests on a neighbour or the wall (bottom on the floor where it was).</summary>
    internal static class PackFill
    {
        /// <summary>The cigarettes the pack has, counting the one this smoke takes (0 when there is none).</summary>
        public static int Left(float hpPercent) => hpPercent > 0f ? Math.Max(0, Ignition.GoldenKey(hpPercent)) : 0;

        /// <summary>Whether this smoke takes the pack's last cigarette (the pack is crumpled and thrown away after it).</summary>
        public static bool IsLast(int left) => left == 1;

        /// <summary>How many stand in the pack besides the one taken (its draw slot is the hands' own cigarette).</summary>
        public static int Others(int left) => Math.Max(0, Math.Min(left, PackShape.Capacity) - 1);

        /// <summary>Every slot but the draw slot, in the order they are kept: the last of it empties first (nearest the draw slot;
        /// slot number breaks ties). Fixed, so a pack's cigarettes never move about between smokes.</summary>
        public static int[] KeepOrder(PackShape.Box b)
        {
            var (dx, dy) = PackShape.Slot(b, PackShape.DrawSlot);
            return Enumerable.Range(0, PackShape.Capacity).Where(s => s != PackShape.DrawSlot)
                .Select(s => (s, d: Dist(PackShape.Slot(b, s), (dx, dy))))
                .OrderByDescending(p => Math.Round(p.d, 6)).ThenBy(p => p.s).Select(p => p.s).ToArray();
        }

        /// <summary>The slots standing besides the one taken, `left` counting it.</summary>
        public static int[] Kept(PackShape.Box b, int left) => KeepOrder(b).Take(Others(left)).OrderBy(s => s).ToArray();

        /// <summary>One cigarette as it stands: its filter end (pack frame) and its axis, filter end to tobacco end (unit).</summary>
        public struct Standing
        {
            public int Slot;
            public CigaretteArt.V3 Filter;
            public CigaretteArt.V3 Axis;
        }

        /// <summary>How far in from the walls a cigarette's middle line keeps at its filter end: the wall, the collar's inset and card,
        /// and its own radius.</summary>
        public static float Inner => PackShape.Wall + PackShape.CollarInset + PackShape.CollarThick + PropLayout.Radius;

        private const float Gap = 0.0002f;          // left between a leaning filter and what it rests on
        private const float Least = 0.0004f;        // less lean than this: it stands straight

        /// <summary>Where the one to be taken rests before the taps knock it up (the clips hold it straight up in the draw slot,
        /// PackShape.DrawTopZ: Upright). With room about it it leans like the others, its bottom on the floor of its slot; alone in
        /// the pack it falls back into a corner (which one: the pack's own, from seed). The clip's Cig.settle fades it from here into
        /// the clip's pose as the taps pop it, before anything touches it.</summary>
        public static Standing Taken(PackShape.Box b, int left, int seed = 0)
        {
            var kept = Kept(b, left);
            var occupied = new HashSet<int>(kept) { PackShape.DrawSlot };
            var (x, y) = PackShape.Slot(b, PackShape.DrawSlot);
            float px = 0f, py = 0f;
            var gaps = 0;
            foreach (var s in Enumerable.Range(0, PackShape.Capacity).Where(s => !occupied.Contains(s)))
            {
                var (ex, ey) = PackShape.Slot(b, s);
                float vx = ex - x, vy = ey - y, d2 = vx * vx + vy * vy;
                px += vx / d2;
                py += vy / d2;
                gaps++;
            }

            var pull = (float)Math.Sqrt(px * px + py * py);
            if (gaps == 0 || pull < 1e-3f)
            {
                return Upright(b);
            }

            // gaps on both sides alike (the pack emptied evenly about the draw slot): toward one side, the pack's own
            if (Math.Abs(px) < 0.25f * pull)
            {
                px += (seed & 1) == 0 ? 0.6f * pull : -0.6f * pull;
                pull = (float)Math.Sqrt(px * px + py * py);
            }

            float ux = px / pull, uy = py / pull;
            var room = Wall(b, x, y, ux, uy);
            foreach (var o in kept)
            {
                var (ox, oy) = PackShape.Slot(b, o);
                room = Math.Min(room, Meets(ox - x, oy - y, ux, uy, 2f * PropLayout.Radius));
            }

            var lean = Math.Max(0f, room - Gap);
            return lean < Least ? Upright(b) : Leaning(b, PackShape.DrawSlot, ux * lean, uy * lean);
        }

        /// <summary>The one to be taken as the clips hold it in the pack: straight up in the draw slot, standing Raise proud.</summary>
        public static Standing Upright(PackShape.Box b)
        {
            var (x, y) = PackShape.Slot(b, PackShape.DrawSlot);
            return new Standing { Slot = PackShape.DrawSlot, Filter = new CigaretteArt.V3(x, y, PackShape.DrawTopZ(b)), Axis = new CigaretteArt.V3(0f, 0f, 1f) };
        }

        /// <summary>A cigarette of slot `slot` on the floor, its filter end moved (lx, ly) across from straight above its bottom.</summary>
        private static Standing Leaning(PackShape.Box b, int slot, float lx, float ly)
        {
            var (x, y) = PackShape.Slot(b, slot);
            var length = PackShape.CigaretteLength;
            var floor = b.Z1 - PackShape.Wall;
            var up = (float)Math.Sqrt(Math.Max(0f, length * length - lx * lx - ly * ly));
            var filter = new CigaretteArt.V3(x + lx, y + ly, floor - up);
            return new Standing { Slot = slot, Filter = filter, Axis = (new CigaretteArt.V3(x, y, floor) - filter) * (1f / length) };
        }

        /// <summary>The one to be taken on its way from its rest to the clip's pose (Cig.settle: 1 at rest, 0 the clip's), as the
        /// client draws it: the filter end straight between the two, the axis turned between them.</summary>
        public static Standing Between(Standing rest, Standing clip, float settle)
        {
            var w = Math.Max(0f, Math.Min(1f, settle));
            var axis = clip.Axis * (1f - w) + rest.Axis * w;
            return new Standing { Slot = rest.Slot, Filter = clip.Filter * (1f - w) + rest.Filter * w, Axis = axis * (1f / axis.Length) };
        }

        /// <summary>The others, standing or leaning (pack frame: bottom at the box's z1, filter end toward its z0), clear of the one to
        /// be taken wherever it is on its way from its rest (Taken) to the clip's pose (Upright).</summary>
        public static Standing[] Arrange(PackShape.Box b, int left, int seed = 0)
        {
            var kept = Kept(b, left);
            var occupied = new HashSet<int>(kept) { PackShape.DrawSlot };
            var r = PropLayout.Radius;
            var length = PackShape.CigaretteLength;
            var floor = b.Z1 - PackShape.Wall;
            var at = kept.Select(s => PackShape.Slot(b, s)).ToArray();
            var empty = Enumerable.Range(0, PackShape.Capacity).Where(s => !occupied.Contains(s)).Select(s => PackShape.Slot(b, s)).ToArray();

            // each leans toward the gaps near it (nearer gaps pull harder), as far as the first thing its filter end would meet
            var lean = new (float X, float Y)[kept.Length];
            for (var i = 0; i < kept.Length; i++)
            {
                var (x, y) = at[i];
                float px = 0f, py = 0f;
                foreach (var (ex, ey) in empty)
                {
                    float vx = ex - x, vy = ey - y, d2 = vx * vx + vy * vy;
                    if (d2 > 1e-10f)
                    {
                        px += vx / d2;
                        py += vy / d2;
                    }
                }

                var pull = (float)Math.Sqrt(px * px + py * py);
                if (empty.Length == 0 || pull < 1e-3f)
                {
                    continue;
                }

                float ux = px / pull, uy = py / pull;
                var room = Wall(b, x, y, ux, uy);
                // the draw slot's (straight up until it is taken) and every other standing one, as they stand
                foreach (var (ox, oy) in at.Where((_, j) => j != i).Append(PackShape.Slot(b, PackShape.DrawSlot)))
                {
                    room = Math.Min(room, Meets(ox - x, oy - y, ux, uy, 2f * r));
                }

                var s = Math.Max(0f, room - Gap);
                lean[i] = s < Least ? (0f, 0f) : (ux * s, uy * s);
            }

            // then nothing passes through anything along its length (two leaning into one gap, or across each other): each pair still
            // closer than two radii gives up a fifth of its lean until none is
            CigaretteArt.V3 Filter(int i, (float X, float Y) l)
            {
                var up = (float)Math.Sqrt(Math.Max(0f, length * length - l.X * l.X - l.Y * l.Y));
                return new CigaretteArt.V3(at[i].X + l.X, at[i].Y + l.Y, floor - up);
            }

            CigaretteArt.V3 Bottom(int i) => new CigaretteArt.V3(at[i].X, at[i].Y, floor);
            var (rest, clip) = (Taken(b, left, seed), Upright(b));
            var sweep = Enumerable.Range(0, 5).Select(k => Between(rest, clip, k / 4f)).ToArray();
            var apart = 2f * r + Gap * 0.5f;
            for (var pass = 0; pass < 40; pass++)
            {
                var moved = false;
                for (var i = 0; i < kept.Length; i++)
                {
                    if (lean[i].X == 0f && lean[i].Y == 0f)
                    {
                        continue;
                    }

                    var bad = sweep.Any(c => Segments(Filter(i, lean[i]), Bottom(i), c.Filter, c.Filter + c.Axis * length) < apart);
                    for (var j = 0; j < kept.Length && !bad; j++)
                    {
                        bad = j != i && Segments(Filter(i, lean[i]), Bottom(i), Filter(j, lean[j]), Bottom(j)) < apart;
                    }

                    if (bad)
                    {
                        lean[i] = Len(lean[i]) * 0.8f < Least ? (0f, 0f) : (lean[i].X * 0.8f, lean[i].Y * 0.8f);
                        moved = true;
                    }
                }

                if (!moved)
                {
                    break;
                }
            }

            var outList = new Standing[kept.Length];
            for (var i = 0; i < kept.Length; i++)
            {
                var (x, y) = at[i];
                var (lx, ly) = lean[i];
                var s2 = lx * lx + ly * ly;
                var up = (float)Math.Sqrt(Math.Max(0f, length * length - s2));
                var bottom = new CigaretteArt.V3(x, y, floor);
                var filter = new CigaretteArt.V3(x + lx, y + ly, floor - up);
                var axis = (bottom - filter) * (1f / length);
                outList[i] = new Standing { Slot = kept[i], Filter = filter, Axis = axis };
            }

            return outList;
        }

        private static float Len((float X, float Y) v) => (float)Math.Sqrt(v.X * v.X + v.Y * v.Y);

        private static float Dist((float X, float Y) a, (float X, float Y) b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>The closest two segments come (p0-p1, q0-q1).</summary>
        internal static float Segments(CigaretteArt.V3 p0, CigaretteArt.V3 p1, CigaretteArt.V3 q0, CigaretteArt.V3 q1)
        {
            var d1 = p1 - p0;
            var d2 = q1 - q0;
            var w = p0 - q0;
            float a = CigaretteArt.V3.Dot(d1, d1), e = CigaretteArt.V3.Dot(d2, d2), f = CigaretteArt.V3.Dot(d2, w);
            float s, t;
            if (a < 1e-12f && e < 1e-12f)
            {
                return (float)Math.Sqrt(CigaretteArt.V3.Dot(w, w));
            }

            if (a < 1e-12f)
            {
                s = 0f;
                t = Clamp(f / e);
            }
            else
            {
                var c = CigaretteArt.V3.Dot(d1, w);
                if (e < 1e-12f)
                {
                    t = 0f;
                    s = Clamp(-c / a);
                }
                else
                {
                    var bb = CigaretteArt.V3.Dot(d1, d2);
                    var den = a * e - bb * bb;
                    s = den > 1e-14f ? Clamp((bb * f - c * e) / den) : 0f;
                    t = (bb * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Clamp(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Clamp((bb - c) / a);
                    }
                }
            }

            var d = p0 + d1 * s - (q0 + d2 * t);
            return (float)Math.Sqrt(CigaretteArt.V3.Dot(d, d));
        }

        private static float Clamp(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        /// <summary>How far from (x, y) along (ux, uy) the middle line can go before the cigarette's side meets a wall.</summary>
        private static float Wall(PackShape.Box b, float x, float y, float ux, float uy)
        {
            var room = float.MaxValue;
            float x0 = b.X0 + Inner, x1 = b.X1 - Inner, y0 = b.Y0 + Inner, y1 = b.Y1 - Inner;
            if (ux > 1e-6f) room = Math.Min(room, (x1 - x) / ux);
            if (ux < -1e-6f) room = Math.Min(room, (x0 - x) / ux);
            if (uy > 1e-6f) room = Math.Min(room, (y1 - y) / uy);
            if (uy < -1e-6f) room = Math.Min(room, (y0 - y) / uy);
            return Math.Max(0f, room);
        }

        /// <summary>The distance along (ux, uy) at which a point starting at the origin comes within `reach` of (ox, oy); no limit if
        /// it never does.</summary>
        private static float Meets(float ox, float oy, float ux, float uy, float reach)
        {
            var along = ox * ux + oy * uy;
            if (along <= 0f)
            {
                return float.MaxValue;          // behind: moving away
            }

            var side2 = ox * ox + oy * oy - along * along;
            var h2 = reach * reach - side2;
            return h2 < 0f ? float.MaxValue : Math.Max(0f, along - (float)Math.Sqrt(h2));
        }
    }
}
