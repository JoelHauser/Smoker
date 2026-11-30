"""Copies the takes Joel picked by ear (2026-11-29, master.py's page) into the client. apply_picks.py MASTERED OUT"""
import os, shutil, sys
PICKS = {"lidopen": "ABCEF", "lidclose": "ACE", "zwheel": "ACDF", "wheel": "CD", "ignite": "BE", "zignite": "ignite:BE", "capopen": "D", "capclose": "D",
         "handle": "ABD", "draw": "CF", "exhale": "EF", "catch": "ABCD", "release": "AB", "matchstrike": "AB", "matchbox": "AC"}
src, out = sys.argv[1:3]
for f in os.listdir(out):
    if f.endswith(".wav"):
        os.remove(os.path.join(out, f))
for name, take in PICKS.items():
    ev, letters = take.split(":") if ":" in take else (name, take)
    for n, l in enumerate(letters, 1):
        shutil.copy(os.path.join(src, f"{ev}_{l}.wav"), os.path.join(out, f"{name}_{n}.wav"))
