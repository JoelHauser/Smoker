# p15: Joel's still 2 (joel_still2.png): logo down on the palm, lid up, fingers up round the right side, thumb on the left, forearm
# low from the left. p13's roll 170..190 (fingers across) refit: side bend <= 18 and bend <= 24 pushed, supination (twist) left free.
from PIL import Image
L=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_lidup.pkl','rb')); print('p13 kept',[(d['roll'],d['sx']) for d in L])
def refit(h0,P,Q):
    pos,R=to_pack(h0,P,Q); skin=SL.at(dict(h0.curls),dict(h0.spreads),h0.thumb_y,pos,R); pads=[]
    for d in (1,2,3,4):
        tip=skin[F.NAMES[d]+'3'][0]; c=tip[np.argmin(BODYP(tip))]; q,n=surf(c); pads.append((d,q,n,BODYP,.0004))
    clr=[(BODYP,()),(LID85,())]
    def armc(p,Rm):
        h=from_pack(dict(pos=p,R=Rm,curls=dict(h0.curls),spreads=dict(h0.spreads),ty=h0.thumb_y),P,Q,h0.hint)
        b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); return [max(0,b-20)*.12,max(0,w[1]-15)*.15]
    s=F.solve(SL,pos,R,dict(h0.curls),dict(h0.spreads),h0.thumb_y,(1,2,3,4,5),pads,clr+clr,attract=[('palm',BODYP)],iters=60,pad_w=.3,all_gloves=.0009,near=dict(pos=pos,R=R),move=.5,arm=armc)
    best=(9e9,None)
    for hi in [tuple(h0.hint),(-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.5,-.4),(-.5,-1,-.3),(-.8,-.6,.6),(-1,-.2,.3)]:
        g=from_pack(s,P,Q,sc.nrm(ex(*hi))); b=style.wrist_bend('L',g); w=np.abs(style.wrist('L',g))
        el=comfort2(g)[3]; cc=b+2*max(0,w[1]-18)+max(0,el-14)
        if cc<best[0]: best=(cc,g)
    return s,best[1]
seeds=[d for d in L if d['sx']==1]
out=[]
for r in (170,180,190):
    P,Q=pack_frame(r); d0=min(seeds,key=lambda d:abs(((d['roll']-r)+180)%360-180))
    pos,R=to_pack(d0['h'],d0['P'],d0['Q']); h0=from_pack(dict(pos=pos,R=R,curls=dict(d0['h'].curls),spreads=dict(d0['h'].spreads),ty=d0['h'].thumb_y),P,Q,d0['h'].hint)
    s,h=refit(h0,P,Q); cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    xr=rig.dir_to_cam(Q[:,0])
    print(f'roll {r}: bend {b:.0f} [flex,side,twist] {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | pack +x in cam {np.round(xr,2)} lid {np.round(rig.dir_to_cam(Q[:,1]),2)} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]} | touch {dict((k,round(v,1)) for k,v in touch(h,P,Q).items())}')
    out.append(dict(roll=r,fit=s,h=h,P=P,Q=Q,score=b+2*max(0,abs(w[1])-18)+6*max(0,-gl-1.2)))
out.sort(key=lambda d:d['score']); IM=[]
for d in out[:2]: IM+=views3(d['h'],d['P'],d['Q'],f"7 logo down on the palm, lid up: roll {d['roll']}")
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump(out,open('H:/SPTMods/Smoker/.work/pass9/pack_still2.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_still2.png'); print('saved')
