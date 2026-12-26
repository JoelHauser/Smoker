using System;
using System.Collections.Generic;
using System.Linq;

namespace Smoker.Client
{
    using Vec = CigaretteArt.V3;

    /// <summary>One kind of cigar box, as numbers: which cigar, how many across and deep, how thick the wood is, which finish. The
    /// box's size, its hinge, every cigar's place, the hands' points and its texture layout all follow from these, so another box is
    /// another entry in All (and its painted sheet, tools/art/cigar_art.py), not more code. No Unity calls.
    ///
    /// The box's frame: x across, y up from the bottom of the box, z from the front (-) to the back, where the lid hinges. The cigars
    /// lie along z, mouth end to the front (toward whoever holds the box), so one lifted out is already the right way round.</summary>
    internal sealed class CigarBoxDesign
    {
        public string Id, Name;

        /// <summary>What a variant's look.cigar calls it.</summary>
        public string Key;
        public SmokableProfile Cigar;
        public int Columns, Layers;

        /// <summary>The painter's finish: "paper" (cedar with printed paper edging, labels), "lacquer" (dark lacquered wood).</summary>
        public string Finish;

        public float Wall = 0.004f, Floor = 0.004f, LidThick = 0.004f, Bevel = 0.0006f;

        /// <summary>The lid's inner panel, which drops inside the rim as it shuts: how deep, and its gap to the walls.</summary>
        public float CleatDepth = 0.0016f, CleatGap = 0.0007f;
        public float SideGap = 0.0005f, EndGap = 0.0015f, TopGap = 0.0010f;

        /// <summary>How far the lid opens, and how far it must be open for a cigar to come out (84 clears the cigar itself; the rest is for the fingers).</summary>
        public float LidOpen = 105f, LidClear = 90f;

        /// <summary>As far as any lid goes.</summary>
        public const float LidLimit = 115f;

        public static readonly CigarBoxDesign Gavan = new CigarBoxDesign
        {
            Id = "gavan", Key = "robusto", Name = "Gavan Robusto, box of 10", Cigar = SmokableProfile.Robusto, Columns = 5, Layers = 2, Finish = "paper",
        };

        public static readonly CigarBoxDesign Dozor = new CigarBoxDesign
        {
            Id = "dozor", Key = "panetela", Name = "Dozor travel case, 5 panetelas", Cigar = SmokableProfile.Panetela, Columns = 5, Layers = 1, Finish = "lacquer",
            Wall = 0.003f, Floor = 0.0026f, LidThick = 0.0032f, Bevel = 0.0010f,
        };

        /// <summary>The Gavan's cigars in a box wider than it is deep, the lid hinged along its long side.</summary>
        public static readonly CigarBoxDesign Port = new CigarBoxDesign
        {
            Id = "port", Key = "robusto_wide", Name = "Gavan Robusto, wide box of 20", Cigar = SmokableProfile.Robusto, Columns = 10, Layers = 2, Finish = "paper",
        };

        public static readonly CigarBoxDesign[] All = { Gavan, Dozor, Port };

        /// <summary>The box a variant's look.cigar names, or null: no such box, or cigarettes.</summary>
        public static CigarBoxDesign For(string cigar) => All.FirstOrDefault(d => string.Equals(d.Key, cigar, StringComparison.OrdinalIgnoreCase));

        // --- sizes -----------------------------------------------------------------------------------------------------
        public int Capacity => Columns * Layers;

        /// <summary>How many a box shows for a pack with this many left: one fewer each smoke, and a new box once it is empty (a pack that
        /// stands for cigars can hold more than a box does).</summary>
        public int Shown(int packLeft) => packLeft <= 0 ? 0 : (packLeft - 1) % Capacity + 1;

        /// <summary>The slot the next one is taken from with `left` in it: the middle of the top layer (of an even one, the left of its two), or of the lowest once only that is
        /// left (cigar.py light_up reaches into these two).</summary>
        public int TakenAt(int left) => (left > Capacity - Columns ? Capacity - Columns : 0) + (Columns - 1) / 2;

        /// <summary>The other slots, the ones kept longest first: the lowest layer, and in a layer the ones furthest from the hand.</summary>
        public int[] KeepOrder(int taken) =>
            Enumerable.Range(0, Capacity).Where(i => i != taken && i / Columns <= taken / Columns)
                .OrderBy(i => i / Columns).ThenByDescending(i => Math.Abs(i % Columns - taken % Columns)).ThenBy(i => i).ToArray();
        private float Reach => CigarShape.Reach(Cigar);
        public float Pitch => 2f * Reach + SideGap;
        public float InnerWidth => Columns * Pitch + SideGap;
        public float InnerLength => Cigar.Length + 2f * EndGap;
        public float Width => InnerWidth + 2f * Wall;
        public float Length => InnerLength + 2f * Wall;

