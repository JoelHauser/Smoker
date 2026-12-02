"""Is the left hand (and the lighter in it) in view while it goes from the pack's pocket to the lighter (frame_check: Lring3 5 mm into the
lighter at 5.20-5.37 s on the V starts)? chk.py's test: any skin vertex inside the 65-deg view."""
import numpy as np, pack as K, choreo, frame_check as FC
pk = K.PackStart(style)
probe = style.probe
style.using('v')
B = globals().setdefault('BASES', {})
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
L, fr, ev, _, _ = pk.build(B['v'], 'smoker_start', start='mouth')
sd = FC.arm_sides(probe.hands[probe.ref])
print('gone', K.M_LOWER + .36, 'join', max(K.STOWED + K.L_JOIN, K.M_LOWER + .36 + .40))
for t in np.arange(4.9, 5.8, 1 / 30):
    H, P, fl, _ = fr(t)
    V = probe.verts(H)[probe.ref]
    cam = (V * choreo.SQ - rig.cam_pos) @ rig.cam_axes
    z = np.maximum(cam[:, 2], .02)
    see = (cam[:, 1] / z > -.637) & (abs(cam[:, 0]) / z < 1.13) & (cam[:, 2] > 0)
    Lv = see[sd == 'L']
    lowest = float((cam[sd == 'L', 1] / z[sd == 'L']).max())
    print(f'{t:.2f} L in view {bool(Lv.any())} ({int(Lv.sum())} verts)  highest L y/z {lowest:+.3f} (edge -0.637)  lighter shown {fl.get("lighter")}')
