h=RES2[2][1]
for hint in itertools.product((-.6,-.2,.2,.6,1.),(-1.,-.4),(-.6,0,.6)):
    g=sc.with_(h,hint=sc.nrm(np.array(hint))); b=style.wrist_bend('R',g); w=[int(x) for x in style.wrist('R',g)]
    if b<58: print(hint,round(b),w)
set_shape(*shape((54,58,28),2,.6)); HINTS=[sc.nrm(np.array(x)) for x in ((.75,-.65,.05),(.3,-1,0),(-.1,-1,.1),(.2,-.9,.6),(.5,-.8,-.5),(.9,-.2,-.4))]
def besthint(q): 
    return min((sc.with_(q,hint=x) for x in HINTS),key=lambda g:style.wrist_bend('R',g)+.3*max(0,abs(float(style.wrist('R',g)[2]))-75))
def cost3(h,F0,P0_,w_):
    c,e,ho,df,dp=cost2(h,F0,P0_,w_); return c+2.5*max(0,style.wrist_bend('R',h)-40)+8*max(0,11.5-e['near']),e,ho,df,dp
def pin3(F0,P0_,w_,n_=2):
    F0=sc.nrm(np.array(F0,float)); P0_=np.array(P0_,float); P0_=sc.nrm(P0_-F0*(P0_@F0)); N0=np.cross(F0,P0_); best=None
    for s_ in range(n_):
        rng=np.random.default_rng(s_); h=besthint(hand(F0,P0_,flame-.01*(F0*w_[0]+P0_*w_[1]+N0*w_[2])+np.array([0,0,.01*s_]),HINTS[0])); tc=lambda q:5*true_cross(q,(RF,)); c=cost3(h,F0,P0_,w_)[0]+tc(h)
        for i in range(170):
            u=1-.85*i/170; g=sc.turned(h,flex=rng.normal()*5*u,dev=rng.normal()*5*u,twist=rng.normal()*5*u,move=rng.normal(size=3)*.007*u); g=besthint(g) if i%12==0 else g; b=cost3(g,F0,P0_,w_)[0]
            if b<c:
                b+=tc(g)
                if b<c: c,h=b,g
        if best is None or c<best[0]: best=(c,h)
    return best[0],best[1],cost3(best[1],F0,P0_,w_)
SH=[]; RES3=[]
for n,F0,P0_,w_ in (('1 as image',(-.1,.7,.7),(-.95,0,-.3),(7,5.6,-.5)),('2 palm 35 to eye',(-.25,.62,.72),(-.78,-.1,-.62),(7.5,6,0)),('3 palm 55 to eye',(-.45,.62,.6),(-.6,-.2,-.78),(8,6,0)),('4 palm 45, fingers across',(-.6,.55,.5),(-.55,-.15,-.82),(8,5.5,.5))):
    c,h,q=pin3(F0,P0_,w_); e=q[1]; RES3.append((n,h))
    print(n,round(c,1),np.round(h.pos*100,1),np.round(h.fingers,2),np.round(h.palmar,2),'hint',np.round(h.hint,1),'wrist',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'cross',round(true_cross(h),1),'hollow',np.round(q[2],1),'off',round(q[3]),round(q[4]))
    SH+=[at(None,None,n+' in game',h),at((-.27,-.01,.12),(.02,-.04,.165),n+' reference angle (mirrored)',h)]
pickle.dump(RES3,open('H:/SPTMods/Smoker/.work/pass9/wrapF.pkl','wb'))
LB.sheet(SH,2).save('H:/SPTMods/Smoker/.work/pass9/shield_F.png')
