import json
h=RES6[1][1]; m=.5*(flame+tip)
L_={'OFFSET':[round(float(x),4) for x in h.pos-m],'F':[round(float(x),4) for x in h.fingers],'P':[round(float(x),4) for x in h.palmar],'HINT':[round(float(x),3) for x in h.hint],
 'CURLS':{int(k):tuple(round(float(x),1) for x in v) for k,v in h.curls.items()},'SPREADS':{int(k):round(float(v),1) for k,v in h.spreads.items()},'TY':round(float(h.thumb_y),1)}
p='H:/SPTMods/Smoker/tools/clips/shield.py'; s=open(p,encoding='utf8',newline='').read(); crlf='\r\n' in s; s=s.replace('\r\n','\n')
a=s.index('# where the palm bone stands'); b=s.index('\n\ndef fit(')
s=s[:a]+f'''# 2026-11-30: Joel's photo (.work/pass9/ref/shield_ref2.png: a hand beside the flame, its fingers stacked and closing round the front, the thumb
# along the top) and his arrow (rolled forward and down over the lighter hand), then the fingers opened a little. Fitted with the wrist as a hard
# limit (true bend 15 deg, forearm twist 8: "make sure the wrist is not tweaking"). Rejected before it: fingers closed into each other, a flat hand
# above the lighter hand, an upright palm beside it, a 75 deg wrist.
# where the palm bone stands from the middle of flame and tip (camera frame, m), the way it faces, its elbow
OFFSET = {tuple(L_['OFFSET'])}
FINGERS, PALMAR, HINT = {tuple(L_['F'])}, {tuple(L_['P'])}, {tuple(L_['HINT'])}
# each finger a finger's width from the next (19 to 23 mm joint to joint), the thumb along the top of the index
CURLS = {L_['CURLS']}
SPREADS = {L_['SPREADS']}
THUMB_Y = {L_['TY']}
'''+s[b:]
x='h = sc.turned(sc.Hand(mid + np.array(OFFSET), f, p, HINT, dict(CURLS), dict(SPREADS)), flex=FLEX, move=MOVE)\n    f, p = h.fingers, h.palmar'
assert s.count(x)==1; s=s.replace(x,'h = sc.Hand(mid + np.array(OFFSET), f, p, HINT, dict(CURLS), dict(SPREADS), THUMB_Y)')
open(p,'w',encoding='utf8',newline='').write(s.replace('\n','\r\n') if crlf else s)
import shield; importlib.reload(shield); g,rep=shield.fit(style,hands['L'])
print(rep,'moved mm',np.round((g.pos-h.pos)*1000,2),'turn',round(sc._angle(g,h),2),'curls off',max(abs(np.array(g.curls[k])-np.array(h.curls[k])).max() for k in h.curls),'cross',round(true_cross(g),1))
LB.sheet([at(None,None,'shield.py, in game',g)],1).save('H:/SPTMods/Smoker/.work/pass9/shield_locked.png')
