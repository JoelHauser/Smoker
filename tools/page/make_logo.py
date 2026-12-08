"""docs/page/images/logo2.png: the SMOKER wordmark for the top of the mod page, in the same family as Mercy's
(cream, heavy condensed letters, worn; transparent, for the Forge's dark theme); --smoke adds smoke curling off the O.

    python -I tools/page/make_logo.py [--seed N] [--smoke]   (Joel 2026-12-07: no smoke by default, the plain wordmark)

Needs numpy, scipy and pillow. Windows' Bahnschrift (Bold Condensed) is the face.
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "docs", "page", "images", "logo2.png")
FONT = "C:/Windows/Fonts/bahnschrift.ttf"
CREAM = np.array([242, 231, 214], np.float32)      # Mercy's cream
TEXT = "SMOKER"
SIZE = 430                                          # font px
TRACK = 0.015                                       # letter spacing, x font size
SMOKE_H = 330                                       # room above the letters for the smoke


def letters(w, h, top):
    """Alpha of the letters (0..1), and each letter's box. A stroke fattens Bahnschrift to Mercy's weight."""
    font = ImageFont.truetype(FONT, SIZE)
    font.set_variation_by_name("Bold Condensed")
    stroke = int(SIZE * 0.022)
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    boxes = []
    widths = [d.textlength(c, font=font) + 2 * stroke for c in TEXT]
    total = sum(widths) + TRACK * SIZE * (len(TEXT) - 1)
    x = (w - total) / 2
    for c, cw in zip(TEXT, widths):
        d.text((x + stroke, top), c, fill=255, font=font, stroke_width=stroke, stroke_fill=255)
        boxes.append(d.textbbox((x + stroke, top), c, font=font, stroke_width=stroke))
        x += cw + TRACK * SIZE
    return np.asarray(im, np.float32) / 255, boxes


def noise(shape, sigma, rng):
    n = gaussian_filter(rng.normal(0, 1, shape), sigma)
    return n / n.std()


def wear(a, rng):
    """Worn like Mercy's: chipped edges, fine scratches on one slant, irregular flecks, faint mottling."""
    h, w = a.shape
    near_edge = gaussian_filter(a, 6)
    edge = (near_edge > 0.25) & (near_edge < 0.85)
    chips = edge & (noise(a.shape, 3.0, rng) + 0.6 * noise(a.shape, 1.0, rng) > 1.55)
    flecks = noise(a.shape, 1.6, rng) > 2.75
    cut = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(cut)
    for _ in range(26):
        x, y = rng.uniform(0, w), rng.uniform(0, h)
        ang = np.radians(rng.normal(-36, 6))
        ln = rng.uniform(50, 170)
        d.line([(x, y), (x + ln * np.cos(ang), y + ln * np.sin(ang))], fill=255, width=int(rng.integers(2, 4)))
    scratches = np.asarray(cut, np.float32) / 255
    keep = 1 - np.clip(chips + flecks + scratches, 0, 1)
    keep = gaussian_filter(keep, 0.6)
    mottle = 0.975 + 0.025 * np.tanh(noise(a.shape, 1.2, rng))
    return np.clip(a * keep * mottle, 0, 1)


def smoke(h, w, x0, y0, rng):
    """A soft plume from (x0, y0): many faint strands round one drifting path, spreading and blurring as they rise."""
    top = 10
    span = y0 - top
    ys = np.arange(top, y0 + 1, 1.0)
    t = (y0 - ys) / span                                        # 0 at the source, 1 at the top
    phase = rng.uniform(0, 6.3)
    base = (x0 + 34 * t ** 1.3 * np.sin(5.2 * t + phase) + 18 * t * np.sin(11 * t + 1.7 * phase)
            + rng.uniform(-30, 30) * t ** 2)
    layer = np.zeros((h, w), np.float32)
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    for _ in range(34):
        off = rng.normal(0, 1) * (2 + 46 * t ** 1.5)            # the strands part as the smoke climbs
        wob = 6 * t * np.sin(rng.uniform(6, 14) * t + rng.uniform(0, 6.3))
        xs = base + off + wob
        a = (np.clip(t * 14, 0, 1) * (1 - t) ** 1.6 * rng.uniform(0.35, 1.0) * 70).astype(int)
        for k in range(len(ys) - 1):
            d.line([(xs[k], ys[k]), (xs[k + 1], ys[k + 1])], fill=int(a[k]), width=2)
    layer = np.asarray(img, np.float32) / 255
    sharp, mid, soft = (gaussian_filter(layer, s) for s in (1.2, 3.5, 8.0))
    tt = np.zeros((h, 1), np.float32)
    tt[top:y0 + 1, 0] = t
    out = np.where(tt < 0.4, sharp + (mid - sharp) * (tt / 0.4), mid + (soft - mid) * ((tt - 0.4) / 0.6))
    return np.clip(out * 1.7, 0, 0.7)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--seed", type=int, default=7)
    p.add_argument("--smoke", action="store_true", help="the smoke curling off the O (logo.png had it; logo2.png doesn't)")
    a = p.parse_args()
    rng = np.random.default_rng(a.seed)

    w, h = 1500, SIZE + SMOKE_H + 140
    alpha, boxes = letters(w, h, SMOKE_H)
    alpha = wear(alpha, rng)
    o = boxes[TEXT.index("O")]                                  # the smoke leaves the top of the O
    ink_top = int(np.argmax(alpha[:, int((o[0] + o[2]) / 2)] > 0.5))
    if a.smoke:
        alpha = np.maximum(alpha, smoke(h, w, (o[0] + o[2]) / 2, ink_top + 6, rng))

    ys, xs = np.where(alpha > 0.03)
    pad = 24
    y0, y1 = max(0, ys.min() - pad), min(h, ys.max() + pad + 1)
    x0, x1 = max(0, xs.min() - pad), min(w, xs.max() + pad + 1)
    rgba = np.dstack([np.broadcast_to(CREAM, alpha.shape + (3,)), alpha * 255]).astype(np.uint8)
    Image.fromarray(rgba[y0:y1, x0:x1], "RGBA").save(OUT, optimize=True)
    print(f"{OUT}: {x1 - x0}x{y1 - y0}, {os.path.getsize(OUT) / 1e3:.0f} KB")


if __name__ == "__main__":
    main()
