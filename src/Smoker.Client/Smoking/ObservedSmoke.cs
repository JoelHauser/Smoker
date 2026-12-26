using System.Collections.Generic;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Another player smoking, seen in third person. Their hands keep the game's own third-person eating animation;
    /// on it: their brand's cigarette in the right hand, and for the light-up the ignition tool their own client picked from
    /// the same inventory in the left (the Zibbo's lid open and the SurvL's cap off while lit). Then the coal glows and a
    /// breath of smoke follows each drag.
    ///
    /// The light-up runs on a fixed timeline from the moment the hands are theirs (the eating animation has no events to
    /// hang it on): see the constants. The exhales follow the hands layer's use states.</summary>
    internal sealed class ObservedSmoke : MonoBehaviour
    {
        public ObservedSmoke(System.IntPtr pointer) : base(pointer) { }

        // the light-up, seconds after the hands come up
        private const float StrikeAt = 0.35f;                     // the strike: sound, and the coal catches
        private const float FlameFrom = StrikeAt - 0.06f;
        private const float FlameUntil = StrikeAt + 0.6f;
        private const float ToolPutAwayAt = 1.25f;

        // the exhales: near the end of each drag state (normalized time)
        private int HandsLayer => HandsLayers.Of(_animator);
        private static readonly int DragState = Animator.StringToHash("Hands.USE");
        private static readonly int LastDragState = Animator.StringToHash("Hands.USE 1");
        private const float DragExhaleAt = 0.88f;
        private const float LastDragExhaleAt = 0.98f;

        public Transform Cigarette;
        public SmokableProfile Kind = SmokableProfile.Cigarette;

        /// <summary>How the thing and the tool lie in the right and left palm (the IK markers' frames).</summary>
        public (Vector3 Position, Quaternion Rotation) Hold, ToolHold;
        public GameObject Ember;
        public ParticleSystem Exhale;
        public Player Owner;
        public Player.MedsController Controller;
        public WeaponPrefab Prefab;
        public Tool Tool;
        public Transform ToolProp;
        public ToolLook.Rig ToolRig;
        public Material ParticleTemplate;

        private Animator _animator;
        private Transform _toolFlame;
        private FlameFx _toolFx;
        private float _startedAt;
        private readonly HandsClaim _claim = new HandsClaim();
        private bool _struck, _exhaled;
        private int _state;

        public void BeginSmoke()
        {
            _animator = GetComponent<Animator>();
            _startedAt = -1f;
            _claim.Reset();
            _struck = _exhaled = false;
            _state = 0;
            // (a pooled prefab is reused for whoever smokes next: their own bones, and the diagnostics' clock from this smoke)
            _shoulderBones = null;
            _shoulderLogAt = -1f;
            _toolFlame = ToolProp != null ? ToolProp.Find(PropLayout.Flame) : null;
            if (Ember != null)
            {
                Ember.SetActive(false);
            }

            try
            {
                _toolFx = _toolFlame != null ? FlameFx.Attach(ToolProp, _toolFlame, ParticleTemplate, ToolRig?.Wheel) : null;
                if (_toolFx != null)
                {
                    _toolFx.Kind = ToolRig != null ? ToolRig.Flame : FlameKind.Gas;
                    _toolFx.HeightScale = 1f;
                }
            }
            catch (System.Exception ex)
            {
                _toolFx = null;
                SmokerPlugin.Logger.LogWarning($"Smoker: another player's lighter flame stays plain: {ex.Message}");
            }

            ShowTool(false, false);
            enabled = true;
        }

        /// <summary>Whether this is still their smoke (HandsClaim; a death shows as their hands moving on).</summary>
        private bool Smoking() => _claim.Holds(Prefab, Owner, Controller, endOnDeath: false);

        public void EndSmoke()
        {
            if (Cigarette != null)
            {
                Cigarette.gameObject.SetActive(false);
            }

            if (Exhale != null)
            {
                Exhale.gameObject.SetActive(false);
            }

            ShowTool(false, false);
            enabled = false;
        }

        private void OnEnable() => Application.onBeforeRender += InTheFingers;

        private void OnDisable() => Application.onBeforeRender -= InTheFingers;

        /// <summary>The thing and the tool on the palms as they are drawn: the props hang from the IK's markers, and where the body's own animation
        /// has a hand instead (its weight is the game's), they floated beside it. Near the mouth the thing's end meets the lips.</summary>
        private void InTheFingers()
        {
            try
            {
                var bones = _claim.Taken && Owner != null ? Owner.PlayerBones : null;
                if (bones == null || Cigarette == null)
                {
                    return;
                }

                if (bones.RightPalm != null && Cigarette.gameObject.activeInHierarchy)
                {
                    var palm = bones.RightPalm;
                    var rot = palm.rotation * Hold.Rotation;
                    var dir = rot * UMath.Vector3Forward;
                    var grip = UMath.Add(UMath.Add(palm.position, palm.rotation * Hold.Position), UMath.Mul(dir, Kind.GripZ));
                    var slide = 0f;
                    if (BodyStage.Mouth(Owner, out var lips, out _))
                    {
                        BodyStage.ToLips(grip, dir, lips, Kind.GripZ - Kind.LipDepth, out var turn, out slide);
                        rot = turn * rot;
                        dir = turn * dir;
                    }

                    Cigarette.SetPositionAndRotation(UMath.Add(grip, UMath.Mul(dir, (slide - Kind.GripZ))), rot);
                }

                if (bones.LeftPalm != null && ToolProp != null && ToolProp.gameObject.activeInHierarchy)
                {
                    var palm = bones.LeftPalm;
                    ToolProp.SetPositionAndRotation(UMath.Add(palm.position, palm.rotation * ToolHold.Position), palm.rotation * ToolHold.Rotation);
                    Upright(ToolProp, _toolFlame, null);
                }
            }
            catch (System.Exception ex)
            {
                Application.onBeforeRender -= InTheFingers;
                if (!_fingersFailed)
                {
                    _fingersFailed = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: another player's cigarette stays on the hand's marker: {ex}");
                }
            }
        }

        private static bool _fingersFailed;

        private void LateUpdate()
        {
            if (!Smoking())
            {
                EndSmoke();
                return;
            }

            // until the hands are theirs there is nothing to time from
            if (!_claim.Taken && Owner != null && Controller != null)
            {
                return;
            }

            if (_startedAt < 0f)
            {
                _startedAt = Time.time;
            }

            var since = Time.time - _startedAt;
            LightUp(since);
            UprightFlames();
            if (SmokerPlugin.DebugLog.Value)
            {
                LogShoulders(since);
            }

            FollowMouth();
            ExhaleAfterDrags();
        }

        private void LightUp(float since)
        {
            if (!_struck && since >= StrikeAt)
            {
                _struck = true;
                if (Ember != null)
                {
                    Ember.SetActive(true);
                }

                var from = Cigarette != null ? Cigarette : transform;
                var plain = Tool == Tool.Disposable;
                SmokeAudio.Play(plain ? SmokeSound.Wheel : SmokeSound.MetalWheel, from, false);
                SmokeAudio.Play(plain ? SmokeSound.Ignite : SmokeSound.MetalIgnite, from, false);
            }

            ShowTool(since < ToolPutAwayAt, since >= FlameFrom && since < FlameUntil);
        }

        /// <summary>The tool shown or not, and burning or not; the lid open / cap off while lit.</summary>
        private void ShowTool(bool shown, bool flame)
        {
            if (ToolProp != null && ToolProp.gameObject.activeSelf != shown)
            {
                ToolProp.gameObject.SetActive(shown);
            }

            if (_toolFlame != null)
            {
                _toolFlame.gameObject.SetActive(shown && flame);
            }

            ToolRig?.Lit(shown && flame);
        }

        private void ExhaleAfterDrags()
        {
            if (_animator == null)
            {
                return;
            }

            var info = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (info.fullPathHash != _state)
            {
                _state = info.fullPathHash;
                _exhaled = false;
            }

            var at = _state == DragState ? DragExhaleAt : _state == LastDragState ? LastDragExhaleAt : -1f;
            if (!_struck || _exhaled || at < 0f || info.normalizedTime < at)
            {
                return;
            }

            _exhaled = true;
            SmokeAudio.Play(SmokeSound.Exhale, Cigarette != null ? Cigarette : transform, false, 0.8f);
            if (Exhale != null)
            {
                Exhale.gameObject.SetActive(true);
                ExhaleLook.Apply(Exhale);
                Exhale.Emit(Random.Range(10, 15));
            }
        }

        /// <summary>Flames burn straight up whatever the hand's lean.</summary>
        private void UprightFlames()
        {
            Upright(ToolProp, _toolFlame, _toolFx);
        }

        private static void Upright(Transform holder, Transform flame, FlameFx fx)
        {
            if (holder != null && flame != null && flame.gameObject.activeInHierarchy)
            {
                flame.rotation = Quaternion.LookRotation(UMath.Vector3Up, holder.forward);
            }

            fx?.Tick(UMath.Vector3Up);
        }

        // their mouth, from the head bone: forward along their look and a little down; the breath leaves downward too
        private const float MouthForward = 0.12f, MouthDown = 0.03f, BreathDip = 0.25f;

        /// <summary>The exhale emitter kept at their mouth, breathing out along where they look.</summary>
        private void FollowMouth()
        {
            if (Exhale == null || Owner == null || Owner.PlayerBones == null || Owner.PlayerBones.Head == null)
            {
                return;
            }

            var head = Owner.PlayerBones.Head.Original;
            if (head == null)
            {
                return;
            }

            var look = Owner.MovementContext != null ? Owner.LookDirection : UMath.Vector3Zero;
            look = UMath.SqrMagnitude(look) < 0.01f ? head.forward : UMath.Normalized(look);
            if (!BodyStage.Mouth(Owner, out var mouth, out _))
            {
                mouth = UMath.Add(UMath.Add(head.position, UMath.Mul(look, MouthForward)), UMath.Mul(UMath.Vector3Down, MouthDown));
            }

            Exhale.transform.SetPositionAndRotation(mouth, Quaternion.LookRotation(UMath.Add(look, UMath.Mul(UMath.Vector3Down, BreathDip)), UMath.Vector3Up));
        }

        // --- third-person shoulder diagnostics (the reported "shoulders look wrong"): the body's collarbones and upper
        // arms relative to the chest, just after the use starts and every 4 s, to compare with eating any other food
        private Transform[] _shoulderBones;
        private float _shoulderLogAt = -1f;
        private static readonly string[] ShoulderNames =
            { "Base HumanSpine3", "Base HumanLCollarbone", "Base HumanRCollarbone", "Base HumanLUpperarm", "Base HumanRUpperarm" };

        private void LogShoulders(float since)
        {
            if (since < 0.15f || (_shoulderLogAt >= 0f && since - _shoulderLogAt < 4f) || Owner == null)
            {
                return;
            }

            _shoulderLogAt = since;
            if (_shoulderBones == null)
            {
                _shoulderBones = new Transform[ShoulderNames.Length];
                foreach (var t in Owner.GetComponentsInChildren<Transform>(true))
                {
                    var i = System.Array.IndexOf(ShoulderNames, t.name);
                    if (i >= 0 && _shoulderBones[i] == null && !t.IsChildOf(transform))
                    {
                        _shoulderBones[i] = t;
                    }
                }
            }

            var chest = _shoulderBones[0];
            if (chest == null)
            {
                return;
            }

            var parts = new List<string>();
            for (var i = 1; i < ShoulderNames.Length; i++)
            {
                var b = _shoulderBones[i];
                if (b != null)
                {
                    var rel = (Quaternion.Inverse(chest.rotation) * b.rotation).eulerAngles;
                    parts.Add($"{ShoulderNames[i].Replace("Base Human", "")} {rel:F0}");
                }
            }

            var state = _animator != null ? _animator.GetCurrentAnimatorStateInfo(HandsLayer).normalizedTime : -1f;
            SmokerPlugin.Logger.LogInfo($"Smoker: {Owner.Profile?.Nickname ?? "observed player"} third person {since:0.0}s into the smoke " +
                                     $"(hands {state:0.00}, pose {Owner.Pose}): relative to the chest {string.Join(", ", parts)}");
        }
    }
}
