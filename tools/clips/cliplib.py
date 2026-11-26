"""Read and write the baked Mecanim clips in smoker.bundle (Unity 2022.3.43f1).

A generic (non-humanoid) clip stores its curves in m_MuscleClip.m_Clip: streamed curves first,
then dense, then constant. Curve index order follows m_ClipBindingConstant.genericBindings, each
binding taking 3 (position, scale, euler) or 4 (rotation quaternion) or 1 (float/active) curves.

Streamed layout as Unity writes it (checked against the shipped clips):
  frame -FLT_MAX : every curve, coeffs (0, 0, 0, v0)
  frame t_k      : every curve, cubic for [t_k, t_k+1): v = ((a*dt + b)*dt + c)*dt + d
  frame stop     : every curve, (0, 0, 0, v_end)
  frame +inf     : no keys

The writer re-encodes EVERY curve as streamed (no dense, no constant), so binding order and curve
indices never change: a constant bone can be animated without re-indexing anything.
"""
import struct
import zlib

import numpy as np

NEG = struct.unpack("<I", struct.pack("<f", -3.4028234663852886e38))[0]
POS_INF = struct.unpack("<I", struct.pack("<f", float("inf")))[0]
NCOMP = {1: 3, 2: 4, 3: 3, 4: 3}


def components(binding):
    return NCOMP.get(binding["attribute"], 1) if binding["typeID"] == 4 else 1


def _clip_data(tree):
    mc = tree["m_MuscleClip"]["m_Clip"]
    return mc["data"] if "data" in mc else mc


def decode(tree):
    """Return (times, values[frames, curves]) sampled at the clip's own sample times."""
    mc = tree["m_MuscleClip"]
    clip = _clip_data(tree)
    sc, dc, cc = clip["m_StreamedClip"], clip["m_DenseClip"], clip["m_ConstantClip"]
    rate = tree["m_SampleRate"]
    stop = mc["m_StopTime"]
    n = int(round(stop * rate)) + 1
    times = np.arange(n) / rate
    S, D = sc["curveCount"], dc["m_CurveCount"]
    total = S + D + len(cc["data"])
    out = np.zeros((n, total))

    raw = np.array(sc["data"], dtype=np.uint32)
    fl = raw.view(np.float32)
    segs = [[] for _ in range(S)]
    i = 0
    while i < len(raw):
        t, k = float(fl[i]), int(raw[i + 1])
        i += 2
        for _ in range(k):
            segs[int(raw[i])].append((t, fl[i + 1:i + 5].astype(float)))
            i += 5
    for j, s in enumerate(segs):
        starts = np.array([x[0] for x in s])
        for f, t in enumerate(times):
            lo = s[max(0, np.searchsorted(starts, t + 1e-6, side="right") - 1)]
            dt = t - lo[0] if lo[0] > -1e30 else 0.0
            a, b, c, d = lo[1]
            out[f, j] = ((a * dt + b) * dt + c) * dt + d
    if D:
        dense = np.array(dc["m_SampleArray"], dtype=float).reshape(-1, D)
        for f, t in enumerate(times):
            g = min(int(round((t - dc["m_BeginTime"]) * dc["m_SampleRate"])), len(dense) - 1)
            out[f, S:S + D] = dense[g]
    out[:, S + D:] = np.array(cc["data"], dtype=float)
    return times, out


def channels(tree, rig_paths):
    """[(path, attribute, [curve indices])] in binding order. attribute 'active' for GameObject curves."""
    result, ci = [], 0
    for b in tree["m_ClipBindingConstant"]["genericBindings"]:
        n = components(b)
        name = rig_paths.get(b["path"], f"?{b['path']}")
        attr = b["attribute"] if b["typeID"] == 4 else "active"
        result.append((name, attr, list(range(ci, ci + n))))
        ci += n
    return result


def _slopes(v, h):
    m = np.zeros_like(v)
    m[1:-1] = (v[2:] - v[:-2]) / (2 * h)
    m[0] = (v[1] - v[0]) / h
    m[-1] = (v[-1] - v[-2]) / h
    # no overshoot: flat tangent at local extrema (keeps fingers from wobbling past a pose)
    flat = np.zeros(len(v), bool)
    flat[1:-1] = (v[1:-1] - v[:-2]) * (v[2:] - v[1:-1]) <= 0
    m[flat] = 0
    return m


def encode(tree, values, stop=None, events=None, stepped=()):
    """Write values[frames, curves] (sampled at the clip's rate from t=0) back as all-streamed curves.

    Curves in `stepped` (GameObject active flags) hold each sample until the next one, so an
    on/off switch happens exactly at a frame instead of passing through 0.5 on a cubic.
    """
    mc = tree["m_MuscleClip"]
    clip = _clip_data(tree)
    rate = tree["m_SampleRate"]
    h = 1.0 / rate
    n, total = values.shape
    stop = (n - 1) * h if stop is None else stop
    f32 = lambda x: struct.unpack("<I", struct.pack("<f", float(x)))[0]

    m = np.stack([_slopes(values[:, j], h) for j in range(total)], axis=1)
    step = np.zeros(total, bool)
    step[list(stepped)] = True
    words = [NEG, total]
    for j in range(total):
        words += [j, 0, 0, 0, f32(values[0, j])]
    for k in range(n - 1):
        words += [f32(k * h), total]
        v0, v1, m0, m1 = values[k], values[k + 1], m[k], m[k + 1]
        dv = (v1 - v0) / h
        b = (3 * dv - 2 * m0 - m1) / h
        a = (m0 + m1 - 2 * dv) / (h * h)
        a, b, m0 = np.where(step, 0, a), np.where(step, 0, b), np.where(step, 0, m0)
        for j in range(total):
            words += [j, f32(a[j]), f32(b[j]), f32(m0[j]), f32(v0[j])]
    words += [f32(stop), total]
    for j in range(total):
        words += [j, 0, 0, 0, f32(values[-1, j])]
    words += [POS_INF, 0]

    old_words = len(clip["m_StreamedClip"]["data"]) + len(clip["m_DenseClip"]["m_SampleArray"]) + len(clip["m_ConstantClip"]["data"])
    clip["m_StreamedClip"]["data"] = words
    clip["m_StreamedClip"]["curveCount"] = total
    clip["m_DenseClip"]["m_CurveCount"] = 0
    clip["m_DenseClip"]["m_SampleArray"] = []
    clip["m_DenseClip"]["m_FrameCount"] = 0
    clip["m_ConstantClip"]["data"] = []
    tree["m_MuscleClipSize"] += 4 * (len(words) - old_words)
    mc["m_StopTime"] = stop
    mc["m_ValueArrayDelta"] = [{"m_Start": float(values[0, j]), "m_Stop": float(values[-1, j])} for j in range(total)]
    if events is not None:
        tree["m_Events"] = events
    return tree


def rig_paths(rig_json):
    """CRC32(path) -> path for the first .generated tree of the hands prefab (see dump_rig.py)."""
    paths = {}
    for depth, name, path, *_ in rig_json:
        if path is not None:
            paths.setdefault(zlib.crc32(path.encode()), path)
    return paths
