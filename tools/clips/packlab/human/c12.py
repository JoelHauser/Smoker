"""The SurvL at a steeper cigarette (LIP_DIR_LIGHT 0.46, the light-up higher): reproduce its broken fits (build3: thumb rest 38 mm off the
tool, the lever at the tip -2.7 mm), then try a wider thumb_grip roll search. Source untouched: everything set at run time."""
import contextlib, io, re
import numpy as np, style_classic as sc, style_tools as st
TILT = globals().get('TILT_', 0.46)
ROLLS = globals().get('ROLLS_', None)
sc.LIP_DIR_LIGHT = (0.12, TILT, 1.0)
style.lip_light = style.mouth(sc.DIP_LIGHT, sc.LIP_DIR_LIGHT)
style.using('v')
orig = st.Tools.thumb_grip
if ROLLS is not None:
    def wide(self, h, grip, spots, label, rolls=(0.0,)):
        return orig(self, h, grip, spots, label, rolls=ROLLS)
    st.Tools.thumb_grip = wide
buf = io.StringIO()
try:
    with contextlib.redirect_stdout(buf):
        style.start_surv()
finally:
    st.Tools.thumb_grip = orig
    sc.LIP_DIR_LIGHT = (0.12, 0.34, 1.0)
    style.lip_light = style.mouth(sc.DIP_LIGHT, sc.LIP_DIR_LIGHT)
print('TILT', TILT, 'ROLLS', ROLLS, 'surv grip', style.reports.get('surv grip'))
for l in buf.getvalue().splitlines():
    if re.search(r'surv|thumb grip|cup for', l):
        print(l[:220])
