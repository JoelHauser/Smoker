D_ = r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/'


def JH(h):
    return dict(pos=list(map(float, h.pos)), fingers=list(map(float, h.fingers)), palmar=list(map(float, h.palmar)), hint=list(map(float, h.hint)),
                curls={str(k): [float(x) for x in v] for k, v in h.curls.items()}, spreads={str(k): float(v) for k, v in h.spreads.items()}, ty=float(h.thumb_y))


d = json.load(open(D_ + '../../tools/clips/pack_poses.json'))
d['clap'] = dict(L=JH(LEAN[50][0]), R=JH(LEAN[50][2][0][1]))
json.dump(d, open(D_ + '../../tools/clips/pack_poses.json', 'w'), indent=0)
TAG = 'lean'
