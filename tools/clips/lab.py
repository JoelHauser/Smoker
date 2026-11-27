"""Scene evaluation for authored frames: skinned glove mesh, props, contact/penetration metrics, renders."""

import numpy as np
from PIL import Image

import choreo
import preview
import rigfk

CIG_RADIUS = 0.0039
CIG_LENGTH = 0.0841
TIP_Z = 0.0825  # ash/ember start: the lit end


def upright(a, b):
    """Rotation matrix turning unit direction a onto b."""
    a = a / np.linalg.norm(a)
    b = np.asarray(b, float) / np.linalg.norm(b)
    v, c = np.cross(a, b), float(np.dot(a, b))
    if np.linalg.norm(v) < 1e-9:
        return np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k * (1 / (1 + c))


class Scene:
    def __init__(self, spt, bundle, rig, chans, hands_folder="hands_bear_tactical_long"):
        self.rig, self.chans = rig, chans
        self.hands = preview.load_hands(spt, hands_folder)
        self.parts = preview.load_props(spt, bundle)
        lighter = [v for o, n, v, t, c in self.parts if o == "lighter"]
        self.lighter_min = lighter[0].min(0) if lighter else None
        self.lighter_max = lighter[0].max(0) if lighter else None
        # dominant bone per vertex -> finger label
        dom = self.hands.bones[np.arange(len(self.hands.verts)), np.argmax(self.hands.weights, axis=1)]
        names = np.array(self.hands.bone_names)[dom]
        self.label = np.array([self._label(n) for n in names])

    @staticmethod
    def _label(n):
        for side in "LR":
            if f"Human{side}Digit" in n:
                return f"{side}{choreo.FINGERS[int(n[-2])]}{n[-1]}"
            if f"Human{side}Palm" in n:
                return f"{side}palm"
        return "arm"

    def evaluate(self, row, flags_active=None):
        values = row[None, :].copy()
        pose = rigfk.Pose(self.rig.rest, self.rig.parent, self.chans, values)
        preview.twist_relax(pose, 0, self.rig.rest)
        mats = preview.bone_mats(pose, 0, self.rig.rest, None)
        verts = preview.skin(self.hands, mats)
        props = {}
        for name, carrier in (("cigarette", choreo.CIG_CARRIER), ("lighter", choreo.LIGHTER_CARRIER)):
            props[name] = pose.world(0, carrier)
        return pose, verts, props

    # --- metrics ------------------------------------------------------------------------------------
    def cigarette_contacts(self, verts, cig, length=CIG_LENGTH):
        T, R, _ = cig
        local = preview.cig_unlocal(R, (verts - T) @ preview.q2m(R))
        r = np.hypot(local[:, 0], local[:, 1])
        along = (local[:, 2] > -0.002) & (local[:, 2] < length)
        gap = np.where(along, r - CIG_RADIUS, np.inf)
        out = {}
        for lab in np.unique(self.label):
            m = self.label == lab
            if m.any() and np.isfinite(gap[m]).any():
                out[lab] = float(gap[m].min())
        return out, local

    def lighter_contacts(self, verts, lighter):
        T, R, _ = lighter
        local = (verts - T) @ preview.q2m(R)
        lo, hi = self.lighter_min, self.lighter_max
        # signed distance to the box (negative inside)
        q = np.abs(local - (lo + hi) / 2) - (hi - lo) / 2
        outside = np.linalg.norm(np.maximum(q, 0), axis=1)
        inside = np.minimum(np.max(q, axis=1), 0)
        sd = outside + inside
        out = {}
        for lab in np.unique(self.label):
            m = self.label == lab
            if m.any():
                out[lab] = float(sd[m].min())
        return out, local

    # --- renders ------------------------------------------------------------------------------------
    def items(self, verts, props, show=("cigarette", "lighter"), cig_length=None):
        items = [(verts, self.hands.tris, self.hands.colors)]
        for owner, name, v, tri, color in self.parts:
            if owner not in show:
                continue
            T, R, S = props["lighter" if owner == "flame" else owner]
            m = preview.trs(T, R, S)
            if owner == "cigarette":
                v = preview.cig_local(R, v)
            w = (m[:3, :3] @ v.T).T + m[:3, 3]
            if owner == "flame" and preview.FLAME_BASE is not None:
                # the game keeps the flame upright (SmokeEvents): turn it about its root onto the body's up
                base = m[:3, :3] @ preview.FLAME_BASE + m[:3, 3]
                w = (upright(-(m[:3, :3] @ np.array([0, 0, 1.0])), self.rig.dir_to_root((0, 1, 0))) @ (w - base).T).T + base
            items.append((w, tri, np.tile(color, (len(tri), 1))))
        return items

    def game_view(self, items, label=""):
        return preview.render(items, self.rig.cam_pos, self.rig.cam_axes, label=label)

    def closeup(self, items, target, from_dir, dist=0.28, up=(0, 1, 0), label="", size=(520, 432)):
        """Camera at target - from_dir*dist (unsquashed root frame), looking at target."""
        f = np.asarray(from_dir, float)
        f /= np.linalg.norm(f)
        u = np.asarray(up, float)
        x = np.cross(u, f)
        x /= np.linalg.norm(x)
        y = np.cross(f, x)
        eye = np.asarray(target) - f * dist
        return preview.render(items, eye, np.stack([x, y, f], axis=1), size=size, label=label, fov=40, squash=np.ones(3))


def sheet(images, cols):
    W = max(i.size[0] for i in images)
    H = max(i.size[1] for i in images)
    rows = (len(images) + cols - 1) // cols
    out = Image.new("RGB", (W * cols, H * rows), (30, 30, 30))
    for k, im in enumerate(images):
        out.paste(im, ((k % cols) * W, (k // cols) * H))
    return out
