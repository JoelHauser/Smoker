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

        private SmokeEvents _live;
        private Animator _animator;
        private Transform _cigarette, _ember, _head, _facing;
        private ParticleSystem _exhale;
        private CigaretteBurn _burn;
        private int _draws, _exhales;
        private bool _hasThirdPerson;

        public void Begin(SmokeEvents live, Animator animator, Transform cigarette, ParticleSystem exhale, Transform head, Transform facing)
        {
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
            enabled = false;
        }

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
                if (shown)
                {
                    _animator.CrossFadeInFixedTime(UseState, DrawBlend, HandsLayer, 0f);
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
