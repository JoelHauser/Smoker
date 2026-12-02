"""The golden's ~0.8 s wait at the shield before the lighter comes (CLAUDE.md OPEN). For the base light-up (v, plain) and the V mouth start's
plain and golden: per 1/15 s, the right palm's speed and distance to the cigarette's tip, the left palm's speed and its distance to the tip,
the flame. The wait = the right hand still at the tip while the left one is still on its way."""
import numpy as np, pack as K, golden, choreo
style.using('v')
B = globals().setdefault('BASES', {})
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
if 'gold' not in globals():
    globals()['gold'] = golden.Golden(style)
pk = K.PackStart(style)


def tipp(P, H):
    c = P['cigarette']
    if c[0] == 'pose':
        return choreo.cig_point(c[1], c[2], (0, 0, 0.0825))
    pos, rot = choreo.attach(rig, rig.to_root(H[c[1]].pos), choreo.palm_rotation(rig, H[c[1]].fingers, H[c[1]].palmar), *c[2])
    return choreo.cig_point(pos, rot, (0, 0, 0.0825))


def trace(name, fr, t0, t1):
    print('==', name)
    prev = None
    for t in np.arange(t0, t1, 1 / 15):
        H, P, fl, _ = fr(t)
        tp = rig.to_cam(tipp(P, H))
        r, l = np.asarray(H['R'].pos), np.asarray(H['L'].pos)
        vr = vl = 0.0
        if prev is not None:
            vr, vl = np.linalg.norm(r - prev[0]) * 1500, np.linalg.norm(l - prev[1]) * 1500
        prev = (r, l)
        print(f'   {t:6.2f}  R {vr:5.0f} cm/s {np.linalg.norm(r - tp) * 100:5.1f} cm from tip   L {vl:5.0f} cm/s {np.linalg.norm(l - tp) * 100:5.1f} cm'
              f'   {"lighter " if fl.get("lighter") else ""}{"FLAME" if fl.get("flame") else ""}')


base = B['v']
trace('base light-up (plain, no pack)', base[1], 0.6, 4.0)
L, fr, ev, _, _ = pk.build(base, 'smoker_start', start='mouth')
trace('V mouth start, plain', fr, K.STOWED + 0.4, K.STOWED + 3.4)
gb = golden.golden_clip(style, gold, base, 'smoker_start_goldencig', 'smoker_start')
L, fr, ev, _, _ = pk.build(gb, 'smoker_start_goldencig', golden=True, start='mouth')
g0 = K.STOWED - K.GOLD_CUT + golden.GOLD_AT + golden.LENGTH
print('golden: the base resumes at', round(g0, 2), 'LENGTH', golden.LENGTH)
trace('V mouth start, golden (from the reveal\'s return)', fr, g0 - 1.2, g0 + 3.0)
