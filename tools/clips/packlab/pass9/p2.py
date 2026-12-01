def Lt(h,x): return sc.with_(h,curls={**h.curls,1:(x[0],x[1],x[2])},spreads={**h.spreads,1:x[3]},thumb_y=x[4])
RLOW=sc.with_(style.relax,move=(.05,-.16,-.03)); RNEAR=sc.with_(style.relax,move=(.02,-.05,-.02))
ROT=globals().get('ROLL') 
def lips_hand(rolla,back=0.,hint=None):
    b=np.cross(ax,[0,1.,0.]); b/=np.linalg.norm(b); b=sc.rodrigues(b,ax,rolla); Q=np.stack([b,np.cross(ax,b),ax],1); q=choreo.q_from_m(Q); P=fil-Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP])+ax*back
    best=None
    for hi in itertools.product((-.9,-.6,-.3),(-1,-.6,-.2),(-.4,0,.4)):
        h=sc.with_(style.hand_from_palm('L',*style.palm_from_prop(P,q,ps.grip),dict(H.curls),{},H.thumb_y,sc.nrm(np.array(hi,float))),thumb_y=H.thumb_y); w=np.abs(style.wrist('L',h)); ov=choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[3]
        c=style.wrist_bend('L',h)+max(0,w[1]-15)+.5*max(0,w[2]-60)+80*bool(ov)
        if best is None or c<best[0]: best=(c,h)
    return best[1]
for r in (150,165,180,195,210,225): 
    h=lips_hand(r); up=rig.dir_to_cam(preview.q2m(ps.pack_pose(h)[1])@np.array([0,1.,0])); print('roll',r,'bend',round(style.wrist_bend('L',h)),[int(x) for x in style.wrist('L',h)],'pack back faces (cam)',np.round(up,2),'eye cm',round(float(np.linalg.norm(style.hand_points_cam('L',h),axis=1).min())*100,1))
def draw2(L,R,lid,popped,label,lips=False,eye=None,target=None):
    pp=ps.pack_pose(L); Q=preview.q2m(pp[1])
    if lips: cig=(lpos,lq)
    else:
        C=ps.take['pinch']; q=choreo.q_from_m(Q); z=pk.TOP_Z-popped; cig=(pp[0]+Q@np.array([pk.DRAW_X,pk.DRAW_Y,z])-rigfk.qrot(q,preview.cig_local(q,(0,0,0))),q)
    row=base.copy(); choreo.write_frame(rig,idx,row,{'L':L,'R':R},{},{}); choreo.write_frame(rig,idx,row,{},{'cigarette':cig},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); it=scene0.items(verts,q_,show=['cigarette'])+pack_items(pp,Q,lid); cp,a_=preview.camera(pose,0,rig.rest)
    return preview.render(it,cp,a_,label=label)
cl=sc.with_(ps.clap_l,curls=dict(H.curls),thumb_y=H.thumb_y); dn=-sc.nrm(ps.clap_r.palmar); RB=180
low_=sc.with_(style.comfortable('L',np.asarray(H.pos)+np.array([-.03,-.10,-.03]),dict(H.curls)),thumb_y=H.thumb_y)
S_=[draw2(H,RLOW,0,pk.RAISE,'1 left hand alone brings it up'),draw2(Lt(H,OPEN['left edge',0]),RLOW,0,pk.RAISE,'2 thumb on the lid'),draw2(Lt(H,OPEN['left edge',40]),RLOW,40,pk.RAISE,'3 thumb flips it'),
 draw2(H,RNEAR,85,pk.RAISE,'4 open, right hand coming'),draw2(sc.with_(cl,move=tuple(-dn*.034)),ps.clap_r,85,pk.RAISE,'5 before the tap'),draw2(cl,ps.clap_r,85,pk.POP,'6 second tap, one rises'),
 draw2(lips_hand(195),RLOW,85,pk.POP,'7 pack to the mouth (roll 195)',True),draw2(lips_hand(180),RLOW,85,pk.POP,'7b (roll 180, level)',True),draw2(lips_hand(195,.05),RLOW,85,pk.POP,'8 drawn straight off it',True),
 draw2(Lt(H,CLOSE[60]),RLOW,60,pk.RAISE,'9 thumb shuts the lid',True),draw2(Lt(H,CLOSE[0]),RLOW,0,pk.RAISE,'10 pressed shut',True),draw2(low_,RLOW,0,pk.RAISE,'11 going away',True)]
LB.sheet(S_,3).save('H:/SPTMods/Smoker/.work/pass9/pack_stills.png')
