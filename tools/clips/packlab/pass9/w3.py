import pickle
H=FIN[1][1]
for k,hm in enumerate(pr_.hands):
    v=pr_.verts({'L':hands['L'],'R':H})[k]; c=fc.hands_crossing(v,hm,fc.arm_sides(hm),np.asarray(hm.labels))
    print('glove',k,'ref' if k==RF else '','hands crossing mm',round(c[0]*1000,1),c[1],'left gap',round(left_gap(H,k)*1000,1))
pickle.dump(dict(H=H,off=H.pos-0.5*(flame+tip)),open('H:/SPTMods/Smoker/.work/pass9/wrap.pkl','wb'))
print('OFFSET',np.round(H.pos-0.5*(flame+tip),4),'F',np.round(H.fingers,4),'P',np.round(H.palmar,4),'HINT',H.hint,H.curls,H.spreads)
def at(eye,target,label,R=H):
    row=base.copy(); rep=choreo.write_frame(rig,idx,row,{'R':R,'L':hands['L']},{},{}); poses={}
    for n,s in props.items():
        if s[0]=='hand':
            pp,q_=rep[s[1]]['palm_root']; poses[n]=choreo.attach(rig,pp,q_,*s[2])
        else: poses[n]=(s[1],s[2])
    choreo.write_frame(rig,idx,row,{},poses,{build.FLAG_PATHS[k]:v for k,v in flags.items()}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q=scene0.evaluate(row); cp,ax=preview.camera(pose,0,rig.rest)
    if eye is not None:
        W=lambda p: cp+ax@np.asarray(p,float)
        f=sc.nrm(np.array(target)-np.array(eye)); r=sc.nrm(np.cross(np.array([0,1.,0]),f)); u=np.cross(f,r)
        cp,ax=W(eye),ax@np.stack([r,u,f],1)
    return preview.render(scene0.items(verts,q,show=['cigarette','lighter']),cp,ax,label=label)
t=(.02,-.06,.19)
LB.sheet([at(None,None,'1 in game'),at((-.10,.0,.62),t,'1 from outside (photo angle)'),at((-.34,.05,.20),t,'1 from the left'),at((.0,.30,.12),(.02,-.06,.20),'1 from above')],2).save('H:/SPTMods/Smoker/.work/pass9/wrap_views.png')
