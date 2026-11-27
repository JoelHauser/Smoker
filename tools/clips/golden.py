"""The golden cigarette's light-up (Joel, 2026-11-25; HANDOFF.md "Joel's golden prompt"): any light-up clip, paused
just before the ignition, a reveal, a close look at the SPT stamp and a finger twirl inserted, then the same clip
resumed where it stopped.

    0 .. GOLD_AT          the base clip as it is: the cigarette to the lips, the tool brought up
    GOLD_AT .. + LENGTH   the interlude: the right hand stops on its way off the cigarette (hesitation), takes it back
                          out of the lips, holds it low in the foreground (the gold side on to the eye), a wrist turn
                          so the light runs along it, brings it up close to read the stamp (Joel: "bring it close to
                          the screen to read it"), back down, one twirl between the index and middle fingers (the
                          thumb steadying it half way), caught back in the V, a last look, back into the lips. The
                          left hand lowers its tool out of the way and brings it back up
    after                 the base clip from GOLD_AT on, every key, event and tool timeline key LENGTH later

GOLD_AT is the moment the right hand lets go of the cigarette at the lips (style.right_lips: r_release at 1.06 s). Every
light-up passes it before its strike, flick or match pick, so nothing is burning and no match is out during the trick,
and the interlude starts and ends on the base clip's own pose there: both seams are continuous by construction.

The held poses are searched (position, direction, roll) for: the cigarette seen side on and not behind the fingers,
an easy right wrist, and the right hand clear of the left (each clip's own left hand, lowered). The stamp's place round
the cigarette (CigaretteArt.GoldStampU) is the side that faces the eye in the read pose, and its letters run the way
that reads left to right there: both reported ("stamp u", "text to tip") to copy into CigaretteArt.cs.

The twirl: the cigarette pivots end over end about the point between the index and middle fingers' first phalanges,
in the plane of the gap it sits in (the fingers' direction and its own axis), the V opening a little and the thumb
coming in under it half way round. 360 degrees, so it ends exactly in the V grip, filter toward the mouth.
"""
import math

import numpy as np

import choreo
import rigfk
from style_classic import (CIG_CURLS, CIG_GRIP, CIG_OPEN, CIG_OPEN_SPREAD, CIG_SPREAD, CIG_THUMB_Y, DIP_LIGHT, LIP_DIR_LIGHT,
                           Track, ease, key, nrm, rot_z, turned, with_)
from timeline import Timeline

GOLD_AT = 1.06
# interlude times (seconds from GOLD_AT)
HESITATE = 0.32          # the hand stops short on its way off the cigarette
REGRAB_OPEN, REGRAB = 0.58, 0.72
SHOW = 1.40              # held low in the foreground
TURN_TO, TURN_BACK = 1.80, 2.10
# up close to read the stamp, held 1.3 clip s (~0.95 s at the light-ups' 1.38x; Joel 2026-11-26: "hold it long enough
# to read"; it was 0.75 clip s, ~0.5 s in game)
READ_IN, READ_OUT = 2.55, 3.85
_R = 0.55                        # what the longer read added: everything after it is that much later
BACK = 3.70 + _R
TWIRL0, TWIRL1 = 3.80 + _R, 5.60 + _R     # the fingerpass (Joel: "between all of the fingers", pen spinning)
TILT = 0.22                      # from the V to lying across the fingers, and back, at each end of it
CAUGHT = 5.85 + _R
LOOK = 6.07 + _R
NEAR_LIPS, LIPS, LET_GO = 6.45 + _R, 6.63 + _R, 6.77 + _R
LENGTH = 6.95 + _R               # Ignition.GoldenExtraSeconds follows this
# Framing (Joel 2026-11-26: "too low, I have to freelook down to see it"): the shown and read cigarette sit in the lower
# middle of the screen looking straight ahead. Band of the cigarette's middle, as the view's vertical tangent over the
# half-FOV tangent at FOV 65 (-1 bottom edge, 0 the horizon): -0.24..-0.36 is 0.62-0.68 of the screen from the top at
# FOV 65, 0.66-0.75 at FOV 50, 0.60-0.65 at FOV 75 (vertical FOV: the same at any aspect). Before: show 0.76, read 0.82
# (0.95 at FOV 50, the hand cut by the screen's bottom edge).
# 2026-11-27: raising this band to -0.30..-0.18 did not lift the read (it stayed 0.63 of the screen down), moved the
# stamp's side (stamp u 0.055 -> 0.028, CigaretteArt.GoldStampU) and folded the turn pose's wrist to -60: reverted; the
# golden interlude is re-authored in the 2026-11-27 visual pass
AIM_Y = (-0.36, -0.24)
TAN65 = math.tan(math.radians(65.0) / 2)
# the fingers for the pass: nearly straight, a little apart (gaps the cigarette can sit in), the thumb tucked
SPIN_CURLS = {1: (40, 30, 10), 2: (10, 12, 6), 3: (10, 12, 6), 4: (12, 14, 8), 5: (14, 16, 8)}
SPIN_SPREAD = {2: -10, 3: 0, 4: 8, 5: 16}
HOP = 0.010                      # how far the cigarette rides up over the back of the finger it passes round (m)
# lying across the fingers it rides on their backs (the hand is palm down to the eye): at the fingers' mid-thickness it
# was hidden under them for the whole pass, first person 5.3-6.3 s
ON_BACK = 0.012
LEFT_DOWN = np.array([-0.03, -0.075, 0.0])     # the left hand and its tool, out of the way below and left
STAMP_ALONG = (0.0282 + 0.0007, 0.0282 + 0.0073)    # the stamp's ends along the cigarette (m from the filter end)


