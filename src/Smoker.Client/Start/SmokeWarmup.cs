using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Smoker.Client
{
    /// <summary>What the first cigarette of a raid used to build in the frame it was lit (Joel 2026-12-06: "upon first time smoking in
    /// raid there is a large lagspike": 304 ms of setup, then a 762 ms frame): made as the raid starts instead, a little each frame.
    /// The bundle read off the main thread, the sounds, the smoke and puff materials, and for each pack you carry its cigarette in every
    /// wear (each one's textures once a session, ~20 ms apiece, used to land on whichever cigarette rolled that wear first) and the pack
    /// with its art. Everything made is kept in the caches the hands use; the throwaway models are destroyed.</summary>
    internal static class SmokeWarmup
    {
        private const float DonorWait = 30f;        // the matchbox material (GameModels.PreloadTools) is loaded in the background

        public static IEnumerator Run(Player player)
        {
            var watch = Stopwatch.StartNew();
            var worst = 0.0;
            string worstStep = null;
            var steps = 0;

            yield return SPTushonka.Reflection.Il2Cpp.Il2CppTaskExtensions.ToIl2Cpp(ClipLibrary.LoadAsync());     // a nested coroutine must be an IL2CPP enumerator
            if (!Step("the bundle's clips and props", ClipLibrary.Load, ref worst, ref worstStep, ref steps))
            {
                yield break;
            }

            yield return null;
            Step("sounds and smoke materials", () =>
            {
                SmokeAudio.Warm();
                CigaretteLook.SmokeMaterial(PropKit.Particles);
                CigaretteLook.PuffMaterial(PropKit.Particles);
                return true;
            }, ref worst, ref worstStep, ref steps);

            var waited = 0f;
            while (!GameFinish.HasDonor && waited < DonorWait)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (player == null)
            {
                yield break;
            }

            List<Item> packs;
            try
            {
                packs = player.Inventory.GetPlayerItems(EPlayerItems.Equipment).Where(SmokePatch.IsPack)
                    .GroupBy(i => i.TemplateId.ToString()).Select(g => g.First()).ToList();
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: warm-up: couldn't read your packs ({ex.Message}); the first cigarette makes its own look");
                yield break;
            }

            var holder = new GameObject("SmokerWarmup");
            holder.SetActive(false);
            try
            {
                foreach (var pack in packs)
                {
                    var brand = Ignition.BrandOf(pack, true);
                    var variant = SmokerPlugin.ForceBrand.Value == BrandChoice.Auto ? Backend.VariantOf(pack.TemplateId.ToString()) : null;
                    var cigarette = Object.Instantiate(PropKit.Cigarette, holder.transform, false).transform;
                    for (var wear = 0; wear < CigaretteArt.WearVariants; wear++)
                    {
                        var w = wear;
                        Step($"{brand} wear {w}", () =>
                        {
                            ToolLook.ApplyBrand(cigarette, brand, variant, PropKit.Opaque, w);
                            return true;
                        }, ref worst, ref worstStep, ref steps);
                        yield return null;
                        if (holder == null)
                        {
                            yield break;
                        }
                    }

                    Step($"{brand} pack", () =>
                    {
                        PackModel.Dress(holder.transform, pack, Backend.VariantOf(pack.TemplateId.ToString()), brand, variant, 0, false,
                            PropKit.Opaque, ClipLibrary.LeftOf(pack), false, 0);
                        return true;
                    }, ref worst, ref worstStep, ref steps);
                    yield return null;
                    if (holder == null)
                    {
                        yield break;
                    }

                    foreach (Transform child in holder.transform)
                    {
                        Object.Destroy(child.gameObject);
                    }
                }
            }
            finally
            {
                if (holder != null)
                {
                    Object.Destroy(holder);
                }
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: warm-up done in {watch.Elapsed.TotalSeconds:0.0} s over {steps} steps (longest {worst:0.0} ms on one frame: {worstStep ?? "-"}): " +
                                     $"{packs.Count} pack kind(s) x {CigaretteArt.WearVariants} wears{(GameFinish.HasDonor ? "" : ", the matchbox material never came: the game shader is made on the first cigarette")}");
        }

        /// <summary>One piece of work on this frame, timed; a failure is logged once and ends nothing else.</summary>
        private static bool Step(string name, Func<bool> work, ref double worst, ref string worstStep, ref int steps)
        {
            var t = Stopwatch.StartNew();
            bool ok;
            try
            {
                ok = work();
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: warm-up step failed ({ex.Message}); the first cigarette makes it instead");
                ok = false;
            }

            if (t.Elapsed.TotalMilliseconds > worst)
            {
                worst = t.Elapsed.TotalMilliseconds;
                worstStep = name;
            }

            steps++;
            return ok;
        }
    }
}
