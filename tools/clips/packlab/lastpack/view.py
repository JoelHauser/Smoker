BASES = globals().get('BASES', {})
"""The last cigarette's start (pack.py start="last"): a GIF from the take to the light-up and a sheet of key moments, the pack drawn
crushed as the client crushes it (packcrush), for GRIPS_ (default V). Run in the pack lab (lab2.py's names)."""
import os
import numpy as np, pack as K, build, preview, packcrush, grasp
from PIL import Image
GRIPS_ = globals().get('GRIPS_', ('v',))
GOLD_ = globals().get('GOLD_', False)
pk = K.PackStart(style)
dst = os.path.join(REPO, 'docs', 'previews', '2026-12-03-lastpack')
os.makedirs(dst, exist_ok=True)
pack_dir = os.path.join(REPO, '.work', 'reach', 'art')
BOX = (K.X0, K.X1, K.Y0, K.Y1, K.Z0, K.Z1)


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


def pack_items(pp, Q, a, c):
    out = []
    for n, red in (('pack_body', (.75, .12, .1)), ('pack_lid', (.9, .4, .32))):
        v, t = OBJ[n]
        if n == 'pack_lid':
            v = v @ K.lid_turn(a).T + K.HINGE
        tri = v[t[:, :3]]
        col = np.array([red if k == 0 else (.80, .78, .72) for k in t[:, 3]])
        for _ in range(4):
            m = (tri + np.roll(tri, -1, axis=1)) / 2
            tri = np.concatenate([np.stack([tri[:, 0], m[:, 0], m[:, 2]], 1), np.stack([m[:, 0], tri[:, 1], m[:, 1]], 1),
                                  np.stack([m[:, 2], m[:, 1], tri[:, 2]], 1), m])
            col = np.tile(col, (4, 1))
        flat = packcrush.crushed(tri.reshape(-1, 3), c, BOX, K.CRUSH_SEED)
        out.append((flat @ Q.T + pp[0], np.arange(len(tri) * 3).reshape(-1, 3), col))
    return out


for G in GRIPS_:
    style.using(G)
    base = BASES.setdefault(G, None) or BASES.__setitem__(G, style.rolled(style.start('shield'), G)) or BASES[G]
    n = 'smoker_start' + ('' if G == 'v' else '_' + G) + ('_goldencig' if GOLD_ else '') + K.LAST_SUFFIX
    src = base
    if GOLD_:
        import golden
        src = golden.golden_clip(style, golden.Golden(style), base, n, n)
    clip = pk.build(src, n, golden=GOLD_, start='last')
    L, fr, ev = clip[0], clip[1], clip[2]
    values, _, _ = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
    tl = K.PackStart.timelines[n]
    scene0.chans = chans['smoker_start']
    print(n, 'length', round(L, 2), 'events', [(round(e[0], 2), e[1], e[3]) for e in ev if 'Pack' in e[1]])
    print('launch', pk.report.get('toss launch', {}).get(n))

    def shot(t, size=640):
        pose, verts, props = scene0.evaluate(values[int(round(t * build.RATE))])
        flags = fr(t)[2]
        it = scene0.items(verts, props, show=['cigarette'] + (['lighter'] if flags.get('lighter') else []) + (['flame'] if flags.get('flame') else []))
        if tl.at('Pack', 'vis', t) > .5:
            pp = pk.pack_pose(fr(t)[0]['L'])
            it += pack_items(pp, preview.q2m(pp[1]), tl.at('PackLid', 'rx', t), tl.at('Pack', 'crush', t))
        cp, ax_ = preview.camera(pose, 0, rig.rest)
        im = preview.render(it, cp, ax_, label=f'{n} {t:.2f}')
        return im.resize((size, int(size * im.size[1] / im.size[0])))
    ims = [shot(t).convert('P', palette=Image.ADAPTIVE, colors=128) for t in np.arange(K.M_LET - 0.2, K.X_GONE + 0.9, 1 / 15)]
    ims[0].save(os.path.join(dst, f'last_{G}{"_gold" if GOLD_ else ""}.gif'), save_all=True, append_images=ims[1:], duration=50, loop=0)
    keys = [K.M_OFF, K.X_LOOKED, K.X_PRESS0, (K.X_PRESS0 + K.X_PRESSED) / 2, K.X_PRESSED, K.X_WIND, K.X_REL, K.X_GONE]
    shots = [shot(t, 900) for t in keys]
    W, H = shots[0].size
    sheet = Image.new('RGB', (W * 2, H * 4))
    for i, im in enumerate(shots):
        sheet.paste(im, ((i % 2) * W, (i // 2) * H))
    sheet.save(os.path.join(dst, f'last_{G}{"_gold" if GOLD_ else ""}_keys.png'))
    # how the hands do: wrists, the two hands apart, the right palm on the crushed bottom
    for t in keys:
        h = fr(t)[0]
        print(f'{t:.2f} L wrist bend {style.wrist_bend("L", h["L"]):.0f} R {style.wrist_bend("R", h["R"]):.0f} hands overlap {style.hands_overlap(h["L"], h["R"])}')
print('ok')

# the left fingers against the crushed pack through the crumple, every glove (negative: into it, mm), and the right palm on its bottom
exec(open(os.path.join(REPO, 'tools', 'clips', 'packlab', 'lastpack', 'parts.py')).read())
for G in GRIPS_:
    for t in np.linspace(K.X_PRESS0, K.X_WIND, 6):
        h = fr(t)[0]
        pp_ = pk.pack_pose(h['L'])
        parts_ = crushed_part(pp_, tl.at('Pack', 'crush', t))
        V = style.probe.verts({'L': h['L'], 'R': h['R']})
        row = {d: round(style.probe.worst(V, 'L', d, parts_) * 1000, 1) for d in (1, 2, 3, 4, 5)}
        row['palm'] = round(min(grasp.Probe.signed(V_[style.probe.mask(k, 'L', 'palm')], parts_[0]) for k, V_ in enumerate(V) if k != style.probe.ref) * 1000, 1)
        row['R'] = round(min(grasp.Probe.signed(V_[style.probe.mask(k, 'R')], parts_[0]) for k, V_ in enumerate(V) if k != style.probe.ref) * 1000, 1)
        print(f'{t:.2f} crush {tl.at("Pack", "crush", t):.2f} worst glove mm {row}')
