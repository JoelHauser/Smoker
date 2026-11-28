"""author.py --audit FILE: hand-cigarette contact over every clip the right hand holds the cigarette in, on the game's
glove meshes (the default tactical sleeves, the thickest top, the thinnest), as the game samples the curves.

Joel, 2026-11-27: "cigarettes clip through fingers while smoking; other poses look suspended between the fingers".
Per clip phase (each smoking-library segment split into rest / to the lips / at the lips / away; the light-ups'
hand-held spans; the discards up to the release) and per glove:

  clip      the deepest glove vertex inside the cigarette (mm, finger): skin pressing a held cigarette reads ~0.5-1.5
            mm; past CLIP_MM a finger is passing through it
  support   the fingers whose skin is within TOUCH_MM of the shaft at the phase's resting frames, with where along the
            cigarette they touch (cm from the filter end); FLOAT frames: fewer than two fingers touching (nothing can
            hold a cigarette with one surface)
  mouth     with the filter at the lips: the nearest right-glove skin to the lips' contact point (closer than MOUTH_CM:
            a finger at the lips) and how far skin comes within FILTER_CM of the filter's end (a thumb over the
            mouthpiece)

Sizes are the cigarette's true ones (radius 3.9 mm, the true-length model preview.cig_unlocal), never bone points.
"""
import numpy as np

import build
import contact
import handset
import lab
import preview
import style_classic

CLIP_MM = 1.5
TOUCH_MM = 1.5
MOUTH_CM = 0.8        # nearest right-glove skin to the lips' contact point: closer than this is a finger at the lips
FILTER_CM = 1.2
FINGERS = ("thumb", "index", "middle", "ring", "little")


def finger_of(label):
    for f in FINGERS:
        if f in label:
            return f
    return None


class Audit:
    def __init__(self, spt, bundle, rig, style, chans):
        self.spt, self.bundle, self.rig, self.style = spt, bundle, rig, style
        self.hands = {"default": handset.load(spt, [handset.DEFAULT])[0]}
        thick = handset.load(spt, [handset.FIT[0]])[0]
        self.hands["thickest " + thick.name] = thick
        thin = handset.load(spt, handset.THIN)[0]
        self.hands["thinnest " + thin.name] = thin
        self.mouth = rig.to_root(style_classic.MOUTH)
        self.chans = chans

    def frame(self, scene, ck, values, f, idx):
        pose, verts, props = scene.evaluate(values[f])
        V = ck.hand.skin(preview.bone_mats(pose, 0, self.rig.rest, None))
        shown = values[f, idx[(build.FLAG_PATHS["cigarette"], "active")][0]] > 0.5
        if not shown:
            return None
        T, R, _ = props["cigarette"]
        cg = contact.cigarette_gaps(V, props["cigarette"], ck.labels)
        # where along the shaft each touching right finger is (cm from the filter end)
        local = preview.cig_unlocal(R, (V - T) @ preview.q2m(R))
        r = np.hypot(local[:, 0], local[:, 1]) - 0.0039
        touch = {}
        for f_ in FINGERS:
            m = np.array([l.startswith("R") and f_ in l for l in ck.labels])
            sel = m & (r < TOUCH_MM / 1000) & (local[:, 2] > -0.002) & (local[:, 2] < 0.0841)
            if sel.any():
                touch[f_] = (float(local[sel, 2].min() * 100), float(local[sel, 2].max() * 100))
        worst = (0.0, "")
        for lab_, gap in cg.items():
            if lab_.startswith("R") and -gap > worst[0]:
                worst = (-gap, lab_)
        filt = T + preview.q2m(R) @ preview.cig_local(R, np.array([0.0, 0.0, 0.0]))
        at_lips = float(np.linalg.norm(filt - self.mouth)) < 0.012
        mouth = filter_ = 0.0
        if at_lips:
            right = np.array([l.startswith("R") for l in ck.labels])
            d_m = np.linalg.norm(V[right] - self.mouth, axis=1)
            mouth = float(d_m.min() * 1000)
            d_f = np.linalg.norm(V[right] - filt, axis=1)
            filter_ = float(max(0.0, FILTER_CM / 100 - d_f.min()) * 1000)
        return {"clip": worst, "touch": touch, "lips": at_lips, "mouth": mouth, "filter": filter_,
                "lips_dist": float(np.linalg.norm(filt - self.mouth))}

    def clip_report(self, name, values, phases, every=2):
        scene = lab.Scene(self.spt, self.bundle, self.rig, self.chans[name])
        idx = {(p, a): ix for p, a, ix in self.chans[name]}
        out = [f"{name}"]
        for label, hm in self.hands.items():
            ck = contact.Checker(scene, self.rig, self.style, self.style.gt, hm)
            print(f"    {name} on {label}", flush=True)
            rows = {}
            skipped = {"no phase": 0, "alone in the lips": 0, "hidden": 0}
            for f in range(0, len(values), every):
                t = f / build.RATE
                if f % 150 == 0:
                    print(f"      frame {f}/{len(values)}", flush=True)     # progress (and the stall watchdog's heartbeat)
                ph = next((p for p, a, b in phases if a <= t < b), None)
                if ph is None:
                    skipped["no phase"] += 1
                    continue
                if ck._in_lips(name, t):
                    skipped["alone in the lips"] += 1
                    continue                    # alone in the lips (a light-up): no hand holds it
                r = self.frame(scene, ck, values, f, idx)
                if r is None:
                    skipped["hidden"] += 1
                    continue
                rows.setdefault(ph, []).append((t, r))
            out.append(f"  [{label}] {sum(len(v) for v in rows.values())} frames measured; skipped {skipped}; phases {[(p, round(a, 2), round(b, 2)) for p, a, b in phases]}")
            for ph, _, _ in phases:
                rs = rows.get(ph)
                if not rs:
                    continue
                deep = max(rs, key=lambda x: x[1]["clip"][0])
                clips = [t for t, r in rs if r["clip"][0] * 1000 > CLIP_MM]
                held = rs
                floats = [t for t, r in held if len(r["touch"]) < 2]
                fingers = {}
                for _, r in held:
                    for f_, (a, b) in r["touch"].items():
                        lo, hi, n = fingers.get(f_, (9.0, -9.0, 0))
                        fingers[f_] = (min(lo, a), max(hi, b), n + 1)
                sup = ", ".join(f"{f_} {n * 100 // len(held)}% at {lo:.1f}-{hi:.1f}cm" for f_, (lo, hi, n) in
                                sorted(fingers.items(), key=lambda kv: -kv[1][2]))
                lips = [r for _, r in rs if r["lips"]]
                mouth = min((r["mouth"] for r in lips), default=0.0)
                filt = max((r["filter"] for r in lips), default=0.0)
                line = (f"    {ph:<16} clip {deep[1]['clip'][0] * 1000:4.1f} mm ({deep[1]['clip'][1] or '-'} at {deep[0]:.2f}s), "
                        f"{len(clips)}/{len(rs)} frames over {CLIP_MM}; float {len(floats)}/{len(rs)}; support: {sup or 'NONE'}")
                if lips:
                    line += f"; at lips {len(lips)} frames: nearest finger to the lips {mouth:.1f} mm{" (AT THE LIPS)" if mouth < MOUTH_CM * 10 else ""}, over the filter {filt:.1f} mm"
                out.append(line)
        return out


