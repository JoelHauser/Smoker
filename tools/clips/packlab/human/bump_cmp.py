import numpy as np
from scipy.interpolate import PchipInterpolator
F=1/30
def spring(pairs):
    t,v=(np.array(x,float) for x in zip(*pairs)); f=PchipInterpolator(t*F,v)
    return lambda x: np.where((x>t[0]*F)&(x<t[-1]*F), f(np.clip(x,t[0]*F,t[-1]*F)),0.0)
old=spring([(-8,0),(-3,-46),(-1,-22),(0,0),(1,7),(2,6),(4,-20),(6,8),(8,-4.5),(10,1.6),(12,0)])
new=spring([(-9,0),(-4,-34),(-1,-14),(0,0),(2,5),(5,-11),(8,4),(11,-1.5),(14,0.5),(17,0)])
lo=spring([(0,0),(1,8),(2,24),(4,4),(6,12),(8,2),(10,4),(12,0)]); ln=spring([(0,0),(2,7),(4,15),(7,5),(10,8),(13,2),(16,2.5),(19,0)])
hits=((1.97,0.42),(1.97+14/30,1.18))
t=np.arange(1.4,3.4,1/240)
for nm,f in (('pack old',old),('pack new',new),('lid old',lo),('lid new',ln)):
    x=sum(k*f(t-t0) for t0,k in hits); v=np.gradient(x,t); a=np.gradient(v,t)
    # direction reversals after the 2nd hit (ringing count)
    after=t>hits[1][0]; rev=np.sum(np.diff(np.sign(v[after][np.abs(v[after])>5]))!=0)
    print(f'{nm:9s} peak {np.abs(v).max()/10:6.1f} cm/s (deg/s for lid x10)  peak accel {np.abs(a).max()/1000:6.2f} m/s2  reversals after hit 2: {rev}  rings out by +{(t[after][np.abs(x[after])>0.5][-1]-hits[1][0]):.2f}s')
