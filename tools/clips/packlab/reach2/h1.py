import numpy as np, os, build, preview, choreo, style_classic as sc
from PIL import Image
BASES = globals().get('BASES', {}); globals()['BASES'] = BASES
def high(p):
    c = rig.to_cam(np.asarray(p, float)); return round(float((c[1] / c[2] / .637 + 1) / 2), 3)
style.using('v')
out = {}
for k in range(3):
    L, fr, *_ = style.flick(k)
    out[f'flick{k}'] = np.array([np.concatenate([fr(t)[0][S].pos for S in 'LR'] + [fr(t)[0][S].fingers for S in 'LR']) for t in np.arange(0, L, 1 / 60)])
np.savez(os.path.join(HERE, 'flick.npz'), **out)
for G in ('v', 'cupped'):
    style.using(G)
    if G not in BASES:
        BASES[G] = style.rolled(style.start('shield'), G)
    for nm, clip in (('disposable', BASES[G]), ('zibbo', style.rolled(style.start_zibbo(), G))):
        L, fr, *_ = clip
        hs = []
        for t in np.arange(0, L, 1 / 30):
            H, P, fl, dip = fr(t)
            if fl.get('flame') and P['cigarette'][0] == 'pose':
                hs.append(high(choreo.cig_point(P['cigarette'][1], P['cigarette'][2], (0, 0, 0.0825))))
        print('TIP', G, nm, 'screen height while lit (no head dip)', min(hs), max(hs))
        if G == 'v' and nm == 'disposable':
            values, _, _ = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
            scene0.chans = chans['smoker_start']; ims = []
            for t in np.arange(0.9, min(L, 4.2) - .05, 1 / 15):
                pose, verts, props = scene0.evaluate(values[int(round(t * build.RATE))])
                fl = fr(t)[2]
                it = scene0.items(verts, props, show=['cigarette'] + [x for x in ('lighter', 'flame') if fl.get(x)])
                cp, ax_ = preview.camera(pose, 0, rig.rest)
                im = preview.render(it, cp, ax_, label=f'{t:.2f}')
                ims.append(im.resize((640, int(640 * im.size[1] / im.size[0]))))
            for i, im in enumerate(ims):
                im.save(os.path.join(HERE, f'h_{i:03d}.png'))
            print('frames', len(ims))
style.using('v')
