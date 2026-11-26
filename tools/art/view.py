"""Look at CigaretteArt's output: a texture sheet and textured close-up renders of the cigarette and the lighter.

    dotnet run -c Release --project tools/art -- OUT
    python -I tools/art/view.py OUT

Renders cull back faces with Unity's rule (front = cross(b - a, c - a) toward the eye), so a wrongly wound triangle
shows as a hole. Lighting is a plain lambert key + fill; it shows shape and texture, not the game's shading.
"""
import glob
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

OUT = sys.argv[1]


def tex(name):
    import re
    path = next(p for p in glob.glob(os.path.join(OUT, f"{name}_*.rgba"))
                if re.fullmatch(re.escape(name) + r"_\d+x\d+\.rgba", os.path.basename(p)))
    w, h = map(int, path.rsplit("_", 1)[1][:-5].split("x"))
    a = np.frombuffer(open(path, "rb").read(), np.uint8).reshape(h, w, 4).astype(float) / 255
    return a[::-1]          # row 0 = v 0 at the bottom -> image top-down


def obj(name):
    v, n, t, faces, sub = [], [], [], {}, None
    for line in open(os.path.join(OUT, name + ".obj")):
        p = line.split()
        if not p:
            continue
        if p[0] == "v":
            v.append([float(x) for x in p[1:4]])
        elif p[0] == "vn":
            n.append([float(x) for x in p[1:4]])
        elif p[0] == "vt":
            t.append([float(x) for x in p[1:3]])
        elif p[0] == "g":
            sub = p[1]
            faces[sub] = []
        elif p[0] == "f":
            faces[sub].append([int(x) - 1 for x in p[1:4]])
    return np.array(v), np.array(n), np.array(t), {k: np.array(f, int) for k, f in faces.items() if f}


def sample(img, uv):
    h, w = img.shape[:2]
    x = np.clip((uv[..., 0] % 1.0) * w, 0, w - 1).astype(int)
    y = np.clip((1 - np.clip(uv[..., 1], 0, 1)) * h, 0, h - 1).astype(int)
    return img[y, x]


def render(parts, eye, target, up=(0, 1, 0), size=(900, 600), fov=20, bg=(0.25, 0.27, 0.25), label=""):
    """parts: [(verts, normals, uvs, tris, texture or rgb, tint, emissive)]"""
    W, H = size
    eye, target = np.asarray(eye, float), np.asarray(target, float)
    f = target - eye
    f /= np.linalg.norm(f)
    x = np.cross(np.asarray(up, float), f)
    x /= np.linalg.norm(x)
    y = np.cross(f, x)
    th = math.tan(math.radians(fov) / 2)
    zbuf = np.full((H, W), np.inf)
    cbuf = np.ones((H, W, 3)) * np.array(bg)
    key = np.array([0.4, 0.8, -0.45])
    key /= np.linalg.norm(key)
    culled = total = 0
    for verts, normals, uvs, tris, texture, tint, emissive in parts:
        cs = np.stack([(verts - eye) @ x, (verts - eye) @ y, (verts - eye) @ f], axis=1)
        sx = W / 2 + cs[:, 0] / (cs[:, 2] * th * W / H) * W / 2
        sy = H / 2 - cs[:, 1] / (cs[:, 2] * th) * H / 2
        for a, b, c in tris:
            total += 1
            nrm = np.cross(verts[b] - verts[a], verts[c] - verts[a])
            if np.dot(nrm, eye - verts[a]) <= 0:
                culled += 1
                continue
            xs_, ys_ = sx[[a, b, c]], sy[[a, b, c]]
            minx, maxx = max(int(xs_.min()), 0), min(int(xs_.max()) + 1, W)
            miny, maxy = max(int(ys_.min()), 0), min(int(ys_.max()) + 1, H)
            if minx >= maxx or miny >= maxy:
                continue
            (x0, x1, x2), (y0, y1, y2) = xs_, ys_
            den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
            if abs(den) < 1e-12:
                continue
            gx, gy = np.meshgrid(np.arange(minx, maxx) + 0.5, np.arange(miny, maxy) + 0.5)
            wa = ((y1 - y2) * (gx - x2) + (x2 - x1) * (gy - y2)) / den
            wb = ((y2 - y0) * (gx - x2) + (x0 - x2) * (gy - y2)) / den
            wc = 1 - wa - wb
            inside = (wa >= 0) & (wb >= 0) & (wc >= 0)
            if not inside.any():
                continue
            iz = wa / cs[a, 2] + wb / cs[b, 2] + wc / cs[c, 2]
            z = 1 / iz
            sub = zbuf[miny:maxy, minx:maxx]
            win = inside & (z < sub)
            if not win.any():
                continue
            pa, pb, pc = wa / cs[a, 2] * z, wb / cs[b, 2] * z, wc / cs[c, 2] * z
            uv = pa[..., None] * uvs[a] + pb[..., None] * uvs[b] + pc[..., None] * uvs[c]
            nn = pa[..., None] * normals[a] + pb[..., None] * normals[b] + pc[..., None] * normals[c]
            nn /= np.linalg.norm(nn, axis=-1, keepdims=True) + 1e-12
            col = sample(texture, uv)[..., :3] if isinstance(texture, np.ndarray) else np.ones(uv.shape[:2] + (3,))
            col = col * np.array(tint)
            light = 0.28 + 0.72 * np.clip(nn @ key, 0, 1) + 0.15 * np.clip(nn @ -f, 0, 1)
            shaded = col * light[..., None] if not emissive else col
            sub[win] = z[win]
            cbuf[miny:maxy, minx:maxx][win] = np.clip(shaded[win], 0, 1)
    img = Image.fromarray((cbuf * 255).astype(np.uint8))
    ImageDraw.Draw(img).text((8, 6), f"{label}  (back faces culled {culled}/{total})", fill=(255, 255, 0))
    return img


