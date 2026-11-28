"""Renders of the golden cigarette from CigaretteArt's maps, for judging its look and the engraved stamp outside the game.

    dotnet run -c Release --project tools/art -- ART
    python -I tools/art/golden_render.py ART OUTDIR [STAMP_U]
    env ONLY=stamp_closeup,fp_scale (some views), STANDARD=1 (also the Standard fallback, indoor)

The cigarette is ray-traced as exact cylinders (filter 0..28.2 mm, paper 28.2..77.2 mm, radius 3.9 mm, its ends as
discs). The paper and filter use the maps the game gets with the Gold Zibbo's shader: paper_gold_game (albedo, alpha =
gloss), paper_gold_normal (DXT5nm: x in alpha, y in green; tangent +u round, bitangent +v along) and filter_gold_game.
Shading: gold reflectance (F0 = the Zibbo's _SpecColor) with a roughness from the gloss (blurred environment lookups),
a Blinn highlight per light, the albedo's diffuse. An approximation of p0/Reflective/Bumped Specular: the game's probes,
lights and shader decide the final look; this shows the engraving, the variation and how the gold reads in three kinds of
light (brief point 6): daylight, a dark room lit only by the lighter's flame, an ordinary lit interior.

Views: hero, stamp close-up, filter side, and fp_scale (the stamp 22 cm from the eye at the game's pixel density: FOV 65,
1440 px tall), per lighting.
"""
import math
import os
import sys

import numpy as np
from PIL import Image

R = 0.0039
FILTER_END, PAPER_END = 0.0282, 0.0282 + 0.049
F0 = np.array([1.0, 0.794, 0.426]) ** 2.2   # lighters_gold _SpecColor (a gamma colour; the game lights in linear)
RNG = np.random.default_rng(7)


def load(art, name, alpha=False):
    for f in os.listdir(art):
        if f.startswith(name + "_") and f.endswith(".rgba") and f[len(name) + 1:-5].replace("x", "").isdigit():
            w, h = map(int, f[len(name) + 1:-5].split("x"))
            a = np.frombuffer(open(os.path.join(art, f), "rb").read(), np.uint8).reshape(h, w, 4)
            return (a if alpha else a[..., :3]).astype(np.float32) / 255.0
    raise FileNotFoundError(name)


def sample(img, u, v):
    """Bilinear, u wrapping, v clamped; rows from v = 0."""
    h, w, c = img.shape
    x = np.mod(u, 1.0) * w - 0.5
    y = np.clip(v * h - 0.5, 0, h - 1.001)
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[:, None]
    fy = (y - y0)[:, None]
    x0 %= w
    x1 = (x0 + 1) % w
    y1 = np.minimum(y0 + 1, h - 1)
    return (img[y0, x0] * (1 - fx) * (1 - fy) + img[y0, x1] * fx * (1 - fy) + img[y1, x0] * (1 - fx) * fy
            + img[y1, x1] * fx * fy)


FLAME = np.array([0.079, -0.004, -0.006])   # set again below with its note


# --- lighting: an environment (radiance by direction, y up) and point/directional lights -------------------------

def box(d, c, size, power, tint):
    c = np.asarray(c, float) / np.linalg.norm(c)
    k = np.clip((d @ c - (1 - size)) / size, 0, 1) ** 2
    return k[:, None] * power * np.asarray(tint)


def env_daylight(d):
    y = d[:, 1]
    sky = (0.55 + 0.9 * np.clip(y, 0, 1))[:, None] * np.array([0.62, 0.78, 1.0])
    horizon = np.exp(-np.abs(y) * 8)[:, None] * np.array([0.9, 0.9, 0.85]) * 0.8
    ground = (0.25 + 0.1 * np.clip(-y, 0, 1))[:, None] * np.array([0.55, 0.47, 0.36])
    out = np.where((y > 0)[:, None], sky + horizon, ground + horizon * 0.6)
    out += box(d, (0.5, 0.65, -0.55), 0.004, 60.0, (1.0, 0.95, 0.85))       # the sun's disc
    return out