        /// <summary>The body's height, up to the rim the lid lies on; and the shut box's.</summary>
        public float BodyHeight => Floor + Layers * 2f * Reach + TopGap + CleatDepth;
        public float Height => BodyHeight + LidThick;

        /// <summary>The line the lid turns about (along x): the back edge of the rim. Positive degrees about +X open it.</summary>
        public Vec Hinge => new Vec(0f, BodyHeight, Length * 0.5f);

        /// <summary>Where a cigar's mouth end is as it lies in the box. Slot 0 is the bottom layer's leftmost.</summary>
        public Vec Slot(int slot)
        {
            if (slot < 0 || slot >= Capacity)
            {
                throw new ArgumentOutOfRangeException(nameof(slot));
            }

            var column = slot % Columns;
            var layer = slot / Columns;
            return new Vec((column - (Columns - 1) * 0.5f) * Pitch, Floor + Reach * (2 * layer + 1), -Cigar.Length * 0.5f);
        }

        /// <summary>Each lies turned a little its own way about its axis (deg), as if put in by hand.</summary>
        public static float Roll(int slot) => ((slot * 73 + 29) % 17 - 8) * 1.1f;

        /// <summary>A cigar on its way out, t 0 (lying in its slot) to 1 (held clear above the box): the mouth end's place and how far
        /// that end is tipped up (deg about +X). Straight up until it is over the rim, then toward the smoker.</summary>
        public (Vec At, float Tip) Extract(int slot, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            var from = Slot(slot);
            var over = BodyHeight + Reach + 0.004f - from.Y;
            var lift = Ease(Math.Min(1f, t / 0.6f));
            var away = Ease(Math.Max(0f, (t - 0.6f) / 0.4f));
            // tipped up about its foot, which stays over the rim: the mouth end rises by the length times the tip
            var tip = 24f * away;
            var rise = (float)Math.Sin(tip * Math.PI / 180.0) * Cigar.Length;
            return (new Vec(from.X * (1f - 0.5f * away), from.Y + over * lift + rise + 0.012f * away, from.Z - 0.035f * away), tip);
        }

        private static float Ease(float t) => t * t * (3f - 2f * t);

        // --- where the hands go ------------------------------------------------------------------------------------------
        /// <summary>Named places in the box's frame, for the hands and the (later) clips. LidTab moves with the lid.</summary>
        public IEnumerable<(string Name, Vec At, bool OnLid)> Points()
        {
            yield return ("LeftGrip", new Vec(-Width * 0.5f, BodyHeight * 0.35f, Length * 0.02f), false);        // the palm along the left side, fingers under
            yield return ("LeftThumb", new Vec(-Width * 0.5f + Wall * 0.5f, BodyHeight, -Length * 0.18f), false); // on the rim, clear of the lid
            yield return ("RightRest", new Vec(Width * 0.5f, BodyHeight * 0.6f, -Length * 0.25f), false);         // steadying it
            yield return ("LidTab", new Vec(0f, BodyHeight + LidThick * 0.3f, -Length * 0.5f), true);             // the thumb lifts the lid here
            yield return ("Reach", new Vec(0f, BodyHeight + 0.045f, -Length * 0.15f), false);                     // the hand above, before it takes one
            yield return ("Present", new Vec(0f, BodyHeight + 0.075f, -Length * 0.5f - 0.035f), false);           // a cigar held out of the box
        }

        // --- the texture sheet -----------------------------------------------------------------------------------------------
        public const int SheetSize = 2048;
        private const float Gutter = 6f / SheetSize;

        /// <summary>One flat side of the box on the sheet: its size (m), the outward normal and which way is up on it, a point at its
        /// middle, and its rectangle (u, v, width, height; v up).</summary>
        public sealed class Side
        {
            public string Name;
            public float Width, Height, Detail;
            public Vec Middle, Normal, Up;
            public float[] Rect;

            /// <summary>Right on the picture as seen from outside (Unity's left-handed axes).</summary>
            public Vec Right => Vec.Cross(Normal, Up);

            public (float U, float V) At(Vec p)
            {
                var d = p - Middle;
                return (Rect[0] + Rect[2] * (0.5f + Vec.Dot(d, Right) / Width), Rect[1] + Rect[3] * (0.5f + Vec.Dot(d, Up) / Height));
            }
        }

        private Dictionary<string, Side> _sides;

        /// <summary>Every side by name. The lid's are in the shut box's frame, like the body's.</summary>
        public IReadOnlyDictionary<string, Side> Sides => _sides ??= Lay();

