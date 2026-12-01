# p20: the pack LOW in front (Joel's stills), not along the smoking angle: axis pitched down 30/45 from the lips, lid up,
# knuckles-up hold (p19's fit_top), forearm from the left. Fixed preview (views3 from dbg2).
from PIL import Image
HINTS=((-1,-.15,.1),(-1,-.3,-.1),(-1,0,.3),(-.9,-.45,.1))
done=[]
for pitch in (30,45):
    axr=axis_pitched(pitch); rolls=[]
    for r in range(0,360,10):
        P,Q=frame2(axr,r); l=rig.dir_to_cam(Q[:,1])
        if l[1]>.6: rolls.append((l[1],r))
    rolls=[r for _,r in sorted(rolls,reverse=True)[:3]]
    for r in rolls:
        P,Q=frame2(axr,r); pal=rig.dir_to_cam(-Q[:,1]); f=rig.dir_to_cam(Q[:,0]); f=sc.nrm(f-pal*(f@pal))
        h0=choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y1,.018))-f*.035,f,pal,sc.nrm(ex(-1,-.3,-.1)),dict(HOLD),{},10.)
        s=fit_top(h0,P,Q,1); best=(9e9,None)
        for hh in HINTS:
            g=from_pack(s,P,Q,sc.nrm(ex(*hh))); b=style.wrist_bend('L',g); w=np.abs(style.wrist('L',g)); el=comfort2(g)[3]
            cc=b+2*max(0,b-24)+2*max(0,w[1]-18)+1.5*max(0,el-10)
            if cc<best[0]: best=(cc,g)
        h=best[1]; cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
        pc=rig.to_cam(P+Q@ex(0,(pk.Y0+pk.Y1)/2,0))*100
        sc_=best[0]+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for d,(_,m) in s['pads'].items() if d!=1)+30*max(0,.5-knuckles_up(h))
        print(f'pitch {pitch} roll {r}: score {sc_:.0f} pack centre cam cm {np.round(pc,1)} knuckles up {knuckles_up(h):.2f} bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]}')
        done.append((sc_,pitch,r,s,h,P,Q,axr))
done.sort(key=lambda d:d[0]); IM=[]
for sc_,pitch,r,s,h,P,Q,axr in done[:2]: IM+=views3(h,P,Q,f'7 pack low, tipped {pitch} deg down from the lips, roll {r}, knuckles up')
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=d[0],pitch=d[1],roll=d[2],fit=d[3],h=d[4],P=d[5],Q=d[6],axis=d[7]) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_low.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_low.png'); print('saved')
