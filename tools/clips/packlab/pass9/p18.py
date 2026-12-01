# p18: candy bar (p17 roll 170) with the elbow out to the left at hand height, as in Joel's stills (forearm across from the left)
C=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_candybar.pkl','rb')); d=[x for x in C if x['roll']==170][0]; s,P,Q=d['fit'],d['P'],d['Q']
IM=[]
for hi in ((-1,-.15,.1),(-1,0,.3),(-1,-.3,-.1),(-.9,.15,.2)):
    h=from_pack(s,P,Q,sc.nrm(ex(*hi))); cf,b,w,el,eye=comfort2(h)
    e=rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[1])
    print('hint',hi,'elbow below hand cm',round(el,1),'elbow cam cm',np.round(e*100,1),'bend',round(b),[int(x) for x in style.wrist('L',h)],'knuckles up',round(knuckles_up(h),2))
    IM+=views3(h,P,Q,f'elbow hint {hi}: elbow {el:.0f} cm under the hand')
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_elbow.png'); print('saved')
