import math
GRIPS_=('v',)
import numpy as np, build, pack as K, packfit as F, choreo, rigfk, preview, style_classic as sc, lab as LB
ROOT = r'H:/SPTMods/Smoker/.work/pass9/lab/'
TAG = globals().get('TAG', 'b')
pk = K.PackStart(style)
assert K.START == 'mouth', K.START
probe = style.probe
lab_ = [np.asarray(h.labels).astype(str) for h in probe.hands]
idx = {(p, x): i for p, x, i in chans['smoker_start']}


def read_obj(n):
    V, T, sub = [], [], -1
    for l in open('H:/SPTMods/Smoker/.work/art_flap2/' + n + '.obj'):
        w = l.split()
        if w and w[0] == 'v':
            V.append([float(x) for x in w[1:4]])
        elif w and w[0] == 'g':
            sub += 1
        elif w and w[0] == 'f':
            T.append([int(x.split('/')[0]) - 1 for x in w[1:4]] + [max(sub, 0)])
    return np.array(V), np.array(T)


OBJ = {n: read_obj(n) for n in ('pack_body', 'pack_lid')}


def pack_items(pp, Q, a, taken=False):
    out = []
    for n, red in (('pack_body', (.75, .12, .1)), ('pack_lid', (.9, .4, .32))):
        v, t = OBJ[n]
        if n == 'pack_lid':
            v = v @ K.lid_turn(a).T + K.HINGE
        # split the big faces: the preview paints by a triangle's mean depth
        tri = v[t[:, :3]]
        col = np.array([red if k == 0 else (.80, .78, .72) for k in t[:, 3]])
        for _ in range(3):
            m = (tri + np.roll(tri, -1, axis=1)) / 2
            tri = np.concatenate([np.stack([tri[:, 0], m[:, 0], m[:, 2]], 1), np.stack([m[:, 0], tri[:, 1], m[:, 1]], 1),
                                  np.stack([m[:, 2], m[:, 1], tri[:, 2]], 1), m])
            col = np.tile(col, (4, 1))
        # inward-facing card seen from behind is hidden, as in the game (single-sided)
        out.append((tri.reshape(-1, 3) @ Q.T + pp[0], np.arange(len(tri) * 3).reshape(-1, 3), col))
    if a > 3:
        th = np.linspace(0, 2 * np.pi, 12, endpoint=False)
        ring = np.stack([np.cos(th), np.sin(th), 0 * th], axis=1) * .0039
        for i in range(20):
            rw, j, n = (0, i, 7) if i < 7 else (1, i - 7, 6) if i < 13 else (2, i - 13, 7)
            if i == 3:
                continue
            c = np.array([(j - (n - 1) / 2) * K.PITCH, (K.Y0 + K.Y1) / 2 + (rw - 1) * K.ROW_PITCH, K.TOP_Z])
            zs = [0, .004, .012, .027, .045, .0825]
            v = np.concatenate([c + ring + np.array([0, 0, z]) for z in zs] + [[c]])
            tr, cl = [], []
            for m in range(len(zs) - 1):
                for k in range(12):
                    k2 = (k + 1) % 12
                    tr += [(m * 12 + k, m * 12 + k2, m * 12 + 12 + k), (m * 12 + k2, m * 12 + 12 + k2, m * 12 + 12 + k)]
                    cl += [(.84, .55, .24) if m < 3 else (.93, .92, .9)] * 2
            tr += [(len(v) - 1, (k + 1) % 12, k) for k in range(12)]
            cl += [(.95, .93, .88)] * 12
            out.append((v @ Q.T + pp[0], np.array(tr), np.array(cl)))
    return out



def draw(t, values, fr, tl, G):
    f = min(int(round(t * build.RATE)), len(values) - 1)
    pose, verts, props = scene0.evaluate(values[f])
    it = scene0.items(verts, props, show=['cigarette'] + (['lighter'] if t > K.STOWED else []))
    if tl.at('Pack', 'vis', t) > .5:
        pp = pk.pack_pose(fr(t)[0]['L'])
        it += pack_items(pp, preview.q2m(pp[1]), tl.at('PackLid', 'rx', t))
    cp, ax_ = preview.camera(pose, 0, rig.rest)
    return preview.render(it, cp, ax_, label=f'{G} {t:.2f}')

def cig_of(P, H):
    sp = P['cigarette']
    return (sp[1], sp[2]) if sp[0] == 'pose' else choreo.attach(rig, rig.to_root(H[sp[1]].pos), choreo.palm_rotation(rig, H[sp[1]].fingers, H[sp[1]].palmar), *sp[2])


from PIL import Image
for G, st in (('v', 'mouth'), ('v', 'draw')):
    style.using(G)
    name = 'smoker_start' + ('_pull' if st == 'draw' else '')
    L, fr, ev, _, _ = clip = pk.build(style.rolled(style.start('shield'), G), name, start=st)
    values, reps, ev2 = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
    tl = K.PackStart.timelines[name]
    scene0.chans = chans['smoker_start']
    fr_ = [draw(t, values, fr, tl, G).resize((688, 288)) for t in np.arange(0.0, 7.2, 1 / 15)]
    fr_[0].save(ROOT + ('pull_v.gif' if st == 'draw' else 'mouth_v.gif'), save_all=True, append_images=fr_[1:], duration=67, loop=0)
style.using('v')
print('gif', len(fr_))
