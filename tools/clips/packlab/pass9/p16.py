# p16: roll 180 (p15) with the head tipping down toward the pack, as in Joel's candy-bar stills
print('dip now',dip)
O=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_still2.pkl','rb')); d=[x for x in O if x['roll']==180][0]
IM=[]; d0=dip
for extra in (0,8,16):
    try:
        dip=d0+extra if np.isscalar(d0) else d0
        IM+=views3(d['h'],d['P'],d['Q'],f'7 head tipped down {extra} deg more')[:1]
    finally:
        dip=d0
LB.sheet(IM,1).save('H:/SPTMods/Smoker/.work/pass9/pack_dip.png'); print('saved')
