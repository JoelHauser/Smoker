import sys, numpy as np
a, b = np.load(sys.argv[1]), np.load(sys.argv[2])
for k in sorted(a.files):
    if k.endswith('_L'):
        print(k, 'length', a[k][0], b[k][0]); continue
    x, y = a[k], b[k]
    if x.shape != y.shape:
        print(k, 'SHAPE', x.shape, y.shape); continue
    d = np.abs(x - y)
    pos = np.concatenate([d[:, 0:3], d[:, 9:12]], 1).max() * 1000
    print(k, 'frames', len(x), 'max abs diff', float(d.max()), 'hand pos mm', round(float(pos), 4))
