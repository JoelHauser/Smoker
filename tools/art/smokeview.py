"""Offline look at the smoke: renders the frames SmokeScenes dumped (the game's own SmokeSim code) from the first-person
camera and from the side, over a bright and two dark backgrounds, the way the game's legacy alpha-blended particle
shader composites them (colour = vertex colour x texture, alpha = vertex alpha x texture alpha), with Unity's billboard
and stretched-billboard geometry.

    dotnet run -c Release --project tools/art -- smoke OUT          (scenes)
    dotnet run -c Release --project tools/art -- OUT/art            (textures)
    python -I tools/art/smokeview.py OUT [scene ...] [--gif]     (strips + close-ups; --gif adds animations, slow)

APPROXIMATE: blending in display space, no HDR, no scene lighting or post-processing, a flat background, the light
tint picked per background by hand (SmokeLight's mapping for an assumed probe brightness). It judges shape, motion,
continuity, softness and relative brightness, not the final in-game look.
"""
import glob
import math
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw

OUT = sys.argv[1]
ART = os.path.join(OUT, "art")
REC = 13              # floats per particle, as SmokeScenes.Dump writes them (kind, pos 3, velocity 3, size, alpha, shade, rot, variant, age)

TIP_ALBEDO = np.array([0.62, 0.66, 0.74])
BREATH_ALBEDO = np.array([0.72, 0.72, 0.73])


def tex(name):
    path = next(p for p in glob.glob(os.path.join(ART, f"{name}_*.rgba"))
                if re.fullmatch(re.escape(name) + r"_\d+x\d+\.rgba", os.path.basename(p)))
    w, h = map(int, path.rsplit("_", 1)[1][:-5].split("x"))
    return np.frombuffer(open(path, "rb").read(), np.uint8).reshape(h, w, 4).astype(np.float32) / 255  # row 0 = v 0


SMOKE = tex("smoke")
SHEET = tex("puff_sheet")
TILES = 2


def load(name):
    raw = np.fromfile(os.path.join(OUT, name + ".bin"), np.float32)
    frames, i = [], 0
    while i < len(raw):
        t, cx, cy, cz, tx, ty, tz, n = raw[i:i + 8]
        n = int(n)
        i += 8
        # a record size that doesn't match the writer reads garbage counts (2026-11-26: REC 14 against SmokeScenes' 13
        # sent the renderer to 36 GB): stop at the first frame that doesn't fit
        if n < 0 or n > 100000 or i + n * REC > len(raw):
            raise SystemExit(f"{name}.bin: frame at float {i - 8} claims {n} particles: REC {REC} doesn't match the writer")
        frames.append((t, np.array([cx, cy, cz]), np.array([tx, ty, tz]), raw[i:i + n * REC].reshape(n, REC)))
        i += n * REC
    return frames


# backgrounds: (name, rgb top, rgb bottom, light tint the smoke gets there)
BACKS = [
    ("day sky", (0.72, 0.78, 0.86), (0.62, 0.64, 0.62), 1.0),
    ("day, dark wall", (0.13, 0.13, 0.12), (0.10, 0.10, 0.09), 1.0),
    ("night interior", (0.05, 0.05, 0.06), (0.03, 0.03, 0.035), 1.25 * 0.03 ** 0.55),
]


class Cam:
    def __init__(self, pos, fwd, up, vfov, w, h):
        self.pos = np.asarray(pos, float)
        f = np.asarray(fwd, float)
        f /= np.linalg.norm(f)
        r = np.cross(up, f)          # Unity is left-handed: right = up x forward
        r /= np.linalg.norm(r)
        u = np.cross(f, r)
        self.f, self.r, self.u = f, r, u
        self.w, self.h = w, h
        self.focal = (h / 2) / math.tan(math.radians(vfov) / 2)

    def project(self, p):
        d = p - self.pos
        z = d @ self.f
        x = d @ self.r
        y = d @ self.u
        return z, self.w / 2 + x / z * self.focal, self.h / 2 - y / z * self.focal


def background(w, h, top, bottom):
    t = np.linspace(0, 1, h)[:, None, None]
    img = np.array(top)[None, None] * (1 - t) + np.array(bottom)[None, None] * t
    return np.repeat(img, w, axis=1).astype(np.float32)


def sample(texture, u, v):
    th, tw = texture.shape[:2]
    x = np.clip(u * tw - 0.5, 0, tw - 1.001)
    y = np.clip(v * th - 0.5, 0, th - 1.001)
    x0 = x.astype(int)
    y0 = y.astype(int)
    fx = (x - x0)[..., None]
    fy = (y - y0)[..., None]
    a = texture[y0, x0] * (1 - fx) + texture[y0, x0 + 1] * fx
    b = texture[y0 + 1, x0] * (1 - fx) + texture[y0 + 1, x0 + 1] * fx
    return a * (1 - fy) + b * fy


