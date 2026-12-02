import numpy as np, golden
B = globals().setdefault('BASES', {})
style.using('v')
if 'v' not in B:
    B['v'] = style.rolled(style.start('shield'), 'v')
g = golden.Golden(style)
orig = golden.Track
seen = []
class Spy(orig):
    def __init__(self, keys, flow=False):
        seen.append([(round(k[0], 3), k[2]) for k in keys])
        super().__init__(keys, flow)
golden.Track = Spy
golden.golden_clip(style, g, B['v'], 'smoker_start_goldencig', 'smoker_start')
golden.Track = orig
print('LENGTH', golden.LENGTH, 'R_THERE', golden.R_THERE, 'AWAY', golden.AWAY)
for ks in seen[-2:]:
    print(ks[-8:])
