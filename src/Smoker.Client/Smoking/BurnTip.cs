using System.Collections.Generic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The burning end's meshes on one cigarette (CigaretteArt.Burn): the char, the coal and the ash, its own three,
    /// rebuilt in place as it burns and destroyed with the object that shows them. Copies of the cigarette (thrown, tapped-off
    /// ash, the armed one) get their own by Freeze.</summary>
    internal sealed class BurnTip : MonoBehaviour
    {
        public BurnTip(System.IntPtr pointer) : base(pointer) { }

        private const float Every = 0.12f;          // seconds between rebuilds at most: about 0.05 mm of burning
        private Mesh _char, _coal, _ash;
        private float _burnt = -1f, _length = -1f, _bend, _next;
        private Vector3 _down;
        private float _share = 1f, _settled = 1f;   // of a cigar's foot alight, and covered with ash (CigarLight)
        private const float EveryLighting = 0.05f;  // ... which moves faster than it burns
        private int _seed = int.MinValue, _shape = -1;
        private bool _stale = true;

        public static BurnTip On(Transform cigarette)
        {
            var t = cigarette.GetComponent<BurnTip>();
            return t != null ? t : cigarette.gameObject.AddComponent<BurnTip>();
        }

        public void Stale() => _stale = true;

        /// <summary>length, bend in metres; down: the ground's direction in the cigarette's frame (across it).</summary>
        public void Set(float burnt, float length, float bend, Vector3 down, int seed, int shape, CigarLight? light = null, bool cigar = false)
        {
            var now = Time.time;
            var share = light?.Share ?? 1f;
            var settled = light?.Settled ?? 1f;
            var fresh = _stale || seed != _seed || shape != _shape || _char == null || _coal == null || _ash == null || share < _share || share >= 1f && _share < 1f ||
                        settled < _settled || settled >= 1f && _settled < 1f;
            if (!fresh && (now < _next || (UMath.Abs(burnt - _burnt) < 5e-4f && UMath.Abs(length - _length) < 2e-5f && UMath.Abs(bend - _bend) < 3e-5f &&
                                           UMath.SqrMagnitude((UMath.Sub(down, _down))) < 4e-4f && UMath.Abs(share - _share) < 1e-4f && settled - _settled < 2e-3f)))
            {
                return;
            }

            (_burnt, _length, _bend, _down, _seed, _shape, _stale, _next) = (burnt, length, bend, down, seed, shape, false, now + (share < 1f ? EveryLighting : Every));
            (_share, _settled) = (share, settled);
            var at = UMath.Atan2(down.y, down.x) / (2f * Mathf.PI);
            Fill(ref _char, CigaretteArt.BurnChar(burnt, seed, Scratch, _char == null, light, cigar), "Scorch");
            Fill(ref _coal, CigaretteArt.BurnCoal(burnt, seed, Scratch, _coal == null, light, cigar), "Ember");
            Fill(ref _ash, CigaretteArt.BurnAsh(burnt, length * 1000f, bend * 1000f, at, seed, shape, Scratch, _ash == null, light, cigar), "Ash");
        }

        private static readonly CigaretteArt.Mesh Scratch = new CigaretteArt.Mesh();      // (the main thread's alone)
        private static readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        private static readonly List<Vector2> Uv = new List<Vector2>();
        private static readonly List<Color32> White = new List<Color32>(), Glowing = new List<Color32>();

        private void Fill(ref Mesh mesh, CigaretteArt.Mesh from, string part)
        {
            V.Clear();
            N.Clear();
            Uv.Clear();
            for (var i = 0; i < from.Count; i++)
            {
                V.Add(new Vector3 { x = from.Vertices[i * 3], y = from.Vertices[i * 3 + 1], z = from.Vertices[i * 3 + 2] });
                N.Add(new Vector3 { x = from.Normals[i * 3], y = from.Normals[i * 3 + 1], z = from.Normals[i * 3 + 2] });
                Uv.Add(new Vector2 { x = from.Uvs[i * 2], y = from.Uvs[i * 2 + 1] });
            }

            var made = mesh == null;
            if (made)
            {
                mesh = new Mesh { name = "smoker_burn_" + part };
                mesh.MarkDynamic();
            }

            mesh.vertices = V.ToArray();
            mesh.normals = N.ToArray();
            mesh.uv = Uv.ToArray();
            while (White.Count < from.Count)
            {
                White.Add(new Color32 { r = 255, g = 255, b = 255, a = 255 });        // TipGlow's additive shader multiplies by them (none read as black)
            }

            if (from.Glows.Count == from.Count)
            {
                Glowing.Clear();
                foreach (var g in from.Glows)
                {
                    var b = (byte)UMath.RoundToInt(255f * UMath.Clamp01(g));
                    Glowing.Add(new Color32 { r = b, g = b, b = b, a = 255 });
                }

                mesh.colors32 = Glowing.ToArray();
            }
            else
            {
                mesh.colors32 = White.GetRange(0, from.Count).ToArray();
            }

            if (made)
            {
                mesh.SetTriangles(from.Submeshes[0].ToArray(), 0, true);
            }

            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var filter = transform.Find(part)?.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != mesh)
            {
                filter.sharedMesh = mesh;
            }
        }

        /// <summary>A copy of a cigarette (or of one of its parts): its own copies of the burning end's meshes, so the one it was
        /// copied from can go on burning and be destroyed; a burn going on with it starts its own.</summary>
        public static void Freeze(Transform copy)
        {
            var old = copy.GetComponent<BurnTip>();
            if (old != null)
            {
                old._char = old._coal = old._ash = null;         // (the original's: not this one's to destroy)
                DestroyImmediate(old);
            }

            var kept = new List<Mesh>();
            foreach (var f in copy.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh != null && f.sharedMesh.name.StartsWith("smoker_burn_"))
                {
                    var m = Instantiate(f.sharedMesh);
                    m.name = f.sharedMesh.name;
                    f.sharedMesh = m;
                    kept.Add(m);
                }
            }

            if (kept.Count > 0)
            {
                copy.gameObject.AddComponent<OwnedMeshes>().Meshes = kept;
            }
        }

        private void OnDestroy()
        {
            foreach (var m in new[] { _char, _coal, _ash })
            {
                if (m != null)
                {
                    Destroy(m);
                }
            }
        }
    }

    /// <summary>Meshes that go when this object does.</summary>
    internal sealed class OwnedMeshes : MonoBehaviour
    {
        public OwnedMeshes(System.IntPtr pointer) : base(pointer) { }

        // (not serialized: a copy of this object must not take the original's meshes for its own)
        [System.NonSerialized] public List<Mesh> Meshes = new List<Mesh>();

        private void OnDestroy()
        {
            foreach (var m in Meshes)
            {
                if (m != null)
                {
                    Destroy(m);
                }
            }
        }
    }
}
