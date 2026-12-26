"""Paints the rare golden cigar (original, like the rest of Cigars/Art): one wrapper and one trim, worn by every kind of cigar.

    dotnet run -c Release --project tools/art -- cigars OUT
    python tools/art/cigar_gold.py OUT           (then cigar_bake.py)

leaf_gold: the wrapper's own spiral, chased: a polished ribbon beaded along both edges, and between its turns a tobacco vine in relief
on a dark, punched ground. The sheet is twice as long as wide, between a robusto's proportions and a panetela's.
trim_gold: the band in black and green enamel with gold work, the cap fluted in gold, a gold rim round the cut ends.
Its colours are for the Gold Zibbo's shader (the levels of CigaretteArt.GoldPaper): the alpha is gloss and how much it reflects.
"""
import math

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, gaussian_filter, map_coordinates

import cigar_art as art
from cigar_art import ART, J, Sheet, fbm, noise, normal_map, tobacco

GOLD = np.array([0.50, 0.385, 0.055]) * 255              # polished; the Gold Zibbo's body, a little up
GRIME = np.array([0.155, 0.085, 0.022]) * 255            # what settles in the cuts
POLISH, SATIN, DULL = 0.50, 0.34, 0.09                  # gloss


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# --- the vine, one repeat of it, in millimetres --------------------------------------------------------------------------
W, H, SS = 1024, 2048, 2                                  # the wrapper's sheet
ROUND, LONG = 60.0, 120.0                                 # mm: once round it, along it
ROWS = 384                                                # one turn of the ribbon, in rows of the sheet
TURN = LONG * ROWS / H
RUN = math.hypot(ROUND, TURN)                             # the ribbon's own length of a turn
K = 36                                                    # px a mm
PERIOD, FIELD = RUN / 3, 14.4                             # along the ribbon (whole repeats to a turn: see wrapper), across it


