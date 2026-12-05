"""Candidate status-effect icons for the cigarette's slower energy drain, drawn in the game's effect-icon style
(24x22 painted tiles: a dark rounded frame, a coloured ground, one bold motif). Drawn 8x and downsampled.

    python -I tools/icons/energy_icons.py OUT_DIR
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFilter

W, H, S = 24, 22, 8
BW, BH = W * S, H * S


def frame(ground_top, ground_bottom):
    img = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, BW - 1, BH - 1], radius=4 * S, fill=(22, 24, 24, 255))
    d.rounded_rectangle([S, S, BW - 1 - S, BH - 1 - S], radius=3 * S, fill=(58, 62, 62, 255))
    g = Image.new("RGBA", (BW, BH))
    gd = ImageDraw.Draw(g)
    for y in range(BH):
        u = y / BH
        c = tuple(int(a + (b - a) * u) for a, b in zip(ground_top, ground_bottom)) + (255,)
        gd.line([(0, y), (BW, y)], fill=c)
    m = Image.new("L", (BW, BH), 0)
    ImageDraw.Draw(m).rounded_rectangle([2 * S, 2 * S, BW - 1 - 2 * S, BH - 1 - 2 * S], radius=2 * S, fill=255)
    img.paste(g, (0, 0), m)
    return img


def bolt(d, cx, cy, h, fill, outline=(40, 28, 0, 255), skew=0.0):
    """A lightning bolt h px tall centred at (cx, cy)."""
    pts = [(0.02, -0.5), (-0.34, 0.10), (-0.04, 0.10), (-0.20, 0.5), (0.36, -0.14), (0.06, -0.14), (0.30, -0.5)]
    P = [(cx + (x + skew * y) * h, cy + y * h) for x, y in pts]
    d.polygon(P, fill=fill, outline=outline, width=max(2, S // 2))


def glow(img, color, box, radius):
    g = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(g).ellipse(box, fill=color)
    g = g.filter(ImageFilter.GaussianBlur(radius))
    return Image.alpha_composite(img, g)


def smoke(d, pts, width, color):
    d.line(pts, fill=color, width=width, joint="curve")


def wisp(x0, y0, length, amp, turns, phase=0.0):
    pts = []
    for i in range(40):
        u = i / 39
        pts.append((x0 + amp * math.sin(u * turns * math.pi * 2 + phase) * (0.4 + u), y0 - u * length))
    return pts


def option_a():
    """Bolt + smoke: the Exhausted icon's bolt on a calm green ground, a smoke wisp curling round it."""
    img = frame((46, 92, 60), (18, 44, 28))
    img = glow(img, (255, 220, 90, 120), (6 * S, 4 * S, 18 * S, 18 * S), 3 * S)
    d = ImageDraw.Draw(img)
    smoke(d, wisp(15.5 * S, 19 * S, 15 * S, 2.2 * S, 1.1, 0.6), int(2.2 * S), (215, 220, 215, 185))
    bolt(d, 10.5 * S, 11 * S, 17 * S, (255, 214, 40, 255))
    return img


def option_b():
    """Cigarette + bolt: a lit cigarette across the bottom, a bolt rising out of its smoke."""
    img = frame((54, 70, 74), (22, 30, 34))
    d = ImageDraw.Draw(img)
    # cigarette, lying slightly tilted
    a = math.radians(-12)
    def rot(x, y, cx=12 * S, cy=16 * S):
        return (cx + x * math.cos(a) - y * math.sin(a), cy + x * math.sin(a) + y * math.cos(a))
    L, R = -8 * S, 7 * S
    d.polygon([rot(L, -1.3 * S), rot(-3 * S, -1.3 * S), rot(-3 * S, 1.3 * S), rot(L, 1.3 * S)], fill=(214, 140, 60, 255))
    d.polygon([rot(-3 * S, -1.3 * S), rot(R, -1.3 * S), rot(R, 1.3 * S), rot(-3 * S, 1.3 * S)], fill=(238, 236, 228, 255))
    img = glow(img, (255, 110, 30, 200), (rot(R, 0)[0] - 2 * S, rot(R, 0)[1] - 2 * S, rot(R, 0)[0] + 2 * S, rot(R, 0)[1] + 2 * S), S)
    d = ImageDraw.Draw(img)
    d.ellipse([rot(R, 0)[0] - 1.2 * S, rot(R, 0)[1] - 1.3 * S, rot(R, 0)[0] + 1.0 * S, rot(R, 0)[1] + 1.3 * S], fill=(255, 120, 30, 255))
    smoke(d, wisp(rot(R, 0)[0], rot(R, 0)[1] - 1.5 * S, 9 * S, 1.2 * S, 0.8), int(1.7 * S), (210, 214, 214, 170))
    bolt(d, 10 * S, 8 * S, 11.5 * S, (255, 214, 40, 255))
    return img


