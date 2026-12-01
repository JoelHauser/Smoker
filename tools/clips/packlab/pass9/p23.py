# p23: the approved pack-start hold (ps.grip / H: thumb up one side, fingers the other, palm on the back = Joel's C grip), carried
# rigidly to the pack LOW at the mouth (tipped 30/45 down from the lips); only roll and elbow searched. Fit unchanged.
from PIL import Image
res=[]
for pitch in (20,30,45):
    axr=axis_pitched(pitch)
    for r in range(0,360,15):
        P,Q=frame2(axr,r); q=choreo.q_from_m(Q); lid=rig.dir_to_cam(Q[:,1])
        best=None
        for hi in itertools.product((-1,-.7,-.4),(-.9,-.5,-.1),(-.4,0,.4)):
            h=sc.with_(style.hand_from_palm('L',*style.palm_from_prop(P,q,ps.grip),dict(H.curls),{},H.thumb_y,sc.nrm(np.array(hi,float))),thumb_y=H.thumb_y)
            b=style.wrist_bend('L',h); w=np.abs(style.wrist('L',h)); el=comfort2(h)[3]
            ov=choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[3]
            c=b+2*max(0,b-24)+2*max(0,w[1]-18)+max(0,w[2]-70)+1.5*max(0,el-12)+80*bool(ov)+25*max(0,.4-lid[1])
            if best is None or c<best[0]: best=(c,h)
        res.append((best[0],pitch,r,best[1],P,Q))
res.sort(key=lambda x:x[0])
for c,pitch,r,h,P,Q in res[:8]:
    cf,b,w,el,eye=comfort2(h); print(f'pitch {pitch} roll {r}: score {c:.0f} lid up {rig.dir_to_cam(Q[:,1])[1]:.2f} logo faces cam {np.round(rig.dir_to_cam(-Q[:,1]),2)} | bend {b:.0f} {[int(x) for x in style.wrist("L",h)]} elbow below {el:.1f} eye {eye:.1f} | worst glove {clear(h,P,Q,range(len(pr_.hands)))*1000:.1f}')
IM=[]; seen=[]
for c,pitch,r,h,P,Q in res:
    if len(IM)>=4: break
    if any(abs(r-s_)<30 for s_ in seen): continue
    seen.append(r); IM+=views3(h,P,Q,f'7 the pack-start hold (C grip) at the mouth: tipped {pitch}, roll {r}, score {c:.0f}')
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
pickle.dump([dict(score=x[0],pitch=x[1],roll=x[2],h=x[3],P=x[4],Q=x[5]) for x in res[:12]],open('H:/SPTMods/Smoker/.work/pass9/pack_holdmouth.pkl','wb'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_holdmouth.png'); print('saved')