def place(mesh, z_offset=0.0, z_scale=1.0, offset=(0, 0, 0)):
    v, n, t, faces = mesh
    v = v.copy()
    v[:, 2] = v[:, 2] * z_scale + z_offset
    v += np.asarray(offset)
    n = n.copy()
    n[:, 2] /= z_scale
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    return v, n, t, faces


BAND = {"generic": (0.78, 0.62, 0.28), "malboro": (0.78, 0.62, 0.28), "apollo": (0.72, 0.12, 0.1), "wilston": (0.12, 0.16, 0.36),
        "strike": (0.95, 0.94, 0.91)}


def cigarette(burnt=0.4, ash_since_tap=0.4, lit=True, variant=0, growth=2.2, brand=None):
    """Assembled like CigaretteBurn.Apply (metres along +z from the filter end), without its tilts (canoe, droop)."""
    paper_start, paper_len, scorch_half = 0.0282, 0.049, 0.00125
    paper = paper_len * (1 - burnt)
    end = paper_start + paper
    ash = 0.0028 * (0.35 + growth * ash_since_tap)
    ash_start = end + 2 * scorch_half
    T = {k: tex(k) for k in ("paper", "filter", "filter_end", "scorch", "ash", "ember", "ember_glow", "tobacco")}
    if brand is not None:
        T["filter"], T["filter_end"] = tex("filter_" + brand), tex("filter_end_" + brand)
    parts = []
    m_paper = obj("paper")
    parts.append(place(m_paper, end - paper / 2, (1 - burnt)) + (T["paper"], (1, 1, 1), False))
    filt = obj("paper")       # same tube, scaled to the filter
    v, n, t, fc = filt
    parts.append(place((v, n, t, fc), 0.0155, 0.023 / 0.049) + (T["filter"], (1, 1, 1), False))
    parts.append(place(obj("filter_end"), 0.002) + (T["filter_end"], (1, 1, 1), False))
    band_colour = (0.62, 0.5, 0.24) if brand is None else BAND[brand]
    if band_colour is not None:
        band = place((v * [1.005, 1.005, 1], n, t, fc), 0.0276, 0.0012 / 0.049)
        parts.append(band + (None, band_colour, False))
    scorch = place((v * [1.001, 1.001, 1], n, t, fc), end + scorch_half, 0.0025 / 0.049)
    parts.append(scorch + (T["scorch"], (1, 1, 1), False))
    if lit:
        parts.append(place(obj("ash" if variant == 0 else f"ash{variant}"), ash_start + ash / 2, ash / 0.0028) + (T["ash"], (1, 1, 1), False))
        parts.append(place(obj("ember"), ash_start) + (T["ember_glow"], (1.4, 1.2, 1.0), True))
    else:
        parts.append(place(obj("tobacco"), end) + (T["tobacco"], (1, 1, 1), False))
    return [(p[0], p[1], p[2], tris, p[4], p[5], p[6]) for p in parts for tris in p[3].values()]


