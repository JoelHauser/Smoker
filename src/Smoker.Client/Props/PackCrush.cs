using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>The empty pack crumpled in the fist (the last cigarette's start, pack.py's "last"): the pack's own body and lid,
    /// finely cut (Fine) and bent by one field of position (Crushed), so its artwork, UVs and materials go with it and the pieces
    /// that meet (panel to panel, body to lid) stay closed. Not a scale: the side panels fold in at the middle of their depth, the
    /// front and back bow out, the card creases along a few sharp folds, the length shortens a little and bends, and the lid end
    /// is pinched hardest. Strongest where the fist closes (a band below the middle), so the crushed shape is the fist's. Pure, for
    /// tests and for tools/clips (pack.py mirrors Crushed to fit the fingers on it).
    ///
    /// Pack frame (PackShape): x across, y front (Y0) to back, z along with the lid end at -z.</summary>
    internal static class PackCrush
    {
        /// <summary>How many times each triangle is cut in four: outer walls (what is seen) and the card inside (seen only while
        /// the lid is open).</summary>
        public const int OuterLevels = 4, CardLevels = 2;

        // --- the field (fractions of the half sizes unless named) ---------------------------------------------------------------
        // 2026-12-03 (Joel's photos of a crushed pack): not smaller all over. Under the fist the front is driven in to the back and the sides come
        // in; the mouth, the open lid and the bottom edge keep their size and the card between buckles in a few big flat folds.
        public const float Across = 0.50f;         // the width taken in where the fist closes
        public const float Sides = 0.20f;          // the side panels' fold in, at the middle of their depth
        public const float Bow = 0.06f;            // front and back bow out where the sides fold
        public const float Deep = 0.54f;           // the depth taken in, all of it from the front: the back stays on the palm
        public const float Shorter = 0.08f;        // the length
        public const float TowardThumb = 0.16f;    // the fingers' side goes in further than the thumb's
        public const float BendDegrees = 12f;      // end to end, about x
        public const float TwistDegrees = 8f;      // end to end, about the long axis (the fist wrings it)
        public const float Lean = 0.14f;           // one side goes in further than the other (no fist is even)
        public const float Slide = 0.012f;         // m the pack goes down into the fist as it starts to close
        public const float GripAt = 0.44f, GripWidth = 0.80f;       // the fist's band along z (-1 the lid end, 1 the bottom)
        public const float CreaseDepth = 0.0060f;  // m, the deepest fold
        public const float FoldRoom = 0.012f;      // m from the axis inside which the folds fade: the thin pack's two sides don't fold through each other
        public const int Creases = 5;
        public const float CardIn = 0.75f;

        private static float Fist(float w) => (float)Math.Exp(-Sq(Sq((w - GripAt) / GripWidth)));

        /// <summary>Where point p (pack frame) is with the pack crushed by c (0 whole, 1 crumpled in the fist). seed: which creases
        /// (a pack's own, so its copy in the world matches the one in the hand).</summary>
        public static CigaretteArt.V3 Crushed(CigaretteArt.V3 p, float c, PackShape.Box b, int seed)
        {
            if (!(c > 0f))
            {
                return p;
            }

            c = Math.Min(c, 1f);
            float cx = (b.X0 + b.X1) * 0.5f, cy = (b.Y0 + b.Y1) * 0.5f, cz = (b.Z0 + b.Z1) * 0.5f;
            float hw = b.Width * 0.5f, hd = b.Depth * 0.5f, hh = b.Height * 0.5f;
            float u = (p.X - cx) / hw, v = (p.Y - cy) / hd, w = (p.Z - cz) / hh;

            var g = Fist(w);
            // ease the crush in the way card gives: little at first, then it goes
            var k = c * c * (3f - 2f * c);
            // (the open lid stands outside the box: it goes with the mouth's edge, the fist doesn't bend it)
            float ui = Math.Max(-1f, Math.Min(1f, u)), vi = Math.Max(-1f, Math.Min(1f, v));
            var x = u * (1f - k * Across * g) - k * Lean * g * (1f - vi * vi) * (ui + 1f) * 0.5f;
            x -= k * TowardThumb * g;
            x -= Math.Sign(u) * k * Sides * (1f - vi * vi) * Sq(ui) * g;
            var y = v + (1f - vi) * k * Deep * g + Math.Sign(v) * k * Bow * (1f - ui * ui) * Sq(vi) * g;
            var z = w * (1f - k * Shorter);

            var out_ = new CigaretteArt.V3(cx + x * hw, cy + y * hd, cz + z * hh + Slide * Smooth(c / 0.4f));

            // the folds: sharp ridges (triangle waves) across the card in a few directions, pressed toward the pack's axis
            var crease = 0f;
            foreach (var f in Folds(seed))
            {
                crease += f.Amp * Tri((p.X * f.X + p.Y * f.Y + p.Z * f.Z) * f.Freq + f.Phase);
            }

            var depth = k * CreaseDepth * (0.12f + g) * crease / Creases * 2.2f;
            // (the folds go along the length a little too: card crumples, it doesn't only dent)
            out_ = out_ + new CigaretteArt.V3(0f, 0f, 0.35f * depth * Tri(p.X * 31f + p.Y * 17f + 0.3f));
            var rx = out_.X - cx;
            var ry = (out_.Y - cy) * 1.6f;               // (the thin way the folds go in more)
            var rl = (float)Math.Sqrt(rx * rx + ry * ry);
            if (rl > 1e-5f)
            {
                depth *= Math.Min(1f, rl / FoldRoom);
                out_ = out_ + new CigaretteArt.V3(-rx / rl, -ry / rl * 0.7f, 0f) * depth;
            }

            // wrung about its length through the fist, then bent end to end about x
            var tw = k * TwistDegrees * (float)(Math.PI / 180.0) * (w - GripAt) * 0.5f;
            float tx = out_.X - cx, ty = out_.Y - cy, ct = (float)Math.Cos(tw), st = (float)Math.Sin(tw);
            out_ = new CigaretteArt.V3(cx + tx * ct - ty * st, cy + tx * st + ty * ct, out_.Z);
            var a = k * BendDegrees * (float)(Math.PI / 180.0) * (w - GripAt) * 0.5f;
            float dz = out_.Z - (cz + GripAt * hh), dy = out_.Y - cy;
            float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
            return new CigaretteArt.V3(out_.X, cy + dy * ca - dz * sa, cz + GripAt * hh + dy * sa + dz * ca);
        }

        /// <summary>Where a point of the card inside starts from as the pack crushes: drawn in toward the axis, so the folds never push
        /// it out through the printed walls (it came up to 0.85 mm through them).</summary>
        public static CigaretteArt.V3 Card(CigaretteArt.V3 p, float c, PackShape.Box b)
        {
            float cx = (b.X0 + b.X1) * 0.5f, cy = (b.Y0 + b.Y1) * 0.5f;
            var k = 1f - CardIn * Smooth(c / 0.5f) * Fist((p.Z - (b.Z0 + b.Z1) * 0.5f) / (b.Height * 0.5f));
            return new CigaretteArt.V3(cx + (p.X - cx) * k, cy + (p.Y - cy) * k, p.Z);
        }

        private struct Fold
        {
            public float X, Y, Z, Freq, Phase, Amp;
        }

        private static int _foldsOf = int.MinValue;
        private static Fold[] _folds;

        /// <summary>The pack's folds: directions (unit), how close together (per metre: 3-5 cm apart), where, how deep. The last
        /// pack's are kept (the field is asked for every vertex of every frame of the crush).</summary>
        private static Fold[] Folds(int seed)
        {
            if (_folds != null && _foldsOf == seed)
            {
                return _folds;
            }

            var rng = new Rng(seed);
            var folds = new Fold[Creases];
            for (var i = 0; i < Creases; i++)
            {
                var nx = rng.Next() * 2f - 1f;
                var ny = (rng.Next() * 2f - 1f) * 0.6f;
                var nz = rng.Next() * 2f - 1f;
                var nl = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-6f;
                folds[i] = new Fold { X = nx / nl, Y = ny / nl, Z = nz / nl, Freq = 12f + 18f * rng.Next(), Phase = rng.Next(), Amp = 0.4f + 0.6f * rng.Next() };
            }

            (_folds, _foldsOf) = (folds, seed);
            return folds;
        }

        /// <summary>A mesh with every triangle cut in four `levels` times (positions, normals and UVs straight between the corners:
        /// the pack's faces are flat with linear UVs, so the cut changes nothing until it is bent). Equal points are one vertex
        /// again, per submesh. levels per submesh (the last given applies to the rest).</summary>
        public static CigaretteArt.Mesh Fine(CigaretteArt.Mesh m, params int[] levels)
        {
            var o = new CigaretteArt.Mesh();
            for (var s = 0; s < m.Submeshes.Count; s++)
            {
                if (s > 0)
                {
                    o.NextSubmesh();
                }

                var lv = levels.Length == 0 ? 0 : levels[Math.Min(s, levels.Length - 1)];
                var seen = new Dictionary<(int, int, int, int, int, int, int, int), int>();
                int Put(Vert x)
                {
                    var key = (Q(x.P.X), Q(x.P.Y), Q(x.P.Z), Q(x.N.X * 0.01f), Q(x.N.Y * 0.01f), Q(x.N.Z * 0.01f), Q(x.U * 0.01f), Q(x.V * 0.01f));
                    if (!seen.TryGetValue(key, out var i))
                    {
                        i = o.Add(x.P, x.N, x.U, x.V);
                        seen[key] = i;
                    }

                    return i;
                }

                var tris = m.Submeshes[s];
                for (var t = 0; t + 2 < tris.Count; t += 3)
                {
                    Split(Get(m, tris[t]), Get(m, tris[t + 1]), Get(m, tris[t + 2]), lv, (a, b, c) =>
                    {
                        var list = o.Submeshes[o.Submesh];
                        list.Add(Put(a));
                        list.Add(Put(b));
                        list.Add(Put(c));
                    });
                }
            }

            return o;
        }

        private struct Vert
        {
            public CigaretteArt.V3 P, N;
            public float U, V;
        }

        private static Vert Get(CigaretteArt.Mesh m, int i) =>
            new Vert { P = m.At(i), N = m.NormalAt(i), U = m.Uvs[i * 2], V = m.Uvs[i * 2 + 1] };

        private static Vert Mid(Vert a, Vert b) => new Vert
        {
            P = (a.P + b.P) * 0.5f, N = (a.N + b.N) * 0.5f, U = (a.U + b.U) * 0.5f, V = (a.V + b.V) * 0.5f,
        };

        /// <summary>The winding is kept: each child turns as its parent did.</summary>
        private static void Split(Vert a, Vert b, Vert c, int level, Action<Vert, Vert, Vert> emit)
        {
            if (level <= 0)
            {
                emit(a, b, c);
                return;
            }

            Vert ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            Split(a, ab, ca, level - 1, emit);
            Split(ab, b, bc, level - 1, emit);
            Split(ca, bc, c, level - 1, emit);
            Split(ab, bc, ca, level - 1, emit);
        }

        /// <summary>Tenths of a millimetre (UVs and normals scaled to the same steps by the caller).</summary>
        private static int Q(float x) => (int)Math.Round(x * 10000f);

        private static float Sq(float x) => x * x;

        private static float Smooth(float x)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return x * x * (3f - 2f * x);
        }

        /// <summary>A triangle wave in [-1, 1] with period 1: sharp at its peaks, as a fold is.</summary>
        private static float Tri(float s)
        {
            var f = s - (float)Math.Floor(s);
            return 4f * Math.Abs(f - 0.5f) - 1f;
        }

        /// <summary>A small fixed generator (xorshift), the same on every machine and in the clips' mirror.</summary>
        private struct Rng
        {
            private uint _s;

            public Rng(int seed) => _s = (uint)seed * 2654435761u ^ 0x9E3779B9u | 1u;

            public float Next()
            {
                _s ^= _s << 13;
                _s ^= _s >> 17;
                _s ^= _s << 5;
                return (_s & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
