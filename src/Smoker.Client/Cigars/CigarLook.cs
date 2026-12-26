using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The cigars' and boxes' materials: their painted sheets (Cigars/Art, embedded as Cigars/Baked) in
    /// the game's own shader, as the cigarettes are (GameFinish), or Standard until the game's donor material is loaded. Nothing is
    /// read until something is shown.</summary>
    internal static class CigarLook
    {
        private static readonly Dictionary<string, Texture2D> Colours = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> Normals = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> Plain = new Dictionary<string, Material>();

        /// <summary>A variant's own art where it has some (its leaf already in its own colour, over Smoker's veins), else Smoker's.</summary>
        public static Material Leaf(SmokableProfile p, VariantInfo v = null) =>
            Art(v?.CigarLeafTexture) is Texture2D own
                ? Of("leaf_" + p.Id + "_" + v.Id, UMath.ColorWhite, () => own, () => Normal("leaf"))
                : Of("leaf_" + p.Id, new Color { r = p.Wrapper[0], g = p.Wrapper[1], b = p.Wrapper[2], a = 1f }, () => Colour("leaf"), () => Normal("leaf"));

        public static Material Trim(SmokableProfile p, VariantInfo v = null) => Sheet("trim_" + p.Id, v, v?.CigarTrimTexture, v?.CigarTrimNormal);
        public static Material Box(CigarBoxDesign d, VariantInfo v = null) => Sheet("box_" + d.Id, v, v?.CigarBoxTexture, v?.CigarBoxNormal);

        /// <summary>The box's maps by themselves, for the pack's item model (PackArt).</summary>
        public static (Texture2D Colour, Texture2D Normal) BoxMaps(CigarBoxDesign d, VariantInfo v)
        {
            var own = Art(v?.CigarBoxTexture);
            return own != null ? (own, OwnNormal(v.CigarBoxNormal)) : (Colour("box_" + d.Id), Normal("box_" + d.Id));
        }

        private static Material Sheet(string sheet, VariantInfo v, string colour, string normal) =>
            Art(colour) is Texture2D own
                ? Of(sheet + "_" + v.Id, UMath.ColorWhite, () => own, () => OwnNormal(normal))
                : Of(sheet, UMath.ColorWhite, () => Colour(sheet), () => Normal(sheet));

        private static Texture2D Art(string file) => ArtFiles.Colour(file, null, OwnGloss, true, true);

        // the gloss of art painted without any (an alpha): the leaf's as painted, x Sheen
        private const float OwnGloss = 0.05f;

        /// <summary>Flat without a map of its own: Smoker's has the marks of the band and labels painted over.</summary>
        private static Texture2D OwnNormal(string file)
        {
            var own = ArtFiles.Normal(file, true);
            return own != null ? own : ArtFiles.FlatNormal();
        }

        private static Material _gold, _goldTrim, _goldFrom;
        private static bool _goldGame;

        /// <summary>The rare golden cigar's own wrapper and trim (tools/art/cigar_gold.py), the same for every kind and variant: a chased vine
        /// between the turns of a polished ribbon, an enamelled band, gold round the cut ends. In the Gold Zibbo's metal, as the golden
        /// cigarette is; Standard metal until a raid has that loaded.</summary>
        public static (Material Wrapper, Material Trim) Gold()
        {
            var zibbo = ToolLook.GoldDonor;
            if (_gold == null || _goldTrim == null || zibbo != null && zibbo != _goldFrom || zibbo == null && _goldGame)
            {
                foreach (var old in new[] { _gold, _goldTrim })
                {
                    if (old != null)
                    {
                        UnityEngine.Object.Destroy(old);
                    }
                }

                _gold = GoldSheet(zibbo, GoldName, GoldLeaf, 0.9f);
                _goldTrim = GoldSheet(zibbo, GoldName + "_trim", GoldTrim, 0.6f);       // (enamel and tobacco are on it too)
                _goldFrom = zibbo;
                _goldGame = zibbo != null;
                SmokerPlugin.Logger.LogInfo($"Smoker: golden cigar finish: {(_goldGame ? "the Gold Zibbo's" : "Standard metal (the Gold Zibbo's model isn't loaded)")}");
            }

            return (_gold, _goldTrim);
        }

        private const string GoldName = "cigar_gold", GoldLeaf = "leaf_gold", GoldTrim = "trim_gold";

        // (Standard takes its gold from the colour, which is painted dark for the Zibbo's shader)
        private static Material GoldSheet(Material zibbo, string name, string sheet, float metal) =>
            zibbo != null
                ? ToolLook.GoldOf(zibbo, name, Colour(sheet), Normal(sheet))
                : CigaretteLook.Clone(PropKit.Opaque, name, Colour(sheet), new Color { r = 1.9f, g = 1.85f, b = 2.9f, a = 1f }, 0.72f, metal);

        /// <summary>Whether this cigar (or a copy of it) wears it.</summary>
        public static bool IsGold(Transform cigar)
        {
            var r = cigar != null ? cigar.Find("Paper")?.GetComponent<Renderer>() : null;
            return r != null && r.sharedMaterial != null && r.sharedMaterial.name.Contains(GoldName);
        }

        private static Material Of(string name, Color tint, Func<Texture2D> colour, Func<Texture2D> normal)
        {
            var game = GameFinish.Sheet(name, colour, normal, tint);
            if (game != null)
            {
                return game;
            }

            if (!Plain.TryGetValue(name, out var m) || m == null)
            {
                Plain[name] = m = CigaretteLook.Clone(PropKit.Opaque, name, colour(), tint, 0.3f);
            }

            return m;
        }

        private static Texture2D Colour(string sheet) => Cached(Colours, sheet, () => Baked(sheet, false));

        private static Texture2D Normal(string sheet) => Cached(Normals, sheet, () => Baked(sheet + "_n", true));

        /// <summary>The disposable lighter's sheet, packed and read as the cigars' are (tools/art/lighter_art.py paints it).</summary>
        public static (Texture2D Colour, Texture2D Normal) LighterMaps() => (Colour(LighterSheet), Normal(LighterSheet));

        private const string LighterSheet = "lighter";

        public static void UnpackLighterAhead() => Ahead(LighterSheet);

        /// <summary>The sheets a smoke from this box needs, unpacked on another thread (Prepared).</summary>
        public static void UnpackAhead(CigarBoxDesign box, bool gold)
        {
            Ahead("leaf", "trim_" + box.Cigar.Id, "box_" + box.Id);
            if (gold)
            {
                Ahead(GoldLeaf, GoldTrim);
            }
        }

        private static void Ahead(params string[] sheets)
        {
            foreach (var sheet in sheets)
            {
                Ahead(Colours, sheet, sheet);
                Ahead(Normals, sheet, sheet + "_n");
            }
        }

        private static void Ahead(Dictionary<string, Texture2D> into, string sheet, string file)
        {
            if (!into.TryGetValue(sheet, out var t) || t == null)
            {
                Prepared.Add("sheet_" + file, () => Unpack(file));
            }
        }

        private static Texture2D Cached(Dictionary<string, Texture2D> from, string sheet, Func<Texture2D> make)
        {
            if (!from.TryGetValue(sheet, out var t) || t == null)
            {
                from[sheet] = t = make();
            }

            return t;
        }

        /// <summary>A sheet as tools/art/cigar_bake.py packed it: compressed for the graphics card with every level, so nothing is left to
        /// do here but hand it over (decoding and compressing the pictures took hundreds of ms on the first cigar's frame).</summary>
        internal sealed class Sheet2D
        {
            public int Width, Height, Levels;
            public byte[] Blocks;
        }

        internal static Sheet2D Unpack(string file)
        {
            using var stream = typeof(CigarLook).Assembly.GetManifestResourceStream("Smoker.Cigars." + file + ".dxt.gz")
                               ?? throw new FileNotFoundException("not in the DLL: " + file);
            using var zip = new GZipStream(stream, CompressionMode.Decompress);
            var head = new byte[16];
            Fill(zip, head, file);
            var columns = head[3] == '2';
            if (head[0] != 'S' || head[1] != 'C' || head[2] != 'D' || head[3] != '1' && !columns)
            {
                throw new InvalidDataException(file + " isn't a baked sheet");
            }

            var s = new Sheet2D { Width = BitConverter.ToInt32(head, 4), Height = BitConverter.ToInt32(head, 8), Levels = BitConverter.ToInt32(head, 12) };
            var size = 0;
            for (var i = 0; i < s.Levels; i++)
            {
                size += (Math.Max(1, s.Width >> i) + 3) / 4 * ((Math.Max(1, s.Height >> i) + 3) / 4) * 16;
            }

            s.Blocks = new byte[size];
            Fill(zip, s.Blocks, file);
            if (columns)
            {
                s.Blocks = InRows(s);
            }

            return s;
        }

        /// <summary>A sheet packed a column of blocks at a time (cigar_bake.py: its pattern repeats along the cigar), as the card wants it.</summary>
        private static byte[] InRows(Sheet2D s)
        {
            const int block = 16;
            var rows = new byte[s.Blocks.Length];
            var at = 0;
            for (var i = 0; i < s.Levels; i++)
            {
                int wide = (Math.Max(1, s.Width >> i) + 3) / 4, high = (Math.Max(1, s.Height >> i) + 3) / 4;
                for (var x = 0; x < wide; x++)
                {
                    for (var y = 0; y < high; y++)
                    {
                        Buffer.BlockCopy(s.Blocks, at + (x * high + y) * block, rows, at + (y * wide + x) * block, block);
                    }
                }

                at += wide * high * block;
            }

            return rows;
        }

        private static void Fill(Stream from, byte[] into, string file)
        {
            for (var read = 0; read < into.Length;)
            {
                var n = from.Read(into, read, into.Length - read);
                if (n <= 0)
                {
                    throw new EndOfStreamException(file);
                }

                read += n;
            }
        }

        private static Texture2D Baked(string file, bool linear)
        {
            var s = Prepared.Take("sheet_" + file, () => Unpack(file));
            // u repeats round the leaf; the sheets have their own gutters and never reach an edge
            var t = (new Texture2D(s.Width, s.Height, TextureFormat.DXT5, true, linear)
            {
                name = "smoker_cigar_" + file, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8,
            }).KeepLoaded();
            t.LoadRawTextureData(s.Blocks);
            t.Apply(false, true);
            UnityEngine.Object.DontDestroyOnLoad(t);
            return t;
        }
    }
}
