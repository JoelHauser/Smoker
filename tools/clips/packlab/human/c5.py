"""The smoking clips before / after the human pass (INTENTS off / on at build AND evaluation): frame_check's measure (held cigarette,
floating, pressing, hands) over the whole clip on three gloves; and the V drags' lift timing."""
import numpy as np, style_classic as sc, build, frame_check as FC
ON, OFF = ('reach', 'leave', 'arm'), ()
idx = {(p, a): ix for p, a, ix in chans['smoker_smoke_1']}


def lib(G, mode):
    sc.INTENTS = mode
    style.using(G)
    L, fr, ev, a, b = style.smoke_library() if G == 'v' else style.grip_library(G)

    def frame(t):
        sc.INTENTS = mode
        return fr(t)
    vals, _, events = build.build_clip(rig, style, chans['smoker_smoke_1'], decoded['smoker_smoke_1'][1], (L, frame, ev, a, b), None)
    tree = {'m_Events': [{'time': e[0], 'functionName': e[1], 'data': e[2] if len(e) > 2 else '', 'intParameter': e[3] if len(e) > 3 else 0}
                         for e in events]}
    return vals, tree, frame, L


for G in globals().get('GRIPS_', ('v', 'pinch', 'cupped')):
    res = {}
    for tag, mode in (('before', OFF), ('after', ON)):
        vals, tree, frame, L = lib(G, mode)
        name = 'smoker_smoke_1' if G == 'v' else 'smoker_smoke_' + G
        for g in ('default', 'thickest', 'thinnest'):
            ck, tl, wins = FC.checker(SPT, ART, name, rig, tree, vals, chans['smoker_smoke_1'], FC.GLOVES[g])
            res[(tag, g)] = FC.measure(ck, tl, wins, name, vals, idx, range(0, len(vals), 2))
    print('==', G)
    for g in ('default', 'thickest', 'thinnest'):
        print('  ', g)
        for a, b in zip(res[('before', g)], res[('after', g)]):
            print('      ' + (a if a == b else f'{a}\n   -> {b}'))
sc.INTENTS = ON
style.using('v')
