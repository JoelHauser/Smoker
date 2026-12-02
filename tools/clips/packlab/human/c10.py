"""The discards (style.flick 0 toss, 1 drop, 2 side) and the lower, measured like c4.py: per move of the right hand, its length, where
its peak speed falls, and when place, turn and fingers start and stop (lock-step shows as all three at 0.0)."""
import numpy as np, style_classic as sc
style.using('v')


def moves(name, fr, L):
    dt = 1 / 60
    ts = np.arange(0, L, dt)
    H = [fr(t)[0]['R'] for t in ts]
    pos = np.array([h.pos for h in H])
    v = np.linalg.norm(np.diff(pos, axis=0), axis=1) / dt
    w = np.array([sc._angle(a, b) for a, b in zip(H, H[1:])]) / dt
    c = np.array([sum(abs(np.subtract(a.curls[d], b.curls[d])).sum() for d in a.curls) for a, b in zip(H, H[1:])]) / dt
    print(f'== {name} {L:.2f} s')
    on, s = v > 0.02, None
    for i in range(len(on) + 1):
        o = on[i] if i < len(on) else False
        if o and s is None:
            s = i
        if not o and s is not None:
            e = i
            if (e - s) * dt >= 0.1:
                pk = s + int(np.argmax(v[s:e]))
                def onoff(x, lim):
                    m = np.nonzero(x[max(0, s - 6):e + 6] > lim)[0]
                    return (round((m[0] - min(6, s)) * dt, 2), round((m[-1] - min(6, s)) * dt, 2)) if len(m) else None
                print(f'   move {ts[s]:5.2f}-{ts[e]:5.2f} ({(e - s) * dt:.2f}s) peak {v[pk] * 100:5.1f} cm/s at {(pk - s) / (e - s):.2f}'
                      f'  place {onoff(v, .02)} turn {onoff(w, 3)} fingers {onoff(c, 5)}')
            s = None


for k in range(3):
    L, fr, ev, _, _ = style.flick(k)
    moves(f'discard {style.DISCARDS[k]}', fr, L)
L, fr, ev, _, _ = style.lower()
moves('lower', fr, L)
