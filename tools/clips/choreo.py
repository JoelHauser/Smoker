"""Pose authoring for the Smoker first-person clips.

Everything is authored in terms a human can judge, then converted to the clip's curves:
- a hand = palm position + orientation in CAMERA space (x right, y up, z forward, metres, as seen in game),
  an elbow hint, and per-finger curls/spreads in degrees;
- the arm is solved with a two-bone IK (upper arm 29.65 cm, forearm 25.11 cm, elbow hinge = local Z);
- the IK markers are written to the solved palms and the bend goals to the elbow hints, so the game's own
  arm IK (weight 1 while smoking, measured) lands exactly where the clip's FK does;
- props are attached to a palm by a hand-local offset, or held in camera space (lips).

Rig facts used (checked on this rig): every bone points at its child along local -X; fingers curl
toward the palm about +Z (the Mercy finding, re-verified here); palm frame: fingers -X, palmar side -Y.
"""
import math

import numpy as np

import preview
import rigfk

SQ = preview.SQUASH
CIG_ANCHOR = preview.CIG_ANCHOR


def cig_point(pos, rot, p):
    """Root-frame position of cigarette-local point p for a cigarette carrier at (pos, rot), drawn true length."""
    return np.asarray(pos, float) + rigfk.qrot(rot, preview.cig_local(rot, p))


