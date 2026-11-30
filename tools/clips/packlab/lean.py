import time
t0_ = time.time()
D_ = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/'
RF = style.probe.ref
lab_l = labs[RF]
ML = np.char.startswith(lab_l, 'L')
side_m = np.array([l.startswith(('Llittle', 'Lring1')) or l == 'Lpalm' for l in lab_l[ML]])
# how bent the approved poses are, for scale
print('true bend: hold L', round(style.wrist_bend('L', pk.l_hold)), 'lid grip R', round(style.wrist_bend('R', pk.hand(pk.pack_pose(pk.l_hold), pk.lid[0.0]))), 'light-up shield R', round(style.wrist_bend('R', style.shield)),
      'last clap L', round(style.wrist_bend('L', pk.clap_l)), 'R', round(style.wrist_bend('R', pk.clap_r)))
LEAN = {}
for phi in (35, 50, 65, 80):
    Lb = None
    for cpos, be, al in itertools.product((ex(-.03, -.07, .33), ex(-.01, -.07, .33), ex(-.02, -.055, .35), ex(0., -.08, .31)), range(-20, 71, 10), (-20, -5, 10, 25)):
        # the pack's top leaned to the left by phi, then turned be and tipped al
        up_ = sc.rodrigues(sc.rodrigues(cam_up, ex(0, 0, 1), phi), ex(1, 0, 0), -al)
        back_ = sc.rodrigues(ex(0, 0, 1), up_, -be)
        y_ = sc.nrm(back_ - up_ * (back_ @ up_))
        rot = K.q_cols(*(rig.dir_to_root(q) for q in (np.cross(y_, -up_), y_, -up_)))
        po = rig.to_root(cpos) - rigfk.qrot(rot, ex(0, Y1 / 2, 0))
        for hint in ((-.8, -.55, 0), (-.6, -.8, .1), (-.4, -.9, .1), (-.9, -.3, -.3)):
            h = sc.with_(style.hand_from_palm('L', *style.palm_from_prop(po, rot, GRIPP), H2['curls'], {}, H2['ty'], hint), thumb_y=H2['ty'])
            w = np.abs(style.wrist('L', h))
            bend = style.wrist_bend('L', h)
            _, _, _, ov = choreo.solve_arm(rig, 'L', rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
            c = style.cost('L', h) + 2 * max(0, bend - 25) + 3 * max(0, w[1] - 15) + max(0, w[2] - 60) + .12 * abs(be - 20) + 80 * bool(ov)
            if Lb is None or c < Lb[0]:
                Lb = (c, h, (po, rot), w, bend, up_, be, al)
    _, lu, pu, wl, bl, up_, be, al = Lb
    VLr = style.probe.verts({'L': lu})[RF][ML]
    VC = np.array([rig.to_cam(v) for v in VLr])
    qu = preview.q2m(pu[1])
    base_ = rig.to_cam(pu[0] + qu @ ex(0, .0136, Z1))
    rel = VC - base_
    along = -rel @ up_                                  # how far past the base, down the pack's line
    across = np.linalg.norm(rel + np.outer(along, up_), axis=1)
    cell = side_m & (across < .062)
    T_ = VC[cell][np.argsort(-along[cell])[:80]].mean(0)
    pool, seen = [], set()
    for sn, sh in SH.items():
        for tl_, ty_2, yaw in itertools.product((-35, -15, 5, 25), (-35, -15, 5, 25), range(0, 360, 20)):
            a1 = sc.nrm(np.cross(up_, ex(0, 0, 1)))
            a2 = np.cross(up_, a1)
            p_ = sc.rodrigues(sc.rodrigues(up_, a1, tl_), a2, ty_2)
            f = sc.rodrigues(sc.nrm(a1 - p_ * (a1 @ p_)), p_, yaw)
            if f[2] < .05 or f[0] > .55:
                continue
            for hi in HINTS:
                h = choreo.Hand(T_ - f * .078 - p_ * .024, f, p_, sc.nrm(np.array(hi)), dict(sh), dict(SPR), 5.)
                w = np.abs(style.wrist('R', h))
                b_ = style.wrist_bend('R', h)
                _, _, _, ov = choreo.solve_arm(rig, 'R', rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), h.hint)
                c = 1.0 * max(0, b_ - 22) + 1.2 * max(0, w[1] - 15) + .6 * max(0, w[2] - 60) + 80 * bool(ov) + .3 * max(0, style.elbow_out(h) - 45)
                pool.append((c, sn, h, w, (tl_, ty_2, yaw), p_, b_))
    pool.sort(key=lambda q: q[0])
    uniq = []
    for q in pool:
        if (q[1], q[4]) not in seen:
            seen.add((q[1], q[4]))
            uniq.append(q)
        if len(uniq) >= 46:
            break
    tree_l = F.cKDTree(VLr)
    got = []
    for c, sn, h, w, k, p_, b_ in uniq:
        lo, hi_ = -.01, .06
        for _ in range(5):
            m = (lo + hi_) / 2
            o = style.hands_overlap(lu, sc.with_(h, move=tuple(-p_ * m)))[0]
            lo, hi_ = (m, hi_) if o > .0015 else (lo, m)
        hh = sc.with_(h, move=tuple(-p_ * hi_))
        V = style.probe.verts({'L': lu, 'R': hh})[RF]
        dp = tree_l.query(V[lab_l == 'Rpalm'])[0]
        PP_ = (V[np.char.startswith(lab_l, 'R')] - pu[0]) @ qu
        g = float(min(body(PP_).min(), lidp(85)(PP_).min())) * 1000
        n6 = int((dp < .006).sum())
        got.append((c + 2.5 * max(0, float(dp.min()) * 1000 - 2) - .08 * min(n6, 120) + 6 * max(0, -g - 1), hh, sn, k, np.abs(style.wrist('R', hh)), round(style.wrist_bend('R', hh)),
                    round(float(dp.min()) * 1000, 1), n6, round(g, 1)))
    got.sort(key=lambda q: q[0])
    LEAN[phi] = (lu, pu, got, up_)
    print('lean', phi, 'L cost', round(Lb[0], 1), 'L wrist', wl, 'TRUE BEND', round(bl), '| pack axis to vertical deg', round(math.degrees(math.acos(float(up_ @ cam_up)))),
          '| R:', [(round(q[0], 1), q[2], 'wrist', [int(x) for x in q[4]], 'bend', q[5], 'palm mm', q[6], 'n', q[7], 'pack', q[8]) for q in got[:2]], round(time.time() - t0_), 's')


def still3(phi, i, zoom):
    global LU, PU, QU
    LU, PU = LEAN[phi][0], LEAN[phi][1]
    QU = preview.q2m(PU[1])
    return still2(LEAN[phi][2][i][1], .044, zoom)


LB.sheet([x for p in LEAN for x in (still3(p, 0, False), still3(p, 0, True))], 2).save(D_ + 'lean.png')
