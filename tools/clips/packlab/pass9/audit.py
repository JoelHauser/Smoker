"""Continuity audit from a built bundle: every light-up, both palms, camera frame, 30 fps clip time."""
import sys
import numpy as np
import UnityPy
sys.path.insert(0, "H:/SPTMods/Smoker/tools/clips")
import choreo, cliplib, pack as K, rigfk  # noqa
SPT, B = "H:/SPT4.1.X", sys.argv[1]
rest, parent = rigfk.load_rig(SPT)
paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
T = {}
for o in UnityPy.load(B).objects:
    if o.type.name == "AnimationClip":
        t = o.read_typetree()
        T[t["m_Name"]] = t
st = T["smoker_smoke_1"]
rig = choreo.Rig(rest, parent, rigfk.Pose(rest, parent, cliplib.channels(st, paths), cliplib.decode(st)[1].copy()), 0)
palm = {s: rig.find(f"Base Human{s}Palm") for s in "LR"}


def run(n):
    t = T[n]
    ch, v = cliplib.channels(t, paths), cliplib.decode(t)[1]
    pose = rigfk.Pose(rest, parent, ch, v)
    P = {s: np.array([rig.to_cam(pose.world(f, palm[s])[0]) for f in range(len(v))]) for s in "LR"}
    Q = {s: np.array([pose.world(f, palm[s])[1] for f in range(len(v))]) for s in "LR"}
    return t, P, Q


def spans(ix, gap=1):
    out = []
    for i in ix:
        if out and i - out[-1][1] <= gap:
            out[-1][1] = i
        else:
            out.append([i, i])
    return [(round(a / 30, 2), round(b / 30, 2)) for a, b in out]


def vis(p):
    z = np.maximum(p[:, 2], 0.03)
    return (p[:, 2] > 0.03) & (np.abs(p[:, 0] / z) < 1.45) & (p[:, 1] / z > -0.82) & (p[:, 1] / z < 0.8)


for n in (sys.argv[2].split(",") if len(sys.argv) > 2 else sorted(x for x in T if x.startswith("smoker_start") and "match" not in x and "hunt" not in x)):
    t, P, Q = run(n)
    print("==", n, round((len(P["L"]) - 1) / 30, 2))
    sp = {}
    for s in "LR":
        p, q = P[s], Q[s]
        V = np.diff(p, axis=0) * 30
        sp[s] = np.linalg.norm(V, axis=1)
        turn = 2 * np.degrees(np.arccos(np.clip(np.abs((q[1:] * q[:-1]).sum(1)), 0, 1))) * 30
        A = np.linalg.norm(np.diff(V, axis=0), axis=1) * 100
        see = vis(p)
        still = [i for i in range(len(sp[s])) if sp[s][i] < 0.012 and turn[i] < 4 and see[i]]
        drift = [i for i in range(len(sp[s])) if 0.012 <= sp[s][i] < 0.09 and turn[i] < 40 and see[i]]
        jerk = [(round((i + 1) / 30, 2), int(A[i])) for i in np.argsort(-A)[:6] if see[i + 1]]
        tt = [(round(i / 30, 2), int(turn[i])) for i in np.argsort(-turn)[:3] if see[i]]
        print(f"  {s}: peak {sp[s].max() * 100:.0f} cm/s; jumps {jerk}; turns {tt}")
        print(f"     still {[x for x in spans(still) if x[1] - x[0] >= 0.25]}  slow {[x for x in spans(drift) if x[1] - x[0] >= 0.3]}")
    both = [i for i in range(len(sp["L"])) if min(sp["L"][i], sp["R"][i]) > 0.15 and vis(P["L"])[i] and vis(P["R"])[i]]
    print("  both moving", [x for x in spans(both) if x[1] - x[0] >= 0.1])
