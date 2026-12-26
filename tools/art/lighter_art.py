"""Paints the disposable lighter's sheet (LighterArt.cs lays it out; original art, no brand's):

    dotnet run -c Release --project tools/art -- OUT          (OUT/lighter.json: the areas)
    python tools/art/lighter_art.py OUT
    python tools/art/cigar_bake.py --only lighter

Writes src/Smoker.Client/Cigars/Art/lighter_color.jpg, _gloss.png, _normal.jpg beside the cigars' sheets, which the baker reads. The body is opaque
in the game: what is seen in its plastic (the hollow, the gas and its level, the rib, the tube, the valve) is painted as it looks from in front.
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "src", "Smoker.Client", "Cigars", "Art")
SIZE, SS, PAD = 1024, 2, 6
N = SIZE * SS
RNG = np.random.default_rng(11)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(shape, sy, sx, seed):
    n = nd.gaussian_filter(np.random.default_rng(seed).standard_normal(shape), (sy, sx), mode="wrap")
    return n / (n.std() + 1e-9)


def patchy(shape, size, seed):
    """Wear's own unevenness: large patches broken up finer and finer."""
    n = sum(noise(shape, size * k, size * k * 0.8, seed + i) * w for i, (k, w) in enumerate(((1, 0.62), (0.4, 0.5), (0.15, 0.4), (0.05, 0.36))))
    return n / n.std()


def mix(a, b, k):
    return a + (np.asarray(b, float) - a) * np.asarray(k)[..., None]


class Sheet:
    def __init__(self, areas):
        self.areas = areas
        self.rgb, self.gloss = np.zeros((N, N, 3)), np.zeros((N, N))
        self.normal = np.zeros((N, N, 3))
        self.normal[..., 2] = 1

    def area(self, name, pad=PAD):
        """(window, s, t): the area with a margin round it (s and t go on past 0 and 1)."""
        x, y, w, h = self.areas[name]
        x0, y0, x1, y1 = (int(round(k * SS)) for k in (x - pad, y - pad, x + w + pad, y + h + pad))
        t, s = np.mgrid[y0:y1, x0:x1] + 0.5
        return (slice(y0, y1), slice(x0, x1)), (s / SS - x) / w, (t / SS - y) / h

    def put(self, at, rgb, gloss, height=None, px=None):
        """height in mm; px: (across, up) sheet pixels a mm."""
        self.rgb[at] = np.clip(rgb, 0, 1)
        self.gloss[at] = np.clip(np.broadcast_to(gloss, rgb.shape[:2]), 0, 1)
        if height is not None:
            gy, gx = np.gradient(height)
            n = np.dstack([-gx * px[0] * SS, -gy * px[1] * SS, np.ones_like(height)])
            self.normal[at] = n / np.linalg.norm(n, axis=2, keepdims=True)


def outline(s, hx, hy, r):
    """A rounded rectangle's point and outward normal at share s of the way round, from (hx, 0) by way of +y (Outline in LighterArt.cs)."""
    a, b, q = hx - r, hy - r, math.pi * r / 2
    d = (s % 1.0) * (4 * a + 4 * b + 4 * q)
    x, y, nx, ny = (np.zeros_like(d) for _ in range(4))
    at = 0.0
    for kind, size, v in (("l", b, (hx, 0, 0, 1)), ("c", q, (a, b, 0)), ("l", 2 * a, (a, hy, -1, 0)), ("c", q, (-a, b, 1)), ("l", 2 * b, (-hx, b, 0, -1)),
                          ("c", q, (-a, -b, 2)), ("l", 2 * a, (-a, -hy, 1, 0)), ("c", q, (a, -b, 3)), ("l", b, (hx, -b, 0, 1))):
        m = (d >= at) & (d < at + size + 1e-9)
        k = d[m] - at
        if kind == "l":
            x[m], y[m] = v[0] + v[2] * k, v[1] + v[3] * k
            nx[m], ny[m] = v[3], -v[2]
        else:
            g = v[2] * math.pi / 2 + k / r
            nx[m], ny[m] = np.cos(g), np.sin(g)
            x[m], y[m] = v[0] + r * nx[m], v[1] + r * ny[m]
        at += size
    return x, y, nx, ny


