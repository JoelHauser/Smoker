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

        public static void Patch(Harmony harmony)
        {
            var create = AccessTools.Method(typeof(ObjectsFactory), nameof(ObjectsFactory.CreateItemAsync));
            if (create == null)
            {
                SmokerPlugin.Log.LogWarning("Smoker: ObjectsFactory.CreateItemAsync not found: pack artwork is off");
                return;
            }

            harmony.Patch(create, postfix: new HarmonyMethod(typeof(PackArt), nameof(CreatePostfix)));
            var hash = AccessTools.Method(typeof(IconsHash), nameof(IconsHash.HashForItem));
            if (hash != null)
            {
                harmony.Patch(hash, postfix: new HarmonyMethod(typeof(PackArt), nameof(HashPostfix)));
            }
        }

        private static void CreatePostfix(Item item, ref Task<GameObject> __result)
        {
            // only cigarette packs can share a model with a variant: every other item is left completely alone
            if (item == null || __result == null || !Backend.PackIds.Contains(item.TemplateId.ToString()))
            {
                return;
            }

            __result = Dress(__result, item);
        }

        /// <summary>No await here: ObjectsFactory.CreateItem blocks the main thread on this task (.Result), and an await would
        /// queue its continuation to that same blocked thread. A finished task is dressed on the spot; otherwise the dressing
        /// runs inline on the thread that finishes the model (EFT's jobs finish on the main thread).</summary>
        private static Task<GameObject> Dress(Task<GameObject> creating, Item item)
        {
            var variant = Backend.VariantOf(item.TemplateId.ToString());
            if (creating.IsCompleted)
            {
                if (creating.Status == TaskStatus.RanToCompletion)
                {
                    Safe(creating.Result, variant, item);
                }

                return creating;
            }

            return creating.ContinueWith(t =>
            {
                var model = t.GetAwaiter().GetResult();
                Safe(model, variant, item);
                return model;
            }, TaskContinuationOptions.ExecuteSynchronously);
        }

        private static void Safe(GameObject model, VariantInfo variant, Item item)
        {
            try
            {
                Apply(model, variant);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: pack artwork for {item.TemplateId} failed: {ex.Message}");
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
                if (material.HasProperty(property) && (texture ?? material.GetTexture(property)) is Texture main)
                {
                    Block.SetTexture(property, main);
                }

                if (material.HasProperty(BumpId) && (normal ?? material.GetTexture(BumpId)) is Texture bump)
                {
                    Block.SetTexture(BumpId, bump);
                }

                if (material.HasProperty(ColorId))
                {
                    Block.SetColor(ColorId, material.GetColor(ColorId) * (tint ?? Color.white));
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
                    Block.SetColor(ColorId, material.GetColor(ColorId) * tint.Value);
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
                if (marker.Meshes.ContainsKey(filter) || mesh == null || !PackLayout.IsPackBox(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z))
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
                    var was = new Bounds(c.center, c.size);
                    marker.Colliders[c] = was;
                    c.size = new Vector3(box.Width, box.Height, box.Length);
                    c.center = new Vector3(was.center.x, was.min.y + box.Height * 0.5f, was.center.z);
                }
            }
        }

        private static readonly Dictionary<(string, Bounds), Mesh> BoxMeshes = new Dictionary<(string, Bounds), Mesh>();

        private static Mesh BoxMesh(CigarBoxDesign box, Bounds b)
        {
            if (!BoxMeshes.TryGetValue((box.Id, b), out var mesh) || mesh == null)
            {
                mesh = CigaretteLook.ToMesh(CigarBoxShape.AsPack(box, b.center.x, b.min.y, b.center.z), "pack_box_" + box.Id);
                BoxMeshes[(box.Id, b)] = mesh;
            }

            return mesh;
        }

        private static readonly Dictionary<Bounds, Mesh> FaceMeshes = new Dictionary<Bounds, Mesh>();

        private static Mesh FacesMesh(Bounds b)
        {
            if (!FaceMeshes.TryGetValue(b, out var mesh) || mesh == null)
            {
                mesh = CigaretteLook.ToMesh(PackLayout.Box(b.min.x, b.max.x, b.min.y, b.max.y, b.min.z, b.max.z), "pack_faces");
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
                if (material.HasProperty(marker.Property) && material.GetTexture(marker.Property) is Texture original)
                {
                    Block.SetTexture(marker.Property, original);
                }

                if (material.HasProperty(BumpId) && material.GetTexture(BumpId) is Texture bump)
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
        public int Property;
        public string Layout;
        public readonly Dictionary<MeshFilter, Mesh> Meshes = new Dictionary<MeshFilter, Mesh>();
        public readonly Dictionary<BoxCollider, Bounds> Colliders = new Dictionary<BoxCollider, Bounds>();
    }
}
