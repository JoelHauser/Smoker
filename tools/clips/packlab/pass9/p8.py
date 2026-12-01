# p8: roll 120's skin fit carried rigidly to rolls 100..140 (the pack turning about its own axis at the lips), refit, ranked.
# Then the best one: FP, from the left, drawn 5 cm off, beside Joel's GIF frame.
from PIL import Image
U=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_under3.pkl','rb')); u=[d for d in U if d['roll']==120][0]; f0=u['fit']
res=[]
for roll in (100,107,114,120,126,133,140):
    P,Q=pack_frame(roll); pos,R=f0['pos'],f0['R']
    skin=SL.at(f0['curls'],f0['spreads'],f0['ty'],pos,R); pads=[]
    for d in (1,2,3,4):
        tip=skin[F.NAMES[d]+'3'][0]; c=tip[np.argmin(BODYP(tip))]; q,n=surf(c); pads.append((d,q,n,BODYP,.0004))
    clr=[(BODYP,()),(LID85,())]
    def armc(p,Rm,P=P,Q=Q):
        h=from_pack(dict(pos=p,R=Rm,curls=f0['curls'],spreads=f0['spreads'],ty=f0['ty']),P,Q,u['h'].hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-20)*.08,max(0,w[1]-15)*.08,max(0,w[2]-35)*.05]
    s=F.solve(SL,pos,R,f0['curls'],f0['spreads'],f0['ty'],(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=50,pad_w=.4,all_gloves=.0008,near=f0,move=.3,arm=armc)
    best=(9e9,None)
    for hi in [tuple(u['h'].hint),(-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3)]:
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); cc=comfort(g)[0]
        if cc<best[0]: best=(cc,g)
    h=best[1]; cf,b,w,el=comfort(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    eye=float(np.linalg.norm(style.hand_points_cam('L',h),axis=1).min())*100
    score=cf+6*max(0,-gl-1.0)+2*sum(max(0,m-3) for _,m in s['pads'].values())
    res.append((score,roll,s,h,P,Q))
    print(f'roll {roll}: score {score:.1f} pads(depth,miss) {s["pads"]} | bend {b:.0f} {[int(x) for x in w]} elbow {el:.1f} | default {gd:.1f} worst {gl:.1f} mm | eye {eye:.1f} cm | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
res.sort(key=lambda r:r[0]); sc_,roll,s,h,P,Q=res[0]; print('best roll',roll)
# drawn off: the hand and pack straight back along the pack's axis
def off(h,back): return sc.with_(h,move=tuple(rig.dir_to_cam(ax)*back*np.linalg.norm(SQv)/np.sqrt(3)))
IM=views(h,P,Q,f'7 hand under the pack, roll {roll}')
row=base.copy(); hb=off(h,.05); IM+=views(hb,P+ax*.05,Q,'8 drawn straight off, 5 cm')[:1]
g=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/start_ref.gif'); g.seek(62); gi=g.convert('RGB').resize((768,432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,(132,0)); IM.append(pad_)
pickle.dump(dict(roll=roll,fit=s,h=h,P=P,Q=Q,off=hb),open('H:/SPTMods/Smoker/.work/pass9/pack_under4.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_under4.png'); print('saved')
