import shield; importlib.reload(shield); g,rep=shield.fit(style,hands['L']); V=pr_.verts({'L':hands['L'],'R':g})
for k,hm in enumerate(pr_.hands):
    c=fc.hands_crossing(V[k],hm,fc.arm_sides(hm),np.asarray(hm.labels)); print('glove',k,round(c[0]*1000,1),c[1])
J=[np.zeros(3)]+[np.array(v)*.0012 for v in ((1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1))]
def worst(h,js=J): return max(true_cross(sc.with_(h,move=tuple(j))) for j in js)
print('jittered 1.2 mm, as written:',round(worst(g),1))
best=None
for d in sorted(itertools.product((0,.003,.006,.009),(0,.003,.006,.009),(0,.003,.006,.009)),key=lambda v:np.linalg.norm(v)):
    h=sc.with_(g,move=tuple(d))
    if true_cross(h)>.3: continue
    w=worst(h)
    if w<=.3: best=(d,h,w); break
print('move mm',None if best is None else [x*1000 for x in best[0]])
if best:
    h=best[1]; e=ev(h); print('worst jittered',best[2],{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'wrist',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)))
    p='H:/SPTMods/Smoker/tools/clips/shield.py'; s=open(p,encoding='utf8',newline='').read(); o=tuple(round(float(x)+y,4) for x,y in zip(shield.OFFSET,best[0])); a='OFFSET = '+str(shield.OFFSET); assert s.count(a)==1; open(p,'w',encoding='utf8',newline='').write(s.replace(a,'OFFSET = '+str(o)))
    importlib.reload(shield); g2,rep=shield.fit(style,hands['L']); print('written',o,rep); LB.sheet([at(None,None,'locked, in game',g2),at((-.27,-.01,.12),(.02,-.04,.165),'locked, reference angle',g2)],2).save('H:/SPTMods/Smoker/.work/pass9/shield_locked.png')
