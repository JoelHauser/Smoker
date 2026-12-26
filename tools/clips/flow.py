"""Takes the robot out of built clips: arm first, wrist after it, fingers last (Joel, 2026-12-25: "everything just looks too robotic").

    python -I tools/clips/flow.py --spt H:/SPT4.1.X --bundle IN.bundle --out OUT.bundle [--only text] [--jobs 6] [--strength 1]

The clips are authored pose to pose, every joint starting and stopping on the same frame. This runs over the BUILT clips, last of all, and
leaves the poses, the times, the events and every contact as they are:
  - the palm's path loses its corners, hard starts and stops, and full stops on the way (a zero-phase smoothing);
  - its turn follows through a soft spring, so the wrist trails the arm a little and settles after it;
  - fingers with nothing in them trail the wrist, the outer joints and the little finger most, and give a little with the hand's own speeding up;
  - what the hand carries goes with it; the arms are solved again for the new palms (choreo.solve_arm's maths), so clip and game IK agree.
How much is a weight per hand and frame, 0 where something is touched: the hands (with what they carry and the pack or box in the left one) near
each other or near a loose prop, a thing changing hands, the lips, the flame at the tip, a strike, tap, throw or handoff, and the ends of the
clip and of its segments. There a frame comes out as it went in, bit for bit in the poses. It never rises or falls faster than RISE, FALL.
Run it once on a clip: a second run would soften it twice (author, then flow; .work holds the authored bundles). --strength 0 solves every arm
again and changes nothing else: what comes out must be what went in.
"""
import argparse
import multiprocessing as mp
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import preview  # noqa: E402
import proplayout  # noqa: E402
import rigfk  # noqa: E402
import timeline  # noqa: E402

H = 1.0 / build.RATE
W = {}
MOUTH = np.array([0.001, -0.058, 0.084])        # camera frame (style_classic.MOUTH)
NOZZLE = np.array([0.0056, 0.0, -0.0423])       # lighter frame (style_classic.NOZZLE)
SIGMA = 0.065                                   # s, the palm's path
WRIST = (18.0, 0.80)                            # the turn's spring: rad/s, damping (it trails 2 * damping / rad/s = 89 ms)
FINGER = {1: 22.0, 2: 17.0, 3: 14.0}            # by joint, knuckle to tip
FINGER_DAMP = 0.80
GIVE_WRIST, GIVE_FINGER = 0.6, 1.0              # deg per m/s2 of the hand's speeding up, at most 4 and 6 deg
RISE, FALL = 6.0, 3.0                           # 1/s: the weight's own fastest change, leaving a contact and coming to one
CLOSE, CLEAR = 0.040, 0.085                      # m between the points of the two hands: nothing changes under the one, all of it past the other
FOLD, FOLD_MORE, FOLD_TOP = 42.0, 4.0, 49.0     # deg: past FOLD the wrist bends at most FOLD_MORE over what the clip had, and not past FOLD_TOP for it
SNAP = 0.0024                                   # m: no fingertip further off the smooth path through its neighbours than this, or than it was
FREE_OF_TIME = {"SmokerTimeline", "SmokerSegment", "SmokerExhale", "SmokerDraw", "SmokerPuff", "SmokerBlow", "SmokerLips", "SmokerCigarSound"}
# (and SmokerPackSound 0 and 4: the pack or box coming out and going away, nothing touched)


def init(spt, strength=1.0):
    W["rest"], W["parent"] = rigfk.load_rig(spt)
    W["paths"] = rigfk.crc_paths(W["rest"], extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    W["strength"] = strength


# --- quaternions and points, a row per frame -----------------------------------------------------------------------------

def step(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


def unit(q):
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


def mul(a, b):
    ax, ay, az, aw = np.moveaxis(np.asarray(a), -1, 0)
    bx, by, bz, bw = np.moveaxis(np.asarray(b), -1, 0)
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], axis=-1)


def inv(q):
    return q * np.array([-1.0, -1.0, -1.0, 1.0])


def rot(q, v):
    u, w = q[..., :3], q[..., 3:]
    return 2 * (u * v).sum(-1, keepdims=True) * u + (w * w - (u * u).sum(-1, keepdims=True)) * v + 2 * w * np.cross(u, v)


