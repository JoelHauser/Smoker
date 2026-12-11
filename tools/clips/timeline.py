"""Prop-part timelines carried by the light-up clips (the SmokerTimeline event), evaluated the same way here (for
previews) and in game (ToolTimeline.cs): moving parts of the ignition tools (the Zibbo's lid, the SurvL's cap and
lever), the cigarette out of the pack and the pack in the left hand.

Spec: sections joined by '|':
  Part.channel=t:v,t:v,...            tx ty tz (m), rx ry rz (deg): smoothstep between keys, held outside them
  Part.vis=t:v,...                    0/1 steps: the value of the last key at or before t
  Wheel.ry, Lever.tx                  the Zibbo's wheel turning under the thumb; the SurvL's lever pressed in
  pgrip=px,py,pz,qx,qy,qz,qw          the pack (pack.py, PackModel.cs) in the LEFT IK marker's frame
  Pack.vis, Cig.out                   0/1 steps: the pack shown; the cigarette has left it (a cancel before puts it back)
  PackLid.rx                          the pack's lid about its hinge (deg, positive opens), smoothstep
"""

import numpy as np

STEP = ("vis", "lit", "out")


def smooth(u):
    u = min(max(u, 0.0), 1.0)
    return u * u * (3 - 2 * u)


class Timeline:
    def __init__(self):
        self.channels = {}          # (part, channel) -> [(t, v)]
        self.pgrip = None             # (pos, quat): the pack in the left IK marker's frame

    def key(self, part, channel, t, v):
        self.channels.setdefault((part, channel), []).append((float(t), float(v)))
        return self

    def keys(self, part, channel, pairs):
        for t, v in pairs:
            self.key(part, channel, t, v)
        return self

    def at(self, part, channel, t, default=0.0):
        ks = sorted(self.channels.get((part, channel), []))
        if not ks:
            return default
        if channel in STEP:
            v = default
            for kt, kv in ks:
                if kt <= t + 1e-9:
                    v = kv
            return v
        if t <= ks[0][0]:
            return ks[0][1]
        for (t0, v0), (t1, v1) in zip(ks, ks[1:]):
            if t <= t1:
                return v0 + (v1 - v0) * smooth((t - t0) / max(t1 - t0, 1e-6))
        return ks[-1][1]

    def spec(self):
        parts = []
        for (part, ch), ks in sorted(self.channels.items()):
            parts.append(f"{part}.{ch}=" + ",".join(f"{t:.3f}:{v:.4f}" for t, v in sorted(ks)))
        if self.pgrip is not None:
            p, q = self.pgrip
            parts.append("pgrip=" + ",".join(f"{x:.6f}" for x in list(p) + list(q)))
        return "|".join(parts)


def parse(spec):
    """A Timeline from its spec (the inverse of Timeline.spec)."""
    tl = Timeline()
    for section in (spec or "").split("|"):
        if "=" not in section:
            continue
        name, body = section.split("=", 1)
        if name == "pgrip":
            v = [float(x) for x in body.split(",")]
            tl.pgrip = (np.array(v[:3]), np.array(v[3:7]))
        else:
            part, ch = name.split(".", 1)
            for kv in body.split(","):
                t, v = kv.split(":")
                tl.key(part, ch, float(t), float(v))
    return tl

