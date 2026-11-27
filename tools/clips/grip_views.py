"""Before/after views of the grips (Joel's 2026-11-27 brief: "previews from the actual FPS camera plus diagnostic side
views; neutral lighting for contact inspection"). For each grip moment: the game's FP camera (preview.render, the fitted
camera, FOV 65) and a close side camera looking at the cigarette's held part from the right, 24 cm away and a little above, 30 deg FOV.

    python -I tools/clips/grip_views.py --spt H:/SPT4.1.X --bundle unity/Build/smoker.bundle --out DIR [--label before]
    author.py ... --views DIR        (the clips just built)

Moments come from the clips' own SmokerSegment tables (the event string), so the installed bundle can be shown as it is.
"""
import argparse
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build      # noqa: E402
import lab        # noqa: E402
import preview    # noqa: E402

# (clip, segment name, seconds into it, what the frame shows)
MOMENTS = [
    ("smoker_smoke_1", "classic", 0.2, "V rest"), ("smoker_smoke_1", "classic", 1.6, "V at the lips"),
    ("smoker_smoke_1", "inspect", 2.1, "V inspect"),
    ("smoker_smoke_pinch", "grip_in", 0.95, "V->pinch transfer"), ("smoker_smoke_pinch", "classic", 0.2, "pinch rest"),
    ("smoker_smoke_pinch", "classic", 1.7, "pinch at the lips"),
    ("smoker_smoke_cupped", "grip_in", 0.95, "V->cupped transfer"), ("smoker_smoke_cupped", "classic", 0.2, "cupped rest"),
    ("smoker_smoke_cupped", "classic", 1.7, "cupped at the lips"),
]


def segments(events):
    for e in events:
        name = e[1] if isinstance(e, tuple) else e["functionName"]
        data = (e[2] if len(e) > 2 else "") if isinstance(e, tuple) else e["data"]
        if name == "SmokerSegment" and data:
            return {n: (float(a), float(b)) for n, _, a, b in (x.split(":") for x in data.split("|"))}
    return {}


def side_camera(props):
    """Looks at the cigarette's grip area (3 cm from the filter end) from the camera's right, 24 cm off."""
    T, R, _ = props["cigarette"]
    M = preview.q2m(R)
    target = T * preview.SQUASH + (M @ np.array([0.0, 0.0, 0.03])) * preview.SQUASH
    up = np.array([0.0, 1.0, 0.0])
    side = np.cross(M[:, 2], up)
    side = side / max(np.linalg.norm(side), 1e-6)
    pos = target + side * 0.24 + up * 0.04
    fwd = (target - pos) / np.linalg.norm(target - pos)
    right = np.cross(up, fwd)
    right /= np.linalg.norm(right)
    up2 = np.cross(fwd, right)
    return pos, np.stack([right, up2, fwd], axis=1)


def render(spt, bundle, rig, chans, clips, out_dir, label):
    """clips: {name: (values, events)}."""
    os.makedirs(out_dir, exist_ok=True)
    scene = None
    imgs = []
    for clip, seg, dt, what in MOMENTS:
        if clip not in clips:
            continue
        values, events = clips[clip]
        segs = segments(events)
        if seg not in segs:
            continue
        t = segs[seg][0] + dt
        f = min(int(round(t * build.RATE)), len(values) - 1)
        if scene is None:
            scene = lab.Scene(spt, bundle, rig, chans[clip])
        scene.chans = chans[clip]
        pose, verts, props = scene.evaluate(values[f])
        items = scene.items(verts, props, show=["cigarette"])
        cam_pos, cam_axes = preview.camera(pose, 0, rig.rest)
        imgs.append(preview.render(items, cam_pos, cam_axes, size=(688, 288), label=f"{label} {what} ({clip} {t:.2f}s) FP"))
        sp, sa = side_camera(props)
        imgs.append(preview.render(items, sp, sa, size=(432, 288), label=f"{label} {what} side", fov=30.0, squash=np.ones(3)))
    if imgs:
        path = os.path.join(out_dir, f"grips_{label}.png")
        lab.sheet(imgs, 2).save(path)
        print(f"  grip views {path}", flush=True)
        return path


def main():
    import UnityPy
    import choreo
    import cliplib
    import rigfk
    from author import BASE
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--bundle", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--label", default="before")
    args = ap.parse_args()
    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(args.bundle)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    chans, clips = {}, {}
    for name in {m[0] for m in MOMENTS}:
        t = objs[name].read_typetree()
        chans[name] = cliplib.channels(t, paths)
        clips[name] = (cliplib.decode(t)[1], t["m_Events"])
    ref = rigfk.Pose(rest, parent, chans["smoker_smoke_1"], clips["smoker_smoke_1"][0].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    render(args.spt, BASE, rig, chans, clips, args.out, args.label)


if __name__ == "__main__":
    main()
