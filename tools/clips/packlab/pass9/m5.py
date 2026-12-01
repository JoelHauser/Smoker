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

for G in globals().get('GRIPS_', ('v', 'pinch', 'cupped')):
    style.using(G)
    name = 'smoker_start' + ('' if G == 'v' else '_' + G)
    L, fr, ev, _, _ = clip = pk.build(style.rolled(style.start('shield'), G), name + '_pull', start='draw'); name = name + '_pull'
    values, reps, ev2 = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
    print('==', G, 'length', round(L, 2), {k: v.get(name) for k, v in pk.report.items() if isinstance(v, dict)})
    print(build.check(rig, chans['smoker_start'], values))
    tl = K.PackStart.timelines[name]
    worst = {}
    prev = None
    for t in np.arange(.1, K.STOWED + 1.3, 1 / 30):
        H, P, _, dp = fr(t)
        p, q = cig_of(P, H)
        cur = (choreo.cig_point(p, q, (0, 0, 0)), np.asarray(q), H)
        if prev is not None:
            for k_, x in (('cig filter mm', np.linalg.norm(cur[0] - prev[0]) * 1000), ('cig turn deg', math.degrees(2 * math.acos(min(1, abs(float(cur[1] @ prev[1])))))),
                          ('L cm/frame', np.linalg.norm(H['L'].pos - prev[2]['L'].pos) * 100), ('R cm/frame', np.linalg.norm(H['R'].pos - prev[2]['R'].pos) * 100)):
                if x > worst.get(k_, (0, 0))[0]:
                    worst[k_] = (round(float(x), 2), round(float(t), 2))
        prev = cur
        if t < K.STOWED - .1:
            V = probe.verts(H)
            pp = pk.pack_pose(H['L'])
            Qm = preview.q2m(pp[1])
            for m, f in (('body', F.prism(K.BODY)), ('lid', F.prism(K.lid_hull(tl.at('PackLid', 'rx', t))))):
                for S in 'LR':
                    g = min(float(f((v[np.char.startswith(lab_[k], S)] - pp[0]) @ Qm).min()) * 1000 for k, v in enumerate(V))
                    if g < worst.get(S + ' into ' + m + ' mm', (9, 0))[0]:
                        worst[S + ' into ' + m + ' mm'] = (round(g, 1), round(float(t), 2))
            hl = style.hands_overlap(H['L'], H['R'])[0] * 1000
            if hl > worst.get('hands overlap mm', (0, 0))[0]:
                worst['hands overlap mm'] = (round(hl, 1), round(float(t), 2))
        for S in 'LR':
            b = style.wrist_bend(S, H[S])
            if b > worst.get(S + ' true bend', (0, 0))[0]:
                worst[S + ' true bend'] = (round(b), round(float(t), 2))
    print('  worst (value, at s):', worst)
    scene0.chans = chans['smoker_start']
    LB.sheet([draw(t, values, fr, tl, G) for t in (.5, 1.0, 1.34, 1.94, 2.2, 2.6, 2.9, 3.14, 3.4, 3.7, 4.0, 4.3, 4.6, 4.9, 5.2, 5.4, 5.6, 5.8, 6.0, 6.2, 6.4, 6.6, 6.8, 7.0)], 4).save(ROOT + f'pull_{G}.png')
style.using('v')
print('done')
