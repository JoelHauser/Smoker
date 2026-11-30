# 1. hold
Rpp=np.stack([ex(-1,0,0),ex(0,1,0),ex(0,0,-1)],axis=1); best=None
import itertools
res=[]; UP=ex(0,0,-1); WANT=sc.nrm(ex(0,-.38,-.92))
for ox,oz,ro in itertools.product((-0.076,-0.082,-0.088),(0.042,0.050,0.056),(-22,-15,-8)):
  Rp=np.stack([sc.rodrigues(Rpp[:,i],ex(0,1,0),ro) for i in range(3)],axis=1)
  o=ex(ox,-(0.030+Y1),oz); P0,R0=-Rp.T@o,Rp.T
  base={**sc.RELAXED_L,2:(40,55,30),3:(40,55,30),4:(40,55,30),5:(40,50,30)}; sd=None
  zi=oz-.036
  sd=(0,(-42,4,4),32)
  r=F.solve(SL,P0,R0,{**base,1:sd[1]},{},sd[2],(1,2,3,4,5),
    [(1,ex(X0,.012,FZ-.004),ex(-1,0,0),body,.0005),(2,ex(X1,.009,zi),ex(1,0,0),body,.0005),(3,ex(X1,.008,zi+.022),ex(1,0,0),body,.0005)],
    [(body,()),(lid0,()),(lidp(40),()),(lidp(85),())],attract=[('palm',body)],iters=35,pad_w=.12,along=[('thumb1','thumb2',WANT,3.),('thumb2','thumb3',WANT,6.)])
  for hz in (Z1,):
    r=F.solve(SL,r['pos'],r['R'],{**r['curls'],4:(50,70,45),5:(55,70,45)},{},r['ty'],(1,2,3,4,5),
      [(1,ex(X0,.013,FZ-.004),ex(-1,0,0),body,.0002),(2,ex(X1,.009,zi),ex(1,0,0),body,.0005),(3,ex(X1,.008,zi+.022),ex(1,0,0),body,.0005),(4,ex(.012,.010,Z1),ex(0,0,1),body,.0003)],
      [(body,()),(lid0,()),(lidp(85),())]+[(body,()),(lid0,())]*2,attract=[('palm',body)],iters=45,pad_w=.12,all_gloves=.0012,along=[('thumb1','thumb2',WANT,4.),('thumb2','thumb3',WANT,8.)])
  # the real skin, every glove
  h0=style.hand_from_palm('L',rig.to_root(ex(-.03,-.1,.36))+0*r['pos'],choreo.palm_rotation(rig,style.rest_l.fingers,style.rest_l.palmar),r['curls'],{},r['ty'])
  V=style.probe.verts({'L':h0}); pr=preview.q2m(choreo.palm_rotation(rig,h0.fingers,h0.palmar)); p0=rig.to_root(h0.pos); real={}
  for k,v in enumerate(V):
    w=((v-p0)@pr)@r['R'].T+r['pos']; g=np.minimum(body(w),lid0(w)); L=np.asarray(style.probe.hands[k].labels)
    for n in ('thumb','index','middle','ring','little','palm'):
      m=np.char.startswith(L.astype(str),'L'+n); real.setdefault(n,[]).append(round(float(g[m].min())*1000,1))
  wmin=min(min(x) for x in real.values()); res.append((r['cost']+6*max(0,-wmin-2.5),(ox,oz,ro),r,{n:(x[style.probe.ref],min(x)) for n,x in real.items()}))
res.sort(key=lambda q:q[0])
for c,k,r,re_ in res[:4]: print('  hold cand',round(c,1),k,'real skin mm (default, worst glove)',re_)
HOLD=res[0][2]; B_=SL.bones(HOLD['curls'],{},HOLD['ty']); print('hold',HOLD['curls'],'thumb angle off the pack axis deg',[round(math.degrees(math.acos(float(sc.nrm(HOLD['R']@(B_[b][0]-B_[a][0]))@UP)))) for a,b in (('thumb1','thumb2'),('thumb2','thumb3'))])