def scratches(shape, count, seed, long=(20, 120), wide=1):
    im = Image.new("L", (shape[1], shape[0]), 0)
    d, r = ImageDraw.Draw(im), np.random.default_rng(seed)
    for _ in range(count):
        x, y, a, n = r.uniform(0, shape[1]), r.uniform(0, shape[0]), r.normal(1.35, 0.5), r.uniform(*long)
        d.line([x, y, x + math.cos(a) * n, y + math.sin(a) * n], fill=int(r.uniform(50, 255)), width=wide)
    return nd.gaussian_filter(np.asarray(im, float) / 255, 0.7)


def label(w, h):
    """The safety sticker, w x h pixels, top down: (colour, printed 0..1)."""
    im = Image.new("RGB", (w, h), (226, 221, 205))
    d = ImageDraw.Draw(im)
    ink, red = (28, 27, 30), (176, 28, 22)

    def text(y, s, size, fill=ink, bold=True, x=None):
        f = ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", int(size * h))
        while f.getlength(s) > w * 0.88:
            f = ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", f.size - 1)
        d.text(((w - f.getlength(s)) / 2 if x is None else x, y * h), s, font=f, fill=fill)

    d.rectangle([0, 0, w, h * 0.17], fill=red)
    text(0.03, "ОГНЕОПАСНО", 0.10, (240, 236, 224))
    # the flame's triangle and "not for children"
    cx, cy, r = w * 0.28, h * 0.40, h * 0.17
    tri = [(cx + r * 1.12 * math.sin(a), cy + 0.02 * h - r * 1.12 * math.cos(a)) for a in (0, 2 * math.pi / 3, 4 * math.pi / 3)]
    d.polygon(tri, fill=(236, 182, 28), outline=ink)
    d.line(tri + tri[:2], fill=ink, width=max(2, int(0.016 * h)), joint="curve")
    f = [(0, -0.62), (0.30, -0.1), (0.36, 0.22), (0.2, 0.46), (-0.2, 0.46), (-0.36, 0.2), (-0.22, -0.02), (-0.12, 0.08)]
    d.polygon([(cx + x * r * 0.8, cy + 0.045 * h + y * r * 0.8) for x, y in f], fill=ink)
    cx = w * 0.72
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=red, width=int(0.03 * h))
    d.ellipse([cx - r * 0.28, cy - r * 0.66, cx + r * 0.28, cy - r * 0.10], fill=ink)
    d.pieslice([cx - r * 0.5, cy - r * 0.05, cx + r * 0.5, cy + r * 1.15], 180, 360, fill=ink)
    d.line([cx - r * 0.66, cy - r * 0.66, cx + r * 0.66, cy + r * 0.66], fill=red, width=int(0.03 * h))
    text(0.60, "БЕРЕЧЬ ОТ ДЕТЕЙ", 0.085)
    text(0.695, "Не нагревать выше 50 °C", 0.055, bold=False)
    text(0.76, "Газ: бутан. Не разбирать", 0.055, bold=False)
    x, k = w * 0.10, np.random.default_rng(4)
    while x < w * 0.60:
        b = k.integers(1, 4) * w / 190
        d.rectangle([x, h * 0.85, x + b, h * 0.95], fill=ink)
        x += b + k.integers(1, 4) * w / 190
    text(0.86, "18+", 0.08, x=w * 0.70)
    return np.asarray(im, float) / 255


