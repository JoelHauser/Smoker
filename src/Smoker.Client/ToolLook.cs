using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>Brands and ignition tools in game: the brand's tipping, filter end and band materials on a cigarette; each
    /// tool's model (ToolArt meshes, separate moving parts: the Zibbo's lid, the SurvL's cap, the matchbox tray) on the
    /// held lighter object; the match. Materials and meshes are built once per brand / tool and shared, and only
    /// assigned to a cigarette or tool, so one brand never changes another's look; the burn's per-cigarette state stays
    /// in property blocks (CigaretteBurn). A thrown cigarette is a copy and keeps the materials it had.</summary>
    internal static class ToolLook
    {
        private static readonly Dictionary<Brand, Material[]> BrandMaterials = new Dictionary<Brand, Material[]>();

        private static readonly Dictionary<string, Material> VariantMaterials = new Dictionary<string, Material>();

        /// <summary>The cigarette's paper, tipping ("Filter"), filter end ("FilterStain") and band, every smoke (the cigarette
        /// object is reused: whatever the last one wore is replaced): the variant's own art files where it names them
        /// (look.paperTexture, filterTexture, filterEndTexture, bandColor), else the brand's. A missing file falls back
        /// to the brand's part. Materials are cached per brand and per art file, never edited after creation, so one
        /// variant's look can't leak onto another's.</summary>
        public static void ApplyBrand(Transform cigarette, Brand brand, VariantInfo variant, Material opaque)
        {
            if (cigarette == null || opaque == null)
            {
                return;
            }

            try
            {
                if (!BrandMaterials.TryGetValue(brand, out var m))
                {
                    var key = brand.ToString().ToLowerInvariant();
                    var band = CigaretteArt.BandColour(brand);
                    m = new[]
                    {
                        CigaretteLook.Clone(opaque, "filter_" + key, CigaretteLook.Tex("filter_" + key, () => CigaretteArt.FilterFor(brand)), Color.white,
                            brand == Brand.Generic || brand == Brand.Malboro ? 0.18f : 0.12f),
                        CigaretteLook.Clone(opaque, "filter_end_" + key, CigaretteLook.Tex("filter_end_" + key, () => CigaretteArt.FilterEndFor(brand)), Color.white, 0.14f),
                        CigaretteLook.Clone(opaque, "band_" + key, CigaretteLook.Tex("plastic", CigaretteArt.Plastic, true),
                            new Color(band[0], band[1], band[2]), brand == Brand.Strike ? 0.12f : 0.45f, brand == Brand.Generic || brand == Brand.Malboro ? 0.6f : 0f),
                        // the brand's paper and cut tobacco (the plain ones are the template's: no second copy)
                        brand == Brand.Generic ? CigaretteLook.PaperMaterial
                            : CigaretteLook.Clone(opaque, "paper_" + key, CigaretteLook.Tex("paper_" + key, () => CigaretteArt.PaperFor(brand)), Color.white,
                                CigaretteArt.PaperGloss(brand)),
                        brand == Brand.Generic || brand == Brand.Malboro ? CigaretteLook.TobaccoMaterial
                            : CigaretteLook.Clone(opaque, "tobacco_" + key, CigaretteLook.Tex("tobacco_" + key, () => CigaretteArt.TobaccoFor(brand)), Color.white, 0.02f),
                    };
                    BrandMaterials[brand] = m;
                }

                Set(cigarette, "Paper", ArtMaterial("paper", variant?.PaperTexture, true, 0.14f, opaque) ?? m[3] ?? CigaretteLook.PaperMaterial ?? opaque);
                if (m[4] != null)
                {
                    Set(cigarette, "Tobacco", m[4]);
                }
                Set(cigarette, "Filter", ArtMaterial("filter", variant?.FilterTexture, true, 0.15f, opaque) ?? m[0]);
                Set(cigarette, "FilterStain", ArtMaterial("filter_end", variant?.FilterEndTexture, false, 0.14f, opaque) ?? m[1]);
                Set(cigarette, "Band", BandMaterial(variant?.BandColor, opaque) ?? m[2]);
                GameFinish.Apply(cigarette);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: keeping the default cigarette look for {brand}: {ex.Message}");
            }
        }

        private static Material ArtMaterial(string part, string file, bool wrapU, float gloss, Material opaque)
        {
            if (string.IsNullOrEmpty(file))
            {
                return null;
            }

            var key = part + "|" + file;
            if (VariantMaterials.TryGetValue(key, out var cached))
            {
                return cached;
            }

            // the cigarette's materials are opaque Standard: alpha is not read (no cut-outs, no gloss map)
            var tex = ArtFiles.Colour(file, null, 1f, wrapU);
            var material = tex != null ? CigaretteLook.Clone(opaque, part + "_art_" + System.IO.Path.GetFileNameWithoutExtension(file), tex, Color.white, gloss) : null;
            VariantMaterials[key] = material;
            return material;
        }

        private static Material BandMaterial(string hex, Material opaque)
        {
            var colour = ArtFiles.Hex(hex);
            if (colour == null)
            {
                return null;
            }

            var key = "band|" + hex.ToUpperInvariant();
            if (!VariantMaterials.TryGetValue(key, out var material) || material == null)
            {
                material = CigaretteLook.Clone(opaque, "band_" + hex.TrimStart('#'), CigaretteLook.Tex("plastic", CigaretteArt.Plastic, true), colour.Value, 0.35f);
                VariantMaterials[key] = material;
            }

            return material;
        }

        private static Material[] _golden;
        private static Material _goldenFrom;
        private static bool _goldenGame;

        /// <summary>The rare golden cigarette's finish, put on after the brand (ApplyBrand sets the paper, filter and band
        /// every smoke, so a golden one never leaves its paper on the next). The gold is the game's own: the Gold Zibbo's
        /// material (EFT's p0/Reflective/Bumped Specular, its gold specular and reflection colour and its cubemap) with
        /// Smoker's paper maps on it, the SPT stamp engraved in them (CigaretteArt.GoldPaper/GoldPaperNormal). Until
        /// (or unless) the Gold Zibbo's model is loaded, the Standard fallback: metallic gold, the stamp only in the
        /// albedo (this bundle's Standard has no normal-map variant).</summary>
        public static void ApplyGolden(Transform cigarette, bool golden, Material opaque)
        {
            if (cigarette == null || opaque == null)
            {
                return;
            }

            try
            {
                if (!golden)
                {
                    // ApplyBrand has already put this smoke's own paper, filter and band back on
                    return;
                }

                var game = GameMaterials.TryGetValue(Tool.GoldZibbo, out var zm) && zm != null && zm.Length > 0 && zm[0] != null
                    && zm[0].HasProperty("_BumpMap") ? zm[0] : null;
                // the Zibbo's materials die with the raid's bundles: build again from this raid's
                if (_golden == null || _golden[0] == null || (game != null && game != _goldenFrom) || (game == null && _goldenGame))
                {
                    _golden = game != null ? GameGold(game, opaque) : StandardGold(opaque);
                    _goldenFrom = game;
                    _goldenGame = game != null;
                    SmokerPlugin.Log.LogInfo($"Smoker: golden cigarette finish: {(_goldenGame ? $"the game's gold ({game.shader.name}, from the Gold Zibbo), the stamp engraved" : "Standard metallic fallback (the Gold Zibbo's model isn't loaded), the stamp in the colour only")}");
                }

                Set(cigarette, "Paper", _golden[0]);
                Set(cigarette, "Filter", _golden[1]);
                Set(cigarette, "Band", _golden[2]);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: keeping the ordinary cigarette look: {ex.Message}");
            }
        }

        /// <summary>A flat normal map in the layout the game's shaders unpack.</summary>
        internal static Texture2D FlatNormal => CigaretteLook.Tex("flat_normal", () =>
        {
            var img = new CigaretteArt.Image(4, 4);
            for (var y = 0; y < 4; y++)
            {
                for (var x = 0; x < 4; x++)
                {
                    img.Set(x, y, 1f, 0.5f, 0.5f, 0.5f);
                }
            }

            return img;
        }, true, true);

        private static Material[] GameGold(Material zibbo, Material opaque)
        {
            Material Gold(string name, Texture2D main, Texture2D bump)
            {
                // the Zibbo's shader and every setting (_SpecColor, _ReflectColor, _Cube, _SpecVals...), Smoker's maps
                var m = new Material(zibbo) { name = "smoker_" + name };
                m.SetTexture("_MainTex", main);
                m.SetTextureScale("_MainTex", Vector2.one);
                m.SetTextureOffset("_MainTex", Vector2.zero);
                m.SetTexture("_BumpMap", bump);
                m.SetTextureScale("_BumpMap", Vector2.one);
                m.SetTextureOffset("_BumpMap", Vector2.zero);
                if (m.HasProperty("_Color"))
                {
                    m.SetColor("_Color", Color.white);
                }

                UnityEngine.Object.DontDestroyOnLoad(m);
                return m;
            }

            var flat = FlatNormal;
            return new[]
            {
                Gold("paper_gold_game", CigaretteLook.Tex("paper_gold_game", () => CigaretteArt.GoldPaper(true)),
                    CigaretteLook.Tex("paper_gold_normal", CigaretteArt.GoldPaperNormal, false, true)),
                Gold("filter_gold_game", CigaretteLook.Tex("filter_gold_game", () => CigaretteArt.GoldFilter(true)), flat),
                CigaretteLook.Clone(opaque, "band_gold", CigaretteLook.Tex("plastic", CigaretteArt.Plastic, true), new Color(0.10f, 0.08f, 0.05f), 0.6f, 0.3f),
            };
        }

        private static Material[] StandardGold(Material opaque) => new[]
        {
            // the colour is in the textures: white tints, metal and gloss here
            CigaretteLook.Clone(opaque, "paper_gold", CigaretteLook.Tex("paper_gold", () => CigaretteArt.GoldPaper(false)), Color.white, 0.82f, 0.95f),
            CigaretteLook.Clone(opaque, "filter_gold", CigaretteLook.Tex("filter_gold", () => CigaretteArt.GoldFilter(false)), Color.white, 0.62f, 0.75f),
            CigaretteLook.Clone(opaque, "band_gold", CigaretteLook.Tex("plastic", CigaretteArt.Plastic, true), new Color(0.10f, 0.08f, 0.05f), 0.6f, 0.3f),
        };

        private static void Set(Transform root, string part, Material m)
        {
            var r = root.Find(part)?.GetComponent<Renderer>();
            if (r != null && m != null)
            {
                r.sharedMaterial = m;
            }
        }

        // --- tools ------------------------------------------------------------------------------------------

        /// <summary>A dressed ignition tool on the held lighter object: its root and moving parts, where its flame starts
        /// (lighter frame), and what kind of flame it burns. Game = built from the game's own model (GameParts): the cap
        /// is a flip cap on a hinge (the SurvL's real mechanism); the procedural fallback keeps its screw cap.</summary>
        internal sealed class Rig
        {
            public Tool Tool;
            public Transform Root, Lid, Cap, Tray, Wheel, Slot, Flap;
            public Vector3 Wick;
            public float FlameHeight = 1f;
            public bool HasFlame, Game;
            public FlameKind Flame = FlameKind.Gas;
            public float LidOpen = ToolGeometry.ZibboLidOpen, CapOpen = -180f;
            private Vector3 _capRest;

            internal void Remember() => _capRest = Cap != null ? Cap.localPosition : Vector3.zero;

            public void SetLid(float deg)
            {
                if (Lid != null) Lid.localRotation = Quaternion.AngleAxis(deg, Vector3.up);
            }

            public void SetWheel(float deg)
            {
                if (Wheel != null) Wheel.localRotation = Quaternion.AngleAxis(deg, Vector3.up);
            }

            /// <summary>The game SurvL's flip cap turned `deg` about its hinge (0 shut, CapOpen open beside the head).</summary>
            public void SetCap(float deg)
            {
                if (Cap != null) Cap.SetLocalPositionAndRotation(_capRest, Quaternion.AngleAxis(deg, Vector3.up));
            }

            /// <summary>The procedural SurvL's screw cap (old timelines: off, lifted and swung on its tether).</summary>
            public void SetScrewCap(float tx, float tz, float ry, float rz)
            {
                if (Cap != null)
                {
                    Cap.SetLocalPositionAndRotation(new Vector3(tx, 0f, ToolGeometry.SurvBodyTop + tz),
                        Quaternion.AngleAxis(ry, Vector3.up) * Quaternion.AngleAxis(rz, Vector3.forward));
                }
            }

            public void SetTray(float tx)
            {
                if (Tray != null) Tray.localPosition = new Vector3(tx, 0f, 0f);
            }

            private Vector3? _slotHome;

            /// <summary>The card's match: still in its blister (`full`), slid `tx` m along the card's x by its tail, pressed
            /// `ty` m through the card (negative: out of the back, the matches are sealed one by one) and turned `rz` deg
            /// about the card's z (its tail levered out of the torn seal; the clip's tx/ty already carry the pivot).</summary>
            public void SetSlot(bool full, float tx = 0f, float ty = 0f, float rz = 0f)
            {
                if (Slot == null) return;
                if (Slot.gameObject.activeSelf != full) Slot.gameObject.SetActive(full);
                if (_slotHome == null) _slotHome = Slot.localPosition;
                Slot.SetLocalPositionAndRotation(_slotHome.Value + new Vector3(tx, ty, 0f), Quaternion.AngleAxis(rz, Vector3.forward));
            }

            /// <summary>The torn seal over the card's match, turned `deg` about its hinge (0 shut; negative opens it out of
            /// the back). Part files from before the seal have no flap: nothing to turn.</summary>
            public void SetFlap(float deg)
            {
                if (Flap != null) Flap.localRotation = Quaternion.AngleAxis(deg, Vector3.right);
            }

            /// <summary>Open for a light (lid up, cap off) or shut: other players' tools, which have no timeline.</summary>
            public void Lit(bool open)
            {
                SetLid(open ? LidOpen : 0f);
                if (Game)
                {
                    SetCap(open ? CapOpen : 0f);
                }
                else if (Cap != null)
                {
                    SetScrewCap(open ? 0.026f : 0f, open ? 0.014f : 0f, open ? 160f : 0f, 0f);
                }
            }

            /// <summary>Every moving part back to closed (lid shut, cap on, tray in, the card full).</summary>
            public void Rest()
            {
                SetLid(0f);
                SetWheel(0f);
                if (Game) SetCap(0f);
                else if (Cap != null) SetScrewCap(0f, 0f, 0f, 0f);
                SetTray(0f);
                SetSlot(true);
                SetFlap(0f);
            }
        }

        /// <summary>The game's own materials for each tool (its prefab's LOD0 renderer), set by CigaretteVisuals.PreloadTools
        /// once the item bundles have loaded. Shared, never modified: per-object changes go through property blocks.</summary>
        internal static readonly Dictionary<Tool, Material[]> GameMaterials = new Dictionary<Tool, Material[]>();

        private static string PartsKey(Tool tool) => tool switch
        {
            Tool.Zibbo => "zibbo",
            Tool.GoldZibbo => "zibbo",
            Tool.SurvL => "surv",
            Tool.Matches => "match",
            Tool.HuntingMatches => "hunt",
            _ => null,
        };

        /// <summary>Whether `tool` can be built from the game's model right now (parts in this build, materials loaded).</summary>
        public static bool GameReady(Tool tool)
        {
            var key = PartsKey(tool);
            return key != null && GameParts.Has(key) && GameMaterials.TryGetValue(tool, out var m) && m != null && m.Length > 0 && m[0] != null;
        }

        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        private static Mesh M(string name, Func<CigaretteArt.Mesh> make)
        {
            if (!Meshes.TryGetValue(name, out var m) || m == null)
            {
                m = CigaretteLook.ToMesh(make(), name);
                Meshes[name] = m;
            }

            return m;
        }

        private static Material Mat(string name, Material opaque, string tex, Func<CigaretteArt.Image> make, Color c, float gloss, float metal = 0f)
        {
            if (!Materials.TryGetValue(name, out var m) || m == null)
            {
                m = CigaretteLook.Clone(opaque, name, CigaretteLook.Tex(tex, make, true), c, gloss, metal);
                Materials[name] = m;
            }

            return m;
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 pos = default, Quaternion? rot = null)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.gameObject.layer = parent.gameObject.layer;
                t.gameObject.AddComponent<MeshFilter>();
                var r = t.gameObject.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            t.localPosition = pos;
            t.localRotation = rot ?? Quaternion.identity;
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            t.GetComponent<MeshRenderer>().sharedMaterials = mats;
            return t;
        }

        private static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

        /// <summary>Shows `tool` on the held lighter object (building its model the first time) and hides the others; the
        /// disposable lighter is the existing "Model". Moves the lighter's Flame to the tool's wick. Null for the
        /// disposable lighter or if the model can't be built (the caller then keeps the disposable lighter).</summary>
        public static Rig Dress(Transform lighter, Tool tool, Material opaque, Vector3 disposableFlame)
        {
            if (lighter == null)
            {
                return null;
            }

            // every tool model off first, the game-model ones (ToolG_) too: hiding only Tool_ here left the last smoke's
            // matchbox on the hand over the disposable lighter (2026-11-24)
            foreach (Transform child in lighter)
            {
                if (child.name.StartsWith("Tool_") || child.name.StartsWith("ToolG_"))
                {
                    child.gameObject.SetActive(false);
                }
            }

            var model = lighter.Find("Model");
            var flame = lighter.Find("Flame");
            if (tool == Tool.Disposable || opaque == null)
            {
                if (model != null) model.gameObject.SetActive(true);
                if (flame != null) flame.localPosition = disposableFlame;
                return null;
            }

            try
            {
                var game = GameReady(tool);
                var rootName = (game ? "ToolG_" : "Tool_") + tool;
                foreach (Transform child in lighter)
                {
                    if (child.name.StartsWith("ToolG_"))
                    {
                        child.gameObject.SetActive(false);
                    }
                }

                var root = lighter.Find(rootName);
                if (root == null)
                {
                    root = new GameObject(rootName).transform;
                    root.SetParent(lighter, false);
                    root.gameObject.layer = lighter.gameObject.layer;
                }

                var rig = game ? BuildGame(root, tool) : Build(root, tool, opaque);
                rig.Remember();
                root.gameObject.SetActive(true);
                if (model != null) model.gameObject.SetActive(false);
                if (flame != null)
                {
                    flame.localPosition = rig.HasFlame ? rig.Wick : disposableFlame;
                }

                rig.Rest();
                return rig;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not build the {tool} model, lighting with the disposable lighter: {ex.Message}");
                // not the half-built model beside it
                foreach (Transform child in lighter)
                {
                    if (child.name.StartsWith("Tool_") || child.name.StartsWith("ToolG_"))
                    {
                        child.gameObject.SetActive(false);
                    }
                }

                if (model != null) model.gameObject.SetActive(true);
                if (flame != null) flame.localPosition = disposableFlame;
                return null;
            }
        }

        /// <summary>The tool from the game's own model: GameParts' meshes, the game prefab's materials (by slot).</summary>
        private static Rig BuildGame(Transform root, Tool tool)
        {
            var key = PartsKey(tool);
            var mats = GameMaterials[tool];
            var rig = new Rig { Tool = tool, Root = root, Game = true };

            Transform P(string name)
            {
                var part = GameParts.Get(key, name);
                if (part == null)
                {
                    throw new InvalidOperationException($"no {key} part {name}");
                }

                var m = new Material[part.MaterialSlots.Length];
                for (var i = 0; i < m.Length; i++)
                {
                    m[i] = mats[Mathf.Min(part.MaterialSlots[i], mats.Length - 1)];
                }

                return Part(root, name, part.Mesh(key), m, part.Pivot);
            }

            switch (tool)
            {
                case Tool.Zibbo:
                case Tool.GoldZibbo:
                    P("Case");
                    rig.Wheel = P("Wheel");
                    rig.Lid = P("Lid");
                    rig.Wick = GameParts.Point("ZibboWick", V(ToolGeometry.ZibboWick));
                    rig.LidOpen = GameParts.Scalar("ZibboLidOpen", ToolGeometry.ZibboLidOpen);
                    rig.HasFlame = true;
                    rig.Flame = FlameKind.Petrol;
                    break;
                case Tool.SurvL:
                    P("Body");
                    P("Bail");
                    rig.Cap = P("Cap");
                    rig.Wick = GameParts.Point("SurvJet", V(ToolGeometry.SurvWick));
                    rig.CapOpen = -GameParts.Scalar("SurvCapOpen", 180f);
                    rig.HasFlame = true;
                    rig.Flame = FlameKind.Jet;
                    break;
                case Tool.Matches:
                    P("Sleeve");
                    rig.Tray = P("Tray");
                    break;
                case Tool.HuntingMatches:
                    P("Card");
                    rig.Slot = P("Slot");
                    // the torn seal (part files built before it have none: the card is then the old plain one)
                    if (GameParts.Get(key, "Flap") != null)
                    {
                        rig.Flap = P("Flap");
                    }

                    break;
            }

            return rig;
        }

        private static Rig Build(Transform root, Tool tool, Material opaque)
        {
            var rig = new Rig { Tool = tool, Root = root };
            var wheelMat = Mat("tool_wheel", opaque, "wheel", CigaretteArt.Wheel, new Color(0.8f, 0.8f, 0.82f), 0.5f, 0.9f);
            var chimney = Mat("tool_chimney", opaque, "chimney", CigaretteArt.Chimney, Color.white, 0.75f, 1f);
            switch (tool)
            {
                case Tool.Zibbo:
                case Tool.GoldZibbo:
                {
                    var gold = tool == Tool.GoldZibbo;
                    var caseMat = gold
                        ? Mat("zibbo_case_gold", opaque, "case", CigaretteArt.Case, new Color(0.85f, 0.66f, 0.22f), 0.7f, 0.9f)
                        : Mat("zibbo_case", opaque, "case", CigaretteArt.Case, new Color(0.55f, 0.3f, 0.16f), 0.35f, 0.1f);
                    var lidMat = gold
                        ? Mat("zibbo_lid_gold", opaque, "brushed", CigaretteArt.Brushed, new Color(0.95f, 0.78f, 0.35f), 0.78f, 1f)
                        : Mat("zibbo_lid", opaque, "brushed", CigaretteArt.Brushed, new Color(0.3f, 0.3f, 0.32f), 0.7f, 1f);
                    Part(root, "Case", M("zibbo_case", CigaretteArt.ZibboCase), new[] { caseMat });
                    Part(root, "Chimney", M("zibbo_chimney", CigaretteArt.ZibboChimney), new[] { chimney });
                    rig.Wheel = Part(root, "Wheel", M("zibbo_wheel", () => CigaretteArt.Wheel(ToolGeometry.ZibboWheelRadius, 0.0055f)), new[] { wheelMat },
                        V(ToolGeometry.ZibboWheel));
                    rig.Lid = Part(root, "Lid", M("zibbo_lid", CigaretteArt.ZibboLid), new[] { lidMat }, V(ToolGeometry.ZibboHinge));
                    rig.Wick = V(ToolGeometry.ZibboWick);
                    rig.FlameHeight = 1.45f;           // a petrol lighter's tall, lazy flame
                    rig.HasFlame = true;
                    rig.Flame = FlameKind.Petrol;
                    break;
                }
                case Tool.SurvL:
                {
                    var orange = Mat("surv_body", opaque, "plastic", CigaretteArt.Plastic, new Color(0.85f, 0.38f, 0.1f), 0.45f);
                    Part(root, "Body", M("surv_body", CigaretteArt.SurvBody), new[] { orange, chimney });
                    rig.Wheel = Part(root, "Wheel", M("surv_wheel", () => CigaretteArt.Wheel(ToolGeometry.SurvWheelRadius, 0.0045f)), new[] { wheelMat },
                        V(ToolGeometry.SurvWheel));
                    rig.Cap = Part(root, "Cap", M("surv_cap", CigaretteArt.SurvCap), new[] { orange }, new Vector3(0f, 0f, ToolGeometry.SurvBodyTop));
                    rig.Wick = V(ToolGeometry.SurvWick);
                    rig.FlameHeight = 1.25f;
                    rig.HasFlame = true;
                    break;
                }
                case Tool.Matches:
                {
                    Part(root, "Sleeve", M("box_sleeve", CigaretteArt.MatchboxSleeve), new[]
                    {
                        Mat("box_label", opaque, "match_label", CigaretteArt.MatchLabel, Color.white, 0.12f),
                        Mat("box_striker", opaque, "striker", CigaretteArt.Striker, Color.white, 0.05f),
                    });
                    rig.Tray = Part(root, "Tray", M("box_tray", CigaretteArt.MatchboxTray), new[]
                    {
                        Mat("box_tray", opaque, "cardboard", CigaretteArt.Cardboard, Color.white, 0.08f),
                        Mat("box_matches", opaque, "tray_matches", CigaretteArt.TrayMatches, Color.white, 0.1f),
                    });
                    break;
                }
                case Tool.HuntingMatches:
                {
                    Part(root, "Card", M("hunt_card", CigaretteArt.HuntCard), new[]
                    {
                        Mat("hunt_card", opaque, "card", CigaretteArt.Card, Color.white, 0.2f),
                        Mat("hunt_blister", opaque, "brushed", CigaretteArt.Brushed, new Color(0.75f, 0.75f, 0.78f), 0.85f),
                    });
                    Part(root, "Striker", M("card_striker", CigaretteArt.CardStriker), new[]
                    {
                        Mat("box_striker", opaque, "striker", CigaretteArt.Striker, Color.white, 0.05f),
                    });
                    break;
                }
            }

            return rig;
        }

        /// <summary>The match (classic or storm) the right hand takes, built once under `parent` (the right IK marker) and
        /// hidden: the match (the game's own when it has loaded) and a Flame at the head (FlameFx draws it).</summary>
        public static Transform Match(Transform parent, bool hunt, Material opaque, Material particleTemplate)
        {
            var name = hunt ? "SmokerMatchHunt" : "SmokerMatch";
            var tool = hunt ? Tool.HuntingMatches : Tool.Matches;
            var game = GameReady(tool) && GameParts.Get(PartsKey(tool), "HeldMatch") != null;
            var t = parent.Find(name);
            if (t != null)
            {
                // built before the game's materials had loaded: rebuild it from the game's model now
                if (!game || t.Find("MatchG") != null)
                {
                    return t;
                }

                UnityEngine.Object.Destroy(t.gameObject);
                t.SetParent(null, false);
            }

            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = parent.gameObject.layer;
            float length, head;
            if (game)
            {
                // the game's own: the storm match is one of the card's; the classic one is a stick on the matchbox texture
                var part = GameParts.Get(PartsKey(tool), "HeldMatch");
                var mats = GameMaterials[tool];
                var m = new Material[part.MaterialSlots.Length];
                for (var i = 0; i < m.Length; i++)
                {
                    m[i] = mats[Mathf.Min(part.MaterialSlots[i], mats.Length - 1)];
                }

                Part(t, "MatchG", part.Mesh(PartsKey(tool)), m);
                length = hunt ? GameParts.Scalar("HuntLength", ToolGeometry.HuntLength) : GameParts.Scalar("MatchLength", ToolGeometry.MatchLength);
                head = hunt ? GameParts.Scalar("HuntCoatLength", ToolGeometry.HuntCoatLength) : GameParts.Scalar("MatchHeadLength", ToolGeometry.MatchHeadLength);
            }
            else
            {
                var wood = Mat("match_wood", opaque, "wood", CigaretteArt.Wood, Color.white, 0.1f);
                var headMat = hunt
                    ? Mat("hunt_coat", opaque, "hunt_coat", CigaretteArt.HuntCoat, Color.white, 0.08f)
                    : Mat("match_head", opaque, "match_head", CigaretteArt.MatchHead, Color.white, 0.15f);
                var mesh = hunt ? M("hunt_match", CigaretteArt.HuntMatch) : M("match", CigaretteArt.Match);
                Part(t, "Match", mesh, new[] { wood, headMat });
                length = hunt ? ToolGeometry.HuntLength : ToolGeometry.MatchLength;
                head = hunt ? ToolGeometry.HuntCoatLength : ToolGeometry.MatchHeadLength;
            }

            var flame = new GameObject("Flame").transform;
            flame.SetParent(t, false);
            flame.gameObject.layer = t.gameObject.layer;
            flame.localPosition = new Vector3(0f, 0f, length - head * 0.5f);
            flame.gameObject.SetActive(false);         // FlameFx draws it (its ribbon and light)
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>The match's char (0 fresh .. 1 spent): the head goes black, the stick near it darkens.</summary>
        public static void Char(Transform match, float spent, MaterialPropertyBlock block)
        {
            var r = match != null ? (match.Find("MatchG") ?? match.Find("Match"))?.GetComponent<Renderer>() : null;
            if (r == null)
            {
                return;
            }

            spent = Mathf.Clamp01(spent);
            block.Clear();
            block.SetColor("_Color", Color.Lerp(Color.white, new Color(0.18f, 0.16f, 0.15f), spent));
            if (r.sharedMaterials.Length > 1)
            {
                r.SetPropertyBlock(block, 1);
            }

            block.Clear();
            block.SetColor("_Color", Color.Lerp(Color.white, new Color(0.62f, 0.55f, 0.5f), spent * 0.6f));
            r.SetPropertyBlock(block, 0);
        }
    }

    /// <summary>Short procedural sounds for the tools' mechanisms (the bundle ships only the disposable lighter's click):
    /// the Zibbo lid's clink open and its duller clap shut, the SurvL cap's threads, a flint wheel, a match striking
    /// and flaring, the matchbox tray sliding, a match shaken out.</summary>
    internal static class ToolSounds
    {
        private const int Rate = 44100;
        private static readonly Dictionary<int, AudioClip> Clips = new Dictionary<int, AudioClip>();
        public const int LidOpen = 0, LidClose = 1, CapOff = 2, CapOn = 3, MatchStrike = 4, Tray = 5, MatchOut = 6, Flint = 7;

        public static AudioClip Get(int kind)
        {
            if (Clips.TryGetValue(kind, out var c) && c != null)
            {
                return c;
            }

            var rng = new System.Random(1000 + kind);
            float Noise() => (float)(rng.NextDouble() * 2 - 1);
            float[] data;
            switch (kind)
            {
                case LidOpen:
                case LidClose:
                {
                    // a metal clink: a few inharmonic partials, fast decay; the open is brighter, the close duller
                    var len = kind == LidOpen ? 0.16f : 0.12f;
                    data = new float[(int)(Rate * len)];
                    var partials = kind == LidOpen ? new[] { 2650f, 4130f, 6020f, 7900f } : new[] { 1500f, 2380f, 3700f };
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)Rate;
                        var s = 0f;
                        for (var p = 0; p < partials.Length; p++)
                        {
                            s += Mathf.Sin(2f * Mathf.PI * partials[p] * t) * Mathf.Exp(-t * (40f + p * 25f)) / (p + 1);
                        }

                        s += Noise() * Mathf.Exp(-t * 300f) * 0.6f;      // the click of contact
                        data[i] = s * 0.5f;
                    }

                    break;
                }
                case CapOff:
                case CapOn:
                {
                    // plastic threads: a short burst of ticks
                    data = new float[(int)(Rate * 0.45f)];
                    for (var k = 0; k < 6; k++)
                    {
                        var at = (int)(Rate * (0.02f + k * 0.07f + (float)rng.NextDouble() * 0.015f));
                        for (var i = 0; i < 400 && at + i < data.Length; i++)
                        {
                            data[at + i] += Noise() * Mathf.Exp(-i / 60f) * 0.35f;
                        }
                    }

                    break;
                }
                case MatchStrike:
                {
                    // the scratch along the striker, then the flare (a hissing burst that settles)
                    data = new float[(int)(Rate * 0.7f)];
                    float lp = 0f;
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)Rate;
                        var scratch = t < 0.12f ? Noise() * (0.6f + 0.4f * Mathf.Sin(t * 900f)) : 0f;
                        var flare = t > 0.11f ? Noise() * Mathf.Exp(-(t - 0.11f) * 7f) * Mathf.Min(1f, (t - 0.11f) * 60f) : 0f;
                        lp += (flare - lp) * 0.25f;
                        data[i] = scratch * 0.4f + lp * 0.7f;
                    }

                    break;
                }
                case Tray:
                {
                    // cardboard sliding: low, soft rasp
                    data = new float[(int)(Rate * 0.22f)];
                    float lp = 0f;
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)Rate;
                        lp += (Noise() - lp) * 0.08f;
                        data[i] = lp * Mathf.Sin(Mathf.PI * t / 0.22f) * 1.2f;
                    }

                    break;
                }
                case MatchOut:
                {
                    // a short whoosh as the match is shaken out
                    data = new float[(int)(Rate * 0.3f)];
                    float lp = 0f;
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)Rate;
                        lp += (Noise() - lp) * 0.15f;
                        data[i] = lp * Mathf.Sin(Mathf.PI * t / 0.3f) * 0.8f;
                    }

                    break;
                }
                default:
                {
                    // a flint wheel: a gritty scrape and a few sparks' ticks
                    data = new float[(int)(Rate * 0.18f)];
                    for (var i = 0; i < data.Length; i++)
                    {
                        var t = i / (float)Rate;
                        data[i] = Noise() * Mathf.Exp(-t * 18f) * (0.5f + 0.5f * Mathf.Sin(t * 2400f)) * 0.5f;
                    }

                    break;
                }
            }

            c = AudioClip.Create("smoker_tool_" + kind, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            UnityEngine.Object.DontDestroyOnLoad(c);
            Clips[kind] = c;
            return c;
        }
    }
}
