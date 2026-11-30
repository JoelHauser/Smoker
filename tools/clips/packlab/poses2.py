import numpy as np, packfit as F, pack as K, choreo, rigfk, preview, build, style_classic as sc, math, time, lab as LB
from PIL import Image
X0,X1,Y0,Y1,Z0,Z1,FZ=K.X0,K.X1,K.Y0,K.Y1,K.Z0,K.Z1,K.FRONT_Z
body,lid0=F.prism(K.BODY),F.prism(K.LID)
lidp=lambda a:F.prism(K.lid_hull(a))
SL,SR=F.Skin(style,'L'),F.Skin(style,'R')
ex=lambda *v:np.array(v,float)
import pickle
HOLD=pickle.load(open(r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/hold.pkl','rb'))
# place it in view
gq=choreo.q_from_m(HOLD['R'].T); gp=-HOLD['R'].T@HOLD['pos']; GRIPP=(gp,gq); b=None
for c in [ex(x,y,z) for x in (-.07,-.045,-.02) for y in (-.10,-.08) for z in (.32,.36)]:
  for al in (10,20,30):
    for be in (-15,0,15,30):
      v=c/np.linalg.norm(c); back=sc.rodrigues(v,ex(0,1,0),-be); up=sc.rodrigues(ex(0,1,0),ex(1,0,0),-al)
      y=sc.nrm(back-up*(back@up)); z=-up; x=np.cross(y,z)
      rot=K.q_cols(*(rig.dir_to_root(q) for q in (x,y,z))); pos=rig.to_root(c)-rigfk.qrot(rot,ex(0,Y1/2,0)); palm=style.palm_from_prop(pos,rot,GRIPP)
      for hint in ((-.8,-.55,0),(-.6,-.8,.1),(-.9,-.3,-.3)):
        h=style.hand_from_palm('L',*palm,HOLD['curls'],{},HOLD['ty'],hint); w=np.abs(style.wrist('L',h))
        k=style.cost('L',h)+4*max(0,w[0]-50)+6*max(0,w[1]-22)+2*max(0,w[2]-75)+60*abs(c[0]+.03)
        if b is None or k<b[0]: b=(k,h,(pos,rot),(tuple(c),al,be),w)
LH,PP=b[1],b[2]; print('placed',round(b[0],1),b[3],'wrist',b[4])
Q=preview.q2m(PP[1]); R_=lambda p:Q@np.asarray(p)+PP[0]; HINTS=((.75,-.65,.05),(.55,-.82,.15),(.9,-.3,-.3))
def hand(r,hint=None):
  best=None
  for hi in ([hint] if hint is not None else HINTS):
    h=style.hand_from_palm('R',R_(r['pos']),choreo.q_from_m(Q@r['R']),r['curls'],r['spreads'],r['ty'],hi); k=style.cost('R',h)
    if best is None or k<best[0]: best=(k,h)
  return best[1]
HINTS=((.75,-.65,.05),(.55,-.82,.15),(.3,-.95,.1))
def arm(p,Rm):
  h=style.hand_from_palm('R',R_(p),choreo.q_from_m(Q@Rm),HOLD['curls'],{},0.,HINTS[1]); w=style.wrist('R',h).astype(float); ow=style.elbow_out(h)
  _,_,(f_,d_,t_),ov=choreo.solve_arm(rig,'R',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)
  return [.12*max(0,abs(f_)-45),.3*max(0,abs(d_)-18),.12*max(0,abs(t_)-65),.05*max(0,ow-50),5.*bool(ov),40*max(0,.16-np.linalg.norm(h.pos))]
LP=np.concatenate([q[0] for q in SL.at(HOLD['curls'],{},HOLD['ty'],HOLD['pos'],HOLD['R']).values()]); left=F.points(LP,.0015)
# start: right hand orientations in camera: fingers left & forward, palm down/left
cam=lambda v:Q.T@rig.dir_to_root(sc.nrm(ex(*v)))
def start(f,p,at):
  f,p=cam(f),cam(p); p=sc.nrm(p-f*(p@f)); R=np.stack([-f,-p,np.cross(f,p)],axis=1); return R,np.asarray(at)-R@ex(-.15,-.06,-.02)
def multi(starts,at,*a,**k):
  best=None
  for f,p in starts:
    R,pos=start(f,p,at); r=F.solve(SR,pos,R,*a,**k)
    if best is None or r['cost']<best['cost']: best=r
  return best
NEAR_L=[(left,())]; ST=[((-.9,.1,.3),(0,-1,.1)),((-.8,.2,.5),(-.3,-.8,.5)),((-.7,.4,.4),(-.5,-.4,.7)),((-.9,0,.2),(-.2,-.5,.8)),((-.8,-.2,.5),(0,-.7,-.6)),((-.5,.3,.8),(-.6,-.7,.3)),((-.6,.5,.6),(-.7,.2,.6)),((-.35,.6,.7),(-.8,-.3,.4)),((-.4,0,.9),(-.5,-.85,0))]
CU={1:(15,15,20),2:(40,45,25),3:(42,48,28),4:(50,60,35),5:(55,62,38)}
if not globals().get('HOLD_ONLY'):
  # 2. lid grip: thumb on the front at its lower edge, index and middle on the top behind
  LID=multi(ST,ex(0,.012,Z0-.01),CU,{},10.,(1,2,3),[(1,ex(.004,Y0,FZ-.005),ex(0,-1,0),lid0,.0005),(2,ex(-.004,Y1*.75,Z0),ex(0,0,-1),lid0,.0005),(3,ex(.016,Y1*.75,Z0),ex(0,0,-1),lid0,.0005)],
    [(lid0,()),(body,())]+NEAR_L,arm=arm,iters=60,pad_w=3.0); print('lid',round(LID['cost'],2),LID['pads'],LID['deepest'])
  # 3. pinch: thumb on the front of the filter, index behind it
  top=K.DRAW_TOP; cig=F.capsule(ex(0,K.DRAW_Y,top+.0039),ex(0,K.DRAW_Y,top+.0786),.0039); cont=F.prism(K.CONTENTS); OPEN=lidp(85)
  PIN=multi(ST,ex(0,K.DRAW_Y,top+.004),CU,{},10.,(1,2,3),[(1,ex(0,K.DRAW_Y-.0039,top+.006),ex(0,-1,0),cig,.0008),(2,ex(0,K.DRAW_Y+.0039,top+.005),ex(0,1,0),cig,.0008)],
    [(OPEN,()),(body,()),(cont,()),(cig,())]+NEAR_L,arm=arm,iters=60); print('pinch',round(PIN['cost'],2),PIN['pads'],PIN['deepest'])
  # 4. close: index and middle on the open lid's top from behind, thumb free
  A=70; t=lambda p:K.lid_point(p,A); n=K.lid_turn(A)@ex(0,0,-1)
  CLO=multi(ST,t(ex(.004,.004,Z0-.01)),{**CU,2:(20,30,20),3:(22,32,20),4:(45,60,40),5:(55,70,45)},{},10.,(2,3,4,5),[(2,t(ex(-.010,.010,Z0)),n,lidp(A),.0005),(3,t(ex(.012,.010,Z0)),n,lidp(A),.0005)],
    [(lidp(A),()),(body,()),(cont,())]+NEAR_L,arm=arm,iters=50); print('close',round(CLO['cost'],2),CLO['pads'],CLO['deepest'])
if globals().get('HOLD_ONLY'): LID=PIN=CLO=None; A=60
top=K.DRAW_TOP
POSES=[('1 hold',0,None),('2 lid grip',0,LID),('3 pinch',85,PIN),('4 close',A,CLO)]
for nm,a,r in ([] if globals().get('HOLD_ONLY') else POSES[1:]):
  h=hand(r); print(nm,'wrist',style.wrist('R',h),'overlap',style.hands_overlap(LH,h))
def shot(a,r,fov=None,zoom=False):
  row=style.probe.base.copy(); idx={(p,x):i for p,x,i in chans['smoker_start']}
  h=hand(r) if r else sc.with_(style.entry_r,curls=dict(sc.RELAXED_R)); cr=K.q_cols(ex(1,0,0),ex(0,1,0),ex(0,0,1)); rot=rigfk.qmul(PP[1],cr); Fp=R_(ex(0,K.DRAW_Y,top)); cp=Fp-rigfk.qrot(rot,preview.cig_local(rot,(0,0,0)))
  choreo.write_frame(rig,idx,row,{'L':LH,'R':h},{'cigarette':(cp,rot)},{})
  row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(0.0)
  scene0.chans=chans['smoker_start']; pose,verts,props=scene0.evaluate(row); it=scene0.items(verts,props,show=['cigarette'])
  for (v,tr),col in ((K.BODY,(.75,.12,.1)),(K.lid_hull(a),(.9,.4,.32))): it.append((v@Q.T+PP[0],tr,np.tile(col,(len(tr),1))))
  if a:
    for i in range(20):
      rw,j,n=(0,i,7) if i<7 else (1,i-7,6) if i<13 else (2,i-13,7)
      if rw==0 and j==3: continue
      c=ex((j-(n-1)/2)*K.PITCH,(Y0+Y1)/2+(rw-1)*K.ROW_PITCH,K.TOP_Z); th=np.linspace(0,2*np.pi,16,endpoint=False); ring=np.stack([np.cos(th),np.sin(th),0*th],axis=1)*.0039
      v=np.concatenate([c+ring,c+ring+ex(0,0,.022),[c]]); tr=np.array([x for k in range(16) for x in ((k,(k+1)%16,16+k),((k+1)%16,16+(k+1)%16,16+k),(32,(k+1)%16,k))])
      col=np.array([x for k in range(16) for x in ((.84,.55,.24),(.84,.55,.24),(.95,.93,.88))]); it.append((v@Q.T+PP[0],tr,col))
  cam_pos,ax=preview.camera(pose,0,rig.rest)
  if zoom:
    c=(R_(ex(0,.012,-.01))*preview.SQUASH)-cam_pos; z=c/np.linalg.norm(c); x=sc.nrm(ax[:,0]-z*(ax[:,0]@z)); ax2=np.stack([x,np.cross(z,x),z],axis=1); return preview.render(it,cam_pos,ax2,size=(1032,432),label='close view',fov=24)
  return preview.render(it,cam_pos,ax,label='')
def side(v):
  row=style.probe.base.copy(); idx={(p,x):i for p,x,i in chans['smoker_start']}
  choreo.write_frame(rig,idx,row,{'L':LH,'R':sc.with_(style.entry_r,curls=dict(sc.RELAXED_R))},{},{}); pose,verts,props=scene0.evaluate(row); it=scene0.items(verts,props,show=[])
  for (w,tr),col in ((K.BODY,(.75,.12,.1)),(K.LID,(.9,.4,.32))): it.append((w@Q.T+PP[0],tr,np.tile(col,(len(tr),1))))
  c=R_(ex(0,.012,0)); e=c+(Q@sc.nrm(ex(*v)))*.42; z=sc.nrm(c-e); u=Q@ex(0,0,-1); y=sc.nrm(u-z*(u@z)); return preview.render(it,e,np.stack([np.cross(y,z),y,z],axis=1),size=(1032,432),fov=26,squash=np.ones(3),label='side '+str(v))
imgs=[]
for nm,a,r in (POSES[:1] if globals().get('HOLD_ONLY') else POSES):
  imgs+=[shot(a,r),shot(a,r,zoom=True)]
if globals().get('HOLD_ONLY'): imgs+=[side((-1,.15,-.35)),side((1,.15,-.35))]
LB.sheet(imgs,2).save(r'C:/Users/jhouser/OneDrive - Boston Light Source/Desktop/CODE/Smoker/.work/packlab/poses.png')