def body(sh):
    at, s, t = sh.area("Body")
    x, y, nx, ny = outline(s, 14.3, 7.35, 5.5)
    z = 56.4 - np.clip(t, -0.02, 1.02) * 100.4
    around = (s % 1.0) * 77.16                       # mm
    front = ny < 0
    broad = smooth(0.35, 0.92, np.abs(ny))           # how squarely it is looked at through a wide side
    shape = x.shape
    mm = 8 * SS

    # what the hollow holds, seen through a wide side (a: across) or a narrow one
    half = np.where(broad > 0.5, 12.7, 5.6)
    a = np.where(broad > 0.5, x, y)
    top, bottom = -39.5, 53.2
    r = 2.0                                          # (the hollow's corners)
    qx, qz = np.abs(a) - half + r, np.abs(z - (top + bottom) / 2) - (bottom - top) / 2 + r
    inside = -(np.hypot(np.maximum(qx, 0), np.maximum(qz, 0)) + np.minimum(np.maximum(qx, qz), 0) - r)          # mm in from its wall, below 0 in the plastic
    rib = np.where(broad > 0.5, np.abs(x) - 0.75, 9.0)
    inside = np.minimum(inside, rib)

    solid = np.array([0.40, 0.030, 0.028])           # (sRGB: the plastic by itself, its light gone through the most of it)
    gas = np.array([0.80, 0.14, 0.10])
    wet = np.array([0.585, 0.052, 0.040])
    level = -8.0 + 0.7 * np.exp(-np.maximum(inside, 0) / 0.8) * -1.0 + 0.012 * a           # it creeps up the walls
    under = smooth(level - 0.10, level + 0.10, z)
    fill = mix(np.broadcast_to(gas, shape + (3,)).copy(), wet, under)
    # light from above dies away downward; the deep of it is darker than its edges
    fill *= (1.08 - 0.20 * smooth(-40, 54, z))[..., None]
    fill *= (0.90 + 0.13 * np.exp(-np.maximum(inside, 0) / 2.6))[..., None]
    # the level: a bright line with a dark one under it, and its far edge showing just above
    line = lambda d, w: np.exp(-(d / w) ** 2)
    fill = mix(fill, (1.0, 0.52, 0.42), 0.75 * line(z - level, 0.16) + 0.30 * line(z - level + 1.5, 0.22))
    fill *= (1 - 0.34 * line(z - level - 0.55, 0.35) - 0.10 * smooth(-1.5, -0.1, z - level) * (1 - under))[..., None]
    # the tube down from the valve: paler, its sides drawn dark, shifted where the gas bends it
    tx = np.abs(x - 7.5 + 0.55 * under)
    tube = (broad > 0.5) * (z < 49.5) * smooth(-0.1, 0.4, inside)
    fill = mix(fill, (0.93, 0.36, 0.28), tube * smooth(1.15, 0.8, tx) * (0.48 - 0.24 * under))
    fill = mix(fill, (1.0, 0.66, 0.58), tube * line(x - 7.1 + 0.55 * under, 0.2) * (0.42 - 0.2 * under))
    fill *= (1 - tube * line(tx - 1.2, 0.2) * (0.42 - 0.16 * under))[..., None]
    # a few bubbles hanging under the surface and on the walls
    k = np.random.default_rng(3)
    for _ in range(26):
        bx, bz, br = k.uniform(-12, 12), -7.2 + k.exponential(5.0), k.uniform(0.16, 0.42)
        for side in (-1, 1):
            d = np.hypot(x - bx, z - bz)
            on = (ny * side > 0.9) * (inside > 0.5)
            fill = mix(fill, (0.98, 0.42, 0.34), on * (0.45 * line(d - br, 0.09) + 0.35 * line(np.hypot(x - bx + br * 0.4, z - bz + br * 0.4), 0.10)))
    # plastic: solid round the hollow, its inner edge catching the light
    lip = np.where(broad > 0.5, 0.35, 0.55)
    rgb = mix(np.broadcast_to(solid, shape + (3,)).copy(), fill, smooth(-lip, lip, inside))
    rgb *= (1 - 0.30 * line(inside - 0.1, 0.40))[..., None]
    rgb = mix(rgb, (0.98, 0.34, 0.26), 0.36 * line(inside + 0.62, 0.20) + 0.12 * line(inside - 0.95, 0.35))
    # the flint's tube and spring, and the valve, through the plastic of the head
    for px, half_w, end, tone in ((-1.1, 2.0, -27.0, (0.36, 0.09, 0.06)), (7.5, 2.7, -35.5, (0.88, 0.40, 0.31))):
        w = (broad > 0.5) * smooth(half_w + 0.2, half_w - 0.2, np.abs(x - px)) * smooth(end + 0.2, end - 0.2, z)
        turned = 1 - ((x - px) / half_w).clip(-1, 1) ** 2 * 0.45
        coil = 1 + 0.28 * np.sin(z * 2 * math.pi / 1.5 + (x - px) * 0.8) if px < 0 else 1 - 0.2 * line((z + 39.0), 0.3)
        rgb = mix(rgb, np.asarray(tone) * (turned * coil)[..., None], 0.72 * w)
        rgb *= (1 - 0.35 * (broad > 0.5) * (z < end) * line(np.abs(x - px) - half_w, 0.22))[..., None]
    # the sides are looked at through all its width: deeper, and the corners deeper yet
    corner = np.minimum(np.abs(nx), np.abs(ny)) * 2 ** 0.5
    rgb *= (1 - 0.16 * (1 - broad) - 0.22 * smooth(0.3, 1.0, corner))[..., None]
    rgb = mix(rgb, (0.92, 0.26, 0.19), 0.22 * line(np.abs(np.degrees(np.arctan2(np.abs(ny), np.abs(nx)))) - 62, 7.0))
    rgb *= (1 + 0.022 * noise(shape, 40, 26, 1) + 0.012 * noise(shape, 5, 4, 2))[..., None]

    height, gloss = 0.004 * noise(shape, 34, 30, 5), 0.095 + 0.004 * noise(shape, 20, 20, 6)
    # the foot's weld, the shoulder's shade under the hood
    weld = line(z - 49.05, 0.16)
    height -= 0.05 * weld
    rgb *= (1 - 0.45 * weld)[..., None]
    rgb *= (1 - 0.30 * smooth(-42.6, -44.2, z))[..., None]

    # the back: moulded into the plastic
    mould = Image.new("L", (int(17 * mm), int(20 * mm)), 0)
    d = ImageDraw.Draw(mould)
    for y0, text, size in ((0.6, "ГАЗ", 5.4), (7.0, "БУТАН", 3.6), (11.6, "0,8 см³", 2.6)):
        f = ImageFont.truetype("arialbd.ttf", int(size * mm))
        d.text(((mould.width - f.getlength(text)) / 2, y0 * mm), text, font=f, fill=255)
    d.rounded_rectangle([2, 2, mould.width - 3, int(16.4 * mm)], int(1.6 * mm), outline=255, width=int(0.35 * mm))
    raised = nd.gaussian_filter(np.asarray(mould, float) / 255, 1.3)[::-1]
    back = laid(raised, around, z, 77.16 / 4, 22.0, mm, shape)
    height += 0.13 * back
    rgb = mix(rgb, (0.88, 0.22, 0.16), 0.16 * back)

    # wear: scuffs where it rides in a pocket, scratches
    rub = smooth(0.9, 3.4, patchy(shape, 40, 70) + 1.3 * smooth(0.6, 1.0, corner) + 1.7 * smooth(49, 57, z))
    fine = scratches(shape, 420, 8) * (0.45 + 0.55 * smooth(-0.5, 1.2, noise(shape, 60, 40, 9)))
    deep = scratches(shape, 26, 10, (60, 260), 2)
    wear = np.clip(0.42 * rub * (0.6 + 0.4 * noise(shape, 1.2, 1.0, 12)).clip(0, 1) + 0.34 * fine + 0.42 * deep, 0, 1)
    rgb = mix(rgb, (0.86, 0.42, 0.37), 0.55 * wear)
    gloss = gloss - 0.045 * rub - 0.030 * fine - 0.035 * deep
    height -= 0.012 * deep + 0.004 * fine

    # the sticker, on the front, and its shadow through the plastic behind
    lw, lh = 17.6, 24.0
    pic = label(int(lw * mm), int(lh * mm))[::-1]
    up = 26.0
    X, Z = (around - 77.16 * 3 / 4), z - up
    X, Z = X * math.cos(0.018) + Z * math.sin(0.018), Z * math.cos(0.018) - X * math.sin(0.018)        # (stuck on by hand)
    torn = 0.35 * np.abs(noise(shape, 3, 3, 13)) * smooth(1.6, 2.2, noise(shape, 26, 22, 14)) * 6
    q = np.hypot(np.maximum(np.abs(X) - lw / 2 + 1.4, 0), np.maximum(np.abs(Z) - lh / 2 + 1.4, 0)) - 1.4
    peel = q + torn + 1.9 * smooth(17.0, 21.0, X * 0.9 + Z * 0.95 + 0.7 * noise(shape, 5, 5, 15)) * 2
    stuck = smooth(0.05, -0.05, peel)
    coords = np.array([(Z * -1 / lh + 0.5) * pic.shape[0], (X / lw + 0.5) * pic.shape[1]])
    ink = np.dstack([nd.map_coordinates(pic[..., c], coords, order=1, mode="nearest") for c in range(3)])
    ink *= (0.93 + 0.03 * noise(shape, 12, 12, 16) - 0.10 * smooth(-1.6, 0.0, q))[..., None]
    ink = mix(ink, (0.74, 0.69, 0.60), np.clip(0.75 * deep + 0.5 * fine * (fine > 0.35) + 0.30 * smooth(1.0, 2.4, noise(shape, 7, 6, 17)), 0, 0.8))
    rgb = rgb * (1 - 0.28 * front * line(np.maximum(peel, 0), 0.35))[..., None]
    rgb = mix(rgb, ink, stuck * front)
    gloss = np.where(front, gloss + (0.035 - 0.01 * deep - gloss) * stuck, gloss)
    height += 0.05 * nd.gaussian_filter(stuck * front, 1.2)
    ghost = smooth(0.4, -0.4, np.maximum(np.abs(around - 77.16 / 4) - lw / 2, np.abs(z - up) - lh / 2)) * ~front
    rgb *= (1 - 0.13 * ghost * smooth(0, 1, inside))[..., None]
    sh.put(at, rgb, gloss, height, (8, 8))


