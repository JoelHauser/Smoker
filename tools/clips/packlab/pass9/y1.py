import packfit
from scipy.optimize import least_squares
sk=globals().get('SKR') or packfit.Skin(style,'R'); SKR=sk
LEN={f:float(np.percentile(-sk.seg[f+'3'][RF][:,0],98)) for f in ('thumb','index','middle','ring','little')}
def joints(c,s,ty):
    B=sk.bones(c,s,ty); out={}
    for f in LEN:
        out[f]=[B[f+j][0] for j in '123']+[B[f+'3'][0]+B[f+'3'][1]@np.array([-LEN[f],0,0])]
    return out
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
        up=J['index'][0]-J['middle'][0]; up/=np.linalg.norm(up); t=J['thumb']; target=J['index'][1]*(1-th_up)+J['index'][0]*th_up+up*.018
        r+=list((t[3]-target)*1000/5); d=(t[3]-t[2])/np.linalg.norm(t[3]-t[2]); i=(J['index'][1]-J['index'][0]); i/=np.linalg.norm(i); r+=list((d-i)*2.0)
        r+=list((x[:4])*.05)+list((x[4:7]-np.array([-4,3,6]))*.2)+list((x[7:10]-np.array([0,14,10]))*.05)+[x[10]*.06,x[11]*.05]
        return np.array(r)
    best=None
    for t0 in ((0,14,10,0,0),(-25,14,10,10,20),(25,10,10,-10,-20),(-40,20,15,0,30)):
        r=least_squares(res,np.array([4,2,-4,-10,-4,3,6]+list(t0),float),bounds=([-20,-18,-18,-30,-20,-14,-12,-60,-12,-8,-30,-30],[24,20,18,18,14,20,26,50,50,50,30,45]),max_nfev=200)
        if best is None or r.cost<best.cost: best=r
    c,s,ty=un(best.x); J=joints(c,s,ty)
    print('C',C,'cost',round(best.cost,1),np.round(best.x,0),[[round(float(np.linalg.norm(J[a][j]-J[b][j]))*1000) for j in (1,2,3)] for a,b in (('index','middle'),('middle','ring'),('ring','little'))]); return c,s,ty
def set_shape(c,s,ty):
    global CUR,SPR,TY,RS
    CUR,SPR,TY=c,s,ty; S_=sc.with_(h0,curls=c,spreads=s,thumb_y=ty); M=preview.q2m(choreo.palm_rotation(rig,S_.fingers,S_.palmar)); p0=rig.to_root(S_.pos); VR=pr_.verts({'R':S_}); RS=[]
    for k,v in enumerate(VR):
        m=np.char.startswith(lab_[k],'R'); RS.append(((v[m]-p0)@M,lab_[k][m]))
def hand(f,p,pos,hint): 
    f=sc.nrm(np.array(f,float)); p=np.array(p,float); p=sc.nrm(p-f*(p@f)); return sc.Hand(np.array(pos,float),f,p,hint,dict(CUR),dict(SPR),TY)
def hollow(h):
    "the flame in the hand's frame: along the fingers, out of the palm, toward the thumb side (cm)"
    d=flame-h.pos; n=np.cross(h.fingers,h.palmar); return np.array([d@h.fingers,d@h.palmar,d@n])*100
def cs(h,w_):
    w=np.abs(style.wrist('R',h)); b=style.wrist_bend('R',h); e=ev(h); ho=hollow(h)
    return (max(0,b-32)*1.5+max(0,w[0]-52)+2*max(0,w[1]-22)+max(0,w[2]-80)+5*max(0,20-e['flame'])+3*max(0,10-e['cig'])+.8*max(0,gap0(h,RF)-3)+4*max(0,7-e['occ'])+8*max(0,11.5-e['near'])
            +4*abs(ho[0]-w_[0])+6*abs(ho[1]-w_[1])+2*max(0,abs(ho[2])-1.5)+30*max(0,.80-float(-h.palmar[0]))+25*max(0,.25-float(h.fingers[1])))
def place_fit(seeds,w_=(8.5,5.0)):
    out=[]
    for s_,h in enumerate(seeds):
        rng=np.random.default_rng(s_); tc=lambda q:6*true_cross(q,(RF,)); c=cs(h,w_)+tc(h)
        for i in range(170):
            u=1-.85*i/170; g=sc.turned(h,flex=rng.normal()*7*u,dev=rng.normal()*7*u,twist=rng.normal()*7*u,move=rng.normal(size=3)*.008*u); b=cs(g,w_)
            if b<c:
                b+=tc(g)
                if b<c: c,h=b,g
        out.append((c,h))
    return min(out,key=lambda x:x[0])
SH=[]; RES=[]
for C,lag in (((44,50,26),3),((52,60,32),2)):
    set_shape(*shape(C,lag,.35))
    for w_ in ((8.5,4.6),(9.5,5.6)):
        seeds=[hand(f,p,flame-.01*(sc.nrm(np.array(f))*w_[0]+sc.nrm(np.array(p))*w_[1]),(.75,-.65,.05)) for f,p in (((0,.6,.8),(-1,0,-.1)),((-.1,.4,.9),(-1,0,-.2)),((.1,.75,.65),(-1,.1,-.3)))]
        c,h=place_fit(seeds,w_); e=ev(h); n=f'C{C[1]} {w_}'; RES.append((n,h))
        print(n,round(c,1),np.round(h.pos*100,1),np.round(h.fingers,2),np.round(h.palmar,2),'wrist',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'cross',round(true_cross(h),1),'hollow',np.round(hollow(h),1))
        SH+=[at(None,None,n+' in game',h),at((-.42,.0,.10),(.02,-.05,.16),n+' ref angle (mirrored)',h)]
pickle.dump(RES,open('H:/SPTMods/Smoker/.work/pass9/wrapD.pkl','wb'))
LB.sheet(SH,2).save('H:/SPTMods/Smoker/.work/pass9/shield_D.png')
