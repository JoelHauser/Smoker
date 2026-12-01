"""From the shipped bundle: right palm against the contact pose of the light-up's own grip, cigarette stability, eye distance."""
import sys, os
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
sys.path.insert(0, os.path.join(R, "tools", "clips"))
import numpy as np, UnityPy, choreo, cliplib, rigfk
SPT = "C:/HUH"
rest, parent = rigfk.load_rig(SPT)
paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
T = {}
for o in UnityPy.load(sys.argv[1]).objects:
    if o.type.name == "AnimationClip":
        t = o.read_typetree(); T[t["m_Name"]] = t
st = T["smoker_smoke_1"]
rig = choreo.Rig(rest, parent, rigfk.Pose(rest, parent, cliplib.channels(st, paths), cliplib.decode(st)[1].copy()), 0)
pl = rig.find("Base HumanRPalm")
fing = [p for p in paths.values() if "HumanR" in p and ("Digit" in p or "Finger" in p)]
cg = [p for p in paths.values() if p.endswith("SmokerCigarette")]
print("cig path", cg[:2], "fingers", len(fing))
for n in ("smoker_start", "smoker_start_pinch", "smoker_start_cupped", "smoker_start_pull", "smoker_start_pinch_pull", "smoker_start_cupped_pull"):
    ch, v = cliplib.channels(T[n], paths), cliplib.decode(T[n])[1]
    pose = rigfk.Pose(rest, parent, ch, v)
    print("==", n, "len", round((len(v) - 1) / 30, 2), "events", [(round(e["time"], 2), e["functionName"]) for e in T[n]["m_Events"] if e["functionName"] != "SmokerTimeline"])
    prev = None
    for f in range(162, 222, 3):
        w = pose.world(f, pl); p = rig.to_cam(w[0])
        c = pose.world(f, choreo.CIG_CARRIER); cp = rig.to_cam(c[0])
        d = np.linalg.norm([rig.to_cam(pose.world(f, x)[0]) for x in fing], axis=1).min() if fing else -1
        turn = 0 if prev is None else 2 * np.degrees(np.arccos(min(1, abs(float(w[1] @ prev))))) * 10
        prev = w[1]
        print(f"  {f/30:.2f} palm {np.round(p*100,1)} turn {turn:4.0f} deg/s  nearest finger joint to eye {d*100:4.1f}  cig {np.round(cp*100,2)} palm-cig {np.linalg.norm(p-cp)*100:4.1f}")
