using System;

namespace Smoker.Client
{
    /// <summary>The single-cigarette item's model (a variant's cigaretteItem): its inventory icon, inspect view and loot in the
    /// world. The item is a clone of the base pack, so its model is the pack's pooled model with the pack's own game material;
    /// PackArt swaps the box mesh for this cigarette and the texture for this atlas through a property block, the same way
    /// the faces layout works. One mesh and one texture keep it on the material the game already renders in icons, inspect
    /// and raids. The parts and their lengths are the smoked cigarette's (CigaretteLook.BuildCigarette), so a variant's
    /// paper, tipping, filter end and band look the same in the inventory as in the hands.
    ///
    /// Atlas (512 px, v up): paper 0..256 x 0..512 (256 x 512, as the paper texture), tipping 256..512 x 256..512,
    /// filter end 256..512 x 0..64 (side in its u 0..0.75, end face in u 0.75..1), band 256..512 x 64..96 (one colour),
    /// tobacco 256..320 x 96..160 (the unlit end). Plain arrays, no Unity types (tests build it outside the game).</summary>
    internal static class CigaretteItemArt
    {
        public const int Size = 512;

        public static readonly int[] PaperRect = { 0, 0, 256, 512 };
        public static readonly int[] FilterRect = { 256, 256, 256, 256 };
        public static readonly int[] EndRect = { 256, 0, 256, 64 };
        public static readonly int[] BandRect = { 256, 64, 256, 32 };
        public static readonly int[] TobaccoRect = { 256, 96, 64, 64 };

        // along the cigarette from the mouth end, metres (CigaretteLook.BuildCigarette)
        public const float EndLength = 0.004f, FilterLength = 0.023f, BandLength = 0.0012f, PaperLength = 0.049f, Radius = 0.0039f;
        public const float Length = EndLength + FilterLength + BandLength + PaperLength;

        private const int Sides = 24;

        /// <summary>The cigarette atlas. alpha: the pack shader's gloss (paper is matte: about 0.08).</summary>
        public static CigaretteArt.Image Atlas(CigaretteArt.Image paper, CigaretteArt.Image filter, CigaretteArt.Image end, float[] band,
                                               CigaretteArt.Image tobacco, float gloss)
        {
            var img = new CigaretteArt.Image(Size, Size);
            Blit(paper, img, PaperRect);
            Blit(filter, img, FilterRect);
            Blit(end, img, EndRect);
            Blit(tobacco, img, TobaccoRect);
            for (var y = BandRect[1]; y < BandRect[1] + BandRect[3]; y++)
            {
                for (var x = BandRect[0]; x < BandRect[0] + BandRect[2]; x++)
                {
                    img.Set(x, y, band[0], band[1], band[2]);
                }
            }

            var a = (byte)(Math.Max(0f, Math.Min(1f, gloss)) * 255f + 0.5f);
            for (var i = 3; i < img.Rgba.Length; i += 4)
            {
                img.Rgba[i] = a;
            }

            return img;
        }

        /// <summary>Resamples src into the rect (box filter over the source texels each target texel covers).</summary>
        public static void Blit(CigaretteArt.Image src, CigaretteArt.Image dst, int[] rect)
        {
            int rx = rect[0], ry = rect[1], rw = rect[2], rh = rect[3];
            for (var y = 0; y < rh; y++)
            {
                var sy0 = y * src.Height / rh;
                var sy1 = Math.Max(sy0 + 1, (y + 1) * src.Height / rh);
                for (var x = 0; x < rw; x++)
                {
                    var sx0 = x * src.Width / rw;
                    var sx1 = Math.Max(sx0 + 1, (x + 1) * src.Width / rw);
                    int r = 0, g = 0, b = 0, n = 0;
                    for (var sy = sy0; sy < sy1 && sy < src.Height; sy++)
                    {
                        for (var sx = sx0; sx < sx1 && sx < src.Width; sx++)
                        {
                            var i = (sy * src.Width + sx) * 4;
                            r += src.Rgba[i];
                            g += src.Rgba[i + 1];
                            b += src.Rgba[i + 2];
                            n++;
                        }
                    }

                    var o = ((ry + y) * dst.Width + rx + x) * 4;
                    n = Math.Max(1, n);
                    dst.Rgba[o] = (byte)(r / n);
                    dst.Rgba[o + 1] = (byte)(g / n);
                    dst.Rgba[o + 2] = (byte)(b / n);
                    dst.Rgba[o + 3] = 255;
                }
            }
        }

