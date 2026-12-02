"""Joel 2026-12-01 in game: at the mouth the pack is below the view without free look; raise it to the lips. For the pack's tip below the
cigarette's line (MOUTH_PITCH) and the head's dip (MOUTH_DIP): how much of the pack, the left hand and the lips are in the 65-deg view at the
hand-over (M_LET), and the left wrist there."""
import math
import numpy as np, pack as K, preview, choreo
style.using('v')
B = globals().setdefault('BASES', {})
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
V0, _ = K.BODY


def in_view(cam, dip_deg):
    e = np.arctan2(cam[:, 1], cam[:, 2]) + (0.0 if globals().get('NODIP', True) else math.radians(dip_deg))
    z = np.maximum(cam[:, 2], 1e-3)
    return (np.tan(e) > -0.637) & (np.abs(cam[:, 0]) / z < 1.13) & (cam[:, 2] > 0)


p0, d0 = K.MOUTH_PITCH, K.MOUTH_DIP
for pitch in globals().get('PITCHES_', (45.0, 35.0, 25.0, 15.0)):
    for dip in globals().get('DIPS_', (10.0, 15.0, 20.0)):
        K.MOUTH_PITCH, K.MOUTH_DIP = pitch, dip
        pk = K.PackStart(style)
        L, fr, ev, _, _ = pk.build(B['v'], 'smoker_start', start='mouth')
        for t in (K.M_MOUTH, K.M_LET):
            H, P, fl, dipv = fr(t)
            pp = pk.pack_pose(H['L'])
            Q = preview.q2m(pp[1])
            cam = np.array([rig.to_cam(pp[0] + Q @ v) for v in V0])
            share = in_view(cam, dipv).mean(); hgt = 0.5 + 0.5 * np.tan(np.arctan2(cam[:, 1], cam[:, 2])).mean() / 0.637
            hand = in_view(np.array([rig.to_cam(rig.to_root(H['L'].pos))]), dipv)[0]
            lips = in_view(np.array([rig.to_cam(choreo.cig_point(*P['cigarette'][1:], (0, 0, 0)))]), dipv)[0] if P['cigarette'][0] == 'pose' else None
            wr = pk.report.get("mouth wrist (bend, [flex, side, twist])", {}).get('smoker_start')
            print(f'pitch {pitch:4.0f} dip {dip:4.0f} t {t:.2f}: pack in view {share:4.0%} centre height {hgt:.2f}  wrist pos in view {hand}  lips {lips}  dip {dipv:.1f}  L wrist {wr}')
K.MOUTH_PITCH, K.MOUTH_DIP = p0, d0
