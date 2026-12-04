"""The bundle build (or author.py --check) split by grip: one author.py worker per grip (--grips g --emit FILE), side by side, then one
author.py --gather that gives the curves the smoking clip's signs, runs every check author.py runs (between keys, wrists, continuity
across all the clips) and dumps / writes the bundle exactly as the one-process build does. The workers fit what they need themselves
(the fit cache in ART/fitcache is shared, a fit made by one is read by the next run).

  python -I tools/clips/split_build.py --spt H:/SPT4.1.X --art ART [--check] [--skip-matches] [--dump F.npz] [--work DIR]

Proof it equals the one-process build (Joel 2026-12-04: "as long as it preserves quality"): split_build --check --dump A.npz and
author.py --check --dump B.npz on the same tree, then compare the two dumps (identical, every clip, every value), and the bundles' SHA256.
Each worker's log is WORK/<grip>.log; the gatherer's is printed."""
import argparse
import os
import subprocess
import sys
import time

GRIPS = ("v", "pinch", "cupped")
HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--art", required=True)
    ap.add_argument("--work", default=None, help="folder for the workers' files and logs (default: .work/split_build beside the repo's tools)")
    ap.add_argument("--stall-minutes", default="20")
    args, rest = ap.parse_known_args()
    work = args.work or os.path.join(HERE, "..", "..", ".work", "split_build")
    os.makedirs(work, exist_ok=True)
    author = os.path.join(HERE, "author.py")
    common = ["--spt", args.spt, "--art", args.art, "--stall-minutes", args.stall_minutes]
    # (worker-side flags: only what changes what is built; --dump, --check and the like are the gatherer's)
    build_flags = [a for a in rest if a in ("--skip-matches", "--no-pack", "--no-overrides")]
    t0 = time.time()
    procs = {}
    for g in GRIPS:
        log = open(os.path.join(work, f"{g}.log"), "w")
        procs[g] = (subprocess.Popen([sys.executable, "-I", "-u", author] + common + build_flags +
                                     ["--grips", g, "--emit", os.path.join(work, f"{g}.pkl")], stdout=log, stderr=subprocess.STDOUT), log)
        print(f"worker {g} started", flush=True)
    failed = []
    while procs:
        for g, (p, log) in list(procs.items()):
            rc = p.poll()
            if rc is not None:
                log.close()
                print(f"worker {g} finished ({rc}) at {(time.time() - t0) / 60:.1f} min", flush=True)
                if rc != 0:
                    failed.append(g)
                del procs[g]
        time.sleep(5)
    if failed:
        sys.exit(f"workers failed: {failed} (see {work}/<grip>.log)")
    files = ",".join(os.path.join(work, f"{g}.pkl") for g in GRIPS)
    rc = subprocess.call([sys.executable, "-I", "-u", author] + common + rest + ["--gather", files])
    print(f"gathered in {(time.time() - t0) / 60:.1f} min total, exit {rc}", flush=True)
    sys.exit(rc)


if __name__ == "__main__":
    main()
