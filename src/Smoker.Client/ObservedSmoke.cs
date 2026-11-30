using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Another player smoking, seen in third person: their brand's cigarette in the right hand, their ignition
    /// tool (the one their own client picked from the same inventory) in the left hand for the light-up, lit at the
    /// moment of lighting (the Zibbo's lid open, the SurvL's cap off; for matches the box, and a match struck in the
    /// right hand and dropped once the cigarette catches), then the tip's glow and an exhale after each drag. The
    /// hands keep the game's own third-person eating animation.</summary>
    internal sealed class ObservedSmoke : MonoBehaviour
    {
        private const int HandsLayer = 1;
        private const float LightAt = 0.35f;
        private const float ToolShownUntil = 1.25f;
        private const float FlameFrom = LightAt - 0.06f, FlameUntil = LightAt + 0.6f;
        private static readonly int Drag = Animator.StringToHash("Hands.USE");
        private static readonly int LastDrag = Animator.StringToHash("Hands.USE 1");
        private const float DragExhaleAt = 0.88f;
        private const float LastDragExhaleAt = 0.98f;

        public Transform Cigarette;
        public GameObject Ember;
        public ParticleSystem Exhale;
        public Player Owner;
        public Player.MedsController Controller;
        public WeaponPrefab Prefab;
        public Tool Tool;
        public Transform ToolProp;
        public ToolLook.Rig ToolRig;
        public Transform Match;
        public Material ParticleTemplate;

        private Animator _animator;
        private float _startedAt;
        private bool _lit;
        private bool _wasInHands;
        private int _state;
        private bool _exhaled;
        private FlameFx _toolFx, _matchFx;
        private bool _matchDropped;

        public void BeginSmoke()
        {
            _animator = GetComponent<Animator>();
            _startedAt = -1f;
            _lit = false;
            _wasInHands = false;
            _state = 0;
            _exhaled = false;
            _matchDropped = false;
            _toolFlame = ToolProp != null ? ToolProp.Find("Flame") : null;
            _matchFlame = Match != null ? Match.Find("Flame") : null;
            if (Ember != null)
            {
                Ember.SetActive(false);
            }

            try
            {
                var flame = ToolProp != null ? ToolProp.Find("Flame") : null;
                _toolFx = flame != null && !Ignition.IsMatch(Tool) ? FlameFx.Attach(ToolProp, flame, ParticleTemplate, ToolRig?.Wheel) : null;
                if (_toolFx != null)
                {
                    _toolFx.Kind = ToolRig != null ? ToolRig.Flame : FlameKind.Gas;
                    _toolFx.HeightScale = 1f;
                }

                var mflame = Match != null ? Match.Find("Flame") : null;
                _matchFx = mflame != null ? FlameFx.Attach(Match, mflame, ParticleTemplate, null) : null;
                if (_matchFx != null)
                {
                    _matchFx.Kind = Tool == Tool.HuntingMatches ? FlameKind.Storm : FlameKind.Match;
                    _matchFx.LightScale = 0.8f;
                }
            }
            catch (System.Exception ex)
            {
                _toolFx = _matchFx = null;
                SmokerPlugin.Log.LogWarning($"Smoker: another player's lighter flame stays plain: {ex.Message}");
            }

            ShowTool(false, false);
            enabled = true;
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

            if (ReferenceEquals(Owner.HandsController, Controller))
            {
                _wasInHands = true;
                return true;
            }

            return !_wasInHands;
        }

        public void EndSmoke()
        {
            foreach (var part in new Component[] { Cigarette, Exhale })
            {
                if (part != null)
                {
                    part.gameObject.SetActive(false);
                }
            }

            ShowTool(false, false);
            enabled = false;
        }

        /// <summary>The tool (and match) shown or not, and burning or not; the lid open / cap off while lit.</summary>
        private void ShowTool(bool shown, bool flame)
        {
            var matches = Ignition.IsMatch(Tool);
            if (ToolProp != null && ToolProp.gameObject.activeSelf != shown)
            {
                ToolProp.gameObject.SetActive(shown);
            }

            var toolFlame = _toolFlame;
            if (toolFlame != null)
            {
                toolFlame.gameObject.SetActive(shown && flame && !matches);
            }

            ToolRig?.Lit(shown && flame);

            if (Match != null)
            {
                var m = matches && shown && !_matchDropped;
                if (Match.gameObject.activeSelf != m)
                {
                    Match.gameObject.SetActive(m);
                }

                var mf = _matchFlame;
                if (mf != null)
                {
                    mf.gameObject.SetActive(m && flame);
                }
            }
        }

        private void LateUpdate()
        {
            if (!Smoking())
            {
                EndSmoke();
                return;
            }

            if (!_wasInHands && Owner != null && Controller != null)
            {
                return;
            }

            if (_startedAt < 0f)
            {
                _startedAt = Time.time;
            }

            var since = Time.time - _startedAt;
            if (!_lit && since >= LightAt)
            {
                _lit = true;
                if (Ember != null)
                {
                    Ember.SetActive(true);
                }

                var from = Cigarette != null ? Cigarette : transform;
                if (Ignition.IsMatch(Tool))
                {
                    SmokeAudio.Play(SmokeSound.MatchStrike, from, false);
                }
                else
                {
                    var plain = Tool == Tool.Disposable;
                    SmokeAudio.Play(plain ? SmokeSound.Wheel : SmokeSound.MetalWheel, from, false);
                    SmokeAudio.Play(plain ? SmokeSound.Ignite : SmokeSound.MetalIgnite, from, false);
                }
            }

            var flameOn = since >= FlameFrom && since < FlameUntil;
            if (Match != null && Ignition.IsMatch(Tool) && !_matchDropped && since >= FlameUntil + 0.25f)
            {
                _matchDropped = true;
                if (Match.gameObject.activeInHierarchy)
                {
                    FallingMatch.Drop(Match, Vector3.zero, Tool == Tool.HuntingMatches, 5f, Tool == Tool.HuntingMatches ? FlameKind.Storm : FlameKind.Match);
                }
            }

            ShowTool(since < ToolShownUntil, flameOn);
            UprightFlames();
            if (SmokerPlugin.DebugLog.Value)
            {
                LogShoulders(since);
            }
            FollowMouth();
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

            var at = _state == Drag ? DragExhaleAt : _state == LastDrag ? LastDragExhaleAt : -1f;
            if (_lit && !_exhaled && at > 0f && info.normalizedTime >= at)
            {
                _exhaled = true;
                SmokeAudio.Play(SmokeSound.Exhale, Cigarette != null ? Cigarette : transform, false, 0.8f);
                if (Exhale != null)
                {
                    Exhale.gameObject.SetActive(true);
                    ExhaleLook.Apply(Exhale);
                    Exhale.Emit(Random.Range(10, 15));
                }
            }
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

            var parts = new System.Collections.Generic.List<string>();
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
            SmokerPlugin.Log.LogInfo($"Smoker: {Owner.Profile?.Nickname ?? "observed player"} third person {since:0.0}s into the smoke " +
                                       $"(hands {state:0.00}, pose {Owner.Pose}): relative to the chest {string.Join(", ", parts)}");
        }

        private Transform _toolFlame, _matchFlame;

        private static void Upright(Transform holder, Transform flame, FlameFx fx)
        {
            if (holder != null && flame != null && flame.gameObject.activeInHierarchy)
            {
                flame.rotation = Quaternion.LookRotation(Vector3.up, holder.forward);
            }

            fx?.Tick(Vector3.up);
        }

        private void UprightFlames()
        {
            Upright(ToolProp, _toolFlame, _toolFx);
            Upright(Match, _matchFlame, _matchFx);
        }

        private void FollowMouth()
        {
            var head = Owner != null && Owner.PlayerBones != null && Owner.PlayerBones.Head != null ? Owner.PlayerBones.Head.Original : null;
            if (Exhale == null || head == null)
            {
                return;
            }

            var look = Owner.MovementContext != null ? Owner.LookDirection : head.forward;
            if (look.sqrMagnitude < 0.01f)
            {
                look = head.forward;
            }

            look.Normalize();
            Exhale.transform.SetPositionAndRotation(head.position + look * 0.12f - Vector3.up * 0.03f,
                Quaternion.LookRotation(look - Vector3.up * 0.25f, Vector3.up));
        }
    }
}
