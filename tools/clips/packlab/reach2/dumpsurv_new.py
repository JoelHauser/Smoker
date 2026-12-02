OUTNAME = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/reach/surv_new2.npz'
"""Every frame of the SurvL light-ups (single and two-press; V and cupped) to surv_dump.npz, from surv_style if this lab has one."""
import numpy as np, os
st = globals().get('surv_style', style)
out = {}
for G in ("v", "pinch", "cupped"):
    st.using(G)
    for dbl in (False, True):
        L, fr, ev, _, _ = st.rolled(st.start_surv(double=dbl), G)
        rows = []
        for t in np.arange(0, L, 1 / 30):
            H, P, fl, dip = fr(t)
            r = []
            for S in 'LR':
                h = H[S]
                r += list(h.pos) + list(h.fingers) + list(h.palmar) + list(h.hint) + [x for d in sorted(h.curls) for x in h.curls[d]] + [h.thumb_y]
            c = P.get('cigarette')
            if c is not None and c[0] == 'pose':
                r += list(c[1]) + list(c[2])
            elif c is not None:
                r += list(c[2][0]) + list(c[2][1])
            rows.append(np.array(r, float))
        n = min(len(x) for x in rows)
        out[f'{G}_{int(dbl)}'] = np.array([x[:n] for x in rows])
        out[f'{G}_{int(dbl)}_L'] = np.array([L])
st.using('v')
np.savez(os.path.join(os.path.dirname(os.path.abspath('lab.py')), OUTNAME), **out)
print({k: v.shape for k, v in out.items()})
