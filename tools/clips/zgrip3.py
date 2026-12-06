"""The Zibbo held as in Joel's photo, built from CONTACTS (2026-12-05; validated with him as pose v5,
.work/pass18/previews/zibbo_contact_pose_v5.png; his references .work/pass18/ref/zibbo_grip_ref*.png).

The photo's grip: the case upright; the thumb pad across the upper broad face below the chimney; the fingers stacked DOWN the case, the
index behind its upper part opposing the thumb, middle and ring behind the lower half, the little finger under the bottom edge; each finger
its own curl; the case seated between thumb and fingers; the lid opening away from the fingers. Earlier tries (automated seat searches,
zgrip.py / zgrip2.py) met their numbers with poses no hand makes (Joel: "what the heck is going on here"): this one starts from the contacts.

    fit(style, h, root_w) -> (hand, grip, report)
h: the hand fit_light gave (its hint, spreads); root_w: where the flame's root must be (root frame, under the cigarette's tip).

1. solve(): the case's pose in the palm frame (6 dof) and a curl scale per finger, so each fingertip pad meets its spot and the thumb's
   natural reach meets the upper broad face, nothing of the hand in the case or the open lid, the index's knuckle and middle joint below
   the case's top (no arch over the chimney), the case's upright along the knuckle line (index top), the palm's middle near the case.
2. place(): the case upright with its flame root at root_w, any heading, lean <= 10 deg: the easiest wrist with the left arm from the left.
3. close: each finger along its own solved curl until its glove just meets the case (shut and open lid), the probe's rule (no glove deeper
   than the padding, the reference glove not in).
4. the thumb pad onto the upper broad face below the chimney (a small patch of spots, grasp.touch's natural-bend fit).
Cached by its inputs (grasp._cached)."""
import itertools

import numpy as np
from scipy.optimize import minimize
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation as Rot

import choreo
import grasp
import rigfk
import zgrip2
from style_classic import with_

CURLS = {2: (40.0, 60.0, 40.0), 3: (55.0, 70.0, 45.0), 4: (62.0, 75.0, 48.0), 5: (68.0, 72.0, 45.0)}
Q0 = np.array([0.0, 0.0, 0.0, 1.0])
HALF = 0.0085
# the thumb's broad face: -y (Joel's mockup, 2026-12-05: the thumb's face toward the eye AND the lid opening to the right; with the thumb on +y,
# as pose v5 was solved, the hinge always lands on screen-left). The same contacts, on the case's other face.
FACE = -1.0


def _geometry(style):
    G = style.G
    hx, hy = float(G["ZibboHalfX"]), float(G["ZibboHalfY"])
    top, bot = float(G["ZibboCaseTop"]), float(G["ZibboCaseBottom"])
    open_ = max(float(G["ZibboLidOpen"]), -125.0)

    def samples(state):
        pts = []
        for v, t in style.parts_root("zibbo", state, (np.zeros(3), Q0), merge=True):
            a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
            for i, j in itertools.product(range(6), range(6)):
                if i + j <= 5:
                    pts.append(a + (b - a) * (i / 5) + (c - a) * (j / 5))
        return np.concatenate(pts)
    shut = samples({})
    body = shut[shut[:, 2] > top - 0.0005]
    lid_open = samples({"Lid.ry": open_})
    lid_open = lid_open[lid_open[:, 2] <= top + 0.0005]          # the open lid (above the case's top)
    return hx, hy, top, bot, open_, np.vstack([body, lid_open])


def _hand_pts(style, ks):
    cu = {d: tuple(v * k for v in CURLS[d]) for d, k in zip((2, 3, 4, 5), ks)}
    fp = style.finger_points("L", np.zeros(3), Q0, {1: (0, 0, 0), **cu})
    pads = {}
    for k, d in enumerate((2, 3, 4, 5)):
        p, q = np.asarray(fp[3 * k + 1]), np.asarray(fp[3 * k + 2])
        pads[d] = q + (q - p) * 0.75
    bones = [np.asarray(fp[i]) for i in range(12)] + [(np.asarray(fp[3 * k]) + np.asarray(fp[3 * k + 1])) / 2 for k in range(4)] + \
            [(np.asarray(fp[3 * k + 1]) + np.asarray(fp[3 * k + 2])) / 2 for k in range(4)]
    return pads, np.array(bones), cu


def _thumb_tree(style):
    rig = style.rig

    def tip(a, b, c, ty):
        rots = choreo.finger_rotations(rig, "L", {1: (a, b, c)}, thumb_y=ty)
        T, R = np.zeros(3), Q0.copy()
        last = None
        for j in (1, 2, 3):
            p = rig.find(f"Base HumanLDigit1{j}")
            T = T + rigfk.qrot(R, rig.rest[p][0])
            R = rigfk.qmul(R, rots[p])
            last = rig.rest[p][0]
        return T + rigfk.qrot(R, last)
    th = [(a, b, c, ty) for a, b, c, ty in itertools.product(range(-40, 41, 8), range(0, 36, 7), range(0, 31, 6), range(-20, 49, 8))]
    return cKDTree(np.array([tip(*t) for t in th]))


