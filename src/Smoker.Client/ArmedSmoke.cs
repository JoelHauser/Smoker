using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using RootMotion.FinalIK;
using UnityEngine;

namespace Smoker.Client
{
    internal enum ArmedPhase { None, Reach, Draw, Out, Away, In, Home, Toss, Abort }

    /// <summary>EXPERIMENTAL (F12 Experimental "Smoke with your weapon up", off by default): the PMC lights up as usual,
    /// leaves the cigarette in the lips and gets the weapon back; it burns on while they move, the left hand now and then
    /// leaves the weapon for a drag, and at the end takes it out of the lips and tosses it.
    ///
    /// How it sits on the game (EFT 0.16.9, decompiled; see docs/armed-smoking.md):
    /// - The item use: the light-up plays in the normal smoking hands (MedsController). At the clip's SmokerHandoff event
    ///   (0.1 s after the flame goes out, the cigarette alone in the lips) this takes the cigarette over and the use is
    ///   ended NATURALLY a moment later (MedEffect.AddWorkTime: not an interruption), so the game applies the cigarette's
    ///   effects once (Residue: buffs, relief, addiction), takes exactly one cigarette off the pack and draws the weapon
    ///   back itself. The energy/hydration still due are folded into the shortened use.
    /// - The cigarette: a copy of the dressed one (brand, golden look, burn state), unparented, posed every frame in
    ///   onBeforeRender from the FP camera (in the lips) or the left palm (in the hand). Each switch captures the pose
    ///   relative to the new anchor at that frame, so it never jumps; after a trip out of the lips it eases back to its
    ///   lips pose.
    /// - The left hand: Player.IkProcess computes the left hand's weapon grip target every frame (the weapon animator's
    ///   marker, the foregrip target); a postfix there blends that LIVE target toward this gesture's pose, so the hand
    ///   always leaves from and returns to the current weapon's own grip (whatever the weapon or foregrip) and the
    ///   game's LimbIK and elbow logic move the arm. The right hand is never touched. Fingers: a VisualPass postfix lays a
    ///   loose V over the game's finger pose while the hand is at the cigarette.
    /// - Gestures only when the left hand is free to go (CanGesture: firearm idling, not aiming, firing, sprinting,
    ///   leaning, mounted, left-shouldered, interacting, looting or with the inventory open, the left IK weight full).
    ///   The moment that stops holding mid-gesture the hand goes back to the live grip in 0.15 s (no input is ever
    ///   blocked); a cigarette out of the lips at that moment is dropped rather than floated back.
    /// Local player only: other players (Fika) see the light-up, then nothing.</summary>
    internal sealed class ArmedSmoke : MonoBehaviour
    {
        public static ArmedSmoke Current;

        /// <summary>The pack whose smoke started armed (planned in Player.Proceed while the weapon was in hand).</summary>
        private static Item _planned;

        public static bool Enabled => SmokerPlugin.ArmedSmoking != null && SmokerPlugin.ArmedSmoking.Value;

        /// <summary>The release default of the F12 entry (it binds this): off until the weapon interactions are validated.</summary>
        public const bool DefaultOn = false;

        // the light-up's use, armed: long enough for the slowest light-up to reach its handoff (6.5 clip s at the slowest
        // pace, plus the hands' spawn), then shortened at the handoff to the lowering
        public const float LightUpClipSeconds = 6.5f;
        private const float SpawnMargin = 1.5f;
        public static float PlannedUseSeconds(float pace) => LightUpClipSeconds / Mathf.Max(pace, 0.6f) + SpawnMargin;

        public static bool IsPlanned(Item item) => item != null && ReferenceEquals(_planned, item);

        /// <summary>Player.Proceed (meds) prefix: the hands still hold what the player had. Armed only from a supported
        /// weapon state.</summary>
        public static void Plan(Player player, Item pack)
        {
            _planned = null;
            if (!Enabled || player == null || !player.IsYourPlayer)
            {
                return;
            }

            if (!SupportedWeapon(player, out var why))
            {
                SmokerPlugin.Log.LogInfo($"Smoker: armed smoking off for this cigarette ({why}): smoking normally");
                return;
            }

            _planned = pack;
            SmokerPlugin.Log.LogInfo("Smoker: armed smoking planned for this cigarette");
        }

