using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>With the tablet of TP9M Field Terminal in the hands (TabletLink): the same gestures, the arm posed by the tablet's mod from what
    /// TabletPalm answers, and from out of the view instead of from the weapon.</summary>
    internal sealed partial class ArmedSmoke
    {
        private const float TabletHomeward = 0.35f;            // the hand is this little off its place: the tablet may come back to it
        private bool _onTablet;                                // this gesture began with the tablet in the hands

        private bool _askedOnTablet;

        internal bool OnTablet => _onTablet && _phase != ArmedPhase.None;

        internal int TabletSays =>
            (HasCigarette ? TabletLink.Smoking : 0) | (!OnTablet ? 0 : TabletLink.Busy | (_w < TabletHomeward && (_phase == ArmedPhase.Home || _phase == ArmedPhase.Abort) ? TabletLink.Homeward : 0));

        internal string AskLook()
        {
            var why = !HasCigarette || _discardDue || _cancelled ? "it's on its way out" : _endsAt - Time.time <= ArmedSchedule.Room ? "too little of it left"
                : OnTablet && _gesture == ArmedGesture.Inspect ? "already looking at it" : null;
            if (why == null)
            {
                _asked = _askedOnTablet = true;
                _askedUntil = Time.time + 8f;
            }

            return why;
        }

        /// <summary>The left arm is well and the body does nothing that needs it. Whether the tablet can spare the hand its own mod says.</summary>
        private bool CanOnTablet(out string why)
        {
            var mc = _player.MovementContext;
            why = _third ? "seen from outside"
                : !TabletLink.Free ? "the tablet is in the left hand"
                : _player.IsInventoryOpened ? "inventory open"
                : _player.LeftHandInteractionTarget != null ? "the left hand is on a door"
                : mc == null ? "no movement context"
                : mc.IsSprintEnabled ? "sprinting"
                : mc.CurrentState == null || mc.CurrentState.Name != EPlayerState.Idle && mc.CurrentState.Name != EPlayerState.Run ? MovingAs(mc.CurrentState?.Name)
                : mc.PlayerAnimator != null && mc.PlayerAnimator.AnimatedInteractions != null && mc.PlayerAnimator.AnimatedInteractions.IsInteractionPlaying ? "an interaction is playing"
                : _player.ActiveHealthController != null && _player.ActiveHealthController.IsBodyPartDestroyed(EBodyPart.LeftArm) ? "left arm destroyed"
                : null;
            return why == null;
        }

        /// <summary>Update's own way while the tablet is in the hands. False: there is none.</summary>
        private bool StepTablet(float now)
        {
            _onTablet &= _phase != ArmedPhase.None;
            if (TabletLink.Holds == 0)
            {
                if (_askedOnTablet)
                {
                    _asked = _askedOnTablet = false;       // (put away before it was granted: not with the weapon then)
                }

                if (_onTablet)
                {
                    TabletGone();
                    return true;
                }

                return false;
            }

            if (!_onTablet && _phase != ArmedPhase.None)
            {
                // the weapon goes away for the tablet: put back in the lips, never dropped
                if (_phase != ArmedPhase.Abort && _phase != ArmedPhase.Rescue && _phase != ArmedPhase.Home)
                {
                    Abort("the tablet comes out", false);
                }

                return true;
            }

            var able = CanOnTablet(out var why);
            if (_phase != ArmedPhase.None)
            {
                if (!able && _phase != ArmedPhase.Abort && _phase != ArmedPhase.Rescue)
                {
                    Abort(why, _phase == ArmedPhase.Home);
                }

                return true;
            }

            if (_lowerWanted || _lowering)
            {
                StepLower(now);
                return true;
            }

            if (!_discardDue && now >= _endsAt)
            {
                _discardDue = true;
                Note("burnt down: discarding at the next safe moment");
            }

            var look = _asked && now < _askedUntil;
            var due = _discardDue || _endsAt - now > ArmedSchedule.Room && (look || now >= _nextGestureAt);
            if (!due || !_cancelled && (now - _lastGestureEnd <= 1.5f || _puffs.Busy))
            {
                return true;
            }

            TabletLink.Want(look || _cancelled);        // (and no new draw from the lips once it makes room: PoseCigarette)
            if (able)
            {
                _onTablet = true;
                Begin(_discardDue ? ArmedGesture.Discard : look ? ArmedGesture.Inspect : PickGesture(now));
            }

            return true;
        }

        /// <summary>Its hands are gone from one frame to the next (the raid's end, a new body): the cigarette is back in the lips.</summary>
        private void TabletGone()
        {
            Note($"the tablet is gone in {_phase}");
            _puffs?.Cut(Time.time);
            if (_inHand && _isDiscard)
            {
                Drop();
            }
            else if (_inHand)
            {
                BackToLips();
            }

            FinishGesture();
        }

        /// <summary>TabletLink.Palm.</summary>
        internal bool TabletPalm(float[] from, float[] to)
        {
            if (!OnTablet || _palm == null)
            {
                return false;
            }

            ResolveHead();                  // (the camera has moved since)
            if (_head == null || !GesturePose(out var pos, out var rot) || _w <= 0f)
            {
                return false;
            }

            var q = _head.rotation;
            var axis = SquashAxis;
            var k = SquashK;
            var away = Away();
            var head = _head.position;
            var wait = ArmedGrip.Unsquash(UMath.Sub(new Vector3 { x = from[0], y = from[1], z = from[2] }, head), axis, k);
            var waits = new Quaternion { x = from[3], y = from[4], z = from[5], w = from[6] };
            var wrist = UMath.Lerp(wait, UMath.Sub(pos, head), _w);
            var palm = ArmedGrip.Turned(_fit, waits, rot, q, ArmedGrip.Turn(_w));

            // the arm as SteerArm has it, but wholly the hold's own: there is no weapon it would leave from
            var hang = q * ArmedGrip.Hang;
            var shift = UMath.Mul(q * ArmedGrip.Root, ArmedGrip.ArmShare(_w));
            var shoulder = UMath.Add(ArmedGrip.Unsquash(UMath.Sub(new Vector3 { x = from[7], y = from[8], z = from[9] }, head), axis, k), shift);
            var swing = ArmedGrip.HoldSwing(_fit, away);
            FindDigits();
            var mid = _digits[2, 0];
            var before = palm;
            _foldLimit = UMath.MoveTowards(_foldLimit, _isDiscard ? ArmedGrip.TossFold : _gesture == ArmedGesture.Inspect ? ArmedGrip.LookFold : ArmedGrip.OutFold,
                Time.deltaTime * 90f);
            if (mid != null)
            {
                ArmedGrip.Straighten(shoulder, from[10], from[11], hang, swing, UMath.Normalized(Quaternion.Inverse(_palm.rotation) * UMath.Sub(mid.position, _palm.position)),
                    ArmedGrip.GripPoint(_fit), _foldLimit, away * ArmedGrip.ArmShare(_w), ref wrist, ref palm);
            }

            _eased = Quaternion.Inverse(q) * (palm * Quaternion.Inverse(before)) * q;
            _steered = wrist;
            _steeredFrame = Time.frameCount;

            var elbow = UMath.Sub(ArmedGrip.GoalFor(shoulder, wrist, hang, swing), shoulder);
            var drawn = UMath.Add(head, ArmedGrip.Squash(wrist, axis, k));
            to[0] = drawn.x;
            to[1] = drawn.y;
            to[2] = drawn.z;
            to[3] = palm.x;
            to[4] = palm.y;
            to[5] = palm.z;
            to[6] = palm.w;
            to[7] = _w;
            to[8] = elbow.x;
            to[9] = elbow.y;
            to[10] = elbow.z;
            to[11] = shift.x;
            to[12] = shift.y;
            to[13] = shift.z;
            return true;
        }
    }
}
