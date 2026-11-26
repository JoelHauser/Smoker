"""The flames FlameFx draws, offline (flame.py, the same ribbon): each kind from catching to burning steady, against a
daylight background and a dark one, with a matte card beside it lit by its light; and a GIF of each at 30 fps.

    python -I tools/clips/flamesheet.py OUT_DIR
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import flame  # noqa: E402
import raster  # noqa: E402

KINDS = ["Gas", "Petrol", "Jet", "Match", "Storm"]
TIMES = [0.0, 0.02, 0.05, 0.1, 0.18, 0.3, 0.5, 0.8, 1.2, 2.0]


def card():
    """A matte grey card 1.5 cm behind and left of the flame (a stand-in for the hand it lights)."""
    v = np.array([[-0.05, -0.01, 0.015], [0.0, -0.01, 0.015], [0.0, 0.05, 0.015], [-0.05, 0.05, 0.015]])
    return {"v": v, "t": np.array([[0, 1, 2], [0, 2, 3]]), "color": (0.55, 0.52, 0.5), "spec": 0.0}


def shot(kind, t, since, bg, ambient, size=(220, 300)):
    eye = np.array([0.0, 0.02, -0.11])
    target = np.array([0.0, 0.017, 0.0])
    items, light = flame.items(kind, np.zeros(3), np.array([0.0, 1.0, 0.0]), eye, t, since)
    return raster.render([card()] + items, eye, raster.look(eye, target), size=size, fov=30, bg=bg, ambient=ambient,
                         light=(0.3, 0.8, -0.5), light_points=[light], label=f"{kind} {since:.2f}s")


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for label, bg, amb in (("day", (150, 160, 170), 0.55), ("dark", (6, 6, 8), 0.02)):
        imgs = [shot(k, 10.0 + s, s, bg, amb) for k in KINDS for s in TIMES]
        raster.sheet(imgs, len(TIMES)).save(os.path.join(out, f"flames_{label}.png"))
    for k in KINDS:
        frames = [shot(k, 10.0 + f / 30, f / 30, (6, 6, 8), 0.02, size=(180, 240)) for f in range(0, 60)]
        raster.gif(frames, os.path.join(out, f"flame_{k.lower()}.gif"), fps=30)
    print("wrote", out)


if __name__ == "__main__":
    main()
