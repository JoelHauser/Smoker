using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Smoker.Client
{
    /// <summary>What the first cigarette of a raid used to build in the frame it was lit (Joel 2026-12-06: "upon first time smoking in
    /// raid there is a large lagspike": 304 ms of setup, then a 762 ms frame; 2026-12-25: "a big frame spike" again, with cigars): made as
    /// the raid starts instead. What needs nothing of Unity's is done on another thread (Prepared), the rest a little each frame: the bundles,
    /// the code (Compiled), the sounds, the smoke, flame and glow, the lighter, and for each pack you carry its cigarette in every wear with
    /// the pack, or its cigar and box. Then, as long as the raid lasts, a look every few seconds for what is new (a pack picked up, a
    /// golden one next, F12). Everything made is kept in the caches the hands use; the throwaway models are destroyed.</summary>
    internal static class SmokeWarmup
    {
        private const float DonorWait = 30f;        // the matchbox material (GameModels.PreloadTools) is loaded in the background
        private const float Look = 3f;              // s between looks for something new

        private static readonly HashSet<string> Ready = new HashSet<string>();
        private static readonly HashSet<Material> Drawn = new HashSet<Material>();
        private static double _worst;
        private static string _worstStep;
        private static int _steps;
        private static bool _packsUnread;

        public static IEnumerator Run(Player player)
        {
            var watch = Stopwatch.StartNew();
            (_worst, _worstStep, _steps, _packsUnread) = (0.0, null, 0, false);
            Ready.Clear();
            Drawn.Clear();

            var packs = Packs(player);
            CigaretteLook.DrawAhead();
            SmokeAudio.DecodeAhead();
            foreach (var pack in packs)
            {
                Ahead(pack);
            }

            Prepared.Start();
            for (var load = ClipLibrary.LoadAsync(); load.MoveNext();)
            {
                yield return load.Current;
            }

            if (!Step("the bundle's clips and props", ClipLibrary.Load))
            {
                yield break;
            }

            yield return null;
            Step("the sounds' voices", () =>
            {
                SmokeAudio.Warm();
                return true;
            });
            yield return null;
            foreach (var (what, make) in new (string, Func<Material>)[]
                     {
                         ("smoke", () => CigaretteLook.SmokeMaterial(PropKit.Particles)), ("exhale", () => CigaretteLook.PuffMaterial(PropKit.Particles)),
                         ("flame", () => CigaretteLook.FlameMaterial(PropKit.Particles)), ("flame root", () => CigaretteLook.FlameRootMaterial(PropKit.Particles)),
                         ("sparks", () => CigaretteLook.SparkMaterial(PropKit.Particles)),
                     })
            {
                Step(what, () => Draw(make()));
                yield return null;
            }

            Step("the sun", () =>
            {
                SmokeLight.FindSun();
                return true;
            });
            for (var code = Compiled.Run(); code.MoveNext();)
            {
                yield return code.Current;
            }

            var waited = 0f;
            while (!GameFinish.HasDonor && waited < DonorWait)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            foreach (var pack in packs)
            {
                for (var work = Make(player, pack, true); work.MoveNext();)
                {
                    yield return work.Current;
                }
            }

            while (Prepared.Busy)
            {
                yield return null;
            }

            Prepared.Clear();
            SmokerPlugin.Logger.LogInfo($"Smoker: warm-up done in {watch.Elapsed.TotalSeconds:0.0} s over {_steps} steps (longest {_worst:0.0} ms on one frame: {_worstStep ?? "-"}): " +
                                     $"{packs.Select(p => p.TemplateId.ToString()).Distinct().Count()} pack kind(s){(Compiled.Result.Length > 0 ? "; " + Compiled.Result : "")}" +
                                     $"{(GameFinish.HasDonor ? "" : "; the matchbox material never came: the game shader is made on the first cigarette")}");

            // the rest of the raid: the next smoke from each pack, whenever none is going on
            var wait = new WaitForSeconds(Look);
            while (player != null)
            {
                yield return wait;
                if (player == null || SmokeEvents.Live != null || ArmedSmoke.Current != null)
                {
                    continue;
                }

                SmokeAudio.Check();
                foreach (var pack in Packs(player))
                {
                    for (var work = Make(player, pack, false); work.MoveNext();)
                    {
                        yield return work.Current;
                    }
                }
            }
        }

        private static List<Item> Packs(Player player)
        {
            try
            {
                return player.Inventory.GetPlayerItems(EPlayerItems.Equipment).Where(SmokePatch.IsPack).ToList();
            }
            catch (Exception ex)
            {
                if (!_packsUnread)
                {
                    _packsUnread = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: warm-up: couldn't read your packs ({ex.Message}); the first cigarette makes its own look");
                }

                return new List<Item>();
            }
        }

        private static VariantInfo VariantOf(Item pack) =>
            SmokerPlugin.ForceBrand.Value == BrandChoice.Auto ? Backend.VariantOf(pack.TemplateId.ToString()) : null;

        /// <summary>What the next smoke from this pack needs, asked for from the other thread.</summary>
        private static void Ahead(Item pack)
        {
            var box = CigarSmoke.Wanted(pack);
            var golden = Ignition.IsGolden(pack, true);
            if (box != null)
            {
                CigarLook.UnpackAhead(box, golden);
                return;
            }

            CigaretteLook.DrawAhead(Ignition.BrandOf(pack, true));
            if (golden)
            {
                CigaretteLook.DrawGoldAhead();
            }
        }

        /// <summary>The next smoke from this pack, a step a frame, whatever of it isn't ready yet. everyWear: all its cigarettes' (as the
        /// raid starts), else the next one's.</summary>
        private static IEnumerator Make(Player player, Item pack, bool everyWear)
        {
            var template = pack.TemplateId.ToString();
            var box = CigarSmoke.Wanted(pack);
            var golden = Ignition.IsGolden(pack, true);
            var brand = Ignition.BrandOf(pack, true);
            var (tool, _) = Ignition.Choose(player, true);
            var next = HandsSetup.WearOf(HandsSetup.SeedOf(pack));
            var look = box != null ? $"{template}|{box.Id}" : $"{template}|{brand}";
            var lighter = "lighter|" + tool;
            var gold = box != null ? "gold cigar" : "gold";
            var wears = Enumerable.Range(0, CigaretteArt.WearVariants).Where(w => box == null && (everyWear || w == next) && !Ready.Contains($"{look}|{w}")).ToList();
            if (wears.Count == 0 && Ready.Contains(look) && Ready.Contains(lighter) && (!golden || Ready.Contains(gold)))
            {
                yield break;
            }

            Ahead(pack);
            Prepared.Start();
            while (Prepared.Busy)
            {
                yield return null;
            }

            var holder = new GameObject("SmokerWarmup");
            holder.SetActive(false);
            if (Ready.Add(lighter))
            {
                Step($"the {tool} lighter", () =>
                {
                    var held = Object.Instantiate(PropKit.Lighter, holder.transform, false).transform;
                    GameModels.DressLighter(held);
                    ToolLook.Dress(held, tool, PropKit.Opaque, PropLayout.FlamePosition);
                    return Draw(held);
                });
                yield return null;
            }

            if (box != null)
            {
                var art = CigarSmoke.ArtOf(pack, box.Cigar);
                if (Ready.Add(look))
                {
                    for (var load = ClipLibrary.LoadCigarsAsync(); load.MoveNext();)
                    {
                        yield return load.Current;
                    }

                    Step("the cigars' clips", ClipLibrary.LoadCigars);
                    yield return null;
                    foreach (var (what, make) in new (string, Func<Material>)[]
                             {
                                 ("leaf", () => CigarLook.Leaf(box.Cigar, art)), ("trim", () => CigarLook.Trim(box.Cigar, art)), ("box", () => CigarLook.Box(box, art)),
                             })
                    {
                        Step($"{box.Id} {what}", () => Draw(make()));
                        yield return null;
                    }

                    Step($"{box.Id} cigar", () =>
                    {
                        var cigar = Object.Instantiate(CigarSmoke.Template(box.Cigar), holder.transform, false).transform;
                        CigarSmoke.Dress(cigar, box.Cigar, false, art);
                        CigarSmoke.Cut(cigar, true);
                        return Draw(cigar);
                    });
                    yield return null;
                    Step($"{box.Id} box model", () => holder != null && CigarSmoke.Box(holder.transform, box, box.Capacity, art, 0) != null);
                    yield return null;
                }

                if (golden && Ready.Add(gold))
                {
                    Step("golden cigar's wrapper", () => Draw(CigarLook.Gold().Wrapper));
                    yield return null;
                    Step("golden cigar's trim", () => Draw(CigarLook.Gold().Trim));
                    yield return null;
                }
            }
            else
            {
                var variant = VariantOf(pack);
                Transform cigarette = null;
                foreach (var w in wears)
                {
                    Step($"{brand} wear {w}", () =>
                    {
                        cigarette = cigarette != null ? cigarette : Object.Instantiate(PropKit.Cigarette, holder.transform, false).transform;
                        ToolLook.ApplyBrand(cigarette, brand, variant, PropKit.Opaque, w);
                        return Draw(cigarette);
                    });
                    Ready.Add($"{look}|{w}");
                    yield return null;
                }

                if (Ready.Add(look))
                {
                    Step($"{brand} pack", () =>
                    {
                        PackModel.Dress(holder.transform, pack, Backend.VariantOf(template), brand, variant, 0, false, PropKit.Opaque, ClipLibrary.LeftOf(pack), false, 0);
                        return true;
                    });
                    yield return null;
                }

                if (golden && Ready.Add(gold))
                {
                    Step("golden cigarette", () =>
                    {
                        cigarette = cigarette != null ? cigarette : Object.Instantiate(PropKit.Cigarette, holder.transform, false).transform;
                        ToolLook.ApplyGolden(cigarette, true, PropKit.Opaque, next);
                        return Draw(cigarette);
                    });
                    yield return null;
                }
            }

            if (holder != null)
            {
                Object.Destroy(holder);
            }
        }

        /// <summary>Every material of a model drawn once, out of sight.</summary>
        private static bool Draw(Transform model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    Draw(m);
                }
            }

            return true;
        }

        /// <summary>A speck drawn with this material into a picture nobody sees: the graphics card takes its textures and shader now, not on
        /// the frame it is first in view.</summary>
        private static bool Draw(Material m)
        {
            if (m == null || !Drawn.Add(m))
            {
                return m != null;
            }

            var speck = PropKit.Cigarette.transform.Find("Tobacco").GetComponent<MeshFilter>().sharedMesh;
            var picture = RenderTexture.GetTemporary(16, 16, 24, RenderTextureFormat.ARGB32);
            var draw = new CommandBuffer { name = "Smoker warm-up" };
            try
            {
                draw.SetRenderTarget(picture);
                draw.ClearRenderTarget(true, true, UMath.ColorClear);
                draw.DrawMesh(speck, UMath.Matrix4x4Identity, m, 0, 0);
                Graphics.ExecuteCommandBuffer(draw);
            }
            finally
            {
                draw.Release();
                RenderTexture.ReleaseTemporary(picture);
            }

            return true;
        }

        /// <summary>One piece of work on this frame, timed; a failure is logged and ends nothing else.</summary>
        private static bool Step(string name, Func<bool> work)
        {
            var t = Stopwatch.StartNew();
            bool ok;
            try
            {
                ok = work();
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: warm-up step \"{name}\" failed ({ex.Message}); the first cigarette makes it instead");
                ok = false;
            }

            if (t.Elapsed.TotalMilliseconds > _worst)
            {
                _worst = t.Elapsed.TotalMilliseconds;
                _worstStep = name;
            }

            _steps++;
            return ok;
        }
    }
}