def laid(pic, around, z, mid, up, mm, shape):
    """A picture (bottom row first) laid on the body with its middle at (mid, up)."""
    rows = (up - z) * mm + pic.shape[0] / 2
    return nd.map_coordinates(pic, np.array([rows, (around - mid) * mm + pic.shape[1] / 2]), order=1, mode="constant")


def steel(shape, seed, across=1.2, along=30, tone=0.46):
    n = 0.05 * noise(shape, along, across, seed) + 0.03 * noise(shape, 30, 30, seed + 1)
    return np.clip(tone + n * 0.8, 0, 1)[..., None] * np.array([1.0, 0.995, 0.985]), np.clip(0.55 + n * 1.6, 0, 1)


def metal(sh, name, seed, **kw):
    at, s, t = sh.area(name)
    rgb, gloss = steel(s.shape, seed, **kw)
    return at, s, t, rgb, gloss


def hood(sh):
    at, s, t, rgb, gloss = metal(sh, "Hood", 20)
    round_, h = (s % 1.0) * 45.42, t * 12.0
    line = lambda d, w: np.exp(-(d / w) ** 2)
    height = np.zeros(s.shape)
    dark = np.zeros(s.shape)
    # two rows of holes, none over the wheel (the middle of the way round)
    for row, up in enumerate((4.3, 6.9)):
        for i in range(-5, 7 - row):
            c = (i + (0.5 if row else 0.0)) * 2.75
            d = np.abs(round_ - c % 45.42)
            d = np.hypot(np.minimum(d, 45.42 - d), h - up)
            if abs(c) > 15.4:
                continue
            dark = np.maximum(dark, smooth(0.88, 0.76, d))
            height -= 0.22 * smooth(1.12, 0.70, d)
            rgb *= (1 + 0.16 * line(d - 1.02, 0.12) * np.sign(up - h))[..., None]
    crease = line(h - 1.75, 0.18)
    height -= 0.05 * crease + 0.02 * line(h - 9.7, 0.25)
    rgb *= (1 - 0.30 * crease - 0.35 * smooth(0.5, -0.1, h))[..., None]
    # heat: straw, then blue, up round the flame, and soot at the rim over the holes
    hot = smooth(7.6, 11.6, h + 0.4 * patchy(s.shape, 40, 100)) * (np.abs((s + 0.5) % 1.0 - 0.5) < 0.36)
    rgb = mix(rgb, np.array([0.62, 0.50, 0.33]), 0.42 * hot)
    rgb = mix(rgb, np.array([0.33, 0.36, 0.50]), 0.45 * smooth(0.55, 1.0, hot))
    soot = smooth(9.6, 12.6, h + 0.45 * patchy(s.shape, 24, 90))
    rgb *= (1 - 0.55 * soot)[..., None]
    gloss = gloss - 0.32 * soot - 0.12 * hot
    grime = smooth(0.3, 3.2, patchy(s.shape, 34, 24) + 1.5 * smooth(3.0, 1.2, h))
    rgb = mix(rgb, (0.24, 0.21, 0.18), 0.40 * grime)
    gloss = gloss - 0.28 * grime
    cut = scratches(s.shape, 60, 25)
    rgb = mix(rgb, (0.86, 0.86, 0.85), 0.4 * cut)
    height -= 0.012 * cut
    rgb = mix(rgb, (0.030, 0.028, 0.027), dark)
    sh.put(at, rgb, gloss * (1 - 0.97 * dark), height, (12, 12))

    at, s, t = sh.area("HoodInside")
    deep = smooth(0.0, 1.0, t)
    tone = 0.045 + 0.17 * deep ** 1.6 + 0.012 * noise(s.shape, 6, 6, 26)
    rgb = tone[..., None] * np.array([1.0, 0.94, 0.86])
    sh.put(at, rgb, 0.05 + 0.22 * deep * (1 - 0.4 * smooth(0, 1.5, noise(s.shape, 8, 8, 27))))