def qlog(q):
    """Rotation vectors (rad) of unit quaternions, the short way."""
    q = np.where(q[..., 3:] < 0, -q, q)
    s = np.linalg.norm(q[..., :3], axis=-1, keepdims=True)
    return q[..., :3] * np.where(s > 1e-9, 2 * np.arctan2(s, q[..., 3:]) / np.maximum(s, 1e-12), 2.0)


def qexp(v):
    a = np.linalg.norm(v, axis=-1, keepdims=True)
    k = np.where(a > 1e-9, np.sin(a / 2) / np.maximum(a, 1e-12), 0.5)
    return np.concatenate([v * k, np.cos(a / 2)], axis=-1)


def between(a, b, u):
    """a at u = 0, b at u = 1, the short way; exactly a where u is 0."""
    u = np.broadcast_to(np.asarray(u, float), a.shape[:-1])[..., None]
    return np.where(u > 0, mul(qexp(qlog(mul(b, inv(a))) * u), a), a)


def lined(q):
    q = unit(q)
    flip = np.cumprod(np.r_[1.0, np.where((q[1:] * q[:-1]).sum(-1) < 0, -1.0, 1.0)])
    return q * flip[:, None]


def from_axes(x, hint):
    """choreo.frame_from by rows: local +X along x, +Y as near to hint as it goes."""
    x = unit(x)
    y = unit(hint - (hint * x).sum(-1, keepdims=True) * x)
    m = np.stack([x, y, np.cross(x, y)], axis=-1)
    return np.array([choreo.q_from_m(k) for k in m])


def smooth(x, sigma):
    r = int(np.ceil(3 * sigma / H))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) * H / sigma) ** 2)
    k /= k.sum()
    pad = np.concatenate([np.repeat(x[:1], r, 0), x, np.repeat(x[-1:], r, 0)])
    return np.stack([np.convolve(pad[:, j], k, "valid") for j in range(x.shape[1])], axis=1)


def springs(q, omega, damp, give, sub=6):
    """q (frames x joints x 4), each followed by its own damped spring (omega, damp: per joint); give (frames x joints x 3, rad): turned
    further, in q's own frame."""
    goal = mul(q, qexp(give))
    out, s, w = np.empty_like(q), q[0].copy(), np.zeros(q.shape[1:-1] + (3,))
    out[0] = s
    om, da, dt = np.asarray(omega)[:, None], np.asarray(damp)[:, None], H / sub
    for f in range(1, len(q)):
        turn = qlog(mul(goal[f], inv(goal[f - 1])))
        for i in range(1, sub + 1):
            e = qlog(mul(mul(qexp(turn * (i / sub)), goal[f - 1]), inv(s)))
            w = w + (om * om * e - 2 * da * om * w) * dt
            s = unit(mul(qexp(w * dt), s))
        out[f] = s
    return out


def ramped(w):
    """The weight with its changes no faster than RISE and FALL, never above w."""
    w = np.clip(w, 0, 1).copy()
    for i in range(1, len(w)):
        w[i] = min(w[i], w[i - 1] + RISE * H)
    for i in range(len(w) - 2, -1, -1):
        w[i] = min(w[i], w[i + 1] + FALL * H)
    return w


def eased(w):
    """ramped, and soft at both ends; still never above w, so 0 stays 0."""
    w = ramped(w)
    w = np.pad(np.minimum(step(w), 2 * w), 4, mode="edge")
    low = np.array([w[i - 2:i + 3].min() for i in range(2, len(w) - 2)])
    return np.convolve(low, np.array([1, 4, 6, 4, 1]) / 16, "valid")      # (of the lowest within its own width: no corner, and still not above w)


def pinned(n, at, flat):
    """0 within `flat` s of any of the times, 1 elsewhere."""
    w, t = np.ones(n), np.arange(n) * H
    for a in at:
        w[np.abs(t - a) <= flat + 1e-6] = 0
    return w


def gap(A, B):
    """Per frame, the nearest distance between two sets of points (frames x points x 3); points not there are nan."""
    if A.shape[1] == 0 or B.shape[1] == 0:
        return np.full(len(A), 9.0)
    d = np.linalg.norm(A[:, :, None] - B[:, None], axis=-1)
    return np.where(np.isnan(d), 9.0, d).min((1, 2))


