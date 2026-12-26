"""Classic style: cigarette between index and middle finger, lit in the lips with the lighter cupped below
it and the right hand shielding the flame (the composition Joel referenced), drags to the lips, a toss.

Props are authored first and the hands derived from them through fitted grips, so the contacts are exact
by construction: cigarette at the lips -> right palm; flame under the tip -> lighter -> left palm.
Poses are in the NEUTRAL camera's space (x right, y up, z forward, metres; the body frame as you see it).
"""
import itertools
import math
import os

import numpy as np

import choreo
import preview
import rigfk
from choreo import Hand

# --- fitted grips (tools/clips: grip fits on the skinned hands_bear_tactical_long mesh) ----------------
# the deeper V (Joel, 2026-11-25: "deeper V, closed hand"; tools/clips/grip_deep.py): the cigarette between the index
# and middle fingers just short of their second knuckles, the two gently bent, each pressing the paper 1.6 mm (glove);
# ring and little curled in, the thumb tucked toward the palm side of the middle finger (glove ~1 cm off it, clear of
# the cigarette). The old grip (open fingertips, thumb hanging low: the review's "open C") was
# CIG_GRIP (-0.16069, -0.02349, -0.02373) / (-0.22133, -0.65719, -0.33658, 0.63705), curls 1 (5, 20, 15), 2 (12, 28, 12),
# 3 (18, 32, 12), 4 (50, 60, 35), 5 (58, 58, 35), spreads 2 -9, 3 2, thumb_y 0
# 2026-11-27 (Joel: "the thumb obstructs the filter"; grip audit .work/audit27/before.txt: index and middle held it
# -0.2..1.9 cm from the filter END, 13-15 mm into the mouth zone at every drag, and the thick glove's thumb was 2.4 mm in
# the filter end on every frame): the cigarette slid 1.5 cm through the same fingers (grip_v.py), held at the filter /
# paper join with ~1.3 cm of filter free for the lips; the thumb refitted on the thickest glove next to its old pose,
# clear of the shaft and off the filter end. Was CIG_GRIP (-0.13753, -0.02186, -0.02055), thumb (60, 50, 10) y -40.
# 2026-12-05 (Joel, with a reference photo: "the cigarette currently sits too deep between the fingers. Move it closer to the tips of the
# index and middle fingers"; "the right thumb ... should rest more naturally alongside the index finger"): grip_ref.py. The shaft crosses
# index / middle on their middle phalanges (1.2 / 1.4 on 0 MCP .. 3 tip; the deep V: 0.65 / 0.7), lying across them as before and held at
# the same point along it (the filter stays free); index / middle bent over all three joints near the photo's loose curl, each glove
# pressing 1.4 / 2.5 mm; ring / little a looser cascade (15 / 37 mm off the shaft); the thumb along the index's thumb side, MCP 35 / IP 25
# (was 50 / 40: the "unnaturally bent" thumb), clear of the hand on the thickest, default (0.2 mm) and thinnest gloves, 34 mm off the shaft.
# Was CIG_GRIP (-0.13149, -0.03546, -0.01867) / (-0.38235, -0.64527, -0.38301, 0.53921), CIG_CURLS {1: (45, 50, 40), 2: (26, 22, 11),
# 3: (28, 24, 12), 4: (56, 66, 40), 5: (66, 70, 42)}, CIG_SPREAD {2: -14, 3: 8, 4: 6, 5: 10}, CIG_THUMB_Y -65.
# (frame_check on build 17: the index pressed the thickest glove's paper 3.1 mm over the whole held smoke, the middle the default's 2.7: the
# cigarette 0.5 mm toward the middle finger and 1 mm along them, the middle eased (spread 4, 22/26/13): index / middle press default 1.5 / 1.7,
# thickest 2.1 / 0.5, thinnest -0.6 / -1.5 mm (no one pose presses every glove alike: they differ by 3 mm at the middle phalanx))
CIG_GRIP = (np.array([-0.14708, -0.03952, -0.01135]), np.array([-0.32533, -0.79283, -0.17568, 0.48450]))
# thumb (Joel 2026-12-04, V screenshot: "thumb clipping into hand"): was (70, 50, 40) at thumb_y -50, its pad 7.7-7.8 mm inside the curled
# ring / little fingers on every glove (self_check.py: 6.0 mm through the whole held smoke). grip_v_thumb.py refit against the hand itself: it
# lies along the side of the curled fingers, ~1 mm on the default and thickest gloves, nothing inside on any (.work/pass16/vthumb2.log).
# (middle 24/28/14 spread 0 pressed the paper 2.5 mm, frame_check 2.7 on the default glove over the whole held smoke: eased to the index's 1.4)
CIG_CURLS = {1: (60, 35, 25), 2: (28, 26, 13), 3: (22, 26, 13), 4: (40, 52, 32), 5: (48, 56, 34)}
CIG_SPREAD = {2: -4, 3: 4, 4: 6, 5: 10}
CIG_THUMB_Y = -65.0
# the V at the lips, turned about the cigarette (deg): drags, the side-on drag, the steeper light-up (where each wrist still lies easy)
V_TILT, V_TILT_SIDE, V_TILT_LIGHT = 32.0, 24.0, 40.0
V_ELBOWS = [(x, y, z) for x in (0.2, 0.6, 1.0) for y in (-1.0, -0.6, -0.2) for z in (-0.4, 0.0, 0.3)]
CIG_OPEN = {1: (0, 10, 5), 2: (8, 14, 8), 3: (10, 16, 8), 4: (30, 40, 25), 5: (36, 40, 25)}
# letting go at the lips in the V: the thumb stays tucked (opening, it swept through the shaft: 3.3 mm), the two fingers part
# (2026-12-05: the reference grip's thumb lies 34 mm off the shaft along the index: it opens a little from there, no tuck needed)
V_OPEN_THUMB, V_OPEN_Y = (55, 28, 18), -62.0
CIG_OPEN_SPREAD = {2: -16, 3: 6, 4: 8, 5: 12}
# real-size lighter (0.75 x the Crickent model) upright in the fist, top 4.3 cm above the index knuckle so the
# flame clears the hand, fingers wrapped (contacts ~1 mm), thumb pad 5 mm from the wheel, pressing 2 mm
LIGHTER_GRIP = (np.array([-0.105, -0.040, 0.035]), np.array([0.0, 1.0, 0.0, 0.0]))
LIGHTER_CURLS = {1: (-22, 24, 74), 2: (45, 88, 57.2), 3: (51, 84, 54.6), 4: (57, 72, 46.8), 5: (90, 68, 44.2)}
LIGHTER_THUMB_Y = 22.0
THUMB_COCKED = {1: (-32, 8, 40)}
THUMB_COCKED_Y = 12.0
# thumb drawn back over the wheel before the strike, and lifted just off the lever after it
THUMB_WIND = {1: (-40, 4, 30)}
THUMB_WIND_Y = 9.0
THUMB_OFF = {1: (-26, 14, 48)}
THUMB_OFF_Y = 16.0
# lighter carried in a loose fist (before the light and while stowing it)
CARRY_CURLS = {1: (-14, 20, 40), 2: (40, 80, 52), 3: (46, 78, 50), 4: (52, 68, 44), 5: (84, 64, 40)}
CARRY_THUMB_Y = 18.0
NOZZLE = np.array([0.0075, 0.0, -0.0564]) * preview.LIGHTER_SCALE   # lighter frame; the lighter's top is -Z

# cupped round the flame: the fingers curl ~60-80 deg in all so the hand makes a C round the far side, the thumb
# laid along the index; and the same hand opened out (arriving and leaving)
SHIELD = {1: (18, 22, 12), 2: (38, 46, 26), 3: (40, 48, 28), 4: (44, 50, 30), 5: (48, 52, 32)}
SHIELD_OPEN = {1: (8, 14, 8), 2: (18, 24, 14), 3: (20, 26, 14), 4: (24, 30, 16), 5: (28, 32, 18)}
SHIELD_SPREAD = {2: -3, 3: 0, 4: 2, 5: 4}
# a deeper cup (fingers together, curled round the flame's far side) the shield fit may pick instead (stage 3)
SHIELD_CUP = {1: (14, 20, 12), 2: (46, 58, 34), 3: (48, 60, 36), 4: (52, 62, 38), 5: (56, 64, 40)}
SHIELD_CUP_SPREAD = {2: -5, 3: -1, 4: 1, 5: 2}
SHIELD_COVER_W = float(os.environ.get("SHIELD_COVER_W", "120"))
# bone line to bone line: two gloves ~1.1 cm thick each meet at ~2.2 cm (1.5 let them overlap 1.3 cm)
SHIELD_LEFT_CM = float(os.environ.get("SHIELD_LEFT_CM", "2.1"))
RELAXED_R = {1: (4, 14, 10), 2: (18, 30, 20), 3: (22, 36, 22), 4: (28, 42, 24), 5: (34, 44, 26)}
RELAXED_L = {1: (0, 12, 10), 2: (20, 35, 25), 3: (26, 42, 28), 4: (32, 46, 28), 5: (38, 46, 28)}

# the tip sits in the upper part of the 2.66 cm flame (Flame mesh 1.9 cm x 1.4), where a smoker lights, and
# high enough above the lighter that the thumb on the wheel stays below it in the first-person view
TIP_ABOVE_NOZZLE = 0.019
MOUTH = np.array([0.001, -0.058, 0.084])     # measured in game (camera frame)
LIT = 0.0825                                  # filter end -> lit end along the cigarette


def ease(u, kind="smooth"):
    u = min(max(u, 0.0), 1.0)
    if kind == "in":
        return u * u
    if kind in ("out", "away"):
        return 1 - (1 - u) * (1 - u)
    if kind == "linear":
        return u
    return u * u * (3 - 2 * u)


def rx(deg):
    a = math.radians(deg)
    return np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])


def rot_z(z, x_hint):
    z = z / np.linalg.norm(z)
    x = x_hint - np.dot(x_hint, z) * z
    x /= np.linalg.norm(x)
    return choreo.q_from_m(np.stack([x, np.cross(z, x), z], axis=1))


def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def lerp_curls(a, b, u):
    return {d: tuple(a[d][j] + (b[d][j] - a[d][j]) * u for j in range(3)) for d in a}


def _frame(h):
    f = nrm(h.fingers)
    p = nrm(np.asarray(h.palmar, float) - f * float(np.dot(h.palmar, f)))
    return np.column_stack([f, p, np.cross(f, p)])


def turn_part(h0, h1, u):
    """(fingers, palmar) turned the share u of the way from h0's hand frame to h1's, as one rotation at a constant rate
    (lerping the two vectors whips through the middle of a big turn: a 131 deg palm roll peaked at 710 deg/s)."""
    M0, M1 = _frame(h0), _frame(h1)
    R = M1 @ M0.T
    c = max(-1.0, min(1.0, (np.trace(R) - 1) / 2))
    a = math.acos(c)
    if a < 1e-6:
        return nrm(h0.fingers), nrm(h0.palmar)
    if math.pi - a < 1e-4:
        ax = nrm(np.sqrt(np.maximum(np.diag(R) + 1, 0)))
    else:
        ax = nrm(np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]))
    return nrm(rodrigues(h0.fingers, ax, math.degrees(a * u))), nrm(rodrigues(h0.palmar, ax, math.degrees(a * u)))


def _angle(h0, h1):
    """deg between two hands' orientations."""
    c = (np.trace(_frame(h1) @ _frame(h0).T) - 1) / 2
    return math.degrees(math.acos(max(-1.0, min(1.0, float(c)))))


def slerp_hand(h0, h1, u):
    """lerp_hand, the hand's orientation turned at a constant rate (turn_part)."""
    out = lerp_hand(h0, h1, u)
    out.fingers, out.palmar = turn_part(h0, h1, u)
    return out


def lerp_hand(h0, h1, u, arc=None):
    pos = h0.pos + (h1.pos - h0.pos) * u
    if arc is not None:
        pos = pos + np.asarray(arc) * math.sin(math.pi * u)
    keys = set(h0.spreads) | set(h1.spreads)
    return Hand(pos, nrm(h0.fingers + (h1.fingers - h0.fingers) * u), nrm(h0.palmar + (h1.palmar - h0.palmar) * u),
                nrm(h0.hint + (h1.hint - h0.hint) * u), lerp_curls(h0.curls, h1.curls, u),
                {k: h0.spreads.get(k, 0) + (h1.spreads.get(k, 0) - h0.spreads.get(k, 0)) * u for k in keys},
                h0.thumb_y + (h1.thumb_y - h0.thumb_y) * u)


def with_(h, **kw):
    out = Hand(h.pos, h.fingers, h.palmar, h.hint, dict(h.curls), dict(h.spreads), h.thumb_y)
    for k, v in kw.items():
        if k == "curls":
            out.curls.update(v)
        elif k == "spreads":
            out.spreads.update(v)
        elif k == "move":
            out.pos = out.pos + np.asarray(v, float)
        else:
            setattr(out, k, np.asarray(v, float) if k in ("pos", "fingers", "palmar", "hint") else v)
    return out


def hermite(u, m0, m1):
    """Ease 0 -> 1 with slopes m0 at the start and m1 at the end (cubic Hermite)."""
    u = min(max(u, 0.0), 1.0)
    return (u ** 3 - 2 * u * u + u) * m0 + (-2 * u ** 3 + 3 * u * u) + (u ** 3 - u * u) * m1


# --- intent (the human-motion pass, Joel's brief 2026-12-01: H:/SPTMods/_briefs/smoker-2026-12-01-human-motion-pass.md) ---
# Every move used one symmetric smoothstep for the hand's place, its turn and its fingers at once: peak speed exactly halfway,
# everything starting and stopping together. Two opt-in key kinds, put only on moves that are one of these:
#   "reach"  into a contact (lips, lighter, pack, filter): quicker through open space (peak speed at 38% of the move, 8% higher),
#            a longer controlled arrival; the wrist's turn trails the arm a little and has caught up before the contact; the
#            fingers shape the grip on the way and are set by 80% of the move.
#   "leave"  off a contact, the mirror: a careful first part, quicker once clear; the turn trails; the fingers follow late.
#   "arm"    through open space between two holds, nothing touched (an idle's way out and back): the arm leads, the wrist's turn
#            trails, the fingers settle last (they start 15% into the move).
# Both start and end at rest (zero speed), so keys either side keep their poses and their contacts exactly.
REACH_W, TURN_LAG, SHAPE_BY = 0.6, 0.10, 0.8
INTENTS = ("reach", "leave", "arm")
# "pass_arm": a "pass" key (moved through at speed) whose move in has the arm leading and the wrist's turn trailing, caught up at the key
PASSES = ("pass", "pass_arm")


def reach_ease(u):
    u = min(max(u, 0.0), 1.0)
    return (1 - REACH_W) * u * u * (3 - 2 * u) + REACH_W * (6 * u * u - 8 * u ** 3 + 3 * u ** 4)


def intent(u, kind):
    """(place, turn, fingers) shares of a move of this kind at u."""
    u = min(max(u, 0.0), 1.0)
    if kind == "reach":
        e = reach_ease(u)
        return e, e * (1 - TURN_LAG * math.sin(math.pi * u) ** 2), reach_ease(u / SHAPE_BY)
    if kind == "arm":
        e = ease(u)
        return e, e * (1 - TURN_LAG * math.sin(math.pi * u) ** 2), ease((u - 0.15) / 0.85)
    e = 1 - reach_ease(1 - u)
    return e, e * (1 - TURN_LAG * math.sin(math.pi * u) ** 2), reach_ease((u - (1 - SHAPE_BY)) / SHAPE_BY)


