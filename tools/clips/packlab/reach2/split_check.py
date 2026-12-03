"""chk_full.py as separate jobs (one process per grip and lighter group), or one part of it.

    python -u -I split_check.py --spt H:/SPT4.1.X --art ART --out DIR [--jobs 4] [--grips v,pinch] [--what plain,zibbo]
    python -u -I split_check.py ... --serial          the old way, one process, one after another (to prove a split equals it)
    python -u -I split_check.py ... --quick           the V grip, the disposable (plain) only: the check after each change

Every job is this same file with --one, so each has its own style and lab. DIR/all.txt is what chk_full prints (for sumchk.py).
ART's fitcache is read and written: give it a COPY while a bundle build uses the original."""
import argparse
import os
import re
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, *[".."] * 4))
GRIPS = ("v", "pinch", "cupped")
WHAT = ("plain", "golden", "b", "c", "zibbo", "zibbo_b", "surv", "surv_b")
GROUPS = (("plain", "golden", "b", "c"), ("zibbo", "zibbo_b"), ("surv", "surv_b"))


def setup(args):
    """lab2.py's setup, without its command loop."""
    src = open(os.path.join(HERE, "lab2.py"), encoding="utf-8").read()
    src = src[:src.index('print("ready"')]
    src = re.sub(r"^HERE = .*$", "", src, flags=re.M)
    src = re.sub(r"^REPO = .*$", "", src, flags=re.M)
    src = re.sub(r"^SPT, ART = .*$", "", src, flags=re.M)
    g = {"__name__": "lab2", "HERE": HERE, "REPO": REPO, "SPT": args.spt, "ART": os.path.abspath(args.art)}
    exec(compile(src, "lab2.py", "exec"), g)
    return g


def one(args):
    g = setup(args)
    src = open(os.path.join(HERE, "chk_full.py"), encoding="utf-8").read()
    for n, v in (("GRIPS_", args.grips), ("WHAT", args.what)):
        src, k = re.subn(rf"^{n} = .*$", f"{n} = {tuple(v.split(','))!r}", src, count=1, flags=re.M)
        assert k == 1, n
    exec(compile(src, "chk_full.py", "exec"), g)
    print("DONE", flush=True)


def main():
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--art", "--out"):
        ap.add_argument(a, required=True)
    ap.add_argument("--jobs", type=int, default=4)
    ap.add_argument("--grips", default=",".join(GRIPS))
    ap.add_argument("--what", default=",".join(WHAT))
    for a in ("--serial", "--quick", "--one"):
        ap.add_argument(a, action="store_true")
    args = ap.parse_args()
    if args.one:
        return one(args)
    if args.quick:
        args.grips, args.what = "v", "plain"
    grips, what = args.grips.split(","), args.what.split(",")
    assert set(grips) <= set(GRIPS) and set(what) <= set(WHAT), "unknown grip or lighter"
    if args.serial:
        jobs = [(",".join(grips), ",".join(what))]
    else:
        jobs = [(g, ",".join(w for w in grp if w in what)) for grp in GROUPS[::-1] for g in grips if set(grp) & set(what)]
    os.makedirs(args.out, exist_ok=True)
    t0, waiting, running, failed, files = time.time(), list(jobs), [], [], []
    while waiting or running:
        while waiting and len(running) < args.jobs:
            g, w = waiting.pop(0)
            f = os.path.join(args.out, f"{g}__{w}".replace(",", "+") + ".txt")
            files.append(f)
            env = dict(os.environ, OPENBLAS_NUM_THREADS="2", OMP_NUM_THREADS="2", PYTHONIOENCODING="utf-8")
            p = subprocess.Popen([sys.executable, "-u", "-I", os.path.abspath(__file__), "--spt", args.spt, "--art", args.art, "--out",
                                  args.out, "--one", "--grips", g, "--what", w], stdout=open(f, "w", encoding="utf-8"),
                                 stderr=subprocess.STDOUT, env=env, cwd=REPO)
            running.append((p, f))
        for p, f in list(running):
            if p.poll() is not None:
                running.remove((p, f))
                ok = p.returncode == 0 and "DONE" in open(f, encoding="utf-8").read()[-20:]
                if not ok:
                    failed.append(f)
                print(f"{'done' if ok else 'FAILED'} {os.path.basename(f)} {(time.time() - t0) / 60:.1f} min, {len(waiting)} waiting, "
                      f"{len(running)} running", flush=True)
        time.sleep(1)
    with open(os.path.join(args.out, "all.txt"), "w", encoding="utf-8") as out:
        for f in sorted(files):
            out.write(open(f, encoding="utf-8").read())
    print(f"{len(jobs) - len(failed)}/{len(jobs)} jobs ok in {(time.time() - t0) / 60:.1f} min", flush=True)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
