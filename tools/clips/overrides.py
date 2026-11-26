"""Hand-edited channels (from the animimport authoring suite) applied on top of the clips author.py builds.

One file per clip, overrides/<clip>.npz:
  keys    channel keys "path|attr" (attr 1 position, 2 rotation, 3 scale, active)
  base    per channel: the hash of the generated samples the edit was made on (float32 bytes, sha1[:16])
  values  frames x (sum of the channels' curve counts), the channels side by side in `keys` order
  meta    JSON: where the edit came from (tool, project, clip hash, time)

A channel is only replaced while the generated channel still hashes to `base`: if a style change regenerated it,
author.py stops (the edit would otherwise vanish or land on motion it wasn't made for). Re-pull the clip in
animimport, redo or rebase the edit, push again; or move the file away to build without it.
"""
import hashlib
import json
import os

import numpy as np

DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "overrides")


def channel_hash(values):
    return hashlib.sha1(np.ascontiguousarray(np.asarray(values, np.float32)).tobytes()).hexdigest()[:16]


def path_for(clip, folder=DIR):
    return os.path.join(folder, f"{clip}.npz")


def load(clip, folder=DIR):
    p = path_for(clip, folder)
    if not os.path.exists(p):
        return None
    z = np.load(p, allow_pickle=False)
    return {"keys": [str(k) for k in z["keys"]], "base": [str(b) for b in z["base"]], "values": z["values"],
            "meta": json.loads(str(z["meta"]))}


def save(clip, keys, base, values, meta, folder=DIR):
    os.makedirs(folder, exist_ok=True)
    p = path_for(clip, folder)
    tmp = p + ".tmp.npz"
    np.savez(tmp, keys=np.array(keys), base=np.array(base), values=np.asarray(values, float),
             meta=np.array(json.dumps(meta, sort_keys=True)))
    os.replace(tmp, p)
    return p


def apply(clip, chans, values, folder=DIR):
    """Replace the overridden channels of one built clip in place. Returns a one-line report, or None if the clip
    has no overrides. Raises SystemExit on a stale or unresolvable override."""
    ov = load(clip, folder)
    if ov is None:
        return None
    idx = {f"{p}|{a}": ix for p, a, ix in chans}
    col = 0
    stale, applied = [], 0
    if len(ov["values"]) != len(values):
        raise SystemExit(f"overrides/{clip}.npz: made on a {len(ov['values'])}-frame clip, this build has {len(values)} "
                         f"frames (the clip's length changed): redo the edit in animimport")
    for key, base in zip(ov["keys"], ov["base"]):
        if key not in idx:
            raise SystemExit(f"overrides/{clip}.npz: channel {key} is not bound in this clip")
        ix = idx[key]
        width = len(ix)
        if channel_hash(values[:, ix]) != base:
            stale.append(key.split("|")[0].split("/")[-1] + "|" + key.split("|")[1])
        else:
            values[:, ix] = ov["values"][:, col:col + width]
            applied += 1
        col += width
    if stale:
        raise SystemExit(f"overrides/{clip}.npz: the generated motion changed under {len(stale)} edited channel(s) "
                         f"{stale[:8]}: re-pull the clip in animimport and redo/rebase the edit (or move the file "
                         f"away to build without it)")
    return f"{applied} hand-edited channel(s) from overrides/{clip}.npz ({ov['meta'].get('project', '?')})"
