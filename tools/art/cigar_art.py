"""Paints the cigars' and cigar boxes' textures (all original: nothing traced from a photo, a scan or a real brand).

    dotnet run -c Release --project tools/art -- cigars OUT
    python -I tools/art/cigar_art.py OUT [--only leaf|robusto|panetela|gavan|dozor]

Reads OUT/cigars.json (the layout the client's own code lays out) and writes src/Smoker.Client/Cigars/Art, embedded in the DLL
so the art and the layout it was painted to always go together:
  leaf.*              the wrapper leaf, once round (u, repeats) by once along (v)
  trim_<cigar>.*      its band, its foot and its cut head
  box_<design>.*      the box's sheet
each as _color.jpg, _gloss.png (what the game's shader reads from the colour's alpha) and _normal.png.
"""
import argparse
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy.ndimage import gaussian_filter, map_coordinates

ap = argparse.ArgumentParser()
ap.add_argument("out")
ap.add_argument("--only")
A = ap.parse_args()
J = json.load(open(os.path.join(A.out, "cigars.json"), encoding="utf-8"))
ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "src", "Smoker.Client", "Cigars", "Art")
os.makedirs(ART, exist_ok=True)
FONTS = "C:/Windows/Fonts/"
SERIF, SERIF_B, SANS_B, SCRIPT = "times.ttf", "timesbd.ttf", "arialbd.ttf", "georgiaz.ttf"


# --- noise and surfaces ------------------------------------------------------------------------------------------------
def noise(h, w, sy, sx, seed, wrap=True):
    """Smooth noise about 0 with unit spread, features sy by sx pixels."""
    # made coarse and scaled up along an axis it is smooth on (3 samples to a spread are plenty), as blurring full size is slow
    fy, fx = max(1, int(sy / 3)), max(1, int(sx / 3))
    lh, lw = max(4, math.ceil(h / fy)), max(4, math.ceil(w / fx))
    n = np.random.default_rng(seed).standard_normal((lh, lw)).astype(np.float32)
    n = gaussian_filter(n, (sy * lh / h, sx * lw / w), mode="wrap" if wrap else "reflect")
    if (lh, lw) != (h, w):
        pad = 3
        n = np.pad(n, pad, mode="wrap" if wrap else "reflect")
        n = np.asarray(Image.fromarray(n).resize((w, h), Image.BICUBIC, box=(pad, pad, pad + lw, pad + lh)))
    return (n - n.mean()) / (n.std() + 1e-9)


def fbm(h, w, s, seed, octaves=4):
    return sum(noise(h, w, max(0.6, s / 2 ** o), max(0.6, s / 2 ** o), seed + o) / 2 ** o for o in range(octaves)) / 1.6


def ramp(t, stops):
    t = np.clip(t, 0, 1)
    xs = [s[0] for s in stops]
    return np.stack([np.interp(t, xs, [s[1][k] for s in stops]) for k in range(3)], -1)


def wood(w, h, ppm, seed, stops, along="x", figure=1.0):
    """Planed wood, `ppm` pixels to the millimetre, its grain along x or y: (colour 0..255, height in mm)."""
    if along == "y":
        c, z = wood(h, w, ppm, seed, stops, "x", figure)
        return c.transpose(1, 0, 2), z.T
    y, x = np.mgrid[0:h, 0:w] / ppm
    rng = np.random.default_rng(seed)
    # flat-sawn growth rings: a slow bend of the lines, closer together to one side
    bend = noise(h, w, 9 * ppm, 40 * ppm, seed + 1, False) * 3.4 * figure + noise(h, w, 3 * ppm, 18 * ppm, seed + 2, False) * 0.35
    ring = (y + bend) / 3.1 + 0.55 * noise(h, w, 5 * ppm, 90 * ppm, seed + 6, False) + rng.random() * 9
    saw = ring % 1.0
    ring = saw ** 2.2 * (1 - np.clip((saw - 0.93) / 0.07, 0, 1))
    fibre = noise(h, w, 0.12 * ppm, 7 * ppm, seed + 3, False)
    pores = np.clip(noise(h, w, 0.09 * ppm, 1.6 * ppm, seed + 4, False) - 1.5, 0, 2)
    cloud = noise(h, w, 14 * ppm, 22 * ppm, seed + 5, False)
    c = ramp(0.47 + 0.15 * (0.5 - ring) + 0.065 * fibre + 0.07 * cloud - 0.16 * pores, stops)
    return c, 0.010 * fibre - 0.035 * pores - 0.012 * ring


CEDAR = [(0.0, (74, 42, 24)), (0.3, (128, 80, 48)), (0.5, (163, 109, 68)), (0.75, (189, 135, 90)), (1.0, (208, 160, 114))]
RED_WOOD = [(0.0, (16, 7, 5)), (0.35, (42, 17, 11)), (0.55, (66, 27, 16)), (0.8, (91, 40, 23)), (1.0, (116, 55, 31))]


