def shape(C,lag,th_up):
    "C: the middle finger's bend; stacked fingers a finger's width apart; the thumb along the top of the index"
    def un(x):
        return {1:tuple(x[7:10]),2:(C[0]+x[4],C[1]-lag,C[2]),3:C,4:(C[0]+x[5],C[1]+lag,C[2]),5:(C[0]+x[6],C[1]+lag,C[2]+2)},{1:x[10],2:x[0],3:x[1],4:x[2],5:x[3]},x[11]
    def res(x):
        c,s,ty=un(x); J=joints(c,s,ty); r=[]
        for a,b,w in (('index','middle',.0195),('middle','ring',.019),('ring','little',.018)):
            for j,ww in ((1,1.),(2,1.3),(3,1.1)): r.append(ww*(np.linalg.norm(J[a][j]-J[b][j])-w)*1000/3)
        # tips in a row: each finger's tip straight under the one above along the same line (no one out of the stack)
        for a,b,c_ in (('index','middle','ring'),('middle','ring','little')): r+=list((J[a][3]-2*J[b][3]+J[c_][3])*1000/9)
        # thumb: tip above the index's middle bone, off it by a finger's width, its last bone along the index's first
        up=J['index'][0]-J['middle'][0]; up/=np.linalg.norm(up); t=J['thumb']; target=J['index'][1]+(J['index'][2]-J['index'][1])*th_up+up*.017
        r+=list((t[3]-target)*1000/5); d=(t[3]-t[2])/np.linalg.norm(t[3]-t[2]); i=(J['index'][1]-J['index'][0]); i/=np.linalg.norm(i); r+=list((d-i)*2.0)
        r+=list((x[:4])*.05)+list((x[4:7]-np.array([-4,3,6]))*.2)+list((x[7:10]-np.array([0,14,10]))*.05)+[x[10]*.06,x[11]*.05]
        return np.array(r)
    best=None
    for t0 in ((0,14,10,0,0),(-25,14,10,10,20),(25,10,10,-10,-20),(-40,20,15,0,30)):
        r=least_squares(res,np.array([4,2,-4,-10,-4,3,6]+list(t0),float),bounds=([-20,-18,-18,-30,-20,-14,-12,-60,-12,-8,-30,-30],[24,20,18,18,14,20,26,50,28,24,30,45]),max_nfev=200)
        if best is None or r.cost<best.cost: best=r
    c,s,ty=un(best.x); J=joints(c,s,ty)
    print('C',C,'cost',round(best.cost,1),np.round(best.x,0),[[round(float(np.linalg.norm(J[a][j]-J[b][j]))*1000) for j in (1,2,3)] for a,b in (('index','middle'),('middle','ring'),('ring','little'))]); return c,s,ty

def cost2(h,F0,P0_,w_):
    w=np.abs(style.wrist('R',h)); b=style.wrist_bend('R',h); e=ev(h); ho=hollow(h)
    df=np.degrees(np.arccos(np.clip(h.fingers@F0,-1,1))); dp=np.degrees(np.arccos(np.clip(h.palmar@P0_,-1,1)))
    return (max(0,b-36)*1.2+max(0,w[0]-58)+2*max(0,w[1]-26)+max(0,w[2]-90)+5*max(0,18-e['flame'])+3*max(0,9-e['cig'])+.5*max(0,gap0(h,RF)-4)+3*max(0,4-e['occ'])+6*max(0,9.5-e['near'])
            +5*abs(ho[0]-w_[0])+6*abs(ho[1]-w_[1])+7*abs(ho[2]-w_[2])+.9*max(0,df-8)+.9*max(0,dp-8)),e,ho,df,dp
def pin(F0,P0_,w_,hint):
    F0=sc.nrm(np.array(F0,float)); P0_=np.array(P0_,float); P0_=sc.nrm(P0_-F0*(P0_@F0)); N0=np.cross(F0,P0_)
    best=None
    for s_ in range(3):
        rng=np.random.default_rng(s_); h=hand(F0,P0_,flame-.01*(F0*w_[0]+P0_*w_[1]+N0*w_[2]),hint); tc=lambda q:5*true_cross(q,(RF,)); c=cost2(h,F0,P0_,w_)[0]+tc(h)
        for i in range(190):
            u=1-.85*i/190; g=sc.turned(h,flex=rng.normal()*5*u,dev=rng.normal()*5*u,twist=rng.normal()*5*u,move=rng.normal(size=3)*.007*u); b=cost2(g,F0,P0_,w_)[0]
            if b<c:
                b+=tc(g)
                if b<c: c,h=b,g
        if best is None or c<best[0]: best=(c,h)
    return best[0],best[1],cost2(best[1],F0,P0_,w_)
SH=[]; RES2=[]
for C,lag,up in (((46,52,26),3,.5),((54,58,28),2,.6)):
    set_shape(*shape(C,lag,up))
    for F0,P0_,w_ in (((-.1,.66,.75),(-.97,0,-.2),(8.0,5.4,-.6)),((-.15,.5,.85),(-.97,-.1,-.15),(7.5,5.6,0))):
        c,h,q=pin(F0,P0_,w_,(.75,-.65,.05)); e=q[1]; n=f'C{C[0]} up{F0[1]}'; RES2.append((n,h))
        print(n,round(c,1),np.round(h.pos*100,1),np.round(h.fingers,2),np.round(h.palmar,2),'wrist',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'cross',round(true_cross(h),1),'hollow',np.round(q[2],1),'off',round(q[3]),round(q[4]))
        SH+=[at(None,None,n+' in game',h),at((-.27,-.01,.12),(.02,-.04,.165),n+' reference angle (mirrored)',h)]
pickle.dump(RES2,open('H:/SPTMods/Smoker/.work/pass9/wrapE.pkl','wb'))
LB.sheet(SH,2).save('H:/SPTMods/Smoker/.work/pass9/shield_E.png')
