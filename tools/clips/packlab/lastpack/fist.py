import importlib, numpy as np, pack as K, preview, packcrush, grasp
importlib.reload(packcrush)
h0=fr(K.X_PRESS0)[0]['L']; h0=K.with_(h0,curls={d:c for d,c in K.sc.lerp_curls(h0.curls,h0.curls,0).items()})
pp=pk.pack_pose(h0); Q=preview.q2m(pp[1]); probe=style.probe; BOX=(K.X0,K.X1,K.Y0,K.Y1,K.Z0,K.Z1)
def part(c,lv=2):
    out=[]
    for n in ('pack_body','pack_lid'):
        v,t=OBJ[n]
        if n=='pack_lid': continue                # the open lid stands clear of the fist
        tri=v[t[t[:,3]==0][:,:3]]
        for _ in range(lv):
            m=(tri+np.roll(tri,-1,axis=1))/2
            tri=np.concatenate([np.stack([tri[:,0],m[:,0],m[:,2]],1),np.stack([m[:,0],tri[:,1],m[:,1]],1),np.stack([m[:,2],m[:,1],tri[:,2]],1),m])
        out.append(tri.reshape(-1,3))
    P=packcrush.crushed(np.concatenate(out),c,BOX,K.CRUSH_SEED)@Q.T+pp[0]
    return [(P,np.arange(len(P)).reshape(-1,3))]
TAB={}
prev={d:(-20,0,0) for d in (1,2,3,4,5)}
for c in (.35,.7,1.0):
    parts=part(c); L=(parts[0][0]-pp[0])@Q*1000; print('crush',c,L.min(0).round(),L.max(0).round())
    V=probe.verts({'L':h0}); print('  palm',round(min(grasp.Probe.signed(V_[probe.mask(k,'L','palm')],parts[0]) for k,V_ in enumerate(V) if k!=probe.ref)*1000,1))
    TAB[c]={}
    for d in (2,3,4,5,1):
        bases=(-12,-4,4,12,20) if d==1 else (0,8,16,24,32,40)
        best=None
        for b in bases:
            for m in ((0,10,20,30,40) if d!=1 else (0,10,20,30)):
                a=(b,m,.6*m)
                if b<prev[d][0] or m<prev[d][1]: continue
                if c<.5 and (b>16 or m>20) or c<.9 and (b>26 or m>30): continue
                hh=K.with_(h0,curls={**h0.curls,d:tuple(np.asarray(h0.curls[d],float)+a)})
                V=probe.verts({'L':hh}); r,w=probe.at_ref(V,'L',d,parts),probe.worst(V,'L',d,parts)
                if not np.isfinite(r): r=w=.02
                cost=40*max(0,-.0025-w)*1000+40*max(0,-.001-r)*1000+6*max(0,r-.0005)*1000-.4*b-.5*m
                if best is None or cost<best[0]: best=(cost,a,round(r*1000,1),round(w*1000,1))
        TAB[c][d]=prev[d]=best[1]; print('  ',d,best)
