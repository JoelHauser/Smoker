import pack as K
for off in (0.060, 0.050, 0.046):
    K.MOUTH_OFF = off
    BASES = globals().setdefault('BASES', {})
    print('##### MOUTH_OFF', off)
    exec(open(os.path.join(HERE, 'chk.py'), encoding='utf-8').read().replace("for st in ('mouth', 'draw'):", "for st in ('mouth',):"), globals())
