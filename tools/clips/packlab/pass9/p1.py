import pack as pk
ps=pk.PackStart(style); SL=globals().get('SL_') or packfit.Skin(style,'L'); SL_=SL
H=ps.l_hold; P0,R0=ps.hold_fit['pos'],ps.hold_fit['R']; BODY=packfit.prism(pk.BODY)
def thumb(x): return {**H.curls,1:(x[0],x[1],x[2])},{1:x[3]},x[4]
def fit(spot,n,deg,x0,press=.0005):
    LIDF=packfit.prism(pk.lid_hull(deg)); ok=lambda q:q
    def res(x):
        c,s,ty=thumb(x); seg=SL.at(c,s,ty,P0,R0); q=seg['thumb3'][0]; w=np.exp(-LIDF(q)/.001); w=np.exp(-(LIDF(q)-LIDF(q).min())/.001); cc=(q*w[:,None]).sum(0)/w.sum()
        r=[(LIDF(q).min()+press)*1500]+list((cc-spot)*260)
        B=SL.bones(c,s,ty)['thumb3'][1]; r+=[1.2*max(0,.1-float(-(R0@B@np.array([0,-1.,0]))@n))]
        for k in ('thumb1','thumb2','thumb3'):
            for f in (LIDF,BODY): r.append(900*max(0,-float(f(seg[k][0]).min())-.0007))
        for k in ('thumb2','thumb3'): r.append(500*max(0,.003-float(cKDTree(seg['index1'][0]).query(seg[k][0])[0].min())))
        return np.array(r+list((np.array(x)-np.array(x0))*.008))
    best=None
    for d in ((0,0,0,0,0),(-15,0,0,10,15),(15,10,0,-10,-15),(-30,10,10,0,20),(0,-5,-5,20,0)):
        st_=np.clip(np.array(x0)+d,[-61,-14,-9,-29,-29],[54,54,59,29,44]); r=least_squares(res,st_,bounds=([-62,-15,-10,-30,-30],[55,55,60,30,45]),diff_step=1e-2,x_scale=10,max_nfev=80)
        if best is None or r.cost<best.cost: best=r
    c,s,ty=thumb(best.x); seg=SL.at(c,s,ty,P0,R0); q=seg['thumb3'][0]
    print('lid',deg,'cost',round(best.cost,1),'thumb',np.round(best.x),'touch mm',round(float(LIDF(q).min())*1000,1),'spot miss',round(float(np.linalg.norm(q-spot,axis=1).min())*1000,1),'body',round(min(float(BODY(seg[k][0]).min()) for k in ('thumb1','thumb2','thumb3'))*1000,1),'all gloves lid',round(float(LIDF(seg['thumb3'][1]).min())*1000,1))
    return best.x
x=np.array(list(H.curls[1])+[0,H.thumb_y],float); print('hold thumb',x)
OPEN={}
for side,xs in (('left edge',pk.X0),('front left',pk.X0+.008)):
    y=x.copy()
    for a in (0,20,40,60):
        loc=np.array([xs,pk.Y0+.004 if xs==pk.X0 else pk.Y0,pk.FRONT_Z-.006]); n=np.array([-1.,0,0]) if xs==pk.X0 else pk.lid_turn(a)@np.array([0,-1.,0]); y=fit(pk.lid_point(loc,a),n,a,y); OPEN[side,a]=y
print('closing, thumb on the lid top')
CLOSE={}; y=x.copy()
for a in (0,20,40,60,85):
    y=fit(pk.lid_point(np.array([pk.X0+.010,(pk.Y0+pk.Y1)/2,pk.Z0]),a),pk.lid_turn(a)@np.array([0,0,-1.]),a,y); CLOSE[a]=y
