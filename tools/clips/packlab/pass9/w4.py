def true_cross(h,ks=range(len(pr_.hands))):
    V=pr_.verts({'L':hands['L'],'R':h}); return max(fc.hands_crossing(V[k],pr_.hands[k],fc.arm_sides(pr_.hands[k]),np.asarray(pr_.hands[k].labels))[0] for k in ks)*1000
def gap0(h,k):
    d=LT[k][0].query(place(h,k)[::2])[0]; return float(d.min())*1000
def low(h):
    "how far the fingers (their middle) stand below the flame, and how far in front"
    C=(place(h,RF)*choreo.SQ-rig.cam_pos)@rig.cam_axes; l=RS[RF][1]; m=np.char.startswith(l,'Rmiddle')|np.char.startswith(l,'Rring')
    return float((flame-C[m].mean(0))[1])*100
def cst(h):
    w=np.abs(style.wrist('R',h)); b=style.wrist_bend('R',h); e=ev(h); g=gap0(h,RF); lo=low(h)
    c=max(0,b-38)*1.5+max(0,w[0]-58)+2*max(0,w[1]-24)+max(0,w[2]-80)+4*max(0,22-e['flame'])+3*max(0,12-e['cig'])+.5*max(0,g-4)+3*max(0,9-e['occ'])+6*max(0,11.5-e['near'])+.5*max(0,75-e['cov'])+14*max(0,1.6-lo)+50*max(0,abs(float(h.fingers[1])-.12)-.15)
    return c,e,lo,g
def ok(h): return true_cross(h,(RF,))<=.3
H=FIN[1][1]; starts=[]
for x,y,z,pit in itertools.product((.09,.105,.12),(-.075,-.06,-.045),(.235,.255,.275,.295),(0,12)):
    for rl in (-10,10,25):
        h=mk(-12,pit,0,rl,(x,y,z),(.85,-.5,-.1)); c=cst(h); starts.append((c[0],h))
starts.sort(key=lambda s:s[0]); U=[]
for c,h in starts:
    if len(U)>=8: break
    if any(np.linalg.norm(h.pos-o.pos)<.02 and np.dot(h.palmar,o.palmar)>.95 for o in U): continue
    U.append(h)
FIN2=[]
for s_,h in enumerate(U):
    rng=np.random.default_rng(s_); pen=lambda q: cst(q)[0]+8*true_cross(q,(RF,)); c=pen(h)
    for i in range(110):
        u=1-.8*i/110; g=sc.turned(h,flex=rng.normal()*6*u,dev=rng.normal()*6*u,twist=rng.normal()*6*u,move=rng.normal(size=3)*.007*u)
        b=cst(g)[0]
        if b<c:
            b+=8*true_cross(g,(RF,))
            if b<c: c,h=b,g
    FIN2.append((c,h,cst(h)))
FIN2.sort(key=lambda x:x[0])
for i,(c,h,q) in enumerate(FIN2[:4]): print(i,round(c,1),np.round(h.pos*100,1),'f',np.round(h.fingers,2),'p',np.round(h.palmar,2),'wrist',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v),1) for k,v in q[1].items() if k!='left'},'low',round(q[2],1),'gap',round(q[3],1),'cross all gloves',round(true_cross(h),1))
t=(.03,-.07,.21); sh_=[]
for i in range(3):
    h=FIN2[i][1]; sh_+=[at(None,None,f'{i} in game',h),at((-.10,.0,.66),t,f'{i} photo angle',h)]
LB.sheet(sh_,2).save('H:/SPTMods/Smoker/.work/pass9/wrap2.png')
