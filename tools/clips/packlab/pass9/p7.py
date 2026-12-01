# p7: refine p5's hand-under-the-pack seeds (pack_under.pkl: roll, h, P, Q) with the skin solver.
# Pads: each fingertip's nearest surface point (pushed onto it), palm attracted, cleared off body and open lid on every glove.
# Stays near the seed (its wrist was good). Renders the FP view and an orbit view from the left.
import packfit as F
from scipy.spatial.transform import Rotation as Rot_
ex=lambda *v: np.array(v,float)
LID85=F.prism(pk.lid_hull(85)); BODYP=F.prism(pk.BODY)
def comfort(h):
    w=np.abs(style.wrist('L',h)); b=style.wrist_bend('L',h)
    el=float(h.pos[1]-rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[1])[1])*100
    return b+2*max(0,b-24)+2*max(0,w[1]-18)+max(0,w[2]-38)+2*max(0,10-el),b,w,el
def to_pack(h,P,Q):
    p0=rig.to_root(h.pos); pr=preview.q2m(choreo.palm_rotation(rig,h.fingers,h.palmar)); return Q.T@(p0-P),Q.T@pr
def from_pack(r,P,Q,hint):
    h=style.hand_from_palm('L',P+Q@r['pos'],choreo.q_from_m(Q@r['R']),r['curls'],r['spreads'],r['ty'],hint); return sc.with_(h,thumb_y=r['ty'])
def surf(p):
    # nearest point on the body box and its outward normal (pack frame), the box faces only
    lo,hi=ex(pk.X0,pk.Y0,pk.Z0),ex(pk.X1,pk.Y1,pk.Z1); q=np.clip(p,lo,hi); d=np.r_[q-lo,hi-q]; i=int(np.argmin(d)); n=np.zeros(3)
    ax_=i%3; n[ax_]=-1 if i<3 else 1; q[ax_]=lo[ax_] if i<3 else hi[ax_]; return q,n
NM={1:'thumb',2:'index',3:'middle',4:'ring',5:'little'}
seeds=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_under.pkl','rb'))
out=[]
def orbit(pose,h,P,Q,deg=75,dist=2.6):
    cp,a_=preview.camera(pose,0,rig.rest); piv=(P+Q@ex(0,(pk.Y0+pk.Y1)/2,0))*np.asarray(choreo.SQ,float)
    up=a_[:,1]; Rm=Rot_.from_rotvec(sc.nrm(up)*np.radians(deg)).as_matrix(); return piv+Rm@(cp-piv)*dist,Rm@a_
def views(h,P,Q,label,back=0.):
    pp=(P+ax*back,choreo.q_from_m(Q)); row=base.copy(); choreo.write_frame(rig,idx,row,{'L':h,'R':RLOW},{},{})
    choreo.write_frame(rig,idx,row,{},{'cigarette':(lpos,lq)},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); S=q_['cigarette'][2]; it=scene0.items(verts,q_,show=['cigarette'])+pack_items(pp,Q,85)[:2]+fillers(pp,Q,S)
    cp,a_=preview.camera(pose,0,rig.rest); A=preview.render(it,cp,a_,label=label)
    oc,oa=orbit(pose,h,P,Q); B=preview.render(it,oc,oa,label=label+' (from the left)')
    return [A,B]
IM=[]
for roll,h0,P,Q in seeds:
    pos,R=to_pack(h0,P,Q); skin=SL.at(dict(h0.curls),dict(h0.spreads),h0.thumb_y,pos,R)
    pads=[]
    for d in (1,2,3,4):
        tip=skin[NAMES_[d]+'3'][0] if 'NAMES_' in globals() else skin[F.NAMES[d]+'3'][0]
        c=tip[np.argmin(BODYP(tip))]; q,n=surf(c); pads.append((d,q,n,BODYP,.0004))
    clr=[(BODYP,()),(LID85,())]
    s=F.solve(SL,pos,R,dict(h0.curls),dict(h0.spreads),h0.thumb_y,(1,2,3,4,5),pads,clr,attract=[('palm',BODYP)],iters=40,pad_w=.3,all_gloves=.0012,
              near=dict(pos=pos,R=R),move=.5)
    s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=45,pad_w=.3,all_gloves=.0010,near=s,move=.3)
    best=(9e9,None)
    for hi in [tuple(h0.hint)]+[(-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3)]:
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); cc=comfort(g)[0]
        if cc<best[0]: best=(cc,g)
    h=best[1]; cf,b,w,el=comfort(h)
    gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    eye=float(np.linalg.norm(style.hand_points_cam('L',h),axis=1).min())*100
    print(f'roll {roll}: seed pads {[(NM[p[0]],np.round(p[1]*1000).astype(int).tolist(),p[2].astype(int).tolist()) for p in pads]}')
    print(f'   fit cost {s["cost"]:.2f} pads(depth,miss mm) {s["pads"]} deepest {s["deepest"]} | wrist bend {b:.0f} [flex,side,twist] {[int(x) for x in w]} elbow below palm {el:.1f} cm',
          f'| default glove {gd:.1f} mm worst {gl:.1f} mm | touch {{k:round(v,1) for k,v in touch(h,P,Q).items()}} | eye {eye:.1f} cm'.replace('{{k:round(v,1) for k,v in touch(h,P,Q).items()}}',str({k:round(v,1) for k,v in touch(h,P,Q).items()})))
    out.append(dict(roll=roll,fit=s,h=h,P=P,Q=Q)); IM+=views(h,P,Q,f'7 under, roll {roll} (skin fit)')
pickle.dump(out,open('H:/SPTMods/Smoker/.work/pass9/pack_under3.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_under3.png'); print('saved')
