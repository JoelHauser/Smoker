import numpy as np, packfit as F, pack as K, choreo, rigfk, preview, style_classic as sc, pickle
OUT=r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/keys.pkl'
def real(r,parts):
  h=hand(r); V=style.probe.verts({'L':LH,'R':h}); o={}
  for n,f in parts.items():
    g=[f(((v[np.char.startswith(np.asarray(style.probe.hands[k].labels).astype(str),'R')]-PP[0])@Q)).min()*1000 for k,v in enumerate(V)]
    o[n]=(round(float(g[style.probe.ref]),1),round(float(min(g)),1))
  o['wrist']=[int(x) for x in style.wrist('R',h)]; return o
def contact(angle,base,prev,digits,front):
  T=K.lid_turn(angle); t=lambda p:K.lid_point(p,angle); L=lidp(angle); pads=[]
  if front: pads.append((1,t(ex(.006,Y0,FZ-.006)),T@ex(0,-1,0),L,.0003))
  for d,x in digits: pads.append((d,t(ex(x,Y1*(.6 if front else .4),Z0)),T@ex(0,0,-1),L,.0003))
  dR=K.lid_turn(angle-prev[0]) if prev else np.eye(3); p=K.lid_point(base['pos'],0)*0+K.HINGE+dR@(base['pos']-K.HINGE); half=K.lid_turn((angle-prev[0])*.6) if prev else np.eye(3)
  return F.solve(SR,p,half@base['R'],base['curls'],{},base['ty'],(1,2,3,4,5),pads,[(L,()),(body,())]+([(cont,())] if angle>15 else [])+NEAR_L,arm=arm,iters=45,all_gloves=.0012,pad_w=1.5)
keys={'hold':HOLD,'lid':{},'close':{}}
b,pv=LID,None
for a in (0,18,36,54):
  r=contact(a,b,pv,((2,-.002),(3,.014)),True); keys['lid'][a]=r; b,pv=r,(a,); print('lid',a,r['pads'],real(r,{'lid':lidp(a),'body':body}))
b,pv=CLO,(70,)
for a in (85,64,42,21,0):
  if a==42: b,pv=keys['close'][64],(64,)
  r=contact(a,b,pv,((2,-.006),(3,.012)),False); keys['close'][a]=r; b,pv=r,(a,); print('close',a,r['pads'],real(r,{'lid':lidp(a),'body':body}))
P2=F.solve(SR,PIN['pos'],PIN['R'],PIN['curls'],{},PIN['ty'],(1,2,3,4,5),
  [(1,ex(0,K.DRAW_Y-.0039,top+.0065),ex(0,-1,0),cig,.0006),(2,ex(0,K.DRAW_Y+.0039,top+.005),ex(0,1,0),cig,.0006)],[(OPEN,()),(body,()),(cont,()),(cig,())]+NEAR_L,arm=arm,iters=70,all_gloves=.0012)
keys['pinch']=P2; print('pinch',P2['pads'],real(P2,{'lid':OPEN,'body':body,'cig':cig,'others':cont}))
# the fingers moved down the cigarette into each grip (cigarette frame: filter end at 0, +z to the tip)
C=F.capsule(ex(0,0,.0039),ex(0,0,.0786),.0039); keys['slide']={}
off=ex(0,K.DRAW_Y,top)
for g in ('v','pinch','cupped'):
  style.using(g); gr,cu,spr,ty=style.hold(); Rg=preview.q2m(np.asarray(gr[1],float)); pos1=-Rg.T@np.asarray(gr[0],float)
  best=None
  for rr in range(0,360,3):                          # a round shaft: the roll nearest the draw
    Z=K.Rotation.from_euler('z',rr,degrees=True).as_matrix() if hasattr(K,'Rotation') else F.Rotation.from_euler('z',rr,degrees=True).as_matrix()
    an=np.linalg.norm(F.Rotation.from_matrix((Z@Rg.T)@P2['R'].T).as_rotvec())
    if best is None or an<best[0]: best=(an,Z@Rg.T,Z@pos1,rr)
  an,R1,p1,rr=best; R0,p0=P2['R'],P2['pos']-off; dv=F.Rotation.from_matrix(R1@R0.T).as_rotvec(); seq=[]
  prev=P2
  for u in np.linspace(0,1,9):
    e=u*u*(3-2*u); R=F.Rotation.from_rotvec(dv*e).as_matrix()@R0; p=p0+(p1-p0)*e
    c={d:tuple(np.asarray(P2['curls'][d])*(1-e)+np.asarray(cu[d])*e) for d in cu}; t=P2['ty']*(1-e)+ty*e
    if 0<u<1:
      at=[('index3',C),('thumb3',C)] if g!='v' or u<.5 else [('index2' if u>.7 else 'index3',C),('middle3' if u<.7 else 'middle2',C)]
      if g=='v' and .35<u<.65: at=[('index3',C),('thumb3',C),('middle3',C)]
      r=F.solve(SR,p,R,c,{k:v*e for k,v in spr.items()},t,(1,2,3),[],[(C,())],attract=at,near=dict(pos=p,R=R),move=.25,iters=40,all_gloves=.002)
    else: r=dict(pos=p,R=R,curls=c,spreads={k:v*e for k,v in spr.items()},ty=t)
    s=SR.at(r['curls'],r['spreads'],r['ty'],r['pos'],r['R']); gp={n:round(float(min(C(s[f'{n}{j}'][0]).min() for j in (1,2,3)))*1000,1) for n in ('thumb','index','middle')}
    worst=round(float(min(C(q[1]).min() for q in s.values()))*1000,1); seq.append(r); print(' slide',g,round(u,2),gp,'worst glove',worst,'touching',sum(v<=1.5 for v in gp.values()))
  keys['slide'][g]=dict(seq=seq,roll=rr,turn=round(float(np.degrees(an)))); print('slide',g,'hand turns',round(float(np.degrees(an))),'deg, moves',round(float(np.linalg.norm(p1-p0))*1000),'mm')
style.using('v'); pickle.dump(dict(keys,LH=LH,PP=PP,GRIP=GRIPP),open(OUT,'wb'))
