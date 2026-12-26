using System;
using System.Collections.Generic;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The mode toggle key mid-smoke (SmokeSwitch), the hands' side of it.
    /// Weapon up: in the light-up before its handoff, this smoke simply becomes armed (the light-up stays in the middle of the mouth; the
    /// lips take the cigarette to the armed corner after the handoff). Past it, at the next drag that has the cigarette at the lips: the same
    /// takeover as the light-up's handoff, from the smoking clip.
    /// Weapon down (a resume: the pack used again for an armed cigarette): no light-up. The smoking clip is entered on a drag straight from
    /// the off-screen pose, the hands' own cigarette hidden; the armed one is eased to the middle of the lips, and when the drag's hand
    /// reaches it the burn and look move onto the hands' cigarette and the armed session ends.</summary>
    internal sealed partial class SmokeEvents
    {
        /// <summary>The hands coming up for the armed cigarette, on top of the rest of its burn (SmokeDurationPatch).</summary>
        public const float ResumeRaiseSeconds = 1.5f;
        private const float ResumeBlend = 0.45f;
        private const float ResumeReachLeft = 0.12f;      // of the drag's length before its lips point: where the pickup enters it          // real seconds from the off-screen pose into the drag
        private const float ResumeLongest = 4f;           // the hand never came within reach: it takes it where it is
        private const float LipsNear = 0.012f;
        private const float PullFrom = 0.06f;            // weapon down: the hands' cigarette this near, the lips' one starts into its fingers            // the drag's cigarette this close to its place in the lips: there
        private const float SwitchArmedLongest = 25f;     // no drag came that near: a looser test from then on

        /// <summary>This smoke is an armed cigarette smoked on with the weapon down (HandsSetup), or null.</summary>
        public SmokeSwitch.Resume Resume;
        private int _resumeStep;                          // 0 entering the smoke, 1 the hand on its way to the lips, 2 done
        private float _resumeAt;
        private float _resumeBegan;
        private float _resumeNearest = float.MaxValue;
        private bool _resumeZeroed;
        private readonly List<Renderer> _hiddenForResume = new List<Renderer>();

        private bool _armedBySwitch;                      // armed by the toggle mid-smoke: no side move in the light-up, the lips do it
        private bool _switchArmed;                        // weapon up asked for while smoking: at the next drag at the lips
        private float _switchAskedAt;
        private bool _lipsKnown;
        private Vector3 _lipsInHead;                      // where the lips held it at the handoff (camera axes, true metres)
        private Quaternion _lipsRotInHead = UMath.QuaternionIdentity;   // and at what angle

        /// <summary>The light-up moves to the side of the mouth (armed from its start).</summary>
        private bool SideArmed => Armed && !_armedBySwitch && !Kind.IsCigar;     // (a cigar is lit in the middle too: the lips take it to the side after)

        /// <summary>The hands haven't taken the armed cigarette yet: nothing of the hands' own one burns or shows.</summary>
        private bool ResumeWaiting => Resume != null && _resumeStep < 2;

        /// <summary>Smoking (past the light-up, not ending): the left hand holds nothing and may reach for a door (DoorReach).</summary>
        internal bool LeftHandFree =>
            SmokingNow && _animator != null && _animator.GetCurrentAnimatorStateInfo(HandsLayer).fullPathHash == UseState && !ResumeWaiting;

        /// <summary>A smoke in the hands that could still change over.</summary>
        public bool SmokingNow => _open && isActiveAndEnabled && !_ending && !_handedOff && !_released && Cigarette != null;

        private void BeginSwitch()
        {
            ShowResumeHidden();
            _resumeStep = 0;
            _resumeAt = -1f;
            _resumeBegan = Time.time;
            _resumeZeroed = false;
            _armedBySwitch = false;
            _switchArmed = false;
            _fastLower = false;
            _lipsKnown = false;
            if (Resume != null)
            {
                _handoffPassed = true;          // (no light-up: its cancel paths and its burn budget don't apply)
                _cigOut = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: weapon down: the hands come up for the armed cigarette ({Resume.Seconds:0.0}s of it left, grip {Grip})");
            }
        }

        private void RememberLips()
        {
            if (Cigarette != null && TrueLength.DrawnInHead(Cigarette, out var pos, out var rot))
            {
                _lipsInHead = pos;
                _lipsRotInHead = rot;
                _lipsKnown = true;
            }
        }

        /// <summary>The toggle key, weapon up. Null when it goes ahead (now or at the next drag), else why not.</summary>
        internal string SwitchToArmed()
        {
            if (Armed || _switchArmed)
            {
                return null;
            }

            if (ResumeWaiting)
            {
                return "the hands are still taking it";
            }

            if (!SmokingNow || _cancel != CancelStep.None || PlayingDiscard() || Owner == null || _animator == null)
            {
                return "it's on its way out";
            }

            var gun = Owner.LastEquippedWeaponOrKnifeItem?.TryCast<Weapon>();
            if (gun == null || !Owner.IsItemCanBeEquipped(gun))
            {
                return "no gun to bring up";
            }

            var mc = Owner.MovementContext;
            if (mc != null && (mc.LeftStanceEnabled || mc.IsInMountedState))
            {
                return "the weapon can't stay up like this";
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (state.fullPathHash == LightState && !_handoffPassed)
            {
                Armed = true;
                _armedBySwitch = true;
                SmokerPlugin.Logger.LogInfo("Smoker: weapon up asked for in the light-up: armed from its handoff");
                return null;
            }

            if (_lastLeftAt >= 0f && SecondsLeft() - Lead() < 8f)
            {
                return "it's almost finished";
            }

            _switchArmed = true;
            _switchAskedAt = Time.time;
            var how = HurryToDrag();
            SmokerPlugin.Logger.LogInfo($"Smoker: weapon up asked for while smoking: {how}");
            return null;
        }

        private const float SwitchBlend = 0.3f;          // real seconds from wherever the hand is into the drag (the resume uses 0.45 from off-screen)

        /// <summary>Joel 2026-12-06: weapon up has to be quick, not wait for the next drag the smoke would choose. An idle (or a drag
        /// too far along to still reach the lips) is cut short: into a drag now; a drag on its way to the lips is let reach them.</summary>
        private string HurryToDrag()
        {
            if (_segments == null || _segments.Length == 0 || _animator == null)
            {
                return "at the next drag with the cigarette at the lips (no segment table)";
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (state.fullPathHash != UseState || _animator.IsInTransition(HandsLayer))
            {
                return "at the next drag with the cigarette at the lips (the hands are between clips)";
            }

            var total = _segments[_segments.Length - 1].End;
            if (_current >= 0)
            {
                var s = _segments[_current];
                if (s.Hold || s.GripIn || s.GripOut)
                {
                    return $"at the next drag with the cigarette at the lips ({s.Name} can't be cut)";
                }

                if (s.Drag)
                {
                    var at = UMath.Repeat(state.normalizedTime, 1f) * total;
                    var into = s.End > s.Start ? (at - s.Start) / (s.End - s.Start) : 1f;
                    var lips = LipsFraction(s.Name, out var learned);
                    if (into >= lips - LipsEarly && into < 0.55f)
                    {
                        return $"on this drag ({s.Name}, {into:0.00} through, at the lips from {lips:0.00})";
                    }

                    if (into < lips - LipsEarly)
                    {
                        return JumpToLips(_current, state, total, $"{s.Name} at {into:0.00}", learned);     // (the rest of its reach skipped)
                    }
                }
            }

            var drag = PickResumeDrag();
            if (drag < 0 || total <= 0f)
            {
                return "at the next drag with the cigarette at the lips (no drag in the table)";
            }

            LipsFraction(_segments[drag].Name, out var known);
            return JumpToLips(drag, state, total, _current >= 0 ? _segments[_current].Name + " cut short" : "-", known);
        }

        // Where in each drag the cigarette reaches the lips (the fraction of the segment its draw starts at: LearnLips, from every
        // drag smoked), so weapon up can go straight to the lips instead of playing the reach (Joel 2026-12-06: still slow).
        private static readonly Dictionary<string, float> LipsAt = new Dictionary<string, float>();
        private const float LipsGuess = 0.3f, LipsEarly = 0.06f;

        private float LipsFraction(string segment, out bool learned)
        {
            learned = LipsAt.TryGetValue(SmokeClipName + "/" + segment, out var f);
            return learned ? f : LipsGuess;
        }

        private void LearnLips()
        {
            if (_segments == null || _current < 0 || _current >= _segments.Length || !_segments[_current].Drag || _animator == null ||
                Time.time - _jumpedAt < 0.5f)
            {
                return;         // (a drag just jumped into can start its draw anywhere: not a measure)
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (state.fullPathHash != UseState)
            {
                return;
            }

            var s = _segments[_current];
            var total = _segments[_segments.Length - 1].End;
            var into = s.End > s.Start ? (UMath.Repeat(state.normalizedTime, 1f) * total - s.Start) / (s.End - s.Start) : -1f;
            if (into > 0.02f && into < 0.9f)
            {
                LipsAt[SmokeClipName + "/" + s.Name] = into;
            }
        }

        private string JumpToLips(int drag, AnimatorStateInfo state, float total, string from, bool learned)
        {
            var s = _segments[drag];
            var f = UMath.Max(0f, LipsFraction(s.Name, out _) - LipsEarly);
            _current = drag;
            _lastDrag = s.Name;
            _history.Add(s.Name);
            _prevIdle = false;
            _jumpedAt = Time.time;
            VirtualOverride.CrossFade(_animator, UseState, SwitchBlend / UMath.Max(VirtualOverride.StateLength(_animator, state), 0.1f), HandsLayer, (s.Start + f * (s.End - s.Start)) / total);
            return $"{from}: into {s.Name} at {f:0.00} (the lips {(learned ? "as measured" : "guessed")}) now";
        }

        private void StepSwitch()
        {
            try
            {
                if (Resume != null && _resumeStep < 2)
                {
                    StepResume();
                }
                else if (_switchArmed)
                {
                    StepSwitchArmed();
                }
                else if (_afterGiveUntil > 0f)
                {
                    WatchAfterGive();
                }
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: changing over mid-smoke failed: {ex}");
                _switchArmed = false;
                if (ResumeWaiting)
                {
                    _resumeStep = 2;
                    ShowResumeHidden();
                    SmokeSwitch.Done();
                }
            }
        }

        // --- weapon up, mid-smoke --------------------------------------------------------------------------------------------
        private void StepSwitchArmed()
        {
            if (_handedOff || _ending || _released || _cancel != CancelStep.None || PlayingDiscard() || Cigarette == null)
            {
                _switchArmed = false;
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (state.fullPathHash != UseState || _animator.IsInTransition(HandsLayer) || _current < 0 || _segments == null || !_segments[_current].Drag)
            {
                return;
            }

            if (!TrueLength.DrawnInHead(Cigarette, out var pos, out _))
            {
                return;
            }

            var mouth = _lipsKnown ? _lipsInHead : (Vector3)ArmedSide.Mouth;
            var near = _lipsKnown && Time.time - _switchAskedAt < SwitchArmedLongest ? LipsNear : 0.03f;
            if (UMath.Distance(pos, mouth) > near)
            {
                return;
            }

            var med = UseEffect();
            if (med == null || med.State != EEffectState.Started)
            {
                return;
            }

            _switchArmed = false;
            _armedBySwitch = true;
            Armed = true;
            var seconds = UMath.Max(6f, SecondsLeft() - (DiscardLeadClip - DiscardReleaseClip) / UMath.Max(_speed, 0.1f));
            if (!TakeOverArmed(med, seconds, AbortState, "weapon up mid-smoke: the cigarette stays in the lips, the weapon comes back"))
            {
                Armed = false;
                _armedBySwitch = false;
                SmokeStart.Say("Couldn't bring the weapon up: still smoking with both hands.", false);
            }
        }

        // --- weapon down: the hands take the armed cigarette ----------------------------------------------------------------
        private void StepResume()
        {
            var med = UseEffect();
            if (med != null && !_resumeZeroed)
            {
                // (no energy or water from this use: the cigarette gave its own when it went armed)
                med._energyPoints = 0f;
                med._hydrationPoints = 0f;
                _resumeZeroed = true;
            }

            var from = Resume.From;
            if (from == null || !Il2CppHelpers.Same(ArmedSmoke.Current, from) || !from.HasCigarette)
            {
                // (it fell meanwhile: a covered mouth, death) nothing to take: the hands go down again
                SmokerPlugin.Logger.LogInfo("Smoker: weapon down: the armed cigarette is gone, the hands go down");
                _resumeStep = 2;
                SmokeSwitch.Done();
                _released = true;
                Cancel(_animator.GetCurrentAnimatorStateInfo(HandsLayer).fullPathHash == UseState ? AbortState : AbortLightState, "the cigarette is gone");
                Controller?.Remove();
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(HandsLayer);
            if (_resumeStep == 0)
            {
                HideForResume();            // (from the first frame: the hands' own fresh cigarette never shows)
                // the light-up's state as the hands spawn; anything else for a second (a state the game put first): into the smoke anyway
                var waited = Time.time - _resumeBegan > 1f;
                if (state.fullPathHash != LightState && !waited || _animator.IsInTransition(HandsLayer) && !waited)
                {
                    return;
                }

                var clip = ClipLibrary.Get(SmokeClipName);
                if (_segments == null && clip != null)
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

                // a cigar waits in the lips and the hand comes in from the side for it: a drag's own reach comes up through the middle of the
                // view (Joel: "looks weird")
                var teeth = Kind.IsCigar && _segments != null ? Array.FindIndex(_segments, x => string.Equals(x.Name, "teeth", StringComparison.OrdinalIgnoreCase)) : -1;
                _resumeInTeeth = teeth >= 0;
                var drag = _resumeInTeeth ? teeth : PickResumeDrag();
                var total = _segments != null && _segments.Length > 0 ? _segments[_segments.Length - 1].End : 0f;
                _smokeEntered = true;
                _prevIdle = false;
                if (drag >= 0 && total > 0f)
                {
                    _current = drag;
                    _lastDrag = _segments[drag].Name;
                    _history.Add(_segments[drag].Name);
                    // into the drag part-way up its reach, not from its start (Joel 2026-12-06: the switch down "a bit clunky": the hand
                    // took ~1 s to come for it): the blend from off-screen is the reach
                    var seg = _segments[drag];
                    var into = _resumeInTeeth ? TeethHandAway : UMath.Max(0f, LipsFraction(seg.Name, out _) - ResumeReachLeft);
                    _jumpedAt = Time.time;
                    VirtualOverride.CrossFade(_animator, UseState, ResumeBlend / UMath.Max(VirtualOverride.StateLength(_animator, state), 0.1f), HandsLayer, (seg.Start + into * (seg.End - seg.Start)) / total);
                }
                else
                {
                    _smokeEntered = false;      // (no table: the smoke picks its first segment as after a light-up)
                    VirtualOverride.CrossFade(_animator, UseState, ResumeBlend / UMath.Max(VirtualOverride.StateLength(_animator, state), 0.1f), HandsLayer, 0f);
                }

                from.ToCentre();
                _resumeOver = 0f;
                _resumeNearest = float.MaxValue;
                _resumeStep = 1;
                _resumeAt = Time.time;
                SmokerPlugin.Logger.LogInfo($"Smoker: weapon down: into the smoke on {(drag >= 0 ? _segments[drag].Name : "its start")}");
                return;
            }

            var since = Time.time - _resumeAt;
            var d = UMath.Distance(TrueLength.DrawnPosition(Cigarette), from.LipsPosition);
            if (_resumeInTeeth)
            {
                // the hands' own is in the lips already, the hand still out of view: the armed one goes over to it there
                var over = UMath.InverseLerp(ResumeBlend, ResumeBlend + TeethTake, since);
                from.PullToward(Cigarette, over);
                if (over < 1f || _resumeOver < 1f)
                {
                    _resumeOver = over;         // (one frame drawn all the way there first)
                    return;
                }

                TakeResumed(from, d, since);
                return;
            }

            from.PullToward(Cigarette, since > ResumeBlend * 0.5f ? UMath.InverseLerp(PullFrom, 0.012f, d) : 0f);
            // (each drag holds it its own way: one that comes no nearer than 15 mm is taken at its nearest, once it starts to leave)
            var leaving = since > ResumeBlend && _resumeNearest < 0.04f && d > _resumeNearest + 0.003f;
            _resumeNearest = since > ResumeBlend ? UMath.Min(_resumeNearest, d) : float.MaxValue;
            if (!(since > ResumeBlend && d < 0.015f) && !leaving && since < ResumeLongest)
            {
                return;
            }

            TakeResumed(from, d, since);
        }

        private const float TeethHandAway = 0.52f;       // of the "teeth" segment (cigar.py seg_teeth): the draw done, the hand out of view and about to come
        private const float TeethTake = 0.45f;           // real seconds the lips' cigar takes to lie as the hands' one does
        private bool _resumeInTeeth;
        private float _resumeOver;

        private void TakeResumed(ArmedSmoke from, float d, float since)
        {
            from.CentrePose(out var centrePos, out var centreRot);       // (before the session ends: the lips' pose, not the drag's)
            var burn = from.GiveToHands(Cigarette);
            if (burn != null)
            {
                _burn = burn;
            }

            ShowResumeHidden();
            _resumeStep = 2;
            SmokeSwitch.Done();
            _afterGiveUntil = Time.time + 0.6f;
            _afterGiveFrames = _afterGiveUnseen = 0;
            _afterGivePaper = null;
            _lipsInHead = centrePos;
            _lipsRotInHead = centreRot;
            _lipsKnown = true;
            SmokerPlugin.Logger.LogInfo($"Smoker: weapon down: the hand took it {d * 1000f:0} mm from where the lips held it, {since:0.00}s after the hands came");
        }

        // the hands' cigarette just after it took the armed one's burn: drawn every frame? (Joel: "the cig briefly disappears")
        private float _afterGiveUntil;
        private int _afterGiveFrames, _afterGiveUnseen;
        private Renderer _afterGivePaper;

        private void WatchAfterGive()
        {
            if (Cigarette == null)
            {
                _afterGiveUntil = 0f;
                return;
            }

            if (_afterGivePaper == null)
            {
                var part = Hierarchy.Find(Cigarette, "Paper");
                _afterGivePaper = part != null ? part.GetComponent<Renderer>() : null;
            }

            _afterGiveFrames++;
            if (_afterGivePaper != null && (!_afterGivePaper.enabled || !_afterGivePaper.gameObject.activeInHierarchy || !_afterGivePaper.isVisible))
            {
                _afterGiveUnseen++;
            }

            if (Time.time >= _afterGiveUntil)
            {
                _afterGiveUntil = 0f;
                SmokerPlugin.Logger.LogInfo($"Smoker: weapon down: the hand's cigarette went unseen {_afterGiveUnseen} of {_afterGiveFrames} frames in the 0.6 s after it took it" +
                                         (_afterGivePaper == null ? " (no Paper found)" : ""));
            }
        }

        /// <summary>A drag to come up on (the hands taking the armed cigarette, or weapon up straight to the lips). Any of the library's
        /// drags, never the one used last time (Joel 2026-12-06: "it seems like its always the same grip": it was always Classic).</summary>
        private int PickResumeDrag()
        {
            if (_segments == null)
            {
                return -1;
            }

            var drags = new List<int>();
            for (var i = 0; i < _segments.Length; i++)
            {
                if (_segments[i].Drag)
                {
                    drags.Add(i);
                }
            }

            if (drags.Count == 0)
            {
                return -1;
            }

            if (drags.Count > 1)
            {
                drags.RemoveAll(i => string.Equals(_segments[i].Name, _lastSwitchDrag, StringComparison.OrdinalIgnoreCase));
            }

            var pick = drags[UnityEngine.Random.Range(0, drags.Count)];
            _lastSwitchDrag = _segments[pick].Name;
            return pick;
        }

        private static string _lastSwitchDrag;

        private void HideForResume()
        {
            if (Cigarette == null || _hiddenForResume.Count > 0)
            {
                return;
            }

            foreach (var r in Cigarette.GetComponentsInChildren<Renderer>(true))
            {
                if (r.enabled)
                {
                    r.enabled = false;
                    _hiddenForResume.Add(r);
                }
            }
        }

        private void ShowResumeHidden()
        {
            foreach (var r in _hiddenForResume)
            {
                if (r != null)
                {
                    r.enabled = true;
                }
            }

            _hiddenForResume.Clear();
        }
    }
}
