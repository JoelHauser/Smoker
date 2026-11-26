"""author.py --contact / --closeups: the tool clips checked every frame on several of the game's hands meshes, and shown.

--contact   contact.py's clipping checks, every frame, on the default hands (tactical long sleeves), the three
            thickest (handset.FIT[:3]) and the thinnest (handset.THIN); and on the thinnest, how far the thumb's skin
            is off the tool where the clip says it touches (style.contact_times): the gap a bare hand leaves where a
            thick glove touches
--closeups  a contact sheet per clip at its contact moments (style.moments: game view and from in front, glove
            vertices inside something in red) and a GIF of the whole light-up from the game camera at 15 fps
"""
import os

import numpy as np

import build
import closeups
import contact
import grasp
import handset
import lab
import raster


def run(spt, bundle, rig, style, chans, built, tools, only, contact=True, closeups=None, full=False):
    """full: every other frame on the default, three thickest and the thinnest meshes; else every third frame on the
    default, the thickest and the thinnest (the quick pass between fixes)."""
    hands = {"default": handset.load(spt, [handset.DEFAULT])[0]}
    for rel in handset.FIT[:3 if full else 1]:
        hands[rel.split("/")[0]] = handset.load(spt, [rel])[0]
    thin = handset.load(spt, handset.THIN)[0]
    hands["thinnest " + thin.name] = thin
    for clip in only:
        tool = tools[clip]
        tkey = clip if clip in style.timelines else tool       # golden light-ups: their own shifted timeline
        values = built[clip][0]
        tl = style.timelines[tkey]
        scene = lab.Scene(spt, bundle, rig, chans[clip])
        if closeups:
            os.makedirs(closeups, exist_ok=True)
            ck = contact_mod.Checker(scene, rig, style, style.gt, hands["default"])
            shots = closeups_mod.Shots(ck, style.gt, rig, style)
            idx = {(p, a): ix for p, a, ix in chans[clip]}
            imgs, fp = [], []
            for t in style.moments.get(tkey, []):
                f = min(int(round(t * build.RATE)), len(values) - 1)
                r, items, flames = shots.scene_items(clip, tool, values, f, tl, idx)
                imgs += shots.views(r, items, flames, f"{clip} {t:.2f}s")
                fp.append(shots.true_view(r, items, flames, f"{clip} {t:.2f}s"))
            if imgs:
                path = os.path.join(closeups, f"{clip}_moments.png")
                raster.sheet(imgs, 4).save(path)
                raster.sheet(fp, 4).save(os.path.join(closeups, f"{clip}_firstperson.png"))
                print(f"  closeups {path}", flush=True)
            frames, fpf = [], []
            for f in range(0, len(values), 2):
                if f % 20 == 0:
                    print(f"    gif {clip} frame {f}/{len(values)}", flush=True)
                r, items, flames = shots.scene_items(clip, tool, values, f, tl, idx, mark=False)
                frames.append(shots.views(r, items, flames, f"{clip} {f / build.RATE:.2f}s", size=(400, 300))[0])
                fpf.append(shots.true_view(r, items, flames, f"{clip} {f / build.RATE:.2f}s", size=(480, 270)))
            path = os.path.join(closeups, f"{clip}.gif")
            raster.gif(frames, path, fps=15)
            raster.gif(fpf, os.path.join(closeups, f"{clip}_firstperson.gif"), fps=15)
            print(f"  gif {path} ({len(frames)} frames, 15 fps)")
        if contact:
            for label, hm in hands.items():
                ck = contact_mod.Checker(scene, rig, style, style.gt, hm)
                print(f"  [{label}]", flush=True)
                contact_mod.run(ck, clip, tool, values, chans[clip], tl, every=2 if full else 3)
            hold_compare(scene, rig, style, clip, tool, values, chans[clip], tl, hands["default"])
            gaps(scene, rig, style, clip, tool, values, chans[clip], tl, thin, hands["default"])