        /// <summary>The cigarette lying along z (mouth end toward -z), centred on (cx, cz), resting on y = y0: where the pack
        /// box it replaces lies, so the item sits on the ground the same way.</summary>
        public static CigaretteArt.Mesh Model(float cx, float y0, float cz)
        {
            var m = new CigaretteArt.Mesh();
            var axisY = y0 + Radius;
            var z = cz - Length / 2f;
            float U(float px) => px / Size;

            // filter end side: the end texture's u 0..0.75; v 0 at the lips
            Section(m, cx, axisY, z, z + EndLength, U(EndRect[0]), U(EndRect[0] + EndRect[2] * 0.75f), U(EndRect[1]), U(EndRect[1] + EndRect[3]));
            Cap(m, cx, axisY, z, -1f, U(EndRect[0] + EndRect[2] * 0.875f), U(EndRect[1] + EndRect[3] * 0.5f), U(EndRect[2] * 0.125f) * 0.95f);
            z += EndLength;
            Section(m, cx, axisY, z, z + FilterLength, U(FilterRect[0]), U(FilterRect[0] + FilterRect[2]), U(FilterRect[1]), U(FilterRect[1] + FilterRect[3]));
            z += FilterLength;
            var bandV = U(BandRect[1] + BandRect[3] * 0.5f);
            Section(m, cx, axisY, z, z + BandLength, U(BandRect[0] + 4), U(BandRect[0] + BandRect[2] - 4), bandV, bandV);
            z += BandLength;
            Section(m, cx, axisY, z, z + PaperLength, U(PaperRect[0]), U(PaperRect[0] + PaperRect[2]), U(PaperRect[1]), U(PaperRect[1] + PaperRect[3]));
            z += PaperLength;
            Cap(m, cx, axisY, z, 1f, U(TobaccoRect[0] + TobaccoRect[2] * 0.5f), U(TobaccoRect[1] + TobaccoRect[3] * 0.5f), U(TobaccoRect[2] * 0.5f) * 0.9f);
            return m;
        }

        private static void Section(CigaretteArt.Mesh m, float cx, float cy, float z0, float z1, float u0, float u1, float v0, float v1)
        {
            var ring0 = new int[Sides + 1];
            var ring1 = new int[Sides + 1];
            for (var j = 0; j <= Sides; j++)
            {
                var a = j / (float)Sides;
                var ang = a * 2.0 * Math.PI;
                var n = new CigaretteArt.V3((float)Math.Cos(ang), (float)Math.Sin(ang), 0f);
                var u = u0 + (u1 - u0) * a;
                ring0[j] = m.Add(new CigaretteArt.V3(cx + n.X * Radius, cy + n.Y * Radius, z0), n, u, v0);
                ring1[j] = m.Add(new CigaretteArt.V3(cx + n.X * Radius, cy + n.Y * Radius, z1), n, u, v1);
            }

            for (var j = 0; j < Sides; j++)
            {
                var mid = (j + 0.5) / Sides * 2.0 * Math.PI;
                m.Quad(ring0[j], ring0[j + 1], ring1[j + 1], ring1[j], new CigaretteArt.V3((float)Math.Cos(mid), (float)Math.Sin(mid), 0f));
            }
        }

        private static void Cap(CigaretteArt.Mesh m, float cx, float cy, float z, float facing, float cu, float cv, float uvRadius)
        {
            var n = new CigaretteArt.V3(0f, 0f, facing);
            var centre = m.Add(new CigaretteArt.V3(cx, cy, z), n, cu, cv);
            var rim = new int[Sides + 1];
            for (var j = 0; j <= Sides; j++)
            {
                var ang = j / (float)Sides * 2.0 * Math.PI;
                var c = (float)Math.Cos(ang);
                var s = (float)Math.Sin(ang);
                rim[j] = m.Add(new CigaretteArt.V3(cx + c * Radius, cy + s * Radius, z), n, cu + c * uvRadius, cv + s * uvRadius);
            }

            for (var j = 0; j < Sides; j++)
            {
                m.Tri(centre, rim[j], rim[j + 1], n);
            }
        }
    }
}
