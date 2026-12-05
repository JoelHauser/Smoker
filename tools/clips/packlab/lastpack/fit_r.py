"""The right hand on the empty pack's free top end (the lid shut) for the crumple: palm over the top, index and middle down one wide face, the
thumb down the other, solved on the glove skin (packfit.solve) at crush CS, each from the last, with an easy wrist. Writes
tools/clips/pack_last.json (pack frame: pos, R, curls, spreads, ty, per crush). Run in the pack lab after view.py (BASES, OBJ).
DROPPED (2026-12-03): the two-handed crush it was for was tried and dropped (CLAUDE.md); nothing reads pack_last.json since the
2026-12-04 cleanup took the file and pack.py's reader out. Kept as the record of that fit."""
import json, os
import numpy as np, pack as K, packfit, packcrush, choreo, preview
from scipy.spatial import ConvexHull
exec(open(os.path.join(REPO, 'tools', 'clips', 'packlab', 'lastpack', 'parts.py')).read())
CS = (0.0, 0.5, 1.0)
BOX = (K.X0, K.X1, K.Y0, K.Y1, K.Z0, K.Z1)
pk = K.PackStart(style)
style.using('v')
clip = pk.build(BASES['v'], 'smoker_start_last', start='last')
fr = clip[1]
ym = (K.Y0 + K.Y1) / 2


def surface(c):
    P = crushed_part((np.zeros(3), np.array([0.0, 0.0, 0.0, 1.0])), c)[0][0]
    return P


def hull_sdf(P):
    eq = ConvexHull(P).equations
    return lambda Q: (np.asarray(Q) @ eq[:, :3].T + eq[:, 3]).max(1)


skin = packfit.Skin(style, 'R')
out, near = {}, None
for c in CS:
    t = K.X_PRESS0 + (K.X_PRESSED - K.X_PRESS0) * (0.0 if c == 0 else 0.55 if c == 0.5 else 1.0)
    pp = pk.pack_pose(fr(t)[0]['L'])
    Qp = preview.q2m(pp[1])
    P = surface(c)
    sdf = hull_sdf(P)
    # the spots the pads go to, carried by the crush from where they are on the whole pack
    spots0 = np.array([[0.004, K.Y0, K.Z0 + 0.013], [-0.010, K.Y0, K.Z0 + 0.015], [0.0, K.Y1, K.Z0 + 0.013]])
    spots = packcrush.crushed(spots0, c, BOX, K.CRUSH_SEED)
    pads = [(2, spots[0], np.array([0, -1.0, 0]), sdf, 0.0005), (3, spots[1], np.array([0, -1.0, 0]), sdf, 0.0005),
            (1, spots[2], np.array([0, 1.0, 0]), sdf, 0.0005)]
    top = P[:, 2].min()

    def arm(pos, R):
        h = style.hand_from_palm('R', pp[0] + Qp @ pos, choreo.q_from_m(Qp @ R), {d: (30, 40, 20) for d in (1, 2, 3, 4, 5)}, {}, 0.0, K.HINT)
        w = np.abs(np.array([float(x) for x in style.wrist('R', h)]))
        return [0.25 * max(0.0, style.wrist_bend('R', h) - 35.0), 0.2 * max(0.0, w[1] - 22), 0.1 * max(0.0, w[2] - 80)]
    R0 = np.stack([[0, 1.0, 0], [0, 0, -1.0], [-1.0, 0, 0]], 1)
    start = near or dict(pos=np.array([0.0, ym, top - 0.022]), R=R0, curls={1: (10, 20, 20), 2: (25, 40, 25), 3: (25, 40, 25), 4: (35, 50, 30), 5: (35, 50, 30)},
                         spreads={}, ty=10.0)
    rolls = ((0, 0, 0),) if near else tuple((0, 0, a) for a in range(0, 360, 30))
    # the palm flat on the top, pressing (attract: its nearest quarter onto the surface), fingers free to drape over; nothing into the pack
    r = packfit.solve(skin, start['pos'], start['R'], start['curls'], start['spreads'], start['ty'], (1, 2, 3, 4, 5), [],
                      [(sdf, ())], arm=arm, near=near, rolls=rolls, iters=80, attract=[('palm', sdf)])
    h = pk.hand(pp, dict(r, hint=K.HINT))
    print(f'crush {c}: cost {r["cost"]:.3f} palm to top mm {float(np.sort(sdf(skin.at(r["curls"], r["spreads"], r["ty"], r["pos"], r["R"])["palm"][0]))[:20].mean()) * 1000:.1f} deepest {r["deepest"]} wrist bend {style.wrist_bend("R", h):.0f} '
          f'wrist {[int(x) for x in style.wrist("R", h)]} hands overlap {style.hands_overlap(fr(t)[0]["L"], h)}')
    out[str(c)] = dict(pos=[float(x) for x in r['pos']], R=[[float(x) for x in row] for row in r['R']],
                       curls={str(d): [float(x) for x in v] for d, v in r['curls'].items()}, spreads={str(d): float(v) for d, v in r['spreads'].items()},
                       ty=float(r['ty']))
    near = r
json.dump(out, open(os.path.join(REPO, 'tools', 'clips', 'pack_last.json'), 'w'), indent=1)
print('written')

for t in (K.X_LOOKED, K.X_PRESS0):
    h = fr(t)[0]['L']
    print(t, 'L wrist bend', round(style.wrist_bend('L', h)), [int(x) for x in style.wrist('L', h)])
