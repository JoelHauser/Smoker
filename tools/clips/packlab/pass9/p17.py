# p17: Joel: "knuckles up" (2026-11-30). Candy-bar hold: palm on the pack's far (bottom) end, fingers curled OVER the top (the back
# face, lid side, up), thumb UNDER (front face, logo down). Lid up, open top toward the mouth. Knuckles-up checked in the camera.
CB={1:(20,25,20),2:(60,55,35),3:(60,58,35),4:(62,60,38),5:(65,60,40)}
def knuckles_up(h): return float(-np.asarray(h.palmar)[1])     # back of the hand's normal, camera up component
def fit_cb(h0,P,Q):
    lo,hi_=-.03,.06
    for _ in range(10):
        m=(lo+hi_)/2; g=clear(sc.with_(h0,move=tuple(-h0.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
    h0=sc.with_(h0,move=tuple(-h0.palmar*hi_)); pos,R=to_pack(h0,P,Q)
    zf=pk.Z1-.030; ym=(pk.Y0+pk.Y1)/2
    pads=[(2,ex(-.013,pk.Y1,zf),ex(0,1,0),BODYP,.0004),(3,ex(.0,pk.Y1,zf+.002),ex(0,1,0),BODYP,.0004),(4,ex(.013,pk.Y1,zf+.004),ex(0,1,0),BODYP,.0004),
          (1,ex(.0,pk.Y0,pk.Z1-.035),ex(0,-1,0),BODYP,.0003)]
    clr=[(BODYP,()),(LID85,())]
    def armc(p,Rm):
        h=from_pack(dict(pos=p,R=Rm,curls=dict(h0.curls),spreads={},ty=h0.thumb_y),P,Q,h0.hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-22)*.1,max(0,w[1]-18)*.1,max(0,w[2]-60)*.05,max(0,.5-knuckles_up(h))*2]
    best_s=None
    for flip in (1,-1):   # which side the index is on: solve both, keep the better
        pd=[(d,ex(c[0]*flip,c[1],c[2]),n,s_,pr) if d!=1 else (d,c,n,s_,pr) for d,c,n,s_,pr in pads]
        s=F.solve(SL,pos,R,dict(h0.curls),{},h0.thumb_y,(1,2,3,4,5),pd,clr,attract=[('palm',BODYP)],iters=45,pad_w=.4,all_gloves=.0012,move=.6,arm=armc)
        s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pd,clr+clr,attract=[('palm',BODYP)],iters=45,pad_w=.4,all_gloves=.0009,near=s,move=.3,arm=armc)
        if best_s is None or s['cost']<best_s['cost']: best_s=s
    s=best_s; best=(9e9,None)
    for hi in [tuple(h0.hint),(-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3),(-.8,-.6,.6)]:
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); cc=comfort2(g)[0]
        if cc<best[0]: best=(cc,g)
    return s,best[1]
done=[]
for r in (170,180,190):
    P,Q=pack_frame(r); pal=rig.dir_to_cam(-Q[:,2]); f=rig.dir_to_cam(Q[:,1]); f=sc.nrm(f-pal*(f@pal)); bb=None
    for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-1,-.5,-.4),(-.8,-.6,.6)):
        h0=choreo.Hand(rig.to_cam(P+Q@ex(0,(pk.Y0+pk.Y1)/2,pk.Z1))-f*.035,f,pal,sc.nrm(ex(*hi)),dict(CB),{},10.); c=comfort2(h0)[0]
        if bb is None or c<bb[0]: bb=(c,h0)
    s,h=fit_cb(bb[1],P,Q); cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    sc_=b+2*max(0,b-24)+2*max(0,abs(w[1])-18)+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for _,m in s['pads'].values())+30*max(0,.5-knuckles_up(h))
    print(f'roll {r}: score {sc_:.0f} knuckles up {knuckles_up(h):.2f} bend {b:.0f} [flex,side,twist] {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]} | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
    done.append((sc_,r,s,h,P,Q))
done.sort(key=lambda d:d[0]); IM=[]
for sc_,r,s,h,P,Q in done[:2]: IM+=views3(h,P,Q,f'7 candy bar, knuckles up: roll {r}, score {sc_:.0f}')
from PIL import Image
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=d[0],roll=d[1],fit=d[2],h=d[3],P=d[4],Q=d[5]) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_candybar.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_candybar.png'); print('saved')
