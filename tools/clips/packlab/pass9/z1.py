# 1. the shield rolled forward and down
set_shape(*shape((50,54,26),2,.6)); SH=[]; RES5=[]
d0=RES4[3][1]
def c5(h,pit,y):
    e=ev(h); up=float(h.fingers[1]); low_=float((flame-h.pos)[1])*100
    C=(place(h,RF)*choreo.SQ-rig.cam_pos)@rig.cam_axes; l=RS[RF][1]
    tips=C[np.char.endswith(l,'3')&~np.char.startswith(l,'Rthumb')]; mid=C[np.char.startswith(l,'Rmiddle')|np.char.startswith(l,'Rring')].mean(0)
    return (wr(h)+5*max(0,18-e['flame'])+3*max(0,10-e['cig'])+1.0*max(0,gap0(h,RF)-3)+4*max(0,4-e['occ'])+8*max(0,12-e['near'])+.6*max(0,e['flame']-28)
            +9*abs(float(mid[1]-flame[1])*100-y)+45*max(0,abs(up-pit)-.1)+4*max(0,float(flame[2]+.015-mid[2])*100)+3*max(0,float(mid[0]-flame[0])*100-4)+25*max(0,.45-float(-h.palmar[0]))),e
def roll(pit,y,n_=4,it=260):
    best=None
    for s_ in range(n_):
        rng=np.random.default_rng(40+s_); ax=np.array([1.,0,0]); a=(15,35,50,30)[s_]
        h=sc.Hand(flame+np.array([.075,-.07+y*.01,.07])+rng.normal(size=3)*.01,sc.rodrigues(d0.fingers,ax,a),sc.rodrigues(d0.palmar,ax,a),H4[0],dict(CUR),dict(SPR),TY); h=bh(h)
        tc=lambda q:7*true_cross(q,KS); c=c5(h,pit,y)[0]+tc(h)
        for i in range(it):
            u=1-.88*i/it; g=sc.turned(h,flex=rng.normal()*8*u,dev=rng.normal()*8*u,twist=rng.normal()*8*u,move=rng.normal(size=3)*.011*u); g=bh(g) if i%6==0 else g; b=c5(g,pit,y)[0]
            if b<c:
                b+=tc(g)
                if b<c: c,h=b,g
        if best is None or c<best[0]: best=(c,h)
    return best
for n,pit,y in (('e rolled, level with flame',.55,2.0),('f rolled more, lower',.35,0.8)):
    c,h=roll(pit,y); e=ev(h); RES5.append((n,h))
    print(n,round(c,1),np.round(h.pos*100,1),np.round(h.fingers,2),np.round(h.palmar,2),'WRIST',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'cross',[round(true_cross(h,(k,)),1) for k in range(len(pr_.hands))])
    SH+=[at(None,None,n+' in game',h),at((-.27,-.01,.12),(.02,-.04,.165),n+' reference angle (mirrored)',h)]
pickle.dump(RES5,open('H:/SPTMods/Smoker/.work/pass9/wrapH.pkl','wb')); LB.sheet(SH,2).save('H:/SPTMods/Smoker/.work/pass9/shield_H.png')
# 2. the pack at the lips: the popped cigarette in the light-up's lips pose, every roll of the pack about it
ps=pk.PackStart(style); style.using('v'); lp=clip[1](1.0)[1]['cigarette']; print('lips',lp[0])
lpos,lq=np.asarray(lp[1]),np.asarray(lp[2]); fil=choreo.cig_point(lpos,lq,(0,0,0)); tipr=choreo.cig_point(lpos,lq,(0,0,pk.CIG_LEN)); ax=(tipr-fil)/np.linalg.norm(tipr-fil)
got=[]
for rolla in range(0,360,15):
    b=np.cross(ax,[0,1.,0.]); b/=np.linalg.norm(b); b=sc.rodrigues(b,ax,rolla); y=np.cross(ax,b)
    Q=np.stack([b,y,ax],1); q=choreo.q_from_m(Q); zt=pk.TOP_Z-pk.POP; P=fil-Q@np.array([pk.DRAW_X,pk.DRAW_Y,zt])
    for hint in ((-.75,-.65,.05),(-.4,-.9,.1),(-.9,-.3,-.2),(-.5,-.7,.5)):
        h=style.hand_from_palm('L',*style.palm_from_prop(P,q,ps.grip),dict(ps.l_hold.curls),{},ps.l_hold.thumb_y,hint)
        got.append((style.wrist_bend('L',h)+.3*max(0,abs(float(style.wrist('L',h)[2]))-70),rolla,hint,[int(x) for x in style.wrist('L',h)],round(style.wrist_bend('L',h)),np.round(h.pos*100,1)))
got.sort(key=lambda g:g[0])
for g in got[:6]: print('pack at lips',round(g[0],1),*g[1:])
