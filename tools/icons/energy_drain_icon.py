"""The slower energy drain's status icon, built on the game's own Exhausted icon (effect_exhausted, 24x22) so it matches the
vanilla set: its frame, slate ground and energy bolt are kept pixel for pixel; only the red empty-energy bar (the part that
says 'exhausted') is replaced, by an hourglass (energy that lasts) in the icon's own palette with green sand (a buff).

    python -I tools/icons/energy_drain_icon.py EXHAUSTED_PNG OUT_PNG [SAND]     (shipped: amber, Joel 2026-12-05)
EXHAUSTED_PNG: the game's effect_exhausted texture (resources.assets), exported locally; it is not shipped in this repo.
"""
import statistics
import sys

from PIL import Image

SANDS = {"green": ((150, 196, 62), (96, 140, 34)), "amber": ((224, 178, 74), (164, 116, 40)), "pale": ((200, 226, 228), (128, 160, 164))}


def lum(p):
    return p[0] + p[1] + p[2]


def build(src, sand="green"):
    im = Image.open(src).convert("RGBA")
    px = im.load()
    W, H = im.size
    assert (W, H) == (24, 22), (W, H)
    # 1. clear the bar (cols 2..9, rows 2..19): the ground of the same row, taken from the plain right edge
    for y in range(2, 20):
        ground = [px[x, y] for x in range(17, 22) if lum(px[x, y]) < 200 and abs(px[x, y][0] - px[x, y][2]) < 40]
        if not ground:
            continue
        med = tuple(int(statistics.median(c[i] for c in ground)) for i in range(4))
        for x in range(2, 10):
            # keep the frame's own inner ring (col 2 is the ring on most rows: its pixels are lighter than the ground)
            if x == 2 and lum(px[x, y]) > lum(med) + 30:
                continue
            px[x, y] = med
    frame_hi = px[12, 1]                      # the frame's light top edge
    glass = (143, 187, 191, 255)              # the bolt's pale cyan edge (8fbbbf)
    glass_dim = (88, 110, 116, 255)
    inside = tuple(int(c * 0.55) for c in px[21, 10][:3]) + (255,)        # the ground, darker: empty glass
    s_hi, s_lo = SANDS[sand]
    S, s = s_hi + (255,), s_lo + (255,)
    C = (int(frame_hi[0] * 1.35), int(frame_hi[1] * 1.35), int(frame_hi[2] * 1.4), 255)
    Cd = tuple(int(c * 0.7) for c in C[:3]) + (255,)
    # 2. the hourglass, cols 3..8, rows 3..18 (6 x 16): caps, a glass that narrows to a 2 px neck, sand falling into a pile
    # two bulbs and a 2 px neck, 6 x 12 (cols 3..8, rows 5..16): thin dim glass lit on its left edge only (as the vanilla bar
    # is), the top bulb running low, a thin stream, the pile below
    rows = {
        5:  "cCCCCc",
        6:  "L....g",
        7:  "LSSSSg",
        8:  ".LSSg.",
        9:  "..Ss..",
        10: "..ss..",
        11: ".L.sg.",
        12: "L..s.g",
        13: "L.sSsg",
        14: "LSSSSg",
        15: "LSSSSg",
        16: "cCCCCc",
    }
    pal = {"C": C, "c": Cd, "L": glass, "g": glass_dim, ".": inside, "S": S, "s": s}
    for y, row in rows.items():
        for i, ch in enumerate(row):
            if ch == "." and (i == 0 or i == 5 or (y in (8, 9, 10, 11) and i in (0, 1, 4, 5))):
                continue                       # outside the glass: the ground shows
            px[3 + i, y] = pal[ch]
    return im


if __name__ == "__main__":
    build(sys.argv[1], sys.argv[3] if len(sys.argv) > 3 else "green").save(sys.argv[2])
