"""Prop-part timelines carried by the light-up clips (the SmokerTimeline event), evaluated the same way here (for
previews) and in game (ToolTimeline.cs): moving parts of the ignition tools (the Zibbo's lid, the SurvL's cap, the
matchbox tray) and the match (shown, lit, spent, dropped), plus the match's grip in the right palm's frame.

Spec: sections joined by '|':
  grip=px,py,pz,qx,qy,qz,qw          the match in the right palm's (IK marker's) frame, Unity coordinates
  Part.channel=t:v,t:v,...            tx ty tz (m), rx ry rz (deg): smoothstep between keys, held outside them
  Part.vis=t:v,... / Match.lit=...    0/1 steps: the value of the last key at or before t
  Match.spent=t:v,...                 0..1 (char), smoothstep
  grip2=px,py,pz,qx,qy,qz,qw,zp,sign the match's pick grip (drawn out by its head end, pinched zp m up from its tail)
  Match.regrip=t:v,...                0 the pick grip .. 1 the grip: the match pivots between the thumb and index pads
                                      (about the pinch line, `sign`: which way round), smoothstep
  Wheel.ry, Slot.vis                  the Zibbo's wheel turning under the thumb; the card's match still in its blister
  Slot.tx/ty/rz, Flap.rx              the card's match levered out of the back (turned about +z, then moved: Unity's
                                      localRotation then localPosition) and the torn seal over it, about its hinge
  Match.drop=t                        the moment the fingers let the match fall
  pgrip=px,py,pz,qx,qy,qz,qw          the pack (pack.py, PackModel.cs) in the LEFT IK marker's frame
  Pack.vis, Cig.out                   0/1 steps: the pack shown; the cigarette has left it (a cancel before puts it back)
  PackLid.rx                          the pack's lid about its hinge (deg, positive opens), smoothstep
"""

import math

import numpy as np

STEP = ("vis", "lit", "out")


def smooth(u):
    u = min(max(u, 0.0), 1.0)
    return u * u * (3 - 2 * u)


class Timeline:
    def __init__(self):
        self.channels = {}          # (part, channel) -> [(t, v)]
        self.grip = None
        self.grip2 = None             # (pos, quat, zp, sign): the pick grip
        self.drop = None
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
        if self.grip is not None:
            p, q = self.grip
            parts.append("grip=" + ",".join(f"{x:.6f}" for x in list(p) + list(q)))
        for (part, ch), ks in sorted(self.channels.items()):
            parts.append(f"{part}.{ch}=" + ",".join(f"{t:.3f}:{v:.4f}" for t, v in sorted(ks)))
        if self.grip2 is not None:
            p, q, zp, sign = self.grip2
            parts.append("grip2=" + ",".join(f"{x:.6f}" for x in list(p) + list(q) + [zp, sign]))
        if self.drop is not None:
            parts.append(f"Match.drop={self.drop:.3f}")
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
        if name in ("grip", "pgrip"):
            v = [float(x) for x in body.split(",")]
            setattr(tl, name, (np.array(v[:3]), np.array(v[3:7])))
        elif name == "grip2":
            v = [float(x) for x in body.split(",")]
            tl.grip2 = (np.array(v[:3]), np.array(v[3:7]), v[7], v[8])
        elif name == "Match.drop":
            tl.drop = float(body)
        else:
            part, ch = name.split(".", 1)
            for kv in body.split(","):
                t, v = kv.split(":")
                tl.key(part, ch, float(t), float(v))
    return tl


def _qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz])


def _qrot(q, v):
    u = np.asarray(q[:3], float)
    w = q[3]
    v = np.asarray(v, float)
    return v + 2 * np.cross(u, np.cross(u, v) + w * v)


def _slerp(a, b, u):
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = float(np.dot(a, b))
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        q = a + (b - a) * u
        return q / np.linalg.norm(q)
    th = math.acos(d)
    return (math.sin((1 - u) * th) * a + math.sin(u * th) * b) / math.sin(th)


def match_offset(tl, t):
    """The match in the right IK marker's frame at clip time t (ToolTimeline.MatchOffset): the grip, or between the
    pick grip and the grip, pivoting about the pinch line (the grip's y) through a quarter turn `sign` way round."""
    gp, gq = np.asarray(tl.grip[0], float), np.asarray(tl.grip[1], float)
    if tl.grip2 is None:
        return gp, gq
    u = tl.at("Match", "regrip", t, 1.0)
    p2, q2, zp, sign = tl.grip2
    pinch = gp + _qrot(gq, (0.0, 0.0, 0.010))
    half = np.array([0.0, math.sin(math.radians(45.0)) * sign, 0.0, math.cos(math.radians(45.0))])
    mid = _qmul(gq, np.array([half[0], -half[1], half[2], half[3]]))
    q = _slerp(q2, mid, u * 2) if u < 0.5 else _slerp(mid, gq, u * 2 - 1)
    z = zp + (0.010 - zp) * u
    return pinch - _qrot(q, (0.0, 0.0, z)), q
