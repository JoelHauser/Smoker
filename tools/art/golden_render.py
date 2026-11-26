"""Beauty renders of the golden cigarette from CigaretteArt's textures (GoldPaper, GoldFilter), for judging its look
outside the game.

    dotnet run -c Release --project tools/art -- ART
    python -I tools/art/golden_render.py ART OUTDIR

The cigarette is ray-traced as exact cylinders (filter 0..28.2 mm, paper 28.2..77.2 mm, radius 3.9 mm, the paper's
open end and the filter's face as discs), shaded as metal: the texture's colour times a studio environment's
reflection (two soft boxes, a warm key, a dark floor) with a Fresnel lift at grazing angles and a key highlight.
Approximate: the game's own reflection probes and lights decide the final look; this shows the texture, the stamp and
how the gold reads.
"""
import math
import os
import sys

import numpy as np
from PIL import Image

R = 0.0039
FILTER_END, PAPER_END = 0.0282, 0.0282 + 0.049
# CigaretteArt: StampCentreMm, StampHalfAlongMm, StampHalfRoundMm, GoldStampU
STAMP_CENTRE, STAMP_HX, STAMP_HY, STAMP_U = 4.0, 3.3, 1.75, 0.5


def load(art, name, alpha=False):
    for f in os.listdir(art):
        if f.startswith(name + "_") and f.endswith(".rgba"):
            w, h = map(int, f[len(name) + 1:-5].split("x"))
            a = np.frombuffer(open(os.path.join(art, f), "rb").read(), np.uint8).reshape(h, w, 4)
            return (a if alpha else a[..., :3]).astype(np.float32) / 255.0
    raise FileNotFoundError(name)


def sample(img, u, v):
    h, w, _ = img.shape
    x = (np.mod(u, 1.0) * w).astype(int) % w
    y = np.clip((v * h).astype(int), 0, h - 1)
    return img[y, x]


def env(d):
    """Studio environment radiance for directions d (N, 3), y up."""
    y = d[:, 1]
    sky = 0.10 + 0.18 * np.clip(y, 0, 1)
    floor = 0.10 + 0.05 * np.clip(-y, 0, 1)
    base = np.where(y > 0, sky, floor)[:, None] * np.array([1.0, 0.94, 0.84])
    # two soft boxes, left-top and right
    def box(c, size, power, tint):
        c = np.asarray(c, float) / np.linalg.norm(c)
        k = np.clip((d @ c - (1 - size)) / size, 0, 1) ** 2
        return k[:, None] * power * np.asarray(tint)
    out = base + box((-0.6, 0.7, -0.4), 0.10, 3.2, (1.0, 0.97, 0.92)) + box((0.9, 0.2, -0.3), 0.06, 2.2, (0.9, 0.95, 1.0))
    out += box((0.0, 1.0, 0.0), 0.20, 0.9, (1.0, 1.0, 1.0))
    out += box((0.1, -0.8, -0.5), 0.25, 0.7, (1.0, 0.92, 0.80))   # a low warm fill (the lower half read black)
    out += box((-0.2, 0.3, 1.0), 0.15, 0.6, (1.0, 0.85, 0.6))     # warm bounce behind
    return out


