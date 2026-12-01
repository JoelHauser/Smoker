# p9: the pack pitched more upright under the chin (its top toward the mouth from below, as in Joel's GIF: the eye sees the filters
# and the lid), the hand under it with the forearm low. Pitch 0 = p5..p8 (pack along the cigarette's smoking angle).
# Per pitch: p5's arm search over roll / face / finger direction, then the skin fit (p7), ranked; FP + from-the-left stills.
ac=rig.dir_to_cam(ax); print('pack axis in camera (x right, y up, z fwd?)',np.round(ac,2),'lips filter cam',np.round(rig.to_cam(fil)*100,1))
def axis_pitched(pitch):
    # turn the axis about the camera's x toward straight down (cam -y), keeping its sideways part
    a=sc.rodrigues(ac,ex(1,0,0),-pitch) if (sc.rodrigues(ac,ex(1,0,0),-pitch)[1]<ac[1]) else sc.rodrigues(ac,ex(1,0,0),pitch)
    return rig.dir_to_root(a)
def frame2(axr,r):
    b=np.cross(axr,[0,1.,0.]); b/=np.linalg.norm(b); b=sc.rodrigues(b,axr,r); Q=np.stack([b,np.cross(axr,b),axr],1)
    return fil-Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP]),Q
def comfort2(h):
    w=np.abs(style.wrist('L',h)); b=style.wrist_bend('L',h)
    el=float(h.pos[1]-rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[1])[1])*100
    eye=float(np.linalg.norm(style.hand_points_cam('L',h),axis=1).min())*100
    return b+2*max(0,b-24)+2*max(0,w[1]-18)+max(0,w[2]-38)+1.5*max(0,el-14)+1.5*max(0,3-el)+2*max(0,13-eye),b,w,el,eye
WRAP={1:(10,20,15),2:(35,45,30),3:(38,48,30),4:(42,50,30),5:(45,50,30)}
def search(axr):
    cands=[]
    for r in range(0,360,20):
        P,Q=frame2(axr,r)
        for face in (1,-1):
            n=rig.dir_to_cam(Q[:,1]*face)
            if n[1]>-.35: continue
            for along in (0,1):
                for sgn in (1,-1):
                    f=rig.dir_to_cam((Q[:,0] if along==0 else Q[:,2])*sgn); pal=-n; f=sc.nrm(f-pal*(f@pal))
                    for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-1,-.5,-.4)):
                        spot=P+Q@np.array([0,pk.Y1 if face>0 else pk.Y0,.02])
                        h=choreo.Hand(rig.to_cam(spot)-pal*.03-f*.035,f,pal,sc.nrm(np.array(hi)),dict(WRAP),{},10.)
                        cands.append((comfort2(h)[0],r,face,along,sgn,h,P,Q))
    cands.sort(key=lambda c:c[0]); return cands
def fit(h0,P,Q):
    pos,R=to_pack(h0,P,Q); lo,hi_=-.03,.05
    for _ in range(10):   # palm onto the face: slide along the palm normal until the default glove clears
        m=(lo+hi_)/2; g=clear(sc.with_(h0,move=tuple(-h0.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
    h0=sc.with_(h0,move=tuple(-h0.palmar*hi_)); pos,R=to_pack(h0,P,Q)
    skin=SL.at(dict(h0.curls),dict(h0.spreads),h0.thumb_y,pos,R); pads=[]
    for d in (1,2,3,4):
        tip=skin[F.NAMES[d]+'3'][0]; c=tip[np.argmin(BODYP(tip))]; q,n=surf(c); pads.append((d,q,n,BODYP,.0004))
    clr=[(BODYP,()),(LID85,())]
    def armc(p,Rm):
        h=from_pack(dict(pos=p,R=Rm,curls=dict(h0.curls),spreads={},ty=h0.thumb_y),P,Q,h0.hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-20)*.08,max(0,w[1]-15)*.08,max(0,w[2]-35)*.05]
    s=F.solve(SL,pos,R,dict(h0.curls),{},h0.thumb_y,(1,2,3,4,5),pads,clr,attract=[('palm',BODYP)],iters=40,pad_w=.3,all_gloves=.0012,near=dict(pos=pos,R=R),move=.5,arm=armc)
    s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=45,pad_w=.3,all_gloves=.0009,near=s,move=.3,arm=armc)
    best=(9e9,None)
    for hi in [tuple(h0.hint),(-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3)]:
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); cc=comfort2(g)[0]
        if cc<best[0]: best=(cc,g)
    return s,best[1]
def views2(h,P,Q,label):
    q=choreo.q_from_m(Q); pp=(P,q); cig=(P+Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP])-rigfk.qrot(q,preview.cig_local(q,(0,0,0))),q)
    row=base.copy(); choreo.write_frame(rig,idx,row,{'L':h,'R':RLOW},{},{})
    choreo.write_frame(rig,idx,row,{},{'cigarette':cig},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); S=q_['cigarette'][2]; it=scene0.items(verts,q_,show=['cigarette'])+pack_items(pp,Q,85)[:2]+fillers(pp,Q,S)
    cp,a_=preview.camera(pose,0,rig.rest); oc,oa=orbit(pose,h,P,Q)
    return [preview.render(it,cp,a_,label=label),preview.render(it,oc,oa,label=label+' (from the left)')]
IM=[]; KEEP={}; t0=time.time()
for pitch in (0,15,30,45):
    axr=axis_pitched(pitch); cands=search(axr); done=[]
    for c in cands:
        if len(done)>=2: break
        if any(abs(((c[1]-d[0])+180)%360-180)<40 for d in done): continue
        s,h=fit(c[5],c[6],c[7]); P,Q=c[6],c[7]
        cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
        score=cf+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for _,m in s['pads'].values())
        done.append((c[1],score,s,h,P,Q))
        print(f'pitch {pitch} roll {c[1]} face {c[2]} fingers {("across","along")[c[3]]}{c[4]}: score {score:.1f} | bend {b:.0f} {[int(x) for x in w]} elbow below palm {el:.1f} cm | eye {eye:.1f} cm | default {gd:.1f} worst {gl:.1f} mm | pads {s["pads"]} | {time.time()-t0:.0f}s')
    done.sort(key=lambda d:d[1]); r,score,s,h,P,Q=done[0]; KEEP[pitch]=dict(roll=r,fit=s,h=h,P=P,Q=Q,score=score)
    IM+=views2(h,P,Q,f'pitch {pitch}: roll {r}, score {score:.0f}')
pickle.dump(KEEP,open('H:/SPTMods/Smoker/.work/pass9/pack_under5.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_under5.png'); print('saved')
