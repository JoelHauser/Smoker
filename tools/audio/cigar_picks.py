"""Copies the takes picked for the cigars (master.py SOURCES CURRENT OUT cigar) into the client: cigar_picks.py MASTERED OUT.
Picked by ear by Joel 2026-12-25. None of boxhandle, cigtake, bite and cigpop fitted: those are silent. cigblow wasn't in the picks: still the first two."""
import os, shutil, sys
PICKS = {"boxopen": "AEG", "boxrest": "A", "boxclose": "BCD", "boxhandle": "", "cigtake": "", "bite": "", "spit": "C", "toast": "A", "cigpuff": "ABCD", "cigblow": "AB", "cigpop": ""}
src, out = sys.argv[1:3]
for f in os.listdir(out):
    if f.endswith(".wav") and f.rsplit("_", 1)[0] in PICKS:
        os.remove(os.path.join(out, f))
for name, letters in PICKS.items():
    for n, l in enumerate(letters, 1):
        shutil.copy(os.path.join(src, f"{name}_{l}.wav"), os.path.join(out, f"{name}_{n}.wav"))
