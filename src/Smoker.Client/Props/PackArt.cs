using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A variant's own pack artwork (look.packTexture, a PNG/JPG in BepInEx/plugins/Smoker/art) and colour
    /// (look.packTint), on that variant's models only. Every item model (inventory icon, inspect, loot in the world) comes
    /// out of ObjectsFactory.CreateItemAsync, from a pool shared by every item with the same prefab: a variant shares its base
    /// pack's prefab, so nothing may change the shared material. The art goes on each renderer through a
    /// MaterialPropertyBlock, set every time a variant's model is handed out and put back (to the material's own values)
    /// when a vanilla pack gets a model that once carried art.</summary>
    internal static class PackArt
    {
        private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BumpId = Shader.PropertyToID("_BumpMap");

        public static string ArtFolder => ArtFiles.Folder;

        public static void Patch()
        {
            var create = AccessTools.Method(typeof(ObjectsFactory), nameof(ObjectsFactory.CreateItemAsync));
            if (create == null)
            {
                SmokerPlugin.Logger.LogWarning("Smoker: ObjectsFactory.CreateItemAsync not found: pack artwork is off");
                return;
            }

            new CreatePatch(create).TryEnable();
            // SPT 5: HashForItem (4.1's target) is inlined into IconsHash.GetAllItemHashes, so a patch on it never runs and a changed
            // pack kept its old icon. GetItemHash, what the icons are filed under, has callers of its own: patched there instead.
            var hash = AccessTools.Method(typeof(IconsHash), nameof(IconsHash.GetItemHash));
            if (hash != null)
            {
                new HashPatch(hash).TryEnable();
            }
        }

        /// <summary>ObjectsFactory.CreateItemAsync (SPT 5: ModulePatch, one class per target).</summary>
        private sealed class CreatePatch : SmokerTargetPatch
        {
            internal CreatePatch(System.Reflection.MethodBase target) : base(target)
            {
            }

            [PatchPostfix]
            private static void Postfix(Item item, Il2CppSystem.Threading.Tasks.Task<GameObject> __result) => CreatePostfix(item, __result);
        }

        /// <summary>IconsHash.GetItemHash.</summary>
        private sealed class HashPatch : SmokerTargetPatch
        {
            internal HashPatch(System.Reflection.MethodBase target) : base(target)
            {
            }

            [PatchPostfix]
            private static void Postfix(Item item, ref int __result) => HashPostfix(item, ref __result);
        }

        /// <summary>SPT 5: the game's task is an IL2CPP Task&lt;GameObject&gt;, and ObjectsFactory.CreateItem blocks the main thread on
        /// its .Result. 4.1 handed back a continuation that dressed the model on the thread finishing it; here the game's own task
        /// is never replaced (no deadlock, no Unity call off the main thread): a finished model is dressed on the spot, an
        /// unfinished one on the main thread the first frame it is done (Pump, from RaidTracker.Update).</summary>
        private static void CreatePostfix(Item item, Il2CppSystem.Threading.Tasks.Task<GameObject> __result)
        {
            // only cigarette packs can share a model with a variant: every other item is left completely alone
            if (item == null || __result == null || !Backend.PackIds.Contains(item.TemplateId.ToString()))
            {
                return;
            }

            var variant = Backend.VariantOf(item.TemplateId.ToString());
            if (__result.IsCompleted)
            {
                if (__result.Status == Il2CppSystem.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    Safe(__result.Result, variant, item);
                }

                return;
            }

            Pending.Add((__result, variant, item));
            if (!_loggedDeferred && SmokerPlugin.DebugLog.Value)
            {
                _loggedDeferred = true;
                SmokerPlugin.Logger.LogInfo("Smoker: a pack model was still loading when asked for: dressed the frame it is done");
            }
        }

        private static readonly List<(Il2CppSystem.Threading.Tasks.Task<GameObject> Task, VariantInfo Variant, Item Item)> Pending =
            new List<(Il2CppSystem.Threading.Tasks.Task<GameObject>, VariantInfo, Item)>();
        private static bool _loggedDeferred;

        /// <summary>Every frame: the models that have finished loading since, dressed.</summary>
        public static void Pump()
        {
            for (var i = Pending.Count - 1; i >= 0; i--)
            {
                var (task, variant, item) = Pending[i];
                if (!task.IsCompleted)
                {
                    continue;
                }

                Pending.RemoveAt(i);
                if (task.Status == Il2CppSystem.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    Safe(task.Result, variant, item);
                }
            }
        }
        private static void Safe(GameObject model, VariantInfo variant, Item item)
        {
            try
            {
                Apply(model, variant);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: pack artwork for {item.TemplateId} failed: {ex.Message}");
            }
        }

        /// <summary>Bumped when Smoker draws the same art files differently (2: the faces layout's front moved to the icon's
        /// side; 3: the item's size is in the key), so the game's icon cache makes new icons.</summary>
        private const int ArtRevision = 3;

        /// <summary>The icon cache is keyed by the item's template, and saved to disk: the art file's size and date and the item's
        /// width and height go into the key, so a changed PNG or a resized box draws a new icon instead of the cached one (a box
        /// made smaller kept its old, bigger icon over its cells, 2026-12-26).</summary>
        private static void HashPostfix(Item item, ref int __result)
        {
            var v = item != null ? Backend.VariantOf(item.TemplateId.ToString()) : null;
            if (v == null || (string.IsNullOrEmpty(v.PackTexture) && string.IsNullOrEmpty(v.PackTint) && string.IsNullOrEmpty(v.PackNormal) && string.IsNullOrEmpty(v.Cigar)))
            {
                return;
            }

            __result ^= Stamp(v, item.Width, item.Height);
        }

        private static readonly Dictionary<string, (int At, int Stamp)> Stamps = new Dictionary<string, (int, int)>();

        /// <summary>The art's part of the icon key. The files are looked at on disk at most every 5 s per variant.</summary>
        private static int Stamp(VariantInfo v, int width, int height)
        {
            var now = Environment.TickCount;
            lock (Stamps)
            {
                if (Stamps.TryGetValue(v.ItemId, out var known) && unchecked(now - known.At) < 5000)
                {
                    return known.Stamp;
                }
            }

            var stamp = StableHash.Of((v.PackTint ?? "") + "|" + (v.PackLayout ?? "") + "|" + (v.PackGloss?.ToString("0.###") ?? "") + (string.IsNullOrEmpty(v.Cigar) ? "" : "|" + v.Cigar) + "|" + width + "x" + height);
            var files = new[] { v.PackTexture, v.PackNormal, v.CigarBoxTexture, v.CigarBoxNormal };
            foreach (var file in files)
            {
                var path = string.IsNullOrEmpty(file) ? null : Path.Combine(ArtFolder, file);
                if (path != null && File.Exists(path))
                {
                    var info = new FileInfo(path);
                    stamp = stamp * 17 ^ info.Length.GetHashCode() ^ info.LastWriteTimeUtc.Ticks.GetHashCode();
                }
            }

            stamp = (stamp * 31 + 7) ^ (ArtRevision * 486187739);
            lock (Stamps)
            {
                Stamps[v.ItemId] = (now, stamp);
            }

            return stamp;
        }

        public static void Apply(GameObject model, VariantInfo variant)
        {
            if (model == null)
            {
                return;
            }

            var marker = model.GetComponent<PackArtMarker>();

            var faces = variant != null && string.Equals(variant.PackLayout, "faces", StringComparison.OrdinalIgnoreCase);
            var texture = variant != null ? ArtFiles.Colour(variant.PackTexture, variant.PackGloss, ArtFiles.VanillaPackGloss) : null;
            var normal = variant != null ? ArtFiles.Normal(variant.PackNormal) : null;
            var tint = variant != null ? ArtFiles.Hex(variant.PackTint) : null;
            // the faces layout only makes sense with artwork drawn for it: without the texture the atlas UVs stay
            faces &= texture != null;
            if (faces && normal == null)
            {
                normal = ArtFiles.FlatNormal();
            }

            var box = CigarBoxDesign.For(variant?.Cigar);
            if (box != null)
            {
                (texture, normal) = CigarLook.BoxMaps(box, variant);
                faces = false;
            }

            if (texture == null && tint == null && normal == null)
            {
                if (marker != null)
                {
                    Restore(model, marker);
                    UnityEngine.Object.Destroy(marker);
                }

                return;
            }

            if (marker == null)
            {
                marker = model.AddComponent<PackArtMarker>();
            }

            var property = Shader.PropertyToID(string.IsNullOrEmpty(variant.TextureProperty) ? "_MainTex" : variant.TextureProperty);
            marker.Property = property;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var material = r.sharedMaterial;
                if (material == null)
                {
                    continue;
                }

                r.GetPropertyBlock(Block);
                // a pooled model may still carry another variant's texture: unset slots go back
                // to the material's own
                if (material.HasProperty(property) && (texture ?? material.GetTexture(property))?.TryCast<Texture>() is Texture main)
                {
                    Block.SetTexture(property, main);
                }

                if (material.HasProperty(BumpId) && (normal ?? material.GetTexture(BumpId))?.TryCast<Texture>() is Texture bump)
                {
                    Block.SetTexture(BumpId, bump);
                }

                if (material.HasProperty(ColorId))
                {
                    Block.SetColor(ColorId, UMath.Mul(material.GetColor(ColorId), (tint ?? UMath.ColorWhite)));
                }

                r.SetPropertyBlock(Block);
            }

            SetLayout(model, marker, box != null ? LayoutBox + box.Id : faces && texture != null ? LayoutFaces : null, box);
        }

        /// <summary>A variant's art, tint and normal map on these renderers (the pack in the hands: its UVs already in the
        /// variant's layout), by property block; a vanilla pack (no variant, or one without a look) keeps its material's own.</summary>
        public static void ApplyTo(IEnumerable<Renderer> renderers, VariantInfo variant)
        {
            var faces = variant != null && string.Equals(variant.PackLayout, "faces", StringComparison.OrdinalIgnoreCase);
            var texture = variant != null ? ArtFiles.Colour(variant.PackTexture, variant.PackGloss, ArtFiles.VanillaPackGloss) : null;
            var normal = variant != null ? ArtFiles.Normal(variant.PackNormal) : null;
            var tint = variant != null ? ArtFiles.Hex(variant.PackTint) : null;
            if (faces && texture != null && normal == null)
            {
                normal = ArtFiles.FlatNormal();
            }

            var property = Shader.PropertyToID(variant == null || string.IsNullOrEmpty(variant.TextureProperty) ? "_MainTex" : variant.TextureProperty);
            foreach (var r in renderers)
            {
                if (r == null)
                {
                    continue;
                }

                Block.Clear();
                if (texture == null && tint == null && normal == null)
                {
                    r.SetPropertyBlock(Block, 0);         // (a pooled pack may still carry a variant's art: back to the material's own)
                    continue;
                }

                var material = r.sharedMaterial;
                if (material != null && material.HasProperty(property) && texture != null)
                {
                    Block.SetTexture(property, texture);
                }

                if (material != null && material.HasProperty(BumpId) && normal != null)
                {
                    Block.SetTexture(BumpId, normal);
                }

                if (material != null && material.HasProperty(ColorId) && tint != null)
                {
                    Block.SetColor(ColorId, UMath.Mul(material.GetColor(ColorId), tint.Value));
                }

                r.SetPropertyBlock(Block, 0);         // the outer walls only (submesh 1 is the plain card inside)
            }
        }

        private const string LayoutFaces = "faces", LayoutBox = "box_";

        /// <summary>The layout: the pack box's mesh swapped for one with Smoker's UVs (PackLayout, "faces"), on this pooled
        /// model only; the originals go back when another layout or none is wanted.
        /// Only meshes the size of the pack box are swapped (the drawn box and its shadow mesh); colliders aren't meshes here
        /// and stay the box. `box`: the shut cigar box instead, the pack's collider then its size too.</summary>
        private static void SetLayout(GameObject model, PackArtMarker marker, string layout, CigarBoxDesign box = null)
        {
            if (marker.Layout != layout)
            {
                foreach (var pair in marker.Meshes)
                {
                    if (pair.Key != null)
                    {
                        pair.Key.sharedMesh = pair.Value;
                    }
                }

                foreach (var pair in marker.Colliders)
                {
                    if (pair.Key != null)
                    {
                        (pair.Key.center, pair.Key.size) = (pair.Value.center, pair.Value.size);
                    }
                }

                marker.Meshes.Clear();
                marker.Colliders.Clear();
                marker.Layout = layout;
            }

            if (layout == null)
            {
                return;
            }

            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (marker.Meshes.ContainsKey(filter) || mesh == null || !PackLayout.IsPackBox(UMath.Size(mesh.bounds).x, UMath.Size(mesh.bounds).y, UMath.Size(mesh.bounds).z))
                {
                    continue;
                }

                marker.Meshes[filter] = mesh;
                filter.sharedMesh = box != null ? BoxMesh(box, mesh.bounds) : FacesMesh(mesh.bounds);
            }

            if (box == null)
            {
                return;
            }

            foreach (var c in model.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!marker.Colliders.ContainsKey(c) && PackLayout.IsPackBox(c.size.x, c.size.y, c.size.z))
                {
                    var (at, size) = (c.center, c.size);
                    marker.Colliders[c] = (at, size);
                    c.size = new Vector3 { x = box.Width, y = box.Height, z = box.Length };
                    c.center = new Vector3 { x = at.x, y = at.y + (box.Height - size.y) * 0.5f, z = at.z };
                }
            }
        }

        private static readonly Dictionary<(string, Bounds), Mesh> BoxMeshes = new Dictionary<(string, Bounds), Mesh>();

        private static Mesh BoxMesh(CigarBoxDesign box, Bounds b)
        {
            if (!BoxMeshes.TryGetValue((box.Id, b), out var mesh) || mesh == null)
            {
                mesh = CigaretteLook.ToMesh(CigarBoxShape.AsPack(box, (UMath.Min(b).x + UMath.Max(b).x) * 0.5f, UMath.Min(b).y, (UMath.Min(b).z + UMath.Max(b).z) * 0.5f), "pack_box_" + box.Id);
                BoxMeshes[(box.Id, b)] = mesh;
            }

            return mesh;
        }

        private static readonly Dictionary<Bounds, Mesh> FaceMeshes = new Dictionary<Bounds, Mesh>();

        private static Mesh FacesMesh(Bounds b)
        {
            if (!FaceMeshes.TryGetValue(b, out var mesh) || mesh == null)
            {
                mesh = CigaretteLook.ToMesh(PackLayout.Box(UMath.Min(b).x, UMath.Max(b).x, UMath.Min(b).y, UMath.Max(b).y, UMath.Min(b).z, UMath.Max(b).z), "pack_faces");
                FaceMeshes[b] = mesh;
            }

            return mesh;
        }

        private static void Restore(GameObject model, PackArtMarker marker)
        {
            SetLayout(model, marker, null);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var material = r.sharedMaterial;
                if (material == null)
                {
                    continue;
                }

                r.GetPropertyBlock(Block);
                if (material.HasProperty(marker.Property) && material.GetTexture(marker.Property)?.TryCast<Texture>() is Texture original)
                {
                    Block.SetTexture(marker.Property, original);
                }

                if (material.HasProperty(BumpId) && material.GetTexture(BumpId)?.TryCast<Texture>() is Texture bump)
                {
                    Block.SetTexture(BumpId, bump);
                }

                if (material.HasProperty(ColorId))
                {
                    Block.SetColor(ColorId, material.GetColor(ColorId));
                }

                r.SetPropertyBlock(Block);
            }
        }

    }

    /// <summary>Marks a pooled model that carries a variant's art, so a vanilla pack reusing it gets its own look back.</summary>
    internal sealed class PackArtMarker : MonoBehaviour
    {
        public PackArtMarker(System.IntPtr pointer) : base(pointer) { }

        public int Property;
        public string Layout;
        public readonly Dictionary<MeshFilter, Mesh> Meshes = new Dictionary<MeshFilter, Mesh>();
        public readonly Dictionary<BoxCollider, (Vector3 center, Vector3 size)> Colliders = new Dictionary<BoxCollider, (Vector3 center, Vector3 size)>();
    }
}
