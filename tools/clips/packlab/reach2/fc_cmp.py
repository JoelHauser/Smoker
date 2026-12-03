"""Two frame_check.py reports: what got worse or better. python fc_cmp.py OLD NEW [mm, default 0.3]"""
import re
import sys


def load(p):
    d, k = {}, None
    for l in open(p, encoding="utf-8", errors="replace"):
        l = l.rstrip()
        m = re.match(r"(\S+) \[(\w+)\]$", l)
        if m:
            k = m.group(1, 2)
            d[k] = {}
            continue
        m = re.match(r"   (hand_in_tool|tool_in_hand|hands|alone|press) (-?[\d.]+) mm at ([\d.]+) (.*)", l)
        if m and k:
            over = re.search(r"; (\d+) frames over", m[4])
            d[k][m[1]] = (float(m[2]), m[3], m[4], int(over[1]) if over else 0)
            continue
        m = re.match(r"   held (\d+) frames, floating (\d+)", l)
        if m and k:
            d[k]["floating"] = (float(m[2]), "", l.strip(), 0)
    return d


old, new = load(sys.argv[1]), load(sys.argv[2])
tol = float(sys.argv[3]) if len(sys.argv) > 3 else .3
if set(old) ^ set(new):
    print("IN ONE ONLY:", sorted(set(old) ^ set(new)))
n = {"worse": [], "better": []}
total = 0
for k in sorted(set(old) & set(new)):
    if set(old[k]) != set(new[k]):
        print("MEASURES DIFFER:", k, sorted(set(old[k]) ^ set(new[k])))
    for m in sorted(set(old[k]) & set(new[k])):
        a, b = old[k][m], new[k][m]
        total += 1
        lim = 3 if m == "floating" else tol
        d, dn = b[0] - a[0], b[3] - a[3]
        if d > lim or (dn > 3 and d >= 0):
            n["worse"].append((d, k, m, a, b))
        elif d < -lim or (dn < -3 and d <= 0):
            n["better"].append((d, k, m, a, b))
print(f"{len(set(old) & set(new))} clip/glove pairs, {total} measures: {len(n['worse'])} worse, {len(n['better'])} better")
for d, k, m, a, b in sorted(n["worse"], key=lambda x: (x[2], -x[0])):
    print(f"  {m:13s} {a[0]:6.1f} -> {b[0]:6.1f}  frames over {a[3]:3d} -> {b[3]:3d}  {k[0]} [{k[1]}] at {b[1]} {b[2][:90]}")