def cheeks(sh):
    at, s, t, rgb, gloss = metal(sh, "Cheek", 30, across=30, along=1.2)
    x, h = s * 10.6 - 6.9, t * 9.0 + 43.4
    d = np.hypot(x + 1.1, h - 51.3)
    line = lambda d, w: np.exp(-(d / w) ** 2)
    rgb *= (1 - 0.45 * line(np.maximum(d - 0.8, 0), 0.35) - 0.45 * smooth(45.2, 43.4, h) - 0.30 * smooth(2.4, 3.6, x))[..., None]
    grime = smooth(0.4, 3.0, patchy(s.shape, 26, 80) + 1.4 * smooth(47, 44, h))
    rgb = mix(rgb, (0.22, 0.19, 0.16), 0.45 * grime)
    cut = scratches(s.shape, 24, 32, (10, 60))
    rgb = mix(rgb, (0.88, 0.88, 0.87), 0.4 * cut)
    sh.put(at, rgb, gloss - 0.3 * grime, -0.012 * cut, (130 / 10.6, 110 / 9.0))
    at, s, t, rgb, gloss = metal(sh, "CheekEdge", 33)
    sh.put(at, rgb * 1.18, gloss)
    at, s, t, rgb, gloss = metal(sh, "Steel", 34, across=6, along=6)
    r = np.hypot(s - 0.5, t - 0.5)
    sh.put(at, rgb * (1.05 - 0.5 * smooth(0.30, 0.42, r))[..., None], gloss)


