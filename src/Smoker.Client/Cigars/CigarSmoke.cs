using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Smoking a cigar with the hands: which one a smoke is (F12 "Smoke a cigar", else the pack's own look.cigar), its clips
    /// (tools/clips/cigar.py, in smoker_cigars.bundle) and the cigar the hands hold. That one has the cigarette's part names, so the
    /// clips, the burn, the coal and the smoke move it as they do a cigarette, at its own sizes (Smokable).</summary>
    internal static class CigarSmoke
    {
        private const string Start = "smoker_cigar_start", Smoke = "smoker_cigar_smoke", Drop = "smoker_cigar_drop", Lower = "smoker_cigar_lower", Release = "smoker_cigar_release";
        private static readonly Dictionary<string, GameObject> Templates = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, (Mesh Head, Mesh Cut, Mesh Body, Mesh Foot)> Meshes = new Dictionary<string, (Mesh, Mesh, Mesh, Mesh)>();

        /// <summary>The box this pack stands for now, or null: an ordinary cigarette.</summary>
        public static CigarBoxDesign Wanted(Item pack) =>
            CigarPreview.Smokes ?? CigarBoxDesign.For(VariantOf(pack)?.Cigar);

        public static CigarBoxDesign Wanted(string templateId) =>
            CigarPreview.Smokes ?? CigarBoxDesign.For(Backend.VariantOf(templateId)?.Cigar);

        /// <summary>The same for another player's pack: what it is, whatever you chose to test with.</summary>
        public static CigarBoxDesign Theirs(Item pack) => CigarBoxDesign.For(VariantOf(pack)?.Cigar);

        private static VariantInfo VariantOf(Item pack) => pack != null ? Backend.VariantOf(pack.TemplateId.ToString()) : null;

        /// <summary>The variant whose art this pack's cigars wear, or null: Smoker's own (the art is painted for one kind of cigar).</summary>
        public static VariantInfo ArtOf(Item pack, SmokableProfile p)
        {
            var v = VariantOf(pack);
            return CigarBoxDesign.For(v?.Cigar)?.Cigar.Id == p.Id ? v : null;
        }

        /// <summary>A box whose clips a cigar already lit goes on with (every box of one cigar shares those), or null: it's a cigarette.</summary>
        public static CigarBoxDesign BoxOf(SmokableProfile kind) =>
            kind == null || !kind.IsCigar ? null : kind.Id == CigarBoxDesign.Dozor.Cigar.Id ? CigarBoxDesign.Dozor : CigarBoxDesign.Gavan;

        private static string Suffix(CigarBoxDesign box) => box.Cigar == CigarBoxDesign.Dozor.Cigar ? "_dozor" : "";

        /// <summary>left: the cigars in the box, the one taken counted (the bottom layer has a light-up of its own). tool: what lights it
        /// (the same light-up but for the left hand and its lighter).</summary>
        public static (string Light, string Smoke, string Drop, string Lower) Clips(CigarBoxDesign box, int left = int.MaxValue, bool golden = false, Tool tool = Tool.Disposable) =>
            (LightClip(box, left, golden, tool, ClipLibrary.Has), Smoke + Suffix(box), Drop + Suffix(box), Lower + Suffix(box));

        /// <summary>The hand leaving the cigar in the lips, weapon up.</summary>
        public static string Released(CigarBoxDesign box) => Release + Suffix(box);

        private const string Low = "_low", Gold = "_gold";

        /// <summary>What a tool's light-ups add to the disposable's names (tools/clips/cigar_tools.py TOOLS), before "_gold".</summary>
        internal static string ToolSuffix(Tool tool) => tool switch
        {
            Tool.Zibbo => "_zibbo",
            Tool.GoldZibbo => "_zibbo",
            Tool.SurvL => "_surv",
            _ => "",
        };

        /// <summary>Whether the bundle can light this box's cigars with that tool (an older one knows the disposable only).</summary>
        public static bool LightsWith(CigarBoxDesign box, int left, Tool tool) => LightsWith(box, left, tool, ClipLibrary.Has);

        internal static bool LightsWith(CigarBoxDesign box, int left, Tool tool, Func<string, bool> has) =>
            tool == Tool.Disposable || LightClip(box, left, false, tool, has) != LightClip(box, left, false, Tool.Disposable, has);

        /// <summary>The light-up of all that is true of this smoke the bundle has a clip for.</summary>
        internal static string LightClip(CigarBoxDesign box, int left, bool golden, Tool tool, Func<string, bool> has)
        {
            var clip = Start + (box == CigarBoxDesign.Port ? "_port" : Suffix(box));
            if (box.Layers > 1 && box.TakenAt(left) < box.Columns && has(clip + Low))
            {
                clip += Low;
            }

            if (has(clip + ToolSuffix(tool)))
            {
                clip += ToolSuffix(tool);
            }

            return golden && has(clip + Gold) ? clip + Gold : clip;
        }

        /// <summary>The held cigar to copy (inactive, one per kind), built from the cigarette's for its coal, ash and char.</summary>
        public static GameObject Template(SmokableProfile p)
        {
            if (Templates.TryGetValue(p.Id, out var known) && known != null)
            {
                return known;
            }

            var copy = UnityEngine.Object.Instantiate(PropKit.Cigarette);
            copy.name = PropLayout.Cigarette;
            copy.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(copy);
            try
            {
                var root = copy.transform;
                foreach (var gone in new[] { "Filter", "FilterStain", "Band" })
                {
                    var part = root.Find(gone);
                    if (part != null)
                    {
                        UnityEngine.Object.DestroyImmediate(part.gameObject);
                    }
                }

                Smokable.Set(root, p);
                var mesh = Shapes(p);
                var head = Hierarchy.MeshChild(root, "Head");
                head.GetComponent<MeshFilter>().sharedMesh = mesh.Head;
                CigaretteLook.InWorldLight(head.GetComponent<Renderer>());
                var body = root.Find("Paper");
                body.GetComponent<MeshFilter>().sharedMesh = mesh.Body;
                body.localPosition = new Vector3 { x = 0f, y = 0f, z = p.BurnStart + p.BurnLength * 0.5f };
                var foot = root.Find("Tobacco");
                foot.GetComponent<MeshFilter>().sharedMesh = mesh.Foot;
                foot.localPosition = new Vector3 { x = 0f, y = 0f, z = p.Length };
                foreach (var part in new[] { "Scorch", "Ash", "Ember" })
                {
                    var t = root.Find(part);
                    t.localScale = UMath.Mul(t.localScale, p.TipScale);
                    t.localPosition = new Vector3 { x = 0f, y = 0f, z = p.Length };
                }

                root.Find(PropLayout.SmokePoint).localPosition = new Vector3 { x = 0f, y = 0f, z = p.SmokeZ };
                Templates[p.Id] = copy;
                return copy;
            }
            catch
            {
                UnityEngine.Object.Destroy(copy);
                throw;
            }
        }

        private static (Mesh Head, Mesh Cut, Mesh Body, Mesh Foot) Shapes(SmokableProfile p)
        {
            if (!Meshes.TryGetValue(p.Id, out var m) || m.Head == null || m.Cut == null || m.Body == null || m.Foot == null)
            {
                Meshes[p.Id] = m = (CigaretteLook.ToMesh(CigarShape.BuildHead(p, false), $"held_{p.Id}_head"),
                    CigaretteLook.ToMesh(CigarShape.BuildHead(p, true), $"held_{p.Id}_cut"),
                    CigaretteLook.ToMesh(CigarShape.BuildBody(p), $"held_{p.Id}_body"), CigaretteLook.ToMesh(CigarShape.BuildFoot(p), $"held_{p.Id}_foot"));
            }

            return m;
        }

        /// <summary>A new cigar for this smoke: whole again, its leaf in the materials of now (the game's shader comes and goes with a raid),
        /// the coal and ash as a cigarette's.</summary>
        public static void Dress(Transform cigar, SmokableProfile p, bool golden, VariantInfo variant)
        {
            Cut(cigar, false);
            var leaf = CigarLook.Leaf(p, variant);
            var trim = CigarLook.Trim(p, variant);
            cigar.Find("Head").GetComponent<Renderer>().sharedMaterials = new[] { leaf, trim };
            cigar.Find("Paper").GetComponent<Renderer>().sharedMaterial = leaf;
            cigar.Find("Tobacco").GetComponent<Renderer>().sharedMaterial = trim;
            GameFinish.Apply(cigar, 0);
            if (golden)
            {
                var (wrapper, ends) = CigarLook.Gold();
                cigar.Find("Head").GetComponent<Renderer>().sharedMaterials = new[] { wrapper, ends };
                cigar.Find("Paper").GetComponent<Renderer>().sharedMaterial = wrapper;
                cigar.Find("Tobacco").GetComponent<Renderer>().sharedMaterial = ends;
            }
        }

        public static void Cut(Transform cigar, bool cut)
        {
            var head = cigar != null ? cigar.Find("Head") : null;
            var p = Smokable.Of(cigar);
            if (head != null && p.IsCigar)
            {
                var m = Shapes(p);
                head.GetComponent<MeshFilter>().sharedMesh = cut ? m.Cut : m.Head;
            }
        }

        /// <summary>How this box's cigars have come to lie (CigarRest): the same for each of its smokes. A pack can stand for more cigars than a box
        /// holds: the next box is another one.</summary>
        public static int SeedOf(Item pack, CigarBoxDesign box, int packLeft) =>
            pack != null ? (int)CigaretteArt.WearSeed($"{pack.Id}:box{(Math.Max(1, packLeft) - 1) / box.Capacity}") : 0;

        /// <summary>The box in the left hand with `left` in it, the cigar about to be taken (counted) being the hands' own.</summary>
        public static CigarBoxModel Box(Transform hand, CigarBoxDesign design, int left, VariantInfo variant, int seed)
        {
            var old = hand.Find(CigarBoxModel.Name);
            if (old != null)
            {
                old.SetParent(null, false);
                UnityEngine.Object.Destroy(old.gameObject);
            }

            var box = new CigarBoxModel(hand, design, design.Capacity, variant);
            box.Lay(left, seed);
            box.State.Empty(design.TakenAt(left));
            box.Show();
            box.Root.gameObject.SetActive(false);
            return box;
        }
    }
}
