using System;

namespace Smoker.Client
{
    /// <summary>Smoker's own UV layout for a cigarette pack ("faces", look.packLayout): the six faces of the pack box as a net
    /// on one square texture, each face in its real proportions and orientation, so a variant's artwork gets ~350 x 540 px
    /// for the front instead of the ~76 x 118 px the vanilla packs' faces cover in the shared 2048 px scrap_d atlas.
    ///
    /// The vanilla pack model (all four packs: the same 24-vertex box, only the UVs differ) spans x +-30.3 mm (width), y
    /// 0..27.3 mm (thickness; it lies on y = 0) and z +-47.4 mm (height), the lid at -z. Every face here is drawn as seen
    /// from outside the pack with the lid up, so text painted upright on the template reads upright on the pack:
    ///
    ///          [ Top ]                       Top: the lid end (-z), front edge at its bottom
    ///   [ -X ][ Front ][ +X ][ Back ]        Front: -y (the icon's and inspect view's face), Back: +y (up when the
    ///          [Bottom]                      pack lies on the ground). Sides: -x left of the front, +x right of it
    ///                                        (Face.PlusX / MinusX name the template slots, left and right, from before)
    ///
    /// Texture v runs up (Unity), so the template image's top row is v = 1. Plain arrays, no Unity types: the art tool
    /// writes the same table to pack_layout.json for tools/art/packtemplates.py.</summary>
    internal static class PackLayout
    {
        public const int TextureSize = 1024;            // the template's size (art may be any size with the same aspect)
        public const float MarginPx = 12f, GutterPx = 10f;

        // the vanilla box (metres), from the game's meshes; the client takes the real bounds from the mesh it replaces
        public const float HalfWidth = 0.0303f, Thickness = 0.0273f, HalfHeight = 0.0474f;

        public enum Face { Front, Back, PlusX, MinusX, Top, Bottom }

        public static readonly Face[] Faces = { Face.Front, Face.Back, Face.PlusX, Face.MinusX, Face.Top, Face.Bottom };

        /// <summary>A face's rectangle in UV (0..1, v up): its lower left corner and size.</summary>
        public struct Rect
        {
            public float U, V, W, H;

            public Rect(float u, float v, float w, float h)
            {
                U = u;
                V = v;
                W = w;
                H = h;
            }
        }

        /// <summary>A face of a box: its outward normal, the direction drawn as "right" and "up" on the template, and its
        /// size along those (metres).</summary>
        public struct FaceFrame
        {
            public CigaretteArt.V3 Normal, Right, Up, Centre;
            public float Width, Height;
        }

        /// <summary>Each face's frame for a box of the given size (x +-hw, y 0..t, z +-hh, lid at -z). The game's front
        /// is the -y face: the inventory icon and inspect camera look at it, and the vanilla packs' lid and base print
        /// read upright from it (the Apollo lid, the Malboro base). The first layout put the front on +y, so a variant's
        /// back showed in its icon (Joel, 2026-11-26): the net is the same, turned 180 degrees about the pack's long axis.</summary>
        public static FaceFrame Frame(Face f, float hw = HalfWidth, float t = Thickness, float hh = HalfHeight)
        {
            var fr = FrameUpY(f, hw, t, hh);
            CigaretteArt.V3 Turn(CigaretteArt.V3 d) => new CigaretteArt.V3(-d.X, -d.Y, d.Z);
            return new FaceFrame
            {
                Normal = Turn(fr.Normal), Right = Turn(fr.Right), Up = Turn(fr.Up),
                Centre = new CigaretteArt.V3(-fr.Centre.X, t - fr.Centre.Y, fr.Centre.Z), Width = fr.Width, Height = fr.Height,
            };
        }