def render(cam, parts, tint, bg, max_screen=None):
    img = bg.copy()
    if len(parts) == 0:
        return img
    pos = parts[:, 1:4]
    z, sx, sy = cam.project(pos)
    order = np.argsort(-z)            # back to front
    for k in order:
        if z[k] < 0.02:
            continue
        kind, size, alpha, shade, rot, var = parts[k, 0], parts[k, 7], parts[k, 8], parts[k, 9], parts[k, 10], int(parts[k, 11])
        if alpha < 0.002:
            continue
        rad = size / 2 / z[k] * cam.focal          # half width in pixels
        if max_screen:
            rad = min(rad, max_screen * cam.h / 2)
        stretched = kind != 1
        if stretched:
            vel = parts[k, 4:7]
            scale = 0.018 if kind == 0 else 0.06
            length = size + np.linalg.norm(vel) * scale
            # Unity: length = size x lengthScale (1) + speed x velocityScale, along the velocity, facing the camera
            d = vel / max(np.linalg.norm(vel), 1e-6)
            _, ex1, ey1 = cam.project(pos[k] + d * length / 2)
            _, ex2, ey2 = cam.project(pos[k] - d * length / 2)
            ax = np.array([ex1 - ex2, ey1 - ey2])
            n = np.linalg.norm(ax)
            ax = ax / n if n > 1e-6 else np.array([0.0, 1.0])
            half_len = max(rad, n / 2)
        else:
            a = math.radians(rot)
            ax = np.array([math.cos(a), math.sin(a)])
            half_len = rad
        ext = max(rad, half_len) + 1
        x0, x1 = int(max(0, sx[k] - ext)), int(min(cam.w, sx[k] + ext + 1))
        y0, y1 = int(max(0, sy[k] - ext)), int(min(cam.h, sy[k] + ext + 1))
        if x0 >= x1 or y0 >= y1:
            continue
        yy, xx = np.mgrid[y0:y1, x0:x1]
        dx = xx + 0.5 - sx[k]
        dy = yy + 0.5 - sy[k]
        along = (dx * ax[0] + dy * ax[1]) / half_len
        across = (-dx * ax[1] + dy * ax[0]) / rad
        u = along * 0.5 + 0.5
        v = across * 0.5 + 0.5
        inside = (u >= 0) & (u <= 1) & (v >= 0) & (v <= 1)
        if kind == 1:
            tx, ty = var % TILES, var // TILES
            t = sample(SHEET, (tx + np.clip(u, 0, 1)) / TILES, (ty + np.clip(v, 0, 1)) / TILES)
        else:
            t = sample(SMOKE, np.clip(u, 0, 1), np.clip(v, 0, 1))
        albedo = TIP_ALBEDO if kind == 0 else BREATH_ALBEDO
        col = np.clip(albedo * tint * shade, 0, 1)
        a = np.clip(alpha * t[..., 3], 0, 1) * inside
        region = img[y0:y1, x0:x1]
        region[:] = region * (1 - a[..., None]) + (col * t[..., :3]) * a[..., None]
    return img


def to_im(a):
    return Image.fromarray((np.clip(a, 0, 1) ** (1 / 1.0) * 255).astype(np.uint8))


def fp_cam(campos, w=560, h=234):
    # EFT FOV 75 (vertical), 21:9 like Joel's 3440x1440
    return Cam(campos, (0, 0, 1), (0, 1, 0), 75, w, h)


def side_cam(target, w=300, h=400):
    return Cam(np.asarray(target) + np.array([0.75, 0.05, 0.0]), (-1, 0, 0), (0, 1, 0), 40, w, h)


def marker(im, cam, p, colour, r=2):
    z, x, y = cam.project(np.asarray(p))
    if z > 0:
        ImageDraw.Draw(im).ellipse((x - r, y - r, x + r, y + r), fill=colour)


