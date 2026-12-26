using System;
using System.Collections;
using System.Collections.Generic;
using EFT;
using EFT.Animations;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    internal sealed partial class SmokeEvents : MonoBehaviour
    {
        public SmokeEvents(System.IntPtr pointer) : base(pointer) { }

        public Transform Lighter;
        public ParticleSystem Exhale;
        public Transform Flame;
        public Vector3 FlameScale = UMath.Vector3One;
        public Quaternion FlameRotation = UMath.QuaternionIdentity;

        // the camera's up at rest in the hands prefab's root frame, unsquashed (tools/clips: rig.dir_to_root((0, 1, 0)))
        internal static readonly Vector3 BodyUp = new Vector3 { x = 0.05279f, y = 0.95476f, z = 0.29266f };
        public Transform Cigarette;
        public Transform CigaretteTemplate;
        private int _uses;
        public Transform Head;
        public ProceduralWeaponAnimation View;

        private readonly ClipLook _look = new ClipLook();

        public Transform RightHand;
        public Transform RightMarker;

        public Player Owner;
        public Player.MedsController Controller;
        public WeaponPrefab Prefab;
        private readonly HandsClaim _claim = new HandsClaim();

        private int HandsLayer => HandsLayers.Of(_animator);      // (1.3.5: layer 0; 0.16.9: layer 1)
        /// <summary>This smoke's smoking library (one per grip: ClipLibrary.SmokeClips).</summary>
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
        private const float DiscardLeadClip = 1.76f;      // clip seconds into the discard (88% of 2.0) by which the use should end
        private const float DiscardReleaseClip = 0.6f;    // the discards let go at 0.53-0.6 s (style_classic.DISCARD_TIMES)
        private const float DiscardBlend = 0.2f;
        private const float CancelBlend = 0.3f;
        private const float SegmentMargin = 0.2f;         // real seconds spare after a segment before the discard is due
        private const float NaturalSlack = 0.6f;          // the use ending this close to its expected end is not a cancel
        private float _speed = 1.4f;              // the pace the smoke plays at (without the segment's tempo)
        private float _tempo = 1f, _tempo1, _tempo2;  // the current drag's or idle's own tempo (SegmentTempo) and the two before
        private float _appliedTempo = 1f;            // the tempo ApplyPace last put into Animator.speed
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
        // 1.3.5: the List overload would need an IL2CPP List<AnimatorClipInfo> the game may never have compiled; the array one is safe
        private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<AnimatorClipInfo> ClipInfo;
        private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<AnimatorClipInfo> NextClipInfo;

        /// <summary>The clip the hands show for one the controller plays (SPT 5: the snack's own plays in the controller,
        /// ours over it through VirtualOverride).</summary>
        private AnimationClip Shown(AnimationClip played) => VirtualOverride.ClipOf(_animator, played);
        internal static float RightHandIk(Player player) => player._firstPersonRightHand;
        internal static float LeftHandIk(Player player) => player._firstPersonLeftHand;

        private readonly BoneSnapshot _pack = new BoneSnapshot();

        // --- the ignition tool and the brand (HandsSetup.FirstPerson sets these before BeginSmoke) ------------------
        public Tool Tool = Tool.Disposable;
        public bool Golden;                 // the rare golden cigarette (Ignition.IsGolden), for this smoke
        public uint Seed;                   // this cigarette's own look (HandsSetup.SeedOf)
        public bool Armed;                  // experimental armed smoking planned for this smoke (ArmedSmoke)
        public ToolLook.Rig ToolRig;
        public Material OpaqueTemplate;
        private Tool _flameTool = (Tool)(-1);
        private bool _partsMoved;
        private ToolTimeline _timeline;
        private string _timelineClip;
        private AnimationClip _namedClip;                  // the clip _namedSmoke was worked out for, and for which library
        private string _namedFor;
        private bool _namedSmoke;
        private AnimationClip _timelineOf;

        /// <summary>Clip event: the thumb turns the wheel (a dud or not: the ignition is heard when the flame really comes, Hear).</summary>
        public void SmokerLighterClick()
        {
            SmokeAudio.Play(Tool == Tool.Disposable ? SmokeSound.Wheel : SmokeSound.MetalWheel, Lighter, true);
            _flameFx?.Strike(UMath.Normalized(transform.TransformVector(BodyUp)));
        }

        // --- the pack the cigarette comes out of (PackModel; pack.py's startup in every light-up places, shows and opens it) ---
        public PackModel Pack;

        // --- a cigar instead (CigarSmoke): its box in the left hand, its draws and breaths from the clips ----------------
        public CigarBoxModel Box;
        public SmokableProfile Kind = SmokableProfile.Cigarette;
        private bool _pull, _blow;

        private bool BoxShown => Box != null && Box.Root != null && Box.Root.gameObject.activeInHierarchy;
        private bool PackShown => Pack != null && Pack.Shown || BoxShown;

        /// <summary>Clip event (cigars): a draw begins (1) or ends (0). A cigar sits in the lips between draws, so being there isn't one.</summary>
        public void SmokerDraw(int on) => _pull = on != 0;

        /// <summary>Clip event (cigars): a mouthful let go at once (1 small, 2 fuller).</summary>
        public void SmokerPuff(int size)
        {
            if (isActiveAndEnabled && _exhaleFx != null && Head != null && _lit && !_ending)
            {
                Exhales++;
                _exhaleFx.Breathe(Head, DefaultMouth, size > 1 ? 0.75f : 0.45f, true);
            }
        }

        /// <summary>Clip event (cigars): blown on at the foot (1) and done (0): the coal flares to show whether it burns evenly.</summary>
        public void SmokerBlow(int on)
        {
            _blow = on != 0;
            if (_blow)
            {
                AtMouth(SmokeSound.CigBlow);
            }
            else
            {
                SmokeAudio.Fade(SmokeSound.CigBlow, 0.15f);
            }
        }

        /// <summary>Clip event (cigars): the cap is bitten off.</summary>
        public void SmokerCut()
        {
            CigarSmoke.Cut(Cigarette, true);
        }

        /// <summary>Clip event (cigars): 0 the cap spat out, 1 the lips let go of it (silent, as the bite: Joel, by ear), 2 the foot begins to toast.</summary>
        public void SmokerCigarSound(int kind)
        {
            if (kind == 2)
            {
                if (_lit && !_ending && !ResumeWaiting && Cigarette != null)
                {
                    SmokeAudio.Play(SmokeSound.Toast, Cigarette, true, 1f, -1f, new Vector3 { x = 0f, y = 0f, z = Kind.Length });
                }

                return;
            }

            if (kind == 0)
            {
                AtMouth(SmokeSound.Spit);
            }
        }

        private void AtMouth(SmokeSound kind)
        {
            if (isActiveAndEnabled && Head != null && !_ending && !ResumeWaiting)
            {
                SmokeAudio.Play(kind, Head, true, 1f, -1f, DefaultMouth);
            }
        }

        /// <summary>The box each frame, as TickPack does the pack: by the light-up's timeline, else its lid shuts and it goes.</summary>
        private void TickBox(ToolTimeline tl, float t, bool lighting)
        {
            var lid = Box.State.Lid;
            var shown = BoxShown;
            var moved = false;
            _whole = 1f;
            if (lighting && tl != null && tl.HasPackGrip && _packAway < 0f)
            {
                _cigOut = tl.At("Cig.out", t) > 0.5f;
                if (_cigOut)
                {
                    LeftPack();
                }

                Box.Root.SetLocalPositionAndRotation(tl.PackGripPosition, tl.PackGripRotation);
                shown = tl.At("Pack.vis", t) > 0.5f;
                lid = tl.At("PackLid.rx", t);
                _sincePull = t - tl.When("Cig.out");
                _whole = TrueLength.Whole(_sincePull);
                moved = Box.Since(_sincePull);          // (its neighbours give as it is taken: CigarGive)
            }
            else if (shown)
            {
                _packAway = _packAway < 0f ? Time.time : _packAway;
                lid = UMath.MoveTowards(lid, 0f, 360f * Time.deltaTime);
                if (_sincePull > 0f)
                {
                    moved = Box.Since(_sincePull += Time.deltaTime);
                }

                shown = Time.time - _packAway < 2.5f && !(lid <= 0f && Head != null && Vector3.Angle(Head.forward, UMath.Sub(Box.Root.position, Head.position)) > 55f);
            }

            if (Box.Root.gameObject.activeSelf != shown)
            {
                Box.Root.gameObject.SetActive(shown);
            }

            if (shown && (moved || !UMath.Approximately(lid, Box.State.Lid)))
            {
                Box.State.SetLid(lid);
                Box.Show();
            }
        }

        private bool _packBack;             // cancelled before the cigarette left the pack: it went back in, nothing is thrown
        private bool _cigOut;               // the cigarette has left the pack (the timeline's Cig.out)
        private float _sincePull;           // a cigar: since it was pulled from its box (s; negative before)
        private float _whole = 1f;          // a cigar's share of its true length: in its box it is drawn as the others there (TrueLength.InBox)
        private float _packAway = -1f;      // since when the pack is being put away outside the light-up's own timeline
        private bool _packTossed;           // the last cigarette's empty pack has left the hand (thrown or dropped): once per smoke
        private float _settle;              // the one to be taken: 1 resting as it lies in the pack (PackFill.Taken), 0 the clip's (Cig.settle)
        private Vector3 _packPos, _packVelocity;
        private float _packPosAt = -1f;

        private int _taps;                  // taps heard since the pack came out: the mouth start's first is the soft one

        /// <summary>Clip event: the pack handled (pack.py SOUND_*: 0 taken out, 1 lid opened, 2 cigarette drawn, 3 lid shut, 4 put
        /// away, 5 tapped on the other hand; a cigar box's 7 its lid at rest open). The cloth handling take for taking it out and putting it away; the lid and the taps
        /// their own (picked by Joel 2026-12-01). The draw has no recording and stays silent. The mouth start taps twice,
        /// "thump ... THUMP": its first plays softer; the pull's one clap is a full one.</summary>
        public void SmokerPackSound(int kind)
        {
            if (ResumeWaiting)
            {
                return;                 // (weapon down mid-smoke: the light-up's first frames play on under the blend, with no pack)
            }

            var at = Pack != null && Pack.Root != null ? Pack.Root : Box != null && Box.Root != null ? Box.Root : Lighter;
            if (Box != null)
            {
                BoxSound(kind, at);
                return;
            }

            switch (kind)
            {
                case 0:
                    _taps = 0;
                    SmokeAudio.Play(SmokeSound.Handle, at, true, 0.8f);
                    break;
                case 4:
                    SmokeAudio.Play(SmokeSound.Handle, at, true, 0.8f);
                    break;
                case 1:
                    SmokeAudio.Play(SmokeSound.PackOpen, at, true);
                    break;
                case 3:
                    SmokeAudio.Play(SmokeSound.PackClose, at, true);
                    break;
                case 5:
                    SmokeAudio.Play(SmokeSound.PackTap, at, true, TapLevel(_taps++, ClipLibrary.Pull));
                    break;
                case 6:
                    SmokeAudio.Play(SmokeSound.PackCrush, at, true);
                    break;
            }
        }

        /// <summary>The box taken out (0), a cigar drawn from it (2) and the box put away (4) are silent: Joel, by ear, 2026-12-25.</summary>
        private static void BoxSound(int kind, Transform at)
        {
            switch (kind)
            {
                case 1: SmokeAudio.Play(SmokeSound.BoxOpen, at, true); break;
                case 3: SmokeAudio.Play(SmokeSound.BoxClose, at, true); break;
                case 7: SmokeAudio.Play(SmokeSound.BoxRest, at, true); break;
            }
        }

        /// <summary>Clip event in the last cigarette's start, on the frame the hand lets go of the crumpled pack: the world copy takes
        /// over (PackModel.Toss), going on from the throw in its string (DiscardLaunch's form, of the pack's middle) with the body's own
        /// motion on top. Once per smoke, whatever repeats it.</summary>
        public void SmokerPackToss(AnimationEvent e) => TossPack(DiscardLaunch.Parse(e.stringParameter), "thrown");

        private void TossPack(DiscardLaunch launch, string how)
        {
            if (_packTossed || Pack == null || !Pack.Shown)
            {
                return;
            }

            _packTossed = true;
            var velocity = _packVelocity;
            var spin = UMath.Vector3Zero;
            if (launch != null && Head != null)
            {
                var pace = UMath.Clamp(_speed, 0.1f, 3f);
                var squash = UMath.Clamp(SquashNow(), 0.4f, 1.2f) / TrueLength.AuthoredSquash;
                var body = UMath.Add(_headVelocity, UMath.Cross(UMath.Mul(_headTurn, Mathf.Deg2Rad), UMath.Sub(Pack.Root.position, Head.position)));
                velocity = UMath.Add(Head.rotation * launch.Velocity(pace, squash, UMath.Vector3Zero), body);
                spin = UMath.Add(Head.rotation * launch.SpinAt(pace), _headTurn);
            }

            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: the empty pack {how}: {UMath.Magnitude(velocity):0.00} m/s, {UMath.Magnitude(spin):0} deg/s, crushed {Pack.Crush:0.00}" +
                                         (launch == null ? " (no launch in the clip: the pack's own measured speed)" : ""));
            }

            Pack.Toss(velocity, spin, _handsGone ? 0f : Time.deltaTime, Head);
        }

        /// <summary>Before the taps knock it up, the one to be taken lies as it really would in this pack (leaning into the room about
        /// it, alone in a corner when it is the last): the clip's pose of it moved by the change from the clip's rest to its own,
        /// faded out by the clip's Cig.settle as the taps pop it. Nothing touches it until after that. A bundle without the channel:
        /// straight up as before.</summary>
        private void Settle()
        {
            if (_settle <= 0f || _cigOut || Pack == null || !Pack.Shown || Cigarette == null)
            {
                return;
            }

            var root = Pack.Root;
            var clip = Pack.TakenClip;
            var now = PackFill.Between(Pack.TakenRest, clip, _settle);
            var turn = Quaternion.FromToRotation(root.TransformDirection(PackModel.V(clip.Axis)), root.TransformDirection(PackModel.V(now.Axis)));
            // (about its filter end: the cigarette's own origin)
            Cigarette.position = UMath.Add(            // (about its filter end: the cigarette's own origin)
            Cigarette.position, UMath.Sub(root.TransformPoint(PackModel.V(now.Filter)), root.TransformPoint(PackModel.V(clip.Filter))));
            Cigarette.rotation = turn * Cigarette.rotation;
        }

        /// <summary>The pack's own speed while the timeline moves it (a dropped pack goes on with it).</summary>
        private void TrackPack()
        {
            var now = Time.time;
            var p = Pack.Root.position;
            if (_packPosAt >= 0f && now - _packPosAt > 1e-4f && now - _packPosAt < 0.2f)
            {
                _packVelocity = UMath.ClampMagnitude(UMath.Div((UMath.Sub(p, _packPos)), (now - _packPosAt)), 4f);
            }
            else if (_packPosAt < 0f || now - _packPosAt >= 0.2f)
            {
                _packVelocity = UMath.Vector3Zero;
            }

            _packPos = p;
            _packPosAt = now;
        }

        /// <summary>How loud the n-th tap since the pack came out plays: the mouth start's first is the soft wind-up.</summary>
        internal static float TapLevel(int n, bool pull) => !pull && n == 0 ? 0.6f : 1f;

        /// <summary>The pack each frame: during the light-up as its timeline says; any other time (a cancel, the end) its lid
        /// closes and it is hidden once off screen (or after a moment).</summary>
        private void TickPack(ToolTimeline tl, float t, bool lighting)
        {
            if (Box != null && Box.Root != null)
            {
                TickBox(tl, t, lighting);
                return;
            }

            if (Pack == null || Pack.Root == null)
            {
                return;
            }

            _settle = 0f;
            if (lighting && tl != null && tl.HasPackGrip && _packAway < 0f)
            {
                _cigOut = tl.At("Cig.out", t) > 0.5f;
                if (_cigOut)
                {
                    LeftPack();
                }

                _settle = !_cigOut && tl.Has("Cig.settle") ? tl.At("Cig.settle", t) : 0f;
                if (_packTossed)
                {
                    return;         // (thrown: the timeline may still have it shown for a frame)
                }

                Pack.Place(tl.PackGripPosition, tl.PackGripRotation);
                var shown = tl.At("Pack.vis", t) > 0.5f;
                Pack.Show(shown);
                if (shown)
                {
                    Pack.SetLid(tl.At("PackLid.rx", t));
                    if (Pack.Crushable && tl.Has("Pack.crush"))
                    {
                        Pack.SetCrush(tl.At("Pack.crush", t));
                    }

                    TrackPack();
                }

                return;
            }

            if (!Pack.Shown)
            {
                return;
            }

            // the last cigarette is out and the light-up was cut short: the empty pack is let go of where it is, never put back
            // in a pocket (once: a pack already thrown isn't shown)
            if (Pack.Crushable && _cigOut && !_packTossed)
            {
                TossPack(null, "dropped (the light-up was cut short)");
                return;
            }

            if (_packAway < 0f)
            {
                _packAway = Time.time;
            }

            Pack.SetLid(UMath.MoveTowards(Pack.LidAngle, 0f, 360f * Time.deltaTime));
            var off = Head != null && Vector3.Angle(Head.forward, UMath.Sub(Pack.Root.position, Head.position)) > 55f;
            if (Time.time - _packAway > 2.5f || (off && Pack.LidAngle <= 0f))
            {
                Pack.Show(false);
            }
        }

        private bool _packLeft;             // PackRefund has been told the cigarette is out of the pack (this smoke)

        /// <summary>From here an interrupted use costs the cigarette (until now it went back in the pack: PackRefund).</summary>
        private void LeftPack()
        {
            if (!_packLeft)
            {
                _packLeft = true;
                PackRefund.Left(Controller != null ? Controller.Item : null);
            }
        }

        /// <summary>A cancel while the cigarette is still in the pack: it stays there (the spare in its slot, the hands' own
        /// cigarette hidden), the lid shuts and the hands lower the pack away. Nothing is thrown, and the pack keeps the cigarette
        /// (PackRefund).</summary>
        private void PutBack(string why)
        {
            _ending = true;
            _packBack = true;
            Pack?.PutBack(true);
            if (Box != null)
            {
                Box.State.FillAround(Box.State.Count + 1);          // (back in its place)
                Box.Show();
            }

            Douse();
            if (Cigarette != null)
            {
                Cigarette.gameObject.SetActive(false);
            }

            VirtualOverride.CrossFadeInFixedTime(_animator, AbortLightState, MidSegmentBlend, HandsLayer, 0f);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: put out before the cigarette left the pack ({why}): it stays in, the pack is put away");
            }
        }

        /// <summary>Clip event: the tools' mechanisms (ToolSounds kinds: lid open/close, cap off/on).</summary>
        public void SmokerToolSound(int kind)
        {
            switch (kind)
            {
                case ToolSounds.LidOpen: SmokeAudio.Play(SmokeSound.LidOpen, Lighter, true); break;
                case ToolSounds.LidClose: SmokeAudio.Play(SmokeSound.LidClose, Lighter, true); break;
                case ToolSounds.CapOff: SmokeAudio.Play(SmokeSound.CapOpen, Lighter, true); break;
                case ToolSounds.CapOn: SmokeAudio.Play(SmokeSound.CapClose, Lighter, true); break;
            }
        }

        /// <summary>F12 diagnostics, 0.4 s after the flame is lit: do the flame's lights reach the hands? What they are, and every
        /// renderer near the flame with its layer, shader and colour.</summary>
        private System.Collections.IEnumerator LogLight()
        {
            yield return new WaitForSeconds(0.4f);
            yield return new WaitForEndOfFrame();
            if (_flameFx == null || Flame == null || !Flame.gameObject.activeInHierarchy)
            {
                yield break;
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: flame at {Flame.position.ToString("0.000")}, {_flameFx.DescribeLights()}; camera {(Head != null ? Head.position.ToString("0.000") : "?")}");
            if (Owner == null)
            {
                yield break;
            }

            foreach (var r in Owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || !r.isVisible || r.bounds.SqrDistance(Flame.position) > 0.04f)
                {
                    continue;
                }

                var m = r.sharedMaterial;
                SmokerPlugin.Logger.LogInfo($"Smoker:   near it: {r.name} layer {r.gameObject.layer}, {(m != null ? m.shader.name : "no material")}, queue {(m != null ? m.renderQueue : 0)}, " +
                                         $"colour {(m != null && m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "-")}, rendering layers {r.renderingLayerMask:X}, shadows {r.shadowCastingMode}");
            }
        }

        private bool _flameOn, _wasLit, _handled;
        private float _handleAt = -1f;

        /// <summary>The sounds that follow what is actually there this frame: the flame coming and going, the tobacco catching, the
        /// lighter taken up a moment before it is first worked.</summary>
        private void Hear()
        {
            var flame = Flame != null && Flame.gameObject.activeInHierarchy;
            if (flame != _flameOn)
            {
                _flameOn = flame;
                if (flame)
                {
                    if (SmokerPlugin.DebugLog.Value && isActiveAndEnabled)
                    {
                        StartCoroutine(LogLight());
                    }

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
                if (_lit && Head != null && !_handedOff && !_ending)
                {
                    SmokeAudio.Play(SmokeSound.Catch, Head, true, 1f, -1f, DefaultMouth);
                }
            }

            if (!_handled && _animator != null && !_ending)
            {
                var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
                if (state.fullPathHash == LightState && _handleAt >= 0f && state.normalizedTime * VirtualOverride.StateLength(_animator, state) * UMath.Abs(state.speed * state.speedMultiplier) >= _handleAt)
                {
                    _handled = true;
                    SmokeAudio.Play(SmokeSound.Handle, Lighter, true);
                }
            }
        }

        private static float HandleTime(AnimationClip clip)
        {
            var first = float.MaxValue;
            foreach (var e in ClipEvents.Of(clip))
            {
                if (e.functionName == nameof(SmokerLighterClick) || e.functionName == nameof(SmokerToolSound))
                {
                    first = UMath.Min(first, e.time);
                }
            }

            return first < float.MaxValue ? UMath.Max(0.1f, first - 0.4f) : -1f;
        }

        /// <summary>Clip event carrying the light-up's prop timeline; read from the clip directly (ApplyTools), so the
        /// event itself only needs a receiver.</summary>
        public void SmokerTimeline(AnimationEvent e)
        {
        }

        /// <summary>Clip event in the tap idle: the ash breaks off.</summary>
        public void SmokerTapAsh() => _burn?.TapAsh(_cigaretteVelocity);

        // Mouth in the camera's frame when no lips point was measured this smoke (measured lips: (0.1, -5.8, 8.4) cm).
        private static readonly Vector3 DefaultMouth = new Vector3 { x = 0f, y = -0.058f, z = 0.084f };
        private Coroutine _exhaling;

        /// <summary>Clip event: breathe out. A short plume from the mouth, forward and a little down, instead of
        /// one 18-28 particle burst 10 cm from the eye (that stacked to an opaque glowing ball).</summary>
        public void SmokerExhale()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            Exhales++;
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
                    Exhale.transform.SetPositionAndRotation(Head.TransformPoint(UMath.Add(mouth, new Vector3 { x = 0f, y = 0f, z = 0.035f })),
                        Quaternion.LookRotation(look, Head.up));
                }

                // strongest at the start of the breath, tailing off
                var u = (Time.time - started) / length;
                carry += Time.deltaTime * UMath.Lerp(26f, 4f, u);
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

        public void BeginSmoke()
        {
            _open = true;
            _useSet = false;
            _suspended = false;
            _claim.Reset();
            _released = false;
            _fell = false;
            _packBack = _cigOut = false;
            _packLeft = false;
            _packTossed = false;
            _packPosAt = -1f;
            _unseen = 0;
            _seenParts = null;
            _packAway = -1f;
            _sincePull = 0f;
            Pack?.PutBack(false);
            _pull = _blow = false;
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
            _cigaretteVelocity = UMath.Vector3Zero;
            _cigaretteSpin = UMath.Vector3Zero;
            _palmKnown = false;
            _burnAt = -1f;
            _smokeEntered = false;
            _tempo = _appliedTempo = 1f;
            _tempo1 = _tempo2 = 0f;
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
            BeginSwitch();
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
                SmokerPlugin.Logger.LogWarning($"Smoker: no tip smoke this time: {ex.Message}");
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
                SmokerPlugin.Logger.LogWarning($"Smoker: keeping the plain exhale: {ex.Message}");
            }

            try
            {
                if ((_flameFx == null || !_flameFx.Serves(Lighter) || _flameTool != Tool) && Lighter != null && Flame != null)
                {
                    _flameFx = FlameFx.Attach(Lighter, Flame, ParticleTemplate, ToolRig != null ? ToolRig.Wheel : null);
                    _flameTool = Tool;
                }
                else
                {
                    _flameFx?.Out();        // cut short while it burned, the last smoke's flame died down over the start of this one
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
                SmokerPlugin.Logger.LogWarning($"Smoker: keeping the plain flame: {ex.Message}");
            }

            _timeline = null;
            _timelineClip = null;
            _timelineOf = null;
            _flameLogged = false;
            _closestLogged = false;
            _closest = float.MaxValue;
            _closestText = null;
            _flameSince = -1f;
            try
            {
                ToolRig?.Rest();
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the tool's parts couldn't be put at rest: {ex.Message}");
            }
            var before = _burn != null && SmokerPlugin.DebugLog.Value ? _burn.Describe() : null;
            _burn = CigaretteBurn.For(Cigarette, CigaretteTemplate);
            if (_burn != null)
            {
                // the cupped grip holds the lit end inside the hand: its ash is kept short (it was always ~5-8 mm before the longer ash)
                _burn.AshCap = Grip == 2 ? 2.6f : float.PositiveInfinity;
            }
            _burn?.Reset(Seed, Golden);
            // dark until the clip lights them: the templates' own state is on, and the animator may not have played a frame yet when
            // this is first drawn (the first cigarette of a raid; IgnitionGate)
            _ignition.Reset();
            _side.Begin(CarryBone);
            Cigarette?.Find("Ember")?.gameObject.SetActive(false);
            Flame?.gameObject.SetActive(false);
            _squashed = FindSquashed();
            _cigaretteScale = CigaretteTemplate != null ? CigaretteTemplate.localScale : UMath.Vector3One;
            _lips = _lipsTarget = 0f;
            _drawnMin = float.MaxValue;
            _drawnMax = 0f;
            _uses++;
            if (_burn != null && SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: cigarette #{_uses} on this hands prefab; left by the last smoke: {before ?? "new"}; " +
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
                _gameAnimatorSpeed = VirtualOverride.BaseSpeed(_animator);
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

                SmokerPlugin.Logger.LogInfo($"Smoker: pace {SmokerPlugin.Pace.Value:0.00}x set through Animator.speed " +
                                           $"(game's: state speed {state.speed:0.###}, multiplier {state.speedMultiplier:0.###}, " +
                                           $"animator speed {_gameAnimatorSpeed:0.###}; floats: {string.Join(", ", floats)})");
            }

            var stateSpeed = UMath.Abs(state.speed * state.speedMultiplier);
            if (stateSpeed < 0.05f)
            {
                return;                         // a paused state: nothing to scale
            }

            var tempo = _smokeEntered && !_ending && PlayingSmoke(out _) ? _tempo : 1f;
            if (HandsGone() && !WaitsForTheGame(state))
            {
                tempo = EmptyHandsTempo;
            }
            else if (_fastLower && _ending)
            {
                tempo = _lowerTempo;         // weapon up mid-smoke: the hands get out of the way quickly (SmokeEvents.Switch)
            }

            var want = SmokerPlugin.Pace.Value * tempo / stateSpeed;
            _appliedTempo = tempo;
            if (UMath.Abs(VirtualOverride.BaseSpeed(_animator) - want) > 1e-4f)
            {
                VirtualOverride.SetBaseSpeed(_animator, want);
            }
        }

        // After a cancel or the toss the game only gives the weapon back at the end of the lowering clip, and the hands are out
        // of the picture well before it. Once nothing of ours is in view the rest of that clip runs at this many times the pace:
        // no pose is skipped and every event still comes, there is just nothing on screen to wait for.
        private const float EmptyHandsTempo = 5f;
        private int _unseen;                // frames in a row with no hand, pack or cigarette in view (counted before rendering)
        private Transform[] _seenParts;

        private bool HandsGone() => _ending && (_released || _packBack) && _cancel != CancelStep.Retrieve && _cancel != CancelStep.Wait && _unseen >= 3;

        // The discard leaves for ABORT 2 at 94% only if Active is already down. An empty hand run through it at five times the pace got
        // there first, and the animator looks again only a whole lap later (194%), the hand held all that while.
        private const float DiscardExit = 0.94f;

        private bool WaitsForTheGame(AnimatorStateInfo state) =>
            state.fullPathHash == DiscardState && state.normalizedTime > 0.80f && _animator.GetBool(ActiveParam);

        /// <summary>The game has let go and the discard is past its way out: taken now. Never tied to the thrown cigarette.</summary>
        private void LeaveDiscard(AnimatorStateInfo state, bool inTransition, bool active)
        {
            if (active || inTransition || !_released || state.fullPathHash != DiscardState || state.normalizedTime < DiscardExit + 0.02f)
            {
                return;
            }

            VirtualOverride.CrossFadeInFixedTime(_animator, AbortAfterDiscardState, 0.05f, HandsLayer, 0f);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: left the discard at {state.normalizedTime:0.00} (its own way out had passed), {Time.time - _releasedAt:0.00} s after the release");
            }
        }

        private float _releasedAt;
        private bool _goneLogged;

        private void LookForHands()
        {
            if (!_ending)
            {
                _unseen = 0;
                return;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                _unseen = 0;
                return;
            }

            if (_seenParts == null)
            {
                var parts = new List<Transform>();
                var bones = Owner != null ? Owner.PlayerBones : null;
                foreach (var palm in new[] { bones != null ? bones.LeftPalm : null, bones != null ? bones.RightPalm : null })
                {
                    if (palm == null)
                    {
                        continue;
                    }

                    parts.Add(palm);
                    foreach (var t in palm.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.IndexOf("Digit", StringComparison.Ordinal) >= 0)
                        {
                            parts.Add(t);
                        }
                    }
                }

                _seenParts = parts.ToArray();
            }

            var seen = _seenParts.Length == 0 || (Pack != null && Pack.Shown && InView(cam, Pack.Root.position, 0.12f)) || (BoxShown && InView(cam, Box.Root.position, 0.12f));
            for (var i = 0; i < _seenParts.Length && !seen; i++)
            {
                seen = _seenParts[i] != null && InView(cam, _seenParts[i].position, 0.04f);
            }

            _unseen = seen ? 0 : _unseen + 1;
            if (_unseen == 3 && _released && !_goneLogged)
            {
                _goneLogged = true;
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: hands out of view {Time.time - _releasedAt:0.00} s after the release");
                }
            }
        }

        /// <summary>A point in the picture, or within `margin` (a share of it) of its edge.</summary>
        private static bool InView(Camera cam, Vector3 at, float margin)
        {
            var v = cam.WorldToViewportPoint(at);
            return v.z > 0f && v.x > -margin && v.x < 1f + margin && v.y > -margin && v.y < 1f + margin;
        }

        private void RestorePace()
        {
            if (_animator != null && _gameAnimatorSpeed >= 0f)
            {
                VirtualOverride.SetBaseSpeed(_animator, _gameAnimatorSpeed);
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
            EnsureUseLength();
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

            WatchMouth();
            var active = _animator.GetBool(ActiveParam);
            _sawActive |= active;
            if (_ending)
            {
                LeaveDiscard(_animator.GetCurrentAnimatorStateInfo(HandsLayer), _animator.IsInTransition(HandsLayer), active);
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
                    SmokerPlugin.Logger.LogInfo($"Smoker: the game ended the smoke itself ({StateName(WayOut(next) ? next : state.fullPathHash)})");
                }

                return;
            }

            var smoking = state.fullPathHash == UseState;
            if (smoking)
            {
                LeftPack();
            }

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

                if (state.fullPathHash == LightState && PackShown && !_cigOut)
                {
                    PutBack($"the use ended, {expected:0.0}s were still left");
                    return;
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
                    foreach (var e in ClipEvents.Of(clip))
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

            if (state.fullPathHash == LightState && PackShown && !_cigOut)
            {
                SmokeAudio.Breathless();
                PutBack("by the player");
                return true;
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
                var t = UMath.Clamp01(state.normalizedTime) * clip.length;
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
                    // (by share of the clip: a fixed-time offset counts in the state's own seconds, its speed included)
                    VirtualOverride.CrossFade(_animator, LightState, 0.3f / UMath.Max(VirtualOverride.StateLength(_animator, state), 0.3f), HandsLayer, CancelTake.Offset(take - RetrieveLead, clip.length));
                }
            }
            else
            {
                BeginToss();
            }

            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: put out by the player, {at} ({(light ? "lighting" : "smoking")} at {state.normalizedTime:0.00}, " +
                                           $"{(_lit ? "lit" : "unlit")}, {_burn?.Describe() ?? "?"})");
            }

            return true;
        }

        /// <summary>A shield came down, or something was put on over the mouth, while the hands smoke: as the player's own cancel (the click
        /// goes through MedsController.Remove), but a cigarette in or at the lips falls from there: no hand takes it back
        /// through what covers it, and it isn't thrown from the mouth.</summary>
        private void WatchMouth()
        {
            if (_ending || _handedOff || _released || _cancel != CancelStep.None || Cigarette == null || Controller == null || Owner == null ||
                !Owner.IsYourPlayer || PlayingDiscard())
            {
                return;
            }

            var why = MouthAccess.BlockedNow(Owner);
            if (why == null)
            {
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            var light = state.fullPathHash == LightState;
            if (!light && state.fullPathHash != UseState)
            {
                return;
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: the mouth is covered ({why}): the smoke ends");
            SmokeStart.Say("Your mouth is covered: you stop smoking.", false);
            _exhaleFx?.Hush();
            var inPack = light && PackShown && !_cigOut;
            var atLips = _lipsTarget > 0.5f || Head != null && UMath.Distance(Cigarette.position, Head.TransformPoint(MouthNow)) < 0.06f;
            if (!inPack && atLips)
            {
                SmokeAudio.Breathless();
                _litAtCancel = _lit;
                Douse();
                LetFall(_lit);
                _fell = true;
                Cigarette.gameObject.SetActive(false);
                _smoke?.Break();
                Cancel(light ? AbortLightState : AbortState, "the mouth is covered");
            }

            Controller.Remove();        // (PutOutPatch: the rest as for a click; nothing more when it has fallen)
        }

        /// <summary>The next moment in the light-up a hand has the cigarette again (clip seconds).</summary>
        private bool NextTake(out float take, out AnimationClip clip)
        {
            take = float.MaxValue;
            ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
            clip = ClipInfo.Length > 0 ? Shown(ClipInfo[0].clip) : null;
            if (clip == null)
            {
                return false;
            }

            var t = UMath.Clamp01(_animator.GetCurrentAnimatorStateInfo(HandsLayer).normalizedTime) * clip.length;
            var lips = new List<KeyValuePair<float, int>>();
            foreach (var e in ClipEvents.Of(clip))
            {
                if (e.functionName == nameof(SmokerLips))
                {
                    lips.Add(new KeyValuePair<float, int>(e.time, e.intParameter));
                }
            }

            take = CancelTake.Next(lips, t);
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
        private bool _fell;                 // dropped from the lips: the lowering clip shows no second one

        /// <summary>ObjectInHandsAnimator.SetActiveParam(false) while the cigarette is being put out: kept for later. Active is read by the
        /// animator right after the game's Update, so raising it again in LateUpdate came a frame late: the light-up leaves
        /// for ABORT 0 past 18% on one such frame.</summary>
        public bool HoldsActive(ObjectInHandsAnimator hands)
        {
            if (_cancel == CancelStep.None || _released || _letActive || Controller == null || !Il2CppHelpers.Same(Controller.FirearmsAnimator, hands))
            {
                return false;
            }

            _dropActive = true;
            return true;
        }

        /// <summary>The cigarette falls from where it is, with the hand's motion: the one prop of this smoke.</summary>
        private void LetFall(bool? lit = null)
        {
            _released = true;
            _releasedAt = Time.time;
            _goneLogged = false;
            ThrownCigarette.Throw(Cigarette, MiddleVelocity(_cigaretteSpin), UMath.Vector3Zero, TipNow, CigaretteLook.SmokeMaterial(ParticleTemplate),
                0f, lit ?? LitNow, Head);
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
            // (the start of the gathering lies in the blend, the snap doesn't: it begins at 0.40 and lets go at 0.53)
            VirtualOverride.CrossFadeInFixedTime(_animator, DiscardState, 0.25f, HandsLayer, 0.12f);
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
                    SmokerPlugin.Logger.LogWarning($"Smoker: the cancel took over {CancelMost:0.0} s ({_cancel}): the cigarette was let fall where it was");
                    LetFall();
                    Cigarette.gameObject.SetActive(false);
                }

                Deactivate();
                return true;
            }

            KeepOut();
            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (_cancel != CancelStep.Toss)
            {
                ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
                var clip = ClipInfo.Length > 0 ? Shown(ClipInfo[0].clip) : null;
                if (state.fullPathHash != LightState)
                {
                    BeginToss();            // (it went on into the smoke by itself: the hand has it)
                }
                else if (clip != null && !_animator.IsInTransition(HandsLayer) &&
                         UMath.Clamp01(state.normalizedTime) * clip.length >= _takeTime + CancelTake.Settle)
                {
                    _lipsTarget = 0f;       // (by the clip's time: its event may lie in the part skipped)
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
                    SmokerPlugin.Logger.LogInfo($"Smoker: regrip to the V before the discard ({why}; {SecondsLeft():0.00}s of the use left)");
                }

                return;
            }

            _ending = true;
            VirtualOverride.CrossFadeInFixedTime(_animator, DiscardState, blend, HandsLayer, 0f);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: discard started ({why}; {SecondsLeft():0.00}s of the use left, " +
                                           $"segment {(_current >= 0 && _segments != null ? _segments[_current].Name : "-")}, " +
                                           $"Active {_animator.GetBool(ActiveParam)}; this smoke: {string.Join(", ", _history)})");
            }
        }

        private const float FastLowerTempo = 1.8f, FastLowerBlend = 0.22f;

        // A cigar's light-up is the same (Joel 2026-12-26: "the right hand clips through the cigar as it's moving into position, it also kinda
        // freezes"): under the usual blend that clip played on, its hand hanging there and coming back for the cigar. Off it, the hand goes out to the
        // side and down in one move (cigar.py's released, ClipRole.Released), gone before the lips have the cigar where it stays.
        private const float CigarLowerTempo = 1.4f, CigarLowerBlend = 0.25f;
        private float _lowerTempo = FastLowerTempo;
        private bool _fastLower;

        private void Cancel(int abortState, string why, float? blend = null)
        {
            _ending = true;
            // the lowering clip starts on the relaxed pose; from mid-drag (hand at the lips) or mid light-up, take longer
            // to get there than from the rest
            var rest = abortState == AbortState && AtRest();
            VirtualOverride.CrossFadeInFixedTime(_animator, abortState, blend ?? (rest ? CancelBlend : MidSegmentBlend), HandsLayer, 0f);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: smoke cancelled ({why}): lowering the hands ({StateName(abortState)}, " +
                                           $"{(rest ? "from the rest" : "from mid-move")})");
            }
        }

        private bool PlayingSmoke(out AnimationClip clip)
        {
            ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
            clip = ClipInfo.Length > 0 ? Shown(ClipInfo[0].clip) : null;
            if (clip == null)
            {
                return false;
            }

            // (clip.name makes a new string every call, and this is asked every frame)
            if (!Il2CppHelpers.Same(clip, _namedClip) || !Il2CppHelpers.Same(SmokeClipName, _namedFor))
            {
                _namedClip = clip;
                _namedFor = SmokeClipName;
                _namedSmoke = clip.name == SmokeClipName;
            }

            return _namedSmoke;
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
            var speed = UMath.Abs(state.speed * state.speedMultiplier * VirtualOverride.BaseSpeed(_animator));
            _speed = speed > 0.01f ? speed / _appliedTempo : 1f;    // the pace: the measured speed carries the applied tempo
            _tempo = 1f;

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
                var length = (s.End - s.Start) / (_speed * SegmentTempo.Min);    // it must fit at the slowest tempo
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
                    minDragLength = UMath.Min(minDragLength, length);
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

            // the ash tap is played for the ash: when enough has built up (CigaretteBurn.AshWantsTap), not as one more idle on its turn
            var tap = Array.FindIndex(_segments, x => string.Equals(x.Name, "Tap", StringComparison.OrdinalIgnoreCase));
            var ashDue = _burn != null && _burn.AshWantsTap;
            var tapFits = tap >= 0 && idles.Contains(tap);
            if (tap >= 0 && !ashDue)
            {
                idles.Remove(tap);
            }

            var freshIdles = idles.FindAll(i => !_recentIdles.Contains(_segments[i].Name));
            if (freshIdles.Count > 0)
            {
                idles = freshIdles;
            }

            // an idle that would leave no room for another drag is only worth it when no drag fits at all
            var roomy = idles.FindAll(i => (_segments[i].End - _segments[i].Start) / (_speed * SegmentTempo.Min) + minDragLength <= budget);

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
            else if (forcedIndex >= 0 && (_segments[forcedIndex].End - _segments[forcedIndex].Start) / (_speed * SegmentTempo.Min) <= budget)
            {
                next = forcedIndex;
            }
            else if (ashDue && tapFits && ended >= 0 && !_prevIdle)
            {
                next = tap;
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: ash {_burn.AshMm:0.0} mm built up: tapping it off");
                }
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
            _tempo = SegmentTempo.Pick(UnityEngine.Random.value, chosen.Drag || chosen.Idle, _tempo1, _tempo2);
            if (_tempo != 1f)
            {
                _tempo2 = _tempo1;
                _tempo1 = _tempo;
            }

            ApplyPace();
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
                SmokerPlugin.Logger.LogInfo($"Smoker: smoking {chosen.Name} at tempo {_tempo:0.00} ({(known ? $"{left:0.0}s" : "unknown time")} of the cigarette left, " +
                                           $"clips at {_speed:0.00}x, the discard starts {Lead():0.0}s before the end)");
            }

            // the clip plays on into the following segment by itself; jump only when the pick is elsewhere. Every
            // segment starts and ends on the same pose (tools/clips continuity check: 0.00-0.06 cm), so the jump
            // needs no blend (pass 4's fixed-time crossfade landed off by the clip speed: mid-drag, a snap toward
            // the face).
            _current = next;
            var playsOn = ended >= 0 ? ended + 1 : 0;
            if (next == playsOn && (ended >= 0 || state.normalizedTime * VirtualOverride.StateLength(_animator, state) < 0.3f))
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
            var item = Controller != null ? Controller.Item : null;
            var left = UseClock.SecondsLeft(Owner, item);
            if (left <= 0f && _smokeEntered && !_ending)
            {
                UseClock.ReportMissing(Owner, item, "smoking");
            }

            return left;
        }

        private void OnEnable()
        {
            Application.onBeforeRender += FollowHead;
            if (_suspended)
            {
                _suspended = false;
                if (Smoking())
                {
                    _open = true;           // only switched off and on again: still this smoke
                    Live = this;
                }
            }
        }

        /// <summary>The game puts the hands back in their pool (switched off at once) before it names their successor, so no
        /// LateUpdate of ours sees the end of a smoke that way: whatever reaches outside this object is let go here.</summary>
        private void OnDisable()
        {
            Application.onBeforeRender -= FollowHead;
            if (_open && _claim.Taken)
            {
                _suspended = true;
                Close(true);
            }

            FinishFlight();
        }

        private bool Smoking()
            => _claim.Holds(Prefab, Owner, Controller, endOnDeath: true);

        private bool _open;                 // between BeginSmoke and its end
        private bool _suspended;            // closed because this object was switched off

        /// <summary>The smoke's hold on anything outside its own parts, let go, once: the cigarette being thrown away, the player's
        /// input, the sounds, the animator's speed, coroutines. (Nothing here switches an object of the
        /// hands prefab on or off: it also runs while that prefab is being switched off.)</summary>
        /// <param name="pooled">the hands simply went away: the last breath out is left to be heard to its end</param>
        private void Close(bool pooled = false)
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            if (SmokerPlugin.DebugLog.Value && _drawnMax > 0f)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: cigarette drawn {_drawnMin:0.00}..{_drawnMax:0.00} cm filter to tip over the smoke " +
                                           $"(true {Kind.Length * 100f:0.00}); squash on {(_squashed != null ? _squashed.name : "nothing")}");
                _drawnMax = 0f;
            }

            if (_cancel != CancelStep.None && !_released && Cigarette != null && Comfort.Common.Singleton<EFT.GameWorld>.Instantiated &&
                Owner != null && Owner.HealthController != null && Owner.HealthController.IsAlive)
            {
                LetFall();
            }

            _cancel = CancelStep.None;
            if (Il2CppHelpers.Same(Live, this))
            {
                Live = null;
            }

            // the hands gone with the empty pack still in them (death, the raid's end, the game taking the hands): no throw is made
            // up, it goes with them
            if (Pack != null && Pack.Crushable && !_packTossed)
            {
                _packTossed = true;
                Pack.Show(false);
            }

            FinishFlight();
            _side.Undo();
            _third = false;
            _body.Reset();
            if (!_handedOff)
            {
                CigaretteShading.Restore();
            }

            if (ArmedSmoke.Current == null && pooled)
            {
                SmokeAudio.Drawing(false, null, UMath.Vector3Zero);
            }
            else if (ArmedSmoke.Current == null)
            {
                SmokeAudio.Breathless();        // (an armed cigarette goes on being smoked after the hands are gone)
            }

            _pendingMeasure = null;
            StopAllCoroutines();
            _measuring = null;
            _exhaling = null;
            _smoke?.Break();
            RestorePace();
        }

        private void EndSmoke()
        {
            Close();
            _suspended = false;
            Pack?.Show(false);
            if (BoxShown)
            {
                Box.Root.gameObject.SetActive(false);
            }

            foreach (var part in new Component[] { Cigarette, Lighter, Exhale })
            {
                if (part != null)
                {
                    part.gameObject.SetActive(false);
                }
            }

            // the tool closed
            ToolsAtRest();
            enabled = false;
        }

        private void OnDestroy()
        {
            Close();
            _smoke?.DestroyNow();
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

            SeenFrom();
            if (Cigarette != null && !_third)
            {
                _look.Apply(Head, View);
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
            _lips = UMath.MoveTowards(_lips, _lipsTarget, Time.deltaTime / TrueLength.Blend);
            TrueLength.Apply(Cigarette, _squashed != null ? _squashed : transform, _cigaretteScale, _lips, Kind.GripZ, Kind.Length, _whole);
            if (SmokerPlugin.DebugLog.Value)
            {
                var cm = TrueLength.DrawnCm(Cigarette, Kind.Length);
                _drawnMin = UMath.Min(_drawnMin, cm);
                _drawnMax = UMath.Max(_drawnMax, cm);
            }

            Settle();
            TrueLength.Remember(Cigarette, Head);
            LookForHands();
            if (!_handedOff)
            {
                CigaretteShading.Tick(Cigarette, CigaretteLook.PaperMaterial);
            }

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
        private Vector3 _cigaretteScale = UMath.Vector3One;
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

        /// <summary>Armed: the light-up at the side of the mouth (ArmedSide), from the prefab's "weapon" bone.</summary>
        public Transform CarryBone;
        private readonly ArmedSide _side = new ArmedSide();
        private Vector3 MouthNow => _side.MouthNow;

        // --- seen from outside (BodyStage): Head is then where the camera would be on the body's own head, and the prefab is moved to it ---
        private readonly BodyCarry _body = new BodyCarry();
        private bool _third;

        private void SeenFrom()
        {
            var third = BodyStage.Third(Owner);
            if (!third && !_third)
            {
                return;
            }

            if (third != _third)
            {
                // (another place at once: no speeds across it, no strand of smoke drawn from the one to the other)
                _third = third;
                _smoke?.Break();
                _trackAt[0] = _trackAt[1] = _trackAt[2] = -1f;
                if (third)
                {
                    _side.Undo();
                }
                else
                {
                    _body.Leave(Owner);
                }
            }

            var camera = View != null && View.HandsContainer != null ? View.HandsContainer.CameraTransform : null;
            Head = (third ? BodyStage.Eyes(Owner) : null) ?? camera;
        }

        internal void CarryToBody()
        {
            if (!_open || _suspended)
            {
                return;
            }

            try
            {
                SeenFrom();
                if (_third)
                {
                    _body.Apply(Owner, Controller, transform, Cigarette, _lips, Kind);
                }
            }
            catch (Exception ex)
            {
                BodyStage.Fail("the hands on the body", ex);
            }
        }

        internal void BendToBody()
        {
            if (_third)
            {
                _body.Bend(Owner);
            }
        }

        internal void MoveToSide()
        {
            if (_third || BodyStage.Third(Owner))
            {
                return;             // (CarryToBody)
            }

            if (!_open || _suspended || _animator == null || Head == null || !SideArmed && _side.Weight <= 0f)
            {
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            var light = state.fullPathHash == LightState && !_animator.IsInTransition(HandsLayer);
            var seconds = light && _animator.GetCurrentAnimatorClipInfoCount(HandsLayer) > 0 ? state.normalizedTime * ClipSeconds() : -1f;
            _side.Step(seconds, !SideArmed || state.fullPathHash == UseState, Time.deltaTime);
            _side.Apply(Head, FreeLook.Unturned(Owner, Head));
        }

        private float ClipSeconds()
        {
            ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
            return ClipInfo.Length > 0 && Shown(ClipInfo[0].clip) != null ? Shown(ClipInfo[0].clip).length : 0f;
        }

        // --- experimental armed smoking (ArmedSmoke) ----------------------------------------------------------------
        private bool _handedOff, _handoffPassed;

        /// <summary>The armed light-up has handed the cigarette to ArmedSmoke: the use is ending by itself.</summary>
        internal bool HandedOff => _handedOff;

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
            var food = Controller != null ? Controller.Item?.TryCast<FoodDrink>() : null;
            var n = food?.FoodDrinkComponent != null ? food.FoodDrinkComponent.MaxResource : 0f;
            var effects = food?.HealthEffectsComponent;
            var game = effects != null && n > 0f ? effects.UseTime / n : 0f;
            var seconds = food != null ? SmokeDurationPatch.BaseSeconds(food.TemplateId.ToString(), game) : game;
            if (seconds <= 0f)
            {
                return 30f;
            }

            // counted from the lighting strike (2026-12-04): the hand-off comes a moment after it, while the flame is still on
            var ignition = ClipLibrary.IgnitionAt(ClipLibrary.Chosen);
            var handoff = ClipLibrary.LastEvent(ClipLibrary.Chosen, nameof(SmokerHandoff));
            var pace = SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f;
            return ignition > 0f && handoff > ignition ? UMath.Max(8f, seconds - (handoff - ignition) / UMath.Max(pace, 0.6f)) : seconds;
        }

        /// <summary>Clip event in every light-up, 0.1 s after the flame goes out while the cigarette is alone in the lips
        /// (build.py). Ordinary smokes ignore it. Armed: the cigarette goes to ArmedSmoke, the hands lower and the use
        /// ends naturally right after, so the game applies the cigarette once and draws the weapon back. A cigar's comes twice: first for the weapon
        /// up only (upOnly 1), the fingers just open, so the hand goes straight on away.</summary>
        public void SmokerHandoff(int upOnly)
        {
            if (upOnly != 0 && !Armed)
            {
                return;
            }

            _handoffPassed = true;
            RememberLips();
            if (!Armed)
            {
                GiveAtLight();
                return;
            }

            if (_handedOff || _ending || !isActiveAndEnabled || Cigarette == null || _burn == null || Owner == null || _lipsTarget < 0.5f)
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
                SmokerPlugin.Logger.LogInfo($"Smoker: armed: the use isn't running yet ({(med != null ? med.State.ToString() : "no effect")}): smoking normally");
                UseClock.ReportMissing(Owner, Controller != null ? Controller.Item : null, "armed hand-off");
                return;
            }

            TakeOverArmed(med, ArmedSeconds(), Kind.IsCigar ? AbortState : AbortLightState, "armed smoking: the cigarette stays in the lips, the weapon comes back");
        }

        /// <summary>Weapon down: the cigarette's effects now, at the light-up's handoff, as the weapon up gives them (LightEffects).
        /// Not for a cancelled smoke, nor for a resumed armed cigarette (it gave its own when it went armed).</summary>
        private void GiveAtLight()
        {
            if (_ending || _cancel != CancelStep.None || Resume != null || Owner == null || !Owner.IsYourPlayer || !isActiveAndEnabled)
            {
                return;
            }

            try
            {
                var med = UseEffect();
                if (LightEffects.Give(med, Owner.ActiveHealthController))
                {
                    RaidTracker.SmokedNow(med.MedItem);
                }
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: weapon down: the cigarette's effects at the light-up: {ex}");
            }
        }

        /// <summary>The cigarette to ArmedSmoke, the hands lowered (abortState) and the use ended naturally right after: the light-up's handoff,
        /// or a switch to the weapon up mid-smoke (SmokeSwitch). False when ArmedSmoke couldn't take it (the smoke goes on).</summary>
        private bool TakeOverArmed(ActiveHealthController.MedEffect med, float seconds, int abortState, string why)
        {
            if (!ArmedSmoke.Start(Owner, Cigarette, _burn, Head, ParticleTemplate, seconds, Grip, _armedBySwitch || Kind.IsCigar,
                    _armedBySwitch && _lipsKnown ? _lipsInHead : (Vector3?)null, _armedBySwitch && _lipsKnown ? _lipsRotInHead : (Quaternion?)null))
            {
                return false;
            }

            if (ArmedSmoke.Current != null)
            {
                ArmedSmoke.Current.Golden = Golden;
                ArmedSmoke.Current.Seed = Seed;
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

            // (the game waits another 0.6 s of its own after the use ends: MedsController.Drop; it runs while the hands go down)
            // A switch to weapon up mid-smoke lowers faster (Joel 2026-12-06: "the animation hung around for a little then switches").
            _fastLower = _armedBySwitch || Kind.IsCigar;
            _lowerTempo = _armedBySwitch ? FastLowerTempo : CigarLowerTempo;
            var blend = _armedBySwitch ? FastLowerBlend : _fastLower ? CigarLowerBlend : MidSegmentBlend;
            var pace = UMath.Max(_speed, 0.1f) * (_fastLower ? _lowerTempo : 1f);
            var lower = UMath.Max(0.15f, LowerClip / pace + blend + 0.15f - 0.6f);
            EndUseIn(med, lower);
            Cancel(abortState, why, _fastLower ? blend : (float?)null);
            return true;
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
                var due = UMath.Clamp01(1f - t / old) * wt / seconds;
                med._energyPoints *= due;
                med._hydrationPoints *= due;
            }

            med.AddWorkTime(seconds, true);
            SmokerPlugin.Logger.LogInfo($"Smoker: armed: the use ends in {seconds:0.00}s (was {old - t:0.00}s)");
        }

        private bool _useSet;

        /// <summary>Once per smoke, as soon as the game's use is running: its length set to the one 4.1 gets from SmokeDurationPatch
        /// (the F12 duration plus the light-up). 1.3.5 times the use without reading the patched UseTime, so without this a 300 s
        /// smoke ended with the server's 7.4 s, during the light-up, and the smoking went straight to the flick (2026-12-09).</summary>
        private void EnsureUseLength()
        {
            if (_useSet || Controller == null || Owner == null)
            {
                return;
            }

            var med = UseEffect();
            if (med == null || med.State != EEffectState.Started)
            {
                return;                         // not applied yet, or still in its delay
            }

            _useSet = true;
            // (a resume: its own record, SmokeSwitch.Pending can be cleared by now, and a new cigarette's length was set instead)
            var want = Resume != null ? Resume.Seconds + ResumeRaiseSeconds : SmokeDurationPatch.IntendedSeconds(Controller.Item?.TryCast<FoodDrink>());
            if (want <= 0f)
            {
                return;
            }

            var into = med.StateCurrentTime;
            var left = med.WorkStateTime - into;
            var rest = want - into;
            if (rest <= left + 0.25f)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: the use already runs {left:0.0}s more (wanted {rest:0.0}s): left as it is");
                return;
            }

            var had = med.WorkStateTime;
            med.AddWorkTime(rest, true);
            SmokerPlugin.Logger.LogInfo($"Smoker: the use set to {want:0.0}s ({rest:0.0}s from now; the game had given it {had:0.0}s, {left:0.0}s of it left; " +
                                       $"now {med.WorkStateTime:0.0}s)");
        }

        private ActiveHealthController.MedEffect UseEffect() => UseClock.Find(Owner, Controller != null ? Controller.Item : null);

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
                if (UMath.Abs(s.x - s.y) > 1e-4f || UMath.Abs(s.x - s.z) > 1e-4f)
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
            if (_burn == null || _handedOff || ResumeWaiting)
            {
                _lit = false;
                return;
            }

            var now = Time.time;
            var dt = _burnAt >= 0f ? UMath.Clamp(now - _burnAt, 0f, 0.1f) : 0f;
            _burnAt = now;
            if (_emberPart == null)
            {
                _emberPart = Cigarette.Find("Ember");
            }

            var ember = _emberPart;
            var emberOn = ember != null && ember.gameObject.activeSelf;
            var lit = Caught(emberOn) && ember != null && ember.gameObject.activeInHierarchy;
            if (!lit && emberOn && !_ignition.Caught)
            {
                ember.gameObject.SetActive(false);      // on before anything lit it: never drawn so
            }

            var atLips = Head != null && UMath.Distance(Cigarette.position, Head.TransformPoint(MouthNow)) < 0.05f;
            if (!atLips)
            {
                _pull = false;          // (a jump past the event that ends it)
            }

            var drawing = Kind.IsCigar ? lit && _pull : LightingPuffs(now, lit, atLips);
            if (_wasDrawing && !drawing)
            {
                _drawEndedAt = now;
            }

            if (drawing && !_wasDrawing)
            {
                Draws++;
                LearnLips();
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
                toRelease = UMath.Max(8f, ArmedSeconds());
            }
            else if (Resume != null && !_useSet)
            {
                // a resume before its use length is set (EnsureUseLength): the game's 7.4 s would burn it to the butt in seconds
                toRelease = UMath.Max(toRelease, Resume.Seconds);
            }

            _burn.Update(dt, lit, drawing || _blow && lit, left > 0f ? UMath.Max(toRelease, 0.2f) : 0f, _cigaretteVelocity, _puffPhase == PuffPhase.Drawing);
        }

        private bool _lit;
        private readonly IgnitionGate _ignition = new IgnitionGate();

        private bool Caught(bool ember)
        {
            if (_ignition.Caught || _animator == null)
            {
                return _ignition.Caught;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer).fullPathHash;
            var flame = Flame != null && Flame.gameObject.activeSelf;
            return _ignition.Step(state == LightState, state == UseState, flame, ember);
        }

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
                        SmokerPlugin.Logger.LogInfo($"Smoker: lighting puffs {(PuffChoice)(pick + 1)}");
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
            ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
            var clip = ClipInfo.Length > 0 ? Shown(ClipInfo[0].clip) : null;
            var speed = UMath.Abs(state.speed * state.speedMultiplier * VirtualOverride.BaseSpeed(_animator));
            if (state.fullPathHash != LightState || clip == null || speed < 0.05f)
            {
                return plenty;
            }

            var t = UMath.Clamp01(state.normalizedTime) * clip.length;
            var end = float.MaxValue;
            foreach (var e in ClipEvents.Of(clip))
            {
                var ends = e.functionName == nameof(SmokerLips) && e.intParameter == 0 || Armed && e.functionName == nameof(SmokerHandoff);
                if (ends && e.time > t)
                {
                    end = UMath.Min(end, e.time);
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
                        Exhales++;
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
            ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
            var clip = $"{(ClipInfo.Length > 0 ? Shown(ClipInfo[0].clip).name : "none")} at {state.normalizedTime:0.00}";
            // where the hand is on screen (viewport x, y in 0..1 and z > 0 is in view): a jump between two off-screen
            // poses (the weapon put away, the light-up's entry pose low out of view) is never seen
            var view = Camera.main;
            var vp = view != null ? view.WorldToViewportPoint(RightHand.position) : new Vector3 { x = -1f, y = -1f, z = -1f };
            var seen = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
            if (_palmKnown && UMath.Magnitude((UMath.Sub(p, _lastPalm))) > 0.04f && Time.deltaTime < 0.05f)
            {
                NextClipInfo = _animator.GetNextAnimatorClipInfo(HandsLayer);
                var own = UMath.Magnitude((UMath.Sub(rig, _lastRigPalm))) * 100f;
                SmokerPlugin.Logger.LogInfo($"Smoker: right hand jumped {UMath.Magnitude((UMath.Sub(p, _lastPalm))) * 100f:0.0}cm in one frame " +
                                           $"({own:0.0}cm of it the hand's own move{(own < 1.5f ? ": the view turned against the hands" : "")}, " +
                                           $"distance from the eye {UMath.Magnitude(_lastPalm) * 100f:0.0} to {UMath.Magnitude(p) * 100f:0.0}cm); clip " +
                                           $"{clip}" +
                                           $"{(_animator.IsInTransition(HandsLayer) ? $" blending into {(NextClipInfo.Length > 0 ? Shown(NextClipInfo[0].clip).name : "?")}" : "")}, " +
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
        private Vector3 _headVelocity, _headTurn;       // the camera's own motion over the same frames: m/s, deg/s (world)
        private readonly Vector3[] _headPos = new Vector3[3];
        private readonly Quaternion[] _headRot = new Quaternion[3];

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
                _headPos[i] = _headPos[i - 1];
                _headRot[i] = _headRot[i - 1];
                _trackAt[i] = _trackAt[i - 1];
            }

            _trackPos[0] = Cigarette.TransformPoint(new Vector3 { x = 0f, y = 0f, z = ThrownCigarette.FlightPivot });
            _trackRot[0] = TrueLength.Live(Cigarette);
            _trackAt[0] = now;
            _headPos[0] = Head != null ? Head.position : UMath.Vector3Zero;
            _headRot[0] = Head != null ? Head.rotation : UMath.QuaternionIdentity;
            var k = _trackAt[2] >= 0f ? 2 : _trackAt[1] >= 0f ? 1 : 0;
            if (k == 0 || now - _trackAt[k] > 0.2f)
            {
                _cigaretteVelocity = UMath.Vector3Zero;
                _cigaretteSpin = UMath.Vector3Zero;
                _headVelocity = _headTurn = UMath.Vector3Zero;
                return;
            }

            var dt = now - _trackAt[k];
            _cigaretteVelocity = UMath.Div((UMath.Sub(_trackPos[0], _trackPos[k])), dt);
            if (_inAir)
            {
                // the average over the window is the speed at its middle: the fall since then is added
                _cigaretteVelocity = UMath.Add(                // the average over the window is the speed at its middle: the fall since then is added
                _cigaretteVelocity, UMath.Mul(Physics.gravity, (dt * 0.5f)));
            }

            // (the turn over one frame: over two, a fast spin at a low frame rate passed 180 deg and came out backwards)
            _cigaretteSpin = TurnRate(_trackRot[1], _trackRot[0], now - _trackAt[1]);
            _headVelocity = UMath.ClampMagnitude(UMath.Div((UMath.Sub(_headPos[0], _headPos[k])), dt), 8f);
            _headTurn = UMath.ClampMagnitude(TurnRate(_headRot[k], _headRot[0], dt), 360f);
        }

        private static Vector3 TurnRate(Quaternion from, Quaternion to, float dt)
        {
            (to * Quaternion.Inverse(from)).ToAngleAxis(out var angle, out var axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }

            return dt < 1e-4f || float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? UMath.Vector3Zero : UMath.Mul(axis, (angle / dt));
        }

        /// <summary>Clip event in the discard clips, on the frame the fingers let go: the clip hides the cigarette there and the
        /// thrown copy takes over. Its int is the kind (0 flick, 1 roll, 2 side), its string the launch (DiscardLaunch). A bundle
        /// from before 2026-12-03 has no string: it carried the cigarette a few frames on its launch first, and the copy
        /// goes on from what was measured over those.</summary>
        public void SmokerRelease(AnimationEvent e) => Release(e.intParameter, DiscardLaunch.Parse(e.stringParameter));

        private Vector3 TipNow => _burn?.TipLocal ?? new Vector3 { x = 0f, y = 0f, z = CigaretteBurn.PaperEnd };

        /// <summary>Whether it burns: in a cancelled light-up the clip's ember may be on for a cigarette that never caught.</summary>
        private bool LitNow => _cancel == CancelStep.None || _litAtCancel;

        /// <summary>The measured speed (of FlightPivot), at the middle of what is left.</summary>
        private Vector3 MiddleVelocity(Vector3 spin) => UMath.Add(_cigaretteVelocity, UMath.Cross(UMath.Mul(spin, Mathf.Deg2Rad), FromPivot));

        private Vector3 FromPivot => TrueLength.DrawnRotation(Cigarette) * new Vector3 { x = 0f, y = 0f, z = ThrownCigarette.Middle(TipNow, Kind.Length) - ThrownCigarette.FlightPivot };

        private void Release(int kind, DiscardLaunch launch)
        {
            if (_released || Cigarette == null)
            {
                return;
            }

            _released = true;
            _releasedAt = Time.time;
            _goneLogged = false;
            if (_cancel != CancelStep.None)
            {
                KeepOut();              // (a clip event: this frame's curves have just put the ember back on)
            }

            var velocity = MiddleVelocity(_cigaretteSpin);
            var spin = _cigaretteSpin;
            if (launch != null && Head != null)
            {
                // the gesture's own launch, from the camera, and the body's motion on top, once: nothing in the launch has it (the
                // measured speed does, so the two are never added)
                var pace = UMath.Clamp(_speed, 0.1f, 3f);
                var squash = UMath.Clamp(SquashNow(), 0.4f, 1.2f) / TrueLength.AuthoredSquash;
                var toHead = Quaternion.Inverse(Head.rotation);
                var at = UMath.Add(TrueLength.DrawnPosition(Cigarette), TrueLength.DrawnRotation(Cigarette) * new Vector3 { x = 0f, y = 0f, z = ThrownCigarette.Middle(TipNow, Kind.Length) });
                var body = UMath.Add(_headVelocity, UMath.Cross(UMath.Mul(_headTurn, Mathf.Deg2Rad), UMath.Sub(at, Head.position)));
                velocity = UMath.Add(Head.rotation * launch.Velocity(pace, squash, toHead * FromPivot), body);
                spin = UMath.Add(Head.rotation * launch.SpinAt(pace), _headTurn);
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: release: hand {UMath.Magnitude(launch.Hand) * pace:0.00} m/s in the clip (pace {pace:0.00}, squash {squash:0.00}), " +
                        $"{UMath.Magnitude((UMath.Sub(_cigaretteVelocity, body))):0.00} measured, fingers add {UMath.Magnitude(launch.Push):0.00}; body {UMath.Magnitude(body):0.00} m/s, turning {UMath.Magnitude(_headTurn):0} deg/s");
                }
            }

            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: released the cigarette ({(DiscardVariant)(kind + 1)}): {_burn?.Describe() ?? "?"}; " +
                                           $"leaves at {UMath.Magnitude(velocity):0.00} m/s, turning {UMath.Magnitude(spin):0} deg/s");
            }

            ThrownCigarette.Throw(Cigarette, velocity, spin, TipNow, CigaretteLook.SmokeMaterial(ParticleTemplate),
                _handsGone ? 0f : Time.deltaTime, LitNow, Head);
            _smoke?.Break();
        }

        private float SquashNow() => Owner != null ? Owner.RibcageScaleCurrent : TrueLength.AuthoredSquash;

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
                Release(0, null);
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

        private void LateUpdate()
        {
            StartTimer.Frame();
            if (!Smoking())
            {
                EndSmoke();
                return;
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
            StepSwitch();
            Hear();
            var bodyUp = UMath.Normalized(transform.TransformVector(BodyUp));
            try
            {
                ApplyTools(bodyUp);
            }
            catch (Exception ex)
            {
                if (!_toolWarned)
                {
                    _toolWarned = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: tool animation failed, its parts stay closed: {ex}");
                }

                ToolsAtRest();
            }

            if ((_packBack || _fell) && Cigarette != null && Cigarette.gameObject.activeSelf)
            {
                Cigarette.gameObject.SetActive(false);
            }
            if (Flame == null || !Flame.gameObject.activeInHierarchy)
            {
                _flameFx?.Tick(bodyUp);
                return;
            }

            Flame.localScale = FlameScale;

            // The flame burns straight up whatever the lighter's lean (the light-up leans the lighter toward the
            // tip so the thumb stays out of the view). "Up" is the body's up in the hands rig, the one the clip
            // was authored against, not world up: the whole rig pitches with the view, and a world-up flame would
            // slide off the tip when looking up or down. The mesh grows along its local +Z; it is turned from
            // the prefab's rotation every frame, never from last frame's.
            if (Lighter != null)
            {
                var axis = Lighter.rotation * (FlameRotation * UMath.Vector3Forward);
                Flame.rotation = Quaternion.FromToRotation(axis, bodyUp) * Lighter.rotation * FlameRotation;
            }

            TouchFlame();
            _flameFx?.Tick(bodyUp);
        }

        /// <summary>The flame meets the cigarette's lit end and feels the draw (FlameContact): the tip where it burns now, and the PMC
        /// drawing (the lighting puffs once it has caught, the catching draw before).</summary>
        private void TouchFlame()
        {
            if (_flameFx == null || Cigarette == null || !Cigarette.gameObject.activeInHierarchy || _handedOff)
            {
                _flameFx?.Drawing(false, false);
                return;
            }

            try
            {
                _flameFx.Touch(Cigarette.TransformPoint(TipNow), Cigarette.TransformDirection(UMath.Vector3Forward),
                    UMath.Magnitude(Cigarette.TransformVector(new Vector3 { x = Kind.Radius, y = 0f, z = 0f })));
                _flameFx.Drawing(_lit && _wasDrawing, !_lit && !_ignition.Caught);
                if (SmokerPlugin.FlameCapture != null && SmokerPlugin.FlameCapture.Value && _flameFx.Near > 0.5f && _flameFx.Pull > 0.3f &&
                    _animator != null)
                {
                    ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
                    var clipName = ClipInfo.Length > 0 && Shown(ClipInfo[0].clip) != null ? Shown(ClipInfo[0].clip).name : "unknown";
                    if (FlameCaptured.Add(clipName))
                    {
                        SpotCapture.RunFlame(this, clipName, Cigarette, Lighter, _flameFx.Ribbon, _flameFx.Near, _flameFx.Pull);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_touchWarned)
                {
                    _touchWarned = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: the flame could not find the cigarette's tip (it burns as before): {ex.Message}");
                }
            }
        }

        private static bool _touchWarned;
        private static readonly HashSet<string> FlameCaptured = new HashSet<string>();

        private static bool _toolWarned;

        /// <summary>While the light-up plays: its timeline poses the tool's moving parts. Any other time everything is
        /// closed.</summary>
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
                ClipInfo = _animator.GetCurrentAnimatorClipInfo(HandsLayer);
                clip = ClipInfo.Length > 0 ? Shown(ClipInfo[0].clip) : null;
            }

            if (clip == null || _ending)
            {
                ToolsAtRest();
                TickPack(null, 0f, false);
                return;
            }

            if (!Il2CppHelpers.Same(_timelineOf, clip))     // (clip.name makes a new string every call)
            {
                _timelineOf = clip;
                _timeline = ToolTimeline.For(clip);
                _timelineClip = clip.name;
                _handleAt = HandleTime(clip);
            }

            if (_timeline == null || !_timeline.HasPackGrip)
            {
                LeftPack();             // (a light-up without the pack start: an old bundle's)
            }

            if (_timeline == null)
            {
                ToolsAtRest();
                TickPack(null, 0f, false);
                return;
            }

            var t = UMath.Clamp01(state.normalizedTime) * clip.length;
            TickPack(_timeline, t, true);
            var rig = ToolRig;
            if (rig != null)
            {
                rig.SetLid(_timeline.At("Lid.ry", t));
                if (rig.Game)
                {
                    rig.SetCap(_timeline.At("Cap.ry", t));          // the flip cap about its hinge
                    rig.SetLever(_timeline.At("Lever.tx", t));      // the SurvL's side lever, pressed in by the thumb
                }
                else if (rig.Cap != null)
                {
                    rig.SetScrewCap(_timeline.At("Cap.tx", t), _timeline.At("Cap.tz", t), _timeline.At("Cap.ry", t), _timeline.At("Cap.rz", t));
                }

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

            LogFlameAtTip();
        }

        private float _flameSince = -1f;
        private bool _flameLogged, _closestLogged;
        private float _closest = float.MaxValue;
        private string _closestText;

        /// <summary>Diagnostics: where the lighter's flame root is against the cigarette's tip:
        /// once 0.6 s after it is lit, and, when it goes
        /// out, the closest it came while lit (the 0.6 s sample can land while the flame is still travelling to the tip:
        /// the clips put the tip ~2 cm above the wick, in the upper flame, on purpose).</summary>
        private void LogFlameAtTip()
        {
            if (!SmokerPlugin.DebugLog.Value || Cigarette == null)
            {
                return;
            }

            var flame = Flame != null && Flame.gameObject.activeInHierarchy ? Flame : null;
            if (flame == null)
            {
                if (_flameSince >= 0f && !_closestLogged && _closestText != null)
                {
                    _closestLogged = true;
                    SmokerPlugin.Logger.LogInfo($"Smoker: closest the flame came while lit: {_closestText}");
                }

                _flameSince = -1f;
                return;
            }

            if (_flameSince < 0f)
            {
                _flameSince = Time.time;
            }

            var tip = Cigarette.TransformPoint(new Vector3 { x = 0f, y = 0f, z = Kind.Length });
            var local = UMath.Sub(Cigarette.InverseTransformPoint(flame.position), new Vector3 { x = 0f, y = 0f, z = Kind.Length });
            var up = UMath.Normalized(transform.TransformVector(BodyUp));
            var d = UMath.Sub(flame.position, tip);
            string Describe() => $"root {UMath.Magnitude(d) * 100f:0.0}cm from the tip " +
                                 $"({UMath.Dot(d, up) * 100f:0.0}cm along body-up, {UMath.Magnitude(Vector3.ProjectOnPlane(d, up)) * 100f:0.0}cm sideways); " +
                                 $"in the cigarette's frame past the tip ({local.x * 100f:0.0}, {local.y * 100f:0.0}, {local.z * 100f:0.0})cm; clip {_timelineClip}";
            if (UMath.Magnitude(d) < _closest)
            {
                _closest = UMath.Magnitude(d);
                _closestText = $"{Describe()}, {Time.time - _flameSince:0.00} s after lighting";
            }

            if (_flameLogged || Time.time - _flameSince < 0.6f)
            {
                return;
            }

            _flameLogged = true;
            SmokerPlugin.Logger.LogInfo($"Smoker: lighter flame 0.6 s after lighting: {Describe()}");
        }

        private void ToolsAtRest()
        {
            if (_partsMoved)
            {
                ToolRig?.Rest();
                _partsMoved = false;
            }
        }

        /// <summary>The snack prefab's pack bones as the game left them (first dressing only), for RestorePack.</summary>
        public void RememberPack(IEnumerable<Transform> bones) => _pack.Take(bones);

        public void RestorePack() => _pack.Restore();

        /// <summary>F12 "Animation diagnostics" on: SmokeProbe reports this smoke (started on the next LateUpdate).</summary>
        public void Measure(Player player, Transform cigarette, Transform lighter, Transform rightMarker, Transform leftMarker)
        {
            _pendingMeasure = SmokerPlugin.DebugLog.Value && player != null && player.PlayerBones != null
                ? new SmokeProbe(this, player, cigarette, lighter, rightMarker, leftMarker, () => _flameFx != null).Run()
                : null;
        }

        private IEnumerator _pendingMeasure;
        private Coroutine _measuring;
    }
}
