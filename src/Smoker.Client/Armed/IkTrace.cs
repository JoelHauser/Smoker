using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>SPT 5 trace (2026-12-09, option A): where in the frame EFT 1.3.5 puts the left hand. Writing the steered target into the
    /// FinalIK solver, at its parallel prepare, and into the arm IK batch's entry all left the palm on the handguard. Once per gesture
    /// phase (8 a session) the frame after the steer reaches full weight is traced: the left palm bone's position (from the camera) after
    /// each stage of the game's arm IK that can be hooked, in the order they ran, with the batch entry's target and result after the
    /// solve, written as one line just before rendering. Stages off the main thread are only named.</summary>
    internal static class IkTrace
    {
        internal static int MainThread = -1;
        internal static Transform PalmBone, Head;
        private static int _frame = -1, _traces, _lastPhase = -1;
        private static readonly List<string> Parts = new List<string>();
        private static readonly HashSet<string> OffThread = new HashSet<string>();

        /// <summary>From the steer (AdjustElbows): trace the next frame when a phase is fully under way.</summary>
        internal static void Arm(int phase, float weight, Transform palm, Transform head)
        {
            if (_traces >= 8 || weight < 0.9f || phase == _lastPhase || _frame >= 0)
            {
                return;
            }

            _lastPhase = phase;
            PalmBone = palm;
            Head = head;
            _frame = Time.frameCount + 1;
            Parts.Clear();
        }

        internal static bool Ours(Player p) => p != null && ArmedSmoke.Current != null && ArmedSmoke.Current.SteerPlayer != null &&
                                               p.Pointer == ArmedSmoke.Current.SteerPlayer.Pointer;

        internal static void Mark(string stage, string extra = null)
        {
            if (_frame < 0)
            {
                return;
            }

            if (MainThread >= 0 && Environment.CurrentManagedThreadId != MainThread)
            {
                lock (OffThread)
                {
                    OffThread.Add(stage);
                }

                return;
            }

            try
            {
                if (Time.frameCount != _frame || PalmBone == null || Head == null)
                {
                    return;
                }

                var finger = ArmedSmoke.Current != null ? ArmedSmoke.Current.FingerNow() : "";
                Parts.Add($"{stage} {ArmedSmoke.CmFromHead(Head, PalmBone.position)} {finger}{(extra != null ? " " + extra : "")}");
            }
            catch (Exception ex)
            {
                Parts.Add($"{stage} (read failed: {ex.Message})");
            }
        }

        /// <summary>Just before rendering (ArmedSmoke.PoseCigarette): the traced frame, as one line.</summary>
        internal static void Flush()
        {
            if (_frame < 0 || Time.frameCount < _frame)
            {
                return;
            }

            if (Time.frameCount == _frame)
            {
                Mark("before render");
                string off;
                lock (OffThread)
                {
                    off = OffThread.Count > 0 ? $"; off the main thread: {string.Join(", ", OffThread)}" : "";
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: IK trace, frame {_frame}, phase {(ArmedPhase)_lastPhase}, left palm from the camera after each stage: " +
                                           $"{string.Join(" | ", Parts)}; steered target {(Head != null ? ArmedSmoke.CmFromHead(Head, ArmedSmoke.SteerPos) : "?")}{off}");
                _traces++;
            }

            _frame = -1;
        }
    }

    internal sealed class IkTraceVisualPass : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.VisualPass));

        [PatchPrefix]
        private static void Prefix(Player __instance)
        {
            if (IkTrace.Ours(__instance))
            {
                IkTrace.Mark("VisualPass start");
            }
        }

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            if (IkTrace.Ours(__instance))
            {
                IkTrace.Mark("VisualPass end");
            }
        }
    }

    internal sealed class IkTraceAdjustElbows : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.AdjustElbows));

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            if (IkTrace.Ours(__instance))
            {
                IkTrace.Mark("AdjustElbows end");
            }
        }
    }

    internal sealed class IkTraceEnqueue : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.EnqueueLocalSceneIkPlayer));

        [PatchPostfix]
        private static void Postfix(Player player)
        {
            if (IkTrace.Ours(player))
            {
                IkTrace.Mark("queued for the batch");
            }
        }
    }

    internal sealed class IkTraceBatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.ExecuteLocalSceneIkBatch));

        [PatchPostfix]
        private static void Postfix() => IkTrace.Mark("batch solved", SceneIkSteer.EntryNow());
    }

    internal sealed class IkTraceBatchApply : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.ApplyLocalSceneIkPostBatch));

        [PatchPostfix]
        private static void Postfix(int startQueueIndex, int endQueueIndex) => IkTrace.Mark($"batch applied [{startQueueIndex},{endQueueIndex})");
    }

    internal sealed class IkTraceEnd : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.EndLocalSceneIkLateUpdate));

        [PatchPostfix]
        private static void Postfix(Player player)
        {
            if (IkTrace.Ours(player))
            {
                IkTrace.Mark("scene IK late update ended");
            }
        }
    }

    internal sealed class IkTraceIkApply : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.IkApply));

        [PatchPrefix]
        private static void Prefix(Player __instance)
        {
            if (IkTrace.Ours(__instance))
            {
                IkTrace.Mark("IkApply start");
            }
        }

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            if (IkTrace.Ours(__instance))
            {
                IkTrace.Mark("IkApply end");
            }
        }
    }

    internal sealed class IkTraceFbbik : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.FBBIKUpdate));

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            if (IkTrace.Ours(__instance))
            {
                IkTrace.Mark("FBBIKUpdate end");
            }
        }
    }
}