def env_dark(d):
    y = d[:, 1]
    out = (0.004 + 0.003 * np.clip(y, 0, 1))[:, None] * np.array([0.6, 0.7, 1.0])
    # the flame itself, seen in the metal (direction from the stamp; a small, very bright source)
    return out + box(d, FLAME - np.array([0.032, 0.0, 0.0]), 0.002, 40.0, (1.0, 0.62, 0.25))


def env_indoor(d):
    y = d[:, 1]
    walls = (0.10 + 0.06 * np.clip(y, 0, 1))[:, None] * np.array([0.95, 0.92, 0.85])
    floor = (0.06 + 0.02 * np.clip(-y, 0, 1))[:, None] * np.array([0.6, 0.55, 0.5])
    out = np.where((y > 0)[:, None], walls, floor)
    out += box(d, (0.15, 1.0, 0.2), 0.03, 7.0, (0.92, 0.97, 1.0))        # a fluorescent strip overhead
    out += box(d, (-1.0, 0.25, 0.3), 0.08, 1.6, (1.0, 0.98, 0.95))       # a window to the left
    return out


# the lighter's flame for the dark room, as at the light-up: at the tip, a little below and toward the eye (world frame,
# the cigarette along +x)
FLAME = np.array([0.079, -0.004, -0.006])
LIGHTS = {
    # environment, [(kind, vector, colour)]; directional vectors point toward the light
    "daylight": (env_daylight, [("dir", (0.5, 0.65, -0.55), (3.2, 3.0, 2.7))]),
    "dark_lighter": (env_dark, [("point", tuple(FLAME), (4.0, 2.2, 0.8))]),
    "indoor": (env_indoor, [("dir", (0.15, 1.0, 0.2), (0.9, 0.95, 1.0)), ("dir", (-1.0, 0.25, 0.3), (0.35, 0.34, 0.32))]),
}


def blurred_env(env, refl, rough, n=20):
    """The environment over a lobe round each reflection direction, as wide as the roughness (jittered samples)."""
    acc = np.zeros_like(refl)
    for _ in range(n):
        dd = refl + RNG.normal(size=refl.shape) * rough[:, None]
        dd /= np.linalg.norm(dd, axis=1, keepdims=True)
        acc += env(dd)
    return acc / n