def render(art, path, eye, look, up=(0, 1, 0), fov=22.0, size=(1600, 900), ss=3, roll_deg=0.0, axis_rot=None, bg=None):
    paper, filt = load(art, "paper_gold"), load(art, "filter_gold")
    W, H = size[0] * ss, size[1] * ss
    eye = np.asarray(eye, float)
    fwd = np.asarray(look, float) - eye
    fwd /= np.linalg.norm(fwd)
    right = np.cross(up, fwd)          # Unity's left-handed screen: looking +z, right is +x
    right /= np.linalg.norm(right)
    upv = np.cross(fwd, right)
    t = math.tan(math.radians(fov) / 2)
    ys, xs = np.mgrid[0:H, 0:W]
    px = (xs + 0.5) / W * 2 - 1
    py = 1 - (ys + 0.5) / H * 2
    d = fwd[None, None] + px[..., None] * t * (W / H) * right + py[..., None] * t * upv
    d = d.reshape(-1, 3)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    # the cigarette's frame: its axis along world z rotated by axis_rot (a 3x3), centred so the stamp is near the origin
    M = np.eye(3) if axis_rot is None else np.asarray(axis_rot)
    o = (eye[None] @ M)            # into the cigarette frame (rows: world -> local with M orthonormal)
    dl = d @ M
    # roll about its own axis (which side faces the eye)
    c, s = math.cos(math.radians(roll_deg)), math.sin(math.radians(roll_deg))
    Rr = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
    o = o @ Rr
    dl = dl @ Rr
    n_pix = dl.shape[0]
    hit_t = np.full(n_pix, np.inf)
    normal = np.zeros((n_pix, 3))
    colour = np.zeros((n_pix, 3))
    metal = np.zeros(n_pix)
    # side: x^2 + y^2 = R^2
    a = dl[:, 0] ** 2 + dl[:, 1] ** 2
    b = 2 * (o[0, 0] * dl[:, 0] + o[0, 1] * dl[:, 1])
    cc = o[0, 0] ** 2 + o[0, 1] ** 2 - R * R
    disc = b * b - 4 * a * cc
    ok = disc > 0
    tt = np.where(ok, (-b - np.sqrt(np.maximum(disc, 0))) / (2 * a + 1e-12), np.inf)
    p = o + dl * tt[:, None]
    side = ok & (tt > 0) & (p[:, 2] >= 0) & (p[:, 2] <= PAPER_END)
    hit_t = np.where(side, tt, hit_t)
    nrm = np.stack([p[:, 0], p[:, 1], np.zeros(n_pix)], 1) / R
    normal[side] = nrm[side]
    u = np.arctan2(p[:, 1], p[:, 0]) / (2 * math.pi)
    on_paper = side & (p[:, 2] >= FILTER_END)
    on_filter = side & (p[:, 2] < FILTER_END)
    colour[on_paper] = sample(paper, u[on_paper], (p[on_paper, 2] - FILTER_END) / 0.049)
    metal[on_paper] = 1.0
    # the SPT stamp: an enamel decal (not metal), CigaretteArt.StampMesh's place and size
    stamp = load(art, "stamp_gold", alpha=True)
    dy = (np.mod(u - STAMP_U + 0.5, 1.0) - 0.5) * 2 * math.pi * R * 1000.0
    dx = (p[:, 2] - FILTER_END) * 1000.0 - STAMP_CENTRE
    on_stamp = on_paper & (np.abs(dx) < STAMP_HX) & (np.abs(dy) < STAMP_HY)
    st = sample(stamp, dx[on_stamp] / (2 * STAMP_HX) + 0.5, dy[on_stamp] / (2 * STAMP_HY) + 0.5)
    al = st[:, 3]
    colour[on_stamp] = st[:, :3] * al[:, None] + colour[on_stamp] * (1 - al[:, None])
    metal[on_stamp] = 1.0 - al
    colour[on_filter] = sample(filt, u[on_filter], p[on_filter, 2] / FILTER_END)
    metal[on_filter] = 0.85
    # the band at the joint: dark lacquer
    band = side & (np.abs(p[:, 2] - FILTER_END) < 0.0006)
    colour[band] = (0.10, 0.08, 0.05)
    metal[band] = 0.3
    # end caps: the filter's face (acetate) at z 0, tobacco at the paper end
    for zc, col, met in ((0.0, (0.92, 0.88, 0.80), 0.0), (PAPER_END, (0.42, 0.26, 0.12), 0.0)):
        tz = (zc - o[0, 2]) / np.where(np.abs(dl[:, 2]) < 1e-9, 1e-9, dl[:, 2])
        q = o + dl * tz[:, None]
        cap = (tz > 0) & (q[:, 0] ** 2 + q[:, 1] ** 2 <= R * R) & (tz < hit_t)
        hit_t = np.where(cap, tz, hit_t)
        normal[cap] = (0, 0, -1 if zc == 0.0 else 1)
        colour[cap] = col
        metal[cap] = met
    hit = np.isfinite(hit_t)
    # shade in the cigarette frame, the environment rotated with it (back to world for env lookups)
    to_world = lambda v: (v @ Rr.T) @ M.T
    nw = to_world(normal)
    dw = d
    refl = dw - 2 * np.sum(dw * nw, 1, keepdims=True) * nw
    cos = np.clip(-np.sum(dw * nw, 1), 0, 1)
    fres = 0.04 + 0.96 * (1 - cos) ** 5
    e = env(refl)
    key = np.array([-0.5, 0.75, -0.45])
    key /= np.linalg.norm(key)
    half = key - dw
    half /= np.linalg.norm(half, axis=1, keepdims=True)
    spec = np.clip(np.sum(nw * half, 1), 0, 1) ** 220 * 6.0
    diffuse = colour * (0.15 + 0.85 * np.clip(nw @ key, 0, 1))[:, None] * 0.8
    metallic = colour * (e + spec[:, None]) + fres[:, None] * e * (1 - colour) * 0.6
    # dielectrics (the enamel stamp, the filter face, tobacco): diffuse plus a clear-coat reflection and highlight
    gloss = fres[:, None] * e * 0.5 + 0.03 * e + (np.clip(np.sum(nw * half, 1), 0, 1) ** 90 * 1.2)[:, None]
    shade = metal[:, None] * metallic + (1 - metal[:, None]) * (diffuse + gloss)
    if bg is None:
        bgc = np.stack([0.012 + 0.03 * (1 - (ys.reshape(-1) / H))] * 3, 1) * np.array([1.0, 0.96, 0.9])
    else:
        bgc = np.tile(np.asarray(bg, float), (n_pix, 1))
    img = np.where(hit[:, None], shade, bgc)
    img = img / (1 + img * 0.35)                                   # soft shoulder
    img = np.clip(img, 0, 1) ** (1 / 2.2)
    img = img.reshape(H, W, 3)
    img = img.reshape(size[1], ss, size[0], ss, 3).mean(axis=(1, 3))
    Image.fromarray((img * 255).astype(np.uint8)).save(path)
    print("wrote", path)


def rot_z(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def rot_y(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


if __name__ == "__main__":
    art, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    # the cigarette lies along world x (its z), filter on the left; the stamp's side (u = GoldStampU) toward the eye
    lay = rot_y(90)              # local z -> world x
    stamp_u = float(sys.argv[3]) if len(sys.argv) > 3 else 0.5
    face = stamp_u * 360.0           # the roll that turns the stamp (u = GoldStampU) to the eye (found by trial: u 0.5 -> 180)
    diag = rot_z(14) @ lay
    for name, eye, look, fov, roll, M in (
            ("hero", (0.030, 0.012, -0.085), (0.036, 0.004, 0.0), 40, face + 18, diag),
            ("stamp_closeup", (0.032, 0.0, -0.05), (0.032, 0.0, 0.0), 18, face, lay),
            ("filter_side", (-0.012, 0.018, -0.06), (0.022, 0.0, 0.0), 34, face + 150, diag)):
        render(art, os.path.join(out, f"golden_{name}.png"), eye, look, fov=fov, roll_deg=roll, axis_rot=M)
