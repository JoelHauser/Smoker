import golden, time
D_ = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/'
src = open(D_ + 'motion.py', encoding='utf-8').read()
exec(src[:src.index("for G in globals()")])
scene0.chans = chans['smoker_start']


def cig_of(P, H):
    sp = P['cigarette']
    return (sp[1], sp[2]) if sp[0] == 'pose' else choreo.attach(rig, rig.to_root(H[sp[1]].pos), choreo.palm_rotation(rig, H[sp[1]].fingers, H[sp[1]].palmar), *sp[2])


def seams(fr, label, L):
    """The cigarette's and the hands' biggest frame-to-frame steps (what a jump would show as)."""
    prev, worst = None, {'cig filter mm': (0, 0), 'cig turn deg': (0, 0), 'R mm': (0, 0), 'L mm': (0, 0), 'R turn deg': (0, 0)}
    for t in np.arange(0.5, K.STOWED + 2.0, 1 / 30):
        H, P, _, _ = fr(t)
        p, q = cig_of(P, H)
        cur = dict(f=choreo.cig_point(p, q, (0, 0, 0)), q=np.asarray(q), R=H['R'], L=H['L'])
        if prev:
            v = {'cig filter mm': np.linalg.norm(cur['f'] - prev['f']) * 1000,
                 'cig turn deg': math.degrees(2 * math.acos(min(1, abs(float(cur['q'] @ prev['q']))))),
                 'R mm': np.linalg.norm(cur['R'].pos - prev['R'].pos) * 1000, 'L mm': np.linalg.norm(cur['L'].pos - prev['L'].pos) * 1000,
                 'R turn deg': sc._angle(prev['R'], cur['R'])}
            for k, x in v.items():
                if x > worst[k][0]:
                    worst[k] = (round(float(x), 1), round(float(t), 2))
        prev = cur
    print('seams', label, worst)


for G in ('v', 'pinch', 'cupped'):
    style.using(G)
    name = 'smoker_start' + ('' if G == 'v' else '_' + G)
    base = style.rolled(style.start('shield'), G)
    L, fr, _, _, _ = clip = pk.build(base, name)
    seams(fr, G, L)
    # the cigarette when the pack's hand lets go, against where the light-up has it in the lips
    a = cig_of(*(lambda x: (x[1], x[0]))(fr(K.T_LET + .01)))
    b = cig_of(*(lambda x: (x[1], x[0]))(fr(K.T_LET + .03)))
    print('  lips hand-over', G, 'filter mm', round(float(np.linalg.norm(choreo.cig_point(*a, (0, 0, 0)) - choreo.cig_point(*b, (0, 0, 0)))) * 1000, 2), 'tip mm',
          round(float(np.linalg.norm(choreo.cig_point(*a, (0, 0, .0825)) - choreo.cig_point(*b, (0, 0, .0825)))) * 1000, 2), 'turn deg (roll included)',
          round(math.degrees(2 * math.acos(min(1, abs(float(np.asarray(a[1]) @ np.asarray(b[1])))))), 2))
    w = [(round(float(t), 2), [int(x) for x in style.wrist('R', fr(t)[0]['R'])]) for t in np.arange(.5, K.STOWED + 1.2, 1 / 30)]
    print('  past comfort', [x for x in w if abs(x[1][0]) > 75 or abs(x[1][1]) > 40 or abs(x[1][2]) > 100])
    values, _, _ = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
    tl = K.PackStart.timelines[name]
    # clip seconds run 1.38x faster in game at pace 0.9's measured speed: a frame every 2/30 clip s shown for 48 ms
    ims = [draw(t, values, fr, tl, G) for t in np.arange(.2, 7.4, 2 / 30)]
    ims = [im.resize((774, 324)).convert('P', palette=1, colors=96) for im in ims]
    ims[0].save(D_ + f'pack_{G}_final2.gif', save_all=True, append_images=ims[1:], duration=50, loop=0)
    if G in ('v', 'cupped'):
        gold_ = golden.Golden(style)
        gname = name + '_goldencig'
        try:
            gc = golden.golden_clip(style, gold_, base, None, name)
            GL, gfr, gev, _, _ = pk.build(gc, gname, golden=True)
            seams(gfr, 'golden ' + G, GL)
            print('  golden length', round(GL, 2), 'reveal starts', round(K.STOWED + golden.GOLD_AT, 2), 'pack gone', K.STOWED)
        except Exception:
            traceback.print_exc(file=sys.stdout)
style.using('v')
