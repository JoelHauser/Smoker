"""The golden cigarette's light-up (brief point 7, re-authored 2026-11-28): any light-up clip, paused just before the
ignition, the reveal inserted, then the same clip resumed where it stopped.

    0 .. GOLD_AT          the base clip as it is: the cigarette to the lips, the tool brought up
    GOLD_AT .. + LENGTH   the interlude, ONE grip throughout (the fitted pinch, Tools.GRIPS_FITTED: thumb and index pads on
                          the filter, fitted on the glove skin):
                            notice   the right hand, just off the cigarette, stops short (hesitation)
                            take     it comes back open, the lips holding the cigarette (it rolls about its own axis there to
                                     the pinch's roll, a round shaft: nothing else moves), closes on the filter, draws it out
                            present  held low in the foreground, side on, turned so the light runs along it, and back
                            read     up close, the stamp square on to the eye in the lower middle of the screen
                            toss     a flick of the wrist and fingers: one end-over-end flip in the screen's plane, filter up
                                     first, on a real parabola (gravity at the default pace), caught in the same pinch a
                                     centimetre lower; the hand follows through and gives with the catch
                            return   back into the lips, the fingers open, the hand back to the base clip's pose there
                          The left hand lowers its tool out of the way and brings it back up. Unlit throughout.
    after                 the base clip from GOLD_AT on, every key, event and tool timeline key LENGTH later

GOLD_AT is 0.01 s after the lips have the cigarette (style.right_lips: 0.92 s), the hand still closed on it. Every
light-up passes it before its strike or flick, so nothing burns during the reveal, and the interlude starts and ends on the
base clip's own pose there (the cigarette in the lips at its own pose): both seams are continuous by construction.

Replaced (2026-11-27 audit .work/audit27/after6.txt): the old interlude slid the cigarette between the V and a frozen
bone-built pinch on an interpolated path and passed it round four fingers on a scripted path: floating (fewer than two
fingers touching) on 63 of 115 frames, fingers 3.6 mm inside it, a 58 deg wrist at its last look, the left index in the
right palm at 2.1 s.

The held poses are searched (position, direction, roll) for: the cigarette seen side on and not behind the fingers, an
easy right wrist, the right hand clear of the left (each clip's own left hand, lowered). The stamp's place round the
cigarette (CigaretteArt.GoldStampU) is the side that faces the eye in the read pose, and its letters run the way that
reads left to right there: both reported ("stamp u", "text to tip") to copy into CigaretteArt.Gold.cs.
"""
import math

import numpy as np

import choreo
import rigfk
import stall
import style_classic
from style_classic import (CIG_OPEN, CIG_SPREAD, Track, ease, key, lerp_curls, nrm, rot_z, turned, with_)
from timeline import Timeline

# 2026-11-29 (Joel: jittery placing it in the mouth and withdrawing): the interlude starts while the hand still HOLDS the
# cigarette in the lips, so both releases are its own: open on it, then one move away. It used to cut in 0.14 s into the base
# clip's quick release and freeze that mid-move 0.2 s later (31 mm a frame to 0), and the way off after the toss stopped and
# started three times (22, 5, 29, 8, 20 mm a frame).
GOLD_AT = 0.93
PACE = 0.9                       # the F12 "Animation pace" default: game seconds = clip seconds / PACE
G_CLIP = 9.81 / PACE ** 2        # gravity in clip time
# interlude times (clip seconds from GOLD_AT)
OPENED = 0.22                    # the fingers are off it, the hand still there
OFF = 0.40                       # passing just clear of it
HESITATE = 0.82                  # the hand stops short on its way off the cigarette
BACK_AT, TAKE_OPEN, TAKE = 1.18, 1.46, 1.64     # past the filter's side, the open pinch at the filter, closed on it
REGRAB = TAKE                    # (framing.py's name)
D_ = 0.36                        # (everything up to the catch as it was, this much later)
OUT = 1.64 + D_                  # drawn out of the lips
SHOW = 2.24 + D_                 # held low in the foreground
TURN_TO, TURN_BACK = 2.62 + D_, 2.92 + D_
READ_IN, READ_OUT = 3.36 + D_, 4.66 + D_   # 1.3 clip s up close (Joel 2026-11-26: "hold it long enough to read")
WIND, RELEASE = 5.10 + D_, 5.26 + D_       # the toss: cocked low, flicked up and let go
FLIGHT_GAME = 0.20               # seconds in the air in game: one flip, ~5 cm up
FLIGHT = FLIGHT_GAME * PACE
CATCH = RELEASE + FLIGHT
SETTLE = CATCH + 0.24
TWIRL0, TWIRL1 = WIND, SETTLE    # (framing.py's names: the flourish)
BACK_VIA = 6.12 + D_             # through the show's roll on the way back (straight from the catch: 492 deg/s at the wrist)
NEAR_LIPS, LIPS = 6.86 + D_, 7.16 + D_
LET_GO = LIPS + 0.30             # settled there 0.08 s, then the fingers open, the hand still
AWAY = LET_GO + 0.20             # passing just clear of it
# (2026-12-03 raid, "almost slow motion": the 8 cm to the shield were stretched over ~1.5 s to land with the lighter, 3-5 cm/s. The hand goes
# at its own pace again and the lighter comes 0.58 s sooner: the left hand starts up as the right lets go, the interlude ends that much earlier)
R_THERE = AWAY + 0.66            # the hand at the base clip's resting pose (the shield)
LENGTH = round(AWAY + 0.28, 2)   # Ignition.GoldenExtraSeconds follows this
CATCH_MOVE = np.array([0.0, -0.012, 0.0])      # caught this much lower than it left (camera frame)
COM = 0.0386                     # the cigarette's middle from the carrier (m): it turns about this in the air
# Framing (Joel 2026-11-26: "too low, I have to freelook down to see it"): the shown and read cigarette sit in the lower
# middle of the screen looking straight ahead: the band of the cigarette's middle as the view's vertical tangent over the
# half-FOV tangent at FOV 65 (-1 bottom edge, 0 the horizon); -0.36..-0.24 is 0.62-0.68 of the screen from the top.
AIM_Y = (-0.36, -0.24)
TAN65 = math.tan(math.radians(65.0) / 2)
HIDDEN_W = 400.0                 # per share of the cigarette behind the fingers
WRIST_W = 8.0                    # per degree of flex past 40 / deviation past 25
# the left hand and its tool, out of the way below and left (-0.03, -0.075: the right palm met the left index on its way
# from the lips to the show, 9.9 mm at 2.6 s)
LEFT_DOWN = np.array([-0.15, -0.17, -0.03])     # (the shared read pose met the V light-ups' left hand, 24 mm)
# the stamp's ends along the cigarette (m from the filter end): CigaretteArt.StampCentreMm 13 +- StampHalfAlongMm 3.3 past
# the filter joint (2026-11-28: at 4 mm the fitted pinch's fingertips, 2.5-3.6 cm from the filter end, covered it)
STAMP_ALONG = (0.0282 + 0.0097, 0.0282 + 0.0163)