def render(art, path, eye, look, lighting, up=(0, 1, 0), fov=22.0, size=(1600, 900), ss=3, roll_deg=0.0, axis_rot=None,
           standard=False):
    if standard:
        pg, fg = load(art, "paper_gold"), load(art, "filter_gold")
        paper = np.concatenate([pg, np.full(pg.shape[:2] + (1,), 0.82, np.float32)], 2)
        filt = np.concatenate([fg, np.full(fg.shape[:2] + (1,), 0.62, np.float32)], 2)
        nmap = None
    else:
        paper = load(art, "paper_gold_game", alpha=True)
        filt = load(art, "filter_gold_game", alpha=True)
        nmap = load(art, "paper_gold_normal", alpha=True)
    env, lights = LIGHTS[lighting]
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
    M = np.eye(3) if axis_rot is None else np.asarray(axis_rot)
    c, s = math.cos(math.radians(roll_deg)), math.sin(math.radians(roll_deg))
    Rr = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
    o = (eye[None] @ M) @ Rr
    dl = (d @ M) @ Rr
    to_world = lambda v: (v @ Rr.T) @ M.T
    n_pix = dl.shape[0]
    hit_t = np.full(n_pix, np.inf)
    normal = np.zeros((n_pix, 3))
    albedo = np.zeros((n_pix, 3))
    gloss = np.zeros(n_pix)
    metal = np.zeros(n_pix)
    a = dl[:, 0] ** 2 + dl[:, 1] ** 2
    b = 2 * (o[0, 0] * dl[:, 0] + o[0, 1] * dl[:, 1])
    cc = o[0, 0] ** 2 + o[0, 1] ** 2 - R * R
    disc = b * b - 4 * a * cc
    ok = disc > 0
    tt = np.where(ok, (-b - np.sqrt(np.maximum(disc, 0))) / (2 * a + 1e-12), np.inf)
    p = o + dl * tt[:, None]
    side = ok & (tt > 0) & (p[:, 2] >= 0) & (p[:, 2] <= PAPER_END)
    hit_t = np.where(side, tt, hit_t)
    geo = np.stack([p[:, 0], p[:, 1], np.zeros(n_pix)], 1) / R
    normal[side] = geo[side]
    u = np.arctan2(p[:, 1], p[:, 0]) / (2 * math.pi)
    on_paper = side & (p[:, 2] >= FILTER_END)
    on_filter = side & (p[:, 2] < FILTER_END)
    pv = (p[on_paper, 2] - FILTER_END) / 0.049
    tex = sample(paper, u[on_paper], pv)
    albedo[on_paper] = tex[:, :3]
    gloss[on_paper] = tex[:, 3]
    metal[on_paper] = 1.0
    if nmap is not None:
        nm = sample(nmap, u[on_paper], pv)
        nx = nm[:, 3] * 2 - 1
        ny = nm[:, 1] * 2 - 1
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
        g = geo[on_paper]
        tang = np.stack([-g[:, 1], g[:, 0], np.zeros(len(g))], 1)       # +u round
        bit = np.tile([0.0, 0.0, 1.0], (len(g), 1))                      # +v along
        n = tang * nx[:, None] + bit * ny[:, None] + g * nz[:, None]
        normal[on_paper] = n / np.linalg.norm(n, axis=1, keepdims=True)
    ft = sample(filt, u[on_filter], p[on_filter, 2] / FILTER_END)
    albedo[on_filter] = ft[:, :3]
    gloss[on_filter] = ft[:, 3]
    metal[on_filter] = 1.0
    band = side & (np.abs(p[:, 2] - FILTER_END) < 0.0006)
    albedo[band] = (0.10, 0.08, 0.05)
    gloss[band] = 0.5
    metal[band] = 0.0
    for zc, col in ((0.0, (0.92, 0.88, 0.80)), (PAPER_END, (0.42, 0.26, 0.12))):
        tz = (zc - o[0, 2]) / np.where(np.abs(dl[:, 2]) < 1e-9, 1e-9, dl[:, 2])
        q = o + dl * tz[:, None]
        cap = (tz > 0) & (q[:, 0] ** 2 + q[:, 1] ** 2 <= R * R) & (tz < hit_t)
        hit_t = np.where(cap, tz, hit_t)
        normal[cap] = (0, 0, -1 if zc == 0.0 else 1)
        albedo[cap] = col
        gloss[cap] = 0.1
        metal[cap] = 0.0
    albedo = albedo ** 2.2                    # the textures are sRGB
    hit = np.isfinite(hit_t)
    P = to_world(o + dl * np.where(hit, hit_t, 0)[:, None])
    nw = to_world(normal)
    refl = d - 2 * np.sum(d * nw, 1, keepdims=True) * nw
    cosv = np.clip(-np.sum(d * nw, 1), 0, 1)
    # gloss (p0's alpha; the Zibbo's polish is ~0.4) to a roughness: 0.4 -> ~0.2, 0.1 -> ~0.5
    rough = np.clip(0.62 * (1 - gloss) ** 2.2, 0.04, 0.8)
    spec_f = np.where(metal[:, None] > 0.5, F0[None], 0.04)
    fres = spec_f + (1 - spec_f) * ((1 - cosv) ** 5)[:, None]
    # p0 reads the alpha as gloss AND reflection strength: a dull texel (the cut floors) reflects less, not just blurrier
    strength = np.where(metal > 0.5, np.clip(gloss / 0.42, 0.15, 1.4), 0.5)
    shade = fres * blurred_env(env, refl, rough) * strength[:, None]
    for kind, vec, col in lights:
        if kind == "dir":
            L = np.tile(np.asarray(vec, float) / np.linalg.norm(vec), (n_pix, 1))
            att = np.ones(n_pix)
        else:
            Lv = np.asarray(vec, float)[None] - P
            dist = np.linalg.norm(Lv, axis=1)
            L = Lv / dist[:, None]
            att = 0.0009 / np.maximum(dist, 0.004) ** 2          # ~1 at 3 cm
        ndl = np.clip(np.sum(nw * L, 1), 0, 1)
        Hh = L - d
        Hh /= np.linalg.norm(Hh, axis=1, keepdims=True)
        expo = 2.0 / np.maximum(rough, 0.04) ** 2
        blinn = np.clip(np.sum(nw * Hh, 1), 0, 1) ** expo * (expo + 8) / (8 * math.pi)
        lc = np.asarray(col)[None] * (att * ndl)[:, None]
        shade += lc * (albedo * 0.35 / math.pi + fres * (blinn * strength)[:, None] * 0.25)
    shade += albedo * env(nw) * 0.1
    bgc = np.stack([0.01 + 0.02 * (1 - (ys.reshape(-1) / H))] * 3, 1) * np.array([1.0, 0.96, 0.9])
    if lighting == "daylight":
        bgc = np.array([0.35, 0.42, 0.5])[None] * (0.8 + 0.2 * (1 - ys.reshape(-1)[:, None] / H))
    img = np.where(hit[:, None], shade, bgc)
    img = img / (1 + img * 0.45)
    img = np.clip(img, 0, 1) ** (1 / 2.2)
    img = img.reshape(H, W, 3).reshape(size[1], ss, size[0], ss, 3).mean(axis=(1, 3))
    Image.fromarray((img * 255).astype(np.uint8)).save(path)
    print("wrote", path, flush=True)