def riders(T, Q, palms, reach, shown):
    """What carries a prop at each frame: "R", "L" or "-" (by the lips, in the air, not shown). It is a hand's when it is at the hand
    (reach: that hand's distance from it) and all but still in it; the fingers may roll it (under 18 cm/s, or 5 cm out, 3.6 rad/s)."""
    n = len(T)
    turn = lambda a, b: 0.05 * np.linalg.norm(qlog(mul(b, inv(a))), axis=1)
    who, best = np.full(n, "-"), np.full(n, 0.006)
    for s, (p, q) in palms.items():
        rp, rq = rot(inv(q), T - p), mul(inv(q), Q)
        apart = np.linalg.norm(np.diff(rp, axis=0), axis=1) + turn(rq[:-1], rq[1:])
        apart = np.minimum(np.r_[apart, 9.0], np.r_[9.0, apart]) + 1e-3 * reach[s]
        ok = shown & (reach[s] < 0.06) & (apart < best)
        who[ok], best[ok] = s, apart[ok]
    for i in range(1, n - 1):                   # (one odd frame between two alike)
        if who[i - 1] == who[i + 1] != who[i]:
            who[i] = who[i - 1]
    return who


class Clip:
    def __init__(self, tree):
        self.values, self.chans = cliplib.decode(tree)[1].copy(), cliplib.channels(tree, W["paths"])
        self.idx = {(p, a): ix for p, a, ix in self.chans}
        self.events = tree["m_Events"]
        self.n = len(self.values)
        self.cache = {}

    def world(self, path):
        """(positions, rotations, scales) of a bone, a row per frame, before any change."""
        if path not in self.cache:
            T, R, S = (np.tile(x, (self.n, 1)) for x in W["rest"][path])
            T, R, S = (self.values[:, self.idx[(path, a)]] if (path, a) in self.idx else x for a, x in ((1, T), (2, R), (3, S)))
            R = unit(R)
            if W["parent"][path] is not None:
                PT, PR, PS = self.world(W["parent"][path])
                T, R, S = PT + rot(PR, PS * T), mul(PR, R), PS * S
            self.cache[path] = (T, R, S)
        return self.cache[path]


def arm(side, shoulder, collar, P, Q, hint):
    """choreo.solve_arm by rows: the local turns of the upper arm, the forearm and the palm, and the elbow."""
    rest, find = W["rest"], lambda b: rigfk.find(W["rest"], f"Base Human{side}{b}")
    f1, f2, f3, palm = (find(b) for b in ("Forearm1", "Forearm2", "Forearm3", "Palm"))
    a, b = np.linalg.norm(rest[f1][0]), sum(np.linalg.norm(rest[x][0]) for x in (f2, f3, palm))
    to = P - shoulder
    far = np.linalg.norm(to, axis=1)
    d = np.minimum(far, (a + b) * 0.999)[:, None]
    along = to / far[:, None]
    perp = unit(hint - (hint * along).sum(1, keepdims=True) * along)
    cos_a = (a * a + d * d - b * b) / (2 * a * d)
    elbow = shoulder + along * a * cos_a + perp * a * np.sqrt(np.maximum(0.0, 1 - cos_a * cos_a))
    fore = unit(shoulder + along * d - elbow)
    upper = from_axes(shoulder - elbow, fore)
    fl = rot(inv(upper), fore)
    th = np.arctan2(-fl[:, 1], -fl[:, 0]) / 2
    f1_l = np.stack([0 * th, 0 * th, np.sin(th), np.cos(th)], axis=1)
    f3_w = mul(mul(mul(upper, f1_l), rest[f2][1][None]), rest[f3][1][None])
    return {find("Upperarm"): mul(inv(collar), upper), f1: f1_l, palm: mul(inv(f3_w), Q)}, elbow, far > a + b


