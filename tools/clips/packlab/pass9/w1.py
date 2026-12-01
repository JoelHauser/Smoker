import shield, style_classic as sc, numpy as np, preview, lab as LB, build, choreo, frame_check as fc, itertools, contact
from scipy.spatial import cKDTree
from scipy.optimize import minimize
pr_=style.probe; lab_=[np.asarray(x.labels).astype(str) for x in pr_.hands]; RF=pr_.ref
style.using('v'); clip=style.start('shield'); length,frame=clip[0],clip[1]; h0=style.shield
T=2.2; hands,props,flags,dip=frame(T)
pose_=style.tool_pose(hands['L'],style.light_grip); flame=rig.to_cam(pose_[0]+preview.q2m(pose_[1])@sc.NOZZLE+style.up*.010); tip=rig.to_cam(np.asarray(style.tip_light))
print('flame',np.round(flame,3),'tip',np.round(tip,3),'flags',flags)
VL=pr_.verts({'L':hands['L']})
for f in ('index','middle','ring','little','thumb'):
    q=np.array([rig.to_cam(x) for x in VL[RF][np.char.startswith(lab_[RF],'L'+f)]]); print('L',f,np.round(q.mean(0)*100,1),'lo',np.round(q.min(0)*100,1),'hi',np.round(q.max(0)*100,1))
q=np.array([rig.to_cam(x) for x in VL[RF][lab_[RF]=='Lpalm']]); print('L palm',np.round(q.mean(0)*100,1))
# fingers side by side: each joint a finger's width from its neighbour's (centres), same curl
def centres(h):
    V=pr_.verts({'R':h})[RF]; t=lab_[RF]
    return {(f,j):V[t==f'R{f}{j}'].mean(0) for f in ('index','middle','ring','little') for j in '123'}
def fit_spread(C,th):
    base={1:th,2:C,3:C,4:C,5:C}
    def cost(x):
        c={1:th,2:(C[0]+x[4],C[1],C[2]),3:C,4:(C[0]+x[5],C[1],C[2]),5:(C[0]+x[6],C[1]-2,C[2])}
        K=centres(sc.with_(h0,curls=c,spreads={1:-4,2:x[0],3:x[1],4:x[2],5:x[3]}))
        e=0
        for a,b,w in (('index','middle',.0195),('middle','ring',.019),('ring','little',.0175)):
            for j,ww in (('2',1.),('3',1.4)): e+=ww*(np.linalg.norm(K[a,j]-K[b,j])*1000-w*1000)**2
        return e+.03*(x[:4]**2).sum()+.15*((x[4:]-np.array([-2,2,5]))**2).sum()
    r=minimize(cost,np.array([4,1,-4,-9,-2,2,5.]),method='Nelder-Mead',options=dict(maxiter=260))
    x=r.x; c={1:th,2:(C[0]+x[4],C[1],C[2]),3:C,4:(C[0]+x[5],C[1],C[2]),5:(C[0]+x[6],C[1]-2,C[2])}
    s={1:-4,2:x[0],3:x[1],4:x[2],5:x[3]}
    K=centres(sc.with_(h0,curls=c,spreads=s)); print('curl',C,'cost',round(r.fun,1),np.round(x,1),[[round(float(np.linalg.norm(K[a,j]-K[b,j]))*1000,1) for j in '123'] for a,b in (('index','middle'),('middle','ring'),('ring','little'))])
    return c,s
SP={C:fit_spread(C,(14,16,10)) for C in ((22,30,16),(32,36,20))}