def _qaxis(axis, deg):
    a = nrm(np.asarray(axis, float))
    h = math.radians(deg) / 2
    return np.array([a[0] * math.sin(h), a[1] * math.sin(h), a[2] * math.sin(h), math.cos(h)])


# The sequences (Joel, 2026-12-03: a couple more; the first stays): "" read up close, the end-over-end toss; _b read, then rolled under the
# thumb over the index and back, never let go; _c turned in the wrist to catch the light, admired, then the same roll. The same length and the same
# way in and out, so nothing else (use time, light-up, disposal) knows which it is. _b and _c come after the mouth start only (bundle size).
KINDS = ("", "_b", "_c")
CATCH_TWIST = (38.0, 22.0)      # _c: deg the forearm turns the gold to the light, then back past where it was
ROLL_KEYS = ((5.42, 0.0), (5.72, 65.0), (6.02, -45.0), (6.30, 0.0))     # (u, deg about its own axis: the pads slide on it)
ROLL_IN, ROLL_OUT = 5.40, 6.32


def roll_at(u):
    for (a, x), (b, y) in zip(ROLL_KEYS, ROLL_KEYS[1:]):
        if a <= u < b:
            return x + (y - x) * ease((u - a) / (b - a))
    return 0.0


class Golden:
    kind = ""

    def __init__(self, style):
        self.style = style
        grip, curls, ty = style.cig_grips()["pinch"]
        spreads = {**CIG_SPREAD, **getattr(style, "GRIP_SPREADS", {}).get("pinch", {})}
        self.pinch = (grip, curls, spreads, ty)
        self.open_curls = lerp_curls(curls, CIG_OPEN, 0.7)
        self.report = {"grip": "fitted pinch"}
        self._poses = {}

    # --- helpers ----------------------------------------------------------------------------------------
    def _cig_points(self, pose, a, b, n=6):
        """Camera-frame points along the cigarette's axis between a and b (m from the carrier)."""
        rig = self.style.rig
        return [rig.to_cam(pose[0] + rigfk.qrot(pose[1], np.array([0.0, 0.0, a + (b - a) * k / (n - 1)]))) for k in range(n)]

    def _attach(self, h):
        rig = self.style.rig
        g = self.pinch[0]
        return choreo.attach(rig, rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), *g)

    def _open(self, h, k=1.0):
        """h with the pinch opened (k 1: fully, the thumb off the filter)."""
        ty = self.pinch[3]
        return with_(h, curls=lerp_curls(self.pinch[1], self.open_curls, k) if k < 1 else dict(self.open_curls),
                     thumb_y=ty * (1.0 - 0.4 * k))

    def _avoid(self, l_pts):
        s = self.style

        def avoid(h):
            pts = np.asarray(s.hand_points_cam("R", h))
            d = float(np.min(np.linalg.norm(pts[:, None, :] - l_pts[None, :, :], axis=2)))
            return 3000.0 * max(0.0, 0.07 - d)
        return avoid

    def _hold(self, at_list, dirs, l_pts, near_stamp=False, ref=None, aim=None, side_on_max=0.35, side_on_w=120.0):
        """The best (cost, hand, prop pose, hidden) over spots, directions and rolls, in the pinch: an easy wrist, the
        cigarette (or its stamp) not behind the fingers and side on to the eye, clear of the left hand."""
        s = self.style
        rig = s.rig
        best = None
        a, b = STAMP_ALONG if near_stamp else (0.03, 0.074)
        g, curls, spreads, ty = self.pinch
        clear = self._avoid(l_pts)

        def hidden_of(h, pose):
            pts = np.asarray(s.hand_points_cam("R", h))
            cig = self._cig_points(pose, a, b)
            return sum(s.occludes(pts, p, 1.5, 0.012) > 0.0 for p in cig) / len(cig)

        def avoid(h):
            # the roll round the cigarette is chosen with the view in mind: fingers in front of it cost here, not after
            return clear(h) + HIDDEN_W * hidden_of(h, self._attach(h))

        for at in at_list:
            for d_ in dirs:
                d_ = nrm(np.asarray(d_, float))
                dr = rig.dir_to_root(d_)
                if np.linalg.norm(np.cross(dr, np.asarray(s.right, float))) < 1e-3:
                    continue                 # along the roll reference: no roll defined (a NaN pose)
                rot = rot_z(dr, s.right)
                c, h, pose = s.held("R", rig.to_root(np.asarray(at, float)), rot, g, curls, spreads,
                                    thumb_y=ty, ref=ref, ref_weight=0.3, avoid=avoid)
                h = with_(h, thumb_y=ty)
                hidden = hidden_of(h, pose)
                cig = self._cig_points(pose, a, b)
                mid = np.asarray(cig[len(cig) // 2])
                side_on = abs(float(np.dot(nrm(mid), d_)))          # 0: across the view, 1: pointing at the eye
                fl, dv, _ = s.wrist("R", h)
                # a presenting hand stays easy (the shared comfort cost barely charges below 60 deg of flex)
                cost = c + side_on_w * max(0.0, side_on - side_on_max) + WRIST_W * (max(0.0, abs(fl) - 40.0) + max(0.0, abs(dv) - 25.0))
                if aim is not None:
                    ny = float(mid[1]) / (float(mid[2]) * TAN65)
                    cost += 600.0 * (max(0.0, aim[0] - ny) + max(0.0, ny - aim[1]))
                if best is None or cost < best[0]:
                    best = (cost, h, pose, hidden)
        return best

    # --- poses -------------------------------------------------------------------------------------------
    def poses(self, l_low, r_let_go, lips):
        """The take / show / turned / read / toss hands for a clip whose left hand is l_low during the interlude, whose
        right hand leaves the lips at r_let_go and whose cigarette is in the lips at `lips` (pos, rot)."""
        # one set of poses for every light-up: the stamp sits on one side of the cigarette (GoldStampU), so there is one read
        # pose; each light-up's own left hand is cleared by clear_keys
        key_ = "all"
        if key_ in self._poses:
            return self._poses[key_]
        s = self.style
        rig = s.rig
        l_pts = np.asarray(s.hand_points_cam("L", l_low))
        # the pinch on the filter as the pinch startup puts it there. Whatever grip lit it, the cigarette already lies the
        # same way round in the lips (Style.canon_roll), so nothing turns it to show the stamp (Joel, 2026-11-28)
        was = s.held_grip
        s.using("pinch")
        take, _, (_, lip_rot) = s.grip_mouth(0.0, s.lip_dir_light)
        s.using(was)
        dirs = []
        for az in (-60, -40, -20, 0, 20, 40, 60):
            for el in (-20, 0, 20, 40):
                ra, re = math.radians(az), math.radians(el)
                dirs.append((-math.cos(re) * math.cos(ra), math.sin(re), math.cos(re) * math.sin(ra)))
        show = self._hold([(x, y, 0.26) for x in (0.03, 0.06, 0.09) for y in (-0.075, -0.06, -0.045)], dirs, l_pts, ref=take,
                          aim=AIM_Y)
        # turned: the same spot, the cigarette swung 25 deg about the view's vertical (the light runs along it)
        show_dir = rig.dir_to_cam(rigfk.qrot(show[2][1], np.array([0.0, 0.0, 1.0])))
        turned_ = self._hold([rig.to_cam(show[2][0]) + np.array([0.0, 0.006, -0.004])],
                             [rigfk.qrot(_qaxis((0.0, 1.0, 0.0), 25.0), show_dir)], l_pts, ref=show[1])
        # read: up close, the stamp in AIM_Y and nearer square on to the eye
        read = self._hold([(x, y, z) for x in (0.0, 0.025, 0.05) for y in (-0.04, -0.025, -0.01) for z in (0.175, 0.19)], dirs,
                          l_pts, near_stamp=True, ref=show[1], aim=AIM_Y, side_on_max=0.2, side_on_w=300.0)
        # the toss: across the view (it flips in the screen's plane), a little further out and low, so the flip stays on
        # screen; near the read's roll (no spin of the hand round the cigarette between them)
        across = [d for d in dirs if abs(d[2]) < 0.45]
        toss = self._hold([(x, y, z) for x in (0.02, 0.05) for y in (-0.085, -0.07) for z in (0.25, 0.28)], across, l_pts,
                          ref=read[1], side_on_max=0.15, side_on_w=300.0)
        out = {"take": take, "lip_rot": lip_rot, "show": show, "turned": turned_, "read": read, "toss": toss}
        self._flight_plan(out)
        # the stamp's place round the cigarette: the side facing the eye in the read pose; its letters toward the tip
        # if the tip is on the right there
        pos, rot = read[2]
        mid = pos + rigfk.qrot(rot, np.array([0.0, 0.0, sum(STAMP_ALONG) / 2]))
        eye_local = rigfk.qrot(choreo.qinv(rot), rig.to_root(np.zeros(3)) - mid)
        stamp_u = (math.atan2(eye_local[1], eye_local[0]) / (2 * math.pi)) % 1.0
        tip_right = float(rig.dir_to_cam(rigfk.qrot(rot, np.array([0.0, 0.0, 1.0])))[0]) > 0.0
        self.report["take wrist"] = [float(x) for x in s.wrist("R", take)]
        self.report.update({k + " wrist": [float(x) for x in s.wrist("R", out[k][1])] for k in ("show", "turned", "read", "toss")})
        self.report.update({k + " hidden": round(out[k][3], 2) for k in ("show", "turned", "read", "toss")})
        self.report.update({"stamp u": round(stamp_u, 3), "text to tip": tip_right,
                            "read distance cm": round(float(np.linalg.norm(rig.to_cam(mid))) * 100, 1)})
        self.report.setdefault("stamp u per left hand", []).append(round(stamp_u, 3))
        self._poses[key_] = out
        return out

    # --- the toss ----------------------------------------------------------------------------------------
    def _flight_plan(self, P):
        """The hands for the toss and the cigarette's flight between RELEASE and CATCH: the centre of mass on a parabola,
        one full turn (so it lands as it left) about the axis across the cigarette and the view, filter up first."""
        s = self.style
        rig = s.rig
        toss = P["toss"][1]
        wind = turned(toss, flex=-12.0, move=(0.0, -0.035, 0.004))          # cocked low, tips back
        rel = turned(toss, flex=8.0, move=(0.0, 0.025, 0.0))                 # flicked up: let go here
        catch = with_(rel, move=tuple(CATCH_MOVE))
        p0, q0 = self._attach(rel)
        p1, q1 = self._attach(catch)
        axis = rigfk.qrot(q0, np.array([0.0, 0.0, 1.0]))
        c0 = np.asarray(p0) + axis * COM
        c1 = np.asarray(p1) + axis * COM
        up = nrm(rig.dir_to_root(np.array([0.0, 1.0, 0.0])))
        view = nrm(c0 - rig.to_root(np.zeros(3)))
        # turning about the line of sight (squared off the cigarette's axis): it stays side on, the flip drawn in the screen's
        # plane (2026-11-28: about axis x view it swung end on to the eye half way round)
        spin = nrm(view - axis * float(np.dot(view, axis)))
        # the sense that lifts the filter end (the carrier side, -axis from the centre) first
        filt = -axis * COM
        if float(np.dot(rigfk.qrot(_qaxis(spin, 10.0), filt) - filt, up)) < 0.0:
            spin = -spin
        # drawn gravity (a camera-frame vector through the squash, not a direction scaled in the root)
        g = rig.cam_axes @ np.array([0.0, -G_CLIP, 0.0]) / choreo.SQ
        v0 = (c1 - c0 - 0.5 * g * FLIGHT ** 2) / FLIGHT
        self.flight = {"c0": c0, "v0": v0, "g": g, "q0": np.asarray(q0, float), "spin": spin}
        peak = float(np.dot(v0, up)) ** 2 / (2 * G_CLIP)
        self.report["toss"] = {"peak cm": round(peak * 100, 1), "launch m/s (game)": round(float(np.linalg.norm(v0)) * PACE, 2),
                               "turns/s (game)": round(1.0 / FLIGHT_GAME, 1)}
        P["wind"], P["release"], P["catch"] = wind, rel, catch

    def flight_pose(self, u):
        """The cigarette's carrier pose (root frame) at interlude time u in the air."""
        f = self.flight
        tau = min(max(u - RELEASE, 0.0), FLIGHT)
        c = f["c0"] + f["v0"] * tau + 0.5 * f["g"] * tau * tau
        w = tau / FLIGHT
        q = rigfk.qmul(_qaxis(f["spin"], 360.0 * w), f["q0"])
        return c - rigfk.qrot(q, np.array([0.0, 0.0, COM])), q

    # --- keys --------------------------------------------------------------------------------------------
    def right_keys(self, r_hold, r_open, r_join, P):
        """The right hand through the interlude: from the base clip's hand holding the cigarette in the lips (r_hold; r_open: the
        same hand opened) to its rest after its own release (r_join)."""
        s = self.style
        take, show, turned_, read = P["take"], P["show"][1], P["turned"][1], P["read"][1]
        wind, rel, catch = P["wind"], P["release"], P["catch"]
        take_open = self._open(take)
        # just clear of it, the way the pinch's own light-up leaves it (off along the back of the hand)
        clear = lambda h: with_(h, move=tuple(-nrm(h.palmar) * 0.02 + np.array([0.006, -0.012, -0.004])))
        out = s.near_lips(take, 0.03)
        caught = with_(catch, move=(0.0, -0.012, 0.0))                       # gives with the catch
        off = clear(r_open)
        keys = self._right_keys(r_hold, r_open, r_join, P, take, show, turned_, read, wind, rel, catch, take_open, clear, out, caught, off)
        if self.kind:
            roll = P["toss"][1]

            def rub(deg):
                # the thumb and the index slide past each other by about what it rolls
                c = dict(roll.curls)
                c[1] = tuple(np.asarray(c[1], float) + np.array([0.0, 0.05, 0.03]) * deg)
                c[2] = tuple(np.asarray(c[2], float) - np.array([0.0, 0.04, 0.02]) * deg)
                return turned(with_(roll, curls=c), twist=0.06 * deg)
            keys = [k for k in keys if k[0] <= READ_OUT + 1e-6 or k[0] > SETTLE + 1e-6]
            keys += [key(ROLL_IN, roll, "smooth")] + [key(t, rub(d), "smooth") for t, d in ROLL_KEYS[1:]]
        if self.kind == "_c":
            keys = [k for k in keys if k[0] <= TURN_TO + 1e-6 or k[0] >= ROLL_IN - 1e-6]
            # (2026-12-04, Joel: "Catch the Light" and "Read and Toss" looked the same: +-16 deg of twist didn't read. Now the forearm turns
            # the gold over to the light and back past where it was, the wrist's flex kept small: the turn is the forearm's)
            keys += [key(TURN_TO + 0.55, turned(show, twist=-CATCH_TWIST[0], flex=4.0), "smooth"), key(TURN_TO + 1.10, turned(show, twist=CATCH_TWIST[1], flex=-3.0), "smooth"),
                     key(TURN_TO + 1.62, with_(turned_, move=(0.0, 0.004, -0.006)), "smooth"), key(TURN_TO + 1.95, with_(turned_, move=(0.0, 0.005, -0.006)), "smooth")]
        return sorted(keys, key=lambda k: k[0])

    def _right_keys(self, r_hold, r_open, r_join, P, take, show, turned_, read, wind, rel, catch, take_open, clear, out, caught, off):
        s = self.style
        return [key(0.0, r_hold), key(0.04, r_hold), key(OPENED, r_open, "smooth"),
                key(OFF, off, "pass"),
                key(HESITATE, s.withdrawn(off, take_open), "smooth"), key(HESITATE + 0.10, s.withdrawn(off, take_open)),
                key(BACK_AT, clear(take_open), "pass"),
                key(TAKE_OPEN, take_open, "smooth"), key(TAKE, take), key(TAKE + 0.1, take),
                key(OUT, out, "pass"),
                key(SHOW, show, "smooth"), key(TURN_TO, turned_, "smooth"), key(TURN_BACK, show, "smooth"),
                key(READ_IN, read, "smooth"), key(READ_OUT, with_(read, move=(0.0, 0.002, 0.003)), "smooth"),
                key(WIND, wind, "smooth"), key(RELEASE, rel, "pass"),
                # the fingers spring open as it leaves; the hand follows through up and comes back under it, open
                key(RELEASE + 0.034, self._open(with_(rel, move=(0.0, -0.004, 0.0))), "out"),
                key(CATCH - 0.034, self._open(with_(catch, move=(0.0, -0.004, 0.0))), "smooth"),
                key(CATCH, catch, "smooth"), key(CATCH + 0.12, caught, "smooth"),
                key(SETTLE, with_(catch, move=(0.0, -0.006, 0.0)), "smooth"),
                key(BACK_VIA, P["show"][1], "smooth"),
                key(NEAR_LIPS, s.near_lips(take), "pass"), key(LIPS, take), key(LIPS + 0.08, take),
                key(LET_GO, take_open, "smooth"), key(AWAY, clear(take_open), "pass"),
                # there first, then the left hand brings its tool back up past it (both at once: no clear path)
                key(R_THERE, r_join, "smooth")]

    def cigarette_at(self, u, lips, lip_rot):
        """Who holds the cigarette at interlude time u: the lips (pose) before TAKE and from LIPS on, rolling about its own
        axis between the base clip's roll and the pinch's; the pinch from TAKE to RELEASE and from CATCH to LIPS; the air
        between RELEASE and CATCH."""
        pos, rot = np.asarray(lips[0], float), np.asarray(lips[1], float)
        if u < TAKE:
            return ("pose", pos, rot)
        if u >= LIPS:
            return ("pose", pos, rot)
        if self.kind:
            g = self.pinch[0]
            return ("hand", "R", (g[0], rigfk.qmul(np.asarray(g[1], float), rigfk.qaxis((0.0, 0.0, 1.0), roll_at(u)))))
        if RELEASE <= u < CATCH:
            p, q = self.flight_pose(u)
            return ("pose", p, q)
        return ("hand", "R", self.pinch[0])

    def left_at(self, l0, u):
        """The base clip's left hand at GOLD_AT, its tool lowered out of the way from the start (it is by the mouth when the
        right hand comes back for the cigarette) and brought back up at the end."""
        w = ease(min(1.0, max(0.0, (u - 0.05) / 0.5)), "smooth") * (1.0 - ease(min(1.0, max(0.0, (u - (LENGTH - 0.75)) / 0.72)), "smooth"))
        return with_(l0, move=tuple(LEFT_DOWN * w))


# clearances on the bone points (the skin is ~1-1.5 cm off them): the right hand to the cigarette's axis when it isn't
# holding it, and to the left hand and its tool
CLEAR_CIG, CLEAR_LEFT = 0.021, 0.038     # (0.017, 0.032 left one thickest-glove frame of each, 3-7 mm)
TOOL_PTS = ((0.0, 0.0, 0.0), (0.0, 0.0, 0.03), (0.0, 0.0, 0.06), (0.012, 0.0, 0.03), (-0.012, 0.0, 0.03))


def _seg_dist(pts, seg):
    a, b = seg
    ab = b - a
    t = np.clip(((pts - a) @ ab) / float(ab @ ab), 0.0, 1.0)
    return np.linalg.norm(pts - (a + t[:, None] * ab), axis=1)


def _margin(style, track, obstacles, t0, t1, step=1.0 / 30.0):
    """The worst clearance (m past the limits; negative: too close) of the right hand between t0 and t1, and when."""
    worst, at = 1.0, None
    u = t0 + step
    while u < t1 - 1e-6:
        R = np.asarray(style.hand_points_cam("R", track.at(u)))
        left, seg = obstacles(u)
        m = float(np.min(np.linalg.norm(R[:, None, :] - left[None, :, :], axis=2))) - CLEAR_LEFT
        if seg is not None:
            m = min(m, float(np.min(_seg_dist(R, seg))) - CLEAR_CIG)
        if m < worst:
            worst, at = m, u
        u += step
    return worst, at


def _max_turn(style, track, t0, t1, step=1.0 / 30.0):
    """The palm's fastest turn between t0 and t1 (deg/s)."""
    rig = style.rig
    worst, prev, u = 0.0, None, t0
    while u <= t1 + 1e-6:
        h = track.at(u)
        q = choreo.palm_rotation(rig, h.fingers, h.palmar)
        if prev is not None:
            d = abs(float(np.dot(q, prev)))
            worst = max(worst, 2.0 * math.degrees(math.acos(min(1.0, d))) / step)
        prev, u = q, u + step
    return worst


# m/s, and m of clearance per m/s over it: a via point squeezed into 0.1 s was free, and the pinch's way back to the
# cigarette whipped at 4 m/s, partly on screen (2026-11-28 raid)
SPEED_OK, SPEED_COST = 2.2, 0.03


def _max_speed(track, t0, t1):
    P = np.array([track.at(float(t)).pos for t in np.arange(t0, t1 + 1e-6, 1.0 / 60.0)])
    return float(np.linalg.norm(np.diff(P, axis=0), axis=1).max() * 60.0) if len(P) > 1 else 0.0


# m of clearance per degree of the worst wrist past comfort (the limits the build reports): unscored, the cupped hand came back
# to the cigarette bent 83 deg and 71 deg sideways
WRIST_COST = 0.0008
WRIST_OK = (72.0, 38.0, 95.0)


def _wrist_past(style, track, t0, t1):
    worst = 0.0
    for t in np.arange(t0, t1 + 1e-6, 1.0 / 20.0):
        w = style.wrist("R", track.at(float(t)))
        worst = max(worst, sum(max(0.0, abs(float(x)) - lim) for x, lim in zip(w, WRIST_OK)))
    return worst


# a via point that carries the hand against the face or past the screen's right edge (2026-11-29: 8 cm from the eye, 1.55 screen
# widths across) costs too; low is fine, a hand leaves the view downward
VIEW_COST = 0.4


VIA_GAP = 0.10
JERK_OK, JERK_COST = 0.6, 0.06      # m/s of velocity change in a frame, and m of clearance per m/s over it


def _max_jump(track, t0, t1):
    P = np.array([track.at(float(t)).pos for t in np.arange(t0 - 2.0 / 30.0, t1 + 3.0 / 30.0, 1.0 / 30.0)])
    return float(np.linalg.norm(np.diff(P, 2, axis=0), axis=1).max() * 30.0) if len(P) > 2 else 0.0


def _out_of_view(track, t0, t1):
    worst = 0.0
    for t in np.arange(t0, t1 + 1e-6, 1.0 / 30.0):
        x, _, z = track.at(float(t)).pos
        worst = max(worst, 0.13 - float(z), float(x) - max(0.16, 0.75 * float(z)))
    return worst


TURN_OK = 400.0                  # deg/s: the light-up audit's wrist-flip line


def clear_keys(style, keys, obstacles):
    """Each move between two keys (0.15 s or longer) that brings the right hand too near the left hand, its tool or the
    cigarette in the lips gets a via key: the hand where the move would have it then, shifted (camera frame, up to 6 cm)
    to the clearest path (2026-11-28 contact check: the right palm met the left index and the lighter on the way down
    from the lips and on the way to the base's resting pose; the fingers crossed the cigarette reaching for the filter)."""
    keys = list(keys)
    done = []
    i = 0
    offs = [np.array([x, y, z]) for x in (-0.09, -0.06, -0.03, 0.0, 0.03, 0.06, 0.09) for y in (-0.09, -0.06, -0.03, 0.0, 0.03, 0.06)
            for z in (-0.04, 0.0, 0.04)]
    while i < len(keys) - 1:
        t0, t1 = keys[i][0], keys[i + 1][0]
        if t1 - t0 >= 0.15:
            worst, at = _margin(style, Track(keys, flow=True), obstacles, t0, t1)
            # (a via key just beside another is a kink: 2026-11-29, 282 cm/s in one frame)
            at = None if at is None else min(max(at, t0 + VIA_GAP), t1 - VIA_GAP) if t1 - t0 >= 2.0 * VIA_GAP else 0.5 * (t0 + t1)
            if worst < 0.0:
                mid = Track(keys, flow=True).at(at)
                best = (worst, None)
                for o in offs:
                    stall.touch()
                    if not o.any():
                        continue
                    trial = keys[:i + 1] + [key(at, with_(mid, move=tuple(o)), "pass")] + keys[i + 1:]
                    tr = Track(trial, flow=True)
                    # a via point that bunches the hand's turn into a wrist flip costs too (2026-11-28: 633 deg/s)
                    m = _margin(style, tr, obstacles, t0, t1)[0] - 0.05 * float(np.linalg.norm(o))
                    if m <= best[0]:
                        continue                 # (what follows only takes away)
                    m = (m - 0.0001 * max(0.0, _max_turn(style, tr, t0, t1) - TURN_OK)
                         - SPEED_COST * max(0.0, _max_speed(tr, t0, t1) - SPEED_OK)
                         - WRIST_COST * _wrist_past(style, tr, t0, t1) - VIEW_COST * _out_of_view(tr, t0, t1)
                         - JERK_COST * max(0.0, _max_jump(tr, t0, t1) - JERK_OK))
                    if m > best[0]:
                        best = (m, o)
                if best[1] is not None:
                    keys.insert(i + 1, key(at, with_(mid, move=tuple(best[1])), "pass"))
                    done.append((round(t0, 2), round(at, 2), [round(float(x) * 100) for x in best[1]], round(worst * 100, 1), round(best[0] * 100, 1)))
                    i += 2
                    continue
        i += 1
    return keys, done


def join_time(frame, step=1.0 / 30.0):
    """Seconds after GOLD_AT when the base clip's right hand has come to rest off the lips (palm under 1.5 cm/s), within
    0.2..1.0 s; 0.6 if it never does."""
    prev = frame(GOLD_AT + 0.33)[0]["R"].pos
    t = 0.33 + step
    while t <= 1.13:
        cur = frame(GOLD_AT + t)[0]["R"].pos
        if np.linalg.norm(cur - prev) / step < 0.015:
            return t
        prev, t = cur, t + step
    return 0.73


def shift_timeline(tl, at, by):
    out = Timeline()
    out.grip, out.grip2 = tl.grip, tl.grip2
    out.drop = None if tl.drop is None else (tl.drop + by if tl.drop > at else tl.drop)
    for (part, ch), ks in tl.channels.items():
        out.channels[(part, ch)] = [(t + by if t > at else t, v) for t, v in ks]
    return out


def golden_clip(style, gold, base, name=None, base_name=None):
    """The base clip (length, frame, events, blend_in, blend_out) with the interlude at GOLD_AT. name/base_name: the clip
    names, to carry the tool clips' timeline, moments, grips and lips window over (shifted) for the checks."""
    length, frame, events, blend_in, blend_out = base
    hands0, props0, flags0, dip0 = frame(GOLD_AT)       # (the fingers open from 0.92: still closed on it here)
    # (a cupped startup's lips are still raising it here: the pose they raise it to, the one every light-up has at the flame)
    lips = ("pose",) + tuple(style.lips_track(99.0)(2.0)[1:]) if style.held_grip == "cupped" else props0["cigarette"]
    if style.held_grip == "cupped":
        lips = ("pose", lips[1], rigfk.qmul(np.asarray(lips[2], float), rigfk.qaxis((0.0, 0.0, 1.0), style.canon_roll()["cupped"])))
    if lips[0] != "pose":
        raise ValueError(f"{base_name}: the cigarette isn't in the lips at {GOLD_AT} s")
    l_low = with_(hands0["L"], move=tuple(LEFT_DOWN))
    P = gold.poses(l_low, hands0["R"], (lips[1], lips[2]))
    # where the base clip's right hand comes to rest after its own release: the interlude ends there and holds it while
    # the base replays its first `join` s (rising off the lips), so nothing moves at the seam (ending on the release pose and
    # leaving again: 438 deg/s and a 73 cm/s jump there)
    join = join_time(frame)
    r_join = frame(GOLD_AT + join)[0]["R"]
    r_open = style.r_at_mouth(style_classic.DIP_LIGHT, style.placed_dir(), CIG_OPEN, style_classic.CIG_OPEN_SPREAD)[0]
    keys = gold.right_keys(hands0["R"], r_open, r_join, P)
    # (it arrives a little before the lighter, as in the plain light-ups; stretched to arrive with it, it crawled: see R_THERE)
    if LENGTH + join > keys[-1][0] + 1e-6:
        keys = keys + [key(LENGTH + join, r_join)]
    elif LENGTH + join < keys[-1][0]:
        keys = keys[:-1] + [key(LENGTH + join, r_join, "smooth")]
    lighter0 = props0.get("lighter")

    def obstacles(u):
        """What the right hand must stay clear of at interlude time u: the left hand (as left_at moves it), the tool in
        it, and the cigarette while the right hand isn't holding it (in the lips)."""
        lh = gold.left_at(hands0["L"], u)
        pts = list(style.hand_points_cam("L", lh))
        if lighter0 is not None and lighter0[0] == "hand" and flags0.get("lighter"):
            lp, lq = choreo.attach(style.rig, style.rig.to_root(lh.pos), choreo.palm_rotation(style.rig, lh.fingers, lh.palmar), *lighter0[2])
            pts += [style.rig.to_cam(lp + rigfk.qrot(lq, np.array(o))) for o in TOOL_PTS]
        cig = gold.cigarette_at(u, (lips[1], lips[2]), P["lip_rot"])
        seg = None
        # (not while the hand closes on it at the lips or lets go of it there: touching it is the point)
        at_lips = u <= OFF or BACK_AT <= u <= OUT or NEAR_LIPS <= u <= AWAY
        if cig[0] == "pose" and not (RELEASE <= u < CATCH and not gold.kind) and not at_lips:
            a = np.asarray(cig[1]); q = np.asarray(cig[2])
            seg = (style.rig.to_cam(a), style.rig.to_cam(a + rigfk.qrot(q, np.array([0.0, 0.0, 0.084]))))
        return np.asarray(pts), seg

    keys, cleared = clear_keys(style, keys, obstacles)
    gold.report.setdefault("cleared", []).append(cleared)
    right = Track(keys, flow=True)
    gold.report.setdefault("join s", []).append(round(join, 2))
    tl2 = None
    timelines = getattr(style, "timelines", {})
    tool = None
    for k in list(timelines):
        if base_name and k in (base_name, base_name.replace("smoker_start_", ""), base_name.split("_")[2] if base_name.count("_") > 1 else ""):
            tool = k
    moments = [GOLD_AT + u for u in (HESITATE, TAKE, SHOW, TURN_TO, READ_IN, (READ_IN + READ_OUT) / 2, WIND, RELEASE,
                                     RELEASE + FLIGHT / 2, CATCH, SETTLE, LIPS)]
    if tool is not None:
        tl2 = shift_timeline(timelines[tool], GOLD_AT, LENGTH)
        style.timelines[name] = tl2
        style.tool_grips[name] = style.tool_grips[tool]
        style.moments[name] = ([t for t in style.moments.get(tool, []) if t <= GOLD_AT] + moments
                               + [t + LENGTH for t in style.moments.get(tool, []) if t > GOLD_AT])
        if hasattr(style, "contact_times") and tool in style.contact_times:
            style.contact_times[name] = [t + LENGTH if t > GOLD_AT else t for t in style.contact_times[tool]]
    lw = getattr(style, "lips_window", {}).get(base_name)
    if lw is not None:
        style.lips_window[name] = [(lw[0], GOLD_AT + TAKE), (GOLD_AT + LIPS, lw[1] + LENGTH)]
    # the toss in the air: the audits leave it out of the held phases (grip_audit.phases_for)
    if not gold.kind:
        style.golden_air = (GOLD_AT + RELEASE, GOLD_AT + CATCH)

    style_grip, kind = style.held_grip, gold.kind

    def gframe(t):
        if t < GOLD_AT:
            return frame(t)
        if t >= GOLD_AT + LENGTH:
            out = frame(t - LENGTH)
            if t < GOLD_AT + LENGTH + join:
                hands = dict(out[0])
                hands["R"] = right.at(t - GOLD_AT)
                out = (hands,) + tuple(out[1:])
            if style_grip == "cupped" and t - LENGTH < 1.6 and out[1]["cigarette"][0] == "pose":
                props = dict(out[1])
                props["cigarette"] = lips
                out = (out[0], props) + tuple(out[2:])
            return out
        u = t - GOLD_AT
        hands = {"R": right.at(u), "L": gold.left_at(hands0["L"], u)}
        props = dict(props0)
        keep, gold.kind = gold.kind, kind        # (called later too, when another sequence may be being built)
        props["cigarette"] = gold.cigarette_at(u, (lips[1], lips[2]), P["lip_rot"])
        gold.kind = keep
        if u < 0.9 and style_grip == "cupped":
            # the lips raise it once the fingers are off it (in the base clip they leave sooner)
            props["cigarette"] = frame(max(GOLD_AT, t - 0.36))[1]["cigarette"]
        return hands, props, dict(flags0), dip0

    ev = []
    for e in events:
        if e[1] == "SmokerTimeline" and tl2 is not None:
            ev.append((e[0], e[1], tl2.spec()) + tuple(e[3:]))
        else:
            ev.append((e[0] + LENGTH if e[0] > GOLD_AT else e[0],) + tuple(e[1:]))
    bo = None if blend_out is None else (blend_out[0] + LENGTH, blend_out[1] + LENGTH)
    return length + LENGTH, gframe, ev, blend_in, bo
