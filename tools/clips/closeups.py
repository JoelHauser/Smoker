"""Close-up frames of a light-up: the game's glove, the tool (the game's model, posed by the clip's timeline), the match,
the cigarette and the flame (tools/clips/flame.py: the same flame FlameFx draws), rendered with raster.py from the game
camera (zoomed on the hands) and from beside, with every glove vertex the checker finds inside something drawn red.

Used by author.py --closeups DIR: a contact sheet per clip at the contact moments, and a GIF of every frame per view.
"""

import numpy as np

import build
import contact
import flame as flamefx
import preview
import raster
import rigfk


def hand_items(ck, verts, mark=None):
    tris = ck.tris
    cols = np.tile((0.16, 0.16, 0.17), (len(tris), 1)) if ck.hand is not None else ck.scene.hands.colors.copy()
    if ck.hand is not None:
        # skin and sleeve apart: the glove (finger/palm-weighted) dark, the rest a cloth grey-green
        fingers = np.array([l != "arm" for l in ck.labels])[tris].all(1)
        cols[~fingers] = (0.3, 0.33, 0.27)
    if mark is not None and mark.any():
        bad = mark[tris].any(1)
        cols[bad] = (0.95, 0.1, 0.1)
    return [{"v": verts, "t": tris, "color": cols, "n": contact.vertex_normals(verts, tris), "spec": 0.05}]


def cigarette_items(scene, verts, props, shown, golden=False):
    """golden: the golden cigarette's light-ups (*_goldencig): the paper (light parts) gold, the filter (orange) antique
    gold, a metal's highlight. A flat colour per part, not CigaretteArt's textures (tools/art/golden_render.py)."""
    out = []
    for it in scene.items(verts, props, show=["cigarette"] if shown else [])[1:]:
        v, t, c = it
        spec = 0.1
        if golden:
            c = np.asarray(c, float).copy()
            light = c.mean(axis=1) > 0.6
            c[light] = (0.98, 0.76, 0.33)
            c[~light] = (0.80, 0.57, 0.24)
            spec = 0.6
        out.append({"v": v, "t": t, "color": c, "spec": spec})
    return out


def penetrating(ck, r):
    """Glove vertices inside a tool part or behind the other hand's surface (for the red marks)."""
    V = r["verts"]
    mark = np.zeros(len(V), bool)
    for pv, pt in r["items"] + (r["match"] or []):
        lo, hi = pv.min(0), pv.max(0)
        sel = np.nonzero(contact.near(V, lo, hi, 0.001))[0]
        if len(sel):
            w = contact.winding(V[sel], pv, pt)
            mark[sel[w > 0.5]] = True
    return mark


