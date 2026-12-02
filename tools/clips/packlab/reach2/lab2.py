"""Pack startup lab: author.py's setup once, then runs .work/packlab/cmd.py (exec, with this module's globals) each time it
appears, writing its output to out.txt. pack.py is reloaded before every command."""
import contextlib
import importlib
import io
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "clips"))

import numpy as np  # noqa: E402
import UnityPy  # noqa: E402

import author  # noqa: E402
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import grasp  # noqa: E402
import handset  # noqa: E402
import lab  # noqa: E402
import rigfk  # noqa: E402
import style_tools  # noqa: E402

SPT, ART = "C:/HUH", os.path.join(REPO, ".work", "reach", "art")
rest, parent = rigfk.load_rig(SPT)
paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
env = UnityPy.load(author.BASE)
objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
trees = {n: o.read_typetree() for n, o in objs.items()}
decoded = {n: cliplib.decode(t) for n, t in trees.items()}
chans = {n: cliplib.channels(t, paths) for n, t in trees.items()}
ref = rigfk.Pose(rest, parent, chans["smoker_smoke_1"], decoded["smoker_smoke_1"][1].copy())
rig = choreo.Rig(rest, parent, ref, 0)
style = style_tools.Tools(rig, ART)
style.set_entry(rigfk.Pose(rest, parent, chans["smoker_start"], decoded["smoker_start"][1]))
scene0 = lab.Scene(SPT, author.BASE, rig, chans["smoker_start"])
grasp.CACHE = os.path.join(ART, "fitcache")
style.probe = grasp.Probe(scene0, rig, chans["smoker_start"], build.base_row(rig, chans["smoker_start"]),
                          handset.load(SPT, handset.FIT + [handset.DEFAULT]))
style.fit_match_grip()
import style_classic as _sc
surv_style = style_tools.Tools(rig, ART, _sc.LIP_DIR_SURV)
surv_style.set_entry(rigfk.Pose(rest, parent, chans["smoker_start"], decoded["smoker_start"][1]))
surv_style.probe = style.probe
surv_style.fit_match_grip()
print("ready", flush=True)
open(os.path.join(HERE, "ready.txt"), "w").write("ready")

cmd = os.path.join(HERE, "cmd.py")
while True:
    if os.path.exists(cmd):
        src = open(cmd, encoding="utf-8").read()
        os.remove(cmd)
        buf = io.StringIO()
        t0 = time.time()
        with contextlib.redirect_stdout(buf):
            try:
                import pack, packfit
                importlib.reload(packfit); importlib.reload(pack)
                exec(compile(src, "cmd.py", "exec"), globals())
            except Exception:
                traceback.print_exc(file=buf)
        buf.write(f"\n[{time.time() - t0:.1f} s]\n")
        open(os.path.join(HERE, "out.txt"), "w", encoding="utf-8").write(buf.getvalue())
    time.sleep(0.5)
