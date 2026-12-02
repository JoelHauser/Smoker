GRIPS_ = ('v', 'pinch', 'cupped')
WHAT = ('plain', 'golden', 'b', 'c', 'zibbo', 'zibbo_b', 'surv', 'surv_b')
"""The joined starts: seams, speeds, contact at the taps, hands, what is in view between pack and lighter."""
import numpy as np, pack as K, packfit as F, style_classic as sc, choreo, build, golden, time
BASES = globals().get('BASES', {})
pk = K.PackStart(style)
probe = style.probe
labs = [np.asarray(h.labels).astype(str) for h in probe.hands]


def cig(P, H):
    c = P['cigarette']
    return (c[1], c[2]) if c[0] == 'pose' else choreo.attach(rig, rig.to_root(H[c[1]].pos), choreo.palm_rotation(rig, H[c[1]].fingers, H[c[1]].palmar), *c[2])


def check(base, name, gold_):
    for st in ('mouth', 'draw'):
        D = K.STOWED if st == 'mouth' else K.PULL_STOWED
        D -= K.GOLD_CUT if gold_ else 0
        n = name + ('_pull' if st == 'draw' else '')
        L, fr, ev, _, _ = pk.build(base, n, golden=gold_, start=st)
        back, tl = pk.join_back(n, gold_), K.PackStart.timelines[n]
        gone = K.M_LOWER + .36 if st == 'mouth' else (K.T_LOWER + .32) * K.PULL_END / K.D_DRAW
        d, prev, hidden = {}, None, []

        def w(k, x, t):
            if x > d.get(k, (-1e9, 0))[0]:
                d[k] = (round(float(x), 2), round(float(t), 2))
        for t in np.arange(1.4, min(L, D + 3.0), 1 / 30):
            H, P, fl, _ = fr(t)
            ph = 'taps ' if t < 2.9 else 'mid ' if t < gone - .5 else 'join '
            for S in 'LR':
                if prev is not None:
                    w(ph + S + ' cm/s', np.linalg.norm(H[S].pos - prev[S].pos) * 3000, t)
                    w(ph + S + ' deg/s', sc._angle(prev[S], H[S]) * 30, t)
                w(ph + S + ' bend', style.wrist_bend(S, H[S]), t)
            w(ph + 'hands overlap mm', style.hands_overlap(H['L'], H['R'])[0] * 1000, t)
            prev = H
            if t > gone - .4:
                V = probe.verts(H)[probe.ref]
                cam = (V * choreo.SQ - rig.cam_pos) @ rig.cam_axes
                z = np.maximum(cam[:, 2], .02)
                import frame_check as FC
                sd = FC.arm_sides(probe.hands[probe.ref])
                see = (cam[:, 1] / z > -.637) & (abs(cam[:, 0]) / z < 1.13) & (cam[:, 2] > 0)
                hidden.append((round(float(t), 2), bool(see[sd == 'L'].any()), bool(see[sd == 'R'].any())))
            if gone < t < D + back:
                ca = cig(P, H)
                f = F.capsule(choreo.cig_point(*ca, (0, 0, 0)), choreo.cig_point(*ca, (0, 0, K.CIG_LEN)), .0039)
                for k, v in enumerate(probe.verts(H)):
                    w('join skin into cig mm', -f(v[np.char.startswith(labs[k], 'R')]).min() * 1000, t)
            if 1.8 < t < 2.9 and tl.at('Pack', 'vis', t) > .5:
                pp = pk.pack_pose(H['L'])
                import preview
                Qm = preview.q2m(pp[1])
                for m, f in (('body', F.prism(K.BODY)), ('lid', F.prism(K.lid_hull(tl.at('PackLid', 'rx', t))))):
                    for S in 'LR':
                        w(f'taps {S} into {m} mm', -min(float(f((v[np.char.startswith(labs[k], S)] - pp[0]) @ Qm).min()) for k, v in enumerate(probe.verts(H))) * 1000, t)
        for t in (gone, D + back, max(D + K.L_JOIN, gone + .4), D + K.JOIN_R + .07):
            a, b = fr(t - 1e-4), fr(t + 1e-4)
            for S in 'LR':
                w('seam ' + S + ' mm', np.linalg.norm(a[0][S].pos - b[0][S].pos) * 1000, t)
            w('seam cig mm', np.linalg.norm(np.subtract(cig(a[1], a[0])[0], cig(b[1], b[0])[0])) * 1000, t)
        m = 0
        for t in np.arange(max(D + back, D + K.L_JOIN, gone + .4) + .01, L, 1 / 30):
            x, y = fr(t)[0], base[1](t - D)[0]
            m = max([m] + [np.abs(np.subtract(x[S].pos, y[S].pos)).max() * 1000 for S in 'LR'])
        print('==', n, 'L', round(L, 2), 'pack gone', round(gone, 2), 'light-up after the join differs mm', m, 'lips', [(round(t, 2)) for t in np.arange(0, L, 1 / 30) if (fr(t)[1]['cigarette'][0] == 'pose') != (fr(max(0, t - 1 / 30))[1]['cigarette'][0] == 'pose')])
        gap = [t for t, l, r in hidden if not l and not r and t < D + back]
        print('   no hand in view', (gap[0], gap[-1], 'frames', len(gap)) if gap else 'never')
        for k in sorted(d):
            print('     ', k, d[k])
        build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], (L, fr, ev, None, None), None)


for G in GRIPS_:
    style.using(G)
    suf = '' if G == 'v' else '_' + G
    for kind in WHAT:
        if G not in BASES:
            BASES[G] = style.rolled(style.start('shield'), G)
        if kind == 'plain':
            check(BASES[G], 'smoker_start' + suf, False)
        elif kind == 'golden':
            if 'gold' not in globals():
                globals()['gold'] = golden.Golden(style)
            n = 'smoker_start' + suf + '_goldencig'
            check(golden.golden_clip(style, gold, BASES[G], n, 'smoker_start' + suf), n, True)
        else:
            sv = kind.startswith('surv')
            st_ = surv_style if sv else style
            st_.using(G)
            mk = {'b': lambda: style.start('twostrike'), 'c': lambda: style.start('open'), 'zibbo': lambda: style.start_zibbo(), 'zibbo_b': lambda: style.start_zibbo(double=True),
                  'surv': lambda: surv_style.start_surv(), 'surv_b': lambda: surv_style.start_surv(double=True)}[kind]
            c_ = st_.rolled(mk(), G)
            nm_ = 'smoker_start_' + kind + suf
            if nm_ not in st_.lips_window and 'smoker_start_' + kind in st_.lips_window:
                st_.lips_window[nm_] = st_.lips_window['smoker_start_' + kind]
            def merge():
                for tb in ('reports', 'lips_window', 'contact_times', 'moments', 'timelines', 'tracks', 'tool_grips'):
                    if not hasattr(style, tb):
                        setattr(style, tb, {})
                    getattr(style, tb).update({k: v for k, v in (getattr(surv_style, tb, {}) or {}).items() if 'surv' in k})
            merge()
            check(c_, nm_, False)
            if kind in ('zibbo', 'surv'):
                g_ = globals().setdefault('GOLDS', {}).setdefault(sv, None) or golden.Golden(st_)
                GOLDS[sv] = g_
                gc = golden.golden_clip(st_, g_, c_, nm_ + '_goldencig', nm_)
                merge()
                check(gc, nm_ + '_goldencig', True)
            continue
style.using('v')
