"""Copies the takes Joel picked by ear (2026-11-29, master.py's page; the pack's 2026-12-01 from its own page) into the client.
apply_picks.py MASTERED OUT [PACK_MASTERED]"""
import os, shutil, sys
PICKS = {"lidopen": "ABCEF", "lidclose": "ACE", "zwheel": "ACDF", "wheel": "CD", "ignite": "BE", "zignite": "ignite:BE", "capopen": "D", "capclose": "D",
         "handle": "ABD", "draw": "CF", "exhale": "EF", "catch": "ABCD", "release": "AB", "matchstrike": "AB", "matchbox": "AC"}
# the cigarette pack (2026-12-01, master.py ... packtap,packopen,packclose)
PACK_PICKS = {"packtap": "BCEFK", "packopen": "I", "packclose": "CH"}
src, out = sys.argv[1:3]
pack = sys.argv[3] if len(sys.argv) > 3 else None
for f in os.listdir(out):
    if f.endswith(".wav"):
        os.remove(os.path.join(out, f))
for name, take in PICKS.items():
    ev, letters = take.split(":") if ":" in take else (name, take)
    for n, l in enumerate(letters, 1):
        shutil.copy(os.path.join(src, f"{ev}_{l}.wav"), os.path.join(out, f"{name}_{n}.wav"))
if pack:
    for name, letters in PACK_PICKS.items():
        for n, l in enumerate(letters, 1):
            shutil.copy(os.path.join(pack, f"{name}_{l}.wav"), os.path.join(out, f"{name}_{n}.wav"))
else:
    print("no pack folder given: the pack sounds were removed (pass .work/packsnd/page)")
