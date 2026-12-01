SQv=np.asarray(choreo.SQ,float)
def fillers(pp,Q,S):
    q=choreo.q_from_m(Q); out=[]
    for i in range(20):
        if i==pk.DRAW_SLOT if hasattr(pk,'DRAW_SLOT') else i==3: continue
        rw,j,n=(0,i,7) if i<7 else (1,i-7,6) if i<13 else (2,i-13,7)
        c=np.array([(j-(n-1)/2)*pk.PITCH,(pk.Y0+pk.Y1)/2+(rw-1)*pk.ROW_PITCH,pk.TOP_Z])
        T=(pp[0]+Q@c-rigfk.qrot(q,preview.cig_local(q,(0,0,0))))*SQv
        for owner,name,v,tri,color in scene0.parts:
            if owner!='cigarette' or name in ('Ash','Ember','Scorch'): continue
            m=preview.trs(T,q,S); vv=preview.cig_local(q,v); out.append(((m[:3,:3]@vv.T).T+m[:3,3],tri,np.tile(color,(len(tri),1))))
    return out
print('parts',[n for o,n,*_ in scene0.parts if o=='cigarette'])
def draw3(L,R,lid,popped,label,lips=False,cig_hidden=False):
    pp=ps.pack_pose(L); Q=preview.q2m(pp[1]); q=choreo.q_from_m(Q)
    cig=(lpos,lq) if lips else (pp[0]+Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-popped])-rigfk.qrot(q,preview.cig_local(q,(0,0,0))),q)
    row=base.copy(); choreo.write_frame(rig,idx,row,{'L':L,'R':R},{},{}); choreo.write_frame(rig,idx,row,{},{'cigarette':cig},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); S=q_['cigarette'][2]
    if not lips: print(label,'T check',np.round(q_['cigarette'][0]-cig[0]*SQv,5))
    it=scene0.items(verts,q_,show=['cigarette'])+pack_items(pp,Q,0 if lid<=3 else lid)[:2]+(fillers(pp,Q,S) if lid>3 else [])
    if lid<=3: it=scene0.items(verts,q_,show=['cigarette'])+pack_items(pp,Q,lid)[:2]
    cp,a_=preview.camera(pose,0,rig.rest); return preview.render(it,cp,a_,label=label)
# --- the hand under the pack at the mouth
BODYL=packfit.prism(pk.BODY); LIDL=packfit.prism(pk.lid_hull(85))
VLk=lambda h,k: pr_.verts({'L':h})[k][np.char.startswith(lab_[k],'L')]
def pack_frame(r):
    b=np.cross(ax,[0,1.,0.]); b/=np.linalg.norm(b); b=sc.rodrigues(b,ax,r); Q=np.stack([b,np.cross(ax,b),ax],1); return fil-Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP]),Q
def clear(h,P,Q,ks=(RF,)):
    g=9.
    for k in ks:
        V=(VLk(h,k)-P)@Q; g=min(g,float(min(BODYL(V).min(),LIDL(V).min())))
    return g
def touch(h,P,Q):
    V=(VLk(h,RF)-P)@Q; lb=lab_[RF][np.char.startswith(lab_[RF],'L')]; d=BODYL(V); return {f:float(d[np.char.startswith(lb,'L'+f)].min())*1000 for f in ('palm','thumb','index','middle','ring','little')}
WRAP={1:(10,20,15),2:(35,45,30),3:(38,48,30),4:(42,50,30),5:(45,50,30)}
cands=[]
for r in range(0,360,20):
    P,Q=pack_frame(r); qr=choreo.q_from_m(Q)
    for face in (1,-1):
        n_root=Q[:,1]*face; n=rig.dir_to_cam(n_root)
        if n[1]>-.45: continue
        for along in (0,1):
            for sgn in (1,-1):
                f_root=(Q[:,0] if along==0 else Q[:,2])*sgn; f=rig.dir_to_cam(f_root); pal=-n; f=sc.nrm(f-pal*(f@pal))
                for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4)):
                    spot=P+Q@np.array([0,pk.Y1 if face>0 else pk.Y0,.02])
                    h=sc.Hand(rig.to_cam(spot)-pal*.03-f*.035,f,pal,sc.nrm(np.array(hi)),dict(WRAP),{},10.)
                    w=np.abs(style.wrist('L',h)); b=style.wrist_bend('L',h); el=float(h.pos[1]-rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[1])[1])*100
                    cands.append((b+max(0,w[1]-18)+.5*max(0,w[2]-60)+2*max(0,10-el),r,face,along,sgn,h,P,Q))
