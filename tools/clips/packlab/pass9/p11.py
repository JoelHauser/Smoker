# p11: fillers as exact copies of the drawn cigarette (same model, moved slot to slot in the pack frame: no separate placement to
# disagree); twist of known-good poses for reference; roll 20..60 refits around p10's roll 40; FP, from the left, drawn off.
from PIL import Image
for n_,h_ in (('old hold',H),('clap',ps.clap_l),('p8 roll 100',pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_under4.pkl','rb'))['h'])):
    print('reference',n_,'wrist [flex,side,twist]',[int(x) for x in style.wrist('L',h_)],'bend',round(style.wrist_bend('L',h_)))
for k in ('rest_l','relax'):
    if hasattr(style,k): print('reference',k,[int(x) for x in style.wrist('L' if k=='rest_l' else 'R',getattr(style,k))])
def slots():
    out=[]
    for i in range(20):
        rw,j,n=(0,i,7) if i<7 else (1,i-7,6) if i<13 else (2,i-13,7)
        out.append(np.array([(j-(n-1)/2)*pk.PITCH,(pk.Y0+pk.Y1)/2+(rw-1)*pk.ROW_PITCH,pk.TOP_Z]))
    return out
def fillers_copy(cig_items,Q,popped):
    d0=np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-popped]); S=np.asarray(choreo.SQ,float); out=[]
    ss=slots(); k=int(np.argmin([np.linalg.norm(c[:2]-d0[:2]) for c in ss]))
    for i,c in enumerate(ss):
        if i==k: continue
        t=(Q@(c-d0))*S
        out+=[(v+t,tri,col) for v,tri,col in cig_items]
    return out
def views3(h,P,Q,label,back=0.,R_=None):
    q=choreo.q_from_m(Q); Pb=P+ax*back; pp=(Pb,q)
    cig_pack=(P+Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP])-rigfk.qrot(q,preview.cig_local(q,(0,0,0))),q)
    row=base.copy(); choreo.write_frame(rig,idx,row,{'L':h,'R':R_ or RLOW},{},{})
    # filler model: the cigarette drawn in the pack's slot (a frame of its own), copied to the others
    choreo.write_frame(rig,idx,row,{},{'cigarette':cig_pack},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); ci=scene0.items(verts,q_,show=['cigarette'])
    sh=(ax*back)*np.asarray(choreo.SQ,float)     # the fillers go with the pack; the taken one stays at the lips
    fill=[(v+sh,t,c) for v,t,c in fillers_copy(ci,Q,pk.POP)]
    it=ci+pack_items(pp,Q,85)[:2]+fill
    cp,a_=preview.camera(pose,0,rig.rest); oc,oa=orbit(pose,h,P,Q)
    return [preview.render(it,cp,a_,label=label),preview.render(it,oc,oa,label=label+' (from the left)')]
best=[]
for r in range(20,65,5):
    P,Q=pack_frame(r)
    pal=rig.dir_to_cam(-Q[:,1]); f=rig.dir_to_cam(-Q[:,0]); f=sc.nrm(f-pal*(f@pal)); bb=None
    for hi in ((-.7,-.7,0),(-.4,-.9,.2),(-.9,-.3,-.2),(-.6,-.7,.4),(-.9,-.4,.3),(-1,-.2,.3),(-.8,-.6,.6)):
        h0=choreo.Hand(rig.to_cam(P+Q@ex(0,pk.Y1,.012))-f*.035,f,pal,sc.nrm(ex(*hi)),dict(WRAP),{},10.); c=comfort2(h0)[0]
        if bb is None or c<bb[0]: bb=(c,h0)
    s,h=fit(bb[1],P,Q); cf,b,w,el,eye=comfort2(h); gl=clear(h,P,Q,range(len(pr_.hands)))*1000; gd=clear(h,P,Q,(RF,))*1000
    sc_=b+2*max(0,b-24)+2*max(0,abs(w[1])-18)+6*max(0,-gl-1.2)+2*sum(max(0,m-3) for _,m in s['pads'].values())
    print(f'roll {r}: score {sc_:.0f} bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | default {gd:.1f} worst {gl:.1f} | pads {s["pads"]}')
    best.append((sc_,r,s,h,P,Q))
best.sort(key=lambda x:x[0]); sc_,r,s,h,P,Q=best[0]; print('best roll',r)
IM=views3(h,P,Q,f'7 pack to the mouth, hand under, roll {r}')
hb=sc.with_(h,move=tuple(rig.dir_to_cam(ax)*.05*np.linalg.norm(SQv)/np.sqrt(3)))
IM+=views3(hb,P+ax*.05,Q,'8 drawn straight off 5 cm (the cigarette stays at the lips)')[:1]
g=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/start_ref.gif'); g.seek(62); gi=g.convert('RGB').crop((40,25,380,215)).resize((772,432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,(130,0)); IM.append(pad_)
pickle.dump(dict(roll=r,fit=s,h=h,P=P,Q=Q,off=hb),open('H:/SPTMods/Smoker/.work/pass9/pack_under7.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_under7.png'); print('saved')
