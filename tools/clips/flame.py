"""The flame FlameFx draws (src/Smoker.Client/Effects/FlameFx.cs: FlameStyle, Shape, Catch, Noise), line for line, for
previews: the same ribbon (outer envelope and inner core, 10 rows), the same noise, colours and catch. Keep the two in
step: a change to one is a change to both.

The ribbon's colour is premultiplied by its opacity and by the texture's soft profile (CigaretteArt.Flame), drawn
additively, the way the game's Legacy Particles/Additive shader draws it with FlameFx's neutral tint.
"""
import math

import numpy as np

ROWS = 10

STYLES = {
    "Petrol": dict(Height=0.034, Width=0.0125, CoreHeight=0.55, CoreWidth=0.42, CoreLift=0.10, Sway=0.0028, SwayRate=1.6,
                   Flicker=0.14, FlickerRate=3.2, Jitter=0.03, Lick=0.22, Root=(0.30, 0.38, 0.95, 0.45), Body=(1, 0.58, 0.16, 0.62),
                   Tip=(0.85, 0.30, 0.06, 0.30), Core=(1, 0.84, 0.52, 0.58), BlueTo=0.10, FlareTime=0.22, FlareSize=0.3,
                   Settle=0.3, OutTime=0.16, Light=1.05, LightColor=(1, 0.62, 0.30), LightRange=0.55),
    "Jet": dict(Height=0.026, Width=0.0048, CoreHeight=0.42, CoreWidth=0.55, CoreLift=0.04, Sway=0.0004, SwayRate=9,
                Flicker=0.05, FlickerRate=24, Jitter=0.05, Lick=0.05, Root=(0.35, 0.55, 1, 0.70), Body=(0.30, 0.45, 1, 0.42),
                Tip=(0.95, 0.50, 0.25, 0.16), Core=(0.75, 0.88, 1, 0.85), BlueTo=0.75, FlareTime=0.05, FlareSize=0.35,
                   Settle=0.08, OutTime=0.06, Light=0.45, LightColor=(0.72, 0.78, 1), LightRange=0.35),
    "Match": dict(Height=0.019, Width=0.0095, CoreHeight=0.55, CoreWidth=0.45, CoreLift=0.06, Sway=0.0016, SwayRate=2.6,
                  Flicker=0.16, FlickerRate=5, Jitter=0.05, Lick=0.18, Root=(0.45, 0.40, 0.85, 0.35), Body=(1, 0.62, 0.20, 0.62),
                  Tip=(0.90, 0.34, 0.08, 0.30), Core=(1, 0.90, 0.62, 0.80), BlueTo=0.12, FlareTime=0.3, FlareSize=0.85,
                   Settle=0.45, OutTime=0.25, Light=0.8, LightColor=(1, 0.64, 0.32), LightRange=0.45),
    "Storm": dict(Height=0.030, Width=0.0135, CoreHeight=0.65, CoreWidth=0.55, CoreLift=0.02, Sway=0.0022, SwayRate=4,
                  Flicker=0.26, FlickerRate=11, Jitter=0.12, Lick=0.25, Root=(1, 0.80, 0.55, 0.75), Body=(1, 0.62, 0.22, 0.70),
                  Tip=(0.95, 0.36, 0.10, 0.32), Core=(1, 0.95, 0.80, 0.90), BlueTo=0.02, FlareTime=0.25, FlareSize=0.7,
                   Settle=0.4, OutTime=0.3, Light=1.25, LightColor=(1, 0.70, 0.40), LightRange=0.6),
    "Gas": dict(Height=0.024, Width=0.0092, CoreHeight=0.5, CoreWidth=0.45, CoreLift=0.12, Sway=0.0012, SwayRate=2.2,
                Flicker=0.08, FlickerRate=4, Jitter=0.025, Lick=0.12, Root=(0.25, 0.42, 1, 0.60), Body=(1, 0.62, 0.20, 0.58),
                Tip=(0.90, 0.36, 0.08, 0.26), Core=(1, 0.90, 0.62, 0.72), BlueTo=0.18, FlareTime=0.08, FlareSize=0.25,
                   Settle=0.15, OutTime=0.1, Light=0.9, LightColor=(1, 0.66, 0.34), LightRange=0.5),
}


def frac(x):
    return x - math.floor(x)


def hash1(n, seed):
    return frac(math.sin(n * 127.1 + seed * 311.7) * 43758.5453)


def noise(x, seed):
    i = math.floor(x)
    f = x - i
    u = f * f * (3 - 2 * f)
    a, b = hash1(i, seed), hash1(i + 1, seed)
    return a + (b - a) * u