        /// <summary>The weapon states the prototype supports (anything else smokes the normal way): a firearm in the
        /// hands, held on the right shoulder, not mounted, not on a stationary weapon.</summary>
        public static bool SupportedWeapon(Player player, out string why)
        {
            why = null;
            if (!(player.HandsController is Player.FirearmController))
            {
                why = "no firearm in the hands";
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
        private static readonly Vector3 Mouth = new Vector3(0f, -0.058f, 0.084f);   // SmokeEvents.DefaultMouth

        // the left corner of the mouth (head frame): x right, y up, z ahead
        private static readonly Vector3 CornerOffset = new Vector3(-0.018f, 0f, -0.004f);
        private static readonly Vector3 CornerDir = new Vector3(-0.55f, -0.10f, 0.83f);
        private int _grip;                  // the session's (0 V, 1 pinch, 2 cupped): the left hand takes it the same way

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
        private Vector3 _lipsPos, _homePos, _handPos;          // head-local (lips), palm-local (hand)
        private Quaternion _lipsRot, _homeRot, _handRot;
        private float _lipsEase = 1f;                          // 1: at _homePos; eases back after a trip out
        private Vector3 _lipsFromPos;
        private Quaternion _lipsFromRot;

        private Vector3 _vGripPos = new Vector3(-0.1375f, -0.0219f, 0.0206f);  // cigarette in the LEFT palm (mirrored V)
        private Quaternion _vGripRot = new Quaternion(0.38235f, 0.64527f, -0.38301f, 0.53921f);
        private Vector3 _lipsPalmPos;                          // head-local left palm at the lips (roll chosen once)
        private Quaternion _lipsPalmRot;

        private float _startedAt, _endsAt, _lastFrame;
        private float _nextPuffAt;
        private bool _discardDue, _discarded;
        private float _lastGestureEnd;

        private ArmedPhase _phase;
        private float _phaseAt, _phaseLength;
        private bool _withExhaleTrip, _isDiscard;
        private float _w, _fingers;                            // IK blend toward the pose, finger V weight (this frame)
        private float _abortFrom;
        private Vector3 _poseAtAbortPos;
        private Quaternion _poseAtAbortRot;
        private float _exhaleAt = -1f;
        private float _poseLevel;
        private Vector3 _lastCigPos;
        private Vector3 _cigVelocity, _headVelocity, _tossVelocity, _lastHeadPos;
        private bool _headKnown;
        private const float TossSpin = 700f;         // deg/s: the wrist's own ~220 at the release and the fingers' flick

        public bool Owns(Player p) => p != null && ReferenceEquals(p, _player);

        /// <summary>SmokeEvents at SmokerHandoff (armed smoke): take the cigarette over. False when anything is missing:
        /// the smoke then goes on the normal way.</summary>
        public static bool Start(Player player, Transform held, CigaretteBurn burn, Transform head, Material particles,
            Vector3 rightGripPos, Quaternion rightGripRot, bool haveRightGrip, float seconds, int grip)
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
                var copy = Instantiate(held.gameObject, held.position, TrueLength.DrawnRotation(held));
                copy.name = "SmokerArmedCigarette";
                copy.transform.localScale = TrueLength.DrawnScale(held);        // (lossyScale: a quarter too long)
                CigaretteBurn.CopyLook(held, copy.transform);
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                }

                copy.SetActive(true);
                s._cig = copy.transform;
                s._burn = burn.MoveTo(s._cig);       // the same burn, ash, coal and char, now on the copy
                s._ember = s._cig.Find("Ember");
                s._smoke = CigaretteSmoke.Create("SmokerArmedSmoke", CigaretteLook.SmokeMaterial(particles));
                s._exhale = ExhaleFx.Create(CigaretteLook.PuffMaterial(particles), CigaretteLook.SmokeMaterial(particles));
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: armed smoking couldn't take the cigarette ({ex.Message}): smoking normally");
                s.Cleanup();
                Destroy(go);
                return false;
            }

