"""The cigar's clips: taken from its box, cut, toasted and lit, smoked, tossed away. Not the cigarette's with a bigger prop:

- the hold: index over it, thumb and middle finger under it (cigar_grip.py), never between two fingers;
- the light: the foot toasted over the flame, turning, before it goes near the lips; then short puffs, a turn between them; then
  taken out, the foot turned to the face and blown on to see that it burns evenly;
- the pace: a slow draw into the mouth (never the lungs), held there and let out lazily; long rests between;
- the ash: left to grow and rolled off gently, never flicked; the end tossed away underhand, from the wrist and the arm (too thick to be
  flicked off a finger), turning end over end.

One set per cigar (its own thickness, length and box), in a bundle of their own (author_cigar.py): the cigarettes' clips and bundle are
not touched. Poses are in the camera's space, as style_classic.py's.
"""
import hashlib
import itertools
import json
import math
import os
import pickle
import types

import numpy as np

import choreo
import grasp
import preview
import rigfk
import cigar_tools
import style_classic as sc
import style_tools
import timeline as tlm
from choreo import Hand
from cigar_grip import profile
from style_classic import RELAXED_R, Track, ease, key, life, nrm, plateau, rodrigues, turned, with_

LIP_DIR = (0.12, 0.46, 1.0)          # lighting: as the cigarettes' (style_classic.LIP_DIR_LIGHT), or the finger over it hides the foot and the flame
LIP_DIR_DRAW = (0.24, 0.22, 0.96)     # jutting a little up: hanging, all but its end was below the view (a cigar this near the eye)

# cigar -> (the hold: grip in the right palm's frame, curls, thumb_y): cigar_grip.py
GRIPS = {
    "robusto": ((np.array([-0.14912, -0.05672, -0.08378]), np.array([0.00000, 0.00000, 0.64279, 0.76604])),
                {1: (57.0, 10.0, 2.0), 2: (12.0, 54.0, 34.0), 3: (64.0, 42.0, 29.4), 4: (64.0, 58.0, 31.9), 5: (52.0, 58.0, 31.9)}, -31.0),
    "panetela": ((np.array([-0.13822, -0.07070, -0.08045]), np.array([0.00000, 0.00000, 0.64279, 0.76604])),
                 {1: (54.0, -14.0, -10.0), 2: (28.0, 50.0, 30.0), 3: (46.0, 74.0, 40.7), 4: (64.0, 58.0, 31.9), 5: (52.0, 58.0, 31.9)}, -9.0),
}
# cigar -> the hold it is taken from the box and put to the teeth with, bent at the knuckles over the box: cigar_pick_grip.py
PICKS = {
    "robusto": ((np.array([-0.11886, -0.07390, -0.07234]), np.array([-0.14269, -0.13204, 0.75097, 0.63107])),
        {1: (52.7, -10.6, -13.7), 2: (35.2, 42.1, 7.7), 3: (42.2, 24.7, 30.2), 4: (66.0, 80.0, 44.0), 5: (66.0, 80.0, 44.0)}, -1.4),
    "panetela": ((np.array([-0.11562, -0.07319, -0.08306]), np.array([-0.12790, -0.12376, 0.75052, 0.63644])),
        {1: (48.5, -22.7, -11.3), 2: (39.3, 37.3, 14.1), 3: (39.6, 35.1, 25.9), 4: (66.0, 80.0, 44.0), 5: (66.0, 80.0, 44.0)}, 4.0),
}
REST_UP = (-0.012, 0.038, 0.0)       # the resting hand, higher than a cigarette's (Joel: "happening low")
OFF_LIPS = (0.066, -0.002, 0.016)    # off a cigar in the teeth, sideways first: the index is over it, the thumb under it
ROLL = 22.0                          # deg finger and thumb can roll it either way without letting go
# box -> (the box in the left palm's frame, curls, thumb_y): cigar_box_grip.py
BOXES = {
    "gavan": ((np.array([-0.12397, -0.04457, -0.02566]), np.array([-0.62932, 0.00000, 0.77715, 0.00000])),
              {1: (20, 14, -10), 2: (14, 14, 8.4), 3: (20, 10, 6.0), 4: (20, 12, 7.2), 5: (20, 20, 12.0)}, 12.0),
    "dozor": ((np.array([-0.12128, -0.04457, -0.01300]), np.array([-0.62932, 0.00000, 0.77715, 0.00000])),
              {1: (20, 14, -10), 2: (14, 14, 8.4), 3: (20, 10, 6.0), 4: (20, 12, 7.2), 5: (20, 20, 12.0)}, 12.0),
    # (wide: the fingers go across under it, toward its middle)
    "port": ((np.array([-0.14027, -0.04457, -0.05589]), np.array([-0.54464, 0.00000, 0.83867, 0.00000])),
             {1: (10, 2, 5), 2: (14, 14, 8.4), 3: (20, 10, 6.0), 4: (20, 12, 7.2), 5: (20, 20, 12.0)}, 12.0),
}
SMOKES = {"gavan": "robusto", "dozor": "panetela", "port": "robusto"}
SUFFIX = {"gavan": "", "dozor": "_dozor", "port": "_port"}
SHARES = {"port": "gavan"}           # a second box of the same cigars: light-ups of its own, which end where the first one's do; then its clips

# --- the light-up's times (clip s) ---------------------------------------------------------------------------------------
T_BOX = 0.90                         # the box is up
T_LID, T_LIFT, T_OPEN = 1.05, 1.16, 2.08         # the lid goes up in one move; the hand lets go of it at LID_HELD
T_OVER, T_ROUND, T_GRAB, T_PULL, T_OUT = 2.26, 2.47, 2.66, 2.70, 3.50     # open over it, down round it, shut on it; the pull begins under the press
T_REACH, T_SHUT0, T_SHUT, T_STOWED = 3.84, 4.12, 4.62, 5.34     # over the lid, its ring finger on the back of it, pushed shut (shut_hands)
T_LOOK = 5.10                        # held up and looked at
T_BITE, T_CUT = 5.86, 6.08           # the cap bitten off (no cutter in a raid)
T_TEETH, T_HELD, T_BITTEN = 6.20, 7.02, 7.26     # left in the teeth while the hand goes from the box's hold to the smoking one; taken out
T_TAKEN = 7.12                       # the lips let go of it (heard; then the cap is spat out)
T_TOAST = 7.99                       # the foot over the flame's place
T_STRIKE = 8.14
T_FLAME = 8.18
T_EMBER = 9.09                       # the rim of the foot catches over the flame (it spreads from there: CigarLight)
T_GLOW = 10.39                        # ... and glows most of the way round
T_LIFTS, T_LIPS = 10.59, 11.24
PUFFS = ((11.39, 11.84), (12.29, 12.79), (13.24, 13.99))
T_FLAME_OUT = 14.06
T_LET = 14.12                        # left in the teeth again: the fingers open, the hand goes off to the side
T_SAG = 14.28, 14.58                 # ... where it sinks to how it hangs in the lips
T_HANDOFF_UP = 14.26                 # smoked with the weapon up: ArmedSmoke has it from here, the fingers just open: the hand goes straight on away (lowered)
T_HANDOFF = 14.58                    # ... and the smoke's own effects with it down: where the lips have it now is where they hold it (author_cigar.py)
T_TAKE = 15.26                       # taken again
T_BLOW0, T_BLOW, T_BLOWN = 15.95, 16.10, 16.95
T_REST = 17.95
# the golden one (1 in 100): a moment of its own before its cap is bitten off, GOLD longer in all
GOLD_R, GOLD_L, GOLD = 5.26, 5.74, 5.60          # the right hand holds it up from here; the left has put the box away by here (clip s)
LENGTH = 18.20
LID_HELD = 70.0                      # deg the hand carries the lid to; it goes on over by itself, in the same move
LID_GRIPS = 44.0                     # ... pinched up to here; from here the fingers come off it and the thumb pushes
LID_OPEN = 105.0
STEP = 1 / 30.0
TAP_DIP = 9.0                        # deg the foot dips under each tap
GRAB_HIGH = 0.008                    # the fingers take it this far above its middle (the neighbours are in the way lower down)
LOW_CURLS = {4: (55, 65, 40), 5: (55, 65, 40)}                 # in the bottom layer of a box: the last two fingers, off its edge,
GRAB_LOW, EDGE = 0.0022, 0.015       # ... the pinch this much higher still, and what is over the side this far above it
TIP_UP = 24.0                        # deg its foot is raised before it is drawn out: one end first, as a hand does it
OFF_TRAY = {"gavan": 0.0015, "dozor": 0.0035, "port": 0.0015}     # the fingertips this much higher in the top layer, off the tray under them (m)
OUT_FROM, OUT_BY = (0.022, -0.030, 0.004), (0.105, -0.150, -0.01)    # weapon up: how the hand leaves, from beside the cigar (m)
# the fingers as a relaxed hand bends them over a cigar, and how far (deg) each may be off that for the same cost: the solver alone hooked the forefinger
# like a claw and clenched the last two (Joel: "it looks contorted when taking a cigar out of the box")
EASY = {1: (42, 2, 6), 2: (46, 38, 18), 3: (50, 42, 22), 4: (52, 48, 28), 5: (52, 48, 28)}
EASY_BY = {1: (22, 16, 16), 2: (18, 18, 16), 3: (18, 18, 16), 4: (12, 14, 12), 5: (12, 14, 12)}
PICK_ELBOW = 0.65, -0.75, -0.1       # the elbow low and a little back: the arm comes to the box from below, in line with the hand
ROUND_IT = 0.24, 0.80                    # shares of the way out: from its foot tipping up the hand comes down round it, before it is lifted
PIVOT = 0.85                         # this share of that tip it turns between the fingertips instead of taking the hand with it (the wrist folded back 40 deg)
OVER_FROM = 0.55                     # from this share of the way out it curves over to where it is held up
TURN_IN = 0.26, 0.72                 # from this share of the way out the hand turns to how it takes the lid, this much of that turn made by the end of it: carrying the
                                     # cigar out as it lay, the wrist folded to 49 deg and then whipped round in a quarter of a second
PRESS = 0.0035                       # the box gives this much under the closing fingers, and comes up after the cigar
TOAST_GAP = 0.027, 0.030             # the foot over the flame's root: the flame's point on it (the disposable's stands 24 mm)


def lips_aim(radius, more=0.0):
    """(gaps, asides, ahead) for both_hands: the flame's root just below and just past the foot's lower rim, to the eye's left, so it burns up the
    foot's face and is seen beside it. (The cigarettes' few mm under the tip lie INSIDE a cigar's end: it is five times as thick.)"""
    return (0.9 * radius + 0.002 + more, 0.9 * radius + 0.005 + more), (-0.75, -0.9), 0.42 * radius + 0.0015




def about_z(deg):
    return rigfk.qaxis((0.0, 0.0, 1.0), deg)


def near_deg(a, ref):
    """a turned by whole turns to lie nearest ref."""
    return a + 360.0 * round((ref - a) / 360.0)


