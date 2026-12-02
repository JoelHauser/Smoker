"""frame_check's own measure on the pack-to-lighter join (4.5-7.5 s) of the V starts, built from the current pack.py (L_SHAPED: the left
fingers on the lighter early). Was: Lring3 4.8-5.2 mm in the lighter at 5.23-5.33 (frame_check 2026-12-01, bundle b1f69baa)."""
import numpy as np, pack as K, build, handset, frame_check as FC
pk = K.PackStart(style)
style.using('v')
B = globals().setdefault('BASES', {})
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
idx = {(p, a): ix for p, a, ix in chans['smoker_start']}
for st in ('mouth', 'draw'):
    n = 'smoker_start' + ('_pull' if st == 'draw' else '')
    clip = pk.build(B['v'], n, start=st)
    values, _, events = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
    tree = {'m_Events': [{'time': e[0], 'functionName': e[1], 'data': e[2] if len(e) > 2 else '', 'intParameter': e[3] if len(e) > 3 else 0} for e in events]}
    frames = range(int(4.5 * build.RATE), min(len(values), int(7.5 * build.RATE)))
    for g in ('default', 'thickest'):
        ck, tl, wins = FC.checker(SPT, ART, n, rig, tree, values, chans['smoker_start'], FC.GLOVES[g])
        print(n, g)
        for line in FC.measure(ck, tl, wins, n, values, idx, frames):
            print('   ', line)
