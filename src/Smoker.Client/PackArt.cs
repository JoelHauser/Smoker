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

        /// <summary>The icon cache is keyed by the item's template, and saved to disk: the art file's size and date go into the
        /// key, so a changed PNG draws a new icon instead of the cached one.</summary>
        /// <summary>Bumped when Smoker draws the same art files differently (2: the faces layout's front moved to the icon's
        /// side, and single cigarettes got their brand's paper), so the game's icon cache makes new icons.</summary>
        private const int ArtRevision = 2;

        private static void HashPostfix(Item item, ref int __result)
        {
            var v = item != null ? Backend.VariantOf(item.TemplateId.ToString()) : null;
            if (v == null || (!v.IsSingle && string.IsNullOrEmpty(v.PackTexture) && string.IsNullOrEmpty(v.PackTint) && string.IsNullOrEmpty(v.PackNormal)))
            {
                return;
            }

            var stamp = v.IsSingle
                ? ("cigarette|" + v.Cigarette + "|" + (v.BandColor ?? "")).GetHashCode()
                : ((v.PackTint ?? "") + "|" + (v.PackLayout ?? "") + "|" + (v.PackGloss?.ToString("0.###") ?? "")).GetHashCode();
            var files = v.IsSingle ? new[] { v.PaperTexture, v.FilterTexture, v.FilterEndTexture } : new[] { v.PackTexture, v.PackNormal };
            foreach (var file in files)
            {
                var path = string.IsNullOrEmpty(file) ? null : Path.Combine(ArtFolder, file);
                if (path != null && File.Exists(path))
                {
                    var info = new FileInfo(path);
                    stamp = stamp * 17 ^ info.Length.GetHashCode() ^ info.LastWriteTimeUtc.Ticks.GetHashCode();
                }
            }

            __result ^= (stamp * 31 + 7) ^ (ArtRevision * 486187739);
        }

        public static void Apply(GameObject model, VariantInfo variant)
        {
            if (model == null)
            {
                return;
            }

            var marker = model.GetComponent<PackArtMarker>();
            if (variant != null && variant.IsSingle)
            {
                ApplyCigarette(model, variant, marker);
                return;
            }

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
                // a pooled model may still carry another variant's texture (or a single cigarette's): unset slots go back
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

            SetLayout(model, marker, faces && texture != null ? LayoutFaces : null);
        }

        private const string LayoutFaces = "faces", LayoutCigarette = "cigarette";

        /// <summary>A variant's single cigarette (cigaretteItem): the pooled pack model drawn as that variant's cigarette, its
        /// paper, tipping, filter end and band composed into one texture on the pack's own material (CigaretteItemArt).</summary>
        private static void ApplyCigarette(GameObject model, VariantInfo variant, PackArtMarker marker)
        {
            var texture = CigaretteAtlas(variant);
            if (texture == null)
            {
                return;
            }

            if (marker == null)
            {
                marker = model.AddComponent<PackArtMarker>();
            }

            marker.Property = Shader.PropertyToID("_MainTex");
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var material = r.sharedMaterial;
                if (material == null)
                {
                    continue;
                }

                r.GetPropertyBlock(Block);
                if (material.HasProperty(marker.Property))
                {
                    Block.SetTexture(marker.Property, texture);
                }

                if (material.HasProperty(BumpId))
                {
                    Block.SetTexture(BumpId, ArtFiles.FlatNormal());
                }

                if (material.HasProperty(ColorId))
                {
                    Block.SetColor(ColorId, material.GetColor(ColorId));
                }

                r.SetPropertyBlock(Block);
            }

            SetLayout(model, marker, LayoutCigarette);
        }

        private static readonly Dictionary<string, Texture2D> CigaretteAtlases = new Dictionary<string, Texture2D>();

        private static Texture2D CigaretteAtlas(VariantInfo v)
        {
            var key = $"{v.VariantId}|{v.Cigarette}|{v.PaperTexture}|{v.FilterTexture}|{v.FilterEndTexture}|{v.BandColor}";
            if (CigaretteAtlases.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            try
            {
                var brand = Enum.TryParse(v.Cigarette, true, out Brand b) ? b : Brand.Generic;
                var band = ArtFiles.Hex(v.BandColor) is Color c ? new[] { c.r, c.g, c.b } : CigaretteArt.BandColour(brand);
                var image = CigaretteItemArt.Atlas(
                    ArtFiles.Pixels(v.PaperTexture) ?? CigaretteArt.PaperFor(brand),
                    ArtFiles.Pixels(v.FilterTexture) ?? CigaretteArt.FilterFor(brand),
                    ArtFiles.Pixels(v.FilterEndTexture) ?? CigaretteArt.FilterEndFor(brand),
                    band, CigaretteArt.TobaccoFor(brand), 0.08f);
                var texture = CigaretteLook.Tex("item_cigarette_" + key.GetHashCode().ToString("x8"), () => image);
                CigaretteAtlases[key] = texture;
                return texture;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: the single cigarette of '{v.VariantId}' keeps the pack model ({ex.Message})");
                CigaretteAtlases[key] = null;
                return null;
            }
        }

        /// <summary>The layout: the pack box's mesh swapped for one with Smoker's UVs (PackLayout, "faces") or for the single
        /// cigarette ("cigarette"), on this pooled model only; the originals go back when another layout or none is wanted.
        /// Only meshes the size of the pack box are swapped (the drawn box and its shadow mesh); colliders aren't meshes here
        /// and stay the box.</summary>
        private static void SetLayout(GameObject model, PackArtMarker marker, string layout)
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

                marker.Meshes.Clear();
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
                filter.sharedMesh = layout == LayoutFaces ? FacesMesh(mesh.bounds) : CigaretteMesh(mesh.bounds);
            }
        }

        private static readonly Dictionary<Bounds, Mesh> CigaretteMeshes = new Dictionary<Bounds, Mesh>();

        private static Mesh CigaretteMesh(Bounds b)
        {
            if (!CigaretteMeshes.TryGetValue(b, out var mesh) || mesh == null)
            {
                mesh = CigaretteLook.ToMesh(CigaretteItemArt.Model(b.center.x, b.min.y, b.center.z), "item_cigarette");
                CigaretteMeshes[b] = mesh;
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

        public static bool TryTint(string hex, out Color color)
        {
            var c = ArtFiles.Hex(hex);
            color = c ?? Color.white;
            return c != null;
        }
    }

    /// <summary>Marks a pooled model that carries a variant's art, so a vanilla pack reusing it gets its own look back.</summary>
    internal sealed class PackArtMarker : MonoBehaviour
    {
        public int Property;
        public string Layout;
        public readonly Dictionary<MeshFilter, Mesh> Meshes = new Dictionary<MeshFilter, Mesh>();
    }
}
