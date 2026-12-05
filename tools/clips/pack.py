"""The pack startup in front of every light-up. Two starts, both in the bundle, STOWED and PULL_STOWED long (Ignition.PackSeconds, PullSeconds); the
client picks one per smoke (ClipLibrary.WithPackStart; F12 Debug "Force pack start"):

- "mouth" (build_mouth, Joel 2026-11-30 late, from his GIF and stills: "like eating a candy bar but pulling a cig"): the left hand
  alone brings the pack up and its thumb flips the lid, the right hand taps the bottom twice (one rises on the second), the left
  hand brings the pack to the mouth in the same C hold (tipped MOUTH_PITCH down, lid up, logo down, the head dipped), the lips take
  it, the pack comes straight off, the thumb shuts the lid, away off screen. The clips keep the light-up's name.
- "draw" (build_draw, below; 75b006f's, authored D_DRAW long, the light-up at PULL_STOWED; its clips are named PULL_SUFFIX after):
  Left hand: the pack in the palm, thumb up along its side, four fingers on the far edge, the base clear. Right hand: thumb on the
lid's front, index and middle on its top, tips it back; then the left hand leans the pack over (50 deg: further folds its wrist) and the hands clap, the bottom of the left fist into the palm
(one cigarette jumps up POP: the base itself is 6 cm above the fist's heel, no palm can reach it in this hold), and part,
the right hand's fingers opening as it goes straight on round to it; takes that
one in the very grip it smokes with (fingers and all: no regrip), draws it out and puts it in the lips. A V session takes it in
the pinch (the V's hand would be in the lid and the other hand); its V begins when the light-up takes it from the lips. Then
the same hand folds the lid down, the pack goes away and the light-up follows. Poses: solved on the glove skin
(packfit.py), kept in pack_poses.json, in the pack's frame. The cigarette is the hands' own one throughout (gold if it is
golden, from the lid's opening). Numbers mirror PackShape.cs (PackShapeTests); STOWED is Ignition.PackSeconds.
"""
import itertools
import json
import math
import os

import numpy as np
from scipy.interpolate import PchipInterpolator
from scipy.spatial.transform import Rotation, Slerp

import choreo
import golden as goldlib
import preview
import proplayout
import rigfk
import style_classic as sc
import timeline as tlm
from choreo import Hand
from style_classic import DIP_LIGHT, Track, key, nrm, with_

# --- PackShape.cs mirror (metres, the pack's frame: x across, y front 0 -> back, z long axis, lid end at -z) ---------
HALF_WIDTH = 0.0303
THICKNESS = 0.0273
HALF_HEIGHT = 0.0474
FRONT_CUT = 0.021
HINGE_DROP = 0.015
WALL = 0.0005
LID_OPEN = 85.0
PITCH = 0.0081
ROW_PITCH = 0.0075
RAISE = 0.004

X0, X1, Y0, Y1, Z0, Z1 = -HALF_WIDTH, HALF_WIDTH, 0.0, THICKNESS, -HALF_HEIGHT, HALF_HEIGHT
HINGE = np.array([0.0, Y1, Z0 + HINGE_DROP])
FRONT_Z = Z0 + FRONT_CUT
CIG_LEN = proplayout.TIP_Z
DRAW_X, DRAW_Y = 0.0, (Y0 + Y1) / 2 - ROW_PITCH            # front row, middle (PackShape.Slot(DrawSlot))
TOP_Z = Z1 - WALL - CIG_LEN                                # the others' filter ends
DRAW_TOP = TOP_Z - RAISE                                   # the one taken
PULL = DRAW_TOP - (Z0 + HINGE_DROP - 0.004 - CIG_LEN)     # drawn out until its tip is 4 mm past the back wall's top

# --- timing (clip seconds) ---------------------------------------------------------------------------------------------
T_UP = 0.80
T_GRIP = 1.00                       # the hand is on the lid
T_OPENED = 1.46
T_PALM = 2.08                       # both hands drawn apart, the pack upright, the right hand closed flat
T_SLAP = 2.30                       # they meet; the cigarette is up T_POPPED later
T_POPPED = 0.10
POP = 0.044                         # above the others
T_OPEN, T_PINCH = 2.94, 3.08
T_PULL0, T_PULL1 = 3.14, 3.48
T_MOUTH = 4.44 - 2 / 30           # (2026-12-03: 2 frames (with 5 the right wrist turned 490 deg/s there, 253 before) off the way from the pack to the lips; all after it as it was, sooner)
T_LET = 4.52 - 2 / 30
T_REGRIP = 5.26 - 2 / 30                     # on the lid again
T_SHUT = 5.66 - 2 / 30
T_LOWER = 5.74 - 2 / 30
D_DRAW = 6.40 - 2 / 30                       # the draw start's length (a whole number of frames: the light-up behind it keeps its own)
JOIN_R = 0.86
HINT = (0.55, -0.82, 0.15)

# --- the candy-bar start (Joel, 2026-11-30 late; his GIF and stills): the left hand alone brings the pack up, its thumb flips the
# lid, the right hand taps the bottom twice (one rises on the second), the left hand brings the PACK TO THE MOUTH in the same C hold,
# the pack tipped MOUTH_PITCH down from the cigarette's smoking line (along it the pack sat at eye height and the arm came straight
# up), lid up, the head dipped toward it; the lips take it, the pack comes straight off, the thumb shuts the lid, away off screen.
START = "mouth"                     # the default start: "mouth" (the candy bar) or "draw" (75b006f's: the right hand draws it)
STARTS = ("mouth", "draw")          # both go in the bundle (Joel, 2026-11-30): the draw's clips are named PULL_SUFFIX after the
PULL_SUFFIX = "_pull"               # light-up's
STOWED = 4.133333                       # where the light-up behind the pack begins: Ignition.PackSeconds. Its first second (the lighter hand
                                    # rising out of sight) lies under the pack's last one (2026-12-01, Joel: "weird hangtime")
PULL_STOWED = 5.333333                  # the same for the draw start: Ignition.PullSeconds
PULL_END = 6.40 - 2 / 30                     # the draw start's own end: its authored length. (Squeezed to 5.40 while one length had to fit both, and the
                                    # hands turned back up before they were down: Joel, 2026-12-01, "goes a bit too quick")
PACKED = 5.56 - 5 / 30                       # the mouth start's own end
# The last cigarette's start (2026-12-03 brief; NOT AUTHORED YET, the client already reads it): the mouth start to the draw-off, then the empty
# pack glanced at, crumpled in both hands (PackLid.rx shuts, Pack.crush 0 -> 1: PackCrush.cs), thrown off to the left by the left hand
# (SmokerPackToss on the release frame, its string a launch as SmokerRelease's), the left hand on to the lighter. Only after the one-strike
# light-ups (smoker_start, _zibbo, _surv, their goldens) and every grip, named LAST_SUFFIX after (after _goldencig). Its light-up begins at
# LAST_STOWED = Ignition.LastSeconds (a guess until the clip exists: it must be measured from the authored clip).
LAST_SUFFIX = "_last"
# its crumples (Joel, 2026-12-03: a few of them), the same length: "" one firm squeeze, the lid open; _b a squeeze, a moment's give, a harder
# one; _c the thumb shuts the lid, then one quick crush. The goldens have "" only (bundle size).
LAST_KINDS = ("", "_b", "_c")
SOUND_CRUSH = 6                     # SmokerPackSound: the crumple (SmokeSound.PackCrush)
# Its times (the mouth start's clock; Joel 2026-12-03: the LEFT hand gets rid of the empty pack). After M_OFF the left hand tips the open, empty
# pack toward the eye (LOOK_*), brings it back to where the taps were, the right palm comes up under it as for the taps and presses while the
# left fingers close (Pack.crush 0 -> 1; the lid flops shut over X_LID), the right hand drops away, the left draws back and flicks the pack off
# to the left (SmokerPackToss on X_REL) and runs on out of sight, then on to the lighter as after any start.
X_LOOK, X_LOOKED = 4.02 - 5 / 30, 4.16 - 5 / 30
# (2026-12-03 raid: too low and too weak: higher (CRUSH_SHIFT), squeezed over 0.56 s, held 0.20 s in the closed fist, then thrown; all after it 0.34 later)
X_LEAN, X_PRESS0, X_PRESSED, X_LID = 4.40 - 5 / 30, 4.44 - 5 / 30, 5.00 - 5 / 30, 0.55      # X_LID: the share of it the lid is still open (Joel's photos)
X_HELD = X_PRESSED + 0.20
X_WIND, X_REL, X_GONE = 5.28 - 5 / 30, 5.40 - 5 / 30, 5.60 - 5 / 30
LAST_PACKED = 6.20 - 5 / 30                  # the last start's own end (the light-up is laid under it from LAST_STOWED by reach)
LAST_STOWED = 4.673333                  # = Ignition.LastSeconds: the pack is out of sight as long after the light-up's start as the mouth
                                    # start's (M_LOWER + 0.36 - STOWED = 0.76 s), so the lighter hand's way is the same
