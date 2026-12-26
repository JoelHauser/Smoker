"""A small textured software rasteriser for close-up previews: perspective-correct UVs sampled from the game's own
textures, smooth normals, a z-buffer, and additive transparent layers (flames, glow) drawn after the opaque scene with
depth test and no depth write. Previews only: Lambert + a little specular, no shadows, no game shaders.

An item is a dict:
  v      (N,3) positions in the frame the camera is given in
  t      (M,3) triangle indices
  uv     (N,2) optional, with tex: (H,W,3) float RGB image (sampled with wrap, nearest)
  color  (3,) or (M,3) colour when there is no texture (multiplies the texture when there is one)
  n      (N,3) optional vertex normals (smooth shading); face normals otherwise
  blend  True: laid over what is behind it, before the additive layers: `tex` RGBA, `alpha` as below
  add    True: additive layer; `alpha` (N,) per-vertex weights (0..1) for soft edges
  spec   specular strength (0..1)
  emit   1.0 = unlit (flames, embers)
"""
import math

import numpy as np
from PIL import Image, ImageDraw


def look(eye, target, up=(0.0, 1.0, 0.0)):
    """Camera axes (columns x right, y up, z forward) looking from eye at target."""
    f = np.asarray(target, float) - np.asarray(eye, float)
    f /= np.linalg.norm(f)
    u = np.asarray(up, float)
    if abs(float(np.dot(u, f))) > 0.98:
        u = np.array([0.0, 0.0, 1.0]) if abs(f[2]) < 0.9 else np.array([1.0, 0.0, 0.0])
    x = np.cross(u, f)
    x /= np.linalg.norm(x)
    y = np.cross(f, x)
    return np.stack([x, y, f], axis=1)


def _face_normals(v, t):
    n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)


def render(items, eye, axes, size=(640, 480), fov=40.0, bg=(70, 74, 66), light=(0.35, 0.8, -0.45), label="", ambient=0.32,
           light_points=()):
    """light_points: [(position, rgb, range)] warm point lights (the flame's light) added on top of the key light."""
    W, H = size
    th = math.tan(math.radians(fov) / 2)
    asp = W / H
    eye = np.asarray(eye, float)
    L = np.asarray(light, float)
    L /= np.linalg.norm(L)
    zbuf = np.full((H, W), np.inf)
    cbuf = np.zeros((H, W, 3))
    cbuf[:] = np.asarray(bg, float) / 255
    adds = []
    for it in items:
        if it.get("add") or it.get("blend"):
            adds.append(it)
            continue
        _draw(it, eye, axes, W, H, th, asp, zbuf, cbuf, L, ambient, light_points, additive=False)
    for it in sorted(adds, key=lambda i: not i.get("blend")):
        _draw(it, eye, axes, W, H, th, asp, zbuf, cbuf, L, ambient, light_points, additive=True)
    img = Image.fromarray((np.clip(cbuf, 0, 1) * 255).astype(np.uint8))
    if label:
        ImageDraw.Draw(img).text((6, 4), label, fill=(255, 255, 0))
    return img


