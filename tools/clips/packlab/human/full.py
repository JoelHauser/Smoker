BASES=globals().get('BASES',{})
"""The whole start of every grip and both pack starts, the pack drawn, at about the game's speed (1/15 s of clip per 50 ms = 1.33x)."""
import os
import numpy as np, pack as K, build, preview, choreo, style_classic as sc
from PIL import Image
pk = K.PackStart(style)
dst = os.path.join(REPO, 'docs', 'previews', '2026-12-01-ingame-fixes')
os.makedirs(dst, exist_ok=True)
pack_dir = os.path.join(REPO, '.work', 'art_flap2')


def read_obj(n):
    V, T, sub = [], [], -1
    for l in open(os.path.join(pack_dir, n + '.obj')):
        w = l.split()
        if w and w[0] == 'v':
            V.append([float(x) for x in w[1:4]])
        elif w and w[0] == 'g':
            sub += 1
        elif w and w[0] == 'f':
            T.append([int(x.split('/')[0]) - 1 for x in w[1:4]] + [max(sub, 0)])
    return np.array(V), np.array(T)


OBJ = {n: read_obj(n) for n in ('pack_body', 'pack_lid')}


def pack_items(pp, Q, a):
    out = []
    for n, red in (('pack_body', (.75, .12, .1)), ('pack_lid', (.9, .4, .32))):
        v, t = OBJ[n]
        if n == 'pack_lid':
            v = v @ K.lid_turn(a).T + K.HINGE
        tri = v[t[:, :3]]
        col = np.array([red if k == 0 else (.80, .78, .72) for k in t[:, 3]])
        for _ in range(3):
            m = (tri + np.roll(tri, -1, axis=1)) / 2
            tri = np.concatenate([np.stack([tri[:, 0], m[:, 0], m[:, 2]], 1), np.stack([m[:, 0], tri[:, 1], m[:, 1]], 1),
                                  np.stack([m[:, 2], m[:, 1], tri[:, 2]], 1), m])
            col = np.tile(col, (4, 1))
        out.append((tri.reshape(-1, 3) @ Q.T + pp[0], np.arange(len(tri) * 3).reshape(-1, 3), col))
    if a > 3:
        th = np.linspace(0, 2 * np.pi, 10, endpoint=False)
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
                for k in range(10):
                    k2 = (k + 1) % 10
                    tr += [(m * 10 + k, m * 10 + k2, m * 10 + 10 + k), (m * 10 + k2, m * 10 + 10 + k2, m * 10 + 10 + k)]
                    cl += [(.84, .55, .24) if m < 3 else (.93, .92, .9)] * 2
            tr += [(len(v) - 1, (k + 1) % 10, k) for k in range(10)]
            cl += [(.95, .93, .88)] * 10
            out.append((v @ Q.T + pp[0], np.array(tr), np.array(cl)))
    return out


for G in globals().get('GRIPS_', ('v', 'pinch', 'cupped')):
    style.using(G)
    base = BASES.setdefault(G, None) or BASES.__setitem__(G, style.rolled(style.start('shield'), G)) or BASES[G]
    for st in ('mouth', 'draw'):
        n = 'smoker_start' + ('' if G == 'v' else '_' + G) + ('_pull' if st == 'draw' else '')
        clip = pk.build(base, n, start=st)
        L, fr = clip[0], clip[1]
        values, _, _ = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
        tl = K.PackStart.timelines[n]
        scene0.chans = chans['smoker_start']
        tag = 'pull' if st == 'draw' else 'mouth'
        ims = []
        for t in np.arange(0.2, L - .05, 1 / 15):
            pose, verts, props = scene0.evaluate(values[int(round(t * build.RATE))])
            flags = fr(t)[2]
            it = scene0.items(verts, props, show=['cigarette'] + (['lighter'] if flags.get('lighter') else []) + (['flame'] if flags.get('flame') else []))
            if tl.at('Pack', 'vis', t) > .5:
                pp = pk.pack_pose(fr(t)[0]['L'])
                it += pack_items(pp, preview.q2m(pp[1]), tl.at('PackLid', 'rx', t))
            cp, ax_ = preview.camera(pose, 0, rig.rest)
            im = preview.render(it, cp, ax_, label=f'{G} {tag} {t:.2f}')
            ims.append(im.resize((640, int(640 * im.size[1] / im.size[0]))).convert('P', palette=Image.ADAPTIVE, colors=128))
        ims[0].save(os.path.join(dst, f'full_{tag}_{G}.gif'), save_all=True, append_images=ims[1:], duration=50, loop=0)
        open(os.path.join(HERE, 'progress.txt'), 'a').write(n + f' {len(ims)} frames\n')
print('ok')
