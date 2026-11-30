using System;
using System.Collections;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.Animations;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    internal sealed class SmokeEvents : MonoBehaviour
    {
        public Transform Lighter;
        public ParticleSystem Exhale;
        public Transform Flame;
        public Vector3 FlameScale = Vector3.one;
        public Quaternion FlameRotation = Quaternion.identity;

        // the camera's up at rest in the hands prefab's root frame, unsquashed (tools/clips: rig.dir_to_root((0, 1, 0)))
        private static readonly Vector3 BodyUp = new Vector3(0.05279f, 0.95476f, 0.29266f);
        public Transform Cigarette;
        public Transform CigaretteTemplate;
        private int _uses;
        public Transform Head;
        public ProceduralWeaponAnimation View;

        private static readonly Quaternion CameraRest = Quaternion.Euler(-180f, 0f, 0f);
        private Quaternion _looked;
        private static bool _lookLogged;

        public Transform RightHand;
        public Transform LeftHand;
        public Transform RightMarker;
        public Transform LeftMarker;

        public Player Owner;
        public Player.MedsController Controller;
        public WeaponPrefab Prefab;
        private bool _wasInHands;

        private const int HandsLayer = 1;
        /// <summary>This smoke's smoking library (one per grip: CigaretteVisuals.SmokeClips).</summary>
        public string SmokeClipName = "smoker_smoke_1";
        public int Grip;                    // 0 V, 1 pinch, 2 cupped: this cigarette's, start to discard (SessionGrip)
        // The hands layer of the snack's controller (item_food_snacker_beef), dumped 2026-11-23:
        //   OUT TO USE (light-up) -> USE at 100%, no blend; -> ABORT 0 at 18% if not Active
        //   USE (smoking)         -> USE 1 (discard) at 90% if Active, blend 10% of USE: 2.6 s of this 26 s clip,
        //                            longer than the whole discard, so the flick played washed out
        //                         -> ABORT 1 at 100% if not Active, no blend: a 35 cm jump to the off-screen pose, and
        //                            a cancelled smoke kept smoking until the clip reached 100%
        //   USE 1 (discard)       -> ABORT 2 at 94% if not Active
        // So SmokeEvents starts the discard itself (a short blend from the relaxed pose every segment ends on), timed
        // so the use ends just before the discard reaches 94%, and sends a cancelled smoke to its abort state at once.
        private static readonly int ActiveParam = Animator.StringToHash("Active");
        private static readonly int LightState = Animator.StringToHash("Hands.OUT TO USE");
        private static readonly int UseState = Animator.StringToHash("Hands.USE");
        private static readonly int DiscardState = Animator.StringToHash("Hands.USE 1");
        private static readonly int AbortLightState = Animator.StringToHash("Hands.ABORT 0");
        private static readonly int AbortState = Animator.StringToHash("Hands.ABORT 1");
        private static readonly int AbortAfterDiscardState = Animator.StringToHash("Hands.ABORT 2");
        private const float DiscardLeadClip = 2.29f;      // clip seconds into the discard (88%) by which the use should end
        private const float DiscardReleaseClip = 1.0f;    // the discards hand over at ~0.95-1.2 s
        private const float DiscardBlend = 0.2f;
        private const float CancelBlend = 0.3f;
        private const float SegmentMargin = 0.2f;         // real seconds spare after a segment before the discard is due
        private const float NaturalSlack = 0.6f;          // the use ending this close to its expected end is not a cancel
        private float _speed = 1.4f;
        private bool _sawActive, _ending;
        private float _lastLeft = -1f, _lastLeftAt = -1f;
        private int _current = -1;
        private bool _prevIdle;
        private readonly List<string> _recentIdles = new List<string>();
        private static string _lastDrag;

        public Material ParticleTemplate;
        private FlameFx _flameFx;
        private CigaretteSmoke _smoke;
        private ExhaleFx _exhaleFx;
        private float _drawEndedAt = -10f;
        private bool _wasDrawing;
        private Animator _animator;
        private static readonly List<AnimatorClipInfo> ClipInfo = new List<AnimatorClipInfo>(2);
        private static readonly List<AnimatorClipInfo> NextClipInfo = new List<AnimatorClipInfo>(2);
        private static readonly AccessTools.FieldRef<Player, float> RightHandIk =
            AccessTools.FieldRefAccess<Player, float>("_firstPersonRightHand");
        private static readonly AccessTools.FieldRef<Player, float> LeftHandIk =
            AccessTools.FieldRefAccess<Player, float>("_firstPersonLeftHand");

        private readonly List<(Transform Bone, Vector3 Position, Quaternion Rotation, Vector3 Scale)> _pack =
            new List<(Transform, Vector3, Quaternion, Vector3)>();

        // --- the ignition tool and the brand (CigaretteVisuals.Apply sets these before BeginSmoke) ------------------
        public Tool Tool = Tool.Disposable;
        public Brand Brand = Brand.Generic;
        public bool Golden;                 // the rare golden cigarette (Ignition.IsGolden), for this smoke
        public uint Seed;                   // this cigarette's own look (CigaretteVisuals.SeedOf)
        public bool Armed;                  // experimental armed smoking planned for this smoke (ArmedSmoke)
        public ToolLook.Rig ToolRig;
        public Material OpaqueTemplate;
        private Tool _flameTool = (Tool)(-1);
        private Transform _match;
        private FlameFx _matchFx;
        private CigaretteSmoke _matchSmoke;
        private float _matchSmokeUntil = -1f;
        private bool _matchLit, _matchDropped, _partsMoved;
        private Vector3 _matchLast;
        private bool _matchLastKnown;
        private Vector3 _matchVelocity;
        private ToolTimeline _timeline;
        private string _timelineClip;
        private AnimationClip _timelineOf;
        private readonly MaterialPropertyBlock _matchBlock = new MaterialPropertyBlock();

        /// <summary>Clip event: the thumb turns the wheel (a dud or not: the ignition is heard when the flame really comes, Hear).</summary>
        public void SmokerLighterClick()
        {
            SmokeAudio.Play(Tool == Tool.Disposable ? SmokeSound.Wheel : SmokeSound.MetalWheel, Lighter, true);
            _flameFx?.Strike(transform.TransformVector(BodyUp).normalized);
        }

        /// <summary>Clip event: the tools' mechanisms (ToolSounds kinds: lid open/close, cap off/on, match strike, tray,
        /// match shaken out).</summary>
        public void SmokerToolSound(int kind)
        {
            switch (kind)
            {
                case ToolSounds.LidOpen: SmokeAudio.Play(SmokeSound.LidOpen, Lighter, true); break;
                case ToolSounds.LidClose: SmokeAudio.Play(SmokeSound.LidClose, Lighter, true); break;
                case ToolSounds.CapOff: SmokeAudio.Play(SmokeSound.CapOpen, Lighter, true); break;
                case ToolSounds.CapOn: SmokeAudio.Play(SmokeSound.CapClose, Lighter, true); break;
                // (matches, debug only; a match shaken out is hardly heard: nothing)
                case ToolSounds.MatchStrike: SmokeAudio.Play(SmokeSound.MatchStrike, _match != null ? _match : Lighter, true); break;
                case ToolSounds.Tray: SmokeAudio.Play(SmokeSound.Matchbox, Lighter, true); break;
            }
        }

        private bool _flameOn, _wasLit, _handled;
        private float _handleAt = -1f;

        /// <summary>The sounds that follow what is actually there this frame: the flame coming and going, the tobacco catching, the
        /// lighter taken up a moment before it is first worked.</summary>
        private void Hear()
        {
            var flame = Flame != null && Flame.gameObject.activeInHierarchy && !Ignition.IsMatch(Tool);
            if (flame != _flameOn)
            {
                _flameOn = flame;
                if (flame)
                {
                    SmokeAudio.Play(Tool == Tool.Disposable ? SmokeSound.Ignite : SmokeSound.MetalIgnite, Lighter, true);
                }
                else if (Tool == Tool.Disposable && Lighter != null && Lighter.gameObject.activeInHierarchy && !_ending)
                {
                    SmokeAudio.Play(SmokeSound.Release, Lighter, true);         // the gas lever comes up
                }
            }

            if (_lit != _wasLit)
            {
                _wasLit = _lit;
                if (_lit && Head != null && !_handedOff)
                {
                    SmokeAudio.Play(SmokeSound.Catch, Head, true, 1f, -1f, DefaultMouth);
                }
            }

            if (!_handled && _animator != null && !_ending && !Ignition.IsMatch(Tool))
            {
                var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
                if (state.fullPathHash == LightState && _handleAt >= 0f && state.normalizedTime * state.length * Mathf.Abs(state.speed * state.speedMultiplier) >= _handleAt)
                {
                    _handled = true;
                    SmokeAudio.Play(SmokeSound.Handle, Lighter, true);
                }
            }
        }

        private static float HandleTime(AnimationClip clip)
        {
            var first = float.MaxValue;
            foreach (var e in clip.events)
            {
                if (e.functionName == nameof(SmokerLighterClick) || e.functionName == nameof(SmokerToolSound))
                {
                    first = Mathf.Min(first, e.time);
                }
            }

            return first < float.MaxValue ? Mathf.Max(0.1f, first - 0.4f) : -1f;
        }

        /// <summary>Clip event carrying the light-up's prop timeline; read from the clip directly (ApplyTools), so the
        /// event itself only needs a receiver.</summary>
        public void SmokerTimeline(AnimationEvent e)
        {
        }

        /// <summary>Clip event in the tap idle: the ash breaks off.</summary>
        public void SmokerTapAsh() => _burn?.TapAsh(_cigaretteVelocity);

        // Mouth in the camera's frame when no lips point was measured this smoke (measured lips: (0.1, -5.8, 8.4) cm).
        private static readonly Vector3 DefaultMouth = new Vector3(0f, -0.058f, 0.084f);
        private Coroutine _exhaling;

        /// <summary>Clip event: breathe out. A short plume from the mouth, forward and a little down, instead of
        /// one 18-28 particle burst 10 cm from the eye (that stacked to an opaque glowing ball).</summary>
        public void SmokerExhale()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (_exhaleFx != null && Head != null)
            {
                _exhaleFx.Breathe(Head, DefaultMouth);
                return;
            }

            if (Exhale == null)
            {
                return;
            }

            if (_exhaling != null)
            {
                StopCoroutine(_exhaling);
            }

            _exhaling = StartCoroutine(Plume());
        }

        private IEnumerator Plume()
        {
            ExhaleLook.Apply(Exhale);
            var started = Time.time;
            var length = UnityEngine.Random.Range(0.75f, 1.05f);
            var carry = 0f;
            while (Time.time - started < length && Exhale != null)
            {
                if (Head != null)
                {
                    var mouth = DefaultMouth;
                    var look = Quaternion.AngleAxis(22f, Head.right) * Head.forward;
                    Exhale.transform.SetPositionAndRotation(Head.TransformPoint(mouth + new Vector3(0f, 0f, 0.035f)),
                        Quaternion.LookRotation(look, Head.up));
                }

                // strongest at the start of the breath, tailing off
                var u = (Time.time - started) / length;
                carry += Time.deltaTime * Mathf.Lerp(26f, 4f, u);
                var count = (int)carry;
                if (count > 0)
                {
                    carry -= count;
                    Exhale.Emit(count);
                }

                yield return null;
            }

            _exhaling = null;
        }

        private readonly GoldReflections _goldReflections = new GoldReflections();

        public void BeginSmoke()
        {
            if (Golden)
            {
                _goldReflections.Begin();
            }
            else
            {
                _goldReflections.End();
            }

            _wasInHands = false;
            _released = false;
            // until the smoking clip measures it (it kept its initial 1.4: the first armed smoke's hands were cut off 0.24 s early)
            _speed = SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f;
            _inAir = false;
            ShowArmedHidden();
            _handedOff = false;
            _handoffPassed = false;
            _armedSeconds = -1f;
            _cancel = CancelStep.None;
            _dropActive = _letActive = false;
            Live = this;
            _flameOn = _wasLit = _lit = _handled = false;
            _handleAt = -1f;
            SmokeAudio.Breathless();
            _leftFrame = -1;
            _emberPart = null;
            _trackAt[0] = _trackAt[1] = _trackAt[2] = -1f;
            _cigaretteVelocity = Vector3.zero;
            _cigaretteSpin = Vector3.zero;
            _palmKnown = false;
            _burnAt = -1f;
            _smokeEntered = false;
            _jumpedAt = -10f;
            _sawActive = false;
            _ending = false;
            _lastLeft = -1f;
            _lastLeftAt = -1f;
            _current = -1;
            _segments = null;
            _gripOut = -1;
            _gripOutStarted = false;
            _prevIdle = false;
            _lastIdleBusy = false;
            _drawEndedAt = -10f;
            _wasDrawing = false;
            ResetPuffs();
            _history.Clear();
            // the effects are cosmetic: a failure here must never stop the smoke being set up (pass 5's first build
            // threw from a texture upload here and the animation never got swapped in)
            try
            {
                if (_smoke == null || !_smoke.Alive)
                {
                    _smoke = CigaretteSmoke.Create("SmokerTipSmoke", CigaretteLook.SmokeMaterial(ParticleTemplate));
                }

                _smoke?.Break();
            }
            catch (Exception ex)
            {
                _smoke = null;
                SmokerPlugin.Log.LogWarning($"Smoker: no tip smoke this time: {ex.Message}");
            }

            try
            {
                if (_exhaleFx == null)
                {
                    _exhaleFx = ExhaleFx.Create(CigaretteLook.PuffMaterial(ParticleTemplate), CigaretteLook.SmokeMaterial(ParticleTemplate));
                }
            }
            catch (Exception ex)
            {
                _exhaleFx = null;
                SmokerPlugin.Log.LogWarning($"Smoker: keeping the plain exhale: {ex.Message}");
            }

            try
            {
                if ((_flameFx == null || !_flameFx.Serves(Lighter) || _flameTool != Tool) && Lighter != null && Flame != null)
                {
                    _flameFx = FlameFx.Attach(Lighter, Flame, ParticleTemplate, ToolRig != null ? ToolRig.Wheel : null);
                    _flameTool = Tool;
                }

                if (_flameFx != null)
                {
                    // each tool its own flame (FlameStyle); the wheel is the dressed tool's (the game model's or the
                    // procedural one's, whichever this smoke shows)
                    _flameFx.Kind = ToolRig != null ? ToolRig.Flame : FlameKind.Gas;
                    _flameFx.HeightScale = 1f;
                    _flameFx.WheelDriven = false;
                    if (ToolRig != null)
                    {
                        _flameFx.SetWheel(ToolRig.Wheel);
                    }
                }
            }
            catch (Exception ex)
            {
                _flameFx = null;
                SmokerPlugin.Log.LogWarning($"Smoker: keeping the plain flame: {ex.Message}");
            }

            // matches: the match the right hand takes (hidden until the timeline shows it), its flame and light
            _timeline = null;
            _timelineClip = null;
            _timelineOf = null;
            _matchDropped = false;
            _matchLit = false;
            _flameLogged = false;
            _closestLogged = false;
            _closest = float.MaxValue;
            _closestText = null;
            _flameSince = -1f;
            _matchLastKnown = false;
            _matchSmokeUntil = -1f;
            HideMatches();
            _match = null;
            try
            {
                if (Ignition.IsMatch(Tool) && RightMarker != null && OpaqueTemplate != null)
                {
                    _match = ToolLook.Match(RightMarker, Tool == Tool.HuntingMatches, OpaqueTemplate, ParticleTemplate);
                    var flame = _match.Find("Flame");
                    if (_matchFx == null || !_matchFx.Serves(_match))
                    {
                        _matchFx = flame != null ? FlameFx.Attach(_match, flame, ParticleTemplate, null) : null;
                    }

                    if (_matchFx != null)
                    {
                        _matchFx.Kind = Tool == Tool.HuntingMatches ? FlameKind.Storm : FlameKind.Match;
                        _matchFx.HeightScale = 1f;
                        _matchFx.LightScale = 1f;
                    }

                    ToolLook.Char(_match, 0f, _matchBlock);
                }

                ToolRig?.Rest();
            }
            catch (Exception ex)
            {
                _match = null;
                SmokerPlugin.Log.LogWarning($"Smoker: no match this time: {ex.Message}");
            }
            var before = _burn != null && SmokerPlugin.DebugLog.Value ? _burn.Describe() : null;
            _burn = CigaretteBurn.For(Cigarette, CigaretteTemplate);
            _burn?.Reset(Seed, Golden);
            _squashed = FindSquashed();
            _cigaretteScale = CigaretteTemplate != null ? CigaretteTemplate.localScale : Vector3.one;
            _lips = _lipsTarget = 0f;
            _drawnMin = float.MaxValue;
            _drawnMax = 0f;
            _uses++;
            if (_burn != null && SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: cigarette #{_uses} on this hands prefab; left by the last smoke: {before ?? "new"}; " +
                                           $"reset to: {_burn.Describe()}");
            }
            _animator = GetComponent<Animator>();
            enabled = true;
        }

        // --- the smoking library: one clip of segments (tools/clips style_classic.smoke_library) that all start and end
        // on the same relaxed pose, sequenced here at their boundaries: drags (classic, long, double, low, quick, side,
        // deep, across), busy idles (tap, inspect, adjust, glance), quiet idles (rest, still, out), a hold while waiting
        // for the discard, and a pad that is never played (it keeps every segment below 90%, where the game's own
        // discard transition would start). The table in the clip event gives each segment's kind.
        private struct Segment
        {
            public string Name;
            public char Kind;           // d drag, i busy idle, q quiet idle, h hold, p pad
            public float Start, End;
            public bool Idle => Kind == 'i' || Kind == 'q';
            public bool Quiet => Kind == 'q';
            public bool Hold => Kind == 'h';
            public bool Drag => Kind == 'd';
            public bool GripIn => Kind == 'g';      // the V into this library's grip, played first
            public bool GripOut => Kind == 'o';     // back to the V, played just before the discard
        }

        // one table per smoking library (the grips' libraries have their own timings)
        private static readonly Dictionary<string, Segment[]> SegmentTables = new Dictionary<string, Segment[]>();
        private Segment[] _segments;
        private int _gripOut = -1;
        private bool _gripOutStarted;
        private bool _smokeEntered;
        private float _jumpedAt = -10f;
        private readonly List<string> _history = new List<string>();

        private Animator _paceAnimator;
        private bool _paceLogged;
        private float _gameAnimatorSpeed = -1f;

        /// <summary>The F12 pace replaces the game's speed-up while you smoke (its skills played every clip at ~1.49x:
        /// rushed, 2026-11-24). The 24 Nov build looked for an animator float equal to the state's speedMultiplier, but
        /// the hands state's multiplier read 1 all raid, so it never ran: the speed-up isn't on that float. Whatever
        /// carries it (state speed, multiplier or Animator.speed, which the game sets when it spawns the hands), the
        /// animator's own speed is set so the product is the pace; the game's value is put back when the smoke ends
        /// (and the game sets it again on every hands spawn).</summary>
        private void ApplyPace()
        {
            if (_paceAnimator != _animator)
            {
                _paceAnimator = _animator;
                _paceLogged = false;
                _gameAnimatorSpeed = -1f;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (_gameAnimatorSpeed < 0f)
            {
                _gameAnimatorSpeed = _animator.speed;
            }

            if (!_paceLogged)
            {
                _paceLogged = true;
                var floats = new List<string>();
                foreach (var p in _animator.parameters)
                {
                    if (p.type == AnimatorControllerParameterType.Float)
                    {
                        floats.Add($"{p.name}={_animator.GetFloat(p.nameHash):0.###}");
                    }
                }

                SmokerPlugin.Log.LogInfo($"Smoker: pace {SmokerPlugin.Pace.Value:0.00}x set through Animator.speed " +
                                           $"(game's: state speed {state.speed:0.###}, multiplier {state.speedMultiplier:0.###}, " +
                                           $"animator speed {_gameAnimatorSpeed:0.###}; floats: {string.Join(", ", floats)})");
            }

            var stateSpeed = Mathf.Abs(state.speed * state.speedMultiplier);
            if (stateSpeed < 0.05f)
            {
                return;                         // a paused state: nothing to scale
            }

            var want = SmokerPlugin.Pace.Value / stateSpeed;
            if (Mathf.Abs(_animator.speed - want) > 1e-4f)
            {
                _animator.speed = want;
            }
        }

        private void RestorePace()
        {
            if (_animator != null && _gameAnimatorSpeed >= 0f)
            {
                _animator.speed = _gameAnimatorSpeed;
            }

            _gameAnimatorSpeed = -1f;
            _paceLogged = false;                // one line per smoke
        }

        private void KeepSmoking()
        {
            if (_animator == null || Cigarette == null)
            {
                return;
            }

            ApplyPace();
            var now = Time.time;
            var left = SecondsLeft();
            if (left > 0f)
            {
                _lastLeft = left;
                _lastLeftAt = now;
            }

            if (StepCancel())
            {
                return;
            }

            var active = _animator.GetBool(ActiveParam);
            _sawActive |= active;
            if (_ending)
            {
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            var inTransition = _animator.IsInTransition(HandsLayer);
            var next = inTransition ? _animator.GetNextAnimatorStateInfo(HandsLayer).fullPathHash : 0;
            if (WayOut(state.fullPathHash) || WayOut(next))
            {
                _ending = true;     // the game's own way out (a cancel during the light-up, mostly): leave it be
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: the game ended the smoke itself ({StateName(WayOut(next) ? next : state.fullPathHash)})");
                }

                return;
            }

            var smoking = state.fullPathHash == UseState;
            if (_sawActive && !active)
            {
                // the use is over: on time (natural end: the discard, from wherever the hand is) or early (a cancel:
                // lower the hands now; waiting for the game's 100% exit kept a cancelled smoke going for seconds)
                var expected = _lastLeftAt >= 0f ? _lastLeft - (now - _lastLeftAt) : 0f;
                if (expected < NaturalSlack)
                {
                    if (smoking && !inTransition)
                    {
                        StartDiscard("the use ended", DiscardBlend, false);
                    }

                    return;     // still lighting up: the use state comes next, and the discard from there
                }

                Cancel(state.fullPathHash == LightState ? AbortLightState : AbortState, $"{expected:0.0}s were still left");
                return;
            }

            if (!smoking || inTransition)
            {
                return;
            }

            if (!_smokeEntered)
            {
                // the light-up hands over on the relaxed pose every segment starts with
                _smokeEntered = true;
                if (_segments == null && PlayingSmoke(out var clip))
                {
                    foreach (var e in clip.events)
                    {
                        if (e.functionName == nameof(SmokerSegment))
                        {
                            ParseSegments(e.stringParameter);
                            break;
                        }
                    }
                }

                ChooseNext(-1);
                return;
            }

            if (_lastLeftAt < 0f)
            {
                return;         // no use time known: the use ending (Active) decides
            }

            if (_current >= 0 && _segments != null && _segments[_current].Hold && left <= Lead() + OutLead())
            {
                StartDiscard("its time came while holding");
            }
            else if (left <= DiscardReleaseClip / _speed + 0.1f)
            {
                // the use time jumped: better a blend than no discard. The hand may be anywhere (at the lips, out to
                // the side), not on the relaxed pose the discard starts from, so a longer blend than at a boundary.
                StartDiscard("time ran short mid-segment", MidSegmentBlend);
            }
        }

        // --- put out by the player (left or right click: MedsInputTranslator -> MedsController.Remove) ------------------
        // The game waits 0.6 s there and then drops Active: the hands sank, cigarette and all (2026-11-29 raid, 7 times). Now the
        // click itself starts the disposal, from wherever things are: in the hand, the session's discard; in the lips, the
        // light-up's own way of taking it out of them first. Active is kept up until the toss has begun, so the controller's own
        // ways out (ABORT 0 at 18% of the light-up, ABORT 1) don't cut in; from there it is the natural end's path.
        private enum CancelStep { None, Wait, Retrieve, Toss }
        private CancelStep _cancel;
        private float _cancelAt, _cancelUntil, _takeTime;
        private const float CancelMost = 3.2f;             // whatever happens, the game has its hands back by then
        private const float RetrieveLead = 0.42f;
        private bool _litAtCancel;                 // skipping ahead in the light-up mustn't light it: the clip's ember is on there

        /// <summary>The hands that smoke now, for the input hook (one local player).</summary>
        public static SmokeEvents Live;

        /// <summary>The player cancelled. Once: later clicks change nothing. False when there is nothing of ours to dispose of (the
        /// game's own ending goes on).</summary>
        public bool CancelByPlayer()
        {
            if (_cancel != CancelStep.None)
            {
                return true;
            }

            if (_ending || _handedOff || _released || _animator == null || Cigarette == null || !isActiveAndEnabled || PlayingDiscard())
            {
                return false;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (state.fullPathHash != LightState && state.fullPathHash != UseState)
            {
                return false;
            }

            _ending = true;
            _litAtCancel = _lit;
            _cancelAt = Time.time;
            _cancelUntil = _cancelAt + CancelMost;
            SmokeAudio.Breathless();
            _exhaleFx?.Hush();
            var light = state.fullPathHash == LightState;
            var at = "in the hand";
            if (light && _lipsTarget > 0.5f && NextTake(out var take, out var clip))
            {
                var t = Mathf.Clamp01(state.normalizedTime) * clip.length;
                _takeTime = take;
                if (take - t <= RetrieveLead + 0.1f || take - t < 0.6f)
                {
                    _cancel = CancelStep.Wait;              // the hand is on its way already (or it is in the air: caught first)
                    at = "about to be taken";
                }
                else
                {
                    _cancel = CancelStep.Retrieve;
                    at = "in the lips";
                    Douse();
                    _animator.CrossFadeInFixedTime(LightState, 0.3f, HandsLayer, take - RetrieveLead);
                }
            }
            else
            {
                BeginToss();
            }

            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: put out by the player, {at} ({(light ? "lighting" : "smoking")} at {state.normalizedTime:0.00}, " +
                                           $"{(_lit ? "lit" : "unlit")}, {_burn?.Describe() ?? "?"})");
            }

            return true;
        }

        /// <summary>The next moment in the light-up a hand has the cigarette again (clip seconds).</summary>
        private bool NextTake(out float take, out AnimationClip clip)
        {
            take = float.MaxValue;
            _animator.GetCurrentAnimatorClipInfo(HandsLayer, ClipInfo);
            clip = ClipInfo.Count > 0 ? ClipInfo[0].clip : null;
            if (clip == null)
            {
                return false;
            }

            var t = Mathf.Clamp01(_animator.GetCurrentAnimatorStateInfo(HandsLayer).normalizedTime) * clip.length;
            foreach (var e in clip.events)
            {
                if (e.functionName == nameof(SmokerLips) && e.intParameter == 0 && e.time > t)
                {
                    take = Mathf.Min(take, e.time);
                }
            }

            return take < float.MaxValue;
        }

        /// <summary>The flame out this instant: the rest of the light-up is skipped.</summary>
        private void Douse()
        {
            ToolsAtRest();
            if (Flame != null)
            {
                Flame.gameObject.SetActive(false);
            }
        }

        private bool _dropActive, _letActive;

        /// <summary>ObjectInHandsAnimator.SetActiveParam(false) while the cigarette is being put out: kept for later. Active is read by the
        /// animator right after the game's Update, so raising it again in LateUpdate came a frame late: the light-up leaves
        /// for ABORT 0 past 18% on one such frame.</summary>
        public bool HoldsActive(ObjectInHandsAnimator hands)
        {
            if (_cancel == CancelStep.None || _released || _letActive || Controller == null || !ReferenceEquals(Controller.FirearmsAnimator, hands))
            {
                return false;
            }

            _dropActive = true;
            return true;
        }

        private void Deactivate()
        {
            _cancel = CancelStep.None;
            if (_dropActive)
            {
                _dropActive = false;
                Controller?.FirearmsAnimator?.SetActiveParam(false);
            }
        }

        /// <summary>Every frame of a cancel (the clip's curves write these first): no flame, and a cigarette that never caught stays so.</summary>
        private void KeepOut()
        {
            if (Flame != null && Flame.gameObject.activeSelf)
            {
                Flame.gameObject.SetActive(false);
            }

            if (!_litAtCancel && Cigarette != null)
            {
                var ember = Cigarette.Find("Ember");
                if (ember != null)
                {
                    ember.gameObject.SetActive(false);
                }
            }
        }

        private void BeginToss()
        {
            _cancel = CancelStep.Toss;
            Douse();
            // (the wind-up's first quarter second lies in the blend: the toss answers the click)
            _animator.CrossFadeInFixedTime(DiscardState, 0.28f, HandsLayer, 0.25f);
        }

        /// <summary>Each frame of a cancel. True: it has the hands.</summary>
        private bool StepCancel()
        {
            if (_cancel == CancelStep.None)
            {
                return false;
            }

            if (Time.time > _cancelUntil || _released)
            {
                if (!_released)
                {
                    // something held it up (a state the game forced): never left to vanish with the hands
                    ThrownCigarette.Throw(Cigarette, _cigaretteVelocity, Vector3.zero, 1, _burn?.TipLocal ?? new Vector3(0f, 0f, CigaretteBurn.PaperEnd),
                        CigaretteLook.SmokeMaterial(ParticleTemplate));
                    _released = true;
                    Cigarette.gameObject.SetActive(false);
                }

                Deactivate();
                return true;
            }

            KeepOut();
            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (_cancel != CancelStep.Toss)
            {
                _animator.GetCurrentAnimatorClipInfo(HandsLayer, ClipInfo);
                var clip = ClipInfo.Count > 0 ? ClipInfo[0].clip : null;
                if (state.fullPathHash != LightState)
                {
                    BeginToss();            // (it went on into the smoke by itself: the hand has it)
                }
                else if (clip != null && _lipsTarget < 0.5f && Mathf.Clamp01(state.normalizedTime) * clip.length >= _takeTime + 0.12f)
                {
                    BeginToss();
                }

                return true;
            }

            // the toss is playing: the game's own way out from here (USE 1 -> ABORT 2 at 94%), if it has asked for it
            if (_dropActive && PlayingDiscard() && !_animator.IsInTransition(HandsLayer))
            {
                _dropActive = false;
                _letActive = true;
                Controller?.FirearmsAnimator?.SetActiveParam(false);
            }

            return true;
        }

        private const float MidSegmentBlend = 0.4f;

        /// <summary>The hands are on the relaxed pose every segment starts and ends on (within this many clip seconds of
        /// a boundary, or holding): a short blend is enough to leave from here.</summary>
        private bool AtRest()
        {
            if (_current < 0 || _segments == null || _segments[_current].Hold)
            {
                return true;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            var total = _segments[_segments.Length - 1].End;
            var t = (state.normalizedTime % 1f) * total;
            var s = _segments[_current];
            return t <= s.Start + 0.25f || t >= s.End - 0.25f;
        }

        private static bool WayOut(int hash) => hash != 0 && (hash == AbortLightState || hash == AbortState || hash == AbortAfterDiscardState || hash == DiscardState);

        private static string StateName(int hash) =>
            hash == AbortLightState ? "ABORT 0" : hash == AbortState ? "ABORT 1" : hash == AbortAfterDiscardState ? "ABORT 2" :
            hash == DiscardState ? "USE 1 (discard)" : hash == UseState ? "USE" : hash == LightState ? "OUT TO USE" : hash.ToString();

        private float Lead() => DiscardLeadClip / _speed;

        private void StartDiscard(string why, float blend = DiscardBlend, bool viaGrip = true)
        {
            if (_ending || _animator == null)
            {
                return;
            }

            // held another way: back to the V the discard starts from first (from the rest; a cancel or a short use
            // goes straight to the discard)
            if (viaGrip && _gripOut >= 0 && !_gripOutStarted && blend == DiscardBlend && AtRest())
            {
                _gripOutStarted = true;
                var st = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
                var total = _segments[_segments.Length - 1].End;
                _current = _gripOut;
                _jumpedAt = Time.time;
                _animator.Play(st.fullPathHash, HandsLayer, _segments[_gripOut].Start / total);
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: regrip to the V before the discard ({why}; {SecondsLeft():0.00}s of the use left)");
                }

                return;
            }

            _ending = true;
            _animator.CrossFadeInFixedTime(DiscardState, blend, HandsLayer, 0f);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: discard started ({why}; {SecondsLeft():0.00}s of the use left, " +
                                           $"segment {(_current >= 0 && _segments != null ? _segments[_current].Name : "-")}, " +
                                           $"Active {_animator.GetBool(ActiveParam)}; this smoke: {string.Join(", ", _history)})");
            }
        }

        private void Cancel(int abortState, string why)
        {
            _ending = true;
            // the lowering clip starts on the relaxed pose; from mid-drag (hand at the lips) or mid light-up, take longer
            // to get there than from the rest
            var rest = abortState == AbortState && AtRest();
            _animator.CrossFadeInFixedTime(abortState, rest ? CancelBlend : MidSegmentBlend, HandsLayer, 0f);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: smoke cancelled ({why}): lowering the hands ({StateName(abortState)}, " +
                                           $"{(rest ? "from the rest" : "from mid-move")})");
            }
        }

        private bool PlayingSmoke(out AnimationClip clip)
        {
            _animator.GetCurrentAnimatorClipInfo(HandsLayer, ClipInfo);
            clip = ClipInfo.Count > 0 ? ClipInfo[0].clip : null;
            return clip != null && clip.name == SmokeClipName;
        }

        /// <summary>Clip event at the end of each segment of the smoking clip: pick what comes next.</summary>
        public void SmokerSegment(AnimationEvent e)
        {
            if (_animator == null || !isActiveAndEnabled || _ending || !_smokeEntered || Time.time - _jumpedAt < 0.3f)
            {
                return;
            }

            if (_animator.IsInTransition(HandsLayer) || !PlayingSmoke(out _))
            {
                return;
            }

            ParseSegments(e.stringParameter);
            ChooseNext(e.intParameter);
        }

        private void ParseSegments(string spec)
        {
            if (_segments != null || string.IsNullOrEmpty(spec))
            {
                return;
            }

            if (SegmentTables.TryGetValue(SmokeClipName, out var known))
            {
                _segments = known;
                _gripOut = Array.FindIndex(_segments, x => x.GripOut);
                return;
            }

            var list = new List<Segment>();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var style = System.Globalization.NumberStyles.Float;
            foreach (var part in spec.Split('|'))
            {
                // name:kind:start:end
                var f = part.Split(':');
                if (f.Length == 4 && f[1].Length == 1 && float.TryParse(f[2], style, inv, out var a) && float.TryParse(f[3], style, inv, out var b))
                {
                    list.Add(new Segment { Name = f[0], Kind = f[1][0], Start = a, End = b });
                }
            }

            _segments = list.ToArray();
            SegmentTables[SmokeClipName] = _segments;
            _gripOut = Array.FindIndex(_segments, x => x.GripOut);
        }

        /// <summary>The regrip back to the V still to come before the discard (clip seconds at the current speed).</summary>
        private float OutLead() => _gripOut >= 0 && !_gripOutStarted ? (_segments[_gripOut].End - _segments[_gripOut].Start) / _speed : 0f;

        /// <summary>The next segment after `ended` (-1: the light-up has just handed over). Only segments that end with
        /// the discard's lead still ahead are candidates. After a drag, usually an idle (more often in a long smoke),
        /// never one of the last two idles; after an idle, a drag, not the last drag again. Nothing fits: the hold,
        /// which KeepSmoking leaves for the discard the moment its time comes. The debug option forces a segment.</summary>
        private void ChooseNext(int ended)
        {
            if (_segments == null || _segments.Length == 0)
            {
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            var speed = Mathf.Abs(state.speed * state.speedMultiplier * _animator.speed);
            _speed = speed > 0.01f ? speed : 1f;

            if (ended >= 0 && ended == _gripOut)
            {
                StartDiscard("after the regrip to the V", DiscardBlend, false);
                return;
            }

            var left = SecondsLeft();
            var known = _lastLeftAt >= 0f;
            if (known && left <= Lead() + OutLead() + 0.15f)
            {
                StartDiscard("its time came at a segment boundary");
                return;
            }

            var budget = known ? left - Lead() - OutLead() - SegmentMargin : float.MaxValue;
            var drags = new List<int>();
            var idles = new List<int>();
            int hold = -1;
            var minDragLength = float.MaxValue;
            for (var i = 0; i < _segments.Length; i++)
            {
                var s = _segments[i];
                var length = (s.End - s.Start) / _speed;
                if (s.Hold)
                {
                    hold = i;
                    continue;
                }

                if (!s.Idle && !s.Drag)
                {
                    continue;
                }

                if (s.Drag)
                {
                    minDragLength = Mathf.Min(minDragLength, length);
                }

                if (length <= budget)
                {
                    (s.Idle ? idles : drags).Add(i);
                }
            }

            var freshDrags = drags.FindAll(i => _segments[i].Name != _lastDrag);
            if (freshDrags.Count > 0)
            {
                drags = freshDrags;
            }

            var freshIdles = idles.FindAll(i => !_recentIdles.Contains(_segments[i].Name));
            if (freshIdles.Count > 0)
            {
                idles = freshIdles;
            }

            // an idle that would leave no room for another drag is only worth it when no drag fits at all
            var roomy = idles.FindAll(i => (_segments[i].End - _segments[i].Start) / _speed + minDragLength <= budget);

            int next;
            var gripIn = Array.FindIndex(_segments, x => x.GripIn);
            var forced = SmokerPlugin.ForceCycle.Value;
            var forcedIndex = forced == SmokeCycle.Auto
                ? -1
                : Array.FindIndex(_segments, x => string.Equals(x.Name, forced.ToString(), StringComparison.OrdinalIgnoreCase));
            if (ended < 0 && gripIn >= 0)
            {
                next = gripIn;          // the light-up handed over in the V: into this smoke's grip first
            }
            else if (forcedIndex >= 0 && (_segments[forcedIndex].End - _segments[forcedIndex].Start) / _speed <= budget)
            {
                next = forcedIndex;
            }
            else
            {
                var idleChance = ended < 0 ? 0.25f : _prevIdle ? 0f : budget > 14f ? 0.7f : 0.45f;
                var pool = drags.Count > 0 && roomy.Count > 0 && UnityEngine.Random.value < idleChance ? Calm(roomy)
                    : drags.Count > 0 ? drags
                    : Calm(idles);
                next = pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : (hold >= 0 ? hold : 0);
            }

            var chosen = _segments[next];
            _prevIdle = chosen.Idle;
            if (chosen.Idle)
            {
                _lastIdleBusy = !chosen.Quiet;
            }
            if (chosen.Drag)
            {
                _lastDrag = chosen.Name;
            }
            else if (chosen.Idle)
            {
                _recentIdles.Add(chosen.Name);
                if (_recentIdles.Count > 2)
                {
                    _recentIdles.RemoveAt(0);
                }
            }

            _history.Add(chosen.Name);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: smoking {chosen.Name} ({(known ? $"{left:0.0}s" : "unknown time")} of the cigarette left, " +
                                           $"clips at {_speed:0.00}x, the discard starts {Lead():0.0}s before the end)");
            }

            // the clip plays on into the following segment by itself; jump only when the pick is elsewhere. Every
            // segment starts and ends on the same pose (tools/clips continuity check: 0.00-0.06 cm), so the jump
            // needs no blend (pass 4's fixed-time crossfade landed off by the clip speed: mid-drag, a snap toward
            // the face).
            _current = next;
            var playsOn = ended >= 0 ? ended + 1 : 0;
            if (next == playsOn && (ended >= 0 || state.normalizedTime * state.length < 0.3f))
            {
                return;
            }

            var total = _segments[_segments.Length - 1].End;
            _jumpedAt = Time.time;
            _animator.Play(state.fullPathHash, HandsLayer, chosen.Start / total);
        }

        private bool _lastIdleBusy;

        /// <summary>Idles weighted toward the quiet ones (a change of hold, or just the breath): those count twice, and
        /// after a busy idle (tap, inspect, adjust, glance) only quiet ones, so the hand isn't always fiddling.</summary>
        private List<int> Calm(List<int> idles)
        {
            var quiet = idles.FindAll(i => _segments[i].Quiet);
            if (_lastIdleBusy && quiet.Count > 0)
            {
                return quiet;
            }

            var weighted = new List<int>(idles);
            weighted.AddRange(quiet);
            return weighted;
        }

        private int _leftFrame = -1;
        private float _leftValue;

        /// <summary>Seconds of the use left, looked up once a frame (it walks the health effects).</summary>
        private float SecondsLeft()
        {
            if (_leftFrame != Time.frameCount)
            {
                _leftFrame = Time.frameCount;
                _leftValue = ReadSecondsLeft();
            }

            return _leftValue;
        }

        private float ReadSecondsLeft()
        {
            var health = Owner != null ? Owner.ActiveHealthController : null;
            var item = Controller != null ? Controller.Item : null;
            if (health == null || item == null)
            {
                return 0f;
            }

            foreach (var effect in health.Effects)
            {
                if (effect is ActiveHealthController.MedEffect med && ReferenceEquals(med.MedItem, item))
                {
                    switch (med.State)
                    {
                        case EEffectState.Added:
                            return med.CurStateTimeLeft + med.WorkStateTime;
                        case EEffectState.Started:
                            return med.CurStateTimeLeft;
                    }
                }
            }

            return 0f;
        }

        private void OnEnable() => Application.onBeforeRender += FollowHead;

        private void OnDisable()
        {
            Application.onBeforeRender -= FollowHead;
            FinishFlight();
        }

        private bool Smoking()
        {
            if (Prefab != null && Prefab.IsInPool)
            {
                return false;
            }

            if (Owner == null || Controller == null)
            {
                return !_wasInHands;
            }

            // dead: the hands controller isn't guaranteed to change, but nothing may keep burning, smoking or lit
            if (Owner.HealthController != null && !Owner.HealthController.IsAlive)
            {
                return false;
            }

            if (ReferenceEquals(Owner.HandsController, Controller))
            {
                _wasInHands = true;
                return true;
            }

            return !_wasInHands;
        }

        private void EndSmoke()
        {
            if (SmokerPlugin.DebugLog.Value && _drawnMax > 0f)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: cigarette drawn {_drawnMin:0.00}..{_drawnMax:0.00} cm filter to tip over the smoke " +
                                           $"(true {TrueLength.TipZ * 100f:0.00}); squash on {(_squashed != null ? _squashed.name : "nothing")}");
                _drawnMax = 0f;
            }

            if (_cancel != CancelStep.None && !_released && Cigarette != null && Comfort.Common.Singleton<EFT.GameWorld>.Instantiated &&
                Owner != null && Owner.HealthController != null && Owner.HealthController.IsAlive)
            {
                _released = true;
                ThrownCigarette.Throw(Cigarette, _cigaretteVelocity, Vector3.zero, 1, _burn?.TipLocal ?? new Vector3(0f, 0f, CigaretteBurn.PaperEnd),
                    CigaretteLook.SmokeMaterial(ParticleTemplate));
            }

            _cancel = CancelStep.None;
            if (ReferenceEquals(Live, this))
            {
                Live = null;
            }

            FinishFlight();
            if (ArmedSmoke.Current == null)
            {
                SmokeAudio.Breathless();        // (an armed cigarette goes on being smoked after the hands are gone)
            }

            _goldReflections.End();
            foreach (var part in new Component[] { Cigarette, Lighter, Exhale })
            {
                if (part != null)
                {
                    part.gameObject.SetActive(false);
                }
            }

            // the tool closed, the match never left burning in a hidden hand
            ToolsAtRest();
            HideMatches();
            _matchSmoke?.Break();
            _pendingMeasure = null;
            StopAllCoroutines();
            _measuring = null;
            _exhaling = null;
            _smoke?.Break();
            RestorePace();
            enabled = false;
        }

        private void OnDestroy()
        {
            _goldReflections.Destroy();
            _smoke?.DestroyNow();
            _matchSmoke?.DestroyNow();
            if (_exhaleFx != null)
            {
                Destroy(_exhaleFx.gameObject);
            }
        }

        private void FollowHead()
        {
            if (!Smoking())
            {
                EndSmoke();
                return;
            }

            if (Cigarette != null)
            {
                LookWithClip();
            }

            if (Cigarette == null)
            {
                return;
            }

            // The props ride their pack-cover carriers, which the clips animate in the palms' frames. While
            // smoking both IK weights are 1 and the real palms sit on the IK markers (measured 0.0 cm, 0.0 deg),
            // so no marker-to-palm correction is needed. The clips put the cigarette in the lips themselves; the
            // game's FOV squash of the hands is undone on the cigarette (TrueLength), from the template's scale every
            // frame, so nothing builds up from drag to drag.
            _lips = Mathf.MoveTowards(_lips, _lipsTarget, Time.deltaTime / TrueLength.Blend);
            TrueLength.Apply(Cigarette, _squashed != null ? _squashed : transform, _cigaretteScale, _lips);
            if (SmokerPlugin.DebugLog.Value)
            {
                var cm = TrueLength.DrawnCm(Cigarette);
                _drawnMin = Mathf.Min(_drawnMin, cm);
                _drawnMax = Mathf.Max(_drawnMax, cm);
            }

            TrueLength.Remember(Cigarette, Head);
            TrackVelocity();
            Burn();
            Smoke();
            if (SmokerPlugin.DebugLog.Value)
            {
                WatchJumps();
            }
        }

        private CigaretteBurn _burn;
        private float _burnAt = -1f;

        // the true-length correction (TrueLength): the squashed hands transform, the template's scale, and the anchor
        // blend (0 the grip stays put, 1 the tip: the cigarette alone in the lips, from the clips' SmokerLips events)
        private Transform _squashed;
        private Vector3 _cigaretteScale = Vector3.one;
        private float _lips, _lipsTarget;
        private float _drawnMin = float.MaxValue, _drawnMax;

        /// <summary>Clip event: the cigarette is left alone in the lips (1) or a hand has it again (0).</summary>
        public void SmokerLips(int inLips)
        {
            if (PlayingDiscard())
            {
                // let go, not at the lips: the grip stays the anchor (easing to the tip's would slide it along as it flies)
                _inAir = inLips != 0 && !_released;
                return;
            }

            _lipsTarget = inLips != 0 ? 1f : 0f;
        }

        // --- experimental armed smoking (ArmedSmoke) ----------------------------------------------------------------
        private bool _handedOff, _handoffPassed;
        private float _armedSeconds = -1f;
        private Transform _emberPart;
        private readonly List<Renderer> _hiddenForArmed = new List<Renderer>();
        private const float LowerClip = 0.6f;        // smoker_lower's length (clip s)

        /// <summary>How long an armed cigarette burns from the handoff.</summary>
        private float ArmedSeconds() => _armedSeconds > 0f ? _armedSeconds : _armedSeconds = ReadArmedSeconds();

        private float ReadArmedSeconds()
        {
            // the length this cigarette would have had (UseTime covers the F12 setting, the pack's own time when that is 0 and
            // the variant's burn rate; SmokeDurationPatch shortens it only while the use starts)
            var food = Controller != null ? Controller.Item as FoodDrink : null;
            var n = food?.FoodDrinkComponent != null ? food.FoodDrinkComponent.MaxResource : 0f;
            var effects = food?.HealthEffectsComponent;
            var seconds = effects != null && n > 0f ? effects.UseTime / n : 0f;
            return seconds > 0f ? seconds : 30f;
        }

        /// <summary>Clip event in every light-up, 0.1 s after the flame goes out while the cigarette is alone in the lips
        /// (build.py). Ordinary smokes ignore it. Armed: the cigarette goes to ArmedSmoke, the hands lower and the use
        /// ends naturally right after, so the game applies the cigarette once and draws the weapon back.</summary>
        public void SmokerHandoff()
        {
            _handoffPassed = true;
            if (!Armed || _handedOff || _ending || !isActiveAndEnabled || Cigarette == null || _burn == null || Owner == null || _lipsTarget < 0.5f)
            {
                return;
            }

            if (_cancel != CancelStep.None)
            {
                return;
            }

            var med = UseEffect();
            if (med == null || med.State != EEffectState.Started)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: armed: the use isn't running yet ({(med != null ? med.State.ToString() : "no effect")}): smoking normally");
                return;
            }

            var seconds = ArmedSeconds();
            if (!ArmedSmoke.Start(Owner, Cigarette, _burn, Head, ParticleTemplate, seconds, Grip))
            {
                return;
            }

            _handedOff = true;
            _released = true;           // no tip smoke from the hidden one
            _smoke?.Break();
            _hiddenForArmed.Clear();
            foreach (var r in Cigarette.GetComponentsInChildren<Renderer>(true))
            {
                if (r.enabled)
                {
                    r.enabled = false;
                    _hiddenForArmed.Add(r);
                }
            }

            var lower = LowerClip / Mathf.Max(_speed, 0.1f) + MidSegmentBlend + 0.15f;
            EndUseIn(med, lower);
            Cancel(AbortLightState, "armed smoking: the cigarette stays in the lips, the weapon comes back");
        }

        /// <summary>Ends the running use naturally in `seconds` (MedEffect.AddWorkTime from now: not an interruption, so the
        /// residue applies the cigarette's effects once). The energy and hydration not yet given are folded into the
        /// shorter rest, so the totals stay the item's.</summary>
        private static void EndUseIn(ActiveHealthController.MedEffect med, float seconds)
        {
            var t = med.StateCurrentTime;
            var old = med.WorkStateTime;
            var wt = t + seconds;
            if (old > wt && old > 0f && seconds > 0f)
            {
                var due = Mathf.Clamp01(1f - t / old) * wt / seconds;
                med._energyPoints *= due;
                med._hydrationPoints *= due;
            }

            med.AddWorkTime(seconds, true);
            SmokerPlugin.Log.LogInfo($"Smoker: armed: the use ends in {seconds:0.00}s (was {old - t:0.00}s)");
        }

        private ActiveHealthController.MedEffect UseEffect()
        {
            var health = Owner != null ? Owner.ActiveHealthController : null;
            var item = Controller != null ? Controller.Item : null;
            if (health == null || item == null)
            {
                return null;
            }

            foreach (var effect in health.Effects)
            {
                if (effect is ActiveHealthController.MedEffect med && ReferenceEquals(med.MedItem, item))
                {
                    return med;
                }
            }

            return null;
        }

        private void ShowArmedHidden()
        {
            foreach (var r in _hiddenForArmed)
            {
                if (r != null)
                {
                    r.enabled = true;
                }
            }

            _hiddenForArmed.Clear();
        }

        /// <summary>The ancestor of the cigarette that carries the game's FOV squash (a non-uniform local scale): the
        /// first-person hands prefab. Null when nothing is squashed (FOV 50).</summary>
        private Transform FindSquashed()
        {
            for (var t = Cigarette != null ? Cigarette.parent : null; t != null; t = t.parent)
            {
                var s = t.localScale;
                if (Mathf.Abs(s.x - s.y) > 1e-4f || Mathf.Abs(s.x - s.z) > 1e-4f)
                {
                    return t;
                }
            }

            return null;
        }

        private void Burn()
        {
            // (handed over: the burn is the armed copy's. Going on here put the hidden one's char and ash back on screen, a second
            // set beside the copy, and burned it down too)
            if (_burn == null || _handedOff)
            {
                _lit = false;
                return;
            }

            var now = Time.time;
            var dt = _burnAt >= 0f ? Mathf.Clamp(now - _burnAt, 0f, 0.1f) : 0f;
            _burnAt = now;
            if (_emberPart == null)
            {
                _emberPart = Cigarette.Find("Ember");
            }

            var ember = _emberPart;
            var lit = ember != null && ember.gameObject.activeInHierarchy;
            var atLips = Head != null && Vector3.Distance(Cigarette.position, Head.TransformPoint(DefaultMouth)) < 0.05f;
            var drawing = LightingPuffs(now, lit, atLips);
            if (_wasDrawing && !drawing)
            {
                _drawEndedAt = now;
            }

            _wasDrawing = drawing;
            SmokeAudio.Drawing(lit && drawing && !_released, Head, DefaultMouth, _puffPhase == PuffPhase.Drawing ? 0.75f : 1f);
            _lit = lit;
            // burn down to the butt by the release: the discard starts Lead() before the use ends and lets go
            // DiscardReleaseClip into it
            var left = SecondsLeft();
            var toRelease = left - (DiscardLeadClip - DiscardReleaseClip) / _speed;
            if (Armed && !_handoffPassed && left > 0f)
            {
                // the use is cut short at the handoff, the cigarette isn't: budgeted over the use, it left the light-up 41%
                // burnt (2026-11-28 raid)
                toRelease = Mathf.Max(8f, ArmedSeconds());
            }

            _burn.Update(dt, lit, drawing, left > 0f ? Mathf.Max(toRelease, 0.2f) : 0f, _cigaretteVelocity, _puffPhase == PuffPhase.Drawing);
        }

        private bool _lit;

        // the lighting draws (Joel's brief, point 3): while the flame is at the tip the PMC takes a few small draws to get
        // it going. They start when the ember first shows (the flame has reached the tobacco) and are the only times the
        // cigarette counts as drawn on during the light-up (before, sitting in the lips the whole time, it drew from the
        // ember to the hand taking it: full glow throughout). Small mouth puffs after a draw when the next is far enough
        // off, and after the last; none during a draw, and no tip smoke before the ember (CigaretteSmoke follows _lit).
        private enum PuffPhase { Waiting, Drawing, Resting, Done }
        private PuffPhase _puffPhase;
        private float _puffAt;
        private float[] _puffs;            // (start, end) pairs, seconds from the ember
        private int _puffBreaths;          // draws already followed up (mouth puff or not)
        private static int _lastPuffs = -1;

        private static readonly float[][] PuffPatterns =
        {
            // (2026-11-28, "make lighting puffs noticeable": deliberate draws with room to let each one out between)
            new[] { 0.05f, 0.45f, 0.95f, 1.40f },               // two draws
            new[] { 0.05f, 0.35f, 0.75f, 1.35f },               // a short one, then a longer pull
            new[] { 0.05f, 0.32f, 0.66f, 0.93f, 1.27f, 1.60f }, // three quick ones
        };

        private void ResetPuffs()
        {
            _puffPhase = PuffPhase.Waiting;
            _puffs = null;
            _puffBreaths = 0;
        }

        /// <summary>Whether the cigarette is being drawn on now. Outside the light-up: whenever it is at the lips.</summary>
        private bool LightingPuffs(float now, bool lit, bool atLips)
        {
            switch (_puffPhase)
            {
                case PuffPhase.Waiting:
                {
                    if (!lit)
                    {
                        return false;           // in the lips waiting for the flame: nothing burns or glows yet
                    }

                    if (!atLips || SmokerPlugin.ForcePuffs.Value == PuffChoice.Off)
                    {
                        _puffPhase = PuffPhase.Done;
                        return atLips;
                    }

                    var forced = (int)SmokerPlugin.ForcePuffs.Value - 1;
                    var pick = forced >= 0 && forced < PuffPatterns.Length ? forced : UnityEngine.Random.Range(0, PuffPatterns.Length);
                    if (forced < 0 && pick == _lastPuffs)
                    {
                        pick = (pick + 1 + UnityEngine.Random.Range(0, PuffPatterns.Length - 1)) % PuffPatterns.Length;
                    }

                    _lastPuffs = pick;
                    _puffs = PuffFit.Fit(PuffPatterns[pick], PuffWindow());
                    _puffAt = now;
                    _puffPhase = PuffPhase.Drawing;
                    if (SmokerPlugin.DebugLog.Value)
                    {
                        SmokerPlugin.Log.LogInfo($"Smoker: lighting puffs {(PuffChoice)(pick + 1)}");
                    }

                    return PuffDraw(now, atLips);
                }
                case PuffPhase.Drawing:
                    return PuffDraw(now, atLips);
                case PuffPhase.Resting:
                    if (!atLips)
                    {
                        _puffPhase = PuffPhase.Done;   // the hand has taken it: normal from here
                    }

                    return false;                      // lit, resting in the lips until the hand takes it
                default:
                    return atLips;
            }
        }

        /// <summary>Real seconds until the light-up takes the cigarette from the lips (armed: hands it over), from the clip's own
        /// events; plenty when the clip can't be read.</summary>
        private float PuffWindow()
        {
            const float plenty = 10f;
            if (_animator == null)
            {
                return plenty;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            _animator.GetCurrentAnimatorClipInfo(HandsLayer, ClipInfo);
            var clip = ClipInfo.Count > 0 ? ClipInfo[0].clip : null;
            var speed = Mathf.Abs(state.speed * state.speedMultiplier * _animator.speed);
            if (state.fullPathHash != LightState || clip == null || speed < 0.05f)
            {
                return plenty;
            }

            var t = Mathf.Clamp01(state.normalizedTime) * clip.length;
            var end = float.MaxValue;
            foreach (var e in clip.events)
            {
                var ends = e.functionName == nameof(SmokerLips) && e.intParameter == 0 || Armed && e.functionName == nameof(SmokerHandoff);
                if (ends && e.time > t)
                {
                    end = Mathf.Min(end, e.time);
                }
            }

            return end < float.MaxValue ? (end - t) / speed : plenty;
        }

        private bool PuffDraw(float now, bool atLips)
        {
            if (!atLips)
            {
                _puffPhase = PuffPhase.Done;           // taken from the lips early (a cancel)
                return false;
            }

            var t = now - _puffAt;
            var drawing = false;
            for (var i = 0; i + 1 < _puffs.Length; i += 2)
            {
                if (t >= _puffs[i] && t < _puffs[i + 1])
                {
                    drawing = true;
                    if (!_wasDrawing)
                    {
                        _exhaleFx?.Hush();
                    }
                }

                if (i / 2 == _puffBreaths && t >= _puffs[i + 1] + 0.06f)
                {
                    _puffBreaths++;
                    var last = i + 2 >= _puffs.Length;
                    var gap = last ? float.MaxValue : _puffs[i + 2] - _puffs[i + 1];
                    if (gap >= 0.3f && _exhaleFx != null && Head != null)
                    {
                        _exhaleFx.Breathe(Head, DefaultMouth, last ? 0.75f : 0.45f);
                    }
                }
            }

            if (t >= _puffs[_puffs.Length - 1] + 0.1f)
            {
                _puffPhase = PuffPhase.Resting;
            }

            return drawing;
        }

        /// <summary>Tip smoke, from where the tip is drawn this frame (the burning end as it shortens): a thin continuous
        /// strand; none while drawing on it (the smoke goes into the mouth: the strand breaks there), a little thicker
        /// for a moment after.</summary>
        private void Smoke()
        {
            if (_smoke == null || _burn == null)
            {
                return;
            }

            if (!_lit || _released || !Cigarette.gameObject.activeInHierarchy || _wasDrawing)
            {
                _smoke.Break();
                return;
            }

            var since = Time.time - _drawEndedAt;
            var rate = since < 1.2f ? 52f : 40f;
            // just caught: the tip smokes harder between the lighting draws and for a moment after them
            var density = _puffPhase == PuffPhase.Drawing || _puffPhase == PuffPhase.Resting ? 1.8f : since < 1.2f ? 1.3f : 1f;
            _smoke.Feed(Cigarette.TransformPoint(_burn.TipLocal), _cigaretteVelocity, Time.deltaTime, rate, density);
        }

        // Debug: any palm move of more than 4 cm in one rendered frame, with the clip state. Measured twice: in the camera's
        // frame (what is seen) and in the hands rig's own (what the animation did). A quick turn of the view against the
        // hands moves the first and not the second: the two on-screen "jumps" of the 2026-11-27 raid kept the palm's distance
        // from the eye to within 1 mm (SurvL) and 9 mm (cupped) where the clip holds the hand still.
        private Vector3 _lastPalm, _lastRigPalm;
        private bool _palmKnown;

        private void WatchJumps()
        {
            if (RightHand == null || Head == null || _animator == null)
            {
                return;
            }

            var p = Head.InverseTransformPoint(RightHand.position);
            var rig = transform.InverseTransformPoint(RightHand.position);
            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            _animator.GetCurrentAnimatorClipInfo(HandsLayer, ClipInfo);
            var clip = $"{(ClipInfo.Count > 0 ? ClipInfo[0].clip.name : "none")} at {state.normalizedTime:0.00}";
            // where the hand is on screen (viewport x, y in 0..1 and z > 0 is in view): a jump between two off-screen
            // poses (the weapon put away, the light-up's entry pose low out of view) is never seen
            var view = Camera.main;
            var vp = view != null ? view.WorldToViewportPoint(RightHand.position) : new Vector3(-1f, -1f, -1f);
            var seen = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
            if (_palmKnown && (p - _lastPalm).magnitude > 0.04f && Time.deltaTime < 0.05f)
            {
                _animator.GetNextAnimatorClipInfo(HandsLayer, NextClipInfo);
                var own = (rig - _lastRigPalm).magnitude * 100f;
                SmokerPlugin.Log.LogInfo($"Smoker: right hand jumped {(p - _lastPalm).magnitude * 100f:0.0}cm in one frame " +
                                           $"({own:0.0}cm of it the hand's own move{(own < 1.5f ? ": the view turned against the hands" : "")}, " +
                                           $"distance from the eye {_lastPalm.magnitude * 100f:0.0} to {p.magnitude * 100f:0.0}cm); clip " +
                                           $"{clip}" +
                                           $"{(_animator.IsInTransition(HandsLayer) ? $" blending into {(NextClipInfo.Count > 0 ? NextClipInfo[0].clip.name : "?")}" : "")}, " +
                                           $"IK right " +
                                           $"{(Owner != null ? RightHandIk(Owner) : -1f):0.00} left {(Owner != null ? LeftHandIk(Owner) : -1f):0.00}; " +
                                           $"layer weights {LayerWeights()}; dt {Time.deltaTime * 1000f:0}ms; " +
                                           $"from {Cm3(_lastPalm)} ({_lastClip}, {(_lastSeen ? "ON SCREEN" : "off screen")} {_lastVp.x:0.00},{_lastVp.y:0.00}) " +
                                           $"to {Cm3(p)} ({(seen ? "ON SCREEN" : "off screen")} {vp.x:0.00},{vp.y:0.00}) in the head's frame");
            }

            _lastPalm = p;
            _lastRigPalm = rig;
            _lastClip = clip;
            _lastVp = vp;
            _lastSeen = seen;
            _palmKnown = true;
        }

        private string _lastClip = "";
        private Vector3 _lastVp;
        private bool _lastSeen;

        private static string Cm3(Vector3 v) => $"({v.x * 100f:0.0}, {v.y * 100f:0.0}, {v.z * 100f:0.0})cm";

        private string LayerWeights()
        {
            var parts = new List<string>();
            for (var i = 0; i < _animator.layerCount; i++)
            {
                parts.Add($"{_animator.GetLayerWeight(i):0.00}");
            }

            return string.Join("/", parts);
        }

        // the cigarette's middle over the last frames (world), for the release: velocity and spin over the last two
        // frames, unsmoothed (pass 4 lerped half a frame's velocity in each frame, which lagged the snap)
        private readonly Vector3[] _trackPos = new Vector3[3];
        private readonly Quaternion[] _trackRot = new Quaternion[3];
        private readonly float[] _trackAt = { -1f, -1f, -1f };
        private Vector3 _cigaretteVelocity;
        private Vector3 _cigaretteSpin;

        private void TrackVelocity()
        {
            var now = Time.time;
            if (_trackAt[0] >= 0f && now - _trackAt[0] < 1e-4f)
            {
                return;
            }

            for (var i = 2; i > 0; i--)
            {
                _trackPos[i] = _trackPos[i - 1];
                _trackRot[i] = _trackRot[i - 1];
                _trackAt[i] = _trackAt[i - 1];
            }

            _trackPos[0] = Cigarette.TransformPoint(new Vector3(0f, 0f, ThrownCigarette.FlightPivot));
            _trackRot[0] = TrueLength.Live(Cigarette);
            _trackAt[0] = now;
            var k = _trackAt[2] >= 0f ? 2 : _trackAt[1] >= 0f ? 1 : 0;
            if (k == 0 || now - _trackAt[k] > 0.2f)
            {
                _cigaretteVelocity = Vector3.zero;
                _cigaretteSpin = Vector3.zero;
                return;
            }

            var dt = now - _trackAt[k];
            _cigaretteVelocity = (_trackPos[0] - _trackPos[k]) / dt;
            if (_inAir)
            {
                // the average over the window is the speed at its middle: the fall since then is added
                _cigaretteVelocity += Physics.gravity * (dt * 0.5f);
            }

            (_trackRot[0] * Quaternion.Inverse(_trackRot[k])).ToAngleAxis(out var angle, out var axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }

            _cigaretteSpin = float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle / dt);
        }

        /// <summary>Clip event in the discard clips, a few frames after the fingers open: the clip has carried the
        /// cigarette in the air on its own launch until here, and hides it now; the thrown copy goes on from the speed and
        /// spin measured over those frames. kind: 0 flick, 1 drop, 2 side toss.</summary>
        public void SmokerRelease(int kind)
        {
            if (_released || Cigarette == null)
            {
                return;
            }

            _released = true;
            if (_cancel != CancelStep.None)
            {
                KeepOut();              // (a clip event: this frame's curves have just put the ember back on)
            }

            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: released the cigarette ({(DiscardVariant)(kind + 1)}): {_burn?.Describe() ?? "?"}; " +
                                           $"tip moving {_cigaretteVelocity.magnitude:0.00} m/s, turning {_cigaretteSpin.magnitude:0} deg/s");
            }

            ThrownCigarette.Throw(Cigarette, _cigaretteVelocity, _cigaretteSpin, kind, _burn?.TipLocal ?? new Vector3(0f, 0f, CigaretteBurn.PaperEnd),
                CigaretteLook.SmokeMaterial(ParticleTemplate), _handsGone ? 0f : Time.deltaTime);
            _smoke?.Break();
        }

        private bool _released;

        // the discard clip has let go of the cigarette (its SmokerLips event) and hasn't handed it over yet (SmokerRelease)
        private bool _inAir, _handsGone;

        /// <summary>The hands went away (weapon drawn, death, a pooled prefab) during the few frames a discard clip carries
        /// the cigarette through the air itself: it would have vanished in mid-flight. It goes on as the thrown copy.</summary>
        private void FinishFlight()
        {
            if (_inAir && !_released && Cigarette != null && Comfort.Common.Singleton<EFT.GameWorld>.Instantiated)
            {
                _handsGone = true;
                SmokerRelease(0);
                _handsGone = false;
            }

            _inAir = false;
        }

        private bool PlayingDiscard()
        {
            if (_animator == null)
            {
                return false;
            }

            return _animator.GetCurrentAnimatorStateInfo(HandsLayer).fullPathHash == DiscardState ||
                   (_animator.IsInTransition(HandsLayer) && _animator.GetNextAnimatorStateInfo(HandsLayer).fullPathHash == DiscardState);
        }

        private void LookWithClip()
        {
            var container = View != null ? View.HandsContainer : null;
            if (!SmokerPlugin.LookDown.Value || Head == null || container == null || container.CameraAnimatedFP == null ||
                container.CameraAnimatedTP == null)
            {
                return;
            }

            var current = Head.localRotation;
            if (current == _looked)
            {
                return;
            }

            var share = Mathf.Clamp01(View.FarAimPlane);
            var clip = container.CameraAnimatedFP.localRotation * container.CameraAnimatedTP.localRotation;
            var applied = Quaternion.Lerp(CameraRest, clip, share);
            _looked = clip * Quaternion.Inverse(applied) * current;
            Head.localRotation = _looked;
            if (!_lookLogged && Quaternion.Angle(clip, applied) > 5f)
            {
                _lookLogged = true;
                SmokerPlugin.Log.LogInfo($"Smoker: added {Quaternion.Angle(clip, applied):0}deg of the clip's camera turn that the game " +
                                           $"left out (Head Bobbing {share:0.00})");
            }
        }

        private void LateUpdate()
        {
            if (!Smoking())
            {
                EndSmoke();
                return;
            }

            if (Golden)
            {
                _goldReflections.Tick(Cigarette);
            }

            if (_pendingMeasure != null)
            {
                if (_measuring != null)
                {
                    StopCoroutine(_measuring);
                }

                _measuring = StartCoroutine(_pendingMeasure);
                _pendingMeasure = null;
            }

            KeepSmoking();
            Hear();
            var bodyUp = transform.TransformVector(BodyUp).normalized;
            try
            {
                ApplyTools(bodyUp);
            }
            catch (Exception ex)
            {
                if (!_toolWarned)
                {
                    _toolWarned = true;
                    SmokerPlugin.Log.LogWarning($"Smoker: tool animation failed, its parts stay closed: {ex}");
                }

                ToolsAtRest();
            }
            if (Flame == null || !Flame.gameObject.activeInHierarchy)
            {
                _flameFx?.Tick(bodyUp);
                return;
            }

            if (_flameFx == null)
            {
                // no flame card (no particle shader): the bundle's cones, flickering as before
                var t = Time.time;
                Flame.localScale = Vector3.Scale(FlameScale, new Vector3(1f + 0.06f * Mathf.Sin(t * 29f + 2f),
                    1f + 0.12f * Mathf.Sin(t * 31f) + 0.07f * Mathf.Sin(t * 47f + 1f), 1f + 0.06f * Mathf.Sin(t * 23f)));
            }
            else
            {
                Flame.localScale = FlameScale;
            }

            // The flame burns straight up whatever the lighter's lean (the light-up leans the lighter toward the
            // tip so the thumb stays out of the view). "Up" is the body's up in the hands rig, the one the clip
            // was authored against, not world up: the whole rig pitches with the view, and a world-up flame would
            // slide off the tip when looking up or down. The mesh grows along its local +Z; it is turned from
            // the prefab's rotation every frame, never from last frame's.
            if (Lighter != null)
            {
                var axis = Lighter.rotation * (FlameRotation * Vector3.forward);
                Flame.rotation = Quaternion.FromToRotation(axis, bodyUp) * Lighter.rotation * FlameRotation;
            }

            _flameFx?.Tick(bodyUp);
        }

        private static bool _toolWarned;

        /// <summary>While the light-up plays: its timeline poses the tool's moving parts and the match (in the right hand
        /// at the clip's grip: shown, lit, charring, dropped). Any other time everything is closed, and a match still in
        /// the hand (a cancel) is dropped where it is: nothing stays lit.</summary>
        private void ApplyTools(Vector3 bodyUp)
        {
            if (_animator == null)
            {
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            AnimationClip clip = null;
            if (state.fullPathHash == LightState)
            {
                _animator.GetCurrentAnimatorClipInfo(HandsLayer, ClipInfo);
                clip = ClipInfo.Count > 0 ? ClipInfo[0].clip : null;
            }

            if (clip == null || _ending)
            {
                ToolsAtRest();
                TickMatch(bodyUp);
                return;
            }

            if (!ReferenceEquals(_timelineOf, clip))     // (clip.name makes a new string every call)
            {
                _timelineOf = clip;
                _timeline = ToolTimeline.For(clip);
                _timelineClip = clip.name;
                _handleAt = HandleTime(clip);
            }

            if (_timeline == null)
            {
                ToolsAtRest();
                TickMatch(bodyUp);
                return;
            }

            var t = Mathf.Clamp01(state.normalizedTime) * clip.length;
            var rig = ToolRig;
            if (rig != null)
            {
                rig.SetLid(_timeline.At("Lid.ry", t));
                if (rig.Game)
                {
                    rig.SetCap(_timeline.At("Cap.ry", t));          // the flip cap about its hinge
                }
                else if (rig.Cap != null)
                {
                    rig.SetScrewCap(_timeline.At("Cap.tx", t), _timeline.At("Cap.tz", t), _timeline.At("Cap.ry", t), _timeline.At("Cap.rz", t));
                }

                rig.SetTray(_timeline.At("Tray.tx", t));
                rig.SetSlot(_timeline.At("Slot.vis", t, 1f) > 0.5f, _timeline.At("Slot.tx", t), _timeline.At("Slot.ty", t),
                    _timeline.At("Slot.rz", t));
                rig.SetFlap(_timeline.At("Flap.rx", t));
                // the wheel rolls under the thumb as the clip moves it (its Wheel.ry channel); FlameFx only throws sparks
                var wheelDriven = _timeline.Has("Wheel.ry");
                if (wheelDriven)
                {
                    rig.SetWheel(_timeline.At("Wheel.ry", t));
                }

                if (_flameFx != null)
                {
                    _flameFx.WheelDriven = wheelDriven;
                }

                _partsMoved = true;
            }

            if (_match != null && _timeline.HasMatch)
            {
                if (_timeline.HasGrip)
                {
                    _timeline.MatchOffset(t, out var mp, out var mr);
                    _match.SetLocalPositionAndRotation(mp, mr);
                }

                if (!_matchDropped && _timeline.Drop >= 0f && t >= _timeline.Drop)
                {
                    DropMatch("its time in the clip");
                }

                var shown = !_matchDropped && _timeline.At("Match.vis", t) > 0.5f;
                if (_match.gameObject.activeSelf != shown)
                {
                    _match.gameObject.SetActive(shown);
                }

                SetMatchLit(shown && _timeline.At("Match.lit", t) > 0.5f);
                ToolLook.Char(_match, _timeline.At("Match.spent", t), _matchBlock);
            }

            TickMatch(bodyUp);
            LogFlameAtTip();
        }

        private float _flameSince = -1f;
        private bool _flameLogged, _closestLogged;
        private float _closest = float.MaxValue;
        private string _closestText;

        /// <summary>Diagnostics: where a flame's root (the match's, else the lighter's) is against the cigarette's tip:
        /// once 0.6 s after it is lit (2026-11-24: in game the match did not seem to light the tip), and, when it goes
        /// out, the closest it came while lit (the 0.6 s sample can land while the flame is still travelling to the tip:
        /// the clips put the tip ~2 cm above the wick, in the upper flame, on purpose).</summary>
        private void LogFlameAtTip()
        {
            if (!SmokerPlugin.DebugLog.Value || Cigarette == null)
            {
                return;
            }

            var mflame = _match != null && _matchLit ? _match.Find("Flame") : null;
            var flame = mflame != null ? mflame : (Flame != null && Flame.gameObject.activeInHierarchy ? Flame : null);
            if (flame == null)
            {
                if (_flameSince >= 0f && !_closestLogged && _closestText != null)
                {
                    _closestLogged = true;
                    SmokerPlugin.Log.LogInfo($"Smoker: closest the flame came while lit: {_closestText}");
                }

                _flameSince = -1f;
                return;
            }

            if (_flameSince < 0f)
            {
                _flameSince = Time.time;
            }

            var tip = Cigarette.TransformPoint(new Vector3(0f, 0f, 0.0825f));
            var local = Cigarette.InverseTransformPoint(flame.position) - new Vector3(0f, 0f, 0.0825f);
            var up = transform.TransformVector(BodyUp).normalized;
            var d = flame.position - tip;
            string Describe() => $"root {d.magnitude * 100f:0.0}cm from the tip " +
                                 $"({Vector3.Dot(d, up) * 100f:0.0}cm along body-up, {Vector3.ProjectOnPlane(d, up).magnitude * 100f:0.0}cm sideways); " +
                                 $"in the cigarette's frame past the tip ({local.x * 100f:0.0}, {local.y * 100f:0.0}, {local.z * 100f:0.0})cm; clip {_timelineClip}";
            if (d.magnitude < _closest)
            {
                _closest = d.magnitude;
                _closestText = $"{Describe()}, {Time.time - _flameSince:0.00} s after lighting";
            }

            if (_flameLogged || Time.time - _flameSince < 0.6f)
            {
                return;
            }

            _flameLogged = true;
            SmokerPlugin.Log.LogInfo($"Smoker: {(mflame != null ? "match" : "lighter")} flame 0.6 s after lighting: {Describe()}");
        }

        private void SetMatchLit(bool lit)
        {
            var flame = _match != null ? _match.Find("Flame") : null;
            if (flame != null && flame.gameObject.activeSelf != lit)
            {
                flame.gameObject.SetActive(lit);
            }

            if (_matchLit && !lit)
            {
                _matchSmokeUntil = Time.time + 1.6f;      // a wisp off the head once it's out
            }

            _matchLit = lit;
        }

        /// <summary>The match's flame burns upright (the body's up, as the lighter's does) and flickers; a thin wisp rises
        /// from the head for a moment after it goes out.</summary>
        private void TickMatch(Vector3 bodyUp)
        {
            if (_match == null)
            {
                return;
            }

            var flame = _match.Find("Flame");
            var head = flame != null ? flame.position : _match.position;
            var dt = Time.deltaTime;
            if (_matchLastKnown && dt > 0f)
            {
                _matchVelocity = (head - _matchLast) / dt;
            }

            _matchLast = head;
            _matchLastKnown = _match.gameObject.activeInHierarchy;
            if (flame != null && flame.gameObject.activeInHierarchy)
            {
                flame.rotation = Quaternion.LookRotation(bodyUp, Vector3.ProjectOnPlane(_match.up, bodyUp).sqrMagnitude > 1e-6f ? _match.up : _match.right);
            }

            _matchFx?.Tick(bodyUp);
            if (Time.time < _matchSmokeUntil && _match.gameObject.activeInHierarchy)
            {
                if (_matchSmoke == null || !_matchSmoke.Alive)
                {
                    _matchSmoke = CigaretteSmoke.Create("SmokerMatchSmoke", CigaretteLook.SmokeMaterial(ParticleTemplate));
                }

                var left = (_matchSmokeUntil - Time.time) / 1.6f;
                _matchSmoke?.Feed(head, _matchVelocity, dt, 40f * left, 0.9f * left);
            }
            else
            {
                _matchSmoke?.Break();
            }
        }

        /// <summary>The match leaves the fingers where it is (with the hand's velocity): spent, or for a storm match (or a
        /// cancel mid-light) still burning, which it does for a few seconds on the ground.</summary>
        private void DropMatch(string why)
        {
            if (_match == null || _matchDropped)
            {
                return;
            }

            _matchDropped = true;
            var burning = _matchLit;
            if (_match.gameObject.activeInHierarchy)
            {
                FallingMatch.Drop(_match, _matchVelocity, burning, Tool == Tool.HuntingMatches ? 5f : 2.5f,
                    Tool == Tool.HuntingMatches ? FlameKind.Storm : FlameKind.Match);
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: dropped the match ({why}; {(burning ? "still burning" : "out")})");
                }
            }

            SetMatchLit(false);
            _match.gameObject.SetActive(false);
        }

        private void ToolsAtRest()
        {
            if (_partsMoved)
            {
                ToolRig?.Rest();
                _partsMoved = false;
            }

            if (_match != null && _match.gameObject.activeSelf)
            {
                DropMatch("the light-up was left");
            }
        }

        private void HideMatches()
        {
            if (RightMarker == null)
            {
                return;
            }

            foreach (var name in new[] { "SmokerMatch", "SmokerMatchHunt" })
            {
                var m = RightMarker.Find(name);
                if (m != null)
                {
                    m.Find("Flame")?.gameObject.SetActive(false);
                    m.gameObject.SetActive(false);
                }
            }
        }

        public void RememberPack(IEnumerable<Transform> bones)
        {
            if (_pack.Count > 0)
            {
                return;
            }

            foreach (var bone in bones)
            {
                if (bone != null)
                {
                    _pack.Add((bone, bone.localPosition, bone.localRotation, bone.localScale));
                }
            }
        }

        public void RestorePack()
        {
            foreach (var (bone, position, rotation, scale) in _pack)
            {
                if (bone != null)
                {
                    bone.localPosition = position;
                    bone.localRotation = rotation;
                    bone.localScale = scale;
                }
            }
        }

        public void Measure(Player player, Transform cigarette, Transform lighter, Transform rightMarker, Transform leftMarker)
        {
            _pendingMeasure = SmokerPlugin.DebugLog.Value && player != null && player.PlayerBones != null
                ? MeasureLater(player, cigarette, lighter, rightMarker, leftMarker)
                : null;
        }

        private IEnumerator _pendingMeasure;
        private Coroutine _measuring;

        private IEnumerator MeasureLater(Player player, Transform cigarette, Transform lighter, Transform rightMarker, Transform leftMarker)
        {
            var started = Time.time;
            foreach (var at in new[] { 1.5f, 6.5f })
            {
                while (Time.time - started < at)
                {
                    yield return null;
                }

                yield return new WaitForEndOfFrame();
                var right = player.PlayerBones.RightPalm;
                var left = player.PlayerBones.LeftPalm;
                string Cm(Transform a, Transform b) => a != null && b != null ? $"{Vector3.Distance(a.position, b.position) * 100f:0.0}cm" : "n/a";
                SmokerPlugin.Log.LogInfo($"Smoker: {at:0.0}s into the smoke: cigarette {(cigarette != null && cigarette.gameObject.activeInHierarchy ? "shown" : "hidden")} " +
                                           $"{Cm(cigarette, right)} from the right hand, lighter {(lighter != null && lighter.gameObject.activeInHierarchy ? "shown" : "hidden")} " +
                                           $"{Cm(lighter, left)} from the left hand; IK markers off the hands: right {Cm(rightMarker, right)}, left {Cm(leftMarker, left)}");

                var view = Camera.main;
                if (view != null)
                {
                    string OnScreen(Transform t)
                    {
                        if (t == null)
                        {
                            return "n/a";
                        }

                        var p = view.WorldToViewportPoint(t.position);
                        return $"({p.x:0.00}, {p.y:0.00}, {p.z:0.00})";
                    }

                    SmokerPlugin.Log.LogInfo($"Smoker:   camera transform +Z is {(Head != null ? Vector3.Angle(Head.forward, view.transform.forward) : -1f):0.0}deg off the view direction");
                    if (Flame != null && cigarette != null)
                    {
                        // the lit end and the flame's top, in the cigarette's and the flame's own frames
                        var tip = cigarette.TransformPoint(new Vector3(0f, 0f, 0.0825f));
                        var flameTop = Flame.TransformPoint(new Vector3(0f, 0f, 0.019f));
                        var tipView = view.WorldToViewportPoint(tip);
                        SmokerPlugin.Log.LogInfo($"Smoker:   light-up: flame {(Flame.gameObject.activeInHierarchy ? "on" : "off")}, flame root " +
                                                   $"{Vector3.Distance(Flame.position, tip) * 100f:0.0}cm and flame top {Vector3.Distance(flameTop, tip) * 100f:0.0}cm " +
                                                   $"from the tip; tip on screen ({tipView.x:0.00}, {tipView.y:0.00}); flame {Vector3.Angle(Flame.forward, transform.TransformVector(BodyUp)):0}deg off body-up");
                        // the ribbon FlameFx draws (2026-11-24: the light showed, the flame never did)
                        var ribbon = (Lighter != null ? Lighter.Find("SmokerFlameFx/FlameRibbon") : null) ?? Flame.Find("FlameRibbon");
                        var rr = ribbon != null ? ribbon.GetComponent<MeshRenderer>() : null;
                        var rmf = ribbon != null ? ribbon.GetComponent<MeshFilter>() : null;
                        var rm = rmf != null ? rmf.sharedMesh : null;
                        if (rr == null || rm == null)
                        {
                            var names = new List<string>();
                            foreach (var r in Flame.GetComponentsInChildren<Renderer>(true))
                            {
                                names.Add($"{r.name} {(r.enabled ? "on" : "off")}");
                            }

                            SmokerPlugin.Log.LogInfo($"Smoker:   flame ribbon: none (FlameFx {(_flameFx != null ? "attached" : "not attached")}); flame lossy scale {Flame.lossyScale}; renderers under the flame: {string.Join(", ", names)}");
                        }
                        else
                        {
                            var maxA = -1f;
                            foreach (var c in rm.colors)
                            {
                                maxA = Mathf.Max(maxA, c.a);
                            }

                            var b = rr.bounds;
                            var mat = rr.sharedMaterial;
                            var bView = view.WorldToViewportPoint(b.center);
                            SmokerPlugin.Log.LogInfo($"Smoker:   flame ribbon: renderer {(rr.enabled ? "on" : "off")}, object {(ribbon.gameObject.activeInHierarchy ? "active" : "inactive")}, " +
                                                       $"visible {rr.isVisible}, layer {ribbon.gameObject.layer} (camera mask has it: {(view.cullingMask & (1 << ribbon.gameObject.layer)) != 0}); " +
                                                       $"{rm.vertexCount} verts, bounds {b.size.x * 100f:0.00}x{b.size.y * 100f:0.00}x{b.size.z * 100f:0.00}cm, centre {Vector3.Distance(b.center, tip) * 100f:0.0}cm from the tip " +
                                                       $"on screen ({bView.x:0.00}, {bView.y:0.00}, {bView.z:0.00}); max vertex alpha {maxA:0.00}; flame lossy scale {Flame.lossyScale}; " +
                                                       $"material {(mat != null ? $"{mat.name} / {mat.shader.name} queue {mat.renderQueue} tex {(mat.mainTexture != null ? mat.mainTexture.name : "none")}" : "none")}");
                        }
                    }

                    SmokerPlugin.Log.LogInfo($"Smoker:   on screen: cigarette {OnScreen(cigarette)}, lighter {OnScreen(lighter)}, right hand {OnScreen(right)}, " +
                                               $"left hand {OnScreen(left)}; FOV {view.fieldOfView:0}, camera {(Head != null ? Head.InverseTransformPoint(view.transform.position) * 100f : Vector3.zero):F1}cm from Cam");
                }

                var animator = GetComponent<Animator>();
                if (animator != null && lighter != null && leftMarker != null && cigarette != null && rightMarker != null)
                {
                    var layers = new List<string>();
                    for (var i = 0; i < animator.layerCount; i++)
                    {
                        layers.Add($"{animator.GetLayerName(i)} {animator.GetLayerWeight(i):0.00}");
                    }

                    SmokerPlugin.Log.LogInfo($"Smoker:   real-hand placement moved the cigarette {Cm(cigarette, cigarette.parent)} and the lighter " +
                                               $"{Cm(lighter, lighter.parent)}; hands turned off their markers: right " +
                                               $"{(right != null ? Quaternion.Angle(right.rotation, rightMarker.rotation) : 0f):0.0}deg, left " +
                                               $"{(left != null ? Quaternion.Angle(left.rotation, leftMarker.rotation) : 0f):0.0}deg; view squash " +
                                               $"{(animator.transform.lossyScale.z / Mathf.Max(0.0001f, animator.transform.lossyScale.x)):0.00}");
                    // The game squashes the ribcage and the hands prefab along their own local Z by
                    // RibcageScaleCurrent (1 at FOV 50 .. 0.65 at FOV 75, FirstPersonStrategy). Props live under
                    // the hands prefab, the real palms under the ribcage: log both squash axes and the IK weights.
                    var ribcage = player.PlayerBones.Ribcage != null ? player.PlayerBones.Ribcage.Original : null;
                    var hierarchy = player.HandsController != null && player.HandsController.HandsHierarchy != null
                        ? player.HandsController.HandsHierarchy.Self
                        : null;
                    SmokerPlugin.Log.LogInfo($"Smoker:   squash {player.RibcageScaleCurrent:0.000}; ribcage scale " +
                                               $"{(ribcage != null ? ribcage.localScale.ToString("F3") : "n/a")}, hands prefab scale " +
                                               $"{(hierarchy != null ? hierarchy.localScale.ToString("F3") : "n/a")}, squash axes " +
                                               $"{(ribcage != null && hierarchy != null ? Vector3.Angle(ribcage.forward, hierarchy.forward) : -1f):0.0}deg apart; " +
                                               $"IK weight right {RightHandIk(player):0.00} left {LeftHandIk(player):0.00}; " +
                                               $"palm lossy scale right {(right != null ? right.lossyScale.ToString("F3") : "n/a")}, cigarette lossy scale " +
                                               $"{cigarette.lossyScale:F3}");
                    var clips = animator.GetCurrentAnimatorClipInfo(1);
                    SmokerPlugin.Log.LogInfo($"Smoker:   layers {string.Join(", ", layers)}; hands layer playing " +
                                               $"{(clips.Length > 0 ? clips[0].clip.name : "nothing")} at {animator.GetCurrentAnimatorStateInfo(1).normalizedTime:0.00}" +
                                               $"{(animator.IsInTransition(1) ? " (blending)" : "")}; lighter in the left marker's frame " +
                                               $"{leftMarker.InverseTransformPoint(lighter.position) * 100f:F1}cm (grip: (-10.5, -4.0, 3.5)), cigarette in the right " +
                                               $"marker's frame {rightMarker.InverseTransformPoint(cigarette.position) * 100f:F1}cm");
                }
            }
        }
    }
}
