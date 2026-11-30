"""Contact sheets of the authored clips, rendered with the game's hands mesh from the fitted game camera."""
import os


import build
import lab
import preview

TIMES = {"smoker_smoke_pinch": [0.0, 0.45, 0.95, 1.4, 1.8, 2.6, 3.05, 3.6, 4.85, 44.6, 45.4, 45.75, 46.05], "smoker_smoke_cupped": [0.0, 0.45, 0.95, 1.4, 1.8, 2.6, 3.05, 3.6, 4.85, 44.6, 45.4, 45.75, 46.05],
         "smoker_start": [0.4, 0.86, 1.0, 1.1, 1.2, 1.32, 1.47, 1.9, 2.6, 2.86, 3.05, 4.2],
         "smoker_start_b": [0.8, 1.02, 1.30, 1.40, 1.55, 1.70, 1.80, 2.3, 2.9, 3.2, 3.5, 4.5],
         "smoker_start_c": [0.8, 1.1, 1.36, 1.6, 2.0, 2.4, 2.7, 2.9, 3.2, 3.5, 3.9, 4.1],
         "smoker_start_zibbo": [1.0, 1.08, 1.16, 1.22, 1.36, 1.46, 1.6, 1.9, 2.6, 3.12, 3.28, 3.5],
         "smoker_start_surv": [1.05, 1.27, 1.39, 1.6, 2.2, 2.26, 2.6, 3.4, 3.7, 3.86, 4.2, 4.6],
         "smoker_start_match": [1.05, 1.48, 1.68, 1.86, 1.94, 2.1, 2.36, 2.48, 2.94, 3.5, 4.0, 4.42],
         "smoker_start_hunt": [1.05, 1.48, 1.68, 1.86, 1.94, 2.1, 2.36, 2.48, 2.94, 3.5, 4.0, 4.42],
         # filled in from the segment table: the middle of each segment's main pose
         "smoker_smoke_1": [],
         "smoker_flick": [0.0, 0.4, 0.62, 0.73, 0.80, 0.83, 0.93, 1.08, 1.5],
         "smoker_flick_b": [0.0, 0.5, 0.7, 0.86, 0.9, 1.0, 1.3, 1.6, 2.0],
         "smoker_flick_c": [0.0, 0.4, 0.68, 0.8, 0.87, 0.9, 1.0, 1.15, 1.5],
         "smoker_lower": [0.0, 0.15, 0.3, 0.45, 0.6, 0.6]}


def sheets(spt, bundle, rig, chans, built, out_dir, hands_folder="hands_bear_tactical_long", style=None, tools=None, art=None):
    """tools: {clip name: tool name} for the light-ups with an ignition tool other than the disposable lighter (drawn
    from tools/art's OBJs in `art`, posed by style.timelines[tool])."""
    os.makedirs(out_dir, exist_ok=True)
    first = next(iter(chans.values()))
    scene = lab.Scene(spt, bundle, rig, first, hands_folder)
    tools = tools or {}
    view = None
    if tools and art and style is not None:
        import toolview
        view = toolview.ToolView(art, style.G)
    palm_r = rig.find("Base HumanRPalm")
    for name, (values, _) in built.items():
        scene.chans = chans[name]
        idx = {(p, a): ix for p, a, ix in chans[name]}
        tool = tools.get(name)
        tl = style.timelines.get(tool) if (style is not None and tool) else None
        imgs = []
        for t in TIMES.get(name, []):
            f = min(int(round(t * build.RATE)), len(values) - 1)
            pose, verts, props = scene.evaluate(values[f])
            shown = [k for k, path in (("cigarette", build.FLAG_PATHS["cigarette"]), ("lighter", build.FLAG_PATHS["lighter"]))
                     if values[f, idx[(path, "active")][0]] > 0.5]
            cam_pos, cam_axes = preview.camera(pose, 0, rig.rest)
            flame = values[f, idx[(build.FLAG_PATHS["flame"], "active")][0]] > 0.5
            if view is not None and tool:
                items = scene.items(verts, props, show=[s for s in shown if s == "cigarette"])
                T, R, _ = pose.world(0, palm_r)
                items += view.items(tool, tl, t, props["lighter"], (T, R), "lighter" in shown, flame, style.up)
            else:
                items = scene.items(verts, props, show=shown + (["flame"] if flame else []))
            imgs.append(preview.render(items, cam_pos, cam_axes, label=f"{name} {t:.2f}s{'  FLAME' if flame else ''}"))
        if imgs:
            path = os.path.join(out_dir, f"{name}.png")
            lab.sheet(imgs, 3).save(path)
            print(f"  preview {path}")