def _qaxis(axis, deg):
    a = nrm(np.asarray(axis, float))
    h = math.radians(deg) / 2
    return np.array([a[0] * math.sin(h), a[1] * math.sin(h), a[2] * math.sin(h), math.cos(h)])


class Golden:
    def __init__(self, style):
        self.style = style
        s = style
        rig = s.rig
        self.r_mouth, self.lips = s.r_at_mouth(DIP_LIGHT, LIP_DIR_LIGHT)
        self.r_open = s.r_at_mouth(DIP_LIGHT, LIP_DIR_LIGHT, CIG_OPEN, CIG_OPEN_SPREAD)[0]
        # the twirl's pivot and axis in the palm's frame (fingers -X, palmar -Y): the point on the cigarette's axis
        # nearest the middle of the index's and middle finger's first phalanges, in the V grip's curls
        h = with_(s.relax, curls=dict(CIG_CURLS), spreads=dict(CIG_SPREAD), thumb_y=CIG_THUMB_Y)
        pts = s.hand_points_cam("R", h)
        pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
        inv = choreo.qinv(pr)
        to_palm = lambda p_cam: rigfk.qrot(inv, rig.to_root(p_cam) - pp)
        gap = (to_palm(pts[1 + 8 + 2]) + to_palm(pts[1 + 16 + 2])) / 2        # index / middle, half way along phalanx 1
        g_pos, g_rot = np.asarray(CIG_GRIP[0], float), np.asarray(CIG_GRIP[1], float)
        axis = rigfk.qrot(g_rot, np.array([0.0, 0.0, 1.0]))
        self.pivot = g_pos + axis * float(np.dot(gap - g_pos, axis))
        self.spin_axis = nrm(np.cross(np.array([-1.0, 0.0, 0.0]), axis))
        self.report = {"pivot from filter cm": round(float(np.dot(self.pivot - g_pos, axis)) * 100, 2)}
        # the fingerpass: the gaps between index|middle, middle|ring, ring|little half way along the first phalanges,
        # with the fingers as SPIN_* holds them
        hs = with_(s.relax, curls=dict(SPIN_CURLS), spreads=dict(SPIN_SPREAD), thumb_y=0.0)
        pts = s.hand_points_cam("R", hs)
        pp, pr = rig.to_root(hs.pos), choreo.palm_rotation(rig, hs.fingers, hs.palmar)
        inv = choreo.qinv(pr)
        to_palm = lambda p_cam: rigfk.qrot(inv, rig.to_root(p_cam) - pp)
        mids = {d: to_palm(pts[1 + 8 * (d - 1) + 2]) for d in (2, 3, 4, 5)}
        self.gaps = [(mids[2] + mids[3]) / 2, (mids[3] + mids[4]) / 2, (mids[4] + mids[5]) / 2]
        self.half_len = 0.0386                       # the cigarette held at its middle, like a pen
        self.v_axis = axis
        across = nrm(self.gaps[2] - self.gaps[0])
        self.across = across if float(np.dot(across, axis)) >= 0.0 else -across
        self.report["gaps cm apart"] = [round(float(np.linalg.norm(self.gaps[i + 1] - self.gaps[i])) * 100, 2) for i in (0, 1)]
        self._poses = {}

    # --- poses -------------------------------------------------------------------------------------------
    def _cig_points(self, pose, a, b, n=6):
        """Camera-frame points along the cigarette's axis between a and b (m from the filter end)."""
        rig = self.style.rig
        return [rig.to_cam(pose[0] + rigfk.qrot(pose[1], np.array([0.0, 0.0, a + (b - a) * k / (n - 1)]))) for k in range(n)]

    def _hold(self, at_list, dirs, l_pts, near_stamp=False, ref=None, grip=None, aim=None, side_on_max=0.35, side_on_w=120.0):
        """The best (cost, hand, prop pose) over filter spots, directions and rolls: an easy wrist, the cigarette (or
        its stamp) not behind the fingers and side on to the eye, clear of the left hand."""
        s = self.style
        rig = s.rig
        best = None
        a, b = STAMP_ALONG if near_stamp else (0.03, 0.074)

        def avoid(h):
            pts = np.asarray(s.hand_points_cam("R", h))
            d = float(np.min(np.linalg.norm(pts[:, None, :] - l_pts[None, :, :], axis=2)))
            return 3000.0 * max(0.0, 0.07 - d)

        for at in at_list:
            for d_ in dirs:
                d_ = nrm(np.asarray(d_, float))
                rot = rot_z(rig.dir_to_root(d_), s.right)
                g, curls, spreads, ty = grip if grip is not None else (CIG_GRIP, CIG_CURLS, CIG_SPREAD, CIG_THUMB_Y)
                c, h, pose = s.held("R", rig.to_root(np.asarray(at, float)), rot, g, curls, spreads,
                                    thumb_y=ty, ref=ref, ref_weight=0.3, avoid=avoid)
                pts = np.asarray(s.hand_points_cam("R", h))
                cig = self._cig_points(pose, a, b)
                hidden = sum(s.occludes(pts, p, 1.5, 0.012) > 0.0 for p in cig) / len(cig)
                mid = np.asarray(cig[len(cig) // 2])
                side_on = abs(float(np.dot(nrm(mid), d_)))          # 0: across the view, 1: pointing at the eye
                cost = c + 200.0 * hidden + side_on_w * max(0.0, side_on - side_on_max)
                if aim is not None:
                    # the cigarette's middle (the stamp when reading) in the band of the screen it is presented in
                    ny = float(mid[1]) / (float(mid[2]) * TAN65)
                    cost += 600.0 * (max(0.0, aim[0] - ny) + max(0.0, ny - aim[1]))
                if best is None or cost < best[0]:
                    best = (cost, h, pose, hidden)
        return best

    def _spin_hand(self, l_pts):
        """The hand for the fingerpass, presented: the back of the hand to the eye, the fingers across the view (to the
        left), low in the middle. Held edge on, far right (searched for the V grip's comfort), the cigarette was end on
        or hidden under the fingers through every pass (first person 4.9-7.1 s). Scored on the lying cigarette in view
        at each gap, an easy wrist and the left hand clear. Returns (cost, V-grip hand, cigarette pose) like _hold."""
        s = self.style
        rig = s.rig
        best = None
        for x, y in ((0.02, -0.07), (0.05, -0.08), (0.04, -0.06), (0.07, -0.07)):
            for fa in (-20, 0, 20):                        # fingers: left, tilted up or down
                for pa in (-25, 0, 25):                    # the back of the hand toward the eye, rocked about the fingers
                    for hint in ((0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.9, -0.3, -0.3)):
                        f0 = nrm(np.array([-math.cos(math.radians(fa)), math.sin(math.radians(fa)), 0.15]))
                        p0 = nrm(np.array([0.0, -0.25, 1.0]))                   # palm away from the eye
                        p0 = nrm(p0 - f0 * float(np.dot(p0, f0)))
                        p0 = nrm(rigfk.qrot(_qaxis(f0, pa), p0))
                        h = choreo.Hand(np.array([x, y, 0.27]), f0, p0, nrm(np.array(hint)), dict(SPIN_CURLS),
                                        dict(SPIN_SPREAD), 0.0)
                        c = s.cost("R", h)
                        pts = np.asarray(s.hand_points_cam("R", h))
                        c += 3000.0 * max(0.0, 0.07 - float(np.min(np.linalg.norm(pts[:, None, :] - l_pts[None, :, :], axis=2))))
                        pr = choreo.palm_rotation(rig, h.fingers, h.palmar)
                        hidden = 0.0
                        for u in (TWIRL0 + TILT, TWIRL0 + TILT + (TWIRL1 - TWIRL0 - 2 * TILT) * 0.375):
                            pose = choreo.attach(rig, rig.to_root(h.pos), pr, *self.fingerpass(u))
                            cig = self._cig_points(pose, 0.012, 0.065)
                            hidden += sum(s.occludes(pts, q, 1.5, 0.01) > 0.0 for q in cig) / len(cig) / 2
                        c += 300.0 * hidden
                        if best is None or c < best[0]:
                            best = (c, h, hidden)
        c, h, hidden = best
        v = with_(h, curls=dict(CIG_CURLS), spreads=dict(CIG_SPREAD), thumb_y=CIG_THUMB_Y)
        pose = choreo.attach(rig, rig.to_root(v.pos), choreo.palm_rotation(rig, v.fingers, v.palmar), *CIG_GRIP)
        self.report["spin hidden"] = round(hidden, 2)
        self.report["spin wrist"] = [float(x) for x in s.wrist("R", h)]
        return (c, v, pose, hidden)

    def poses(self, l_low):
        """The show / turned / read / look hands for a clip whose left hand is l_low during the interlude."""
        key_ = tuple(np.round(np.asarray(l_low.pos), 3))
        if key_ in self._poses:
            return self._poses[key_]
        s = self.style
        l_pts = np.asarray(s.hand_points_cam("L", l_low))
        dirs = []
        for az in (-40, -20, 0, 20, 40):
            for el in (-10, 10, 30):
                ra, re = math.radians(az), math.radians(el)
                dirs.append((-math.cos(re) * math.cos(ra), math.sin(re), math.cos(re) * math.sin(ra)))
        # shown, turned and read pinched at the filter between the thumb and index pads (held in the V the hand
        # covered most of it: the pose read as pointing, a stub of cigarette past the fingers)
        # the pinch this interlude was authored with (the bone-built one, frozen until the golden stage re-authors it)
        pg, pc, pty = s.cig_grips_bone()["pinch"]
        self.pinch = pg
        pinch = (pg, pc, {}, pty)
        # (held at palm height -0.10..-0.075 the cigarette was 0.76 of the screen down at FOV 65: raised into AIM_Y)
        show = self._hold([(x, y, 0.26) for x in (0.03, 0.06, 0.09) for y in (-0.075, -0.06, -0.045)], dirs, l_pts, grip=pinch,
                          aim=AIM_Y)
        # turned: the same spot, the cigarette swung 25 deg about the view's vertical (the light runs along it)
        show_dir = s.rig.dir_to_cam(rigfk.qrot(show[2][1], np.array([0.0, 0.0, 1.0])))
        turned = self._hold([s.rig.to_cam(show[2][0]) + np.array([0.0, 0.006, -0.004])],
                            [rigfk.qrot(_qaxis((0.0, 1.0, 0.0), 25.0), show_dir)], l_pts, ref=show[1], grip=pinch)
        # read: up close, the stamp in AIM_Y and nearer square on to the eye (side on up to 0.2, was 0.35: 27 deg off)
        read = self._hold([(x, y, z) for x in (0.0, 0.025, 0.05) for y in (-0.04, -0.025, -0.01) for z in (0.175, 0.19)], dirs,
                          l_pts, near_stamp=True, ref=show[1], grip=pinch, aim=AIM_Y, side_on_max=0.2, side_on_w=300.0)
        # back in the V for the twirl, where it was shown
        # (at the show's own direction the V needed the wrist rolled 166 deg: a rotation curve flipped sign between
        # keys and the build refused it): searched near the show spot, every direction, the turn from the show costed
        twirl = self._spin_hand(l_pts)
        twirl_dir = s.rig.dir_to_cam(rigfk.qrot(twirl[2][1], np.array([0.0, 0.0, 1.0])))
        look = self._hold([s.rig.to_cam(twirl[2][0]) + np.array([-0.004, 0.01, -0.01])], [twirl_dir], l_pts, ref=twirl[1])
        out = {"show": show, "turned": turned, "read": read, "twirl": twirl, "look": look}
        # the stamp's place round the cigarette: the side facing the eye in the read pose; its letters toward the tip
        # if the tip is on the right there
        rig = s.rig
        pos, rot = read[2]
        mid = pos + rigfk.qrot(rot, np.array([0.0, 0.0, sum(STAMP_ALONG) / 2]))
        eye_local = rigfk.qrot(choreo.qinv(rot), rig.to_root(np.zeros(3)) - mid)
        stamp_u = (math.atan2(eye_local[1], eye_local[0]) / (2 * math.pi)) % 1.0
        tip_right = float(rig.dir_to_cam(rigfk.qrot(rot, np.array([0.0, 0.0, 1.0])))[0]) > 0.0
        self.report.update({k + " wrist": [float(x) for x in s.wrist("R", v[1])] for k, v in out.items()})
        self.report.update({k + " hidden": round(v[3], 2) for k, v in out.items()})
        self.report.update({"stamp u": round(stamp_u, 3), "text to tip": tip_right,
                            "read distance cm": round(float(np.linalg.norm(rig.to_cam(mid))) * 100, 1)})
        # every clip's read pose (each clip's own lowered left hand): one GoldStampU serves them all, so they must agree
        self.report.setdefault("stamp u per left hand", []).append(round(stamp_u, 3))
        self._poses[key_] = out
        return out

    # --- the twirl ---------------------------------------------------------------------------------------
    def _arc(self, a, b):
        """Shortest rotation (quaternion) taking direction a to b."""
        a, b = nrm(a), nrm(b)
        c = np.cross(a, b)
        d = float(np.dot(a, b))
        if np.linalg.norm(c) < 1e-6:
            return np.array([0.0, 0.0, 0.0, 1.0]) if d > 0 else _qaxis(np.array([1.0, 0.0, 0.0]), 180.0)
        return _qaxis(c, math.degrees(math.atan2(float(np.linalg.norm(c)), d)))

    def fingerpass(self, u):
        """The cigarette in the palm's frame during the fingerpass (TWIRL0..TWIRL1): out of the V into lying across the
        fingers held at its middle in the index|middle gap (TILT), half a turn round the middle finger into the
        middle|ring gap, half round the ring finger into ring|little, back the same way (four half turns: it ends as it
        began), riding up over the back of each finger it passes, then back into the V (TILT)."""
        g_pos, g_rot = np.asarray(CIG_GRIP[0], float), np.asarray(CIG_GRIP[1], float)
        lie_q = rigfk.qmul(self._arc(self.v_axis, self.across), g_rot)

        def pose(centre, q):
            ax = rigfk.qrot(q, np.array([0.0, 0.0, 1.0]))
            return centre - ax * self.half_len, q

        t0, t1 = TWIRL0 + TILT, TWIRL1 - TILT
        if u < t0 or u >= t1:
            # tilting between the V (held 1.17 cm from the filter) and lying across at gap 1 (held at its middle)
            w = ease((u - TWIRL0) / TILT if u < t0 else 1.0 - (u - t1) / TILT, "smooth")
            v_centre = g_pos + self.v_axis * self.half_len
            centre = v_centre * (1 - w) + (self.gaps[0] + np.array([0.0, ON_BACK, 0.0])) * w
            q = choreo.slerp(g_rot, lie_q if float(np.dot(g_rot, lie_q)) >= 0 else -lie_q, w)
            return pose(centre, q)
        # four passes: round the middle finger, the ring finger, the ring finger back, the middle finger back
        passes = [(0, 1, 1.0), (1, 2, 1.0), (2, 1, -1.0), (1, 0, -1.0)]
        k = min(3, int((u - t0) / ((t1 - t0) / 4)))
        f = ease(((u - t0) - k * (t1 - t0) / 4) / ((t1 - t0) / 4), "smooth")
        a, b, sign = passes[k]
        # the pose at the start of this pass: lying across at gap a, turned by the passes before (net 0 or 360)
        turned = sum(180.0 * passes[i][2] for i in range(k))
        y = np.array([0.0, 1.0, 0.0])                # the back of the hand (palmar is -y)
        q_start = rigfk.qmul(_qaxis(y, turned), lie_q)
        c = (self.gaps[a] + self.gaps[b]) / 2
        r = _qaxis(y, 180.0 * sign * f)
        centre = c + rigfk.qrot(r, self.gaps[a] - c) + y * (ON_BACK + HOP * math.sin(math.pi * f))
        return pose(centre, rigfk.qmul(r, q_start))

    def grip_at(self, u):
        """The cigarette in the right palm's frame at interlude time u: the V grip at the lips, slid into the pinch on
        the way to the show (the fingers change round it, nothing jumps), the pinch while shown, turned and read, back
        into the V on the way down, turned `spin(u)` about the pivot through the twirl."""
        def mix(a, b, w):
            w = ease(min(1.0, max(0.0, w)), "smooth")
            qa, qb = np.asarray(a[1], float), np.asarray(b[1], float)
            if float(np.dot(qa, qb)) < 0.0:
                qb = -qb
            return (np.asarray(a[0], float) * (1 - w) + np.asarray(b[0], float) * w, choreo.slerp(qa, qb, w))

        if REGRAB + 0.16 <= u < READ_OUT:
            return mix(CIG_GRIP, self.pinch, (u - (REGRAB + 0.16)) / (SHOW - (REGRAB + 0.16)))
        if READ_OUT <= u < BACK:
            return mix(self.pinch, CIG_GRIP, (u - READ_OUT) / (BACK - READ_OUT))
        if TWIRL0 <= u < TWIRL1:
            return self.fingerpass(u)
        return CIG_GRIP

    def right_keys(self, r_let_go, poses):
        """The right hand through the interlude, from and back to the base clip's hand at GOLD_AT."""
        show, turned, read, twirl, look = (poses[k][1] for k in ("show", "turned", "read", "twirl", "look"))
        # the fingers straightened and a little apart for the fingerpass, the hand lifted a touch and rocking with it
        spin = with_(twirl, curls=dict(SPIN_CURLS), spreads=dict(SPIN_SPREAD), thumb_y=0.0, move=(0.0, 0.01, 0.0))
        near = self.style.near_lips
        return [key(0.0, r_let_go),
                key(HESITATE, with_(r_let_go, move=(0.004, -0.004, -0.002)), "smooth"),
                key(REGRAB_OPEN, self.r_open, "smooth"), key(REGRAB, self.r_mouth),
                key(REGRAB + 0.16, near(self.r_mouth, 0.03), "pass"),
                key(SHOW, show, "smooth"), key(TURN_TO, turned, "smooth"), key(TURN_BACK, show, "smooth"),
                key(READ_IN, read, "smooth"), key(READ_OUT, with_(read, move=(0.0, 0.002, 0.003)), "smooth"),
                key(BACK, twirl, "smooth"),
                key(TWIRL0, twirl, "smooth"), key(TWIRL0 + TILT, spin, "smooth"),
                *self.pass_keys(spin),
                key(TWIRL1 - TILT, spin, "smooth"), key(TWIRL1, twirl, "smooth"),
                key(CAUGHT, twirl, "smooth"), key(LOOK, look, "smooth"),
                key(NEAR_LIPS, near(self.r_mouth), "pass"), key(LIPS, self.r_mouth), key(LIPS + 0.06, self.r_open),
                key(LET_GO, r_let_go, "out"), key(LENGTH, r_let_go)]

    def pass_keys(self, spin):
        """The hand driving the fingerpass (Joel: a still hand with the cigarette sliding through it looked wrong): on
        each half turn the finger it rolls over dips at the knuckle while its neighbours lift and the gap ahead opens,
        the wrist rocks into the pass (forearm roll, a little flex) and settles back past centre, and the hand shifts
        a little against the cigarette's travel so it stays in the middle of the view."""
        s = self.style
        rig = s.rig
        t0, t1 = TWIRL0 + TILT, TWIRL1 - TILT
        P = (t1 - t0) / 4
        # the cigarette's travel across the hand (index side -> little side), in the camera's frame
        pr = choreo.palm_rotation(rig, spin.fingers, spin.palmar)
        travel = nrm(rig.dir_to_cam(rigfk.qrot(pr, self.gaps[2] - self.gaps[0])))
        step = float(np.linalg.norm(self.gaps[1] - self.gaps[0]))
        passes = [(3, 1.0, 0, 1), (4, 1.0, 1, 2), (4, -1.0, 2, 1), (3, -1.0, 1, 0)]   # finger, direction, gap from, to
        keys = []
        for k, (f, sign, ga, gb) in enumerate(passes):
            at_mid = t0 + (k + 0.5) * P
            at_end = t0 + (k + 1) * P
            c = spin.curls[f]
            curls = {f: (c[0] + 28, c[1] + 10, c[2] + 4)}
            for n in (f - 1, f + 1):
                cn = spin.curls[n]
                curls[n] = (cn[0] - 8, cn[1] - 4, cn[2])
            ahead = gb + 2                                       # the finger on the far side of the gap it goes to
            spreads = {ahead: spin.spreads.get(ahead, 0.0) + 6.0 * sign} if ahead in (2, 3, 4, 5) else {}
            shift = -travel * step * 0.35 * ((ga + gb) / 2.0 - 1.0)
            mid = turned(with_(spin, curls=curls, spreads=spreads), flex=6.0, twist=14.0 * sign,
                         move=tuple(shift + np.array([0.0, 0.004, 0.0])))
            settle = turned(spin, twist=-4.0 * sign, move=tuple(-travel * step * 0.35 * (gb - 1.0)))
            keys += [key(at_mid, mid, "smooth"), key(at_end, settle, "smooth")]
        return keys[:-1]                                         # the last settle is the spin key at TWIRL1 - TILT

    def left_at(self, l0, u):
        """The base clip's left hand at GOLD_AT, its tool lowered out of the way while the right hand is busy."""
        w = ease(min(1.0, max(0.0, (u - 0.25) / 0.7)), "smooth") * (1.0 - ease(min(1.0, max(0.0, (u - (LENGTH - 0.8)) / 0.7)), "smooth"))
        return with_(l0, move=tuple(LEFT_DOWN * w))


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
    hands0, props0, flags0, dip0 = frame(GOLD_AT)
    l_low = with_(hands0["L"], move=tuple(LEFT_DOWN))
    poses = gold.poses(l_low)
    right = Track(gold.right_keys(hands0["R"], poses))
    lips = props0["cigarette"]
    if lips[0] != "pose":
        raise ValueError(f"{base_name}: the cigarette isn't in the lips at {GOLD_AT} s")
    tl2 = None
    timelines = getattr(style, "timelines", {})
    tool = None
    for k in list(timelines):
        if base_name and k in (base_name, base_name.replace("smoker_start_", "")):
            tool = k
    if tool is not None:
        tl2 = shift_timeline(timelines[tool], GOLD_AT, LENGTH)
        style.timelines[name] = tl2
        style.tool_grips[name] = style.tool_grips[tool]
        style.moments[name] = ([t for t in style.moments.get(tool, []) if t <= GOLD_AT]
                               + [GOLD_AT + u for u in (HESITATE, REGRAB, SHOW, TURN_TO, READ_IN, (READ_IN + READ_OUT) / 2,
                                                        TWIRL0 + TILT, *[TWIRL0 + TILT + (k + 0.5) * (TWIRL1 - TWIRL0 - 2 * TILT) / 4 for k in range(4)],
                                                        TWIRL1 - TILT, CAUGHT, LIPS)]
                               + [t + LENGTH for t in style.moments.get(tool, []) if t > GOLD_AT])
        if hasattr(style, "contact_times") and tool in style.contact_times:
            style.contact_times[name] = [t + LENGTH if t > GOLD_AT else t for t in style.contact_times[tool]]
    lw = getattr(style, "lips_window", {}).get(base_name)
    if lw is not None:
        style.lips_window[name] = [(lw[0], GOLD_AT + REGRAB), (GOLD_AT + LIPS, lw[1] + LENGTH)]

    def gframe(t):
        if t < GOLD_AT:
            return frame(t)
        if t >= GOLD_AT + LENGTH:
            return frame(t - LENGTH)
        u = t - GOLD_AT
        hands = {"R": right.at(u), "L": gold.left_at(hands0["L"], u)}
        props = dict(props0)
        props["cigarette"] = ("hand", "R", gold.grip_at(u)) if REGRAB <= u < LIPS else lips
        return hands, props, dict(flags0), dip0

    ev = []
    for e in events:
        if e[1] == "SmokerTimeline" and tl2 is not None:
            ev.append((e[0], e[1], tl2.spec()) + tuple(e[3:]))
        else:
            ev.append((e[0] + LENGTH if e[0] > GOLD_AT else e[0],) + tuple(e[1:]))
    bo = None if blend_out is None else (blend_out[0] + LENGTH, blend_out[1] + LENGTH)
    return length + LENGTH, gframe, ev, blend_in, bo