        private Dictionary<string, Side> Lay()
        {
            float w = Width, l = Length, h = BodyHeight, t = LidThick, iw = InnerWidth, il = InnerLength, ih = BodyHeight - Floor;
            Vec x = new Vec(1f, 0f, 0f), y = new Vec(0f, 1f, 0f), z = new Vec(0f, 0f, 1f);
            Vec left = x * -1f, down = y * -1f, front = z * -1f;
            Side S(string name, float width, float height, float detail, Vec middle, Vec normal, Vec up) =>
                new Side { Name = name, Width = width, Height = height, Detail = detail, Middle = middle, Normal = normal, Up = up };

            var sides = new[]
            {
                S("LidTop", w, l, 1f, new Vec(0f, h + t, 0f), y, z),
                // seen with the lid up: its picture stands on the hinge
                S("LidInside", w, l, 0.8f, new Vec(0f, h, 0f), down, front),
                S("LidFront", w, t, 1f, new Vec(0f, h + t * 0.5f, -l * 0.5f), front, y),
                S("LidBack", w, t, 1f, new Vec(0f, h + t * 0.5f, l * 0.5f), z, y),
                S("LidLeft", l, t, 1f, new Vec(-w * 0.5f, h + t * 0.5f, 0f), left, y),
                S("LidRight", l, t, 1f, new Vec(w * 0.5f, h + t * 0.5f, 0f), x, y),
                S("Front", w, h, 1f, new Vec(0f, h * 0.5f, -l * 0.5f), front, y),
                S("Back", w, h, 0.8f, new Vec(0f, h * 0.5f, l * 0.5f), z, y),
                S("Left", l, h, 1f, new Vec(-w * 0.5f, h * 0.5f, 0f), left, y),
                S("Right", l, h, 1f, new Vec(w * 0.5f, h * 0.5f, 0f), x, y),
                S("Bottom", w, l, 0.5f, new Vec(0f, 0f, 0f), down, z),
                S("Rim", w, l, 0.6f, new Vec(0f, h, 0f), y, z),
                S("Floor", iw, il, 0.6f, new Vec(0f, Floor, 0f), y, z),
                S("InFront", iw, ih, 0.6f, new Vec(0f, Floor + ih * 0.5f, -il * 0.5f), z, y),
                S("InBack", iw, ih, 0.6f, new Vec(0f, Floor + ih * 0.5f, il * 0.5f), front, y),
                S("InLeft", il, ih, 0.6f, new Vec(-iw * 0.5f, Floor + ih * 0.5f, 0f), x, y),
                S("InRight", il, ih, 0.6f, new Vec(iw * 0.5f, Floor + ih * 0.5f, 0f), left, y),
                S("Hinge", w, 0.006f, 0.6f, new Vec(0f, h, l * 0.5f), z, y),
                S("Metal", 0.016f, 0.016f, 1f, new Vec(0f, h, -l * 0.5f), front, y),
            };

            // as many pixels per metre as fit: rows of falling height, the density found by halving
            float lo = 0f, hi = 40f;
            for (var i = 0; i < 40; i++)
            {
                var mid = (lo + hi) * 0.5f;
                if (Pack(sides, mid))
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            Pack(sides, lo);
            return sides.ToDictionary(s => s.Name);
        }

        /// <summary>Lays the sides on the sheet, the tallest first, each as low (then as far left) as it goes on what is there already:
        /// `line` is the height reached along the bottom, as steps. False when they don't fit.</summary>
        private static bool Pack(Side[] sides, float perMetre)
        {
            var line = new List<(float U, float V)> { (Gutter, Gutter) };
            foreach (var s in sides.OrderByDescending(s => s.Height * s.Detail).ThenBy(s => s.Name, StringComparer.Ordinal))
            {
                float w = s.Width * s.Detail * perMetre, h = s.Height * s.Detail * perMetre;
                float bestU = 0f, bestV = float.MaxValue;
                foreach (var (u, _) in line)
                {
                    if (u + w + Gutter > 1f)
                    {
                        continue;
                    }

                    // the highest step under it
                    var v = 0f;
                    for (var i = 0; i < line.Count; i++)
                    {
                        var end = i + 1 < line.Count ? line[i + 1].U : 1f;
                        if (line[i].U < u + w + Gutter && end > u)
                        {
                            v = Math.Max(v, line[i].V);
                        }
                    }

                    if (v < bestV - 1e-6f)
                    {
                        (bestU, bestV) = (u, v);
                    }
                }

                if (bestV + h + Gutter > 1f)
                {
                    return false;
                }

                s.Rect = new[] { bestU, bestV, w, h };
                var right = bestU + w + Gutter;
                var after = line.Last(p => p.U <= right).V;
                line.RemoveAll(p => p.U >= bestU && p.U <= right);
                line.Add((bestU, bestV + h + Gutter));
                line.Add((right, after));
                line.Sort((x, y) => x.U.CompareTo(y.U));
            }

            return true;
        }
    }
}