def q_from_m(m):
    t = np.trace(m)
    if t > 0:
        s = math.sqrt(t + 1) * 2
        return rigfk.qnorm(np.array([(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]))
    i = int(np.argmax(np.diag(m)))
    j, k = (i + 1) % 3, (i + 2) % 3
    s = math.sqrt(1 + m[i, i] - m[j, j] - m[k, k]) * 2
    q = np.zeros(4)
    q[i] = 0.25 * s
    q[j] = (m[j, i] + m[i, j]) / s
    q[k] = (m[k, i] + m[i, k]) / s
    q[3] = (m[k, j] - m[j, k]) / s
    return rigfk.qnorm(q)


def qinv(q):
    return np.array([-q[0], -q[1], -q[2], q[3]])


def slerp(a, b, u):
    d = np.dot(a, b)
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        return rigfk.qnorm(a + (b - a) * u)
    th = math.acos(d)
    return (math.sin((1 - u) * th) * a + math.sin(u * th) * b) / math.sin(th)


def frame_from(x_axis, y_hint):
    """Rotation whose local +X = x_axis and local +Y as close as possible to y_hint."""
    x = x_axis / np.linalg.norm(x_axis)
    y = y_hint - np.dot(y_hint, x) * x
    if np.linalg.norm(y) < 1e-6:
        y = np.cross(x, [0.0, 0.0, 1.0]) if abs(x[2]) < 0.9 else np.cross(x, [1.0, 0.0, 0.0])
    y /= np.linalg.norm(y)
    z = np.cross(x, y)
    return q_from_m(np.stack([x, y, z], axis=1))


def z_angle(q):
    return math.degrees(2 * math.atan2(q[2], q[3]))


class Rig:
    """The prefab rig with a fixed body (collarbones, weapon, pack bones, Camera_animated from a reference clip frame)."""

    def __init__(self, rest, parent, ref_pose, ref_frame):
        self.rest, self.parent = rest, parent
        self.find = lambda n: rigfk.find(rest, n)
        self.ref = ref_pose
        self.f0 = ref_frame
        cam = self.find("Camera_animated")
        self.cam_local = ref_pose.local(ref_frame, cam)
        T, R, _ = ref_pose.world(ref_frame, cam)
        self.cam_pos, self.cam_axes = preview.camera_from(T, R)
        self.world0 = {}

    def fixed_world(self, path):
        """World pose of a bone that this authoring keeps at the reference frame (body, weapon, pack)."""
        if path not in self.world0:
            self.world0[path] = self.ref.world(self.f0, path)
        return self.world0[path]

    # camera space <-> unsquashed root space
    def to_root(self, p_cam):
        return (self.cam_pos + self.cam_axes @ np.asarray(p_cam, float)) / SQ

    def dir_to_root(self, d_cam):
        d = (self.cam_axes @ np.asarray(d_cam, float)) / SQ
        return d / np.linalg.norm(d)

    def to_cam(self, p_root):
        return self.cam_axes.T @ (np.asarray(p_root) * SQ - self.cam_pos)

    def dir_to_cam(self, d_root):
        d = self.cam_axes.T @ (np.asarray(d_root) * SQ)
        return d / np.linalg.norm(d)


def palm_rotation(rig, fingers_cam, palmar_cam):
    """Palm world rotation (root frame) with fingers (-X) along fingers_cam and the palmar side (-Y) toward palmar_cam."""
    return frame_from(-rig.dir_to_root(fingers_cam), -rig.dir_to_root(palmar_cam))


def solve_arm(rig, side, palm_pos, palm_rot, hint_dir_cam):
    """Two-bone IK. Returns local rotations for Upperarm, Forearm1, Palm (Forearm2/3 keep rest), the elbow
    position, and wrist angles (flex, deviation, twist in degrees relative to the forearm) for sanity."""
    s = f"Base Human{side}"
    up, f1, f2, f3, palm = (rig.find(s + n) for n in ("Upperarm", "Forearm1", "Forearm2", "Forearm3", "Palm"))
    cT, cR, cS = rig.fixed_world(rig.parent[up])
    uT = cT + rigfk.qrot(cR, rig.rest[up][0])
    a = np.linalg.norm(rig.rest[f1][0])
    b = sum(np.linalg.norm(rig.rest[x][0]) for x in (f2, f3, palm))
    to = palm_pos - uT
    d = min(np.linalg.norm(to), (a + b) * 0.999)
    dirn = to / np.linalg.norm(to)
    hint = rig.dir_to_root(hint_dir_cam)
    perp = hint - np.dot(hint, dirn) * dirn
    perp /= np.linalg.norm(perp)
    cos_a = (a * a + d * d - b * b) / (2 * a * d)
    elbow = uT + dirn * a * cos_a + perp * a * math.sqrt(max(0.0, 1 - cos_a * cos_a))
    wrist = uT + dirn * d
    x_up = -(elbow - uT) / np.linalg.norm(elbow - uT)
    fore = (wrist - elbow) / np.linalg.norm(wrist - elbow)
    upper_w = frame_from(x_up, fore)
    fl = rigfk.qrot(qinv(upper_w), fore)
    theta = math.atan2(-fl[1], -fl[0])
    upper_local = rigfk.qmul(qinv(cR), upper_w)
    f1_local = rigfk.qaxis((0, 0, 1), math.degrees(theta))
    f1_w = rigfk.qmul(upper_w, f1_local)
    f2_w = rigfk.qmul(f1_w, rig.rest[f2][1])
    f3_w = rigfk.qmul(f2_w, rig.rest[f3][1])
    palm_local = rigfk.qmul(qinv(f3_w), palm_rot)
    # wrist angles relative to the rig's neutral wrist (the palm's rest rotation, which carries ~93 deg of roll)
    m = preview.q2m(rigfk.qmul(qinv(rig.rest[palm][1]), palm_local))
    fwd = m @ np.array([-1.0, 0, 0])
    flex = math.degrees(math.atan2(-fwd[1], -fwd[0]))
    dev = math.degrees(math.atan2(fwd[2], -fwd[0]))
    twist = math.degrees(math.atan2((m @ np.array([0, 0, 1.0]))[1], (m @ np.array([0, 0, 1.0]))[2]))
    return {up: upper_local, f1: f1_local, palm: palm_local}, elbow, (flex, dev, twist), np.linalg.norm(to) > a + b


# --- fingers -------------------------------------------------------------------------------------------

FINGERS = {1: "thumb", 2: "index", 3: "middle", 4: "ring", 5: "little"}


def finger_rotations(rig, side, curls, spreads=None, thumb_y=0.0):
    """curls: {digit: (mcp, pip, dip)} absolute curl in degrees about +Z (0 = straight); spreads: {digit: deg about Y}
    added at the base joint. The rest pose's roll/arch is kept; only its curl is replaced."""
    out = {}
    spreads = spreads or {}
    for dgt, joints in curls.items():
        for j, curl in enumerate(joints, start=1):
            p = rig.find(f"Base Human{side}Digit{dgt}{j}")
            rq = rig.rest[p][1]
            q = rigfk.qmul(rq, rigfk.qaxis((0, 0, 1), curl - z_angle(rq)))
            if j == 1:
                spread = spreads.get(dgt, 0.0) + (thumb_y if dgt == 1 else 0.0)
                if spread:
                    q = rigfk.qmul(rigfk.qaxis((0, 1, 0), spread), q)
            out[p] = q
    return out


def rest_curls(rig, side):
    return {d: tuple(round(z_angle(rig.rest[rig.find(f"Base Human{side}Digit{d}{j}")][1]), 1) for j in (1, 2, 3)) for d in range(1, 6)}


# --- whole-frame specs -> clip values -----------------------------------------------------------------

PACK = "Weapon_root/Weapon_root_anim/weapon/pack_CAT/pack_root"
CIG_CARRIER = PACK + "/pack_cover001"
LIGHTER_CARRIER = PACK + "/pack_cover00"
CIGARETTE = CIG_CARRIER + "/SmokerCigarette"
LIGHTER = LIGHTER_CARRIER + "/SmokerLighter"
FLAME = LIGHTER + "/Flame"
EMBER = CIGARETTE + "/Ember"


class Hand:
    def __init__(self, pos, fingers, palmar, hint, curls, spreads=None, thumb_y=0.0):
        self.pos = np.asarray(pos, float)
        self.fingers = np.asarray(fingers, float)
        self.palmar = np.asarray(palmar, float)
        self.hint = np.asarray(hint, float)
        self.curls = curls
        self.spreads = spreads or {}
        self.thumb_y = thumb_y


def write_frame(rig, idx, row, hands, props, flags):
    """hands: {'R': Hand, 'L': Hand}; props: {'cigarette': (pos_root, rot_root), 'lighter': ...};
    flags: {path: bool} for GameObject active curves. Writes every channel of one clip frame."""
    find = rig.find
    report = {}
    weapon = find("weapon")
    wT, wR, _ = rig.fixed_world(weapon)
    for side, h in hands.items():
        palm_pos = rig.to_root(h.pos)
        palm_rot = palm_rotation(rig, h.fingers, h.palmar)
        locs, elbow, wrist, overreach = solve_arm(rig, side, palm_pos, palm_rot, h.hint)
        for p, q in locs.items():
            row[idx[(p, 2)]] = q
        for n in ("Forearm2", "Forearm3"):  # the solver assumes rest twist bones; the game's TwistRelax redistributes
            p = find(f"Base Human{side}{n}")
            row[idx[(p, 2)]] = rig.rest[p][1]
        for p, q in finger_rotations(rig, side, h.curls, h.spreads, h.thumb_y).items():
            row[idx[(p, 2)]] = q
        marker = find(f"weapon_{side}_IK_marker")
        row[idx[(marker, 1)]] = rigfk.qrot(qinv(wR), palm_pos - wT)
        row[idx[(marker, 2)]] = rigfk.qmul(qinv(wR), palm_rot)
        goal = find("Bend_Goal_Right" if side == "R" else "Bend_Goal_Left")
        row[idx[(goal, 1)]] = rigfk.qrot(qinv(wR), elbow + rig.dir_to_root(h.hint) * 0.25 - wT)
        report[side] = {"wrist": wrist, "overreach": overreach, "palm_root": (palm_pos, palm_rot)}
    pr = PACK
    pT, pR, _ = rig.fixed_world(pr)
    for name, carrier in (("cigarette", CIG_CARRIER), ("lighter", LIGHTER_CARRIER)):
        if name in props:
            pos, rot = props[name]
            row[idx[(carrier, 1)]] = rigfk.qrot(qinv(pR), pos - pT)
            row[idx[(carrier, 2)]] = rigfk.qmul(qinv(pR), rot)
            row[idx[(carrier, 3)]] = np.ones(3)
    for path, on in flags.items():
        row[idx[(path, "active")][0]] = 1.0 if on else 0.0
    return report


def attach(rig, palm_pos, palm_rot, offset_pos, offset_rot):
    """Prop pose for a hand-local offset."""
    return palm_pos + rigfk.qrot(palm_rot, offset_pos), rigfk.qmul(palm_rot, offset_rot)


def relative(palm_pos, palm_rot, pos, rot):
    """Hand-local offset of a prop pose."""
    return rigfk.qrot(qinv(palm_rot), pos - palm_pos), rigfk.qmul(qinv(palm_rot), rot)