        private static FaceFrame FrameUpY(Face f, float hw, float t, float hh)
        {
            CigaretteArt.V3 V(float x, float y, float z) => new CigaretteArt.V3(x, y, z);
            var lid = V(0f, 0f, -1f);
            switch (f)
            {
                case Face.Front:
                    return new FaceFrame { Normal = V(0f, 1f, 0f), Right = V(-1f, 0f, 0f), Up = lid, Centre = V(0f, t, 0f), Width = 2f * hw, Height = 2f * hh };
                case Face.Back:
                    return new FaceFrame { Normal = V(0f, -1f, 0f), Right = V(1f, 0f, 0f), Up = lid, Centre = V(0f, 0f, 0f), Width = 2f * hw, Height = 2f * hh };
                case Face.PlusX:
                    return new FaceFrame { Normal = V(1f, 0f, 0f), Right = V(0f, 1f, 0f), Up = lid, Centre = V(hw, t / 2f, 0f), Width = t, Height = 2f * hh };
                case Face.MinusX:
                    return new FaceFrame { Normal = V(-1f, 0f, 0f), Right = V(0f, -1f, 0f), Up = lid, Centre = V(-hw, t / 2f, 0f), Width = t, Height = 2f * hh };
                case Face.Top:
                    return new FaceFrame { Normal = V(0f, 0f, -1f), Right = V(-1f, 0f, 0f), Up = V(0f, -1f, 0f), Centre = V(0f, t / 2f, -hh), Width = 2f * hw, Height = t };
                default:
                    return new FaceFrame { Normal = V(0f, 0f, 1f), Right = V(-1f, 0f, 0f), Up = V(0f, 1f, 0f), Centre = V(0f, t / 2f, hh), Width = 2f * hw, Height = t };
            }
        }

        /// <summary>The faces' rectangles on the template (always laid out from the vanilla box's proportions, so one
        /// template fits every pack).</summary>
        public static Rect RectOf(Face f)
        {
            const float w = 2f * HalfWidth, d = Thickness, h = 2f * HalfHeight;
            var size = (float)TextureSize;
            var spanX = 2f * w + 2f * d;
            var spanY = h + 2f * d;
            var scale = Math.Min((size - 2f * MarginPx - 3f * GutterPx) / spanX, (size - 2f * MarginPx - 2f * GutterPx) / spanY);
            // centred on the texture
            var used = spanX * scale + 3f * GutterPx;
            var usedY = spanY * scale + 2f * GutterPx;
            var x0 = (size - used) / 2f;
            var y0 = (size - usedY) / 2f;
            float col0 = x0, col1 = col0 + d * scale + GutterPx, col2 = col1 + w * scale + GutterPx, col3 = col2 + d * scale + GutterPx;
            float row0 = y0, row1 = row0 + d * scale + GutterPx, row2 = row1 + h * scale + GutterPx;   // from the bottom (v up)
            Rect R(float px, float py, float pw, float ph) => new Rect(px / size, py / size, pw / size, ph / size);
            switch (f)
            {
                case Face.Front: return R(col1, row1, w * scale, h * scale);
                case Face.Back: return R(col3, row1, w * scale, h * scale);
                case Face.PlusX: return R(col0, row1, d * scale, h * scale);
                case Face.MinusX: return R(col2, row1, d * scale, h * scale);
                case Face.Top: return R(col1, row2, w * scale, d * scale);
                default: return R(col1, row0, w * scale, d * scale);
            }
        }

        /// <summary>The pack box with the layout's UVs: 24 vertices, flat normals, two triangles per face wound outward.
        /// Sized to the mesh it replaces (its bounds: x min..max, y min..max, z min..max).</summary>
        public static CigaretteArt.Mesh Box(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var m = new CigaretteArt.Mesh();
            var hw = (x1 - x0) / 2f;
            var t = y1 - y0;
            var hh = (z1 - z0) / 2f;
            var shift = new CigaretteArt.V3((x0 + x1) / 2f, y0, (z0 + z1) / 2f);
            foreach (var f in Faces)
            {
                var fr = Frame(f, hw, t, hh);
                var r = RectOf(f);
                var idx = new int[4];
                var corners = new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) };
                for (var k = 0; k < 4; k++)
                {
                    var (s, q) = corners[k];
                    var p = fr.Centre + fr.Right * (s * fr.Width) + fr.Up * (q * fr.Height) + shift;
                    idx[k] = m.Add(p, fr.Normal, r.U + (s + 0.5f) * r.W, r.V + (q + 0.5f) * r.H);
                }

                m.Quad(idx[0], idx[1], idx[2], idx[3], fr.Normal);
            }

            return m;
        }

        /// <summary>Whether a mesh's bounds are a vanilla pack box (within 2 mm of it): only that mesh is replaced.</summary>
        public static bool IsPackBox(float sizeX, float sizeY, float sizeZ) =>
            Math.Abs(sizeX - 2f * HalfWidth) < 0.002f && Math.Abs(sizeY - Thickness) < 0.002f && Math.Abs(sizeZ - 2f * HalfHeight) < 0.002f;
    }
}
