def arm_low(h):
    "elbow height against the palm (cm, camera), and how far across the view the forearm lies"
    e=rig.to_cam(choreo.solve_arm(rig,'L',rig.to_root(h.pos),choreo.palm_rotation(rig,h.fingers,h.palmar),h.hint)[1]); return float(h.pos[1]-e[1])*100,e
def lips_low(rolla,back=0.):
    b=np.cross(ax,[0,1.,0.]); b/=np.linalg.norm(b); b=sc.rodrigues(b,ax,rolla); Q=np.stack([b,np.cross(ax,b),ax],1); q=choreo.q_from_m(Q); P=fil-Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP])+ax*back; best=None
    for hi in itertools.product((-1,-.7,-.4,-.1),(-1.2,-1,-.8),(-.5,-.2,.1,.4)):
        h=sc.with_(style.hand_from_palm('L',*style.palm_from_prop(P,q,ps.grip),dict(H.curls),{},H.thumb_y,sc.nrm(np.array(hi,float))),thumb_y=H.thumb_y); w=np.abs(style.wrist('L',h)); dn_,e=arm_low(h)
        c=style.wrist_bend('L',h)+max(0,w[1]-20)+.5*max(0,w[2]-65)+2.0*max(0,10-dn_)
        if best is None or c<best[0]: best=(c,h,dn_,e)
    return best
ok=[]
for r in range(0,360,15):
    c,h,d,e=lips_low(r); ok.append((c,r,h,d))
    if c<75: print('roll',r,'score',round(c),'bend',round(style.wrist_bend('L',h)),[int(x) for x in style.wrist('L',h)],'elbow below the palm cm',round(d,1),'elbow',np.round(e*100),'eye',round(float(np.linalg.norm(style.hand_points_cam('L',h),axis=1).min())*100,1))
ok.sort(key=lambda o:o[0]); sh7=[]
for c,r,h,d in ok[:3]: sh7+=[draw2(h,RLOW,85,pk.POP,f'7 roll {r}',True),draw2(lips_low(r,.055)[1],RLOW,85,pk.POP,f'8 roll {r} drawn off',True)]
LB.sheet(sh7,2).save('H:/SPTMods/Smoker/.work/pass9/pack_mouth.png')