def blend_hand(h0, h1, ep, eo, ef):
    """A hand ep of the way in place, eo in its turn (at a constant rate, turn_part), ef in its fingers."""
    out = lerp_hand(h0, h1, ef)
    out.pos = h0.pos + (h1.pos - h0.pos) * ep
    out.fingers, out.palmar = turn_part(h0, h1, eo)
    out.hint = nrm(h0.hint + (h1.hint - h0.hint) * eo)
    return out


class Track:
    """keys: (time, Hand, ease into this key, arc into this key). A key of kind "pass" is moved through without
    stopping: the hand keeps the average speed of the moves either side (so a reach decelerates into its last
    key instead of stopping at a via point and starting again)."""

    def __init__(self, keys, flow=False):
        """flow (the light-ups, visual pass stage 3): no velocity jumps where the light-up audit found them (2026-11-27:
        the hand leaving a hold at full speed, 150 cm/s in one frame, after an "out" or "linear" key; every arc adding
        pi*arc/T of sideways speed at both ends of its move; a "pass" key keeping its speed but turning its direction in a
        frame). With flow: "out"/"linear" ease in like "smooth" ("in", an impact such as the thumb striking, stays);
        arcs bulge as sin^2 (no speed at the ends); "pass" keys get a Catmull-Rom tangent (the path turns through them)."""
        self.flow = flow
        self.keys = sorted(keys, key=lambda k: k[0])
        if flow:
            # ("away": letting go of something, the hand leaves at once: kept even in flow, 2026-11-27 contact check: eased
            # out of the lips, the opening fingers sat 3-4 mm in the cigarette at 1.10 s)
            self.keys = [(t, h, "smooth" if kind in ("out", "linear") else kind, arc) for t, h, kind, arc in self.keys]
        self.tangents = []
        for i, (t, h, kind, arc) in enumerate(self.keys):
            m = np.zeros(3)
            if kind in PASSES and 0 < i < len(self.keys) - 1:
                m = (self.keys[i + 1][1].pos - self.keys[i - 1][1].pos) / (self.keys[i + 1][0] - self.keys[i - 1][0])
            self.tangents.append(m)
        self.slopes = []
        k = self.keys
        for i, (t, h, kind, arc) in enumerate(k):
            speed = 0.0
            if kind in PASSES and 0 < i < len(k) - 1:
                d = np.linalg.norm(h.pos - k[i - 1][1].pos) + np.linalg.norm(k[i + 1][1].pos - h.pos)
                speed = d / (k[i + 1][0] - k[i - 1][0])
            self.slopes.append(speed)

    def turn_slope(self, i, end):
        """The turn's slope (shares of the move's turn per move) at the start / end of move i (key i to i + 1)."""
        j = i + end
        if not 0 < j < len(self.keys) - 1 or self.keys[j][2] not in PASSES:
            return 0.0
        turns = self.__dict__.setdefault("_turns", {})

        def rate(m):
            if m not in turns:
                turns[m] = _angle(self.keys[m][1], self.keys[m + 1][1])
            return turns[m] / max(1e-4, self.keys[m + 1][0] - self.keys[m][0])
        mine = rate(i)
        return min(1.0, min(rate(j - 1), rate(j)) / mine) if mine > 1e-6 else 0.0

    def at(self, t):
        k = self.keys
        if t <= k[0][0]:
            return k[0][1]
        for i, ((t0, h0, *_), (t1, h1, kind, arc)) in enumerate(zip(k, k[1:])):
            if t <= t1:
                u = (t - t0) / (t1 - t0)
                if self.flow:
                    T = t1 - t0
                    m0, m1 = self.tangents[i] * T, self.tangents[i + 1] * T
                    uu = min(max(u, 0.0), 1.0)
                    if kind in INTENTS and not (m0.any() or m1.any()):
                        out = blend_hand(h0, h1, *intent(uu, kind))
                        if arc is not None:
                            out.pos = out.pos + np.asarray(arc) * math.sin(math.pi * uu) ** 2
                        return out
                    e = uu if (m0.any() or m1.any()) else hermite(uu, 1.2, 0.0) if kind == "away" else ease(uu, kind if kind == "in" else "smooth")
                    # the turn and the fingers keep moving through a "pass" key too (eased to a stop there, the hand's
                    # turn ran 1.5x faster either side: 756 deg/s bringing the cigarette up, 2026-11-27 audit)
                    # (at the rate of the slower side: a turn finished at the key stopped in one frame there, 8.6 deg a
                    # frame to 0 just short of the lips, the cigarette's middle 10 mm to 1 mm with it, 2026-11-29)
                    o0, o1 = self.turn_slope(i, 0), self.turn_slope(i, 1)
                    eo = e if kind in ("in", "away") else hermite(uu, o0, o1)
                    out = slerp_hand(h0, h1, eo)
                    if m0.any() or m1.any():
                        h00, h10, h01, h11 = 2 * uu ** 3 - 3 * uu ** 2 + 1, uu ** 3 - 2 * uu ** 2 + uu, -2 * uu ** 3 + 3 * uu ** 2, uu ** 3 - uu ** 2
                        out.pos = h00 * h0.pos + h10 * m0 + h01 * h1.pos + h11 * m1
                    else:
                        out.pos = h0.pos + (h1.pos - h0.pos) * e
                    if arc is not None:
                        out.pos = out.pos + np.asarray(arc) * math.sin(math.pi * uu) ** 2
                    return out
                s0, s1 = self.slopes[i], self.slopes[i + 1]
                if kind in INTENTS and not (s0 or s1):
                    ep, eo, ef = intent(u, kind)
                    out = blend_hand(h0, h1, ep, eo, ef)
                    if arc is not None:
                        out.pos = out.pos + np.asarray(arc) * math.sin(math.pi * ep)
                    return out
                if s0 or s1:
                    dist = max(np.linalg.norm(h1.pos - h0.pos), 1e-4)
                    e = hermite(u, s0 * (t1 - t0) / dist, s1 * (t1 - t0) / dist)
                else:
                    e = ease(u, "smooth" if kind in PASSES else kind)
                out = lerp_hand(h0, h1, e, arc)
                if kind == "pass_arm" and "arm" in INTENTS:
                    lag = lerp_hand(h0, h1, e * (1 - TURN_LAG * math.sin(math.pi * min(max(u, 0.0), 1.0)) ** 2))
                    out.fingers, out.palmar, out.hint = lag.fingers, lag.palmar, lag.hint
                return out
        return k[-1][1]


def key(t, h, kind="smooth", arc=None):
    return (t, h, kind, arc)


def rodrigues(v, axis, deg):
    a = np.asarray(axis, float) / np.linalg.norm(axis)
    t = math.radians(deg)
    return v * math.cos(t) + np.cross(a, v) * math.sin(t) + a * np.dot(a, v) * (1 - math.cos(t))


def turned(h, flex=0.0, dev=0.0, twist=0.0, move=(0.0, 0.0, 0.0)):
    """Hand h with the wrist turned about the hand's own axes (degrees): flex about fingers x palm normal (+ tips
    the upright resting cigarette forward, - back toward the eye), dev about the palm normal (+ tip to the left,
    - to the right), twist about the fingers (forearm roll). Moved by `move` (camera frame)."""
    f, p = h.fingers, h.palmar
    for axis, deg in ((np.cross(h.fingers, h.palmar), flex), (h.palmar, dev), (h.fingers, twist)):
        if deg:
            f, p = rodrigues(f, axis, deg), rodrigues(p, axis, deg)
    return with_(h, fingers=nrm(f), palmar=nrm(p), move=move)


def z_angle_of(q):
    """Degrees a rotation about z turns by."""
    return math.degrees(2.0 * math.atan2(float(q[2]), float(q[3])))


def window(u):
    """0 at both ends with zero slope, 1 in the middle: fades a periodic drift out at segment boundaries."""
    u = min(max(u, 0.0), 1.0)
    return math.sin(math.pi * u) ** 2


def life(t, length, amp=0.0011, edge=0.45):
    """A held hand's small living drift (m, camera frame): slow incommensurate sines, ~1 mm, faded in over `edge` s after
    the clip starts and out before it ends, so the clip's first and last frames (the entry, the hand-off into the smoking
    clip) are exact. The light-up audit found the lighter dead still for up to 1.2 s while the flame was shown."""
    ramp = lambda x: ease(min(max(x / edge, 0.0), 1.0))
    w = ramp(t - 0.3) * ramp(length - 0.3 - t)
    return np.array([math.sin(2 * math.pi * t / 1.7), 0.8 * math.sin(2 * math.pi * t / 2.3 + 1.0),
                     0.5 * math.sin(2 * math.pi * t / 3.1 + 2.0)]) * amp * w


def alive(t, span, pos, lips, amp=0.0013, edge=0.35):
    """The smoking hand's own small drift (m, camera frame), as life() for the light-ups: between two moves it stood dead still for up to 1.2 s,
    and for as long as it took while waiting (motion_check.py, 2026-12-25). Nothing at the ends of the segment (a, b), where the game goes from
    one segment to any other, nor by the lips, which hold the other end."""
    a, b = span
    w = ease(min(max((t - a) / edge, 0.0), 1.0)) * ease(min(max((b - t) / edge, 0.0), 1.0)) * ease(min(max((np.linalg.norm(np.asarray(pos) - lips) - 0.05) / 0.10, 0.0), 1.0))
    return np.array([math.sin(2 * math.pi * t / 1.9), 0.9 * math.sin(2 * math.pi * t / 2.7 + 1.0), 0.5 * math.sin(2 * math.pi * t / 3.3 + 2.0)]) * amp * w


def plateau(t, a, b, edge=0.3):
    """1 between a and b, eased in and out over `edge` s inside them."""
    return ease((t - a) / edge) * (1.0 - ease((t - (b - edge)) / edge))


