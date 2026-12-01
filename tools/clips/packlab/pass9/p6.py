# p6: the left hand UNDER the pack at the mouth, fitted on the skin (packfit.solve), as in Joel's GIF:
# palm on the back face like a tray, fingers round one side edge, thumb on the other, front face (lid open) toward the eye.
# Needs p5's names (pack_frame, clear, touch, VLk, BODYL, LIDL, lips_draw, fillers, RLOW ...).
import packfit as F, itertools
X0,X1,Y0,Y1,Z0,Z1=pk.X0,pk.X1,pk.Y0,pk.Y1,pk.Z0,pk.Z1
ex=lambda *v: np.array(v,float)
LID85=F.prism(pk.lid_hull(85)); BODYP=F.prism(pk.BODY)
B0=SL.bones(dict(H.curls),{},H.thumb_y)
loc=lambda k: np.asarray(B0[k][0],float)
SIDE_L=sc.nrm(loc('index1')-loc('little1'))          # thumb side, hand-local
def comfort(h):
    w=np.abs(style.wrist('L',h)); b=style.wrist_bend('L',h)
    el=float(h.pos[1]-rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[1])[1])*100
    return b+2*max(0,b-24)+2*max(0,w[1]-18)+max(0,w[2]-38)+2*max(0,10-el),b,w,el
def to_pack(h,P,Q):
    p0=rig.to_root(h.pos); pr=preview.q2m(choreo.palm_rotation(rig,h.fingers,h.palmar)); return Q.T@(p0-P),Q.T@pr
def from_pack(r,P,Q,hint):
    h=style.hand_from_palm('L',P+Q@r['pos'],choreo.q_from_m(Q@r['R']),r['curls'],r['spreads'],r['ty'],hint); return sc.with_(h,thumb_y=r['ty'])
ZC=.014                                              # palm on the bottom half: the open lid stands off the back's top
cands=[]
for r in range(0,360,15):
    P,Q=pack_frame(r); c_cam=rig.to_cam(P+Q@ex(0,(Y0+Y1)/2,0)); front=rig.dir_to_cam(-Q[:,1])
    if float(front@-sc.nrm(c_cam))<.35: continue        # the front (and the open top) must face the eye
    if rig.dir_to_cam(Q[:,1])[1]>-.3: continue          # the back faces down: the palm is under it
    for sx in (1,-1):
        pal=rig.dir_to_cam(-Q[:,1]); f=rig.dir_to_cam(Q[:,0]*sx)
        for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3)):
            h=choreo.Hand(rig.to_cam(P+Q@ex(0,Y1,ZC))-f*.035,f,pal,sc.nrm(ex(*hi)),dict(H.curls),{},H.thumb_y)
            c=comfort(h)[0]; cands.append((c,r,sx,h,P,Q))
cands.sort(key=lambda c:c[0]); print('arm comfort, best',[(round(c[0]),c[1],c[2]) for c in cands[:10]])
done=[]; t0=time.time()
for c0,r,sx,h,P,Q in cands:
    if len(done)>=4: break
    if any(abs(((r-d['roll'])+180)%360-180)<30 and sx==d['sx'] for d in done): continue
    pos,R=to_pack(h,P,Q); th=float((R@SIDE_L)[2]); zt=1 if th>0 else -1   # which end of the pack the thumb side is toward
    xe,xn=(X1,X0) if sx>0 else (X0,X1)
    pads=[(2,ex(xe,Y0+.008,ZC-.020*zt),ex(sx,0,0),BODYP,.0004),(3,ex(xe,Y0+.008,ZC-.002*zt),ex(sx,0,0),BODYP,.0004),
          (4,ex(xe,Y0+.009,ZC+.016*zt),ex(sx,0,0),BODYP,.0004),(1,ex(xn,Y0+.010,ZC+.026*zt),ex(-sx,0,0),BODYP,.0003)]
    clr=[(BODYP,()),(LID85,())]
    curls={**H.curls,2:(45,55,35),3:(45,55,35),4:(45,55,35),5:(50,60,40)}
    try:
        s=F.solve(SL,pos+R@ex(0,-.02,0)*0,R,curls,{},H.thumb_y,(1,2,3,4,5),pads,clr,attract=[('palm',BODYP)],iters=40,pad_w=.2,all_gloves=.0012)
        s=F.solve(SL,s['pos'],s['R'],s['curls'],{},s['ty'],(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=45,pad_w=.2,all_gloves=.0010,near=s)
    except Exception as e:
        print('solve failed',r,sx,e); continue
    hh=from_pack(s,P,Q,h.hint)
    best=(comfort(hh)[0],hh.hint)
    for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3)):
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); cc=comfort(g)[0]
        if cc<best[0]: best=(cc,g.hint)
    hh=from_pack(s,P,Q,best[1]); cf,b,w,el=comfort(hh)
    gl=clear(hh,P,Q,range(len(pr_.hands)))*1000; gd=clear(hh,P,Q,(RF,))*1000
    eye=float(np.linalg.norm(style.hand_points_cam('L',hh),axis=1).min())*100
    ov=choreo.solve_arm(rig,'L',rig.to_root(hh.pos),choreo.palm_rotation(rig,hh.fingers,hh.palmar),hh.hint)[3]
    d=dict(roll=r,sx=sx,zt=zt,fit=s,h=hh,P=P,Q=Q,comfort=cf)
    done.append(d)
    print(f'roll {r} fingers round {"+x" if sx>0 else "-x"} edge, thumb toward {"bottom" if zt>0 else "top"}: cost {s["cost"]:.2f} pads(depth,miss mm) {s["pads"]} deepest {s["deepest"]}',
          f'| wrist bend {b:.0f} [flex,side,twist] {[int(x) for x in w]} elbow below palm {el:.1f} cm overreach {bool(ov)} | default glove {gd:.1f} mm, worst glove {gl:.1f} mm | eye {eye:.1f} cm | {time.time()-t0:.0f}s')
done.sort(key=lambda d:d['comfort']+5*max(0,-clear(d['h'],d['P'],d['Q'],range(len(pr_.hands)))*1000-2))
pickle.dump([dict(roll=d['roll'],sx=d['sx'],fit=d['fit'],h=d['h'],P=d['P'],Q=d['Q']) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_under2.pkl','wb'))
IM=[]
for d in done:
    IM+=[lips_draw(d['h'],d['P'],d['Q'],f"7 under, roll {d['roll']}, fingers {'+x' if d['sx']>0 else '-x'}"),lips_draw(d['h'],d['P'],d['Q'],f"8 drawn off 5 cm",back=.05)]
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_under2.png'); print('saved', len(done))
