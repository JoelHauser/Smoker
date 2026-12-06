"""Light-ups for each ignition tool, on top of the classic style (style_classic.Classic), on the game's own models
(tools/art/gameart.py cuts their moving parts; tools.json carries their geometry):

  zibbo   - the Zibbo (and the golden one): the thumb pushes the lid's free end up and the lid flies open on its hinge
            (a little snap of the wrist throws it), the thumb comes down onto the flint wheel and rolls it toward the
            case's edge (the wheel turns under it; sparks into the wick) and settles on the case's side; the flame burns
            on the wick (no lever held) up to the tip; a snap of the wrist swings the lid shut, which puts the flame out
  surv    - the SurvL, a stormproof jet lighter (the game's model: a flip cap on a side hinge, a vented head, a
            ribbed ignition lever under the head on the far side, a wire bail): the thumb pushes the cap's free edge up
            and it flips over on its hinge, the thumb comes down onto the lever and presses it (the jet burns while it is
            held), lights the tip, lets go (the jet goes out); a snap of the wrist swings the cap shut. One hand: the
            right hand waits low (pass 2's screw cap on a tether and flint wheel aren't this lighter's)
  match   - classic matches: the cigarette in the lips; the box held by one end in the left fist, its striker side up;
            the right hand pinches the tray's end and draws it out, pinches the end of a match by its head (the heads
            are at the tray's open end), draws it out, turns it round between thumb and index (about the pinch) on the
            way to the striker, strikes the head along the striker, lights the tip, shakes it out, drops it; the box goes down
  hunt    - hunting (storm) matches: a match pulled out of its blister by its tail, struck along the dark band on
            the card's back (the game's card shows no other striker), dropped still burning (it can't be shaken out)

Grips and contacts are fitted on the skinned glove meshes (grasp.py), the thickest of the game's 76 hands meshes
(handset.FIT), so no top's hands go into a part. The moving contacts (the lid's flick and close, the wheel's roll, the
cap's flip) are keyed every frame: the thumb's pose and the part's timeline key at the same instants, so the clip's
curves and the timeline can't drift apart between keys.
"""
import itertools
import json
import math
import os

import numpy as np

import choreo
import contact
import contextlib
import grasp
import preview
import rigfk
import style_classic
from choreo import Hand
from style_classic import (CARRY_CURLS, CARRY_THUMB_Y, CIG_OPEN, CIG_OPEN_SPREAD, DIP_LIGHT, LIGHTER_CURLS,
                           LIGHTER_GRIP, LIGHTER_THUMB_Y, Classic, Track, ease, key,
                           nrm, rodrigues, rot_z, with_)
from timeline import Timeline

FRAME = 1.0 / 30.0

# pinch: the match between the pads of the thumb and the index; middle under it, ring and little tucked
# the middle, ring and little fingers tucked (40-62 deg left the middle finger hanging into the box and the left palm
# while picking a match: Rmiddle3 6-10 mm in)
# The matchbox lies face up on the left palm, turned so the LEFT thumb pushes the tray open toward the right hand,
# which takes a match with the plain pick, strikes on the box's right side, lights, flicks the match away and pushes
# the tray shut; the left hand closes round the box as it drops out of view (Joel, 2026-11-25).
# The hunting card lies face down on the left palm, its back (striker band) to the eye; the hand squeezes and a match
# pops out of the back seal (Slot.ty), the right hand takes it off the back (Joel, 2026-11-25: "A" + the pop).
# Rejected designs (box in the fist, flat matchbox, box along the fingers, right index poking or hooking the tray,
# hunting card upright / in the fist / in the open hand) are in git history before the 2026-11-26 cleanup.
#
# Tuning knobs: environment overrides for experiments, the defaults are the shipped clips.
# how far the left fingers curl round the card (curled to the matchbox's 0.6 the right ring finger met the left little
# finger at the pick, 10 mm, 1.4-2.1 s)
HUNT_CRADLE = float(os.environ.get("HUNT_CRADLE", "0.3"))
# the right hand's working space past the slot match's tail kept this far (m) from every left bone in the card's hold
# search (0: off); HUNT_TAILS_X: how far toward screen right the match tails must point
HUNT_PICK_CLEAR = float(os.environ.get("HUNT_PICK_CLEAR", "0.04"))
HUNT_TAILS_X = float(os.environ.get("HUNT_TAILS_X", "0.6"))
# the popped match: pushed this far through the back seal, then its tail levered out until it stands this proud
# (the old pop floated the whole match 8 mm off the card, nothing holding it; 3 mm proud the thumb could not get under it)
HUNT_PUSH = float(os.environ.get("HUNT_PUSH", "0.0015"))
HUNT_PROUD = float(os.environ.get("HUNT_PROUD", "0.012"))
# the matchbox reach (Joel, 2026-11-26: "a broad, open palm across the foreground, with an exaggerated bend between the hand
# and forearm"): the hand folding off the forearm line costs past BEND_FREE deg, BEND_W per deg, at the pick, the draw
# and the strike; the approach covering the tray's open end or the left thumb costs SIGHT_W per deg
BEND_FREE = float(os.environ.get("BEND_FREE", "35"))
BEND_W = float(os.environ.get("BEND_W", "6"))
SIGHT_W = float(os.environ.get("SIGHT_W", "40"))
# the right elbow's directions the arm solver tries (camera frame): the usual low ones, and raised out to the side
R_HINTS = [(0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.9, -0.3, -0.3)]
R_HINTS_HIGH = [(0.95, -0.1, 0.0), (0.97, 0.15, 0.1), (0.85, 0.1, -0.45), (0.7, 0.3, 0.3)]
R_HIGH = os.environ.get("R_HIGH", "1") == "1"
PICK_TURNS = [float(x) for x in os.environ.get("PICK_TURNS", "180,150,120,90,60,-60,-90,-120,-150").split(",")]
HUNT_HOVER = float(os.environ.get("HUNT_HOVER", "0.012"))   # the open right hand held this far off the card's back (m)
HUNT_POP = (1.12, 1.44)
HUNT_FLAP_REST = float(os.environ.get("HUNT_FLAP_REST", "100"))   # the torn flap's angle once the match is gone (deg)              # the match coming out (s): slow enough to read, the squeeze round it
HUNT_FIRST = float(os.environ.get("HUNT_FIRST", "1.28"))         # the right hand's first approach key (s)
HUNT_TURN = float(os.environ.get("HUNT_TURN", "0.15"))
OPEN_PALM = {1: (6, 10, 6), 2: (8, 12, 6), 3: (10, 14, 6), 4: (12, 16, 8), 5: (14, 18, 8)}
CRADLE = float(os.environ.get("CRADLE", "0.6"))
TRAY_RIGHT = float(os.environ.get("TRAY_RIGHT", "0.6"))     # the tray's opening direction, camera x, at least
TRAY_RIGHT_W = float(os.environ.get("TRAY_RIGHT_W", "300"))
STRIKE_CLEAR = float(os.environ.get("STRIKE_CLEAR", "0.03"))   # right-hand bones off the left hand at the strike (m)
STRIKE_TIP = float(os.environ.get("STRIKE_TIP", "55"))
BOX_LIFT = float(os.environ.get("BOX_LIFT", "0.001"))    # the matchbox's underside above the palm glove (m)
LABEL_SEEN = float(os.environ.get("LABEL_SEEN", "0.8"))   # share of the matchbox's label face the eye must see
PUSH_INDEX = {1: (0, 20, 20), 2: (12, 16, 10), 3: (60, 80, 50), 4: (70, 86, 52), 5: (78, 84, 50)}   # the right index pushing the tray shut
TRAY_THUMB = float(os.environ.get("TRAY_THUMB", "0.015"))     # how far the thumb pushes the tray out (m)
PICK_CLEAR = float(os.environ.get("PICK_CLEAR", "0.025"))
PICK_MESH = os.environ.get("PICK_MESH", "1") == "1"   # the pick also scores the gloves' real overlap (slower)
ZIBBO_GRIP = os.environ.get("ZIBBO_GRIP", "1") == "1"   # stage 3 grip refit for a natural thumb (0: the 2026-11-27 grips)
SURV_GRIP = os.environ.get("SURV_GRIP", "1") == "1"
ZIBBO_RAISE = float(os.environ.get("ZIBBO_RAISE", "0.014"))
ZIBBO_CONTACT = os.environ.get("ZIBBO_CONTACT", "0") == "1"   # experimental contact grip (zgrip3.py), OFF: Joel 2026-12-06 reverted the Zibbo to build 15's hold
ZIBBO_PHOTO = os.environ.get("ZIBBO_PHOTO", "0") == "1"   # the automated photo grip (zgrip2.py), OFF: its poses looked wrong in game (b20) and in the lab (2026-12-05); build 15 seat until the Zibbo is hand-posed with Joel

PINCH_GAP = float(os.environ.get("PINCH_GAP", "0.0185"))   # thumb tip to index tip, pinching a match (m)
PINCH = {1: (0, 20, 20), 2: (26, 40, 26), 3: (64, 82, 50), 4: (74, 86, 52), 5: (80, 84, 50)}
PINCH_START = dict(PINCH)
PINCH_OPEN = {1: (-10, 10, 8), 2: (12, 20, 12), 3: (22, 34, 20), 4: (40, 50, 30), 5: (46, 50, 30)}
# reaching in to pick from a box in the left palm: thumb, index and middle open, ring and little tucked as in the
# pinch (open to PINCH_OPEN's 40-50 deg, the right little tip went 10-16 mm into the left palm, 1.36-1.72 s)
PICK_REACH = {**PINCH_OPEN, 4: PINCH[4], 5: PINCH[5]} if os.environ.get("PICK_TUCK", "1") == "1" else PINCH_OPEN


def q_of(m):
    return choreo.q_from_m(m)


def ry(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


def rot_z_deg(deg):
    """About +z (as Unity's Quaternion.AngleAxis(deg, Vector3.forward) maps the same coordinates)."""
    a = math.radians(deg)
    return np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])


def frames(t0, t1):
    """Frame instants from t0 to t1 inclusive (on the 30 fps grid the clip is sampled on)."""
    a, b = int(round(t0 * 30)), int(round(t1 * 30))
    return [k / 30.0 for k in range(a, b + 1)]


def _once(fit):
    """The left hand's fits don't depend on the grip the right hand holds the cigarette in: each is solved once per run (the
    same arguments) and reused for the other grips' light-ups."""
    import functools

    @functools.wraps(fit)
    def run(self, *a, **k):
        if isinstance(k.get("pick"), list):
            return fit(self, *a, **k)
        memo = self.__dict__.setdefault("_fits", {})
        key_ = (fit.__name__, grasp._key(*[list(x.items()) if isinstance(x, dict) else x for x in a],
                                         *[(n, list(v.items()) if isinstance(v, dict) else v) for n, v in sorted(k.items())]))
        if key_ not in memo:
            memo[key_] = fit(self, *a, **k)
        return memo[key_]
    return run


