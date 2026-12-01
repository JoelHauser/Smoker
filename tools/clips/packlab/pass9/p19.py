# p19: Joel's still 2, read again: palm DOWN on the pack's top face (back, lid side), its far half; fingers RIGHT, curled down round the
# right edge; thumb on the left edge; forearm across from the left at hand height (elbow out left). Lid up, open top toward the mouth.
HOLD={1:(15,25,20),2:(50,55,35),3:(52,58,35),4:(55,60,38),5:(58,60,40)}
def fit_top(h0,P,Q,sx):
    lo,hi_=-.03,.06
    for _ in range(10):
        m=(lo+hi_)/2; g=clear(sc.with_(h0,move=tuple(-h0.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
    h0=sc.with_(h0,move=tuple(-h0.palmar*hi_)); pos,R=to_pack(h0,P,Q)
    xe,xn=(pk.X1,pk.X0) if sx>0 else (pk.X0,pk.X1); yd=pk.Y0+.009
    pads=[(2,ex(xe,yd,.004),ex(sx,0,0),BODYP,.0004),(3,ex(xe,yd,.021),ex(sx,0,0),BODYP,.0004),(4,ex(xe,yd+.002,.037),ex(sx,0,0),BODYP,.0004),
          (1,ex(xn,pk.Y0+.012,.010),ex(-sx,0,0),BODYP,.0003)]
    clr=[(BODYP,()),(LID85,())]
    def armc(p,Rm):
        h=from_pack(dict(pos=p,R=Rm,curls=dict(h0.curls),spreads={},ty=h0.thumb_y),P,Q,h0.hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-22)*.1,max(0,w[1]-18)*.1,max(0,w[2]-60)*.05]
    best_s=None
    for zf in (1,-1):   # index nearer the top end or the bottom end
        pd=[(d,ex(c[0],c[1],c[2]*zf),n,s_,pr) for d,c,n,s_,pr in pads]
        s=F.solve(SL,pos,R,dict(h0.curls),{},h0.thumb_y,(1,2,3,4,5),pd,clr,attract=[('palm',BODYP)],iters=45,pad_w=.4,all_gloves=.0012,move=.6,arm=armc)
        s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pd,clr+clr,attract=[('palm',BODYP)],iters=45,pad_w=.4,all_gloves=.0009,near=s,move=.3,arm=armc)
        if best_s is None or s['cost']<best_s['cost']: best_s=s
    return best_s
HINTS=((-1,-.15,.1),(-1,-.3,-.1),(-1,0,.3),(-.9,-.45,.1))
done=[]
for r in (170,180,190):
    P,Q=pack_frame(r)
    for sx in (1,):
        pal=rig.dir_to_cam(-Q[:,1]); f=rig.dir_to_cam(Q[:,0]*sx); f=sc.nrm(f-pal*(f@pal))
        for hi in HINTS[:2]:
            h0=choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y1,.018))-f*.035,f,pal,sc.nrm(ex(*hi)),dict(HOLD),{},10.)
            s=fit_top(h0,P,Q,sx); best=(9e9,None)
            for hh in HINTS:
                g=from_pack(s,P,Q,sc.nrm(ex(*hh))); b=style.wrist_bend('L',g); w=np.abs(style.wrist('L',g)); el=comfort2(g)[3]
                cc=b+2*max(0,b-24)+2*max(0,w[1]-18)+1.5*max(0,el-10)
                if cc<best[0]: best=(cc,g)
            h=best[1]; cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
            sc_=best[0]+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for _,m in s['pads'].values())+30*max(0,.5-knuckles_up(h))
            print(f'roll {r} seed hint {hi}: score {sc_:.0f} knuckles up {knuckles_up(h):.2f} bend {b:.0f} [flex,side,twist] {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]}')
            done.append((sc_,r,s,h,P,Q))
done.sort(key=lambda d:d[0]); IM=[]
for sc_,r,s,h,P,Q in done[:2]: IM+=views3(h,P,Q,f'7 palm on top, knuckles up, forearm from the left: roll {r}, score {sc_:.0f}')
from PIL import Image
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=d[0],roll=d[1],fit=d[2],h=d[3],P=d[4],Q=d[5]) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_top.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_top.png'); print('saved')