def normal_map(height_mm, ppm, strength=1.0, wrap=False):
    """Tangent-space, green up (v up), from a height in mm. Rows top-down."""
    pad = (lambda a, ax: (np.roll(a, -1, ax) - np.roll(a, 1, ax)) / 2) if wrap else (lambda a, ax: np.gradient(a, axis=ax))
    dx, dy = pad(height_mm, 1) * ppm * strength, np.gradient(height_mm, axis=0) * ppm * strength
    n = np.stack([-dx, dy, np.ones_like(dx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n


def save(name, colour, gloss, normal, quality=93, normal_size=None):
    Image.fromarray(np.clip(colour, 0, 255).astype(np.uint8)).save(f"{ART}/{name}_color.jpg", quality=quality, subsampling=0, optimize=True)
    g = Image.fromarray(np.clip(gloss * 255, 0, 120).astype(np.uint8))
    g.resize((g.width // 2, g.height // 2), Image.BOX).save(f"{ART}/{name}_gloss.png", optimize=True)
    n = Image.fromarray(np.clip(normal * 127.5 + 128, 0, 255).astype(np.uint8))
    if normal_size:
        n = n.resize(normal_size, Image.BOX)
    n.save(f"{ART}/{name}_normal.jpg", quality=92, subsampling=0, optimize=True)
    sizes = [os.path.getsize(f"{ART}/{name}_{k}") // 1024 for k in ("color.jpg", "gloss.png", "normal.jpg")]
    print(f"{name}: {colour.shape[1]}x{colour.shape[0]}, {'/'.join(map(str, sizes))} KB")


# --- the wrapper leaf ----------------------------------------------------------------------------------------------------
def leaf():
    """62 x 114 mm of rolled wrapper, natural brown (a profile's Wrapper tints it): the leaf goes round in a spiral of overlapping
    turns, its side veins running across at a slant, over an oily, faintly toothy skin."""
    W, H, SS = 512, 1024, 2
    w, h = W * SS, H * SS
    ppm = w / 62.3
    v, u = np.mgrid[0:h, 0:w].astype(float)
    u, v = u / w, 1 - v / h                    # v up: 0 at the cap's edge
    mm = v * 113.5
    # the overlaps: one spiral line, a turn every 34 mm; `turn` runs 0..1 across the strip of leaf between two of them
    wander = (noise(h, w, 60 * SS, 60 * SS, 5) * 0.012)
    s = mm / 34.0 + u + wander
    turn = s % 1.0
    strip = np.floor(s).astype(int)
    height = 0.055 * np.exp(-turn * 34 / 1.1) - 0.02 * np.exp(-(1 - turn) * 34 / 0.35)
    # veins: branches leaving the strip's edge at a slant, thinning as they go
    vein = np.zeros((h, w))
    rng = np.random.default_rng(11)
    warp = noise(h, w, 22 * SS, 22 * SS, 21) * 1.5 + noise(h, w, 7 * SS, 7 * SS, 22) * 0.28
    around = u * 62.3
    for k in range(-1, 6):
        at = strip == k
        for i in range(-3, 14):
            start = i * 8.3 + rng.uniform(-2.2, 2.2) + k * 3.1
            slant = rng.uniform(0.85, 1.15)
            size = rng.uniform(0.45, 1.0)
            d = around - (start + turn * 34 * slant * 0.62 - 6) + warp
            d = (d + 31.15) % 62.3 - 31.15
            width = 0.26 * size * (1.15 - 0.75 * turn)
            vein = np.maximum(vein, at * size * (1.1 - 0.8 * turn) * np.exp(-(d / width) ** 2))
    small = np.clip(noise(h, w, 1.1 * SS, 5 * SS, 31) - 1.35, 0, 1.4) * 0.22       # the fine net between them
    tooth = noise(h, w, 0.7 * SS, 0.7 * SS, 41)
    blotch = fbm(h, w, 46 * SS, 51, 5)
    streak = noise(h, w, 26 * SS, 3.2 * SS, 61)
    each = np.array([0.0, 0.035, -0.03, 0.02, -0.015, 0.03, 0.0, 0.0])[np.clip(strip + 1, 0, 7)]
    t = 0.50 + 0.105 * blotch + 0.035 * streak + 0.017 * tooth + each - 0.10 * vein + 0.05 * np.roll(vein, 3 * SS, 1) - 0.05 * small
    t -= 0.24 * np.exp(-(1 - turn) * 34 / 0.5) + 0.08 * np.exp(-(1 - turn) * 34 / 3.0)       # the shadow at an overlap
    spots = np.clip(noise(h, w, 2.2 * SS, 2.2 * SS, 71) - 2.7, 0, 1)
    t += 0.28 * spots                                                                          # sun flecks
    c = ramp(t, [(0.0, (33, 17, 10)), (0.3, (77, 42, 23)), (0.5, (112, 66, 37)), (0.7, (142, 90, 53)), (1.0, (182, 131, 86))])
    height += 0.045 * vein + 0.012 * small + 0.0035 * tooth + 0.012 * blotch
    # the cap's edge lies over it at the head end
    c *= (1 - 0.40 * np.exp(-v * 113.5 / 0.30))[..., None]
    # dry and dark at the foot's edge, where it was cut
    c *= (1 - 0.25 * np.clip((v - 0.992) / 0.008, 0, 1))[..., None]
    gloss = 0.105 + 0.03 * blotch - 0.02 * vein + 0.012 * tooth
    n = normal_map(height, ppm, 1.0, True)

    def down(a):
        return a.reshape(H, SS, W, SS, -1).mean((1, 3)).squeeze()
    save("leaf", down(c), down(gloss), down(n))


# --- drawing in millimetres ------------------------------------------------------------------------------------------------
class Sheet:
    """A side being painted, in mm from its top left, over-sampled. Layers of ink are masks: colour, how shiny, how raised."""

    def __init__(self, w_mm, h_mm, px_w, px_h, ss=3):
        self.w, self.h, self.px, self.ss = w_mm, h_mm, (px_w, px_h), ss
        self.W, self.H = px_w * ss, px_h * ss
        self.k = self.W / w_mm
        self.c = np.zeros((self.H, self.W, 3))
        self.g = np.full((self.H, self.W), 0.05)
        self.z = np.zeros((self.H, self.W))

    def mask(self, draw):
        im = Image.new("L", (self.W, self.H), 0)
        draw(ImageDraw.Draw(im))
        return np.asarray(im, float) / 255

    def ink(self, m, colour, gloss=None, raise_mm=0.0, alpha=1.0):
        a = (m * alpha)[..., None]
        self.c = self.c * (1 - a) + np.asarray(colour, float) * a
        if gloss is not None:
            self.g = self.g * (1 - a[..., 0]) + gloss * a[..., 0]
        self.z += raise_mm * m

    def rect(self, x0, y0, x1, y1, r=0.0):
        k = self.k
        return self.mask(lambda d: d.rounded_rectangle((x0 * k, y0 * k, x1 * k, y1 * k), r * k, fill=255))

    def frame(self, x0, y0, x1, y1, t, r=0.0):
        return np.clip(self.rect(x0, y0, x1, y1, r) - self.rect(x0 + t, y0 + t, x1 - t, y1 - t, max(0, r - t)), 0, 1)

    def text(self, s, x, y, size, font=SERIF_B, spacing=0.0, stretch=1.0, angle=0.0):
        """Centred on x, y; `size` the capitals' height, mm."""
        k = self.k
        f = ImageFont.truetype(FONTS + font, max(4, int(size * k / 0.68)))
        widths = [f.getlength(ch) + spacing * k for ch in s]
        im = Image.new("L", (int(sum(widths) + 4 * k), int(size * k * 2.4)), 0)
        d = ImageDraw.Draw(im)
        cx = 2 * k
        for ch, cw in zip(s, widths):
            d.text((cx, im.height / 2 + size * k / 2), ch, font=f, fill=255, anchor="ls")
            cx += cw
        im = im.resize((max(1, int(im.width * stretch)), im.height), Image.LANCZOS)
        if angle:
            im = im.rotate(angle, expand=True, resample=Image.BICUBIC)
        out = Image.new("L", (self.W, self.H), 0)
        out.paste(im, (int(x * k - im.width / 2 + spacing * k * stretch / 2), int(y * k - im.height / 2)))
        return np.asarray(out, float) / 255

    def arc_text(self, s, x, y, radius, size, middle=90.0, font=SERIF_B, spacing=0.0, inside=False):
        """Lettering round a circle, centred at `middle` degrees (90 the top); inside: along the bottom, reading left to right."""
        k = self.k
        f = ImageFont.truetype(FONTS + font, max(4, int(size * k / 0.68)))
        widths = [f.getlength(ch) / k + spacing for ch in s]
        out = np.zeros((self.H, self.W))
        at = -sum(widths) / 2
        for ch, cw in zip(s, widths):
            turn = math.degrees((at + cw / 2) / radius)
            a = middle - turn if not inside else middle + turn
            px, py = x + radius * math.cos(math.radians(a)), y - radius * math.sin(math.radians(a))
            im = Image.new("L", (int(size * k * 3), int(size * k * 3)), 0)
            ImageDraw.Draw(im).text((im.width / 2, im.height / 2 + size * k / 2), ch, font=f, fill=255, anchor="ms")
            im = im.rotate((a - 90) if not inside else (a + 90), resample=Image.BICUBIC)
            o = Image.new("L", (self.W, self.H), 0)
            o.paste(im, (int(px * k - im.width / 2), int(py * k - im.height / 2)))
            out = np.maximum(out, np.asarray(o, float) / 255)
            at += cw
        return out

    def done(self):
        ss, (w, h) = self.ss, self.px

        def down(a):
            return a.reshape(h, ss, w, ss, -1).mean((1, 3)).squeeze()
        return down(self.c), down(self.g), down(self.z), self.k / ss


def anchor(s, x, y, r):
    """An admiralty anchor, 2r tall, in a mask."""
    k = s.k

    def draw(d):
        def P(a, b):
            return ((x + a * r) * k, (y + b * r) * k)
        t = 0.105 * r * k
        d.ellipse((*P(-0.17, -1.0), *P(0.17, -0.66)), outline=255, width=int(0.075 * r * k))
        d.line((P(0, -0.66), P(0, 0.86)), fill=255, width=int(2 * t))
        d.line((P(-0.40, -0.46), P(0.40, -0.46)), fill=255, width=int(1.6 * t))
        for e in (-1, 1):
            d.ellipse((*P(e * 0.42 - 0.075, -0.535), *P(e * 0.42 + 0.075, -0.385)), fill=255)
        d.arc((*P(-0.70, -0.50), *P(0.70, 0.90)), 18, 162, fill=255, width=int(2.1 * t))
        for e in (-1, 1):
            d.polygon((P(e * 0.86, 0.18), P(e * 0.44, 0.36), P(e * 0.76, 0.62)), fill=255)
        d.polygon((P(-0.13, 0.80), P(0.13, 0.80), P(0, 1.0)), fill=255)
    return s.mask(draw)


def laurel(s, x, y, r, leaves=11):
    k = s.k

    def draw(d):
        for e in (-1, 1):
            for i in range(leaves):
                a = math.radians(-78 + i * 128 / (leaves - 1))
                cx, cy = x + e * r * math.cos(a), y - r * math.sin(a)
                for side in (-1, 1):
                    dirn = a + math.pi / 2 + side * 0.55
                    L, B = 0.20 * r, 0.052 * r
                    ux, uy = math.cos(dirn), math.sin(dirn)
                    pts = []
                    for q in range(13):
                        t = q / 12
                        pts.append((t * L, B * math.sin(math.pi * t)))
                    for q in range(13):
                        t = 1 - q / 12
                        pts.append((t * L, -B * math.sin(math.pi * t)))
                    d.polygon([((cx + e * (p * ux - o * uy)) * k, (cy - (p * uy + o * ux)) * k) for p, o in pts], fill=255)
            d.arc(((x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k), -50 if e > 0 else 102, 78 if e > 0 else 230, fill=255, width=max(1, int(0.018 * r * k)))
    return s.mask(draw)


def tower(s, x, y, r):
    """The Dozor mark: a watchtower throwing two beams."""
    k = s.k

    def draw(d):
        def P(a, b):
            return ((x + a * r) * k, (y + b * r) * k)
        for e in (-1, 1):
            d.polygon((P(e * 0.16, -0.52), P(e * 1.0, -0.86), P(e * 1.0, -0.40)), fill=150)
            d.line((P(e * 0.20, -0.22), P(e * 0.42, 0.95)), fill=255, width=int(0.075 * r * k))
        for a, b in ((-0.10, 0.27), (0.27, 0.62), (0.62, 0.95)):
            wa, wb = 0.22 + 0.19 * (a + 0.1) , 0.22 + 0.19 * (b + 0.1)
            d.line((P(-wa, a), P(wb, b)), fill=255, width=int(0.04 * r * k))
            d.line((P(wa, a), P(-wb, b)), fill=255, width=int(0.04 * r * k))
            d.line((P(-wb, b), P(wb, b)), fill=255, width=int(0.045 * r * k))
        d.rectangle((*P(-0.32, -0.28), *P(0.32, -0.18)), fill=255)
        d.rectangle((*P(-0.22, -0.66), *P(0.22, -0.28)), fill=255)
        d.rectangle((*P(-0.13, -0.58), *P(0.13, -0.40)), fill=0)
        d.polygon((P(-0.34, -0.64), P(0.34, -0.64), P(0, -1.0)), fill=255)
    return s.mask(draw)


GOLD, GOLD_DARK = (196, 152, 74), (122, 86, 34)
CREAM, OXBLOOD, NAVY = (229, 212, 176), (104, 24, 22), (24, 38, 58)


def paper_grain(s, seed, amount=5):
    s.c += (noise(s.H, s.W, 1.2, 1.2, seed, False) * amount * 0.5 + noise(s.H, s.W, 9, 9, seed + 1, False) * amount * 0.6)[..., None]
    s.z += noise(s.H, s.W, 1.6, 1.6, seed + 2, False) * 0.0025


def worn(s, seed, edges=1.0, bare=None, sides="lrtb"):
    """What handling leaves: rubbed edges showing what is under the ink, hairline scratches, grime toward the edges."""
    y, x = np.mgrid[0:s.H, 0:s.W] / s.k
    far = [d for c, d in (("l", x), ("r", s.w - x), ("t", y), ("b", s.h - y)) if c in sides]
    if far:
        d = np.minimum.reduce(far)
        n = fbm(s.H, s.W, 3.2 * s.k, seed, 5)
        rub = np.clip((0.55 * edges + 0.55 * edges * n - d) / 0.35, 0, 1)
        s.ink(rub, bare or (176, 140, 98), 0.04, -0.02, 0.8)
        s.c *= (1 - 0.26 * np.exp(-d / 3.0) * np.clip(0.75 + 0.35 * fbm(s.H, s.W, 8 * s.k, seed + 7, 4), 0, 1.3))[..., None]
    rng = np.random.default_rng(seed + 3)

    def scratches(dr):
        for _ in range(int(s.w * s.h / 420) + 1):
            x0, y0, a, l = rng.uniform(0, s.w), rng.uniform(0, s.h), rng.uniform(0, math.pi), rng.uniform(2, 14)
            dr.line((x0 * s.k, y0 * s.k, (x0 + l * math.cos(a)) * s.k, (y0 + l * math.sin(a)) * s.k), fill=int(rng.uniform(50, 170)), width=max(1, int(0.07 * s.k)))
    m = s.mask(scratches)
    s.ink(m, bare or (190, 160, 120), None, -0.012, 0.4)
    s.c *= (1 + 0.035 * fbm(s.H, s.W, 16 * s.k, seed + 9, 4))[..., None]


# --- the trims: bands, feet, cut heads ---------------------------------------------------------------------------------------
def tobacco(size, seed):
    """Bunched filler seen end-on: crumpled leaf edges packed together with dark gaps, the binder and wrapper rolled round it."""
    y, x = (np.mgrid[0:size, 0:size] + 0.5) / size * 2 - 1
    r, a = np.hypot(x, y), np.arctan2(y, x)

    def ridges(s1, s2, sd):
        # thin crests where smooth noise crosses zero: the edges of folded leaves
        n = noise(size, size, size * s1, size * s2, sd) + 0.35 * noise(size, size, size * 0.022, size * 0.022, sd + 50)
        return np.exp(-(n / 0.20) ** 2)
    edge = np.maximum.reduce([ridges(0.05, 0.085, seed), 0.85 * ridges(0.075, 0.04, seed + 1), 0.7 * ridges(0.03, 0.045, seed + 2)])
    lump = noise(size, size, size * 0.05, size * 0.05, seed + 3)
    gap = np.clip(noise(size, size, size * 0.028, size * 0.034, seed + 4) - 0.85, 0, 1.2)
    grain = noise(size, size, 1.0, 1.0, seed + 5)
    each = noise(size, size, size * 0.018, size * 0.018, seed + 6)
    t = 0.30 + 0.30 * edge + 0.07 * lump + 0.09 * each + 0.05 * grain - 0.32 * gap * (1 - 0.6 * edge)
    ring = np.clip((r - 0.885) / 0.02, 0, 1)
    turns = 0.5 + 0.5 * np.cos(r * 95 + a + 0.5 * lump)
    t = t * (1 - ring) + ring * (0.24 + 0.30 * turns + 0.04 * grain)
    c = ramp(t, [(0.0, (15, 8, 5)), (0.25, (54, 30, 17)), (0.5, (104, 64, 36)), (0.75, (146, 98, 58)), (1.0, (184, 136, 86))])
    return c, 0.035 * np.ones_like(t), (0.22 * edge + 0.10 * lump - 0.25 * gap) * (1 - ring) + 0.08 * turns * ring


def cap_leaf(size, seed, tint, across_mm):
    """The round of leaf over the head, seen flat: a few slanting veins, one laid edge winding in to the middle."""
    y, x = (np.mgrid[0:size, 0:size] + 0.5) / size * 2 - 1
    r, a = np.hypot(x, y), np.arctan2(y, x)
    blotch, tooth = fbm(size, size, size * 0.12, seed, 4), noise(size, size, 1.0, 1.0, seed + 1)
    warp = noise(size, size, size * 0.10, size * 0.10, seed + 2) * 0.05
    vein = np.zeros((size, size))
    for i in range(-4, 5):
        d = (x * 0.80 + y * 0.60) - i * 0.27 + warp
        vein = np.maximum(vein, (0.5 + 0.5 * ((i * 7) % 3) / 2) * np.exp(-(d / 0.016) ** 2))
    wind = 0.30 + 0.62 * ((a / (2 * math.pi) + 0.62) % 1.0)                # the flag's spiral edge
    d = (r - wind) * across_mm / 2
    lap = np.exp(-(np.clip(d, 0, None) / 0.22) ** 2) * (d > 0)
    t = 0.50 + 0.08 * blotch + 0.02 * tooth - 0.08 * vein - 0.15 * lap - 0.10 * np.clip((r - 0.95) / 0.05, 0, 1)
    c = ramp(t, [(0.0, (33, 17, 10)), (0.3, (77, 42, 23)), (0.5, (112, 66, 37)), (0.7, (142, 90, 53)), (1.0, (182, 131, 86))]) * np.asarray(tint)
    return c, 0.115 + 0.02 * blotch - 0.02 * vein, 0.045 * vein + 0.045 / (1 + np.exp(np.clip(d / 0.06, -40, 40))) + 0.0035 * tooth


def trim(cigar):
    p = J["cigars"][cigar]
    W, H = 1024, 512
    col, glo, nor = np.zeros((H, W, 3)), np.full((H, W), 0.04), np.zeros((H, W, 3))
    nor[..., 2] = 1

    def put(rect, c, g, z, ppm):
        x, y = round(rect[0] * W), round((1 - rect[1] - rect[3]) * H)
        h, w = c.shape[:2]
        col[y:y + h, x:x + w], glo[y:y + h, x:x + w], nor[y:y + h, x:x + w] = c, g, normal_map(z, ppm)

    T = J["trim"]
    around = 2 * math.pi * p["radius"] * 1000
    tall = 2 * p["medallion"] * 1000
    s = Sheet(around, tall, W, H // 2)
    y, x = np.mgrid[0:s.H, 0:s.W]
    half = np.interp((x + 0.5) / s.W, np.linspace(0, 1, len(p["bandHalf"])), p["bandHalf"]) * 1000
    off = np.abs((y + 0.5) / s.k - tall / 2)                  # mm from the band's middle line
    inner = half - off                                          # mm in from its cut edge
    gavan = cigar == "robusto"
    ground, second = (OXBLOOD, NAVY) if gavan else ((22, 22, 24), (52, 14, 14))
    s.c[:] = ground
    s.g[:] = 0.16
    line = lambda a, b: np.clip((inner - a) * s.k + 0.5, 0, 1) * np.clip((b - inner) * s.k + 0.5, 0, 1)
    s.ink(np.clip((0.75 - inner) * s.k, 0, 1), GOLD, 0.40, 0.03)
    s.ink(line(1.05, 1.22), GOLD, 0.40, 0.02)
    # beads in the gold edge, engraving on the ground either side of the medallion
    beads = (np.hypot(((x / s.k) % 1.0) - 0.5, inner - 0.38) < 0.17).astype(float)
    s.ink(beads, GOLD_DARK, 0.3, -0.02)
    cx, cy = around / 2, tall / 2
    far = np.abs(x / s.k - cx)
    engrave = (np.sin((x / s.k) * 9.0) * np.sin((y / s.k) * 9.0) > 0.35) * (inner > 1.35) * (far > tall * 0.355 + 13.5)
    s.ink(engrave.astype(float), GOLD_DARK, 0.3, 0.008, 0.75)
    disc = np.hypot(x / s.k - cx, y / s.k - cy)
    R = tall * 0.355
    s.ink(np.clip((R + 0.55 - disc) * s.k, 0, 1), GOLD, 0.42, 0.03)
    s.ink(np.clip((R - disc) * s.k, 0, 1), second, 0.18, -0.02)
    s.ink(np.clip((R - 0.45 - disc) * s.k, 0, 1) * np.clip((disc - R + 0.62) * s.k, 0, 1), GOLD, 0.42, 0.02)
    s.ink((anchor if gavan else tower)(s, cx, cy, R * 0.70), GOLD, 0.42, 0.04)
    word = ("ГАВАНЬ", "GAVAN") if gavan else ("ДОЗОР", "DOZOR")
    cap = p["bandHalf"][0] * 1000 * 0.45
    f = ImageFont.truetype(FONTS + SERIF_B, 200)
    for e, w_ in ((-1, word[0]), (1, word[1])):
        long = f.getlength(w_) / 200 * cap / 0.68 + 0.12 * len(w_)
        s.ink(s.text(w_, cx + e * (R + 1.5 + long / 2), cy, cap, SERIF_B, 0.12), GOLD, 0.42, 0.03)
    paper_grain(s, 300 + len(cigar), 5)
    # the overlap underneath: the paper's end, a hair darker beside it
    seam = np.clip(1 - (x / s.k) / 0.5, 0, 1)
    s.c *= (1 - 0.45 * seam ** 2)[..., None]
    c, g, z, ppm = s.done()
    put(T["band"], c, g, z, ppm)
    for k, seed in (("foot", 7), ("cut", 19)):
        size = round(T[k][2] * W)
        c, g, z = tobacco(size, seed + len(cigar))
        if k == "cut":
            c = c * 0.8
        put(T[k], c, g, z, size / (2000 * p["radius"]))
    size = round(T["cap"][2] * W)
    put(T["cap"], *cap_leaf(size, 31 + len(cigar), p["wrapper"], 28.0), size / 28.0)
    save("trim_" + cigar, col, glo, nor)


# --- the boxes ----------------------------------------------------------------------------------------------------------------
class Box:
    def __init__(self, name):
        self.name, self.b = name, J["boxes"][name]
        self.S = self.b["sheet"]
        self.col = np.zeros((self.S, self.S, 3))
        self.glo = np.full((self.S, self.S), 0.05)
        self.nor = np.zeros((self.S, self.S, 3))
        self.nor[..., 2] = 1
        self.fill = np.zeros((self.S, self.S), bool)

    def side(self, name, ss=2):
        r, (w, h) = self.b["sides"][name]["rect"], self.b["sides"][name]["size"]
        # whole pixels, a couple past the rectangle's edge so nothing else bleeds in
        x0, x1 = math.floor(r[0] * self.S) - 1, math.ceil((r[0] + r[2]) * self.S) + 1
        y0, y1 = math.floor((1 - r[1] - r[3]) * self.S) - 1, math.ceil((1 - r[1]) * self.S) + 1
        k = r[2] * self.S / (w * 1000)
        s = Sheet((x1 - x0) / k, (y1 - y0) / k, x1 - x0, y1 - y0, ss)
        s.at, s.real = (x0, y0), (w * 1000, h * 1000)
        return s

    def put(self, s):
        c, g, z, ppm = s.done()
        x, y = s.at
        h, w = g.shape
        self.col[y:y + h, x:x + w], self.glo[y:y + h, x:x + w], self.nor[y:y + h, x:x + w] = c, g, normal_map(z, ppm)
        self.fill[y:y + h, x:x + w] = True

    def save(self):
        # the gutters take their neighbours' colour, so the smaller mip levels don't darken the edges
        a = self.fill.astype(float)
        blur, weight = np.stack([gaussian_filter(self.col[..., k] * a, 6) for k in range(3)], -1), gaussian_filter(a, 6)
        out = np.where(self.fill[..., None], self.col, blur / np.maximum(weight, 1e-4)[..., None])
        save("box_" + self.name, out, self.glo, self.nor, 91, (self.S // 2, self.S // 2))


def grained(s, seed, stops, along, gloss, figure=1.0):
    c, z = wood(s.W, s.H, s.k, seed, stops, along, figure)
    s.c, s.z = c, z
    s.g[:] = gloss


def metal(b):
    s = b.side("Metal")
    n = noise(s.H, s.W, 0.05 * s.k, 2.5 * s.k, 501, False)
    s.c[:] = (171, 128, 62)
    s.c += (n * 9 + fbm(s.H, s.W, 3 * s.k, 502, 4) * 12)[..., None]
    s.g[:] = 0.40
    s.z += n * 0.003
    b.put(s)


EDGE = 5.2      # mm, the printed edging paper on each face


def edging(s, sides, seed):
    """The strip of printed paper folded over a wooden box's edges: a cream ground, a rope border, anchors and lozenges."""
    k = s.k
    y, x = np.mgrid[0:s.H, 0:s.W] / k
    w, h = s.w, s.h
    dist = {"l": x, "r": w - x, "t": y, "b": h - y}
    order = [c for c in "lrtb" if c in sides]
    d = np.minimum.reduce([dist[c] for c in order])
    which = np.argmin(np.stack([dist[c] for c in order]), 0)
    along = np.choose(which, [np.where(np.isin(c, ("l", "r")), y - h / 2, x - w / 2) if False else (y - h / 2 if c in "lr" else x - w / 2) for c in order])
    tear = EDGE + 0.10 * noise(s.H, s.W, 1.2 * k, 1.2 * k, seed, False)
    on = np.clip((tear - d) * k, 0, 1)
    s.z = s.z * (1 - on) + on * 0.05
    s.ink(on, CREAM, 0.10)
    s.ink(on * (np.abs(d - 2.45) < 1.62), OXBLOOD, 0.13)
    pitch = 7.0
    m = (along + pitch * 50) % pitch - pitch / 2
    cell = np.floor((along + pitch * 50) / pitch).astype(int)
    dd = d - 2.45
    loz = np.clip((1.18 - (np.abs(m) * 0.62 + np.abs(dd))) * k, 0, 1)
    s.ink(on * loz, GOLD, 0.34, 0.012)
    s.ink(on * np.clip((0.62 - (np.abs(m) * 0.62 + np.abs(dd))) * k, 0, 1), np.where((cell % 2)[..., None] == 0, NAVY, OXBLOOD), 0.13)
    for e in (-1, 1):
        s.ink(on * np.clip((0.34 - np.hypot(np.abs(m) - pitch / 2, dd - e * 0.62)) * k, 0, 1), GOLD, 0.34, 0.012)
    s.ink(on * (np.abs(np.abs(d - 2.45) - 1.62) < 0.13), GOLD, 0.36, 0.012)
    rope = np.sin((along + (d - 0.4) * 1.2) * 6.5) > 0
    s.ink(on * ((np.abs(d - 0.42) < 0.24) & rope), NAVY, 0.12, 0, 0.9)
    s.c *= (1 - 0.35 * np.exp(-np.clip(d - tear, 0, None) / 0.35) * (d > tear))[..., None]      # it lies on the wood
    return on


def label(s, x0, y0, x1, y1, ground):
    s.z -= s.z * s.rect(x0, y0, x1, y1, 0.8)
    s.ink(s.rect(x0, y0, x1, y1, 0.8), CREAM, 0.12, 0.05)
    s.ink(s.rect(x0 + 0.8, y0 + 0.8, x1 - 0.8, y1 - 0.8, 0.5), ground, 0.15)
    s.ink(s.frame(x0 + 1.4, y0 + 1.4, x1 - 1.4, y1 - 1.4, 0.32, 0.4), GOLD, 0.38, 0.015)
    s.ink(s.frame(x0 + 2.1, y0 + 2.1, x1 - 2.1, y1 - 2.1, 0.14, 0.3), GOLD, 0.38, 0.012)


def burn(s, m, depth=0.10, alpha=0.86):
    """Branded into the wood: scorched, with a brown halo, and pressed in."""
    halo = gaussian_filter(m, 0.35 * s.k)
    s.ink(np.clip(halo * 0.8, 0, 1) * (1 - m), (70, 36, 16), None, 0, 0.55)
    s.ink(m, (38, 19, 10), 0.03, -depth, alpha)


def vista(s):
    """The picture inside the lid: the harbour at dusk, as an old lithograph. Everything in mm; the top is the lid's free edge."""
    k, w, h = s.k, s.w, s.h
    y, x = np.mgrid[0:s.H, 0:s.W] / k
    hz = h * 0.56
    sky = ramp(np.clip(y / hz, 0, 1), [(0, (40, 62, 84)), (0.4, (112, 112, 108)), (0.72, (214, 152, 88)), (1.0, (243, 203, 128))])
    s.c[:] = sky
    sun = (w * 0.60, hz - 7.0)
    r = np.hypot(x - sun[0], y - sun[1])
    rays = 0.5 + 0.5 * np.cos(np.arctan2(y - sun[1], x - sun[0]) * 34)
    s.ink(np.clip(1 - r / 58, 0, 1) ** 1.5 * (0.35 + 0.4 * rays) * (y < hz), (255, 226, 150), None, 0, 0.75)
    s.ink(np.clip((7.2 - r) * k, 0, 1), (255, 236, 178))
    cloud = noise(s.H, s.W, 2.2 * k, 13 * k, 601, False) + 0.5 * noise(s.H, s.W, 0.9 * k, 5 * k, 602, False)
    s.ink(np.clip((cloud - 0.75) * 1.3, 0, 1) * (y < hz - 3), (246, 218, 176), None, 0, 0.55)
    s.ink(np.clip((cloud - 1.45) * 1.2, 0, 1) * (y < hz - 3), (128, 96, 92), None, 0, 0.5)
    sea = y > hz
    dep = np.clip((y - hz) / (h - hz), 0, 1)
    waves = np.sin(np.clip(y - hz, 0, None) ** 0.72 * 9 + noise(s.H, s.W, 0.5 * k, 5 * k, 603, False) * 1.7)
    s.c = np.where(sea[..., None], ramp(dep + 0.05 * waves, [(0, (150, 122, 92)), (0.25, (66, 86, 92)), (1, (18, 36, 52))]), s.c)
    glint = sea * np.clip((0.79 - y / h) / 0.07, 0, 1) * np.clip(1 - np.abs(x - sun[0]) / (3 + 22 * dep), 0, 1) * (waves > 0.35)
    s.ink(glint, (255, 218, 142), None, 0, 0.75)

    def P(a, b):
        return (a * k, b * k)

    def shore(d):
        rng = np.random.default_rng(5)
        pts = [P(0, hz + 0.6)]
        a = 0.0
        while a < w * 0.46:
            pts.append(P(a, hz - 2.2 - 3.4 * (1 - a / (w * 0.46)) - rng.uniform(0, 1.2)))
            a += rng.uniform(1.5, 4)
        d.polygon(pts + [P(w * 0.47, hz + 0.6)], fill=255)
        for bx, bw, bh in ((4, 6, 7), (11, 9, 9.5), (21, 5, 7.5), (27, 7, 8.6), (36, 5, 6)):
            d.rectangle((*P(bx, hz - bh), *P(bx + bw, hz)), fill=255)
        for bx in (13, 17):
            d.rectangle((*P(bx, hz - 17), *P(bx + 1.2, hz - 8)), fill=255)

    def cranes(d):
        t = int(0.42 * k)
        for bx, e in ((33, 1.0), (43, 0.86)):
            top = hz - 21 * e
            for q in (-2.3, 2.3):
                d.line((P(bx + q * e, hz), P(bx + q * 0.45 * e, top + 4 * e)), fill=255, width=t)
            for a in range(4):
                ya, yb = hz - a * 4.2 * e, hz - (a + 1) * 4.2 * e
                d.line((P(bx - (2.3 - a * 0.3) * e, ya), P(bx + (2.0 - a * 0.3) * e, yb)), fill=255, width=max(1, t // 2))
            d.rectangle((*P(bx - 2.4 * e, top + 2 * e), *P(bx + 2 * e, top + 4.6 * e)), fill=255)
            d.line((P(bx - 6 * e, top + 3 * e), P(bx + 14 * e, top - 7 * e)), fill=255, width=t)
            d.line((P(bx, top - 3 * e), P(bx + 14 * e, top - 7 * e)), fill=255, width=max(1, t // 2))
            d.line((P(bx, top - 3 * e), P(bx, top + 3 * e)), fill=255, width=t)
            d.line((P(bx + 14 * e, top - 7 * e), P(bx + 14 * e, top + 6 * e)), fill=255, width=max(1, t // 3))
    s.ink(s.mask(shore), (62, 58, 66), None, 0, 0.92)
    s.ink(s.mask(cranes), (48, 42, 48), None, 0, 0.95)
    bx, by = w * 0.63, hz + 7.5

    def hull(d):
        d.polygon((P(bx - 25, by - 4.6), P(bx - 21, by + 2.4), P(bx + 21, by + 2.4), P(bx + 27.5, by - 6.4), P(bx + 19, by - 4.9), P(bx - 20, by - 4.4)), fill=255)

    def upper(d):
        d.rectangle((*P(bx - 15, by - 8.4), *P(bx + 11, by - 4.4)), fill=255)
        d.rectangle((*P(bx - 10, by - 11.4), *P(bx + 7, by - 8.2)), fill=255)
        d.rectangle((*P(bx + 1, by - 13.8), *P(bx + 6.5, by - 11.2)), fill=255)

    def dark(d):
        for q in (-19, 16):
            d.line((P(bx + q, by - 5), P(bx + q, by - 21)), fill=255, width=int(0.4 * k))
            d.line((P(bx + q, by - 21), P(bx - 25 if q < 0 else bx + 27, by - 5.5)), fill=255, width=max(1, int(0.12 * k)))
            d.line((P(bx + q, by - 21), P(bx - 2, by - 14)), fill=255, width=max(1, int(0.12 * k)))
        for q in range(12):
            d.ellipse((*P(bx - 13.6 + q * 2.0, by - 7.0), *P(bx - 12.8 + q * 2.0, by - 6.2)), fill=255)
    s.ink(s.mask(upper), (236, 224, 196))
    for q in (-6, 0):
        s.ink(s.mask(lambda d: d.polygon((P(bx + q - 1.6, by - 11), P(bx + q + 1.9, by - 11), P(bx + q + 1.1, by - 18.6), P(bx + q - 2.0, by - 18.6)), fill=255)), (150, 40, 30))
        s.ink(s.mask(lambda d: d.polygon((P(bx + q - 2.0, by - 16.8), P(bx + q + 1.2, by - 16.8), P(bx + q + 1.1, by - 18.6), P(bx + q - 2.0, by - 18.6)), fill=255)), (30, 26, 28))
        puff = np.clip(1.2 - np.hypot((x - (bx + q - 9 - (by - 18 - y) * 1.1)) / 8, (y - (by - 23)) / 4.2) + 0.32 * noise(s.H, s.W, 1.3 * k, 1.9 * k, 611 + q, False), 0, 1)
        s.ink(puff * (y < by - 18), (74, 66, 70), None, 0, 0.55)
    s.ink(s.mask(hull), (28, 34, 44))
    s.ink(s.mask(lambda d: d.line((P(bx - 24, by - 3.4), P(bx + 25, by - 4.4)), fill=255, width=int(0.45 * k))), (222, 200, 160))
    s.ink(s.mask(lambda d: d.polygon((P(bx - 21.6, by + 1.2), P(bx - 21, by + 2.4), P(bx + 21, by + 2.4), P(bx + 21.9, by + 1.2)), fill=255)), (140, 38, 28))
    s.ink(s.mask(dark), (40, 34, 38))
    s.ink(np.clip(1 - np.abs(y - by - 3.0) / 0.7, 0, 1) * (np.abs(x - bx) < 24) * (waves > -0.3), (226, 214, 190), None, 0, 0.7)
    # the lithograph's stipple
    dots = np.sin(x * 7.2 + y * 3.1) * np.sin(y * 7.2 - x * 3.1)
    s.c *= (1 + 0.045 * dots)[..., None]

    # the title ribbon in the sky, the maker's line in the sea
    ty = h * 0.165
    rw = w * 0.40

    def ribbon(d):
        d.polygon((P(w / 2 - rw, ty - 6), P(w / 2 + rw, ty - 6), P(w / 2 + rw, ty + 6), P(w / 2 - rw, ty + 6)), fill=255)

    def tails(d):
        for e in (-1, 1):
            a = w / 2 + e * (rw - 4)
            d.polygon((P(a, ty - 3), P(a + e * 10.5, ty - 3), P(a + e * 7.5, ty + 3), P(a + e * 10.5, ty + 9), P(a, ty + 9)), fill=255)
    s.ink(s.mask(tails), (72, 14, 14), 0.13)
    s.ink(s.mask(ribbon), (134, 30, 26), 0.14, 0.02)
    s.ink(s.frame(w / 2 - rw + 0.9, ty - 5.1, w / 2 + rw - 0.9, ty + 5.1, 0.34), GOLD, 0.38, 0.015)
    t = s.text("ГАВАНЬ", w / 2, ty, 5.9, SERIF_B, 1.7)
    s.ink(np.roll(np.roll(t, int(0.25 * k), 0), int(0.25 * k), 1), (44, 10, 10))
    s.ink(t, (238, 204, 122), 0.36, 0.03)
    s.ink(s.text("NORVINSK  HARBOUR", w / 2, ty + 11.6, 2.3, SERIF_B, 0.7), (44, 30, 30))
    s.ink(s.text("СКРУЧЕНО ВРУЧНУЮ", w / 2, h * 0.835, 2.5, SERIF_B, 0.7), (240, 216, 158))
    s.ink(s.text("HAND ROLLED  ·  ROBUSTO", w / 2, h * 0.878, 1.9, SERIF, 0.5), (226, 206, 160))


def stamp(s, cx, cy, angle, count=10):
    """What's left of an excise stamp stuck over the edge."""
    k = s.k
    y, x = np.mgrid[0:s.H, 0:s.W] / k
    a = math.radians(angle)
    u, v = (x - cx) * math.cos(a) + (y - cy) * math.sin(a), -(x - cx) * math.sin(a) + (y - cy) * math.cos(a)
    n = fbm(s.H, s.W, 4 * k, 701, 5)
    perf = 0.35 * (np.sin((u + v) * 4.4) > 0)
    on = np.clip((np.minimum(9.5 - perf - np.abs(u), 15.0 - perf - np.abs(v)) + np.where(v < -3, 4.6 * np.minimum(n, 0) , 0)) * k, 0, 1)
    s.z = s.z * (1 - on) + on * 0.03
    s.ink(on, (96, 128, 122), 0.07)
    guil = np.sin(u * 3.2 + 1.6 * np.sin(v * 1.1)) * np.sin(v * 3.2 + 1.6 * np.sin(u * 1.1))
    s.ink(on * (guil > 0.2), (62, 96, 96), None, 0, 0.7)
    s.ink(on * (np.abs(np.minimum(9.5 - np.abs(u), 15 - np.abs(v)) - 1.5) < 0.18), (34, 58, 62))
    for q, txt, size in ((-4.5, "АКЦИЗ", 2.5), (0.6, f"{count} шт", 2.0), (5.0, "№ 041877", 1.5)):
        m = s.text(txt, cx - q * math.sin(a), cy + q * math.cos(a), size, SANS_B, 0.15, 1.0, -angle)
        s.ink(m * on, (30, 44, 50), None, 0, 0.9)


def gavan(box="gavan", count=10):
    """The harbour's cedar box; the wide one has the same prints, spread along it."""
    b = Box(box)
    wide = count > 10
    s = b.side("LidTop")
    grained(s, 11, CEDAR, "x", 0.055)
    x, y = s.w / 2, s.h / 2 - 1
    burn(s, laurel(s, x, y - 1, 26))
    burn(s, anchor(s, x, y - 1, 15))
    burn(s, s.arc_text("ГАВАНЬ", x, y - 1, 36, 7.2, 90, SERIF_B, 1.8))
    burn(s, s.text("ROBUSTO", x, y + 34.5, 4.0, SERIF_B, 1.4))
    burn(s, s.text(f"{count} СИГАР  ·  НОРВИНСК", x, y + 42, 2.4, SERIF_B, 0.5))
    burn(s, s.frame(EDGE + 3, EDGE + 3, s.w - EDGE - 3, s.h - EDGE - 3, 0.45, 2.0), 0.06, 0.7)
    if wide:
        for e in (-1, 1):                  # a medallion alone leaves a long lid bare
            burn(s, anchor(s, x + e * 72, y - 1, 9))
            burn(s, s.text("NORVINSK", x + e * 72, y + 15, 3.0, SERIF_B, 1.0))
            burn(s, s.frame(x + e * 72 - 21, y - 21, x + e * 72 + 21, y + 21, 0.35, 2.0), 0.05, 0.7)
    edging(s, "lrtb", 101)
    stamp(s, 17.5, s.h - 6.0, 3.0, count)
    worn(s, 111, 1.0)
    paper_grain(s, 112, 4)
    b.put(s)

    s = b.side("LidInside")
    grained(s, 12, CEDAR, "x", 0.05)
    pic = Sheet(s.w - 13, s.h - 13, (s.W - int(13 * s.k)) // 2, (s.H - int(13 * s.k)) // 2, 2)
    vista(pic)
    paper_grain(pic, 121, 5)
    oy, ox = (s.H - pic.H) // 2, (s.W - pic.W) // 2
    s.ink(s.rect(5.6, 5.6, s.w - 5.6, s.h - 5.6, 0.4), CREAM, 0.08, 0.03)
    pic.g = np.maximum(pic.g, 0.12)
    s.c[oy:oy + pic.H, ox:ox + pic.W], s.g[oy:oy + pic.H, ox:ox + pic.W] = pic.c, pic.g
    s.z[oy:oy + pic.H, ox:ox + pic.W] = pic.z
    s.ink(s.frame(6.1, 6.1, s.w - 6.1, s.h - 6.1, 0.45), GOLD, 0.36, 0.015)
    s.c *= (1 + 0.03 * fbm(s.H, s.W, 18 * s.k, 122, 4))[..., None]
    b.put(s)

    def edge_side(name, seed, sides):
        s = b.side(name)
        grained(s, seed, CEDAR, "x", 0.055)
        edging(s, sides, seed + 1)
        return s

    for i, name in enumerate(("LidFront", "LidBack", "LidLeft", "LidRight")):
        s = edge_side(name, 20 + i * 3, "t")
        worn(s, 130 + i, 0.55)
        b.put(s)

    s = edge_side("Front", 41, "lrtb")
    x, y = s.w / 2, s.h / 2
    label(s, EDGE + 1.2, EDGE + 1.2, s.w - EDGE - 1.2, s.h - EDGE - 1.2, OXBLOOD)
    s.ink(s.text("ГАВАНЬ", x + 0.3, y - 2.2, 9.2, SERIF_B, 5.0 if wide else 1.0), (44, 8, 8), None, 0, 0.9)
    t = s.text("ГАВАНЬ", x, y - 2.5, 9.2, SERIF_B, 5.0 if wide else 1.0)
    s.ink(t, (232, 214, 172), 0.2, 0.03)
    s.ink(s.text("NORVINSK HARBOUR TRADING", x, y + 8.4, 2.1, SERIF_B, 1.6 if wide else 0.55), GOLD, 0.38, 0.02)
    for e in (-1, 1):
        s.ink(anchor(s, x + e * (74 if wide else 38.8), y - 1.5, 5.4), GOLD, 0.38, 0.02)
    worn(s, 141, 0.8, (196, 170, 132))
    paper_grain(s, 142, 5)
    b.put(s)

    s = edge_side("Back", 44, "lrtb")
    burn(s, s.text("СДЕЛАНО В НОРВИНСКЕ", s.w / 2, s.h / 2 - 3, 3.0, SERIF_B, 0.6))
    burn(s, s.text("ПАРТИЯ 0417 · ХРАНИТЬ В СУХОМ МЕСТЕ", s.w / 2, s.h / 2 + 4, 1.7, SANS_B, 0.2))
    worn(s, 143, 0.9)
    b.put(s)

    for i, name in enumerate(("Left", "Right")):
        s = edge_side(name, 47 + i * 5, "lrtb")
        x, y = s.w / 2, s.h / 2
        label(s, EDGE + 1.2, EDGE + 1.2, s.w - EDGE - 1.2, s.h - EDGE - 1.2, NAVY)
        s.ink(s.text("GAVAN", x, y - 3.2, 9.0, SERIF_B, 2.2), (232, 214, 172), 0.2, 0.03)
        s.ink(s.text(f"{count} ROBUSTOS  ·  124 x 20 mm", x, y + 8.6, 2.5, SERIF_B, 0.6), GOLD, 0.38, 0.02)
        for e in (-1, 1):
            s.ink(anchor(s, x + e * 47, y, 6.0), GOLD, 0.38, 0.02)
        worn(s, 151 + i, 0.9, (190, 172, 140))
        paper_grain(s, 153 + i, 5)
        b.put(s)

    s = b.side("Bottom")
    grained(s, 61, CEDAR, "x", 0.045)
    burn(s, anchor(s, s.w / 2, s.h / 2 - 12, 9))
    burn(s, s.text("ПОРТ НОРВИНСК", s.w / 2, s.h / 2 + 6, 4.0, SERIF_B, 0.8))
    burn(s, s.text("TOTALMENTE A MANO", s.w / 2, s.h / 2 + 13, 2.4, SERIF_B, 0.5))
    edging(s, "lrtb", 62)
    worn(s, 161, 1.6)
    b.put(s)
    insides(b, CEDAR, 200)
    s = b.side("Rim")
    grained(s, 71, CEDAR, "x", 0.05)
    b.put(s)
    s = b.side("Hinge")
    s.c[:] = (150, 118, 82)
    weave = np.sin(np.arange(s.W) / s.k * 14)[None] * np.sin(np.arange(s.H)[:, None] / s.k * 14)
    s.c += (weave * 12 + noise(s.H, s.W, 3, 3, 72, False) * 6)[..., None]
    b.put(s)
    metal(b)
    b.save()


def insides(b, stops, seed):
    """Bare cedar, darker down in the corners (no baked shadow of any one cigar: they come out)."""
    for i, name in enumerate(("Floor", "InFront", "InBack", "InLeft", "InRight")):
        s = b.side(name)
        grained(s, seed + i * 6, stops, "x", 0.045)
        y, x = np.mgrid[0:s.H, 0:s.W] / s.k
        if name == "Floor":
            d = np.minimum.reduce([x, s.w - x, y, s.h - y])
            s.c *= (0.60 + 0.16 * np.clip(d / 9, 0, 1))[..., None]
        else:
            s.c *= (0.56 + 0.44 * np.clip(1 - y / s.h, 0, 1) ** 1.1)[..., None]
            s.c *= (0.82 + 0.18 * np.clip(np.minimum(x, s.w - x) / 6, 0, 1))[..., None]
        b.put(s)


def dozor():
    b = Box("dozor")

    def lacquer(name, seed, along="x"):
        s = b.side(name)
        grained(s, seed, RED_WOOD, along, 0.30, 1.3)
        s.z *= 0.12                        # under the lacquer
        s.g += 0.02 * fbm(s.H, s.W, 12 * s.k, seed + 90, 4)
        return s

    def rubbed(s, seed, edges=0.6):
        worn(s, seed, edges, (112, 66, 38))
        n = np.clip(noise(s.H, s.W, 7 * s.k, 7 * s.k, seed + 40, False) - 0.7, 0, 1)
        s.g -= 0.08 * n                    # fingermarks
        b.put(s)

    s = lacquer("LidTop", 301, "y")
    x, y = s.w / 2, s.h / 2
    s.ink(s.frame(5, 5, s.w - 5, s.h - 5, 0.55, 2.5), (178, 134, 66), 0.42, -0.02)
    s.ink(s.frame(6.3, 6.3, s.w - 6.3, s.h - 6.3, 0.18, 1.8), (178, 134, 66), 0.42, -0.02)
    s.ink(tower(s, x, y - 8, 17), (190, 146, 76), 0.42, -0.03)
    s.ink(s.text("ДОЗОР", x, y + 21, 7.0, SERIF_B, 2.4), (190, 146, 76), 0.42, -0.03)
    s.ink(s.text("NIGHT WATCH", x, y + 29.5, 2.4, SERIF_B, 1.1), (178, 134, 66), 0.42, -0.02)
    rubbed(s, 311)
    for i, name in enumerate(("LidFront", "LidBack", "LidLeft", "LidRight", "Front", "Back", "Left", "Right")):
        rubbed(lacquer(name, 320 + i * 7), 380 + i, 0.4)
    s = lacquer("Bottom", 390, "y")
    s.ink(s.text("ДОЗОР · 5 ПАНАТЕЛА", s.w / 2, s.h / 2, 2.6, SERIF_B, 0.4), (150, 110, 56), 0.35)
    rubbed(s, 391, 1.0)
    rubbed(lacquer("Rim", 392, "y"), 393, 0.0)

    s = b.side("LidInside")
    grained(s, 394, RED_WOOD, "y", 0.28)
    felt = s.rect(3.4, 3.4, s.w - 3.4, s.h - 3.4, 0.6)
    nap = noise(s.H, s.W, 1.0, 1.0, 395, False) * 5 + fbm(s.H, s.W, 9 * s.k, 396, 4) * 5
    s.ink(felt, np.array((36, 52, 40))[None, None] + nap[..., None], 0.025)
    s.z += felt * noise(s.H, s.W, 1.2, 1.2, 397, False) * 0.012
    x, y = s.w / 2, s.h / 2
    s.ink(tower(s, x, y - 6, 12), (170, 132, 70), 0.3, -0.02, 0.9)
    s.ink(s.text("ДОЗОР", x, y + 15, 5.0, SERIF_B, 1.7), (170, 132, 70), 0.3, -0.02, 0.9)
    s.ink(s.text("НЕ СПАТЬ НА ПОСТУ", x, y + 22, 1.9, SERIF_B, 0.5), (150, 116, 62), 0.3, -0.02, 0.9)
    b.put(s)
    insides(b, CEDAR, 400)
    s = b.side("Hinge")
    s.c[:] = (166, 124, 60)
    knuckle = np.abs((np.arange(s.W) / s.k) % 9 - 4.5) > 4.36
    s.c *= np.where(knuckle, 0.35, 1.0)[None, :, None]
    s.g[:] = 0.4
    b.put(s)
    metal(b)
    b.save()


JOBS = {"leaf": leaf, "robusto": lambda: trim("robusto"), "panetela": lambda: trim("panetela"), "gavan": gavan, "dozor": dozor,
        "port": lambda: gavan("port", 20)}
if __name__ == "__main__":
    if A.only:
        JOBS[A.only]()
    else:
        # every sheet on its own: a process each
        import subprocess
        import sys
        runs = [subprocess.Popen([sys.executable, "-I", os.path.abspath(__file__), A.out, "--only", n]) for n in JOBS]
        sys.exit(max(r.wait() for r in runs))
