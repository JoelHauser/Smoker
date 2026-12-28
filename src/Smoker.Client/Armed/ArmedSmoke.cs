using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using RootMotion.FinalIK;
using UnityEngine;

namespace Smoker.Client
{
    internal enum ArmedPhase { None, Reach, Draw, Out, Away, In, Home, Toss, Abort, Rescue }

    /// <summary>What the left hand comes up for (F12 Debug "Force armed gesture": all but Discard). (No Adjust since 2026-12-04: the light-up
    /// leaves the cigarette at its place for the whole smoke; Joel: "they should not need to reposition it".)</summary>
    internal enum ArmedGesture { Auto, Drag, DragOut, Inspect, Discard, Ash }

    /// <summary>Smoking with the weapon ready (F12 "Default smoking mode", "Smoke with weapon ready"): the PMC lights up as usual,
    /// leaves the cigarette in the lips and gets the weapon back; it burns on while they move, the left hand now and then
    /// leaves the weapon for a drag, and at the end takes it out of the lips and tosses it.
    ///
    /// How it sits on the game (EFT 0.16.9, decompiled; see docs/armed-smoking.md):
    /// - The item use: the light-up plays in the normal smoking hands (MedsController). At the clip's SmokerHandoff event
    ///   (0.1 s after the flame goes out, the cigarette alone in the lips) this takes the cigarette over and the use is
    ///   ended NATURALLY a moment later (MedEffect.AddWorkTime: not an interruption), so the game applies the cigarette's
    ///   effects once (Residue), takes exactly one cigarette off the pack and draws the weapon
    ///   back itself. The energy/hydration still due are folded into the shortened use.
    /// - The cigarette: a copy of the dressed one (brand, golden look, burn state), unparented, posed every frame in
    ///   onBeforeRender from the FP camera (in the lips) or the left palm (in the hand). Each switch captures the pose
    ///   relative to the new anchor at that frame, so it never jumps; after a trip out of the lips it eases back to its
    ///   lips pose.
    /// - The left hand: Player.IkProcess computes the left hand's weapon grip target every frame (the weapon animator's
    ///   marker, the foregrip target); a postfix there blends that LIVE target toward this gesture's pose, so the hand
    ///   always leaves from and returns to the current weapon's own grip (whatever the weapon or foregrip) and the
    ///   game's LimbIK and elbow logic move the arm. The right hand is never touched. Fingers: a VisualPass postfix lays the
    ///   session's grip over the game's finger pose while the hand is at the cigarette.
    /// - Breathing (ArmedPuffs) is apart from all that: draws on the cigarette hanging from the lips, both hands on the
    ///   weapon; a hand at the lips asks it for its draw, so there is one draw and one exhale at a time.
    /// - Gestures only when the left hand is free to go (CanGesture: firearm idling, not aiming, firing, sprinting,
    ///   leaning, mounted, left-shouldered, interacting, looting or with the inventory open, the left IK weight full).
    ///   The moment that stops holding mid-gesture the hand goes back to the live grip in 0.15 s (no input is ever
    ///   blocked). A cigarette out of the lips then: put back first, quickly (aiming, firing, a step: Rescue), or dropped
    ///   when the left hand is needed at once (reload, another weapon); a door, a pickup or the inventory put it back (HandsWatch).
    /// Local player only: other players (Fika) see the light-up, then nothing.</summary>
    internal sealed partial class ArmedSmoke : MonoBehaviour
    {
        public ArmedSmoke(System.IntPtr pointer) : base(pointer) { }

        public static ArmedSmoke Current;

        /// <summary>The pack whose smoke started armed (planned in Player.Proceed while the weapon was in hand).</summary>
        private static Item _planned;

        // the light-up's use, armed: long enough for the slowest light-up to reach its handoff (6.5 clip s at the slowest
        // pace, plus the hands' spawn), then shortened at the handoff to the lowering
        public const float LightUpClipSeconds = 6.5f;
        private const float SpawnMargin = 1.5f;
        public static float PlannedUseSeconds(float pace, float handoff = LightUpClipSeconds) => UMath.Max(LightUpClipSeconds, handoff) / UMath.Max(pace, 0.6f) + SpawnMargin;

        public static bool IsPlanned(Item item) => item != null && Il2CppHelpers.Same(_planned, item);

        /// <summary>Player.Proceed (meds) prefix: the hands still hold what the player had. Armed only from a supported
        /// weapon state.</summary>
        public static void Plan(Player player, Item pack)
        {
            _planned = null;
            if (SmokeStart.Mode != SmokingMode.WeaponReady || player == null || !player.IsYourPlayer)
            {
                return;
            }

            if (!SupportedWeapon(player, out var why))
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: armed smoking off for this cigarette ({why}): smoking normally");
                return;
            }

            _planned = pack;
            SmokerPlugin.Logger.LogInfo("Smoker: armed smoking planned for this cigarette");
        }

        public const string NoFirearm = "no firearm in the hands";

        /// <summary>The weapon states armed smoking supports (anything else smokes the normal way): a firearm in the
        /// hands, held on the right shoulder, not mounted, not on a stationary weapon.</summary>
        public static bool SupportedWeapon(Player player, out string why)
        {
            why = null;
            if (!(player.HandsController?.TryCast<Player.FirearmController>() != null))
            {
                why = NoFirearm;
            }
            else if (player.MovementContext == null)
            {
                why = "no movement context";
            }
            else if (player.MovementContext.IsInMountedState || player.MovementContext.IsStationaryWeaponInHands)
            {
                why = "mounted";
            }
            else if (player.MovementContext.LeftStanceEnabled)
            {
                why = "left shoulder";
            }

            return why == null;
        }

        // --- the session ------------------------------------------------------------------------------------------
        internal static readonly Vector3 Mouth = new Vector3 { x = 0f, y = -0.058f, z = 0.084f };   // SmokeEvents.DefaultMouth

        // the left corner of the mouth (head frame): x right, y up, z ahead
        // 30 mm: measured against the own meshes of 191 weapon containers, about 150 firearms (.work/lab/clearance.py, docs/armed-smoking.md): at 18 mm, 21 of
        // them came within 2 mm while aiming, at 30 mm 3 do
        internal static readonly Vector3 CornerDir = new Vector3 { x = -0.55f, y = -0.10f, z = 0.83f };   // (only if the light-up's place was never seen)
        private float _freelookAtTakeover;                     // deg the freelook had the camera turned as it was taken over
        private int _grip;                  // the session's (0 V, 1 pinch, 2 cupped): the left hand takes it the same way
        private SmokableProfile _kind = SmokableProfile.Cigarette;
        private int _fit;                   // the left hand's own hold of it (ArmedGrip.For)

        /// <summary>What is being smoked: a cigarette, or which cigar.</summary>
        public SmokableProfile Kind => _kind;

        private string Named => _kind.IsCigar ? "cigar" : "cigarette";

        private Player _player;
        private Transform _head;            // the FP camera (ProceduralWeaponAnimation.HandsContainer.CameraTransform)
        private Transform _palm;            // PlayerBones.LeftPalm
        private Transform _cig;             // the copy
        private CigaretteBurn _burn;
        private CigaretteSmoke _smoke;
        private ExhaleFx _exhale;
        private Transform _ember;
        private Material _particles;
        private bool _out;

        private bool _inHand;
        // from the camera in its own axes, true metres as drawn (never Transform.TransformPoint: the camera bone is squashed too)
        private Vector3 _lipsPos, _homePos;
        private Quaternion _lipsRot, _homeRot;
        private float _lipsEase = 1f;                          // 1: at _homePos; eases back after a trip out
        private Vector3 _lipsFromPos;
        private Quaternion _lipsFromRot;

        private float _takeEase;                               // 0: where the lips held it, 1: where the hand does
        private Vector3 _arm;                                  // the cigarette from the palm as drawn, camera axes (the launch)

        private float _endsAt;
        private float _nextGestureAt;
        private ArmedPuffs _puffs;
        private ArmedGesture _gesture;
        private ArmedGesture _lastGesture;
        private float _lookSeconds, _lookSide = 1f;
        private ArmedSchedule _schedule;
        private InspectPlan _plan;
        private string _lookBlock;                             // why no look may be taken this frame (StanceMod.BlocksLook), or null
        private string _lookBlockLogged;
        private float _lipsEaseSeconds = 0.35f;
        private bool _inspected;                               // this cigarette has been looked at (a look that got out into view)
        private bool _asked;                                   // F12 Debug "Inspect now": as soon as the hand is free
        private float _askedUntil;
        private float _freeSince = -1f, _triggerAt = -10f, _stanceAt = -10f;
        private string _seenStance = "None", _weaponStance = "None";
        private bool _cancelled;                               // put out by the player (CancelByPlayer)
        private bool _discardDue, _discarded;
        private float _lastGestureEnd;

        private ArmedPhase _phase;
        private float _phaseAt, _phaseLength;
        private bool _withExhaleTrip, _isDiscard;
        private float _off;                                    // how far the hand stands off the cigarette (ArmedGrip.ReachAt)
        private float _w, _fingers;                            // IK blend toward the pose, finger V weight (this frame)
        private float _abortFrom;
        private Vector3 _poseAtAbortPos;
        private Quaternion _poseAtAbortRot;
        private float _poseLevel;
        private Vector3 _lastCigPos;
        private Vector3 _cigVelocity, _headVelocity, _lastHeadPos;
        private bool _headKnown;
        private Vector3 _headTurn;                             // deg/s (world)
        private Quaternion _lastHeadRot = UMath.QuaternionIdentity;
        private bool LitNow => !_out && _ember != null && _ember.gameObject.activeSelf;
        private int _toss;                           // which discard (ArmedToss.All)
        private static int _lastToss = -1;

        /// <summary>The F12 forced variant, or any but the last one.</summary>
        private static int PickToss()
        {
            var n = ArmedToss.All.Length;
            var forced = (int)SmokerPlugin.ForceDiscard.Value - 1;
            if (forced >= 0 && forced < n)
            {
                return forced;
            }

            var pick = UnityEngine.Random.Range(0, _lastToss < 0 ? n : n - 1);
            if (_lastToss >= 0 && pick >= _lastToss)
            {
                pick++;
            }

            return _lastToss = pick;
        }

        public bool Owns(Player p) => p != null && Il2CppHelpers.Same(p, _player);

        /// <summary>SmokeEvents at SmokerHandoff (armed smoke): take the cigarette over. False when anything is missing:
        /// the smoke then goes on the normal way.</summary>
        public static bool Start(Player player, Transform held, CigaretteBurn burn, Transform head, Material particles,
            float seconds, int grip, bool toSide = false, Vector3? lipsPos = null, Quaternion? lipsRot = null)
        {
            if (Current != null || player == null || held == null || burn == null || head == null || player.PlayerBones == null ||
                player.PlayerBones.LeftPalm == null)
            {
                return false;
            }

            var go = new GameObject("SmokerArmedSmoke");
            var s = go.AddComponent<ArmedSmoke>();
            s._player = player;
            s._head = head;
            s._particles = particles;
            s._palm = player.PlayerBones.LeftPalm;
            try
            {
                var copy = Instantiate(held.gameObject, TrueLength.DrawnPosition(held), TrueLength.DrawnRotation(held));
                s._cig = copy.transform;             // (from the start: a failure below cleans it up)
                s._kind = Smokable.Of(held);
                copy.name = "SmokerArmedCigarette";
                TipGlow.TrackCopy(held, copy.transform);       // the coal and ash glow on the copy (its surfaces can't)
                copy.transform.localScale = TrueLength.CigaretteScale;
                CigaretteBurn.CopyLook(held, copy.transform);
                BurnTip.Freeze(copy.transform);
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                    if (r.gameObject.layer == 0)
                    {
                        // the first cigarette of a raid is dressed before the game puts the hands on their layer (8 from then on):
                        // every one is drawn with the hands
                        r.gameObject.layer = s._palm.gameObject.layer != 0 ? s._palm.gameObject.layer : LayerMask.NameToLayer("Player");
                    }
                }

                copy.SetActive(true);
                s._burn = burn.MoveTo(s._cig);       // the same burn, ash, coal and char, now on the copy
                s._ember = s._cig.Find("Ember");
                s._smoke = CigaretteSmoke.Create("SmokerArmedSmoke", CigaretteLook.SmokeMaterial(particles));
                s._exhale = ExhaleFx.Create(CigaretteLook.PuffMaterial(particles), CigaretteLook.SmokeMaterial(particles));
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: armed smoking couldn't take the cigarette ({ex.Message}): smoking normally");
                s.Cleanup();
                Destroy(go);
                return false;
            }

            // the cigarette where it is, in the head's frame: its place in the lips for the rest of the smoke
            var drawnAt = UMath.Vector3Zero;
            var drawnRot = UMath.QuaternionIdentity;
            var drawn = TrueLength.DrawnInHead(held, out drawnAt, out drawnRot);
            if (!drawn)
            {
                s._lipsRot = Quaternion.LookRotation(CornerDir, UMath.Vector3Up);
                s._lipsPos = UMath.Sub(Mouth, s._lipsRot * new Vector3 { x = 0f, y = 0f, z = s._kind.LipDepth });
            }
            else
            {
                // in the head as it is without the freelook (the clip put it at the mouth of a head looking ahead): its place for the rest of the
                // smoke, drawn from the live camera, so it turns with the head. Where it was drawn this frame, eased from (no jump).
                var cam = head.rotation;
                var unturned = FreeLook.Unturned(player, head);
                var back = Quaternion.Inverse(unturned) * cam;
                s._lipsPos = back * drawnAt;
                s._lipsRot = back * drawnRot;
                s._freelookAtTakeover = Quaternion.Angle(cam, unturned);
            }

