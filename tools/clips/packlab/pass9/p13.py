# p13: Joel: logo (front) DOWN, lid UP. Rolls whose back (hinge) normal points up in the camera; palm under the front face,
# fingers across round a side edge; p9's fit(); ranked; FP / from the left / drawn off, beside the GIF.
from PIL import Image
res=[]
for r in range(0,360,10):
    P,Q=pack_frame(r); bk=rig.dir_to_cam(Q[:,1])
    if bk[1]<.55: continue
    for sx in (1,-1):
        pal=rig.dir_to_cam(Q[:,1]); f=rig.dir_to_cam(Q[:,0]*sx); f=sc.nrm(f-pal*(f@pal)); bb=None
        for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.2,.3),(-.8,-.6,.6),(-1,-.5,-.4)):
            h0=choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y0,.012))-f*.035,f,pal,sc.nrm(ex(*hi)),dict(WRAP),{},10.); c=comfort2(h0)[0]
            if bb is None or c<bb[0]: bb=(c,h0)
        res.append((bb[0],r,sx,bb[1],P,Q))
res.sort(key=lambda c:c[0]); print('lid-up rolls by arm',[(round(c[0]),c[1],c[2]) for c in res[:10]])
done=[]
for c0,r,sx,h0,P,Q in res:
    if len(done)>=4: break
    if any(abs(((r-d[1])+180)%360-180)<15 and sx==d[2] for d in done): continue
    s,h=fit(h0,P,Q); cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    sc_=b+2*max(0,b-24)+2*max(0,abs(w[1])-18)+max(0,abs(w[2])-90)+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for _,m in s['pads'].values())
    print(f'roll {r} fingers {"+x" if sx>0 else "-x"}: score {sc_:.0f} bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | lid normal cam {np.round(rig.dir_to_cam(Q[:,1]),2)} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]} | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
    done.append((sc_,r,sx,s,h,P,Q))
done.sort(key=lambda d:d[0]); IM=[]
for sc_,r,sx,s,h,P,Q in done[:2]: IM+=views3(h,P,Q,f'7 logo down, lid up: roll {r}, fingers {"+x" if sx>0 else "-x"}, score {sc_:.0f}')
sc_,r,sx,s,h,P,Q=done[0]; hb=sc.with_(h,move=tuple(rig.dir_to_cam(ax)*.05*np.linalg.norm(SQv)/np.sqrt(3)))
IM+=views3(hb,P+ax*.05,Q,'8 pack drawn off, the cigarette stays in the lips')[:1]
g=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/start_ref.gif'); g.seek(62); gi=g.convert('RGB').crop((40,25,380,215)).resize((772,432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,(130,0)); IM.append(pad_)
pickle.dump([dict(score=d[0],roll=d[1],sx=d[2],fit=d[3],h=d[4],P=d[5],Q=d[6]) for d in done],open('H:/SPTMods/Smoker/.work/pass9/pack_lidup.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_lidup.png'); print('saved')
