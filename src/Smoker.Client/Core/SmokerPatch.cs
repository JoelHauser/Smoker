using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Smoker.Client
{
    /// <summary>Every Smoker patch: SPT 5.0 requires patches to go through ModulePatch (its analyzer rule SPT0014: SPT will
    /// disable mods that patch with [HarmonyPatch], PatchAll or harmony.Patch). All of them share Smoker's Harmony id, so the
    /// game log and Harmony's patch info still show them as Smoker's.</summary>
    internal abstract class SmokerPatch : ModulePatch
    {
        private static readonly List<SmokerPatch> Enabled = new List<SmokerPatch>();

        protected SmokerPatch() : base(SmokerPlugin.Guid)
        {
        }

        /// <summary>Set by a patch whose target may legitimately be missing: logged as this warning and skipped, not as an
        /// error (Harmony's Prepare returning false, before).</summary>
        protected virtual string MissingTarget => null;

        /// <summary>Every patch with a target of its own, in the order PatchAll used before (the assembly's type order), which
        /// decides the order of two prefixes on one method (LightEffects' and PackRefund's Residue). Listed by hand so SPT's
        /// analyzer sees each one enabled (SPT0013). One failing patch is logged and skipped, the rest go on (2026-12-06: one bad
        /// target had turned every pack back into beef jerky).</summary>
        internal static void EnableAll()
        {
            var failed = 0;
            Enable(new ArmedSidePatch(), ref failed);
            Enable(new BodyCarryPatch(), ref failed);
            Enable(new BodyElbowsPatch(), ref failed);
            Enable(new ModToggleWatch(), ref failed);
            Enable(new LookWatch(), ref failed);
            Enable(new HandsWatchInteractPatch(), ref failed);
            Enable(new HandsWatchGripPatch(), ref failed);
            Enable(new ArmedIkPatch(), ref failed);
            Enable(new ArmedArmSolve(), ref failed);
            Enable(new ArmedFingersPatch(), ref failed);
            Enable(new IkTraceVisualPass(), ref failed);
            Enable(new IkTraceAdjustElbows(), ref failed);
            Enable(new IkTraceEnqueue(), ref failed);
            Enable(new IkTraceBatch(), ref failed);
            Enable(new IkTraceBatchApply(), ref failed);
            Enable(new IkTraceEnd(), ref failed);
            Enable(new IkTraceIkApply(), ref failed);
            Enable(new IkTraceFbbik(), ref failed);
            Enable(new ItemBackground(), ref failed);
            Enable(new PackEffects(), ref failed);
            Enable(new PreviewHandsPatch(), ref failed);
            Enable(new SmokePatch(), ref failed);
            Enable(new PutOutPatch(), ref failed);
            Enable(new ScopeKeyPatch(), ref failed);
            Enable(new HoldActivePatch(), ref failed);
            Enable(new OneCigarettePatch(), ref failed);
            Enable(new SmokeDurationPatch(), ref failed);
            Enable(new SmokingInteractPatch(), ref failed);
            Enable(new SmokingStandPatch(), ref failed);
            Enable(new SmokingBusyPatch(), ref failed);
            Enable(new DoorReachPatch(), ref failed);
            Enable(new SmokingPickupPatch(), ref failed);
            Enable(new SmokingInteractAnimPatch(), ref failed);
            Enable(new FleaSearch.PredicatePatch(), ref failed);
            Enable(new EnergyDrainIcon.RaidPanelPatch(), ref failed);
            Enable(new EnergyDrainIcon.HealthScreenPatch(), ref failed);
            Enable(new LightEffects.ResiduePatch(), ref failed);
            Enable(new PackRefund.ResiduePatch(), ref failed);
            Enable(new PreviewPatch.CreateWeaponPatch(), ref failed);
            Enable(new PreviewPatch.ClearPatch(), ref failed);
            Enable(new StimStrength.AddedPatch(), ref failed);
            Enable(new StimStrength.SameOnePatch(), ref failed);
            Enable(new EnergyDrain.DrainPatch(), ref failed);
            if (failed > 0)
            {
                SmokerPlugin.Logger.LogError($"Smoker: {failed} patch class(es) failed: see above");
            }
        }

        private static void Enable(SmokerPatch patch, ref int failed)
        {
            if (!patch.TryEnable())
            {
                failed++;
            }
        }

        /// <summary>Enables this patch; false (and logged) when it can't be. A missing target with MissingTarget set only warns
        /// and counts as done.</summary>
        internal bool TryEnable()
        {
            var name = GetType().Name;
            try
            {
                if (MissingTarget != null && GetTargetMethod() == null)
                {
                    SmokerPlugin.Logger.LogWarning(MissingTarget);
                    return true;
                }

                Enable();
                Enabled.Add(this);
                return true;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: patch {name} failed, skipped (the rest go on): {ex.InnerException?.Message ?? ex.Message}");
                return false;
            }
        }

        /// <summary>Takes every enabled Smoker patch off again (hot reload).</summary>
        internal static void DisableAll()
        {
            foreach (var patch in Enabled)
            {
                try
                {
                    patch.Disable();
                }
                catch (Exception ex)
                {
                    SmokerPlugin.Logger.LogWarning($"Smoker: patch {patch.GetType().Name} couldn't be taken off: {ex.InnerException?.Message ?? ex.Message}");
                }
            }

            Enabled.Clear();
        }
    }

    /// <summary>A patch on a method found at run time (several targets, a generic instantiation, a class in a later assembly):
    /// one instance per target. Its patch methods are declared on the subclass, as ModulePatch requires.</summary>
    internal abstract class SmokerTargetPatch : SmokerPatch
    {
        private readonly MethodBase _target;

        protected SmokerTargetPatch(MethodBase target)
        {
            _target = target;
        }

        protected override MethodBase GetTargetMethod() => _target;
    }
}
