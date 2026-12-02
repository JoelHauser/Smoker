"""The SurvL at LIP_DIR_LIGHT 0.46 with a style BUILT at that angle (its lighter pose, tip and shield are fitted in __init__, c12 only
moved the lips). Reproduce build3's broken fits, then (ROLLS_) a wider thumb_grip roll search. Source untouched."""
import contextlib, io, re
import numpy as np, style_classic as sc, style_tools as st, grasp, handset, build
TILT = globals().get('TILT_', 0.46)
ROLLS = globals().get('ROLLS_', None)
sc.LIP_DIR_LIGHT = (0.12, TILT, 1.0)
orig = st.Tools.thumb_grip
if ROLLS is not None:
    def wide(self, h, grip, spots, label, shifts=None, rolls=(0.0,)):
        return orig(self, h, grip, spots, label, shifts=shifts, rolls=ROLLS if 'surv' in label else rolls)
    st.Tools.thumb_grip = wide
buf = io.StringIO()
try:
    with contextlib.redirect_stdout(buf):
        s2 = st.Tools(rig, ART)
        s2.set_entry(rigfk.Pose(rest, parent, chans["smoker_start"], decoded["smoker_start"][1]))
        s2.probe = style.probe
        s2.fit_match_grip()
        s2.using('v')
        s2.start_surv()
finally:
    st.Tools.thumb_grip = orig
    sc.LIP_DIR_LIGHT = (0.12, 0.34, 1.0)
print('TILT', TILT, 'ROLLS', ROLLS, 'surv grip', s2.reports.get('surv grip'))
for l in buf.getvalue().splitlines():
    if re.search(r'chose surv|thumb grip surv|cup for the surv', l):
        print(l[:220])
