"""Gaps: (1) the cigarette's filter-to-tip line off its slot's line inside the pack while the pack slides off (mm, radius 3.9, slots 7.5-8.1 apart);
(2) the thumb on the lid: nearest gap (+) / depth (-) per glove through the flip and the close, with the eases on and off."""
import numpy as np, pack as K, packfit as F, preview, choreo
BASES = globals().get('BASES', {}); globals()['BASES'] = BASES
probe = style.probe
labs = [np.asarray(h.labels).astype(str) for h in probe.hands]
for G in ('v', 'pinch', 'cupped'):
    style.using(G)
    if G not in BASES:
        BASES[G] = style.rolled(style.start('shield'), G)
    for eo, ec in ((K.THUMB_OPEN_EASE, K.THUMB_CLOSE_EASE), (0.0, 0.0)):
        K.THUMB_OPEN_EASE, K.THUMB_CLOSE_EASE, keep = eo, ec, (K.THUMB_OPEN_EASE, K.THUMB_CLOSE_EASE)
        n = 'smoker_start' + ('' if G == 'v' else '_' + G)
        pk = K.PackStart(style)
        L, fr, ev, _, _ = pk.build(BASES[G], n, start='mouth')
        tl = K.PackStart.timelines[n]
        if eo:
            row = []
            for t in np.arange(K.M_LET + .001, K.M_OFF + .04, 1 / 60):
                H, P, _, _ = fr(t); c = P['cigarette']
                pp = pk.pack_pose(H['L']); Qm = preview.q2m(pp[1])
                pts = (np.array([choreo.cig_point(c[1], c[2], (0, 0, z)) for z in np.linspace(0, K.CIG_LEN, 30)]) - pp[0]) @ Qm
                ins = pts[pts[:, 2] > K.Z0]        # z grows down into the pack
                off = np.linalg.norm(ins[:, :2] - [K.DRAW_X, K.DRAW_Y], axis=1).max() * 1000 if len(ins) else None
                row.append((round(float(t), 2), None if off is None else round(float(off), 1), round(float(ins[:, 2].max() - K.Z0) * 1000) if len(ins) else 0))
            print('==', G, 'cig off its slot line (t, mm, mm still below the pack top):', row)
        for nm, a, b in (('flip', K.M_OPEN0, K.M_OPENED), ('close', K.M_SHUT0, K.M_SHUT)):
            per = {k: [] for k in range(len(labs))}
            for t in np.arange(a, b + .001, 1 / 30):
                H = fr(t)[0]; pp = pk.pack_pose(H['L']); Qm = preview.q2m(pp[1])
                f = F.prism(K.lid_hull(tl.at('PackLid', 'rx', t)))
                for k, v in enumerate(probe.verts(H)):
                    per[k].append(float(f((v[np.char.startswith(labs[k], 'Lthumb')] - pp[0]) @ Qm).min()) * 1000)
            print('  ', G, nm, 'ease', eo, ec, {k: ('deepest', round(min(x), 1), 'widest gap', round(max(x), 1)) for k, x in per.items()})
    K.THUMB_OPEN_EASE, K.THUMB_CLOSE_EASE = 4.0, 6.0
style.using('v')