def targets(style):
    hx, hy, top, bot, _, _ = _geometry(style)
    s = FACE
    return {"thumb": (np.array([-0.004, s * hy, top + 0.006]), np.array([0, s, 0.0])),
            2: (np.array([0.006, -s * hy, top + 0.006]), np.array([0, -s, 0.0])),
            3: (np.array([0.008, -s * hy, top + 0.024]), np.array([0, -s, 0.0])),
            4: (np.array([0.008, -s * hy, bot - 0.004]), np.array([0, -s, 0.0])),
            5: (np.array([0.0, 0.0, bot]), np.array([0, 0, 1.0]))}


def solve(style):
    """(grip (pos, quat) of the case in the palm frame, per-finger curls) for the photo's contacts. Cached."""
    hx, hy, top, bot, _, keep_out = _geometry(style)
    key = grasp._key("zgrip3 solve v1", keep_out, top, bot, hy, FACE)
    return grasp._cached(key, lambda: _solve(style, hy, top, bot, keep_out))


def _solve(style, hy, top, bot, keep_out):
    tg = targets(style)
    tree_th = _thumb_tree(style)
    G = style.G
    W0, r0 = np.asarray(G["ZibboWheel"], float), float(G["ZibboWheelRadius"])
    wheel = []
    for phi in (12.0, -95.0):                 # the strike's start (on top) and the roll's end
        n = np.array([np.sin(np.radians(phi)), 0.0, -np.cos(np.radians(phi))])
        wheel.append((W0 + n * r0, n))
    pads0, _, _ = _hand_pts(style, (1, 1, 1, 1))

    def place(x):
        return Rot.from_rotvec(x[3:6]).as_matrix(), x[:3]

    def cost(x):
        R, T = place(x)
        ks = np.clip(x[6:10], 0.6, 1.6)
        pads, bones, _ = _hand_pts(style, ks)
        c = 2.0 * float(np.sum(np.maximum(0.0, np.abs(x[6:10] - 1.0) - 0.6))) * 100
        for d in (2, 3, 4, 5):
            p, n = tg[d]
            c += (1.0 if d != 5 else 0.6) * np.linalg.norm(pads[d] - (R @ (p + n * HALF) + T)) * 1000
        p, n = tg["thumb"]
        c += 6.0 * tree_th.query(R @ (p + n * 0.0125) + T)[0] * 1000
        ctree = cKDTree(keep_out @ R.T + T)
        d, _ = ctree.query(bones)
        c += 6.0 * np.sum(np.maximum(0.0, HALF - d)) * 1000
        for j in (0, 1):                                           # no arch over the chimney (tool z is down)
            c += 3000.0 * max(0.0, (top + 0.002) - float((R.T @ (bones[j] - T))[2]))
        spread = bones[9] - bones[0]
        spread = spread / max(float(np.linalg.norm(spread)), 1e-9)
        c += 400.0 * (1.0 - float((R @ np.array([0.0, 0.0, 1.0])) @ spread))       # fingers stacked down the case
        mid = (bones[0] + bones[3] + bones[6] + bones[9]) / 4 * 0.6 + np.array([0.0, -0.012, 0.0])
        c += 2.0 * max(0.0, float(ctree.query(mid)[0]) - 0.012) * 1000                # seated in the hand
        return c
    rng = np.random.default_rng(11)
    T0 = np.mean(list(pads0.values()), axis=0) + np.array([0.0, -0.02, 0.0])
    best = None
    for _ in range(24):
        rv = Rot.random(random_state=int(rng.integers(1e9))).as_rotvec()
        r = minimize(cost, np.r_[T0, rv, 1.0, 1.0, 1.0, 1.0], method="Nelder-Mead", options={"maxiter": 4000, "xatol": 1e-5, "fatol": 1e-3})
        if best is None or r.fun < best.fun:
            best = r
    r = minimize(cost, best.x, method="Powell", options={"maxiter": 20000, "xtol": 1e-5, "ftol": 1e-4})
    if r.fun < best.fun:
        best = r
    R, T = place(best.x)
    _, _, cu = _hand_pts(style, np.clip(best.x[6:10], 0.6, 1.6))
    return (T, Rot.from_matrix(R).as_quat()), cu, float(best.fun)


def fit(style, h, root_w):
    key = grasp._key("zgrip3 fit v5 mockup", FACE, h, np.asarray(root_w, float), grasp.Probe.SQUASH, len(style.probe.hands))
    memo = style.__dict__.setdefault("_zgrip3", {})
    if key not in memo:
        memo[key] = grasp._cached(key, lambda: _fit(style, h, root_w))
    return memo[key]


