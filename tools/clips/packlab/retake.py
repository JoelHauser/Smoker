import time
t0_ = time.time()
D_ = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/'
pk = pack.PackStart(style)
HOLD_L = pk.l_hold
P0R, Q0 = pk.pack_pose(HOLD_L)[0], preview.q2m(pk.pack_pose(HOLD_L)[1])
HN = list(HINTS) + [(.9, -.35, .1), (.85, -.2, -.3), (.95, 0, .1), (.7, -.4, -.5), (.45, -.85, -.3)]
for g in ('pinch', 'cupped'):
    style.using(g)
    print(g, 'at the lips, true bend (the light-up as it ships)', round(style.wrist_bend('R', style.r_at_mouth(sc.DIP_LIGHT, style.placed_dir())[0])),
          'resting', round(style.wrist_bend('R', style.relax)))
# the take, with the left hand free to present the pack a little differently for it (the pack comes to the hand as it comes to the pack)
style.using('pinch')
gr, cu, spr, ty = style.hold()
Rg = preview.q2m(np.asarray(gr[1], float))
res = []
for yaw, pit, rol, dx in itertools.product((-40, -20, 0, 20, 40), (-25, 0, 25), (-30, -15, 0, 15, 30), ((0, 0, 0), (.03, -.01, .02), (-.03, .01, 0), (0, -.02, .04))):
    f, p = HOLD_L.fingers, HOLD_L.palmar
    for ax, a in ((ex(0, 1, 0), yaw), (ex(1, 0, 0), pit), (ex(0, 0, 1), rol)):
        f, p = sc.rodrigues(f, ax, a), sc.rodrigues(p, ax, a)
    hl = sc.with_(HOLD_L, fingers=f, palmar=p, move=dx)
    wl = np.abs(style.wrist('L', hl))
    bl = style.wrist_bend('L', hl)
    if bl > 34 or wl[1] > 22 or wl[2] > 80 or abs(yaw) + abs(pit) + abs(rol) > 60:
        continue
    pp = pk.pack_pose(hl)
    qq = preview.q2m(pp[1])
    for rr in range(120, 331, 10):
        Z = F.Rotation.from_euler('z', rr, degrees=True).as_matrix()
        Rm = Z @ Rg.T
        pos = -Rm @ np.asarray(gr[0], float) + ex(0, K.DRAW_Y, K.TOP_Z - K.POP)
        for hi in HN:
            h = sc.with_(style.hand_from_palm('R', pp[0] + qq @ pos, choreo.q_from_m(qq @ Rm), cu, spr, ty, hi), thumb_y=ty)
            b = style.wrist_bend('R', h)
            w = np.abs(style.wrist('R', h))
            if b > 62:
                continue
            res.append((1.2 * max(0, b - 28) + max(0, w[1] - 20) + .4 * max(0, w[2] - 70) + .06 * (abs(yaw) + abs(pit) + abs(rol)) + 40 * np.linalg.norm(dx) + .4 * max(0, style.elbow_out(h) - 50)
                        + .5 * max(0, bl - 24), yaw, pit, rol, dx, rr, hi, round(b), w, round(bl), h, hl, dict(pos=pos, R=Rm, curls=dict(cu), spreads=dict(spr), ty=ty, hint=hi)))
res.sort(key=lambda q: q[0])
print('pairs', len(res), round(time.time() - t0_), 's')
ok, seen = [], set()
for q in res[:900]:
    k = q[1:6]
    if k in seen:
        continue
    seen.add(k)
    if len(seen) > 70:
        break
    pp = pk.pack_pose(q[11])
    qq = preview.q2m(pp[1])
    V = style.probe.verts({'L': q[11], 'R': q[10]})
    P = [(v[np.char.startswith(labs[k_], 'R')] - pp[0]) @ qq for k_, v in enumerate(V)]
    m = {n: (round(float(f(P[RF]).min()) * 1000, 1), round(min(float(f(x).min()) for x in P) * 1000, 1)) for n, f in (('body', body), ('lid', OPEN), ('others', cont))}
    ho = style.hands_overlap(q[11], q[10])
    ok.append((q[0] + 4 * sum(max(0, -v[0] - .8) + .5 * max(0, -v[1] - 2) for v in m.values()) + 4 * max(0, ho[0] * 1000 - .5), q, m, ho))
ok.sort(key=lambda z: z[0])
for s_, q, m, ho in ok[:5]:
    print('take pinch', round(s_, 1), 'left turned', q[1:4], q[4], 'roll', q[5], 'elbow', q[6], 'R TRUE BEND', q[7], 'wrist', q[8], 'L bend', q[9], m, 'hands', round(ho[0] * 1000, 1))
print(round(time.time() - t0_), 's')
style.using('v')