def smoothstep(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def lerp4(a, b, u):
    return tuple(x + (y - x) * u for x, y in zip(a, b))


def rise_time(st):
    """FlameFx.Rise: the bloom from spark to flare."""
    return min(max(st["FlareTime"] * 0.45, 0.035), 0.12)


def catch(st, since):
    if since < 0:
        return 0.0
    rise = rise_time(st)
    if since < rise:
        return 0.15 + (1 + st["FlareSize"] - 0.15) * since / rise
    if since < st["FlareTime"]:
        return 1 + st["FlareSize"]
    u = min(max((since - st["FlareTime"]) / max(st["Settle"], 0.01), 0), 1)
    return 1 + st["FlareSize"] * (1 - u * u * (3 - 2 * u))


LAYERS = 4          # 0 halo, 1 body, 2 core, 3 blue cup (FlameFx.Layers)


def shape(kind, t, since, axis, lean, to_cam, seed=37.0, scale=1.0, dying=0.0, bright=1.0):
    """(verts (ROWS*2*LAYERS,3) offsets from the root, colours, energy) as FlameFx.Shape.

    Four layers, drawn additively: a faint wide halo in the light's colour; the luminous body, its root faded in a little
    above the nozzle (the blue zone shows under it), yellow-orange deepening to an orange licking tip; a warm core (not
    white); a short wide translucent blue cup at the root. A brightness ripple runs up the body."""
    st = STYLES[kind]
    grow = catch(st, since)
    # catching: fades in over the bloom; going out (dying 0..1 of OutTime): sinks toward the root and fades
    appear = smoothstep(0, rise_time(st), since)
    fall = smoothstep(0, 1, dying)
    fade = appear * (1 - fall) * (1 - fall) * max(0.0, bright)
    grow *= 1 - 0.75 * fall
    flick = 1 + st["Flicker"] * (noise(t * st["FlickerRate"], seed) * 2 - 1) + st["Jitter"] * (noise(t * st["FlickerRate"] * 3.7, seed + 7) * 2 - 1)
    h = st["Height"] * scale * min(grow, 1 + st["FlareSize"] * 0.5) * flick
    w = st["Width"] * scale * (1 + (grow - 1) * 0.6) * (1 + 0.4 * st["Jitter"] * (noise(t * 13, seed + 3) * 2 - 1))
    up = np.asarray(axis, float) / np.linalg.norm(axis) + np.asarray(lean, float)
    up /= np.linalg.norm(up)
    side = np.cross(up, to_cam)
    side = side / np.linalg.norm(side) if np.linalg.norm(side) > 1e-6 else np.cross(up, [1.0, 0, 0])
    flare = min(max((grow - 1) / max(st["FlareSize"], 0.01), 0), 1)
    cup = max(0.25, min(0.95, st["BlueTo"] * 1.4))
    ripple = min(0.45, st["Flicker"] * 1.6)
    V = np.zeros((ROWS * 2 * LAYERS, 3))
    C = np.zeros((ROWS * 2 * LAYERS, 4))
    for layer in range(LAYERS):
        for i in range(ROWS):
            s = i / (ROWS - 1)
            lick = 1 + st["Lick"] * s * s * (noise(t * st["FlickerRate"] * 1.9 - s * 3, seed + 11) * 2 - 1)
            sway = st["Sway"] * scale * s ** 1.6 * ((noise(t * st["SwayRate"] - s * 1.7, seed + 21) * 2 - 1)
                                                    + 0.5 * (noise(t * st["SwayRate"] * 2.9 - s * 4, seed + 29) * 2 - 1))
            # a teardrop: a rounded root, widest a third of the way up, full shoulders, a soft point
            taper = math.sin(s / 0.32 * math.pi * 0.5) * 0.7 + 0.3 if s < 0.32 else max(0.0, 1 - (s - 0.32) / 0.68) ** 0.8
            wave = 1 + ripple * (noise(t * st["FlickerRate"] * 1.3 - s * 4.5, seed + 41) * 2 - 1)
            if layer == 0:          # halo
                lh, lift, half = h * 1.5, -h * 0.12, w * 1.7 * (0.55 + 0.45 * math.sin(s * math.pi))
                col = list(st["LightColor"]) + [0.07 * st["Light"] * math.sin(s * math.pi)]
                c = up * (lift + lh * s) + side * sway * 0.5
            elif layer == 1:        # body
                lh, lift = h, h * 0.06
                half = w * 0.5 * taper * lick
                if s < cup:
                    col = list(lerp4(st["Root"], st["Body"], smoothstep(0, 1, s / cup)))
                else:
                    col = list(lerp4(st["Body"], st["Tip"], smoothstep(0, 1, (s - cup) / (1 - cup))))
                col[3] *= (1 - smoothstep(0.72, 1, s)) * smoothstep(cup * 0.2, cup * 0.9, s) * wave
                c = up * (lift + lh * s * lick) + side * sway
            elif layer == 2:        # core
                lh, lift = h * st["CoreHeight"], h * max(st["CoreLift"], cup * 0.55)
                half = w * st["CoreWidth"] * 0.5 * taper
                col = list(lerp4(st["Core"], st["Body"], 0.25))
                col[3] *= 0.7 * (1 - smoothstep(0.5, 1, s)) * smoothstep(0, 0.2, s) * wave
                c = up * (lift + lh * s) + side * sway
            else:                   # blue cup
                # a bowl round the body's root: narrow at the nozzle, opening up, fading into the body
                lh, lift = h * cup, 0.0
                half = w * 0.5 * (0.25 + 0.85 * math.sin(min(1.0, s / 0.7) * math.pi * 0.5))
                col = list(st["Root"])
                col[3] *= 0.6 * smoothstep(0.02, 0.12, st["BlueTo"]) * (1 - smoothstep(0.35, 1, s)) * smoothstep(0, 0.1, s)
                c = up * (lift + lh * s) + side * sway * 0.3
            k = layer * ROWS * 2 + i * 2
            V[k], V[k + 1] = c - side * half, c + side * half
            if layer in (1, 2):     # a flare burns a little whiter and brighter
                white = (1, 0.88, 0.62, min(1.0, col[3] * 1.15))
                col = list(lerp4(col, white, flare * 0.3))
            col[3] *= fade
            C[k] = C[k + 1] = col
    energy = min(max(flick * (1 + (grow - 1) * 0.7) * appear * (1 - fall), 0), 2.2)
    return V, C, energy


def profile(u, v):
    """CigaretteArt.Flame's opacity (without its faint streaks)."""
    x = (u * 2 - 1) * 1.08
    across = np.clip(1 - x * x, 0, 1)
    across = across * across * (3 - 2 * across)
    root = np.clip(v / 0.12, 0, 1)
    root = root * root * (3 - 2 * root)
    tip = 1 - np.clip((v - 0.82) / 0.18, 0, 1) ** 2 * (3 - 2 * np.clip((v - 0.82) / 0.18, 0, 1))
    return np.clip(across * root * tip, 0, 1)


_TEX = None


def texture():
    global _TEX
    if _TEX is None:
        v, u = np.mgrid[0:128, 0:64]
        a = profile((u + 0.5) / 64, 1 - (v + 0.5) / 128)
        _TEX = np.repeat(a[..., None], 3, axis=2)
    return _TEX


def items(kind, base, up, eye, t, since, lean=(0, 0, 0)):
    """Raster items (additive) for a flame rooted at `base`, facing `eye`, and its light (pos, colour, range)."""
    to_cam = np.asarray(eye, float) - np.asarray(base, float)
    V, C, energy = shape(kind, t, since, up, lean, to_cam)
    st = STYLES[kind]
    uv = np.zeros((ROWS * 2 * LAYERS, 2))
    for layer in range(LAYERS):
        for i in range(ROWS):
            k = layer * ROWS * 2 + i * 2
            uv[k] = (0, i / (ROWS - 1))
            uv[k + 1] = (1, i / (ROWS - 1))
    tris = []
    for layer in range(LAYERS):
        b = layer * ROWS * 2
        for i in range(ROWS - 1):
            a0, a1, c0, c1 = b + i * 2, b + i * 2 + 1, b + i * 2 + 2, b + i * 2 + 3
            tris += [(a0, c0, a1), (a1, c0, c1)]
    tris = np.array(tris)
    out = []
    # premultiplied: rgb * alpha, per triangle (the rasteriser's additive layers take a per-vertex alpha and a colour)
    rgb = C[:, :3]
    for layer in range(LAYERS):
        sel = tris[(tris < (layer + 1) * ROWS * 2).all(1) & (tris >= layer * ROWS * 2).all(1)]
        out.append({"v": V + base, "t": sel, "uv": uv, "tex": texture(), "add": True, "alpha": C[:, 3],
                    "color": per_tri(rgb, sel), "emit": 1.0})
    light = (np.asarray(base) + np.asarray(up) / np.linalg.norm(up) * st["Height"] * 0.35,
             tuple(0.5 * st["Light"] * energy * c for c in st["LightColor"]), st["LightRange"] * 0.25)
    return out, light


def per_tri(rgb, tris):
    return rgb[tris].mean(1)