def main():
    # texture sheet
    names = ["paper", "filter", "filter_end", "scorch", "ash", "ash_glow", "ember", "ember_glow", "tobacco", "hood", "wheel", "plastic"]
    tiles = []
    for nme in names:
        a = tex(nme)
        im = Image.fromarray((a[..., :3] * 255).astype(np.uint8)).resize((192, 192), Image.NEAREST)
        ImageDraw.Draw(im).text((4, 4), nme, fill=(255, 0, 255))
        tiles.append(im)
    smokes = ("smoke", "smoke_ribbon", "puff")
    for nme, bg in (("smoke", (0.18, 0.2, 0.2)), ("smoke_ribbon", (0.18, 0.2, 0.2)), ("puff", (0.18, 0.2, 0.2)),
                    ("flame", (0.02, 0.02, 0.03)), ("spark", (0.05, 0.05, 0.05))):
        a = tex(nme)
        rgb = a[..., :3] if nme not in smokes else np.ones_like(a[..., :3])
        comp = rgb * a[..., 3:] + np.array(bg) * (1 - a[..., 3:]) if nme in smokes else np.clip(rgb + np.array(bg), 0, 1)
        im = Image.fromarray((comp * 255).astype(np.uint8)).resize((192, 192), Image.BILINEAR)
        ImageDraw.Draw(im).text((4, 4), nme, fill=(255, 0, 255))
        tiles.append(im)
    sheet = Image.new("RGB", (192 * 7, 192 * 3))
    for i, im in enumerate(tiles):
        sheet.paste(im, ((i % 7) * 192, (i // 7) * 192))
    sheet.save(os.path.join(OUT, "_textures.png"))

    shots = []
    c = cigarette(0.4, 0.45)
    shots.append(render(c, (0.09, 0.03, 0.06), (0, 0, 0.055), label="lit, burnt 0.4: side"))
    shots.append(render(c, (0.03, 0.025, 0.085), (0, 0, 0.068), fov=22, label="lit tip, close"))
    shots.append(render(cigarette(0.0, 0.0, lit=False), (0.02, 0.015, 0.11), (0, 0, 0.075), fov=22, label="unlit end"))
    shots.append(render(cigarette(0.0, 0.0, lit=False), (0.02, -0.02, -0.04), (0, 0, 0.004), fov=22, label="filter end"))

    body = obj("lighter")
    wheel = obj("wheel")
    T = {k: tex(k) for k in ("plastic", "hood", "wheel")}
    mats = {"sub0": (T["plastic"], (0.62, 0.08, 0.06)), "sub1": (T["hood"], (1, 1, 1)), "sub2": (T["plastic"], (0.12, 0.12, 0.13))}
    lp = [(body[0], body[1], body[2], tris, *mats[k], False) for k, tris in body[3].items()]
    wv = wheel[0] + np.array([-0.0011, 0, -0.0513])
    lp += [(wv, wheel[1], wheel[2], tris, T["wheel"], (0.9, 0.9, 0.9), False) for tris in wheel[3].values()]
    flame = obj("flame")
    ft = tex("flame")
    fv = flame[0] * [1, 1, -1] + np.array([0.0075, 0, -0.0566])
    lp_f = lp + [(fv, flame[1], flame[2], tris, ft, (1, 1, 1), True) for tris in flame[3].values()]
    shots.append(render(lp_f, (0.0, -0.32, -0.08), (0, 0, -0.01), up=(0, 0, -1), label="lighter front (flame card, no blending)"))
    shots.append(render(lp, (0.12, -0.16, -0.12), (0, 0, -0.04), up=(0, 0, -1), fov=24, label="lighter top 3/4"))
    shots.append(render(lp, (-0.15, 0.2, -0.05), (0, 0, -0.01), up=(0, 0, -1), label="lighter back"))
    shots.append(render(lp, (0.0, 0.0, -0.25), (0, 0, -0.05), up=(0, 1, 0), fov=20, label="lighter from above"))
    W, H = shots[0].size
    grid = Image.new("RGB", (W * 2, H * 4))
    for i, im in enumerate(shots):
        grid.paste(im, ((i % 2) * W, (i // 2) * H))
    grid.save(os.path.join(OUT, "_renders.png"))

    # the four ash shapes (CigaretteArt.AshVariants), each long, with a different growth, close up from the side
    ashes = []
    for v, growth in zip(range(4), (2.2, 2.7, 1.8, 2.5)):
        c = cigarette(0.55, 0.55, variant=v, growth=growth)
        ashes.append(render(c, (0.035, 0.018, 0.075), (0, 0, 0.066), fov=20, size=(600, 400), label=f"ash variant {v}, growth {growth}"))
    W, H = ashes[0].size
    grid = Image.new("RGB", (W * 2, H * 2))
    for i, im in enumerate(ashes):
        grid.paste(im, ((i % 2) * W, (i // 2) * H))
    grid.save(os.path.join(OUT, "_ash.png"))

    # one cigarette per brand, from the band side (where the marks are) and the mouth end
    shots = []
    for b in ("generic", "apollo", "malboro", "wilston", "strike"):
        c = cigarette(0.3, 0.3, brand=b)
        shots.append(render(c, (0.0, 0.07, 0.016), (0, 0, 0.02), up=(1, 0, 0), fov=26, size=(420, 300), label=f"{b}: tipping, mark side"))
        shots.append(render(c, (0.03, 0.02, -0.04), (0, 0, 0.012), fov=24, size=(420, 300), label=f"{b}: mouth end"))
    W, H = shots[0].size
    grid = Image.new("RGB", (W * 2, H * 5))
    for i, im in enumerate(shots):
        grid.paste(im, ((i % 2) * W, (i // 2) * H))
    grid.save(os.path.join(OUT, "_brands.png"))

    # the ignition tools, assembled as the game does (CigaretteLook.DressTool), closed and open
    tools_render()
    print(f"wrote {OUT}/_textures.png, _renders.png, _ash.png, _brands.png and _tools.png")


def rot_y(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


def rot_z(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])


def posed(mesh, R=np.eye(3), T=(0, 0, 0)):
    v, n, t, fc = mesh
    return (v @ R.T + np.asarray(T), n @ R.T, t, fc)


def tools_render():
    import json
    G = json.load(open(os.path.join(OUT, "tools.json")))
    T = {k: tex(k) for k in ("brushed", "chimney", "case", "plastic", "wheel", "match_label", "striker", "cardboard", "tray_matches",
                             "wood", "match_head", "hunt_coat", "card")}

    def parts_of(mesh, mats):
        return [(mesh[0], mesh[1], mesh[2], tris, *mats[k]) for k, tris in mesh[3].items() if k in mats]

    def zibbo(lid_deg, gold=False):
        body = (T["case"], (0.85, 0.66, 0.22) if gold else (0.55, 0.3, 0.16), False)
        metal = (T["brushed"], (0.95, 0.78, 0.35) if gold else (0.3, 0.3, 0.32), False)
        out = parts_of(obj("zibbo_case"), {"sub0": body})
        out += parts_of(obj("zibbo_chimney"), {"sub0": (T["chimney"], (1, 1, 1), False)})
        out += parts_of(posed(obj("zibbo_wheel"), T=G["ZibboWheel"]), {"sub0": (T["wheel"], (0.8, 0.8, 0.82), False)})
        out += parts_of(posed(obj("zibbo_lid"), rot_y(lid_deg), G["ZibboHinge"]), {"sub0": metal})
        return out

    def surv(spin, lift, swing):
        out = parts_of(obj("surv_body"), {"sub0": (T["plastic"], (0.85, 0.38, 0.1), False), "sub1": (T["chimney"], (0.9, 0.9, 0.9), False)})
        out += parts_of(posed(obj("surv_wheel"), T=G["SurvWheel"]), {"sub0": (T["wheel"], (0.8, 0.8, 0.82), False)})
        cap = posed(obj("surv_cap"), rot_y(swing) @ rot_z(spin), (lift[0], 0, G["SurvBodyTop"] + lift[1]))
        out += parts_of(cap, {"sub0": (T["plastic"], (0.85, 0.38, 0.1), False)})
        return out

    def box(tray):
        out = parts_of(obj("box_sleeve"), {"sub0": (T["match_label"], (1, 1, 1), False), "sub1": (T["striker"], (1, 1, 1), False)})
        out += parts_of(posed(obj("box_tray"), T=(tray, 0, 0)), {"sub0": (T["cardboard"], (1, 1, 1), False), "sub1": (T["tray_matches"], (1, 1, 1), False)})
        return out

    def match(R=np.eye(3), P=(0, 0, 0), hunt=False):
        if hunt:
            return parts_of(posed(obj("hunt_match"), R, P), {"sub0": (T["wood"], (1, 1, 1), False), "sub1": (T["hunt_coat"], (1, 1, 1), False)})
        return parts_of(posed(obj("match"), R, P), {"sub0": (T["wood"], (1, 1, 1), False), "sub1": (T["match_head"], (1, 1, 1), False)})

    def card():
        out = parts_of(obj("hunt_card"), {"sub0": (T["card"], (1, 1, 1), False), "sub1": (T["brushed"], (0.75, 0.75, 0.78), False)})
        out += parts_of(obj("card_striker"), {"sub0": (T["striker"], (1, 1, 1), False)})
        return out

    eye = (0.09, -0.12, -0.08)
    up = (0, 0, -1)
    shots = [render(zibbo(0), eye, (0, 0, 0.0), up=up, fov=34, size=(420, 360), label="Zibbo closed"),
             render(zibbo(G["ZibboLidOpen"]), eye, (0, 0, -0.005), up=up, fov=34, size=(420, 360), label="Zibbo open"),
             render(zibbo(G["ZibboLidOpen"], True), (-0.1, -0.12, -0.06), (0, 0, -0.005), up=up, fov=34, size=(420, 360), label="Golden Zibbo open, back"),
             render(surv(0, (0, 0), 0), eye, (0, 0, 0.005), up=up, fov=38, size=(420, 360), label="SurvL capped"),
             render(surv(0, (0.024, 0.012), 165), eye, (0.008, 0, 0.0), up=up, fov=42, size=(420, 360), label="SurvL cap off, hanging"),
             render(box(0) + match(rot_y(90), (0.0, 0.015, -0.03)), (0.05, -0.14, -0.06), (0, 0, 0), up=up, fov=34, size=(420, 360), label="matchbox closed + match"),
             render(box(G["TrayOpen"]), (0.05, 0.12, -0.08), (0.01, 0, 0), up=up, fov=34, size=(420, 360), label="matchbox tray out"),
             render(card() + match(rot_y(90), (0, 0.01, -0.05), hunt=True), (0.02, 0.2, -0.1), (0, 0, 0), up=up, fov=40, size=(420, 360), label="hunting card + storm match"),
             render(match(np.eye(3), (0, 0, -0.022)), (0.04, 0.03, 0.0), (0, 0, 0), up=(1, 0, 0), fov=30, size=(420, 360), label="match")]
    W, H = shots[0].size
    grid = Image.new("RGB", (W * 3, H * 3))
    for i, im in enumerate(shots):
        grid.paste(im, ((i % 3) * W, (i // 3) * H))
    grid.save(os.path.join(OUT, "_tools.png"))


if __name__ == "__main__":
    main()
