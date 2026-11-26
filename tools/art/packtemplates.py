"""Authoring templates for custom cigarette packs and cigarettes (docs/custom-cigarettes.md explains them).

    dotnet run -c Release --project tools/art -- ART
    python -I tools/art/packtemplates.py --art ART --out docs/templates [--spt H:/SPT4.1.X]

Always written (Smoker's own geometry and procedural art, fine to commit and share):
  pack_faces_guide.png            the "faces" pack layout (PackLayout.cs, 1024 px): every face named, the lid edge marked,
                                  real sizes in mm, the gutters between faces
  cigarette_paper_guide.png       the paper's UVs: u round the cigarette, v from the filter joint (bottom) to the lit end
  cigarette_filter_guide.png      the tipping paper round the filter
  cigarette_filter_end_guide.png  the mouth end: the last 4 mm round the side and the end face (a disc)
  channels.png                    what each texture channel means, for packs and for the cigarette
  starters/                       Smoker's own default cigarette textures as PNGs, to paint over

With --spt (the game's art, written to OUT/game/ which git ignores: never commit or share it):
  game/scrap_d.png, scrap_n.png         the shared 2048 px atlas every vanilla pack draws from, and its normal map
  game/<pack>_atlas_guide.png           that pack's patch of the atlas, enlarged, each face outlined and named
  game/<pack>_faces_start.png           that pack's artwork moved onto the faces layout (alpha = the game's gloss)
  game/<pack>_faces_start_n.png         its normal map moved likewise, as an ordinary RGB normal map (green up)
  game/atlas_regions.txt                each pack face's pixel rectangle in the atlas
"""
import argparse
import glob
import json
import os
import re

import numpy as np
from PIL import Image, ImageDraw, ImageFont

PACKS = {
    "apollo": "item_cigarettes_soyuz_apollo.bundle",
    "malboro": "item_cigarettes_malboro.bundle",
    "wilston": "item_cigarettes_wilston.bundle",
    "strike": "item_cigarettes_strike.bundle",
}
CIGS = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/items/barter/cigarettes"
ATLAS = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/materials/scrap_d.bundle"
FACE_NAMES = {"Front": "FRONT (+Y)", "Back": "BACK (-Y)", "PlusX": "SIDE +X", "MinusX": "SIDE -X", "Top": "TOP / LID (-Z)",
              "Bottom": "BOTTOM (+Z)"}

# the cigarette (CigaretteBurn / CigaretteLook): mm
RADIUS_MM, PAPER_MM, FILTER_MM, FILTER_END_MM, MAX_BURN = 3.9, 49.0, 23.0, 4.0, 0.85
CIRC_MM = 2 * np.pi * RADIUS_MM


def font(size):
    try:
        return ImageFont.load_default(size=size)
    except TypeError:
        return ImageFont.load_default()


def text(d, xy, s, size=16, fill=(20, 20, 20), anchor="la"):
    d.text(xy, s, fill=fill, font=font(size), anchor=anchor)


# --- the faces layout ----------------------------------------------------------------------------------------------
def load_layout(art):
    j = json.load(open(os.path.join(art, "pack_layout.json")))
    return j["textureSize"], j["faces"]


def px_rect(rect, size):
    """UV rect (u, v, w, h; v up) -> pixel box (x0, y0, x1, y1), image rows top-down."""
    u, v, w, h = rect
    return u * size, (1 - v - h) * size, (u + w) * size, (1 - v) * size


