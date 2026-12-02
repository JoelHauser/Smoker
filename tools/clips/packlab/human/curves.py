import numpy as np
u=np.linspace(0,1,2001)
smooth=u*u*(3-2*u)
beta=6*u**2-8*u**3+3*u**4
def prof(e): v=np.gradient(e,u); return u[v.argmax()], v.max(), v[0], v[-1], (np.diff(e)>=-1e-12).all()
for w in (0.0,0.5,0.6,1.0):
    reach=(1-w)*smooth+w*beta
    leave=1-((1-w)*smooth[::-1]+w*beta[::-1])
    print('w',w,'reach peak at %.2f v %.2f ends %.2f %.2f mono %s'%prof(reach),' leave peak at %.2f'%prof(leave)[0])
reach=0.4*smooth+0.6*beta
for k in (0.10,0.15):
    uo=reach*(1-k*np.sin(np.pi*u)**2)
    print('orient lag k',k,'mono',(np.diff(uo)>=0).all(),'lag at .5 %.3f .85 %.3f'%(reach[1000]-uo[1000],reach[1700]-uo[1700]))
uf=np.interp(np.minimum(u/0.8,1),u,reach)
print('fingers done by 0.8: at u=.5 fingers %.2f pos %.2f'%(uf[1000],reach[1000]))
