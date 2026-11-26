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
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public static string ArtFolder => Path.Combine(BepInEx.Paths.PluginPath, "Smoker", "art");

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
        private static void HashPostfix(Item item, ref int __result)
        {
            var v = item != null ? Backend.VariantOf(item.TemplateId.ToString()) : null;
            if (v == null || (string.IsNullOrEmpty(v.PackTexture) && string.IsNullOrEmpty(v.PackTint)))
            {
                return;
            }

            var stamp = (v.PackTint ?? "").GetHashCode();
            var path = string.IsNullOrEmpty(v.PackTexture) ? null : Path.Combine(ArtFolder, v.PackTexture);
            if (path != null && File.Exists(path))
            {
                var info = new FileInfo(path);
                stamp ^= info.Length.GetHashCode() ^ info.LastWriteTimeUtc.Ticks.GetHashCode();
            }

            __result ^= stamp * 31 + 7;
        }

        public static void Apply(GameObject model, VariantInfo variant)
        {
            if (model == null)
            {
                return;
            }

            var marker = model.GetComponent<PackArtMarker>();
            var texture = variant != null ? Load(variant.PackTexture) : null;
            var tint = variant != null && TryTint(variant.PackTint, out var c) ? c : (Color?)null;
            if (texture == null && tint == null)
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
                if (texture != null && material.HasProperty(property))
                {
                    Block.SetTexture(property, texture);
                }

                if (tint != null && material.HasProperty(ColorId))
                {
                    Block.SetColor(ColorId, material.GetColor(ColorId) * tint.Value);
                }

                r.SetPropertyBlock(Block);
            }
        }

        private static void Restore(GameObject model, PackArtMarker marker)
        {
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

                if (material.HasProperty(ColorId))
                {
                    Block.SetColor(ColorId, material.GetColor(ColorId));
                }

                r.SetPropertyBlock(Block);
            }
        }

        /// <summary>Loads an art file once and keeps it (one texture per file, shared by every model of that variant).
        /// A missing or unreadable file is reported once and the pack keeps the base artwork.</summary>
        private static Texture2D Load(string file)
        {
            if (string.IsNullOrEmpty(file))
            {
                return null;
            }

            if (Textures.TryGetValue(file, out var cached))
            {
                return cached;
            }

            Texture2D texture = null;
            var path = Path.Combine(ArtFolder, file);
            try
            {
                if (!File.Exists(path))
                {
                    Report(file, $"pack artwork {path} not found: the pack keeps its base artwork");
                }
                else
                {
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "smoker_pack_" + Path.GetFileNameWithoutExtension(file) };
                    if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), true))
                    {
                        UnityEngine.Object.Destroy(texture);
                        texture = null;
                        Report(file, $"pack artwork {path} is not a readable PNG/JPG: the pack keeps its base artwork");
                    }
                    else
                    {
                        texture.anisoLevel = 4;
                        SmokerPlugin.Log.LogInfo($"Smoker: pack artwork {file} loaded ({texture.width}x{texture.height})");
                    }
                }
            }
            catch (Exception ex)
            {
                Report(file, $"pack artwork {path} could not be read ({ex.Message})");
                texture = null;
            }

            Textures[file] = texture;
            return texture;
        }

        private static void Report(string key, string message)
        {
            if (Reported.Add(key))
            {
                SmokerPlugin.Log.LogWarning("Smoker: " + message);
            }
        }

        public static bool TryTint(string hex, out Color color)
        {
            color = Color.white;
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out color);
        }
    }

    /// <summary>Marks a pooled model that carries a variant's art, so a vanilla pack reusing it gets its own look back.</summary>
    internal sealed class PackArtMarker : MonoBehaviour
    {
        public int Property;
    }
}