def plastic(shape, seed, tone=0.085):
    n = noise(shape, 1.0, 1.0, seed) * 0.5 + noise(shape, 14, 14, seed + 1) * 0.5
    return np.clip(tone + 0.007 * n, 0, 1)[..., None] * np.array([1.0, 1.0, 1.04]), 0.055 + 0.006 * n, 0.003 * noise(shape, 2.2, 2.2, seed + 2)


def button(sh):
    at, s, t = sh.area("Button")
    rgb, gloss, height = plastic(s.shape, 40)
    x, y = s * 8.2, t * 11.2 - 5.6
    on = smooth(4.7, 4.2, np.abs(y)) * (x > 1.3) * (x < 6.7)
    ridge = on * (0.5 + 0.5 * np.cos((x - 1.7) * 2 * math.pi / 0.92)) ** 1.6
    height = height + 0.16 * ridge
    worn = smooth(0.2, 2.8, patchy(s.shape, 30, 140) + 1.6 * np.exp(-(((x - 4.3) / 2.4) ** 2 + (y / 3.2) ** 2)))
    rgb = mix(rgb * (0.72 + 0.42 * ridge)[..., None], (0.30, 0.295, 0.29), 0.45 * worn * ridge)
    dust = smooth(0.2, 2.6, patchy(s.shape, 20, 150)) * on * (1 - ridge)
    rgb = mix(rgb, (0.25, 0.23, 0.20), 0.35 * dust)
    sh.put(at, rgb, gloss + 0.07 * worn * ridge, height, (148 / 8.2, 180 / 11.2))
    at, s, t = sh.area("ButtonSide")
    rgb, gloss, height = plastic(s.shape, 45)
    rgb = mix(rgb * (0.45 + 0.6 * smooth(0.0, 0.45, t))[..., None], (0.27, 0.265, 0.26), 0.55 * np.exp(-((t - 0.72) / 0.10) ** 2) * smooth(-0.6, 1.4, noise(s.shape, 4, 14, 48)))
    sh.put(at, rgb, gloss, height, (8, 12))


