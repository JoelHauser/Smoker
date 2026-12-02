"""Joel 2026-12-01: "everything needs to be higher up so the player can see what is going on, not too high but not too low". Where things sit
on screen through the V starts (mouth, pull), the plain light-up after them, and the smoking clip's rests: height as a share of the screen
from the bottom (0 bottom edge, 0.5 the middle, 1 top; 65-deg view, the clip's dip applied), and whether in view at all."""
import math
import numpy as np, pack as K, preview, choreo, style_classic as sc
style.using('v')
B = globals().setdefault('BASES', {})
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
T = 0.637


def h_of(p_root, dip):
    c = rig.to_cam(p_root)
    if c[2] <= 0.01:
        return None
    e = math.atan2(c[1], c[2]) + (0.0 if globals().get('NODIP', True) else math.radians(dip))
    return round(0.5 + 0.5 * math.tan(e) / T, 2), abs(c[0]) / c[2] < 1.13


def tip(P, H):
    c = P['cigarette']
    if c[0] == 'pose':
        return choreo.cig_point(c[1], c[2], (0, 0, 0.0825))
    pos, rot = choreo.attach(rig, rig.to_root(H[c[1]].pos), choreo.palm_rotation(rig, H[c[1]].fingers, H[c[1]].palmar), *c[2])
    return choreo.cig_point(pos, rot, (0, 0, 0.0825))


pk = K.PackStart(style)
for st in ('mouth', 'draw'):
    L, fr, ev, _, _ = pk.build(B['v'], 'smoker_start' + ('_pull' if st == 'draw' else ''), start=st)
    print(f'== {st} start (+ light-up), length {L:.2f}: screen height of  pack | left palm | right palm | cigarette tip   (x = out of view)')
    for t in np.arange(0.3, min(L, 12.0), 0.25):
        H, P, fl, dip = fr(t)
        row = []
        try:
            pp = pk.pack_pose(H['L'])
            row.append(h_of(pp[0], dip))
        except Exception:
            row.append(None)
        row += [h_of(rig.to_root(H[S].pos), dip) for S in 'LR'] + [h_of(tip(P, H), dip)]
        fmt = ['   -  ' if r is None else f'{r[0]:5.2f}{"" if r[1] else "x"}' for r in row]
        print(f'   {t:5.2f}  ' + '  '.join(fmt) + ('   flame' if fl.get('flame') else ''))
L, fr, ev, _, _ = style.smoke_library()
print('== smoking clip, the rests (relax, relax_low, relax_high): right palm | tip')
for nm, h in (('relax', style.relax), ('low', style.relax_low), ('high', style.relax_high)):
    H = {'R': h, 'L': fr(0.0)[0]['L']}
    print(f'   {nm:5s} ', h_of(rig.to_root(h.pos), 0.0), h_of(tip({'cigarette': ('hand', 'R', sc.CIG_GRIP)}, H), 0.0))