def faces_guide(art, out):
    size, faces = load_layout(art)
    im = Image.new("RGB", (size, size), (236, 236, 232))
    d = ImageDraw.Draw(im)
    colours = {"Front": (250, 226, 200), "Back": (210, 226, 250), "PlusX": (214, 240, 214), "MinusX": (214, 240, 214),
               "Top": (244, 214, 240), "Bottom": (244, 236, 200)}
    for name, f in faces.items():
        x0, y0, x1, y1 = px_rect(f["rect"], size)
        d.rectangle([x0, y0, x1, y1], fill=colours[name], outline=(40, 40, 40), width=2)
        w_mm, h_mm = f["size"][0] * 1000, f["size"][1] * 1000
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        text(d, (cx, cy - 10), FACE_NAMES[name], 18 if x1 - x0 > 200 else 13, anchor="mm")
        text(d, (cx, cy + 14), f"{w_mm:.1f} x {h_mm:.1f} mm", 13, anchor="mm")
        text(d, (cx, cy + 32), f"{x1 - x0:.0f} x {y1 - y0:.0f} px", 12, (90, 90, 90), anchor="mm")
        # the edge toward the lid (or, for the top and bottom, the edge they share with the front)
        up = np.array(f["up"])
        tag = "^ LID END" if up[2] < 0 else ("^ BACK EDGE" if up[1] < 0 else "^ FRONT EDGE")
        text(d, (cx, y0 + 6), tag, 12, (160, 30, 30), anchor="ma")
        # the drawn "right" in the box's frame, at the face's right edge
        r = np.array(f["right"])
        axis = ["X", "Y", "Z"][int(np.argmax(np.abs(r)))]
        text(d, (x1 - 4, cy), f"{'+' if r.max() > 0 else '-'}{axis} >", 11, (90, 90, 90), anchor="rm")
    text(d, (12, 10), "Smoker pack layout \"faces\" (look.packLayout: \"faces\") - 1024 x 1024, any size with this aspect works", 16)
    text(d, (12, 30), "Paint every face upright as seen from outside the pack, lid at the top. Grey: gutters (never sampled;", 13, (70, 70, 70))
    text(d, (12, 46), "extend each face's edge colour a few px into them so mipmaps don't bleed). Alpha = gloss (see channels.png).", 13, (70, 70, 70))
    text(d, (12, size - 22), "The sides fold onto the front: +X's right edge meets the front's left edge; -X's left edge meets the front's right edge.", 12, (70, 70, 70))
    im.save(os.path.join(out, "pack_faces_guide.png"))


# --- cigarette guides ----------------------------------------------------------------------------------------------
def grid_guide(path, w, h, w_mm, h_mm, title, notes, bands=(), scale=3):
    W, H = w * scale, h * scale
    im = Image.new("RGB", (W + 360, H + 70), (245, 245, 242))
    d = ImageDraw.Draw(im)
    ox, oy = 10, 50
    d.rectangle([ox, oy, ox + W, oy + H], fill=(255, 255, 255), outline=(30, 30, 30), width=2)
    for (u0, u1, v0, v1, colour, label) in bands:
        d.rectangle([ox + u0 * W, oy + (1 - v1) * H, ox + u1 * W, oy + (1 - v0) * H], fill=colour)
        if label:
            text(d, (ox + (u0 + u1) / 2 * W, oy + (1 - (v0 + v1) / 2) * H), label, 12, anchor="mm")
    # a mm grid
    step = 1.0 if max(w_mm, h_mm) < 10 else 5.0
    k = 0.0
    while k <= w_mm + 1e-6:
        x = ox + k / w_mm * W
        d.line([x, oy, x, oy + H], fill=(170, 170, 170) if k % 5 else (110, 110, 110), width=1)
        k += step
    k = 0.0
    while k <= h_mm + 1e-6:
        y = oy + H - k / h_mm * H
        d.line([ox, y, ox + W, y], fill=(170, 170, 170) if k % 5 else (110, 110, 110), width=1)
        k += step
    text(d, (10, 8), title, 16)
    text(d, (10, 28), f"texture {w} x {h} px (shown x{scale}); grid lines every {step:g} mm; u to the right, v up", 12, (80, 80, 80))
    y = oy
    for line in notes:
        text(d, (ox + W + 14, y), line, 12)
        y += 18
    im.save(path)