def hold_compare(scene, rig, style, clip, tool, values, chans, tl, hm, t=2.0):
    """The left fingers on the tool at one held instant, measured on the built clip (as --contact sees it) and on the
    clip's own Track hand skinned by the fitter's probe: when the two disagree, the clip doesn't play the fitted hand."""
    idx = {(p, a): ix for p, a, ix in chans}
    ck = contact_mod.Checker(scene, rig, style, style.gt, hm)
    f = min(int(round(t * build.RATE)), len(values) - 1)
    r = ck.frame(clip, tool, values, f, tl, idx)
    if not r["items"]:
        return
    hL = style.tracks[tool][1].at(r["t"])
    pr = style.probe
    Vp = pr.verts({"L": hL})[pr.ref]
    parts_p = style.parts_root(tool, {k: tl.at(*k.split("."), r["t"]) for k in ("Lid.ry", "Wheel.ry", "Cap.ry", "Tray.tx", "Slot.tx", "Slot.ty", "Slot.rz", "Flap.rx")},
                               style.tool_pose(hL, style.tool_grips.get(clip, style.tool_grips[tool])), merge=True)[0]
    out = {}
    for d, nm in ((1, "thumb"), (2, "index"), (3, "middle"), (4, "ring"), (5, "little")):
        m = np.array([l.startswith("L" + nm) for l in hm.labels])
        clip_mm = min(grasp.Probe.signed(r["verts"][m], p) for p in r["items"]) * 1000
        probe_mm = grasp.Probe.signed(Vp[pr.mask(pr.ref, "L", d)], parts_p) * 1000
        out[nm] = (round(clip_mm, 1), round(probe_mm, 1))
    # where the tool sits: the clip's tool centre vs the fitter's
    c_clip = np.mean(np.vstack([v for v, _ in r["items"]]), axis=0)
    c_fit = np.mean(parts_p[0], axis=0)
    print(f"   hold at {r['t']:.2f}s, left fingers to the tool (clip mm, probe mm): {out}; tool centre clip vs fit "
          f"{np.round(c_clip * 100, 2)} / {np.round(c_fit * 100, 2)} cm", flush=True)


def gaps(scene, rig, style, clip, tool, values, chans, tl, thin, thick):
    """Where the thumb is meant to touch (style.contact_times): the thumb's skin to the tool, thinnest and default."""
    times = style.contact_times.get(clip, style.contact_times.get(tool, []))
    if not times:
        return
    idx = {(p, a): ix for p, a, ix in chans}
    out = {}
    for label, hm in (("thinnest", thin), ("default", thick)):
        ck = contact_mod.Checker(scene, rig, style, style.gt, hm)
        g = []
        for t in times:
            f = min(int(round(t * build.RATE)), len(values) - 1)
            r = ck.frame(clip, tool, values, f, tl, idx)
            m = np.isin(hm.labels, ["Lthumb2", "Lthumb3"])
            V = r["verts"][m]
            parts = r["items"]
            if not parts:
                continue
            s = min(grasp.Probe.signed(V, p) for p in parts)
            g.append(s)
            if label == "default":
                # the same instant the way the fitter sees it: the clip's own left hand (its Track at t) skinned by the probe,
                # the tool on its requested palm; and the overreach the arm solver reports for it
                hL = style.tracks[tool][1].at(r["t"])
                pr = style.probe
                Vp = pr.verts({"L": hL})[pr.ref]
                grip = style.tool_grips.get(clip, style.tool_grips[tool])
                parts_p = style.parts_root(tool, {k: tl.at(*k.split("."), r["t"]) for k in ("Lid.ry", "Wheel.ry", "Cap.ry", "Tray.tx", "Slot.tx", "Slot.ty", "Slot.rz", "Flap.rx")},
                                           style.tool_pose(hL, grip), merge=True)
                sp = grasp.Probe.signed(Vp[pr.mask(pr.ref, "L", 1, (2, 3))], parts_p[0])
                import choreo as _ch
                over = _ch.solve_arm(style.rig, "L", style.rig.to_root(hL.pos), _ch.palm_rotation(style.rig, hL.fingers, hL.palmar), hL.hint)[3]
                print(f"     thumb at {t:.2f}s (frame {r['t']:.3f}): clip {s * 1000:.1f} mm, probe {sp * 1000:.1f} mm, overreach {over}", flush=True)
        if g:
            out[label] = (round(min(g) * 1000, 1), round(float(np.median(g)) * 1000, 1), round(max(g) * 1000, 1))
    print(f"   thumb on the tool at its {len(times)} contact frames (skin to tool, mm: min / median / max): {out}")


contact_mod = contact
closeups_mod = closeups