LOOK_TILT = 22.0                    # deg about the view's x: the open top tipped toward the eye where it is crumpled (the empty inside seen)
CRUSH_ROLL = 0.0                    # deg about the view: the pack turned in the left hand for the crumple (tried -50 for a right palm from above)
SQUEEZE = 0.006                     # m the fist pumps in toward its palm as it closes (and back): the effort of it
CRUSH_SHIFT = (-0.085, 0.015, 0.045)  # camera m: both hands together, off the cigarette now in the lips, for the crumple (as PACK_LIFT)
WIND_MOVE = (0.0, 0.025, -0.020)    # the throw's draw-back (camera m: up and in, never right, where the cigarette is) ...
REL_MOVE = (-0.150, -0.040, 0.070)  # ... where it lets go (out to the left, a little down and ahead) ...
RUN_MOVE = (-0.270, -0.250, 0.050)  # ... and where the hand runs on to, out of sight
TOSS_TURN = -55.0                   # deg the wrist rolls over the throw (about the view): the pack tumbles off it
# the left fingers on the crushed pack: each finger's closing direction (deg added to the hold's curls per unit: base, middle, tip) and how
# far along it it goes at each crush (packlab/lastpack/fit.py, 2026-12-03: as far as it goes with no glove into the crushed pack past the
# squash allowance, the default glove <= 0.8 mm). 2026-12-03 evening: refitted; the first fit had the lid mesh 3 cm off, across the index, which held every finger open. The little finger never reaches it
# (under the pack: it closes into the fist, capped)
# 2026-12-04 refit (.work/pass15/lab/fist8.py, the stronger crush, Joel: "the fingers should contribute"): each finger closes from the open
# hold in small steps (every 0.05 of crush, <= 8 deg base / 20 middle per step, tip 0.65 of the middle), a step kept only if no glove goes
# into the card past the squash allowance on the finely cut pack. A full wrap (60 / 39) fits the crushed pack but can't be reached: the
# tips sweep through the card on the way (5-10 mm, the first refit); that needs a card that dents under each finger. FINGER_LAG staggers them.
CRUSH_FIT = {0.0: {d: (0.0, 0.0, 0.0) for d in (1, 2, 3, 4, 5)},
             0.05: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (0.0, 0.0, 0.0), 4: (0.0, 0.0, 0.0), 5: (8.0, 20.0, 13.0)},
             0.1: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (0.0, 0.0, 0.0), 4: (0.0, 0.0, 0.0), 5: (16.0, 40.0, 26.0)},
             0.15: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (0.0, 0.0, 0.0), 4: (0.0, 0.0, 0.0), 5: (24.0, 40.0, 26.0)},
             0.2: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (8.0, 0.0, 0.0), 4: (0.0, 0.0, 0.0), 5: (32.0, 40.0, 26.0)},
             0.25: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (8.0, 0.0, 0.0), 4: (0.0, 0.0, 0.0), 5: (40.0, 40.0, 26.0)},
             0.3: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (8.0, 0.0, 0.0), 4: (8.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.35: {1: (0.0, 0.0, 0.0), 2: (0.0, 0.0, 0.0), 3: (16.0, 0.0, 0.0), 4: (8.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.4: {1: (0.0, 0.0, 0.0), 2: (0.0, 10.0, 6.5), 3: (16.0, 0.0, 0.0), 4: (8.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.45: {1: (0.0, 0.0, 0.0), 2: (0.0, 10.0, 6.5), 3: (16.0, 0.0, 0.0), 4: (16.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.5: {1: (0.0, 0.0, 0.0), 2: (0.0, 10.0, 6.5), 3: (16.0, 10.0, 6.5), 4: (16.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.55: {1: (0.0, 0.0, 0.0), 2: (8.0, 10.0, 6.5), 3: (16.0, 10.0, 6.5), 4: (16.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.6: {1: (0.0, 0.0, 0.0), 2: (8.0, 10.0, 6.5), 3: (24.0, 10.0, 6.5), 4: (24.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.65: {1: (0.0, 0.0, 0.0), 2: (8.0, 10.0, 6.5), 3: (24.0, 10.0, 6.5), 4: (24.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.7: {1: (0.0, 0.0, 0.0), 2: (8.0, 10.0, 6.5), 3: (32.0, 10.0, 6.5), 4: (24.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.75: {1: (0.0, 0.0, 0.0), 2: (8.0, 10.0, 6.5), 3: (32.0, 10.0, 6.5), 4: (24.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.8: {1: (0.0, 0.0, 0.0), 2: (8.0, 10.0, 6.5), 3: (32.0, 10.0, 6.5), 4: (32.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.85: {1: (0.0, 0.0, 0.0), 2: (8.0, 20.0, 13.0), 3: (40.0, 10.0, 6.5), 4: (32.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.9: {1: (0.0, 0.0, 0.0), 2: (16.0, 20.0, 13.0), 3: (40.0, 10.0, 6.5), 4: (32.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             0.95: {1: (0.0, 0.0, 0.0), 2: (16.0, 20.0, 13.0), 3: (40.0, 10.0, 6.5), 4: (32.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)},
             1.0: {1: (0.0, 0.0, 0.0), 2: (16.0, 20.0, 13.0), 3: (40.0, 10.0, 6.5), 4: (32.0, 0.0, 0.0), 5: (48.0, 60.0, 39.0)}}


FINGER_LAG = {1: 0.0, 2: 0.0, 3: 0.02, 4: 0.06, 5: 0.10}    # s each finger's closing trails the card's crush (thumb, index lead)

# the thumb presses its side in (Joel 2026-12-04: "the thumb remains static while the other fingers crush the pack"): held still, the card gave
# away from it, 5.1 mm off at full crush. Fitted to stay on its wall as it goes in (.work/pass16/lab/thumbfit.py, final.py): the base joint
# presses through the middle of the squeeze, the press rolls to the tip at the end; reference glove <= 1.3 mm off, thickest <= 2.5 mm in
# (the squash allowance) at every 0.025 of crush. (thumb_y, base, middle) added; the tip follows the middle at 0.65 as the fingers' do.
CRUSH_THUMB = {0.0: (0.0, 0.0, 0.0), 0.2: (0.0, 0.0, 0.0), 0.3: (0.0, 1.5, 0.0), 0.4: (0.0, 4.0, 0.0), 0.85: (0.0, 4.0, 2.0), 0.9: (0.0, 1.0, 8.0),
               0.95: (0.0, 0.0, 15.0), 1.0: (0.0, 0.0, 15.0)}
# the little finger closes only this share of its CRUSH_FIT way: all of it put the tip 5.1-5.9 mm into the palm on every glove (self_check.py);
# 0.55 is the most that stays out at every crush (.work/pass16/lab/littlecap.py)
LITTLE_KEEP = 0.55


def _between(table, c):
    ks = sorted(table)
    c = min(max(c, 0.0), 1.0)
    i = min(max(int(np.searchsorted(ks, c, "right")) - 1, 0), len(ks) - 2)
    u = (c - ks[i]) / (ks[i + 1] - ks[i])
    return ks[i], ks[i + 1], u


def crush_curls(c):
    """The left fingers' curls added at crush c (CRUSH_FIT between its levels; the thumb's from CRUSH_THUMB)."""
    a, b, u = _between(CRUSH_FIT, c)
    out = {d: tuple(np.asarray(CRUSH_FIT[a][d]) * (1 - u) + np.asarray(CRUSH_FIT[b][d]) * u) for d in CRUSH_FIT[0.0]}
    out[5] = tuple(np.asarray(out[5]) * LITTLE_KEEP)
    _, base, mid = crush_thumb(c)
    out[1] = (base, mid, 0.65 * mid)
    return out


def crush_thumb(c):
    """(thumb_y, base, middle) the thumb adds at crush c."""
    a, b, u = _between(CRUSH_THUMB, c)
    return tuple(float(x) for x in np.asarray(CRUSH_THUMB[a]) * (1 - u) + np.asarray(CRUSH_THUMB[b]) * u)
CRUSH_SEED = 7                      # the creases the clips are fitted on (any pack's seed differs: the folds are 1-4 mm)
GOLD_CUT = 0.60                     # a golden light-up begins this much sooner: its reveal opens with the hand letting go of the cigarette it had
                                    # put in the lips; behind a pack that hand was never there (Ignition.GoldenExtraSeconds is less by it)
L_JOIN = 1.16                       # the left hand is the light-up's own again from here (light-up s)
L_SHAPED = 0.45                     # share of the way from the pack's pocket to the lighter by which the left fingers hold the lighter (the
                                    # human pass: fingers shape the grip on the way; in step with the arm, the ring finger was 5 mm in the
                                    # lighter at 5.2-5.37 s on the V starts, frame_check 2026-12-01)
M_THUMB, M_OPEN0, M_OPENED = 0.90, 0.98, 1.34
# (2026-12-03, Joel: extraction "robotic", a little quicker: 4 frames off the wait between the lid and the taps (LEAD_CUT), 5 in all by the mouth
# (WAY_CUT: 1 more off the way from the taps to the lips; with 4 the left hand went 117 cm/s there, 70 before). The taps, the lips' take, the draw-off and the closing keep their own lengths.)
LEAD_CUT, WAY_CUT = 4 / 30, 5 / 30
M_LEAN, M_TAP1, M_TAP2 = 1.76 - LEAD_CUT, 1.97 - LEAD_CUT, 1.97 + 14 / 30 - LEAD_CUT
M_NEAR, M_MOUTH, M_LET, M_OFF, M_SETTLED = (t - WAY_CUT for t in (3.02, 3.30, 3.48, 3.76, 4.12))
# (2026-12-02, Joel: "one pack-closing animation ends slightly too early": the hand left 0.04 s after the lid met, the thumb still on it. Now the
# thumb comes off a shut lid first, and the pack is held shut a moment. Not later than 4.70: past it the pack runs into the golden reveal (1.65 mm) and the left hand rushes to the lighter (130 cm/s))
M_SHUT0, M_SHUT, M_LOWER = (t - WAY_CUT for t in (4.22, 4.58, 4.70))
# MOUTH_PITCH 45 -> 0 (Joel in game, 2026-12-01: "the pack goes under where i can see without freelooking ... raise it up to where the lips
# are"): the lips sit below the undipped view (the game mostly drops the dip), so the pack is held along the cigarette's own line, in front
# of the mouth instead of under it; the lips take the cigarette straight out (no swing). Lab c6.py, no dip, at the hand-over: 45 -> 62% of
# the pack in view, centre at -0.06 of the screen's height; 0 -> 88%, 0.15 (the most there is: +-5 lower). Left wrist bend 27 (was 18).
MOUTH_PITCH, MOUTH_ROLL, MOUTH_DIP = 0.0, 195.0, 10.0
# Joel in game, 2026-12-01: "everything needs to be higher up so the player can see what is going on, not too high but not too low". The
# head dip can't do it (the game mostly drops a clip's dip: Head Bobbing, see style_classic.DIP_LIGHT): through the pack's part both hands
# are raised together by this much (camera frame, m), so every touch between them, the pack and the cigarette is as it was; it eases out
# before anything meets the lips. Lab c7.py measured the pack at 0.24-0.37 of the screen's height, the left hand ~0.1 (0 the bottom edge).
PACK_LIFT = (0.0, 0.045, 0.0)


def _ramp(t, a, b):
    return sc.ease((t - a) / (b - a))
LENGTH = STOWED

# --- the right hand after the pack (light-up seconds). 2026-12-01, Joel: once the cigarette is in the mouth the hand does not touch it: it
# rests out of sight and goes straight round the flame (a golden light-up's hand goes to where its reveal takes it). It used to be sent to
# the light-up's pose at 1.22 s, on the way OUT from a grip it never took: the fingers 8-11 cm from the eye, 15-21 cm off the cigarette.
R_REST = 0.15                       # at rest, out of sight, by here
R_GO = 0.84                         # s on the way from there to the shield (or the reveal's place)
R_EYE = 0.145                       # the hand's bones stay this far from the eye on the way
TAP_SHORT = 0.006                   # the taps stop this short of the clap pose (frame_check: the clap palm 7 mm into the left hand on the thin glove)
PULL_SHORT = 0.003                  # the pull's one clap, the same (lab chk 2026-12-01: hands 0.8-1.2 mm into each other at 2.37 s)
MOUTH_OFF = 0.060                   # drawn straight off the cigarette (3.8 cm of it is in the pack)
# the left thumb opened this much (deg on its joints, a third at the base) from the approved stills, shutting / flipping the lid: a little
# only. 4 and 6 took it right off the lid on every glove (lab g1, 2026-12-02)
THUMB_CLOSE_EASE = 2.0
THUMB_OPEN_EASE = 1.5
SOUND_OUT, SOUND_OPEN, SOUND_DRAW, SOUND_CLOSE, SOUND_STOW, SOUND_SLAP = 0, 1, 2, 3, 4, 5


# --- the bump (2026-12-01, Joel: "more physics behind it"): seconds from the hit -> how the thing moves, for a hit of strength 1. The pack
# is drawn back and swung into the rising palm, both hands give together, the pack springs off and rings down; the lid, loose on its
# hinge, flaps after it; the cigarette, thrown by the hit, starts late, overshoots, drops back and settles. Keys on whole frames.
F_ = 1.0 / 30.0
HIT1, HIT2 = 0.42, 1.18                # "thump ... THUMP" (Joel)


def _spring(pairs):
    t, v = (np.array(x, float) for x in zip(*pairs))
    f = PchipInterpolator(t * F_, v)
    return lambda x: float(f(x)) if t[0] * F_ < x < t[-1] * F_ else 0.0


# 2026-12-01 in game, Joel: "the bumping ... needs to be smoother". Was (12 frames of ringing, +7 -20 +8 -4.5 mm; the lid 8 24 4 12 deg):
#   B_PACK [(-8, 0), (-3, -46), (-1, -22), (0, 0), (1, 7), (2, 6), (4, -20), (6, 8), (8, -4.5), (10, 1.6), (12, 0)]
#   B_TILT [(-8, 0), (-3, 12.5), (-1, 5), (0, 0), (1, -2), (2, -1.5), (4, 10.5), (6, -4.5), (8, 2.4), (10, -1), (12, 0)]
#   B_LID [(0, 0), (1, 8), (2, 24), (4, 4), (6, 12), (8, 2), (10, 4), (12, 0)]   B_FINGERS [(0, 0), (1, -7), (3, 2), (5, -1.5), (8, 0)]
# Now: the same hits on the same frames, a shorter wind-up, the give and ring ~40% smaller and over half as long again, dying away.
B_PACK = _spring([(-9, 0), (-4, -34), (-1, -14), (0, 0), (2, 5), (5, -11), (8, 4), (11, -1.5), (14, 0.5), (17, 0)])  # mm toward the palm
B_TILT = _spring([(-9, 0), (-4, 9), (-1, 3.5), (0, 0), (2, -1.5), (5, 6), (8, -2.5), (11, 1), (14, -0.3), (17, 0)])  # deg, in the picture
B_LID = _spring([(0, 0), (2, 7), (4, 15), (7, 5), (10, 8), (13, 2), (16, 2.5), (19, 0)])                            # deg, closing
B_FINGERS = _spring([(0, 0), (2, -5), (4, 1.5), (7, -0.8), (10, 0)])                                               # deg, the palm's fingers give
RING = 19 * F_                                                                                                    # the longest of them
SETTLE_FRAMES = 4                   # a tap knocks the leaning cigarette up over this many frames (Cig.settle)
B_PALM = PchipInterpolator(np.array([-6, -3, 0, 1, 2, 4, 6]) * F_, [40.0, 58.0, 0.0, 7.5, 9.0, 28.0, 40.0])             # mm off the pack


def bumped(t, f, hits):
    return sum(k * f(t - t0) for t0, k in hits)


def thrown(x, rest):
    """The cigarette's height (m) x s after the hit that throws it up from `rest`."""
    return float(PchipInterpolator(np.array([0, 1, 2, 4, 6, 8, 10, 12]) * F_, [rest, rest + 0.002, rest + 0.6 * (POP - rest), POP + 0.0085, POP + 0.003, POP - 0.0025,
                                                                            POP + 0.0012, POP])(min(max(x, 0.0), 12 * F_)))


def wobble(hits, t0, t1):
    """PackLid.rx keys (the client eases between keys: one a frame) while the lid rings."""
    return [(t, LID_OPEN - bumped(t, B_LID, hits)) for t in np.arange(t0, t1 + 1e-6, F_)]


def settle_keys(hits):
    """Cig.settle (2026-12-03): 1 while the one to be taken lies as it would in this pack (leaning when the pack has room: PackFill.Taken,
    the client's), 0 the clip's own straight-up pose. Each tap knocks it that share of the way up in SETTLE_FRAMES frames, before anything
    touches it; the hand motion is the same at any count."""
    keys, w = [(0.0, 1.0)], 1.0
    for t0, share in hits:
        keys.append((t0, w))
        w = max(0.0, w - share)
        keys.append((t0 + SETTLE_FRAMES * F_, w))
    return keys


def q_cols(x, y, z):
    return choreo.q_from_m(np.stack([nrm(x), nrm(y), nrm(z)], axis=1))


def hull(lo, hi, top_front=None, top_back=None, bottom_front=None, bottom_back=None):
    """A closed convex prism over x in [lo.x, hi.x]: its y-z outline given by the four z's at the front (y lo) and back (y hi)
    (defaults: the box). Pack frame: (verts, tris), outward-wound."""
    zf0 = lo[2] if top_front is None else top_front
    zb0 = lo[2] if top_back is None else top_back
    zf1 = hi[2] if bottom_front is None else bottom_front
    zb1 = hi[2] if bottom_back is None else bottom_back
    v = []
    for x in (lo[0], hi[0]):
        v += [(x, lo[1], zf0), (x, hi[1], zb0), (x, hi[1], zb1), (x, lo[1], zf1)]
    v = np.array(v, float)
    q = [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    c = v.mean(0)
    tris = []
    for a, b, cc, d in q:
        for t in ((a, b, cc), (a, cc, d)):
            n = np.cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]])
            tris.append(t if np.dot(n, v[t[0]] - c) > 0 else (t[0], t[2], t[1]))
    return v, np.array(tris)


BODY = hull((X0, Y0, Z0), (X1, Y1, Z1), top_front=FRONT_Z, top_back=Z0 + HINGE_DROP)
LID = hull((X0, Y0, Z0), (X1, Y1, Z1), bottom_front=FRONT_Z, bottom_back=Z0 + HINGE_DROP)
# what fills the open top: the others' filter ends (and the collar), as one solid the right fingers stay out of
CONTENTS = hull((X0 + WALL, Y0 + WALL, TOP_Z), (X1 - WALL, Y1 - WALL, FRONT_Z + 0.004))


def lid_turn(deg):
    """Pack-frame rotation (3x3) of the lid about the hinge (x), positive opening."""
    a = math.radians(deg)
    return np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])


def lid_point(p, deg):
    return HINGE + lid_turn(deg) @ (np.asarray(p, float) - HINGE)


def lid_hull(deg):
    v, t = LID
    return np.array([lid_point(p, deg) for p in v]), t


def to_root(pose, part):
    """A pack-frame (verts, tris) placed at pose (root frame)."""
    v, t = part
    return v @ preview.q2m(pose[1]).T + pose[0], t


class PackStart:
    timelines, tracks = {}, {}

    def __init__(self, style):
        self.s, self.rig = style, style.rig
        with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "pack_poses.json")) as fh:
            d = json.load(fh)

        def pose(j):
            return dict(pos=np.array(j["pos"]), R=np.array(j["R"]), curls={int(k): tuple(v) for k, v in j["curls"].items()},
                        spreads={int(k): v for k, v in j["spreads"].items()}, ty=j["ty"], hint=tuple(j.get("hint", HINT)))
        self.hold_fit = pose(d["hold"])

        def hand_at(j):
            return Hand(j["pos"], j["fingers"], j["palmar"], j["hint"], {int(k): tuple(v) for k, v in j["curls"].items()},
                        {int(k): v for k, v in j["spreads"].items()}, j["ty"])
        self.clap_l, self.clap_r = hand_at(d["clap"]["L"]), hand_at(d["clap"]["R"])
        self.lid = {float(a): pose(j) for a, j in d["lid"].items()}
        self.take = {g: pose(j) for g, j in d["take"].items()}
        self.present = {g: float(j.get("present", 0.0)) for g, j in d["take"].items()}
        h = self.hold_fit
        self.grip = (-h["R"].T @ h["pos"], choreo.q_from_m(h["R"].T))
        left = d["left"]
        self.l_hold = Hand(left["pos"], left["fingers"], left["palmar"], left["hint"], dict(h["curls"]), {}, h["ty"])
        self.report = {"left wrist": [float(x) for x in style.wrist("L", self.l_hold)]}
        self.thumb = {w: {float(k): v for k, v in d.get("thumb_" + w, {}).items()} for w in ("open", "close")}
        # the right palm on the empty pack's top through the crumple (packlab/lastpack/fit_r.py), by crush
        path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "pack_last.json")
        self.crush_r = {float(c): pose(j) for c, j in json.load(open(path)).items()} if os.path.exists(path) else {}

    def pack_pose(self, h):
        return self.s.tool_pose(h, self.grip)

    def hand(self, pose, r):
        """The right hand for a pose in the pack's frame, the pack at `pose` (root)."""
        Q = preview.q2m(pose[1])
        h = self.s.hand_from_palm("R", pose[0] + Q @ r["pos"], choreo.q_from_m(Q @ r["R"]), r["curls"], r["spreads"], r["ty"], r.get("hint", HINT))
        return with_(h, thumb_y=r["ty"])

    @staticmethod
    def mix(a, b, u):
        R = Slerp([0, 1], Rotation.from_matrix(np.stack([a["R"], b["R"]])))(u).as_matrix()
        sp = set(a["spreads"]) | set(b["spreads"])
        return dict(pos=a["pos"] + (b["pos"] - a["pos"]) * u, R=R, curls=sc.lerp_curls(a["curls"], b["curls"], u),
                    spreads={k: a["spreads"].get(k, 0.0) * (1 - u) + b["spreads"].get(k, 0.0) * u for k in sp},
                    ty=a["ty"] * (1 - u) + b["ty"] * u)

    def on_lid(self, deg):
        """The lid grip with the lid at deg: both solved neighbours are carried to it by the lid's own turn, then mixed."""
        ks = sorted(self.lid)
        i = min(max(int(np.searchsorted(ks, deg, "right")) - 1, 0), len(ks) - 2)

        def turned(a):
            T, r = lid_turn(deg - a), self.lid[a]
            return dict(r, pos=HINGE + T @ (r["pos"] - HINGE), R=T @ r["R"])
        return self.mix(turned(ks[i]), turned(ks[i + 1]), (deg - ks[i]) / (ks[i + 1] - ks[i]))

    @staticmethod
    def lid_at(t):
        if t < T_LET:
            return LID_OPEN * sc.ease((t - T_GRIP) / (T_OPENED - T_GRIP))
        return LID_OPEN * (1.0 - sc.ease((t - T_REGRIP) / (T_SHUT - T_REGRIP)))

    @staticmethod
    def up_at(t):
        """How far the cigarette stands above the others: level until the slap, then a quick jump that settles."""
        return thrown(t - T_SLAP, RAISE)

    @staticmethod
    def lift(clip, w_l, w_r, by=PACK_LIFT):
        """Both hands raised PACK_LIFT (camera frame) by their weights at t: everything they hold and touch rides with them."""
        L, fr, ev, a, b = clip

        def frame(t):
            hands, props, flags, dip = fr(t)
            wl, wr = w_l(t), w_r(t)
            if wl == 0.0 and wr == 0.0:
                return hands, props, flags, dip
            up = np.asarray(by)
            return dict(hands, L=with_(hands["L"], move=tuple(up * wl)), R=with_(hands["R"], move=tuple(up * wr))), props, flags, dip
        return L, frame, ev, a, b

    def build(self, base, name, golden=False, start=None):
        start = start or START
        if start == "last":
            # (as the mouth start's lift, and both hands up again together where the taps were, for the crumple)
            # (the mouth start's lifts; the left hand off the cigarette, left and down, for the crumple and the throw)
            clip = self.lift(self.build_mouth(base, name, golden, last=True),
                             lambda t: _ramp(t, 0.25, 0.85) * (1.0 - _ramp(t, M_NEAR - 0.55, M_NEAR)),
                             lambda t: _ramp(t, 0.25, 0.85) * (1.0 - _ramp(t, M_TAP2 + 0.40, M_TAP2 + 0.85)))
            clip = self.lift(clip, lambda t: _ramp(t, M_OFF, X_LOOK) * (1.0 - _ramp(t, X_REL, X_GONE + 0.3)), lambda t: 0.0, CRUSH_SHIFT)
            # the launch from the hand as finally drawn (the lifts in it)
            L_, fr_, ev_, a_, b_ = clip
            launch = self.toss_launch(lambda t: fr_(t)[0]["L"])
            self.report.setdefault("toss launch", {})[name] = launch
            clip = (L_, fr_, [(e[0], e[1], launch, e[3]) if e[1] == "SmokerPackToss" else e for e in ev_], a_, b_)
            return self.reach(clip, base, name, golden, M_TAP2 + 0.90, X_GONE, LAST_STOWED)
        if start == "mouth":
            # (the lift: up as the pack comes up; the right hand down as it goes to rest after the taps, the left on its way to the
            # lips, which it reaches where it always did)
            clip = self.lift(self.build_mouth(base, name, golden),
                             lambda t: _ramp(t, 0.25, 0.85) * (1.0 - _ramp(t, M_NEAR - 0.55, M_NEAR)),
                             lambda t: _ramp(t, 0.25, 0.85) * (1.0 - _ramp(t, M_TAP2 + 0.40, M_TAP2 + 0.85)))
            return self.reach(clip, base, name, golden, M_TAP2 + 0.90, M_LOWER + 0.36, STOWED)
        # the draw, authored D_DRAW long, played in PULL_END
        # (the lift: the right hand down while it takes the cigarette to the lips and up again for the lid, the pack still up; both
        # down as it goes away)
        L, fr, ev, a, b = self.lift(self.build_draw(base, name, golden),
                                    lambda t: _ramp(t, 0.25, 0.85) * (1.0 - _ramp(t, T_LOWER, T_LOWER + 0.40)),
                                    lambda t: _ramp(t, 0.25, 0.85) * (1.0 - _ramp(t, T_PULL1, T_MOUTH - 0.12) * (1.0 - _ramp(t, T_LET + 0.08, T_REGRIP - 0.08)))
                                    * (1.0 - _ramp(t, T_LOWER, T_LOWER + 0.40)))
        k = D_DRAW / PULL_END

        def tmap(tau):
            return tau / k if tau < D_DRAW else tau - D_DRAW + PULL_END

        def frame(t):
            return fr(t * k if t < PULL_END else t - PULL_END + D_DRAW)
        tl = remap(PackStart.timelines[name], tmap)
        PackStart.timelines[name] = tl
        events = [(tmap(e[0]),) + tuple(e[1:]) for e in ev if e[1] != "SmokerTimeline"] + [(0.0, "SmokerTimeline", tl.spec(), 0)]
        return self.reach((L - D_DRAW + PULL_END, frame, events, a, b), base, name, golden, T_SHUT / k, (T_LOWER + 0.32) / k, PULL_STOWED)

    # --- the right hand after the pack ---------------------------------------------------------------------------------

    def join_back(self, name, golden):
        """The light-up second its own right hand goes on from: the shield's arrival (style_classic.shield_keys); in a golden or
        match light-up, which do something else next, where it stands just off the cigarette."""
        if golden:                  # straight to the reveal's open pinch at the filter
            return goldlib.GOLD_AT + goldlib.TAKE_OPEN
        if "match" in name or "hunt" in name:
            return self.s.RELEASED
        s0 = 1.45 if "zibbo" in name or "surv" in name else 1.42
        return s0 + (0.13 if self.s.held_grip == "v" else 0.10) + self.s.LIGHT_DELAY[self.s.held_grip]

    def reach(self, clip, base, name, golden, start, gone, at):
        """The pack's clip with the light-up laid under its end: the pack is out of sight at `gone`, the left hand goes on from there to
        the lighter, the right hand, from `start`, to rest and straight to what it does next. Both starts, every grip."""
        s, rig, D = self.s, self.rig, at - (GOLD_CUT if golden else 0.0)
        _, packed, events, bi, bo = clip
        frame0 = base[1]
        join = max(D + L_JOIN, gone + 0.40)

        def frame(t):
            if t <= gone:
                return packed(t)
            hands, props, flags, dip = frame0(max(t - D, 0.0))
            if t < join:
                # (out of sight: from the pack's pocket to the lighter's, already moving as the light-up has it)
                u = sc.ease((t - gone) / (join - gone))
                a, b = packed(t)[0]["L"], hands["L"]
                uf = sc.ease((t - gone) / (L_SHAPED * (join - gone)))
                h = blend(a, b, u)
                hands = dict(hands, L=with_(h, curls=sc.lerp_curls(a.curls, b.curls, uf), thumb_y=a.thumb_y + (b.thumb_y - a.thumb_y) * uf,
                                            spreads={k: a.spreads.get(k, 0.0) + (b.spreads.get(k, 0.0) - a.spreads.get(k, 0.0)) * uf
                                                     for k in set(a.spreads) | set(b.spreads)}))
            if t < D + JOIN_R + 0.07:
                props = dict(props, cigarette=lips)
            return hands, props, dict(flags, cigarette=True, lighter=bool(flags.get("lighter")) and t > gone + L_SHAPED * (join - gone)), dip
        back = self.join_back(name, golden)
        lips = frame0(JOIN_R + 0.07)[1]["cigarette"]
        first, end = frame(start)[0]["R"], frame0(back)[0]["R"]
        rest = with_(frame0(0.0)[0]["R"], curls=dict(sc.RELAXED_R), thumb_y=0.0)

        def in_lips(t):
            return frame0(max(t - D, JOIN_R + 0.07))[1]["cigarette"]
        memo = {}

        def scene(t):
            k = round(t, 3)
            if k not in memo:
                _, cp, cq = in_lips(t)
                memo[k] = (np.asarray(s.hand_points_cam("L", frame(t)[0]["L"])), rig.to_cam(choreo.cig_point(cp, cq, (0.0, 0.0, 0.0))),
                           rig.to_cam(choreo.cig_point(cp, cq, (0.0, 0.0, CIG_LEN))))
            return memo[k]

        def cost_of(h, t):
            LP, p, q = scene(t)
            P = np.asarray(s.hand_points_cam("R", h))
            w = np.abs(np.array([float(x) for x in s.wrist("R", h)]))
            c = 2.0 * max(0.0, s.wrist_bend("R", h) - 40.0) + max(0.0, w[0] - 60) + 2.0 * max(0.0, w[1] - 25) + max(0.0, w[2] - 85)
            c += 5000.0 * max(0.0, 0.048 - float(np.min(np.linalg.norm(P[:, None] - LP[None], axis=2))))
            x = np.clip(((P - p) @ (q - p)) / float((q - p) @ (q - p)), 0, 1)
            c += 2500.0 * max(0.0, 0.030 - float(np.linalg.norm(P - p - x[:, None] * (q - p), axis=1).min()))
            # nothing of the hand near the lens, where it is seen
            z = np.maximum(P[:, 2], 0.03)
            seen = (P[:, 1] / z > -0.75) & (np.abs(P[:, 0]) / z < 1.4)
            if seen.any():
                c += 900.0 * max(0.0, R_EYE - float(np.linalg.norm(P[seen], axis=1).min()))
            return c

        def way(keys, i, options):
            """Key i of keys picked so the whole way through it is clear, short, turns evenly and is taken at an even speed."""
            best = None
            t0, t1 = keys[i - 1][0], keys[i + 1][0]
            ts = [t0 + (t1 - t0) * u for u in (0.05, 0.2, 0.35, 0.5, 0.65, 0.8, 0.95)]
            for h in options:
                ks = keys[:i] + [(keys[i][0], h) + tuple(keys[i][2:])] + keys[i + 1:]
                tr = Track(ks, flow=True)
                hs = [tr.at(t) for t in ts]
                pts = [keys[i - 1][1]] + hs + [keys[i + 1][1]]
                d = [float(np.linalg.norm(y.pos - x.pos)) for x, y in zip(hs, hs[1:])]
                c = sum(cost_of(x, t) for x, t in zip(hs, ts)) + 60.0 * sum(float(np.linalg.norm(y.pos - x.pos)) for x, y in zip(pts, pts[1:]))
                c += 60.0 * max(0.0, (max(sc._angle(x, y) for x, y in zip(hs, hs[1:])) / (0.15 * (t1 - t0)) - 120.0) / 100.0) ** 2
                c += 60.0 * max(0.0, (max(d) / (0.15 * (t1 - t0)) - 0.60) / 0.30) ** 2
                if not golden:
                    # up once, never above the shield and down onto it again, and from the right, never across the cigarette
                    c += 900.0 * max(0.0, max(float(x.pos[1]) for x in hs) - float(end.pos[1]) - 0.012)
                    c += 900.0 * max(0.0, float(end.pos[0]) - 0.01 - min(float(x.pos[0]) for x in hs))
                if best is None or c < best[0]:
                    best = (c, ks)
            self.report.setdefault("reach ways", {}).setdefault(name, []).append(round(float(best[0]), 1))
            return best[1]

        def between(x, y, u, turns):
            """Options for a key between two hands: near the straight way, turned by more or less of the turn."""
            out = []
            for v in turns:
                f_, p_ = sc.turn_part(x, y, v)
                for d in itertools.product((-0.03, 0.0, 0.035, 0.07), (-0.06, -0.03, 0.0, 0.03), (-0.04, 0.0, 0.03, 0.06)):
                    out.append(with_(y, pos=x.pos * (1 - u) + y.pos * u + np.array(d), fingers=f_, palmar=p_, curls=sc.lerp_curls(x.curls, y.curls, u),
                                     spreads={k: x.spreads.get(k, 0.0) * (1 - u) + v_ * u for k, v_ in y.spreads.items()},
                                     thumb_y=x.thumb_y * (1 - u) + y.thumb_y * u, hint=nrm(np.asarray(x.hint) * (1 - u) + np.asarray(y.hint) * u)))
            return out

        # the draw's hand off the closed lid, low to the side; the mouth start's has been at rest since the taps. Then straight to its place
        go = min(R_GO, D + back - start - 0.10)
        t0 = D + back - go
        lead = [key(start, first)]
        if start > T_SHUT * PULL_END / D_DRAW - 1e-6 and np.linalg.norm(packed(start + 0.10)[0]["R"].pos - first.pos) > 1e-3:
            off = packed(start + 0.10)[0]["R"]
            lead += [key(start + 0.10, off, "pass")]
            if t0 > start + 0.30:
                # (all the way down, and a moment there, before it comes up again)
                lead += [key(t0 - 0.08, rest), key(t0, rest)]
            else:
                rest = off
        else:
            lead += [key(t0, rest)]
        o1, o2 = between(rest, end, 0.45, (0.35, 0.55, 0.75)), between(rest, end, 0.80, (0.7, 0.85, 1.0))
        n = len(lead) - 1
        ks = lead + [key(t0 + 0.50 * go, o1[len(o1) // 2], "pass"), key(t0 + 0.75 * go, o2[len(o2) // 2], "pass"), key(D + back, end)]
        for i, o in ((n + 1, o1), (n + 2, o2), (n + 1, o1)):
            ks = way(ks, i, o)
        track = Track(ks, flow=True)

        def out(t):
            hands, props, flags, dip = frame(t)
            if start < t < D + back:
                hands = dict(hands, R=track.at(t))
            return hands, props, flags, dip
        # the light-up's own events and parts at D, the pack's where they are
        spec = next((e for e in base[2] if e[1] == "SmokerTimeline"), None)
        tl, was = shift(tlm.parse(spec[2]) if spec is not None else tlm.Timeline(), D), PackStart.timelines[name]
        tl.pgrip = self.grip
        for (part, ch), v in was.channels.items():
            if part in ("Pack", "PackLid", "Cig"):
                tl.keys(part, ch, [(t, x) for t, x in v if (part, ch) != ("Pack", "vis")] or [(0.0, 1.0), (gone, 0.0)])
        PackStart.timelines[name] = tl
        ev = [(e[0] + D,) + tuple(e[1:]) for e in base[2] if e[1] != "SmokerTimeline"] + [e for e in events if e[1] in ("SmokerPackSound", "SmokerPackToss")]
        return base[0] + D, out, ev + [(0.0, "SmokerTimeline", tl.spec(), 0)], bi, bo

    def build_draw(self, base, name, golden=False):
        s, rig, D, g0 = self.s, self.rig, D_DRAW, self.s.held_grip
        g = "pinch" if g0 == "v" else g0
        length0, frame0, events0, _, _ = base
        hands0, props0, _, _ = frame0(0.0)
        s.using(g)                                       # the grip it is taken and put in the lips with
        gp, gq = s.hold()[0]
        grip_t = (np.asarray(gp, float), rigfk.qmul(np.asarray(gq, float), rigfk.qaxis((0.0, 0.0, 1.0), s.canon_roll()[g])))
        s.using(g)
        r_mouth, _ = s.r_at_mouth(DIP_LIGHT, s.placed_dir())
        r_open = s.r_at_mouth(DIP_LIGHT, s.placed_dir(), sc.CIG_OPEN, sc.CIG_OPEN_SPREAD)[0]
        r_release, entry_l = s.r_release_pose(), s.entry_l
        near0 = s.near_lips(r_mouth, 0.02)
        s.using(g0)
        lips0 = frame0(JOIN_R + 0.07)[1]["cigarette"]
        if lips0[0] != "pose":
            raise ValueError(f"{name}: the cigarette isn't alone in the lips at {JOIN_R + 0.07} s")
        join = JOIN_R + 0.07
        hold, l_entry = self.l_hold, hands0["L"]
        PP = self.pack_pose(hold)

        def low(dx):
            return with_(s.comfortable("L", np.asarray(hold.pos) + np.array([dx, -0.13, -0.03]), dict(hold.curls)), thumb_y=hold.thumb_y)

        def as_held(h):
            return with_(h, curls=dict(hold.curls), spreads={}, thumb_y=hold.thumb_y)
        clap_l, clap_r = with_(self.clap_l, curls=dict(hold.curls), thumb_y=hold.thumb_y), self.clap_r
        dn = -nrm(clap_r.palmar)                         # the clap's line: the left hand down it, the right hand up
        l_back = with_(clap_l, move=tuple(-dn * 0.034))
        # presented to the take turned a little (pinch: without it the right wrist folded 71 deg to reach it, with it 23)
        a_ = self.present.get(g, 0.0)
        present = with_(hold, fingers=sc.rodrigues(hold.fingers, np.array([0.0, 1.0, 0.0]), a_), palmar=sc.rodrigues(hold.palmar, np.array([0.0, 1.0, 0.0]), a_))
        P2 = self.pack_pose(present)
        left = Track([key(0.0, as_held(entry_l)), key(0.42, low(-0.03), "pass"), key(T_UP, hold), key(T_PALM - 0.40, hold),
                      # the wrist turns it upright and the hand draws back, in to meet the right palm, off it and back
                      key(T_PALM, l_back), key(T_PALM + 0.05, l_back), key(T_SLAP, clap_l, "in"), key(T_SLAP + 0.05, with_(clap_l, move=tuple(dn * 0.004))),
                      key(T_SLAP + 0.13, with_(clap_l, move=tuple(-dn * 0.010)), "pass"), key(T_SLAP + 0.44, present), key(T_MOUTH - 0.10, present), key(T_REGRIP - 0.16, hold), key(T_LOWER, hold),
                      key(T_LOWER + 0.26, low(-0.05), "pass"), key(D - 0.04, as_held(l_entry)), key(D, l_entry)], flow=True)

        def bent(h):
            return sum(max(0.0, abs(float(x)) - m) for x, m in zip(s.wrist("R", h), (55, 22, 80))) + 1.5 * max(0.0, s.wrist_bend("R", h) - 42.0)
        up, fwd = s.tool_dir(PP, (0.0, 0.0, -1.0)), s.tool_dir(PP, (0.0, -1.0, 0.0))
        rgt = s.tool_dir(PP, (1.0, 0.0, 0.0))
        tk = self.take[g]
        C_ROT = tk["R"] @ preview.q2m(grip_t[1])           # the cigarette in the pack (pack frame), as that grip holds it
        self.report.setdefault("off axis deg", {})[name] = round(math.degrees(math.acos(min(1.0, float(C_ROT[2, 2])))), 2)

        def carrier(t, pose=PP):
            Q = preview.q2m(pose[1])
            q = choreo.q_from_m(Q @ C_ROT)
            z = TOP_Z - self.up_at(t) - drawn(t)
            return pose[0] + Q @ np.array([DRAW_X, DRAW_Y, z]) - rigfk.qrot(q, preview.cig_local(q, (0.0, 0.0, 0.0))), q

        def drawn(t):
            return (PULL - POP + RAISE) * sc.ease((t - T_PULL0) / (T_PULL1 - T_PULL0))

        def holding(t):
            """The hand holding the cigarette where it is."""
            pos, q = carrier(t, P2)
            h = s.hand_from_palm("R", *s.palm_from_prop(pos, q, grip_t), tk["curls"], tk["spreads"], tk["ty"], tk["hint"])
            return with_(h, thumb_y=tk["ty"])

        take0, h_out = holding(T_PULL0), holding(T_PULL1)
        up2, fwd2, rgt2 = (s.tool_dir(P2, v) for v in ((0.0, 0.0, -1.0), (0.0, -1.0, 0.0), (1.0, 0.0, 0.0)))
        clear = with_(h_out, move=tuple(up2 * 0.022 + fwd2 * 0.015))
        mid = min((with_(clear, pos=(np.asarray(clear.pos) + np.asarray(near0.pos)) / 2 + np.array(d), hint=nrm(np.asarray(clear.hint) + np.asarray(near0.hint)),
                         **dict(zip(("fingers", "palmar"), sc.turn_part(clear, near0, u))))
                   for u in (0.35, 0.5, 0.65) for d in ((0.03, 0.0, 0.015), (0.015, -0.02, 0.02), (0.045, -0.01, 0.0))), key=bent)
        re = Track([key(T_PULL1, h_out), key(T_PULL1 + 0.16, clear, "pass"), key(T_PULL1 + 0.44, mid, "pass"),
                    key(T_MOUTH - 0.20, near0, "pass"), key(T_MOUTH, r_mouth)], flow=True)
        open_c = {**take0.curls, 1: tuple(np.array(take0.curls[1]) + (-16, -4, -6)), 2: tuple(np.maximum(np.array(take0.curls[2]) + (-18, -8, -4), 0))}
        # it comes to the cigarette from the right, open, and closes on it
        p_open = with_(take0, curls=open_c, move=tuple(rgt2 * 0.012))

        def on(deg):
            return self.hand(PP, self.on_lid(deg))

        def off(h, u, f):
            return with_(h, curls={1: tuple(np.array(h.curls[1]) + (-12, -4, -4)), 2: tuple(np.maximum(np.array(h.curls[2]) - 12, 0)),
                                   3: tuple(np.maximum(np.array(h.curls[3]) - 12, 0))}, move=tuple(up * u + fwd * f))
        shut, back = on(0.0), on(LID_OPEN)
        r_low = with_(shut, move=(0.07, -0.12, -0.04))
        ra = Track([key(0.0, with_(s.entry_r, curls=dict(sc.RELAXED_R), thumb_y=0.0)), key(0.46, r_low, "pass"),
                    key(T_GRIP - 0.16, off(shut, 0.030, 0.012), "pass"), key(T_GRIP, shut)], flow=True)
        slap = with_(clap_r, move=tuple(dn * PULL_SHORT))   # (stops short of the clap pose, as the mouth start's taps: TAP_SHORT)

        # the ways round: not through the pack or the left hand (bones against bones and the pack's box, the gloves' thickness off),
        # an easy wrist, the pack where the left hand has it at that moment
        L_B = {}

        def cost_of(h, t):
            lh = left.at(t)
            k = round(t, 3)
            if k not in L_B:
                pp = self.pack_pose(lh)
                L_B[k] = (np.asarray(s.hand_points_cam("L", lh)), pp[0], preview.q2m(pp[1]))
            LP, o, Qm = L_B[k]
            P = np.asarray(s.hand_points_cam("R", h))
            q = (np.array([rig.to_root(x) for x in P]) - o) @ Qm
            d = np.maximum(np.abs(q - np.array([0.0, (Y0 + Y1) / 2 + 0.006, -0.012])) - np.array([HALF_WIDTH, (Y1 - Y0) / 2 + 0.008, HALF_HEIGHT + 0.016]), 0.0)
            gap = float(np.min(np.linalg.norm(P[:, None] - LP[None], axis=2)))
            w = sum(max(0.0, abs(float(x)) - m) for x, m in zip(s.wrist("R", h), (55, 22, 80))) + 1.5 * max(0.0, s.wrist_bend("R", h) - 42.0)
            return w + 2500.0 * max(0.0, 0.030 - gap) + 2500.0 * max(0.0, 0.014 - float(np.linalg.norm(d, axis=1).min()))

        def way(keys, i, options):
            """The key i of keys picked so the whole way through it is clear: each option tried in the track."""
            best = None
            for h in options:
                ks = keys[:i] + [(keys[i][0], h) + tuple(keys[i][2:])] + keys[i + 1:]
                tr = Track(ks, flow=True)
                a, b = ks[max(i - 1, 0)][0], ks[min(i + 1, len(ks) - 1)][0]
                # (both ends are contacts of their own: judged a little inside them)
                c = sum(cost_of(tr.at(t), t) for t in np.linspace(a + 0.15 * (b - a), b - 0.12 * (b - a), 6)) + 0.4 * cost_of(h, ks[i][0])
                if best is None or c < best[0]:
                    best = (c, ks)
            self.report.setdefault("ways", {}).setdefault(name, []).append(round(best[0], 1))
            return best[1]

        def turned(a, b, u, at, curls):
            f, pl = sc.turn_part(a, b, u)
            return with_(b, pos=at, fingers=f, palmar=pl, curls=curls, hint=nrm(a.hint * (1 - u) + b.hint * u))
        away = off(back, 0.030, 0.05)
        apart = with_(slap, move=tuple(dn * 0.052 + np.array([0.012, 0.0, -0.006])))
        lift = with_(off(back, 0.0, 0.0), move=tuple(rig.dir_to_cam(preview.q2m(PP[1]) @ lid_turn(LID_OPEN) @ np.array([0.0, -0.25, -1.0])) * 0.020 + rgt * 0.004))
        away = with_(away, move=tuple(rgt * 0.03 + up * 0.012))
        ks = [key(T_OPENED, back), key(T_OPENED + 0.11, lift, "away"), key(T_OPENED + 0.27, away, "pass"), key(T_OPENED + 0.46, apart, "pass"),
              key(T_PALM + 0.05, apart)]
        ks = way(ks, 3, [turned(away, apart, u, np.asarray(apart.pos) + rgt * a + up * b + fwd * c, sc.lerp_curls(away.curls, apart.curls, 0.6))
                         for u in (0.3, 0.5, 0.7) for a in (0.04, 0.09, 0.14) for b in (-0.01, 0.03, 0.07) for c in (0.01, 0.05, 0.09)])
        # off the bump the fingers open as the hand comes round to the cigarette, the pack going back beside it
        near_ = with_(p_open, move=tuple(rgt2 * 0.018))
        half = sc.lerp_curls(slap.curls, p_open.curls, 0.55)
        k2 = [key(T_SLAP + 0.05, with_(slap, move=tuple(dn * 0.004))), key(T_SLAP + 0.24, slap, "pass"), key(T_SLAP + 0.44, p_open, "pass"),
              key(T_OPEN, near_), key(T_PINCH, take0)]
        sweep = lambda u, cu, us: [turned(slap, p_open, v, np.asarray(slap.pos) * (1 - u) + np.asarray(near_.pos) * u + rgt * a + up * b + fwd * c, cu)
                                   for v in us for a in (0.0, 0.04, 0.08) for b in (-0.06, -0.03, 0.0, 0.03) for c in (0.0, 0.03, 0.06)]
        k2 = way(k2, 1, sweep(0.15, half, (0.15, 0.3, 0.45)))
        k2 = way(k2, 2, sweep(0.8, p_open.curls, (0.65, 0.8, 0.95)))
        k2 = way(k2, 1, sweep(0.15, half, (0.15, 0.3, 0.45)))
        rb = Track(ks + [key(T_SLAP, slap, "in")] + k2, flow=True)

        # between the lips and the pack: whichever share of the turn bends the wrist least
        at = np.asarray(off(back, 0.05, 0.05).pos) + np.array([0.03, 0.0, 0.0])
        on_way = min((with_(off(back, 0.05, 0.05), pos=at + np.array(d), **dict(zip(("fingers", "palmar"), sc.turn_part(r_release, back, u))))
                      for u in (0.3, 0.5, 0.7, 0.85, 1.0) for d in ((0, 0, 0), (0.03, -0.02, 0.0), (0, 0.02, 0.02))),
                     key=lambda h: bent(h))
        off_lips = min((with_(r_release, pos=np.asarray(r_release.pos) + np.array(d), **dict(zip(("fingers", "palmar"), sc.turn_part(r_release, on_way, u))))
                        for u in (0.0, 0.2, 0.4, 0.6, 0.8) for d in ((0.03, -0.02, 0.06), (0.03, -0.05, 0.05), (0.05, -0.03, 0.07), (0.02, 0.0, 0.07))),
                       key=lambda h: bent(h))
        rc = Track([key(T_MOUTH, r_mouth), key(T_LET, r_mouth), key(T_LET + 0.10, r_open), key(T_LET + 0.24, r_release, "away"),
                    key(T_LET + 0.38, off_lips, "pass"),
                    key(T_LET + 0.53, on_way, "pass"),
                    key(T_REGRIP - 0.10, off(back, 0.026, 0.012), "pass"), key(T_REGRIP, back)], flow=True)
        # (reach() has the hand from T_SHUT)
        out = [key(T_SHUT, shut), key(T_SHUT + 0.12, off(shut, 0.028, 0.012))]
        rd = Track(out, flow=True)

        def right(t):
            if t < T_GRIP:
                return ra.at(t)
            if t <= T_OPENED:
                return on(self.lid_at(t))
            if t < T_PINCH:
                return rb.at(t)
            if t <= T_PULL1:
                return holding(t)
            if t < T_MOUTH:
                return re.at(t)
            if t < T_REGRIP:
                return rc.at(t)
            return on(self.lid_at(t)) if t <= T_SHUT else rd.at(t)

        def frame(t):
            if t >= D + join:
                return frame0(t - D)
            lh = left.at(t) if t < D else frame0(t - D)[0]["L"]
            if t <= T_PULL1:
                palm = rig.to_root(lh.pos), choreo.palm_rotation(rig, lh.fingers, lh.palmar)
                cig = ("hand", "L", choreo.relative(*palm, *carrier(t, self.pack_pose(lh))))
            elif t < T_LET + 0.02:
                cig = ("hand", "R", grip_t)
            else:
                cig = lips0
            if t < D:
                props = {"cigarette": cig, "lighter": props0.get("lighter", ("hand", "L", s.light_grip))}
                return {"R": right(t), "L": lh}, props, {"cigarette": True, "lighter": False, "flame": False, "ember": False}, DIP_LIGHT
            _, props, flags, dip = frame0(t - D)
            return {"R": right(t), "L": lh}, dict(props, cigarette=cig), dict(flags, cigarette=True), dip

        # The support hand gives to what the other does to the pack (2026-11-30: it was dead still 0.8, 1.3 and 0.6 s): down under the
        # thumb and back as the lid tips, against the pull, low while the eyes are on the lips, down under the closing fingers. The
        # other hand goes with it exactly while it touches the pack (the contacts stay the solved ones).
        G_ = np.array([(T_UP - 0.05, 0, 0, 0), (T_GRIP, 1, -4, 2), (T_GRIP + 0.24, -1, -8, 7), (T_OPENED + 0.07, -2, 2, 2), (T_PALM - 0.40, 0, 0, 0),
                       (T_SLAP + 0.44, 0, 0, 0), (T_PINCH - 0.18, -2, 4, -2), (T_PINCH, 2, -2, 0), (T_PULL0 + 0.17, -1, -10, 2), (T_PULL1 + 0.10, -4, -5, 3), (T_PULL1 + 0.34, -8, -11, 5),
                       (T_MOUTH - 0.10, -11, -15, 6), (T_LET + 0.25, -9, -13, 5), (T_REGRIP - 0.06, 0, -1, 0), (T_REGRIP + 0.10, 1, -5, 3),
                       (T_SHUT - 0.02, 0, -9, 5), (T_LOWER + 0.02, 0, 0, 0)], float)
        give_ = PchipInterpolator(G_[:, 0], G_[:, 1:] / 1000.0)

        def give(t):
            return (give_(t) if G_[0, 0] < t < G_[-1, 0] else np.zeros(3)) + sc.life(t, T_LOWER + 0.3, 0.0011)

        def touching(t):
            """1 while the right hand is on the pack (or the cigarette in it), eased in and out."""
            return max(sc.ease((t - (a - 0.22)) / 0.18) * (1.0 - sc.ease((t - b) / o))
                       for a, b, o in ((T_GRIP, T_OPENED, 0.30), (T_PALM - 0.20, T_SLAP + 0.05, 0.20), (T_PINCH, T_PULL1, 0.30), (T_REGRIP, T_SHUT, 0.25)))

        inner = frame

        def frame(t):
            hands, props, flags, dip = inner(t)
            if t >= T_LOWER + 0.3:
                return hands, props, flags, dip
            g, w = give(t), touching(t)
            R = with_(hands["R"], move=tuple(g * w))
            # ring and little finger a moment behind the hand (they touch nothing in the pack)
            lag = (1.0 - w) * (1.0 - sc.ease((t - T_PINCH) / 0.1) * (1.0 - sc.ease((t - T_LET - 0.2) / 0.2)))
            if lag > 0.0 and t > 0.1:
                late = inner(t - 0.06)[0]["R"].curls
                R = with_(R, curls={**R.curls, **{d: tuple(np.array(R.curls[d]) * (1 - lag) + np.array(late[d]) * lag) for d in (4, 5)}})
            x = t - T_SLAP - 0.05
            ring = 0.006 * math.exp(-x / 0.11) * math.sin(2 * math.pi * x / 0.15) * sc.ease((0.42 - x) / 0.12) if 0.0 < x < 0.42 else 0.0
            g = g + dn * ring
            return {"R": R, "L": with_(hands["L"], move=tuple(g))}, props, flags, dip

        spec = next((e for e in events0 if e[1] == "SmokerTimeline"), None)
        tl = shift(tlm.parse(spec[2]) if spec is not None else tlm.Timeline(), D)
        tl.pgrip = self.grip
        tl.keys("Pack", "vis", [(0.0, 1.0), (D - 0.06, 0.0)])
        tl.keys("Cig", "out", [(0.0, 0.0), (T_PULL0 + 0.5 * (T_PULL1 - T_PULL0), 1.0)])
        tl.keys("Cig", "settle", settle_keys(((T_SLAP, 1.0),)))
        tl.keys("PackLid", "rx", [(0.0, 0.0), (T_GRIP, 0.0), (T_OPENED, LID_OPEN)] + wobble(((T_SLAP, HIT2),), T_SLAP, T_SLAP + RING) + [(T_REGRIP, LID_OPEN), (T_SHUT, 0.0)])
        events = [(e[0] + D,) + tuple(e[1:]) for e in events0 if e[1] != "SmokerTimeline"]
        events += [(0.12, "SmokerPackSound", "", SOUND_OUT), (T_GRIP + 0.08, "SmokerPackSound", "", SOUND_OPEN),
                   (T_SLAP, "SmokerPackSound", "", SOUND_SLAP), (T_PULL0, "SmokerPackSound", "", SOUND_DRAW), (T_SHUT - 0.02, "SmokerPackSound", "", SOUND_CLOSE),
                   (T_LOWER + 0.2, "SmokerPackSound", "", SOUND_STOW), (0.0, "SmokerTimeline", tl.spec(), 0)]
        PackStart.timelines[name] = tl
        return length0 + D, frame, events, None, None

    @staticmethod
    def rung(h, t, hits, dn):
        """The left hand with the pack, moved by the hits: along the clap's line (dn) and rolled, mostly in the picture (a tilt away could not be seen)."""
        x, a = bumped(t, B_PACK, hits) / 1000.0, bumped(t, B_TILT, hits)
        if x == 0.0 and a == 0.0:
            return h
        ax = np.array([0.35, 0.0, 0.937])
        return with_(h, move=tuple(dn * x), fingers=sc.rodrigues(h.fingers, ax, a), palmar=sc.rodrigues(h.palmar, ax, a))

    # --- the candy-bar start -------------------------------------------------------------------------------------------

    def thumb_table(self, which, deg):
        """The left thumb (curls, spread, thumb_y) on the lid at deg, from the stills Joel approved (pack_poses.json)."""
        tab = self.thumb[which]
        ks = sorted(tab)
        deg = min(max(deg, ks[0]), ks[-1])
        i = min(max(int(np.searchsorted(ks, deg, "right")) - 1, 0), len(ks) - 2)
        u = (deg - ks[i]) / (ks[i + 1] - ks[i])
        return np.asarray(tab[ks[i]]) * (1 - u) + np.asarray(tab[ks[i + 1]]) * u

    @staticmethod
    def with_thumb(h, x, w=1.0):
        c0 = np.asarray(h.curls[1], float)
        return with_(h, curls={**h.curls, 1: tuple(c0 * (1 - w) + np.asarray(x[:3]) * w)},
                     spreads={**h.spreads, 1: h.spreads.get(1, 0.0) * (1 - w) + x[3] * w}, thumb_y=h.thumb_y * (1 - w) + x[4] * w)

    @staticmethod
    def lid_m(t):
        if t < M_SHUT0:
            return LID_OPEN * sc.ease((t - M_OPEN0) / (M_OPENED - M_OPEN0))
        return LID_OPEN * (1.0 - sc.ease((t - M_SHUT0) / (M_SHUT - M_SHUT0)))

    @staticmethod
    def up_m(t):
        first = RAISE + (thrown(t - M_TAP1, 0.0) / POP) * 0.004        # the first hit loosens it
        return first if t <= M_TAP2 else thrown(t - M_TAP2, first)

    @staticmethod
    def dip_m(t):
        """The head dips toward the pack as it comes up to the mouth and back up as the cigarette settles."""
        return MOUTH_DIP * sc.ease((t - (M_NEAR - 0.45)) / 0.55) * (1.0 - sc.ease((t - M_OFF) / (M_SETTLED - M_OFF)))

    def mouth_pack(self, lips):
        """The pack at the mouth (root pose) with its raised cigarette's filter where the lips hold one, all in the head's frame
        dipped MOUTH_DIP: the pack tipped MOUTH_PITCH down from the cigarette's smoking line, rolled MOUTH_ROLL (lid up)."""
        rig = self.rig
        pos, rot = lips
        fil = choreo.cig_point(pos, rot, (0.0, 0.0, 0.0))
        ac = rig.dir_to_cam(choreo.cig_point(pos, rot, (0.0, 0.0, CIG_LEN)) - fil)
        down = [sc.rx(a) @ ac for a in (-MOUTH_PITCH, MOUTH_PITCH)]
        axr = rig.dir_to_root(min(down, key=lambda v: v[1]))
        b = nrm(np.cross(axr, [0.0, 1.0, 0.0]))
        b = sc.rodrigues(b, axr, MOUTH_ROLL)
        Q0 = np.stack([b, np.cross(axr, b), axr], 1)
        # the whole arrangement turned with the head (about the camera, as style.mouth turns the lips)
        R = sc.rx(MOUTH_DIP)
        cols = np.stack([rig.dir_to_root(R @ rig.dir_to_cam(Q0[:, i])) for i in range(3)], 1)
        u, _, vt = np.linalg.svd(cols)
        Q = u @ vt
        fil_d = rig.to_root(R @ rig.to_cam(fil))
        P = fil_d - Q @ np.array([DRAW_X, DRAW_Y, TOP_Z - POP])
        return P, Q

    def mouth_hand(self, P, Q):
        """The approved hold carried to the pack at (P, Q): only the elbow (hint) chosen, the easiest wrist."""
        s, rig = self.s, self.rig
        hold, q = self.l_hold, choreo.q_from_m(Q)
        best = None
        for hi in itertools.product((-1.0, -0.7, -0.4), (-0.9, -0.5, -0.1), (-0.4, 0.0, 0.4)):
            h = with_(s.hand_from_palm("L", *s.palm_from_prop(P, q, self.grip), dict(hold.curls), {}, hold.thumb_y, nrm(np.array(hi))), thumb_y=hold.thumb_y)
            b = s.wrist_bend("L", h)
            w = np.abs(s.wrist("L", h))
            over = choreo.solve_arm(rig, "L", rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)[3]
            c = b + 2 * max(0.0, b - 24) + 2 * max(0.0, w[1] - 18) + max(0.0, w[2] - 70) + 80 * bool(over)
            if best is None or c < best[0]:
                best = (c, h)
        return best[1]

    def crush_mix(self, c):
        """The right hand's pose on the top at crush c (pack frame), between the fitted ones."""
        ks = sorted(self.crush_r)
        i = min(max(int(np.searchsorted(ks, c, "right")) - 1, 0), len(ks) - 2)
        return dict(self.mix(self.crush_r[ks[i]], self.crush_r[ks[i + 1]], min(max((c - ks[i]) / (ks[i + 1] - ks[i]), 0.0), 1.0)), hint=HINT)

    def crush_at(self, t):
        """Pack.crush at t (the client's timeline: smoothstep between its keys)."""
        ks = self.crush_keys()
        for (t0, v0), (t1, v1) in zip(ks, ks[1:]):
            if t < t1:
                return v0 + (v1 - v0) * sc.ease((t - t0) / (t1 - t0)) if t > t0 else v0
        return ks[-1][1]

    kind = ""

    def crush_keys(self):
        if self.kind == "_b":
            return [(X_PRESS0, 0.0), (X_PRESS0 + 0.26, 0.64), (X_PRESS0 + 0.38, 0.56), (X_HELD - 0.08, 1.0)]
        if self.kind == "_c":
            return [(X_PRESS0 + 0.12, 0.0), (X_PRESS0 + 0.50, 1.0)]
        return [(X_PRESS0, 0.0), (X_PRESSED, 1.0)]

    @staticmethod
    def lid_c(t):
        """_c: the thumb shuts the lid before the squeeze."""
        return LID_OPEN * (1.0 - sc.ease((t - (X_PRESS0 - 0.26)) / 0.36))

    @staticmethod
    def bottom_in(c):
        """How far the crushed pack's bottom (its lowest points, toward the right palm under it) has come up the pack, m."""
        import packcrush
        xs, ys = np.meshgrid(np.linspace(X0, X1, 13), np.linspace(Y0, Y1, 7))
        P = np.stack([xs.ravel(), ys.ravel(), np.full(xs.size, Z1)], 1)
        return float(Z1 - packcrush.crushed(P, c, (X0, X1, Y0, Y1, Z0, Z1), CRUSH_SEED)[:, 2].max())

    def build_mouth(self, base, name, golden=False, last=False):
        s, rig, D = self.s, self.rig, (LAST_PACKED if last else PACKED)
        length0, frame0, events0, _, _ = base
        hands0, props0, _, _ = frame0(0.0)
        lips0 = frame0(JOIN_R + 0.07)[1]["cigarette"]
        if lips0[0] != "pose":
            raise ValueError(f"{name}: the cigarette isn't alone in the lips at {JOIN_R + 0.07} s")
        join = JOIN_R + 0.07
        hold, l_entry = self.l_hold, hands0["L"]
        lips = (np.asarray(lips0[1], float), np.asarray(lips0[2], float))
        P_m, Q_m = self.mouth_pack(lips)
        M = self.mouth_hand(P_m, Q_m)
        # a root metre along the pack, in camera metres (the root is squashed)
        along = rig.dir_to_cam(Q_m[:, 2]) * float(np.linalg.norm(choreo.SQ)) / math.sqrt(3.0)
        self.report.setdefault("mouth wrist (bend, [flex, side, twist])", {})[name] = (round(s.wrist_bend("L", M)), [int(x) for x in s.wrist("L", M)])

        def low(dx):
            return with_(s.comfortable("L", np.asarray(hold.pos) + np.array([dx, -0.13, -0.03]), dict(hold.curls)), thumb_y=hold.thumb_y)

        def as_held(h):
            return with_(h, curls=dict(hold.curls), spreads={}, thumb_y=hold.thumb_y)
        clap_l, clap_r = with_(self.clap_l, curls=dict(hold.curls), thumb_y=hold.thumb_y), self.clap_r
        dn = -nrm(clap_r.palmar)                         # the tap's line: the right hand comes up it into the pack's bottom
        near = with_(M, move=tuple(along * 0.035))
        drawn_off = with_(M, move=tuple(along * MOUTH_OFF))
        lead = [key(0.0, as_held(l_entry)), key(0.42, low(-0.03), "pass"), key(T_UP, hold), key(M_LEAN - 0.34, hold),
                key(M_LEAN, clap_l), key(M_TAP2 + 0.16, clap_l),
                key(M_NEAR, near, "pass"), key(M_MOUTH, M, "in"), key(M_LET, M), key(M_OFF, drawn_off, "away")]
        if not last:
            left = Track(lead + [key(M_SHUT0, hold), key(M_LOWER, hold), key(M_LOWER + 0.34, low(-0.05), "pass"),
                                 key(D - 0.04, as_held(l_entry)), key(D, l_entry)], flow=True)
        else:
            # the empty pack tipped toward the eye, back to the taps' place, held there through the crumple (the fingers close: left_at),
            # drawn back, flicked off to the left with a roll of the wrist, and on out of sight
            view_x = np.array([1.0, 0.0, 0.0])

            def turned(h, deg, move):
                return with_(h, move=tuple(move), fingers=sc.rodrigues(h.fingers, view_x, deg), palmar=sc.rodrigues(h.palmar, view_x, deg))
            fz = np.array([0.0, 0.0, 1.0])
            upright = with_(clap_l, fingers=sc.rodrigues(clap_l.fingers, fz, CRUSH_ROLL), palmar=sc.rodrigues(clap_l.palmar, fz, CRUSH_ROLL))
            look = turned(upright, LOOK_TILT, (0.0, 0.0, 0.0))
            clap_l = upright
            wind = with_(clap_l, move=WIND_MOVE)
            rel = with_(clap_l, move=REL_MOVE, fingers=sc.rodrigues(clap_l.fingers, fz, TOSS_TURN * 0.7), palmar=sc.rodrigues(clap_l.palmar, fz, TOSS_TURN * 0.7))
            run = with_(clap_l, move=RUN_MOVE, fingers=sc.rodrigues(clap_l.fingers, fz, TOSS_TURN), palmar=sc.rodrigues(clap_l.palmar, fz, TOSS_TURN))
            left = Track(lead + [key(X_LOOK, look, "in"), key(X_LOOKED, look), key(X_LEAN, clap_l), key(X_HELD, clap_l),
                                 key(X_WIND, wind), key(X_REL, rel, "pass"), key(X_GONE, run, "away"),
                                 key(D - 0.04, as_held(l_entry)), key(D, l_entry)], flow=True)

        hits = ((M_TAP1, HIT1), (M_TAP2, HIT2))
        # the hand gives as its own thumb flips the lid (2026-12-03: it was dead still from 0.83 to 1.40): up a little before, down
        # under the thumb as it pushes, back up as the lid goes over. Only the left hand and what is in it: nothing else touches it
        # then. (The closing is left as it was: Joel likes it.)
        O_ = np.array([(T_UP - 0.02, 0, 0, 0), (M_THUMB + 0.04, 1, 3, -1), (M_OPEN0 + 0.16, -2, -8, 5), (M_OPENED - 0.02, -1, 3, 1), (M_LEAN - 0.20, 0, 0, 0)], float)
        flip_ = PchipInterpolator(O_[:, 0], O_[:, 1:] / 1000.0)

        def flip(t):
            return flip_(t) if O_[0, 0] < t < O_[-1, 0] else np.zeros(3)

        def thumb_w(t, a, b):
            return sc.ease((t - (a - 0.12)) / 0.12) * (1.0 - sc.ease((t - b) / 0.14))

        self_kind, crush = self.kind, self.crush_keys()

        def crush_now(t):
            keep, self.kind = self.kind, self_kind
            c = self.crush_at(t)
            self.kind = keep
            return c

        def left_at(t):
            h = left.at(t)
            if M_THUMB - 0.12 < t < M_OPENED + 0.14:
                x = np.array(self.thumb_table("open", min(self.lid_m(t), 60.0)), float)
                x[:3] -= THUMB_OPEN_EASE * np.array([0.3, 1.0, 1.0])
                h = self.with_thumb(h, x, thumb_w(t, M_THUMB, M_OPENED))
            elif not last and M_SHUT0 - 0.12 < t < M_SHUT + 0.14:
                x = np.array(self.thumb_table("close", self.lid_m(t)), float)
                x[:3] -= THUMB_CLOSE_EASE * np.array([0.3, 1.0, 1.0])
                h = self.with_thumb(h, x, thumb_w(t, M_SHUT0, M_SHUT))
            if last and self_kind == "_c" and X_PRESS0 - 0.38 < t < X_PRESS0 + 0.30:
                x = np.array(self.thumb_table("close", self.lid_c(t)), float)
                x[:3] -= THUMB_CLOSE_EASE * np.array([0.3, 1.0, 1.0])
                h = self.with_thumb(h, x, thumb_w(t, X_PRESS0 - 0.26, X_PRESS0 + 0.12))
            if last and t > X_PRESS0:
                # the fingers close with the card as it gives (the field's own ease of the crush), and stay closed on it to the throw;
                # they open off it as it leaves the hand
                # each finger on its own clock (Joel 2026-12-04: "all fingers should contribute"): the thumb sets against the back and the
                # index and middle start the squeeze, the ring and little close round after them; never AHEAD of the card (a lead would put
                # the glove into the pack before it has given), so the leaders run on the card's own clock and the others lag it
                o = 1.0 - sc.ease((t - X_REL) / 0.10)
                # (a lag never puts a finger ahead of the card: _b's crush gives back a little before the harder squeeze)
                adds = {d: crush_curls(min(crush_now(t - FINGER_LAG.get(d, 0.0)), crush_now(t))).get(d, (0, 0, 0)) for d in h.curls}
                h = with_(h, curls={d: tuple(np.asarray(h.curls[d], float) + o * np.asarray(adds[d], float)) for d in h.curls})
                h = with_(h, thumb_y=h.thumb_y + o * crush_thumb(crush_now(t))[0])
                if t < X_PRESSED + 0.12:
                    # the fist pumps in as it closes and eases back (the pack with it: it is in the hand's frame)
                    u = (t - X_PRESS0) / (X_PRESSED + 0.12 - X_PRESS0)
                    h = with_(h, move=tuple(nrm(np.asarray(h.palmar, float)) * SQUEEZE * math.sin(math.pi * u) ** 2))
            return self.rung(with_(h, move=tuple(sc.life(t, D, 0.0009) + flip(t))), t, hits, dn)

        # the right hand: down out of the way, up under the pack for the two taps, back down to rest, then straight to the lips
        # where the light-up takes the cigarette (its own first second, the hand miming bringing one up, is skipped: Joel saw it
        # "doing weird things" when this followed it from D)
        r_low = with_(clap_r, curls=dict(sc.RELAXED_R), thumb_y=0.0, move=(0.06, -0.15, -0.04))
        r0 = frame0(0.0)[0]["R"]

        def tap_off(d):
            return with_(clap_r, move=tuple(dn * d))
        ks = [key(0.0, with_(s.entry_r, curls=dict(sc.RELAXED_R), thumb_y=0.0)), key(0.50, r_low, "pass"), key(M_LEAN - 0.30, r_low),
              key(M_LEAN + 0.03, tap_off(0.040)), key(M_TAP2 + 6 * F_, tap_off(0.040)), key(M_TAP2 + 0.85, r0)]
        if not last:
            ks += [key(M_LOWER + 0.30, r0)]
        else:
            # (the left hand crumples it alone: the right hand rests as after the mouth start's taps, then reach() sends it to the shield.
            # 2026-12-03 lab: a two-handed crush left of the cigarette had the right arm across under the cigarette and the hand over the
            # whole pack; the right palm can't reach the pack's bottom in the taps' hold either, it claps the heel of the fist)
            ks += [key(X_GONE + 0.30, r0)]
        resting = Track(ks, flow=True)

        def right_at(t):
            """Up under the pack: the palm drawn back, up into it, giving with it, off it."""
            h = resting.at(t)
            for t0, k in hits:
                if -6 * F_ < t - t0 < 6 * F_ and (t - t0 < 0 or t0 == M_TAP2 or t < M_TAP2 - 6 * F_):
                    y = float(B_PALM(t - t0))
                    h = with_(h, move=tuple(dn * ((y if t < t0 else y * (k if t < t0 + F_ else 1.0)) / 1000.0 + TAP_SHORT * (40.0 - min(y, 40.0)) / 40.0 - 0.040)))
            g = bumped(t, B_FINGERS, hits)
            return with_(h, curls={d: tuple(np.array(h.curls[d]) + g * np.array([1.0, 0.6, 0.3])) for d in (2, 3, 4, 5)}) if g else h

        spin = [0.0]                                     # its roll in the pack (round: any): set below to the lips' own

        def carrier(t, lh):
            pose = self.pack_pose(lh)
            Qp = preview.q2m(pose[1])
            q = rigfk.qmul(choreo.q_from_m(Qp), rigfk.qaxis((0.0, 0.0, 1.0), spin[0]))
            return pose[0] + Qp @ np.array([DRAW_X, DRAW_Y, TOP_Z - self.up_m(t)]) - rigfk.qrot(q, preview.cig_local(q, (0.0, 0.0, 0.0))), q

        # the cigarette the lips took: where it was in the pack at M_LET, turning about its filter end into the lips' own line
        # (and back up with the head) once the pack is off it
        take = carrier(M_LET, left.at(M_LET))
        a0 = rigfk.qrot(take[1], np.array([0.0, 0.0, 1.0]))
        a1 = rigfk.qrot(lips[1], np.array([0.0, 0.0, 1.0]))
        c_ = np.cross(a0, a1)
        swing = Rotation.from_rotvec(nrm(c_) * math.atan2(float(np.linalg.norm(c_)), float(a0 @ a1))) if np.linalg.norm(c_) > 1e-9 else Rotation.identity()
        # the cigarette lies in the pack already rolled as the lips will hold it: tipped into their line it needs no turn about itself
        spin[0] = math.degrees(((swing * Rotation.from_quat(take[1])).inv() * Rotation.from_quat(lips[1])).as_rotvec()[2])
        take = carrier(M_LET, left.at(M_LET))

        def end(p, q):
            return p + rigfk.qrot(q, preview.cig_local(q, (0.0, 0.0, 0.0)))
        f0, f1 = end(*take), end(*lips)
        tipped = (swing * Rotation.from_quat(take[1])).as_quat()
        tip_ = Slerp([0, 1], Rotation.from_quat(np.stack([take[1], tipped])))
        roll_ = Slerp([0, 1], Rotation.from_quat(np.stack([tipped, lips[1]])))
        self.report.setdefault("lips: tipped, then rolled about itself (deg)", {})[name] = (
            round(math.degrees(swing.magnitude()), 1), round(math.degrees((Rotation.from_quat(tipped).inv() * Rotation.from_quat(lips[1])).magnitude()), 1))

        def in_lips(t):
            if t < M_SETTLED:
                u = sc.ease((t - M_OFF) / (M_SETTLED - M_OFF))
                q = tip_(u).as_quat()
                f = f0 + (f1 - f0) * u
            else:
                q = roll_(sc.ease((t - M_SETTLED) / (M_LOWER + 0.2 - M_SETTLED))).as_quat()
                f = f1
            return ("pose", f - rigfk.qrot(q, preview.cig_local(q, (0.0, 0.0, 0.0))), q)

        def frame(t):
            if t >= D + join:
                return frame0(t - D)
            lh = left_at(t) if t < D else frame0(t - D)[0]["L"]
            if t < M_LET:
                palm = rig.to_root(lh.pos), choreo.palm_rotation(rig, lh.fingers, lh.palmar)
                cig = ("hand", "L", choreo.relative(*palm, *carrier(t, lh)))
            elif t < D:
                cig = in_lips(t)
            else:
                cig = lips0
            if t < D:
                props = {"cigarette": cig, "lighter": props0.get("lighter", ("hand", "L", s.light_grip))}
                return {"R": right_at(t), "L": lh}, props, {"cigarette": True, "lighter": False, "flame": False, "ember": False}, DIP_LIGHT + self.dip_m(t)
            _, props, flags, dip = frame0(t - D)
            return {"R": right_at(t), "L": lh}, dict(props, cigarette=cig), dict(flags, cigarette=True), dip

        spec = next((e for e in events0 if e[1] == "SmokerTimeline"), None)
        tl = shift(tlm.parse(spec[2]) if spec is not None else tlm.Timeline(), D)
        tl.pgrip = self.grip
        tl.keys("Cig", "out", [(0.0, 0.0), (M_LET, 1.0)])
        tl.keys("Cig", "settle", settle_keys(((M_TAP1, 0.45), (M_TAP2, 1.0))))
        lid = [(0.0, 0.0), (M_OPEN0, 0.0), (M_OPENED, LID_OPEN)] + wobble(hits, M_TAP1, M_TAP2 + RING)
        events = [(e[0] + D,) + tuple(e[1:]) for e in events0 if e[1] != "SmokerTimeline"]
        events += [(0.12, "SmokerPackSound", "", SOUND_OUT), (M_OPEN0 + 0.04, "SmokerPackSound", "", SOUND_OPEN),
                   (M_TAP1, "SmokerPackSound", "", SOUND_SLAP), (M_TAP2, "SmokerPackSound", "", SOUND_SLAP), (M_LET, "SmokerPackSound", "", SOUND_DRAW)]
        if not last:
            tl.keys("Pack", "vis", [(0.0, 1.0), (D - 0.06, 0.0)])
            tl.keys("PackLid", "rx", lid + [(M_SHUT0, LID_OPEN), (M_SHUT, 0.0)])
            events += [(M_SHUT - 0.02, "SmokerPackSound", "", SOUND_CLOSE), (M_LOWER + 0.2, "SmokerPackSound", "", SOUND_STOW)]
        else:
            tl.keys("Pack", "vis", [(0.0, 1.0), (X_REL + F_, 0.0)])
            tl.keys("PackLid", "rx", lid + ([(X_PRESS0 - 0.26, LID_OPEN), (X_PRESS0 + 0.10, 0.0)] if self_kind == "_c" else [(X_PRESS0, LID_OPEN), (X_PRESSED, LID_OPEN * X_LID)]))
            tl.keys("Pack", "crush", [(0.0, 0.0)] + crush)
            events += [(crush[0][0] + 0.02, "SmokerPackSound", "", SOUND_CRUSH), (X_REL, "SmokerPackToss", "", 0)]   # (its launch: build)
        events += [(0.0, "SmokerTimeline", tl.spec(), 0)]
        PackStart.timelines[name] = tl
        return length0 + D, frame, events, None, None

    def toss_launch(self, left_at):
        """The thrown pack's launch (SmokerPackToss: DiscardLaunch's form): its middle's speed over the last drawn frame before the
        release, as drawn (the squash in it), camera axes, clip m/s; the hand's turn, deg/s; nothing added by the fingers."""
        rig, h_ = self.rig, 1.0 / 30.0
        mid = np.array([0.0, (Y0 + Y1) / 2, 0.0])
        (p0, q0), (pm, qm) = self.pack_pose(left_at(X_REL)), self.pack_pose(left_at(X_REL - h_))
        v = (rig.to_cam(p0 + rigfk.qrot(q0, mid)) - rig.to_cam(pm + rigfk.qrot(qm, mid))) / h_
        dq = rigfk.qmul(q0, choreo.qinv(qm))
        dq = -dq if dq[3] < 0 else dq
        ang = 2 * math.acos(min(1.0, float(dq[3])))
        w = rig.cam_axes.T @ (nrm(dq[:3]) * math.degrees(ang) / h_) if ang > 1e-6 else np.zeros(3)
        return ";".join(n + "=" + ",".join(f"{x:.3f}" for x in vec) for n, vec in (("v", v), ("w", w), ("push", np.zeros(3)), ("spin", np.zeros(3))))


def blend(a, b, u):
    """A hand between two (position, turn and fingers)."""
    h = sc.slerp_hand(a, b, u)
    return with_(h, pos=np.asarray(a.pos) * (1 - u) + np.asarray(b.pos) * u)


def remap(tl, f):
    out = tlm.Timeline()
    out.grip, out.grip2, out.pgrip = tl.grip, tl.grip2, tl.pgrip
    out.drop = None if tl.drop is None else f(tl.drop)
    for (part, ch), ks in tl.channels.items():
        out.channels[(part, ch)] = [(f(t), v) for t, v in ks]
    return out


def shift(tl, by):
    out = tlm.Timeline()
    out.grip, out.grip2 = tl.grip, tl.grip2
    out.drop = None if tl.drop is None else tl.drop + by
    for (part, ch), ks in tl.channels.items():
        out.channels[(part, ch)] = [(t + by, v) for t, v in ks]
    return out


class Shifted:
    """A track read D later (the tool checks' left hand of a wrapped light-up)."""

    def __init__(self, track, by):
        self.track, self.by = track, by
        self.keys = [(k[0] + by,) + tuple(k[1:]) for k in track.keys]

    def at(self, t):
        return self.track.at(t - self.by)


def register(style, name, golden=False, D=None, start=None):
    """The per-clip tables the checks read, for clip `name` now wrapped (same name): its times D later, and the cigarette
    the lips' from T_LET on, into the base's own window (no hand touches it there before it is lit)."""
    st = start or START
    D = {"mouth": STOWED, "last": LAST_STOWED}.get(st, PULL_STOWED) - (GOLD_CUT if golden else 0.0) if D is None else D
    let = M_LET if st in ("mouth", "last") else T_LET * PULL_END / D_DRAW
    lw = getattr(style, "lips_window", {}).get(name)
    if lw is not None:
        wins = [(a + D, b + D) for a, b in lw] if isinstance(lw, list) else [(lw[0] + D, lw[1] + D)]
        wins = [(let + 0.02, wins[0][1])] + wins[1:]
        style.lips_window[name] = wins if len(wins) > 1 else wins[0]
    for table in ("contact_times", "moments"):
        tab = getattr(style, table, None)
        if tab is not None and name in tab:
            tab[name] = [t + D for t in tab[name]]
    if name in getattr(style, "timelines", {}):
        style.timelines[name] = PackStart.timelines.get(name, shift(style.timelines[name], D))
    if name in getattr(style, "tracks", {}):
        r, l = style.tracks[name]
        style.tracks[name] = (Shifted(r, D), Shifted(l, D))
