CUR,SPR=SP[(32,36,20)]
cl=[]; 
h_ref=sc.with_(h0,curls=CUR,spreads=SPR)
M=preview.q2m(choreo.palm_rotation(rig,h_ref.fingers,h_ref.palmar)); p0=rig.to_root(h_ref.pos)
VR=pr_.verts({'R':h_ref})
RS=[]
for k,v in enumerate(VR):
    m=np.char.startswith(lab_[k],'R'); RS.append(((v[m]-p0)@M,lab_[k][m]))
LT=[]
for k,v in enumerate(VL):
    m=np.char.startswith(lab_[k],'L'); N=contact.vertex_normals(v,pr_.hands[k].tris)[m]; LT.append((cKDTree(v[m]),v[m],N))
GL=sorted({RF,0,len(VL)-1})
cg=props['cigarette']; ca=np.array([rig.to_cam(choreo.cig_point(cg[1],cg[2],(0,0,z))) for z in np.linspace(0,.0825,12)])
def place(h,k): 
    R=preview.q2m(choreo.palm_rotation(rig,h.fingers,h.palmar)); return RS[k][0]@R.T+rig.to_root(h.pos)
def left_gap(h,k):
    P=place(h,k)[::2]; tr,pt,n=LT[k]; d,j=tr.query(P,distance_upper_bound=.06); ok=np.isfinite(d)
    if not ok.any(): return .06
    s=((P[ok]-pt[j[ok]])*n[j[ok]]).sum(1); return float(np.where((s<0)&(d[ok]<.025),-d[ok],d[ok]).min())
def ev(h):
    P=place(h,RF); C=(P*choreo.SQ-rig.cam_pos)@rig.cam_axes; l=RS[RF][1]
    df=np.linalg.norm(C-flame,axis=1); dc=np.linalg.norm(C[:,None]-ca[None],axis=2).min()
    n=np.linalg.norm(C,axis=1); near=n.min(); fl=np.linalg.norm(flame)
    ang=np.degrees(np.arccos(np.clip((C@flame)/(n*fl),-1,1))); occ=ang[n<fl+.004].min() if (n<fl+.004).any() else 40
    d=C-flame; r=np.linalg.norm(d,axis=1); u=d[r<.13]/r[r<.13][:,None]
    cov=sum((u@w).max()>np.cos(np.radians(7)) for w in DIR)/len(DIR) if len(u) else 0
    return dict(flame=df.min()*1000,cig=dc*1000,near=near*100,occ=occ,cov=cov*100,left=min(left_gap(h,k) for k in GL)*1000)
DIR=[np.array([np.cos(e)*np.sin(a),np.sin(e),np.cos(e)*np.cos(a)]) for a in np.radians(range(0,360,20)) for e in np.radians((-15,0,15,30))]; DIR=[w for w in DIR if w[2]>-.35]
def mk(yaw,pit,tl,rl,pos,hint):
    f=sc.nrm(np.array([-np.cos(np.radians(pit))*np.cos(np.radians(yaw)),np.sin(np.radians(pit)),np.cos(np.radians(pit))*np.sin(np.radians(yaw))]))
    p=np.array([0,0,-1.]); p=sc.nrm(p-f*(p@f)); p=sc.rodrigues(p,f,rl); return sc.Hand(np.array(pos),f,p,hint,dict(CUR),dict(SPR))
pool=[]
for yaw,pit,rl in itertools.product((-10,10,30),(0,15,30,45),(-30,-10,10,30)):
    for hint in ((.6,-.8,.1),(.85,-.5,-.1)):
        h=mk(yaw,pit,0,rl,(.09,-.05,.21),hint); w=np.abs(style.wrist('R',h)); b=style.wrist_bend('R',h)
        pool.append((max(0,b-35)*1.5+max(0,w[0]-50)+2*max(0,w[1]-20)+max(0,w[2]-75)+.25*abs(pit-12),yaw,pit,rl,hint,w,b))
pool.sort(key=lambda x:x[0]); 
for x in pool[:8]: print('arm',round(x[0],1),x[1:5],[int(a) for a in x[5]],round(x[6]))
got=[]
for c0,yaw,pit,rl,hint,w,b in pool[:26]:
    for x,y,z in itertools.product((.05,.07,.09,.11),(-.085,-.065,-.045,-.025),(.185,.205,.225,.245)):
        h=mk(yaw,pit,0,rl,(x,y,z),hint); e=ev(h)
        c=c0*1.0+4*max(0,24-e['flame'])+3*max(0,12-e['cig'])+12*max(0,1.0-e['left'])+.8*max(0,e['left']-6)+3*max(0,10-e['occ'])+6*max(0,11.5-e['near'])+.9*max(0,75-e['cov'])+.5*max(0,e['flame']-40)
        got.append((c,h,(yaw,pit,rl,x,y,z),e))
got.sort(key=lambda g:g[0])
def ref1(h):
    rng=np.random.default_rng(2); 
    def cst(h):
        w=np.abs(style.wrist('R',h)); b=style.wrist_bend('R',h); e=ev(h)
        return (max(0,b-35)*1.5+max(0,w[0]-50)+2*max(0,w[1]-20)+max(0,w[2]-75)+4*max(0,24-e['flame'])+3*max(0,12-e['cig'])+12*max(0,1.0-e['left'])+.8*max(0,e['left']-5)+3*max(0,10-e['occ'])+6*max(0,11.5-e['near'])+.9*max(0,78-e['cov'])+.5*max(0,e['flame']-40)+60*max(0,abs(float(h.fingers[1])-.2)-.2)),e
    c,e=cst(h)
    for i in range(160):
        u=1-.8*i/160; g=sc.turned(h,flex=rng.normal()*6*u,dev=rng.normal()*6*u,twist=rng.normal()*6*u,move=rng.normal(size=3)*.006*u); cg_,eg=cst(g)
        if cg_<c: c,h,e=cg_,g,eg
    return c,h,e
BEST=[]
for g in got:
    if len(BEST)>=6: break
    if any(np.dot(g[1].fingers,o[1].fingers)>.96 and np.linalg.norm(g[1].pos-o[1].pos)<.025 for o in BEST): continue
    BEST.append((None,g[1]));
FIN=[ref1(b[1]) for b in BEST]; FIN.sort(key=lambda x:x[0])
idx={(p,a):ix for p,a,ix in chans['smoker_start']}; base=build.base_row(rig,chans['smoker_start']); scene0.chans=chans['smoker_start']
def shot(R,label):
    row=base.copy(); rep=choreo.write_frame(rig,idx,row,{'R':R,'L':hands['L']},{},{}); poses={}
    for n,s in props.items():
        if s[0]=='hand':
            pp,q_=rep[s[1]]['palm_root']; poses[n]=choreo.attach(rig,pp,q_,*s[2])
        else: poses[n]=(s[1],s[2])
    choreo.write_frame(rig,idx,row,{},poses,{build.FLAG_PATHS[k]:v for k,v in flags.items()}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q=scene0.evaluate(row); cp,ax=preview.camera(pose,0,rig.rest)
    return preview.render(scene0.items(verts,q,show=['cigarette','lighter']),cp,ax,label=label)
for i,(c,h,e) in enumerate(FIN): print(i,round(c,1),'pos',np.round(h.pos*100,1),'f',np.round(h.fingers,2),'p',np.round(h.palmar,2),'wrist',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v),1) for k,v in e.items()})
LB.sheet([shot(h,str(i)) for i,(c,h,e) in enumerate(FIN)],3).save('H:/SPTMods/Smoker/.work/pass9/wrap1.png')
