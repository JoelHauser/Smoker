import json
b, pv = keys['lid'][54], (54,)
for a in (70, 85):
    r = contact(a, b, pv, ((2, -.002), (3, .014)), True)
    keys['lid'][a] = r
    b, pv = r, (a,)
    print('lid', a, r['pads'], real(r, {'lid': lidp(a), 'body': body}))


def J(r):
    return dict(pos=[round(float(x), 6) for x in r['pos']], R=[[round(float(x), 7) for x in q] for q in r['R']],
                curls={str(d): [round(float(x), 3) for x in c] for d, c in r['curls'].items()},
                spreads={str(k): round(float(v), 3) for k, v in r['spreads'].items()}, ty=round(float(r['ty']), 3))


json.dump(dict(hold=J(HOLD), left=dict(pos=list(map(float, LH.pos)), fingers=list(map(float, LH.fingers)), palmar=list(map(float, LH.palmar)),
                                       hint=list(map(float, LH.hint))),
               lid={str(a): J(r) for a, r in keys['lid'].items()}, pinch=J(keys['pinch']),
               slide={g: [J(r) for r in v['seq']] for g, v in keys['slide'].items()}),
          open(r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/tools/clips/pack_poses.json', 'w'), indent=0)
print('saved')