class Relief:
    """Shapes raised from a ground, each rounded over from its own outline, the later over the earlier."""

    def __init__(self, w_mm, h_mm, k=K):
        self.k, self.size = k, (int(w_mm * k), int(h_mm * k))
        self.z = np.zeros(self.size[::-1])
        self.on = np.zeros(self.size[::-1])

    def mask(self, draw):
        im = Image.new("L", self.size, 0)
        draw(ImageDraw.Draw(im))
        return np.asarray(im) > 127

    def raise_(self, m, height, wall, base=0.0):
        d = distance_transform_edt(m) / self.k
        t = np.clip(d / wall, 0, 1)
        self.z = np.where(m, np.maximum(base + height * np.sqrt(t * (2 - t)), self.z * 0.35), self.z)
        self.on = np.maximum(self.on, m)

    def groove(self, m, depth, soft=0.05):
        self.z -= depth * gaussian_filter(m.astype(float), soft * self.k)

    def poly(self, pts):
        return self.mask(lambda d: d.polygon([(x * self.k, y * self.k) for x, y in pts], fill=255))

    def stroke(self, pts, w0, w1=None):
        """A line of round dabs, w0 wide at its start, w1 at its end."""
        w1 = w0 if w1 is None else w1
        k = self.k

        def draw(d):
            for i, (x, y) in enumerate(pts):
                r = (w0 + (w1 - w0) * i / (len(pts) - 1)) / 2
                d.ellipse(((x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k), fill=255)
        return self.mask(draw)


def leaf(r, x, y, angle, length, width, bend=0.0, height=0.30):
    """A tobacco leaf from its stalk at x, y: broad, pointed, a little curved, its ribs cut in."""
    ca, sa = math.cos(angle), math.sin(angle)

    def at(t, side):
        off = bend * length * t * t + side
        return x + ca * t * length - sa * off, y + sa * t * length + ca * off

    def half(t):
        return width / 2 * (math.sin(math.pi * t ** 0.80) ** 0.85) * (1 + 0.06 * math.sin(t * 34)) if 0 < t < 1 else 0.0
    ts = np.linspace(0, 1, 70)
    r.raise_(r.poly([at(t, half(t)) for t in ts] + [at(t, -half(t)) for t in ts[::-1]]), height, width * 0.32)
    r.groove(r.stroke([at(t, 0) for t in np.linspace(0.02, 0.93, 160)], 0.26, 0.10), 0.13)
    ribs = np.zeros_like(r.on, bool)
    for t0 in np.linspace(0.14, 0.74, 6):
        for e in (-1, 1):
            ribs |= r.stroke([at(t0 + 0.17 * s, e * half(min(0.97, t0 + 0.17 * s)) * 0.86 * s) for s in np.linspace(0, 1, 50)], 0.15, 0.08)
    r.groove(ribs, 0.075, 0.035)


def flower(r, x, y, size, turn=0.0, height=0.34):
    """The tobacco plant's own: a star of five points round a trumpet."""
    pts = []
    for i in range(100):
        a = 2 * math.pi * i / 100
        q = abs(((a * 5 / (2 * math.pi)) % 1) - 0.5) * 2                      # 0 at a point, 1 between two
        R = size * (1 - 0.46 * q ** 0.75)
        pts.append((x + R * math.cos(a + turn + math.pi / 5), y + R * math.sin(a + turn + math.pi / 5)))
    r.raise_(r.poly(pts), height, size * 0.34)
    for i in range(5):
        a = turn + math.pi / 5 + 2 * math.pi * (i + 0.5) / 5
        r.groove(r.stroke([(x + size * s * math.cos(a), y + size * s * math.sin(a)) for s in np.linspace(0.24, 0.84, 40)], 0.10 * size / 2, 0.05), 0.09, 0.035)
    ring = r.stroke([(x + size * 0.23 * math.cos(a), y + size * 0.23 * math.sin(a)) for a in np.linspace(0, 6.3, 60)], 0.10 * size)
    r.groove(ring, 0.16, 0.04)


def vine():
    """(height, 0..1 where the work is) of one PERIOD by FIELD of it, repeating along x."""
    r = Relief(PERIOD * 3, FIELD)
    mid, amp = FIELD / 2, 3.55

    def stem(x):
        return x, mid + amp * math.sin(2 * math.pi * x / PERIOD)
    r.raise_(r.stroke([stem(x) for x in np.linspace(-2, PERIOD * 3 + 2, 2600)], 0.95), 0.26, 0.42)
    for n in range(-1, 8):
        side = 1 if n % 2 == 0 else -1                       # crest (+y) or trough
        cx = PERIOD * (0.25 + 0.5 * n)
        # a shoot leaves the stem before the crest and winds up in its hollow, a flower at the end of it
        fx, fy = cx + 0.4, mid - side * 1.75
        x0, y0 = stem(cx - PERIOD * 0.235)
        pts = []
        for s in np.linspace(0, 1, 420):
            a = (math.pi * 1.08 + s * math.pi * 1.35)
            R = 4.15 - 1.25 * s
            sx, sy = fx + R * math.cos(a) * 1.06, fy - side * (-R * math.sin(a))
            w = smooth(0, 0.22, s)
            pts.append((x0 + (sx - x0) * w, y0 + (sy - y0) * w))
        r.raise_(r.stroke(pts, 0.66, 0.40), 0.22, 0.28)
        flower(r, fx, fy, 2.75, turn=0.3 * side)
        # two leaves off the outside of the crest, into the corners, and berries between them
        lx, ly = stem(cx)
        leaf(r, lx + 0.5, ly, side * 0.34, 7.6, 3.7, side * -0.20)
        leaf(r, lx - 0.5, ly, math.pi - side * 0.36, 5.6, 2.9, side * 0.20)
        for ox, oy, q in ((-0.62, 1.25, 0.46), (0.55, 1.30, 0.46), (-0.05, 2.25, 0.46)):
            r.raise_(r.stroke([(lx + ox, ly + side * oy)] * 2, q * 2), 0.26, q)
    a, b = int(PERIOD * K), int(PERIOD * 2 * K)
    return r.z[:, a:b], r.on[:, a:b].astype(float)


def beads(along, across, pitch, radius, height):
    """A milled row: half round beads every `pitch` along a line at across = 0."""
    d = np.hypot((along / pitch % 1.0 - 0.5) * pitch, across) / radius
    return height * np.sqrt(np.clip(1 - d * d, 0, 1))


def unevenness(h, w, k, seed):
    """How the tone and the shine drift over a surface."""
    return (0.055 * fbm(h, w, 4.5 * k, seed, 3) + 0.018 * noise(h, w, 0.5 * k, 0.5 * k, seed + 9), 0.045 * fbm(h, w, 2.4 * k, seed + 20, 3))


def finish(z, ground, k, uneven, polish):
    """Height (mm) to (colour, gloss) as handled gold: the cuts dark and dull, what stands proud of them bright and worn smooth. ground: 0..1 where
    it was punched and left matt; polish: 0..1 where it is burnished."""
    tone, shine = uneven
    proud = np.clip((z - gaussian_filter(z, 0.32 * k, mode="wrap")) / 0.085, -1, 1)
    hollow = np.clip((gaussian_filter(z, 1.1 * k, mode="wrap") - z) / 0.15, 0, 1)
    edge = np.clip(proud, 0, 1)
    dirt = np.clip(0.80 * ground + 0.75 * np.clip(-proud, 0, 1) + 0.30 * hollow * ground, 0, 1)
    c = (GOLD * (1 - dirt[..., None]) + GRIME * dirt[..., None]) * ((1 + tone) * (1 + 0.30 * edge * (1 - ground)))[..., None]
    g = SATIN + (POLISH - SATIN) * np.maximum(polish, edge)
    g = (g + shine) * (1 - dirt) + DULL * dirt
    return c, np.clip(g, 0.05, 0.58)


# --- the wrapper -----------------------------------------------------------------------------------------------------------
def wrapper():
    """One turn of the ribbon, repeated along it to the last texel: the bake packs a repeat to nearly nothing (cigar_bake.py)."""
    k = W * SS / ROUND
    y, x = np.mgrid[0:ROWS * SS, 0:W * SS] + 0.5
    x, y = x / k, LONG - y / k                             # y up from the cap's edge
    run = RUN
    s = y / TURN + x / ROUND
    turn = np.floor(s)
    wide = TURN * ROUND / run                             # the ribbon, square across
    across = (s - turn) * wide
    along = ((x - turn * ROUND) * ROUND - y * TURN) / run
    border = (wide - FIELD) / 2
    tile_z, tile_on = vine()
    at = [np.clip((across - border) * K, 0, tile_z.shape[0] - 1), along % PERIOD * K]
    field = smooth(0.0, 0.16, across - border) * smooth(0.0, 0.16, wide - border - across)
    vz, on = (map_coordinates(t, at, order=1, mode="grid-wrap") for t in (tile_z, tile_on))
    on = smooth(0.3, 0.7, on)
    # punched ground: small round dents, close together
    gx, gy = along / (run / 104), across / 0.54
    gx = gx + 0.5 * (np.floor(gy) % 2)
    dent = np.clip(1 - np.hypot(gx % 1 - 0.5, gy % 1 - 0.5) / 0.46, 0, 1)
    EDGE = 0.27                                            # how far the polished ribbon stands over the ground
    z = EDGE * (1 - field) + field * (vz - 0.05 * dent * (1 - on))
    ground = field * (1 - on)
    # the beads along both edges of the ribbon, each row in a channel of its own
    for d in (across - border + 0.72, wide - border - across + 0.72):
        z -= 0.13 * (1 - smooth(0.36, 0.52, np.abs(d)))
        z += beads(along, d, run / 74, 0.40, 0.20)
    # one turn of the wrapper laid over the next: the step of an ordinary cigar's leaf
    under = wide - across
    z += 0.10 * np.exp(-across / 1.3) - 0.10 * np.exp(-under / 0.22)
    polish = (1 - field) * (1 - 0.5 * np.exp(-under / 0.25))
    uneven = unevenness(ROWS * SS, W * SS, k, 900)
    x, z, ground, polish, *uneven = (np.tile(a, (H // ROWS + 1, 1))[:H * SS] for a in (x, z, ground, polish, *uneven))
    y = LONG - (np.arange(H * SS)[:, None] + 0.5) / k * np.ones_like(x)
    # plain collars at the cap's edge and the foot, over it all: a bead row, a ring cut in, bright metal
    for d, size in ((y, 1.5), (LONG - y, 3.4)):
        inside = 1 - smooth(size, size + 0.12, d)
        z = z * (1 - inside) + 0.34 * inside
        ground, polish = ground * (1 - inside), np.maximum(polish * (1 - inside), inside)
        ring = d - size + 0.62
        z -= 0.14 * (1 - smooth(0.38, 0.54, np.abs(ring)))
        z += beads(x, ring, ROUND / 66, 0.42, 0.21)
        if size > 2:
            z -= 0.09 * np.exp(-((d - 1.75) / 0.13) ** 2)
        z -= 0.20 * smooth(0.5, 0.0, d)                   # rounded over to its end
    c, g = finish(z, ground, k, uneven, polish)
    n = normal_map(z, k, 1.0, True)
    save("leaf_gold", *(a.reshape(H, SS, W, SS, -1).mean((1, 3)).squeeze() for a in (c, g, n)))


# --- the trim ----------------------------------------------------------------------------------------------------------------
ENAMEL, GREEN, GREEN_LIT = (10, 10, 13), (3, 66, 45), (12, 165, 108)


def trim():
    """One sheet for every kind: the bands and discs are the same shapes at their own sizes (a robusto's here)."""
    p = J["cigars"]["robusto"]
    w, h = 1024, 512
    col, glo, nor = np.zeros((h, w, 3)), np.full((h, w), 0.04), np.zeros((h, w, 3))
    nor[..., 2] = 1

    def put(rect, c, g, z, ppm):
        x, y, b, a = round(rect[0] * w), round((1 - rect[1] - rect[3]) * h), round(rect[2] * w), round(rect[3] * h)
        for sheet, m in ((col, c), (glo, g), (nor, normal_map(z, ppm))):
            sheet[y:y + a, x:x + b] = fit(m, b, a)

    T = J["trim"]
    put(T["band"], *band(p, w))
    for name, seed in (("foot", 14), ("cut", 26)):
        size = round(T[name][2] * w)
        c, g, z = tobacco(size, seed)
        ppm = size / (2000 * p["radius"])
        r = rim(size)
        gold = smooth(0.905, 0.925, r)
        z = z * (1 - gold) + (0.25 * np.sqrt(np.clip(1 - ((r - 0.965) / 0.06) ** 2, 0, 1))) * gold
        c = c * (0.8 if name == "cut" else 1.0) * (1 - 0.5 * smooth(0.86, 0.905, r) * (1 - gold))[..., None]
        put(T[name], c * (1 - gold[..., None]) + GOLD * 1.1 * gold[..., None], g * (1 - gold) + POLISH * gold, z, ppm)
    size = round(T["cap"][2] * w)
    put(T["cap"], *cap(size))
    save("trim_gold", col, glo, nor)


def fit(m, w, h):
    if m.shape[:2] == (h, w):
        return m
    layers = [np.asarray(Image.fromarray(a.astype(np.float32)).resize((w, h), Image.LANCZOS)) for a in np.moveaxis(np.atleast_3d(m), 2, 0)]
    return np.stack(layers, -1).squeeze()


def rim(size):
    y, x = (np.mgrid[0:size, 0:size] + 0.5) / size * 2 - 1
    return np.hypot(x, y)


def cap(size):
    """The head from its end: flutes running down from a small flower to the collar at the wrapper's edge."""
    ss, across = 3, 28.0
    n = size * ss
    k = n / across
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / k - across / 2
    r, a = np.hypot(x, y), np.arctan2(y, x)
    count = 20
    q = np.abs((a * count / (2 * math.pi)) % 1 - 0.5) * 2                     # 1 in the cut between two flutes
    flute = smooth(4.4, 5.4, r) * (1 - smooth(11.3, 12.0, r))
    z = 0.42 * np.sqrt(np.clip(1 - q ** 2.4, 0, 1)) * flute + 0.36 * (1 - flute)
    ground = 0.75 * flute * smooth(0.80, 0.97, q)
    for at, count_b in ((4.0, 26), (12.65, 66)):
        z -= 0.16 * (1 - smooth(0.42, 0.60, np.abs(r - at)))
        z += beads(a * count_b / (2 * math.pi), (r - at) / (2 * math.pi * at / count_b), 1.0, 0.46, 0.24)
    f = Relief(across, across, k)
    f.z, f.on = np.zeros((n, n)), np.zeros((n, n))
    f.size = (n, n)
    flower(f, across / 2, across / 2, 3.0, 0.3, 0.4)
    centre = r < 3.45
    z = np.where(centre, f.z, z)
    ground = np.where(centre, 0.8 * (1 - f.on), ground)
    c, g = finish(z, ground, k, unevenness(n, n, k, 940), 1 - ground)
    down = lambda m: m.reshape(size, ss, size, ss, -1).mean((1, 3)).squeeze()
    return down(c), down(g), down(z), k / ss


def band(p, px_w):
    around, tall = 2 * math.pi * p["radius"] * 1000, 2 * p["medallion"] * 1000
    s = Sheet(around, tall, px_w, round(px_w * tall / around))
    k = s.k
    y, x = (np.mgrid[0:s.H, 0:s.W] + 0.5) / k
    half = np.interp(x / around, np.linspace(0, 1, len(p["bandHalf"])), p["bandHalf"]) * 1000
    inner = half - np.abs(y - tall / 2)                                       # mm in from its cut edge
    cx, cy = around / 2, tall / 2
    disc = np.hypot(x - cx, y - cy)
    R = 6.35
    gold = np.zeros((s.H, s.W))                                               # where it is metal, the rest enamel
    z = np.zeros((s.H, s.W))

    def metal(m, height):
        nonlocal gold, z
        gold, z = np.maximum(gold, m), z * (1 - m) + height * m

    def solid(m, height, wall):
        d = distance_transform_edt(m > 0.5) / k
        t = np.clip(d / wall, 0, 1)
        metal(m, height * np.sqrt(t * (2 - t)) + 0.02)
    line = lambda d, r: 1 - smooth(r - 0.03, r + 0.03, np.abs(d))
    # the vine again, small, round the back and as far as the lettering
    tile_z, tile_on = vine()
    scale = 2 * (p["bandHalf"][0] * 1000 - 1.75) / FIELD
    repeat = around / round(around / (PERIOD * scale))
    at = [np.clip(((y - cy) / scale + FIELD / 2) * K, 0, tile_z.shape[0] - 1), (x % repeat) / repeat * PERIOD * K]
    lettering = 12.2
    vz, von = (map_coordinates(t, at, order=1, mode="grid-wrap") for t in (tile_z, tile_on))
    away = smooth(R + lettering, R + lettering + 0.1, np.abs(x - cx)) * (np.abs(y - cy) < FIELD * scale / 2)
    metal(smooth(0.35, 0.65, von) * away, vz * 0.55)
    # its border: a broad bright edge, a milled row, a hair line
    metal(1 - smooth(0.62, 0.68, inner), 0.16)
    row = np.where(inner < 1.45, inner - 1.02, 9.0)
    b = beads(x, row, around / 84, 0.33, 0.20)
    metal((b > 0.02).astype(float), b)
    metal(line(inner - 1.55, 0.07), 0.05)
    # the medallion: green enamel over a sunburst cut in the metal under it, in a milled ring
    metal(1 - smooth(R + 0.95, R + 1.0, disc), 0.18)
    a = np.arctan2(y - cy, x - cx)
    b = beads(a * 46 / (2 * math.pi), (disc - R - 0.42) / (2 * math.pi * (R + 0.42) / 46), 1.0, 0.44, 0.22)
    z = np.where(np.abs(disc - R - 0.42) < 0.44, 0.04 + b, z)
    green = 1 - smooth(R - 0.12, R - 0.06, disc)
    gold, z = gold * (1 - green), z * (1 - green)
    burst = np.abs((a * 36 / (2 * math.pi) + 0.35 * np.sin(disc * 1.5)) % 1 - 0.5) * 2
    z += green * 0.035 * burst * smooth(0.6, 2.5, disc)
    metal(line(disc - R + 0.62, 0.075), 0.06)
    # its emblem: two leaves crossed under a flower
    k_art = Relief(tall, tall, k)
    k_art.size = (s.H, s.H)
    k_art.z, k_art.on = np.zeros((s.H, s.H)), np.zeros((s.H, s.H))
    for e in (-1, 1):
        leaf(k_art, cy - e * 0.9, cy + 4.6, -math.pi / 2 + e * 0.80, 7.6, 3.5, e * -0.17, 0.34)
    flower(k_art, cy, cy - 1.55, 2.75, -math.pi / 2 + math.pi / 5 * 2, 0.40)
    x0 = int(round((cx - cy) * k))
    full_z, full = np.zeros_like(z), np.zeros_like(z)
    full_z[:, x0:x0 + s.H], full[:, x0:x0 + s.H] = k_art.z, k_art.on
    metal(full, full_z + 0.02)
    # and the golden cigarette's own stamp either side
    for e in (-1, 1):
        solid(s.text("SPT", cx + e * (R + 6.45), cy, 3.3, art.SERIF_B, 0.35), 0.20, 0.30)
        # a milled bar where the vine begins
        b = beads(y - cy, x - (cx + e * (R + lettering - 0.35)), 0.72, 0.31, 0.18) * (inner > 1.7)
        metal((b > 0.02).astype(float), b)
    z += noise(s.H, s.W, 0.35 * k, 0.35 * k, 950, False) * 0.0012
    c, g = finish(z, np.zeros_like(z), k, unevenness(s.H, s.W, k, 960), np.full_like(z, 0.7))
    lit = np.clip(1 - disc / R, 0, 1) * 0.55 + 0.45 * burst
    enamel = np.asarray(ENAMEL, float) + (np.asarray(GREEN, float) + (np.asarray(GREEN_LIT, float) - GREEN) * lit[..., None] - ENAMEL) * green[..., None]
    enamel_gloss = 0.035 + 0.02 * green                                       # (the shader mirrors in gold: any shinier and they turn to it)
    # (dark where the metal stands out of it)
    halo = np.clip(gaussian_filter(gold, 0.16 * k) - gold, 0, 1)
    enamel = enamel * (1 - 0.6 * halo)[..., None]
    s.c = c * gold[..., None] + enamel * (1 - gold[..., None])
    s.g = g * gold + enamel_gloss * (1 - gold)
    s.z = z
    s.c *= (1 - 0.45 * np.clip(1 - x / 0.5, 0, 1) ** 2)[..., None]            # the overlap underneath
    return s.done()


def save(name, colour, gloss, normal):
    """As cigar_art's, but its gloss whole and as high as the golden cigarette's."""
    Image.fromarray(np.clip(colour, 0, 255).astype(np.uint8)).save(f"{ART}/{name}_color.jpg", quality=93, subsampling=0, optimize=True)
    Image.fromarray(np.clip(gloss * 255, 0, 255).astype(np.uint8)).save(f"{ART}/{name}_gloss.png", optimize=True)
    Image.fromarray(np.clip(normal * 127.5 + 128, 0, 255).astype(np.uint8)).save(f"{ART}/{name}_normal.jpg", quality=93, subsampling=0, optimize=True)
    print(name, colour.shape[1::-1], flush=True)


if __name__ == "__main__":
    wrapper()
    trim()