def rot_z(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def rot_y(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


if __name__ == "__main__":
    art, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    lay = rot_y(90)              # local z -> world x: the cigarette along world x, filter on the left
    stamp_u = float(sys.argv[3]) if len(sys.argv) > 3 else 0.055
    face = (1.0 - stamp_u) * 360.0   # the roll that turns u = stamp_u to the eye
    diag = rot_z(14) @ lay
    # the game's pixel density for the 340 px tall fp_scale view: FOV 65 over 1440 px
    fp_fov = 2 * math.degrees(math.atan(340 / 1440 * math.tan(math.radians(32.5))))
    shots = [
        ("hero", (0.030, 0.012, -0.085), (0.036, 0.004, 0.0), 40, face + 18, diag, (1600, 900), 3),
        ("stamp_closeup", (0.032, 0.0, -0.05), (0.032, 0.0, 0.0), 18, face, lay, (1600, 900), 3),
        ("filter_side", (-0.012, 0.018, -0.06), (0.022, 0.0, 0.0), 34, face + 150, diag, (1600, 900), 3),
        ("fp_scale", (0.032, 0.0, -0.22), (0.032, 0.0, 0.0), fp_fov, face, lay, (600, 340), 4),
    ]
    only = os.environ.get("ONLY")
    for lighting in LIGHTS:
        for name, eye, look, fov, roll, M, size, ss in shots:
            if only and name not in only.split(","):
                continue
            render(art, os.path.join(out, f"golden_{lighting}_{name}.png"), eye, look, lighting, fov=fov, size=size, ss=ss,
                   roll_deg=roll, axis_rot=M)
    if os.environ.get("STANDARD"):
        for name, eye, look, fov, roll, M, size, ss in shots[:2]:
            render(art, os.path.join(out, f"golden_standard_{name}.png"), eye, look, "indoor", fov=fov, size=size, ss=ss,
                   roll_deg=roll, axis_rot=M, standard=True)