def strip(name, frames, times, tip_scene, out):
    """One row per background: FP view at each time; then a row of side views (dark wall)."""
    rows = []
    for bname, top, bottom, tint in BACKS:
        row = []
        for t in times:
            fr = min(frames, key=lambda f: abs(f[0] - t))
            cam = fp_cam(fr[1])
            im = to_im(render(cam, fr[3], tint, background(cam.w, cam.h, top, bottom), 0.3))
            if tip_scene:
                marker(im, cam, fr[2], (255, 120, 30))
            ImageDraw.Draw(im).text((4, 4), f"{bname}  t={fr[0]:.1f}s", fill=(255, 0, 255))
            row.append(im)
        rows.append(row)
    side = []
    for t in times:
        fr = min(frames, key=lambda f: abs(f[0] - t))
        target = fr[2] + np.array([0, 0.12, 0]) if tip_scene else fr[1] + np.array([0, 0.0, 0.3])
        cam = side_cam(target, 234 * 3 // 4, 234)
        bname, top, bottom, tint = BACKS[1]
        im = to_im(render(cam, fr[3], tint, background(cam.w, cam.h, top, bottom)))
        marker(im, cam, fr[2] if tip_scene else fr[1] + np.array([0, -0.058, 0.084]), (255, 120, 30))
        marker(im, cam, fr[1], (80, 160, 255), 3)
        ImageDraw.Draw(im).text((4, 4), f"side t={fr[0]:.1f}s", fill=(255, 0, 255))
        side.append(im)
    w = sum(i.width for i in rows[0])
    h = sum(r[0].height for r in rows) + side[0].height
    sheet = Image.new("RGB", (max(w, sum(i.width for i in side)), h), (40, 0, 40))
    y = 0
    for r in rows:
        x = 0
        for im in r:
            sheet.paste(im, (x, y))
            x += im.width
        y += r[0].height
    x = 0
    for im in side:
        sheet.paste(im, (x, y))
        x += im.width
    sheet.save(os.path.join(out, f"{name}_strip.png"))


def gif(name, frames, tip_scene, out, back=1, every=2, side=False):
    bname, top, bottom, tint = BACKS[back]
    ims = []
    for fr in frames[::every]:
        if side:
            target = fr[2] + np.array([0, 0.12, 0]) if tip_scene else fr[1] + np.array([0, 0.0, 0.3])
            cam = side_cam(target, 300, 400)
        else:
            cam = fp_cam(fr[1], 700, 293)
        im = to_im(render(cam, fr[3], tint, background(cam.w, cam.h, top, bottom), None if side else 0.3))
        if tip_scene:
            marker(im, cam, fr[2], (255, 120, 30))
        ImageDraw.Draw(im).text((4, 4), f"{name} ({bname}{', side' if side else ''}) t={fr[0]:.2f}s  OFFLINE APPROX", fill=(255, 0, 255))
        ims.append(im.convert("P", palette=Image.ADAPTIVE))
    ims[0].save(os.path.join(out, f"{name}{'_side' if side else ''}_{bname.split(',')[0].replace(' ', '')}.gif"),
                save_all=True, append_images=ims[1:], duration=int(1000 / 60 * every), loop=0)


def closeup(name, frames, t, out):
    """The tip plume big, on the dark wall and the sky, from the side: strand continuity, softness, curls."""
    fr = min(frames, key=lambda f: abs(f[0] - t))
    ims = []
    for back in (0, 1):
        bname, top, bottom, tint = BACKS[back]
        cam = Cam(fr[2] + np.array([0.45, 0.14, 0.0]), (-1, 0, 0), (0, 1, 0), 40, 360, 480)
        im = to_im(render(cam, fr[3], tint, background(cam.w, cam.h, top, bottom)))
        marker(im, cam, fr[2], (255, 120, 30))
        ImageDraw.Draw(im).text((4, 4), f"{name} close side t={fr[0]:.1f}s {bname}", fill=(255, 0, 255))
        ims.append(im)
    sheet = Image.new("RGB", (720, 480))
    sheet.paste(ims[0], (0, 0))
    sheet.paste(ims[1], (360, 0))
    sheet.save(os.path.join(out, f"{name}_closeup.png"))


def main():
    args = sys.argv[2:]
    gifs = "--gif" in args
    only = [a for a in args if not a.startswith("--")] or None
    scenes = {
        "tip_still": (True, [1.0, 2.5, 4.0, 6.0]),
        "tip_moving": (True, [1.5, 3.0, 4.5, 6.5]),
        "tip_afterdrag": (True, [1.4, 2.0, 3.0, 5.0]),
        "exhale_full": (False, [0.25, 0.6, 1.2, 2.2, 3.4]),
        "exhale_puff": (False, [0.25, 0.6, 1.2, 2.2]),
        "exhale_walk": (False, [0.25, 0.6, 1.2, 2.2]),
    }
    for name, (tip, times) in scenes.items():
        if only and name not in only:
            continue
        frames = load(name)
        strip(name, frames, times, tip, OUT)
        if tip:
            closeup(name, frames, times[-1], OUT)
        if gifs:
            gif(name, frames, tip, OUT, back=1, every=3)
            gif(name, frames, tip, OUT, back=1, every=3, side=True)
        print(name, "rendered")


if __name__ == "__main__":
    main()
