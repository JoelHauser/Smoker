"""Preview: the golden V mouth start from the reveal's return to the flame (the right hand's new settle into the shield)."""
import os
import numpy as np, pack as K, golden, build, preview
from PIL import Image
exec(open(os.path.join(HERE, 'full.py'), encoding='utf-8').read().split("for G in globals()")[0], globals())   # read_obj, pack_items, dst
style.using('v')
B = globals().setdefault('BASES', {})
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
g = golden.Golden(style)
gb = golden.golden_clip(style, g, B['v'], 'smoker_start_goldencig', 'smoker_start')
clip = pk.build(gb, 'smoker_start_goldencig', golden=True, start='mouth')
L, fr = clip[0], clip[1]
values, _, _ = build.build_clip(rig, style, chans['smoker_start'], decoded['smoker_start'][1], clip, None)
scene0.chans = chans['smoker_start']
ims = []
for t in np.arange(12.2, 14.8, 1 / 15):
    pose, verts, props = scene0.evaluate(values[min(len(values) - 1, int(round(t * build.RATE)))])
    flags = fr(t)[2]
    it = scene0.items(verts, props, show=['cigarette'] + (['lighter'] if flags.get('lighter') else []) + (['flame'] if flags.get('flame') else []))
    cp, ax_ = preview.camera(pose, 0, rig.rest)
    im = preview.render(it, cp, ax_, label=f'golden v {t:.2f}')
    ims.append(im.resize((640, int(640 * im.size[1] / im.size[0]))).convert('P', palette=Image.ADAPTIVE, colors=128))
ims[0].save(os.path.join(dst, 'golden_settle_v.gif'), save_all=True, append_images=ims[1:], duration=50, loop=0)
print('ok', len(ims))