cands.sort(key=lambda c:c[0]); print('best arms',[(round(c[0]),c[1],c[2],c[3],c[4]) for c in cands[:8]])
done=[]
for c in cands:
    if len(done)>=3: break
    if any(c[1]==d[1] and c[3]==d[3] for d in done): continue
    _,r,face,along,sgn,h,P,Q=c
    lo,hi_=-.02,.06
    for _ in range(9):
        m=(lo+hi_)/2; g=clear(sc.with_(h,move=tuple(-h.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
    h=sc.with_(h,move=tuple(-h.palmar*hi_)); 
    rng=np.random.default_rng(1)
    def cst(q):
        t=touch(q,P,Q); g=clear(q,P,Q,(RF,0)); w=np.abs(style.wrist('L',q)); b=style.wrist_bend('L',q); el=float(q.pos[1]-rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(q.pos),choreo.palm_rotation(rig,q.fingers,q.palmar),q.hint)[1])[1])*100
        return b+max(0,w[1]-18)+.5*max(0,w[2]-60)+2*max(0,10-el)+3000*max(0,.0005-g)+.6*sum(max(0,t[k]-2) for k in ('palm','index','middle','ring','thumb'))
    cc=cst(h)
    for i in range(160):
        u=1-.85*i/160; cu={d:tuple(np.clip(np.array(h.curls[d])+rng.normal(size=3)*6*u,0,90)) for d in h.curls}
        g=sc.with_(sc.turned(h,flex=rng.normal()*4*u,dev=rng.normal()*4*u,twist=rng.normal()*4*u,move=rng.normal(size=3)*.004*u),curls=cu); b=cst(g)
        if b<cc: cc,h=b,g
    done.append((cc,r,face,along,sgn,h,P,Q))
    print('roll',r,'face',face,'fingers',('across','along')[along],sgn,'cost',round(cc,1),'bend',round(style.wrist_bend('L',h)),[int(x) for x in style.wrist('L',h)],'clear mm',round(clear(h,P,Q,range(len(pr_.hands)))*1000,1),{k:round(v,1) for k,v in touch(h,P,Q).items()},'eye',round(float(np.linalg.norm(style.hand_points_cam('L',h),axis=1).min())*100,1))
def lips_draw(h,P,Q,label,back=0.):
    # the pack's pose is P,Q; ps.pack_pose(h) would re-derive it from the old hold, so pass it directly
    pp=(P+ax*back,choreo.q_from_m(Q)); row=base.copy(); choreo.write_frame(rig,idx,row,{'L':sc.with_(h,move=tuple(rig.dir_to_cam(ax)*back*np.linalg.norm(SQv)/np.sqrt(3))),'R':RLOW},{},{})
    choreo.write_frame(rig,idx,row,{},{'cigarette':(lpos,lq)},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); S=q_['cigarette'][2]; it=scene0.items(verts,q_,show=['cigarette'])+pack_items(pp,Q,85)[:2]+fillers(pp,Q,S); cp,a_=preview.camera(pose,0,rig.rest); return preview.render(it,cp,a_,label=label)
UND=[]
for d in done:
    UND+=[lips_draw(d[5],d[6],d[7],f'7 under, roll {d[1]}'),]
pickle.dump([(d[1],d[5],d[6],d[7]) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_under.pkl','wb'))
LB.sheet(UND+[draw3(H,RNEAR,85,pk.RAISE,'4 (fillers now the real model)')],2).save('H:/SPTMods/Smoker/.work/pass9/pack_under.png')