def cigarette_guides(out):
    seam = (0.0, 0.034, 0.0, 1.0, (255, 225, 190), "")
    burn_floor = 1 - MAX_BURN
    grid_guide(os.path.join(out, "cigarette_paper_guide.png"), 256, 512, CIRC_MM, PAPER_MM,
               "Cigarette paper (look.paperTexture): Paper, 256 x 512 like the default",
               ["TOP edge (v = 1): the lit end.", "BOTTOM edge (v = 0): the filter joint", "  (the band sits just below it).",
                "", "u = 0 and u = 1 meet: wrap your art", "  (it repeats round the cigarette).",
                "Orange strip (u 0 - 0.034): where the", "  default paper's glued seam is.", "",
                f"Width {CIRC_MM:.1f} mm round, {PAPER_MM:.0f} mm tall:", "  keep square texels: 1 : 2 aspect.", "",
                "It burns from the top: the texture is", "  cropped, not squashed, so print keeps", "  its size as it burns.",
                f"Blue: always there (the paper never", f"  burns past {MAX_BURN:.0%}: the last", f"  {burn_floor * PAPER_MM:.1f} mm above the filter).",
                "", "Opaque: alpha is ignored.", "sRGB colour. No normal or gloss map."],
               bands=[seam, (0.0, 1.0, 0.0, burn_floor, (205, 225, 250), "always visible")])
    grid_guide(os.path.join(out, "cigarette_filter_guide.png"), 256, 256, CIRC_MM, FILTER_MM,
               "Tipping paper round the filter (look.filterTexture): Filter, 256 x 256",
               ["TOP edge (v = 1): the band end", "  (toward the paper).", "BOTTOM edge (v = 0): 4 mm from the", "  mouth end (the filter end texture", "  covers the last 4 mm).",
                "", "u wraps round the cigarette.", f"Width {CIRC_MM:.1f} mm, {FILTER_MM:.0f} mm tall.", "",
                "The fingers and lips cover the lower", "  half most of the time: put a logo", "  near the top.", "",
                "Opaque, sRGB, no normal/gloss map."], scale=3)
    grid_guide(os.path.join(out, "cigarette_filter_end_guide.png"), 256, 64, 1.0 / 0.75 * CIRC_MM, FILTER_END_MM,
               "Mouth end (look.filterEndTexture): FilterStain, 256 x 64",
               ["Left 3/4 (u 0 - 0.75, 192 px): the last", f"  4 mm of tipping round the side,", "  v = 0 at the lips, v = 1 toward the",
                "  tipping texture.", "", "Right 1/4 (u 0.75 - 1, 64 x 64 px): the", "  end face, a disc 7.8 mm across",
                "  (centre u 0.875, v 0.5; corners unused).", "", "Darken the bottom of the side a little", "  (where the lips hold it).", "",
                "Opaque, sRGB."],
               bands=[(0.0, 0.75, 0.0, 1.0, (250, 232, 200), "side: last 4 mm"), (0.75, 1.0, 0.0, 1.0, (225, 235, 250), "end face")], scale=4)


def channels(out):
    im = Image.new("RGB", (1100, 640), (248, 248, 245))
    d = ImageDraw.Draw(im)
    text(d, (16, 12), "What each channel means (verified against the materials in the game's and Smoker's bundles)", 18)
    rows = [
        ("PACK  look.packTexture  ->  _MainTex of EFT's p0/Reflective/Bumped Specular (sRGB)", [
            ("R G B", (200, 90, 80), "colour (the printed artwork)"),
            ("A", (120, 120, 120), "gloss + reflection strength. Vanilla packs average 0.18 (46/255). A PNG without alpha gets 0.18;"),
            ("", None, "  look.packGloss replaces the alpha everywhere. 255 = glossy, wet-looking plastic: keep printed card low."),
        ]),
        ("PACK  look.packNormal  ->  _BumpMap (linear; paint/bake an ordinary tangent-space normal map)", [
            ("R G B", (128, 128, 255), "as you paint it: R = X (right), G = Y (UP, OpenGL / Unity convention), B = Z"),
            ("", None, "  Smoker repacks it the way the game stores scrap_n: r = 1, g = Y, b = Y, a = X."),
            ("", None, "  No normal map with the faces layout: drawn flat. Atlas layout: the shared scrap_n stays (old relief)."),
        ]),
        ("CIGARETTE  paperTexture / filterTexture / filterEndTexture  ->  _MainTex of Unity Standard, opaque (sRGB)", [
            ("R G B", (200, 90, 80), "colour"),
            ("A", (120, 120, 120), "ignored (opaque material; the bundle ships no gloss-map or cut-out variant)"),
            ("", None, "  Smoothness is a number per part (paper 0.14, tipping 0.15, end 0.14); metallic 0. No normal or AO map."),
        ]),
        ("CIGARETTE  ash, coal, char, tobacco, smoke, flame  ->  procedural (CigaretteArt.cs), shared by every variant", [
            ("ember", (230, 110, 40), "Ember: _MainTex (charcoal) + _EmissionMap (glow colour); the strength is set per frame"),
            ("", None, "  (EmberResponse, F12 Ember brightness). Changing these means editing CigaretteArt.cs and rebuilding the DLL."),
        ]),
    ]
    y = 52
    for title, items in rows:
        text(d, (16, y), title, 15, (30, 30, 90))
        y += 26
        for tag, colour, desc in items:
            if colour is not None:
                d.rectangle([28, y, 88, y + 18], fill=colour, outline=(40, 40, 40))
                text(d, (58, y + 9), tag, 12, (255, 255, 255) if sum(colour) < 450 else (0, 0, 0), anchor="mm")
            text(d, (100, y + 2), desc, 13)
            y += 24
        y += 14
    im.save(os.path.join(out, "channels.png"))