def wheel(sh):
    at, s, t, rgb, gloss = metal(sh, "Teeth", 50, across=8, along=2)
    u = (s * 32) % 1.0
    gap = smooth(0.66, 0.78, u) + smooth(0.10, 0.02, u)
    flank = smooth(0.0, 0.05, u) * smooth(0.27, 0.22, u) + smooth(0.45, 0.50, u) * smooth(0.77, 0.72, u)
    tone = 1.12 - 0.62 * np.clip(gap, 0, 1) - 0.34 * np.clip(flank, 0, 1)
    rub = smooth(-0.4, 1.4, noise(s.shape, 5, 10, 52))
    rgb = rgb * tone[..., None] * (0.86 + 0.16 * rub)[..., None]
    rgb = mix(rgb, (0.17, 0.145, 0.12), 0.55 * np.clip(gap, 0, 1) * smooth(-1, 1, noise(s.shape, 4, 4, 53)))
    sh.put(at, rgb, gloss * (1 - 0.6 * np.clip(gap, 0, 1)) * (0.8 + 0.2 * rub))
    at, s, t, rgb, gloss = metal(sh, "File", 54, across=3, along=3, tone=0.30)
    round_, w = s * 27.33, t * 3.2
    cross = np.maximum(np.abs(np.sin(math.pi * (round_ * 48 / 27.33 + w * 1.4))), 0) * np.maximum(np.abs(np.sin(math.pi * (round_ * 48 / 27.33 - w * 1.4))), 0)
    rgb = rgb * (0.40 + 0.95 * cross)[..., None]
    rgb = mix(rgb, (0.42, 0.38, 0.34), 0.35 * smooth(0.8, 2.0, noise(s.shape, 6, 10, 56)))       # (flint's dust)
    sh.put(at, rgb, 0.42 * cross + 0.06, 0.10 * cross, (360 / 27.33, 40 / 3.2))
    at, s, t, rgb, gloss = metal(sh, "WheelSide", 57, across=3, along=3, tone=0.42)
    x, y = (s - 0.5) * 10.2, (t - 0.5) * 10.2
    r, a = np.hypot(x, y), np.arctan2(y, x)
    height = -0.12 * np.exp(-((r - 3.2) / 0.22) ** 2) + 0.05 * smooth(1.5, 1.2, r)
    spin = 0.05 * nd.gaussian_filter1d(np.random.default_rng(58).standard_normal(400), 1.0)[np.clip((r * 55).astype(int), 0, 399)]
    rgb = rgb * (1 + spin - 0.4 * np.exp(-((r - 3.2) / 0.25) ** 2) - 0.45 * smooth(1.7, 0.9, r))[..., None]
    rgb = mix(rgb, (0.20, 0.17, 0.145), 0.5 * smooth(0.3, 2.8, patchy(s.shape, 24, 130) + 1.4 * smooth(2.4, 1.2, r)))
    sh.put(at, rgb, gloss * 0.8, height, (122 / 10.2, 122 / 10.2))


