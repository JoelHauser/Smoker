"""The left fingers on the crushed pack (pack.py CRUSH_FIT): for each finger, how far along its closing direction it goes before its glove
meets the crushed pack (any glove past the squash allowance, the reference glove past PRESS), at crush CS. Prints the table to paste.
Run in the pack lab after view.py (BASES, pk)."""
import numpy as np, pack as K, preview, packcrush, grasp
PRESS = 0.0008
CS = (0.35, 0.7, 1.0)
DIR = {1: (6.0, 10.0, 8.0), 2: (14.0, 18.0, 10.0), 3: (16.0, 20.0, 10.0), 4: (16.0, 20.0, 10.0), 5: (14.0, 18.0, 10.0)}
pk = K.PackStart(style)
style.using('v')
base = BASES['v']
clip = pk.build(base, 'smoker_start_last', start='last')
fr = clip[1]
h1 = fr(K.X_PRESSED)[0]['L']
h0 = K.with_(h1, curls={d: tuple(np.asarray(h1.curls[d], float) - np.asarray(K.crush_curls(1.0)[d], float)) for d in h1.curls})
pp = pk.pack_pose(h0)
Q = preview.q2m(pp[1])
BOX = (K.X0, K.X1, K.Y0, K.Y1, K.Z0, K.Z1)


def part(c):
    out = []
    for n in ('pack_body', 'pack_lid'):
        v, t = OBJ[n]
        v = v + K.HINGE if n == 'pack_lid' else v         # (the lid's mesh is about its hinge: without this it lay across the index, 2026-12-03)
        t = t[t[:, 3] == 0][:, :3]           # the outer walls (the lid shut): one closed surface
        tri = v[t]
        for _ in range(4):
            m = (tri + np.roll(tri, -1, axis=1)) / 2
            tri = np.concatenate([np.stack([tri[:, 0], m[:, 0], m[:, 2]], 1), np.stack([m[:, 0], tri[:, 1], m[:, 1]], 1),
                                  np.stack([m[:, 2], m[:, 1], tri[:, 2]], 1), m])
        out.append(tri.reshape(-1, 3))
    P = np.concatenate(out)
    P = packcrush.crushed(P, c, BOX, K.CRUSH_SEED) @ Q.T + pp[0]
    return [(P, np.arange(len(P)).reshape(-1, 3))]


probe = style.probe
table = {}
for c in CS:
    parts = part(c)
    row = {}
    for d in (1, 2, 3, 4, 5):
        best = None
        for s_ in np.arange(-0.6, 2.41, 0.1):
            hh = K.with_(h0, curls={**h0.curls, d: tuple(np.asarray(h0.curls[d], float) + s_ * np.asarray(DIR[d]))})
            V = probe.verts({'L': hh})
            ref, worst = probe.at_ref(V, 'L', d, parts), probe.worst(V, 'L', d, parts)
            if worst >= -probe.SQUASH and ref >= -PRESS:
                best = (round(float(s_), 2), round(ref * 1000, 1), round(worst * 1000, 1))
        row[d] = best
    table[c] = row
    print('crush', c, row)
print('CRUSH_FIT =', {c: {d: (v[0] if v else 0.0) for d, v in r.items()} for c, r in table.items()})