            // the cigarette where it is, in the head's frame: its place in the lips for the rest of the smoke
            s._lipsPos = head.InverseTransformPoint(s._cig.position);
            s._lipsRot = Quaternion.Inverse(head.rotation) * s._cig.rotation;
            // then over into the corner of the mouth away from the stock, pointing out to that side: one place, kept for the
            // whole smoke (nothing reacts to the weapon, so it never wanders). Where the light-up leaves it, straight ahead on
            // the middle line, the receiver and the sights of a shouldered weapon stand.
            s._homeRot = Quaternion.LookRotation(CornerDir, Vector3.up);
            s._homePos = Mouth + CornerOffset - s._homeRot * new Vector3(0f, 0f, 0.006f);
            s._lipsFromPos = s._lipsPos;
            s._lipsFromRot = s._lipsRot;
            s._lipsEase = 0f;
            s._grip = Mathf.Clamp(grip, 0, SessionGrip.Count - 1);
            if (haveRightGrip)
            {
                // the V the right hand held it in at the lips, mirrored for the left hand (palm frames mirror in local z)
                s._vGripPos = new Vector3(rightGripPos.x, rightGripPos.y, -rightGripPos.z);
                s._vGripRot = new Quaternion(-rightGripRot.x, -rightGripRot.y, rightGripRot.z, rightGripRot.w);
            }

            s.ChooseLipsPalm();
            var now = Time.time;
            s._startedAt = now;
            s._lastFrame = now;
            s._endsAt = now + Mathf.Max(8f, seconds);
            s._nextPuffAt = now + UnityEngine.Random.Range(3.5f, 6f);
            s._lastCigPos = s._cig.position;
            Current = s;
            _planned = null;
            s.Note($"took the cigarette over: {s._burn?.Describe() ?? "no burn"}; burns {seconds:0.0}s; left palm at the lips " +
                   $"{Cm(s._lipsPalmPos)} (head frame, roll {s._lipsRollDeg} deg), V from the right hand {(haveRightGrip ? "measured" : "default")}");
            return true;
        }

        /// <summary>The left palm's pose at the lips: the mirrored V on the cigarette where it sits, rolled about the
        /// cigarette to put the wrist low and to the left of the mouth (a forearm coming up from the chest), never
        /// in front of the eye.</summary>
        private void ChooseLipsPalm()
        {
            var cigRot = _homeRot;
            var grip = cigRot * Vector3.forward;                    // cigarette axis (head frame)
            var at = _homePos + cigRot * new Vector3(0f, 0f, TrueLength.GripZ);
            var palmRel = Quaternion.Inverse(_vGripRot);
            // where the wrist should come from: up from the chest (V, cupped), level from the left (the pinch)
            var want = _grip == 1 ? new Vector3(-0.15f, -0.08f, 0.09f) : new Vector3(-0.10f, -0.17f, 0.07f);
            var best = float.MaxValue;
            for (var a = 0; a < 360; a += 15)
            {
                var roll = Quaternion.AngleAxis(a, grip);
                var cig = roll * cigRot;
                var palmRot = cig * palmRel;
                var cigPos = roll * (_homePos - at) + at;
                var palmPos = cigPos - palmRot * _vGripPos;
                var cost = (palmPos - want).sqrMagnitude;
                if (palmPos.z > 0.12f && Mathf.Abs(palmPos.x) < 0.07f && palmPos.y > -0.08f)
                {
                    cost += 1f;                                      // in front of the eye
                }

                if (cost < best)
                {
                    best = cost;
                    _lipsPalmPos = palmPos;
                    _lipsPalmRot = palmRot;
                    _lipsRollDeg = a;
                }
            }
        }

        private int _lipsRollDeg;

