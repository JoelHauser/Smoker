KS=(RF,0,2,4)
H4=[sc.nrm(np.array(x)) for x in ((.75,-.65,.05),(.55,-.85,0),(.3,-1,0),(.85,-.5,.3),(.5,-.8,-.4),(.9,-.4,-.3))]
def wr(h):
    w=np.abs(style.wrist('R',h)); b=style.wrist_bend('R',h); return 5*max(0,b-24)+4*max(0,w[0]-26)+5*max(0,w[1]-18)+3*max(0,w[2]-38)
def bh(q): return min((sc.with_(q,hint=x) for x in H4),key=wr)
def c4(h,F0,P0_,w_):
    e=ev(h); ho=hollow(h); df=np.degrees(np.arccos(np.clip(h.fingers@F0,-1,1))); dp=np.degrees(np.arccos(np.clip(h.palmar@P0_,-1,1)))
    return (wr(h)+5*max(0,18-e['flame'])+3*max(0,10-e['cig'])+.6*max(0,gap0(h,RF)-4)+4*max(0,5-e['occ'])+8*max(0,12-e['near'])+4*abs(ho[0]-w_[0])+6*abs(ho[1]-w_[1])+5*abs(ho[2]-w_[2])
            +.8*max(0,df-12)+.9*max(0,dp-12)),e,ho,df,dp
def pin4(F0,P0_,w_,n_=4,it=230):
    F0=sc.nrm(np.array(F0,float)); P0_=np.array(P0_,float); P0_=sc.nrm(P0_-F0*(P0_@F0)); N0=np.cross(F0,P0_); best=None
    for s_ in range(n_):
        rng=np.random.default_rng(10+s_); h=bh(hand(F0,P0_,flame-.01*(F0*w_[0]+P0_*w_[1]+N0*w_[2])+rng.normal(size=3)*.012,H4[0])); tc=lambda q:7*true_cross(q,KS); c=c4(h,F0,P0_,w_)[0]+tc(h)
        for i in range(it):
            u=1-.88*i/it; g=sc.turned(h,flex=rng.normal()*8*u,dev=rng.normal()*8*u,twist=rng.normal()*8*u,move=rng.normal(size=3)*.011*u); g=bh(g) if i%6==0 else g; b=c4(g,F0,P0_,w_)[0]
            if b<c:
                b+=tc(g)
                if b<c: c,h=b,g
        if best is None or c<best[0]: best=(c,h)
    return best[0],best[1],c4(best[1],F0,P0_,w_)
SH=[]; RES4=[]
for n,sh_,F0,P0_,w_ in (('a palm left',(54,58,28),(-.2,.7,.7),(-.95,0,-.3),(7.5,5.8,-.3)),('b palm 35',(54,58,28),(-.35,.7,.6),(-.8,-.1,-.6),(7.5,5.8,0)),('c palm 35 softer curl',(46,50,24),(-.35,.7,.6),(-.8,-.1,-.6),(7.5,5.8,0)),('d palm 50 softer curl',(46,50,24),(-.5,.68,.5),(-.65,-.2,-.75),(7.5,6,.3))):
    set_shape(*shape(sh_,2,.6)); c,h,q=pin4(F0,P0_,w_); e=q[1]; RES4.append((n,h))
    print(n,round(c,1),np.round(h.pos*100,1),np.round(h.fingers,2),np.round(h.palmar,2),'hint',np.round(h.hint,1),'WRIST',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'cross',[round(true_cross(h,(k,)),1) for k in range(len(pr_.hands))],'hollow',np.round(q[2],1),'off',round(q[3]),round(q[4]))
    SH+=[at(None,None,n+' in game',h),at((-.27,-.01,.12),(.02,-.04,.165),n+' reference angle (mirrored)',h)]
pickle.dump(RES4,open('H:/SPTMods/Smoker/.work/pass9/wrapG.pkl','wb'))
LB.sheet(SH,2).save('H:/SPTMods/Smoker/.work/pass9/shield_G.png')
