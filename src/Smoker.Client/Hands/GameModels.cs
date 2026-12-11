using System;
using System.Collections.Generic;
using System.Linq;
using SPTushonka.Reflection.Il2Cpp;
using Comfort.Common;
using Diz.Jobs;
using Diz.Resources;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The game's own models the props borrow, loaded with the game's loader at each raid start (RaidTracker): the
    /// Crickent (the held disposable's fallback model) and the ignition tools' materials (ToolLook dresses their parts with
    /// them). The bundles go into the Raid pools, which the game unloads after the raid, so what was cached is checked and
    /// reloaded every time.</summary>
    internal static class GameModels
    {
        private const string CrickentBundle = "assets/content/items/barter/lighters/item_crickent.bundle";

        private static readonly (Tool Tool, string Bundle)[] ToolBundles =
        {
            (Tool.Zibbo, "assets/content/items/barter/lighters/item_zibbo.bundle"),
            (Tool.GoldZibbo, "assets/content/items/barter/lighters/item_zibbo_gold.bundle"),
            (Tool.SurvL, "assets/content/items/barter/item_barter_flammable_survlighter/item_barter_flammable_survlighter.bundle"),
        };

        // The game's classic matchbox: not a tool here, only the material the cigarettes' finish is cloned from (GameFinish).
        private const string FinishDonorBundle = "assets/content/items/barter/matches/item_matches.bundle";

        /// <summary>The matchbox's LOD0 materials once loaded (GameFinish.Donor reads [0]); dropped when the raid's bundles unload.</summary>
        internal static Material[] FinishDonor;

        private static Mesh _crickentMesh;
        private static Material[] _crickentMaterials;
        private static bool _crickentLoading, _toolsLoading;

        public static async void PreloadLighter()
        {
            if ((_crickentMesh != null && _crickentMaterials != null && _crickentMaterials.All(m => m != null)) || _crickentLoading)
            {
                return;
            }

            if (!Singleton<ObjectsFactory>.Instantiated)
            {
                SmokerPlugin.Logger.LogWarning("Smoker: the game's object factory isn't up, the Crickent fallback model isn't loaded");
                return;
            }

            _crickentLoading = true;
            try
            {
                await Load(new[] { CrickentBundle });
                var renderer = Renderer(Singleton<IEasyAssets>.Instance.GetAsset<GameObject>(CrickentBundle));
                if (renderer != null)
                {
                    _crickentMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    _crickentMaterials = renderer.sharedMaterials;
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: Crickent lighter model {(renderer != null ? "loaded" : "not found")}");
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: could not load the Crickent lighter model: {ex.Message}");
            }
            finally
            {
                _crickentLoading = false;
            }
        }

        /// <summary>Each ignition tool's LOD0 materials (shaders, normal and specular maps), shared and never modified, for
        /// ToolLook. Until (or unless) this finishes the tools are the procedural models.</summary>
        public static async void PreloadTools()
        {
            // the golden cigarette's maps and the wear variants (worker threads, once a session): ready before the first smoke
            CigaretteArt.PrewarmGold();
            CigaretteArt.PrewarmWear();
            foreach (var dead in ToolLook.GameMaterials.Where(kv => kv.Value == null || kv.Value.Length == 0 || kv.Value[0] == null)
                         .Select(kv => kv.Key).ToList())
            {
                ToolLook.GameMaterials.Remove(dead);
            }

            if (FinishDonor != null && (FinishDonor.Length == 0 || FinishDonor[0] == null))
            {
                FinishDonor = null;
            }

            var wanted = ToolBundles.Where(b => !ToolLook.GameMaterials.ContainsKey(b.Tool)).ToList();
            var donor = FinishDonor == null;
            if (_toolsLoading || !GameParts.Available || (wanted.Count == 0 && !donor) || !Singleton<ObjectsFactory>.Instantiated)
            {
                return;
            }

            _toolsLoading = true;
            try
            {
                await Load(wanted.Select(b => b.Bundle).Concat(donor ? new[] { FinishDonorBundle } : Array.Empty<string>()));
                var found = new List<string>();
                if (donor)
                {
                    var box = Renderer(Singleton<IEasyAssets>.Instance.GetAsset<GameObject>(FinishDonorBundle));
                    if (box != null && box.sharedMaterials.Length > 0 && box.sharedMaterials[0] != null)
                    {
                        FinishDonor = box.sharedMaterials;
                        found.Add($"the cigarettes' finish ({box.sharedMaterials[0].shader.name})");
                    }
                }

                foreach (var (tool, bundle) in wanted)
                {
                    var renderer = Renderer(Singleton<IEasyAssets>.Instance.GetAsset<GameObject>(bundle));
                    if (renderer != null && renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials[0] != null)
                    {
                        ToolLook.GameMaterials[tool] = renderer.sharedMaterials;
                        found.Add($"{tool} ({string.Join("/", renderer.sharedMaterials.Select(m => m != null ? m.shader.name : "none"))})");
                    }
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: ignition tools from the game's models: {(found.Count > 0 ? string.Join(", ", found) : "none found")}");
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: could not load the tools' game models, they stay procedural: {ex.Message}");
            }
            finally
            {
                _toolsLoading = false;
            }
        }

        /// <summary>Each cigarette pack's own material (its item prefab's), by bundle name (PackModel.BundleOf), for the pack in the
        /// hands. Loaded with the tools at the raid start; until then the pack is plain card.</summary>
        internal static readonly Dictionary<string, Material> PackMaterials = new Dictionary<string, Material>();
        private static bool _packsLoading;

        public static async void PreloadPacks()
        {
            foreach (var dead in PackMaterials.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList())
            {
                PackMaterials.Remove(dead);
            }

            if (_packsLoading || !Singleton<ObjectsFactory>.Instantiated || !Singleton<IEasyAssets>.Instantiated)
            {
                return;
            }

            var wanted = Backend.PackPrefabs().Where(p => !PackMaterials.ContainsKey(System.IO.Path.GetFileNameWithoutExtension(p))).Distinct().ToList();
            if (wanted.Count == 0)
            {
                return;
            }

            _packsLoading = true;
            try
            {
                await Load(wanted);
                foreach (var bundle in wanted)
                {
                    var renderer = Renderer(Singleton<IEasyAssets>.Instance.GetAsset<GameObject>(bundle));
                    if (renderer != null && renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials[0] != null)
                    {
                        PackMaterials[System.IO.Path.GetFileNameWithoutExtension(bundle)] = renderer.sharedMaterials[0];
                    }
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: pack materials for the hands: {string.Join(", ", PackMaterials.Keys)}");
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: could not load the packs' models, the pack in the hands is plain card: {ex.Message}");
            }
            finally
            {
                _packsLoading = false;
            }
        }

        private static System.Threading.Tasks.Task Load(IEnumerable<string> bundles) =>
            Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Local,
                Keys(bundles), JobYieldPriority.General, null, ObjectsFactory.DefaultCancellationToken).AsManaged();

        private static Il2CppSystem.Collections.Generic.ICollection<ResourceKey> Keys(IEnumerable<string> bundles)
        {
            var list = new Il2CppSystem.Collections.Generic.List<ResourceKey>();
            foreach (var b in bundles)
            {
                list.Add(new ResourceKey { path = b });
            }

            return list.Cast<Il2CppSystem.Collections.Generic.ICollection<ResourceKey>>();
        }

        /// <summary>An item prefab's visible model: its most detailed mesh renderer, not a collider (layer 18 or so named).</summary>
        private static MeshRenderer Renderer(GameObject prefab) =>
            prefab == null ? null : prefab.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.GetComponent<MeshFilter>()?.sharedMesh != null && r.gameObject.layer != 18
                            && r.name.IndexOf("collid", StringComparison.OrdinalIgnoreCase) < 0
                            && r.name.IndexOf("colid", StringComparison.OrdinalIgnoreCase) < 0)
                .OrderByDescending(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount)
                .FirstOrDefault();

        /// <summary>The held disposable's model: the detailed procedural lighter (CigaretteLook), or the game's Crickent if
        /// that can't be built. In the Crickent's frame, held at PropLayout.LighterScale (a real 8.5 cm lighter: the fist
        /// closes around it and the flame clears the fingers, as fitted in tools/clips).</summary>
        public static void DressLighter(Transform lighter)
        {
            var model = Hierarchy.MeshChild(lighter, "Model");
            model.localScale = UMath.Mul(UMath.Vector3One, PropLayout.LighterScale);
            if (PropKit.Opaque != null && CigaretteLook.DressLighter(model, PropKit.Opaque))
            {
                return;
            }

            if (_crickentMesh == null)
            {
                PreloadLighter();
                return;
            }

            var filter = model.GetComponent<MeshFilter>();
            if (filter.sharedMesh != _crickentMesh)
            {
                filter.sharedMesh = _crickentMesh;
                model.GetComponent<MeshRenderer>().sharedMaterials = HandsStencil.For(_crickentMaterials);
            }
        }
    }
}