class Style:
    def __init__(self, rig):
        self.rig = rig
        self.up = nrm(rig.dir_to_root((0, 1, 0)))
        self.right = nrm(rig.dir_to_root((1, 0, 0)))
        self.fwd = nrm(rig.dir_to_root((0, 0, 1)))
        self.relax = Hand((0.125, -0.165, 0.315), (-0.35, 0.72, 0.58), (-0.62, -0.05, 0.78), (0.75, -0.65, 0.05),
                          CIG_CURLS, CIG_SPREAD, CIG_THUMB_Y)
        self.rest_l = self.comfortable("L", (-0.13, -0.33, 0.21), RELAXED_L)

    def comfortable(self, side, pos, curls):
        """Most comfortable palm orientation at a position (for hands at rest)."""
        best = None
        dirs = [nrm(d) for d in np.array(np.meshgrid([-1, -0.5, 0, 0.5, 1], [-1, -0.5, 0, 0.5, 1], [-1, -0.5, 0, 0.5, 1])).reshape(3, -1).T
                if np.linalg.norm(d) > 0.1]
        for f in dirs:
            ref = np.array([0, 0, 1.0]) if abs(f[2]) < 0.9 else np.array([1.0, 0, 0])
            p0 = np.cross(f, ref)
            p0 /= np.linalg.norm(p0)
            for a in range(0, 360, 45):
                palmar = rigfk.qrot(rigfk.qaxis(f, a), p0)
                for hint in ([(-0.8, -0.55, 0.0), (-0.6, -0.8, 0.1)] if side == "L" else [(0.75, -0.65, 0.05), (0.55, -0.82, 0.15)]):
                    h = Hand(pos, f, palmar, hint, curls)
                    c = self.cost(side, h)
                    if best is None or c < best[0]:
                        best = (c, h)
        return best[1]

    # --- conversions --------------------------------------------------------------------------------
    def hand_from_palm(self, side, palm_pos, palm_rot, curls, spreads=None, thumb_y=0.0, hint=None):
        rig = self.rig
        fingers = rig.dir_to_cam(rigfk.qrot(palm_rot, np.array([-1.0, 0, 0])))
        palmar = rig.dir_to_cam(rigfk.qrot(palm_rot, np.array([0, -1.0, 0])))
        if hint is None:
            hint = (0.75, -0.65, 0.05) if side == "R" else (-0.8, -0.55, 0.0)
        return Hand(rig.to_cam(palm_pos), fingers, palmar, hint, dict(curls), dict(spreads or {}), thumb_y)

    def palm_from_prop(self, pos, rot, grip):
        off_pos, off_rot = grip
        palm_rot = rigfk.qmul(rot, choreo.qinv(off_rot))
        return pos - rigfk.qrot(palm_rot, off_pos), palm_rot

    def mouth(self, dip, direction_dipped):
        """Cigarette at the lips: filter 6 mm inside, pointing along direction (dipped camera frame)."""
        rig = self.rig
        r = rx(dip)
        m = rig.to_root(r @ MOUTH)
        d = rig.dir_to_root(r @ nrm(direction_dipped))
        rot = rot_z(d, self.right)
        # the filter end exactly where it was drawn before the cigarette was drawn true length (its place in the lips
        # is Joel's, unchanged): only the carrier moves, by the grip anchor's shift (preview.cig_local)
        filter_end = m - d * 0.006
        return filter_end - rigfk.qrot(rot, preview.cig_local(rot, (0.0, 0.0, 0.0))), rot

    def cost(self, side, h):
        """Wrist comfort + reach + keeping palm/forearm out of the face (camera at the origin)."""
        rig = self.rig
        palm_pos = rig.to_root(h.pos)
        _, elbow, (flex, dev, twist), over = choreo.solve_arm(rig, side, palm_pos, choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
        c = 2 * max(0, abs(flex) - 60) + 3 * max(0, abs(dev) - 25) + 2 * max(0, abs(twist) - 70) + 0.15 * (abs(flex) + abs(dev) + 0.5 * abs(twist))
        e_cam, w_cam = rig.to_cam(elbow), np.asarray(h.pos)
        for k in np.linspace(0, 1, 6):
            d = np.linalg.norm(e_cam + (w_cam - e_cam) * k)
            c += 40 * max(0, 0.10 - d) * 100
        return c + (500 if over else 0)

    def wrist_bend(self, side, h):
        """How far the hand folds off the line of the forearm (deg; 0 = straight), whatever the direction: the angle
        between elbow -> wrist and the palm's finger direction. The flex/deviation/twist split rated a matchbox hold at
        64 deg flex that in game was a hand folded ~90 deg down over the box (Joel's screenshot, 2026-11-25)."""
        rig = self.rig
        palm_pos = rig.to_root(h.pos)
        _, elbow, _, _ = choreo.solve_arm(rig, side, palm_pos, choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
        fore = nrm(palm_pos - elbow)
        fing = nrm(rig.dir_to_root(h.fingers))
        return math.degrees(math.acos(max(-1.0, min(1.0, float(np.dot(fore, fing))))))

    def elbow_out(self, h):
        """The right elbow's angle out to the side from straight below the shoulder (deg). 2026-11-29: the pinch came to the
        lips with it 124-127 deg out, above the eye (the V: 2-14)."""
        rig = self.rig
        _, elbow, _, _ = choreo.solve_arm(rig, "R", rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
        s = rig.to_cam(rig.fixed_world(rig.find("Base HumanRUpperarm"))[0])
        d = rig.to_cam(elbow) - s
        return math.degrees(math.atan2(float(d[0]), -float(d[1])))

    def wrist(self, side, h):
        rig = self.rig
        return np.round(choreo.solve_arm(rig, side, rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)[2], 0)

    def held(self, side, pos, rot, grip, curls, spreads=None, thumb_y=0.0, hints=None, ref=None, ref_weight=0.6, avoid=None):
        """Best roll of a held prop about its own axis (and elbow hint) for a comfortable arm. With `ref` (a Hand),
        rolls that turn the palm far from that hand's cost extra, so a move between two such poses doesn't spin
        the hand round the cigarette. `avoid(h)` adds a cost of its own (e.g. keeping clear of the other hand)."""
        best = None
        hints = hints or ([(0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.9, -0.3, -0.3)] if side == "R" else
                          [(-0.8, -0.55, 0.0), (-0.6, -0.8, 0.1), (-0.9, -0.3, -0.3)])
        axis = rigfk.qrot(rot, np.array([0, 0, 1.0]))
        ref_rot = choreo.palm_rotation(self.rig, ref.fingers, ref.palmar) if ref is not None else None
        try:
            import stall                 # a held() search is bounded work: it counts as progress for the stall watchdog
            stall.touch()
        except ImportError:
            pass
        cands = []
        for roll in range(0, 360, 10):
            r = rigfk.qmul(rigfk.qaxis(axis, roll), rot)
            palm = self.palm_from_prop(pos, r, grip)
            for hint in hints:
                h = self.hand_from_palm(side, *palm, curls, spreads, thumb_y, hint)
                c0 = self.cost(side, h)
                if side == "R" and self.held_grip != "v":
                    c0 += 1.5 * max(0.0, self.elbow_out(h) - 42.0)          # (the pinch's way to the lips: 65 deg out)
                r_term = ref_weight * math.degrees(2 * math.acos(min(1.0, abs(float(np.dot(palm[1], ref_rot)))))) if ref_rot is not None else 0.0
                cands.append((c0, r_term, h, r))
        # Branch and bound (2026-11-27: the matchbox's glove-mesh avoid() made one light-up search run 20+ silent minutes).
        # avoid() is never negative (every caller's terms are max(0, ...) penalties, glove overlap depths and occlusion
        # angles) and rounding is monotone, so c0 + r_term is a lower bound of a candidate's total. Candidates are tried
        # cheapest bound first and the search stops when the bound reaches the best total; totals are summed in the old
        # order (cost, avoid, ref) and ties go to the earlier candidate, as the old loop's strict "<" did: the same pose.
        order = sorted(range(len(cands)), key=lambda i: cands[i][0] + cands[i][1]) if avoid is not None else range(len(cands))
        best_i = None
        for i in order:
            c0, r_term, h, r = cands[i]
            if avoid is not None and best is not None and c0 + r_term > best[0]:
                break
            c = c0
            if avoid is not None:
                c += avoid(h)
            if ref_rot is not None:
                c += r_term
            if best is None or c < best[0] or (c == best[0] and i < best_i):
                best, best_i = (c, h, (pos, r)), i
        return best

    def cig_pose(self, move, direction, ref=None, curls=CIG_CURLS, spreads=CIG_SPREAD):
        """Right hand holding the cigarette with its filter end moved by `move` from the resting pose and pointing
        along `direction` (camera frame), with the most comfortable wrist near `ref` (default: the resting hand)."""
        rig = self.rig
        r = self.relax
        pos, _ = choreo.attach(rig, rig.to_root(r.pos), choreo.palm_rotation(rig, r.fingers, r.palmar), *CIG_GRIP)
        target = rig.to_root(rig.to_cam(pos) + np.asarray(move, float))
        rot = rot_z(rig.dir_to_root(nrm(direction)), self.right)
        return self.held("R", target, rot, CIG_GRIP, curls, spreads, thumb_y=CIG_THUMB_Y if curls is CIG_CURLS else 0.0,
                         ref=ref if ref is not None else r)[1]

    def view_y(self, p_root, dip):
        """Viewport height (0 bottom .. 1 top) of a root-space point seen from the head dipped by `dip`."""
        c = rx(dip).T @ self.rig.to_cam(p_root)
        return 0.5 + c[1] / (max(c[2], 1e-3) * math.tan(math.radians(preview.FOV) / 2)) / 2

    def finger_points(self, side, palm_pos, palm_rot, curls):
        """Joint positions of fingers 2-5 for a palm pose and curls (root frame)."""
        rig = self.rig
        rots = choreo.finger_rotations(rig, side, {d: curls[d] for d in (2, 3, 4, 5)})
        pts = []
        for d in (2, 3, 4, 5):
            T, R = palm_pos, palm_rot
            for j in (1, 2, 3):
                p = rig.find(f"Base Human{side}Digit{d}{j}")
                T = T + rigfk.qrot(R, rig.rest[p][0])
                R = rigfk.qmul(R, rots[p])
                pts.append(T)
        return pts

    def hand_points_cam(self, side, h, step=0.5):
        """Palm, points along every phalanx and the fingertips, thumb included (camera frame), for occlusion checks."""
        rig = self.rig
        palm_pos = rig.to_root(h.pos)
        palm_rot = choreo.palm_rotation(rig, h.fingers, h.palmar)
        rots = choreo.finger_rotations(rig, side, h.curls, h.spreads, h.thumb_y)
        pts = [np.asarray(h.pos)]
        for d in (1, 2, 3, 4, 5):
            T, R = palm_pos, palm_rot
            last = None
            for j in (1, 2, 3):
                p = rig.find(f"Base Human{side}Digit{d}{j}")
                nxt = T + rigfk.qrot(R, rig.rest[p][0])
                for u in np.arange(step, 1.0 + 1e-9, step):
                    pts.append(rig.to_cam(T + (nxt - T) * u))
                last = rig.rest[p][0]
                T, R = nxt, rigfk.qmul(R, rots[p])
            tip = T + rigfk.qrot(R, last)            # distal phalanx ~ as long as the middle one
            pts += [rig.to_cam(T + (tip - T) * 0.5), rig.to_cam(tip)]
        return pts

    def occludes(self, points_cam, target_cam, radius_deg=5.0, thickness=0.025):
        """How far (deg) the nearest bone point in front of the target intrudes into a cone around it, from the
        camera. Points up to `thickness` behind the target still count: the glove is ~1.5-2.5 cm thick around
        the bone line, so a thumb centred just behind the tip still covers it."""
        t = np.asarray(target_cam, float)
        td = t / np.linalg.norm(t)
        worst = 0.0
        for p in points_cam:
            if p[2] <= 0.02 or np.linalg.norm(p) >= np.linalg.norm(t) + thickness:
                continue
            ang = math.degrees(math.acos(min(1.0, float(np.dot(p / np.linalg.norm(p), td)))))
            worst = max(worst, radius_deg - ang)
        return worst

    def cam_rotation(self, dip):
        """Camera_animated local rotation for a head dip of `dip` degrees (pitch about the camera's x)."""
        rig = self.rig
        m0 = preview.q2m(rig.cam_local[1])
        off = preview.CAMERA_OFFSET
        u, _, vt = np.linalg.svd(off)
        off = u @ vt
        return choreo.q_from_m(m0 @ off @ rx(dip) @ off.T)


# --- clips ---------------------------------------------------------------------------------------------

# The light is composed for the UNDIPPED camera: in game the clip's head dip is mostly dropped (Head Bobbing),
# and the lips sit ~35 deg below the view centre, past the 32.5 deg half-FOV, so a light framed for a 24 deg
# dip happened off the bottom of the screen (2026-11-23 raid). With the cigarette angled up and a little right
# in the lips its tip is at viewport y ~0.25 and the flame meets it on screen at any Head Bobbing setting.
DIP_LIGHT = 0.0
# cigarette in the lips while lighting, camera frame. Joel 2026-11-27 ("still too low, I have to freelook"): tilted up
# 6 deg more (0.22 -> 0.34: 12 -> 19 deg) so the tip, the flame and the tool meet higher on the screen; the filter's place
# in the lips is unchanged (mouth() keeps it), every light-up's lighter, shield and golden seam re-solve from it
# (2026-12-01: tried 0.46 (24.5 deg) for Joel's "everything higher": the tip rose 0.33 -> 0.37 of the screen, the disposable and Zibbo
# fitted better, but the SurvL's fits broke (its thumb rest 38 mm off the tool, the cap 10 mm in the left index for the whole flame,
# frame_check3). Back to 0.34 until the SurvL is refitted for a steeper cigarette.)
# 2026-12-02 (Joel: "per-lighter angle"): 0.46 for every light-up but the SurvL's, which keeps 0.34 (LIP_DIR_SURV): author.py builds
# the SurvL's clips (and their goldens) with a second Tools made at that angle, so they are exactly the ones fitted before.
LIP_DIR_LIGHT = (0.12, 0.46, 1.0)
LIP_DIR_SURV = (0.12, 0.34, 1.0)
LIP_DIR_DRAG = (0.30, -0.12, 0.95)     # taken to the lips from the right hand
GRIP_LIP_DIR = {"pinch": (0.17, -0.04, 1.0), "cupped": (0.10, -0.36, 1.0)}     # the drags of the pinch and cupped grips
# (cupped, 2026-11-29: was (0.20, -0.12, 1.0): wrist 74 / 23 / 74 deg at the lips)
LIP_DIR_SIDE = (0.48, -0.06, 0.87)     # the side drag: more across the mouth, from further right


class Classic(Style):
    name = "classic"

    def __init__(self, rig, lip_dir=None):
        super().__init__(rig)
        self._mouth_roll = {}
        # the cigarette's line in the lips while lighting (LIP_DIR_LIGHT; the SurvL's style is made at LIP_DIR_SURV)
        self.lip_dir_light = tuple(lip_dir) if lip_dir is not None else LIP_DIR_LIGHT
        # the light: the tip in the upper flame; the lighter's yaw/tilt/lean picked for an easy left wrist with the
        # thumb, cocked or on the wheel, off the eye's line of sight to the tip and the flame
        self.lip_light = self.mouth(DIP_LIGHT, self.lip_dir_light)
        tip = choreo.cig_point(*self.lip_light, (0, 0, LIT))
        best = None
        # The flame burns upright whatever the lighter's tilt (SmokeEvents keeps it world-up), so the lighter
        # may lean toward the cigarette: that is what keeps the thumb on the wheel out of the line of sight.
        aside = self.flame_aside(tip, "gas")
        for yaw, tilt, lean in itertools.product(range(-180, 180, 10), range(-30, 31, 10), range(-30, 31, 10)):
            fwd = rigfk.qrot(rigfk.qaxis(self.up, yaw), self.fwd)
            rot = rot_z(-self.up, fwd)
            rot = rigfk.qmul(rigfk.qaxis(rigfk.qrot(rot, np.array([1.0, 0, 0])), tilt), rot)
            rot = rigfk.qmul(rigfk.qaxis(rigfk.qrot(rot, np.array([0, 1.0, 0])), lean), rot)
            pos = tip + aside - self.up * TIP_ABOVE_NOZZLE - rigfk.qrot(rot, NOZZLE)
            palm = self.palm_from_prop(pos, rot, LIGHTER_GRIP)
            nozzle_y = self.view_y(pos + rigfk.qrot(rot, NOZZLE), DIP_LIGHT)
            knuckles = max(self.view_y(p, DIP_LIGHT) for p in self.finger_points("L", *palm, LIGHTER_CURLS))
            hidden = 300 * max(0.0, knuckles - (nozzle_y - 0.03)) + 600 * max(0.0, 0.15 - nozzle_y)
            flame_mid = rig.to_cam(pos + rigfk.qrot(rot, NOZZLE) + self.up * 0.010)
            for hint in [(-0.8, -0.55, 0.0), (-0.6, -0.8, 0.1), (-0.9, -0.3, -0.3)]:
                h = self.hand_from_palm("L", *palm, LIGHTER_CURLS, thumb_y=LIGHTER_THUMB_Y, hint=hint)
                cost = self.cost("L", h) + hidden
                if best is not None and cost >= best[0]:
                    continue
                # the thumb on the wheel, and the cocked thumb, stay off the line of sight to the tip and
                # the flame (pass 3's first try put the thumb between the eye and the tip)
                cocked = with_(h, curls=THUMB_COCKED, thumb_y=THUMB_COCKED_Y)
                cost += 120 * sum(self.occludes(self.hand_points_cam("L", x), target, 5.0, 0.015)
                                  for x in (h, cocked) for target in (rig.to_cam(tip), flame_mid))
                if best is None or cost < best[0]:
                    best = (cost, (pos, rot), h, self.wrist("L", h), yaw, (tilt, lean))
        self.lighter_light = best[1]
        self.light_grip = LIGHTER_GRIP          # the lighter in the left fist (style_tools.Tools refits it for the thumb)
        self.l_light = best[2]
        self.l_light_wrist, self.lighter_yaw = best[3], (best[4], best[5])
        self.tip_light = tip
        self.shield, self.shield_report = self.fit_shield(tip)
        # the same hand a little open and 1.5 cm further out: arriving, and leaving once the flame is out
        # resting right hand while the left lights alone (two-strike light): low by the chest, out of view
        self.r_wait = self.comfortable("R", np.asarray(self.relax.pos) + np.array([-0.01, -0.09, -0.06]), RELAXED_R)
        # smoking rests: the usual one, the arm hanging low (cigarette tipped down), the elbow propped up
        self.relax_low = with_(self.relax, move=(0.025, -0.075, -0.02), fingers=nrm(self.relax.fingers + np.array([0.1, -0.55, 0.1])))
        self.relax_high = with_(self.relax, move=(0.035, 0.04, -0.05), fingers=nrm(self.relax.fingers + np.array([0.0, 0.3, -0.15])))

    # The flame beside the tip, not under it (Joel 2026-12-05: "the lighter flame seems to disappear when the shielding hand comes into
    # position"). From the eye the cigarette runs from the lips up and away to its tip, so a flame standing straight under the tip stands
    # straight behind the shaft: the paper hid its body and only its faded top showed past the coal (offline renders from the game camera,
    # .work/pass17/r4; nothing turned it off, nothing clipped it). The lighter is aimed this far to the side instead, across the line of
    # sight (to screen-left, away from the shield cupping from the right): the shaft's radius and 15% of the flame's width, so most of
    # its body shows beside the shaft while the tip stays well inside it (FlameFx's contact test: lateral / (width / 2 + r) <= 0.73, full
    # contact under 0.7 -> 0.99). The client bends the flame onto the tip as before; it now licks up beside it.
    FLAME_WIDTH = {"gas": 0.0092, "petrol": 0.0125, "jet": 0.0048}     # FlameFx.FlameStyle.For: Gas, Petrol, Jet
    CIG_R = 0.0039

    def flame_aside(self, tip, kind):
        """Root-space offset of the flame's axis from the tip: across the line of sight and the shaft, toward screen-left."""
        rig = self.rig
        tc = np.asarray(rig.to_cam(np.asarray(tip, float)))
        lips = np.asarray(rig.to_cam(np.asarray(self.lip_light[0], float)))
        n = np.cross(tc, tc - lips)
        n = n / max(float(np.linalg.norm(n)), 1e-9)
        if n[0] > 0:
            n = -n
        return np.asarray(rig.dir_to_root(n), float) * (self.CIG_R + 0.15 * self.FLAME_WIDTH[kind])

    @staticmethod
    def _seg_dist(p, a, b):
        ab = b - a
        u = min(1.0, max(0.0, float(np.dot(p - a, ab) / max(float(np.dot(ab, ab)), 1e-9))))
        return float(np.linalg.norm(p - (a + ab * u)))

    def fit_shield(self, tip):
        """The right hand cupped round the flame (camera frame): palm level with the flame on its right, facing it,
        fingers curling forward round its far side a hand's breadth away, so the flame burns in the bowl between the
        two hands. The pass-5 shield only kept the hand off the line of sight and below a ceiling 5 cm over the tip;
        its cheapest pose was an upright hand above the tip, back to the flame (the 2026-11-24 report: "hovering above
        the cigarette"). Here every term says where the cup is: level with the flame, round it, close but clear of the
        flame (1.8 cm), the cigarette, the lighter and the left hand, never above the tip, never over the flame or
        the tip as seen from the eye."""
        rig = self.rig
        lpos, lrot = self.lighter_light
        nozzle = rig.to_cam(lpos + rigfk.qrot(lrot, NOZZLE))
        flame = rig.to_cam(lpos + rigfk.qrot(lrot, NOZZLE) + self.up * 0.010)
        tip_c = rig.to_cam(tip)
        lips = rig.to_cam(self.lip_light[0])
        body_end = rig.to_cam(lpos + rigfk.qrot(lrot, NOZZLE + np.array([0.0, 0.0, 0.06])))   # the lighter runs +z down
        left_pts = self.hand_points_cam("L", self.l_light)
        tips_ix = [1 + 8 * (d - 1) + 7 for d in (2, 3, 4, 5)]
        fingers_ix = [i for d in (2, 3, 4, 5) for i in range(1 + 8 * (d - 1), 1 + 8 * d)]

        # wind cover (stage 3): directions round the flame, away from the face (the face shelters the rest), blocked when a
        # hand's bone line passes within a glove's radius of the ray inside COVER reach; the light-up audit measures the same
        # on the skinned glove. The shield before blocked 34% (the left hand 37%, together 62%)
        dirs = []
        for az in range(0, 360, 20):
            for el in (-15, 0, 15, 30):      # the band round the flame (nothing shields a flame from above)
                a_, e_ = math.radians(az), math.radians(el)
                dirs.append((math.cos(e_) * math.cos(a_), math.sin(e_), math.cos(e_) * math.sin(a_)))
        dirs = np.array(dirs)
        face = -flame / np.linalg.norm(flame)
        exposed = dirs[dirs @ face < 0.3]
        GLOVE_R = 0.011

        def blocked(P):
            Q = P - flame
            d = np.linalg.norm(Q, axis=1)
            keep = (d > 0.008) & (d < 0.09)
            if not keep.any():
                return np.zeros(len(exposed), bool)
            Q, d = Q[keep], d[keep]
            cosang = (exposed @ (Q / d[:, None]).T)
            half = np.arcsin(np.clip(GLOVE_R / d, 0.0, 1.0))
            return (np.arccos(np.clip(cosang, -1, 1)) < half[None, :]).any(axis=1)
        left_block = blocked(np.array(left_pts))

        def terms(h):
            pts = self.hand_points_cam("R", h)
            P = np.array(pts)
            cover_r = blocked(P)
            tips_ = P[tips_ix]
            fing = P[fingers_ix]
            d_flame = float(np.min(np.linalg.norm(P - flame, axis=1)))
            d_cig = min(self._seg_dist(p, lips, tip_c) for p in P)
            d_lighter = min(self._seg_dist(p, nozzle, body_end) for p in P)
            d_left = float(np.min(np.linalg.norm(P[:, None, :] - np.array(left_pts)[None, :, :], axis=2)))
            return {"occlusion": self.occludes(pts, flame, 4.0) + self.occludes(pts, tip_c, 4.0) + self.occludes(pts, nozzle, 4.0),
                    "above tip cm": (float(P[:, 1].max()) - tip_c[1]) * 100,
                    "fingers vs flame height cm": (float(fing[:, 1].mean()) - flame[1]) * 100,
                    "tips beyond flame cm": (float(tips_[:, 2].mean()) - flame[2]) * 100,
                    "tips right of flame cm": (float(tips_[:, 0].mean()) - flame[0]) * 100,
                    "nearest to flame cm": d_flame * 100, "to cigarette cm": d_cig * 100,
                    "to lighter cm": d_lighter * 100, "to left hand cm": d_left * 100,
                    "palm faces flame": float(np.dot(h.palmar, nrm(flame - h.pos))),
                    "cover right": float(cover_r.mean()), "cover both": float((cover_r | left_block).mean())}

        def cost(h, t):
            return (self.cost("R", h) + 300 * t["occlusion"]
                    + 30 * max(0.0, t["above tip cm"] - 2.0)
                    + 15 * max(0.0, abs(t["fingers vs flame height cm"]) - 1.2)
                    + 20 * max(0.0, 1.2 - t["tips beyond flame cm"])
                    + 15 * max(0.0, t["tips right of flame cm"] - 2.5)
                    + 40 * max(0.0, 1.8 - t["nearest to flame cm"]) + 6 * max(0.0, t["nearest to flame cm"] - 3.2)
                    + 40 * max(0.0, 1.2 - t["to cigarette cm"]) + 40 * max(0.0, 1.2 - t["to lighter cm"])
                    + 30 * max(0.0, SHIELD_LEFT_CM - t["to left hand cm"])
                    + 40 * max(0.0, 0.5 - t["palm faces flame"])
                    + SHIELD_COVER_W * (1.0 - t["cover both"]))

        best = None
        palmars = [nrm((-1.0, a, b)) for a in (-0.3, 0.0, 0.3) for b in (-0.5, -0.2, 0.1)]
        palmars += [nrm((-0.7, a, -0.7)) for a in (-0.3, 0.0, 0.3)]          # palm turned back toward the flame from its far side
        for dx, dy, dz in itertools.product((0.02, 0.035, 0.05, 0.065), (-0.05, -0.035, -0.02, -0.005), (-0.02, 0.0, 0.02, 0.04)):
            pos = flame + np.array([dx, dy, dz])
            for palmar in palmars:
                ref = np.array([0.0, 0.0, 1.0]) - palmar * palmar[2]
                ref = nrm(ref)
                for ang in range(0, 360, 30):
                    f = rodrigues(ref, palmar, ang)
                    if f[2] < 0.2 and f[0] > -0.3:          # fingers forward round the far side, or across it from the right
                        continue
                    for curls, spreads in ((SHIELD, SHIELD_SPREAD), (SHIELD_CUP, SHIELD_CUP_SPREAD)):
                        for hint in [(0.75, -0.65, 0.05), (0.55, -0.82, 0.15)]:
                            h = Hand(pos, nrm(f), palmar, hint, curls, spreads)
                            c0 = self.cost("R", h)
                            if best is not None and c0 >= best[0]:
                                continue
                            t = terms(h)
                            c = cost(h, t)
                            if best is None or c < best[0]:
                                best = (c, h, t)
        return best[1], {k: round(v, 2) for k, v in best[2].items()} | {"cost": round(best[0], 1), "wrist": list(self.wrist("R", best[1]))}

    def breathe_l(self, t, span=None):
        """Resting left hand with the breath: a slow rise and fall, a little wrist drift, fingers easing. `span`
        (start, end): the drift fades to nothing at both ends, so every segment, the light-up's end and the discard's
        start meet on exactly rest_l (the pass-4 build jumped up to 6 mm and 2.5 deg there: the phase was global)."""
        w = 1.0
        if span is not None:
            a, b_ = span
            w = window((t - a) / (b_ - a))
            t = t - a
        b = math.sin(t * 2 * math.pi / 4.0) * w
        drift = math.sin(t * 2 * math.pi / 6.5 + 1.0) * w
        curls = {d: tuple(c + 2.5 * drift for c in RELAXED_L[d]) for d in (2, 3, 4, 5)}
        return with_(self.rest_l, move=(0.0015 * drift, 0.004 * b, 0.0), curls=curls)

    def set_entry(self, pose):
        """The hands where the game shows them on the first frame of a use (the shipped clips' frame 0: both palms
        ~50 cm below the camera, off screen). The light-up starts there and every way out ends there, so the
        controller's zero-length cuts (OUT TO USE start, ABORT 1, the weapon coming back) never jump."""
        rig = self.rig
        out = {}
        for side, curls in (("R", RELAXED_R), ("L", RELAXED_L)):
            # the shipped position, off screen; the wrist the most comfortable one there (the shipped orientation
            # bent the left wrist 65 deg sideways on the way up, and nobody sees the swap frame anyway)
            T, R, _ = pose.world(0, rig.find(f"Base Human{side}Palm"))
            out[side] = self.comfortable(side, rig.to_cam(T), curls)
        self.entry_r, self.entry_l = out["R"], out["L"]

    # --- one grip per cigarette (Joel, 2026-11-28): the grip in force while a clip is built ---------------------------
    # A session's clips (light-up, smoking library, discard, lowering) all hold the cigarette the same way. `using(g)` sets
    # it; what the clip code asks for (the hold, its curls, the open hand, the rest, the hand at the lips) follows.
    held_grip = "v"

    def using(self, g):
        """Build the next clip in grip g ("v", "pinch", "cupped"). The relaxed pose is that grip's rest."""
        if not hasattr(self, "_v_relax"):
            self._v_relax, self._v_wait = self.relax, self.r_wait
        self.held_grip = g
        self.relax = self._v_relax if g == "v" else self.grip_rest(g)
        # the cigarette is in this grip from the first frame of a light-up and to the last of a discard
        if not hasattr(self, "_v_entry"):
            self._v_entry = self.entry_r
        _, curls, spreads, ty = self.hold()
        # (the V too: the base's own fingers pressed 3.8 mm into the refitted grip's cigarette for the first third of a second)
        self.entry_r = with_(self._v_entry, curls=curls, spreads=spreads, thumb_y=ty)
        return self

    def hold(self):
        """(grip, curls, spreads, thumb_y) in force."""
        if self.held_grip == "v":
            return CIG_GRIP, CIG_CURLS, CIG_SPREAD, CIG_THUMB_Y
        grip, curls, ty = self.cig_grips()[self.held_grip]
        return grip, curls, {**CIG_SPREAD, **getattr(self, "GRIP_SPREADS", {}).get(self.held_grip, {})}, ty

    def hold_open(self):
        """(curls, spreads, thumb_y) of the hand opened off the cigarette."""
        if self.held_grip == "v":
            return CIG_OPEN, CIG_OPEN_SPREAD, 0.0
        _, curls, spreads, ty = self.hold()
        opened = lerp_curls(curls, CIG_OPEN, 0.7)
        if self.held_grip == "pinch":
            # only the thumb and index let go: the curled fingers opening swept through the shaft beside them (3.8 mm)
            opened = {**opened, 3: curls[3], 4: curls[4], 5: curls[5]}
        return opened, spreads, ty * 0.6

    def grip_rest(self, g):
        was, self.held_grip = self.held_grip, g
        _, curls, spreads, ty = self.hold()
        self.held_grip = was
        if g == "pinch":
            # the reference's hand, resting: level from the right, fingers left and a little away, palm down
            if not hasattr(self, "_pinch_rest"):
                best = None
                for yaw in range(-50, 31, 10):
                    for pitch in range(-30, 31, 10):
                        for roll in range(-40, 41, 10):
                            f = rodrigues(rodrigues(np.array([-1.0, 0.0, 0.0]), np.array([0.0, 1.0, 0.0]), yaw), np.array([0.0, 0.0, 1.0]), pitch)
                            p_ = rodrigues(np.array([0.0, -1.0, 0.0]), f, roll)
                            h = Hand((0.10, -0.135, 0.30), nrm(f), nrm(p_ - f * float(np.dot(p_, f))), (0.75, -0.65, 0.05), curls, spreads, ty)
                            fl, dv, tw = self.wrist("R", h)
                            c = (float(self.cost("R", h)) + max(0.0, abs(fl) - 40) + 2 * max(0.0, abs(dv) - 25) + max(0.0, abs(tw) - 80)
                                 + 0.15 * (abs(yaw + 15) + abs(pitch) + abs(roll)))
                            if best is None or c < best[0]:
                                best = (c, h)
                self._pinch_rest = best[1]
            return with_(self._pinch_rest, curls=curls, thumb_y=ty, spreads=spreads)
        return with_(turned(self._v_relax, flex=-8.0 if g == "pinch" else 10.0), curls=curls, thumb_y=ty, spreads=spreads,
                     move=(0.0, 0.01, -0.01) if g == "pinch" else (0.0, -0.02, 0.0))

    def grip_mouth(self, dip, direction, back=0.0):
        """(closed hand, open hand, cigarette pose) with the filter at the lips in the pinch or cupped grip, the shaft along
        `direction`: the roll round it and the elbow searched for an easy wrist, the hand's bone points 2.4 cm clear of the
        lips and off the middle of the view."""
        grip, curls, spreads, ty = self.hold()
        oc, os_, oy = self.hold_open()
        k = (self.held_grip, round(dip, 2), tuple(round(float(x), 3) for x in direction))
        cache = self.__dict__.setdefault("_grip_mouths", {})
        pos, rot = self.mouth(dip, direction)
        if k not in cache:
            axis = rigfk.qrot(rot, np.array([0.0, 0.0, 1.0]))
            views = [nrm(np.array(v)) * 0.6 for v in ((0.0, 0.0, 1.0), (-0.15, -0.12, 1.0), (0.15, -0.12, 1.0))]
            t_rest = float(self.wrist("R", self.relax)[2])
            best = None
            for roll in range(0, 360, 5):
                r = rigfk.qmul(rigfk.qaxis(axis, roll), rot)
                palm = self.palm_from_prop(pos, r, grip)
                for hint in [(0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.3, -0.9, 0.3), (0.5, -0.8, -0.3), (0.2, -1.0, -0.1)]:
                    h = with_(self.hand_from_palm("R", *palm, curls, spreads, ty, hint), thumb_y=ty)
                    pts = self.hand_points_cam("R", h)
                    fl_, dv_, tw_ = self.wrist("R", h)
                    c = (self.cost("R", h) + 2 * max(0.0, abs(fl_) - 50) + 2 * max(0.0, abs(dv_) - 30) + 2 * max(0.0, abs(tw_) - 80) + 4000.0 * max(0.0, 0.024 - float(np.min(np.linalg.norm(np.asarray(pts) - MOUTH, axis=1))))
                         + 40.0 * sum(self.occludes(pts, v, 12.0, 0.0) for v in views)
                         # a low elbow (the pinch was pulled level from the right, as in its reference frame: 127 deg out)
                         + 3.0 * max(0.0, self.elbow_out(h) - (32.0 if self.held_grip == "pinch" else 46.0))
                         + (6.0 * max(0.0, abs(fl_) - 72) if self.held_grip == "cupped" else 0.0)
                         + 3.0 * max(0.0, abs(float(self.wrist("R", h)[2] - t_rest)) - 45.0))
                    if best is None or c < best[0]:
                        best = (c, r, hint)
            cache[k] = best
        _, r, hint = cache[k]
        p_ = pos + rigfk.qrot(r, np.array([0.0, 0.0, back]))
        palm = self.palm_from_prop(p_, r, grip)
        return (with_(self.hand_from_palm("R", *palm, curls, spreads, ty, hint), thumb_y=ty),
                with_(self.hand_from_palm("R", *palm, oc, os_, oy, hint), thumb_y=oy), (pos, r))

    # The lighter hand comes up this much later for a grip whose open fingers would meet it under the mouth (the pinch's ring
    # and little fingers met the left thumb, 13 mm at 0.9-1.07 s): s, the whole light-up after the release with it.
    LIGHT_DELAY = {"v": 0.24, "pinch": 0.30, "cupped": 0.30}
    RELEASED = 1.06                                  # the right hand is off the cigarette from here (golden.GOLD_AT)

    def later(self, keys, after=None):
        """Track keys moved LIGHT_DELAY later: all of them past the first (the left hand), or those past `after` (its first
        step off the lips by half of it: the hand doesn't hang there)."""
        d = self.LIGHT_DELAY[self.held_grip]
        return [(k[0] + (0.5 * d if after is not None and k[0] < 1.12 else d),) + tuple(k[1:])
                if (k[0] > after if after is not None else k[0] > 0.0) else k for k in keys]

    # A cupped hand can't hold the cigarette at the light-up's raised angle without lying across the view (or 160 deg of
    # forearm twist): it brings it to the lips as for a drag, and the lips raise it as the hand leaves, lower it again before
    # the hand is back. A turn about the filter's end, which stays where it is.
    def placed_dir(self):
        return GRIP_LIP_DIR["cupped"] if self.held_grip == "cupped" else self.lip_dir_light

    def lips_track(self, take):
        """t -> the cigarette's pose while the lips alone hold it."""
        _, (pos, rot) = self.r_at_mouth(DIP_LIGHT, self.placed_dir())
        if self.held_grip != "cupped":
            return lambda t: ("pose", pos, rot)
        rig = self.rig
        axis = rigfk.qrot(rot, np.array([0.0, 0.0, 1.0]))
        want = rig.dir_to_root(nrm(self.lip_dir_light))
        ax = np.cross(axis, want)
        ang = math.degrees(math.atan2(float(np.linalg.norm(ax)), float(np.dot(axis, want))))
        # it turns about the lips: raised, its filter lies exactly where every other grip's does (turned about the filter's end it
        # was 3.3 mm off, and the golden pinch that takes it there jumped by that: 2026-11-29)
        end = lambda p, q: p + rigfk.qrot(q, preview.cig_local(q, (0.0, 0.0, 0.0)))
        low, high = end(pos, rot), end(*self.mouth(DIP_LIGHT, self.lip_dir_light))

        def at(t):
            u = ease((t - 0.98) / 0.35) * (1.0 - ease((t - (take - 0.42)) / 0.3))
            q = rigfk.qmul(rigfk.qaxis(ax, ang * u), rot)
            return ("pose", low + (high - low) * u - rigfk.qrot(q, preview.cig_local(q, (0.0, 0.0, 0.0))), q)
        return at

    def canon_roll(self):
        """The roll (deg, about the shaft) given to the held cigarette in each grip so that in the lips, at the light-up, it
        always lies the same way round: the pinch's. A round shaft: no grip changes; the golden stamp is then where the
        golden pinch shows it whichever grip lit it, and nothing has to turn it there (grip pass, point 8)."""
        if not hasattr(self, "_canon"):
            was = self.held_grip
            rots = {}
            for g in ("pinch", "v", "cupped"):
                self.using(g)
                rots[g] = self.lips_track(9.0)(2.0)[2]
            self.using(was)
            self._canon = {g: z_angle_of(rigfk.qmul(choreo.qinv(r), rots["pinch"])) for g, r in rots.items()}
        return self._canon

    def rolled(self, clip, g):
        """The clip with its cigarette rolled by canon_roll (every hold and every pose of it alike)."""
        q = rigfk.qaxis((0.0, 0.0, 1.0), self.canon_roll()[g])
        length, frame, events, bi, bo = clip

        def rframe(t):
            hands, props, flags, dip = frame(t)
            c = props.get("cigarette")
            if c is not None:
                props = dict(props)
                props["cigarette"] = (("hand", c[1], (c[2][0], rigfk.qmul(np.asarray(c[2][1], float), q))) if c[0] == "hand"
                                      else ("pose", c[1], rigfk.qmul(np.asarray(c[2], float), q)))
            return hands, props, flags, dip
        return length, rframe, events, bi, bo

    def r_at_mouth(self, dip, direction, curls=CIG_CURLS, spreads=CIG_SPREAD, back=0.0):
        if self.held_grip != "v":
            closed, open_, pose = self.grip_mouth(dip, direction, back)
            return (open_ if curls is CIG_OPEN else closed), pose
        pos, rot = self.mouth(dip, direction)
        if back:
            pos = pos + rigfk.qrot(rot, np.array([0, 0, back]))
        key_ = (round(dip, 2), tuple(direction), back)
        if key_ not in self._mouth_roll:
            found = self.held("R", pos, rot, CIG_GRIP, CIG_CURLS, CIG_SPREAD, thumb_y=CIG_THUMB_Y)[2][1]
            # on its side (Joel, 2026-12-03: the two fingers stood up in the view: "twist the V more like this: >, maybe not completely
            # sideways"): turned about the cigarette, its place in the lips and the fingers' hold on it unchanged
            tilt = V_TILT_LIGHT if direction[1] > 0.3 else V_TILT_SIDE if direction[0] > 0.4 else V_TILT
            self._mouth_roll[key_] = rigfk.qmul(rigfk.qaxis(rigfk.qrot(found, np.array([0.0, 0.0, 1.0])), tilt), found)
        rot = self._mouth_roll[key_]
        palm = self.palm_from_prop(pos, rot, CIG_GRIP)
        if curls is CIG_OPEN:
            curls = {**curls, 1: V_OPEN_THUMB}
            spreads = {**spreads, 2: -20, 3: 12}
        best = None
        for hint in V_ELBOWS:
            h = self.hand_from_palm("R", *palm, curls, spreads, CIG_THUMB_Y if curls is CIG_CURLS else V_OPEN_Y, hint=hint)
            c = 0.3 * self.cost("R", h) + 5.0 * self.wrist_bend("R", h) + 3.0 * max(0.0, self.elbow_out(h) - 45.0)
            if best is None or c < best[0]:
                best = (c, h)
        return best[1], (pos, rot)

    # a failed first flick: the thumb stays where its stroke ended (no flame comes), lifts off, the hand sinks a little, the
    # thumb goes back and strikes again this long after the first
    DUD_GAP = 0.90

    def dud_keys(self, s0, off, ready):
        low = lambda h: with_(h, move=(-0.004, -0.012, -0.003))
        return [key(s0 + 0.20, off), key(s0 + 0.40, low(off)), key(s0 + 0.58, low(ready)), key(s0 + self.DUD_GAP - 0.18, ready)]

    # each clip: frame(t) -> (hands, props {name: pose or None}, flags {name: bool}, dip)
    # Lighting variants (clip seconds; the game plays these at 1 + Surgery skill, 1.38x measured):
    #   shield    - one strike, the right hand cups the flame from the far right
    #   twostrike - the first strike only sparks, the thumb re-cocks and strikes again; the right hand rests low
    #   open      - one strike, no shield (still air): the right hand rests low, a shorter light
    LIGHTS = {
        # flame 0.6 s longer, the ember 0.3 s later (Joel, 2026-11-24: let the player see the flame)
        "shield": dict(strikes=(1.42,), flame_on=1.42, light_end=3.32, ember=2.15, length=5.2),
        # (2026-11-29: the strikes were 0.36 s apart, the thumb back on the wheel 0.16 s after the dud: read as one)
        "twostrike": dict(strikes=(1.42, 2.32), flame_on=2.32, light_end=4.18, ember=3.06, length=6.08),
        # (2026-11-29 Joel had every one shield the flame; 2026-12-04: "I am not seeing the open variant": open lights it unshielded again)
        "open": dict(strikes=(1.42,), flame_on=1.42, light_end=3.08, ember=2.10, length=4.96),
    }

    def light_thumbs(self, l_light):
        """The left thumb's poses on the lighter (the hand placement l_light is the lit one): ready (resting on the
        wheel), roll(last) -> [(seconds from the strike, hand, *ease)] ending on the strike's lit pose, dud (after a strike
        that only sparks), light (lever held down), lift / hold (held down, the hand eased up as the tip catches / just
        before letting go), off (let go). Here the hand-set thumbs; style_tools.Tools fits them on the glove."""
        lighter = lambda h, curls, thumb_y: with_(h, curls=curls, thumb_y=thumb_y)
        ready = lighter(with_(l_light, move=(0.0, -0.008, -0.002)), THUMB_COCKED, THUMB_COCKED_Y)
        wind = lighter(with_(ready, move=(0.0, -0.001, 0.0)), THUMB_WIND, THUMB_WIND_Y)
        return {"ready": ready, "light": l_light, "lift": with_(l_light, move=(0.0, 0.002, 0.001)),
                "hold": with_(l_light, move=(0.0, 0.001, 0.0)),
                "off": lighter(with_(l_light, move=(0.0, -0.006, -0.001)), THUMB_OFF, THUMB_OFF_Y),
                "roll": lambda last: [(-0.07, wind), (0.0, l_light, "in")], "dud": []}

    def way_down(self, take, r_grab):
        """From the lips to the rest: a hold on the way in the pinch and cupped grips (halfway), none in the V."""
        if self.held_grip == "v":
            return []
        return [key(take + 0.56, self.halfway(self.near_lips(r_grab, 0.03), self.relax, 0.5), "pass")]

    def halfway(self, h_a, h_b, u):
        """A comfortable hand on the way between two holds of the grip in force: the cigarette's pose blended between theirs,
        the hand's roll round it re-solved (blending the two hands took the cupped forearm to 160 deg of twist)."""
        grip, curls, spreads, ty = self.hold()
        at = lambda h: choreo.attach(self.rig, self.rig.to_root(h.pos), choreo.palm_rotation(self.rig, h.fingers, h.palmar), *grip)
        (pa, qa), (pb, qb) = at(h_a), at(h_b)
        pos = np.asarray(pa) + (np.asarray(pb) - np.asarray(pa)) * u
        best = None
        for qq in (qb, -np.asarray(qb)):
            q = choreo.slerp(qa, qq, u)
            c, h, _ = self.held("R", pos, q, grip, curls, spreads, thumb_y=ty, ref=h_b, ref_weight=0.5)
            if best is None or c < best[0]:
                best = (c, with_(h, thumb_y=ty))
        return best[1]

    def rise_pass(self, r_mouth):
        """The low point the right hand passes bringing the cigarette up (0.40 s), already half-turned toward its hold at the
        lips: the palm rolls 131 deg from the rest to the lips, and left all to the last 0.32 s it peaked at 710 deg/s."""
        low = with_(self.relax, move=(0.0, -0.06, -0.02))
        if self.held_grip != "v":
            return self.halfway(low, self.near_lips(r_mouth), 0.45)
        f, p = turn_part(low, self.near_lips(r_mouth), 0.5)
        return with_(low, fingers=f, palmar=p)

    def withdrawn(self, rel, dest):
        """Where the pinch and cupped hands go once off the cigarette: a short way down, out and away from the face, on the
        way to what they do next. (2026-11-29: the V's step, 8 cm right and back toward the face, stretched over their later
        left hand, carried them off the right edge of the screen at 8 cm from the eye and then whipped them back left.)"""
        best = None
        for dx in (0.0, 0.02, 0.04):
            for dy in (-0.07, -0.05, -0.03):
                for dz in (0.02, 0.045, 0.07):
                    for u in (0.2, 0.35, 0.5):
                        f, p = turn_part(rel, dest, u)
                        h = with_(rel, move=(dx, dy, dz), fingers=f, palmar=p)
                        fl, dv, tw = (abs(float(x)) for x in self.wrist("R", h))
                        c = (max(0.0, fl - 60) + 2 * max(0.0, dv - 28) + max(0.0, tw - 85) + max(0.0, self.elbow_out(h) - 40.0)
                             + 250.0 * float(np.linalg.norm(np.array([dx - 0.02, dy + 0.05, dz - 0.045]))) + 8.0 * abs(u - 0.35))
                        if best is None or c < best[0]:
                            best = (c, h)
        return best[1]

    def near_lips(self, h, back=0.012):
        """A point just short of the lips on the way in (or out): the reach passes it at speed and settles
        into the lips, instead of arriving at full speed and stopping dead at the mouth."""
        return with_(h, move=(0.004, -back, -back * 0.7))

    AFTER_CUP = {"v": 0.82, "pinch": 0.94, "cupped": 1.24}

    def after_cup(self):
        """From the flame going out to the cupping hand taking the cigarette."""
        return self.AFTER_CUP[self.held_grip]

    def shield_keys(self, cup, rel, r_take, s0, ember, E, take):
        """The right hand's job while the cigarette is alone in the lips, in every light-up: from just off it (rel) out to the
        right, forward past the left hand, in round the flame from the right by the strike (s0); held while it burns; out the
        same way as it goes out (E) and back to the cigarette (r_take). Straight there it went 25 mm through the left fingers
        (2026-11-29). These ways were fitted on the skin: the planner (Tools.cleared) must not move them."""
        v = self.held_grip == "v"
        opened = with_(cup, curls=lerp_curls(cup.curls, SHIELD_OPEN, 0.8), move=(0.014, -0.006, 0.002))

        def at(h, u, dx, dy, z):
            """Beside the shield's place by dx, dy (m) at depth z, turned from h toward the cup by u."""
            f, p = turn_part(h, cup, u)
            return with_(with_(cup, move=(dx, dy, z - float(cup.pos[2]))), fingers=f, palmar=p)

        keys = [key(1.22, at(rel, 0.35, 0.065, -0.03, 0.105), "pass") if v else key(1.10, at(rel, 0.3, 0.085, -0.03, 0.115), "pass"),
                key(s0 - (0.04 if v else 0.14), at(rel, 0.6, 0.090, -0.02, 0.17), "pass"), key(s0 + (0.13 if v else 0.10), cup),
                key(ember, with_(cup, move=(0.004, 0.002, 0.0))), key(E + 0.02, with_(cup, move=(0.005, 0.001, 0.0))),
                key(E + 0.17, with_(opened, move=(0.055, 0.012, 0.0)), "pass")]
        if v:
            near = np.asarray(r_take.pos) - np.asarray(cup.pos)
            keys += [key(take - 0.38, at(r_take, 0.12, near[0] + 0.085, near[1] + 0.005, float(r_take.pos[2]) + 0.005), "pass")]
        else:
            # beside the lips, turned as it will take it (left to the last 0.1 s: 59 mm in a frame)
            keys += [key(take - 0.62, at(r_take, 0.55, 0.095, -0.01, 0.13), "pass"), key(take - 0.36, self.back_via(r_take, opened), "pass")]
        return keys

    def open_keys(self, rel, r_take, take):
        """The right hand while the cigarette is alone in the lips in an open (unshielded) light-up (Joel 2026-12-04): off the cigarette down
        and away to the right, resting low and loose, nothing round the flame, then up again beside the lips for the take. Nothing of the
        shield's way (shield_keys) is in it."""
        low = with_(rel, move=(0.05, -0.15, -0.03))
        return [key(1.30, with_(rel, move=(0.03, -0.07, -0.01)), "pass"), key(1.70, low, "smooth"),
                key(take - 0.80, with_(low, move=(0.004, 0.006, 0.0)), "smooth"),
                key(take - 0.42, self.near_lips(r_take, 0.05), "pass")]

    def start(self, variant="shield"):
        v = self.LIGHTS[variant]
        # (the clip runs on from the take as long as it did: the table's lengths are for 0.66 / 0.94 s after the flame)
        length = v["length"] + self.after_cup() - (0.66 if self.held_grip == "v" else 0.94)
        F, E, ember = v["flame_on"], v["light_end"], v["ember"]
        strikes = v["strikes"]
        cig_grip = self.hold()[0]
        # the lighter's grip first: Tools re-solves the left hand for a natural thumb and then fits the shield to that hand (the
        # shield used to be fitted before it and kept: 22-28 mm of the left index in the right palm, 2026-11-28 frame check)
        th = self.light_thumbs(self.l_light)
        # the cigarette left in the lips keeps the roll the hand put it there with (the plain mouth pose differed by
        # ~160 deg about its axis: a one-frame spin at the hand-over)
        r_mouth, lips = self.r_at_mouth(DIP_LIGHT, self.placed_dir())
        r_release =with_(self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)[0], move=(0.012, -0.018, -0.006))
        r_take, _ = self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)
        r_grab, _ = self.r_at_mouth(DIP_LIGHT, self.placed_dir())
        # (the pinch and cupped hands come back after the lighter hand has gone: the pinch thumb met the left index, 13 mm)
        take = E + self.after_cup()
        # alone in the lips from the hand-over to the take (contact checks and the grip audit skip those frames for the hand)
        if not hasattr(self, "lips_window"):
            self.lips_window = {}
        self.lips_window[{"shield": "smoker_start", "twostrike": "smoker_start_b", "open": "smoker_start_c"}[variant]] = (0.92, take)
        # right: up from where the game first shows the hands (off screen), through a low point in front of the
        # chest without stopping, decelerating into the lips (pass 4 blended the shipped clip's own rise in over
        # 0.35 s, then started this raise from a standstill)
        keys = [key(0.0, self.entry_r), key(0.40, self.rise_pass(r_mouth), "pass"),
                key(0.72, self.near_lips(r_mouth), "pass", (0.03, 0.02, 0.0) if self.held_grip == "v" else (0.01, 0.0, 0.0)), key(0.86, r_mouth),
                key(0.92, r_mouth), key(1.00, r_release, "away")]
        # one curved move out and down from the lips to beside the flame, arriving a little open before the
        # strike; the cup closes as the wheel turns, holds round the flame (a small settle as the tip catches),
        # and opens again as the flame goes out, before the hand goes back for the cigarette
        s0 = strikes[0]
        rel = r_release
        if getattr(self, "probe", None) is not None:
            rel = self.r_release_pose()
            keys = keys[:-1] + [key(0.97, r_take), key(1.05, rel, "away")]
        keys += self.open_keys(rel, r_take, take) if variant == "open" else self.shield_keys(self.shield, rel, r_take, s0, ember, E, take)
        keys += [key(take - 0.12, r_take, "smooth", (0.035, -0.025, 0.0)), key(take, r_grab), key(take + 0.10, r_grab),
                 key(take + 0.32, self.near_lips(r_grab, 0.03), "pass"),
                 *self.way_down(take, r_grab),
                 key(take + 0.80, self.relax, "smooth", (0.03, -0.03, 0.0)), key(length, self.relax)]
        right = Track(self.later(keys, self.RELEASED), flow=True)

        # left: carry the lighter up in a loose fist, settle it under the tip with the thumb cocked over the wheel,
        # draw the thumb back and strike (twice for twostrike: a spark, re-cock, strike), hold the lever down while
        # the flame sits on the tip (a small lift as the tip catches), let go, lower it out of view, open to rest
        lighter = lambda h, curls, thumb_y: with_(h, curls=curls, thumb_y=thumb_y)
        l_ready, l_light, l_lift, l_hold, l_off = th["ready"], th["light"], th["lift"], th["hold"], th["off"]
        # the fingers stay as they close on the lighter (and the thumb on the wheel or clear of it) all the way: the hand-set
        # carry curls put the fingers 5 mm and the thumb's tip 11 mm into it
        fist = {d: l_light.curls[d] for d in (2, 3, 4, 5)}
        carry, carry_y = {**fist, 1: l_ready.curls[1]}, l_ready.thumb_y
        letgo = {**fist, 1: l_off.curls[1]}
        if getattr(self, "probe", None) is None:
            carry, carry_y = CARRY_CURLS, CARRY_THUMB_Y
        l_low = self.comfortable("L", l_light.pos + np.array([-0.07, -0.14, -0.03]), carry)
        l_low.thumb_y = carry_y
        l_away = self.comfortable("L", l_light.pos + np.array([-0.045, -0.085, -0.01]), letgo)
        l_away.thumb_y = l_off.thumb_y
        l_stow = self.comfortable("L", self.rest_l.pos + np.array([0.01, 0.02, 0.03]), letgo)
        l_stow.thumb_y = l_off.thumb_y
        stowed = E + 0.85                                         # lighter well below the frame: hide it
        near = lighter(with_(l_light, move=np.array([-0.012, -0.045, -0.012])), {**fist, 1: l_ready.curls[1]}, l_ready.thumb_y)
        # up beside the tip only once the right hand has stepped out of the way (1.08: its thumb in the right ring finger)
        approach = [key(0.98, with_(near, move=(-0.026, -0.012, 0.0)), "pass")]
        entry_l = with_(self.entry_l, curls=carry, thumb_y=carry_y)
        lkeys = [key(0.0, entry_l), key(0.62, with_(l_low, move=(0.0, 0.004, 0.0)))] + approach
        strike = lambda s0, last: [key(s0 + dt, h, *k) for dt, h, *k in th["roll"](last)]
        lkeys += [key(strikes[0] - 0.18, l_ready, "out")] + strike(strikes[0], len(strikes) == 1)
        for n_, (s0, s1) in enumerate(zip(strikes, strikes[1:])):   # a dud: the thumb back up onto the wheel, strike again
            lkeys += self.dud_keys(s0, l_off, l_ready) + strike(s1, n_ + 2 == len(strikes))
        lkeys += [key(ember, l_lift), key(E - 0.10, l_hold),
                  key(E, l_off, "out"), key(E + 0.35, l_away, "smooth", (-0.01, 0.0, 0.0)),
                  key(stowed, l_stow, "smooth", (-0.02, 0.0, 0.0)),
                  key(stowed + 0.45, self.rest_l), key(length, self.rest_l)]
        left = Track(self.later(lkeys), flow=True)
        late = self.LIGHT_DELAY[self.held_grip]
        F, E, ember, take, stowed, length = F + late, E + late, ember + late, take + late, stowed + late, length + late
        strikes = [s_ + late for s_ in strikes]
        self.lips_window[{"shield": "smoker_start", "twostrike": "smoker_start_b", "open": "smoker_start_c"}[variant]] = (0.92, take)
        lips_at = self.lips_track(take)

        def frame(t):
            dip = DIP_LIGHT
            hands = {"R": with_(right.at(t), move=life(t + 0.7, length + 1.4, 0.0014) * plateau(t, strikes[0] + 0.1, E)),
                     "L": with_(left.at(t), move=life(t, length, 0.0016))}
            props = {}
            if t < 0.92 or t >= take:
                props["cigarette"] = ("hand", "R", cig_grip)
            else:
                props["cigarette"] = lips_at(t)
            props["lighter"] = ("hand", "L", self.light_grip)
            flags = {"cigarette": True, "lighter": t < stowed, "flame": F <= t < E, "ember": t >= ember}
            return hands, props, flags, dip

        events = [(s, "SmokerLighterClick") for s in strikes] + [(take + 0.6, "SmokerExhale")]
        return length, frame, events, None, None

    # --- the smoking library: one clip of segments that all start and end on the same relaxed pose (right hand
    # `relax`, left hand `rest_l`), sequenced by SmokeEvents at the SmokerSegment events (which carry the table):
    #   drags  classic, long, double, low
    #   idles  tap (ash tapped), inspect (wrist turned to look at the ash), rest (hand eased lower), adjust (thumb
    #          and loose fingers resettle, wrist rolls a little); no camera movement in any of them
    #   hold   the relaxed pose, kept while waiting for the discard (left at any moment: the pose never changes)
    #   pad    never played: keeps every real segment below 90% of the clip, where the game's own USE -> USE 1
    #          transition (blend = 10% of this 26 s clip, 2.6 s) would start
    # kinds in the segment table SmokeEvents reads: d drag, i busy idle (hands doing something), q quiet idle (a
    # change of hold, no fiddling), h hold, p pad
    DRAGS = ("classic", "long", "double", "low", "quick", "side", "deep", "across")
    IDLES = ("tap", "inspect", "adjust", "glance", "roll")
    QUIET = ("rest", "still", "out")
    GRIP_DRAGS = ("classic", "long", "quick", "deep", "low")

    def kind(self, name):
        if name == "grip_in":
            return "g"
        if name == "grip_out":
            return "o"
        return "d" if name in self.DRAGS or name in self.GRIP_DRAGS else "i" if name in self.IDLES else "q" if name in self.QUIET else "h" if name == "hold" else "p"

    def drag_keys(self, at, up, lips, leave, down, rest, r_mouth, inhale, arc_up, arc_down=(0.04, -0.02, 0.0)):
        """Rest -> (fast, then settling into) the lips -> the inhale keys -> off the lips gently -> rest."""
        near = self.near_lips(r_mouth)
        human = "arm" in INTENTS
        # (human pass) the lift: the arm starts it, the wrist's turn trails and has caught up near the lips (pass_arm), and it is quicker
        # (near the lips at 64% of the lift, was 72%), leaving a longer, gentler settle onto them. At the lips the free fingers (ring,
        # little: the V holds with index and middle) ease open while the lips carry the cigarette, and curl back as the hand leaves.
        # the arm gathers itself (5 mm down, the elbow in) before it lifts, and settles onto its rest at the end
        gather = with_(rest, move=(0.001, -0.005, 0.002)) if human else rest
        out = [key(at + up, gather), key(at + up + (0.64 if human else 0.72) * (lips - up), near, "pass_arm" if human else "pass", arc_up),
               key(at + lips, r_mouth)]
        soft = (lambda h: with_(h, curls={d: tuple(np.subtract(h.curls[d], o)) for d, o in ((4, (6, 4, 2)), (5, (8, 5, 3)))}))             if human and getattr(self, "held_grip", "v") in ("v", "pinch") else (lambda h: h)     # (the cupped wraps them round it)
        out += [key(at + t, soft(h)) for t, h in inhale]
        away = with_(r_mouth, move=(0.006, -0.018, -0.008))
        out += [key(at + leave, soft(r_mouth)), key(at + leave + 0.32 * (down - leave), away, "pass"),
                key(at + down, with_(rest, move=(0.0, -0.0035, 0.001)) if human else rest, "smooth", arc_down)]
        if human:
            out.append(key(at + down + 0.30, rest))
        return out

    def smoke_library(self):
        r_mouth, _ = self.r_at_mouth(0.0, LIP_DIR_DRAG)
        r_inhale = self.r_at_mouth(0.0, LIP_DIR_DRAG, back=-0.004)[0]
        r_deep = self.r_at_mouth(0.0, LIP_DIR_DRAG, back=-0.007)[0]
        # side-on to the lips from the right (elbow out, cigarette across the mouth more): the "side" drag
        r_side = self.r_at_mouth(0.0, LIP_DIR_SIDE)[0]
        r_side_in = self.r_at_mouth(0.0, LIP_DIR_SIDE, back=-0.004)[0]
        relax = self.relax
        keys, events, table = [key(0.0, relax)], [], []

        def drag(at, up, lips, leave, down, exhale, rest=relax, inhale=None, arc_up=(0.035, 0.03, -0.01), mouth=None,
                 arc_down=(0.04, -0.02, 0.0)):
            inhale = inhale or [((lips + leave) / 2, r_inhale)]
            events.append((at + exhale, "SmokerExhale"))
            return self.drag_keys(at, up, lips, leave, down, rest, mouth if mouth is not None else r_mouth, inhale, arc_up, arc_down)

        def tap(at, rest=relax):
            t_ = with_(rest, curls={1: (5, 45, 40)}, move=(0.0, -0.006, 0.0))
            events.append((at + 0.09, "SmokerTapAsh"))
            return [key(at, rest), key(at + 0.09, t_, "in"), key(at + 0.2, rest, "out"), key(at + 0.29, t_, "in"),
                    key(at + 0.42, rest, "out")]

        # inspect: the wrist turns the lit end up and toward the eye, a slow roll to look along the ash, back down
        # (raised a little and drawn in; the tip leans left and back toward the eye so the ash shows end-on)
        # (2026-12-02, Joel: "some inspection poses bend the wrists far too sharply": aiming the cigarette at the eye folded the wrist
        # 67 deg forward and 30 sideways. Now the forearm lifts it and turns over, the cigarette shown side on: wrist 13 / 11, true bend 24;
        # .work/pass10/lab/w2.tmp)
        shown = nrm(np.array([0.44, -0.88, 0.15]))
        look = with_(turned(relax, flex=-19.7, dev=8.6, twist=-40.5, move=(-0.021, 0.053, -0.012)), hint=shown)
        look2 = with_(turned(relax, flex=-17.0, dev=6.0, twist=-31.0, move=(-0.023, 0.056, -0.010)), hint=shown)
        self.inspect_wrist = (self.wrist("R", look), self.wrist("R", look2))
        # rest: the hand eases lower, the wrist going slack (the tip dips), then comes back up
        slack = with_(relax, move=(0.02, -0.045, -0.015), fingers=nrm(relax.fingers + np.array([0.08, -0.35, 0.05])),
                      curls={4: (56, 64, 38), 5: (62, 62, 38)})
        # adjust: the thumb slides along the filter and back, ring and little fingers resettle, a small wrist roll
        # (thumb moves picked by contact on three gloves, .work/lab/cmd4.py: the old pose was the far side of the shaft,
        # reached through it: 3.7 mm)
        rub = with_(relax, curls={1: tuple(x + d for x, d in zip(CIG_CURLS[1], (-5, -7, 0)))}, thumb_y=CIG_THUMB_Y - 3.0)
        resettle = with_(relax, curls={4: (42, 52, 30), 5: (50, 52, 30)}, palmar=nrm(relax.palmar + np.array([0.0, -0.08, 0.06])))
        # glance: a smaller, quicker look at the ash than inspect: the wrist turns the tip a little toward the eye
        glance = with_(turned(relax, flex=-11.0, dev=4.0, twist=-22.0, move=(-0.009, 0.024, -0.005)), hint=shown)
        # out: the forearm eases out to the right, the wrist bent back, the cigarette held up and away from the face
        out_hold = turned(relax, flex=-18, dev=-6, move=(0.055, 0.012, -0.012))
        # across: the forearm across the body, low, the cigarette pointing left and forward (a tired, guarded hold)
        # (2026-11-27: the V grip's 1.5 cm slide put this at 76 deg of wrist flex, past comfort; the cigarette ~10 deg less
        # across the body keeps it at 68)
        across = self.cig_pose((-0.055, -0.1, -0.04), (-0.27, 0.67, 0.56))
        self.style_wrists = {n: self.wrist("R", h) for n, h in (("glance", glance), ("out", out_hold), ("across", across),
                                                                ("side", r_side), ("low", self.relax_low), ("high", self.relax_high))}

        cycles = [
            ("classic", 4.2, lambda a: drag(a, 0.45, 1.15, 2.15, 2.95, 2.55)
             + [key(a + 3.6, with_(relax, move=(0.0, 0.003, 0.0))), key(a + 4.2, relax)]),
            ("long", 5.8, lambda a: [key(a + 0.7, self.relax_high, "arm")]
             + drag(a, 1.1, 1.95, 3.35, 4.2, 3.75, rest=self.relax_high,
                    inhale=[(2.35, r_inhale), (2.95, r_deep)], arc_up=(0.02, 0.015, -0.01))
             + [key(a + 5.0, self.relax_high), key(a + 5.8, relax, "arm", (0.01, -0.01, 0.0))]),
            ("double", 4.8, lambda a: [key(a + 0.08, relax), key(a + 0.58, self.near_lips(r_mouth), "pass", (0.035, 0.03, -0.01)),
                                       key(a + 0.9, r_mouth),
                                       key(a + 1.08, r_inhale), key(a + 1.25, with_(r_mouth, move=(0.004, -0.004, 0.004))),
                                       key(a + 1.45, r_inhale), key(a + 1.7, r_mouth),
                                       key(a + 1.92, with_(r_mouth, move=(0.006, -0.018, -0.008)), "pass"),
                                       key(a + 2.4, relax, "smooth", (0.04, -0.02, 0.0))]
             + tap(a + 3.2) + [key(a + 4.8, relax)]),
            ("low", 6.2, lambda a: [key(a + 0.9, self.relax_low, "arm", (0.01, -0.01, 0.0)),
                                    key(a + 2.0, with_(self.relax_low, move=(0.0, -0.004, 0.002))), key(a + 2.7, self.relax_low)]
             + drag(a, 2.7, 3.55, 4.25, 5.05, 4.75, rest=self.relax_low, arc_up=(0.045, 0.02, -0.01))
             + [key(a + 5.7, relax, "arm"), key(a + 6.2, relax)]),
            # quick: a short puff, straight up and straight back down
            # (2026-12-25: from 0.3 s to the lips at 0.78 the hand came 33 cm at over 1.5 m/s, most of its turn in three frames)
            ("quick", 2.8, lambda a: drag(a, 0.08, 0.80, 1.20, 1.85, 1.55, arc_up=(0.03, 0.025, -0.01), arc_down=(0.03, -0.015, 0.0))
             + [key(a + 2.25, with_(relax, move=(0.001, 0.003, 0.0))), key(a + 2.8, relax)]),
            # side: the hand eases out to the right first, then comes to the lips side-on, elbow out
            ("side", 5.4, lambda a: [key(a + 0.25, relax), key(a + 1.2, out_hold, "arm", (0.01, 0.008, 0.0))]
             + drag(a, 1.5, 2.3, 3.1, 3.95, 3.55, rest=out_hold, mouth=r_side, inhale=[(2.7, r_side_in)],
                    arc_up=(0.03, 0.015, -0.01), arc_down=(0.03, -0.01, 0.0))
             + [key(a + 4.55, with_(out_hold, move=(0.0, -0.003, 0.0))), key(a + 5.4, relax, "arm", (0.005, -0.008, 0.0))]),
            # deep: a slow approach, a long pull, the breath held at rest before the exhale
            ("deep", 6.4, lambda a: drag(a, 0.45, 1.5, 3.05, 3.95, 5.15, inhale=[(1.95, r_inhale), (2.6, r_deep)],
                                         arc_up=(0.025, 0.02, -0.01), arc_down=(0.03, -0.025, 0.0))
             + [key(a + 4.6, with_(relax, move=(0.0, 0.004, 0.0))), key(a + 5.6, with_(relax, move=(0.0, 0.002, 0.0))),
                key(a + 6.4, relax)]),
            # across: the forearm drops across the body for a while, a drag from there, back to the usual hold
            ("across", 6.6, lambda a: [key(a + 0.2, relax), key(a + 1.1, across, "arm", (-0.01, -0.012, 0.0)),
                                       key(a + 2.3, with_(across, move=(0.0, -0.003, 0.002)))]
             + drag(a, 2.4, 3.3, 4.05, 4.9, 4.6, rest=across, arc_up=(0.0, 0.035, -0.01), arc_down=(0.02, 0.03, 0.0))
             + [key(a + 5.9, relax, "arm", (0.0, -0.01, 0.0)), key(a + 6.6, relax)]),
            ("tap", 2.6, lambda a: [key(a + 0.5, with_(relax, move=(0.002, 0.004, 0.0)))] + tap(a + 0.9)
             + [key(a + 1.9, with_(relax, move=(-0.002, 0.002, 0.0))), key(a + 2.6, relax)]),
            ("inspect", 3.6, lambda a: [key(a + 0.25, relax), key(a + 1.15, look, "arm", (-0.01, 0.015, 0.0)),
                                        key(a + 2.05, look2), key(a + 2.35, look2),
                                        key(a + 3.3, relax, "arm", (0.01, -0.012, 0.0)), key(a + 3.6, relax)]),
            ("rest", 3.8, lambda a: [key(a + 0.2, relax), key(a + 1.2, slack, "arm"), key(a + 2.3, with_(slack, move=(0.0, -0.003, 0.002))),
                                     key(a + 3.4, relax, "arm"), key(a + 3.8, relax)]),
            ("adjust", 2.6, lambda a: [key(a + 0.2, relax), key(a + 0.6, rub), key(a + 1.0, relax), key(a + 1.18, with_(relax, curls={4: (42, 52, 30)})), key(a + 1.36, resettle),
                                       key(a + 1.75, with_(rub, curls={4: (42, 52, 30), 5: (50, 52, 30)})), key(a + 2.2, relax),
                                       key(a + 2.6, relax)]),
            # still: nothing but the breath, so the idles aren't all fidgeting
            ("still", 3.0, lambda a: [key(a + 1.5, with_(relax, move=(0.0, 0.002, 0.0))), key(a + 3.0, relax)]),
            ("glance", 2.6, lambda a: [key(a + 0.3, relax), key(a + 1.0, glance, "arm", (-0.004, 0.006, 0.0)),
                                       key(a + 1.5, glance), key(a + 2.3, relax, "arm"), key(a + 2.6, relax)]),
            ("out", 4.2, lambda a: [key(a + 0.3, relax), key(a + 1.3, out_hold, "arm", (0.01, 0.01, 0.0)),
                                    key(a + 2.8, with_(out_hold, move=(0.002, -0.003, 0.0))),
                                    key(a + 3.9, relax, "arm", (0.005, -0.008, 0.0)), key(a + 4.2, relax)]),
            ("hold", 3.0, lambda a: [key(a + 3.0, relax)]),
        ]
        t0 = 0.0
        for name, length_, build_keys in cycles:
            keys += [key(t0, relax)] + build_keys(t0)
            table.append((name, t0, t0 + length_))
            t0 += length_
        pad = (t0 + 0.5) / 0.9 - t0          # 90% is reached 0.5 s into the pad
        keys += [key(t0, relax), key(t0 + pad, relax)]
        table.append(("pad", t0, t0 + pad))
        t0 += pad
        right = Track(keys, flow=True)
        spec = "|".join(f"{n}:{self.kind(n)}:{a:.4f}:{b:.4f}" for n, a, b in table)
        for i, (n, a, b) in enumerate(table):
            if n != "pad":
                events.append((b - 1.0 / 30.0, "SmokerSegment", spec, i))
        self.segments = table

        def span(t):
            for n, a, b in table:
                if a <= t <= b:
                    return a, b
            return table[-1][1], table[-1][2]

        def frame(t):
            h = right.at(t)
            return ({"R": with_(h, move=alive(t, span(t), h.pos, r_mouth.pos)), "L": self.breathe_l(t, span(t))}, {"cigarette": ("hand", "R", CIG_GRIP)},
                    {"cigarette": True, "lighter": False, "flame": False, "ember": True}, 0.0)

        return t0, frame, events, None, None

    def grip_library(self, g):
        """A whole smoke held another way (Joel, 2026-11-24: the V the whole time felt static; a grip that went back to the
        V after every drag looked wrong): every
        drag and idle starts and ends on this grip's relaxed pose. (Until 2026-11-28 the clip opened with a regrip from the V and
        closed with one back to it; each session now has its own light-ups and discards in this grip.)"""
        self.using(g)
        grip, curls, ty = self.cig_grips()[g]
        gsp = {**CIG_SPREAD, **getattr(self, "GRIP_SPREADS", {}).get(g, {})}     # the spreads the grip was fitted with
        rest_g = self.relax
        high_g = with_(rest_g, move=(0.03, 0.035, -0.04))
        low_g = with_(turned(rest_g, flex=10.0), move=(0.02, -0.06, -0.015))

        def held(pos, rot, ref, wref=2.0):
            c, h, _ = self.held("R", pos, rot, grip, curls, gsp, thumb_y=ty, ref=ref, ref_weight=wref)
            return c, with_(h, thumb_y=ty)

        views = [nrm(np.array(v)) * 0.6 for v in ((0.0, 0.0, 1.0), (-0.15, -0.12, 1.0), (0.15, -0.12, 1.0))]

        def covers(h, cone=12.0):
            """The hand over the middle of the view (deg into cones round three view directions). 2026-11-27: was a 22 deg cone,
            which made the refitted pinch and cupped grips come to the lips with a 125 deg forearm twist / 47 deg of deviation
            just to keep their knuckles out of a 44 deg-wide area (mouth_probe.py); 12 deg keeps them off the screen's middle
            with comfortable wrists."""
            pts = self.hand_points_cam("R", h)
            return sum(self.occludes(pts, v, cone, 0.0) for v in views)

        # a fixed, natural lip direction: out from the mouth, level or a little below (the pinch's was searched freely and
        # drooped ~28 deg: "almost straight down" in game, Joel 2026-11-28); the roll is grip_mouth's
        mouth, _, (mpos, mrot) = self.grip_mouth(0.0, GRIP_LIP_DIR[g])
        lip_d = np.asarray(GRIP_LIP_DIR[g], float)

        # the inhale: the same hold drawn in a few mm (re-solving its roll turned the hand back across the view)
        def drawn_in(back):
            palm = self.palm_from_prop(mpos + rigfk.qrot(mrot, np.array([0, 0, back])), mrot, grip)
            return with_(self.hand_from_palm("R", *palm, curls, gsp, ty, mouth.hint), thumb_y=ty)
        inhale, deep = drawn_in(-0.004), drawn_in(-0.007)
        self.grip_report = getattr(self, "grip_report", {})
        self.grip_report[g] = {"rest": [float(x) for x in self.wrist("R", rest_g)], "mouth": [float(x) for x in self.wrist("R", mouth)],
                               "lip dir": [round(float(x), 2) for x in lip_d],
                               "mouth covers the view (deg)": round(covers(mouth), 1)}
        print(f"  grip {g}: {self.grip_report[g]}", flush=True)
        keys, events, table = [key(0.0, rest_g)], [], []

        wp_cache = {}

        def waypoint(h_a, h_b, u):
            """A comfortable hand on the way between two holds: the cigarette's pose blended between them, the roll round it
            re-solved (held) near h_a's. 2026-11-27: interpolating the two holds alone took the pinch's wrist to 52 deg of
            deviation on the way to the lips."""
            k = (id(h_a), id(h_b), u)
            if k not in wp_cache:
                ca = choreo.attach(self.rig, self.rig.to_root(h_a.pos), choreo.palm_rotation(self.rig, h_a.fingers, h_a.palmar), *grip)
                cb = choreo.attach(self.rig, self.rig.to_root(h_b.pos), choreo.palm_rotation(self.rig, h_b.fingers, h_b.palmar), *grip)
                pos = np.asarray(ca[0]) + (np.asarray(cb[0]) - np.asarray(ca[0])) * u
                rot = choreo.slerp(ca[1], cb[1], u)
                wp_cache[k] = with_(self.held("R", pos, rot, grip, curls, gsp, thumb_y=ty, ref=h_a, ref_weight=1.0)[1], thumb_y=ty)
            return wp_cache[k]

        def drag(at, up, lips, leave, down, exhale, rest=rest_g, inhale_=None, arc_up=(0.01, -0.005, 0.0), arc_down=(0.012, -0.012, 0.0)):
            events.append((at + exhale, "SmokerExhale"))
            out = self.drag_keys(at, up, lips, leave, down, rest, mouth, inhale_ or [((lips + leave) / 2, inhale)], arc_up, arc_down)
            # comfortable waypoints up to the lips and back down (the grip libraries' holds are far apart in roll)
            return out + [key(at + up + 0.42 * (lips - up), waypoint(rest, mouth, 0.45), "pass"),
                          key(at + leave + 0.62 * (down - leave), waypoint(mouth, rest, 0.55), "pass")]

        # (curl offsets of the thumb and its thumb_y offset, by contact on three gloves: .work/lab/cmd4.py)
        GRIP_ROCK = {"cupped": (((0, 8, -6), -4.0), ((-3, -4, 6), 4.0))}
        if g in GRIP_ROCK:
            rock = [with_(rest_g, curls={1: tuple(x + d for x, d in zip(curls[1], o))}, thumb_y=ty + y) for o, y in GRIP_ROCK[g]]
        else:
            rock = [turned(rest_g, twist=5.0), turned(rest_g, twist=-3.0)]

        cycles = [
            ("classic", 4.4, lambda a: drag(a, 0.45, 1.25, 2.25, 3.05, 2.65) + [key(a + 3.7, with_(rest_g, move=(0.0, 0.003, 0.0))), key(a + 4.4, rest_g)]),
            ("long", 6.0, lambda a: [key(a + 0.8, high_g, "arm")] + drag(a, 1.2, 2.05, 3.45, 4.3, 3.85, rest=high_g, inhale_=[(2.45, inhale), (3.05, deep)])
             + [key(a + 5.1, high_g), key(a + 6.0, rest_g, "arm", (0.01, -0.01, 0.0))]),
            ("quick", 3.0, lambda a: drag(a, 0.10, 0.85, 1.25, 1.95, 1.65) + [key(a + 2.4, with_(rest_g, move=(0.001, 0.003, 0.0))), key(a + 3.0, rest_g)]),
            ("deep", 6.4, lambda a: drag(a, 0.45, 1.55, 3.05, 3.95, 5.15, inhale_=[(1.95, inhale), (2.6, deep)])
             + [key(a + 4.6, with_(rest_g, move=(0.0, 0.004, 0.0))), key(a + 5.6, with_(rest_g, move=(0.0, 0.002, 0.0))), key(a + 6.4, rest_g)]),
            ("low", 6.2, lambda a: [key(a + 0.9, low_g, "arm", (0.01, -0.01, 0.0)), key(a + 2.0, with_(low_g, move=(0.0, -0.004, 0.002))), key(a + 2.7, low_g)]
             + drag(a, 2.7, 3.55, 4.25, 5.05, 4.75, rest=low_g, arc_down=(0.030, 0.004, 0.0)) + [key(a + 5.7, rest_g, "arm"), key(a + 6.2, rest_g)]),
            # roll: the thumb works at the cigarette, between two poses that both hold it (GRIP_ROCK); the pinch has none (of
            # 225 tried every one loosened it or dug in): its wrist rolls a little instead
            ("roll", 2.8, lambda a: [key(a + 0.3, rest_g), key(a + 0.9, rock[0]), key(a + 1.5, rock[1]), key(a + 2.1, rest_g),
                                     key(a + 2.8, rest_g)]),
            ("rest", 3.8, lambda a: [key(a + 0.2, rest_g), key(a + 1.2, low_g, "arm"), key(a + 2.3, with_(low_g, move=(0.0, -0.003, 0.002))),
                                     key(a + 3.4, rest_g, "arm"), key(a + 3.8, rest_g)]),
            ("still", 3.0, lambda a: [key(a + 1.5, with_(rest_g, move=(0.0, 0.002, 0.0))), key(a + 3.0, rest_g)]),
            ("out", 4.2, lambda a: [key(a + 0.3, rest_g), key(a + 1.3, with_(turned(rest_g, flex=-12, dev=-6), move=(0.05, 0.01, -0.01)), "arm", (0.01, 0.01, 0.0)),
                                    key(a + 2.8, with_(turned(rest_g, flex=-12, dev=-6), move=(0.052, 0.007, -0.01))),
                                    key(a + 3.9, rest_g, "arm", (0.005, -0.008, 0.0)), key(a + 4.2, rest_g)]),
            ("hold", 3.0, lambda a: [key(a + 3.0, rest_g)]),
        ]
        t0 = 0.0
        for name, length_, build_keys in cycles:
            keys += [key(t0, rest_g)] + build_keys(t0)
            table.append((name, t0, t0 + length_))
            t0 += length_
        pad = (t0 + 0.5) / 0.9 - t0
        keys += [key(t0, rest_g), key(t0 + pad, rest_g)]
        table.append(("pad", t0, t0 + pad))
        t0 += pad
        right = Track(keys, flow=True)
        spec = "|".join(f"{n}:{self.kind(n)}:{a:.4f}:{b:.4f}" for n, a, b in table)
        for i, (n, a, b) in enumerate(table):
            if n != "pad":
                events.append((b - 1.0 / 30.0, "SmokerSegment", spec, i))
        self.grip_segments = getattr(self, "grip_segments", {})
        self.grip_segments[g] = table
        def span(t):
            for n, a, b in table:
                if a <= t <= b:
                    return a, b
            return table[-1][1], table[-1][2]

        def frame(t):
            h = right.at(t)
            return ({"R": with_(h, move=alive(t, span(t), h.pos, mouth.pos)), "L": self.breathe_l(t, span(t))}, {"cigarette": ("hand", "R", grip)},
                    {"cigarette": True, "lighter": False, "flame": False, "ember": True}, 0.0)

        return t0, frame, events, None, None

    # --- discards: 0 flick (the wrist and fingers snap it out ahead), 1 toss (a small underhand flip, up and over), 2 side (the
    # forearm turns it out to the right). All start on the relaxed pose and end on the entry pose, where the game's ABORT 2
    # (smoker_abort) holds the hands until the weapon comes back.
    # (2026-12-03, Joel: the flicks look awkward, the flight isn't connected to the hand. What was wrong: the hand stopped dead
    # for 0.16-0.4 s before each throw; it then dropped out of view as it let go; the fingers were two thirds open with the
    # cigarette still lying in the air between them; it left through the index (pinch); it turned in the roll without a finger
    # moving; and the clip carried it 0.1 s through the air in the CAMERA's frame, so it swung with a turning player.)
    # Now: gather, snap, let go, run on and settle, the hand never stopping before the release. The fingers hold it to the
    # last frame and part from there. The thrown copy takes over on that same frame: SmokerRelease carries the kind and the
    # launch (DiscardLaunch.cs reads it): the hand's own motion as drawn over its last frame, and what the fingers add.
    DISCARDS = ("flick", "roll", "side")
    PACE = 0.9                                          # F12 Animation pace default (game s = clip s / PACE)
    # kind -> times: gathered, let go, run on, settled
    DISCARD_TIMES = {0: (0.40, 16 / 30.0, 0.70), 1: (0.40, 17 / 30.0, 0.76), 2: (0.46, 18 / 30.0, 0.80)}
    # (kind, grip) -> (flex, dev, twist, move) of the relaxed pose at: gathered, let go, run on; camera frame moves (m)
    DISCARD_POSES = {
        (0, "v"): ((-17, 0, 0, (0.0, 0.016, -0.014)), (7, -3, -3, (0.004, 0.014, 0.016)), (20, -5, -6, (0.008, 0.003, 0.028))),
        (0, "pinch"): ((-4, 10, 0, (0.004, 0.016, -0.014)), (-8, -12, 0, (0.0, 0.026, 0.020)), (-8, -22, 0, (-0.002, 0.022, 0.036))),
        (0, "cupped"): ((6, 0, 0, (0.0, 0.016, -0.016)), (-6, 0, 0, (0.0, 0.034, 0.030)), (-10, 0, 0, (0.0, 0.038, 0.048))),
        (1, "v"): ((12, 0, 0, (-0.004, -0.012, 0.006)), (-9, 0, 0, (-0.004, 0.030, 0.012)), (-20, 0, 0, (-0.004, 0.044, 0.014))),
        (1, "pinch"): ((8, 0, 0, (0.0, -0.006, 0.0)), (-16, 0, 0, (0.0, 0.032, 0.014)), (-26, 0, 0, (0.0, 0.044, 0.018))),
        (1, "cupped"): ((10, 0, 0, (0.0, 0.0, 0.0)), (-10, 0, 0, (0.0, 0.046, 0.014)), (-18, 0, 0, (0.0, 0.060, 0.018))),
        (2, "v"): ((0, 12, 4, (-0.032, 0.014, -0.006)), (0, -14, -18, (0.040, 0.022, 0.020)), (4, -20, -28, (0.072, 0.014, 0.026))),
        (2, "pinch"): ((0, 4, 8, (-0.026, 0.012, -0.004)), (-4, -8, -14, (0.044, 0.026, 0.014)), (-6, -12, -22, (0.078, 0.022, 0.020))),
        (2, "cupped"): ((0, 4, 6, (-0.030, 0.016, -0.004)), (0, -8, -16, (0.044, 0.030, 0.018)), (4, -12, -24, (0.076, 0.024, 0.024))),
    }
    # what the fingers add as they part: m/s in the camera's frame (x right, y up, z ahead), and deg/s on top of the hand's own
    # turn, about the same axis (so it spins the way the wrist turned it)
    DISCARD_PUSH = {0: ((-0.15, 1.25, 1.5), 260.0), 1: ((0.0, 0.9, 0.95), 300.0), 2: ((1.0, 0.65, 0.5), 220.0)}
    # (the pinch's and the cupped hand lie to the right of it: sent more up and ahead of them, it crossed the fingers, 3.7 mm)
    DISCARD_PUSH_G = {(0, "pinch"): ((-0.75, 0.95, 1.3), 260.0), (2, "pinch"): ((0.35, 0.75, 1.35), 220.0),
                      (2, "cupped"): ((0.25, 0.95, 1.5), 220.0)}

    def flick(self, kind=0):
        length = 2.0                                # (SmokeEvents.DiscardLeadClip is 88% of it)
        relax, g = self.relax, self.held_grip
        cig_grip, cig_curls, cig_spread, cig_ty = self.hold()
        open_curls, open_spread, open_ty = self.hold_open()
        # (2026-12-03 raid, "stuck in the release pose": a settling key 0.12 s after the run-on had the palm at 1-16 cm/s for half a second in
        # every variant, and the way down took 1.1 s more: it runs on, turns and goes)
        down = 1.45                                 # out of view on the entry pose by here
        gathered, release, run_on = self.DISCARD_TIMES[kind]
        pose = lambda p: turned(relax, flex=p[0], dev=p[1], twist=p[2], move=p[3])
        cock, let, follow = (pose(p) for p in self.DISCARD_POSES[(kind, g)])
        # run on from the speed it let go at: "in" ends at twice its average speed, "out" starts at twice its own
        keys = [key(0.0, relax), key(0.06, relax), key(gathered, cock, "arm"), key(release, let, "in"), key(run_on, follow, "out"),
                key(down, self.entry_r, "arm"), key(length, self.entry_r)]
        right = Track(keys)
        left = Track([key(run_on, self.rest_l), key(down, self.entry_l, "arm"), key(length, self.entry_l)])
        rig = self.rig
        PIV = 0.042                                 # ThrownCigarette.FlightPivot: the point the launch is given at

        # the V's two fingers draw back with the cigarette and flick it on (both about the line of their knuckles, the cigarette
        # with them: their hold on it doesn't change); the other grips throw with the wrist and let go
        palm_z = np.array([0.0, 0.0, 1.0])
        knuckles = [rig.rest[rig.find(f"Base HumanRDigit{d}1")][0] for d in (2, 3)]
        line = nrm(knuckles[1] - knuckles[0])
        line = line if line @ palm_z > 0 else -line
        about = (knuckles[0] + knuckles[1]) / 2
        load, through = {0: (-5.0, 5.0), 1: (4.0, -4.0), 2: (0.0, 0.0)}[kind] if g == "v" else (0.0, 0.0)

        def finger(t):
            if t <= gathered:
                return load * ease((t - 0.10) / (gathered - 0.10))
            if t <= release:
                return load + (through - load) * ease((t - gathered) / (release - gathered), "in")
            return through * (1.0 - ease((t - release) / 0.45))

        def grip_at(t):
            deg = finger(min(t, release))
            if not deg:
                return cig_grip
            q = rigfk.qaxis(line, deg)
            return about + rigfk.qrot(q, np.asarray(cig_grip[0], float) - about), rigfk.qmul(q, np.asarray(cig_grip[1], float))

        def held_pose(t):
            h = right.at(t)
            return choreo.attach(rig, rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), *grip_at(t))

        # the launch: the hand over its last drawn frame, as drawn (the squash in it), in the camera's frame and clip seconds
        h_ = 1.0 / 30.0
        (p0, q0), (pm, qm) = held_pose(release), held_pose(release - h_)
        mid = np.array([0.0, 0.0, PIV])
        v_hand = (rig.to_cam(p0 + rigfk.qrot(q0, mid)) - rig.to_cam(pm + rigfk.qrot(qm, mid))) / h_
        dq = rigfk.qmul(q0, choreo.qinv(qm))
        dq = -dq if dq[3] < 0 else dq
        ang = 2 * math.acos(min(1.0, float(dq[3])))
        w_hand = rig.cam_axes.T @ (nrm(dq[:3]) * math.degrees(ang) / h_) if ang > 1e-6 else np.zeros(3)
        push, rate = self.DISCARD_PUSH_G.get((kind, g), self.DISCARD_PUSH[kind])
        push, spin = np.asarray(push, float), nrm(w_hand) * rate
        data = ";".join(n + "=" + ",".join(f"{x:.3f}" for x in v) for n, v in (("v", v_hand), ("w", w_hand), ("push", push), ("spin", spin)))
        v0, w0 = v_hand * self.PACE + push, w_hand * self.PACE + spin
        self.discard_launch = getattr(self, "discard_launch", {})
        self.discard_launch[kind] = {"hand m/s": round(float(np.linalg.norm(v_hand)) * self.PACE, 2), "launch cam m/s": [round(float(x), 2) for x in v0],
                                     "hand deg/s": [round(float(x) * self.PACE) for x in w_hand], "spin deg/s": [round(float(x)) for x in w0]}

        # the fingers part by a little, the ones that held it, and only then open on the way down
        part = 0.55
        parted = lerp_curls(cig_curls, open_curls, part)
        parted_ty = cig_ty + (open_ty - cig_ty) * part
        parted_sp = {k: cig_spread.get(k, 0) + (open_spread.get(k, 0) - cig_spread.get(k, 0)) * part for k in set(cig_spread) | set(open_spread)}
        if g == "v":
            parted = {**cig_curls, 2: (20, 18, 9), 3: (30, 26, 13)}
            parted_ty, parted_sp = cig_ty, {**cig_spread, 2: -22, 3: 15}

        def frame(t):
            h = right.at(t)
            u = ease((t - release) / 0.09, "out") if t > release else 0.0
            o = ease((t - run_on) / (down - run_on)) if t > run_on else 0.0
            f = finger(t)
            base = {d: tuple(np.asarray(c, float)) for d, c in lerp_curls(lerp_curls(cig_curls, parted, u), open_curls, o).items()}
            if f:
                for d in (2, 3):
                    base[d] = (base[d][0] + f,) + tuple(base[d][1:])
            ty = cig_ty + (parted_ty - cig_ty) * u
            h = with_(h, curls=base, thumb_y=ty + (open_ty - ty) * o)
            sp = {k: cig_spread.get(k, 0) + (parted_sp.get(k, 0) - cig_spread.get(k, 0)) * u for k in set(cig_spread) | set(parted_sp)}
            h.spreads = {k: v + (open_spread.get(k, 0) - v) * o for k, v in sp.items()}
            l_ = self.breathe_l(t, (0.0, run_on)) if t < run_on else left.at(t)
            return ({"R": h, "L": l_}, {"cigarette": ("hand", "R", grip_at(t))},
                    {"cigarette": t < release - 1e-6, "lighter": False, "flame": False, "ember": True}, 0.0)

        events = [(release, "SmokerRelease", data, kind)]
        self.releases = getattr(self, "releases", {})
        self.releases[kind] = release
        return length, frame, events, None, None

    # --- ways out without a discard. smoker_lower (ABORT 0 and ABORT 1: a cancelled light-up or smoke, and the
    # game's own end of the use if it ever comes before the discard) lowers both hands from the relaxed pose to the
    # entry pose, the cigarette kept in the fingers; smoker_abort (ABORT 2, after a discard) holds the entry pose
    # with nothing in the hands.
    def lower(self):
        length = 0.6
        cig_grip = self.hold()[0]
        # the lighter and the fingers on it as the light-ups have them; the right hand keeps the cigarette's grip all the way
        th = self.light_thumbs(self.l_light)
        hold = {"curls": {**{d: th["light"].curls[d] for d in (2, 3, 4, 5)}, 1: th["ready"].curls[1]}, "thumb_y": th["ready"].thumb_y}
        rest_l, entry_l = with_(self.rest_l, **hold), with_(self.entry_l, **hold)
        for h in (rest_l, entry_l):
            h.spreads = dict(th["light"].spreads)
        low_r = with_(self.entry_r, curls=dict(self.relax.curls), thumb_y=self.relax.thumb_y)
        low_r.spreads = dict(self.relax.spreads)
        right = Track([key(0.0, self.relax), key(0.5, low_r, "in"), key(length, low_r)])
        left = Track([key(0.0, rest_l), key(0.5, entry_l, "in"), key(length, entry_l)])

        def frame(t):
            return ({"R": right.at(t), "L": left.at(t)}, {"cigarette": ("hand", "R", cig_grip), "lighter": ("hand", "L", self.light_grip)},
                    {"cigarette": True, "lighter": True, "flame": False, "ember": True}, 0.0)

        return length, frame, [], None, None

    def abort(self):
        def frame(t):
            # the hand the discards end with: the fingers still open from the release
            r = with_(self.entry_r, curls=CIG_OPEN)
            r.spreads = dict(CIG_OPEN_SPREAD)
            return ({"R": r, "L": self.entry_l}, {"cigarette": ("hand", "R", CIG_GRIP)},
                    {"cigarette": False, "lighter": False, "flame": False, "ember": False}, 0.0)

        return 0.6, frame, [], None, None
