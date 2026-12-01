# p22: C grip round the pack's THICKNESS: the web of the hand on the left edge (X0), thumb on top (back face, lid side), fingers
# underneath on the logo face. Pack: p20 pitch 30 roll 190 (and 180, 200). Thumb and fingers both weighted.
from PIL import Image
L=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_low.pkl','rb')); axr=[d for d in L if d['pitch']==30][0]['axis']
C2={1:(10,20,15),2:(55,60,40),3:(58,62,40),4:(60,62,42),5:(62,62,42)}
res=[]
for r in (180,190,200):
    P,Q=frame2(axr,r)
    for zc in (.0,.015):
        for tilt in (0,25):
            pal=rig.dir_to_cam(Q[:,0]); f=rig.dir_to_cam(sc.rodrigues(-Q[:,1],Q[:,0],tilt)); f=sc.nrm(f-pal*(f@pal))
            h0=choreo.Hand(rig.to_cam(P+Q@ex(pk.X0,(pk.Y0+pk.Y1)/2,zc))-f*.0,f,pal,sc.nrm(ex(-1,-.3,-.1)),dict(C2),{},15.)
            lo,hi_=-.03,.06
            for _ in range(10):
                m=(lo+hi_)/2; g=clear(sc.with_(h0,move=tuple(-h0.palmar*m)),P,Q); lo,hi_=(m,hi_) if g<.0008 else (lo,m)
            h0=sc.with_(h0,move=tuple(-h0.palmar*hi_)); pos,R=to_pack(h0,P,Q)
            pads=[(1,ex(-.002,pk.Y1,zc-.008),ex(0,1,0),BODYP,.0004),(2,ex(.006,pk.Y0,zc-.016),ex(0,-1,0),BODYP,.0004),
                  (3,ex(.010,pk.Y0,zc+.002),ex(0,-1,0),BODYP,.0004),(4,ex(.008,pk.Y0,zc+.019),ex(0,-1,0),BODYP,.0004)]
            for flip in (1,-1):
                pd=[(d,ex(c[0],c[1],zc+(c[2]-zc)*flip),n,s_,pr) for d,c,n,s_,pr in pads]
                try:
                    s=F.solve(SL,pos,R,dict(h0.curls),{},h0.thumb_y,(1,2,3,4,5),pd,clr,attract=[('palm',BODYP)],iters=50,pad_w=1.0,pad_all=True,all_gloves=.0012,move=.8,arm=armc_for(h0))
                    s=F.solve(SL,s['pos'],s['R'],s['curls'],s['spreads'],s['ty'],(1,2,3,4,5),pd,clr+clr,attract=[('palm',BODYP)],iters=50,pad_w=1.0,pad_all=True,all_gloves=.0009,near=s,move=.3,arm=armc_for(h0))
                except Exception as e:
                    print('fail',e); continue
                best=(9e9,None)
                for hh in ((-1,-.15,.1),(-1,-.3,-.1),(-1,0,.3),(-.9,-.45,.1),(-.7,-.7,0)):
                    g=from_pack(s,P,Q,sc.nrm(ex(*hh))); b=style.wrist_bend('L',g); w=np.abs(style.wrist('L',g)); el=comfort2(g)[3]
                    cc=b+2*max(0,b-24)+2*max(0,w[1]-18)+1.5*max(0,el-12)
                    if cc<best[0]: best=(cc,g)
                h=best[1]; cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
                miss=max(m for _,m in s['pads'].values())
                sc_=best[0]+6*max(0,-gl-1.2)+3*sum(max(0,m-3) for _,m in s['pads'].values())
                print(f'roll {r} z {zc} tilt {tilt} flip {flip}: score {sc_:.0f} worst miss {miss:.1f} | back of hand up {knuckles_up(h):.2f} bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]}')
                res.append((sc_,r,zc,tilt,flip,s,h,P,Q))
res.sort(key=lambda r:r[0]); IM=[]
for sc_,r,zc,tilt,flip,s,h,P,Q in res[:2]: IM+=views3(h,P,Q,f'7 C grip round the pack: roll {r}, score {sc_:.0f}')
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=r[0],roll=r[1],zc=r[2],tilt=r[3],flip=r[4],fit=r[5],h=r[6],P=r[7],Q=r[8]) for r in res],open('H:/SPTMods/Smoker/.work/pass9/pack_cgrip2.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_cgrip2.png'); print('saved')
