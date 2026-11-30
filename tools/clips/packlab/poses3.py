import numpy as np, packfit as F, pack as K, choreo, rigfk, preview, style_classic as sc, itertools, math, json, pickle
D_ = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/'
PP = pickle.load(open(D_ + 'keys.pkl', 'rb'))['PP']
HOLD1 = pickle.load(open(D_ + 'hold.pkl', 'rb'))
Q = preview.q2m(PP[1])
R_ = lambda p: Q @ np.asarray(p) + PP[0]
labs = [np.asarray(h.labels).astype(str) for h in style.probe.hands]
UP, WANT = ex(0, 0, -1), sc.nrm(ex(0, -.38, -.92))
under = F.prism(K.hull((X0 + .004, Y0 + .002, Z1 - .001), (X1 - .004, Y1 - .002, Z1 + .030)))      # the base stays clear for the slap


def skin_gap(h_l, h_r, side, f):
    V = style.probe.verts({'L': h_l, 'R': h_r} if h_r is not None else {'L': h_l})
    g = [float(f((v[np.char.startswith(labs[k], side)] - PP[0]) @ Q).min()) * 1000 for k, v in enumerate(V)]
    return round(g[style.probe.ref], 1), round(min(g), 1)


cands = []
for c4, c5, dz in itertools.product(((30, 45, 30), (45, 60, 40), (62, 85, 55)), ((35, 50, 30), (70, 92, 60)), (0., .006)):
    r = F.solve(SL, HOLD1['pos'] + ex(0, 0, dz), HOLD1['R'], {**HOLD1['curls'], 4: c4, 5: c5}, {}, HOLD1['ty'], (1, 2, 3, 4, 5),
                [(1, ex(X0, .013, FZ - .004), ex(-1, 0, 0), body, .0002), (2, ex(X1, .009, .008), ex(1, 0, 0), body, .0005),
                 (3, ex(X1, .008, .030), ex(1, 0, 0), body, .0005), (4, ex(X1, .010, Z1 - .006), ex(1, 0, 0), body, .0003)],
                [(body, ()), (lid0, ()), (lidp(85), ()), (under, ('palm',))] + [(body, ()), (lid0, ())] * 2, attract=[('palm', body)], iters=45, pad_w=.12,
                all_gloves=.0012, along=[('thumb1', 'thumb2', WANT, 4.), ('thumb2', 'thumb3', WANT, 8.)], near=HOLD1)
    cands.append((r['cost'], r))
cands.sort(key=lambda q: q[0])
H2 = cands[0][1]
GRIPP = (-H2['R'].T @ H2['pos'], choreo.q_from_m(H2['R'].T))
best = None
for hint in ((-.8, -.55, 0), (-.6, -.8, .1), (-.9, -.3, -.3)):
    h = sc.with_(style.hand_from_palm('L', *style.palm_from_prop(PP[0], PP[1], GRIPP), H2['curls'], {}, H2['ty'], hint), thumb_y=H2['ty'])
    c = style.cost('L', h)
    if best is None or c < best[0]:
        best = (c, h)
LH, HOLD = best[1], H2
B_ = SL.bones(H2['curls'], {}, H2['ty'])
print('hold', round(cands[0][0], 1), H2['pads'], 'wrist', style.wrist('L', LH), 'thumb off the axis deg',
      [round(math.degrees(math.acos(float(sc.nrm(H2['R'] @ (B_[b][0] - B_[a][0])) @ UP)))) for a, b in (('thumb1', 'thumb2'), ('thumb2', 'thumb3'))])
for n in ('thumb', 'index', 'middle', 'ring', 'little', 'palm'):
    print('   ', n, 'pack', skin_gap(LH, None, 'L' + n, lambda P: np.minimum(body(P), lid0(P))), 'under the base', skin_gap(LH, None, 'L' + n, under))
V = style.probe.verts({'L': LH})[style.probe.ref]
LP = (V[np.char.startswith(labs[style.probe.ref], 'L')] - PP[0]) @ Q
left = F.points(LP, .0015)
NEAR_L = [(left, ())]

# the slap: the open right hand, palm up, its fingers flat against the base
res = []
for (f, p), sp in itertools.product((((-.8, .1, .6), (.1, 1, 0)), ((-.95, 0, .3), (0, 1, .2)), ((-.6, .2, .75), (-.2, 1, -.1)), ((-.9, .25, .2), (.1, .9, -.3)),
                                     ((-.7, .5, .5), (.2, .8, -.5))), (.006, -.004)):
    R, pos = start(f, p, ex(sp, .012, Z1 + .012))
    flat = {1: (0, 10, 10), 2: (12, 12, 8), 3: (12, 12, 8), 4: (14, 14, 8), 5: (16, 16, 10)}
    r = F.solve(SR, pos, R, flat, {}, 10., (2, 3, 4), [(2, ex(sp, .010, Z1), ex(0, 0, 1), body, .0005), (3, ex(sp + .012, .016, Z1), ex(0, 0, 1), body, .0005)],
                [(body, ())] + NEAR_L, arm=arm, iters=40, all_gloves=.002)
    res.append((r['cost'], r))
res.sort(key=lambda q: q[0])
SLAP = res[0][1]
print('slap', round(res[0][0], 1), SLAP['pads'], 'wrist', style.wrist('R', hand(SLAP)), 'body', skin_gap(LH, hand(SLAP), 'R', body), 'hands', style.hands_overlap(LH, hand(SLAP)))

