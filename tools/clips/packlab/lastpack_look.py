"""Stills of the pack's contents per count (top view + front cut-away) and of the crumple (four stages, two views), shaded, UV checker."""
import sys, numpy as np, matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from mpl_toolkits.mplot3d.art3d import Poly3DCollection
D = sys.argv[1]
R, L = 0.0039, 0.0825
HW, TH, HH = 0.0303, 0.0273, 0.0474
# --- fill
rows = [l.split() for l in open(f"{D}/fill.txt")]
fig, axs = plt.subplots(2, 6, figsize=(18, 7))
for ax, n in zip(axs.flat, [20, 15, 10, 8, 6, 5, 4, 3, 2, 1, 12, 18]):
    r = next(x for x in rows if int(x[1]) == n)
    v = np.array(r[2:], float).reshape(-1, 6)
    ax.add_patch(plt.Rectangle((-HW, 0), 2 * HW, TH, fill=False))
    for k, f in enumerate(v):
        fil, ax_ = f[:3], f[3:]
        bot = fil + ax_ * L
        ax.add_patch(plt.Circle(bot[:2], R, color="0.8"))                  # its bottom on the floor
        ax.add_patch(plt.Circle(fil[:2], R, color="orange" if k == 0 else "tan", alpha=.9))   # filter end from above (orange: the one taken)
        ax.plot([bot[0], fil[0]], [bot[1], fil[1]], "k-", lw=.6)
    ax.set_title(f"{n} left ({len(v) - 1} besides the one taken)")
    ax.set_aspect("equal"); ax.set_xlim(-HW - .002, HW + .002); ax.set_ylim(-.002, TH + .002); ax.invert_yaxis()
plt.tight_layout(); plt.savefig(f"{D}/fill.png", dpi=70)
# --- crush
def obj(p):
    V, T, F = [], [], []
    for l in open(p):
        s = l.split()
        if not s: continue
        if s[0] == "v": V.append([float(x) for x in s[1:]])
        elif s[0] == "vt": T.append([float(x) for x in s[1:]])
        elif s[0] == "f": F.append([int(x.split("/")[0]) - 1 for x in s[1:]])
    return np.array(V), np.array(T), np.array(F)
fig = plt.figure(figsize=(16, 8))
light = np.array([0.4, -0.7, -0.5]); light /= np.linalg.norm(light)
for k, c in enumerate(["000", "035", "070", "100"]):
    V, T, F = obj(f"{D}/crush_{c}.obj")
    for row, (el, az) in enumerate([(20, -70), (-15, 30)]):
        ax = fig.add_subplot(2, 4, 1 + k + 4 * row, projection="3d")
        tri = V[F]
        n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-12
        uv = T[F].mean(1)
        chk = ((np.floor(uv[:, 0] * 24) + np.floor(uv[:, 1] * 24)) % 2)
        base = np.stack([0.75 + 0.2 * chk, 0.25 + 0.1 * chk, 0.2 + 0.1 * chk], 1)
        shade = 0.35 + 0.65 * np.clip(-(n @ light), 0, 1)
        ax.add_collection3d(Poly3DCollection(tri, facecolors=base * shade[:, None], edgecolor="none"))
        ax.set_xlim(-.05, .05); ax.set_ylim(-.04, .06); ax.set_zlim(-.05, .05); ax.set_box_aspect((1, 1, 1))
        ax.view_init(el, az); ax.set_axis_off(); ax.set_title(f"crush {int(c)}%")
plt.tight_layout(); plt.savefig(f"{D}/crush.png", dpi=70)