def rot_x(p, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([p[0], p[1] * c - p[2] * s, p[1] * s + p[2] * c])


class Curve:
    """A number over time: smooth between keys."""

    def __init__(self, *keys):
        self.keys = sorted(keys)

    def at(self, t):
        k = self.keys
        if t <= k[0][0]:
            return k[0][1]
        for (t0, v0), (t1, v1) in zip(k, k[1:]):
            if t <= t1:
                return v0 + (v1 - v0) * ease((t - t0) / max(t1 - t0, 1e-6))
        return k[-1][1]


def lid_open(t):
    """The lid (deg) at t as it opens: one move, the thumb's push and what is left of it after."""
    return LID_OPEN * ease((t - T_LIFT) / (T_OPEN - T_LIFT))


def lid_shut(t):
    """... and as it is pushed shut: home with a little speed left, onto the box."""
    return LID_OPEN * (1.0 - sc.hermite((t - T_SHUT0) / (T_SHUT - T_SHUT0), 0.0, 0.35))


T_LETGO = next(t for t in np.arange(T_LIFT, T_OPEN, 0.005) if lid_open(t) >= LID_HELD)
PUSHED = 0.006                           # the box and both hands give this much (m) as the lid is pushed shut
SHUT_BOX = (-0.012, -0.030, -0.020)      # the box comes down and nearer to meet the hand that shuts it (camera frame, m)


class Cigar(style_tools.Tools):
    """Tools with a cigar where the cigarette was: its own hold (as the base's "pinch"), length and place in the lips."""

    def __init__(self, rig, art, cigars, box):
        self.box, self.cigar = box, SMOKES[box]
        self.measure(cigars)
        super().__init__(rig, art, LIP_DIR)

    # The lighter's fit (its thumb on the wheel and the lever, on the gloves) is ten minutes and the same every build: kept, by
    # everything it depends on.
    SOURCES = ("style_classic.py", "style_tools.py", "choreo.py", "rigfk.py", "grasp.py", "shield.py", "handset.py", "preview.py")
    FIT_SIZES = ("Length", "Radius", "LipDepth", "GripZ")  # the only SmokableProfile numbers the fit uses

    @classmethod
    def ready(cls, rig, art, cigars, box, entry, probe, cache):
        """A Cigar with the lighter fitted, from the cache when nothing it was fitted on has changed. probe: () -> grasp.Probe."""
        if box in SHARES:                   # (the lighter comes after the box is away)
            st = cls.ready(rig, art, cigars, SHARES[box], entry, probe, cache)
            st.own = box
            return st
        here = os.path.dirname(os.path.abspath(__file__))
        sizes = profile(SMOKES[box])
        h = hashlib.sha1(repr(("easy thumb 1", box, LIP_DIR, GRIPS[SMOKES[box]], [(k, sizes[k]) for k in cls.FIT_SIZES])).encode())
        for f in [os.path.join(here, n) for n in cls.SOURCES] + [os.path.join(art, "tools.json")]:
            with open(f, "rb") as fh:
                h.update(fh.read())
        path = os.path.join(cache, f"lighter_{box}_{h.hexdigest()[:12]}.pkl")
        if not os.path.exists(path):
            st = cls(rig, art, cigars, box)
            st.set_entry(entry)
            st.probe = probe()
            st.using("pinch")
            th = st.light_thumbs(st.l_light)
            state = {k: v for k, v in st.__dict__.items() if k not in ("rig", "gt", "probe", "_ck_thumbs", "B", "P")}
            state["_rolls"] = ({k: v for k, v in th.items() if k != "roll"}, {last: th["roll"](last) for last in (True, False)})
            with open(path + ".part", "wb") as fh:
                pickle.dump(state, fh)
            os.replace(path + ".part", path)
        with open(path, "rb") as fh:
            state = pickle.load(fh)
        st = cls.__new__(cls)
        poses, rolls = state.pop("_rolls")
        st.__dict__.update(state)
        st.rig, st.gt, st.probe = rig, None, object()
        st._ck_thumbs = {**poses, "roll": lambda last: rolls[last]}
        st.measure(cigars)
        return st

    def measure(self, cigars):
        """This cigar's own sizes, for everything that asks how long and how thick (one cigar per process)."""
        self.P, self.cigars = profile(self.cigar), cigars
        with open(os.path.join(cigars, "cigars.json"), encoding="utf-8") as fh:
            self.B = json.load(fh)["boxes"][self.box]
        sc.LIT, self.CIG_R = self.P["Length"], self.P["Radius"]
        preview.CIG_ANCHOR = choreo.CIG_ANCHOR = self.P["GripZ"]
        self.GRIPS_FITTED = {**style_tools.Tools.GRIPS_FITTED, "pinch": GRIPS[self.cigar]}

    # --- the lighter's seat (Joel: "the thumb looks disjointed") ---------------------------------------------------------
    # The cigarettes' seat had the thumb swung 44 deg out from the hand to reach the wheel; from the side, as a cigar shows it, its base
    # stood out like a broken joint. The lighter sits a little further round in the fist instead: the thumb lies along its own line.
    THUMB_SWING = 16.0

    def thumb_grip(self, h, grip, spots, label, **kw):
        """The lighter kept where it is, the palm re-solved round it, for the thumb nearest its own line that reaches every spot."""
        pose = self.tool_pose(h, grip)
        aims = [self.tool_point(pose, np.asarray(p, float) + np.asarray(n, float) / np.linalg.norm(n) * 0.0125) for p, n in spots]
        thumbs = [k for k in self.NATURAL if abs(k[3]) <= self.THUMB_SWING and -30 <= k[0] <= 24]
        pp, pr = self.palm(h)
        inv = choreo.qinv(pr)
        tips = np.array([rigfk.qrot(inv, self.rig.to_root(self.thumb_tip("L", with_(h, curls={1: k[:3]}, thumb_y=k[3]))) - pp) for k in thumbs])
        bend = np.array([grasp.thumb_bend(k[1], k[2]) + 0.4 * abs(k[3]) + 0.25 * abs(k[0]) for k in thumbs])
        best = None
        for roll in (-20.0, 0.0, 20.0):
            for tilt in (-25.0, 0.0):
                q = rigfk.qmul(rigfk.qmul(grip[1], rigfk.qaxis((0.0, 0.0, 1.0), roll)), rigfk.qaxis((0.0, 1.0, 0.0), tilt))
                for d in itertools.product((-0.012, 0.0, 0.012), (0.0, 0.008), (-0.016, -0.008, 0.0, 0.008, 0.016)):
                    g = (np.asarray(grip[0], float) + np.array(d), q)
                    hh = self.hand_from_palm("L", *self.palm_from_prop(*pose, g), dict(h.curls), dict(h.spreads), thumb_y=0.0, hint=h.hint)
                    pp, pr = self.palm(hh)
                    inv, picks = choreo.qinv(pr), []
                    for a in aims:
                        miss = np.linalg.norm(tips - rigfk.qrot(inv, self.rig.to_root(a) - pp), axis=1) * 1000
                        k = int(np.argmin(miss + 0.1 * bend))
                        picks.append((float(miss[k]), float(bend[k]), thumbs[k]))
                    c = max(p[0] for p in picks) + 0.05 * sum(p[1] for p in picks) + 0.06 * (abs(roll) + abs(tilt)) + 0.3 * self.cost("L", hh)
                    if best is None or c < best[0]:
                        best = (c, hh, g, picks, (roll, tilt, d))
        self._natural_thumb = [p[2] for p in best[3]]
        self.reports.setdefault("thumb grip", {})[label] = {"seat": best[4], "thumb": [(round(p[0], 1), p[2]) for p in best[3]]}
        return best[1], best[2]

    def ck_touch(self, h, spot, normal, label, press=0.0, clear=False, near=None):
        if near is None:
            a, b, c, ty = self._natural_thumb[0]
            near = with_(h, curls={1: (a, b, c)}, thumb_y=ty)
        return super().ck_touch(h, spot, normal, label, press=press, clear=clear, near=near)

    # (the lips close further along a cigar than on a filter)
    def mouth(self, dip, direction):
        pos, rot = super().mouth(dip, direction)
        return pos - rigfk.qrot(rot, np.array([0.0, 0.0, self.P["LipDepth"] - 0.006])), rot

    def hold(self):
        return getattr(self, "_picking", None) or super().hold()

    def picking(self, on):
        """The hold it is taken from the box with, in force (light_up until the cap is bitten off), or the smoking hold."""
        g, curls, ty = PICKS[self.cigar]
        self._picking = (g, curls, {}, ty) if on else None

    def roller(self):
        """deg -> {thumb, index, middle: curls}: the fingers carried round with the cigar as it turns between them, each pad staying on the
        leaf where it was. Only ever as far as ROLL: a cigar never turns by itself."""
        (op, oq), curls, spreads, ty = self.hold()
        axis = rigfk.qrot(np.asarray(oq, float), np.array([0.0, 0.0, 1.0]))
        h = Hand(np.zeros(3), np.array([0.0, 0.0, 1.0]), np.array([0.0, -1.0, 0.0]), (0, -1, 0), dict(curls), dict(spreads), ty)
        pp, pr = self.palm(h)
        inv = choreo.qinv(pr)

        def digit(d, c):
            i = 1 + 8 * (d - 1)
            return np.array([rigfk.qrot(inv, self.rig.to_root(p) - pp) for p in self.hand_points_cam("R", with_(h, curls={d: tuple(c)}))[i + 2:i + 8]])

        def off(pts):
            """Distance (m) of a finger's points from the cigar's axis, no more than counts."""
            q = pts - op
            return np.minimum(np.linalg.norm(q - np.outer(q @ axis, axis), axis=1), self.P["Radius"] + 0.0135)
        table = {}
        degs = np.linspace(-ROLL, ROLL, 5)
        for d in (1, 2, 3):
            rest = digit(d, curls[d])
            rows, p0, clear = [], rest[4:], off(rest)
            for deg in degs:
                q = rigfk.qaxis(axis, deg)
                want = np.array([op + rigfk.qrot(q, p - op) for p in p0])
                want = np.concatenate([want[0], want[0] + (p0[1] - p0[0])])         # (the pad travels, the finger keeps its lie)
                w = np.array([1, 1, 1, 0.35, 0.35, 0.35])

                def miss(c):
                    pts = digit(d, c)
                    return np.concatenate([(want - pts[4:].ravel()) * w, 2.5 * np.maximum(clear - off(pts), 0.0)])
                c = np.array(curls[d], float)
                for _ in range(14):
                    e = miss(c)
                    J = np.array([miss(c + np.eye(3)[k]) - e for k in range(3)]).T
                    step = -np.linalg.solve(J.T @ J + 6e-8 * np.eye(3), J.T @ e)
                    c = c + np.clip(step, -8.0, 8.0)
                rows.append(c)
            table[d] = np.array(rows)
        self.roll_report = {d: np.round(v[[0, -1]] - v[2], 0).tolist() for d, v in table.items()}
        return lambda deg: {d: tuple(np.interp(deg, degs, v[:, k]) for k in range(3)) for d, v in table.items()}

    @staticmethod
    def roll_hand(h, turn, by):
        """The hand h with its fingers where the cigar's turn (deg) has them, on top of whatever they were doing."""
        if abs(turn) < 1e-3:
            return h
        a, b = by(0.0), by(turn)
        return with_(h, curls={d: tuple(x + y - z for x, y, z in zip(h.curls[d], b[d], a[d])) for d in a})

    # --- frames ---------------------------------------------------------------------------------------------------------
    def palm(self, h):
        return self.rig.to_root(h.pos), choreo.palm_rotation(self.rig, h.fingers, h.palmar)

    def box_pose(self, h):
        return choreo.attach(self.rig, *self.palm(h), *BOXES[self.box][0])

    def box_hand(self, at_cam, pitch, yaw, roll=0.0):
        """The left hand holding the box with its middle at at_cam: tipped toward the eye by pitch, turned by yaw."""
        rig = self.rig
        f = rodrigues(rodrigues(np.array([0.0, 0.0, 1.0]), (1, 0, 0), pitch), (0, 1, 0), yaw)
        u = rodrigues(rodrigues(np.array([0.0, 1.0, 0.0]), (1, 0, 0), pitch), (0, 1, 0), yaw)
        u = rodrigues(u, f, roll)
        z, up = rig.dir_to_root(f), rig.dir_to_root(u)
        rot = choreo.frame_from(np.cross(up, z), up)
        grip, curls, ty = BOXES[self.box]
        palm = self.palm_from_prop(rig.to_root(np.asarray(at_cam, float)) - rigfk.qrot(rot, np.array([0, self.B["size"][1] / 2, 0])), rot, grip)
        best = None
        for hint in ((-0.8, -0.55, 0.0), (-0.6, -0.8, 0.1), (-0.9, -0.3, -0.3), (-0.3, -0.95, 0.0)):
            h = self.hand_from_palm("L", *palm, curls, {}, ty, hint)
            c = self.cost("L", h)
            if best is None or c < best[0]:
                best = (c, h)
        return best

    def cost(self, side, h):
        """An easy arm, and for the hand with the cigar a wrist little folded (Joel: "a very sharp bend"): the joint limits alone let it fold 65-85 deg."""
        c = super().cost(side, h)
        if side == "R" and getattr(self, "straight", False):
            fold = self.wrist_bend("R", h)
            c += 1.5 * max(0.0, fold - 24.0) + 3.0 * max(0.0, fold - 38.0)
        return c

    def drawn_bend(self, h):
        """wrist_bend as the game draws it: hands and arms are flattened along the view (preview.SQUASH)."""
        rig, at = self.rig, self.rig.to_root(h.pos)
        _, elbow, _, _ = choreo.solve_arm(rig, "R", at, choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
        a, b = nrm(rig.dir_to_cam(at - elbow) * preview.SQUASH), nrm(np.asarray(h.fingers, float) * preview.SQUASH)
        return math.degrees(math.acos(float(np.clip(a @ b, -1.0, 1.0))))

    HINTS = [(0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.3, -0.9, 0.3), (0.5, -0.8, -0.3), (0.2, -1.0, -0.1)]

    def shown(self, places, ref, wref):
        """(cost, hand): the cigar held up to the eye at the best of [(foot, direction)] (camera), the wrist easy and turned little from ref."""
        found = [self.hold_at(*self.cigar_at(foot, d), ref=ref, wref=wref, hints=self.HINTS) for foot, d in places]
        return min(found, key=lambda k: k[0])

    def hold_at(self, pos, rot, ref=None, curls=None, wref=0.6, **kw):
        """The right hand on a cigar whose mouth end is at pos (root frame), turned round it as the arm likes."""
        grip, cu, sp, ty = self.hold()
        c, h, _ = self.held("R", pos, rot, grip, curls or cu, sp, thumb_y=ty, ref=ref, ref_weight=wref, **kw)
        return c, with_(h, thumb_y=ty)

    def cigar_at(self, foot_cam, direction_cam):
        """(pos, rot) of a cigar with its foot at a camera point, lying along a camera direction (mouth end -> foot)."""
        rot = sc.rot_z(self.rig.dir_to_root(nrm(direction_cam)), self.right)
        foot = self.rig.to_root(np.asarray(foot_cam, float))
        return foot - rigfk.qrot(rot, preview.cig_local(rot, (0, 0, self.P["Length"]))), rot

    def roll_for(self, h, rot):
        """The turn (deg) of the cigar in the hand h that makes it lie as rot has it."""
        q = rigfk.qmul(choreo.qinv(rigfk.qmul(self.palm(h)[1], self.hold()[0][1])), rot)
        return sc.z_angle_of(q)

    def lie_of(self, h, roll, direction):
        """The turn (deg) in the lips of a cigar the hand h has there, turned by roll in its fingers."""
        rot = rigfk.qmul(self.palm(h)[1], rigfk.qmul(np.asarray(self.hold()[0][1], float), about_z(roll)))
        return sc.z_angle_of(rigfk.qmul(choreo.qinv(self.mouth(0.0, direction)[1]), rot))

    def in_lips(self, direction, lie):
        """(pos, rot) of a cigar left in the lips along a direction, turned by lie."""
        pos, rot = self.mouth(0.0, direction)
        return pos, rigfk.qmul(rot, about_z(lie))

    def band_up(self, h):
        """The turn that brings the band's medallion (+y) as near the top as it goes in this hand."""
        q = rigfk.qmul(self.palm(h)[1], self.hold()[0][1])
        up = rigfk.qrot(choreo.qinv(q), self.up)
        return math.degrees(math.atan2(-up[0], up[1]))

    # --- the light-up ---------------------------------------------------------------------------------------------------------
    def light_up(self, low=False, end=None):
        """(the light-up, the golden one's). low: the top layer is gone, the one under its middle is taken; end: the turn it is to have in the
        fingers (the other take's, so the smoke goes on from both)."""
        self.using("pinch")
        self.straight = False                   # on once the cigar is out: in the box an easier wrist puts fingertips in its walls
        self.picking(True)
        rig, P, B = self.rig, self.P, self.B
        grip, curls, spreads, ty = self.hold()
        op, oq = np.asarray(grip[0], float), np.asarray(grip[1], float)
        w, height, l = B["size"]
        hinge = np.array(B["hinge"])
        slots = B["slots"]
        slot = (0 if low else len(slots) - B["columns"]) + (B["columns"] - 1) // 2      # the top layer's middle one (CigarBoxDesign.TakenAt)
        rest = self.relax

        # the box: flat on the palm, up in front of the eyes, tipped toward them and its front to them (turned on its side, only its outside was seen)
        best = None
        for pitch in (-32, -37, -42):
            for yaw in (-4, 2, 8, 14):
                for at in ((-0.05, -0.045, 0.36), (-0.04, -0.045, 0.35), (-0.06, -0.045, 0.37)):
                    c, h = self.box_hand(at, pitch, yaw)
                    fl, dv, tw = self.wrist("L", h)
                    c = c + 1.5 * max(0, abs(fl) - 45) + 2 * max(0, abs(dv) - 25) + 0.5 * abs(yaw - 4) + 0.3 * abs(pitch + 37) + self.take(h, slot)[0]
                    if best is None or c < best[0]:
                        best = (c, h, (pitch, yaw, at))
        l_box, self.box_report = best[1], (round(float(best[0]), 1), best[2], [float(x) for x in self.wrist("L", best[1])])
        l_in = with_(l_box, move=(-0.10, -0.38, -0.05))
        l_shut = with_(l_box, move=SHUT_BOX)
        l_gone = with_(l_box, move=(-0.13, -0.40, -0.05))

        def in_box(pose, p):
            return pose[0] + rigfk.qrot(pose[1], np.asarray(p, float))

        box = self.box_pose(l_box)
        self._box_rot = box[1]

        # the right hand on the lid's front edge: open round it, shut on it, up with it, off it as it goes over
        c_grab, r_grab, level = self.take(l_box, slot)
        lids, lid_hand, (r_before, r_letgo) = self.lid_hands(box, hinge, l, w, r_grab)
        self.lid_report = [(d, [float(x) for x in self.wrist("R", h)]) for d, h in lids]
        r_lid = lids[0][1]
        out_, up_l = (nrm(rig.dir_to_cam(rigfk.qrot(box[1], np.array(v)))) for v in ((0.25, 0.10, -1.0), (0.45, 0.75, 0.0)))
        arc = 0.014 if w > 0.16 else 0.0                                         # (round the front of the wide box: its last two fingers came through it)
        if not arc:                                                              # (its ring finger's end over the narrow box's front edge, not in it)
            r_before = with_(r_before, curls={4: tuple(np.asarray(r_before.curls[4], float) + (0.0, 6.0, 0.0))})
        r_near = with_(r_before, move=tuple(out_ * (0.022 + arc)))
        going = (lid_hand(LID_HELD).pos - lid_hand(LID_HELD - 6.0).pos) / 6.0 * (lid_open(T_LETGO + 0.01) - lid_open(T_LETGO - 0.01)) / 0.02       # (m/s)
        r_off = with_(sc.slerp_hand(r_letgo, r_grab, 0.3), pos=r_letgo.pos + up_l * 0.006 + going * 0.06, curls=r_letgo.curls, thumb_y=r_letgo.thumb_y)     # (on up the way it was going, already turning to go down over the cigars)

        # ... and on the cigar in its slot: the pads high on its sides, then up and out
        self.box_pose_rot = box[1]
        down = nrm(-rigfk.qrot(box[1], np.array([0.0, 1.0, 0.0])))

        laid = [B["rolls"][slot]]

        def cigar_in_box(pose, raise_=0.0):
            q = rigfk.qmul(pose[1], about_z(laid[0]))
            return in_box(pose, np.array(slots[slot]) + [0, raise_, 0]) - rigfk.qrot(q, preview.cig_local(q, (0, 0, 0))), q

        base, _ = cigar_in_box(box)
        self.grab_report = (round(float(c_grab), 1), [float(x) for x in self.wrist("R", r_grab)], round(level, 2), "bend", round(self.wrist_bend("R", r_grab)),
                            "elbow", round(self.elbow_out(r_grab)))
        up_cam = nrm(rig.dir_to_cam(-down))
        # the fingertips down into the grooves either side of it, on it before it moves; then up with it
        lying = cigar_in_box(box)
        # (in the bottom layer the last two fingers are drawn in, off the box's edge)
        r_onto, r_over = self.pinch(with_(r_grab, curls=LOW_CURLS) if low else r_grab, lying, low)
        r_onto = with_(r_onto, move=tuple(up_cam * (0.0016 if low else OFF_TRAY[self.box])))                     # (the thumb's end off the tray)
        r_round = with_(r_over, pos=r_onto.pos)                                 # down round it, open
        wide = {d: tuple(np.asarray(r_round.curls[d], float) + np.clip(np.asarray(r_round.curls[d], float) - np.asarray(r_onto.curls[d], float), -14, 14)) for d in (1, 2, 3)}
        r_over = with_(r_round, move=tuple(up_cam * 0.045), curls=wide)         # (a hand opens wider than what it reaches for)
        pinched = choreo.relative(*self.palm(r_onto), *lying)
        if end is not None:                     # (round as it is, it may lie in the box turned so)
            for _ in range(2):
                laid[0] += end - near_deg(self.roll_for(r_onto, lying[1]), end)
                lying = cigar_in_box(box)
            pinched = choreo.relative(*self.palm(r_onto), *lying)
        r_onto = with_(r_onto, curls=self.round_it(r_onto, r_onto.curls, pinched, r_onto.curls, on=True))      # (shut on it before it moves)
        held_roll = near_deg(self.roll_for(r_onto, lying[1]), 0.0)              # as it lay: it keeps that turn in the fingers from here on
        held = (op, rigfk.qmul(oq, about_z(held_roll)))
        # out of the box: its foot tipped up about its head, then the whole of it up and toward the eye, the hand turning with it
        up_, ahead_, right_ = (rigfk.qrot(box[1], np.array(v)) for v in ((0.0, 1.0, 0.0), (0.0, 0.0, 1.0), (1.0, 0.0, 0.0)))
        head = choreo.cig_point(*lying, (0.0, 0.0, 0.010)) - up_ * P["Radius"]
        aside = right_ * (1.0 if rig.dir_to_cam(right_)[0] > 0 else -1.0)        # (over to its own side as it comes up)

        clear = min(0.75, max(0.0, (hinge[1] - slots[slot][1] + P["Radius"] * 0.5) / (B["size"][1] * 0.35 + 0.045)))      # the share of the lift that takes its end over the rim

        def taking(u):
            """How far the hand is round it at share u of the way out: 0 the fingertips on top (a glove doesn't fit between two of them), 1 the hold."""
            return ease(min(max((u - ROUND_IT[0]) / (ROUND_IT[1] - ROUND_IT[0]), 0.0), 1.0))

        def in_fingers(u):
            """The cigar in the hand at share u of the way out."""
            e = taking(u)
            at, turn_ = pinched[0] + (np.asarray(held[0]) - pinched[0]) * e, choreo.slerp(pinched[1], held[1], e)
            tips = np.array([0.0, 0.0, 0.045])
            q = rigfk.qmul(rigfk.qaxis(rigfk.qrot(choreo.qinv(self.palm(r_onto)[1]), right_), -PIVOT * TIP_UP * ease(u / 0.62) * (1.0 - ease((u - 0.55) / 0.45))), turn_)
            return at + rigfk.qrot(turn_, tips) - rigfk.qrot(q, tips), q

        def drawn_out(u):
            """The hand at share u of the way out. The cigar has a way of its own, and the hand comes down round it once its foot is up: the other way
            about, the cigar slid up into the fingers (Joel: "the cigar floats up to his fingers")."""
            tip = TIP_UP * ease(u / 0.62)
            x = min(max((u - 0.16) / 0.84, 0.0), 1.0)
            lift = x * x * (3.0 - x) / 2                                        # (still on its way at the end: no stop over the box)
            turn = rigfk.qaxis(right_, -tip)
            free_ = 5.0 * math.sin(math.pi * min(u / 0.34, 1.0)) ** 2          # (worked loose: rocked a little about its own length as it starts up)
            out = ease(min(max((lift - clear) / (1.0 - clear), 0.0), 1.0))      # (toward the eye only once its end is over the front wall: it went through it)
            eased = 0.0028 * math.sin(math.pi * min(u / 0.50, 1.0)) ** 2        # (the box comes up as it is freed: not into the cigar)
            slide = up_ * (0.010 * math.sin(math.radians(tip)) + eased) + ahead_ * 1.3 * P["Radius"] * math.sin(math.radians(tip)) * (1 - out) - ahead_ * 0.018 * out + up_ * (B["size"][1] * 0.35 + 0.045) * lift + aside * 0.034 * lift ** 1.5
            pos0, rot0 = lying
            rot = rigfk.qmul(rigfk.qmul(turn, rot0), about_z(free_))            # (and up off its mouth end: that sank into the one below)
            # (carriers sit at the drawn cigar's anchor: turn the drawn head about its place, then back to the carrier)
            at = head + rigfk.qrot(turn, choreo.cig_point(pos0, rot0, (0.0, 0.0, 0.0)) - head) + slide
            pos = at - rigfk.qrot(rot, preview.cig_local(rot, (0.0, 0.0, 0.0)))
            grip_ = in_fingers(u)
            since = TURN_IN[0] + (0.22 if low else 0.0)                         # (from the bottom layer once it is over the side)
            v = TURN_IN[1] * ease(min(max((u - since) / (1.0 - since), 0.0), 1.0))
            at_ = np.array([0.0, 0.0, 0.045])                                   # (turned about where the fingers have it)
            q = choreo.slerp(rigfk.qmul(rot, choreo.qinv(grip_[1])), self.palm(r_reach)[1], v)
            p = pos + rigfk.qrot(rot, at_) - rigfk.qrot(q, np.asarray(grip_[0]) + rigfk.qrot(grip_[1], at_))
            return self.hand_from_palm("R", p, q, r_onto.curls, r_onto.spreads, r_onto.thumb_y, nrm(np.asarray(r_onto.hint) * (1 - v) + np.asarray(r_reach.hint) * v))
        # the lid pushed shut with the cigar still in the fingers: over its edge, the ring finger down behind it, and home with it
        box_shut = self.box_pose(l_shut)
        on_shut = self.shut_hands(box_shut, hinge, l, w)
        lid_up, lid_back = (rig.dir_to_cam(rigfk.qrot(box[1], rot_x(np.array(v), LID_OPEN))) for v in ((0.0, 0.0, -1.0), (0.0, 1.0, 0.0)))
        r_reach = with_(on_shut(LID_OPEN), move=tuple(0.040 * lid_up + 0.012 * lid_back))
        r_behind = with_(on_shut(LID_OPEN), move=tuple(0.010 * lid_up + 0.010 * lid_back))
        r_home = on_shut(0.0)
        opening = self.round_to(curls, r_home.curls)
        r_reach = with_(r_reach, curls={d: sc.lerp_curls(opening, r_home.curls, 0.75)[d] for d in (4, 5)})
        r_leave = with_(r_home, move=tuple(0.030 * up_cam + np.array([0.02, 0.0, 0.0])))
        self.straight = True

        # to the lips, the cap bitten off
        c_mouth, r_mouth = self.mouth_holds(LIP_DIR_DRAW, 4.0)[0]             # (a moment: an easy wrist, on this side of the cigar, before a clear view)
        r_bite = with_(r_mouth, move=tuple(-0.003 * nrm(np.array(LIP_DIR_DRAW))))
        # held up and looked at, the band to the eye: on the way from the box's hold to the lips'
        looks = []
        for at, d in (((-0.005, -0.020, 0.30), (-0.86, 0.12, 0.30)), ((-0.01, -0.012, 0.31), (-0.70, 0.20, 0.68)), ((0.0, -0.015, 0.32), (-0.45, 0.25, 0.86)),
                      ((-0.02, -0.025, 0.29), (-0.95, 0.05, -0.05)), ((0.03, -0.01, 0.28), (-0.90, -0.10, 0.35)), ((0.0, -0.02, 0.29), (-0.93, 0.05, 0.30)),
                      ((0.03, -0.01, 0.30), (-0.95, 0.10, 0.10))):
            c, h = self.hold_at(*self.cigar_at(at, d), ref=r_mouth, wref=0.3, hints=self.HINTS)
            looks.append((c + 0.5 * sc._angle(r_home, h), h, d))
        c_look, r_look, _ = min(looks, key=lambda k: k[0])

        r_out = with_(drawn_out(1.0), curls=curls, spreads=dict(spreads), thumb_y=ty)
        r_out = with_(r_out, pos=drawn_out(OVER_FROM + 0.6 * (1 - OVER_FROM)).pos)

        def over(h, u):
            """h on one arc from the lift over to where it holds the cigar up (up, then down, it changed its way in a frame)."""
            if u <= OVER_FROM:
                return h
            T = (T_OUT - T_PULL) * (1 - OVER_FROM)
            a, m0 = drawn_out(OVER_FROM).pos, (drawn_out(OVER_FROM + 0.01).pos - drawn_out(OVER_FROM - 0.01).pos) / 0.02 * (1 - OVER_FROM)
            m1, x = (r_reach.pos - r_out.pos) / (T_REACH - T_OUT) * T, (u - OVER_FROM) / (1 - OVER_FROM)
            return with_(h, pos=(2 * x ** 3 - 3 * x ** 2 + 1) * a + (x ** 3 - 2 * x ** 2 + x) * m0 + (3 * x ** 2 - 2 * x ** 3) * r_out.pos + (x ** 3 - x ** 2) * m1)
        # left in the teeth: the ends open off it, the hand backs off it and comes round it in the smoking hold (let_go)
        lie = self.lie_of(r_mouth, held_roll, LIP_DIR_DRAW)
        self.picking(False)
        by = self.roller()
        r_take = self.grip_mouth(0.0, LIP_DIR_DRAW)[0]
        s_grip = self.hold()[0]
        sop, soq = np.asarray(s_grip[0], float), np.asarray(s_grip[1], float)
        s_open, s_back, s_aside = self.off_lips(r_take, *self.in_lips(LIP_DIR_DRAW, lie))
        self.beside = s_aside
        r_open, r_aside, self.let_go_report = self.let_go(r_mouth, s_aside, *self.in_lips(LIP_DIR_DRAW, lie))
        roll_lit = near_deg(self.roll_for(r_take, self.in_lips(LIP_DIR_DRAW, lie)[1]), 0.0)
        r_pull = with_(turned(r_take, twist=9.0, flex=4.0), move=(0.012, -0.006, 0.026))

        # in the lips to be lit
        th = self.light_thumbs(self.l_light)
        lit = th["light"]
        flame_root = self.flame_at(lit)
        tip_lips = rig.to_cam(choreo.cig_point(*self.mouth(0.0, LIP_DIR), (0, 0, P["Length"])))
        r_light, at_lips, self.lips_choice = self.both_hands(self.mouth_holds(LIP_DIR), lit, flame_root, tip_lips, lips_aim(P["Radius"])[0], tip_lips + np.array([-0.005, 0.011, 0.009]),
                                                            lips_aim(P["Radius"])[1], 0.013, by, (th["lift"], th["hold"]),
                                                            rig.to_cam(self.mouth(0.0, LIP_DIR)[0]), lips_aim(P["Radius"])[2])     # (just off its end, up over the rim to the eye)
        r_puff = with_(r_light, move=tuple(-0.003 * nrm(np.array(LIP_DIR))))
        lie_lit = self.lie_of(r_light, roll_lit, LIP_DIR)
        l_open, l_back, _ = self.off_lips(r_light, *self.in_lips(LIP_DIR, lie_lit))
        self.let_off = l_open, l_back
        roll_smoke = near_deg(self.roll_for(r_take, self.in_lips(LIP_DIR_DRAW, lie_lit)[1]), 0.0)

        def in_teeth(t):
            if t < T_LET - 1e-6:
                return self.in_lips(LIP_DIR_DRAW, lie)
            u = ease(min(max((t - T_SAG[0]) / (T_SAG[1] - T_SAG[0]), 0.0), 1.0))
            return self.in_lips(nrm(np.array(LIP_DIR)) * (1 - u) + nrm(np.array(LIP_DIR_DRAW)) * u, lie_lit)
        # the toast: the foot out over the flame, tipped down toward it
        foot = np.array([-0.045, -0.040, 0.320])
        holds = []
        for d in ((-0.62, -0.42, 0.66), (-0.80, -0.40, 0.45), (-0.88, -0.45, 0.10), (-0.70, -0.62, 0.35), (-0.45, -0.45, 0.77)):
            pos, rot = self.cigar_at(foot, d)
            holds += self.holds_at(pos, rot, lambda h: 0.3 * sc._angle(r_light, h))
        r_toast, at_toast, self.toast_choice = self.both_hands(holds, lit, flame_root, foot, TOAST_GAP, foot - np.array([0.0, 0.015, 0.0]), (-0.7, -0.95), 0.020)     # (left of the middle: its forefinger clear of the other hand)
        c_toast = self.toast_choice[0]
        # the foot turned to the mouth to be blown on
        blow = None
        for foot_b, d in (((0.02, -0.036, 0.20), (-0.80, 0.02, -0.52)), ((0.015, -0.036, 0.21), (-0.90, 0.0, -0.35)), ((0.03, -0.040, 0.20), (-0.65, 0.10, -0.65)),
                          ((0.0, -0.034, 0.22), (-0.95, 0.10, -0.10)), ((0.0, -0.040, 0.22), (-0.80, 0.45, -0.25))):
            c, h = self.hold_at(*self.cigar_at(foot_b, d), ref=rest, wref=0.3, hints=self.HINTS)
            fl, dv, tw = self.wrist("R", h)
            c += 2 * max(0, abs(fl) - 50) + 2 * max(0, abs(dv) - 28) + 25 * (1.0 + float(nrm(np.array(d)) @ nrm(np.array(foot_b) - sc.MOUTH)))
            if blow is None or c < blow[0]:
                blow = (c, h, d)
        r_blow = self.r_blow = blow[1]
        self.pose_report = {n: (round(float(c), 1), [float(x) for x in self.wrist("R", h)]) for n, c, h in
                            (("look", c_look, r_look), ("toast", c_toast, r_toast), ("blow", blow[0], r_blow), ("bite", c_mouth, r_mouth), ("rest", 0, rest))}

        def circle(t):
            """The foot carried round over the flame, so all of the rim takes the heat."""
            a = 2 * math.pi * (t - T_FLAME) / 1.45
            return np.array([math.cos(a), 0.25 * math.sin(a), 0.8 * math.sin(a)]) * 0.0055 * plateau(t, T_FLAME + 0.1, T_LIFTS, 0.35)

        # --- the cigar's turn in the fingers: rolled back and forth over the flame and between the puffs, the fingers with it (roll_hand)
        A = ROLL * 0.95
        twist = Curve((T_FLAME + 0.10, 0.0), (T_FLAME + 0.50, A), (T_FLAME + 1.05, -A), (T_FLAME + 1.60, A), (T_LIFTS - 0.35, -A * 0.6), (T_LIFTS, 0.0),
                      (PUFFS[0][1] + 0.05, 0.0), (PUFFS[1][0] - 0.05, A), (PUFFS[1][1] + 0.05, A), (PUFFS[2][0] - 0.05, -A * 0.8), (PUFFS[2][1], -A * 0.8), (T_LET - 0.02, 0.0))
        def cigar_grip(t):
            if t >= T_TEETH:
                return sop, rigfk.qmul(soq, about_z(roll_smoke if t >= T_TAKE - 1e-6 else roll_lit + twist.at(t)))
            return in_fingers((t - T_PULL) / (T_OUT - T_PULL))

        def leaving(u, last):
            e = taking(u)
            h = over(with_(drawn_out(u), spreads=dict(spreads), thumb_y=r_onto.thumb_y + (ty - r_onto.thumb_y) * e), u)
            return h, self.round_it(h, sc.lerp_curls(r_onto.curls, curls, e), in_fingers(u), last, on=True)
        closing, last = [], dict(r_onto.curls)       # up with it, the fingers staying on it as it settles from their tips into the hold
        for u in np.arange(0.06, 0.99, 0.06):
            h, last = leaving(u, last)
            closing.append((u, h, last))
        if max(abs(x - y) for x, y in zip(curls[3], last[3])) > 10:        # (the middle finger over to its place in the hold: lifted, not through it)
            stay = next(c for u, h, c in closing if u > 0.56)[3]
            moved = []
            for u, h, c in closing:
                w = (u - 0.60) / 0.40
                if w > 0:
                    c = {**c, 3: tuple(x + (y - x) * ease(w) - d * math.sin(math.pi * w) ** 2 for x, y, d in zip(stay, curls[3], (8, 14, 8)))}
                moved.append((u, h, c))
            closing = moved
        closing = [key(T_PULL + (T_OUT - T_PULL) * u, with_(h, curls=c), "pass") for u, h, c in closing]
        # down onto it: the hand arrives as the fingers are still open round it, and they shut on it from both sides
        onto = []
        for t in np.arange(T_OVER + 0.03, T_GRAB - 0.01, 0.03):
            down_ = ease((t - T_OVER) / (T_ROUND + 0.04 - T_OVER))
            c = sc.lerp_curls(r_over.curls, r_round.curls, ease((t - T_OVER) / (T_ROUND - T_OVER))) if t < T_ROUND else sc.lerp_curls(r_round.curls, r_onto.curls, ease((t - T_ROUND) / (T_GRAB - T_ROUND)))
            onto.append(key(float(t), with_(sc.slerp_hand(r_over, r_onto, down_), pos=r_over.pos + (r_onto.pos - r_over.pos) * down_, curls=c), "pass"))

        def press(t):
            """The box and the hand on it give a little as the fingers shut, and are never dead still (camera frame, m)."""
            return -up_cam * PRESS * ease((t - T_ROUND - 0.06) / (T_GRAB + 0.03 - T_ROUND - 0.06)) * (1.0 - ease((t - T_GRAB - 0.03) / 0.20)) + life(t + 2.1, LENGTH + 0.9, 0.0014) * plateau(t, T_OPEN - 0.1, T_PULL + 0.5, 0.35) + pushed(t)

        def pushed(t):
            """... and under the lid as it is pushed shut: both hands down with it, and up again."""
            return (-up_cam * PUSHED * ease((t - T_SHUT0 + 0.04) / (T_SHUT - T_SHUT0)) * (1.0 - ease((t - T_SHUT - 0.02) / 0.36))
                    + life(t + 0.4, LENGTH + 0.9, 0.0014) * plateau(t, T_REACH - 0.1, T_LOOK - 0.02, 0.30))

        def last_round(h, t):
            """The ring and little finger out round the cigar to the lid, and back into the hold after it: one easy swing each way."""
            for a, b, c0, c1 in ((T_OUT, T_SHUT0 - 0.07, curls, r_home.curls), (T_SHUT + 0.05, T_LOOK, r_home.curls, curls)):
                if a < t < b:
                    u = (t - a) / (b - a)
                    w, e = math.sin(math.pi * u) ** 2, ease(u)
                    return with_(h, curls={**h.curls, **{d: tuple(x + (y - x) * e + (m - (x + y) / 2) * w for x, y, m in zip(c0[d], c1[d], opening[d])) for d in (4, 5)}})
            return h

        def freed(t):
            """... and the box after it, relieved of the pull."""
            return up_cam * 0.0045 * ease((t - T_PULL - 0.02) / 0.22) * (1.0 - ease((t - T_PULL - 0.26) / 0.40))

        def fingers_to(h, other, u):           # (the fingers change holds all the way round it: in one step the thumb swung 110 deg in 0.1 s)
            f = sc.slerp_hand(h, other, u)
            return with_(h, curls=f.curls, spreads=f.spreads, thumb_y=f.thumb_y)
        mid = lambda a, b, u, **kw: with_(sc.slerp_hand(a, b, u), pos=a.pos + (b.pos - a.pos) * u, **kw)
        keys = [key(0.0, self.entry_r), key(0.62, mid(self.entry_r, r_near, 0.62, move=tuple(np.array([0.035, -0.010, 0.0]) + out_ * arc)), "pass"), key(0.84, r_near, "pass"), key(T_LID - 0.05, r_before), key(T_LIFT - 0.03, r_lid)]
        keys += [key(T_LIFT, r_lid)] + [key(float(t), lid_hand(lid_open(t)), "pass") for t in np.arange(T_LIFT + STEP, T_LETGO + 1e-6, STEP)]
        keys += [key(T_LETGO + 0.12, r_off, "pass"), key(T_OVER, r_over)]
        # (the turn changes its way as the hand lets go: rounded off, it was a jerk of every fingertip there)
        so_far, ts = Track(keys, flow=True), [T_LETGO + 0.02 * i for i in range(-5, 11)]
        rounded = [so_far.at(t) for t in ts]
        for _ in range(6):
            rounded = rounded[:1] + [mid(b, mid(a, c, 0.5), 0.5) for a, b, c in zip(rounded, rounded[1:], rounded[2:])] + rounded[-1:]
        keys = [k for k in keys if not ts[0] - 0.01 < k[0] < ts[-1] + 0.01] + [key(t, h, "pass") for t, h in zip(ts, rounded)]
        keys += [*onto, key(T_GRAB, r_onto), key(T_PULL, r_onto), *closing, key(T_OUT, r_out, "pass"), key((T_OUT + T_REACH) / 2, with_(mid(r_out, r_reach, 0.5), curls={d: opening[d] for d in (4, 5)}), "pass"),
                 key(T_REACH, r_reach, "pass"), key(T_SHUT0 - 0.09, r_behind, "pass"), key(T_SHUT0, on_shut(LID_OPEN)),
                 *[key(float(t), on_shut(lid_shut(t)), "pass") for t in np.arange(T_SHUT0 + STEP, T_SHUT - 0.5 * STEP, STEP)], key(T_SHUT, r_home), key(T_SHUT + 0.05, r_home),
                 key(T_SHUT + 0.20, r_leave, "pass"), key((T_SHUT + 0.20 + T_LOOK) / 2, with_(mid(r_leave, r_look, 0.5), curls={d: opening[d] for d in (4, 5)}), "pass"), key(T_LOOK, r_look), key(T_LOOK + 0.16, with_(r_look, move=(0.0, 0.002, 0.0))),
                 key(T_BITE - 0.10, self.near_lips(r_mouth, 0.02), "pass"), key(T_BITE, r_mouth), key(T_CUT, r_bite), key(T_TEETH, r_mouth),
                 key(T_TEETH + 0.14, r_open), key(T_TEETH + 0.31, fingers_to(r_aside, s_aside, 0.25), "pass"), key(T_HELD - 0.34, fingers_to(s_aside, r_aside, 0.15), "pass"), key(T_HELD - 0.23, s_back, "pass"), key(T_HELD - 0.10, s_open), key(T_HELD, r_take),
                 key(T_HELD + 0.04, r_take), key(T_BITTEN, r_pull, "pass"),
                 key(T_TOAST, r_toast), key(T_LIFTS, r_toast), key(T_LIPS - 0.18, self.near_lips(r_light, 0.014), "pass"), key(T_LIPS, r_light)]
        for a, b in PUFFS:
            keys += [key(a, r_light), key((a + b) / 2, with_(r_puff, move=(0, 0.0006, 0))), key(b, r_light)]
        keys += [key(T_LET, r_light), key(T_LET + 0.14, l_open), key(T_LET + 0.30, l_back, "pass"), key(T_TAKE - 0.44, s_aside, "pass"), key(T_TAKE - 0.28, s_back, "pass"), key(T_TAKE - 0.12, s_open),
                 key(T_TAKE, r_take), key(T_TAKE + 0.06, r_take), key(T_TAKE + 0.28, self.near_lips(r_take, 0.03), "pass"),
                 key(T_BLOW0, r_blow), key(T_BLOW, r_blow), key(T_BLOWN, with_(r_blow, move=(0.0, 0.002, 0.002))),
                 key(T_BLOWN + 0.35, with_(turned(r_blow, twist=6.0), move=(0.004, 0.0, 0.006))), key(T_REST, rest), key(LENGTH, rest)]
        right = Track(keys, flow=True)

        # --- the left hand: the box, then the lighter
        T, L = at_toast, at_lips
        self.light_report = {"left wrist at the lips": [float(x) for x in self.wrist("L", L(lit))], "over the toast": [float(x) for x in self.wrist("L", T(lit))],
                             "lips": self.lips_choice, "toast": self.toast_choice}
        fist = {d: lit.curls[d] for d in (2, 3, 4, 5)}
        carry = {**fist, 1: th["ready"].curls[1]}
        letgo = {**fist, 1: th["off"].curls[1]}
        swap = with_(self.entry_l, curls=carry, thumb_y=th["ready"].thumb_y)
        swap.spreads = dict(lit.spreads)
        l_low = with_(T(th["ready"]), move=(-0.05, -0.15, -0.02))
        l_off = with_(L(th["off"]), move=(-0.045, -0.015, 0.02))              # (left and forward first, out from under the other hand)
        l_away = with_(L(th["off"]), move=(-0.10, -0.10, 0.01))
        l_stow = self.comfortable("L", self.rest_l.pos + np.array([0.01, 0.02, 0.03]), letgo)
        l_stow.thumb_y = th["off"].thumb_y
        stowed = T_FLAME_OUT + 0.95
        lkeys = [key(0.0, l_in), key(T_BOX, l_box), key(T_LIFT, with_(l_box, move=(0.0, 0.002, 0.0))), key(T_LETGO, with_(l_box, move=(0.0, -0.003, 0.0))),
                 key(T_OPEN, l_box), key(T_OUT - 0.06, l_box), key(T_SHUT0 - 0.04, l_shut), key(T_SHUT + 0.12, l_shut), key(T_STOWED + 0.12, l_gone),
                 key(T_TOAST - 1.09, swap), key(T_TOAST - 0.45, l_low, "pass"), key(T_STRIKE - 0.18, T(th["ready"]))]
        lkeys += [key(T_STRIKE + dt, T(h), *k) for dt, h, *k in th["roll"](True)]
        lkeys += [key(T_GLOW, T(th["light"])), key(T_LIFTS + 0.05, T(th["light"])), key(T_LIPS + 0.05, L(th["light"])), key(PUFFS[0][0] + 0.2, L(th["lift"])),
                  key(T_FLAME_OUT - 0.10, L(th["hold"])), key(T_FLAME_OUT, L(th["off"])), key(T_FLAME_OUT + 0.20, l_off, "pass"), key(T_FLAME_OUT + 0.45, l_away),
                  key(stowed, l_stow), key(stowed + 0.5, self.rest_l), key(LENGTH, self.rest_l)]
        left = Track(lkeys, flow=True)

        self.end_roll = roll_smoke
        tl = tlm.Timeline()
        tl.pgrip = BOXES[self.box][0]
        tl.keys("Pack", "vis", [(0.0, 1.0), (T_STOWED + 0.14, 0.0)])
        tl.keys("PackLid", "rx", [(T_LIFT + (T_OPEN - T_LIFT) * u, lid_open(T_LIFT + (T_OPEN - T_LIFT) * u)) for u in np.linspace(0, 1, 13)]
                + [(T_SHUT0 + (T_SHUT - T_SHUT0) * u, lid_shut(T_SHUT0 + (T_SHUT - T_SHUT0) * u)) for u in np.linspace(0, 1, 9)], flows=True)
        tl.keys("Cig", "out", [(0.0, 0.0), (T_PULL, 1.0)])
        self.timelines = getattr(self, "timelines", {})
        name = "smoker_cigar_start" + SUFFIX[self.box] + ("_low" if low else "")
        self.timelines[name] = tl
        self.slots = {**getattr(self, "slots", {}), name: slot}

        def frame(t):
            quiet = plateau(t, T_STRIKE + 0.1, T_FLAME_OUT)
            hands = {"R": with_(self.roll_hand(last_round(right.at(t), t), twist.at(t), by), move=circle(t) + life(t + 0.7, LENGTH + 1.4, 0.0012) * quiet + press(t)),
                     "L": with_(left.at(t), move=press(t) + freed(t) + life(t, LENGTH, 0.0012) * plateau(t, T_STRIKE, T_FLAME_OUT))}
            if t < T_PULL - 1e-6:
                # (in the box hand's frame: "pose" is for a cigar alone in the lips, build.py's SmokerLips)
                props = {"cigarette": ("hand", "L", choreo.relative(*self.palm(hands["L"]), *cigar_in_box(self.box_pose(hands["L"]))))}
            elif T_TEETH <= t < T_HELD - 1e-6 or T_LET <= t < T_TAKE - 1e-6:
                props = {"cigarette": ("pose",) + in_teeth(t)}
            else:
                props = {"cigarette": ("hand", "R", cigar_grip(t))}
            props["lighter"] = ("hand", "L", self.light_grip)
            return hands, props, {"cigarette": True, "lighter": T_TOAST - 1.09 <= t < stowed, "flame": T_FLAME <= t < T_FLAME_OUT, "ember": t >= T_EMBER}, 0.0

        events = [(0.0, "SmokerTimeline", tl.spec()), (0.10, "SmokerPackSound", "", 0), (T_LIFT, "SmokerPackSound", "", 1), (T_OPEN, "SmokerPackSound", "", 7), (T_PULL, "SmokerPackSound", "", 2), (T_SHUT - 0.02, "SmokerPackSound", "", 3),
                  (T_SHUT + 0.15, "SmokerPackSound", "", 4), (T_CUT, "SmokerCut"), (T_TAKEN, "SmokerCigarSound", "", 1), (T_TAKEN + 0.24, "SmokerCigarSound", "", 0), (T_FLAME + 0.5, "SmokerCigarSound", "", 2),
                  (T_TAKE + 0.08, "SmokerCigarSound", "", 1), (T_STRIKE, "SmokerLighterClick"), (T_BLOW, "SmokerBlow", "", 1), (T_BLOWN, "SmokerBlow", "", 0)]
        for i, (a, b) in enumerate(PUFFS):
            events += [(a, "SmokerDraw", "", 1), (b, "SmokerDraw", "", 0), (b + 0.10, "SmokerPuff", "", 1 if i < 2 else 2)]
        self.held_roll = held_roll
        # (what cigar_tools.relit needs to play another lighter in it)
        self.lit = {**getattr(self, "lit", {}), name: types.SimpleNamespace(
            frame=frame, tl=tl, events=events, lkeys=lkeys, r_toast=r_toast, r_light=r_light, r_look=r_look, held=held, foot=foot, tip_lips=tip_lips, by=by,
            head=rig.to_cam(self.mouth(0.0, LIP_DIR)[0]), sway=lambda t: press(t) + freed(t) + life(t, LENGTH, 0.0012) * plateau(t, T_STRIKE, T_FLAME_OUT))}
        return (LENGTH, frame, events, None, None), self.golden(name, tl, frame, events, r_look, held)

    def golden(self, name, tl, frame, events, look, held):
        """The light-up with the golden cigar's own moment in it: drawn slowly under the nose from foot to head, held up high and turned in the
        fingers so the gold catches the light, looked at once more. The left hand goes on putting the box away meanwhile."""
        self.picking(True)                      # (still in the hold it left the box with, and its fingers' own way of rolling it)
        by = self.roller()
        half = self.P["Length"] / 2
        nose = self.shown([((x - half, y, z), (-0.985, 0.03, t)) for x in (-0.012, 0.0) for y in (-0.052, -0.045) for z in (0.125, 0.14) for t in (0.0, 0.17)], look, 0.3)[1]
        under = [with_(nose, move=(dx, 0.0, 0.0)) for dx in (0.030, -0.036)]
        high = self.shown([((x, y, z), d) for x in (-0.05, -0.02, 0.01) for y in (0.012, 0.028) for z in (0.29, 0.32) for d in
                           ((-0.93, 0.25, 0.25), (-0.95, 0.15, 0.05), (-0.86, 0.35, 0.35), (-0.90, 0.30, -0.10), (-0.92, 0.12, 0.38))], look, 0.25)[1]
        near = with_(look, move=(-0.006, 0.006, -0.040))
        self.picking(False)
        self.golden_report = {n: (round(self.wrist_bend("R", h)), [round(float(x)) for x in self.wrist("R", h)]) for n, h in (("nose", nose), ("high", high), ("near", near))}
        right = Track([key(0.0, look), key(0.45, near), key(0.80, near), key(1.45, under[0]), key(1.60, under[0]), key(2.70, under[1]), key(2.85, under[1]),
                       key(3.60, high), key(4.80, with_(high, move=(0.004, 0.003, 0.0))), key(GOLD, look)])
        turn = Curve((0.0, 0.0), (3.45, 0.0), (3.85, ROLL), (4.45, -ROLL), (4.90, 0.6 * ROLL), (GOLD - 0.1, 0.0))

        def later(t):
            return t if t <= GOLD_L else t + GOLD

        def base(t, at):                        # the ordinary light-up's time, held at `at` for as long as the moment takes
            return t if t < at else at if t < at + GOLD else t - GOLD

        def shown(t):
            hands, props, flags, x = frame(base(t, GOLD_R))
            left, props_l, flags_l, _ = frame(base(t, GOLD_L))
            hands, props = {**hands, "L": left["L"]}, {**props, "lighter": props_l["lighter"]}
            if GOLD_R <= t < GOLD_R + GOLD:
                u = t - GOLD_R
                hands["R"] = self.roll_hand(right.at(u), turn.at(u), by)
                props["cigarette"] = ("hand", "R", (held[0], rigfk.qmul(held[1], about_z(turn.at(u)))))
            return hands, props, {**flags, "lighter": flags_l["lighter"]}, x
        gt = tlm.Timeline()
        gt.pgrip = tl.pgrip
        for (part, what), ks in tl.channels.items():
            gt.keys(part, what, [(later(t), v) for t, v in ks], (part, what) in tl.flows)
        self.timelines[name + "_gold"] = gt
        self.slots[name + "_gold"] = self.slots[name]
        return LENGTH + GOLD, shown, [(0.0, "SmokerTimeline", gt.spec())] + [(later(e[0]), *e[1:]) for e in events if e[1] != "SmokerTimeline"], None, None

    def take(self, l_box, slot):
        """(cost, right hand, how far off level the pinch is): the pinch on the cigar in its slot, the box in l_box."""
        grip, curls, spreads, ty = self.hold()
        box = self.box_pose(l_box)
        down = nrm(-rigfk.qrot(box[1], np.array([0.0, 1.0, 0.0])))
        slot_rot = rigfk.qmul(box[1], about_z(self.B["rolls"][slot]))
        base = box[0] + rigfk.qrot(box[1], np.array(self.B["slots"][slot], float))
        best = None
        for roll in range(0, 360, 5):
            rot = rigfk.qmul(slot_rot, about_z(roll))
            palm = self.palm_from_prop(base - down * (GRAB_HIGH + (GRAB_LOW if slot < self.B["columns"] < len(self.B["slots"]) else 0.0)), rot, grip)
            level = abs(float(rigfk.qrot(rot, np.array([0.0, 1.0, 0.0])) @ down))   # 0: the pads left and right of it (index over -> thumb, the grip's y)
            if level > 0.35:
                continue
            for hint in ((0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.3, -0.95, 0.0), (0.9, -0.3, -0.3)):
                h = self.hand_from_palm("R", *palm, curls, spreads, ty, hint)
                fl, dv, tw = self.wrist("R", h)
                c = (self.cost("R", h) + 60.0 * level + 0.6 * self.wrist_bend("R", h) + max(0.0, abs(self.elbow_out(h)) - 35.0) + 1.5 * max(0.0, abs(dv) - 20)
                     + max(0.0, abs(fl) - 45))
                if best is not None and c >= best[0]:
                    continue
                # all but the pinching ends stay up off the cigars and the box
                pts = [(self.rig.to_root(p) - base) @ -down for p in self.hand_points_cam("R", h)]
                c += 2500.0 * max(0.0, 0.018 - float(min(pts[:6] + pts[9:14] + pts[25:])))
                if best is None or c < best[0]:
                    best = (c, h, level)
        return best

    def opened_off(self, h):
        """The smoking hold h let go: finger, thumb and middle finger off the cigar."""
        curls = self.hold()[1]
        return with_(h, curls={1: (curls[1][0] - 24, curls[1][1], curls[1][2]), 2: (curls[2][0] - 26, curls[2][1] - 22, curls[2][2] - 14),
                               3: (curls[3][0] + 8, curls[3][1] + 24, curls[3][2] + 14)})

    def grip_rest(self, g):
        return with_(super().grip_rest(g), move=REST_UP)

    def off_axis(self, h, pos, rot):
        """How far (m) inside a cigar at (pos, rot) the flesh round each of the right hand's points is (below 0: clear of it)."""
        q = np.array([self.rig.to_root(p) for p in self.hand_points_cam("R", h)]) - pos
        axis = rigfk.qrot(rot, np.array([0.0, 0.0, 1.0]))
        z = q @ axis
        near = np.clip(z, 0.0, self.P["Length"])
        return self.P["Radius"] + 0.0105 - np.linalg.norm(q - np.outer(near, axis), axis=1)

    def off_lips(self, h, pos, rot):
        """(opened, backed off, beside it with the fingers at ease): the smoking hold h leaving a cigar in the lips at (pos, rot)."""
        beside = with_(h, move=OFF_LIPS, curls=sc.lerp_curls(self.opened_off(h).curls, RELAXED_R, 0.7))
        opened, back, self.off_report = self.let_go(h, beside, pos, rot)
        return opened, back, beside

    def let_go(self, h, to, pos, rot):
        """(opened, backed off, report): finger, thumb and middle finger each opened the way that leaves the cigar at (pos, rot) alone, then the hand
        off it by the way that touches nothing, on toward the pose to."""
        curls, out = dict(h.curls), {}
        for d in (1, 2, 3):
            c0, i, best = np.array(curls[d], float), 1 + 8 * (d - 1) + 2, None
            for step in itertools.product((-32, -16, 0, 16, 32), (-32, -16, 0, 16, 32), (-12, 0, 12)):
                c1 = c0 + step
                if c1[1] < -20 or c1[2] < -20 or c1[0] < -35:
                    continue
                gone = [self.off_axis(with_(h, curls={**curls, d: tuple(c0 + (c1 - c0) * u)}), pos, rot)[i:i + 6].max() for u in (0.35, 0.7, 1.0)]
                c = 3000 * (max(0.0, gone[0] - 0.002) + max(0.0, gone[1] + 0.002)) + 2000 * max(0.0, gone[2] + 0.009) + 0.05 * float(np.abs(step).sum())
                if best is None or c < best[0]:
                    best = (c, tuple(float(x) for x in c1))
            out[d] = best
        opened = with_(h, curls={**curls, **{d: b[1] for d, b in out.items()}})
        best = None
        for v in itertools.product((-1, 0, 1), repeat=3):
            if not any(v):
                continue
            for far in (0.045, 0.07):
                move = nrm(np.array(v, float)) * far
                back = with_(opened, move=tuple(move))
                way = [with_(opened, move=tuple(move * u)) for u in (0.25, 0.5, 0.75, 1.0)] + [
                    with_(sc.slerp_hand(back, to, u), pos=back.pos + (to.pos - back.pos) * u, curls=sc.lerp_curls(back.curls, to.curls, u)) for u in (0.25, 0.5, 0.75)]
                c = 2000 * sum(max(0.0, self.off_axis(w, pos, rot).max() + 0.002) for w in way) + 900 * max(0.0, -float(move[2])) + 300 * max(0.0, float(move[1])) + 60 * float(np.linalg.norm(to.pos - back.pos)) + 0.1 * self.cost("R", back)
                if best is None or c < best[0]:
                    best = (c, back, v, far)
        return opened, best[1], {"open": {d: (round(b[0], 1), b[1]) for d, b in out.items()}, "back": (round(best[0], 1), best[2], best[3])}

    # the ball of each fingertip: its middle, this share of the last joint's bone along it, and its radius (m); measured on the three gloves
    # (hand_points_cam's last points reach up to 8 mm past the thumb's real end)
    BALL, BALL_R = {1: 0.51, 2: 0.70, 3: 0.58}, 0.0100

    def pinch(self, h, lying, low=False):
        """(on it, open round it): the hand h moved a little, thumb on one side and index and middle finger on the other, their ends in the grooves
        between the cigar lying in the box and its neighbours."""
        pos, rot = lying
        q = self.box_pose_rot
        x, y, z = (rigfk.qrot(q, np.array(v)) for v in ((1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0)))
        base = pos + rigfk.qrot(rot, preview.cig_local(rot, (0.0, 0.0, 0.0)))
        R, half = self.P["Radius"], abs(self.B["slots"][0][0] - self.B["slots"][1][0]) / 2
        deep = math.sqrt((R + self.BALL_R) ** 2 - half ** 2) - 0.0012
        joint = {d: 1 + 8 * (d - 1) + 5 for d in (1, 2, 3)}
        h = with_(h, hint=np.array(PICK_ELBOW))
        place, behind = (0.062, 0.018) if low else (0.052, 0.030)               # the forefinger along the cigar, the thumb this far behind it (low: off the front wall)
        easy, easy_by = (np.array([k[d] for d in range(1, 6)], float).ravel() for k in (EASY, EASY_BY))
        rim = self.B["hinge"][1] - self.B["slots"][0][1] if low else None       # (from the cigar lying there, in the bottom layer)
        side = self.B["inner"][0] / 2
        front = (self.P["Length"] - self.B["inner"][1]) / 2                     # (the wall at its mouth end, along it from there)
        across = self.B["slots"][(self.B["columns"] - 1) // 2][0]
        broad = side > 0.08                                                     # (a hand's heel is still over a wide box: over its front wall, too)
        thumb_side = 1.0 if (self.palm(h)[0] - base) @ x > 0 else -1.0
        wide = {1: thumb_side, 2: -thumb_side, 3: -thumb_side}

        def pose(v):
            f, p = (rodrigues(rodrigues(rodrigues(np.asarray(k, float), (1, 0, 0), v[3]), (0, 1, 0), v[4]), (0, 0, 1), v[5]) for k in (h.fingers, h.palmar))
            return with_(h, pos=np.asarray(h.pos) + v[:3], fingers=f, palmar=p, curls={d: tuple(v[3 + 3 * d:6 + 3 * d]) for d in range(1, 6)})

        def solve(v0, out, up, free, rounds=30):
            keep = np.array([0.03] * 3 + [45.0] * 3 + [60.0] * 15)
            low = np.array([-0.12] * 3 + [-75.0] * 3 + [-35.0, -25.0, -15.0, -20.0, 0.0, 0.0, -20.0, 0.0, 0.0] + [0.0, 5.0, 3.0] * 2)
            high = np.array([0.12] * 3 + [75.0] * 3 + [70.0, 60.0, 70.0, 88.0, 100.0, 70.0, 88.0, 100.0, 70.0] + [80.0, 85.0, 50.0] * 2)

            def miss(v):
                k = np.array([self.rig.to_root(p) for p in self.hand_points_cam("R", pose(v))]) - base
                k = np.stack([k @ x, k @ y, k @ z], axis=1)
                e, ball = [], {d: k[i] + (k[i + 2] - k[i]) * self.BALL[d] for d, i in joint.items()}
                for d, i in joint.items():
                    e += [(ball[d][0] - wide[d] * (half + out)) * 1000, (ball[d][1] - deep - up) * 1000]
                    e += [max(0.0, 0.007 - (k[i, 1] - ball[d][1])) * 300]                               # (down on it with their ends)
                e += [(ball[2][2] - place) * 250, (ball[3][2] - ball[2][2] - 0.020) * 700, (ball[1][2] - ball[2][2] + behind) * 200]
                fl, dv, tw = self.wrist("R", pose(v))
                e += [max(0.0, abs(fl) - 40) * 0.15, max(0.0, abs(dv) - 20) * 0.2, max(0.0, abs(tw) - 75) * 0.1]
                e += [max(0.0, self.drawn_bend(pose(v)) - 12.0) * 0.12, max(0.0, abs(self.elbow_out(pose(v))) - 50.0) * 0.06]
                e += list((v[6:] - easy) / easy_by * 1.2)
                e += [max(0.0, float(pose(v).palmar[0]) + 0.6) * 9.0]                                     # (its thumb side to the eye: the pinch is seen, not the back of a hand)
                rest = np.r_[k[:7, 1], k[9:14, 1], k[17:22, 1], k[25:, 1]]
                e += list(np.maximum(R + 0.016 - rest, 0.0) * 500)                                      # everything else stays up off the cigars
                if rim is not None:                                                                     # over the box's side, not through it
                    e += list(np.maximum(rim + EDGE - k[:, 1], 0.0) * np.clip((k[:, 0] - side) / 0.010 + 1.0, 0.0, 1.0) * 1500)
                    # ... nor through its front, where the hand is still over the box
                    if broad:
                        e += list(np.maximum(rim + EDGE + 0.003 - k[:, 1], 0.0) * np.clip((front - k[:, 2]) / 0.015 + 1.0, 0.0, 1.0) * (np.abs(k[:, 0] + across) < side) * 700)
                e += list((v - v0) / keep * free)
                return np.array(e)
            v = np.array(v0, float)
            step = np.array([1e-4] * 3 + [0.2] * 18)
            for _ in range(rounds):
                e = miss(v)
                J = np.array([(miss(v + np.eye(21)[k] * step[k]) - e) for k in range(21)]).T              # (in steps: every column alike in size)
                d = -np.linalg.solve(J.T @ J + 1e-3 * np.diag(np.diag(J.T @ J) + 1e-9), J.T @ e) * step
                v = np.clip(v + np.clip(d, -60 * step, 60 * step), low, high)
            return v, miss(v)
        # (from more than one way of holding it: the easiest)
        v0 = np.r_[np.zeros(6), easy]
        starts = [v0 + np.r_[np.zeros(3), t, np.zeros(15)] for t in np.array([(0, 0, 0), (0, 25.0, 0), (0, -25.0, 0), (0, 0, 25.0), (0, 0, -25.0)])]
        on, e = min((solve(v, 0.0, 0.0, 0.3) for v in starts), key=lambda r: float((r[1] ** 2).sum()))
        self.pinch_miss = round(float((e[:9] ** 2).sum()), 1)
        off, _ = solve(on, *((0.005, 0.007) if low and broad else (0.011, 0.004)), 1.5)      # (tilted so, opened wide they are in the next ones)
        h_on = pose(on)
        self.pinch_report = {"ends off by mm": [round(float(a), 1) for a in e[:9]], "moved": np.round(on, 3).tolist(), "wrist": [round(float(a)) for a in self.wrist("R", h_on)],
                             "bend": round(self.wrist_bend("R", h_on))}
        return h_on, pose(np.r_[on[:6], off[6:]])

    def round_it(self, h, curls, grip, last, on=False):
        """curls with thumb, index and middle finger moved the least that keeps their flesh out of a cigar held at grip, from where they were (last); on: and on it."""
        pp, pr = self.palm(h)
        at, axis = pp + rigfk.qrot(pr, np.asarray(grip[0], float)), rigfk.qrot(rigfk.qmul(pr, grip[1]), np.array([0.0, 0.0, 1.0]))
        clear = self.P["Radius"] + np.array([0.0115, 0.0115, 0.0115, 0.0115, 0.011, 0.0095]) - (0.0025 if on else 0.0015)
        out = dict(curls)
        for d in (1, 2, 3):
            i, c0 = 1 + 8 * (d - 1) + 2, np.array(curls[d], float)

            def miss(c):
                q = np.array([self.rig.to_root(p) for p in self.hand_points_cam("R", with_(h, curls={**curls, d: tuple(c)}))[i:i + 6]]) - at
                off = np.zeros(0)
                if on:                                  # (its ball against it, in place of the bone's far end)
                    q[5] = q[3] + (q[5] - q[3]) * self.BALL[d]
                far = np.linalg.norm(q - np.outer(q @ axis, axis), axis=1)
                if on:
                    off = np.array([far[5] - self.P["Radius"] - self.BALL_R + (-0.0012 if d == 1 else 0.0012)])
                return np.concatenate([(c - c0) * 1e-5, (c - np.array(last[d])) * 2.5e-5, np.maximum(clear - far, 0.0)[:5 if on else 6], off])
            best = None
            for c in (np.array(last[d], float), c0, c0 + (-15, -15, 0), c0 + (15, -30, 0)):
                for _ in range(12):
                    e = miss(c)
                    J = np.array([miss(c + np.eye(3)[k]) - e for k in range(3)]).T
                    c = c + np.clip(-np.linalg.solve(J.T @ J + 1e-9 * np.eye(3), J.T @ e), -8.0, 8.0)
                e = float((miss(c) ** 2).sum())
                if best is None or e < best[0]:
                    best = (e, c)
            out[d] = tuple(best[1])
        return out

# the grab of the lid's front edge: thumb under it beside the clasp, index and middle finger flat on it just behind the edge
    LID_GRAB = {1: (12, 0, -5), 2: (27, 64, 40), 3: (23, 80, 28), 4: (36, 76, 34), 5: (44, 70, 32)}
    LID_WAY = (-0.572, 0.798, 0.19), (-0.674, -0.589, 0.446)           # the fingers' way and the palm's, found on the narrow box from 16 starts all round
    LID_STARTS = [(0, 0, 0), (14, 0, 0), (-14, 0, 0), (0, 14, 0), (0, -14, 0), (0, 0, 16), (0, 0, -16)]        # ... turned these about the camera's axes (deg)
    LID_STEP = 4.0                          # deg of the lid between two solved hands
    LID_FOLD = 47.0                         # deg the wrist may fold as drawn (wrist_bend) before it costs: its flex reads 0 with the hand folded back 35

    def lid_hands(self, box, hinge, l, w, after):
        """([(lid deg, hand)], deg -> hand, [open round the edge before it, letting go of it]): the front edge pinched between the thumb's ball and
        the index and middle finger's, solved every LID_STEP up to LID_HELD so all three stay on it as it turns. (The thumb alone pushed it up: Joel:
        "the hand is clearly not grabbing the lid".) after: the hand it goes on to, over the cigars; it stays as near that one's turn as the lid lets it."""
        rig, R = self.rig, self.BALL_R
        inv, thick = choreo.qinv(box[1]), self.B["size"][1] - hinge[1]
        half, high = np.array([w / 2, thick / 2, l / 2]), hinge[1]
        joint = {d: 1 + 8 * (d - 1) + 5 for d in (1, 2, 3)}
        ends = np.zeros(41, bool)
        for i in joint.values():
            ends[i:i + 3] = True
        soft = np.where(ends, 0.0, 0.0105)
        soft[0] = 0.020
        under = np.where(ends, 0.0092, soft)
        under[[i + 2 for i in joint.values()]] = 0.0                            # (past the fingers' real ends)

        def pose(h, v):
            f, p = (rodrigues(rodrigues(rodrigues(np.asarray(k, float), (1, 0, 0), v[3]), (0, 1, 0), v[4]), (0, 0, 1), v[5]) for k in (h.fingers, h.palmar))
            return with_(h, pos=np.asarray(h.pos) + v[:3], fingers=f, palmar=p, thumb_y=h.thumb_y + v[15],
                         curls={**h.curls, **{d: tuple(np.asarray(h.curls[d], float) + v[6 + 3 * k:9 + 3 * k]) for k, d in enumerate((1, 2, 3))}})

        def out_of(q, mid, half_):
            d = np.abs(q - mid) - half_
            return np.linalg.norm(np.maximum(d, 0.0), axis=1) + np.minimum(d.max(1), 0.0)

        def thumb_at(deg, off):
            """Where its ball's middle goes, in the lid's frame (y, z): against the edge from in front while the box is shut, round under it as the gap opens."""
            a = math.radians(18.0 + 68.0 * ease((deg - 2.0) / 16.0))
            r = R - 0.0008 + off
            return -math.sin(a) * r + 0.0006, -l - math.cos(a) * r + 0.006 * ease((deg - 8.0) / 14.0)

        def balls(h):
            k = np.array([rigfk.qrot(inv, rig.to_root(p) - box[0]) for p in self.hand_points_cam("R", h)])
            return k, {d: k[i] + (k[i + 2] - k[i]) * self.BALL[d] for d, i in joint.items()}

        keep = np.r_[[0.05] * 3, [30.0] * 3, [28.0] * 9, 18.0]
        step = np.r_[[1e-4] * 3, [0.2] * 13]
        lo = {1: (-40, -8, -8), 2: (-25, 4, 2), 3: (-25, 4, 2)}
        hi = {1: (45, 55, 60), 2: (88, 85, 45), 3: (88, 85, 45)}

        aim = max(0.024, w / 2 - 0.066)                                         # (on a wide box nearer its right end: an easier arm)

        def solve(h0, deg, ref, off=0.0, free=1.0, rounds=16, easy=1.0):         # (easy: how much the wrist's ease counts; 0 to find the grab itself)
            ty, tz = thumb_at(deg, off)
            go = ease((deg - LID_GRIPS) / (LID_HELD - LID_GRIPS))               # (the fingers slide off over the edge: it goes on past them)
            c0 = np.concatenate([np.asarray(h0.curls[d], float) for d in (1, 2, 3)])
            lows, highs = (np.concatenate([np.asarray(k[d], float) for d in (1, 2, 3)]) - c0 for k in (lo, hi))
            want = np.concatenate([np.asarray(ref.curls[d], float) for d in (1, 2, 3)]) - c0

            def miss(v):
                h = pose(h0, v)
                k, ball = balls(h)
                q = np.array([rot_x(p - hinge, -deg) for p in k])
                b = {d: rot_x(p - hinge, -deg) for d, p in ball.items()}
                e = [(b[1][1] - ty) * 1000, (b[1][2] - tz) * 1000, (b[1][0] - aim) * 120]
                for d, back in ((2, 0.013), (3, 0.015)):
                    e += [(b[d][1] - thick - R + 0.0008 - off - 0.007 * go) * 1000, (b[d][2] + l - back + (back + 0.015) * go) * (350 + 350 * go)]
                e += [(b[2][0] - b[1][0] + 0.004) * 260, (b[3][0] - b[2][0] - 0.021) * 260]
                e += list(np.maximum(soft - out_of(q, np.array([0.0, thick / 2, -l / 2]), half), 0.0) * 500)
                # (the box under it, its cigars too; the thumb's end over the rim once there is room)
                e += list(np.maximum(under - out_of(k, np.array([0.0, high / 2, 0.0]), np.array([w / 2, high / 2, l / 2])), 0.0) * 500)
                at = rig.to_root(h.pos)
                _, elbow, (fl, dv, tw), _ = choreo.solve_arm(rig, "R", at, choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
                fold = math.degrees(math.acos(min(1.0, float(nrm(at - elbow) @ nrm(rig.dir_to_root(h.fingers))))))
                e += [max(0.0, fold - self.LID_FOLD) * 0.2 * easy, sc._angle(h, after) * 0.02 * easy]
                e += [max(0.0, abs(fl) - 38) * 0.12, max(0.0, abs(dv) - 18) * 0.18, max(0.0, abs(tw) - 65) * 0.10, fl * 0.012, dv * 0.02]
                e += list(np.r_[v[:6], v[6:15] - want, v[15]] / keep * free)
                return np.array(e)
            v, damp = np.zeros(16), 1e-3
            e = miss(v)
            for _ in range(rounds):
                J = np.array([miss(v + np.eye(16)[k] * step[k]) - e for k in range(16)]).T
                for _ in range(4):                                              # (a step that makes it worse is taken shorter)
                    d = -np.linalg.solve(J.T @ J + damp * np.diag(np.diag(J.T @ J) + 1e-9), J.T @ e) * step
                    n = v + np.clip(d, -60 * step, 60 * step)
                    n[6:15], n[15] = np.clip(n[6:15], lows, highs), min(max(n[15], -16.0 - h0.thumb_y), 48.0 - h0.thumb_y)
                    e1 = miss(n)
                    if (e1 ** 2).sum() < (e ** 2).sum():
                        break
                    damp *= 8
                else:
                    break
                moved, v, e, damp = np.abs((n - v) / step).max(), n, e1, max(damp / 4, 1e-4)
                if moved < 1.5:
                    break
            return float((e[:-16] ** 2).sum()), pose(h0, v)

        starts = []
        for yaw, pitch, roll in self.LID_STARTS:
            f, down = (rodrigues(rodrigues(rodrigues(np.array(k), (1, 0, 0), pitch), (0, 1, 0), yaw), (0, 0, 1), roll) for k in self.LID_WAY)
            h = Hand(np.zeros(3), f, down, self.HINTS[0], {**self.LID_GRAB, **({4: (14, 50, 22), 5: (18, 48, 20)} if w > 0.16 else {})}, {}, 27.0)      # (a wide lid is under the last two as well)
            _, ball = balls(h)
            at = np.array([0.018, high + 0.004, -l / 2])
            in_cam = lambda p: rig.to_cam(box[0] + rigfk.qrot(box[1], p))
            h = with_(h, move=tuple(in_cam(at) - in_cam((ball[1] + ball[2]) / 2)))
            starts.append((*solve(h, 28.0, h, free=0.35, rounds=6, easy=0.0), (yaw, pitch, roll)))
        starts.sort(key=lambda s: s[0])
        degs = np.unique(np.r_[0.0, 2.0, np.arange(4.0, LID_HELD, self.LID_STEP), LID_HELD, LID_HELD + 4.0, LID_HELD + 8.0])      # (two past it: smooth right up to it)
        mid = int(np.argmin(np.abs(degs - 28.0)))

        between = lambda a, b, u: with_(sc.slerp_hand(a, b, u), pos=a.pos + (b.pos - a.pos) * u, curls=sc.lerp_curls(a.curls, b.curls, u), thumb_y=a.thumb_y + (b.thumb_y - a.thumb_y) * u)
        evened = lambda hs: [hs[0]] + [between(a, b, (d - p) / (n - p)) for a, b, p, d, n in zip(hs, hs[2:], degs, degs[1:], degs[2:])] + [hs[-1]]

        def along(first):
            """(what they cost at each of degs, the hands) all the way from that hand at 28 deg."""
            got = {}
            for way in (range(mid, len(degs)), range(mid - 1, -1, -1)):
                h = first
                for i in way:
                    h = got[i] = solve(h, float(degs[i]), first, free=0.8, rounds=14)[1]
            hs = [got[i] for i in range(len(degs))]
            for free in (6.0, 6.0, 6.0, 5.0, 4.0):                              # (each halfway between its neighbours as far as the lid lets it)
                hs = [solve(h, float(d), h, free=free, rounds=4)[1] for h, d in zip(evened(hs), degs)]
            for _ in range(6):
                hs = [between(a, b, 0.5) for a, b in zip(hs, evened(hs))]
            return [solve(h, float(d), h, rounds=0)[0] for h, d in zip(hs, degs)], hs
        # (judged by the whole way, its quickest turn and the one left to make: the best hand at 28 deg may run out of wrist further up. The wide box's was folded back
        # 83 deg as it let go, and whipped round over the cigars. Joel: "the right wrist does a really quick bend of the wrist while opening")
        costs, hs, start = min(((*along(solve(h, 28.0, h, free=0.2, easy=0.0)[1]), k) for _, h, k in starts[:4]),
                               key=lambda s: sum(s[0]) + sc._angle(s[1][-3], after) + 10 * max(map(sc._angle, s[1], s[1][1:])))
        opened = [solve(hs[i], float(degs[i]), hs[i], off=by, free=3.0, rounds=10)[1] for i, by in ((0, 0.013), (-3, 0.010))]

        def at(deg):
            i = min(int(np.searchsorted(degs, deg, side="right")) - 1, len(degs) - 2)
            u = (deg - degs[i]) / (degs[i + 1] - degs[i])
            a, b = hs[max(i, 0)], hs[max(i, 0) + 1]
            return between(a, b, min(max(u, 0.0), 1.0))
        self.lid_choice = (round(sum(costs), 1), start, [round(c, 1) for c in costs], [[int(x) for x in self.wrist("R", h)] for h in hs[::4]])
        return [(float(d), h) for d, h in zip(degs, hs)], at, opened

    # the ring finger's and the little finger's curls as they reach over the lid, the cigar still held by the others
    REACHING = [((a, b, 0.65 * b), (a + 5, b + 4, 0.65 * b + 2)) for a in (-5, 10, 25, 40, 55) for b in (12, 30, 48)]

    def last_two(self, curls):
        """How far (m) the ring and little finger with these curls are inside the cigar the others hold (below 0: clear of it)."""
        grip, _, spreads, ty = self.hold()
        h = Hand(np.zeros(3), np.array([0.0, 0.0, 1.0]), np.array([0.0, -1.0, 0.0]), (0, -1, 0), curls, dict(spreads), ty)
        pp, pr = self.palm(h)
        axis = rigfk.qrot(pr, rigfk.qrot(np.asarray(grip[1], float), np.array([0.0, 0.0, 1.0])))
        q = np.array([self.rig.to_root(p) for p in self.hand_points_cam("R", h, 0.25)])[-28:] - pp - rigfk.qrot(pr, np.asarray(grip[0], float))
        z = np.clip(q @ axis, -self.P["GripZ"], self.P["Length"] - self.P["GripZ"])
        return float((self.P["Radius"] + 0.0095 - np.linalg.norm(q - np.outer(z, axis), axis=1)).max())

    def round_to(self, a, b):
        """The curls halfway from a to b that take the ring and little finger round the cigar, not through it."""
        way = lambda c, d: max(self.last_two(sc.lerp_curls(c, d, u)) for u in np.linspace(0.0, 1.0, 7))
        best = None
        for k in itertools.product((-20, -5, 10, 25, 50, 75), (0, 30, 60, 75, 90)):
            mid = {**b, 4: (k[0], k[1], 0.6 * k[1]), 5: (k[0] + 4, k[1] + 4, 0.6 * k[1])}
            c = 2000 * max(0.0, max(way(a, mid), way(mid, b)) + 0.011) + 0.02 * sum(abs(2 * m - x - y) for m, x, y in zip(mid[4], a[4], b[4]))
            if best is None or c < best[0]:
                best = (c, mid)
        return best[1]

    def shut_hands(self, box, hinge, l, w):
        """deg -> the right hand, the cigar in it, with its ring finger's end on the outside of the lid near its front edge: the hand keeps its turn
        and only travels with the lid as it pushes it shut. The easiest arm that keeps hand and cigar out of the box and its lid."""
        rig, (grip, curls0, spreads, ty) = self.rig, self.hold()
        thick, off = self.B["size"][1] - hinge[1], 0.0098
        degs = (LID_OPEN, 80.0, 55.0, 28.0, 0.0)
        Rb, turn = preview.q2m(box[1]), {d: np.array([rot_x(e, d) for e in np.eye(3)]).T for d in degs}
        ways = []
        for yaw in range(-120, 61, 20):
            for pitch in range(-80, 61, 20):
                rolled = lambda v: rodrigues(rodrigues(np.array(v, float), (1, 0, 0), -pitch), (0, 1, 0), yaw)
                f = rolled((0, 0, 1))
                ways += [preview.q2m(choreo.palm_rotation(rig, f, rodrigues(rolled((0, -1, 0)), f, roll))) for roll in range(0, 360, 20)]
        ways = np.einsum("ji,njk->nik", Rb, np.array(ways))                      # palm's frame -> box's

        def deep(v, deg, m):
            """How deep (m) points come into the box or its lid, m of flesh round them."""
            q = (v - hinge) @ turn[deg]
            body = np.minimum.reduce([w / 2 - np.abs(v[..., 0]), l / 2 - np.abs(v[..., 2]), hinge[1] - v[..., 1], v[..., 1]])
            lid = np.minimum.reduce([w / 2 - np.abs(q[..., 0]), q[..., 2] + l, -q[..., 2], q[..., 1], thick - q[..., 1]])
            return np.maximum(np.maximum(body, lid) + m, 0.0)
        picks = []
        clear = sorted((max(0.0, self.last_two({**curls0, 4: c4, 5: c5}) - 0.0005), k) for k, (c4, c5) in enumerate(self.REACHING))
        for inside, k in clear[:5]:
            c4, c5 = self.REACHING[k]
            curls = {**curls0, 4: c4, 5: c5}
            h0 = Hand(np.zeros(3), np.array([0.0, 0.0, 1.0]), np.array([0.0, -1.0, 0.0]), (0, -1, 0), curls, dict(spreads), ty)
            pp, pr = self.palm(h0)
            pts = np.array([rigfk.qrot(choreo.qinv(pr), rig.to_root(q) - pp) for q in self.hand_points_cam("R", h0)])
            i = 1 + 8 * 3 + 5
            ball = pts[i] + (pts[i + 2] - pts[i]) * 0.7
            along = np.linspace(0, self.P["Length"], 14) - self.P["GripZ"]
            cig = np.asarray(grip[0]) + along[:, None] * rigfk.qrot(np.asarray(grip[1], float), np.array([0.0, 0.0, 1.0]))
            for x in (0.25 * w, 0.38 * w, 0.46 * w):
                for z in (0.92, 0.75):
                    c = np.full(len(ways), 20000.0 * inside)
                    for deg in degs:
                        at = hinge + turn[deg] @ np.array([x, thick + off, -l * z])
                        hand, cigar = (np.einsum("nij,mj->nmi", ways, p - ball) + at for p in (pts, cig))
                        c += 300 * (np.maximum(deep(hand, deg, 0.0090) - 0.0005, 0).sum(1) + deep(cigar, deg, self.P["Radius"] + 0.004).sum(1) + np.maximum(-hand[..., 1], 0).sum(1))
                    picks += [(c[n], n, k, x, z, curls, ball) for n in np.argsort(c)[:60]]

        def hand(p, deg, hint):
            _, n, _, x, z, curls, ball = p
            r = Rb @ ways[n]
            at = hinge + rot_x(np.array([x, thick + off, -l * z]), deg)
            return self.hand_from_palm("R", box[0] + Rb @ at - r @ ball, choreo.q_from_m(r), curls, spreads, ty, hint)

        middle = nrm(rig.to_cam(box[0] + Rb @ (hinge + np.array([0.0, 0.0, -l / 2]))))

        def in_view(h):
            """What it hides: the hand and wrist in front of the box, the cigar pointed at the eye (then neither it nor the lid is seen)."""
            c = 0.0
            for q in (h.pos, h.pos + (self.hand_points_cam("R", h, 1.0)[7] - h.pos) * 0.5):
                c += 1.5 * max(0.0, 17.0 - math.degrees(math.acos(float(np.clip(nrm(q) @ middle, -1.0, 1.0)))))
            pp, pr = self.palm(h)
            axis = rig.dir_to_cam(rigfk.qrot(pr, rigfk.qrot(np.asarray(grip[1], float), np.array([0.0, 0.0, 1.0]))))
            return c + 60.0 * max(0.0, abs(float(nrm(axis) @ nrm(h.pos))) - 0.80)
        best = None
        for p in sorted(picks, key=lambda p: p[0])[:1500]:
            for hint in ((0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.9, -0.3, -0.3), (0.3, -0.9, 0.3)):
                c = 3.0 * p[0]
                for deg in degs:
                    if best is not None and c >= best[0]:
                        break
                    h = hand(p, deg, hint)
                    fl, dv, tw = self.wrist("R", h)
                    c += 0.3 * self.cost("R", h) + 2 * max(0.0, abs(fl) - 38) + 3 * max(0.0, abs(dv) - 18) + max(0.0, abs(tw) - 60) + max(0.0, abs(self.elbow_out(h)) - 35)
                    c += in_view(h) if deg > 20.0 else 0.0
                if best is None or c < best[0]:
                    best = (c, p, hint)
        c, p, hint = best
        self.shut_report = (round(float(c), 1), "inside", round(float(p[0]), 1), "curls", p[2], "at", round(p[3], 3), p[4], [[float(x) for x in self.wrist("R", hand(p, d, hint))] for d in degs])
        return lambda deg: hand(p, deg, hint)

    # --- both hands at the flame ------------------------------------------------------------------------------------------
    def holds_at(self, pos, rot, extra, step=15):
        """[(cost, hand)]: every way round a cigar at (pos, rot), the easiest first."""
        grip, curls, spreads, ty = self.hold()
        axis = rigfk.qrot(rot, np.array([0.0, 0.0, 1.0]))
        out = []
        for roll in range(0, 360, step):
            palm = self.palm_from_prop(pos, rigfk.qmul(rigfk.qaxis(axis, roll), rot), grip)
            best = None
            for hint in ((0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.3, -0.9, 0.3), (0.5, -0.8, -0.3), (0.2, -1.0, -0.1)):
                h = with_(self.hand_from_palm("R", *palm, curls, spreads, ty, hint), thumb_y=ty)
                fl, dv, tw = self.wrist("R", h)
                c = (self.cost("R", h) + 2 * max(0.0, abs(fl) - 50) + 2 * max(0.0, abs(dv) - 28) + 2 * max(0.0, abs(tw) - 80)
                     + 3.0 * max(0.0, self.elbow_out(h) - 32.0) + extra(h))
                if best is None or c < best[0]:
                    best = (c, h)
            out.append(best)
        return sorted(out, key=lambda k: k[0])

    def mouth_holds(self, direction, hides=40.0):
        """holds_at with the cigar in the lips: the hand clear of them and out of the middle of the view (as grip_mouth has it; hides: its weight)."""
        views = [nrm(np.array(v)) * 0.6 for v in ((0.0, 0.0, 1.0), (-0.15, -0.12, 1.0), (0.15, -0.12, 1.0))]

        def extra(h):
            pts = np.asarray(self.hand_points_cam("R", h))
            return 4000.0 * max(0.0, 0.024 - float(np.linalg.norm(pts - sc.MOUTH, axis=1).min())) + hides * sum(self.occludes(pts, v, 12.0, 0.0) for v in views)
        return self.holds_at(*self.mouth(0.0, direction), extra, 10)

    def both_hands(self, holds, lit, flame, foot, gaps, seen, asides=(0.0, -0.45), spare=0.0, by=None, also=(), head=None, ahead=0.0):
        """(right hand, left(h), report): the hold and the lighter hand's turn about its flame that keep the hands out of each other, the
        fingers out of the flame and the foot (`seen`) in view. asides: the flame this many radii to the side of the foot; spare: room (m) more; by: the fingers' roll (roller), to
        be clear all through it; also: other poses of the lighter hand's to be clear in;
        head: the cigar's mouth end, when it comes toward the eye: the lighter is kept out of the cigar; ahead: the flame this far (m) beyond the foot. left(h) moves any of the lighter hand's poses there."""
        best = None
        body = [self.lighter_point(lit, z) for z in (0.0, 0.02, 0.04, 0.06)]
        nozzle, own = np.asarray(getattr(self, "nozzle", sc.NOZZLE), float), [np.asarray(p, float) for p in getattr(self, "bulk", ())]     # (own: another lighter's shape, its lid open)
        lefts = []
        # flesh round each of hand_points_cam's points: the palm, then per finger two along the palm, four along it, two at its end
        flesh = np.array([0.026] + 5 * [0.024, 0.018, 0.0115, 0.0115, 0.0115, 0.0115, 0.011, 0.0095])
        room = np.tile(flesh, 3 if by else 1)[:, None] + np.tile(flesh, 1 + len(also))[None] + spare
        for yaw, pitch in ((y, p) for y in range(-60, 61, 15) for p in (-30, -15, 0, 15, 30)):
            for lean in (-30, -15, 0, 15, 30):
                for gap in gaps:
                    for aside in [a * self.P["Radius"] for a in asides]:
                        root = np.asarray(foot) + np.array([aside, -gap, ahead])

                        def turn(p, yaw=yaw, lean=lean, pitch=pitch):
                            return rodrigues(rodrigues(rodrigues(np.asarray(p, float), (0, 0, 1), lean), (1, 0, 0), pitch), (0, 1, 0), yaw)

                        def left(h, turn=turn, root=root):
                            return with_(h, pos=root + turn(np.asarray(h.pos) - flame), fingers=turn(h.fingers), palmar=turn(h.palmar))
                        # (the turn is the camera's, the hand is squashed along the view after it: it slid the flame up to 2 cm off its place)
                        slid = root - self.flame_at(left(lit))

                        def left(h, was=left, slid=slid):
                            return with_(was(h), move=tuple(slid))
                        h = left(lit)
                        fl, dv, tw = self.wrist("L", h)
                        c = self.cost("L", h) + 2 * max(0, abs(fl) - 45) + 3 * max(0, abs(dv) - 25) + 2 * max(0, abs(tw) - 85) + 0.15 * (abs(yaw) + abs(lean) + abs(pitch))
                        up = nrm(np.array([0.0, 1.0, 0.0]) * 0.5 + nrm(np.asarray(foot) - root) * 0.5)       # the lighter not tipped far over (its flame stands up by itself)
                        hold = choreo.attach(self.rig, *self.palm(h), *self.light_grip)
                        c += 1.5 * max(0.0, math.degrees(math.acos(float(np.clip(nrm(turn(body[0] - body[2])) @ up, -1, 1)))) - 30.0)
                        if head is not None:            # (the lighter's body beyond the cigar's end or under it, never in it)
                            axis, long = nrm(np.asarray(foot) - head), float(np.linalg.norm(np.asarray(foot) - head))
                            q = np.array([self.lighter_at(h, p, hold) for p in [nozzle + np.array([0.0, 0.0, z]) for z in (0.006, 0.012, 0.02, 0.03, 0.04, 0.06)] + own]) - head
                            z = q @ axis
                            out = np.maximum(np.linalg.norm(q - np.outer(z, axis), axis=1) - self.P["Radius"], 0.0)
                            c += 9000.0 * float(np.maximum(0.0085 - np.hypot(out, np.maximum(z - long, 0.0)), 0.0).sum())
                        lefts.append((c, left, np.concatenate([np.asarray(self.hand_points_cam("L", k)) for k in (h, *map(left, also))]), np.array([self.lighter_at(h, p, hold) for p in [nozzle + np.array([0.0, 0.0, z]) for z in (0.0, 0.02, 0.04, 0.06)] + own]), root, (yaw, pitch, lean, gap, aside)))
        lefts.sort(key=lambda k: k[0])
        for c_r, hr in sorted(holds, key=lambda k: k[0])[:24]:
            pr = np.concatenate([np.asarray(self.hand_points_cam("R", self.roll_hand(hr, a, by) if a else hr)) for a in ((0.0, ROLL, -ROLL) if by else (0.0,))])
            if best is not None and c_r > best[0]:
                break
            for c_l, left, pl, pb, root, how in lefts:
                if best is not None and c_r + c_l >= best[0]:
                    break
                near = np.linalg.norm(pr[:, None] - pl[None], axis=2)
                tool = np.linalg.norm(pr[:, None] - pb[None], axis=2)
                fire = np.linalg.norm(pr[:, None] - np.array([root, (root + foot) / 2])[None], axis=2)
                c = (c_r + c_l + 6000.0 * float(np.maximum(room - near, 0.0).sum()) + 1500.0 * float(np.maximum(0.021 - tool, 0.0).sum()) + 6000.0 * float(np.maximum(0.025 - tool[:, len(body):], 0.0).sum())
                     + 2500.0 * max(0.0, 0.026 - float(fire.min())) + 14.0 * max(0.0, self.occludes(np.concatenate([pr, pl]), seen, 6.0, 0.0)))
                if best is None or c < best[0]:
                    best = (c, hr, left, (round(float(c), 1), how, "hands apart mm", round(float((near - room).min()) * 1000, 1), "lighter", round(float(tool.min()) * 1000, 1),
                                          "fire", round(float(fire.min()) * 1000, 1), "wrists", [float(x) for x in self.wrist("R", hr)], [float(x) for x in self.wrist("L", left(lit))]))
        return best[1], best[2], best[3]

    def lighter_point(self, h, z):
        """Camera point of the lighter's body, z below its flame, in the left hand h."""
        return self.lighter_at(h, getattr(self, "nozzle", sc.NOZZLE) + np.array([0.0, 0.0, z]))

    def lighter_at(self, h, p, hold=None):
        """Camera point of a point p of the lighter (its own frame) in the left hand h."""
        pos, rot = hold or choreo.attach(self.rig, *self.palm(h), *self.light_grip)
        return self.rig.to_cam(pos + rigfk.qrot(rot, np.asarray(p, float)))

    def flame_at(self, h):
        """Camera point of the lighter's flame root in the left hand h."""
        return self.lighter_at(h, getattr(self, "nozzle", sc.NOZZLE))

    # --- smoking ---------------------------------------------------------------------------------------------------------------
    def library(self):
        self.using("pinch")
        self.straight = True
        grip, curls, spreads, ty = self.hold()
        op, oq = np.asarray(grip[0], float), np.asarray(grip[1], float)
        rest = self.relax
        mouth, _, (mpos, mrot) = self.grip_mouth(0.0, LIP_DIR_DRAW)
        roll0 = getattr(self, "end_roll", 0.0)
        roll_mouth = roll0                              # (it keeps its turn in the hand: only seg_turn rolls it, and the fingers do that)
        m_pose = choreo.attach(self.rig, *self.palm(mouth), op, rigfk.qmul(oq, about_z(roll_mouth)))
        drawn = self.grip_mouth(0.0, LIP_DIR_DRAW, back=-0.003)[0]
        low = with_(turned(rest, flex=7.0), move=(0.02, -0.040, -0.01))
        high = with_(rest, move=(0.02, 0.018, -0.03))
        r_blow = self.r_blow
        look = self.shown([((x, y, 0.28), d) for x in (0.0, 0.03, 0.05) for y in (-0.02, 0.0) for d in
                           ((-0.90, -0.10, 0.35), (-0.93, 0.05, 0.25), (-0.95, 0.10, 0.10), (-0.92, 0.20, 0.20), (-0.85, 0.30, -0.10))], rest, 0.25)[1]
        # held out to be tapped: as it rests, further out and up, so the forefinger on top of it is seen
        knock = with_(turned(rest, flex=3.0), move=(-0.030, 0.022, 0.035))
        by = self.roller()
        self.smoke_report = {n: [float(x) for x in self.wrist("R", h)] for n, h in (("mouth", mouth), ("low", low), ("look", look), ("knock", knock), ("blow", r_blow))}
        self.smoke_report["fold"] = {n: round(self.wrist_bend("R", h)) for n, h in (("rest", rest), ("mouth", mouth), ("low", low), ("look", look), ("knock", knock), ("blow", r_blow))}
        keys, rolls, events, table, parked = [key(0.0, rest)], [(0.0, roll0)], [], [], []

        def way(a, b, u):
            pa, pb = (choreo.attach(self.rig, *self.palm(h), op, oq) for h in (a, b))
            return self.hold_at(np.asarray(pa[0]) + (np.asarray(pb[0]) - np.asarray(pa[0])) * u, choreo.slerp(pa[1], pb[1], u), ref=a, wref=1.0)[1]
        up_way, down_way = way(rest, mouth, 0.45), way(mouth, rest, 0.55)

        def to_lips(a, t0, t1, src=None):
            keys.extend([key(a + t0, src or rest), key(a + t0 + 0.45 * (t1 - t0), up_way, "pass"), key(a + t0 + 0.80 * (t1 - t0), self.near_lips(mouth, 0.014), "pass"), key(a + t1, mouth)])
            rolls.extend([(a + t0, roll0), (a + t1, roll_mouth)])

        def from_lips(a, t0, t1, dst=None):
            keys.extend([key(a + t0, mouth), key(a + t0 + 0.25 * (t1 - t0), self.near_lips(mouth, 0.022), "pass"), key(a + t0 + 0.62 * (t1 - t0), down_way, "pass"), key(a + t1, dst or rest)])
            rolls.extend([(a + t0, roll_mouth), (a + t1, roll0)])

        def draw(a, t0, t1):
            """A slow draw into the mouth: the cigar pressed in a hair, eased at the end."""
            keys.extend([key(a + t0 + 0.4 * (t1 - t0), drawn), key(a + t1, mouth)])
            events.extend([(a + t0 + 0.05, "SmokerDraw", "", 1), (a + t1 - 0.05, "SmokerDraw", "", 0)])

        def hang(a, t, h=None, by=0.003):
            keys.append(key(a + t, with_(h or rest, move=(0.0, by, 0.0))))

        def seg_draw(a):                    # the ordinary one: a two-second draw, held in the mouth, let out slowly
            to_lips(a, 0.35, 1.55), draw(a, 1.6, 3.7), from_lips(a, 3.8, 5.0)
            events.append((a + 5.9, "SmokerExhale", "", 1))
            hang(a, 6.6), hang(a, 8.2, by=-0.002)
            return 9.4

        def seg_savor(a):                   # two little pulls to wake the coal, then a long one, let out in no hurry
            to_lips(a, 0.4, 1.7), draw(a, 1.75, 2.25)
            events.append((a + 2.35, "SmokerPuff", "", 1))
            draw(a, 2.75, 3.25)
            events.append((a + 3.35, "SmokerPuff", "", 1))
            draw(a, 3.8, 6.3), from_lips(a, 6.45, 7.75, high)
            rolls.append((a + 9.8, roll0))
            events.append((a + 9.0, "SmokerExhale", "", 1))
            hang(a, 9.6, high, 0.002), keys.append(key(a + 11.4, rest))
            return 12.0

        def seg_low(a):                     # from a low rest and back to it
            keys.extend([key(a + 0.1, rest), key(a + 1.2, low, "arm")])
            hang(a, 2.4, low, -0.003)
            to_lips(a, 3.0, 4.3, low), draw(a, 4.35, 6.2), from_lips(a, 6.3, 7.5, low)
            events.append((a + 8.3, "SmokerExhale", "", 1))
            hang(a, 9.0, low, -0.002), keys.append(key(a + 10.4, rest, "arm"))
            return 10.8

        def seg_teeth(a):                   # left in the teeth while the hand rests, a draw round it, then taken again
            to_lips(a, 0.35, 1.6)
            # (away to the side and down out of the view, and it stays there: resting in view it lay under the cigar in the mouth, Joel: "really weird")
            open_, back, beside = self.off_lips(mouth, *m_pose)
            loose = with_(beside, move=(0.055, -0.055, 0.0), curls=RELAXED_R)
            hand_down = with_(low, move=(0.16, -0.17, -0.05), curls=RELAXED_R)
            keys.extend([key(a + 1.85, mouth), key(a + 2.02, open_), key(a + 2.22, back, "pass"), key(a + 2.42, beside, "pass"), key(a + 2.66, loose, "pass"), key(a + 3.1, hand_down), key(a + 5.35, with_(hand_down, move=(0.0, 0.003, 0.0))),
                         key(a + 5.72, loose, "pass"), key(a + 5.98, beside, "pass"), key(a + 6.22, back, "pass"), key(a + 6.45, open_), key(a + 6.65, mouth), key(a + 6.80, mouth)])
            parked.append((a + 1.86, a + 6.66))
            rolls.append((a + 6.8, roll_mouth))
            events.extend([(a + 3.4, "SmokerDraw", "", 1), (a + 4.8, "SmokerDraw", "", 0)])
            from_lips(a, 6.85, 8.05)
            events.append((a + 8.9, "SmokerExhale", "", 1))
            hang(a, 9.4)
            return 10.0

        def seg_turn(a):                    # rolled between finger and thumb
            keys.extend([key(a + 0.4, rest), key(a + 1.9, with_(rest, move=(-0.004, 0.006, -0.004))), key(a + 3.6, rest)])
            rolls.extend([(a + 0.4, roll0), (a + 1.0, roll0 + ROLL), (a + 1.7, roll0 - ROLL), (a + 2.4, roll0 + ROLL), (a + 3.0, roll0 - 0.6 * ROLL), (a + 3.6, roll0)])
            return 4.2

        def seg_ash(a):                     # the foot turned up to see how the ash stands
            keys.extend([key(a + 0.2, rest), key(a + 1.4, look), key(a + 2.6, with_(turned(look, twist=5.0), move=(0.0, 0.002, 0.0))), key(a + 3.3, look), key(a + 4.7, rest)])
            rolls.extend([(a + 1.5, roll0), (a + 2.2, roll0 + ROLL), (a + 3.1, roll0 - ROLL), (a + 3.7, roll0)])
            return 5.0

        def seg_tap(a):                     # the ash knocked off, out in front: the forefinger lifts and taps the leaf twice, then the clean coal is looked at
            def finger(h, up):
                b, m, e = h.curls[2]
                return with_(h, curls={2: (b - 25 * up, m - 11 * up, e - 4 * up)})
            down = with_(turned(knock, flex=TAP_DIP), move=(0.0, -0.010, 0.0))
            keys.extend([key(a + 0.2, rest), key(a + 1.35, knock), key(a + 1.55, knock), key(a + 1.80, finger(knock, 1.0)), key(a + 1.94, down),
                         key(a + 2.24, finger(knock, 1.0)), key(a + 2.43, down), key(a + 2.72, knock), key(a + 3.0, knock),
                         key(a + 3.75, look), key(a + 4.45, with_(look, move=(0.0, 0.002, 0.0))), key(a + 5.8, rest)])
            rolls.extend([(a + 2.95, roll0), (a + 3.8, roll0 + ROLL), (a + 4.5, roll0 + 0.6 * ROLL), (a + 5.5, roll0)])
            events.append((a + 2.43, "SmokerTapAsh"))
            return 6.2

        def seg_blow(a):                    # blown on, to bring an uneven coal round
            keys.extend([key(a + 0.2, rest), key(a + 1.5, r_blow), key(a + 3.0, with_(r_blow, move=(0.0, 0.002, 0.002))), key(a + 3.4, r_blow), key(a + 4.7, rest)])
            events.extend([(a + 1.75, "SmokerBlow", "", 1), (a + 2.8, "SmokerBlow", "", 0)])
            return 5.2

        def seg_rest(a):
            keys.extend([key(a + 0.2, rest), key(a + 1.5, low, "arm"), key(a + 3.4, with_(low, move=(0.0, -0.003, 0.002))), key(a + 5.0, rest, "arm")])
            return 5.4

        def seg_still(a):
            hang(a, 2.0, by=0.002)
            return 4.0

        def seg_hold(a):
            return 3.0

        t0 = 0.0
        for name, kind, make in (("draw", "d", seg_draw), ("savor", "d", seg_savor), ("low", "d", seg_low), ("teeth", "d", seg_teeth), ("turn", "i", seg_turn),
                                 ("ash", "i", seg_ash), ("tap", "i", seg_tap), ("blow", "i", seg_blow), ("rest", "q", seg_rest), ("still", "q", seg_still), ("hold", "h", seg_hold)):
            keys.append(key(t0, rest))
            rolls.append((t0, roll0))
            length = make(t0)
            keys.append(key(t0 + length, rest))
            rolls.append((t0 + length, roll0))
            table.append((name, kind, t0, t0 + length))
            t0 += length
        pad = (t0 + 0.5) / 0.9 - t0
        keys.append(key(t0 + pad, rest))
        table.append(("pad", "p", t0, t0 + pad))
        t0 += pad
        self.table = table
        spec = "|".join(f"{n}:{k}:{a:.4f}:{b:.4f}" for n, k, a, b in table)
        events += [(b - 1.0 / 30.0, "SmokerSegment", spec, i) for i, (n, k, a, b) in enumerate(table) if n != "pad"]
        right, roll = Track(keys, flow=True), Curve(*rolls)

        def span(t):
            return next(((a, b) for n, k, a, b in table if a <= t <= b), (table[-1][2], table[-1][3]))

        def frame(t):
            props = {"cigarette": ("pose",) + tuple(m_pose) if any(a <= t < b for a, b in parked) else ("hand", "R", (op, rigfk.qmul(oq, about_z(roll.at(t)))))}
            h = right.at(t)
            h = with_(h, move=sc.alive(t, span(t), h.pos, mouth.pos))
            return {"R": self.roll_hand(h, roll.at(t) - roll0, by), "L": self.breathe_l(t, span(t))}, props, {"cigarette": True, "lighter": False, "flame": False, "ember": True}, 0.0
        return t0, frame, events, None, None

    # --- the end: swung back and tossed away. Its launch as style_classic.flick writes it (DiscardLaunch.cs).
    # gathered, let go, run on: (flex, dev, twist, move) of the resting pose, camera frame (m); then the fingers' own push (m/s) and spin (deg/s)
    TOSS = (((10, 14, 8, (-0.030, -0.006, -0.040)), (-10, -14, -8, (0.022, 0.050, 0.050)), (-16, -22, -14, (0.040, 0.064, 0.085))), (-0.35, 0.95, 1.30), 300.0)

    def toss(self):
        self.using("pinch")
        length, gathered, release, run_on, down = 2.0, 0.38, 18 / 30.0, 0.84, 1.45   # (SmokeEvents' Discard* times: let go by 0.6 s of a 2.0 s clip)
        grip, curls, spreads, ty = self.hold()
        op, oq = np.asarray(grip[0], float), np.asarray(grip[1], float)
        rest, roll0 = self.relax, getattr(self, "end_roll", 0.0)
        poses, push, rate = self.TOSS
        cock, let, follow = (with_(turned(rest, flex=f, dev=d, twist=w), move=m) for f, d, w, m in poses)
        right = Track([key(0.0, rest), key(0.04, rest), key(gathered, cock, "arm"), key(release, let, "in"), key(run_on, follow, "out"),
                       key(down, self.entry_r, "arm"), key(length, self.entry_r)])
        left = Track([key(run_on, self.rest_l), key(down, self.entry_l, "arm"), key(length, self.entry_l)])
        g = (op, rigfk.qmul(oq, about_z(roll0)))
        # finger over it, thumb and middle finger under it: apart, it goes out between them
        apart = {**curls, 1: (curls[1][0] - 24, curls[1][1], curls[1][2]), 2: (curls[2][0] - 24, curls[2][1] - 24, curls[2][2] - 14), 3: (curls[3][0] + 8, curls[3][1] + 20, curls[3][2] + 12)}
        mid, h_ = np.array([0.0, 0.0, 0.042]), 1 / 30.0         # ThrownCigarette.FlightPivot
        at = lambda t: choreo.attach(self.rig, *self.palm(right.at(t)), *g)
        point = lambda t: self.rig.to_cam(at(t)[0] + rigfk.qrot(at(t)[1], mid))
        v = (point(release) - point(release - h_)) / h_
        dq = rigfk.qmul(at(release)[1], choreo.qinv(at(release - h_)[1]))
        dq = -dq if dq[3] < 0 else dq
        w = self.rig.cam_axes.T @ (nrm(dq[:3]) * math.degrees(2 * math.acos(min(1.0, float(dq[3])))) / h_)
        push, spin = np.array(push), nrm(w) * rate
        data = ";".join(n + "=" + ",".join(f"{x:.3f}" for x in vec) for n, vec in (("v", v), ("w", w), ("push", push), ("spin", spin)))

        def hand(t):
            u = ease((t - release) / 0.10) if t > release else 0.0
            o = ease((t - run_on) / (down - run_on)) if t > run_on else 0.0
            h = with_(right.at(t), curls=sc.lerp_curls(sc.lerp_curls(curls, apart, u), RELAXED_R, o), thumb_y=ty * (1 - o))
            h.spreads = {k: s * (1 - o) for k, s in spreads.items()}
            return h
        self.toss_report = {"hand m/s": round(float(np.linalg.norm(v)) * self.PACE, 2), "off at m/s": np.round(v * self.PACE + push, 2).tolist(),
                            "turning deg/s": round(float(np.linalg.norm(w * self.PACE + spin))), "clear of the fingers mm": self.clears(hand, release, point(release), at(release)[1], v * self.PACE + push, w * self.PACE + spin)}

        def frame(t):
            return ({"R": hand(t), "L": self.breathe_l(t, (0.0, run_on)) if t < run_on else left.at(t)}, {"cigarette": ("hand", "R", g)},
                    {"cigarette": t < release - 1e-6, "lighter": False, "flame": False, "ember": True}, 0.0)
        return length, frame, [(release, "SmokerRelease", data, 2)], None, None

    def clears(self, hand, release, start, rot, v, w):
        """The least room (mm, less than 0: through it) between the tossed cigar and the hand's flesh over its first 0.3 s."""
        axis0, zs, least = nrm(self.rig.cam_axes.T @ rigfk.qrot(rot, np.array([0.0, 0.0, 1.0]))), np.linspace(0.0, self.P["Length"], 24), (99.0, 0)
        flesh = np.array([0.026] + 5 * [0.024, 0.018, 0.0115, 0.0115, 0.0115, 0.0115, 0.011, 0.0095])
        for k in range(1, 10):
            dt = k / 30.0                          # game seconds
            c = start + v * dt + np.array([0.0, -4.9, 0.0]) * dt * dt
            axis = rodrigues(axis0, nrm(w), float(np.linalg.norm(w)) * dt)
            line = c + np.outer(zs - 0.042, axis)
            pts = np.asarray(self.hand_points_cam("R", hand(release + dt * self.PACE)))
            d = np.linalg.norm(pts[:, None] - line[None], axis=2).min(1) - flesh - self.P["Radius"]
            i = int(np.argmin(d))
            least = min(least, (round(float(d[i]) * 1000, 1), i, k))
        return least

    def lowered(self, released=False):
        """The way out of a smoke cut short: down, the cigar kept in the hand. released: weapon up, of the hand that has just let go of it in the lips:
        off it sideways, then down, one move. (Straight down it went through the cigar; and begun from beside it, the hand stopped there and its
        fingers came up first: Joel: "a weird little thing before bringing the gun up".)"""
        self.using("pinch")
        op, oq = self.hold()[0]
        g = (op, rigfk.qmul(np.asarray(oq, float), about_z(getattr(self, "end_roll", 0.0))))
        low = with_(self.entry_r, curls=dict(self.relax.curls), thumb_y=self.relax.thumb_y)
        low.spreads = dict(self.relax.spreads)
        right, left = Track([key(0.0, self.relax), key(0.5, low, "in"), key(0.6, low)]), Track([key(0.0, self.rest_l), key(0.5, self.entry_l, "in"), key(0.6, self.entry_l)])
        if released:
            open_, back = self.let_off
            at_ease = lambda u: dict(curls=sc.lerp_curls(open_.curls, RELAXED_R, u), thumb_y=open_.thumb_y * (1 - u))
            low = with_(low, **at_ease(1.0))
            off, out = (with_(sc.slerp_hand(back, low, u), pos=self.beside.pos + np.array(by), **at_ease(v)) for u, v, by in ((0.12, 0.25, OUT_FROM), (0.45, 0.65, OUT_BY)))
            right = Track([key(0.0, open_), key(0.17, off, "pass"), key(0.33, out, "pass"), key(0.55, low, "in"), key(0.6, low)], flow=True)

        def frame(t):
            return ({"R": right.at(t), "L": left.at(t)}, {"cigarette": ("hand", "R", g)}, {"cigarette": True, "lighter": False, "flame": False, "ember": True}, 0.0)
        return 0.6, frame, [], None, None

    def clips(self):
        s = SUFFIX[self.box]
        self.using("pinch")
        out, start = {}, "smoker_cigar_start" + s
        plain, gold = self.light_up()
        out[start], out[start + "_gold"] = ("smoker_start", plain), ("smoker_start", gold)
        out.update(cigar_tools.relit(self, start))
        if self.B["layers"] > 1:                # (the smoke goes on from the first one's: what that left here is put back)
            was = dict(self.__dict__)
            plain, gold = self.light_up(True, self.held_roll)
            out[start + "_low"], out[start + "_low_gold"] = ("smoker_start", plain), ("smoker_start", gold)
            out.update(cigar_tools.relit(self, start + "_low"))
            self.low_reports = {k: v for k, v in self.__dict__.items() if k in ("grab_report", "pinch_report")}
            self.__dict__.update({k: v for k, v in was.items() if k != "slots"})
        out["smoker_cigar_smoke" + s] = ("smoker_smoke_1", self.library())
        if getattr(self, "own", None):
            out = {n: c for n, c in out.items() if "smoke" in n[len("smoker_"):]}        # (for join; author_cigar drops it)
            self.box = self.own
            self.measure(self.cigars)
            start = "smoker_cigar_start" + SUFFIX[self.box]
            end = self.held_roll
            for low in (False, True):
                plain, gold = self.light_up(low, end)
                name = start + ("_low" if low else "")
                out[name], out[name + "_gold"] = ("smoker_start", plain), ("smoker_start", gold)
                out.update(cigar_tools.relit(self, name))
            return out
        out["smoker_cigar_drop" + s] = ("smoker_flick", self.toss())
        out["smoker_cigar_lower" + s] = ("smoker_abort", self.lowered())
        out["smoker_cigar_release" + s] = ("smoker_abort", self.lowered(True))
        return out
