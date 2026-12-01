# p21: Joel: "a C grip": thumb opposing the fingers round the pack. Pack: p20's pitch 30 roll 190. Palm on top (back face), fingers
# round the right edge, THUMB round the left edge (weighted, a must), the hand yawed so the thumb can get there. Seeds: yaw x thumb spot.
from PIL import Image
L=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_low.pkl','rb')); B=[d for d in L if d['pitch']==30 and d['roll']==190][0]; P,Q=B['P'],B['Q']
clr=[(BODYP,()),(LID85,())]; yd=pk.Y0+.010
def armc_for(h0):
    def armc(p,Rm):
        h=from_pack(dict(pos=p,R=Rm,curls=dict(h0.curls),spreads={},ty=h0.thumb_y),P,Q,h0.hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-22)*.1,max(0,w[1]-18)*.1,max(0,w[2]-75)*.05,max(0,.6-knuckles_up(h))*2]
    return armc
CG={1:(10,30,30),2:(45,55,35),3:(48,58,35),4:(50,60,38),5:(55,60,40)}
res=[]
for yaw in (0,25,45):
    for tz in (-.015,.005,.025):
        pal=rig.dir_to_cam(-Q[:,1]); f=rig.dir_to_cam(sc.rodrigues(Q[:,0],Q[:,1],-yaw)); f=sc.nrm(f-pal*(f@pal))
        h0=choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y1,.015))-f*.03,f,pal,sc.nrm(ex(-1,-.3,-.1)),dict(CG),{},20.)
        lo,hi_=-.03,.06
        for _ in range(10):
            m=(lo+hi_)/2; g=clear(sc.with_(h0,move=tuple(-h0.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
        h0=sc.with_(h0,move=tuple(-h0.palmar*hi_)); pos,R=to_pack(h0,P,Q)
        pads=[(1,ex(pk.X0,yd,tz),ex(-1,0,0),BODYP,.0004),(2,ex(pk.X1,yd,tz+.000),ex(1,0,0),BODYP,.0004),(3,ex(pk.X1,yd,tz+.018),ex(1,0,0),BODYP,.0004),
              (4,ex(pk.X1,yd+.002,tz+.034),ex(1,0,0),BODYP,.0004)]
        try:
            s=F.solve(SL,pos,R,dict(h0.curls),{},h0.thumb_y,(1,2,3,4,5),pads,clr,attract=[('palm',BODYP)],iters=50,pad_w=1.0,pad_all=True,all_gloves=.0012,move=.8,arm=armc_for(h0))
            s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=50,pad_w=1.0,pad_all=True,all_gloves=.0009,near=s,move=.3,arm=armc_for(h0))
        except Exception as e:
            print('fail',yaw,tz,e); continue
        best=(9e9,None)
        for hh in ((-1,-.15,.1),(-1,-.3,-.1),(-1,0,.3),(-.9,-.45,.1)):
            g=from_pack(s,P,Q,sc.nrm(ex(*hh))); b=style.wrist_bend('L',g); w=np.abs(style.wrist('L',g)); el=comfort2(g)[3]
            cc=b+2*max(0,b-24)+2*max(0,w[1]-18)+1.5*max(0,el-10)
            if cc<best[0]: best=(cc,g)
        h=best[1]; cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
        miss=max(m for _,m in s['pads'].values())
        sc_=best[0]+6*max(0,-gl-1.2)+3*sum(max(0,m-3) for _,m in s['pads'].values())+30*max(0,.6-knuckles_up(h))
        print(f'yaw {yaw} thumb z {tz}: score {sc_:.0f} worst pad miss {miss:.1f} mm | knuckles up {knuckles_up(h):.2f} bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]} | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
        res.append((sc_,yaw,tz,s,h))
res.sort(key=lambda r:r[0]); IM=[]
for sc_,yaw,tz,s,h in res[:2]: IM+=views3(h,P,Q,f'7 C grip: yaw {yaw}, thumb at z {tz}, score {sc_:.0f}')
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=r[0],yaw=r[1],tz=r[2],fit=r[3],h=r[4],P=P,Q=Q) for r in res],open('H:/SPTMods/Smoker/.work/pass9/pack_cgrip.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_cgrip.png'); print('saved')