def phases_for(style, name, length):
    if name == "smoker_smoke_1" or name.startswith("smoker_smoke_"):
        table = style.segments if name == "smoker_smoke_1" else style.grip_segments[name.rsplit("_", 1)[-1]]
        return [(n, a, b) for n, a, b in table if n not in ("pad",)]
    if name.startswith("smoker_flick"):
        kind = {"smoker_flick": 0, "smoker_flick_b": 1, "smoker_flick_c": 2}[name]
        rel = style.releases.get(kind, 1.0)
        return [("prepare", 0.0, rel - 0.25), ("release", rel - 0.25, rel + 0.02)]
    # the golden light-ups: held in the pinch until the toss, in the air (not a held phase), caught to the end
    air = getattr(style, "golden_air", None)
    if name.endswith("_goldencig") and air is not None:
        return [("to the lips", 0.0, 0.92), ("taken back", 0.92, air[0]), ("caught", air[1], length)]
    # light-ups: the cigarette in the right hand before the lips, and after the hand takes it back
    return [("to the lips", 0.0, 0.92), ("taken back", 0.92, length)]


def run(spt, bundle, rig, style, chans, built, path, only=None):
    audit = Audit(spt, bundle, rig, style, chans)
    names = only or ["smoker_smoke_1", "smoker_smoke_pinch", "smoker_smoke_cupped", "smoker_flick", "smoker_flick_b", "smoker_flick_c",
                     "smoker_start", "smoker_start_zibbo", "smoker_start_surv", "smoker_start_goldencig"]
    lines = [__doc__.strip().splitlines()[0], ""]
    for name in names:
        if name not in built:
            continue
        values = built[name][0]
        length = (len(values) - 1) / build.RATE
        print(f"  audit {name}", flush=True)
        lines += audit.clip_report(name, values, phases_for(style, name, length))
        with open(path, "w") as fh:
            fh.write("\n".join(lines) + "\n")
    print(f"grip audit written to {path}", flush=True)