def rest(sh):
    at, s, t = sh.area("Deck")
    x, y = (s - 0.5) * 28.6, (t - 0.5) * 14.7
    n = noise(s.shape, 12, 12, 60)
    rgb = np.array([0.36, 0.030, 0.028]) * (1 + 0.05 * n)[..., None]
    shade = smooth(1.6, -0.6, np.maximum(np.abs(x - 8.6) - 5.4, np.abs(y) - 6.9))
    shade = np.maximum(shade, smooth(1.4, -0.4, np.maximum(np.abs(x + 9.9) - 4.1, np.abs(y) - 5.6)))
    shade = np.maximum(shade, 0.75 * smooth(1.2, -0.4, np.maximum(np.abs(x + 1.6) - 5.0, np.abs(y) - 5.4)))
    rgb = rgb * (1 - 0.75 * shade)[..., None]
    rgb = mix(rgb, (0.10, 0.09, 0.08), 0.5 * smooth(0.4, 2.8, patchy(s.shape, 20, 110) + shade))
    sh.put(at, rgb, 0.085 * (1 - 0.7 * shade))

    at, s, t = sh.area("Foot")
    x, y = (s - 0.5) * 28.6, (t - 0.5) * 14.7
    shape = s.shape
    line = lambda d, w: np.exp(-(d / w) ** 2)
    rgb = np.array([0.43, 0.034, 0.030]) * (1 + 0.05 * noise(shape, 14, 14, 62))[..., None]
    r = np.hypot(x - 7.5, y)
    edge = np.maximum(np.abs(x) - 11.2, np.abs(y) - 4.4)
    height = -0.12 * smooth(0.35, -0.35, np.abs(edge) - 0.3) - 0.5 * smooth(2.7, 2.3, r)
    rgb *= (1 - 0.35 * line(np.abs(edge) - 0.3, 0.25))[..., None]
    valve = smooth(1.75, 1.6, r)
    rgb = mix(rgb * (1 - 0.6 * smooth(2.8, 2.3, r))[..., None], np.array([0.70, 0.62, 0.42]), valve)
    rgb = mix(rgb, (0.05, 0.045, 0.04), smooth(0.62, 0.48, r))
    height += 0.35 * valve
    rub = smooth(0.2, 2.9, patchy(shape, 30, 120) + 1.5 * smooth(0.0, 3.0, edge))
    cut = scratches(shape, 90, 64, (15, 90))
    rgb = mix(rgb, (0.80, 0.38, 0.33), 0.35 * rub * (1 - valve) + 0.3 * cut)
    sh.put(at, rgb, 0.085 - 0.05 * rub + 0.40 * valve, height, (8, 8))

    at, s, t = sh.area("Jet")
    k = t * 12
    rgb, gloss, _ = plastic(s.shape, 66, 0.075)
    brass, shine = steel(s.shape, 67, across=20, along=1.2, tone=0.52)
    brass = brass * np.array([1.0, 0.83, 0.52]) * (1 - 0.45 * smooth(9.0, 10.2, k))[..., None]
    on = (k > 6.5)
    rgb, gloss = np.where(on[..., None], brass, rgb), np.where(on, shine, gloss)
    hole = smooth(11.35, 11.55, k)
    sh.put(at, rgb * (1 - 0.95 * hole)[..., None], gloss * (1 - hole))
    at, s, t = sh.area("Brass")
    rgb, gloss = steel(s.shape, 68, across=20, along=1.2, tone=0.48)
    sh.put(at, rgb * np.array([1.0, 0.82, 0.50]) * (0.55 + 0.45 * smooth(0.1, 0.7, t))[..., None], gloss * 0.8)


def main():
    areas = json.load(open(os.path.join(sys.argv[1], "lighter.json")))
    sh = Sheet(areas)
    for part in (body, hood, cheeks, button, wheel, rest):
        part(sh)
    # the gaps take the colour of the nearest part (the smaller levels average over them)
    used = sh.rgb.sum(2) > 0
    near = nd.distance_transform_edt(~used, return_distances=False, return_indices=True)
    sh.rgb, sh.gloss = sh.rgb[near[0], near[1]], sh.gloss[near[0], near[1]]

    def down(a):
        return a.reshape(SIZE, SS, SIZE, SS, -1).mean((1, 3))[::-1]
    n = down(sh.normal)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    os.makedirs(ART, exist_ok=True)
    byte = lambda a: np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8)
    Image.fromarray(byte(down(sh.rgb))).save(os.path.join(ART, "lighter_color.jpg"), quality=95, subsampling=0)
    Image.fromarray(byte(down(sh.gloss))[..., 0]).save(os.path.join(ART, "lighter_gloss.png"), optimize=True)
    Image.fromarray(byte(n * 0.5 + 0.5)).save(os.path.join(ART, "lighter_normal.jpg"), quality=95, subsampling=0)
    print("painted", SIZE)


if __name__ == "__main__":
    main()