def option_c():
    """Slow bolt: the bolt with an hourglass, on the stimulant-buff green (a buff that stretches your energy)."""
    img = frame((96, 128, 20), (40, 62, 8))
    img = glow(img, (255, 240, 120, 110), (3 * S, 3 * S, 15 * S, 19 * S), 3 * S)
    d = ImageDraw.Draw(img)
    bolt(d, 8.5 * S, 11 * S, 17 * S, (255, 222, 50, 255))
    # hourglass bottom right
    x, y, w, h = 13.5 * S, 9.5 * S, 6 * S, 9 * S
    d.rectangle([x, y, x + w, y + 0.9 * S], fill=(235, 230, 210, 255))
    d.rectangle([x, y + h - 0.9 * S, x + w, y + h], fill=(235, 230, 210, 255))
    d.polygon([(x + 0.6 * S, y + 0.9 * S), (x + w - 0.6 * S, y + 0.9 * S), (x + w / 2 + 0.4 * S, y + h / 2),
               (x + w - 0.6 * S, y + h - 0.9 * S), (x + 0.6 * S, y + h - 0.9 * S), (x + w / 2 - 0.4 * S, y + h / 2)],
              fill=(30, 40, 20, 255), outline=(235, 230, 210, 255), width=S // 2)
    d.polygon([(x + 1.6 * S, y + h - 1.0 * S), (x + w - 1.6 * S, y + h - 1.0 * S), (x + w / 2, y + h * 0.62)], fill=(240, 200, 90, 255))
    return img


def option_d():
    """Ember bolt: the bolt itself burning like a cigarette's coal (orange to yellow), smoke off its top, dark ground."""
    img = frame((40, 34, 30), (16, 14, 12))
    img = glow(img, (255, 120, 30, 170), (5 * S, 5 * S, 17 * S, 19 * S), 3 * S)
    d = ImageDraw.Draw(img)
    smoke(d, wisp(13 * S, 6 * S, 5 * S, 1.2 * S, 0.9, 1.0), int(1.8 * S), (205, 205, 200, 180))
    bolt(d, 11.5 * S, 12 * S, 17 * S, (255, 150, 40, 255), outline=(90, 30, 0, 255))
    # hot core
    d2 = Image.new("RGBA", img.size, (0, 0, 0, 0))
    bolt(ImageDraw.Draw(d2), 11.5 * S, 12.5 * S, 10 * S, (255, 236, 150, 255), outline=(255, 236, 150, 0))
    return Image.alpha_composite(img, d2)


OPTIONS = {"a_bolt_smoke": option_a, "b_cigarette_bolt": option_b, "c_bolt_hourglass": option_c, "d_ember_bolt": option_d}


def main(out):
    os.makedirs(out, exist_ok=True)
    tiles = []
    for name, fn in OPTIONS.items():
        big = fn()
        small = big.resize((W, H), Image.LANCZOS)
        small.save(os.path.join(out, f"{name}_24.png"))
        big.resize((W * 4, H * 4), Image.LANCZOS).save(os.path.join(out, f"{name}_96.png"))
        tiles.append((name, small))
    return tiles


if __name__ == "__main__":
    main(sys.argv[1])
