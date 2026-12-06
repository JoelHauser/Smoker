using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The Overall tab's character smoking along with you (no weapon up: the pack is the item in your hands, which the preview
    /// copies). Dressed by HandsSetup.DressPreview as another player's smoke is: your cigarette in its right hand, the game's
    /// third-person controller on the menu body's IK.
    ///
    /// What it shows is the smoke in your hands, read each frame (SmokeEvents, read only): the same brand, wear, burn, ash and coal
    /// (CigaretteBurn.CopyTo), unlit until yours is lit, gone once yours is thrown or handed to the lips. Each drag you begin, the body
    /// raises the cigarette to its mouth (the game's third-person use clip, the one other players are seen with), and each breath out
    /// leaves its mouth. It is a representation, not a copy of your first-person animation: those clips are authored for the
    /// first-person arms and camera and can't drive the menu body; the drags line up, the in-between poses don't.
    ///
    /// No sound, nothing taken or applied: closing the tab (PlayerModelLoader.Clear) undresses the prefab before it goes back to the pool,
    /// and reopening it dresses a new copy that catches up at once.</summary>
    internal sealed class PreviewSmoke : MonoBehaviour
    {
        private const int HandsLayer = 1;
        private static readonly int UseState = Animator.StringToHash("Hands.USE");
        private static readonly int ThirdPersonParam = Animator.StringToHash("ThirdPerson");
        private const float DrawBlend = 0.2f;

        // the exhale from the menu body's head bone: forward and a little down, as ObservedSmoke does for other players
        private const float MouthForward = 0.11f, MouthDown = 0.035f, BreathDip = 0.25f;

        // The menu body has no meds/food states of its own (in raid the body's meds layer moves the weapon root): the snack's markers
        // land at the hips (Joel 2026-12-06 screenshot, client 26). So the hands are placed here, in the body's frame, just before the
        // menu poser solves its IK (MenuPlayerPoser.LateUpdate prefix): the right hand holds it in front of the chest and brings it to
        // the mouth at each of your drags, the left hangs at the side. Head-relative metres: up, forward, right.
        private static readonly Vector3 RightRest = new Vector3(-0.34f, 0.28f, 0.09f);   // (0.24 forward pressed the fist into the chest: Joel's client 28 screenshot)
        private static readonly Vector3 CigaretteOut = new Vector3(0.28f, -0.22f, 1f);    // at a drag, from the lips: right, up, forward
        private const float LipsGrip = 0.006f;                                            // the filter this far between the lips
        private static readonly Vector3 LeftRest = new Vector3(-0.64f, 0.05f, -0.21f);
        private const float RaiseSeconds = 0.6f, HoldSeconds = 1.3f, LowerSeconds = 0.7f;

        internal static readonly System.Collections.Generic.List<PreviewSmoke> Active = new System.Collections.Generic.List<PreviewSmoke>();
        private Transform _rightMarker, _leftMarker, _rightBend, _leftBend;
        private static readonly Vector3 RightElbow = new Vector3(-0.50f, -0.12f, 0.36f);
        private static readonly Vector3 LeftElbow = new Vector3(-0.48f, -0.08f, -0.34f);
        private Quaternion _rightTurn, _leftTurn;     // the hands' orientation in the body's frame, as the snack's pose first had them
        private bool _turnsKnown;
        private float _raiseAt = -10f;

        private SmokeEvents _live;
        private Animator _animator;
        private Transform _cigarette, _ember, _head, _facing;
        private ParticleSystem _exhale;
        private CigaretteBurn _burn;
        private int _draws, _exhales;
        private bool _hasThirdPerson;

        public void Begin(SmokeEvents live, Animator animator, Transform cigarette, ParticleSystem exhale, Transform head, Transform facing,
            Transform rightMarker, Transform leftMarker, Transform rightBend, Transform leftBend)
        {
            _rightMarker = rightMarker;
            _leftMarker = leftMarker;
            _rightBend = rightBend;
            _leftBend = leftBend;
            _turnsKnown = false;
            _raiseAt = -10f;
            if (!Active.Contains(this))
            {
                Active.Add(this);
            }

            _live = live;
            _facing = facing;
            _animator = animator;
            _cigarette = cigarette;
            _exhale = exhale;
            _head = head;
            _ember = cigarette.Find("Ember");
            _burn = CigaretteBurn.For(cigarette, PropKit.Cigarette.transform);
            _draws = live.Draws;
            _exhales = live.Exhales;
            _hasThirdPerson = false;
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == ThirdPersonParam && p.type == AnimatorControllerParameterType.Float)
                {
                    _hasThirdPerson = true;
                }
            }

            if (_exhale != null)
            {
                _exhale.gameObject.SetActive(false);
            }

            enabled = true;
            ThirdPerson();
            Follow();
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: Overall tab: the character smokes along ({(live.CigaretteAway ? "no cigarette in the hands now" : live.EmberShown ? "lit" : "not lit yet")}, " +
                                         $"third-person controller {(_hasThirdPerson ? "on" : "without its ThirdPerson parameter")}, head {(head != null ? "found" : "missing")})");
            }
        }

        /// <summary>Let go: the cigarette and breath hidden, nothing followed. The props themselves are removed by HandsSetup.UndressPreview.</summary>
        public void End()
        {
            if (_cigarette != null)
            {
                _cigarette.gameObject.SetActive(false);
            }

            if (_exhale != null)
            {
                _exhale.gameObject.SetActive(false);
            }

            if (_hasThirdPerson && _animator != null)
            {
                _animator.SetFloat(ThirdPersonParam, 0f);      // (this animator goes back to the pool the first-person hands come from)
            }

            _live = null;
            _burn = null;
            Active.Remove(this);
            enabled = false;
        }

        /// <summary>The menu poser this preview's hands are on (its root is the facing we were given).</summary>
        internal bool On(Transform poser) => _facing != null && ReferenceEquals(_facing, poser);

        /// <summary>MenuPlayerPoser.LateUpdate prefix: the IK markers where the hands should be this frame.</summary>
        internal void PlaceHands()
        {
            if (_live == null || _head == null || _facing == null || _rightMarker == null)
            {
                return;
            }

            var body = Quaternion.LookRotation(Vector3.ProjectOnPlane(_facing.forward, Vector3.up).normalized, Vector3.up);
            if (!_turnsKnown)
            {
                var back = Quaternion.Inverse(body);
                _rightTurn = back * _rightMarker.rotation;
                _leftTurn = _leftMarker != null ? back * _leftMarker.rotation : Quaternion.identity;
                _turnsKnown = true;
            }

            var raise = 0f;
            var since = Time.time - _raiseAt;
            if (since >= 0f && !_live.CigaretteAway)
            {
                raise = since < RaiseSeconds ? Ease(since / RaiseSeconds)
                    : since < RaiseSeconds + HoldSeconds ? 1f
                    : since < RaiseSeconds + HoldSeconds + LowerSeconds ? 1f - Ease((since - RaiseSeconds - HoldSeconds) / LowerSeconds)
                    : 0f;
            }

            // At the mouth the hand goes wherever puts the cigarette's filter at the lips, the cigarette pointing out and down from
            // them (Joel's client 30 screenshot: a fixed hand place put the fist on the chin and the cigarette out of sight).
            var restRot = body * _rightTurn;
            var rot = restRot;
            var pos = At(body, RightRest);
            if (raise > 0f && _cigarette != null)
            {
                var forward = body * Vector3.forward;
                var cigDir = restRot * (_cigarette.localRotation * Vector3.forward);
                var want = body * CigaretteOut.normalized;
                var mouthRot = Quaternion.FromToRotation(cigDir, want) * restRot;
                rot = Quaternion.Slerp(restRot, mouthRot, raise);
                _rightMarker.rotation = rot;
                var lips = _head.position + forward * MouthForward + Vector3.down * MouthDown - want * LipsGrip;
                var mouthPos = lips - _rightMarker.TransformVector(_cigarette.localPosition);
                pos = Vector3.Lerp(pos, mouthPos, raise);
            }

            _rightMarker.SetPositionAndRotation(pos, rot);
            if (_leftMarker != null)
            {
                _leftMarker.SetPositionAndRotation(At(body, LeftRest), body * _leftTurn);
            }

            // the elbows: out and down behind the hands, as the poser blends its bend goals toward these
            if (_rightBend != null)
            {
                _rightBend.position = At(body, RightElbow);
            }

            if (_leftBend != null)
            {
                _leftBend.position = At(body, LeftElbow);
            }
        }

        private Vector3 At(Quaternion body, Vector3 upForwardRight) =>
            _head.position + Vector3.up * upForwardRight.x + body * new Vector3(upForwardRight.z, 0f, upForwardRight.y);

        private static float Ease(float u) => u * u * (3f - 2f * u);

        private void ThirdPerson()
        {
            if (_hasThirdPerson && _animator != null)
            {
                _animator.SetFloat(ThirdPersonParam, 1f);
            }
        }

        private void LateUpdate() => Follow();

        private void Follow()
        {
            if (_live == null || _live.Over || _cigarette == null || _animator == null)
            {
                End();
                return;
            }

            ThirdPerson();          // (the menu poser sets its own parameters on this animator; ours is kept)
            var shown = !_live.CigaretteAway;
            if (_cigarette.gameObject.activeSelf != shown)
            {
                _cigarette.gameObject.SetActive(shown);
            }

            var burn = _live.BurnNow;
            if (shown && burn != null && _burn != null)
            {
                burn.CopyTo(_burn);
            }

            if (_ember != null && _ember.gameObject.activeSelf != (shown && _live.EmberShown))
            {
                _ember.gameObject.SetActive(shown && _live.EmberShown);
            }

            if (_live.Draws != _draws)
            {
                _draws = _live.Draws;
                if (shown && (_rightMarker == null || Time.time - _raiseAt > RaiseSeconds + HoldSeconds))
                {
                    _raiseAt = Time.time;
                }
            }

            if (_live.Exhales != _exhales)
            {
                _exhales = _live.Exhales;
                Breathe();
            }
        }

        private void Breathe()
        {
            if (_exhale == null || _head == null)
            {
                return;
            }

            var look = _facing != null ? _facing.forward : _head.forward;      // (the menu body's root faces where it looks; a bone's axes needn't)
            _exhale.transform.SetPositionAndRotation(_head.position + look * MouthForward + Vector3.down * MouthDown,
                Quaternion.LookRotation(look + Vector3.down * BreathDip, Vector3.up));
            _exhale.gameObject.SetActive(true);
            ExhaleLook.Apply(_exhale);
            _exhale.Emit(Random.Range(10, 15));
        }

        private void OnDisable()
        {
            if (_exhale != null)
            {
                _exhale.Clear();
            }
        }
    }
}
