"""The representative sequence, measured for what reads as mechanical: the V smoking clip's drags and idles. Per move of the right hand
(between still spans): its length, where its peak speed falls (0.5 = the symmetric smoothstep), and when the hand's place, its turn and its
fingers start and stop (s from the move's start), so lock-step shows. Plus contact sheets of the classic and quick drags at 15 fps."""
import os
import numpy as np, style_classic as sc, preview, build
from PIL import Image
OUT = os.path.join(HERE, 'gifs')
style.using('v')
sc.INTENTS = ('reach', 'leave', 'arm')
L, fr, ev, _, _ = style.smoke_library()
segs = style.segments
dt = 1 / 60
ts = np.arange(0, L, dt)
H = [fr(t)[0]['R'] for t in ts]
pos = np.array([h.pos for h in H])
v = np.linalg.norm(np.diff(pos, axis=0), axis=1) / dt
w = np.array([sc._angle(a, b) for a, b in zip(H, H[1:])]) / dt
c = np.array([sum(abs(np.subtract(a.curls[d], b.curls[d])).sum() for d in a.curls) for a, b in zip(H, H[1:])]) / dt


def spans(x, lim):
    on, out, s = x > lim, [], None
    for i, o in enumerate(on):
        if o and s is None:
            s = i
        if not o and s is not None:
            out.append((s, i))
            s = None
    return out


for name, a, b in segs:
    if name == 'pad':
        continue
    i0, i1 = int(a / dt), int(b / dt)
    print(f'== {name} {b - a:.2f} s')
    for s, e in spans(v[i0:i1], 0.02):
        s, e = s + i0, e + i0
        if (e - s) * dt < 0.12:
            continue
        pk = s + int(np.argmax(v[s:e]))
        def onoff(x, lim):
            m = np.nonzero(x[s - 6:e + 6] > lim)[0]
            return (round((m[0] - 6) * dt, 2), round((m[-1] - 6) * dt, 2)) if len(m) else None
        print(f'   move {ts[s] - a:5.2f}-{ts[e] - a:5.2f} ({(e - s) * dt:.2f}s) peak {v[pk] * 100:5.1f} cm/s at {(pk - s) / (e - s):.2f}'
              f'  place {onoff(v, .02)} turn {onoff(w, 3)} fingers {onoff(c, 5)}')
# contact sheets
vals = build.build_clip(rig, style, chans['smoker_smoke_1'], decoded['smoker_smoke_1'][1], (L, fr, ev, None, None), None)[0]
scene0.chans = chans['smoker_smoke_1']
for seg in ('classic', 'quick', 'double', 'still'):
    a, b = next((a, b) for n, a, b in segs if n == seg)
    ims = []
    for t in np.arange(a, b, 1 / 7.5):
        pose, verts, props = scene0.evaluate(vals[min(len(vals) - 1, int(round(t * build.RATE)))])
        cp, ax_ = preview.camera(pose, 0, rig.rest)
        im = preview.render(scene0.items(verts, props, show=['cigarette']), cp, ax_, label=f'{seg} {t - a:.2f}')
        ims.append(im.resize((400, int(400 * im.size[1] / im.size[0]))))
    cols = 6
    rows = (len(ims) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * ims[0].size[0], rows * ims[0].size[1]))
    for k, im in enumerate(ims):
        sheet.paste(im, ((k % cols) * im.size[0], (k // cols) * im.size[1]))
    sheet.save(os.path.join(OUT, f'sheet_{seg}.png'))