            // the light-up has put it at the side of the mouth (ArmedSide), turned away from the weapon: its place for the whole smoke. No hand
            // comes back to move it (2026-12-04).
            s._homePos = s._lipsPos;
            s._homeRot = s._lipsRot;
            if (toSide && drawn && lipsPos.HasValue && lipsRot.HasValue)
            {
                // (Joel 2026-12-06: switched up at a drag, it sat at the drag's angle, pointing right into the raised weapon's stock: hidden
                // behind it but for the tip's smoke, seen only when inspected. Only the drag's position was ever checked. It settles at the
                // pose the lips held it in at the light-up's handoff, or the armed one's centre after a weapon-down: the eased move takes it there.)
                s._homePos = lipsPos.Value;
                s._homeRot = lipsRot.Value;
            }

            // (seen from outside the light-up stays in the middle of the mouth too)
            var outside = BodyStage.Third(player);
            if ((toSide || outside) && drawn)
            {
                // (weapon up asked for mid-smoke, SmokeSwitch: that light-up, or the drag the hand was in, left it in the middle of the
                // mouth; the lips take it to the corner the armed light-up would have left it at)
                ArmedSide.ToSide(ref s._homePos, ref s._homeRot);
            }
            // (Joel 2026-12-04, screenshot: "cig needs to be angled more". The light-up can only turn it 10 deg: the right arm is out of reach
            // past that (ArmedSide). The rest is done by the lips once that hand has let go: turned about where the lips hold it, the filter end
            // staying in the mouth, away from the weapon.)
            var extra = ExtraFor(s._kind);
            if (drawn && extra > 0.1f)
            {
                var pivot = UMath.Add(s._homePos, s._homeRot * new Vector3 { x = 0f, y = 0f, z = s._kind.LipDepth });
                s._homeRot = Quaternion.AngleAxis(-extra, UMath.Vector3Up) * s._homeRot;
                s._homePos = UMath.Sub(pivot, s._homeRot * new Vector3 { x = 0f, y = 0f, z = s._kind.LipDepth });
            }