def _fit(style, h, root_w):
    rig, probe, G = style.rig, style.probe, style.G
    hx, hy, top, bot, open_, _ = _geometry(style)
    wick = np.asarray(G["ZibboWick"], float)
    grip, cu, cost = solve(style)
    up = np.asarray(rig.dir_to_root((0, 1, 0)), float)
    right = np.asarray(rig.dir_to_root((1, 0, 0)), float)
    right -= up * (right @ up)
    right /= np.linalg.norm(right)
    # Joel's mockup (2026-12-05): the broad face with the thumb toward the eye, the chimney seen from above, a slight natural tilt, the left
    # forearm from the lower left, the wrist in line with it: the shoulder / elbow do the work (many elbow directions), not the wrist
    eye = rig.to_root(np.zeros(3))
    hints = [(x, y, z) for x in (-1.0, -0.7, -0.4) for y in (-0.9, -0.5, -0.1) for z in (-0.4, 0.0, 0.4)]
    best = None
    for yaw, lean, tilt in itertools.product(range(0, 360, 10), (-15.0, -7.0, 0.0, 7.0), (-10.0, 0.0, 10.0)):
        x = rigfk.qrot(rigfk.qaxis(up, yaw), right)
        z = -up
        rot = zgrip2.q_from_cols(x, np.cross(z, x), z)
        rot = rigfk.qmul(rigfk.qaxis(np.cross(up, right), lean), rot)
        rot = rigfk.qmul(rigfk.qaxis(right, tilt), rot)
        pos = np.asarray(root_w, float) - rigfk.qrot(rot, wick)
        to_eye = (eye - pos) / np.linalg.norm(eye - pos)
        facing = float(rigfk.qrot(rot, np.array([0.0, FACE, 0.0])) @ to_eye)
        hinge_right = float(rig.dir_to_cam(rigfk.qrot(rot, np.array([1.0, 0.0, 0.0])))[0])
        if facing < 0.6 or hinge_right < 0.3:          # the thumb's face toward the eye, the lid opening to the right (the mockup)
            continue
        palm = style.palm_from_prop(pos, rot, grip)
        for hint in hints:
            hh = style.hand_from_palm("L", *palm, {**dict(h.curls), **cu}, dict(h.spreads), thumb_y=h.thumb_y, hint=hint)
            c = (style.cost("L", hh) + zgrip2.wrist_cost(style, hh) + zgrip2.arm_cost(hh) + 40.0 * max(0.0, 0.85 - facing))
            if best is None or c < best[0]:
                best = (c, hh, (yaw, lean, tilt, round(facing, 2)))
    _, hh, heading = best
    pose = style.tool_pose(hh, grip)
    shut = style.parts_root("zibbo", {}, pose, merge=True)
    opened = style.parts_root("zibbo", {"Lid.ry": open_}, pose, merge=True)
    hs, closed = hh, {}
    for d in (2, 3, 4, 5):
        got = None
        for k in np.arange(0.4, 1.81, 0.05):
            h2 = with_(hs, curls={d: tuple(v * k for v in cu[d])})
            V = probe.verts({"L": h2})
            if any(probe.worst(V, "L", d, p) < -probe.SQUASH or probe.at_ref(V, "L", d, p) < -0.0008 for p in (shut, opened)):
                break
            got = (k, probe.at_ref(V, "L", d, shut), h2)
        if got is not None:
            hs = got[2]
            closed[d] = (round(float(got[0]), 2), round(float(got[1]) * 1000, 1))
    pose = style.tool_pose(hs, grip)
    pt = style.parts_root("zibbo", {}, pose, merge=True)[0]
    thumb = None
    for xx, zz in itertools.product((-0.010, -0.005, 0.0, 0.005), (top + 0.004, top + 0.008, top + 0.012)):
        ht, rep = grasp.touch(probe, style, "L", hs, 1, style.tool_point(pose, np.array([xx, FACE * hy, zz])),
                              style.tool_dir(pose, np.array([0.0, FACE, 0.0])), pt)
        sc = (rep["pad skin to target mm"] + 10.0 * max(0.0, -rep["skin to part mm"] - 0.8) + 0.2 * max(0, rep["thumb"][1] - 35)
              + 0.2 * max(0, rep["thumb"][2] - 35))
        if thumb is None or sc < thumb[0]:
            thumb = (sc, ht, rep, (xx, zz))
    _, ht, rep, spot = thumb
    report = {"solve cost": round(cost, 1), "heading, lean, tilt, face to the eye": heading, "wrist": [round(float(v)) for v in style.wrist("L", ht)],
              "fingers (curl scale, glove gap mm)": closed, "thumb spot (x, z)": spot, "thumb": rep}
    return ht, grip, report