class Shots:
    def __init__(self, ck, gt, rig, style):
        self.ck, self.gt, self.rig, self.style = ck, gt, rig, style

    def scene_items(self, clip, tool, values, f, tl, idx, flame_state=None, mark=True):
        r = self.ck.frame(clip, tool, values, f, tl, idx)
        t = r["t"]
        V = r["verts"]
        props = r["props"]
        shown = {k: values[f, idx[(path, "active")][0]] > 0.5 for k, path in build.FLAG_PATHS.items()}
        items = hand_items(self.ck, V, penetrating(self.ck, r) if mark else None)
        items += cigarette_items(self.ck.scene, V, props, shown["cigarette"], golden="goldencig" in clip)
        lights = []
        if shown["lighter"] and tool is not None:
            T, R, S = props["lighter"]
            m = preview.trs(T, R, S)
            state = {k: tl.at(*k.split("."), t) for k in ("Lid.ry", "Wheel.ry", "Cap.ry", "Tray.tx", "Slot.tx", "Slot.ty", "Slot.rz", "Flap.rx")}
            state["Slot.vis"] = tl.at("Slot", "vis", t, 1.0)
            for it in self.gt.posed(tool, state, gold=False):
                d = dict(it)
                d["v"] = it["v"] @ m[:3, :3].T + m[:3, 3]
                d["n"] = it["n"] @ m[:3, :3].T
                items.append(d)
            wick = {"zibbo": "ZibboWick", "surv": "SurvJet"}.get(tool)
            if wick and shown["flame"]:
                base = m[:3, :3] @ np.asarray(self.gt.G[wick]) + m[:3, 3]
                kind = "Petrol" if tool == "zibbo" else "Jet"
                lights.append((kind, base, t, tl_since(values, idx, f, "flame")))
        if r["match"] is not None:
            mT, mR = r["match_pose"]
            mm = preview.trs(mT, mR, np.ones(3))
            spent = tl.at("Match", "spent", t)
            for it in self.gt.match_items(tool == "hunt", spent):
                d = dict(it)
                d["v"] = it["v"] @ mm[:3, :3].T + mm[:3, 3]
                d["n"] = it["n"] @ mm[:3, :3].T
                items.append(d)
            if tl.at("Match", "lit", t) > 0.5:
                L = self.gt.G["HuntLength"] if tool == "hunt" else self.gt.G["MatchLength"]
                hl = self.gt.G["HuntCoatLength"] if tool == "hunt" else self.gt.G["MatchHeadLength"]
                head = mT + rigfk.qrot(mR, np.array([0, 0, L - hl * 0.5]))
                lit_at = first_time(tl, "Match", "lit", t)
                lights.append(("Storm" if tool == "hunt" else "Match", head, t, t - lit_at))
        return r, items, lights

    def with_flames(self, items, flames, eye):
        """The flames (kind, root, t, since) facing this eye, and their lights."""
        out, lights = list(items), []
        for kind, base, t, since in flames:
            fi, light = flamefx.items(kind, base, self.style.up, eye, t, since)
            out += fi
            if light is not None:
                lights.append(light)
        return out, lights

    def views(self, r, items, flames, label, size=(420, 330), focus=None):
        """The game camera zoomed on the hands, and a view from the left side."""
        pose = r["pose"]
        cam_pos, cam_axes = preview.camera(pose, 0, self.rig.rest)
        eye = cam_pos / preview.SQUASH
        target = focus if focus is not None else self.focus(r)
        it1, l1 = self.with_flames(items, flames, eye)
        imgs = [raster.render(it1, eye, raster.look(eye, target, up=self.rig.dir_to_root((0, 1, 0))), size=size, fov=26,
                              label=label + " game view", light_points=l1)]
        side = raster.look(eye, target, up=self.rig.dir_to_root((0, 1, 0)))
        # from in front of the player, a little below and to the left: back at the fingers and the tool's far side
        front = -side[:, 2] * 0.8 - side[:, 0] * 0.45 - side[:, 1] * 0.25
        e2 = target + front / np.linalg.norm(front) * 0.2
        it2, l2 = self.with_flames(items, flames, e2)
        imgs.append(raster.render(it2, e2, raster.look(e2, target, up=self.rig.dir_to_root((0, 1, 0))), size=size, fov=34,
                                  label=label + " from the front", light_points=l2))
        return imgs

    def true_view(self, r, items, flames, label, size=(480, 270)):
        """The frame as the player sees it: the game camera's own axes and field of view (preview.FOV, vertical), 16:9.
        The 'game view' above is zoomed (26 deg) and aimed at the hands, so hands look larger and nearer than in game."""
        cam_pos, cam_axes = preview.camera(r["pose"], 0, self.rig.rest)
        eye = cam_pos / preview.SQUASH
        axes = cam_axes / preview.SQUASH[:, None]           # directions out of the squashed frame
        u, _, vt = np.linalg.svd(axes)
        it, lp = self.with_flames(items, flames, eye)
        return raster.render(it, eye, u @ vt, size=size, fov=preview.FOV, label=label + " first person", light_points=lp)

    def focus(self, r):
        pts = [v.mean(0) for v, _ in r["items"]] + ([r["match_pose"][0]] if r["match"] is not None else [])
        tip = r["props"]["cigarette"][0]
        if not pts:
            return tip
        return (np.mean(pts, axis=0) * 0.6 + tip * 0.4)


def tl_since(values, idx, f, flag):
    """Seconds since a flag curve last switched on (the flame catching)."""
    col = idx[(build.FLAG_PATHS[flag], "active")][0]
    g = f
    while g > 0 and values[g - 1, col] > 0.5:
        g -= 1
    return (f - g) / build.RATE


def first_time(tl, part, ch, t):
    ks = sorted(tl.channels.get((part, ch), []))
    last = 0.0
    for kt, kv in ks:
        if kt <= t + 1e-9 and kv > 0.5:
            last = kt
    return last
