# p10: GIF frame 2's layout: pack along the cigarette from the lips (pitch 0), FRONT face up toward the eye, palm under the BACK face,
# fingers across it round one side edge. p6's candidates, p9's fit(). Twist printed, not filtered: judge it from the picture.
from PIL import Image
res=[]
for r in range(0,360,10):
    P,Q=pack_frame(r); c_cam=rig.to_cam(P+Q@ex(0,(pk.Y0+pk.Y1)/2,0)); front=rig.dir_to_cam(-Q[:,1])
    if float(front@-sc.nrm(c_cam))<.45: continue
    for sx in (1,-1):
        pal=rig.dir_to_cam(-Q[:,1]); f=rig.dir_to_cam(Q[:,0]*sx); f=sc.nrm(f-pal*(f@pal))
        best=None
        for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.2,.3),(-.8,-.6,.6)):
            h=choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y1,.012))+pal*.0-f*.035,f,pal,sc.nrm(ex(*hi)),dict(WRAP),{},10.)
            c=comfort2(h)[0]
            if best is None or c<best[0]: best=(c,h)
        res.append((best[0],r,sx,best[1],P,Q))
res.sort(key=lambda c:c[0]); print('front-up rolls by arm',[(round(c[0]),c[1],c[2]) for c in res[:8]])
done=[]
for c0,r,sx,h0,P,Q in res:
    if len(done)>=3: break
    if any(abs(((r-d['roll'])+180)%360-180)<25 and sx==d['sx'] for d in done): continue
    s,h=fit(h0,P,Q); cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    tw=style.wrist('L',h)
    print(f'roll {r} fingers {"+x" if sx>0 else "-x"}: bend {b:.0f} [flex,side,twist] {[int(x) for x in tw]} elbow below palm {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} mm | pads {s["pads"]} | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
    done.append(dict(roll=r,sx=sx,fit=s,h=h,P=P,Q=Q))
IM=[]
for d in done: IM+=views2(d['h'],d['P'],d['Q'],f"front up, roll {d['roll']}, fingers {'+x' if d['sx']>0 else '-x'}")
g=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/start_ref.gif'); g.seek(62); gi=g.convert('RGB').crop((40,25,380,215)).resize((772,432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,(130,0)); IM.append(pad_)
pickle.dump(done,open('H:/SPTMods/Smoker/.work/pass9/pack_under6.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_under6.png'); print('saved')