            // (freelooking as it was taken over: from where it was drawn to its place in the head, 0.35 s; otherwise the two are the same)
            s._lipsFromPos = drawn ? drawnAt : s._lipsPos;
            s._lipsFromRot = drawn ? drawnRot : s._lipsRot;
            s._lipsEase = drawn && s._freelookAtTakeover > 0.5f ? 0f : 1f;
            if (drawn && (extra > 0.1f || toSide || outside))
            {
                s._lipsEaseSeconds = 0.9f;
                s._lipsEase = -0.3f;            // (about 0.27 s still: the fingers are off it first)
            }
            // (a V cigarette gone armed mid-smoke: armed smoking has no V grip, the left hand takes it in the pinch, as HandsSetup does)
            s._grip = UMath.Clamp(toSide && grip == 0 ? 1 : grip, 0, SessionGrip.Count - 1);
            s._fit = ArmedGrip.For(s._kind, s._grip);
            var now = Time.time;
            s._endsAt = now + UMath.Max(8f, seconds);
            s._schedule = new ArmedSchedule(() => UnityEngine.Random.value, seconds);
            s._nextGestureAt = now + s._schedule.First();
            s._plan = new InspectPlan(() => UnityEngine.Random.value, SmokerPlugin.ArmedLooks != null ? SmokerPlugin.ArmedLooks.Value : 2f, now);
            s._puffs = new ArmedPuffs(now, () => UnityEngine.Random.value);
            s._lastCigPos = s._cig.position;
            Current = s;
            _planned = null;
            s.Note($"took the {s._kind.Id} over{(toSide && lipsPos.HasValue ? " (weapon up, mid-smoke)" : "")}: {s._burn?.Describe() ?? "no burn"}; burns {seconds:0.0}s; grip {s._grip}, hold {s._fit}, in the lips at " +
                   $"{Cm(s._lipsPos)} (from the camera), size {s._cig.localScale.z:0.000}" +
                   (toSide && lipsRot.HasValue && drawn ? $"; settles at the lips' own pose, {Quaternion.Angle(drawnRot, lipsRot.Value):0} deg and " +
                       $"{UMath.Magnitude((UMath.Sub(drawnAt, lipsPos.Value))) * 1000f:0} mm off the drag's" : ""));
            return true;
        }

        // --- the gate ---------------------------------------------------------------------------------------------
        /// <summary>Whether the left hand may leave the weapon now, and if not why (logged when a puff is deferred).</summary>
        public static bool CanGesture(Player p, out string why)
        {
            why = null;
            if (p == null || p.HealthController == null || !p.HealthController.IsAlive)
            {
                why = "dead";
            }
            else if (!(p.HandsController?.TryCast<Player.FirearmController>() is Player.FirearmController fc))
            {
                why = "no firearm in the hands";
            }
            else if (fc.FirearmsAnimator == null || !fc.FirearmsAnimator.IsIdling())
            {
                why = "the weapon is busy (reload, malfunction, check, switch)";
            }
            else if (fc.IsTriggerPressed)
            {
                why = "firing";
            }
            else if (p.ProceduralWeaponAnimation != null && p.ProceduralWeaponAnimation.IsAiming)
            {
                why = "aiming";
            }
            else if (p.IsInventoryOpened)
            {
                why = "inventory open";
            }
            else if (p.LeftHandInteractionTarget != null)
            {
                why = StanceMod.Owns(p.LeftHandInteractionTarget) ? "the stance has the left hand" : "the left hand is on a door";
            }
            else
            {
                var mc = p.MovementContext;
                if (mc == null)
                {
                    why = "no movement context";
                }
                else if (mc.IsSprintEnabled)
                {
                    why = "sprinting";
                }
                else if (UMath.Abs(mc.Tilt) > 0.5f)
                {
                    why = "leaning";
                }
                else if (mc.IsInMountedState || mc.IsStationaryWeaponInHands)
                {
                    why = "mounted";
                }
                else if (mc.LeftStanceEnabled)
                {
                    why = "left shoulder";
                }
                else if (mc.CurrentState == null || (mc.CurrentState.Name != EPlayerState.Idle && mc.CurrentState.Name != EPlayerState.Run))
                {
                    why = MovingAs(mc.CurrentState?.Name);
                }
                else if (mc.PlayerAnimator != null && mc.PlayerAnimator.AnimatedInteractions != null &&
                         mc.PlayerAnimator.AnimatedInteractions.IsInteractionPlaying)
                {
                    why = "an interaction is playing";
                }
                else if (p.ActiveHealthController != null && p.ActiveHealthController.IsBodyPartDestroyed(EBodyPart.LeftArm))
                {
                    why = "left arm destroyed";
                }
            }

            return why == null;
        }

        /// <summary>The left hand is needed (or gone) this instant: a cigarette in it is dropped. Otherwise (aiming, firing, a
        /// lean, a step) there is a quarter of a second to put it back in the lips.</summary>
        private bool NeedsHandNow(Player p)
        {
            var mc = p.MovementContext;
            // (a shot isn't idle either: for a moment after the trigger, not idle means the shot)
            var firing = Time.time - _triggerAt < 0.45f;
            // a light / laser / scope-mode switch plays the weapon's mod-toggle state (not idle) for a moment: the hand is wanted,
            // not this instant: the cigarette goes back in the lips (Rescue), never dropped (Joel 2026-12-04: a toggle mid-look threw it).
            // So does inspecting the weapon (Joel 2026-12-06: it threw a cigarette being looked at). A door, a pickup, the inventory
            // opening, a helmet toggle (HandsWatch) put it back too (a player report 2026-12-11: a door dropped it to the floor).
            if (!(p.HandsController?.TryCast<Player.FirearmController>() is Player.FirearmController fc) || fc.FirearmsAnimator == null)
            {
                return true;
            }

            var everyday = HandsWatch.Recent(p);
            return !firing && !everyday && !ModToggleWatch.Recent(fc.FirearmsAnimator) && !LookWatch.Recent(fc.FirearmsAnimator) && !fc.FirearmsAnimator.IsIdling() ||
                   firing && fc.IsInReloadOperation() ||
                   !everyday && p.LeftHandInteractionTarget != null && !StanceMod.Owns(p.LeftHandInteractionTarget) || mc == null || mc.IsInMountedState || mc.IsStationaryWeaponInHands ||
                   mc.LeftStanceEnabled || !everyday && mc.PlayerAnimator != null && mc.PlayerAnimator.AnimatedInteractions != null &&
                   mc.PlayerAnimator.AnimatedInteractions.IsInteractionPlaying ||
                   p.ActiveHealthController != null && p.ActiveHealthController.IsBodyPartDestroyed(EBodyPart.LeftArm);
        }

        private static readonly Dictionary<EPlayerState, string> Moving = new Dictionary<EPlayerState, string>();

        /// <summary>(asked every frame while sprinting, jumping...: one string per state, not per frame)</summary>
        private static string MovingAs(EPlayerState? state)
        {
            if (state == null)
            {
                return "moving some way";
            }

            if (!Moving.TryGetValue(state.Value, out var text))
            {
                Moving[state.Value] = text = $"moving as {state.Value}";
            }

            return text;
        }

        // --- per frame --------------------------------------------------------------------------------------------
        private void OnEnable()
        {
            Application.onBeforeRender += PoseCigarette;
            Application.onBeforeRender += MeasureDiscard;        // (after it: the cigarette as drawn this frame)
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= PoseCigarette;
            Application.onBeforeRender -= MeasureDiscard;
        }

        /// <summary>The FP camera: ProceduralWeaponAnimation re-finds it ("Cam") for each weapon's prefab, so it is read
        /// every frame; the lips pose is kept in its frame (it also moves to the sight when aiming: the cheek weld).</summary>
        private void ResolveHead()
        {
            if (OnBody())
            {
                return;
            }

            var pwa = _player != null ? _player.ProceduralWeaponAnimation : null;
            var cam = pwa != null && pwa.HandsContainer != null ? pwa.HandsContainer.CameraTransform : null;
            var main = Camera.main != null ? Camera.main.transform : null;
            if (cam != null && cam.gameObject.activeInHierarchy)
            {
                _head = cam;
                if (main != null)
                {
                    var back = Quaternion.Inverse(main.rotation);
                    _standInPos = back * (UMath.Sub(cam.position, main.position));
                    _standInRot = back * cam.rotation;
                    _standInKnown = true;
                }

                return;
            }

            // Joel 2026-12-06 (weapon down): "when the player goes to grab the cig the cig briefly disappears". Between the weapon going
            // back to its pool and the smoking hands coming, the game's "Cam" can still be the pooled weapon's (switched off, parked):
            // the lips pose would follow it off screen. The last live Cam pose, kept on the real camera, stands in for it.
            if (_standInKnown && main != null)
            {
                if (_standIn == null)
                {
                    _standIn = new GameObject("SmokerArmedCamStandIn").transform;
                    Note($"the hands' camera bone is {(cam == null ? "gone" : "switched off")}: the lips follow a stand-in on the real camera");
                }

                _standIn.SetPositionAndRotation(UMath.Add(main.position, main.rotation * _standInPos), main.rotation * _standInRot);
                _head = _standIn;
                _standInFrames++;
            }
            else if (cam != null)
            {
                _head = cam;
            }
        }

        // --- seen from outside (BodyStage) ---
        private Transform _face;                               // the frame everything here hangs from then: the first-person one, moved so that
                                                               // the lips' place is the corner of the body's mouth
        private bool _third, _viewChanged;
        private Vector3 _faceFrom;                             // how it lay when the place in the lips last changed (eased with it)
        private float _faceFromYaw;

        /// <summary>The breath's and the draws' frame: the camera, or the body's own mouth.</summary>
        private Transform BreathFrom => _third ? BodyStage.Eyes(_player) ?? _head : _head;

        private bool OnBody()
        {
            try
            {
                return FollowBody();
            }
            catch (Exception ex)
            {
                BodyStage.Fail("the armed smoke on the body", ex);
                return false;
            }
        }

        private bool FollowBody()
        {
            var third = BodyStage.Third(_player);
            if (third != _third)
            {
                // (another place at once: no speeds across it, no strand of smoke from the one to the other)
                _third = third;
                _viewChanged = true;
                _headKnown = false;
                _error = UMath.Vector3Zero;
                _smoke?.Break();
            }

            var eyes = third ? BodyStage.Eyes(_player) : null;
            if (eyes == null)
            {
                return false;
            }

            BodyStage.Corner(_homePos, _homeRot, _kind.LipDepth, out var shift, out var yaw);
            if (_lipsEase < 1f)
            {
                var e = Ease(UMath.Clamp01(_lipsEase));
                shift = UMath.Lerp(_faceFrom, shift, e);
                yaw = UMath.Lerp(_faceFromYaw, yaw, e);
            }
            else
            {
                (_faceFrom, _faceFromYaw) = (shift, yaw);
            }

            if (_face == null)
            {
                _face = new GameObject("SmokerArmedFace").transform;
            }

            _face.SetPositionAndRotation(UMath.Add(eyes.position, eyes.rotation * shift), eyes.rotation * Quaternion.AngleAxis(yaw, UMath.Vector3Up));
            _head = _face;
            return true;
        }

        private Transform _standIn;
        private Vector3 _standInPos;
        private Quaternion _standInRot = UMath.QuaternionIdentity;
        private bool _standInKnown;
        private int _standInFrames;
        private Renderer _lowerPaper;
        private int _lowerFrames, _lowerUnseen;

        private void Update()
        {
            ResolveHead();
            // the cigarette gone (tossed, dropped) only ends the session once the hand is back on the weapon
            if (!Singleton<GameWorld>.Instantiated || _player == null || _head == null || (_cig == null && (!_discarded || _phase == ArmedPhase.None)))
            {
                Note("the raid or the player is gone: cleaned up");
                End();
                return;
            }

            if (_player.HealthController == null || !_player.HealthController.IsAlive)
            {
                Note("died: the cigarette falls from the lips");
                Drop();
                End();
                return;
            }

            var now = Time.time;
            if (_phase != ArmedPhase.None)
            {
                GesturePose(out _, out _);       // the phase clock runs even on frames the game skips the IK
                if (!Il2CppHelpers.Same(Current, this))
                {
                    return;                      // that was its end (2026-11-29 raid: a second toss was begun, with nothing in the hand)
                }
            }

            var free = CanGesture(_player, out var why);
            if (_player.HandsController?.TryCast<Player.FirearmController>() is Player.FirearmController gun && gun.IsTriggerPressed)
            {
                _triggerAt = now;
            }

            // (a weapon stance just taken is still moving the weapon: the hand counts as free from its end)
            if (StanceMod.Current != _seenStance)
            {
                _seenStance = StanceMod.Current;
                _stanceAt = now;
            }

            // the one test of whether a look may be taken (StanceMod.BlocksLook): asked here once a frame, used when a look is picked, as it
            // begins and on every frame of it. A frame it blocks keeps the plan quiet for a while (no look the moment a stance is left).
            _lookBlock = TabletLink.Holds != 0 ? null : StanceMod.BlocksLook();
            if (_lookBlock != null)
            {
                _plan.Quiet(now, InspectPlan.AfterBlock);
            }

            if (SmokerPlugin.DebugLog.Value && _lookBlock != _lookBlockLogged)
            {
                Note(_lookBlock != null ? $"looks blocked: {_lookBlock} ({StanceMod.Describe()})" : $"looks allowed again ({StanceMod.Describe()})");
                _lookBlockLogged = _lookBlock;
            }

            var settled = free && now - _stanceAt > 0.7f;
            _freeSince = !settled ? -1f : _freeSince < 0f ? now : _freeSince;
            WatchCamera();
            TakeRequest(now);
            var covered = _cig != null ? MouthAccess.BlockedNow(_player) : null;
            if (covered != null)
            {
                MouthCovered(covered);
                return;
            }

            if (StepTablet(now))
            {
                return;
            }

            if (_phase == ArmedPhase.Rescue)
            {
                if (NeedsHandNow(_player))
                {
                    Abort(why ?? "the hand is needed", true);
                }
            }
            else if (_lookBlock != null && (_gesture == ArmedGesture.Inspect || _gesture == ArmedGesture.Ash) && !_isDiscard && _phase != ArmedPhase.None &&
                     _phase != ArmedPhase.Abort && _phase != ArmedPhase.Home)
            {
                // a blocking stance taken mid-look: back in the lips (put back if there is time, else as Abort decides), the hand to the weapon
                Abort($"look blocked: {_lookBlock}", false);      // (a stance never needs the hand this instant: put back, never dropped)
            }
            else if (_phase != ArmedPhase.None && _phase != ArmedPhase.Abort && _phase != ArmedPhase.Home)
            {
                var stance = _player.MovementContext != null ? _player.MovementContext.PoseLevel : _poseLevel;
                var turned = StanceMod.Current != _weaponStance;
                if (!free || UMath.Abs(stance - _poseLevel) > 0.1f || turned)
                {
                    Abort(!free ? why : turned ? $"stance {_weaponStance} to {StanceMod.Current}" : "stance changed", NeedsHandNow(_player));
                }
            }
            else if (_phase == ArmedPhase.Home && !free)
            {
                Abort(why, true);           // already on its way back: just sooner
            }

            if (_phase == ArmedPhase.None && (_lowerWanted || _lowering))
            {
                StepLower(now);
                return;
            }

            if (_phase == ArmedPhase.None)
            {
                if (!_discardDue && now >= _endsAt)
                {
                    _discardDue = true;
                    Note("burnt down: discarding at the next safe moment");
                }

                // (burnt out, it stays in the lips until the left hand is free to take it: never thrown from the mouth)

                // not while a breath is in, nor a gesture that the cigarette would end in the middle of; only once the hand has been
                // free for a moment (between two shots, or just out of the sights, it is about to be needed again)
                var forcedLook = _asked && now < _askedUntil;
                if (forcedLook && _lookBlock != null)
                {
                    _asked = false;                 // (not kept for when the stance is left: no look replayed then)
                    forcedLook = false;
                    Note($"inspection asked for: blocked ({_lookBlock})");
                }
                var room = _endsAt - now;
                var due = _discardDue || room > ArmedSchedule.Room && (forcedLook || now >= _nextGestureAt);
                if (due && (_cancelled || !_puffs.Busy && now - _lastGestureEnd > 1.5f))
                {
                    if (!_discardDue && !StanceMod.ShowsCigarette(StanceMod.Current))
                    {
                        why = $"{StanceMod.Current}: the weapon is in the way";
                        free = false;
                    }

                    if (free && _freeSince >= 0f && now - _freeSince >= (_cancelled ? 0.05f : ArmedSchedule.Settle))
                    {
                        var next = _discardDue ? ArmedGesture.Discard : forcedLook ? ArmedGesture.Inspect : PickGesture(now);
                        if (next == ArmedGesture.Ash && _lookBlock != null)
                        {
                            next = ArmedGesture.DragOut;    // (out in front with the weapon held so: no; the ash drops by itself if it must)
                        }

                        if (next == ArmedGesture.Inspect && _lookBlock != null)
                        {
                            Note($"look not taken: {_lookBlock}");
                            next = ArmedGesture.DragOut;
                        }

                        Begin(next);
                    }
                    else if (SmokerPlugin.DebugLog.Value && now - _deferLogged > 5f)
                    {
                        _deferLogged = now;
                        Note($"{(_discardDue ? "discard" : "gesture")} deferred: {why ?? "only just free"}");
                    }
                }
            }

        }

        private float _deferLogged = -10f;
        private float _ashTappedAt = -100f, _ashBlockedLogged = -100f;
        private bool _ashTapped;

        /// <summary>The next gesture: a look when the plan has one due and nothing blocks it, otherwise a drag.</summary>
        private ArmedGesture PickGesture(float now)
        {
            var forced = SmokerPlugin.ForceArmedGesture != null ? SmokerPlugin.ForceArmedGesture.Value : ArmedGesture.Auto;
            if (forced != ArmedGesture.Auto && forced != ArmedGesture.Discard)
            {
                return forced;
            }

            // the ash, when enough has built up: tapped off out in front (not every gesture: a quiet half minute between two)
            if (_burn != null && _burn.AshWantsTap && now - _ashTappedAt > 30f)
            {
                if (_lookBlock == null)
                {
                    return ArmedGesture.Ash;
                }

                if (SmokerPlugin.DebugLog.Value && now - _ashBlockedLogged > 20f)
                {
                    _ashBlockedLogged = now;
                    Note($"ash {_burn.AshMm:0.0} mm wants tapping, not now ({_lookBlock}): it drops by itself past its length");
                }
            }

            if (_plan.Due(now))
            {
                var why = _lookBlock ?? (now - _puffs.LastBreathAt < InspectPlan.AfterPuff ? "just after a puff" : null);
                if (why == null)
                {
                    return ArmedGesture.Inspect;
                }

                _plan.PutOff(now);
                if (SmokerPlugin.DebugLog.Value)
                {
                    Note($"look due but put off ({why}): next from {_plan.DueAt - now:0} s");
                }
            }

            return _schedule.Pick(_lastGesture);
        }

        /// <summary>F12 Debug "Inspect now" (and its key): an inspection as soon as the hand is free, for the next 20 s.</summary>
        private void TakeRequest(float now)
        {
            var key = SmokerPlugin.InspectKey.Value;
            var pressed = KeyPress.Down(key);
            if (SmokerPlugin.InspectNow.Value)
            {
                SmokerPlugin.InspectNow.Value = false;
                pressed = true;
            }

            if (KeyPress.Down(SmokerPlugin.PutOutKey.Value) && !Cursor.visible)
            {
                CancelByPlayer();
            }

            if (pressed)
            {
                _asked = true;
                _askedUntil = now + 20f;
                CanGesture(_player, out var why);
                Note(_discardDue ? "inspection asked for: burnt down, no"
                    : _endsAt - now <= ArmedSchedule.Room ? "inspection asked for: too little of it left"
                    : why != null ? $"inspection asked for, waiting: {why}" : "inspection asked for");
            }
        }

        /// <summary>Debug: where the inspected cigarette is on screen (x, y 0..1 are in view), once it is out there.</summary>
        private void Seen()
        {
            if (!SmokerPlugin.DebugLog.Value || _cig == null || Camera.main == null)
            {
                return;
            }

            var filter = Camera.main.WorldToViewportPoint(_cig.position);
            var tip = Camera.main.WorldToViewportPoint(_cig.TransformPoint(_burn?.TipLocal ?? new Vector3 { x = 0f, y = 0f, z = _kind.Length }));
            Note($"inspection in view: filter ({filter.x:0.00}, {filter.y:0.00}), tip ({tip.x:0.00}, {tip.y:0.00}), {tip.z * 100f:0} cm away");
        }

        private void Begin(ArmedGesture gesture)
        {
            if (gesture == ArmedGesture.Drag)
            {
                gesture = ArmedGesture.DragOut;     // (the hold at the lips is gone: F12's forced "Drag" too takes it out for the exhale)
            }

            _gesture = _lastGesture = gesture;
            _away = 0f;
            _eased = UMath.QuaternionIdentity;
            _foldLimit = ArmedGrip.OutFold;
            _isDiscard = gesture == ArmedGesture.Discard;
            _withExhaleTrip = gesture == ArmedGesture.DragOut;
            if (_isDiscard)
            {
                _toss = PickToss();
                ReachOfToss();
            }

            if (gesture == ArmedGesture.Inspect)
            {
                _asked = false;
                _plan.Taken(Time.time);
                _wristWorst = 0f;
            }

            _weaponStance = StanceMod.Current;
            _cameraAt = _head.localPosition;
            _cameraTurn = _head.localRotation;
            _cameraMoved = _cameraTurned = 0f;
            _poseLevel = _player.MovementContext != null ? _player.MovementContext.PoseLevel : 0f;
            SetPhase(ArmedPhase.Reach, gesture == ArmedGesture.Discard ? ReachSeconds * 0.92f : About(ReachSeconds));
            if (!SmokerPlugin.DebugLog.Value)
            {
                return;                 // (one a gesture, every 20-40 s: the diagnostics' business, not normal play's log)
            }

            Note(_isDiscard ? $"discard ({ArmedToss.All[_toss].Name}): the left hand comes up for it"
                : gesture == ArmedGesture.Inspect ? $"inspecting: the left hand takes it out for a look ({StanceMod.Describe()}; next look from " +
                                                    $"{_plan.DueAt - Time.time:0} s)"
                : gesture == ArmedGesture.Ash ? $"ashing: {(_burn != null ? _burn.AshMm : 0f):0.0} mm of ash built up, the left hand taps it off"
                : _withExhaleTrip ? "drag, out of the lips for the exhale" : "drag at the lips");
        }

        private void SetPhase(ArmedPhase phase, float length)
        {
            _phase = phase;
            _phaseAt = Time.time;
            _phaseLength = length;
        }

        private const float ReachSeconds = ArmedGrip.ReachSeconds, HomeSeconds = ArmedGrip.HomeSeconds, RescueSeconds = 0.26f;
        private const float CarrySeconds = 0.46f;              // off the lips to where a discard starts
        private const float TossHomeSeconds = 0.62f;           // the empty hand, back to the weapon

        /// <summary>No two reaches take exactly as long.</summary>
        private static float About(float seconds) => seconds * UnityEngine.Random.Range(0.93f, 1.1f);

        private float U => _phaseLength > 0f ? UMath.Clamp01((Time.time - _phaseAt) / _phaseLength) : 1f;

        private static float Ease(float u) => u * u * (3f - 2f * u);

        /// <summary>Something needs the hand: back to the live weapon grip in 0.15 s from wherever the pose is. A cigarette out
        /// of the lips: put back on the way if there is time for it, else dropped (never floated back to the mouth).</summary>
        private void Abort(string why, bool now)
        {
            Note($"gesture interrupted ({why}) in {_phase}: {(_inHand ? now || _phase == ArmedPhase.Toss ? "dropped, " : "put back, " : "")}hand back to the weapon");
            _puffs?.Cut(Time.time);
            _lastGestureEnd = Time.time;
            _nextGestureAt = Time.time + _schedule.AfterInterruption(_inspected);
            if (_inHand && !now && _phase != ArmedPhase.Toss && !(_isDiscard && (_phase == ArmedPhase.Reach || _phase == ArmedPhase.Draw)))
            {
                SetPhase(ArmedPhase.Rescue, RescueSeconds);
                return;
            }

            if (_inHand && (now || _phase == ArmedPhase.Toss))
            {
                Drop();
            }
            else if (_inHand)
            {
                BackToLips();       // a discard not begun: still at the lips
            }

            _abortFrom = _w;
            _abortFingers = _fingers;
            SetPhase(ArmedPhase.Abort, 0.15f);
        }

        private float _abortFingers;

        /// <summary>The gesture's pose this frame (world) and blend weights. Called from the IkProcess postfix, so the
        /// phase clock runs on the frame the IK is solved.</summary>
        private bool GesturePose(out Vector3 pos, out Quaternion rot)
        {
            // at the lips (standing off them by _off while the fingers are open), and out for the exhale or a look
            var lipsPalm = PalmAt(UMath.Vector3Zero, UMath.QuaternionIdentity);
            var away = _gesture == ArmedGesture.Inspect ? LookPose(_phase == ArmedPhase.Away ? Time.time - _phaseAt : 0f)
                : _gesture == ArmedGesture.Ash ? AshPose(_phase == ArmedPhase.Away ? Time.time - _phaseAt : 0f)
                : OutPose(_phase == ArmedPhase.Away ? Time.time - _phaseAt : 0f);
            pos = lipsPalm.Item1;
            rot = lipsPalm.Item2;
            var u = U;
            switch (_phase)
            {
                case ArmedPhase.Reach:
                    ArmedGrip.ReachAt(u, out _w, out _off, out _hold, out _fingers);
                    pos = PalmAt(UMath.Mul(ArmedGrip.Approach[_fit], _off), UMath.QuaternionIdentity).Item1;
                    if (u >= 1f)
                    {
                        if (_gesture != ArmedGesture.Drag)
                        {
                            TakeInHand();
                        }

                        // (a short pinch before it is taken for a look or thrown away)
                        var draw = _gesture == ArmedGesture.Drag || _gesture == ArmedGesture.DragOut ? UnityEngine.Random.Range(1.0f, 1.4f) : _isDiscard ? 0.16f : 0.3f;
                        if (draw > 0.5f)
                        {
                            _puffs.Draw(Time.time, draw, _withExhaleTrip ? 0.55f : 0.65f, 0.75f);
                        }

                        SetPhase(ArmedPhase.Draw, draw);
                    }

                    break;
                case ArmedPhase.Draw:
                    _w = 1f;
                    _fingers = 1f;
                    _hold = 1f;
                    if (u >= 1f)
                    {
                        _puffs.Cut(Time.time);
                        if (_isDiscard)
                        {
                            if (!_inHand)
                            {
                                TakeInHand();           // (a drag at the lips turned into the toss)
                            }

                            SetPhase(ArmedPhase.Out, CarrySeconds);
                        }
                        else if (_gesture == ArmedGesture.Ash)
                        {
                            _ashTapped = false;
                            SetPhase(ArmedPhase.Out, 0.60f);
                        }
                        else if (_gesture == ArmedGesture.Inspect)
                        {
                            _lookSeconds = UnityEngine.Random.Range(1.6f, 2.4f);
                            _lookSide = UnityEngine.Random.value < 0.5f ? 1f : -1f;
                            SetPhase(ArmedPhase.Out, 0.70f);
                        }
                        else
                        {
                            SetPhase(_withExhaleTrip ? ArmedPhase.Out : ArmedPhase.Home, _withExhaleTrip ? 0.60f : HomeSeconds);
                        }
                    }

                    break;
                case ArmedPhase.Out:
                    _w = 1f;
                    _fingers = 1f;
                    // off the lips: careful first, quicker once clear, the wrist trailing (HumanEase)
                    if (_isDiscard)
                    {
                        away = TossPose(UMath.Vector3Zero, UMath.QuaternionIdentity);
                    }

                    pos = UMath.Add(UMath.Lerp(lipsPalm.Item1, away.Item1, HumanEase.Leave(u)), Arc(u));
                    rot = Quaternion.Slerp(lipsPalm.Item2, away.Item2, HumanEase.Turn(HumanEase.Leave(u), u));
                    if (u >= 1f && _isDiscard)
                    {
                        SetPhase(ArmedPhase.Toss, ArmedToss.All[_toss].Seconds);
                    }
                    else if (u >= 1f)
                    {
                        if (_gesture == ArmedGesture.Inspect)
                        {
                            _inspected = true;
                            Seen();
                        }

                        SetPhase(ArmedPhase.Away, _gesture == ArmedGesture.Inspect ? _lookSeconds : _gesture == ArmedGesture.Ash ? AshSeconds
                            : UnityEngine.Random.Range(0.9f, 1.4f));
                    }

                    break;
                case ArmedPhase.Away:
                    _w = 1f;
                    _fingers = 1f;
                    pos = away.Item1;
                    rot = away.Item2;
                    if (_gesture == ArmedGesture.Ash && !_ashTapped && Time.time - _phaseAt >= AshFirstTap)
                    {
                        // the ash lets go at the bottom of the first tap, moving the way the hand was going
                        _ashTapped = true;
                        _ashTappedAt = Time.time;
                        var mm = _burn != null ? _burn.AshMm : 0f;
                        _burn?.TapAsh(_head.rotation * new Vector3 { x = 0f, y = -0.45f, z = 0.05f });
                        Note($"ash tapped off: {mm:0.0} mm, {(_burn != null ? _burn.AshMm : 0f):0.0} mm left on it");
                    }

                    if (u >= 1f)
                    {
                        SetPhase(ArmedPhase.In, _gesture == ArmedGesture.Inspect ? 0.63f : 0.54f);
                        if (_gesture == ArmedGesture.Ash && !_ashTapped)
                        {
                            _ashTappedAt = Time.time;   // (cut short before the tap: not again at once)
                        }
                    }

                    break;
                case ArmedPhase.In:
                    _w = 1f;
                    _fingers = 1f;
                    // back to the lips: quicker through the open, then settling onto them, the wrist trailing (HumanEase)
                    var back = HumanEase.Settle(u);
                    pos = UMath.Add(UMath.Lerp(away.Item1, lipsPalm.Item1, back), Arc(u));
                    rot = Quaternion.Slerp(away.Item2, lipsPalm.Item2, HumanEase.Turn(back, u));
                    if (u >= 1f)
                    {
                        BackToLips();
                        SetPhase(ArmedPhase.Home, HomeSeconds);
                    }

                    break;
                case ArmedPhase.Rescue:
                    _w = 1f;
                    _fingers = 1f;
                    (pos, rot) = FromHead(_poseAtAbortPos, _poseAtAbortRot);
                    pos = UMath.Lerp(pos, lipsPalm.Item1, Ease(u));
                    rot = Quaternion.Slerp(rot, lipsPalm.Item2, Ease(u));
                    if (u >= 1f)
                    {
                        BackToLips();
                        SetPhase(ArmedPhase.Home, 0.45f);
                    }

                    break;
                case ArmedPhase.Toss:
                    _w = 1f;
                    _fingers = 1f;
                    // (put out on its way: the hand comes into the gesture first, which then plays at its own speed: the one the
                    // cigarette leaves with)
                    var tossSeconds = ArmedToss.All[_toss].Seconds;
                    ArmedToss.All[_toss].At(UMath.Clamp01((u * _phaseLength - (_phaseLength - tossSeconds)) / tossSeconds), out var offset, out var turn);
                    (pos, rot) = TossPose(offset, turn);
                    if (_tossBlend)
                    {
                        // from where the hand was holding it, into the toss's own path
                        var (fp, fr) = FromHead(_tossFrom, _tossFromRot);
                        var k = Ease(UMath.Clamp01(u / 0.55f));
                        pos = UMath.Lerp(fp, pos, k);
                        rot = Quaternion.Slerp(fr, rot, k);
                    }

                    if (u >= 1f)
                    {
                        _tossBlend = false;
                        Release();
                        SetPhase(ArmedPhase.Home, TossHomeSeconds);
                    }

                    break;
                case ArmedPhase.Home:
                    ArmedGrip.HomeAt(u, out _w, out _off, out _hold, out _fingers);
                    pos = PalmAt(UMath.Mul(ArmedGrip.Approach[_fit], _off), UMath.QuaternionIdentity).Item1;
                    if (_discarded)
                    {
                        // the hand follows through from the speed it let go at (it stopped dead at the release)
                        ArmedToss.All[_toss].After(u * _phaseLength, 0.045f, out var run, out var last);
                        (pos, rot) = TossPose(run, last);
                        _w = 1f - Ease(u);          // nothing left to keep clear of: straight back
                        _hold = 1f - Ease(UMath.InverseLerp(0f, 0.12f, u));      // the fingers part at once
                    }

                    if (u >= 1f)
                    {
                        FinishGesture();
                    }

                    break;
                case ArmedPhase.Abort:
                    _w = _abortFrom * (1f - Ease(u));
                    _fingers = _abortFingers * (1f - Ease(u));
                    (pos, rot) = FromHead(_poseAtAbortPos, _poseAtAbortRot);
                    if (u >= 1f)
                    {
                        FinishGesture();
                    }

                    break;
                default:
                    _w = 0f;
                    _fingers = 0f;
                    return false;
            }

            if (_phase != ArmedPhase.Abort && _phase != ArmedPhase.Rescue)
            {
                // from the head: kept in the world, the player walked away from it during the way back
                var inverse = Quaternion.Inverse(_head.rotation);
                _poseAtAbortPos = inverse * (UMath.Sub(pos, _head.position));
                _poseAtAbortRot = inverse * rot;
            }

            return _phase != ArmedPhase.None;
        }

        private float _hold = 1f;

        // --- debug: the left fingers against the cigarette through an armed discard (Joel 2026-12-04: "the cigarette passes through the
        // hand"; these throws were never rendered). The closest any finger joint comes to the shaft's line, held and for 0.4 s thrown. Bone
        // lines: the glove's skin is ~8-12 mm off them, so under ~8 mm the shaft is in the finger.
        private float _discardClosest = float.PositiveInfinity, _discardClosestAt;
        private string _discardClosestWhere;
        private float _releasedAt = -10f;
        private Transform _thrownCopy;

        private void MeasureDiscard()
        {
            if (!SmokerPlugin.DebugLog.Value || !_isDiscard || !_digitsFound || _palm == null)
            {
                return;
            }

            var after = Time.time - _releasedAt;
            Transform shaft = _cig != null && _inHand ? _cig : after < 0.4f ? _thrownCopy : null;
            if (shaft == null)
            {
                return;
            }

            var tipZ = _burn != null ? _burn.TipLocal.z : _kind.Length;
            var a = shaft.position;
            var b = shaft.TransformPoint(new Vector3 { x = 0f, y = 0f, z = tipZ });
            for (var d = 0; d < 5; d++)
            {
                for (var j = 0; j < 3; j++)
                {
                    var bone = _digits[d, j];
                    if (bone == null)
                    {
                        continue;
                    }

                    var p = bone.position;
                    var ab = UMath.Sub(b, a);
                    var t = UMath.Clamp01(UMath.Dot(UMath.Sub(p, a), ab) / UMath.Max(1e-9f, UMath.SqrMagnitude(ab)));
                    var dist = UMath.Magnitude((UMath.Sub(UMath.Add(a, UMath.Mul(ab, t)), p)));
                    if (dist < _discardClosest)
                    {
                        _discardClosest = dist;
                        _discardClosestAt = _inHand ? Time.time - _phaseAt : after;
                        _discardClosestWhere = $"{(_inHand ? _phase.ToString() : "thrown")}, digit {d + 1} joint {j + 1}, {t * 100f:0}% along";
                    }
                }
            }
        }

        private void ReportDiscard()
        {
            if (SmokerPlugin.DebugLog.Value && !float.IsPositiveInfinity(_discardClosest))
            {
                Note($"discard {ArmedToss.All[_toss].Name}, grip {_fit}: closest finger joint to the shaft {_discardClosest * 1000f:0.0} mm " +
                     $"({_discardClosestWhere}, {_discardClosestAt:0.00} s in)");
            }

            _discardClosest = float.PositiveInfinity;
        }

        /// <summary>The hands' squash: its axis (world) and factor, as it is about to be drawn this frame.</summary>
        private Vector3 SquashAxis => _player.HandsRotation * UMath.Vector3Forward;

        private float SquashK => UMath.Clamp(_player.RibcageScaleCurrent, 0.4f, 1.2f);

        /// <summary>The palm for the IK (world, unsquashed): holding the cigarette where it lies in the lips, moved by `offset` and
        /// turned about the palm by `turn` (camera axes, as drawn).</summary>
        private (Vector3, Quaternion) PalmAt(Vector3 offset, Quaternion turn)
        {
            var q = _head.rotation;
            var dir = _homeRot * UMath.Vector3Forward;
            ArmedGrip.PalmFor(_fit, q * (UMath.Add(_homePos, UMath.Mul(dir, _kind.GripZ))), q * dir, q, SquashAxis, SquashK, out var pos, out var rot);
            return (UMath.Add(UMath.Add(_head.position, pos), ArmedGrip.Unsquash(q * (UMath.Sub(offset, _error)), SquashAxis, SquashK)), q * turn * Quaternion.Inverse(q) * rot);
        }

        // Where the palm was drawn against where the arithmetic above puts it, from the camera in its axes. The game squashes the
        // arm about the ribcage and the camera about the hands prefab: two points, so the squash leaves a constant offset
        // along the view between them (2026-11-29 raid: 5.2 mm at every one of five transfers, 0.0 deg; the thickness of the
        // fingers' hold on a 7.8 mm cigarette). Measured every frame the arm is steered and taken off the next.
        private Vector3 _error;
        private Vector3 _steered;
        private int _steeredFrame = -1;

        private void MeasureError()
        {
            if (_steeredFrame != Time.frameCount || _palm == null || _w <= 0f)
            {
                return;
            }

            var drawn = UMath.Sub(_palm.position, _head.position);
            var off = Quaternion.Inverse(_head.rotation) * (UMath.Sub(drawn, ArmedGrip.Squash(_steered, SquashAxis, SquashK)));
            _error = UMath.Lerp(_error, UMath.ClampMagnitude(off, 0.03f), 0.5f);
        }

        private (Vector3, Quaternion) FromHead(Vector3 pos, Quaternion rot) => (UMath.Add(_head.position, _head.rotation * pos), _head.rotation * rot);

        /// <summary>The look: the hand out in view, turned to show the cigarette from the side, then rolled a little one way and
        /// the other. The cigarette is in the hand throughout and turns only with it.</summary>
        private (Vector3, Quaternion) LookPose(float t)
        {
            var w = UMath.Sin(Mathf.PI * UMath.Clamp01(t / UMath.Max(0.5f, _lookSeconds)));      // 0 at both ends: the way in and out
            var sway = _lookSide * w * w * UMath.Sin(2f * Mathf.PI * t / UMath.Max(0.5f, _lookSeconds));
            return PalmAt(UMath.Add(ArmedGrip.LookAt[_fit], UMath.Mul(new Vector3 { x = 0f, y = 0.004f, z = 0.003f }, (w * w))),
                Quaternion.Euler(2.5f * w * w, 13f * sway, 5f * sway) * ArmedGrip.LookTurn[_fit]);
        }

        /// <summary>Held out between a drag and the way back: the hand breathes, it isn't nailed to the view.</summary>
        private (Vector3, Quaternion) OutPose(float t)
        {
            var ease = Ease(UMath.Clamp01(t / 0.5f));
            var life = UMath.Mul(new Vector3 { x = 0.0012f * UMath.Sin(1.7f * t), y = 0.0020f * UMath.Sin(2.3f * t + 0.6f), z = 0.0010f * UMath.Sin(1.3f * t) }, ease);
            return PalmAt(UMath.Add(ArmedGrip.OutAt[_fit], life), Quaternion.Euler(0.9f * ease * UMath.Sin(1.9f * t), 0.7f * ease * UMath.Sin(1.5f * t), 0f) * ArmedGrip.OutTurn[_fit]);
        }

        private const float AshSeconds = 1.05f, AshFirstTap = 0.32f, AshSecondTap = 0.62f;

        /// <summary>Ashing (Joel 2026-12-04: "a small tap or flick that dislodges accumulated ash"): held out where a drag's exhale holds it,
        /// then two short flicks of the wrist, tip down (the second lighter); the grip doesn't change, the hand moves as one.</summary>
        private (Vector3, Quaternion) AshPose(float t)
        {
            float Tap(float at, float width)
            {
                var x = (t - at) / width;
                return x <= -1f || x >= 1f ? 0f : (1f - x * x) * (1f - x * x);
            }

            var tap = Tap(AshFirstTap, 0.11f) + 0.6f * Tap(AshSecondTap, 0.10f);
            var (pos, rot) = OutPose(t);
            var q = _head.rotation;
            // down a few millimetres and the wrist flicked: the tip, out past the fingers, dips most
            return (UMath.Add(pos, ArmedGrip.Unsquash(q * new Vector3 { x = 0f, y = -0.007f * tap, z = 0.002f * tap }, SquashAxis, SquashK)),
                q * Quaternion.AngleAxis(11f * tap, UMath.Vector3Right) * Quaternion.Inverse(q) * rot);
        }

        /// <summary>Where a discard is made: out in front, where the hand holds the cigarette after a drag (its wrist is at ease there,
        /// ArmedGrip.OutAt). With the weapon raised in front of the face it stays near the lips.</summary>
        private (Vector3, Quaternion) TossPose(Vector3 offset, Quaternion turn) =>
            PalmAt(UMath.Add(UMath.Mul(ArmedGrip.OutAt[_fit], _tossReach), offset), turn * Quaternion.Slerp(UMath.QuaternionIdentity, ArmedGrip.OutTurn[_fit], _tossReach));

        private float _tossReach = 1f;

        private void ReachOfToss() => _tossReach = StanceMod.ShowsCigarette(StanceMod.Current) ? 1f : 0.35f;

        /// <summary>Off the lips and back to them in a shallow bow below the straight line, not along it (still at both ends).</summary>
        private Vector3 Arc(float u)
        {
            var s = UMath.Sin(Mathf.PI * UMath.Clamp01(u));
            return ArmedGrip.Unsquash(UMath.Mul(_head.rotation * new Vector3 { x = -0.006f, y = -0.012f, z = 0f }, (s * s)), SquashAxis, SquashK);
        }

        private void FinishGesture()
        {
            _phase = ArmedPhase.None;
            _off = 0f;
            _w = 0f;
            _fingers = 0f;
            _lastGestureEnd = Time.time;
            ReportWrist();
            if (!_discarded && SmokerPlugin.DebugLog.Value)
            {
                Note($"hand back on the weapon, stance {_weaponStance}{CameraNote()}");
            }

            _nextGestureAt = UMath.Max(_nextGestureAt, Time.time + _schedule.Pause());
            if (_discarded)
            {
                ReportDiscard();
                Note($"discarded; the hand is back on the weapon{CameraNote()}");
                End();
            }
        }

        // --- the cigarette's owner --------------------------------------------------------------------------------
        private void TakeInHand()
        {
            _inHand = true;
            _takeEase = 0f;
        }

        private void BackToLips()
        {
            // (the cigarette is where it was last drawn; the camera has moved on since: its frame then, kept in PoseCigarette)
            _lipsFromPos = _drawnPos;
            _lipsFromRot = _drawnRot;
            _lipsEase = 0f;
            _inHand = false;
            if (SmokerPlugin.DebugLog.Value)
            {
                Note($"back in the lips, {UMath.Magnitude((UMath.Sub(_drawnPos, _homePos))) * 1000f:0.0} mm and " +
                     $"{Quaternion.Angle(_drawnRot, _homeRot):0.0} deg off its place; {Look()}");
            }
        }

        /// <summary>Debug: what the cigarette is drawn with, to compare before and after each transfer.</summary>
        private string Look()
        {
            var paper = _cig != null ? _cig.Find("Paper")?.GetComponent<Renderer>() : null;
            return paper == null ? "no paper" : $"{paper.sharedMaterial?.name} #{paper.sharedMaterial?.GetInstanceID()}, layer {paper.gameObject.layer}, " +
                $"scale {_cig.lossyScale:F3}, shadows {paper.shadowCastingMode}/{paper.receiveShadows}, {_burn?.Describe() ?? "no burn"}";
        }

        private Vector3 _drawnPos;                  // the cigarette as last drawn, from the camera
        private Quaternion _drawnRot = UMath.QuaternionIdentity;

        // SPT 5 check (2026-12-09, Joel: "the cig flies away and comes back" with the weapon up): who moves it, up to 12 times a smoke
        private bool _poseSet;
        private int _jumpNotes;

        /// <summary>Before posing: is the cigarette still where the last frame left it (in the camera's frame)? Not: something else moved it.</summary>
        private void CheckMovedSince()
        {
            if (!_poseSet || _jumpNotes >= 12 || _cig == null || _head == null)
            {
                return;
            }

            var found = Quaternion.Inverse(_head.rotation) * UMath.Sub(_cig.position, _head.position);
            var off = UMath.Magnitude(UMath.Sub(found, _drawnPos));
            if (off > 0.03f)
            {
                _jumpNotes++;
                var parent = _cig.parent;
                SmokerPlugin.Logger.LogInfo($"Smoker: armed check: the cigarette was moved since the last frame by something else: found {off * 100f:0.0} cm " +
                                           $"from where it was put, at {Cm(found)} (put at {Cm(_drawnPos)}), parent {(parent != null ? parent.name : "none")}, " +
                                           $"in hand {_inHand}, frame {Time.frameCount}");
            }
        }

        /// <summary>After posing: did our own pose jump more than 3 cm in one frame?</summary>
        private void CheckOwnJump(Vector3 at)
        {
            if (_poseSet && _jumpNotes < 12)
            {
                var step = UMath.Magnitude(UMath.Sub(at, _drawnPos));
                if (step > 0.03f && Time.deltaTime < 0.1f)
                {
                    _jumpNotes++;
                    var palm = _palm != null ? Quaternion.Inverse(_head.rotation) * UMath.Sub(_palm.position, _head.position) : default;
                    SmokerPlugin.Logger.LogInfo($"Smoker: armed check: our pose jumped {step * 100f:0.0} cm in one frame: {Cm(_drawnPos)} -> {Cm(at)}; " +
                                               $"in hand {_inHand}, take {_takeEase:0.00}, pull {_pull:0.00}, lips ease {_lipsEase:0.00}, " +
                                               $"palm {(_palm != null ? Cm(palm) : "none")}, frame {Time.frameCount}; phase {_phase}, weight {_w:0.00}, " +
                                               $"steered this frame {_steeredFrame == Time.frameCount} (last {_steeredFrame}), AdjustElbows calls {ArmedIkPatch.Calls}, " +
                                               $"arm solved {ArmSolved}");
                }
            }

            _poseSet = true;
        }


        private void Release()
        {
            if (_cig == null)
            {
                return;
            }

            _inHand = false;
            _discarded = true;
            Note($"released: {_burn?.Describe() ?? "?"}; moving {UMath.Magnitude(_cigVelocity):0.00} m/s");
            // what the gesture shows at its end (palm, wrist, fingers: ArmedToss), the body's motion on top, once: the gesture is in
            // the head's frame, so nothing else has it
            var velocity = _cigVelocity;
            var spin = UMath.Vector3Zero;
            var tip = _burn?.TipLocal ?? new Vector3 { x = 0f, y = 0f, z = _kind.Length };
            if (_head != null)
            {
                var toss = ArmedToss.All[_toss];
                var middle = _cig.rotation * new Vector3 { x = 0f, y = 0f, z = ThrownCigarette.Middle(tip, _kind.Length) };
                // (_arm runs from the palm to the filter end: the launch is the middle's)
                var arm = UMath.Add(_arm, Quaternion.Inverse(_head.rotation) * middle);
                velocity = UMath.Add(UMath.Add(_headVelocity, UMath.Cross(UMath.Mul(_headTurn, Mathf.Deg2Rad), UMath.Sub(UMath.Add(_cig.position, middle), _head.position))), _head.rotation * toss.LaunchVelocity(arm, _fit, _eased));
                spin = UMath.Add(_head.rotation * toss.LaunchSpin, _headTurn);
            }

            ThrownCigarette.Throw(_cig, velocity, spin, tip, CigaretteLook.SmokeMaterial(_particles), Time.deltaTime, LitNow, _head);
            _thrownCopy = ThrownCigarette.Latest;
            _releasedAt = Time.time;
            DestroyCigarette();
        }

        /// <summary>Let it fall where it is (death, an interrupted trip out of the lips, no safe moment for a minute).</summary>
        private void Drop()
        {
            if (_cig == null)
            {
                return;
            }

            _inHand = false;
            _discarded = true;
            ThrownCigarette.Throw(_cig, _cigVelocity, UMath.Vector3Zero, _burn?.TipLocal ?? new Vector3 { x = 0f, y = 0f, z = _kind.Length },
                CigaretteLook.SmokeMaterial(_particles), 0f, LitNow, _head);
            DestroyCigarette();
        }

        /// <summary>A shield came down, or something was put on over the mouth: no more breaths through it, the cigarette falls from where it
        /// is (never taken back through what covers it), and a hand that was up goes back to the weapon at once. Nothing is
        /// started again when the mouth is free.</summary>
        private void MouthCovered(string why)
        {
            Note($"the mouth is covered ({why}) in {_phase}: it falls");
            _puffs?.Cut(Time.time);
            _exhale?.Hush();
            SmokeAudio.Breathless();
            SmokeStart.Say($"Your mouth is covered: the {Named} fell.", false);
            var resting = _phase == ArmedPhase.None;
            if (_phase != ArmedPhase.None && _phase != ArmedPhase.Abort)
            {
                Abort("the mouth is covered", true);
            }

            Drop();                     // (nothing left of it if the hand dropped it already)
            if (resting)
            {
                End();
            }
        }

        /// <summary>Something to eat or drink used with the cigarette in the mouth (Joel 2026-12-06: "if its a food or drink item they
        /// automatically discard the cig"): it falls from the lips (a hand that has it lets go) and the food goes ahead.</summary>
        public void DropToEat(string what)
        {
            if (_cig == null || _discarded)
            {
                return;
            }

            Note($"{what} used in {_phase}: the cigarette falls to make way");
            _puffs?.Cut(Time.time);
            _exhale?.Hush();
            SmokeAudio.Breathless();
            var resting = _phase == ArmedPhase.None;
            if (_phase != ArmedPhase.None && _phase != ArmedPhase.Abort)
            {
                Abort("eating", true);
            }

            Drop();
            if (resting)
            {
                End();
            }
        }

        /// <summary>A cigarette still in the lips or a hand (not yet thrown away).</summary>
        public bool HasCigarette => _cig != null && !_discarded;

        /// <summary>This cigarette's own, from the hands that lit it (SmokeEvents), for the hands that take it back (SmokeSwitch).</summary>
        public bool Golden;
        public uint Seed;

        /// <summary>The lit cigarette's very paper, filter, band and tobacco on the hands' one. (Not the char, ash and coal: the hands'
        /// own are dressed with their glow.) The pack used for the resume may be another brand's.</summary>
        public void DressLikeThis(Transform cigarette)
        {
            if (_cig == null || cigarette == null)
            {
                return;
            }

            foreach (var part in new[] { "Paper", "Filter", "FilterStain", "Band", "Tobacco" })
            {
                var mine = _cig.Find(part)?.GetComponent<Renderer>();
                var theirs = cigarette.Find(part)?.GetComponent<Renderer>();
                if (mine != null && theirs != null && mine.sharedMaterial != null)
                {
                    theirs.sharedMaterial = mine.sharedMaterial;
                }
            }
        }

        /// <summary>Only a burnt-out butt is left in the lips and no hand has it.</summary>
        public bool CanMakeWay => _discardDue && _phase == ArmedPhase.None;

        /// <summary>A burnt-out butt still in the lips (the left hand never came free: a destroyed arm, a knife out) makes way
        /// for a new cigarette: it falls. False while it still burns or a hand has it.</summary>
        public bool MakeWay()
        {
            if (!CanMakeWay)
            {
                return false;
            }

            Note("burnt out and never tossed: it falls for a new one");
            Drop();
            End();
            return true;
        }

        /// <summary>The player has had enough of it (the pack used again, or the key): the left hand takes it and tosses it, now if it
        /// has it or is on its way, else as soon as it may leave the weapon. The weapon's own inputs are never touched. Asked
        /// again: nothing more happens.</summary>
        public bool CancelByPlayer()
        {
            if (_discarded || _cig == null)
            {
                return false;
            }

            if (_cancelled)
            {
                return true;
            }

            _cancelled = _discardDue = true;
            _puffs?.Cut(Time.time);
            Note($"put out by the player, {(_phase == ArmedPhase.None ? "in the lips" : _phase.ToString())}");
            switch (_phase)
            {
                case ArmedPhase.Reach:
                case ArmedPhase.Draw:
                    _gesture = ArmedGesture.Discard;
                    _isDiscard = true;
                    _withExhaleTrip = false;
                    _toss = PickToss();
                    ReachOfToss();
                    break;
                case ArmedPhase.Out:
                case ArmedPhase.Away:
                case ArmedPhase.In:
                    _isDiscard = true;
                    _toss = PickToss();
                    ReachOfToss();
                    _tossFrom = _poseAtAbortPos;
                    _tossFromRot = _poseAtAbortRot;
                    _tossBlend = true;
                    SetPhase(ArmedPhase.Toss, ArmedToss.All[_toss].Seconds + 0.15f);
                    break;
            }

            return true;
        }

        private string CameraNote() =>
            SmokerPlugin.DebugLog.Value ? $"; the camera moved {_cameraMoved * 1000f:0.0} mm and {_cameraTurned:0.0} deg of its own meanwhile" : "";

        private bool _tossBlend;
        private Vector3 _tossFrom;
        private Quaternion _tossFromRot = UMath.QuaternionIdentity;

        /// <summary>Debug: whether the camera itself moves while the hand is off the weapon (its own place and turn under its parent:
        /// the player's look isn't in it, breathing and sway are).</summary>
        private Vector3 _cameraAt;
        private Quaternion _cameraTurn = UMath.QuaternionIdentity;
        private float _cameraMoved, _cameraTurned;

        private void WatchCamera()
        {
            if (_phase != ArmedPhase.None && _head != null && SmokerPlugin.DebugLog.Value)
            {
                _cameraMoved = UMath.Max(_cameraMoved, UMath.Magnitude((UMath.Sub(_head.localPosition, _cameraAt))));
                _cameraTurned = UMath.Max(_cameraTurned, Quaternion.Angle(_head.localRotation, _cameraTurn));
            }
        }

        private void DestroyCigarette()
        {
            if (_cig != null)
            {
                Destroy(_cig.gameObject);
            }

            _cig = null;
            _smoke?.Break();
        }

        private void PoseCigarette()
        {
            ResolveHead();
            if (_cig == null || _head == null)
            {
                return;
            }

            if (_lowering)
            {
                // (what the last frame drew: a blink while the hands come for it shows here, and in the give's log line)
                if (_lowerPaper == null)
                {
                    var part = _cig.Find("Paper");
                    _lowerPaper = part != null ? part.GetComponent<Renderer>() : null;
                }

                _lowerFrames++;
                if (_lowerPaper != null && !_lowerPaper.isVisible)
                {
                    _lowerUnseen++;
                }
            }

            IkTrace.Flush();
            GuardVisible();
            CheckMovedSince();
            // (before rendering: the hands are squashed now, so the palm's matrix is where the glove is drawn)
            MeasureError();
            var camera = _head.rotation;
            if (_lipsEase < 1f)
            {
                _lipsEase = UMath.MoveTowards(_lipsEase, 1f, Time.deltaTime / _lipsEaseSeconds);
                var e = Ease(UMath.Clamp01(_lipsEase));
                _lipsPos = UMath.Lerp(_lipsFromPos, _homePos, e);
                _lipsRot = Quaternion.Slerp(_lipsFromRot, _homeRot, e);
            }

            var at = _lipsPos;
            var turned = _lipsRot;
            if (_inHand && _palm != null)
            {
                var back = Quaternion.Inverse(camera);
                var dir = UMath.Normalized((back * _palm.TransformVector(ArmedGrip.ShaftIn(_fit))));
                var held = ArmedGrip.FromTo(_homeRot * UMath.Vector3Forward, dir) * _homeRot;
                var grip = back * (UMath.Sub(_palm.TransformPoint(ArmedGrip.GripPoint(_fit)), _head.position));
                // the IK's last millimetres are eased out as the fingers take it
                if (_takeEase <= 0f && SmokerPlugin.DebugLog.Value)
                {
                    Note($"taken from the lips: the hand {UMath.Magnitude((UMath.Sub(UMath.Sub(grip, UMath.Mul(dir, _kind.GripZ)), _lipsPos))) * 1000f:0.0} mm and " +
                         $"{Vector3.Angle(dir, _lipsRot * UMath.Vector3Forward):0.0} deg off it (view offset {UMath.Magnitude(_error) * 1000f:0.0} mm taken off), squash {SquashK:0.000}; {Look()}");
                }

                _takeEase = UMath.MoveTowards(_takeEase, 1f, Time.deltaTime / 0.12f);
                var e = Ease(_takeEase);
                at = UMath.Lerp(_lipsPos, UMath.Sub(grip, UMath.Mul(dir, _kind.GripZ)), e);
                turned = Quaternion.Slerp(_lipsRot, held, e);
                _arm = UMath.Sub(at, back * (UMath.Sub(_palm.position, _head.position)));
            }

            _lipsWorld = UMath.Add(_head.position, camera * at);
            if (_pullTo != null && _pull > 0f)
            {
                // weapon down: the hand coming for it draws it into its fingers over the last centimetres (no jump at the take)
                var inv = Quaternion.Inverse(camera);
                var e = Ease(UMath.Clamp01(_pull));
                at = UMath.Lerp(at, inv * (UMath.Sub(TrueLength.DrawnPosition(_pullTo), _head.position)), e);
                turned = Quaternion.Slerp(turned, inv * TrueLength.DrawnRotation(_pullTo), e);
            }

            CigaretteShading.Tick(_cig, CigaretteLook.PaperMaterial);
            CheckOwnJump(at);
            _drawnPos = at;
            _drawnRot = turned;
            _cig.SetPositionAndRotation(UMath.Add(_head.position, camera * at), camera * turned);
            if (_viewChanged)
            {
                _viewChanged = false;
                _lastCigPos = _cig.position;
            }

            var dt = Time.deltaTime;
            if (dt > 1e-4f)
            {
                _cigVelocity = UMath.Lerp(_cigVelocity, UMath.Div((UMath.Sub(_cig.position, _lastCigPos)), dt), 0.5f);
            }

            _lastCigPos = _cig.position;
            if (dt > 1e-4f && _headKnown)
            {
                _headVelocity = UMath.Lerp(_headVelocity, UMath.Div((UMath.Sub(_head.position, _lastHeadPos)), dt), 0.5f);
            }

            if (dt > 1e-4f && _headKnown)
            {
                (camera * Quaternion.Inverse(_lastHeadRot)).ToAngleAxis(out var angle, out var axis);
                var rate = float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? UMath.Vector3Zero : UMath.Mul(axis, ((angle > 180f ? angle - 360f : angle) / dt));
                _headTurn = UMath.Lerp(_headTurn, UMath.ClampMagnitude(rate, 360f), 0.5f);
            }

            _lastHeadPos = _head.position;
            _lastHeadRot = camera;
            _headKnown = true;

            var now = Time.time;
            // burns to the butt by its end, never past it; a few seconds after that the coal dies (it doesn't burn on)
            if (!_out && now > _endsAt + 4f && _ember != null)
            {
                _out = true;
                _ember.gameObject.SetActive(false);
            }

            var lit = !_out && _ember != null && _ember.gameObject.activeSelf;
            // draws from the lips need no hand: only the cigarette there, lit, and no hand busy with it
            if (!lit)
            {
                _puffs.Cut(now);
            }

            var breath = _puffs.Update(now, lit && !_inHand && _phase == ArmedPhase.None && !TabletLink.MakesRoom && _lipsEase >= 1f && _endsAt - now > 3f, out var started);
            var drawing = _puffs.Drawing;
            if (started && SmokerPlugin.DebugLog.Value)
            {
                Note("drawing, from the lips");
            }

            if (drawing && !_wasDrawing)
            {
                _exhale?.Hush();            // nobody breathes out while drawing in
            }

            _wasDrawing = drawing;
            SmokeAudio.Drawing(drawing && lit, BreathFrom, Mouth, 0.9f);
            if (breath > 0f)
            {
                _exhale?.Breathe(BreathFrom, Mouth, breath);
            }

            _burn?.Update(UMath.Min(dt, 0.1f), lit, drawing && lit, UMath.Max(0f, _endsAt - now), _cigVelocity);
            if (_smoke != null && _burn != null)
            {
                if (lit)
                {
                    // the strand goes on through a draw, thinner (the air goes in through the tip)
                    _smoke.Feed(_cig.TransformPoint(_burn.TipLocal), _cigVelocity, dt, 40f, drawing ? 0.35f : 1f);
                }
                else
                {
                    _smoke.Break();
                }
            }
        }

        private bool _wasDrawing;

        // --- the game's IK and fingers -----------------------------------------------------------------------------
        private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<LimbIK> Limbs(Player player) => player._limbs;

        /// <summary>Player.AdjustElbows prefix (IkProcess is inlined on 1.3.5): the game has just set the left hand's IK target to the weapon's grip for this
        /// frame; blend it toward the gesture's pose.</summary>
        /// <summary>SPT 5 check (2026-12-09: the left hand never left the weapon for an inspection): the player's IK limbs and the
        /// bones each one moves, once.</summary>
        internal static void DescribeLimbs(Player player)
        {
            var parts = new System.Collections.Generic.List<string>();
            try
            {
                var limbs = Limbs(player);
                for (var i = 0; limbs != null && i < limbs.Length; i++)
                {
                    var solver = limbs[i] != null ? limbs[i].solver : null;
                    parts.Add(solver == null ? $"[{i}] none"
                        : $"[{i}] {(solver.bone1?.transform != null ? solver.bone1.transform.name : "?")} > {(solver.bone3?.transform != null ? solver.bone3.transform.name : "?")} " +
                          $"(weight {solver.IKPositionWeight:0.00}, enabled {limbs[i].enabled})");
                }
            }
            catch (System.Exception ex)
            {
                parts.Add($"read failed: {ex.Message}");
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: armed check: Player.AdjustElbows runs for you; the IK limbs: {string.Join("; ", parts)}");
        }

        private int _steerNoted = -1;

        internal void SteerLeftHand(Player player)
        {
            if (_third)
            {
                ResolveHead();          // (the body has moved its head since)
            }

            if (_phase == ArmedPhase.None || _head == null || _onTablet)
            {
                GiveBackElbow();
                GiveBackHand();
                SteerOn = false;
                return;
            }

            var limbs = Limbs(player);
            var solver = limbs != null && limbs.Length > 0 && limbs[0] != null ? limbs[0].solver : null;
            if (solver == null)
            {
                return;
            }

            if (solver.IKPositionWeight < 0.95f && _phase != ArmedPhase.Abort)
            {
                // a door's or a pickup's own hand animation: the hand can't be steered to the lips, but the cigarette isn't lost for it
                if (_inHand && _phase != ArmedPhase.Toss && (HandsWatch.Recent(player) || TabletLink.Holds != 0))
                {
                    BackToLips();
                }

                Abort($"the game took the left hand (IK weight {solver.IKPositionWeight:0.00})", true);
            }

            if (!GesturePose(out var pos, out var rot) || _w <= 0f)
            {
                GiveBackElbow();
                GiveBackHand();
                SteerOn = false;
                return;
            }

            var away = Away();

            // off the weapon along the back of the hand, round it, then to the mouth; back the same way, to its grip as it is now
            // SPT 5: the game's left-hand IK follows its target transform (the weapon's grip marker), re-read at every solve, so a
            // position written to the solver is lost (2026-12-09: the palm never left the handguard). A marker of ours stands in for it,
            // posed below, and the blend starts from the game's marker as it is this frame.
            var theirs = StandInHand(solver);
            var basePos = theirs != null ? theirs.position : solver.IKPosition;
            var live = theirs != null ? theirs.rotation : solver.IKRotation;
            var before = basePos;
            if (_steerNoted != (int)_phase && _w > 0.3f)
            {
                _steerNoted = (int)_phase;
                var back = Quaternion.Inverse(_head.rotation);
                SmokerPlugin.Logger.LogInfo($"Smoker: armed check: steering the left hand ({_phase}, weight {_w:0.00}) from {Cm(back * UMath.Sub(before, _head.position))} " +
                                           $"toward {Cm(back * UMath.Sub(pos, _head.position))}; hand bone {(solver.bone3?.transform != null ? solver.bone3.transform.name : "?")} " +
                                           $"now at {(solver.bone3?.transform != null ? Cm(back * UMath.Sub(solver.bone3.transform.position, _head.position)) : "?")}");
            }

            var wrist = UMath.Add(UMath.Lerp(basePos, pos, _w), ArmedGrip.Detour(_fit, _w, _head.rotation, live * UMath.Vector3Up));
            var turned = ArmedGrip.Turned(_fit, live, rot, _head.rotation, ArmedGrip.Turn(_w));
            SteerArm(solver, basePos, away, ref wrist, ref turned);
            solver.SetIKPosition(wrist);
            solver.SetIKRotation(turned);
            if (theirs != null && _handOurs != null)
            {
                _handOurs.SetPositionAndRotation(solver.IKPosition, solver.IKRotation);
            }

            // SPT 5: 1.3.5 solves the arms in a native batch that recomputes its targets from the weapon markers, so the target set on the
            // solver above never reaches the hand (2026-12-09). It is kept here and SolveLeftArm bends the arm to it after the batch (Player.IkApply).
            SteerPlayer = player;
            _steerLimb = solver;
            IkTrace.Arm((int)_phase, _w, solver.bone3?.transform, _head);
            SteerSolver = solver.Pointer;
            SteerPos = solver.IKPosition;
            SteerRot = solver.IKRotation;
            SteerOn = true;
            _steered = UMath.Sub(solver.IKPosition, _head.position);
            _steeredFrame = Time.frameCount;
        }

        // the arm behind the hand (ArmedGrip.Arm.cs): the game bends it toward the weapon's own marker (IKSolverLimb.bendGoal) from a shoulder
        // ahead of the eye; while the hand is off the weapon a marker of ours stands in for the marker and the shoulder is moved back. Both are the
        // game's again with the hand, or as soon as the game has set another.
        private IKSolverLimb _elbowOf;
        private Transform _elbowTheirs, _elbowOurs;
        private Transform _root;
        private Vector3 _rootWas, _rootWrote;
        private Vector3 _rootBy, _hang;                         // for SolveLeftArm, this frame's
        private float _swing;

        private float _away;                                    // 0 at the lips, 1 held out in front
        private Quaternion _eased = UMath.QuaternionIdentity;        // what Straighten turned the hand by (camera axes): a toss's push turns with it

        private float _foldLimit = ArmedGrip.OutFold;           // eased: a gesture can turn into a discard on its way

        /// <summary>How far the hand is out in front: in as it leaves the lips, out again on the way back; eased, so an interruption never snaps the arm.</summary>
        private float Away()
        {
            var target = _phase == ArmedPhase.Out ? HumanEase.Leave(U) : _phase == ArmedPhase.Away || _phase == ArmedPhase.Toss ? 1f
                : _phase == ArmedPhase.In ? 1f - Ease(U) : _onTablet && _discarded ? 1f : 0f;        // (thrown with the tablet in the other hand: the wrist stays straight all the way down)
            _away = UMath.MoveTowards(_away, target, Time.deltaTime * 5f);
            return _away;
        }

        private void SteerArm(IKSolverLimb solver, Vector3 grip, float away, ref Vector3 wrist, ref Quaternion palm)
        {
            var b1 = solver.bone1?.transform;
            var b2 = solver.bone2?.transform;
            var b3 = solver.bone3?.transform;
            FindDigits();
            var mid = _digits[2, 0];
            if (solver.bendModifier != IKSolverLimb.BendModifier.Goal || b1 == null || b2 == null || b3 == null || mid == null || _palm == null)
            {
                GiveBackElbow();
                return;
            }

            if (!Il2CppHelpers.Same(solver, _elbowOf) || !Il2CppHelpers.Same(solver.bendGoal, _elbowOurs))
            {
                GiveBackElbow();
                if (solver.bendGoal == null)
                {
                    return;
                }

                if (_elbowOurs == null)
                {
                    _elbowOurs = new GameObject("SmokerElbow").transform;
                }

                _elbowOf = solver;
                _elbowTheirs = solver.bendGoal;
                solver.bendGoal = _elbowOurs;
            }

            if (_elbowTheirs == null)
            {
                return;                 // (their weapon is gone: ours stays where it was until the game sets the next)
            }

            var q = _head.rotation;
            var hang = q * ArmedGrip.Hang;
            PutBackRoot();
            var upper = UMath.Magnitude(UMath.Sub(b2.position, b1.position));
            var fore = UMath.Magnitude(UMath.Sub(b3.position, b2.position));
            var own = ArmedGrip.SwingOf(b1.position, grip, _elbowTheirs.position, hang);
            var share = ArmedGrip.ArmShare(_w);
            // SPT 5: the batch poses the arm once more before SolveLeftArm: the shoulder is moved there, here only reckoned with
            _rootBy = _third ? UMath.Vector3Zero : UMath.Mul(q * ArmedGrip.Root, share);
            var shoulder = UMath.Add(b1.position, _rootBy);
            var swing = ArmedGrip.Swing(_fit, own, _w, away);
            var before = palm;
            _foldLimit = UMath.MoveTowards(_foldLimit, _isDiscard ? ArmedGrip.TossFold : _gesture == ArmedGesture.Inspect ? ArmedGrip.LookFold : ArmedGrip.OutFold,
                Time.deltaTime * 90f);
            ArmedGrip.Straighten(shoulder, upper, fore, hang, swing, UMath.Normalized(Quaternion.Inverse(_palm.rotation) * UMath.Sub(mid.position, _palm.position)),
                ArmedGrip.GripPoint(_fit), _foldLimit, away * share,
                ref wrist, ref palm);
            _eased = Quaternion.Inverse(q) * (palm * Quaternion.Inverse(before)) * q;
            _elbowOurs.position = ArmedGrip.GoalFor(shoulder, wrist, hang, swing);
            _hang = hang;
            _swing = swing;
            _forearmBone = b2;
        }

        /// <summary>The upper arm's bone, moved for this frame's IK. The game puts it back with the weapon's shoulder every frame; a frame it doesn't,
        /// ours is taken off first (never added up).</summary>
        private void MoveRoot(Transform bone, Vector3 by)
        {
            _root = bone;
            _rootWas = bone.localPosition;
            bone.position = UMath.Add(bone.position, by);
            _rootWrote = bone.localPosition;
        }

        private void PutBackRoot()
        {
            if (_root != null && UMath.Eq(_root.localPosition, _rootWrote))
            {
                _root.localPosition = _rootWas;
            }

            _root = null;
        }

        // the steered left-hand target, for SolveLeftArm (written in the AdjustElbows prefix, read in the IkApply prefix, both on the main thread)
        internal static volatile bool SteerOn;
        internal Player SteerPlayer;                       // whose left hand (IkTrace, SceneIkSteer reads)
        internal Transform HeadTransform => _head;

        /// <summary>For IkTrace: the left index finger's first joint and how far it is from our grip's pose (degrees).</summary>
        internal string FingerNow()
        {
            if (_digits == null || _digits[1, 0] == null)
            {
                return "finger ?";
            }

            var t = _digits[1, 0];
            var want = ArmedGrip.Fingers[_grip, 1, 0];
            return $"finger {Quaternion.Angle(t.localRotation, want):0} deg off our pinch";
        }
        internal static string CmFromHead(Transform head, Vector3 world) => Cm(Quaternion.Inverse(head.rotation) * UMath.Sub(world, head.position));
        internal static IntPtr SteerSolver;
        internal static Vector3 SteerPos;
        internal static Quaternion SteerRot = UMath.QuaternionIdentity;
        internal static int SteerApplied;

        private IKSolverLimb _steerLimb;
        internal static int ArmSolved;

        /// <summary>SPT 5: the left arm bent to the steered target where 1.3.5 has just posed it, at the start of Player.IkApply (ArmedArmSolve).
        ///
        /// 1.3.5 solves the arms in a native batch (Player.ExecuteLocalSceneIkBatch) whose targets it recomputes from the weapon's markers
        /// inside the solve, so a target written anywhere before it is lost; the batch then writes the bones and calls IkApply, still
        /// unsquashed (the FP hands are pulled toward the camera only after: the IK trace of 2026-12-09, palm z 38 -> 29 cm). So the arm is
        /// solved again here, with FinalIK's own two-bone solve (what the 4.1 limb solver ran) and its bend normal from the elbow goal
        /// (ours during a gesture, SteerArm), and the palm turned to the steered rotation.</summary>
        internal void SolveLeftArm()
        {
            var solver = _steerLimb;
            if (!SteerOn || solver == null)
            {
                return;
            }

            var b1 = solver.bone1 != null ? solver.bone1.transform : null;
            var b2 = solver.bone2 != null ? solver.bone2.transform : null;
            var b3 = solver.bone3 != null ? solver.bone3.transform : null;
            if (b1 == null || b2 == null || b3 == null)
            {
                return;
            }

            var ours = _elbowOurs != null && _elbowTheirs != null && Il2CppHelpers.Same(_elbowOf, solver);
            PutBackRoot();
            if (ours && !_third)
            {
                MoveRoot(b1, _rootBy);
            }

            var shoulder = b1.position;
            var target = SteerPos;
            var goal = ours ? ArmedGrip.GoalFor(shoulder, target, _hang, _swing) : solver.bendGoal != null ? solver.bendGoal.position : b2.position;
            var bend = UMath.Cross(UMath.Sub(goal, shoulder), UMath.Sub(target, shoulder));
            if (UMath.SqrMagnitude(bend) < 1e-10f)
            {
                bend = UMath.Cross(UMath.Sub(b2.position, shoulder), UMath.Sub(b3.position, shoulder));
            }

            IKSolverTrigonometric.Solve(b1, b2, b3, target, bend, 1f);
            b3.rotation = SteerRot;
            ArmSolved++;
        }

        /// <summary>Puts the steered target into the left arm's solver; anything else passes. No Unity calls: this may run off the main thread.</summary>
        internal static void ApplySteer(IKSolverLimb solver)
        {
            IkTrace.Mark("FinalIK solver prepares/updates");
            if (!SteerOn || solver == null || solver.Pointer != SteerSolver)
            {
                return;
            }

            solver.IKPosition = SteerPos;
            solver.IKRotation = SteerRot;
            SteerApplied++;
        }

        // the hand's target: as for the elbow, a marker of ours stands in for the weapon's while the hand is off it
        private IKSolverLimb _handOf;
        private Transform _handTheirs, _handOurs;
        private static bool _handNoted;

        private Transform StandInHand(IKSolverLimb solver)
        {
            if (!Il2CppHelpers.Same(solver, _handOf) || !Il2CppHelpers.Same(solver.target, _handOurs))
            {
                GiveBackHand();
                if (solver.target == null)
                {
                    if (!_handNoted)
                    {
                        _handNoted = true;
                        SmokerPlugin.Logger.LogInfo("Smoker: armed: the left hand's IK has no target transform: steered through its IK position");
                    }

                    return null;
                }

                if (_handOurs == null)
                {
                    _handOurs = new GameObject("SmokerLeftHand").transform;
                }

                _handOf = solver;
                _handTheirs = solver.target;
                solver.target = _handOurs;
                if (!_handNoted)
                {
                    _handNoted = true;
                    SmokerPlugin.Logger.LogInfo($"Smoker: armed: the left hand's IK follows {_handTheirs.name}: a marker of ours stands in for it during gestures");
                }
            }

            return _handTheirs;
        }

        private void GiveBackHand()
        {
            if (_handOf != null && _handOurs != null && Il2CppHelpers.Same(_handOf.target, _handOurs))
            {
                _handOf.target = _handTheirs;
            }

            _handOf = null;
            _handTheirs = null;
        }

        private void GiveBackElbow()
        {
            if (_elbowOf != null && _elbowOurs != null && Il2CppHelpers.Same(_elbowOf.bendGoal, _elbowOurs))
            {
                _elbowOf.bendGoal = _elbowTheirs;
            }

            _elbowOf = null;
            _elbowTheirs = null;
            PutBackRoot();
        }

        // --- debug: the arm as drawn, worst over a gesture
        private float _wristWorst, _elbowHighest = -9f;
        private string _wristWhere;
        private Transform _forearmBone;

        /// <summary>After the IK (VisualPass): how far the drawn hand is bent off the drawn forearm, and how high in the view the elbow stands.</summary>
        private void MeasureWrist()
        {
            if (!SmokerPlugin.DebugLog.Value || _w < 0.6f || _forearmBone == null || _palm == null || _digits[2, 0] == null || _head == null)
            {
                return;
            }

            var bend = Vector3.Angle(UMath.Sub(_palm.position, _forearmBone.position), UMath.Sub(_digits[2, 0].position, _palm.position));
            if (bend > _wristWorst)
            {
                _wristWorst = bend;
                _wristWhere = _phase.ToString();
            }

            var elbow = Quaternion.Inverse(_head.rotation) * UMath.Sub(_forearmBone.position, _head.position);
            _elbowHighest = UMath.Max(_elbowHighest, elbow.y);
        }

        private void ReportWrist()
        {
            if (SmokerPlugin.DebugLog.Value && _wristWorst > 0f)
            {
                Note($"arm in the {_gesture}: the hand at most {_wristWorst:0} deg off the forearm as drawn ({_wristWhere}), the elbow at most {_elbowHighest * 100f:0} cm " +
                     $"from the eye's height; hold {_fit}, {StanceMod.Describe()}");
            }

            _wristWorst = 0f;
            _elbowHighest = -9f;
        }

        private void FindDigits()
        {
            if (_digitsFound || _palm == null)
            {
                return;
            }

            _digitsFound = true;
            for (var d = 0; d < 5; d++)
            {
                var parent = _palm;
                for (var j = 0; j < 3 && parent != null; j++)
                {
                    var t = FindDeep(parent, $"Base HumanLDigit{d + 1}{j + 1}");
                    _digits[d, j] = t;
                    parent = t;
                }
            }
        }

        private readonly Transform[,] _digits = new Transform[5, 3];
        private bool _digitsFound;

        /// <summary>Player.VisualPass postfix (after the game's IK and finger posing): the V over the fingers.</summary>
        internal void PoseFingers()
        {
            if (_fingers <= 0.001f || _palm == null)
            {
                return;
            }

            FindDigits();
            MeasureWrist();

            for (var d = 0; d < 5; d++)
            {
                for (var j = 0; j < 3; j++)
                {
                    var t = _digits[d, j];
                    if (t == null)
                    {
                        continue;
                    }

                    // off the cigarette: the grip just opened; standing off it, more at ease
                    var open = Quaternion.Slerp(ArmedGrip.Off[_fit, d, j], ArmedGrip.Open[d, j], ArmedGrip.Relaxed[_fit] * Ease(UMath.InverseLerp(0.4f, 1f, _off)));
                    var target = Quaternion.Slerp(open, ArmedGrip.Fingers[_fit, d, j], _hold);
                    t.localRotation = Quaternion.Slerp(t.localRotation, target, _fingers);
                }
            }
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform c in parent)
            {
                if (c.name == name)
                {
                    return c;
                }

                var r = FindDeep(c, name);
                if (r != null)
                {
                    return r;
                }
            }

            return null;
        }

        // --- weapon down mid-smoke (the mode toggle key: SmokeSwitch) ------------------------------------------------
        private const float MinLowerSeconds = 8f;      // less left than this: not worth the hands coming up for it
        private const float LowerGiveUp = 9f;          // the hands never came for it (the game refused the pack, or never spawned them)
        private bool _lowerWanted;                     // asked while the left hand was out: that gesture is cut short, done once it is back
        private bool _lowering;                        // the pack's use is under way: no gestures, it stays in the lips till the hands take it
        private float _loweringAt;

        /// <summary>Going to smoke the rest with the weapon down (or waiting to).</summary>
        public bool Lowering => _lowering || _lowerWanted;

        /// <summary>Where the cigarette is drawn (world): the ordinary smoke's hand takes it there.</summary>
        public Vector3 CigarettePosition => _cig != null ? _cig.position : UMath.Vector3Zero;

        /// <summary>Where the lips hold it this frame (world), before any pull toward the hand.</summary>
        public Vector3 LipsPosition => _cig != null ? _lipsWorld : UMath.Vector3Zero;

        private Vector3 _lipsWorld;
        private Transform _pullTo;
        private float _pull;

        /// <summary>Weapon down, the hands' (hidden) cigarette near: drawn this much (0..1) toward its pose, so it is in the fingers when taken.</summary>
        public void PullToward(Transform handsCigarette, float weight)
        {
            _pullTo = handsCigarette;
            _pull = weight;
        }

        /// <summary>The toggle key, weapon down: the hands come up and take this cigarette from the lips, and it is smoked the ordinary way
        /// to its end (no second cigarette, its effects once). Null when it goes ahead, now or once the left hand is back on the
        /// weapon; otherwise why not.</summary>
        public string RequestLower()
        {
            if (_lowering || _lowerWanted)
            {
                return null;
            }

            if (_cig == null || _discarded || _discardDue || _cancelled)
            {
                return "it's on its way out";
            }

            if (_endsAt - Time.time < MinLowerSeconds)
            {
                return "it's almost finished";
            }

            if (_phase != ArmedPhase.None)
            {
                if (_isDiscard)
                {
                    return "it's on its way out";
                }

                // Joel 2026-12-06: the switch starts at the press, not after the gesture plays out. The drag is cut short as an aim
                // would cut it (the cigarette put back in the lips, the hand home in 0.15-0.26 s, sooner if already on its way); StepLower goes on from there.
                _lowerWanted = true;
                Note($"weapon down asked for in {_phase}: the gesture cut short, as soon as the hand is back on the weapon");
                if (_phase != ArmedPhase.Abort && _phase != ArmedPhase.Rescue)
                {
                    Abort("weapon down", false);
                }
                return null;
            }

            return Lower();
        }

        private string Lower()
        {
            _lowerWanted = false;
            if (_cig == null || _discarded || _discardDue || _cancelled || _endsAt - Time.time < MinLowerSeconds)
            {
                return "it's almost finished";
            }

            var why = SmokeSwitch.BeginResume(_player, this, _endsAt - Time.time, _grip);
            if (why != null)
            {
                Note($"weapon down: not now ({why})");
                return why;
            }

            _lowering = true;
            _loweringAt = Time.time;
            Note($"weapon down: the hands come up for it ({_endsAt - Time.time:0.0}s of it left)");
            return null;
        }

        private void StepLower(float now)
        {
            if (_lowerWanted)
            {
                var why = Lower();
                if (why != null)
                {
                    SmokeStart.Say($"Weapon stays up: {why}.", false);
                }

                return;
            }

            if (now - _loweringAt > LowerGiveUp)
            {
                _lowering = false;
                SmokeSwitch.Clear(this);
                _nextGestureAt = now + 2f;
                Note("weapon down: the hands never came for it; it stays in the lips, armed");
                SmokeStart.Say("Couldn't lower the weapon: still smoking with it up.", false);
            }
        }

        /// <summary>The hands are coming for it: the lips move it back to the middle of the mouth, where the ordinary smoke's hand takes it
        /// (the armed corner and the extra angle undone).</summary>
        /// <summary>Its place in the middle of the lips (camera axes, true metres), as ToCentre set it: where the hands' smoke goes on from.</summary>
        public void CentrePose(out Vector3 pos, out Quaternion rot)
        {
            pos = _homePos;
            rot = _homeRot;
        }

        /// <summary>Degrees the lips turn the cigarette further left once the lighting hand lets go, on top of the 10 it is lit at
        /// (Joel 2026-12-07: 25, fixed; was the F12 "Weapon-up cigarette angle", default 12).</summary>
        internal const float ExtraAngle = 25f;

        /// <summary>A cigar is five times the size of one so near the eye: further to the side, clear of the sights and seen along most of its length (its
        /// left-hand holds are fitted at this angle, ArmedGrip). It lies where the light-up leaves it, 7 cm from the eye, as a cigarette does: 13 cm
        /// out at 38 deg was tried (2026-12-26) and Joel wanted this one back.</summary>
        internal const float CigarExtraAngle = 48f;

        internal static float ExtraFor(SmokableProfile kind) => kind.IsCigar ? CigarExtraAngle : ExtraAngle;

        public void ToCentre()
        {
            var extra = ExtraFor(_kind);
            var pos = _homePos;
            var rot = _homeRot;
            if (extra > 0.1f)
            {
                var pivot = UMath.Add(pos, rot * new Vector3 { x = 0f, y = 0f, z = _kind.LipDepth });
                rot = Quaternion.AngleAxis(extra, UMath.Vector3Up) * rot;
                pos = UMath.Sub(pivot, rot * new Vector3 { x = 0f, y = 0f, z = _kind.LipDepth });
            }

            ArmedSide.FromSide(ref pos, ref rot);
            _lipsFromPos = _lipsPos;
            _lipsFromRot = _lipsRot;
            _homePos = pos;
            _homeRot = rot;
            _lipsEase = 0f;
            _lipsEaseSeconds = 0.7f;
        }

        /// <summary>The ordinary smoke's hand has it: its look and burn go onto the hands' cigarette and this session ends, nothing
        /// thrown. Null if there is nothing left to give.</summary>
        public CigaretteBurn GiveToHands(Transform cigarette)
        {
            if (_cig == null || cigarette == null)
            {
                return null;
            }

            CigaretteBurn.CopyLook(_cig, cigarette);
            var burn = _burn != null ? _burn.MoveTo(cigarette) : null;
            _burn = null;
            _lowering = false;
            Note($"weapon down: the hand has it ({burn?.Describe() ?? "no burn"}); while the hands came the lips' cigarette went unseen " +
                 $"{_lowerUnseen} of {_lowerFrames} frames, the camera stand-in was used {_standInFrames} frames");
            End();
            return burn;
        }

        // --- the end ----------------------------------------------------------------------------------------------
        private void End()
        {
            Cleanup();
            Destroy(gameObject);
        }

        private bool _cleaned;

        /// <summary>Once: OnDestroy comes a frame after End, when the next smoke may already have begun.</summary>
        private void Cleanup()
        {
            if (_cleaned)
            {
                return;
            }

            _cleaned = true;
            if (_standIn != null)
            {
                Destroy(_standIn.gameObject);
                _standIn = null;
            }

            if (_face != null)
            {
                Destroy(_face.gameObject);
                _face = null;
            }

            GiveBackElbow();
            GiveBackHand();
            SteerOn = false;
            if (_handOurs != null)
            {
                Destroy(_handOurs.gameObject);
                _handOurs = null;
            }

            if (_elbowOurs != null)
            {
                Destroy(_elbowOurs.gameObject);
                _elbowOurs = null;
            }

            _phase = ArmedPhase.None;
            _w = 0f;
            _fingers = 0f;
            SmokeAudio.Breathless();
            CigaretteShading.Restore();
            DestroyCigarette();
            _smoke?.Retire(3f);
            _smoke = null;
            if (_exhale != null)
            {
                Destroy(_exhale.gameObject, 4f);
                _exhale = null;
            }

            if (Il2CppHelpers.Same(Current, this))
            {
                Current = null;
            }
        }

        private void OnDestroy() => Cleanup();

        /// <summary>Raid end / plugin teardown: nothing of a session may outlive the raid.</summary>
        public static void EndAll()
        {
            _planned = null;
            if (Current != null)
            {
                Current.End();
            }
        }

        private void Note(string text)
        {
            SmokerPlugin.Logger.LogInfo($"Smoker: armed: {text}");
        }

        private static string Cm(Vector3 v) => $"({v.x * 100f:0.0}, {v.y * 100f:0.0}, {v.z * 100f:0.0})cm";
    }

    /// <summary>When the weapon last played its mod-toggle state (FirearmController.Idling.SetLightsState / SetScopeMode call
    /// FirearmsAnimator.ModToggleTrigger, EFT 0.16.9): an armed gesture is put back in the lips for it, not dropped. The
    /// player's input is never touched.</summary>
    internal sealed class ModToggleWatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(FirearmsAnimator), nameof(FirearmsAnimator.ModToggleTrigger));

        /// <summary>Long enough for the toggle's state to play out (and its blends), short enough that a reload right after is a reload.</summary>
        internal const float Window = 1.2f;

        private static FirearmsAnimator _last;
        private static float _at = -10f;

        internal static bool Recent(FirearmsAnimator animator) => animator != null && Il2CppHelpers.Same(animator, _last) && Time.time - _at < Window;

        [PatchPostfix]
        private static void Postfix(FirearmsAnimator __instance)
        {
            _last = __instance;
            _at = Time.time;
            var s = ArmedSmoke.Current;
            if (s != null && SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo("Smoker: armed: the weapon's mod toggle (light / laser / scope mode) played");
            }
        }
    }

    /// <summary>When the weapon was last inspected (FirearmsAnimator.LookTrigger): an armed gesture is put back in the lips for it, not
    /// dropped (Joel 2026-12-06: inspecting the weapon while the cigarette was being looked at tossed it).</summary>
    internal sealed class LookWatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(FirearmsAnimator), nameof(FirearmsAnimator.LookTrigger));

        /// <summary>The look's state starting, and the quarter second the cigarette takes to go back: never a drop in it.</summary>
        internal const float Window = 1.2f;

        private static FirearmsAnimator _last;
        private static float _at = -10f;

        internal static bool Recent(FirearmsAnimator animator) => animator != null && Il2CppHelpers.Same(animator, _last) && Time.time - _at < Window;

        [PatchPostfix]
        private static void Postfix(FirearmsAnimator __instance)
        {
            _last = __instance;
            _at = Time.time;
            if (ArmedSmoke.Current != null && SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo("Smoker: armed: the weapon is being inspected");
            }
        }
    }

    /// <summary>The game taking the left hand for something everyday: a door (its push or pull animation, or the grip door's hand
    /// target), a pickup, the backpack, a bipod, a helmet toggle (MovementContext.SetInteractInHands / SetIKInteraction, EFT 0.16.9),
    /// or the inventory open. An armed gesture is put back in the lips for it, not dropped (a player report 2026-12-11: "I'll take one
    /// out and notice after a minute that it's gone ... caught it dropping to the floor when I opened a door").</summary>
    internal static class HandsWatch
    {
        /// <summary>The interaction starting and the quarter second the cigarette takes to go back.</summary>
        internal const float Window = 1.2f;

        private static Player _last;
        private static float _at = -10f;

        internal static bool Recent(Player p) =>
            p != null && (p.IsInventoryOpened || Il2CppHelpers.Same(p, _last) && Time.time - _at < Window);

        internal static void Mark(Player p, string what)
        {
            if (p == null)
            {
                return;
            }

            _last = p;
            _at = Time.time;
            var s = ArmedSmoke.Current;
            if (s != null && s.Owns(p) && SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: armed: the left hand is wanted for {what}");
            }
        }
    }

    internal sealed class HandsWatchInteractPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MovementContext), nameof(MovementContext.SetInteractInHands));

        [PatchPostfix]
        private static void Postfix(MovementContext __instance, EInteraction interaction)
        {
            if (interaction != EInteraction.None)
            {
                HandsWatch.Mark(__instance._player, interaction.ToString());
            }
        }
    }

    internal sealed class HandsWatchGripPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MovementContext), nameof(MovementContext.SetIKInteraction));

        [PatchPostfix]
        private static void Postfix(MovementContext __instance, GripPose grip)
        {
            if (grip != null && !StanceMod.Owns(grip))
            {
                HandsWatch.Mark(__instance._player, "a door's grip");
            }
        }
    }

    /// SPT 5: Player.IkProcess (which sets the IK targets) is inlined into VisualPass on 1.3.5; VisualPass then calls AdjustElbows
    /// and IkApply (the solve). A prefix on AdjustElbows is the moment IkProcess's postfix was: targets set, not yet solved.
    internal sealed class ArmedIkPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.AdjustElbows));

        internal static int Calls;
        private static bool _described;

        [PatchPrefix]
        private static void Prefix(Player __instance)
        {
            var s = ArmedSmoke.Current;
            if (s != null && s.Owns(__instance))
            {
                Calls++;
                if (!_described)
                {
                    _described = true;
                    ArmedSmoke.DescribeLimbs(__instance);
                }

                s.SteerLeftHand(__instance);
            }
        }
    }

    /// <summary>SPT 5: the left arm bent to the gesture's target, and the fingers posed, at the end of Player.IkApply: after 1.3.5's arm IK
    /// batch has posed the arm and after the game's own finishing of the hands (2026-12-09: with the solve before IkApply's body the hand came
    /// up but stayed a fist round the weapon grip, the cigarette beside it), before the FP hands are squashed.</summary>
    internal sealed class ArmedArmSolve : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.IkApply));

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            var s = ArmedSmoke.Current;
            if (s == null || !s.Owns(__instance))
            {
                return;
            }

            if (ArmedSmoke.SteerOn)
            {
                s.SolveLeftArm();
            }

            s.PoseFingers();
        }
    }

    internal sealed class ArmedFingersPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.VisualPass));

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            var s = ArmedSmoke.Current;
            if (s != null && s.Owns(__instance) && !s.OnTablet)
            {
                s.PoseFingers();
            }
        }
    }
}