class Tools(Classic):
    def __init__(self, rig, art_dir, lip_dir=None):
        super().__init__(rig, lip_dir)
        with open(os.path.join(art_dir, "tools.json")) as fh:
            self.G = {k: (np.array(v, float) if isinstance(v, list) else v) for k, v in json.load(fh).items()}
        if not self.G.get("_game"):
            raise SystemExit("tools.json has no game geometry: run tools/art/gameart.py first")
        import gameview
        self.gt = gameview.GameTools(art_dir, self.G)
        self.match_grip = self._match_grip()
        self.reports = {}
        self.lips_window = {}
        self.contact_times = {}       # tool -> the instants the left thumb is meant to touch the tool (tool_checks)
        self.moments = {}             # tool -> the instants close-ups show (contacts, transitions)
        self.probe = None             # grasp.Probe, set by author.py (the glove meshes)

    # --- small geometry helpers ------------------------------------------------------------------------
    def tool_point(self, pose, local):
        """Camera-frame position of a point given in a tool's frame, the tool at `pose` (root frame)."""
        pos, rot = pose
        return self.rig.to_cam(pos + rigfk.qrot(rot, np.asarray(local, float)))

    def tool_dir(self, pose, d):
        return self.rig.dir_to_cam(rigfk.qrot(pose[1], np.asarray(d, float)))

    def tool_pose(self, h, grip):
        rig = self.rig
        return choreo.attach(rig, rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), *grip)

    def parts_root(self, tool, state, pose, merge=False):
        """The tool's parts (root frame) at a timeline state, the tool at `pose`: [(verts, tris)] (one, if merged)."""
        if tool == "crickent":                       # the procedural lighter (no moving parts)
            return [self.crickent_part(pose)]
        M = preview.q2m(pose[1])
        out = [(it["v"] @ M.T + pose[0], it["t"]) for it in self.gt.posed(tool, state)]
        if merge:
            V, T, n = [], [], 0
            for v, t in out:
                V.append(v)
                T.append(t + n)
                n += len(v)
            return [(np.vstack(V), np.vstack(T))]
        return out

    def finger_tip(self, side, h, digit):
        return self.hand_points_cam(side, h)[1 + 8 * (digit - 1) + 7]

    def thumb_tip(self, side, h):
        rig = self.rig
        T, R = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
        rots = choreo.finger_rotations(rig, side, {1: h.curls[1]}, {1: h.spreads.get(1, 0.0)}, h.thumb_y)
        last = None
        for j in (1, 2, 3):
            p = rig.find(f"Base Human{side}Digit1{j}")
            T = T + rigfk.qrot(R, rig.rest[p][0])
            R = rigfk.qmul(R, rots[p])
            last = rig.rest[p][0]
        return rig.to_cam(T + rigfk.qrot(R, last))

    def fit_thumb(self, side, h, target_cam):
        """Thumb curls and abduction putting the thumb's last bone tip on target_cam (the rest of the hand unchanged)."""
        best = None
        t = np.asarray(target_cam, float)
        for a, b, c, ty in itertools.product(range(-48, 49, 8), range(-10, 71, 10), range(0, 71, 10), range(-16, 49, 8)):
            hh = with_(h, curls={1: (a, b, c)}, thumb_y=float(ty))
            d = float(np.linalg.norm(self.thumb_tip(side, hh) - t))
            if best is None or d < best[0]:
                best = (d, a, b, c, ty)
        d, a, b, c, ty = best
        for da, db, dc, dt in itertools.product((-4, 0, 4), (-5, 0, 5), (-5, 0, 5), (-4, 0, 4)):
            hh = with_(h, curls={1: (a + da, b + db, c + dc)}, thumb_y=float(ty + dt))
            dd = float(np.linalg.norm(self.thumb_tip(side, hh) - t))
            if dd < d:
                d, best = dd, (dd, a + da, b + db, c + dc, ty + dt)
        _, a, b, c, ty = best
        return {1: (a, b, c)}, float(ty), d

    THUMB_PROBES = [((a, b, c), float(ty)) for a, b, c, ty in itertools.product((-30, -10, 10), (10, 30, 50), (20, 45), (0, 20, 40))]

    def fit_light(self, nozzle, above, grip=LIGHTER_GRIP, curls=LIGHTER_CURLS, thumb_y=LIGHTER_THUMB_Y, margin=0.012, reach=None, yaw_step=15,
                  kind="petrol", extra=None):
        """Where the left hand holds a tool so the tip sits `above` m over its flame root: an easy wrist, the knuckles
        below the flame, nothing between the eye and the tip."""
        rig = self.rig
        tip = self.tip_light
        aside = self.flame_aside(tip, kind)          # (Classic.flame_aside: the flame beside the tip, where the eye sees it)
        best = None
        for yaw, tilt, lean in itertools.product(range(-180, 180, yaw_step), range(-30, 31, 10), range(-30, 31, 10)):
            fwd = rigfk.qrot(rigfk.qaxis(self.up, yaw), self.fwd)
            rot = rot_z(-self.up, fwd)
            rot = rigfk.qmul(rigfk.qaxis(rigfk.qrot(rot, np.array([1.0, 0, 0])), tilt), rot)
            rot = rigfk.qmul(rigfk.qaxis(rigfk.qrot(rot, np.array([0, 1.0, 0])), lean), rot)
            pos = tip + aside - self.up * above - rigfk.qrot(rot, nozzle)
            palm = self.palm_from_prop(pos, rot, grip)
            nozzle_y = self.view_y(pos + rigfk.qrot(rot, nozzle), DIP_LIGHT)
            knuckles = max(self.view_y(p, DIP_LIGHT) for p in self.finger_points("L", *palm, curls))
            hidden = 300 * max(0.0, knuckles - (nozzle_y - margin)) + 600 * max(0.0, 0.15 - nozzle_y)
            flame_mid = rig.to_cam(pos + rigfk.qrot(rot, nozzle) + self.up * 0.012)
            for hint in [(-0.8, -0.55, 0.0), (-0.6, -0.8, 0.1), (-0.9, -0.3, -0.3)]:
                h = self.hand_from_palm("L", *palm, curls, thumb_y=thumb_y, hint=hint)
                cost = self.cost("L", h) + hidden + (extra(h) if extra is not None else 0.0)
                if best is not None and cost >= best[0]:
                    continue
                if reach is not None:
                    # the thumb must get its pad onto this spot (the SurvL's lever): some natural thumb pose's last
                    # bone tip within a pad's thickness of it (held any way round, the lever faced away: 19 mm short)
                    spot = rig.to_cam(pos + rigfk.qrot(rot, np.asarray(reach[0], float)))
                    nrm_c = rig.dir_to_cam(rigfk.qrot(rot, np.asarray(reach[1], float)))
                    aim = spot + nrm_c * 0.0125
                    gap = min(float(np.linalg.norm(self.thumb_tip("L", with_(h, curls={1: c}, thumb_y=ty)) - aim)) for c, ty in self.THUMB_PROBES)
                    cost += 6000.0 * max(0.0, gap - 0.006)
                    if best is not None and cost >= best[0]:
                        continue
                cost += 120 * sum(self.occludes(self.hand_points_cam("L", h), target, 5.0, 0.015) for target in (rig.to_cam(tip), flame_mid))
                if best is None or cost < best[0]:
                    best = (cost, (pos, rot), h)
        return best[1], best[2]

    @staticmethod
    def raised_grip(grip, dz):
        p, q = grip
        return np.asarray(p, float) + rigfk.qrot(q, np.array([0.0, 0.0, -dz])), q

    # --- the glove on the tool ---------------------------------------------------------------------------
    @_once
    def seat(self, tool, h, grip, state, label, carry_shift=True, margin=0.0):
        """The tool seated in the left hand on the glove meshes: moved out of the palm (along the palm's normal) until
        no hands mesh's palm goes into it, the hand moved back by as much (the tool stays where it was aimed), then
        each finger closed until its glove meets the tool. Returns (hand, grip)."""
        probe = self.probe
        rig = self.rig
        gp, gq = np.asarray(grip[0], float), grip[1]
        shift = 0.0
        for _ in range(40):
            g = (gp + np.array([0.0, -shift, 0.0]), gq)
            # the hand moved so the tool stays put: palm-frame shift -> camera frame
            pr = choreo.palm_rotation(rig, h.fingers, h.palmar)
            d_root = rigfk.qrot(pr, np.array([0.0, -shift, 0.0]))
            back = rig.to_cam(rig.to_root(h.pos) + d_root) - np.asarray(h.pos)   # (a length: dir_to_cam normalises)
            hh = with_(h, move=tuple(-back))
            pose = self.tool_pose(hh, g)
            parts = self.parts_root(tool, state, pose, merge=True)
            V = probe.verts({"L": with_(hh, curls={d: (0, 0, 0) for d in (2, 3, 4, 5)}, thumb_y=40.0)})
            s = min(grasp.Probe.signed(v[probe.mask(k, "L", "palm")], parts[0]) for k, v in enumerate(V) if k != probe.ref)
            s_ref = grasp.Probe.signed(V[probe.ref][probe.mask(probe.ref, "L", "palm")], parts[0])
            if s >= -probe.SQUASH + margin and s_ref >= -0.0005 + margin:
                break
            shift += max(0.001, -min(s + probe.SQUASH - margin, s_ref - margin) * 0.8)
        # margin: stop that far short (a 6 mm card: the built clip's fingers sat 2-3.5 mm deeper than the fitted ones,
        # the card's corner then 4-10 mm into the ring finger on every frame)
        hh, fingers = grasp.close_fingers(probe, "L", hh, parts, press=0.0008 - margin)
        self.reports.setdefault("seat", {})[label] = {"palm shift mm": round(shift * 1000, 1),
                                                     "fingers (closure, mm)": {d: (round(v[0], 2), round(v[1] * 1000, 1)) if v else None for d, v in fingers.items()}}
        return hh, g

    def hands_overlap(self, hl, hr, k=None):
        """How deep (m) either hand's glove goes into the other's, on hands mesh k (default: the reference), as
        contact.Checker measures it; and which parts ("Rindex3 in Lpalm")."""
        probe = self.probe
        k = probe.ref if k is None else k
        V = probe.verts({"L": hl, "R": hr})[k]
        hm = probe.hands[k]
        labels = np.asarray(hm.labels)
        n = contact.vertex_normals(V, hm.tris)
        side = np.array([l[:1] if l != "arm" else "" for l in labels])
        worst = (0.0, "")
        for a, b in (("L", "R"), ("R", "L")):
            av = np.nonzero(side == a)[0]
            bv = np.nonzero(side == b)[0]
            lo, hi = V[bv].min(0), V[bv].max(0)
            cand = av[contact.near(V[av], lo, hi, 0.0)]
            if len(cand):
                depth = contact.inside_surface(V[cand], V[bv], n[bv], max_d=0.03)   # (0.01 capped every report at ~9.9 mm)
                j = int(np.argmax(depth))
                if depth[j] > worst[0]:
                    jj = bv[np.argmin(np.linalg.norm(V[bv] - V[cand[j]], axis=1))]
                    worst = (float(depth[j]), f"{labels[cand[j]]} in {labels[jj]}")
        return worst

    def clear_thumb(self, tool, h, grip, state, label, press=0.0008):
        """The left thumb moved the least (curls, abduction) so no glove's thumb is in the tool at `state` (an open
        tray under its tip); kept if already clear."""
        probe = self.probe
        parts = self.parts_root(tool, state, self.tool_pose(h, grip), merge=True)
        a0, b0, c0 = h.curls[1]
        y0 = h.thumb_y
        best = None
        for da, db, dc, dy in itertools.product((-12, -6, 0, 6), (-30, -20, -10, 0, 10), (-30, -20, -10, 0, 10), (-12, -6, 0, 6, 12)):
            change = abs(da) + abs(db) + abs(dc) + abs(dy)
            if best is not None and change >= best[0]:
                continue
            hh = with_(h, curls={1: (a0 + da, b0 + db, c0 + dc)}, thumb_y=y0 + dy)
            V = probe.verts({"L": hh})
            if probe.worst(V, "L", 1, parts) < -probe.SQUASH or probe.at_ref(V, "L", 1, parts) < -press:
                continue
            best = (change, hh, (da, db, dc, dy), probe.at_ref(V, "L", 1, parts))
        self.reports.setdefault("thumb cleared", {})[label] = ({"change": best[2], "skin to tool mm": round(best[3] * 1000, 1)}
                                                              if best else "none: kept")
        return best[1] if best else h

    def thumb_away(self, tool, h, grip, label, keep_from, press=0.0008, margin=0.003):
        """The left thumb curled or swung off a stretch of the tool the right hand works at (`keep_from`: camera-frame points, as tool_point gives),
        its glove kept out of the tool: the pose whose thumb bones are furthest from those points wins (ties: the least
        change). The hunting card's touch (clear=True) only kept the skin off the card, and the thumb lay straight out
        along it over the taken match: the right hand picked inside it, 10 mm, 1.36-2.14 s."""
        probe = self.probe
        parts = self.parts_root(tool, {}, self.tool_pose(h, grip), merge=True)
        keep = np.asarray(keep_from, float)          # camera frame (tool_point's)
        a0, b0, c0 = h.curls[1]
        y0 = h.thumb_y

        def gap(hh):
            th = np.asarray(self.hand_points_cam("L", hh)[1:9])          # the thumb's bone points (digit 1 comes first)
            return float(np.min(np.linalg.norm(th[:, None, :] - keep[None, :, :], axis=2)))

        g0 = gap(h)
        best = None
        for da, db, dc, dy in itertools.product((-20, -10, 0, 10, 20), (-30, -15, 0, 15, 30, 45), (-30, -15, 0, 15, 30, 45),
                                                (-30, -20, -10, 0, 10, 20, 30)):
            hh = with_(h, curls={1: (a0 + da, b0 + db, c0 + dc)}, thumb_y=y0 + dy)
            g = gap(hh)
            if best is not None and g < best[0] - 1e-4:
                continue
            V = probe.verts({"L": hh})
            # `margin` clear: the built clip's thumb sat 4.9 mm in the card where the fit said 0.7 (curve drift)
            if probe.worst(V, "L", 1, parts) < -probe.SQUASH + margin or probe.at_ref(V, "L", 1, parts) < -press + margin:
                continue
            change = abs(da) + abs(db) + abs(dc) + abs(dy)
            if best is None or g > best[0] + 1e-4 or change < best[2]:
                best = (g, hh, change, (da, db, dc, dy))
        self.reports.setdefault("thumb away", {})[label] = ({"thumb to the pick mm": [round(g0 * 1000), round(best[0] * 1000)],
                                                             "change": best[3]} if best else "none: kept")
        return best[1] if best and best[0] > g0 else h

    @_once
    def thumb_off_flame(self, tool, h, grip, state, label, flame_local, gap_min=0.025, press=0.0008, margin=0.002, from_h=None):
        """thumb_off_flame_fit, kept in the fit cache by its inputs (the search is minutes: every build, check and lab run redid it)."""
        key = grasp._key("thumb_off_flame v3", tool, h, np.asarray(grip[0]), np.asarray(grip[1]), sorted(state.items()),
                         [np.asarray(p, float) for p in flame_local], gap_min, press, margin, from_h if from_h is not None else "none",
                         grasp.Probe.SQUASH, len(self.probe.hands))
        hand, lift, report = grasp._cached(key, lambda: self.thumb_off_flame_fit(tool, h, grip, state, label, flame_local, gap_min,
                                                                                 press, margin, from_h))
        self._thumb_lift = lift
        self.reports.setdefault("thumb off the flame", {})[label] = report
        return hand

    def thumb_off_flame_fit(self, tool, h, grip, state, label, flame_local, gap_min=0.025, press=0.0008, margin=0.002, from_h=None):
        """After the strike (Joel 2026-12-04: "the thumb remains too close to the flame ... it would get burned"): the left thumb
        moved off the flame and laid on the case beside it, as a hand holds a lit Zippo. Every thumb pose of a grid round h's:
        out of the tool at `state` (the glove kept `margin` clear: curve drift), its bone points at least gap_min from the flame
        column (`flame_local`: tool-frame points); of those, the skin nearest a light rest on the case (0.8 mm) wins, ties to the
        least change. The old rest (touch with clear=True) only kept the skin off the case: it ended 47 mm from its spot, up by
        the chimney, the thumb nearly straight (-16 / 15 / 15). from_h: the thumb it comes from (the end of the strike): the way there,
        curls and abduction blended, must stay out of the tool too, and the nearer pose wins ties (the first fit cut through the case
        6-9 mm on its way off the wheel)."""
        probe = self.probe
        pose = self.tool_pose(h, grip)
        parts = self.parts_root(tool, state, pose, merge=True)
        flame = np.asarray([self.tool_point(pose, p) for p in flame_local], float)
        a0, b0, c0 = h.curls[1]
        y0 = h.thumb_y

        def gap(hh):
            th = np.asarray(self.hand_points_cam("L", hh)[1:9])
            return float(np.min(np.linalg.norm(th[:, None, :] - flame[None, :, :], axis=2)))

        g0 = gap(h)
        if from_h is not None:
            from_pt = (np.asarray(from_h.curls[1], float), float(from_h.thumb_y))
            lifts = [(from_pt[0] - np.array([da_, db_, db_]), from_pt[1] + dy_) for da_, db_, dy_ in
                     ((0, 20, 15), (0, 30, 30), (0, 20, -15), (0, 30, -30), (0, 35, 0), (-15, 40, 45), (-15, 40, -45), (15, 40, 45), (15, 40, -45))]
            lift_pt = None

        def clear_leg(p0, p1):
            for k in (0.33, 0.67, 1.0):
                mid = with_(h, curls={1: tuple(p0[0] + (p1[0] - p0[0]) * k)}, thumb_y=p0[1] + (p1[1] - p0[1]) * k)
                Vm = probe.verts({"L": mid})
                if probe.worst(Vm, "L", 1, parts) < -probe.SQUASH or probe.at_ref(Vm, "L", 1, parts) < -press:
                    return False
            return True

        # the rests first (out of the tool, off the flame), scored; then the way there, best first, until one is clear (2026-12-04: checking
        # the way for every candidate ran 20 min silent and the stall watchdog stopped the bundle build)
        ref_ = (from_h.curls[1], from_h.thumb_y) if from_h is not None else ((a0, b0, c0), y0)

        def judge(a, b, c, ty):
            hh = with_(h, curls={1: (float(a), float(b), float(c))}, thumb_y=float(ty))
            g = gap(hh)
            if g < gap_min:
                return None
            V = probe.verts({"L": hh})
            if probe.worst(V, "L", 1, parts) < -probe.SQUASH + margin or probe.at_ref(V, "L", 1, parts) < -press + margin:
                return None
            skin = float(probe.at_ref(V, "L", 1, parts))
            change = abs(a - ref_[0][0]) + abs(b - ref_[0][1]) + abs(c - ref_[0][2]) + abs(ty - ref_[1])
            return (1000.0 * abs(skin - 0.0008) + 0.05 * change, hh, skin, g, (a, b, c, ty))
        grid = [x for x in itertools.product(range(-40, 41, 10), range(0, 61, 10), range(0, 61, 10), range(-30, 51, 10)) if x[1] >= x[2] - 25]
        pool = grasp._pool()
        judged = list(pool.map(lambda x: judge(*x), grid)) if pool is not None else [judge(*x) for x in grid]
        cands = [j for j in judged if j is not None]
        cands.sort(key=lambda x: x[0])
        grasp.say(f"    {label}: {len(cands)} rests off the flame")
        best = None
        if from_h is None:
            best = cands[0] if cands else None
        else:
            up = [lf for lf in lifts if clear_leg(from_pt, lf)]
            for n, cand in enumerate(cands):
                if n % 25 == 0:
                    grasp.say(f"    {label}: checking the way to rest {n + 1}/{len(cands)}")
                to = (np.array(cand[4][:3], float), float(cand[4][3]))
                via = next((lf for lf in up if clear_leg(lf, to)), None)
                if via is not None:
                    best, lift_pt = cand, via
                    break
        report = ({"thumb to flame mm": [round(g0 * 1000), round(best[3] * 1000)], "skin to case mm": round(best[2] * 1000, 1), "thumb": best[4]}
                  if best else f"none: kept ({round(g0 * 1000)} mm from the flame)")
        return (best[1] if best else h), (lift_pt if from_h is not None else None), report

    @_once
    def index_wrap(self, tool, h, grip, state, label, keep_local=(), keep_min=0.02, press=0.0008, margin=0.001):
        """index_wrap_fit, kept in the fit cache by its inputs."""
        key = grasp._key("index_wrap v5", tool, h, np.asarray(grip[0]), np.asarray(grip[1]), sorted(state.items()),
                         [np.asarray(p, float) for p in keep_local], keep_min, press, margin, grasp.Probe.SQUASH, len(self.probe.hands))
        hand, report = grasp._cached(key, lambda: self.index_wrap_fit(tool, h, grip, state, label, keep_local, keep_min, press, margin))
        self.reports.setdefault("index wrap", {})[label] = report
        print(f"  index wrap {label}: {report}", flush=True)
        return hand

    def index_wrap_fit(self, tool, h, grip, state, label, keep_local=(), keep_min=0.02, press=0.0008, margin=0.001):
        """The left index wrapped round the case in a natural curl (each outer joint a little less bent than the one before it,
        as a relaxed grip lies: Joel 2026-12-04, "the pointer finger still looks unnatural"; build 10's fixed 90 / 40 outer
        joints only tucked it), its glove out of the tool at `state`, its tip on the case (within 3 mm), kept_min from
        `keep_local` (tool-frame points: the flame, the open lid's edge). The fullest wrap that fits wins."""
        probe = self.probe
        pose = self.tool_pose(h, grip)
        parts = self.parts_root(tool, state, pose, merge=True)
        keep = np.asarray([self.tool_point(pose, p) for p in keep_local], float) if len(keep_local) else None
        best = bent = near = None
        why = {"near the lid / flame / case top": 0, "into the case": 0, "tip off the case": 0}
        why_bent = dict(why)                 # the same, for the poses with the knuckle at 30 deg or more
        sp0 = float(h.spreads.get(2, 0.0))
        for a, sp in itertools.product(range(10, 81, 7), (0.0, -10.0, 10.0, -20.0, 20.0)):
            for b in range(20, 101, 8):
                for k in (0.5, 0.62, 0.75):
                    c = b * k
                    hh = with_(h, curls={2: (float(a), float(b), float(c))}, spreads={2: sp0 + sp})
                    tally = (lambda r: (why.__setitem__(r, why[r] + 1), a >= 30 and why_bent.__setitem__(r, why_bent[r] + 1)))
                    if keep is not None:
                        pts = np.asarray(self.hand_points_cam("L", hh)[9:17])
                        if float(np.min(np.linalg.norm(pts[:, None, :] - keep[None, :, :], axis=2))) < keep_min:
                            tally("near the lid / flame / case top")
                            continue
                    V = probe.verts({"L": hh})
                    if probe.worst(V, "L", 2, parts) < -probe.SQUASH + margin or probe.at_ref(V, "L", 2, parts) < -press + margin:
                        tally("into the case")
                        continue
                    tip = probe.at_ref(V, "L", 2, parts, segs=(3,))
                    # (2026-12-05: with the re-seated Zibbo no pose put the tip on the case and the index stayed as the seat left it, straight out.
                    # The fallback is the most naturally curled pose that is clear of the case, the lid and the flame, its tip as near the case as
                    # can be: a curled finger just off the case reads as holding it, a straight one does not.)
                    relaxed = -1000.0 * tip - 3.0 * max(0.0, 30.0 - a) - 2.0 * max(0.0, b - 80.0) + 0.2 * (a + b + c)
                    if near is None or relaxed > near[0]:
                        near = (relaxed, hh, (a, b, round(c)), tip)
                    if tip > 0.003:
                        tally("tip off the case")
                        continue
                    # (2026-12-05, Joel: "fix the knuckle too if it's still straight": the fullest wrap alone always came out with the knuckle at
                    # the grid's floor, 10 deg, and the outer joints hooked 84 / 63: a straight finger with a bent tip. The knuckle now pays 3 a
                    # degree under 30 and an outer joint past 80, so a curl that starts at the knuckle wins wherever one fits.)
                    # (the bent-knuckle preference and the swing aside picked 17 / 92 / 69 swung 20 deg: a tighter hook, no better: on this seat
                    # no knuckle bend fits. Build 15's fullest wrap, unswung, until the photo grip.)
                    if sp != 0.0:
                        continue
                    score = a + b + c - 400.0 * max(0.0, tip - 0.0008)
                    if best is None or score > best[0]:
                        best = (score, hh, (a, b, round(c), sp), tip)
                    if a >= 30 and (bent is None or score > bent[0]):
                        bent = (score, (a, b, round(c), sp))
        if best is not None:
            report = {"curls, spread": best[2], "tip gap mm": round(best[3] * 1000, 1), "knuckle >= 30 possible": bent[1] if bent else "no",
                      "knuckle >= 30 rejected": why_bent}
            return best[1], report
        if near is not None:
            return near[1], {"fallback (no tip on the case)": near[2], "tip gap mm": round(near[3] * 1000, 1), "rejected": why}
        return h, {"none: kept": why}

    @_once
    def hook_finger(self, tool, h, grip, label, digit=2, press=0.0008, margin=0.0, state=None):
        """A left finger hooked round the tool: its three joints searched separately (close_fingers' one curl pattern
        stops at the first touch: on the matchbox the index met the top face at closure 0.4 and lay straight out along
        it, 1.05-2.54 s, where the right hand picks). The most flexed pose whose glove stays out of the tool (the
        seat's rule) with its last segment on the tool wins; none found keeps the hand."""
        probe = self.probe
        parts = self.parts_root(tool, state or {}, self.tool_pose(h, grip), merge=True)
        best = None
        for a in range(8, 81, 12):
            for b in range(10, 111, 12):
                for c in range(6, 81, 15):
                    hh = with_(h, curls={digit: (a, b, c)})
                    V = probe.verts({"L": hh})
                    if probe.worst(V, "L", digit, parts) < -probe.SQUASH + margin or probe.at_ref(V, "L", digit, parts) < -press + margin:
                        continue
                    tip = probe.at_ref(V, "L", digit, parts, segs=(3,))
                    if tip > 0.003:
                        continue
                    score = a + b + c
                    if best is None or score > best[0]:
                        best = (score, hh, (a, b, c), tip)
        self.reports.setdefault("hook", {})[label] = ({"curls": best[2], "tip gap mm": round(best[3] * 1000, 1)}
                                                      if best else "none: kept")
        return best[1] if best else h

    def snap(self, h, pose, centre_local, axis_local, deg):
        """Hand h turned `deg` about the line through a point of the tool (tool frame) along a tool-frame direction:
        a flick of the wrist, the tool turning with the hand."""
        c = self.tool_point(pose, centre_local)
        a = nrm(self.tool_dir(pose, axis_local))
        return with_(h, pos=c + rodrigues(np.asarray(h.pos, float) - c, a, deg), fingers=nrm(rodrigues(h.fingers, a, deg)),
                     palmar=nrm(rodrigues(h.palmar, a, deg)), hint=nrm(rodrigues(np.asarray(h.hint, float), a, deg * 0.5)))

    @_once
    def touch(self, h, pose, tool, state, local, normal, label=None, digit=1, press=0.0, alts=(), pick=None, clear=False):
        """The left thumb's skin onto a point of the tool (tool frame), the tool at `pose`, its parts at `state`.
        alts: more (local, normal) spots to try; the cleanest wins (no part entered first, then the pad nearest its
        spot). pick: a list to record which spot won (index), so a sweep keeps one contact all the way."""
        parts = self.parts_root(tool, state, pose, merge=True)
        spots = [(local, normal)] + list(alts)
        best = None
        for k, (loc, nor) in enumerate(spots):
            hh, r = grasp.touch(self.probe, self, "L", h, digit, self.tool_point(pose, loc), self.tool_dir(pose, nor), parts[0],
                                label=None, press=press, clear=clear)
            score = (10.0 * (max(0.0, -r["skin to part mm"] - press * 1000 - 0.3) + max(0.0, -r["thickest mm"] - grasp.Probe.SQUASH * 1000 - press * 1000))
                     + (abs(r["skin to part mm"] - 0.8) if clear else r["pad skin to target mm"]))
            if best is None or score < best[0]:
                best = (score, hh, r, k)
        if label:
            self.reports.setdefault("touch", {})[label] = dict(best[2], spot=best[3])
            grasp.say(f"    chose {label}: spot {best[3]} {best[2]}")
        if pick is not None:
            pick.append(best[3])
        return best[1]

    # --- the tool placed in the fist for a natural thumb (visual pass stage 3) -----------------------------------
    NATURAL = [(a, b, c, float(ty)) for a, b, c, ty in itertools.product(range(-48, 49, 12), range(-10, 56, 8), range(0, 63, 8), range(-16, 49, 8))]

    def natural_reach(self, h, pose, spots):
        """How far (mm) the left thumb's bone line misses each contact spot (tool-frame point + outward normal; the bone runs
        a pad's thickness, 12.5 mm, off the skin) with natural joints only, plus the bend it needs: [(miss mm, bend deg)]."""
        aims = [self.tool_point(pose, np.asarray(p, float) + np.asarray(n, float) / np.linalg.norm(n) * 0.0125) for p, n in spots]
        best = [(1e9, 0.0)] * len(aims)
        for a, b, c, ty in self.NATURAL:
            tip = self.thumb_tip("L", with_(h, curls={1: (a, b, c)}, thumb_y=ty))
            bend = grasp.thumb_bend(b, c)
            for k, aim in enumerate(aims):
                d = float(np.linalg.norm(tip - aim)) * 1000
                if d + 0.3 * bend < best[k][0] + 0.3 * best[k][1]:
                    best[k] = (d, bend)
        return best

    REST_EASY, REST_BEND_COST = (25.0, 25.0), 0.003     # a resting thumb: past 25 deg at MCP or IP costs 3 mm of miss a degree

    @contextlib.contextmanager
    def easy_thumb(self):
        """Thumb fits inside it rank bends past REST_EASY at REST_BEND_COST (grasp's cache key carries the cost: no mix-up)."""
        was = grasp.THUMB_BEND_COST, grasp.THUMB_EASY
        grasp.THUMB_BEND_COST, grasp.THUMB_EASY = self.REST_BEND_COST, self.REST_EASY
        try:
            yield
        finally:
            grasp.THUMB_BEND_COST, grasp.THUMB_EASY = was

    # Wider seat for the Zibbo / SurvL (Joel 2026-12-05: "the left thumb still looks unnatural"): build 15's SurvL thumb held its lever
    # hooked (MCP 44-54, IP 39-45 deg from rest, 5.2-9.0 s), the Zibbo's struck at 44 / 38: within +-8 mm / 20 deg of the hand-set seat no
    # natural thumb reached, and a degree past the easy bend cost only 0.3 mm of miss. These two search +-16 mm / 40 deg and pay 1 mm a degree.
    WIDE_SHIFTS = [(x, y, z) for x in (-0.016, -0.008, 0.0, 0.008, 0.016) for y in (-0.008, 0.0, 0.008) for z in (-0.016, -0.008, 0.0, 0.008, 0.016)]
    WIDE_ROLLS = (-40.0, -20.0, 0.0, 20.0, 40.0)

    @_once
    def thumb_grip(self, h, grip, spots, label, shifts=None, rolls=(0.0,), bend_w=0.3, wrap=None, index_room=False):
        """The grip (tool in the palm's frame) whose natural thumb reaches every spot best, the tool kept exactly where it is
        (at h with `grip`) and the palm re-solved round it: returns (hand, grip). The hand-set grips needed 70-75 deg at both
        outer thumb joints (the Zibbo and SurvL, every frame) or reached nothing (the Crickent's thumb struck the air)."""
        pos, rot = self.tool_pose(h, grip)
        # wrap (a tool name): the fingers must still close round it (Joel 2026-12-05, screenshot: "the left pointer finger is sticking straight
        # out basically the zibbo is floating in the left hand": build 17's seat, chosen for the thumb alone, moved the case 16 mm across the
        # fist and the closed fingers stopped 13 / 28 mm short of it). Each candidate pays, in mm like the thumb's miss, how far the index and
        # middle (and half the ring) PIP / DIP joints stand off the case beyond a finger's half-thickness, in the hand's carry curls.
        wrap_tree = None
        if wrap is not None:
            from scipy.spatial import cKDTree
            pts = []
            for v, t in self.parts_root(wrap, {}, (pos, rot), merge=True):
                a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
                for i, jj in itertools.product(range(6), range(6)):
                    if i + jj <= 5:
                        pts.append(a + (b - a) * (i / 5) + (c - a) * (jj / 5))
            wrap_tree = cKDTree(np.concatenate(pts))

        def wrap_gap(hh):
            if wrap_tree is None:
                return 0.0
            palm = (self.rig.to_root(hh.pos), choreo.palm_rotation(self.rig, hh.fingers, hh.palmar))
            fp = self.finger_points("L", *palm, dict(hh.curls))
            gap = 0.0
            for k, w in ((0, 1.0), (1, 1.0), (2, 0.5)):          # index, middle, ring
                d, _ = wrap_tree.query(np.array([fp[3 * k + 1], fp[3 * k + 2]]))
                gap += w * max(0.0, float(d.min()) - 0.010) * 1000
            # ... and never INTO it (build 18: the SurvL sat 5.6-5.9 mm inside the left middle finger's first segment through the whole
            # light-up, frame_check: the gap cost alone pulled the hand onto it). Each finger's three segments, a finger's half-thickness off
            # the tool's surface, 3 mm of cost a mm.
            for k in range(4):
                a_, b_, c_ = (np.asarray(x, float) for x in fp[3 * k:3 * k + 3])
                d, _ = wrap_tree.query(np.array([a_, (a_ + b_) / 2, b_, (b_ + c_) / 2, c_]))
                gap += 3.0 * sum(max(0.0, 0.0085 - float(x)) for x in d) * 1000
            if index_room:
                # the index must be able to curl from the knuckle round the case (2026-12-05: build 15's seat pressed the case against the index's
                # base: every pose with the knuckle at 30 deg or more went into it, 1254 of 1254, and the wrap could only hook the tip). A natural
                # curl, knuckle 45: its first two segments clear of the case by a finger's half-thickness, its last joint within reach of it.
                bent = self.finger_points("L", *palm, {**dict(hh.curls), 2: (45.0, 55.0, 35.0)})
                b0, b1, b2 = (np.asarray(x, float) for x in bent[0:3])
                d, _ = wrap_tree.query(np.array([(b0 + b1) / 2, b1, (b1 + b2) / 2, b2]))
                gap += sum(max(0.0, 0.009 - float(x)) for x in d[:3]) * 1000 * 2.0 + max(0.0, float(d[3]) - 0.016) * 1000
            return gap
        shifts = shifts or [(x, y, z) for x in (-0.008, -0.004, 0.0, 0.004, 0.008) for y in (-0.006, 0.0, 0.006) for z in (-0.008, -0.004, 0.0, 0.004, 0.008)]
        rows = []
        for roll in rolls:
            q = rigfk.qmul(grip[1], rigfk.qaxis((0.0, 0.0, 1.0), roll)) if roll else grip[1]
            for d in shifts:
                g = (np.asarray(grip[0], float) + np.asarray(d, float), q)
                palm = self.palm_from_prop(pos, rot, g)
                hh = self.hand_from_palm("L", *palm, dict(h.curls), dict(h.spreads), thumb_y=h.thumb_y, hint=h.hint)
                reach = self.natural_reach(hh, (pos, rot), spots)
                miss = max(r[0] for r in reach)
                gap = wrap_gap(hh)
                score = miss + bend_w * sum(r[1] for r in reach) / len(reach) + 0.5 * self.cost("L", hh) + 0.05 * abs(roll) + gap
                rows.append((score, miss, d, roll, hh, g, reach, gap))
        rows.sort(key=lambda r: r[0])
        score, miss, d, roll, hh, g, reach, gap = rows[0]
        base = next(r for r in rows if not any(r[2]) and r[3] == 0.0)
        self.reports.setdefault("thumb grip", {})[label] = {
            "shift mm": [round(x * 1000) for x in d], "roll": roll, "thumb miss mm (bend)": [(round(m, 1), round(b)) for m, b in reach],
            "before": [(round(m, 1), round(b)) for m, b in base[6]], "wrist": [float(x) for x in self.wrist("L", hh)],
            "finger gap mm": round(gap, 1), "finger gap before mm": round(base[7], 1)}
        grasp.say(f"    thumb grip {label}: {self.reports['thumb grip'][label]}")
        return hh, g

    # --- the Crickent (the classic light-ups: smoker_start, _b, _c) ------------------------------------------
    # The held lighter is the client's procedural one (CigaretteArt.LighterBody/LighterWheel: the game Crickent's bounds),
    # in the carrier's frame at the 0.75 hand scale, metres; its top is -z, the hood and nozzle on +x, the gas lever on -x
    # and the spark wheel between them, just above the lever's inner end.
    CK = 0.75 / 1000.0
    CK_WHEEL = np.array([-1.1, 0.0, -51.3]) * CK
    CK_WHEEL_R = 5.0 * CK
    CK_LEVER = np.array([-7.4, 0.0, -47.6]) * CK          # the lever's top at its inner end, by the wheel: where a thumb rolled off the wheel holds it down

    def crickent_part(self, pose):
        """The procedural lighter as one mesh (root frame) at `pose`: body, hood, nozzle, wheel, lever."""
        k = self.CK
        boxes = [((-14.3, -7.35, -44.0), (14.3, 7.35, 56.4)), ((3.2, -6.9, -55.4), (14.0, 6.9, -43.5)),
                 ((6.25, -1.25, -56.35), (8.75, 1.25, -55.0)), ((-14.0, -5.6, -47.6), (-5.8, 5.6, -43.5))]
        V, T = [], []
        for lo, hi in boxes:
            lo, hi = np.array(lo) * k, np.array(hi) * k
            base = len(V)
            V += [np.array([(hi if i & 1 else lo)[0], (hi if i & 2 else lo)[1], (hi if i & 4 else lo)[2]]) for i in range(8)]
            for a, b, c, d in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
                T += [(base + a, base + b, base + c), (base + a, base + c, base + d)]
        n, half = 20, 4.2 * k
        base = len(V)
        for y in (-half, half):
            for i in range(n):
                a = 2 * math.pi * i / n
                V.append(self.CK_WHEEL + np.array([math.cos(a) * self.CK_WHEEL_R, y, math.sin(a) * self.CK_WHEEL_R]))
        for i in range(n):
            j = (i + 1) % n
            T += [(base + i, base + j, base + n + j), (base + i, base + n + j, base + n + i)]
        V = np.array(V)
        M = preview.q2m(pose[1])
        return V @ M.T + pose[0], np.array(T)

    def ck_touch(self, h, spot, normal, label, press=0.0, clear=False, near=None):
        pose = self.tool_pose(h, self.light_grip)
        part = self.crickent_part(pose)
        if isinstance(near, Hand):
            near = tuple(near.curls[1]) + (near.thumb_y,)
        hh, rep = grasp.touch(self.probe, self, "L", h, 1, self.tool_point(pose, spot), self.tool_dir(pose, normal), part,
                              label=label, press=press, clear=clear, near=near)
        return hh

    def ck_wheel(self, phi):
        """A point on the wheel's rim and its outward normal, phi deg from its top toward the nozzle (+x)."""
        a = math.radians(phi)
        n = np.array([math.sin(a), 0.0, -math.cos(a)])
        return self.CK_WHEEL + n * self.CK_WHEEL_R, n

    def light_thumbs(self, l_light):
        """The Crickent struck as one: the thumb's pad rests on the wheel's far side (toward the nozzle), rolls back over
        it toward the palm (the wheel turns under it: sparks) and lands on the gas lever, holding it down while the flame
        burns, then lifts off. Every pose is fitted on the glove (grasp.touch, natural thumb bends). The hand-set thumbs
        before (stage 3 audit, 2026-11-27): the cocked thumb hovered 3.6 cm over the lighter's top, struck down through
        the air to a spot past the nozzle and held 74 deg at the tip joint; nothing touched the wheel or the lever."""
        if self.probe is None:
            return super().light_thumbs(l_light)
        if hasattr(self, "_ck_thumbs"):
            return self._ck_thumbs
        lever_n = (0.0, 0.0, -1.0)
        # the lever is ~1.2 cm past the wheel toward the palm and 1 cm lower: with the lighter where the hand-set grip held
        # it, the natural thumb ended 6.5 mm short of it (turning the whole hand turns the lighter with it: no help). The
        # lighter sits differently in the fist instead (thumb_grip), so one natural thumb rests on the wheel and holds the lever
        c, n = self.ck_wheel(28.0)
        spots = [(c, n), self.ck_wheel(-40.0), (self.CK_LEVER, lever_n)]
        l_light, self.light_grip = self.thumb_grip(l_light, self.light_grip, spots, "crickent", rolls=(-20.0, 0.0, 20.0))
        # the fingers re-closed round the lighter where it now sits (and the palm off it), on the glove
        l_light, self.light_grip = self.seat("crickent", l_light, self.light_grip, {}, "crickent")
        # the ring and little fingers: the seat's one curl pattern closed them to a full fist beside the lighter (PIP 124 deg,
        # the little finger 18 mm off it); each joint searched on its own hooks them round its lower end, else they keep the
        # hand-set curls
        for d in (4, 5):
            hooked = self.hook_finger("crickent", l_light, self.light_grip, f"crickent {('ring', 'little')[d - 4]}", digit=d)
            l_light = hooked if hooked.curls[d] != l_light.curls[d] else with_(l_light, curls={d: LIGHTER_CURLS[d]})
        # the middle finger eased off a little: the lighter's corner sat 4.4 mm in the thickest glove (2.0 in the default)
        l_light = with_(l_light, curls={3: tuple(0.95 * c for c in l_light.curls[3])})
        ready_h = with_(l_light, move=(0.0, -0.008, -0.002))
        ready = self.ck_touch(ready_h, c, n, "crickent rest on the wheel")
        light = self.ck_touch(l_light, self.CK_LEVER, lever_n, "crickent lever held", press=0.0015, near=ready)
        lift = self.ck_touch(with_(l_light, move=(0.0, 0.002, 0.001)), self.CK_LEVER, lever_n, None, press=0.0015, near=light)
        hold = self.ck_touch(with_(l_light, move=(0.0, 0.001, 0.0)), self.CK_LEVER, lever_n, None, press=0.0015, near=light)
        off = self.ck_touch(with_(l_light, move=(0.0, -0.006, -0.001)), self.CK_LEVER + np.array([0.0, 0.0, -0.006]), lever_n,
                            "crickent lever let go", clear=True, near=light)
        # the roll: 0.13 s from the rest on the wheel over its top to the lever (a quick, firm stroke), the hand rising
        # the last 8 mm with it; the wheel turns on the click (FlameFx)
        roll_t = frames(0.0, 0.13)
        rolls = {}
        for last in (True, False):
            out = []
            prev = ready
            for k, t in enumerate(roll_t[:-1]):
                u = k / (len(roll_t) - 1)
                hh = style_classic.lerp_hand(ready_h, l_light, ease(u))
                c, n = self.ck_wheel(28.0 - 118.0 * ease(u, "in"))
                prev = ready if k == 0 else self.ck_touch(hh, c, n, f"crickent roll {28.0 - 118.0 * ease(u, 'in'):.0f}{'' if last else ' dud'}", press=0.0006, near=prev)
                out.append((t - roll_t[-1], prev))
            end = light if last else self.ck_touch(l_light, self.CK_LEVER, lever_n, "crickent dud on the lever", near=prev)
            out.append((0.0, end, "in"))
            rolls[last] = out
        dud = [(0.07, off)]
        self.contact_times["crickent"] = [t for t, *_ in rolls[True]]
        self._ck_thumbs = {"ready": ready, "light": light, "lift": lift, "hold": hold, "off": off,
                           "roll": lambda last: rolls[last], "dud": dud}
        # the shield round the hand that finally holds the lighter (shield.py), on the glove
        import shield
        self.shield, self.shield_report = shield.fit(self, light)
        return self._ck_thumbs

    # --- the right hand's share of every light-up: cigarette to the lips and back --------------------------
    def right_lips(self, take, length, wait_keys, name=None):
        """Up from the entry pose, the cigarette left in the lips at 0.92 s, `wait_keys` (the right hand's job while the
        cigarette is in the lips), back to the lips to take it at `take`, the relaxed hold by take + 0.8."""
        r_mouth, lips = self.r_at_mouth(DIP_LIGHT, self.placed_dir())
        r_open = self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)[0]
        r_release = self.r_release_pose()
        r_take, _ = self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)
        r_grab, _ = self.r_at_mouth(DIP_LIGHT, self.placed_dir())
        keys = [key(0.0, self.entry_r), key(0.40, self.rise_pass(r_mouth), "pass"),
                key(0.72, self.near_lips(r_mouth), "pass", (0.03, 0.02, 0.0) if self.held_grip == "v" else (0.01, 0.0, 0.0)), key(0.86, r_mouth),
                key(0.92, r_mouth), key(0.97, r_open), key(1.05, r_release, "away")]
        keys += wait_keys
        keys += [key(take - 0.12, r_take, "smooth", (0.035, -0.025, 0.0)), key(take, r_grab), key(take + 0.10, r_grab),
                 key(take + 0.32, self.near_lips(r_grab, 0.03), "pass"), *self.way_down(take, r_grab),
                 key(take + 0.80, self.relax, "smooth", (0.03, -0.03, 0.0)), key(length, self.relax)]
        if name:
            self.lips_window[f"smoker_start_{name}"] = (0.92, take)
        return keys, lips

    def cleared(self, right, left, grip, take):
        import golden
        lips = self.lips_track(take)(2.0)[1:]
        a = self.rig.to_cam(lips[0])
        b = self.rig.to_cam(lips[0] + rigfk.qrot(lips[1], np.array([0.0, 0.0, 0.084])))

        def obstacles(t):
            lh = left.at(t)
            pts = list(self.hand_points_cam("L", lh))
            pose = self.tool_pose(lh, grip)
            pts += [self.rig.to_cam(pose[0] + rigfk.qrot(pose[1], np.array(o))) for o in golden.TOOL_PTS]
            return np.asarray(pts), (a, b) if 1.1 < t < take - 0.15 else None

        keys = list(right.keys)
        n0 = sum(1 for k in keys if k[0] < 0.92)
        n1 = sum(1 for k in keys if k[0] <= take + 0.11)
        # a key that itself lies in the left hand (the planner only moves the way between keys: the pinch's withdrawal met the
        # Zibbo's left index, 8 mm, 2026-11-29): moved, as little as it takes
        for i in range(n0, n1):
            t = keys[i][0]
            if not 1.1 < t < take - 0.15:
                continue
            h = keys[i][1]

            def room(hh):
                P = np.asarray(self.hand_points_cam("R", hh))
                left_pts, seg = obstacles(t)
                m = float(np.min(np.linalg.norm(P[:, None, :] - left_pts[None, :, :], axis=2))) - golden.CLEAR_LEFT
                return m if seg is None else min(m, float(np.min(golden._seg_dist(P, seg))) - golden.CLEAR_CIG)
            if t > 1.5 or room(h) >= 0.0:           # (later: the shield, beside the flame on purpose)
                continue
            best = None
            for dx in (0.0, 0.015, 0.03, 0.045, 0.06):
                for dy in (0.0, -0.02, -0.04, -0.06, -0.08):
                    for dz in (-0.04, -0.02, 0.0, 0.02):
                        hh = with_(h, move=(dx, dy, dz))
                        fl, dv, tw = (abs(float(x)) for x in self.wrist("R", hh))
                        c = (60.0 * max(0.0, -room(hh)) * 10.0 + float(np.linalg.norm((dx, dy, dz))) * 20.0
                             + 0.1 * (max(0.0, fl - 72) + max(0.0, dv - 38) + max(0.0, tw - 95))
                             + 20.0 * max(0.0, float(hh.pos[0]) - max(0.16, 0.75 * float(hh.pos[2]))))
                        if best is None or c < best[0]:
                            best = (c, hh, (dx, dy, dz))
            self.reports.setdefault("moved keys", []).append((self.held_grip, round(t, 2), best[2], round(room(h) * 1000, 1), round(room(best[1]) * 1000, 1)))
            keys[i] = keys[i][:1] + (best[1],) + tuple(keys[i][2:])
        mid, done = golden.clear_keys(self, keys[n0:n1], obstacles)
        self.reports.setdefault("cleared right", []).append((self.held_grip, done))
        return style_classic.Track(keys[:n0] + mid + keys[n1:], flow=True)

    def r_release_pose(self):
        """The right hand just off the cigarette it left in the lips (1.06 s)."""
        r_open = self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)[0]
        return with_(r_open, move=tuple(-nrm(r_open.palmar) * 0.02 + np.array([0.006, -0.012, -0.004])))

    def back_via(self, r_take, aside):
        """The point the pinch and cupped hands pass on the way back to the cigarette: beside the lips, turned as they will
        take it. Where that bends the wrist past comfort (the cupped one was 83 deg and 71 deg sideways there), the nearest
        place and turn, part of the way back toward the aside pose, that doesn't."""
        base = with_(r_take, move=(0.075, -0.05, 0.0))

        def past(h, lims=(62.0, 28.0, 85.0)):
            return sum(max(0.0, abs(float(x)) - lim) for x, lim in zip(self.wrist("R", h), lims))
        if past(base, (75.0, 40.0, 100.0)) == 0.0:
            return base
        best = None
        for u in (0.0, 0.2, 0.4, 0.6):
            f, p = style_classic.turn_part(r_take, aside, u) if u else (r_take.fingers, r_take.palmar)
            for dx in (0.02, 0.04, 0.06, 0.075):
                for dy in (-0.10, -0.075, -0.05, -0.025, 0.0):
                    for dz in (-0.02, 0.0, 0.03):
                        h = with_(r_take, move=(dx, dy, dz), fingers=f, palmar=p)
                        c = past(h) + 150.0 * float(np.linalg.norm(np.array([dx - 0.075, dy + 0.05, dz]))) + 12.0 * u
                        if best is None or c < best[0]:
                            best = (c, h, (u, dx, dy, dz))
        self.reports.setdefault("back via", {})[self.held_grip] = (round(best[0], 1), best[2], [round(float(x)) for x in self.wrist("R", best[1])])
        return best[1]

    def cup_keys(self, take, cup, s0, ember, E):
        """The right hand's job in the Zibbo's and the SurvL's light-ups: the Crickent's shield (style_classic.start), there by
        the first strike (s0), round the flame till it goes out at E, then back for the cigarette."""
        r_take = self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)[0]
        return self.shield_keys(cup, self.r_release_pose(), r_take, s0, ember, E, take)

    def cup_for(self, tool, grip, frames_):
        """The Crickent's shield hand itself (shield.py), moved and turned as little as it takes to stand
        clear of this tool's open lid or cap and of the left hand at each of frames_: [(left hand, tool state)]. The
        fingers are never changed."""
        if self.probe is not None and not hasattr(self, "_ck_thumbs"):
            # the shield is fitted round the disposable's final left hand (light_thumbs); a style that builds only tool light-ups
            # (the SurvL's, made at LIP_DIR_SURV) must fit it too, or it cups from Classic's first, unfitted shield
            # (2026-12-02: the SurvL's cup moved 61 mm, right wrist 69 deg, against 7 mm / 50 when the disposable came first)
            self.light_thumbs(self.l_light)
        base = self.shield
        rep = []
        out = grasp._cached(grasp._key("cup_for v3", base, tool, np.asarray(grip[0]), np.asarray(grip[1]),
                                       *[h for h, _ in frames_], *[sorted(st.items()) for _, st in frames_]),
                            lambda: self._cup_for(tool, grip, frames_, base, rep))
        h, report = out
        self.reports.setdefault("cup", {})[tool] = report
        print(f"  cup for the {tool}: {report}", flush=True)
        return h

    def _cup_for(self, tool, grip, frames_, base, rep):
        from scipy.spatial import cKDTree
        import shield
        import frame_check
        rig, probe = self.rig, self.probe
        clouds, trees = [], []
        for k, hm in enumerate(probe.hands):
            side = frame_check.arm_sides(hm)
            V = probe.verts({"R": base})[k]
            sel = np.nonzero((side == "R") & (np.linalg.norm(V - rig.to_root(base.pos), axis=1) < 0.21))[0]
            T, R = rig.to_root(base.pos), preview.q2m(choreo.palm_rotation(rig, base.fingers, base.palmar))
            clouds.append((V[sel] - T) @ R)
            import contact
            for lh, st in frames_:
                L = probe.verts({"L": lh})[k]
                nl = contact.vertex_normals(L, hm.tris)
                ls = np.nonzero((side == "L") & (np.linalg.norm(L - rig.to_root(self.tip_light_cam()), axis=1) < 0.24))[0]
                trees.append((k, cKDTree(L[ls]), L[ls], nl[ls], 0.004))
                if k == 0:
                    pts = []
                    for v, t in self.parts_root(tool, st, self.tool_pose(lh, grip), merge=True):
                        a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
                        for i, jj in itertools.product(range(7), range(7)):
                            if i + jj <= 6:
                                pts.append(a + (b - a) * (i / 6) + (c - a) * (jj / 6))
                    pts = np.concatenate(pts)
                    trees.append((None, cKDTree(pts), None, None, 0.005))
        tip = np.asarray(self.tip_light_cam())
        tn = np.linalg.norm(tip)

        def cost(h, full=False):
            T, R = rig.to_root(h.pos), preview.q2m(choreo.palm_rotation(rig, h.fingers, h.palmar))
            P = [c @ R.T + T for c in clouds]
            worst_l = worst_t = 0.05
            c = 0.0
            for k, tree, pts, nl, need in trees:
                for kk in ([k] if k is not None else range(len(P))):
                    d, j = tree.query(P[kk], distance_upper_bound=0.04)
                    ok = np.isfinite(d)
                    if not ok.any():
                        continue
                    if k is None:
                        g = float(d[ok].min())
                        worst_t = min(worst_t, g)
                    else:
                        sgn = np.einsum("ij,ij->i", P[kk][ok] - pts[j[ok]], nl[j[ok]])
                        g = float(np.where((sgn < 0) & (d[ok] < 0.03), -d[ok], d[ok]).min())
                        worst_l = min(worst_l, g)
                    c += max(0.0, need - g) * 6000
            Pc = np.array([rig.to_cam(p) for p in P[0][::3]])
            n = np.linalg.norm(Pc, axis=1)
            m = (Pc[:, 2] > 0.02) & (n < tn + 0.004)
            see = float(np.degrees(np.arccos(np.clip((Pc[m] / n[m, None]) @ (tip / tn), -1, 1))).min()) if m.any() else 90.0
            c += 25 * max(0.0, 6.0 - see)
            fl, dv, tw = (abs(float(x)) for x in self.wrist("R", h))
            c += 2 * max(0.0, fl - 66) + 3 * max(0.0, dv - 26) + max(0.0, tw - 78)
            mv = np.asarray(h.pos) - np.asarray(base.pos)
            c += 3000 * max(0.0, -float(mv[2]))                      # (never nearer the eye)
            c += 900 * float(np.linalg.norm(mv)) + 300 * max(0.0, abs(float(mv[1])) - 0.015)
            # (2026-12-06: the flame seen past the cup, at the game's depth: shield.flame_cover)
            cover = shield.flame_cover(self, h)
            c += 4.0 * cover
            c += 0.9 * math.degrees(math.acos(max(-1, min(1, float(np.dot(h.palmar, base.palmar)))))) + 0.9 * math.degrees(
                math.acos(max(-1, min(1, float(np.dot(h.fingers, base.fingers))))))
            if full:
                return c, dict(moved_mm=[round(float(x) * 1000) for x in mv], left_mm=round(worst_l * 1000, 1), tool_mm=round(worst_t * 1000, 1),
                               clear_of_view_deg=round(see, 1), flame_cover=cover, wrist=[round(x) for x in (fl, dv, tw)])
            return c
        best = (cost(base), base)
        for dx, dy, dz in itertools.product((0.0, 0.012, 0.024, 0.036, 0.048), (-0.012, 0.0, 0.012, 0.024), (-0.012, 0.0, 0.015, 0.03, 0.045)):
            h = with_(base, move=(dx, dy, dz))
            c = cost(h)
            if c < best[0]:
                best = (c, h)
        rng = np.random.default_rng(4)
        c, h = best
        for it in range(420):
            u = 1.0 - 0.8 * it / 420
            g = style_classic.turned(h, flex=rng.normal() * 5 * u, dev=rng.normal() * 4 * u, twist=rng.normal() * 5 * u, move=rng.normal(size=3) * 0.005 * u)
            cg = cost(g)
            if cg < c:
                c, h = cg, g
        return h, cost(h, True)[1]

    def tip_light_cam(self):
        return self.rig.to_cam(np.asarray(self.tip_light))

    def left_stow(self, at, stowed, length, hold=None):
        l_stow = self.comfortable("L", self.rest_l.pos + np.array([0.01, 0.02, 0.03]), CARRY_CURLS)
        l_stow.thumb_y = CARRY_THUMB_Y
        if hold is not None:                      # still holding the tool until it's put away
            l_stow = with_(l_stow, curls=dict(hold.curls), thumb_y=hold.thumb_y)
        return [key(stowed, l_stow, "smooth", (-0.02, 0.0, 0.0)), key(stowed + 0.45, self.rest_l), key(length, self.rest_l)]

    def l_up(self, h):
        """The left hand on its way up: low and easy (moving the light pose down bent the SurvL's wrist to (-97, 114)
        deg on the way), the tool in the fist fitted to it, the thumb resting as `h`'s."""
        low = self.comfortable("L", np.asarray(h.pos) + np.array([-0.07, -0.14, -0.03]), CARRY_CURLS)
        return with_(low, curls=dict(h.curls), thumb_y=h.thumb_y)

    def entry_holding(self, h):
        """The entry pose (off screen) with the tool already in the fitted fist."""
        return with_(self.entry_l, curls=dict(h.curls), thumb_y=h.thumb_y)

    # --- the Zibbo ---------------------------------------------------------------------------------------
    def start_zibbo(self, double=False, open_=False):
        G = self.G
        H = np.asarray(G["ZibboHinge"], float)
        OPEN = max(float(G["ZibboLidOpen"]), -125.0)       # flung open about as far as a real one's cam holds it
        W = np.asarray(G["ZibboWheel"], float)
        r = float(G["ZibboWheelRadius"])
        hx, hy = float(G["ZibboHalfX"]), float(G["ZibboHalfY"])
        wick = np.asarray(G["ZibboWick"], float)
        grip = self.raised_grip(LIGHTER_GRIP, ZIBBO_RAISE)
        pose, l_light = self.fit_light(wick, 0.024, grip=grip)
        l_light, grip = self.seat("zibbo", l_light, grip, {}, "zibbo")
        # the ring and little fingers: the seat's one curl pattern ran them to full closure under the case (raised 1.4 cm
        # for the thumb's flick) 9 / 29.5 mm off it; each joint searched on its own hooks them round its lower end
        for d in (4, 5):
            l_light = self.hook_finger("zibbo", l_light, grip, f"zibbo {('ring', 'little')[d - 4]}", digit=d)
        pose = self.tool_pose(l_light, grip)
        side = self._thumb_side(pose, l_light)
        # stage 3: the case placed in the fist for a natural thumb on its jobs (resting on the case's side, under the lid's
        # free end, on the wheel's top and at the end of its roll), then seated and hooked again. With the hand-set grip
        # the natural thumb missed the case side by 5 cm and the lid by 17 mm (it had held 70-75 deg at both joints)
        W0, r0 = np.asarray(G["ZibboWheel"], float), float(G["ZibboWheelRadius"])
        hx0, hy0 = float(G["ZibboHalfX"]), float(G["ZibboHalfY"])
        wheel_at = lambda phi: (W0 + np.array([math.sin(math.radians(phi)), 0.0, -math.cos(math.radians(phi))]) * r0,
                                np.array([math.sin(math.radians(phi)), 0.0, -math.cos(math.radians(phi))]))
        spots = [((-0.006, side * hy0, 0.010), (0, side, 0)), ((-hx0 + 0.006, side * hy0, -0.011), (0.0, side, 0.0)),
                 wheel_at(12.0), wheel_at(-95.0)]
        hold_thumb = None
        if ZIBBO_CONTACT:
            # Joel's photo grip built from its contacts (zgrip3.py; validated with him as pose v5, 2026-12-05): the thumb pad across the upper
            # broad face, the fingers stacked down the case behind it, each touching; the case upright, its flame root where fit_light put it
            import zgrip3
            root_w = pose[0] + rigfk.qrot(pose[1], np.asarray(G["ZibboWick"], float))
            l_light, grip, rep = zgrip3.fit(self, l_light, root_w)
            self.reports["zibbo contact grip"] = rep
            print(f"  zibbo contact grip: {rep}", flush=True)
            pose = self.tool_pose(l_light, grip)
            side = self._thumb_side(pose, l_light)
            hold_thumb = (l_light.curls[1], l_light.thumb_y)       # the lit holding pose's thumb (it rests there before and after)
        elif ZIBBO_PHOTO:
            # Joel's photo grip (2026-12-05, .work/pass18/ref/zibbo_grip_ref.png; zgrip2.py): the case upright in the curl of the fingers, the
            # wheel side toward the thumb, all four fingers on its face with bent knuckles, the lighter re-aimed for an easy wrist (its flame
            # still under the tip). Lab: fingers 0.9 / 0.9 / 7.2 / 0.6 mm off it, none clenched past it, index knuckle 40, wrist -9 / -6 / -59;
            # thumb to the wheel 8.6 mm, end of the roll 14 (build 15: 5.6 / 23). The seat's own index is kept (the old wrap re-hooked it).
            import zgrip2
            OPEN0 = max(float(G["ZibboLidOpen"]), -125.0)
            wick0 = np.asarray(G["ZibboWick"], float)
            lid_edge = [H + ry(OPEN0) @ (np.array([x, y, float(G["ZibboLidTop"])]) - H) for x in (-hx0, 0.0, hx0) for y in (-hy0, hy0)]
            keep = lid_edge + [wick0 + np.array([0.0, 0.0, -dz]) for dz in (0.0, 0.01, 0.02, 0.03)]
            l_light, grip, rep = zgrip2.fit(self, l_light, grip, spots, keep, nozzle=wick, above=0.024, top=24)
            self.reports["zibbo photo grip"] = {k: v for k, v in rep.items() if k not in ("tried", "tool pose")}
            print(f"  zibbo photo grip: {self.reports['zibbo photo grip']}", flush=True)
            pose = self.tool_pose(l_light, grip)
            side = self._thumb_side(pose, l_light)
        elif ZIBBO_GRIP:
            l_light, grip = self.thumb_grip(l_light, grip, spots, "zibbo", rolls=(-20.0, 0.0, 20.0))
            # (build 15's seat, for now: the wide one floated the case (build 17) or sat it over the index; even asking for room for the index
            # to curl from the knuckle (index_room) no seat round this one held it, reached the wheel and let the knuckle bend (2026-12-05).
            # Joel's photo grip (the case out in the fingers, all four curled round its front, the thumb on top) replaces it: next pass.)
            l_light, grip = self.seat("zibbo", l_light, grip, {}, "zibbo regripped")
            for d in (4, 5):
                l_light = self.hook_finger("zibbo", l_light, grip, f"zibbo {('ring', 'little')[d - 4]} regripped", digit=d)
            # the index lay almost straight out to the right past the case (Joel, 2026-12-03); 90 / 40 outer joints still looked wrong
            # (2026-12-04): wrapped round the case in a natural curl instead, clear of the open lid and the flame
            OPEN0 = max(float(G["ZibboLidOpen"]), -125.0)
            wick0 = np.asarray(G["ZibboWick"], float)
            lid_edge = [H + ry(OPEN0) @ (np.array([x, y, float(G["ZibboLidTop"])]) - H) for x in (-hx0, 0.0, hx0) for y in (-hy0, hy0)]
            # and below the case's top: the right hand cups over it for the light (the first wrap met its palm, 9.9 mm)
            top = [np.array([x, y, float(G["ZibboCaseTop"]) - 0.006]) for x in np.linspace(-hx0, hx0, 5) for y in (-hy0, 0.0, hy0)]
            l_light = self.index_wrap("zibbo", l_light, grip, {"Lid.ry": OPEN0}, "zibbo index",
                                      keep_local=lid_edge + top + [wick0 + np.array([0.0, 0.0, -dz]) for dz in (0.0, 0.01, 0.02, 0.03)], keep_min=0.018)
            pose = self.tool_pose(l_light, grip)
            side = self._thumb_side(pose, l_light)
        about = lambda p, th: H + ry(th) @ (np.asarray(p, float) - H)

        # timing
        T_flick0, T_flick1, T_flung = 1.10, 1.20, 1.30
        D = 0.90 if double else 0.0           # the second flick of the wheel, this long after the first
        T_wind, T_roll0, T_roll1 = 1.40 + D, 1.467 + D, 1.60 + D
        # the flame shown longer (Joel: let the player see it): held lit beside the cigarette SHOW s before it is
        # raised (0.3 s rise, was 0.14), and TIP s longer at the tip before the ember catches
        SHOW, TIP = 0.45, 0.30
        T_tip = 1.86 + SHOW + D
        T_show = T_tip - 0.30
        ember = 2.35 + SHOW + TIP + D
        T_away = 2.80 + SHOW + TIP + D
        # the close is a flick (Joel: flick it shut): 0.4 s, was a 0.2 s snap that read as a soft swing
        T_close0, E = 3.067 + SHOW + TIP + D, 3.467 + SHOW + TIP + D
        take = E + self.after_cup()
        length = take + 1.25
        stowed = E + 0.62
        # flicked and struck 3.5 cm left of the tip, where the eye sees past the cigarette in the lips (struck right
        # under the tip, the cigarette covered the thumb on the wheel), then raised to the tip
        ready = lambda h: with_(h, move=(-0.035, -0.022, -0.004))
        # the snap shut starts lower and further left (from 3.2 cm under the tip the thumb met the cigarette, 3.4 mm, at 4.0 s)
        away = lambda h: with_(h, move=(-0.014, -0.042, -0.008))

        lid = {}
        wheel = {}
        thumb = []           # (t, hand as played, mover: identity, the hand is already where it plays)
        same = lambda h: h
        l_ready, l_away = ready(l_light), away(l_light)
        pose_r, pose_a = self.tool_pose(l_ready, grip), self.tool_pose(l_away, grip)
        rest_spots = [((-0.006, side * hy, 0.010), (0, side, 0)), ((-hx + 0.003, side * hy, 0.004), (0, side, 0)),
                      ((-hx + 0.003, side * hy, -0.003), (0, side, 0)), ((-hx, side * 0.002, 0.003), (-1, 0, 0)),
                      ((-0.012, side * hy, -0.002), (0, side, 0))]
        if ZIBBO_PHOTO:
            # the photo grip's thumb rests ON TOP, at the wheel's corner (Joel's photo): the case side is out of an easy thumb's reach there
            # (2026-12-05 check: the relaxed thumb hung 42 mm off the side, its pad 87 mm from it)
            lid_top = float(G["ZibboLidTop"])
            rest_spots = [((-hx + 0.008, 0.0, lid_top), (0.0, 0.0, -1.0)), ((-hx + 0.004, side * hy, lid_top + 0.004), (0, side, 0)),
                          ((-hx, 0.0, lid_top + 0.006), (-1.0, 0.0, 0.0))] + rest_spots

        def rest_at(h, pose_, label=None):
            """The thumb resting on the case, the hand at h (its tool at pose_), fitted there."""
            (p0, n0), alts = rest_spots[0], rest_spots[1:]
            if hold_thumb is not None:
                return with_(h, curls={1: hold_thumb[0]}, thumb_y=hold_thumb[1])     # the photo grip's thumb on the broad face
            # a resting thumb is an easy one (2026-12-05: the wider seat bent it 55 / 55 to reach the case, and handing back the hand's own
            # thumb instead held the tip joint at 64 deg: the "unnatural left thumb"): searched with bends past an easy rest costly
            with self.easy_thumb():
                return self.touch(h, pose_, "zibbo", {}, p0, n0, label, clear=True, alts=alts)
        # the thumb resting on the case's side between moves, its skin on the case: at the light, beside the cigarette. Lit, it is off
        # the flame: from the end of the strike to the lid's close (thumb_off_flame; the struck wheel and chimney are the flame's)
        flame_col = [wick + np.array([0.0, 0.0, -dz]) for dz in (0.0, 0.008, 0.016, 0.024, 0.032)] + [W]
        rest = rest_at(l_light, pose, "zibbo rest on the case")
        rest_r = rest_at(l_ready, pose_r, "zibbo rest beside")
        # the flick: the thumb's pad pushes the lid's free end up through the first 35 deg; the lid flies on open by
        # itself (a little snap of the wrist throws it), the thumb following through up and off
        flick_spots = [((-hx + 0.006, side * hy, -0.011), (0.0, side, 0.0)), ((-hx, side * 0.002, -0.010), (-1.0, 0.0, 0.0)),
                       ((-hx + 0.003, side * hy, -0.012), (0.0, side, 0.0)), ((-hx, side * 0.002, -0.014), (-1.0, 0.0, 0.0))]
        chosen = []
        flick = frames(T_flick0, T_flick1)
        for k, t in enumerate(flick):
            th = -35.0 * ease(k / (len(flick) - 1), "in")
            lid[t] = th
            spots = flick_spots if k == 0 else [flick_spots[chosen[0]]]
            (p0, n0), alts = spots[0], spots[1:]
            h = self.touch(l_ready, pose_r, "zibbo", {"Lid.ry": th}, about(p0, th), ry(th) @ np.array(n0),
                           f"zibbo flick {th:.0f}" if k in (0, len(flick) - 1) else None,
                           alts=[(about(p, th), ry(th) @ np.array(n)) for p, n in alts], pick=chosen if k == 0 else None)
            thumb.append((t, h, same))
        lid[T_flick1 + FRAME] = -85.0                         # flung on over by itself, past the thumb
        lid[T_flick1 + 2 * FRAME] = OPEN - 4.0                # (a small rebound off the cam)
        lid[T_flung] = OPEN
        up = self.tool_dir(pose, (0.0, 0.0, -1.0))
        thrown = self.snap(thumb[-1][1], pose_r, (0.0, 0.0, 0.012), (0.0, 1.0, 0.0), 7.0)
        thumb.append((T_flick1 + FRAME, with_(thrown, move=tuple(up * 0.007)), same))
        # the strike: the pad on the wheel's top (just past it toward the chimney), rolled over it toward the case's
        # edge and down its outer side; the wheel turns under it; the thumb then rests on the case's side
        def on_wheel(phi):
            a = math.radians(phi)
            n = np.array([math.sin(a), 0.0, -math.cos(a)])
            return W + n * r, n
        c, n = on_wheel(12.0)
        wind = self.touch(l_ready, pose_r, "zibbo", {"Lid.ry": OPEN}, c, n, "zibbo wheel wind")
        thumb.append((T_wind, wind, same))
        roll = frames(T_roll0, T_roll1)
        phis = [12.0 - 107.0 * ease(k / (len(roll) - 1), "in") for k in range(len(roll))]
        ROLL = 1.35            # the wheel turns a little more than the thumb's arc over it (it drags it)
        for t, phi in zip(roll, phis):
            c, n = on_wheel(phi)
            h = self.touch(l_ready, pose_r, "zibbo", {"Lid.ry": OPEN, "Wheel.ry": ROLL * (12.0 - phi)}, c, n,
                           f"zibbo roll {phi:.0f}" if phi in (phis[0], phis[-1]) else None)
            thumb.append((t, h, same))
            wheel[t] = ROLL * (12.0 - phi)
        wheel[T_roll1 + 0.10] = ROLL * (12.0 - phis[-1]) + 25.0     # it spins on a little after the thumb leaves it
        struck = thumb[-1][1]                                  # the thumb at the end of the strike (the double's first is added below)
        if double:
            # the first flick, the same stroke D earlier: sparks, no flame; the thumb lifts to its rest, the hand sinks a
            # little and the thumb goes back to the wheel
            stroke = [(t, h) for t, h, _ in thumb if T_wind - 1e-6 <= t <= T_roll1 + 1e-6]
            first = [(t - D, v) for t, v in sorted(wheel.items())]
            spun = first[-1][1]
            wheel = {**dict(first), **{t: v + spun for t, v in wheel.items()}, T_roll0 - 1.0 / 30.0: spun}
            low = lambda h: with_(h, move=(-0.004, -0.012, -0.003))
            thumb += [(t - D, h, same) for t, h in stroke]
            thumb += [(T_roll1 - D + 0.16, rest_r, same), (T_roll1 - D + 0.36, low(rest_r), same), (T_wind - 0.16, rest_r, same)]
        F = roll[len(roll) // 2 + 1]                          # sparks reach the wick as the roll passes the top
        # off the wheel and away from the flame as it catches: down the case's side, not resting over the chimney. Fitted from where the
        # strike left it; the hand and the case move as one, so the same thumb is right at the tip (rest)
        rest_lit = (rest_at(rest_r, None) if hold_thumb is not None      # back onto the broad face (19 mm of skin clear of the flame)
                    else self.thumb_off_flame("zibbo", rest_r, grip, {"Lid.ry": OPEN}, "zibbo lit", flame_col, from_h=struck))
        rest = with_(rest, curls={1: rest_lit.curls[1]}, thumb_y=rest_lit.thumb_y)
        lift = getattr(self, "_thumb_lift", None) or (np.asarray(struck.curls[1], float) - np.array([0.0, 20.0, 20.0]), struck.thumb_y + 15.0)
        thumb.append((T_roll1 + 0.08, with_(rest_lit, curls={1: tuple(lift[0])}, thumb_y=lift[1]), same))
        thumb.append((T_roll1 + 0.22, rest_lit, same))
        # the flame as the eye sees it (Joel, in game: the thumb on the wheel covered the flame): how far each lit pose's
        # left hand cuts into a 4 deg cone round the flame's middle, at the ready pose and at the tip
        fl = lambda p_: self.tool_point(p_, wick + np.array([0.0, 0.0, -0.012]))
        self.reports.setdefault("flame hidden (deg)", {})["zibbo"] = {
            **{f"{t:.2f}": round(self.occludes(self.hand_points_cam("L", h), fl(pose_r), 4.0, 0.015), 1) for t, h, _ in thumb if t >= F},
            "at the tip": round(self.occludes(self.hand_points_cam("L", rest), fl(pose), 4.0, 0.015), 1)}
        # closing: a snap of the wrist about the hinge's axis; the lid's own swing shuts it (it lags the case as the case
        # turns away under it), the thumb resting on the case all the while. (Thumbing the lid back: the open lid's side
        # is out of the left thumb's reach, and every fit went 6 mm into it.)
        # a wind-up the other way, a sharp flick of the wrist (the lid slams shut on its peak), the wrist settling back
        SNAP, WIND = -26.0, 8.0
        U_WIND, U_PEAK, U_SHUT = 0.25, 0.45, 0.48
        close = frames(T_close0, E)
        sm = lambda x: x * x * (3 - 2 * x)
        close_thumb = None
        if ZIBBO_PHOTO:
            # the photo grip's lit rest is on the case's top: the closing lid swept 4.5-6.9 mm through the thumb's tip (build 19 frame_check,
            # 8.4-9.2 s). While the wrist snaps it shut the thumb eases off the top, relaxed beside the case (lab: 24 mm clear of the lid at
            # every angle of its close)
            with self.easy_thumb():
                off = self.touch(l_away, pose_a, "zibbo", {}, (-0.006, side * hy, 0.010), (0, side, 0), "zibbo photo close", clear=True)
            close_thumb = (off.curls[1], off.thumb_y)
        for k, t in enumerate(close):
            u = k / (len(close) - 1)
            if u <= U_WIND:
                deg = WIND * math.sin(0.5 * math.pi * u / U_WIND)
            elif u <= U_PEAK:
                deg = WIND + (SNAP - WIND) * sm((u - U_WIND) / (U_PEAK - U_WIND))
            else:
                deg = SNAP * (1.0 - sm((u - U_PEAK) / (1.0 - U_PEAK)))
            h_s = self.snap(l_away, pose_a, (0.0, 0.0, 0.012), (0.0, 1.0, 0.0), deg)
            if close_thumb is not None:
                thumb.append((t, with_(h_s, curls={1: close_thumb[0]}, thumb_y=close_thumb[1]), same))
            else:
                thumb.append((t, with_(rest_at(h_s, self.tool_pose(h_s, grip)), curls={1: rest.curls[1]}, thumb_y=rest.thumb_y), same))
            lid[t] = OPEN if u <= 0.3 else OPEN * (1.0 - ease(min(1.0, (u - 0.3) / (U_SHUT - 0.3)), "in"))
        lid[E] = 0.0
        T_slam = T_close0 + (E - T_close0) * U_SHUT
        E_off = next(t for t in sorted(lid) if t > T_close0 and lid[t] > -14.0)    # the lid over the chimney: out

        rest_a_ = thumb[-len(close)][1]
        seen = [(rest_r, {"Lid.ry": OPEN}), (rest, {"Lid.ry": OPEN}), (rest_a_, {"Lid.ry": OPEN})]
        seen += [(thumb[-len(close) + k][1], {"Lid.ry": lid[close[k]]}) for k in (2, 4, 6, 8) if k < len(close)]
        seen += [(with_(rest_r, move=tuple((np.asarray(rest.pos) - np.asarray(rest_r.pos)) * u)), {"Lid.ry": OPEN}) for u in (0.33, 0.66)]
        name = "zibbo_o" if open_ else "zibbo_b" if double else "zibbo"
        if open_:
            # unshielded (Joel 2026-12-04): the right hand rests low while it lights (style_classic.open_keys)
            rkeys, lips = self.right_lips(take, length, self.open_keys(self.r_release_pose(),
                                                                     self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)[0], take), name)
        else:
            cup = self.cup_for("zibbo", grip, seen)
            rkeys, lips = self.right_lips(take, length, self.cup_keys(take, cup, 1.45, ember, E_off), name)
        rest_a = thumb[-len(close)][1]                       # the rest fitted lowered (the snap's first frame, 0 deg)
        lkeys = [key(0.0, self.entry_holding(rest_r)), key(0.62, self.l_up(rest_r), "pass"), key(1.0, rest_r), key(T_flick0 - 0.04, thumb[0][1])]
        for t, h, mover in thumb:
            lkeys.append(key(t, mover(h)))
        lkeys += [key(T_show, with_(rest_lit, move=(0.0, 0.003, 0.0)), "smooth"),
                  key(T_tip, rest, "smooth", (0.01, 0.012, 0.0)), key(ember, with_(rest, move=(0.0, 0.002, 0.001))),
                  key(T_away - 0.1, rest), key(T_away + 0.12, rest_a), key(T_close0 - FRAME, rest_a)]
        lkeys = sorted(lkeys, key=lambda k: k[0])
        lkeys += [key(E + 0.14, with_(rest_a, move=(-0.06, -0.09, -0.02)), "out")] + self.left_stow(E + 0.14, stowed, length, hold=rest_a)
        tl = Timeline()
        tl.keys("Lid", "ry", [(T_flick0 - FRAME, 0.0)] + sorted(lid.items()))
        tl.keys("Wheel", "ry", [(T_roll0 - D - FRAME, 0.0)] + sorted(wheel.items()))
        events = [(roll[1] - D, "SmokerLighterClick")] if double else []
        events += [(T_flick0 + 0.03, "SmokerToolSound", "", 0), (roll[1], "SmokerLighterClick"), (T_slam, "SmokerToolSound", "", 1),
                  (take + 0.6, "SmokerExhale")]
        self.contact_times["zibbo"] = [t for t, _, _ in thumb]
        self.moments["zibbo"] = [1.0, flick[0], flick[-1], T_flick1 + FRAME, T_flung, T_wind, roll[1], roll[3], roll[-1], T_roll1 + 0.12, T_tip,
                                 ember + 0.2, close[0], close[2], close[4], E, E + 0.2, take]
        self.reports["zibbo"] = {"left wrist at the light": [float(x) for x in self.wrist("L", l_light)], "flame on/off": (round(F, 3), round(E_off, 3))}
        return self._light_clip(name, rkeys, lkeys, lips, take, length, stowed, F, E_off, ember, events, tl, pose, lighter_grip=grip)

    # --- the SurvL ---------------------------------------------------------------------------------------
    def start_surv(self, double=False, open_=False):
        G = self.G
        H = np.asarray(G["SurvCapHinge"], float)
        jet = np.asarray(G["SurvJet"], float)
        lever = np.asarray(G["SurvLever"], float)
        cap_r = float(G["SurvCapRadius"])
        OPEN = -float(G["SurvCapOpen"])
        # the body is 7.7 cm: the fist can hold it higher or lower; the easiest wrist wins (held like the Crickent it
        # bent the wrist 46 deg sideways)
        best = None
        for dz in (-0.012, 0.0, 0.012, 0.024):
            g = self.raised_grip(LIGHTER_GRIP, dz)
            p_, h_ = self.fit_light(jet, 0.022, grip=g, reach=(lever, (-1.0, 0.0, 0.0)), yaw_step=10, kind="jet")
            c = self.cost("L", h_)
            if best is None or c < best[0]:
                best = (c, g, p_, h_, dz)
        _, grip, pose, l_light, dz = best
        self.reports.setdefault("surv grip", {})["raised"] = dz
        l_light, grip = self.seat("surv", l_light, grip, {}, "surv")
        pose = self.tool_pose(l_light, grip)
        if SURV_GRIP:
            # stage 3: the body placed in the fist for a natural thumb on the lever, the cap's free rim and the rest
            # below the lever (the hand-set grip held 60-75 deg at both outer thumb joints every frame)
            spots = [(lever, (-1.0, 0.0, 0.0)), (lever + np.array([0.0, 0.0, 0.010]), (-1.0, 0.0, 0.0)),
                     ((-cap_r, 0.0, -0.0105), (-1.0, 0.0, 0.0))]
            l_light, grip = self.thumb_grip(l_light, grip, spots, "surv", shifts=self.WIDE_SHIFTS, rolls=self.WIDE_ROLLS, bend_w=1.0, wrap="surv")
            l_light, grip = self.seat("surv", l_light, grip, {}, "surv regripped")
            pose = self.tool_pose(l_light, grip)
        about = lambda p, th: H + ry(th) @ (np.asarray(p, float) - H)
        ready = lambda h: with_(h, move=(-0.035, -0.022, -0.004))      # beside the cigarette, in view (as the Zibbo)
        away = lambda h: with_(h, move=(-0.014, -0.042, -0.008))      # (as the Zibbo's: clear of the cigarette)

        T_flip0, T_flip1, T_flung = 1.10, 1.20, 1.33
        D = 0.90 if double else 0.0           # the second press, this long after the first
        T_lever, F = 1.50 + D, 1.60 + D
        # the flame shown longer (as the Zibbo): held lit by the cigarette SHOW s, TIP s longer at the tip
        SHOW, TIP = 0.45, 0.30
        T_tip = 1.95 + SHOW + D
        T_show = T_tip - 0.30
        ember = 2.45 + SHOW + TIP + D
        E = 2.95 + SHOW + TIP + D    # the lever let go: the jet is out
        T_close0, T_shut = 3.10 + SHOW + TIP + D, 3.30 + SHOW + TIP + D
        take = max(T_shut + 0.42, E + self.after_cup())
        length = take + 1.25
        stowed = T_shut + 0.62
        cap, thumb = {}, []
        # the thumb resting by the lever (on the body just below it), and pressing the lever in
        same = lambda h: h
        l_ready, l_away = ready(l_light), away(l_light)
        pose_r, pose_a = self.tool_pose(l_ready, grip), self.tool_pose(l_away, grip)

        def rest_at(h, pose_, label=None):
            with self.easy_thumb():          # (as the Zibbo's: a resting thumb is an easy one)
                return self.touch(h, pose_, "surv", {}, lever + np.array([0.0, 0.0, 0.010]), (-1, 0, 0), label, clear=True)
        rest_at(l_light, pose, "surv rest")
        rest_r = rest_at(l_ready, pose_r, "surv rest beside")
        # the lever is a 23 mm ribbed tab: the pad presses wherever along it the thumb reaches best (one spot, chosen once, kept for the
        # whole press: no sliding), and the tab goes in under it (Lever.tx, its own part since 2026-12-05). Before, one point on it was
        # aimed at and the pad stopped ~8 mm off it, and nothing moved: "the thumb does not appear to operate the lighter" (Joel).
        travel = 0.8 * float(G.get("SurvLeverTravel", 0.0025))
        lever_spots = [(lever + np.array([0.0, dy, dz]), (-1, 0, 0)) for dz in (0.0, -0.004, 0.004, -0.008, 0.008) for dy in (0.0, -0.002, 0.002)]
        pick_l = []
        on_lever_r = self.touch(l_ready, pose_r, "surv", {"Cap.ry": OPEN}, lever_spots[0][0], lever_spots[0][1], "surv on the lever",
                                alts=lever_spots[1:], pick=pick_l)
        spot = lever_spots[pick_l[0]][0]
        spot_in = spot + np.array([travel, 0.0, 0.0])
        down = {"Cap.ry": OPEN, "Lever.tx": travel}
        pressed_r = self.touch(l_ready, pose_r, "surv", down, spot_in, (-1, 0, 0), "surv lever pressed", press=0.0008)
        on_lever = self.touch(l_light, pose, "surv", {"Cap.ry": OPEN}, spot, (-1, 0, 0), "surv on the lever at the tip")
        pressed = self.touch(l_light, pose, "surv", down, spot_in, (-1, 0, 0), "surv lever pressed at the tip", press=0.0008)
        lever_t = {}                                        # Lever.tx keys (0 out, travel in)
        # the flip: the pad under the cap's free (-x) rim pushes it up through the first 45 deg; it flips on over by
        # itself on its hinge, the thumb following through up and off
        flip_spots = [((-cap_r, 0.0, -0.0105), (-1.0, 0.0, 0.0)), ((-cap_r * 0.8, 0.006, -0.0102), (-0.8, 0.6, 0.0)),
                      ((-cap_r * 0.8, -0.006, -0.0102), (-0.8, -0.6, 0.0))]
        chosen = []
        flip = frames(T_flip0, T_flip1)
        for k, t in enumerate(flip):
            th = -45.0 * ease(k / (len(flip) - 1), "in")
            cap[t] = th
            spots = flip_spots if k == 0 else [flip_spots[chosen[0]]]
            (p0, n0), alts = spots[0], spots[1:]
            h = self.touch(l_ready, pose_r, "surv", {"Cap.ry": th}, about(p0, th), ry(th) @ np.array(n0),
                           f"surv flip {th:.0f}" if k in (0, len(flip) - 1) else None,
                           alts=[(about(q, th), ry(th) @ np.array(n)) for q, n in alts], pick=chosen if k == 0 else None)
            thumb.append((t, h, same))
        cap[T_flip1 + FRAME] = -110.0
        cap[T_flip1 + 2 * FRAME] = OPEN + 6.0                   # (it bounces on its hinge stop)
        cap[T_flung] = OPEN
        up = self.tool_dir(pose, (0.0, 0.0, -1.0))
        thumb.append((T_flip1 + FRAME, with_(thumb[-1][1], move=tuple(up * 0.008)), same))
        thumb.append((T_flip1 + 0.14, rest_r, same))
        thumb += [(T_lever - 0.02, on_lever_r, same), (F - 0.02, pressed_r, same)]
        lever_t.update({T_lever - 0.02: 0.0, F - 0.02: travel})
        if double:
            # pressed once (a spark, no jet), let up, off it, the hand sinking a little; then pressed again
            low = lambda h: with_(h, move=(-0.004, -0.012, -0.003))
            thumb += [(T_lever - D - 0.02, on_lever_r, same), (F - D - 0.02, pressed_r, same), (F - D + 0.10, pressed_r, same),
                      (F - D + 0.20, on_lever_r, same), (F - D + 0.34, rest_r, same), (F - D + 0.50, low(rest_r), same), (T_lever - 0.16, rest_r, same)]
            lever_t.update({T_lever - D - 0.02: 0.0, F - D - 0.02: travel, F - D + 0.10: travel, F - D + 0.20: 0.0})
        # closing: a snap of the wrist about the cap hinge's axis swings the cap shut (it lags as the body turns away
        # under it); the thumb rests by the lever. (Thumbing the open cap back went 5 mm into it: it hangs past the
        # hinge, out of the left thumb's reach.)
        SNAP = -26.0
        close = frames(T_close0, T_shut)
        for k, t in enumerate(close):
            u = k / (len(close) - 1)
            deg = SNAP * math.sin(math.pi * min(1.0, u * 1.25))
            h_s = self.snap(l_away, pose_a, (0.0, 0.0, 0.02), (0.0, 1.0, 0.0), deg)
            thumb.append((t, rest_at(h_s, self.tool_pose(h_s, grip)), same))
            cap[t] = OPEN * (1.0 - ease(min(1.0, u * 1.35), "in"))
        cap[T_shut] = 0.0

        rest_a_ = thumb[-len(close)][1]
        seen = [(rest_r, {"Cap.ry": OPEN}), (pressed, {"Cap.ry": OPEN}), (rest_a_, {"Cap.ry": OPEN})]
        seen += [(with_(pressed_r, move=tuple((np.asarray(pressed.pos) - np.asarray(pressed_r.pos)) * u)), {"Cap.ry": OPEN}) for u in (0.33, 0.66)]
        name = "surv_o" if open_ else "surv_b" if double else "surv"
        if open_:
            # unshielded (Joel 2026-12-04): the right hand rests low while it lights (style_classic.open_keys)
            rkeys, lips = self.right_lips(take, length, self.open_keys(self.r_release_pose(),
                                                                     self.r_at_mouth(DIP_LIGHT, self.placed_dir(), CIG_OPEN, CIG_OPEN_SPREAD)[0], take), name)
        else:
            cup = self.cup_for("surv", grip, seen)
            rkeys, lips = self.right_lips(take, length, self.cup_keys(take, cup, 1.45, ember, E), name)
        rest_a = thumb[-len(close)][1]
        lkeys = [key(0.0, self.entry_holding(rest_r)), key(0.62, self.l_up(rest_r), "pass"), key(1.0, rest_r), key(T_flip0 - 0.04, thumb[0][1])]
        for t, h, mover in thumb:
            lkeys.append(key(t, mover(h)))
        lkeys += [key(T_show, with_(pressed_r, move=(0.0, 0.003, 0.0)), "smooth"), key(T_tip, pressed, "smooth", (0.0, 0.01, 0.0)), key(ember, with_(pressed, move=(0.0, 0.002, 0.001))),
                  key(E - 0.06, pressed), key(E, on_lever), key(E + 0.12, rest_a)]
        lkeys = sorted(lkeys, key=lambda k: k[0])
        lkeys += [key(T_shut + 0.14, with_(rest_a, move=(-0.06, -0.09, -0.02)), "out")] + self.left_stow(T_shut + 0.14, stowed, length, hold=rest_a)
        tl = Timeline()
        tl.keys("Cap", "ry", [(T_flip0 - FRAME, 0.0)] + sorted(cap.items()))
        # the lever: in with the thumb's press, held while the jet burns, out as the thumb lets go (E: the jet is out)
        lever_t.update({E - 0.06: travel, E: 0.0})
        tl.keys("Lever", "tx", [(0.0, 0.0)] + sorted(lever_t.items()))
        events = [(F - D, "SmokerLighterClick")] if double else []
        events += [(T_flip0 + 0.05, "SmokerToolSound", "", 2), (F, "SmokerLighterClick"), (T_shut, "SmokerToolSound", "", 3),
                  (take + 0.6, "SmokerExhale")]
        self.contact_times["surv"] = [t for t, _, _ in thumb]
        self.moments["surv"] = [1.0, flip[0], flip[-1], T_flip1 + FRAME, T_flung, T_lever, F, T_tip, ember + 0.2, E, close[0], close[2],
                                close[4], T_shut, T_shut + 0.25, take]
        self.reports["surv"] = {"left wrist at the light": [float(x) for x in self.wrist("L", l_light)]}
        return self._light_clip(name, rkeys, lkeys, lips, take, length, stowed, F, E, ember, events, tl, pose, lighter_grip=grip)

    # --- matches -----------------------------------------------------------------------------------------
    def hunt_pop(self):
        """The hunting match coming out of the card's back (Joel, 2026-11-26: "the match appears through the packaging";
        the game's backing had no opening, gameart.tear_seal now tears one with a hinged paper flap over the match).

        The squeeze presses the match's blister: the match is pushed evenly through the seal (HUNT_PUSH below the
        back face), then the tail end, under the harder press, levers out through the tear while the head end stays in
        the slot (pivoting on its bottom edge), until the tail stands HUNT_PROUD clear of the back for the right hand's
        pinch. The flap is opened by the match: its angle at every frame is the least that keeps it off every vertex of
        the match (and it never closes again: the paper is creased).

        Returns pose(u) -> (R 3x3 about the slot part's origin, t, tail point, tail->head axis) in the card frame (the
        slot part is placed as R p + t, as Unity's localRotation then localPosition) and flap(pose) -> degrees open."""
        G = self.G
        tail = np.asarray(G["HuntSlotTail"], float)
        x_lo, x_hi = (float(x) for x in G["HuntSlotX"])
        y_lo = float(G["HuntSlotY"][0])
        back = float(G["HuntBackY"])
        L = x_hi - x_lo
        axis0 = np.array([-1.0, 0.0, 0.0])               # tail (+x) -> head (-x): gameart HuntSlotHeadX
        if float(G["HuntSlotHeadX"]) > 0:
            raise SystemExit("hunt_pop: the slot match's head is at +x in this model: mirror the pop")
        piv = np.array([x_lo, y_lo, float(tail[2])])     # the head end's bottom edge (rest)
        push = (back - HUNT_PUSH) - y_lo                 # the even push: the match's bottom HUNT_PUSH past the back face
        phi_end = -math.degrees(math.asin((HUNT_PROUD - HUNT_PUSH) / L))   # tail raised: about +z, negative

        def pose(u):
            u = min(max(u, 0.0), 1.0)
            e1 = ease(min(u / 0.35, 1.0), "smooth")
            e2 = ease(min(max((u - 0.3) / 0.7, 0.0), 1.0), "smooth")
            R = rot_z_deg(phi_end * e2)
            d = np.array([0.0, push * e1, 0.0])
            t = piv + d - R @ piv
            return R, t, R @ tail + t, R @ axis0

        side = float(G.get("HuntFlapSide", 1.0))
        verts = np.asarray(self.gt.parts[("hunt", "slot")][0], float)
        hinge = np.asarray(G["HuntFlapHinge"], float)
        hx0, hx1 = (float(x) for x in G["HuntHoleX"])
        w = float(G["HuntHoleZ"][1] - G["HuntHoleZ"][0]) + 0.0006     # the flap's width (with its torn teeth)
        inside_x = (verts[:, 0] > hx0 - 0.001) & (verts[:, 0] < hx1 + 0.001)

        def flap(R, t):
            p = verts[inside_x] @ R.T + t
            ry_, rz_ = p[:, 1] - hinge[1], p[:, 2] - hinge[2]
            rho = np.hypot(ry_, rz_)
            near = rho < w + 0.0008
            if not near.any():
                return 0.0
            # from the shut flap (pointing -side in z, away from its hinge) toward -y
            alpha = np.degrees(np.arctan2(-ry_[near], -side * rz_[near]))
            pad = np.degrees(np.arcsin(np.minimum(1.0, 0.0009 / np.maximum(rho[near], 1e-4))))   # paper + a gap
            return float(max(0.0, np.max(alpha + pad)))

        return pose, flap, side

    def start_match(self, hunt=False):
        G = self.G
        rig = self.rig
        name = "hunt" if hunt else "match"
        if hunt:
            half = np.array([G["CardHalfX"], G["CardHalfY"], G["CardHalfZ"]])
            mlen, head_len = float(G["HuntLength"]), float(G["HuntCoatLength"])
        else:
            half = np.array([G["BoxHalfX"], G["BoxHalfY"], G["BoxHalfZ"]])
            mlen, head_len = float(G["MatchLength"]), float(G["MatchHeadLength"])
        head_r = 0.0025 if hunt else float(G["MatchHeadRadius"])
        # both lie on the open left palm (_box_on_palm): the matchbox face up, the tray's end toward the right hand
        # (Joel, 2026-11-25), the hunting card face down, its back (striker band) up to the eye (Joel's A, 2026-11-25)
        box_pose, l_box, grip = self._box_on_palm(half, card=hunt)
        l_box, grip = self.seat(name, l_box, grip, {}, name, margin=0.003 if hunt else 0.0)
        # held in the palm, not stuck flat on it (Joel: the open hand looked like the box was glued on): each finger
        # curled until it meets the box's far edge, but no further than CRADLE (past it they close over the label)
        seated = self.reports["seat"][name]["fingers (closure, mm)"]
        # (along the fingers they lie under the box: curled to CRADLE they wrapped the tray's end, where the right
        # hand works, and the hands met at almost every key)
        cap = HUNT_CRADLE if hunt else CRADLE
        # and the label in sight from the eye: at CRADLE 0.6 the fingers closed over the face and the box vanished
        # (thumb1, first person 1.05-4.4 s: only the match heads showed between the fingers). The hold search scores
        # sight with the open palm, so the cap comes down here until >= LABEL_SEEN of the face shows
        _base = l_box
        _face = [(x * half[0], (-1.0 if hunt else 1.0) * half[1], z * half[2]) for x in (-0.7, -0.35, 0.0, 0.35, 0.7) for z in (-0.6, 0.0, 0.6)]
        for _cap in [c_ for c_ in (cap, 0.5, 0.4, 0.3, 0.2, 0.1, 0.0) if c_ <= cap]:
            l_box = with_(_base, curls={d: grasp.curl_pattern(min(float(seated[d][0]) if seated.get(d) else _cap, _cap))
                                        for d in (2, 3, 4, 5)})
            _bp = self.tool_pose(l_box, grip)
            _pts = self.hand_points_cam("L", l_box)
            _seen = sum(self.occludes(_pts, self.tool_point(_bp, np.asarray(p_, float)), 2.0, 0.008) <= 0.0 for p_ in _face) / len(_face)
            if _seen >= LABEL_SEEN:
                break
        self.reports["cradle"] = {"cap": _cap, "label seen": round(_seen, 2)}
        box_pose = self.tool_pose(l_box, grip)
        if hunt:
            spots = [((0.0, 0.0, -half[2] + 0.012), (0.0, 1.0, 0.0)), ((0.0, -0.004, -half[2] + 0.012), (0.0, -1.0, 0.0)),
                     ((half[0], 0.002, -half[2] + 0.012), (1.0, 0.0, 0.0)), ((-half[0], 0.002, -half[2] + 0.012), (-1.0, 0.0, 0.0))]
        else:
            spots = [((-half[0] + 0.012, 0.0, -half[2]), (0.0, 0.0, -1.0)), ((-half[0] + 0.012, half[1], 0.0), (0.0, 1.0, 0.0)),
                     ((-half[0] + 0.012, -half[1], 0.0), (0.0, -1.0, 0.0)), ((-half[0] + 0.012, 0.0, half[2]), (0.0, 0.0, 1.0))]
            # further out along the box (the big faces and the long sides): every pose near the four spots by the fist
            # crossed the box, so the thumb lifted clear and stuck straight out 5 cm past the box's free end (the
            # review's "straight horizontal finger", 1.05-2.54 s, where the right hand picks)
            spots += [((x, s * half[1], z), (0.0, float(s), 0.0)) for x in (-0.012, -0.006, 0.0) for s in (1, -1) for z in (-0.01, 0.0, 0.01)]
            spots += [((x, 0.0, s * half[2]), (0.0, 0.0, float(s))) for x in (-0.012, -0.006, 0.0) for s in (1, -1)]
        (p0, n0), alts = spots[0], spots[1:]
        # fitted with the tray drawn out (it slides under the thumb's tip: fitted closed, the thumb resting at x 1 cm
        # was 5.5 mm into the open tray 1.6-3.4 s)
        held = {} if hunt else {"Tray.tx": float(G["TrayOpen"])}
        # (the palm hold too: the thumb rests on the box's near edge)
        l_box = self.touch(l_box, box_pose, name, {}, p0, n0, f"{name} thumb by the fist", clear=True, alts=alts)
        if hunt:
            # the thumb off the taken match's slot (and the room above it the right hand picks in)
            _pose = self.tool_pose(l_box, grip)
            _slot = np.asarray(G["HuntSlot"], float)
            # and off the striker band on the back (x -2 cm, along z), where the head runs (swung toward it, the thumb had
            # the match 13 mm in it at 2.7 s)
            l_box = self.thumb_away(name, l_box, grip, f"{name} thumb",
                                    [self.tool_point(_pose, _slot + np.array([x, dy, 0.0])) for x in (-0.03, -0.015, 0.0, 0.015, 0.03)
                                     for dy in (0.0, 0.015)]
                                    + [self.tool_point(_pose, np.array([-0.0198, -0.006, z])) for z in (-0.02, 0.0, 0.02, 0.04)])
        if not hunt:
            # fitted on the closed box, then nudged off the open tray (fitted on the open box no spot was clean and
            # the thumb lifted straight out again)
            l_box = self.clear_thumb(name, l_box, grip, held, f"{name} thumb")
            # the thumb's pad on the tray's far end face, then on it pushed TRAY_THUMB out (the face moves with it)
            _pose = self.tool_pose(l_box, grip)
            l_thumb0 = self.touch(l_box, _pose, name, {"Tray.tx": 0.0}, (-half[0] - 0.001, 0.0, 0.0), (-1.0, 0.0, 0.0),
                                  f"{name} thumb on the tray end", press=0.0005)
            l_thumb1 = self.touch(l_box, _pose, name, {"Tray.tx": TRAY_THUMB}, (-half[0] + TRAY_THUMB - 0.001, 0.0, 0.0),
                                  (-1.0, 0.0, 0.0), f"{name} thumb pushed", press=0.0005)
        # the fingers checked again on the final hold (the seat's own report said <= 0.7 mm while the clip's check had
        # hunt's ring finger 10 mm in the card on every frame)
        _parts = self.parts_root(name, {}, self.tool_pose(l_box, grip), merge=True)
        _V = self.probe.verts({"L": l_box})
        self.reports.setdefault("hold fingers mm (ref, worst)", {})[name] = {
            d: (round(self.probe.at_ref(_V, "L", d, _parts) * 1000, 1), round(self.probe.worst(_V, "L", d, _parts) * 1000, 1)) for d in (1, 2, 3, 4, 5)}
        B = lambda local: self.tool_point(box_pose, local)
        Bd = lambda d: self.tool_dir(box_pose, d)
        prev = [None]

        gp, gq = self.match_grip
        # the pick grip: a match drawn out by its head end (the heads are at the tray's open end) lies the other way
        # round in the fingers: pinched near its head, its tail out past the fingertips. It is turned round between
        # the thumb and index pads (about the pinch line) on the way to the strike (timeline.match_offset)
        zp = mlen - 0.008
        pinch = np.asarray(gp, float) + rigfk.qrot(gq, np.array([0.0, 0.0, 0.010]))

        def pick_grip(turn):
            """The pick grip: the strike grip turned `turn` deg about the pinch line, pinched zp up from the tail. 180 is
            the match the other way round along the fingers (the old pick: in the tray it put the forearm 145-180 deg
            twisted, the palm across the foreground, Joel 2026-11-26); nearer 90 it crosses the pads."""
            a_ = math.radians(turn) / 2
            q2_ = rigfk.qmul(gq, np.array([0.0, math.sin(a_), 0.0, math.cos(a_)]))
            return (pinch - rigfk.qrot(q2_, np.array([0.0, 0.0, zp])), q2_)
        pick_turn = 180.0
        grip2 = pick_grip(pick_turn)

        # the left hand's bones (camera frame) on the box: the right hand picking a match near the fist rolls round it so
        # its tucked fingers stay clear (hunt picked with the right middle and ring 10 mm in the left thumb and palm at
        # every key 1.36-2.14 s: the solver only weighed the arm)
        l_pts = np.asarray(self.hand_points_cam("L", l_box))
        if not hunt:
            # and the left hand as it is while the right picks: the thumb on the tray end, then pushed (Lthumb3 met the
            # right ring finger, 1.46 s)
            l_pts = np.concatenate([l_pts] + [np.asarray(self.hand_points_cam("L", h_)) for h_ in (l_thumb0, l_thumb1)])

        def clear_of_left(h, need=None):
            need = need if need is not None else (0.035 if hunt else PICK_CLEAR)
            r_pts = np.asarray(self.hand_points_cam("R", h))
            d = float(np.min(np.linalg.norm(r_pts[:, None, :] - l_pts[None, :, :], axis=2)))
            return 4000.0 * max(0.0, need - d)          # 4 per mm closer than `need`

        def clear_of_card(h, skin=0.004 if hunt else 0.007):
            """Bones of the right hand closer than a glove's thickness to the card (card frame box): the pick's roll
            had the right index tip 5-10 mm in the card, 1.4-1.9 s."""
            qi = np.array([-box_pose[1][0], -box_pose[1][1], -box_pose[1][2], box_pose[1][3]])
            loc = np.array([rigfk.qrot(qi, rig.to_root(p) - box_pose[0]) for p in self.hand_points_cam("R", h)[1:]])
            if hunt:
                lo = np.array([-half[0], float(G["CardMinY"]), -half[2]]) - skin
                hi = np.array([half[0], 2 * half[1], half[2]]) + skin
            else:                                 # the box, its tray drawn out along +x
                lo = -half - skin
                hi = half + np.array([float(G["TrayOpen"]), 0.0, 0.0]) + skin
            inside = np.min(np.minimum(loc - lo, hi - loc), axis=1)          # > 0: within skin of the card
            return 4000.0 * float(np.max(np.maximum(inside, 0.0)))

        # (the matchbox too: re-held in a natural palm-up / thumb-up hand its pick went 10 mm into the left hand at every key)
        pick_avoid = lambda h: clear_of_left(h) + clear_of_card(h)

        def bend_cost(h):
            """The hand folded off the forearm's line."""
            return BEND_W * max(0.0, self.wrist_bend("R", h) - BEND_FREE)
        _pick_base = pick_avoid
        pick_avoid = lambda h: _pick_base(h) + bend_cost(h)
        if PICK_MESH and not hunt:
            # and the gloves themselves: the bone gap reached 28-31 mm at the pick and the right little finger was
            # still 16-18 mm in the left palm (its palm is only bone lines from the centre to the knuckles), 1.72-1.84 s
            _bone_avoid = pick_avoid
            pick_avoid = lambda h: _bone_avoid(h) + 4000.0 * self.hands_overlap(l_box, h)[0]

        def hand_for(mpose, curls=PINCH, pick=False, ref_weight=0.4, avoid=None):
            """The right hand holding the match at mpose (tail position, rotation; root frame), by the grip or (pick)
            the pick grip. Round: its roll is free."""
            g = pick_grip(pick_turn) if pick else (gp, gq)
            # the matchbox pick may also raise the elbow (Joel, 2026-11-26: "use elbow movement and forearm rotation"): with
            # only the low elbows every pick of a match lying in the tray flexed the wrist ~80 deg, even with no clearance
            # (the hunt's hand too: its pick put the right middle in the card and the ring in the left palm, 1.4-1.9 s)
            hints = (R_HINTS + (R_HINTS_HIGH if R_HIGH else [])) if (pick or hunt) else None
            c, h, _ = self.held("R", mpose[0], mpose[1], g, curls, {}, thumb_y=self.pinch_thumb_y, hints=hints, ref=prev[0],
                                ref_weight=ref_weight, avoid=avoid)
            prev[0] = h
            # progress (and the stall watchdog's heartbeat): the hunt's strike search runs hundreds of these, 8+ silent
            # minutes, and the watchdog stopped a full build there (2026-11-27)
            calls[0] += 1
            if calls[0] % 25 == 0:
                print(f"    {'hunt' if hunt else 'match'} hand searches: {calls[0]}", flush=True)
            return h
        calls = [0]

        def match_box(tail_local, axis_local):
            tail = box_pose[0] + rigfk.qrot(box_pose[1], np.asarray(tail_local, float))
            axis = rigfk.qrot(box_pose[1], nrm(axis_local))
            return tail, rot_z(axis, rigfk.qrot(box_pose[1], np.array([0.0, 1.0, 0.0])))

        def match_cam(tail_cam, axis_cam):
            return rig.to_root(tail_cam), rot_z(rig.dir_to_root(nrm(axis_cam)), self.up)

        tray_out = 0.0 if hunt else TRAY_THUMB
        if hunt:
            # the match comes out of the back seal tail first, its head end still in the slot (hunt_pop); the right hand
            # pinches the raised tail and draws it out along its length (the head slides out of the slot), then up. The
            # card's match and the held one swap at the pick on the same tail point (the slot mesh's real tail)
            pop_pose, pop_flap, flap_side = self.hunt_pop()
            _R, _t, tail0, axis_l = pop_pose(1.0)
            lie = match_box(tail0, axis_l)
            out_ = match_box(tail0 - axis_l * 0.014 + np.array([0.0, -0.005, 0.0]), axis_l)
            drawn = match_box(tail0 - axis_l * 0.024 + np.array([0.0, -0.03, 0.0]), axis_l + np.array([0, -0.4, 0]))
            pick = False                             # pulled by its tail: already the right way round
        else:
            # in the tray: matches along x, heads at the open (+x) end; one near the +z side, lying on the others
            head_x = half[0] + tray_out - 0.0045
            tail0 = np.array([head_x - mlen + head_len * 0.5, 0.0030, 0.008])
            axis_l = np.array([1.0, 0.0, 0.0])
            lie = match_box(tail0, axis_l)
            out_ = match_box(tail0 + axis_l * (mlen * 0.55) + np.array([0.0, 0.004, 0.0]), axis_l)
            drawn = match_box(tail0 + axis_l * (mlen + 0.004) + np.array([0.0, 0.012, 0.0]), axis_l + np.array([0, 0.35, 0]))
            pick = True
        # strike: the head along the striker (the box's -z side; the card's back band), out from the fist (+x in the
        # hold frame), the match leaning in with its tail ahead of the head; the lean is searched for an easy wrist
        if hunt:
            s_face = lambda along: np.array([-0.0198, -(head_r + 0.0003), along])          # card frame: back face, band
            # out from the fist (+z), stopping short of the torn slot (the band runs over it: the head would scrape across
            # the open hole and the flap standing up there)
            strike_from, strike_to = -0.002, min(0.040, float(G["HuntHoleZ"][0]) - 0.004)
            # the lean searched over a grid (the six fixed leans of pass 4 all bent the wrist 70 deg sideways), the match
            # leaning onto the back (-y) from any side, and the stroke run either way along the band
            # (the back is the card's y = 0 face, its body on +y: the stick lies outside it, tail further out, so the
            # tail-to-head axis has +y. Pass 4's -y put the tail through the card: match in the card 2-4 mm at 2.5 s)
            s_axes = [tuple(nrm(np.array([math.cos(math.radians(a)) * math.sin(math.radians(e)), math.cos(math.radians(e)),
                                          math.sin(math.radians(a)) * math.sin(math.radians(e))])))
                      for a in range(0, 360, 30) for e in (25, 45, 60)]
        else:
            # struck along the long side (a striker on each) that faces the eye
            # Joel: struck on the box's right side (the long side facing the right hand); how far each side is from
            # the left fingers is reported (struck on the side they cradled, the right index went 10 mm into the left
            # middle and ring fingers, 3.1-3.3 s)
            fingers_cam = l_pts[9:]
            clear = {sg: float(np.min(np.linalg.norm(fingers_cam - B((0.0, 0.0, sg * half[2])), axis=1))) for sg in (1.0, -1.0)}
            sgn = max((1.0, -1.0), key=lambda sg: float(self.tool_dir(box_pose, (0.0, 0.0, sg))[0]))
            self.reports.setdefault("striker clearance from the left fingers (mm)", {})[name] = {k: round(v * 1000) for k, v in clear.items()}
            self.reports.setdefault("striker side", {})[name] = "-z" if sgn < 0 else "+z"
            s_face = lambda along: np.array([along, 0.0, sgn * (half[2] + head_r + 0.0003)])
            # (from -0.6 cm the stroke ran back to the fist: the right index 10 mm in the left palm, 2.62-2.83 s)
            strike_from, strike_to = 0.004, half[0] * 0.98
            # the lean onto the striker (-z) from any side, as for the card: the five fixed leans all put the right hand
            # over the box, between the eye and the head (pass 3 sheets: the strike was never seen)
            s_axes = [tuple(nrm(np.array([math.cos(math.radians(a)) * math.sin(math.radians(e)),
                                          math.sin(math.radians(a)) * math.sin(math.radians(e)), -sgn * math.cos(math.radians(e))])))
                      for a in range(0, 360, 30) for e in (25, 45, 60)]
        head_off = mlen - head_len * 0.5

        def strike_pose(along, ax):
            ax = nrm(ax)
            head = s_face(along)
            h_ = head - ax * head_off
            return (box_s[0] + rigfk.qrot(box_s[1], h_), rot_z(rigfk.qrot(box_s[1], nrm(ax)), rigfk.qrot(box_s[1], np.array([0.0, 1.0, 0.0]))))

        # lighting: the head under the tip (the match flame leaning toward it), from the right
        tip_c = rig.to_cam(self.tip_light)
        light_axis = nrm((-0.78, -0.22, 0.58))
        head_at = tip_c - np.array([0.0, 0.02 if hunt else 0.016, 0.0])
        m_light = match_cam(head_at - light_axis * head_off, light_axis)
        m_rise = match_cam(head_at + np.array([0.04, -0.06, -0.01]) - light_axis * head_off, nrm((-0.6, 0.35, 0.7)))
        m_away = match_cam(head_at + np.array([0.07, -0.05, -0.02]) - nrm((-0.2, 0.9, 0.3)) * head_off, (-0.2, 0.9, 0.3))

        T_ready, T_reach, T_grip = 1.05, 1.36, 1.46
        T_pull = 1.66
        T_pick, T_out, T_drawn = 1.84, 1.98, 2.14
        # the matchbox's match is turned round in the fingers between drawn and strike: 0.3 s more for it (turned in
        # 0.06 s and dropped 9 cm back to the striker in 0.12 s, the right hand whipped 10.4 cm in a frame at 2.27 s and
        # the match's far end swept the left palm 10-15 mm, 2.0-2.3 s)
        # (hunt: with the card turned round the strike starts further from the drawn match: 7 cm/frame at 2.27 s)
        TURN = HUNT_TURN if hunt else 0.3
        T_s0, T_s1 = 2.42 + TURN, 2.54 + TURN
        F = T_s0 + (T_s1 - T_s0) * 0.6
        T_rise, T_light = 2.76 + TURN, 3.00 + TURN
        ember = 3.40 + TURN
        T_away = 3.92 + TURN
        out = None if hunt else 4.22 + TURN
        T_drop = 4.46 + TURN
        if not hunt:
            # flicked away: a short wind-back, the flick, let go in the middle of it (the flame goes out as it leaves)
            T_drop = T_away + 0.16
            out = T_drop - 0.02
        take = T_drop + 0.42
        T_c0 = T_c1 = None
        if not hunt:
            # the right index pushes the tray shut after the flick, then takes the cigarette
            # (T_drop + 0.22: 0.08 s from the flick's end back to the tray, the right hand jumped 14 cm/frame at 4.47 s)
            T_c0, T_c1 = T_drop + 0.50, T_drop + 0.74
            take = T_c1 + 0.38
        length = take + 1.25
        stowed = T_s1 + 0.66 if T_c1 is None else T_c1 + 0.62

        if not hunt:
            # the pick grip's turn searched for the easiest arm through the pick, the draw and the lift (wrist, fold off
            # the forearm, clear of the left hand and the box)
            tried = {}
            for turn_ in PICK_TURNS:
                pick_turn = turn_
                prev[0] = None
                hs = [hand_for(m_, pick=True, avoid=pick_avoid) for m_ in (lie, out_, drawn)]
                tried[turn_] = (sum(self.cost("R", h_) + pick_avoid(h_) for h_ in hs), hs)
            pick_turn = min(tried, key=lambda k_: tried[k_][0])
            self.reports.setdefault("pick turn", {})[name] = {"chosen": pick_turn, **{f"{k_:.0f}": round(v_[0], 1) for k_, v_ in tried.items()}}
            grip2 = pick_grip(pick_turn)
            # what the pick pose pays for (diagnostics): wrist, clear of the left hand, clear of the box, fold; and the same
            # pick solved with no clearance at all (how much the clearance bends the wrist)
            prev[0] = None
            _h = hand_for(lie, pick=True, avoid=pick_avoid)
            prev[0] = None
            _free = hand_for(lie, pick=True)
            self.reports.setdefault("pick cost parts", {})[name] = {
                "wrist cost": round(self.cost("R", _h), 1), "left": round(clear_of_left(_h), 1), "box": round(clear_of_card(_h), 1),
                "fold cost": round(bend_cost(_h), 1), "wrist": [float(x) for x in self.wrist("R", _h)], "fold": round(self.wrist_bend("R", _h)),
                "free wrist": [float(x) for x in self.wrist("R", _free)], "free fold": round(self.wrist_bend("R", _free)),
                "free left/box": (round(clear_of_left(_free), 1), round(clear_of_card(_free), 1))}
            prev[0] = None
        r_lie = hand_for(lie, pick=pick, avoid=pick_avoid)
        r_out = hand_for(out_, pick=pick, avoid=pick_avoid)
        r_drawn = hand_for(drawn, pick=pick, avoid=pick_avoid)
        # the strike on the box as held for it: the palm matchbox is tipped up on its long edge first, the struck side
        # turned up out of the palm (struck lying flat, the right index went 10 mm into the left palm, 3.1-3.3 s)
        l_strike, box_s, l_pts_s = l_box, box_pose, l_pts
        if not hunt:
            best_t = None
            # (a 55 deg tip bent the left wrist to (85, -87, 123): the tip is chosen for the wrist too)
            # (only this way raises the struck side; chosen on comfort alone it tipped +20, the side down, and the
            # overlap came back)
            # the struck side and the tip together: the side that ends up most upward, of those the left fingers stay
            # 15 mm off (chosen apart, the side came out facing down, -0.1)
            # (the side the left fingers are furthest from, as chosen above: picking the most upward side instead
            # struck into the left ring and middle fingers, 2.95-3.33 s)
            for sg_ in (sgn,):
                for deg in (-STRIKE_TIP, STRIKE_TIP):
                    lt = self.snap(l_box, box_pose, (0.0, 0.0, 0.0), (1.0, 0.0, 0.0), deg)
                    bs = self.tool_pose(lt, grip)
                    up_ = float(rig.dir_to_cam(rigfk.qrot(bs[1], np.array([0.0, 0.0, sg_])))[1])
                    if best_t is None or up_ > best_t[0]:
                        best_t = (up_, lt, bs, deg, sg_)
            _, l_strike, box_s, tilt_deg, sgn = best_t
            l_pts_s = np.asarray(self.hand_points_cam("L", l_strike))
            self.reports.setdefault("strike tilt", {})[name] = {"deg": tilt_deg, "struck side up (cam y)": round(best_t[0], 2),
                                                               "left wrist": [float(x) for x in self.wrist("L", l_strike)]}
        if hunt:
            # where the left hand's bones are in the card's frame (cm): which end the fist really holds
            qi = np.array([-box_pose[1][0], -box_pose[1][1], -box_pose[1][2], box_pose[1][3]])
            loc = np.array([rigfk.qrot(qi, rig.to_root(p) - box_pose[0]) for p in l_pts])
            self.reports["left hand in the card frame cm (min, max, mean)"] = [np.round(loc.min(0) * 100, 1).tolist(),
                                                                               np.round(loc.max(0) * 100, 1).tolist(),
                                                                               np.round(loc.mean(0) * 100, 1).tolist()]
            self.reports["hunt slot (card frame cm)"] = np.round(np.asarray(G["HuntSlot"], float) * 100, 1).tolist()
            self.reports.setdefault("pick clearance to the left hand (bones, mm)", {})[name] = {
                k: round(float(np.min(np.linalg.norm(np.asarray(self.hand_points_cam("R", h))[:, None, :] - l_pts[None, :, :], axis=2))) * 1000)
                for k, h in (("lie", r_lie), ("out", r_out), ("drawn", r_drawn))}
            # where each hand really is at the pick (card frame, cm): the right palm centre and knuckles (points 0 and
            # the metacarpal ends 8d-6), the left fingertips (8d), and the closest left/right bone pair
            card_loc = lambda pts_: np.array([rigfk.qrot(qi, rig.to_root(p) - box_pose[0]) for p in pts_])
            lt = card_loc([l_pts[8 * d] for d in (1, 2, 3, 4, 5)])
            self.reports["left tips in the card frame cm (thumb..little)"] = np.round(lt * 100, 1).tolist()
            for k, h in (("lie", r_lie), ("out", r_out), ("drawn", r_drawn)):
                rp = np.asarray(self.hand_points_cam("R", h))
                rl = card_loc(rp)
                dd = np.linalg.norm(rp[:, None, :] - l_pts[None, :, :], axis=2)
                i, j = np.unravel_index(int(np.argmin(dd)), dd.shape)
                self.reports.setdefault("right hand at the pick (card frame cm)", {})[k] = {
                    "palm": np.round(rl[0] * 100, 1).tolist(),
                    "knuckles i..l": np.round(rl[[8 * d - 6 for d in (2, 3, 4, 5)]] * 100, 1).tolist(),
                    "closest (R pt, L pt, mm)": (int(i), int(j), round(float(dd[i, j]) * 1000))}
        best = None
        head_cam = lambda along: rig.to_cam(box_s[0] + rigfk.qrot(box_s[1], s_face(along)))

        def hidden(h, along):
            """How far the right hand intrudes on the eye's view of the head (deg; the lighter fits' weight)."""
            return self.occludes(self.hand_points_cam("R", h), head_cam(along), 4.0, 0.015)

        def turn(h, g):
            return sum(math.degrees(math.acos(max(-1.0, min(1.0, float(np.dot(nrm(x), nrm(y)))))))
                       for x, y in ((h.fingers, g.fingers), (h.palmar, g.palmar)))

        # the lean also counts the hand's turn from the stroke's end up to the tip (rise): a lean chosen on the stroke
        # alone left a turn so large that the blend to the rise bent the wrist past 120 deg between keys
        prev[0] = None
        rise_ref = hand_for(m_rise)
        # the stroke kept off the left hand too (with the card turned round, the right index struck 10 mm into the left
        # index's base, 2.32-2.47 s)
        def s_avoid(h):
            r_pts = np.asarray(self.hand_points_cam("R", h))
            d = float(np.min(np.linalg.norm(r_pts[:, None, :] - l_pts_s[None, :, :], axis=2)))
            return 4000.0 * max(0.0, STRIKE_CLEAR - d) + bend_cost(h)
        for ax in s_axes:
            # the head never above the stick (camera up): hunt's best lean struck head-up (0.87), the flame would run up
            # to the fingers, and no lighting angle could follow it without a 140 deg turn
            # and the stick's tail (the hand) on the right of the head: hunt's turn-aware lean pointed the head right,
            # the right arm reached across from the left (render, 2.32 s)
            ax_c = rig.dir_to_cam(rigfk.qrot(box_s[1], nrm(ax)))
            # (heavy costs, not a skip: with the box held palm-up no lean passed both and the search came back empty)
            off_rule = 300.0 * (max(0.0, float(ax_c[1]) - 0.3) + max(0.0, float(ax_c[0]) - 0.2))
            for a_from, a_to in ((strike_from, strike_to), (strike_to, strike_from)):
                prev[0] = r_drawn
                a0 = hand_for(strike_pose(a_from, ax), avoid=s_avoid)
                a1 = hand_for(strike_pose(a_to, ax), avoid=s_avoid)
                c = (self.cost("R", a0) + self.cost("R", a1) + 120 * (hidden(a0, a_from) + hidden(a1, a_to))
                     + 1.0 * max(0.0, turn(a1, rise_ref) - 60.0) + 0.5 * max(0.0, turn(r_drawn, a0) - 60.0) + off_rule)
                if best is None or c < best[0]:
                    best = (c, a0, a1, ax, a_from, a_to)
        _, r_s0, r_s1, s_axis, strike_from, strike_to = best
        prev[0] = r_s1
        self.reports.setdefault("strike lean", {})[name] = [round(x, 2) for x in s_axis]
        self.reports.setdefault("strike hidden (deg)", {})[name] = [round(hidden(r_s0, strike_from), 1), round(hidden(r_s1, strike_to), 1)]
        self.reports.setdefault("strike turns (deg)", {})[name] = {"drawn->stroke": round(turn(r_drawn, r_s0)), "stroke->rise": round(turn(r_s1, rise_ref))}
        # the lighting angle follows the stroke: the hand carries the struck match up to the tip, turning little (a fixed
        # light angle left 100+ deg of hand turn from any stroke: the wrist passed 120 deg between the keys). Searched
        # from the stroke's end angle toward the old fixed one; the head kept from pointing up (the flame runs up the
        # stick), the hand off the eye's line to the tip
        ax_end = nrm(rig.dir_to_cam(rigfk.qrot(box_s[1], nrm(s_axis))))
        best_l = None
        for u in (0.0, 0.2, 0.4, 0.6, 0.8, 1.0):
            ax = nrm(ax_end * (1 - u) + light_axis * u)
            if ax[1] > 0.25 or ax[0] > -0.3:          # head not up; the hand on the right of the tip, not across the face
                continue
            ml = match_cam(head_at - ax * head_off, ax)
            prev[0] = r_s1
            h = hand_for(ml, ref_weight=1.5)
            c = (self.cost("R", h) + 120 * self.occludes(self.hand_points_cam("R", h), tip_c, 4.0, 0.015)
                 + 1.0 * max(0.0, turn(r_s1, h) - 60.0))
            if best_l is None or c < best_l[0]:
                best_l = (c, ax, ml)
        if best_l is not None:
            light_ax = best_l[1]
            m_light = best_l[2]
            # rise and away keep the lighting angle (moves, not turns): turning the head up to pull away flipped the hand
            # 177 deg; the away angle is only lifted a little, the stick still sloping down to the head
            ax_r = light_ax
            m_rise = match_cam(head_at + np.array([0.04, -0.06, -0.01]) - ax_r * head_off, ax_r)
            ax_a = nrm(light_ax + np.array([0.0, 0.3, 0.0]))
            m_away = match_cam(head_at + np.array([0.07, -0.05, -0.02]) - ax_a * head_off, ax_a)
            self.reports.setdefault("light angle", {})[name] = {"axis cam": [round(float(x), 2) for x in light_ax],
                                                                "stroke end axis cam": [round(float(x), 2) for x in ax_end]}
        # the chain keeps the hand's roll (at the default weight hunt's rise and light, the same match angle, came out
        # 130 deg apart: the roll is free about a round stick)
        prev[0] = r_s1
        r_rise = hand_for(m_rise, ref_weight=1.5)
        r_light = hand_for(m_light, ref_weight=1.5)
        r_away = hand_for(m_away, ref_weight=1.5)
        self.reports.setdefault("strike turns (deg)", {})[name].update(
            {"stroke->rise": round(turn(r_s1, r_rise)), "rise->light": round(turn(r_rise, r_light)), "light->away": round(turn(r_light, r_away))})
        strike = frames(T_s0, T_s1)
        r_strike = []
        prev[0] = r_s0                      # (prev was left on the away pose: the stroke's frames must follow its start)
        for k, t in enumerate(strike):
            along = strike_from + (strike_to - strike_from) * ease(k / (len(strike) - 1), "linear")
            r_strike.append((t, hand_for(strike_pose(along, s_axis), avoid=s_avoid)))
        # from the lips straight to above the box (a detour out to the right at 1.15 s whipped the hand 14 cm in a frame
        # and spun the wrist between keys on its way back left to the box)
        # (hunt: the card turned round sits further from the lips, 1.22 had the hand at 6 cm/frame at 1.13 s)
        # (the palm matchbox on the glove's skin sits higher and nearer: 1.22 had the hand at 12 cm/frame at 1.13 s)
        appr0, appr1 = np.array([0.02, 0.06, -0.015]), np.array([0.012, 0.018, -0.006])
        if not hunt:
            # in along the tray's opening (down and right), a little away from the eye: from above and toward the eye
            # the right hand crossed in front of the box, 1.36-1.66 s, with the tray opening at the bottom
            _out = np.asarray(Bd((1.0, 0.0, 0.0)), float)
            appr0, appr1 = _out * 0.06 + np.array([0.015, 0.0, 0.01]), _out * 0.02 + np.array([0.005, 0.0, 0.004])
        wait = [key(HUNT_FIRST, with_(r_lie, curls=PICK_REACH, move=tuple(appr0)), "smooth"),
                key(T_reach, with_(r_lie, curls=PICK_REACH, move=tuple(appr1)), "smooth", (0.03, 0.0, 0.0))]
        if True:
            # the left thumb opens the tray; the right hand reaches in to its open end and picks (Joel, 2026-11-26): each
            # approach key is its own arm solve aimed along the path in (the pick pose moved bodily kept its folded wrist
            # and its open curls spread the whole hand across the box), the thumb and index already a loose pinch, the
            # other fingers softly curled, the forearm following the reach, the tray's end and the left thumb in sight
            up_ = Bd((0.0, 1.0, 0.0))
            loose = {1: tuple((a + b) / 2 for a, b in zip(PINCH[1], PINCH_OPEN[1])),
                     2: tuple((a + b) / 2 for a, b in zip(PINCH[2], PINCH_OPEN[2])),
                     3: (48, 62, 38), 4: (56, 68, 40), 5: (60, 66, 40)}
            if hunt:
                # the popped match's raised tail and the opened slot
                sight = [B(tail0), B(np.asarray(G["HuntSlot"], float) * np.array([1.0, 0.0, 1.0]))]
            else:
                sight = [B((half[0] + TRAY_THUMB, 0.0, 0.0)), B((half[0] + TRAY_THUMB, half[1], 0.0)),
                         np.asarray(self.thumb_tip("L", l_thumb1))]

            def approach_avoid(h):
                pts = self.hand_points_cam("R", h)
                return pick_avoid(h) + SIGHT_W * sum(self.occludes(pts, t_, 3.0, 0.012) for t_ in sight)

            if hunt:
                # the hand opens over the popped match held off the card's back, then comes down closing the pinch (opened in
                # place over the pick pose the index tip swung 5 mm into the card, 1.4-1.9 s)
                off_back = np.asarray(Bd((0.0, -1.0, 0.0)), float)
                path = [(HUNT_FIRST, appr0, "smooth"), (T_reach, appr1, "smooth"), (T_grip, off_back * HUNT_HOVER, "smooth"),
                        (T_pull, off_back * HUNT_HOVER * 0.6, "smooth")]
            else:
                path = [(HUNT_FIRST, appr0, "smooth"), (T_reach, appr1, "smooth"), (T_grip, up_ * 0.025, "smooth"),
                        (T_pull + 0.06, up_ * 0.008, "smooth")]
            # solved forward from the hand just off the cigarette (1.06 s), each key near the one before: solved back from the
            # pick, the first approach key was ~180 deg from the release and the hand spun between them (|q| 0.84, 1.18 s)
            r_rel = self.r_release_pose()
            appr_keys = [key(1.14, with_(r_rel, move=(0.03, -0.012, 0.0)), "linear")]
            prev[0] = r_rel
            for t_, off_, how_ in path:
                m_ = (rig.to_root(rig.to_cam(lie[0]) + np.asarray(off_, float)), lie[1])
                appr_keys.append(key(t_, hand_for(m_, curls=loose, pick=pick, ref_weight=1.0, avoid=approach_avoid), how_))
            # two blended keys between the hand off the cigarette and the first reach key: the raised-elbow reach turns the
            # hand a long way there, 42 deg per sample across one interval, and the rotation curves flipped (|q| 0.79, 1.22 s)
            def blend(h0, h1, u):
                q0 = choreo.palm_rotation(rig, h0.fingers, h0.palmar)
                q1 = choreo.palm_rotation(rig, h1.fingers, h1.palmar)
                pos = np.asarray(h0.pos) + (np.asarray(h1.pos) - np.asarray(h0.pos)) * u
                curls = {d: tuple(a + (b - a) * u for a, b in zip(h0.curls[d], h1.curls[d])) for d in h1.curls if d in h0.curls}
                hint = nrm(np.asarray(h0.hint) + (np.asarray(h1.hint) - np.asarray(h0.hint)) * u)
                return self.hand_from_palm("R", rig.to_root(pos), choreo.slerp(q0, q1, u), curls, h1.spreads,
                                           h0.thumb_y + (h1.thumb_y - h0.thumb_y) * u, tuple(hint))
            (t0_, h0_, _), (t1_, h1_, _) = appr_keys[0][:3], appr_keys[1][:3]
            mids = [key(t0_ + (t1_ - t0_) * u_, blend(h0_, h1_, u_), "linear") for u_ in (1 / 3, 2 / 3)]
            appr_keys = appr_keys[:1] + mids + appr_keys[1:]
            wait = appr_keys + [key(T_pick, r_lie)]
            self.reports.setdefault("approach", {})[name] = {f"{k[0]:.2f}": {"wrist": [float(x) for x in self.wrist("R", k[1])],
                                                                             "fold": round(self.wrist_bend("R", k[1]))}
                                                            for k in appr_keys}
        # drawn out, then up and away from the box and the left hand before the match is turned round in the fingers
        # (turned round 3-5 cm off the box, the match's far end swept through the left palm at 2.0-2.3 s, 10-15 mm)
        # (matchbox: further right, clear of the left hand, and held there while the match turns round)
        # the match lifted and the hand re-solved round it (moving the drawn hand bodily left hunt's wrist at -83 deg flex,
        # 2.23-2.27 s, past comfort)
        up_v = np.array((0.09, 0.06, -0.01) if not hunt else (0.06, 0.07, -0.01))
        prev[0] = r_drawn
        # (the matchbox keeps the hand moved bodily: its pull-open is the one Joel called perfect, 2026-11-24)
        # (the thumb-push matchbox re-solves too: moved bodily its wrist went to (-80, -75) at 2.31-2.36 s)
        r_up = hand_for((rig.to_root(rig.to_cam(drawn[0]) + up_v), drawn[1]), pick=pick, ref_weight=1.5,
                        avoid=None if hunt else (lambda h: clear_of_left(h) + bend_cost(h)))
        wait += [key(T_out, r_out), key(T_drawn, r_drawn, "out"), key(T_drawn + (0.1 if hunt else 0.17), r_up, "smooth")]
        if not hunt:
            wait += [key(T_s0 - 0.36, with_(r_up, move=(0.0, 0.004, 0.0)), "smooth")]
        wait += [key(T_s0 - 0.1, with_(r_strike[0][1], move=(0.0, 0.012, 0.0)), "smooth", (0.0, 0.012, 0.0))]
        wait += [key(t, h, "linear") for t, h in r_strike]
        def between(m0, m1, t0, t1, n=2):
            """Keys solved at match poses part way from m0 to m1 (position lerped, rotation slerped): the hand turns a
            long way strike -> rise and light -> away, and blending the two keys' hands bent the wrist past 120 deg."""
            out_ = []
            for k in range(1, n + 1):
                u = k / (n + 1)
                mp = (np.asarray(m0[0]) + (np.asarray(m1[0]) - np.asarray(m0[0])) * u, choreo.slerp(m0[1], m1[1], u))
                out_.append(key(t0 + (t1 - t0) * u, hand_for(mp, ref_weight=1.5)))
            return out_

        prev[0] = r_s1
        s_end = strike_pose(strike_to, s_axis)
        wait += between(s_end, m_rise, T_s1, T_rise)
        wait += [key(T_rise, r_rise, "out", (0.0, 0.02, 0.0))] + between(m_rise, m_light, T_rise, T_light, 1)
        wait += [key(T_light, r_light), key(ember, with_(r_light, move=(0.0, 0.002, 0.0))), key(T_away - 0.3, r_light)]
        prev[0] = r_light
        wait += between(m_light, m_away, T_away - 0.3, T_away) + [key(T_away, r_away, "smooth", (0.01, -0.01, 0.0))]
        if hunt:
            wait += [key(T_drop - 0.12, r_away), key(T_drop, with_(r_away, curls=PINCH_OPEN, move=(0.0, -0.01, 0.0)))]
        else:
            # flicked away to the right and forward: back a little, then out fast, let go in the middle of the flick
            wait += [key(T_away + 0.08, with_(r_away, move=(-0.012, -0.006, -0.006)), "smooth"),
                     key(T_drop, with_(r_away, curls=PINCH_OPEN, move=(0.03, 0.02, 0.025)), "linear"),
                     key(T_drop + 0.08, with_(r_away, curls=PINCH_OPEN, move=(0.045, 0.03, 0.035)), "out")]
            # the index straight onto the tray's open end face (the box flat again), pushing it shut: heading, pitch
            # and roll tried for the easiest arm, clear of the left hand
            target = B((half[0] + TRAY_THUMB + 0.004, 0.002, 0.0))
            best_c = None
            for yaw_, pitch_, roll_ in itertools.product((-60.0, -30.0, 0.0, 30.0, 60.0), (-30.0, 0.0, 30.0), (-90.0, -45.0, 0.0, 45.0, 90.0)):
                f_ = nrm(rodrigues(Bd((-1.0, 0.0, 0.0)), Bd((0.0, 1.0, 0.0)), yaw_))
                f_ = nrm(rodrigues(f_, Bd((0.0, 0.0, 1.0)), pitch_))
                pal_ = -Bd((0.0, 1.0, 0.0))
                pal_ = nrm(rodrigues(nrm(pal_ - f_ * float(np.dot(pal_, f_))), f_, roll_))
                for hint_ in ((0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.9, -0.3, -0.3)):
                    h0 = Hand(np.asarray(target) - f_ * 0.06, f_, pal_, nrm(np.array(hint_)), dict(PUSH_INDEX))
                    h1 = with_(h0, move=tuple(np.asarray(target) - np.asarray(self.finger_tip("R", h0, 2))))
                    cc = self.cost("R", h1) + clear_of_left(h1)
                    if best_c is None or cc < best_c[0]:
                        best_c = (cc, h1)
            r_close0 = best_c[1]
            self.reports.setdefault("close pose", {})[name] = {"cost": round(best_c[0], 1),
                                                                "wrist": [float(x) for x in self.wrist("R", r_close0)]}
            wait += [key(T_c0 - 0.10, with_(r_close0, move=tuple(Bd((1.0, 0.0, 0.0)) * 0.015 + Bd((0.0, 1.0, 0.0)) * 0.01)), "smooth"),
                     key(T_c0, r_close0), key(T_c1, with_(r_close0, move=tuple(Bd((-1.0, 0.0, 0.0)) * TRAY_THUMB)))]
        # the hands against each other at every right key from the reach to the strike's end (the left on the box)
        self.reports.setdefault("hands overlap mm", {})[name] = {
            f"{k[0]:.2f}": (round(o[0] * 1000, 1), o[1]) for k in wait if T_reach - 0.01 <= k[0] <= T_s1 + 0.01
            for o in [self.hands_overlap(l_box, k[1])] if o[0] > 0.0005}
        # every right key in that span: bone gap to the left hand (mm), which key it is (the pick's three solved poses
        # carry the avoid cost; the approach and in-between keys do not)
        _named = {id(h_): n_ for n_, h_ in (("lie", r_lie), ("out", r_out), ("drawn", r_drawn))}
        self.reports.setdefault("right keys bone gap mm", {})[name] = {
            f"{k[0]:.2f}": (round(float(np.min(np.linalg.norm(np.asarray(self.hand_points_cam("R", k[1]))[:, None, :] - l_pts[None, :, :], axis=2))) * 1000),
                            _named.get(id(k[1]), ""))
            for k in wait if T_reach - 0.01 <= k[0] <= T_s1 + 0.01}
        # every right key from the reach into the strike: wrist (flex, deviation, twist) and the fold off the forearm
        self.reports.setdefault("right wrist by key", {})[name] = {
            f"{k[0]:.2f}": ([float(x) for x in self.wrist("R", k[1])], round(self.wrist_bend("R", k[1])))
            for k in wait if 1.2 <= k[0] <= 3.0}
        rkeys, lips = self.right_lips(take, length, wait, name)

        l_low = self.l_up(l_box)
        lkeys = [key(0.0, self.entry_holding(l_box)), key(0.62, l_low, "pass"),
                 key(T_ready, l_box, "smooth", (-0.01, 0.01, 0.0))]
        if hunt:
            # the pop (Joel, 2026-11-25; the mechanism of the game's blister-pack pills, our own motion): the left finger
            # under the top match's blister presses up into it, the match snaps out of the back seal toward the eye
            # (Slot.ty, with a small overshoot) and the finger eases off as the right hand comes for it
            _pose = self.tool_pose(l_box, grip)
            blister = self.tool_point(_pose, np.array([float(G["HuntSlot"][0]), 2.0 * float(half[1]), float(G["HuntSlot"][2])]))
            # the finger whose base lies under the blister (the tips curl past the card's edge: the nearest tip was 79 mm
            # off), pressing up with its knuckle
            _pts = np.asarray(self.hand_points_cam("L", l_box))
            near = lambda d_: float(np.min(np.linalg.norm(_pts[1 + 8 * (d_ - 1):1 + 8 * d_] - blister, axis=1)))
            press_d = min((2, 3, 4, 5), key=near)
            # the card lies face down on the hand, its blisters on the glove: the hand squeezes, every finger closing a
            # little round the card, and the top match pops out of the back (no single finger lies under its blister:
            # the nearest was 45 mm off whichever way the card turned)
            pressed = with_(l_box, curls={d_: (l_box.curls[d_][0] + 10, l_box.curls[d_][1] + 8, l_box.curls[d_][2] + 4)
                                          for d_ in (2, 3, 4, 5)})
            # squeezed before the match moves, held while it comes out, eased off once it stands
            lkeys += [key(HUNT_POP[0] + 0.10, pressed, "in"), key(HUNT_POP[1] - 0.04, pressed),
                      key(HUNT_POP[1] + 0.16, l_box, "out")]
            self.reports.setdefault("pop", {})[name] = {"pressing finger": press_d,
                                                       "finger to blister mm": round(near(press_d) * 1000, 1)}
        if not hunt:
            # the thumb pushes the tray open, rests; the box tipped for the strike, flat again for the close; then put
            # away, the hand closing round it as it drops out of view
            lkeys += [key(T_grip - 0.08, l_thumb0, "smooth"), key(T_pull, l_thumb1), key(T_pull + 0.2, l_box, "smooth")]
            if l_strike is not l_box:
                lkeys += [key(T_s0 - 0.12, l_strike, "smooth"), key(T_s1 + 0.04, l_strike)]
            lkeys += [key(T_drop, l_box, "smooth"), key(T_c1 + 0.04, l_box)]
            half_closed = {d: tuple((a + b) / 2 for a, b in zip(l_box.curls[d], CARRY_CURLS[d])) for d in (1, 2, 3, 4, 5)}
            lkeys += [key(T_c1 + 0.24, with_(l_box, curls=half_closed, move=(-0.01, -0.06, -0.01)), "smooth")]
            lkeys += self.left_stow(T_c1 + 0.24, stowed, length)
        else:
            lkeys += [key(T_s1 + 0.04, l_box), key(T_s1 + 0.24, with_(l_box, move=(-0.01, -0.06, -0.01)), "smooth")]
            lkeys += self.left_stow(T_s1 + 0.24, stowed, length, hold=l_box)

        tl = Timeline()
        tl.grip = self.match_grip
        if not hunt:
            tl.keys("Tray", "tx", [(T_grip - 0.04, 0.0), (T_pull, tray_out), (T_c0, tray_out), (T_c1, 0.0)])
        else:
            tl.keys("Slot", "vis", [(0.0, 1.0), (T_pick, 0.0)])
            # snapped out through the back by the left finger's press (a little past, settling back), as the right
            # hand comes in; taken at the pick
            # out through the torn seal, keyed every frame (the slot's pose and the flap computed together, so the flap is
            # never in the match between keys), the flap left creased open
            pts = frames(HUNT_POP[0] - FRAME, HUNT_POP[1] + FRAME)
            sx, sy, sr, fl = [], [], [], []
            worst = 0.0
            for t_ in pts:
                R_, t3, _, _ = pop_pose((t_ - HUNT_POP[0]) / (HUNT_POP[1] - HUNT_POP[0]))
                worst = max(worst, pop_flap(R_, t3))
                sx.append((t_, float(t3[0])))
                sy.append((t_, float(t3[1])))
                sr.append((t_, math.degrees(math.atan2(R_[1, 0], R_[0, 0]))))
                fl.append((t_, -flap_side * worst))            # Flap.rx opens out of the back on either side
            # held at the angle the match pushed it to while the match is there; once it has been drawn away the paper
            # springs part way back up (folded right back to 138 deg it stuck out past the card's edge and the right
            # middle finger went through it during the strike, 10.9 mm, 2.5-2.6 s)
            rest = HUNT_FLAP_REST
            fl += [(T_drawn + 0.04, -flap_side * worst), (T_drawn + 0.24, -flap_side * min(worst, rest))]
            tl.keys("Slot", "tx", sx)
            tl.keys("Slot", "ty", sy)
            tl.keys("Slot", "rz", sr)
            tl.keys("Flap", "rx", fl)
            self.reports["hunt pop"] = {"tilt deg": round(sr[-1][1], 1), "flap pushed open deg": round(worst, 1), "flap rest deg": round(rest, 1),
                                        "tail proud mm": round(-(float(tail0[1]) - float(G["HuntBackY"])) * 1000, 1)}
        tl.keys("Match", "vis", [(0.0, 0.0), (T_pick, 1.0), (T_drop, 0.0)])
        if pick:
            # the regrip's halfway rotation is the grip turned -90 * sign about the pinch line: -turn/180 puts it half way
            # for any pick turn (180: -1, the old quarter turn either side)
            tl.grip2 = (grip2[0], grip2[1], zp, -pick_turn / 180.0)
            tl.keys("Match", "regrip", [(T_drawn + 0.12, 0.0), (T_s0 - 0.36, 1.0)])
        tl.keys("Match", "lit", [(0.0, 0.0), (F, 1.0)] + ([(out, 0.0)] if out else []))
        tl.keys("Match", "spent", [(F, 0.0), ((out if out else T_drop + 3.0), 1.0)])
        tl.drop = T_drop
        events = [(T_s0 + 0.02, "SmokerToolSound", "", 4), (take + 0.6, "SmokerExhale")]
        if not hunt:
            events += [(T_grip + 0.04, "SmokerToolSound", "", 5), (out - 0.03, "SmokerToolSound", "", 6)]
        self.moments[name] = [T_ready, T_reach, T_grip, (T_grip + T_pull) / 2, T_pull, T_pick, T_out, T_drawn, T_s0 - 0.1, T_s0,
                              strike[len(strike) // 2], T_s1, F + 0.1, T_rise, T_light, ember, T_away, T_away + 0.15, T_drop, take]
        self.reports[name] = {"left wrist on the box": [float(x) for x in self.wrist("L", l_box)],
                              "right wrist striking": [float(x) for x in self.wrist("R", r_s0)],
                              "right wrist lighting": [float(x) for x in self.wrist("R", r_light)]}
        return self._light_clip(name, rkeys, lkeys, lips, take, length, stowed, None, None, ember, events, tl, box_pose, lighter_grip=grip)

    # --- the clip every light-up shares ------------------------------------------------------------------
    def _light_clip(self, name, rkeys, lkeys, lips, take, length, stowed, F, E, ember, events, tl, tool_pose, lighter_grip=LIGHTER_GRIP):
        cig_grip = self.hold()[0]
        late = self.LIGHT_DELAY[self.held_grip]
        if late:
            import golden
            rkeys, lkeys = self.later(rkeys, self.RELEASED), self.later(lkeys)
            take, length, stowed, E, ember = take + late, length + late, stowed + late, E + late, ember + late
            F = None if F is None else F + late
            events = [(e[0] + late,) + tuple(e[1:]) for e in events]
            tl = golden.shift_timeline(tl, 0.0, late)
            for table in (self.contact_times, self.moments):
                if name in table:
                    table[name] = [t + late for t in table[name]]
            self.lips_window[f"smoker_start_{name}"] = (0.92, take)
        lips_at = self.lips_track(take)
        right, left = Track(rkeys, flow=True), Track(lkeys, flow=True)
        if self.held_grip != "v" and name.split("_")[0] not in ("zibbo", "surv"):
            right = self.cleared(right, left, lighter_grip, take)
        self.tracks = getattr(self, "tracks", {})
        self.tracks[name] = (right, left)
        bad = []
        for side, track in (("R", right), ("L", left)):
            for t, h, *_ in track.keys:
                f, d, tw = self.wrist(side, h)
                if abs(f) > 75 or abs(d) > 40 or abs(tw) > 100:
                    bad.append((side, round(t, 2), [float(f), float(d), float(tw)]))
        self.reports[name + " extreme keys"] = bad
        self.timelines = getattr(self, "timelines", {})
        self.timelines[name] = tl
        self.tool_grips = getattr(self, "tool_grips", {})
        self.tool_grips[name] = lighter_grip

        def frame(t):
            hands = {"R": with_(right.at(t), move=style_classic.life(t + 0.7, length + 1.4, 0.0014) * (style_classic.plateau(t, F - 0.1, E) if F is not None and E is not None else 0.0)),
                     "L": with_(left.at(t), move=style_classic.life(t, length, 0.0016))}
            props = {"cigarette": ("hand", "R", cig_grip) if (t < 0.92 or t >= take) else lips_at(t),
                     "lighter": ("hand", "L", lighter_grip)}
            if tl.grip is not None:
                props["match"] = ("hand", "R", tl.grip)
            flags = {"cigarette": True, "lighter": t < stowed, "flame": F is not None and F <= t < E, "ember": t >= ember}
            return hands, props, flags, DIP_LIGHT

        events = events + [(0.0, "SmokerTimeline", tl.spec(), 0)]
        return length, frame, events, None, None

    # --- fits ----------------------------------------------------------------------------------------------
    def _thumb_side(self, pose, h):
        """Which face (+y or -y of the tool) the thumb rests on."""
        local = rigfk.qrot(choreo.qinv(pose[1]), self.rig.to_root(self.thumb_tip("L", h)) - pose[0])
        return 1.0 if local[1] >= 0 else -1.0

    def _match_grip(self):
        """The match in the right palm's frame: held near its tail between the thumb and index pads, pointing out
        past the fingertips. From the pinch curls' fingertip positions in the palm frame (rig FK)."""
        # PINCH is fitted in place below: start from the pose as written, or a second Tools in one run (the SurvL's) refits the first's
        PINCH.clear()
        PINCH.update(PINCH_START)
        rig = self.rig
        h = Hand((0.1, -0.15, 0.3), (-0.35, 0.72, 0.58), (-0.62, -0.05, 0.78), (0.75, -0.65, 0.05), PINCH)
        pts = self.hand_points_cam("R", h)
        it = np.asarray(pts[1 + 8 + 7])
        target = it + nrm(np.asarray(h.pos) - it) * 0.013
        curls, ty, _ = self.fit_thumb("R", h, target)
        # then closed onto the index pad: tips 1.85 cm apart is the gloved pads meeting on a 2.6 mm match (aimed at a
        # point 1.3 cm toward the palm the thumb stopped 2.39 cm off and the match floated beside the index, Joel). The
        # thumb alone could not get closer: the index curls in to meet it, the pair fitted together
        best_p = None
        a0, b0, c0 = PINCH[2]
        for di in (0, 6, 12, 18, 24, 30):
            hi = with_(h, curls={2: (a0 + di, b0 + di, c0 + di * 0.5)})
            it_i = np.asarray(self.hand_points_cam("R", hi)[1 + 8 + 7])
            cu, ty_i = curls, ty
            for _ in range(3):
                tt = np.asarray(self.thumb_tip("R", with_(hi, curls=cu, thumb_y=ty_i)))
                cu, ty_i, _ = self.fit_thumb("R", hi, it_i + nrm(tt - it_i) * PINCH_GAP)
            gap = float(np.linalg.norm(np.asarray(self.thumb_tip("R", with_(hi, curls=cu, thumb_y=ty_i))) - it_i))
            score = abs(gap - PINCH_GAP) + 0.0002 * di
            if best_p is None or score < best_p[0]:
                best_p = (score, di, cu, ty_i)
        _, di, curls, ty = best_p
        PINCH[2] = (a0 + di, b0 + di, c0 + di * 0.5)
        h = with_(h, curls={2: PINCH[2]})
        PINCH.update(curls)
        self.pinch_thumb_y = ty
        h = with_(h, curls=curls, thumb_y=ty)
        palm_pos, palm_rot = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
        inv = choreo.qinv(palm_rot)
        to_palm = lambda p_cam: rigfk.qrot(inv, rig.to_root(p_cam) - palm_pos)
        index_tip = to_palm(self.finger_tip("R", h, 2))
        index_mid = to_palm(self.hand_points_cam("R", h)[1 + 8 * 1 + 3])
        thumb = to_palm(self.thumb_tip("R", h))
        pinch = (index_tip + thumb) / 2
        axis = nrm(index_tip - index_mid)
        tail = pinch - axis * 0.010
        x_hint = nrm(np.cross(axis, index_tip - thumb)) if np.linalg.norm(np.cross(axis, index_tip - thumb)) > 1e-6 else np.array([0, 1.0, 0])
        rot = rot_z(axis, x_hint)
        self.pinch_gap = float(np.linalg.norm(index_tip - thumb))
        # kept for fit_match_grip (the glove meshes come later, from author.py)
        self._pinch = (h, palm_pos, palm_rot, nrm(index_tip - index_mid))
        return tail, rot

    def fit_match_grip(self, radius=0.0013, length=0.045):
        """The match pinch fitted on the glove meshes (Joel, 2026-11-26: "floating beside the hand or glued to the index
        finger"). The bone-line grip ran the shaft back along the index from the point between the tips, its tail 3-6 mm
        inside the index fingertip's skin on every glove for the whole hold (contact check, 1.9-4.5 s).

        Here the shaft crosses between the thumb pad and the index pad: through the point between their nearest skin
        vertices (default glove), square to the line joining them, at an angle across the index (30-75 deg: along it the
        match lies on the finger, "glued"), its tail a few mm past the pads. Searched for: both pads touching the shaft on
        the default glove, no glove's skin deeper in it than the probe's squash (the thickest ones), and the rest of the
        hand clear. Sets self.match_grip (the right palm's frame) and reports the fit."""
        probe = self.probe
        if probe is None:
            return
        h, palm_pos, palm_rot, d = self._pinch
        M = preview.q2m(choreo.qinv(palm_rot))
        Vs = [(V - palm_pos) @ M.T for V in probe.verts({"R": h})]
        k0 = probe.ref
        pads = {dg: Vs[k0][probe.mask(k0, "R", dg, segs=(3,))] for dg in (1, 2)}
        D = np.linalg.norm(pads[2][:, None, :] - pads[1][None, :, :], axis=2)
        i, j = np.unravel_index(int(np.argmin(D)), D.shape)
        pi, pt = pads[2][i], pads[1][j]
        C, sdir, gap = (pi + pt) / 2, nrm(pi - pt), float(D[i, j])
        u = nrm(d - sdir * float(np.dot(d, sdir)))
        v = np.cross(sdir, u)
        hand = [V[probe.mask(k, "R")] for k, V in enumerate(Vs)]
        idx_mask = [probe.mask(k, "R", 2, segs=(3,)) for k in range(len(Vs))]
        th_mask = [probe.mask(k, "R", 1, segs=(3,)) for k in range(len(Vs))]

        def seg_dist(P, a, b):
            ab = b - a
            t = np.clip((P - a) @ ab / float(ab @ ab), 0.0, 1.0)
            return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)

        best = None
        for beta in [b for b in range(-75, 76, 5) if abs(b) >= 30]:
            ax = math.cos(math.radians(beta)) * u + math.sin(math.radians(beta)) * v
            for off in np.arange(-0.0015, 0.00151, 0.0005):
                c = C + sdir * off
                # the tail 10 mm behind the pinch: the regrip turns the match about the pinch point at the grip's z 10 mm
                # (timeline.match_offset, ToolTimeline.MatchOffset)
                for back in (0.010,):
                    a, b = c - ax * back, c - ax * back + ax * length
                    pen = [float(radius - seg_dist(V, a, b).min()) for V in hand]          # > 0: skin in the shaft
                    ref_pen = pen[k0]
                    thick = max(p_ for k, p_ in enumerate(pen) if k != k0)
                    gi = float(seg_dist(Vs[k0][idx_mask[k0]], a, b).min() - radius)
                    gt = float(seg_dist(Vs[k0][th_mask[k0]], a, b).min() - radius)
                    cost = (4000.0 * max(0.0, ref_pen - 0.0003) + 4000.0 * max(0.0, thick - probe.SQUASH)
                            + 800.0 * (abs(gi) + abs(gt)) + 0.02 * abs(abs(beta) - 45) + 50.0 * max(0.0, 0.003 - back))
                    if best is None or cost < best[0]:
                        best = (cost, beta, off, back, a, ax, ref_pen, thick, gi, gt)
        cost, beta, off, back, a, ax, ref_pen, thick, gi, gt = best
        # the grip's y along the pinch line (index -> thumb as before): the regrip pivots the match about it
        x_hint = nrm(np.cross(ax, sdir))
        self.match_grip = (a, rot_z(ax, x_hint))
        self.match_grip_fit = {"pad gap mm": round(gap * 1000, 1), "angle across the index deg": beta, "off centre mm": round(off * 1000, 2),
                               "tail past the pads mm": round(back * 1000, 1), "index pad to shaft mm": round(gi * 1000, 2),
                               "thumb pad to shaft mm": round(gt * 1000, 2), "default glove in shaft mm": round(max(ref_pen, 0.0) * 1000, 2),
                               "thickest glove in shaft mm": round(max(thick, 0.0) * 1000, 2), "cost": round(cost, 2)}
        print(f"match grip fitted on the gloves: {self.match_grip_fit}")

    # fitted on the glove skin by grip_fit.py (2026-11-27): (grip offset in the right palm's frame, curls, thumb_y); the
    # fingers' spreads are 0 (GRIP_SPREADS), as they were fitted
    GRIPS_FITTED = {
        # pinch (2026-11-28, Joel's first-person reference frame, .work/gripass/pinch_reference.png): the hand level from the
        # right, the index arched over the shaft and the thumb flat under it, tip to tip, the other three curled down behind;
        # the shaft runs sideways through the hand (palm +z), so at the lips the filter is toward the eye. Fitted on the skin
        # (.work/lab/ok_fit.py): pads exactly opposite, press 2.1 / 1.5 mm on the thickest glove, the middle finger 2.5 mm off.
        # (Before: the shaft out past the fingertips, the hand under the mouth, drooping 28 deg.)
        "pinch": ((np.array([-0.14002, -0.07823, -0.05471]), np.array([0.0, 0.14521, 0.0, 0.9894])),
                  {1: (15, -5, 20), 2: (30, 64, 15), 3: (56, 66, 36), 4: (62, 68, 38), 5: (66, 70, 40)}, 20.0),
        # cupped: between the thumb pad and the thumb side of the index tip, the lit end back into the palm (the first fit
        # had it pointing out past the fingertips: caught on the render)
        # (then the thumb lay along the filter to its end, at the mouth: 1.8 cm of filter free and the thumb kept off its
        # first 1.2 cm on every glove)
        # (and with the hand-direction fix the lit end really turns back into the palm; 2.4 cm of filter free, press 1.6 mm)
        "cupped": ((np.array([-0.14744, -0.05423, -0.04768]), np.array([0.64322, 0.29371, 0.29371, 0.64322])),
                   {1: (26, 8, 32), 2: (44, 64, 40), 3: (40, 58, 40), 4: (46, 62, 42), 5: (52, 64, 42)}, -20.0),
    }
    GRIP_SPREADS = {**{g: {2: 0, 3: 0, 4: 0, 5: 0} for g in ("cupped",)}, "pinch": {2: 0, 3: 0, 4: 0, 5: 0}}

    def cig_grips(self):
        """More ways to hold the cigarette while smoking (Joel, 2026-11-24: one V grip all smoke felt static), in the
        right palm's frame like CIG_GRIP, each with its curls and thumb abduction:
        pinch: between the thumb and index PADS, across the pinch, the lit end out the back of the hand and 1.3 cm of
               filter free on the palm side for the lips;
        cupped: the same pinch with the lit end turned back into the hollow of the curled fingers (wind, the ember
               hidden), the filter free past the fingertips.
        2026-11-27 (audit .work/audit27/before.txt: both floated on 100% of frames, the pinch's filter sat 1.8 cm back
        by the index knuckle, the cupped index tip 3 mm inside it): built from bone points before; now fitted on the
        glove skin (grip_fit.py: thumb and index pads each pressing 1.2 mm on the default glove; thickest 2-3.2 mm,
        thinnest 0.2-1.7 mm; the other fingers clear)."""
        out = {n: ((np.asarray(g[0], float), np.asarray(g[1], float)), dict(c), ty) for n, (g, c, ty) in self.GRIPS_FITTED.items()}
        self.reports["cigarette grips"] = {n: {"thumb_y": round(g[2], 1)} for n, g in out.items()}
        return out

    def _on_skin(self, grip, half):
        """The grip's centre moved along the palm's normal (palm frame -y) so the box's underside sits BOX_LIFT above the
        open left hand's glove (every hands mesh, the thickest wins) inside the box's footprint."""
        rig, probe = self.rig, self.probe
        if not hasattr(self, "_open_palm_local"):
            h0 = Hand(np.array([-0.085, -0.10, 0.30]), np.array([0.0, 0.87, 0.5]), np.array([0.0, 0.5, -0.87]),
                      nrm(np.array([-0.8, -0.55, 0.0])), dict(OPEN_PALM))
            pr = choreo.palm_rotation(rig, h0.fingers, h0.palmar)
            M = preview.q2m(pr)
            p0 = rig.to_root(h0.pos)
            V = probe.verts({"L": h0})
            pts = []
            for k, v in enumerate(V):
                labels = probe.hands[k].labels
                # the palm and the fingers' first segments (the box lies over the finger roots; the curled tips drop
                # below the palm and lifted the box 4.4 cm off the bone)
                m = np.array([l == "Lpalm" or (l.startswith("L") and l.endswith("1") and "thumb" not in l.lower()) for l in labels])
                pm = np.array([l == "Lpalm" for l in labels[m]])
                pts.append(((v[m] - p0) @ M, pm))   # palm frame
            self._open_palm_local = np.concatenate([p_ for p_, _ in pts])
            self._open_palm_is_palm = np.concatenate([m_ for _, m_ in pts])
        P = self._open_palm_local
        c, q = np.asarray(grip[0], float), grip[1]
        R = preview.q2m(q)                           # box frame -> palm frame
        loc = (P - c) @ R                            # palm-frame points in the box frame
        under = (np.abs(loc[:, 0]) <= half[0]) & (np.abs(loc[:, 2]) <= half[2])
        depth = float((-P[under, 1]).max()) if under.any() else 0.013
        pu = under & self._open_palm_is_palm
        c2 = np.array([c[0], -(depth + half[1] + BOX_LIFT), c[2]])
        self.reports.setdefault("box on skin (cm: all, palm only)", {})[len(self.reports.get("box on skin (cm: all, palm only)", {}))] = (
            round(depth * 100, 2), round(float((-P[pu, 1]).max()) * 100, 2) if pu.any() else None)
        return c2

    def _box_on_palm(self, half, at=(-0.085, -0.10, 0.30), card=False):
        """The matchbox face up on the open left palm (Joel, 2026-11-25), its tray's end toward the thumb (the right
        hand's side). Not a free search: the palm faces up, tilted to the eye by 30-60 deg; only the tilt, the fingers'
        heading and the spot (+-2 cm) are tried, for the easiest arm, a straight wrist and the box in sight."""
        rig = self.rig
        knuckles = np.mean([rig.rest[rig.find(f"Base HumanLDigit{d}1")][0] for d in (2, 3, 4, 5)], axis=0)
        c = knuckles * 0.55
        c = np.array([c[0], -(0.013 + half[1]), c[2]])
        thumb_z = 1.0 if rig.rest[rig.find("Base HumanLDigit11")][0][2] > 0 else -1.0
        # every turn of the box on the palm (about the palm's normal); kept below: the tray opens to the right or
        # forward, and the thumb's base is a thumb's length from the tray's far (-x) end face.
        # The hunting card lies face down (its blistered front, +y, on the palm; the back with the striker band, -y, up
        # to the eye), scored below for the match tails (+x) toward the right hand and its top (+z, the slot's match)
        # away from the wrist
        palm_n = np.array([0.0, -1.0, 0.0])
        by = -palm_n if card else palm_n
        grips = []
        for phi in range(0, 360, 15):
            bx_t = rodrigues(np.array([0.0, 0.0, thumb_z]), palm_n, float(phi))
            grips.append((c, q_of(np.stack([bx_t, by, np.cross(bx_t, by)], axis=1))))
        # on the glove's skin, not the palm bone: c sat 1.3 cm + half the box off the bone, which put the whole box
        # under the palm skin (contact: box 14.9 mm in Lpalm every frame; nothing showed first person, and the seat's
        # palm-vertex test saw no vertex inside a box buried whole). Each turn is lifted to the thickest hands mesh's
        # skin under its footprint (palm and finger roots, not the thumb) + BOX_LIFT
        # (the card's origin is on its back face, its body all on +y: lifted by its whole thickness, not half)
        _half_skin = np.array([half[0], 2.0 * half[1], half[2]]) if card else half
        grips = [(self._on_skin(g_, _half_skin), g_[1]) for g_ in grips]
        best = None
        _curled = {}                   # the left hand's bones with the fingers curled round the card, per candidate hand
        for tilt in (30, 45, 60):
            palmar = nrm(rodrigues(np.array([0.0, 1.0, 0.0]), np.array([1.0, 0.0, 0.0]), -tilt))
            fwd = nrm(np.array([0.0, 0.0, 1.0]) - palmar * float(np.dot(palmar, [0.0, 0.0, 1.0])))
            for yaw in range(-60, 61, 15):
                fingers = nrm(rodrigues(fwd, palmar, yaw))
                for d in ((0, 0, 0), (0.02, 0, 0), (-0.02, 0, 0), (0, 0.02, 0), (0, -0.02, 0)):
                    for hint in ((-0.8, -0.55, 0.0), (-0.6, -0.8, 0.1), (-0.9, -0.3, -0.3)):
                        h = Hand(np.asarray(at, float) + np.asarray(d, float), fingers, palmar, nrm(np.array(hint)), dict(OPEN_PALM))
                        cst0 = self.cost("L", h) + 3.0 * max(0.0, self.wrist_bend("L", h) - 25.0)
                        for g_ in grips:
                            pose = self.tool_pose(h, g_)
                            _ox = rig.dir_to_cam(rigfk.qrot(pose[1], np.array([1.0, 0.0, 0.0])))
                            _pts = self.hand_points_cam("L", h)
                            cst = cst0 + 40.0 * self.occludes(_pts, rig.to_cam(pose[0]), 6.0, 0.02)
                            if card:
                                _oz = rig.dir_to_cam(rigfk.qrot(pose[1], np.array([0.0, 0.0, 1.0])))
                                _fing = nrm(np.asarray(fingers, float))
                                cst += 300.0 * max(0.0, HUNT_TAILS_X - float(_ox[0])) + 80.0 * max(0.0, 0.3 - float(np.dot(_oz, _fing)))
                                # the top match (where the right hand picks) clear of the left fingers: over them, the
                                # right hand's bones came within 8-13 mm of the left's and the hands met at every pick key
                                _sl = rig.to_cam(pose[0] + rigfk.qrot(pose[1], np.asarray(self.G["HuntSlot"], float)))
                                _lf = np.asarray(_pts)[1 + 8:]
                                cst += 3000.0 * max(0.0, 0.045 - float(np.min(np.linalg.norm(_lf - _sl, axis=1))))
                                # and where the right hand's body will be while it picks: out past the slot match's
                                # tail (+x) on the eye's side (-y), clear of every left bone. The slot alone was never
                                # the problem: the left fingers reached 10.5 cm along the card's +x (its edge is at
                                # 3.7), the tails' side, so the right palm sat on the left ring and little tips, 20-29 mm,
                                # whichever row popped (2026-11-25: rows 0/3/last, .work/row*.log)
                                # Measured against the fingers as they will be, curled round the card (HUNT_CRADLE):
                                # open and flat they lay below the card's back and the zone looked clear (run A,
                                # .work/pcA.log), curled they rose 2.9 cm over the back at the tails' edge (.work/meas.log)
                                if HUNT_PICK_CLEAR > 0.0:
                                    if _curled.get("h") is not h:
                                        _curled["h"] = h
                                        _curled["pts"] = np.asarray(self.hand_points_cam(
                                            "L", with_(h, curls={d_: grasp.curl_pattern(HUNT_CRADLE) for d_ in (2, 3, 4, 5)})))
                                    _tail = np.asarray(self.G["HuntSlot"], float) + np.array([float(self.G["HuntLength"]) / 2.0, 0.0, 0.0])
                                    _zone = np.array([rig.to_cam(pose[0] + rigfk.qrot(pose[1], _tail + np.array([s_, -0.015, 0.0])))
                                                      for s_ in (0.0, 0.02, 0.04, 0.06)])
                                    _dz = float(np.min(np.linalg.norm(_curled["pts"][None, :, :] - _zone[:, None, :], axis=2)))
                                    cst += 3000.0 * max(0.0, HUNT_PICK_CLEAR - _dz)
                            else:
                                # the thumb presses the far (-x) end and the tray comes out the other end, away from it
                                # (Joel, 2026-11-25: the tray opened up into the thumb). The old filter only wanted the
                                # tray opening right/forward; the thumb then lay by the open end and its touch on the far
                                # end fell back there. Now: the relaxed thumb's tip within reach of the far end's face,
                                # the open end well beyond it
                                far_end = rig.to_cam(pose[0] + rigfk.qrot(pose[1], np.array([-half[0], 0.0, 0.0])))
                                open_end = rig.to_cam(pose[0] + rigfk.qrot(pose[1], np.array([half[0], 0.0, 0.0])))
                                tip = np.asarray(self.thumb_tip("L", h))
                                d_far = float(np.linalg.norm(tip - far_end))
                                if float(np.linalg.norm(tip - open_end)) < d_far + 0.03:
                                    continue
                                cst += 300.0 * max(0.0, d_far - 0.02)
                                # and the open end toward the right hand (down and right): straight down (x 0.04) the
                                # right hand picked from below, wrist twisted 158-174 deg at every pick key 1.28-2.36 s
                                cst += TRAY_RIGHT_W * max(0.0, TRAY_RIGHT - float(_ox[0]))
                            if best is None or cst < best[0]:
                                best = (cst, pose, h, (tilt, yaw, d), g_)
        cst, pose, h, choice, grip = best
        _bxc = rig.dir_to_cam(rigfk.qrot(pose[1], np.array([1.0, 0.0, 0.0])))
        _byc = rig.dir_to_cam(rigfk.qrot(pose[1], np.array([0.0, 1.0, 0.0])))
        self.reports["box on palm"] = {"half cm": [round(float(x) * 100, 2) for x in half],
                                       "turn deg": next(i for i, g_ in enumerate(grips) if g_ is grip) * 15,
                                       "box x cam": [round(float(x), 2) for x in _bxc], "box y (label) cam": [round(float(x), 2) for x in _byc],
                                       "palmar cam": [round(float(x), 2) for x in nrm(h.palmar)],
                                       "centre off palm along palmar cm": round(float(np.dot(rig.to_cam(pose[0]) - np.asarray(h.pos), nrm(h.palmar))) * 100, 2),
                                       "grip c cm": [round(float(x) * 100, 2) for x in grip[0]]}
        self.reports["box hold"] = {"palm": True, "cost": round(cst, 1), "tilt/yaw/offset": choice,
                                    "wrist": [float(x) for x in self.wrist("L", h)], "bend deg": round(self.wrist_bend("L", h))}
        return pose, h, grip