def pack_points(c, palm, name):
    """The pack or box in the left hand (the timeline's pgrip), points 3 cm apart through it; nan while it isn't shown."""
    spec = next((e["data"] for e in c.events if e["functionName"] == "SmokerTimeline"), "")
    tl = timeline.parse(spec)
    if tl.pgrip is None:
        return np.zeros((c.n, 0, 3)), np.zeros(c.n, bool)
    cigar = "cigar" in name                     # (cigars.json's sizes: the widest box for its own clips, the middle one for the rest)
    x, y, z = (0.108 if "port" in name else 0.056, (0.0, 0.05), 0.0675) if cigar else (0.030, (0.0, 0.027), 0.047)
    grid = np.array([(i, j, k) for i in np.linspace(-x, x, 1 + round(x / 0.014) // 2 * 2 if cigar else 3) for j in np.linspace(*y, 3) for k in np.linspace(-z, z, 6 if cigar else 5)])
    there = np.array([tl.at("Pack", "vis", f * H, 0.0) > 0.5 for f in range(c.n)])
    pos, q = palm[0] + rot(palm[1], tl.pgrip[0][None]), mul(palm[1], unit(tl.pgrip[1])[None])
    pts = pos[:, None] + rot(q[:, None], grid[None])
    pts[~there] = np.nan
    return pts, there


def folds(elbow, P, Q, knuckle):
    """The wrist's fold as drawn (motion_check.py), deg; knuckle: in the palm's frame."""
    a, b = unit((P - elbow) * choreo.SQ), unit(rot(Q, knuckle) * choreo.SQ)
    return np.degrees(np.arccos(np.clip((a * b).sum(1), -1, 1)))


def snaps(P, Q, tips, eye):
    """How far the worst of the tips (frames x tips x 3, in the palm's frame) is, for the eye, off the cubic through the 2 + 2 frames round it (motion_check.py)."""
    p = (P[:, None] + rot(Q[:, None], tips)) * choreo.SQ - np.array([x[0] for x in eye])[:, None]
    p, e = np.einsum("fti,fij->ftj", p, np.array([x[1] for x in eye])), np.zeros((len(P), tips.shape[1]))
    e[2:-2] = np.linalg.norm(p[2:-2] - (-p[:-4] + 4 * p[1:-3] + 4 * p[3:-1] - p[4:]) / 6, axis=2)
    return e


def flow(args):
    name, tree = args
    c = Clip(tree)
    n, v, find, strength = c.n, c.values, lambda b: rigfk.find(W["rest"], b), W["strength"]
    if n < 12:
        return name, None, f"{name}: too short, as it was"
    src, cigar = v.copy(), "cigar" in name
    world = lambda b: c.world(find(b))
    # (the markers, which the game's arms reach for: the left palm as solve_arm leaves it is 1.7 mm off its own)
    palms = {s: (world(f"weapon_{s}_IK_marker")[0], lined(world(f"weapon_{s}_IK_marker")[1])) for s in "RL"}
    props = {k: (c.world(k)[0], lined(c.world(k)[1])) for k in (choreo.CIG_CARRIER, choreo.LIGHTER_CARRIER)}
    shown = {k: src[:, c.idx[(o, "active")][0]] > 0.5 for k, o in ((choreo.CIG_CARRIER, choreo.CIGARETTE), (choreo.LIGHTER_CARRIER, choreo.LIGHTER))}
    # --- the points of each hand, of what it carries, of the pack; and how near they come
    pts = {s: np.stack([world(f"Base Human{s}Digit{d}{j}")[0] for d in range(1, 6) for j in (1, 2, 3)] + [world(f"Base Human{s}Palm")[0]], axis=1) for s in "RL"}
    length = 0.124 if cigar else proplayout.TIP_Z
    cig = np.array([[choreo.cig_point(t, q, (0, 0, z)) for z in np.linspace(0, length, 5)] for t, q in zip(*props[choreo.CIG_CARRIER])])
    lit = props[choreo.LIGHTER_CARRIER]
    lighter = lit[0][:, None] + rot(lit[1][:, None], np.array([[0, 0, z] for z in (-0.04, -0.013, 0.013, 0.04)])[None])
    body = {choreo.CIG_CARRIER: cig, choreo.LIGHTER_CARRIER: lighter}
    pack, packed = pack_points(c, palms["L"], name)
    who = {k: riders(*props[k], palms, {s: np.minimum(gap(pts[s], body[k]), gap(pack, body[k]) if s == "L" else 9.0) for s in "RL"}, shown[k]) for k in props}
    lips_at = sorted((e["time"], e["intParameter"]) for e in c.events if e["functionName"] == "SmokerLips")
    for (a, on), b in zip(lips_at, [x[0] for x in lips_at[1:]] + [n * H]):         # between the lips it is in no hand
        if on:
            who[choreo.CIG_CARRIER][int(np.ceil(a / H - 1e-3)):int(np.ceil(b / H - 1e-3))] = "-"
    own = {}
    for s in "RL":
        sets = [pts[s]] + ([pack] if s == "L" else [])
        for k, p in body.items():
            sets.append(np.where(((who[k] == s) & shown[k])[:, None, None], p, np.nan))
        own[s] = np.concatenate(sets, axis=1)
    apart = gap(own["R"], own["L"])
    cT, cR, _ = world("Camera_animated")
    eye = [preview.camera_from(cT[f], cR[f]) for f in range(n)]
    lips = np.array([np.linalg.norm((cig[f, 0] * choreo.SQ - eye[f][0]) @ eye[f][1] - MOUTH) for f in range(n)])
    flame = src[:, c.idx[(choreo.FLAME, "active")][0]] > 0.5
    fire = np.where(flame & shown[choreo.CIG_CARRIER], np.linalg.norm(lit[0] + rot(lit[1], NOZZLE[None]) - cig[:, -1], axis=1), 9.0)
    times = [e["time"] for e in c.events if e["functionName"] not in FREE_OF_TIME and not (e["functionName"] == "SmokerPackSound" and e["intParameter"] in (0, 4))]
    ends = [0.0, (n - 1) * H] + [e["time"] + k * H for e in c.events if e["functionName"] == "SmokerSegment" for k in (0, 1)]
    weight, raw = {}, {}
    for s in "RL":
        why = {"ends": pinned(n, ends, 0.05), "event": pinned(n, times, 0.07), "hands": step((apart - CLOSE) / (CLEAR - CLOSE)),
               "flame": step((fire - 0.045) / 0.05)}
        for k in who:
            turns = [f * H for f in range(1, n) if who[k][f] != who[k][f - 1] and shown[k][f] and shown[k][f - 1] and s in (who[k][f], who[k][f - 1])]
            why["given " + k[-5:]] = pinned(n, turns, 0.10)
            loose = np.where(((who[k] != s) & shown[k])[:, None, None], body[k], np.nan)        # (in the lips, in the air, in the other hand)
            why["loose " + k[-5:]] = step((gap(own[s], loose) - CLOSE) / (CLEAR - CLOSE))
        mine = (who[choreo.CIG_CARRIER] == s) & shown[choreo.CIG_CARRIER]
        why["lips"] = np.where(mine, step((lips - 0.010) / 0.03), 1.0)
        raw[s] = np.minimum.reduce(list(why.values()))
        weight[s] = eased(raw[s]) * strength
        if "log" in W:                          # (.work/flow/gates.py: what holds a hand, and when)
            W["log"][s] = dict(w=weight[s], gates=why, speed=np.linalg.norm(np.gradient(palms[s][0], H, axis=0), axis=1))
    # --- the palms, and the fingers with nothing in them
    new = {}
    for s in "RL":
        (p, q), w = palms[s], weight[s]
        acc = smooth(np.gradient(np.gradient(p, H, axis=0), H, axis=0), 0.04)
        push = np.clip(rot(inv(q), acc)[:, 1], -8, 8)       # toward the back of the hand (+Y): the fingers stay behind, palmward (+Z)
        give = np.zeros((n, 1, 3))
        give[:, 0, 2] = np.radians(np.clip(GIVE_WRIST * push, -4, 4))
        soft, after = smooth(p, SIGMA), springs(q[:, None], [WRIST[0]], [WRIST[1]], give)[:, 0]
        elbow, knuckle = world(f"Base Human{s}Forearm1")[0], rot(inv(q), world(f"Base Human{s}Digit31")[0] - world(f"Base Human{s}Palm")[0])
        most = folds(elbow, p, q, knuckle)
        most = np.maximum.reduce([np.full(n, FOLD), most + 0.5, np.minimum(most + FOLD_MORE, FOLD_TOP)])
        at = np.array([(p[f] * choreo.SQ - eye[f][0]) @ eye[f][1] for f in range(n)])
        view = np.tan(np.radians(preview.FOV / 2)) * 1.6      # (the palm; its fingers may be in the view before it)
        seen = (at[:, 2] > 0.02) & (np.abs(at[:, 1]) < view * at[:, 2]) & (np.abs(at[:, 0]) < view * preview.ASPECT * at[:, 2])
        tips = rot(inv(q)[:, None], pts[s][:, 2:15:3] - pts[s][:, 15:])
        rough = np.maximum(SNAP, snaps(p, q, tips, eye) + 1e-4)
        for _ in range(20):                     # (less of it where trailing would fold the wrist too far, or catching up snap a finger)
            new[s] = (p + (soft - p) * w[:, None], between(q, after, w))
            over = seen & ((folds(elbow, *new[s], knuckle) > most) | (snaps(*new[s], tips, eye) > rough).any(1))
            if not over.any():
                break
            raw[s] = np.where(np.convolve(over, np.ones(5), "same") > 0, 0.75 * ramped(raw[s]), raw[s])
            w = eased(raw[s]) * strength
        weight[s] = w
        holds = packed.copy() if s == "L" else np.zeros(n, bool)
        for k in who:
            holds |= (who[k] == s) & shown[k]
        cigs = (who[choreo.CIG_CARRIER] == s) & shown[choreo.CIG_CARRIER]
        other = packed if s == "L" else np.zeros(n, bool)
        other = other | ((who[choreo.LIGHTER_CARRIER] == s) & shown[choreo.LIGHTER_CARRIER])
        joints, loose, omega, gives = [], [], [], []
        for d in range(1, 6):
            tips = pts[s][:, 3 * (d - 1):3 * d]
            tips = np.concatenate([tips, 2 * tips[:, 2:] - tips[:, 1:2]], axis=1)                # (past the last joint: the tip)
            off = np.where(cigs, step((gap(tips, cig) - 0.022) / 0.015), 1.0) if d > 3 else np.where(cigs, 0.0, 1.0)
            off = np.where(other, 0.0, off)
            u = w * eased(np.array([off[max(0, f - 3):f + 4].min() for f in range(n)]))          # (the grip opens and closes as authored)
            for j in (1, 2, 3):
                joints.append(find(f"Base Human{s}Digit{d}{j}"))
                loose.append(u)
                omega.append(FINGER[j] * (1.0 - 0.06 * (d - 2)))
                g = np.zeros((n, 3))
                g[:, 2] = np.radians(np.clip(GIVE_FINGER * push * (1.0 if j == 1 else 0.5), -6, 6)) * (0.4 if d == 1 else 1.0)
                gives.append(g)
        f0 = np.stack([lined(v[:, c.idx[(j, 2)]]) for j in joints], axis=1)
        f1 = springs(f0, omega, [FINGER_DAMP] * len(joints), np.stack(gives, axis=1))
        for i, j in enumerate(joints):
            v[:, c.idx[(j, 2)]] = np.where(loose[i][:, None] > 0, between(f0[:, i], f1[:, i], loose[i]), v[:, c.idx[(j, 2)]])
    # --- the arms again, and what goes with the hands
    wT, wR, _ = world("weapon")
    pT, pR, _ = c.world(choreo.PACK)
    over = 0
    for s in "RL":
        P, Q = new[s]
        go = np.nonzero(weight[s] > 0)[0] if strength else np.arange(n)
        shoulder, elbow0 = world(f"Base Human{s}Upperarm")[0], world(f"Base Human{s}Forearm1")[0]
        side = elbow0 - (shoulder + palms[s][0]) / 2
        side = side + (smooth(side, SIGMA) - side) * weight[s][:, None]
        turns, elbow, far = arm(s, shoulder[go], c.world(W["parent"][find(f"Base Human{s}Upperarm")])[1][go], P[go], Q[go], side[go])
        over += int(far.sum())
        for path, q in turns.items():
            v[np.ix_(go, c.idx[(path, 2)])] = q
        for m in ("Forearm2", "Forearm3"):
            path = find(f"Base Human{s}{m}")
            v[np.ix_(go, c.idx[(path, 2)])] = W["rest"][path][1]
        marker, goal = find(f"weapon_{s}_IK_marker"), find("Bend_Goal_Right" if s == "R" else "Bend_Goal_Left")
        v[np.ix_(go, c.idx[(marker, 1)])] = rot(inv(wR[go]), P[go] - wT[go])
        v[np.ix_(go, c.idx[(marker, 2)])] = mul(inv(wR[go]), Q[go])
        v[np.ix_(go, c.idx[(goal, 1)])] += rot(inv(wR[go]), elbow - elbow0[go])
        for k, (T, R) in props.items():
            on = go[who[k][go] == s]
            t = P[on] + rot(Q[on], rot(inv(palms[s][1][on]), T[on] - palms[s][0][on]))
            r = mul(Q[on], mul(inv(palms[s][1][on]), R[on]))
            v[np.ix_(on, c.idx[(k, 1)])] = rot(inv(pR[on]), t - pT[on])
            v[np.ix_(on, c.idx[(k, 2)])] = mul(inv(pR[on]), r)
    for path, a, ix in c.chans:                 # every turn the short way, from the sign the clip had
        if a == 2:
            q = lined(v[:, ix])
            v[:, ix] = q if q[0] @ src[0, ix] >= 0 else -q
    moved = {s: np.linalg.norm(new[s][0] - palms[s][0], axis=1).max() * 1000 for s in "RL"}
    turn = {s: np.degrees(np.linalg.norm(qlog(mul(new[s][1], inv(palms[s][1]))), axis=1)).max() for s in "RL"}
    marks = [0, n - 1] + [min(n - 1, int(round(e["time"] / H)) + k) for e in c.events if e["functionName"] == "SmokerSegment" for k in (0, 1)]
    return name, v, (f"{name}: free {100 * weight['R'].mean():.0f}/{100 * weight['L'].mean():.0f} %, palm moved up to {moved['R']:.0f}/{moved['L']:.0f} mm, "
                     f"turned {turn['R']:.0f}/{turn['L']:.0f} deg, overreach {over}, ends {off_by(v, src, c.chans, marks):.1e}, all {off_by(v, src, c.chans, range(n)):.1e}")


def off_by(a, b, chans, rows):
    """The largest difference of any curve over those frames; a turn and its negative are the same turn."""
    rows, worst = list(rows), 0.0
    for _, kind, ix in chans:
        x, y = a[np.ix_(rows, ix)], b[np.ix_(rows, ix)]
        d = np.abs(x - y).max(1)
        worst = max(worst, (np.minimum(d, np.abs(x + y).max(1)) if kind == 2 else d).max())
    return worst


def main():
    import UnityPy
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--bundle", "--out"):
        ap.add_argument(a, required=True)
    ap.add_argument("--only", default="")
    ap.add_argument("--jobs", type=int, default=6)
    ap.add_argument("--strength", type=float, default=1.0)
    args = ap.parse_args()
    env = UnityPy.load(args.bundle)
    init(args.spt)
    objs = {}
    for o in env.objects:
        if o.type.name == "AnimationClip":
            t = o.read_typetree()
            if t["m_Name"].startswith("smoker_") and args.only in t["m_Name"]:
                objs[t["m_Name"]] = (o, t)
    with mp.Pool(args.jobs, init, (args.spt, args.strength)) as pool:
        for name, values, report in pool.imap_unordered(flow, sorted(((k, t) for k, (o, t) in objs.items()), key=lambda kv: -kv[1]["m_MuscleClip"]["m_StopTime"])):
            print(report, flush=True)
            if values is not None:
                o, t = objs[name]
                cliplib.encode(t, values, stop=t["m_MuscleClip"]["m_StopTime"], stepped=[ix[0] for p, a, ix in cliplib.channels(t, W["paths"]) if a == "active"])
                o.save_typetree(t)
    with open(args.out, "wb") as fh:
        fh.write(env.file.save(packer="original"))


if __name__ == "__main__":
    main()
