using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>One cigar as an object: CigarShape's mesh, its materials, and empty children where things meet it: Mouth (where the lips
    /// close), Grip, Ember and Smoke. Its root is the mouth end, +Z along it to the foot, the band's medallion up (+Y).</summary>
    internal static class CigarModel
    {
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Transform Build(Transform parent, string name, SmokableProfile p, bool cut, bool inBox, VariantInfo variant = null)
        {
            var t = Hierarchy.MeshChild(parent, name);
            Shape(t, p, cut, inBox);
            Dress(t, p, variant);
            foreach (var (point, z) in new[] { ("Mouth", p.LipDepth), ("Grip", p.GripZ), ("Ember", p.EmberZ), ("Smoke", p.SmokeZ) })
            {
                if (!inBox)
                {
                    Point(t, point, new Vector3 { x = 0f, y = 0f, z = z });
                }
            }

            return t;
        }

        public static void Shape(Transform cigar, SmokableProfile p, bool cut, bool inBox)
        {
            var key = $"cigar_{p.Id}{(cut ? "_cut" : "")}{(inBox ? "_box" : "")}";
            if (!Meshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                Meshes[key] = mesh = CigaretteLook.ToMesh(inBox ? CigarShape.Build(p, cut, CigarShape.BoxSides, CigarShape.BoxRings) : CigarShape.Build(p, cut), key);
            }

            cigar.GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>Its materials as they are now (the game's shader comes and goes with a raid's bundles).</summary>
        public static void Dress(Transform cigar, SmokableProfile p, VariantInfo variant = null)
        {
            var r = cigar.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { CigarLook.Leaf(p, variant), CigarLook.Trim(p, variant) };
            CigaretteLook.InWorldLight(r);
        }

        public static Transform Point(Transform parent, string name, Vector3 at)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }

            t.localPosition = at;
            return t;
        }
    }

    /// <summary>A cigar box as an object: the body, the lid on its hinge, a cigar in every slot (each its own object), and the hands'
    /// points (CigarBoxDesign.Points). Show draws it as its State says; nothing else turns a cigar on or off.</summary>
    internal sealed class CigarBoxModel
    {
        private static readonly Dictionary<string, (Mesh Body, Mesh Lid)> Meshes = new Dictionary<string, (Mesh, Mesh)>();

        public const string Name = "SmokerCigarBox";

        public readonly CigarBoxDesign Design;
        public readonly CigarBoxState State;
        public readonly Transform Root, Lid;
        private readonly Transform _body, _panel;
        private readonly Transform[] _cigars;
        private readonly VariantInfo _variant;
        private CigarGive _give;
        private float _since = float.MinValue;

        public CigarBoxModel(Transform parent, CigarBoxDesign design, int count, VariantInfo variant = null)
        {
            _variant = variant;
            Design = design;
            State = new CigarBoxState(design, count);
            Root = new GameObject(Name).transform;
            Root.SetParent(parent, false);
            Root.gameObject.layer = parent.gameObject.layer;
            if (!Meshes.TryGetValue(design.Id, out var mesh) || mesh.Body == null || mesh.Lid == null)
            {
                Meshes[design.Id] = mesh = (CigaretteLook.ToMesh(CigarBoxShape.Body(design), "box_" + design.Id), CigaretteLook.ToMesh(CigarBoxShape.Lid(design), "boxlid_" + design.Id));
            }

            _body = Hierarchy.MeshChild(Root, "Body");
            _body.GetComponent<MeshFilter>().sharedMesh = mesh.Body;
            Lid = CigarModel.Point(Root, "LidPivot", V(design.Hinge));
            Lid.gameObject.layer = Root.gameObject.layer;
            _panel = Hierarchy.MeshChild(Lid, "Lid");
            _panel.GetComponent<MeshFilter>().sharedMesh = mesh.Lid;
            _cigars = new Transform[design.Capacity];
            for (var i = 0; i < _cigars.Length; i++)
            {
                _cigars[i] = CigarModel.Build(Root, "Cigar" + i, design.Cigar, false, true, variant);
            }

            foreach (var (name, at, onLid) in design.Points())
            {
                CigarModel.Point(onLid ? Lid : Root, name, onLid ? V(at - design.Hinge) : V(at));
            }

            Dress();
            Show();
        }

        public static Vector3 V(CigaretteArt.V3 v) => new Vector3 { x = v.X, y = v.Y, z = v.Z };

        public void Dress()
        {
            foreach (var part in new[] { _body, _panel })
            {
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterial = CigarLook.Box(Design, _variant);
                CigaretteLook.InWorldLight(r);
            }

            foreach (var c in _cigars)
            {
                CigarModel.Dress(c, Design.Cigar, _variant);
            }
        }

        /// <summary>`left` in it as a smoke starts, the one it takes counted, lying as this box's cigars do by now (CigarRest). The seed is the box's own, the
        /// same for all of its smokes.</summary>
        public void Lay(int left, int seed)
        {
            left = Math.Max(0, Math.Min(Design.Capacity, left));
            State.FillAround(left);
            _give = new CigarGive(Design, left, seed);
            Since(float.MinValue);
        }

        /// <summary>The cigars as they lie this long after the pull (s; negative before it). False when nothing has moved: no need to Show.</summary>
        public bool Since(float pull)
        {
            var at = UMath.Clamp(pull, CigarGive.Shutting, CigarGive.Still);
            if (_give == null || at == _since)
            {
                return false;
            }

            _since = at;
            _give.At(at);
            return true;
        }

        /// <summary>Drawn as State says. Shut, what is inside isn't drawn at all. `spread` and `raise` (m) move the cigars apart and up,
        /// for trying out their places.</summary>
        public void Show(float spread = 0f, float raise = 0f)
        {
            Lid.localRotation = Quaternion.AngleAxis(State.Lid, UMath.Vector3Right);
            for (var i = 0; i < _cigars.Length; i++)
            {
                var shown = State.Has(i) && !State.Shut;
                if (_cigars[i].gameObject.activeSelf != shown)
                {
                    _cigars[i].gameObject.SetActive(shown);
                }

                var lie = _give != null ? _give.Lies[i] : CigarRest.InSlot(Design, i);
                var at = V(lie.Mouth);
                var along = V(lie.Axis(Design.Cigar.Length));
                at.x += (i % Design.Columns - (Design.Columns - 1) * 0.5f) * spread;
                at.y += raise * (i / Design.Columns + 1);
                _cigars[i].SetLocalPositionAndRotation(at, Quaternion.LookRotation(along, UMath.Vector3Up) * Quaternion.AngleAxis(lie.Roll, UMath.Vector3Forward));
            }
        }
    }
}
