using System;
using System.Runtime.InteropServices;
using EFT;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>SPT 5: the left hand's steered target, into EFT 1.3.5's batched arm IK.
    ///
    /// 1.3.5 no longer solves the arms through the FinalIK limbs (their LimbIK components are off): each frame every player's limbs are
    /// queued (Player.EnqueueLocalSceneIkPlayer), their targets gathered into static NativeArrays, all solved at once
    /// (Player.ExecuteLocalSceneIkBatch) and applied to the bones afterwards. A target written into the FinalIK solver (4.1's way,
    /// ArmedSmoke.SteerLeftHand) never reaches the hand: 2026-12-09, the palm stayed on the handguard through every inspection. Each
    /// limb's entry has an interaction override (valid, target position and rotation, blend), the game's own way to take a hand off
    /// the weapon; here, just before the batch runs, your left limb's entry gets the steered target there and as its target.</summary>
    // (2026-12-09: not patched any more: the batch recomputes its targets from the weapon's markers inside the solve, so writing them
    // before it does nothing; the IK trace showed it. What is left reads the left limb's entry for IkTrace.)
    internal static unsafe class SceneIkSteer
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RawArray
        {
            public IntPtr Buffer;
            public int Length;
            public int Allocator;
        }

        private static IntPtr _class;
        private static bool _failed, _described, _refused;
        private static int _lastEntry = -1;
        internal static int Written;

        private static void Prefix()
        {
            if (_failed)
            {
                return;
            }

            try
            {
                var s = ArmedSmoke.Current;
                if (s == null || !ArmedSmoke.SteerOn || s.SteerPlayer == null)
                {
                    Clear();
                    return;
                }

                var entry = EntryOf(s.SteerPlayer);
                if (entry < 0)
                {
                    return;
                }

                if (!Get("_localSceneIkInteractionValid", out var valid) || !Get("_localSceneIkInteractionTargetPosition", out var ipos) ||
                    !Get("_localSceneIkInteractionTargetRotation", out var irot) || !Get("_localSceneIkInteractionBlend", out var blend) ||
                    entry >= valid.Length || entry >= ipos.Length || entry >= irot.Length || entry >= blend.Length)
                {
                    return;
                }

                var p = ArmedSmoke.SteerPos;
                var q = ArmedSmoke.SteerRot;
                if (!_described)
                {
                    _described = true;
                    Describe(s, entry, valid, ipos, blend);
                }

                ((byte*)valid.Buffer)[entry] = 1;
                Write3(ipos, entry, p);
                Write4(irot, entry, q);
                ((float*)blend.Buffer)[entry] = 1f;
                if (Get("_localSceneIkTargetPositions", out var tpos) && Get("_localSceneIkTargetRotations", out var trot) && entry < tpos.Length && entry < trot.Length)
                {
                    Write3(tpos, entry, p);
                    Write4(trot, entry, q);
                }

                _lastEntry = entry;
                Written++;
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogError($"Smoker: armed: couldn't steer the left hand through the game's arm IK, gestures stay on the weapon: {ex}");
            }
        }

        /// <summary>For the trace: the left limb's batch entry as it stands (target, result, flags), from the camera.</summary>
        internal static string EntryNow()
        {
            try
            {
                var s = ArmedSmoke.Current;
                var head = s != null ? s.HeadTransform : null;
                var entry = s != null && s.SteerPlayer != null ? EntryOf(s.SteerPlayer) : -1;
                if (entry < 0 || head == null)
                {
                    return "(no entry)";
                }

                string V(string name) => Get(name, out var a) && entry < a.Length ? ArmedSmoke.CmFromHead(head, Read3(a, entry)) : "?";
                string B(string name) => Get(name, out var a) && entry < a.Length ? ((byte*)a.Buffer)[entry].ToString() : "?";
                return $"[entry {entry}: target {V("_localSceneIkTargetPositions")} (valid {B("_localSceneIkTargetValid")}), result {V("_localSceneIkResultPositions")} " +
                       $"(valid {B("_localSceneIkResultValid")}, solved {B("_localSceneIkSolvedValid")}), marker {V("_localSceneIkMarkerPositions")}, " +
                       $"interaction {B("_localSceneIkInteractionValid")}, limb active {B("_localSceneIkLimbActive")}, parallel {B("_localSceneIkUseParallelSolver")}]";
            }
            catch (Exception ex)
            {
                return $"(entry read failed: {ex.Message})";
            }
        }

        /// <summary>The steer ended: the interaction override we set is taken off again (the game may not clear it itself).</summary>
        private static void Clear()
        {
            if (_lastEntry < 0)
            {
                return;
            }

            if (Get("_localSceneIkInteractionValid", out var valid) && _lastEntry < valid.Length && Get("_localSceneIkInteractionBlend", out var blend) && _lastEntry < blend.Length)
            {
                ((byte*)valid.Buffer)[_lastEntry] = 0;
                ((float*)blend.Buffer)[_lastEntry] = 0f;
            }

            _lastEntry = -1;
        }

        /// <summary>The batch entry of the player's left arm (limb 0, as in Player._limbs), or -1 when it isn't queued this frame.</summary>
        private static int EntryOf(Player player)
        {
            var players = Player._localSceneIkEntryPlayers;
            var limbs = Player._localSceneIkEntryLimbIndices;
            if (players == null || limbs == null)
            {
                return -1;
            }

            var n = Math.Min(players.Length, limbs.Length);
            var me = player.Pointer;
            for (var i = 0; i < n; i++)
            {
                var who = players[i];
                if (who != null && who.Pointer == me && limbs[i] == 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool Get(string field, out RawArray array)
        {
            array = default;
            if (_class == IntPtr.Zero)
            {
                _class = Il2CppClassPointerStore<Player>.NativeClassPtr;
            }

            var f = IL2CPP.GetIl2CppField(_class, field);
            if (f == IntPtr.Zero)
            {
                return false;
            }

            RawArray raw;
            IL2CPP.il2cpp_field_static_get_value(f, &raw);
            // (the header read as buffer, length, allocator: only trusted when its length is the batch's own size)
            var expected = Player.LOCAL_SCENE_IK_MAX_ENTRIES;
            if (raw.Buffer == IntPtr.Zero || raw.Length != expected)
            {
                if (raw.Buffer != IntPtr.Zero && !_refused)
                {
                    _refused = true;
                    _failed = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: armed: the game's arm IK array {field} reads as {raw.Length} long, not {expected}: not writing to it, gestures stay on the weapon");
                }

                return false;
            }

            array = raw;
            return true;
        }

        private static void Write3(RawArray a, int i, Vector3 v)
        {
            var f = (float*)a.Buffer + i * 3;
            f[0] = v.x;
            f[1] = v.y;
            f[2] = v.z;
        }

        private static void Write4(RawArray a, int i, Quaternion q)
        {
            var f = (float*)a.Buffer + i * 4;
            f[0] = q.x;
            f[1] = q.y;
            f[2] = q.z;
            f[3] = q.w;
        }

        private static Vector3 Read3(RawArray a, int i)
        {
            var f = (float*)a.Buffer + i * 3;
            return new Vector3 { x = f[0], y = f[1], z = f[2] };
        }

        private static void Describe(ArmedSmoke s, int entry, RawArray valid, RawArray ipos, RawArray blend)
        {
            var head = s.HeadTransform;
            string Rel(Vector3 w) => head != null ? ArmedSmoke.CmFromHead(head, w) : $"{w}";
            var marker = Get("_localSceneIkMarkerPositions", out var m) && entry < m.Length ? Rel(Read3(m, entry)) : "?";
            var target = Get("_localSceneIkTargetPositions", out var t) && entry < t.Length ? Rel(Read3(t, entry)) : "?";
            SmokerPlugin.Logger.LogInfo($"Smoker: armed: the left hand is entry {entry} of the game's arm IK batch: before ours, marker {marker}, target {target}, " +
                                       $"interaction valid {((byte*)valid.Buffer)[entry]} blend {((float*)blend.Buffer)[entry]:0.00} at {Rel(Read3(ipos, entry))}; " +
                                       $"ours {Rel(ArmedSmoke.SteerPos)} (array lengths {valid.Length}/{ipos.Length})");
        }
    }
}
