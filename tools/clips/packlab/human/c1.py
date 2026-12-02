"""Human pass, step 1: the smoking libraries with the "arm" moves (style_classic.INTENTS) against the same without (the old smoothstep).
Contact of the held cigarette on the fitted gloves every frame, the wrist's trail, and side-by-side GIFs of the changed idles."""
import os
import numpy as np, style_classic as sc, choreo, preview, packfit as F
from PIL import Image
probe = style.probe
labs = [np.asarray(h.labels).astype(str) for h in probe.hands]
OUT = os.path.join(HERE, 'gifs')
os.makedirs(OUT, exist_ok=True)
CIG_LEN = 0.0825


def cig(P, H):
    c = P['cigarette']
    return (c[1], c[2]) if c[0] == 'pose' else choreo.attach(rig, rig.to_root(H[c[1]].pos), choreo.palm_rotation(rig, H[c[1]].fingers, H[c[1]].palmar), *c[2])


def lib(G, on):
    mode = ('reach', 'leave', 'arm') if on else ()
    sc.INTENTS = mode
    style.using(G)
    L, fr, ev, a, b = style.smoke_library() if G == 'v' else style.grip_library(G)

    def frame(t):                       # Track.at reads INTENTS when called: each clip evaluates in its own mode
        sc.INTENTS = mode
        return fr(t)
    return L, frame, ev, a, b


def contact(fr, t):
    H, P, _, _ = fr(t)
    ca = cig(P, H)
    f = F.capsule(choreo.cig_point(*ca, (0, 0, 0)), choreo.cig_point(*ca, (0, 0, CIG_LEN)), .0039)
    into, gap = 0.0, 1e9
    for k, v in enumerate(probe.verts(H)):
        d = f(v[np.char.startswith(labs[k], 'R')])
        into = max(into, -float(d.min()))
        gap = min(gap, float(np.sort(d)[min(40, len(d) - 1)]))     # the 40th nearest skin point: held, not one stray vertex
    return into * 1000, gap * 1000


for G in globals().get('GRIPS_', ('v', 'pinch', 'cupped')):
    L0, fr0, _, _, _ = lib(G, False)
    L1, fr1, _, _, _ = lib(G, True)
    segs = style.segments if G == 'v' else style.grip_segments[G]
    worst = {}
    for t in np.arange(0, L1, 1 / 30):
        a0, g0 = contact(fr0, t)
        a1, g1 = contact(fr1, t)
        seg = next((n for n, a, b in segs if a <= t <= b), '?')
        w = worst.setdefault(seg, [0, 0, 0, 0, 0])
        w[0], w[1] = max(w[0], a0), max(w[1], a1)
        w[2], w[3] = max(w[2], g0), max(w[3], g1)
        h0, h1 = fr0(t)[0]['R'], fr1(t)[0]['R']
        w[4] = max(w[4], sc._angle(h0, h1))
    print('==', G, 'length', round(L0, 2), round(L1, 2))
    print('   segment: skin into cig mm before/after, 40th-nearest skin gap mm before/after, wrist turn differs deg (max)')
    for seg, w in worst.items():
        if seg != 'pad':
            print(f'   {seg:9s} into {w[0]:5.2f} {w[1]:5.2f}   gap {w[2]:5.2f} {w[3]:5.2f}   turn {w[4]:5.1f}')
    # GIFs of the idles that changed, before | after, at about game speed (1/15 s of clip per 74 ms: pace 0.9)
    import build
    vals = [build.build_clip(rig, style, chans['smoker_smoke_1'], decoded['smoker_smoke_1'][1], c, None)[0]
            for c in ((L0, fr0, [], None, None), (L1, fr1, [], None, None))]
    scene0.chans = chans['smoker_smoke_1']
    for seg in globals().get('SEGS_', ('inspect', 'out', 'low', 'glance', 'across', 'rest', 'long')):
        span = next(((a, b) for n, a, b in segs if n == seg), None)
        if span is None:
            continue
        ims = []
        for t in np.arange(span[0], span[1], 1 / 15):
            row = []
            for v, lab in zip(vals, ('before', 'after')):
                pose, verts, props = scene0.evaluate(v[min(len(v) - 1, int(round(t * build.RATE)))])
                cp, ax_ = preview.camera(pose, 0, rig.rest)
                im = preview.render(scene0.items(verts, props, show=['cigarette']), cp, ax_, label=f'{G} {seg} {lab} {t - span[0]:.2f}')
                row.append(im.resize((560, int(560 * im.size[1] / im.size[0]))))
            both = Image.new('RGB', (row[0].size[0] * 2, row[0].size[1]))
            both.paste(row[0], (0, 0)); both.paste(row[1], (row[0].size[0], 0))
            ims.append(both.convert('P', palette=Image.ADAPTIVE, colors=128))
        ims[0].save(os.path.join(OUT, f'{G}_{seg}.gif'), save_all=True, append_images=ims[1:], duration=74, loop=0)
sc.INTENTS = ('reach', 'leave', 'arm')
style.using('v')