def _draw(it, eye, axes, W, H, th, asp, zbuf, cbuf, L, ambient, light_points, additive):
    v = np.asarray(it["v"], float)
    t = np.asarray(it["t"], int)
    if len(t) == 0:
        return
    cs = (v - eye) @ axes
    z = cs[:, 2]
    px = W / 2 + cs[:, 0] / (np.maximum(z, 1e-6) * th * asp) * W / 2
    py = H / 2 - cs[:, 1] / (np.maximum(z, 1e-6) * th) * H / 2
    uv = it.get("uv")
    tex = it.get("tex")
    color = np.asarray(it.get("color", (0.7, 0.7, 0.7)), float)
    per_tri_color = color.ndim == 2
    vn = it.get("n")
    fn = _face_normals(v, t)
    alpha = it.get("alpha")
    spec = float(it.get("spec", 0.15))
    emit = float(it.get("emit", 0.0))
    th_h, th_w = (tex.shape[0], tex.shape[1]) if tex is not None else (0, 0)
    vis = (z[t] > 0.005).all(1)
    tx0 = np.min(px[t], 1)
    tx1 = np.max(px[t], 1)
    ty0 = np.min(py[t], 1)
    ty1 = np.max(py[t], 1)
    vis &= (tx1 >= 0) & (tx0 < W) & (ty1 >= 0) & (ty0 < H)
    for i in np.nonzero(vis)[0]:
        a, b, c = t[i]
        x0, x1, x2 = px[a], px[b], px[c]
        y0, y1, y2 = py[a], py[b], py[c]
        minx, maxx = max(int(tx0[i]), 0), min(int(tx1[i]) + 1, W)
        miny, maxy = max(int(ty0[i]), 0), min(int(ty1[i]) + 1, H)
        if minx >= maxx or miny >= maxy:
            continue
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-9:
            continue
        xs, ys = np.meshgrid(np.arange(minx, maxx) + 0.5, np.arange(miny, maxy) + 0.5)
        l0 = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) / den
        l1 = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) / den
        l2 = 1 - l0 - l1
        inside = (l0 >= -1e-4) & (l1 >= -1e-4) & (l2 >= -1e-4)
        if not inside.any():
            continue
        # perspective-correct weights
        w0, w1, w2 = l0 / z[a], l1 / z[b], l2 / z[c]
        ws = w0 + w1 + w2
        p0, p1, p2 = w0 / ws, w1 / ws, w2 / ws
        zz = 1.0 / ws
        sub = zbuf[miny:maxy, minx:maxx]
        win = inside & (zz < sub)
        if not win.any():
            continue
        if tex is not None and uv is not None:
            u = p0 * uv[a, 0] + p1 * uv[b, 0] + p2 * uv[c, 0]
            vv = p0 * uv[a, 1] + p1 * uv[b, 1] + p2 * uv[c, 1]
            ix = np.clip(((u % 1.0) * th_w).astype(int), 0, th_w - 1)
            iy = np.clip(((1.0 - (vv % 1.0)) * th_h).astype(int), 0, th_h - 1)
            alb = tex[iy, ix, :3]
            if per_tri_color:
                alb = alb * color[i]
            elif color.shape == (3,):
                alb = alb * color
        else:
            alb = np.broadcast_to(color[i] if per_tri_color else color, xs.shape + (3,))
        if additive:
            if alpha is not None:
                al = p0 * alpha[a] + p1 * alpha[b] + p2 * alpha[c]
            else:
                al = np.ones_like(p0)
            target = cbuf[miny:maxy, minx:maxx]
            if it.get("blend"):
                k = np.clip(tex[iy, ix, 3] * al, 0, 1)[win, None]
                target[win] = target[win] * (1 - k) + alb[win] * k
                continue
            target[win] += alb[win] * al[win, None]
            continue
        if vn is not None:
            n = p0[..., None] * vn[a] + p1[..., None] * vn[b] + p2[..., None] * vn[c]
            n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-12
        else:
            n = np.broadcast_to(fn[i], xs.shape + (3,))
        # two-sided: face the camera
        view = -(axes[:, 2])
        facing = np.sign(np.sum(n * view, axis=-1, keepdims=True) + 1e-9)
        n = n * facing
        if emit > 0:
            shade = np.ones(xs.shape + (3,))
        else:
            d = np.clip(np.sum(n * L, -1), 0, 1)
            h = L + view
            h /= np.linalg.norm(h)
            s = np.clip(np.sum(n * h, -1), 0, 1) ** 24 * spec
            shade = (ambient + (1 - ambient) * d)[..., None] * np.ones(3) + s[..., None]
            if light_points:
                pos = (p0[..., None] * v[a] + p1[..., None] * v[b] + p2[..., None] * v[c])
                for lp, lc, lr in light_points:
                    dv = np.asarray(lp) - pos
                    dist = np.linalg.norm(dv, axis=-1, keepdims=True) + 1e-9
                    att = np.clip(1 - dist / lr, 0, 1) ** 2
                    ndl = np.clip(np.sum(n * dv / dist, -1, keepdims=True), 0, 1)
                    shade = shade + np.asarray(lc) * att * ndl
        col = alb * shade
        sub[win] = zz[win]
        cbuf[miny:maxy, minx:maxx][win] = col[win]


def sheet(images, cols, bg=(30, 30, 30)):
    W = max(i.size[0] for i in images)
    H = max(i.size[1] for i in images)
    rows = (len(images) + cols - 1) // cols
    out = Image.new("RGB", (W * cols, H * rows), bg)
    for k, im in enumerate(images):
        out.paste(im, ((k % cols) * W, (k // cols) * H))
    return out


def gif(images, path, fps=30):
    images[0].save(path, save_all=True, append_images=images[1:], duration=int(round(1000 / fps)), loop=0, optimize=False)