POP = .044
TAKE = {}
for g in ('pinch', 'cupped'):
    style.using(g)
    gr, cu, spr, ty = style.hold()
    Rg = preview.q2m(np.asarray(gr[1], float))
    out = []
    for rr in range(0, 360, 3):
        Z = F.Rotation.from_euler('z', rr, degrees=True).as_matrix()
        Rm = Z @ Rg.T
        pos = -Rm @ np.asarray(gr[0], float) + ex(0, K.DRAW_Y, K.TOP_Z - POP)
        allp = np.concatenate([q[0] for q in SR.at(cu, spr, ty, pos, Rm).values()])
        hit = sum(max(0., .001 - float(f(allp).min())) * 1000 for f in (body, OPEN, cont, left))
        for hi in HINTS:
            h = sc.with_(style.hand_from_palm('R', R_(pos), choreo.q_from_m(Q @ Rm), cu, spr, ty, hi), thumb_y=ty)
            w = np.abs(style.wrist('R', h))
            out.append((hit + .5 * max(0, w[0] - 60) + max(0, w[1] - 25) + .5 * max(0, w[2] - 80), rr, h, w, pos, Rm, hi))
    c, rr, h, w, pos, Rm, hi = min(out, key=lambda q: q[0])
    TAKE[g] = dict(pos=pos, R=Rm, curls=dict(cu), spreads=dict(spr), ty=ty, hint=hi)
    print('take', g, 'score', round(c, 1), 'roll', rr, 'wrist', w, {n: skin_gap(LH, h, 'R', f) for n, f in (('body', body), ('lid', OPEN), ('others', cont))},
          'hands', style.hands_overlap(LH, h))
style.using('v')


def J(r):
    return dict(pos=[round(float(x), 6) for x in r['pos']], R=[[round(float(x), 7) for x in q] for q in r['R']],
                curls={str(d): [round(float(x), 3) for x in c] for d, c in r['curls'].items()},
                spreads={str(k): round(float(v), 3) for k, v in r['spreads'].items()}, ty=round(float(r['ty']), 3), hint=list(map(float, r.get('hint', HINTS[1]))))


old = json.load(open(D_ + '../../tools/clips/pack_poses.json'))
json.dump(dict(hold=J(H2), left=dict(pos=list(map(float, LH.pos)), fingers=list(map(float, LH.fingers)), palmar=list(map(float, LH.palmar)), hint=list(map(float, LH.hint))),
               lid=old['lid'], slap=J(SLAP), take={g: J(r) for g, r in TAKE.items()}), open(D_ + '../../tools/clips/pack_poses.json', 'w'), indent=0)
for a in (0, 85):
    for k, r in (('lid %d' % a, {**{kk: (np.array(v) if kk in ('pos', 'R') else v) for kk, v in old['lid'][str(a)].items()}}),):
        r = dict(r, curls={int(d): tuple(c) for d, c in r['curls'].items()}, spreads={int(d): v for d, v in r['spreads'].items()})
        print(k, 'against the new hold', style.hands_overlap(LH, hand(r)))

src = open(D_ + 'motion.py', encoding='utf-8').read()
exec(src[:src.index('def phase(')].replace('pk = K.PackStart(style)', 'pass'))


def still(h, a, pop, zoom):
    row = style.probe.base.copy()
    rot = rigfk.qmul(PP[1], K.q_cols(ex(1, 0, 0), ex(0, 1, 0), ex(0, 0, 1)))
    cp = R_(ex(0, K.DRAW_Y, K.TOP_Z - pop)) - rigfk.qrot(rot, preview.cig_local(rot, (0, 0, 0)))
    choreo.write_frame(rig, idx, row, {'L': LH, 'R': h}, {'cigarette': (cp, rot)}, {})
    row[idx[(rig.find('Camera_animated'), 2)]] = style.cam_rotation(0.0)
    scene0.chans = chans['smoker_start']
    pose, verts, props = scene0.evaluate(row)
    it = scene0.items(verts, props, show=['cigarette']) + pack_items(PP, Q, a)
    cam_pos, axs = preview.camera(pose, 0, rig.rest)
    if not zoom:
        return preview.render(it, cam_pos, axs, label='')
    c = R_(ex(0, .012, -.01)) * preview.SQUASH - cam_pos
    z = c / np.linalg.norm(c)
    x = sc.nrm(axs[:, 0] - z * (axs[:, 0] @ z))
    return preview.render(it, cam_pos, np.stack([x, np.cross(z, x), z], axis=1), size=(1032, 432), fov=24, label='close view')


def rh(r):
    return sc.with_(style.hand_from_palm('R', R_(r['pos']), choreo.q_from_m(Q @ r['R']), r['curls'], r['spreads'], r['ty'], r.get('hint', HINTS[1])), thumb_y=r['ty'])


import lab as LB
imgs = []
for h, a, pop in ((sc.with_(style.entry_r, curls=dict(sc.RELAXED_R)), 85, .004), (rh(SLAP), 85, .004), (rh(TAKE['pinch']), 85, POP), (rh(TAKE['cupped']), 85, POP)):
    imgs += [still(h, a, pop, False), still(h, a, pop, True)]
LB.sheet(imgs, 2).save(D_ + 'poses3.png')