def starters(art, out):
    os.makedirs(os.path.join(out, "starters"), exist_ok=True)
    names = ["paper"] + [f"filter_{b}" for b in ("generic", "apollo", "malboro", "wilston", "strike")] + \
            [f"filter_end_{b}" for b in ("generic", "apollo", "malboro", "wilston", "strike")]
    for n in names:
        path = next(p for p in glob.glob(os.path.join(art, f"{n}_*.rgba"))
                    if re.fullmatch(re.escape(n) + r"_\d+x\d+\.rgba", os.path.basename(p)))
        w, h = map(int, path.rsplit("_", 1)[1][:-5].split("x"))
        a = np.frombuffer(open(path, "rb").read(), np.uint8).reshape(h, w, 4)[::-1]
        Image.fromarray(a[..., :3].copy()).save(os.path.join(out, "starters", n + ".png"))


# --- from the game (local only) ------------------------------------------------------------------------------------
def game(spt, art, out):
    import UnityPy
    from UnityPy.helpers.MeshHelper import MeshHandler
    gdir = os.path.join(out, "game")
    os.makedirs(gdir, exist_ok=True)
    tex = {}
    for o in UnityPy.load(os.path.join(spt, ATLAS)).objects:
        if o.type.name == "Texture2D":
            t = o.read()
            tex[t.m_Name] = t.image.convert("RGBA")
    atlas = np.asarray(tex["scrap_d"], float) / 255
    normal = np.asarray(tex["scrap_n"], float) / 255
    tex["scrap_d"].save(os.path.join(gdir, "scrap_d.png"))
    # the normal map as an ordinary RGB normal map (x from alpha, y from green, z rebuilt)
    nx, ny = normal[..., 3] * 2 - 1, normal[..., 1] * 2 - 1
    nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
    Image.fromarray((np.stack([nx, ny, nz], -1) * 127.5 + 127.5).clip(0, 255).astype(np.uint8)).save(os.path.join(gdir, "scrap_n.png"))
    size, faces = load_layout(art)
    report = ["Each vanilla pack face's rectangle in the 2048 x 2048 scrap_d atlas (x, y from the top left, px):", ""]
    for pack, bundle in PACKS.items():
        mesh = next(o.read() for o in UnityPy.load(os.path.join(spt, CIGS, bundle)).objects
                    if o.type.name == "Mesh" and o.read().m_Name == "model")
        h = MeshHandler(mesh)
        h.process()
        v = np.array(h.m_Vertices, float).reshape(-1, 3)
        n = np.array(h.m_Normals, float).reshape(len(v), -1)[:, :3]
        uv = np.array(h.m_UV0, float).reshape(len(v), -1)[:, :2]
        report.append(f"{pack}:")
        start = np.zeros((size, size, 4))
        start_n = np.zeros((size, size, 3))
        for name, f in faces.items():
            fn = np.array(f["normal"])
            sel = np.where((n @ fn) > 0.9)[0]
            # this face's vanilla map: uv = [p, 1] @ M (affine; the face is planar)
            P = np.c_[v[sel], np.ones(len(sel))]
            M = np.linalg.lstsq(P, uv[sel], rcond=None)[0]
            a, b = uv[sel].min(0), uv[sel].max(0)
            report.append(f"  {FACE_NAMES[name]:<16} x {a[0] * 2048:7.1f} .. {b[0] * 2048:7.1f}   y {(1 - b[1]) * 2048:7.1f} .. {(1 - a[1]) * 2048:7.1f}"
                          f"   ({(b[0] - a[0]) * 2048:.0f} x {(b[1] - a[1]) * 2048:.0f} px)")
            # every pixel of the face's area on the template (plus half the gutter, edges clamped) -> the atlas
            x0, y0, x1, y1 = px_rect(f["rect"], size)
            g = 5
            xs = np.arange(int(np.floor(x0)) - g, int(np.ceil(x1)) + g)
            ys = np.arange(int(np.floor(y0)) - g, int(np.ceil(y1)) + g)
            X, Y = np.meshgrid(xs, ys)
            s = np.clip((X + 0.5 - x0) / (x1 - x0), 0, 1) - 0.5
            q = np.clip(1 - (Y + 0.5 - y0) / (y1 - y0), 0, 1) - 0.5
            right, up, centre = np.array(f["right"]), np.array(f["up"]), np.array(f["centre"])
            p = centre + s[..., None] * right * f["size"][0] + q[..., None] * up * f["size"][1]
            uvs = np.c_[p.reshape(-1, 3), np.ones(p.size // 3)] @ M
            colour = bilinear(atlas, uvs).reshape(X.shape + (4,))
            # the normal: tangent space on the atlas (x along +u, y along +v in 3D) -> this face's (right, up)
            Tu, Tv = tangent_dirs(M)
            nm = bilinear(normal, uvs).reshape(X.shape + (4,))
            tx, ty = nm[..., 3] * 2 - 1, nm[..., 1] * 2 - 1
            tz = np.sqrt(np.clip(1 - tx * tx - ty * ty, 0, 1))
            world = tx[..., None] * Tu + ty[..., None] * Tv + tz[..., None] * fn
            nl = np.stack([world @ right, world @ up, world @ fn], -1)
            ok = (X >= 0) & (X < size) & (Y >= 0) & (Y < size)
            start[Y[ok], X[ok]] = colour[ok]
            start_n[Y[ok], X[ok]] = nl[ok]
        Image.fromarray((start * 255).round().astype(np.uint8), "RGBA").save(os.path.join(gdir, f"{pack}_faces_start.png"))
        empty = np.linalg.norm(start_n, axis=-1) < 0.5
        start_n[empty] = (0, 0, 1)
        Image.fromarray((start_n * 127.5 + 127.5).clip(0, 255).astype(np.uint8)).save(os.path.join(gdir, f"{pack}_faces_start_n.png"))
        atlas_guide(tex["scrap_d"], uv, n, faces, os.path.join(gdir, f"{pack}_atlas_guide.png"))
        report.append("")
    open(os.path.join(gdir, "atlas_regions.txt"), "w").write("\n".join(report))


def tangent_dirs(M):
    """3D directions of +u and +v on a face mapped by uv = [p, 1] @ M (unit, in the face's plane)."""
    J = M[:3].T                  # 2 x 3: d(uv)/dp
    Jp = np.linalg.pinv(J)       # 3 x 2: dp/d(uv) in the plane
    tu, tv = Jp[:, 0], Jp[:, 1]
    return tu / np.linalg.norm(tu), tv / np.linalg.norm(tv)


def bilinear(img, uv):
    h, w = img.shape[:2]
    x = np.clip(uv[:, 0] * w - 0.5, 0, w - 1.001)
    y = np.clip((1 - uv[:, 1]) * h - 0.5, 0, h - 1.001)
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - x0)[:, None], (y - y0)[:, None]
    return (img[y0, x0] * (1 - fx) * (1 - fy) + img[y0, x0 + 1] * fx * (1 - fy) +
            img[y0 + 1, x0] * (1 - fx) * fy + img[y0 + 1, x0 + 1] * fx * fy)


def atlas_guide(atlas_im, uv, n, faces, path):
    W, H = atlas_im.size
    a, b = uv.min(0), uv.max(0)
    pad = 0.004
    box = (int((a[0] - pad) * W), int((1 - b[1] - pad) * H), int(np.ceil((b[0] + pad) * W)), int(np.ceil((1 - a[1] + pad) * H)))
    s = 6
    crop = atlas_im.crop(box).convert("RGB")
    crop = crop.resize((crop.width * s, crop.height * s), Image.NEAREST)
    d = ImageDraw.Draw(crop)
    for name, f in faces.items():
        sel = np.where((n @ np.array(f["normal"])) > 0.9)[0]
        fa, fb = uv[sel].min(0), uv[sel].max(0)
        x0, x1 = (fa[0] * W - box[0]) * s, (fb[0] * W - box[0]) * s
        y0, y1 = ((1 - fb[1]) * H - box[1]) * s, ((1 - fa[1]) * H - box[1]) * s
        d.rectangle([x0, y0, x1, y1], outline=(255, 0, 255), width=2)
        text(d, ((x0 + x1) / 2, (y0 + y1) / 2), FACE_NAMES[name], 14, (255, 0, 255), anchor="mm")
    text(d, (6, 4), f"scrap_d.png crop at x {box[0]}..{box[2]}, y {box[1]}..{box[3]} (x{s})", 14, (255, 255, 0))
    crop.save(path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--art", required=True, help="the folder tools/art wrote (pack_layout.json, *.rgba)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--spt", help="an SPT install: also write the game-derived starters to OUT/game (never commit them)")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    faces_guide(a.art, a.out)
    cigarette_guides(a.out)
    channels(a.out)
    starters(a.art, a.out)
    if a.spt:
        game(a.spt, a.art, a.out)
    print(f"wrote {a.out}")


if __name__ == "__main__":
    main()
