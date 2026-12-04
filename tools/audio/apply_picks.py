"""Copies the takes Joel picked by ear (2026-11-29, master.py's page; the pack's 2026-12-01 from its own page) into the client.
apply_picks.py MASTERED OUT [PACK_MASTERED [CRUSH_MASTERED]]; without a pack / crush folder those sounds are left as they are"""
import os, shutil, sys
PICKS = {"lidopen": "ABCEF", "lidclose": "ACE", "zwheel": "ACDF", "wheel": "CD", "ignite": "BE", "zignite": "ignite:BE", "capopen": "D", "capclose": "D",
         "handle": "ABD", "draw": "CF", "exhale": "EF", "catch": "ABCD", "release": "AB", "matchstrike": "AB", "matchbox": "AC"}
# the cigarette pack (2026-12-01, master.py ... packtap,packopen,packclose)
PACK_PICKS = {"packtap": "BCEFK", "packopen": "I", "packclose": "CH"}
# the empty pack crumpled (2026-12-03, master.py ... packcrush)
CRUSH_PICKS = {"packcrush": "JKLP"}
src, out = sys.argv[1:3]
pack = sys.argv[3] if len(sys.argv) > 3 else None
crush = sys.argv[4] if len(sys.argv) > 4 else None
keep = (() if pack else tuple(PACK_PICKS)) + (() if crush else tuple(CRUSH_PICKS))
for f in os.listdir(out):
    if f.endswith(".wav") and f.rsplit("_", 1)[0] not in keep:
        os.remove(os.path.join(out, f))
for name, take in PICKS.items():
    ev, letters = take.split(":") if ":" in take else (name, take)
    for n, l in enumerate(letters, 1):
        shutil.copy(os.path.join(src, f"{ev}_{l}.wav"), os.path.join(out, f"{name}_{n}.wav"))
for folder, picks in ((pack, PACK_PICKS), (crush, CRUSH_PICKS)):
    if not folder:
        continue
    for name, letters in picks.items():
        for n, l in enumerate(letters, 1):
            shutil.copy(os.path.join(folder, f"{name}_{l}.wav"), os.path.join(out, f"{name}_{n}.wav"))
