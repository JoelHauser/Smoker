"""The pack startup in front of every light-up. Two starts, both in the bundle, both STOWED long (Ignition.PackSeconds); the
client picks one per smoke (ClipLibrary.WithPackStart; F12 Debug "Force pack start"):

- "mouth" (build_mouth, Joel 2026-11-30 late, from his GIF and stills: "like eating a candy bar but pulling a cig"): the left hand
  alone brings the pack up and its thumb flips the lid, the right hand taps the bottom twice (one rises on the second), the left
  hand brings the pack to the mouth in the same C hold (tipped MOUTH_PITCH down, lid up, logo down, the head dipped), the lips take
  it, the pack comes straight off, the thumb shuts the lid, away off screen. The clips keep the light-up's name.
- "draw" (build_draw, below; 75b006f's, authored D_DRAW long and played sped up to STOWED; its clips are named PULL_SUFFIX after):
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
T_MOUTH = 4.44
T_LET = 4.52
T_REGRIP = 5.26                     # on the lid again
T_SHUT = 5.66
T_LOWER = 5.74
D_DRAW = 6.40                       # the draw start's length (a whole number of frames: the light-up behind it keeps its own)
JOIN_R = 0.86
HINT = (0.55, -0.82, 0.15)

# --- the candy-bar start (Joel, 2026-11-30 late; his GIF and stills): the left hand alone brings the pack up, its thumb flips the
# lid, the right hand taps the bottom twice (one rises on the second), the left hand brings the PACK TO THE MOUTH in the same C hold,
# the pack tipped MOUTH_PITCH down from the cigarette's smoking line (along it the pack sat at eye height and the arm came straight
# up), lid up, the head dipped toward it; the lips take it, the pack comes straight off, the thumb shuts the lid, away off screen.
START = "mouth"                     # the default start: "mouth" (the candy bar) or "draw" (75b006f's: the right hand draws it)
STARTS = ("mouth", "draw")          # both go in the bundle (Joel, 2026-11-30): the draw's clips are named PULL_SUFFIX after the
PULL_SUFFIX = "_pull"               # light-up's, retimed from D_DRAW to STOWED so one Ignition.PackSeconds fits both
STOWED = 5.40                       # the active start's length: Ignition.PackSeconds
M_THUMB, M_OPEN0, M_OPENED = 0.90, 0.98, 1.34
M_LEAN, M_TAP1, M_TAP2 = 1.76, 1.94, 2.20
M_NEAR, M_MOUTH, M_LET, M_OFF, M_SETTLED = 2.86, 3.14, 3.32, 3.60, 3.96
M_SHUT0, M_SHUT, M_LOWER = 4.06, 4.42, 4.48
MOUTH_PITCH, MOUTH_ROLL, MOUTH_DIP = 45.0, 195.0, 10.0
LENGTH = STOWED
TAP_SHORT = 0.006                   # the taps stop this short of the clap pose (frame_check: the clap palm 7 mm into the left hand on the thin glove)
MOUTH_OFF = 0.060                   # drawn straight off the cigarette (3.8 cm of it is in the pack)
SOUND_OUT, SOUND_OPEN, SOUND_DRAW, SOUND_CLOSE, SOUND_STOW, SOUND_SLAP = 0, 1, 2, 3, 4, 5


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
        u = (t - T_SLAP) / T_POPPED
        if u <= 0.0:
            return RAISE
        return RAISE + (POP - RAISE) * (sc.ease(min(u, 1.0), "out") + (0.06 * math.sin(math.pi * min(u - 1.0, 1.0)) if u > 1.0 else 0.0))

    def join_out(self):
        return 1.22 if self.s.held_grip == "v" else 1.25

    def build(self, base, name, golden=False, start=None):
        start = start or START
        if start == "mouth":
            return self.build_mouth(base, name, golden)
        # the draw, authored D_DRAW long, played in STOWED: its own part sped up evenly, the light-up behind it untouched
        L, fr, ev, a, b = self.build_draw(base, name, golden)
        k = D_DRAW / STOWED

        def tmap(tau):
            return tau / k if tau < D_DRAW else tau - D_DRAW + STOWED

        def frame(t):
            return fr(t * k if t < STOWED else t - STOWED + D_DRAW)
        tl = remap(PackStart.timelines[name], tmap)
        PackStart.timelines[name] = tl
        events = [(tmap(e[0]),) + tuple(e[1:]) for e in ev if e[1] != "SmokerTimeline"] + [(0.0, "SmokerTimeline", tl.spec(), 0)]
        return L - D_DRAW + STOWED, frame, events, a, b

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
        join = JOIN_R if golden else self.join_out()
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
        slap = clap_r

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
        out = [key(T_SHUT, shut), key(T_SHUT + 0.12, off(shut, 0.028, 0.012), "pass")]
        if golden:
            out += [key(D + JOIN_R - 0.42, s.near_lips(frame0(JOIN_R)[0]["R"], 0.05), "pass"), key(D + JOIN_R - 0.12, s.r_at_mouth(DIP_LIGHT, s.placed_dir(), sc.CIG_OPEN, sc.CIG_OPEN_SPREAD)[0]),
                    key(D + JOIN_R, frame0(JOIN_R)[0]["R"])]
        else:
            rj = frame0(join)[0]["R"]
            out += [key(T_SHUT + 0.62, min((with_(rj, pos=np.array(q), **dict(zip(("fingers", "palmar"), sc.turn_part(shut, rj, u))))
                                           for u in (0.2, 0.4, 0.6, 0.8, 1.0) for q in ((0.17, -0.22, 0.26), (0.15, -0.20, 0.22), (0.19, -0.18, 0.24))),
                                          key=lambda h: bent(h)), "pass"), key(D + join, rj)]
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
                cig = lips0 if golden else frame0(min(max(t - D, JOIN_R + 0.07), join))[1]["cigarette"]
            if t < D:
                props = {"cigarette": cig, "lighter": props0.get("lighter", ("hand", "L", s.light_grip))}
                return {"R": right(t), "L": lh}, props, {"cigarette": True, "lighter": False, "flame": False, "ember": False}, DIP_LIGHT
            _, props, flags, dip = frame0(t - D)
            return {"R": right(t), "L": lh}, dict(props, cigarette=cig), dict(flags, cigarette=True), dip

        # The support hand gives to what the other does to the pack (2026-11-30: it was dead still 0.8, 1.3 and 0.6 s): down under the
        # thumb and back as the lid tips, against the pull, low while the eyes are on the lips, down under the closing fingers. The
        # other hand goes with it exactly while it touches the pack (the contacts stay the solved ones).
        G_ = np.array([(T_UP - 0.05, 0, 0, 0), (T_GRIP, 1, -4, 2), (T_GRIP + 0.24, -1, -8, 7), (T_OPENED + 0.07, -2, 2, 2), (T_PALM - 0.40, 0, 0, 0),
                       (T_SLAP + 0.44, 0, 0, 0), (T_PINCH, 2, -2, 0), (T_PULL0 + 0.17, -1, -10, 2), (T_PULL1 + 0.10, -4, -5, 3),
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
            return {"R": R, "L": with_(hands["L"], move=tuple(g))}, props, flags, dip

        spec = next((e for e in events0 if e[1] == "SmokerTimeline"), None)
        tl = shift(tlm.parse(spec[2]) if spec is not None else tlm.Timeline(), D)
        tl.pgrip = self.grip
        tl.keys("Pack", "vis", [(0.0, 1.0), (D - 0.06, 0.0)])
        tl.keys("Cig", "out", [(0.0, 0.0), (T_PULL0 + 0.5 * (T_PULL1 - T_PULL0), 1.0)])
        tl.keys("PackLid", "rx", [(0.0, 0.0), (T_GRIP, 0.0), (T_OPENED, LID_OPEN), (T_REGRIP, LID_OPEN), (T_SHUT, 0.0)])
        events = [(e[0] + D,) + tuple(e[1:]) for e in events0 if e[1] != "SmokerTimeline"]
        events += [(0.12, "SmokerPackSound", "", SOUND_OUT), (T_GRIP + 0.08, "SmokerPackSound", "", SOUND_OPEN),
                   (T_SLAP, "SmokerPackSound", "", SOUND_SLAP), (T_PULL0, "SmokerPackSound", "", SOUND_DRAW), (T_SHUT - 0.02, "SmokerPackSound", "", SOUND_CLOSE),
                   (T_LOWER + 0.2, "SmokerPackSound", "", SOUND_STOW), (0.0, "SmokerTimeline", tl.spec(), 0)]
        PackStart.timelines[name] = tl
        return length0 + D, frame, events, None, None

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
        u = (t - M_TAP2) / T_POPPED
        if u <= 0.0:
            return RAISE
        return RAISE + (POP - RAISE) * (sc.ease(min(u, 1.0), "out") + (0.06 * math.sin(math.pi * min(u - 1.0, 1.0)) if u > 1.0 else 0.0))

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

    def build_mouth(self, base, name, golden=False):
        s, rig, D = self.s, self.rig, STOWED
        length0, frame0, events0, _, _ = base
        hands0, props0, _, _ = frame0(0.0)
        lips0 = frame0(JOIN_R + 0.07)[1]["cigarette"]
        if lips0[0] != "pose":
            raise ValueError(f"{name}: the cigarette isn't alone in the lips at {JOIN_R + 0.07} s")
        join = JOIN_R if golden else self.join_out()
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
        left = Track([key(0.0, as_held(l_entry)), key(0.42, low(-0.03), "pass"), key(T_UP, hold), key(M_LEAN - 0.34, hold),
                      key(M_LEAN, clap_l), key(M_TAP1, clap_l), key(M_TAP1 + 0.04, with_(clap_l, move=tuple(-dn * 0.004))), key(M_TAP1 + 0.12, clap_l),
                      key(M_TAP2, clap_l), key(M_TAP2 + 0.04, with_(clap_l, move=tuple(-dn * 0.005))), key(M_TAP2 + 0.16, clap_l),
                      key(M_NEAR, near, "pass"), key(M_MOUTH, M, "in"), key(M_LET, M), key(M_OFF, drawn_off, "away"),
                      key(M_SHUT0, hold), key(M_SHUT + 0.04, hold), key(M_LOWER + 0.34, low(-0.05), "pass"),
                      key(D - 0.04, as_held(l_entry)), key(D, l_entry)], flow=True)

        def thumb_w(t, a, b):
            return sc.ease((t - (a - 0.12)) / 0.12) * (1.0 - sc.ease((t - b) / 0.14))

        def left_at(t):
            h = left.at(t)
            if M_THUMB - 0.12 < t < M_OPENED + 0.14:
                h = self.with_thumb(h, self.thumb_table("open", min(self.lid_m(t), 60.0)), thumb_w(t, M_THUMB, M_OPENED))
            elif M_SHUT0 - 0.12 < t < M_SHUT + 0.14:
                h = self.with_thumb(h, self.thumb_table("close", self.lid_m(t)), thumb_w(t, M_SHUT0, M_SHUT))
            return with_(h, move=tuple(sc.life(t, D, 0.0009)))

        # the right hand: down out of the way, up under the pack for the two taps, back down to rest, then straight to the lips
        # where the light-up takes the cigarette (its own first second, the hand miming bringing one up, is skipped: Joel saw it
        # "doing weird things" when this followed it from D)
        r_low = with_(clap_r, curls=dict(sc.RELAXED_R), thumb_y=0.0, move=(0.06, -0.15, -0.04))
        r0 = frame0(0.0)[0]["R"]

        def tap_off(d):
            return with_(clap_r, move=tuple(dn * d))
        ks = [key(0.0, with_(s.entry_r, curls=dict(sc.RELAXED_R), thumb_y=0.0)), key(0.50, r_low, "pass"), key(M_LEAN - 0.30, r_low),
              key(M_LEAN + 0.04, tap_off(0.040)), key(M_TAP1, tap_off(TAP_SHORT), "in"), key(M_TAP1 + 0.11, tap_off(0.022)), key(M_TAP2, tap_off(TAP_SHORT), "in"),
              key(M_TAP2 + 0.14, tap_off(0.035), "away"), key(M_TAP2 + 0.85, r0), key(M_LOWER + 0.30, r0)]

        def bent(h):
            return sum(max(0.0, abs(float(x)) - m) for x, m in zip(s.wrist("R", h), (55, 22, 80))) + 1.5 * max(0.0, s.wrist_bend("R", h) - 42.0)
        if golden:
            ks += [key(D + JOIN_R - 0.42, s.near_lips(frame0(JOIN_R)[0]["R"], 0.05), "pass"),
                   key(D + JOIN_R - 0.12, s.r_at_mouth(DIP_LIGHT, s.placed_dir(), sc.CIG_OPEN, sc.CIG_OPEN_SPREAD)[0]), key(D + JOIN_R, frame0(JOIN_R)[0]["R"])]
        else:
            rj = frame0(join)[0]["R"]
            ks += [key(D + join - 0.60, min((with_(rj, pos=np.array(q), **dict(zip(("fingers", "palmar"), sc.turn_part(r0, rj, u))))
                                             for u in (0.2, 0.4, 0.6, 0.8, 1.0) for q in ((0.17, -0.22, 0.26), (0.15, -0.20, 0.22), (0.19, -0.18, 0.24))),
                                            key=bent), "pass"), key(D + join, rj)]
        right = Track(ks, flow=True)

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
                q = roll_(sc.ease((t - M_SETTLED) / (D - 0.2 - M_SETTLED))).as_quat()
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
                cig = lips0 if golden else frame0(min(max(t - D, JOIN_R + 0.07), join))[1]["cigarette"]
            if t < D:
                props = {"cigarette": cig, "lighter": props0.get("lighter", ("hand", "L", s.light_grip))}
                return {"R": right.at(t), "L": lh}, props, {"cigarette": True, "lighter": False, "flame": False, "ember": False}, DIP_LIGHT + self.dip_m(t)
            _, props, flags, dip = frame0(t - D)
            return {"R": right.at(t), "L": lh}, dict(props, cigarette=cig), dict(flags, cigarette=True), dip

        spec = next((e for e in events0 if e[1] == "SmokerTimeline"), None)
        tl = shift(tlm.parse(spec[2]) if spec is not None else tlm.Timeline(), D)
        tl.pgrip = self.grip
        tl.keys("Pack", "vis", [(0.0, 1.0), (D - 0.06, 0.0)])
        tl.keys("Cig", "out", [(0.0, 0.0), (M_LET, 1.0)])
        tl.keys("PackLid", "rx", [(0.0, 0.0), (M_OPEN0, 0.0), (M_OPENED, LID_OPEN), (M_SHUT0, LID_OPEN), (M_SHUT, 0.0)])
        events = [(e[0] + D,) + tuple(e[1:]) for e in events0 if e[1] != "SmokerTimeline"]
        events += [(0.12, "SmokerPackSound", "", SOUND_OUT), (M_OPEN0 + 0.04, "SmokerPackSound", "", SOUND_OPEN),
                   (M_TAP1, "SmokerPackSound", "", SOUND_SLAP), (M_TAP2, "SmokerPackSound", "", SOUND_SLAP),
                   (M_LET, "SmokerPackSound", "", SOUND_DRAW), (M_SHUT - 0.02, "SmokerPackSound", "", SOUND_CLOSE),
                   (M_LOWER + 0.2, "SmokerPackSound", "", SOUND_STOW), (0.0, "SmokerTimeline", tl.spec(), 0)]
        PackStart.timelines[name] = tl
        return length0 + D, frame, events, None, None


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
    alone in the lips from T_LET (before the base's own window; a golden light-up's hand takes it back at JOIN_R)."""
    D = STOWED if D is None else D
    let = M_LET if (start or START) == "mouth" else T_LET * STOWED / D_DRAW
    lw = getattr(style, "lips_window", {}).get(name)
    if lw is not None:
        wins = [(a + D, b + D) for a, b in lw] if isinstance(lw, list) else [(lw[0] + D, lw[1] + D)]
        first = (let + 0.02, D + JOIN_R) if golden else (let + 0.02, wins[0][1])
        wins = [first] + wins if golden else [first] + wins[1:]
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