        // --- the gate ---------------------------------------------------------------------------------------------
        /// <summary>Whether the left hand may leave the weapon now, and if not why (logged when a puff is deferred).</summary>
        public static bool CanGesture(Player p, out string why)
        {
            why = null;
            if (p == null || p.HealthController == null || !p.HealthController.IsAlive)
            {
                why = "dead";
            }
            else if (!(p.HandsController is Player.FirearmController fc))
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
                why = "the left hand is on a door";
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
                else if (Mathf.Abs(mc.Tilt) > 0.5f)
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
                    why = $"moving as {mc.CurrentState?.Name}";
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

        // --- per frame --------------------------------------------------------------------------------------------
        private void OnEnable() => Application.onBeforeRender += PoseCigarette;

        private void OnDisable() => Application.onBeforeRender -= PoseCigarette;

        /// <summary>The FP camera: ProceduralWeaponAnimation re-finds it ("Cam") for each weapon's prefab, so it is read
        /// every frame; the lips pose is kept in its frame (it also moves to the sight when aiming: the cheek weld).</summary>
        private void ResolveHead()
        {
            var pwa = _player != null ? _player.ProceduralWeaponAnimation : null;
            var cam = pwa != null && pwa.HandsContainer != null ? pwa.HandsContainer.CameraTransform : null;
            if (cam != null)
            {
                _head = cam;
            }
        }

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
            }

            var free = CanGesture(_player, out var why);
            if (_phase != ArmedPhase.None && _phase != ArmedPhase.Abort && _phase != ArmedPhase.Home)
            {
                var stance = _player.MovementContext != null ? _player.MovementContext.PoseLevel : _poseLevel;
                if (!free || Mathf.Abs(stance - _poseLevel) > 0.1f)
                {
                    Abort(free ? "stance changed" : why);
                }
            }

            if (_phase == ArmedPhase.None)
            {
                if (!_discardDue && now >= _endsAt)
                {
                    _discardDue = true;
                    Note("burnt down: discarding at the next safe moment");
                }

                // (burnt out, it stays in the lips until the left hand is free to take it: never thrown from the mouth)

                var due = _discardDue || now >= _nextPuffAt;
                if (due && now - _lastGestureEnd > 1.5f)
                {
                    if (free)
                    {
                        Begin(_discardDue);
                    }
                    else if (SmokerPlugin.DebugLog.Value && now - _deferLogged > 5f)
                    {
                        _deferLogged = now;
                        Note($"{(_discardDue ? "discard" : "drag")} deferred: {why}");
                    }
                }
            }

