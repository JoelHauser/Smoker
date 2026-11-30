import numpy as np, build, pack as K, packfit as F, choreo, rigfk, preview, style_classic as sc, lab as LB
ROOT = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/'
TAG = globals().get('TAG', 'b')
pk = K.PackStart(style)
probe = style.probe
lab_ = [np.asarray(h.labels).astype(str) for h in probe.hands]
idx = {(p, x): i for p, x, i in chans['smoker_start']}


def read_obj(n):
    V, T, sub = [], [], -1
    for l in open(ROOT + '../art/' + n + '.obj'):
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


def phase(t):
    for n, e in (('a up', K.T_GRIP), ('b open', K.T_OPENED), ('c slap', K.T_SLAP + .3), ('c2 reach', K.T_PINCH), ('d pull', K.T_PULL1), ('e slide', K.T_MOUTH),
                 ('f back', K.T_REGRIP), ('g shut', K.T_SHUT)):
        if t <= e + 1e-9:
            return n
    return 'h away'


def draw(t, values, fr, tl, G):
    f = min(int(round(t * build.RATE)), len(values) - 1)
    pose, verts, props = scene0.evaluate(values[f])
    it = scene0.items(verts, props, show=['cigarette'] + (['lighter'] if t > K.STOWED else []))
    if tl.at('Pack', 'vis', t) > .5:
        pp = pk.pack_pose(fr(t)[0]['L'])
        Q = preview.q2m(pp[1])
        a = tl.at('PackLid', 'rx', t)
        it += pack_items(pp, Q, a)
    cp, ax = preview.camera(pose, 0, rig.rest)
    return preview.render(it, cp, ax, label=f'{G} {t:.2f}')


for G in globals().get('GRIPS_', ('v', 'pinch', 'cupped')):
    style.using(G)
    name = 'smoker_start' + ('' if G == 'v' else '_' + G)
    L, fr, ev, _, _ = clip = pk.build(style.rolled(style.start('shield'), G), name)
    values, reps, ev2 = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
    print('==', G, 'length', round(L, 2), 'off axis', pk.report['off axis deg'], 'lips', [(round(e[0], 2), e[3]) for e in ev2 if e[1] == 'SmokerLips'])
    print(build.check(rig, chans['smoker_start'], values))
    print(build.between_keys(rig, chans['smoker_start'], values))
    for S in 'LR':
        past = [(round(float(r[0]), 2), [int(x) for x in r[1][S]['wrist']]) for r in reps if r[0] < K.STOWED + 1.3 and
                (abs(r[1][S]['wrist'][0]) > 75 or abs(r[1][S]['wrist'][1]) > 40 or abs(r[1][S]['wrist'][2]) > 100)]
        print(S, 'past comfort', len(past), past[::4][:8], 'overreach', sum(r[1][S]['overreach'] for r in reps))
    step = [(round(float(np.linalg.norm(fr(t)[0]['R'].pos - fr(t - 1 / 30)[0]['R'].pos)) * 100, 1), round(float(t), 2)) for t in np.arange(.1, K.STOWED + 1.3, 1 / 30)]
    print('fastest right hand cm/frame', sorted(step, reverse=True)[:6])
    tl = K.PackStart.timelines[name]
    ph, lost, eye = {}, [], [9, 0]
    for t in np.arange(.5, K.STOWED - .1, 1 / 15):
        H, P, _, _ = fr(t)
        V = probe.verts(H)
        pp = pk.pack_pose(H['L'])
        Qm = preview.q2m(pp[1])
        n = phase(t)
        rep = ph.setdefault(n, {})
        for m, f in (('body', F.prism(K.BODY)), ('lid', F.prism(K.lid_hull(tl.at('PackLid', 'rx', t))))):
            for S in 'LR':
                g = [float(f((v[np.char.startswith(lab_[k], S)] - pp[0]) @ Qm).min()) * 1000 for k, v in enumerate(V)]
                if min(g) < rep.setdefault(S + ' ' + m, [9, 9, 0])[1]:
                    rep[S + ' ' + m] = [round(g[probe.ref], 1), round(min(g), 1), round(float(t), 2)]
        sp = P['cigarette']
        cp, cq = (sp[1], sp[2]) if sp[0] == 'pose' else choreo.attach(
            rig, rig.to_root(H[sp[1]].pos), choreo.palm_rotation(rig, H[sp[1]].fingers, H[sp[1]].palmar), *sp[2])
        C = F.capsule(choreo.cig_point(cp, cq, (0, 0, .0039)), choreo.cig_point(cp, cq, (0, 0, .0786)), .0039)
        g = [float(C(v[np.char.startswith(lab_[k], 'R')]).min()) * 1000 for k, v in enumerate(V)]
        if min(g) < rep.setdefault('R cig', [9, 9, 0])[1]:
            rep['R cig'] = [round(g[probe.ref], 1), round(min(g), 1), round(float(t), 2)]
        if n[0] in 'de':
            tc = sum(float(C(V[probe.ref][np.char.startswith(lab_[probe.ref], 'R' + d)]).min()) < .0015 for d in ('thumb', 'index', 'middle'))
            if tc < 2:
                lost.append((round(float(t), 2), tc))
        hl = style.hands_overlap(H['L'], H['R'])
        if hl[0] * 1000 > rep.get('hands', [0])[0]:
            rep['hands'] = [round(hl[0] * 1000, 1), hl[1], round(float(t), 2)]
        if t > K.T_PULL1:
            e = float(np.linalg.norm(style.hand_points_cam('R', H['R']), axis=1).min()) * 100
            if e < eye[0]:
                eye = [round(e, 1), round(float(t), 2)]
    print('   clap: the cupped hand to the base (default glove mm)', [(round(float(t), 2), round(float(min(F.prism(K.BODY)((v[np.char.startswith(lab_[probe.ref], 'R')]
          - pk.pack_pose(fr(t)[0]['L'])[0]) @ preview.q2m(pk.pack_pose(fr(t)[0]['L'])[1])).min() for v in [probe.verts(fr(t)[0])[probe.ref]])) * 1000, 1),
          round(style.hands_overlap(fr(t)[0]['L'], fr(t)[0]['R'])[0] * 1000, 1)) for t in np.arange(K.T_SLAP - .2, K.T_SLAP + .31, 1 / 30)])
    for n, v in ph.items():
        print('  ', n, v)
    for S in 'LR':
        b_ = [(round(style.wrist_bend(S, fr(t)[0][S])), round(float(t), 2)) for t in np.arange(.45, K.STOWED + 1.3, 1 / 30)]
        top = sorted(b_, reverse=True)[:1]
        runs = [(x, y) for x, y in b_ if x > 48]
        print('   TRUE BEND', S, 'worst', top, 'over 48 deg:', len(runs), 'frames', runs[::3][:14])
    print('   fewer than 2 fingers on it', lost, 'nearest bone to the eye after the pull, cm', eye)
    scene0.chans = chans['smoker_start']
    LB.sheet([draw(t, values, fr, tl, G) for t in (.6, 1.0, 1.2, 1.46, 1.62, 1.78, 1.94, 2.08, 2.2, 2.26, 2.3, 2.38, 2.48, 2.58, 2.7, 2.82, 2.94, 3.08, 3.3, 3.48, 3.8, 4.02, 4.2, 4.5, 4.88, 5.1, 5.5)], 3).save(ROOT + f'motion_{G}_{TAG}.png')
style.using('v')
