# p14: Joel's still (2026-11-30): logo DOWN on an upturned palm, lid UP, open top toward the eye, fingers forward along the pack and
# curled up round its far (bottom) end; thumb along a side. Rolls with the lid up; fit with pads on the bottom end (fingers) and a side (thumb).
from PIL import Image
CURL={1:(15,25,20),2:(55,65,45),3:(55,65,45),4:(55,65,45),5:(55,65,45)}
def seed(P,Q,zc,hi):
    pal=rig.dir_to_cam(Q[:,1]); f=rig.dir_to_cam(Q[:,2]); f=sc.nrm(f-pal*(f@pal))
    return choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y0,zc))-f*.035,f,pal,sc.nrm(ex(*hi)),dict(CURL),{},10.)
def fit_end(h0,P,Q):
    lo,hi_=-.03,.05
    for _ in range(10):
        m=(lo+hi_)/2; g=clear(sc.with_(h0,move=tuple(-h0.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
    h0=sc.with_(h0,move=tuple(-h0.palmar*hi_)); pos,R=to_pack(h0,P,Q)
    skin=SL.at(dict(h0.curls),{},h0.thumb_y,pos,R)
    th=skin[F.NAMES[1]+'3'][0].mean(0); xs=1 if th[0]>0 else -1   # the thumb's side
    pads=[(2,ex(-.012*xs,(pk.Y0+pk.Y1)/2,pk.Z1),ex(0,0,1),BODYP,.0004),(3,ex(.0,(pk.Y0+pk.Y1)/2,pk.Z1),ex(0,0,1),BODYP,.0004),
          (4,ex(.012*xs*-1+0,(pk.Y0+pk.Y1)/2+.002,pk.Z1),ex(0,0,1),BODYP,.0004),(1,ex(pk.X1 if xs>0 else pk.X0,pk.Y0+.012,.005),ex(xs,0,0),BODYP,.0003)]
    clr=[(BODYP,()),(LID85,())]
    def armc(p,Rm):
        h=from_pack(dict(pos=p,R=Rm,curls=dict(h0.curls),spreads={},ty=h0.thumb_y),P,Q,h0.hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-20)*.08,max(0,w[1]-15)*.08]
    s=F.solve(SL,pos,R,dict(h0.curls),{},h0.thumb_y,(1,2,3,4,5),pads,clr,attract=[('palm',BODYP)],iters=45,pad_w=.4,all_gloves=.0012,move=.6,arm=armc)
    s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=45,pad_w=.4,all_gloves=.0009,near=s,move=.3,arm=armc)
    best=(9e9,None)
    for hi in [tuple(h0.hint),(-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3),(-.8,-.6,.6)]:
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); cc=comfort2(g)[0]
        if cc<best[0]: best=(cc,g)
    return s,best[1]
done=[]
for r in (160,170,180,190,200):
    P,Q=pack_frame(r); lidn=rig.dir_to_cam(Q[:,1])
    for zc in (-.012,.0):
        bb=None
        for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-1,-.5,-.4),(-.8,-.6,.6)):
            h0=seed(P,Q,zc,hi); c=comfort2(h0)[0]
            if bb is None or c<bb[0]: bb=(c,h0)
        s,h=fit_end(bb[1],P,Q); cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
        sc_=b+2*max(0,b-24)+2*max(0,abs(w[1])-18)+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for _,m in s['pads'].values())
        print(f'roll {r} palm at z {zc}: score {sc_:.0f} bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | lid normal cam {np.round(lidn,2)} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]} | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
        done.append((sc_,r,zc,s,h,P,Q))
done.sort(key=lambda d:d[0]); IM=[]
for sc_,r,zc,s,h,P,Q in done[:2]: IM+=views3(h,P,Q,f'7 logo down on the palm, lid up: roll {r}, score {sc_:.0f}')
sc_,r,zc,s,h,P,Q=done[0]; hb=sc.with_(h,move=tuple(rig.dir_to_cam(ax)*.05*np.linalg.norm(SQv)/np.sqrt(3)))
IM+=views3(hb,P+ax*.05,Q,'8 pack drawn off, the cigarette stays in the lips')[:1]
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still.png').convert('RGB') if os.path.exists('H:/SPTMods/Smoker/.work/pass9/ref/joel_still.png') else None
if gi is None:
    g=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/start_ref.gif'); g.seek(62); gi=g.convert('RGB').crop((40,25,380,215))
gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=d[0],roll=d[1],zc=d[2],fit=d[3],h=d[4],P=d[5],Q=d[6]) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_palmup.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_palmup.png'); print('saved')
