import time
t0_ = time.time()
RF = style.probe.ref
Lb = None
for cpos in (ex(-.015, -.045, .33), ex(.005, -.045, .33), ex(-.005, -.040, .35)):
    for be, al in itertools.product(range(0, 76, 10), (-6, 0, 6)):
        back_ = sc.rodrigues(ex(0, 0, 1), ex(0, 1, 0), -be)
        up_ = sc.rodrigues(cam_up, ex(1, 0, 0), -al)
        y_ = sc.nrm(back_ - up_ * (back_ @ up_))
        rot = K.q_cols(*(rig.dir_to_root(q) for q in (np.cross(y_, -up_), y_, -up_)))
        po = rig.to_root(cpos) - rigfk.qrot(rot, ex(0, Y1 / 2, 0))
        for hint in ((-.8, -.55, 0), (-.6, -.8, .1), (-.9, -.3, -.3)):
            h = sc.with_(style.hand_from_palm('L', *style.palm_from_prop(po, rot, GRIPP), H2['curls'], {}, H2['ty'], hint), thumb_y=H2['ty'])
            w = np.abs(style.wrist('L', h))
            c = style.cost('L', h) + 2 * max(0, w[0] - 50) + 4 * max(0, w[1] - 24) + max(0, w[2] - 80) + .1 * be
            if Lb is None or c < Lb[0]:
                Lb = (c, h, (po, rot), w, be, al)
LU, PU = Lb[1], Lb[2]
QU = preview.q2m(PU[1])
print('upright', Lb[4:], 'L wrist', Lb[3], 'off vertical deg', round(math.degrees(math.acos(min(1, float(rig.dir_to_cam(QU @ ex(0, 0, -1)) @ cam_up))))))
VLr = style.probe.verts({'L': LU})[RF]
lab_l = labs[RF]
ML = np.char.startswith(lab_l, 'L')
VC = np.array([rig.to_cam(v) for v in VLr[ML]])
side = np.array([l.startswith(('Llittle', 'Lring1')) or l == 'Lpalm' for l in lab_l[ML]])
pk_c = rig.to_cam(PU[0] + QU @ ex(0, .0136, Z1))
# the underside of the fist, nearest the pack
d2 = np.hypot(VC[:, 0] - pk_c[0], VC[:, 2] - pk_c[2])
cell = side & (d2 < .060)
low = VC[cell]
T_ = low[np.argsort(low[:, 1])[:80]].mean(0)
print('underside (cam)', np.round(T_, 3), 'pack base', np.round(pk_c, 3))
SH = {'shallow': {1: (-6, 12, 14), 2: (16, 18, 10), 3: (17, 19, 10), 4: (18, 20, 11), 5: (19, 22, 12)},
      'cup': {1: (-2, 14, 16), 2: (26, 26, 14), 3: (27, 27, 14), 4: (28, 28, 15), 5: (29, 30, 16)}}
c_ = []
for sn, sh in SH.items():
    for yaw, pit, rol in itertools.product(range(-110, 41, 15), (-25, -5, 15, 35), (-45, -20, 0, 20, 45)):
        f = sc.rodrigues(sc.rodrigues(ex(0, 0, 1), ex(0, 1, 0), yaw), sc.nrm(np.cross(cam_up, sc.rodrigues(ex(0, 0, 1), ex(0, 1, 0), yaw))), pit)
        p_ = sc.nrm(cam_up - f * (cam_up @ f))
        p_ = sc.rodrigues(p_, f, rol)
        for hi in HINTS:
            h = choreo.Hand(T_ - f * .078 - p_ * .024, f, p_, sc.nrm(np.array(hi)), dict(sh), dict(SPR), 5.)
            w = np.abs(style.wrist('R', h))
            _, _, _, ov = choreo.solve_arm(rig, 'R', rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
            c_.append((.6 * max(0, w[0] - 45) + 1.2 * max(0, w[1] - 20) + .5 * max(0, w[2] - 78) + 60 * bool(ov) + .25 * max(0, style.elbow_out(h) - 50), sn, h, w, (yaw, pit, rol), f, p_))
c_.sort(key=lambda q: q[0])
pool, seen = [], set()
for q in c_:
    if q[0] > 22:
        break
    if (q[1], q[4]) not in seen:
        seen.add((q[1], q[4]))
        pool.append(q)
print('arm-comfortable ways', len(pool), round(time.time() - t0_), 's')
rng = np.random.default_rng(2)
pool = pool[:20] + [pool[i] for i in rng.permutation(range(20, len(pool)))[:130]] if len(pool) > 150 else pool
tree_l = F.cKDTree(VLr[ML])
fin = []
for c, sn, h, w, k, f, p_ in pool:
    lo, hi_ = -.01, .06
    for _ in range(5):
        m = (lo + hi_) / 2
        o = style.hands_overlap(LU, sc.with_(h, move=tuple(-p_ * m)))[0]
        lo, hi_ = (m, hi_) if o > .0015 else (lo, m)
    hh = sc.with_(h, move=tuple(-p_ * hi_))
    V = style.probe.verts({'L': LU, 'R': hh})[RF]
    pal = V[lab_l == 'Rpalm']
    dp = tree_l.query(pal)[0]
    PP_ = (V[np.char.startswith(lab_l, 'R')] - PU[0]) @ QU
    g = float(min(body(PP_).min(), lidp(85)(PP_).min())) * 1000
    near_n = int((dp < .006).sum())
    fin.append((c + 2.5 * max(0, float(dp.min()) * 1000 - 1.5) - .05 * min(near_n, 120) + 6 * max(0, -g - 1) + .25 * max(0, (-.215 - hh.pos[1]) * 1000), hh, sn, k, np.abs(style.wrist('R', hh)), round(float(dp.min()) * 1000, 1), near_n,
                round(g, 1), p_))
fin.sort(key=lambda q: q[0])
for q in fin[:6]:
    print('clap', round(q[0], 1), q[2], q[3], 'R wrist', q[4], 'PALM to the left hand mm', q[5], 'palm points touching', q[6], 'to the pack', q[7], 'at', np.round(q[1].pos, 3), 'overlap', round(style.hands_overlap(LU, q[1])[0] * 1000, 1))
print(round(time.time() - t0_), 's')
LB.sheet([x for q in fin[:3] for x in (still2(q[1], .044, False), still2(q[1], .044, True))], 2).save(D_ + 'clap_palm.png')