            _lastFrame = now;
        }

        private float _deferLogged = -10f;

        private void Begin(bool discard)
        {
            _isDiscard = discard;
            _withExhaleTrip = !discard && UnityEngine.Random.value < 0.35f;
            _poseLevel = _player.MovementContext != null ? _player.MovementContext.PoseLevel : 0f;
            SetPhase(ArmedPhase.Reach, 0.55f);
            Note(discard ? "discard: the left hand comes up for it" : _withExhaleTrip ? "drag, out of the lips for the exhale" : "drag at the lips");
        }

        private void SetPhase(ArmedPhase phase, float length)
        {
            _phase = phase;
            _phaseAt = Time.time;
            _phaseLength = length;
        }

        private float U => _phaseLength > 0f ? Mathf.Clamp01((Time.time - _phaseAt) / _phaseLength) : 1f;

        private static float Ease(float u) => u * u * (3f - 2f * u);

        /// <summary>Something needs the hand: back to the live weapon grip in 0.15 s from wherever the pose is; a cigarette
        /// out of the lips is dropped (never floated back to the mouth).</summary>
        private void Abort(string why)
        {
            Note($"gesture interrupted ({why}) in {_phase}: hand back to the weapon");
            _abortFrom = _w;
            if (_inHand)
            {
                Drop();
            }

            SetPhase(ArmedPhase.Abort, 0.15f);
            _lastGestureEnd = Time.time;
            _nextPuffAt = Time.time + UnityEngine.Random.Range(4f, 8f);
        }

        /// <summary>The gesture's pose this frame (world) and blend weights. Called from the IkProcess postfix, so the
        /// phase clock runs on the frame the IK is solved.</summary>
        private bool GesturePose(out Vector3 pos, out Quaternion rot)
        {
            var head = _head;
            var lipsPalm = (head.TransformPoint(_lipsPalmPos), head.rotation * _lipsPalmRot);
            // the cigarette out for the exhale: lower, to the left and forward of the mouth, the wrist as it was
            var away = (head.TransformPoint(_lipsPalmPos + new Vector3(-0.045f, -0.075f, 0.07f)), head.rotation * _lipsPalmRot);
            // the toss: out to the lower left and forward, the wrist flicking forward
            var toss = (head.TransformPoint(_lipsPalmPos + new Vector3(-0.11f, -0.07f, 0.17f)),
                head.rotation * (Quaternion.AngleAxis(-35f, Vector3.right) * _lipsPalmRot));
            pos = lipsPalm.Item1;
            rot = lipsPalm.Item2;
            var u = U;
            switch (_phase)
            {
                case ArmedPhase.Reach:
                    _w = Ease(u);
                    _fingers = Ease(Mathf.InverseLerp(0.55f, 1f, u));
                    if (u >= 1f)
                    {
                        if (_isDiscard || _withExhaleTrip)
                        {
                            TakeInHand();
                            SetPhase(ArmedPhase.Draw, _isDiscard ? 0.28f : 1.1f);   // the discard: a short pinch, no draw
                        }
                        else
                        {
                            SetPhase(ArmedPhase.Draw, UnityEngine.Random.Range(1.0f, 1.5f));
                        }
                    }

                    break;
                case ArmedPhase.Draw:
                    _w = 1f;
                    _fingers = 1f;
                    if (u >= 1f)
                    {
                        if (_isDiscard)
                        {
                            SetPhase(ArmedPhase.Toss, 0.32f);
                        }
                        else if (_withExhaleTrip)
                        {
                            SetPhase(ArmedPhase.Out, 0.4f);
                        }
                        else
                        {
                            _exhaleAt = Time.time + UnityEngine.Random.Range(0.45f, 0.8f);
                            SetPhase(ArmedPhase.Home, 0.6f);
                        }
                    }

                    break;
                case ArmedPhase.Out:
                    _w = 1f;
                    _fingers = 1f;
                    pos = Vector3.Lerp(lipsPalm.Item1, away.Item1, Ease(u));
                    rot = Quaternion.Slerp(lipsPalm.Item2, away.Item2, Ease(u));
                    if (u >= 1f)
                    {
                        _exhaleAt = Time.time + 0.15f;
                        SetPhase(ArmedPhase.Away, UnityEngine.Random.Range(0.9f, 1.4f));
                    }

                    break;
                case ArmedPhase.Away:
                    _w = 1f;
                    _fingers = 1f;
                    pos = away.Item1;
                    rot = away.Item2;
                    if (u >= 1f)
                    {
                        SetPhase(ArmedPhase.In, 0.45f);
                    }

                    break;
                case ArmedPhase.In:
                    _w = 1f;
                    _fingers = 1f;
                    pos = Vector3.Lerp(away.Item1, lipsPalm.Item1, Ease(u));
                    rot = Quaternion.Slerp(away.Item2, lipsPalm.Item2, Ease(u));
                    if (u >= 1f)
                    {
                        BackToLips();
                        SetPhase(ArmedPhase.Home, 0.6f);
                    }

                    break;
                case ArmedPhase.Toss:
                    _w = 1f;
                    _fingers = 1f;
                    var k = u * u;                                   // accelerating into the release
                    pos = Vector3.Lerp(lipsPalm.Item1, toss.Item1, k);
                    rot = Quaternion.Slerp(lipsPalm.Item2, toss.Item2, k);
                    _tossVelocity = (toss.Item1 - lipsPalm.Item1) * (2f / _phaseLength);
                    if (u >= 1f)
                    {
                        Release();
                        SetPhase(ArmedPhase.Home, 0.55f);
                    }

                    break;
                case ArmedPhase.Home:
                    _w = 1f - Ease(u);
                    _fingers = 1f - Ease(Mathf.InverseLerp(0f, 0.45f, u));
                    if (_discarded)
                    {
                        // the hand follows through from the speed it let go at (it stopped dead at the release)
                        const float through = 0.045f;
                        pos = toss.Item1 + (toss.Item1 - lipsPalm.Item1).normalized *
                            (through * (1f - Mathf.Exp(-u * _phaseLength * _tossVelocity.magnitude / through)));
                        rot = toss.Item2;
                    }

                    if (u >= 1f)
                    {
                        FinishGesture();
                    }

                    break;
                case ArmedPhase.Abort:
                    _w = _abortFrom * (1f - Ease(u));
                    _fingers = Mathf.Min(_fingers, _w);
                    pos = _poseAtAbortPos;
                    rot = _poseAtAbortRot;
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

            if (_phase != ArmedPhase.Abort)
            {
                _poseAtAbortPos = pos;
                _poseAtAbortRot = rot;
            }

            return _phase != ArmedPhase.None;
        }

        private void FinishGesture()
        {
            _phase = ArmedPhase.None;
            _w = 0f;
            _fingers = 0f;
            _lastGestureEnd = Time.time;
            _nextPuffAt = Time.time + UnityEngine.Random.Range(7f, 14f);
            if (_discarded)
            {
                Note("discarded; the hand is back on the weapon");
                End();
            }
        }

        // --- the cigarette's owner --------------------------------------------------------------------------------
        private void TakeInHand()
        {
            _handPos = _palm.InverseTransformPoint(_cig.position);
            _handRot = Quaternion.Inverse(_palm.rotation) * _cig.rotation;
            _inHand = true;
        }

        private void BackToLips()
        {
            _lipsFromPos = _head.InverseTransformPoint(_cig.position);
            _lipsFromRot = Quaternion.Inverse(_head.rotation) * _cig.rotation;
            _lipsEase = 0f;
            _inHand = false;
        }

        private void Release()
        {
            if (_cig == null)
            {
                return;
            }

            _inHand = false;
            _discarded = true;
            Note($"released: {_burn?.Describe() ?? "?"}; moving {_cigVelocity.magnitude:0.00} m/s");
            // the toss's own speed at its end (the pose runs u^2: twice its length over its time), the body's on top, and what
            // the fingers add; the spin is the wrist's turn plus the fingers' flick. (The half-smoothed 1.1 m/s with no spin
            // was all that was left once the thrown copy stopped adding a push of its own, 2026-11-28.)
            var velocity = _cigVelocity;
            var spin = Vector3.zero;
            if (_head != null)
            {
                velocity = _headVelocity + _tossVelocity + _head.TransformDirection(new Vector3(-0.35f, 0.55f, 1.1f));
                spin = _head.TransformDirection(Vector3.right) * -TossSpin;
            }

            ThrownCigarette.Throw(_cig, velocity, spin, 0, _burn?.TipLocal ?? new Vector3(0f, 0f, CigaretteBurn.PaperEnd),
                CigaretteLook.SmokeMaterial(_particles));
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
            ThrownCigarette.Throw(_cig, _cigVelocity, Vector3.zero, 1, _burn?.TipLocal ?? new Vector3(0f, 0f, CigaretteBurn.PaperEnd),
                CigaretteLook.SmokeMaterial(_particles));
            DestroyCigarette();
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

            if (_inHand && _palm != null)
            {
                _cig.SetPositionAndRotation(_palm.TransformPoint(_handPos), _palm.rotation * _handRot);
            }
            else
            {
                if (_lipsEase < 1f)
                {
                    _lipsEase = Mathf.MoveTowards(_lipsEase, 1f, Time.deltaTime / 0.35f);
                    var e = Ease(_lipsEase);
                    _lipsPos = Vector3.Lerp(_lipsFromPos, _homePos, e);
                    _lipsRot = Quaternion.Slerp(_lipsFromRot, _homeRot, e);
                }

                _cig.SetPositionAndRotation(_head.TransformPoint(_lipsPos), _head.rotation * _lipsRot);
            }

            var dt = Time.deltaTime;
            if (dt > 1e-4f)
            {
                _cigVelocity = Vector3.Lerp(_cigVelocity, (_cig.position - _lastCigPos) / dt, 0.5f);
            }

            _lastCigPos = _cig.position;
            if (dt > 1e-4f && _headKnown)
            {
                _headVelocity = Vector3.Lerp(_headVelocity, (_head.position - _lastHeadPos) / dt, 0.5f);
            }

            _lastHeadPos = _head.position;
            _headKnown = true;

            var now = Time.time;
            var drawing = _phase == ArmedPhase.Draw && !_isDiscard;
            // burns to the butt by its end, never past it; a few seconds after that the coal dies (it doesn't burn on)
            if (!_out && now > _endsAt + 4f && _ember != null)
            {
                _out = true;
                _ember.gameObject.SetActive(false);
            }

            var lit = !_out && _ember != null && _ember.gameObject.activeSelf;
            _burn?.Update(Mathf.Min(dt, 0.1f), lit, drawing && lit, Mathf.Max(0f, _endsAt - now), _cigVelocity);
            if (_smoke != null && _burn != null)
            {
                if (lit && !drawing)
                {
                    _smoke.Feed(_cig.TransformPoint(_burn.TipLocal), _cigVelocity, dt, 40f, 1f);
                }
                else
                {
                    _smoke.Break();
                }
            }

            if (_exhaleAt > 0f && now >= _exhaleAt)
            {
                _exhaleAt = -1f;
                _exhale?.Breathe(_head, Mouth, 0.9f);
            }
        }

        // --- the game's IK and fingers -----------------------------------------------------------------------------
        private static readonly AccessTools.FieldRef<Player, LimbIK[]> Limbs = AccessTools.FieldRefAccess<Player, LimbIK[]>("_limbs");

        /// <summary>Player.IkProcess postfix: the game has just set the left hand's IK target to the weapon's grip for this
        /// frame; blend it toward the gesture's pose.</summary>
        internal void SteerLeftHand(Player player)
        {
            if (_phase == ArmedPhase.None || _head == null)
            {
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
                Abort($"the game took the left hand (IK weight {solver.IKPositionWeight:0.00})");
            }

            if (!GesturePose(out var pos, out var rot) || _w <= 0f)
            {
                return;
            }

            // round the weapon, not through it: the way between its grip and the mouth bows out to the left and toward the chest
            var bow = _head.TransformDirection(Bow) * Mathf.Sin(Mathf.PI * _w);
            solver.SetIKPosition(Vector3.Lerp(solver.IKPosition, pos, _w) + bow);
            solver.SetIKRotation(Quaternion.Slerp(solver.IKRotation, rot, _w));
        }

        private static readonly Vector3 Bow = new Vector3(-0.09f, -0.035f, -0.02f);

        // Left hand bind local rotations [digit 1..5][joint 1..3] (skeleton.bundle; the same table as Mercy's Fingers.cs)
        private static readonly Quaternion[,] Bind =
        {
            { new Quaternion(0.58061f, 0.32734f, 0.03451f, 0.74469f), new Quaternion(-0.01186f, -0.00014f, 0.07907f, 0.99680f), new Quaternion(0.01326f, -0.01721f, 0.15739f, 0.98730f) },
            { new Quaternion(0.02152f, -0.02071f, 0.18553f, 0.98218f), new Quaternion(-0.00384f, 0.00216f, 0.24600f, 0.96926f), new Quaternion(0.00562f, -0.00776f, 0.19340f, 0.98107f) },
            { new Quaternion(-0.00747f, -0.04152f, 0.23053f, 0.97215f), new Quaternion(0.00678f, -0.03026f, 0.22232f, 0.97448f), new Quaternion(0.00736f, 0.00007f, 0.25063f, 0.96805f) },
            { new Quaternion(-0.02075f, -0.11532f, 0.22563f, 0.96714f), new Quaternion(-0.01307f, -0.02371f, 0.30982f, 0.95041f), new Quaternion(-0.00600f, -0.01130f, 0.12789f, 0.99171f) },
            { new Quaternion(-0.07905f, -0.17327f, 0.26094f, 0.94638f), new Quaternion(0.00040f, -0.04904f, 0.32071f, 0.94591f), new Quaternion(0.00743f, 0.01055f, 0.11577f, 0.99319f) },
        };

        // A loose V: index and middle nearly straight (the cigarette between them at the base), ring and little curled
        // under, the thumb resting; flexion (deg) about each joint's local +Z over its bind swing; NaN keeps the bind.
        private static readonly float[,] VShape =
        {
            { float.NaN, 14f, 18f }, { 8f, 12f, 6f }, { 10f, 14f, 8f }, { 48f, 58f, 34f }, { 54f, 58f, 34f },
        };

        // the pinch and the cupped hold, as the clips' (style_tools.GRIPS_FITTED), mirrored by the bones
        private static readonly float[,] PinchShape =
        {
            { float.NaN, -5f, 20f }, { 30f, 64f, 15f }, { 56f, 66f, 36f }, { 62f, 68f, 38f }, { 66f, 70f, 40f },
        };

        private static readonly float[,] CuppedShape =
        {
            { float.NaN, 8f, 32f }, { 44f, 64f, 40f }, { 40f, 58f, 40f }, { 46f, 62f, 42f }, { 52f, 64f, 42f },
        };

        private float[,] Shape => _grip == 1 ? PinchShape : _grip == 2 ? CuppedShape : VShape;

        private static Quaternion[,] _swing;
        private readonly Transform[,] _digits = new Transform[5, 3];
        private bool _digitsFound;

        /// <summary>Player.VisualPass postfix (after the game's IK and finger posing): the V over the fingers.</summary>
        internal void PoseFingers()
        {
            if (_fingers <= 0.001f || _palm == null)
            {
                return;
            }

            if (_swing == null)
            {
                var sw = new Quaternion[5, 3];
                for (var d = 0; d < 5; d++)
                {
                    for (var j = 0; j < 3; j++)
                    {
                        var b = Bind[d, j];
                        var twist = new Quaternion(0f, 0f, b.z, b.w);
                        var n = Mathf.Sqrt(twist.z * twist.z + twist.w * twist.w);
                        twist = n > 1e-6f ? new Quaternion(0f, 0f, twist.z / n, twist.w / n) : Quaternion.identity;
                        sw[d, j] = b * Quaternion.Inverse(twist);
                    }
                }

                _swing = sw;
            }

            if (!_digitsFound)
            {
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

            for (var d = 0; d < 5; d++)
            {
                for (var j = 0; j < 3; j++)
                {
                    var t = _digits[d, j];
                    if (t == null)
                    {
                        continue;
                    }

                    var f = Shape[d, j];
                    var target = float.IsNaN(f) ? Bind[d, j] : _swing[d, j] * Quaternion.AngleAxis(f, Vector3.forward);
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

        // --- the end ----------------------------------------------------------------------------------------------
        private void End()
        {
            Cleanup();
            Destroy(gameObject);
        }

        private void Cleanup()
        {
            _phase = ArmedPhase.None;
            _w = 0f;
            _fingers = 0f;
            DestroyCigarette();
            _smoke?.Retire(3f);
            _smoke = null;
            if (_exhale != null)
            {
                Destroy(_exhale.gameObject, 4f);
                _exhale = null;
            }

            if (ReferenceEquals(Current, this))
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
            SmokerPlugin.Log.LogInfo($"Smoker: armed: {text}");
        }

        private static string Cm(Vector3 v) => $"({v.x * 100f:0.0}, {v.y * 100f:0.0}, {v.z * 100f:0.0})cm";
    }

    [HarmonyPatch(typeof(Player), nameof(Player.IkProcess))]
    internal static class ArmedIkPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player __instance)
        {
            var s = ArmedSmoke.Current;
            if (s != null && s.Owns(__instance))
            {
                s.SteerLeftHand(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.VisualPass))]
    internal static class ArmedFingersPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player __instance)
        {
            var s = ArmedSmoke.Current;
            if (s != null && s.Owns(__instance))
            {
                s.PoseFingers();
            }
        }
    }
}
