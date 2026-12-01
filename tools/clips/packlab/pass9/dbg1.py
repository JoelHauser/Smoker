# dbg1: the pack + cigarettes alone (p19 roll 190), from three sides, to see what the preview draws wrong
T=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_top.pkl','rb'))[0]; h,P,Q=T['h'],T['P'],T['Q']
q=choreo.q_from_m(Q); pp=(P,q)
cig_pack=(P+Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP])-rigfk.qrot(q,preview.cig_local(q,(0,0,0))),q)
row=base.copy(); choreo.write_frame(rig,idx,row,{'L':h,'R':RLOW},{},{})
choreo.write_frame(rig,idx,row,{},{'cigarette':cig_pack},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
pose,verts,q_=scene0.evaluate(row); ci=scene0.items(verts,q_,show=['cigarette'])
PI=pack_items(pp,Q,85); print('pack_items parts',len(PI),[ (np.round(v.mean(0),3).tolist(),len(t)) for v,t,c in PI])
S=np.asarray(choreo.SQ,float)
print('pack centre (render space)',np.round((P+Q@ex(0,(pk.Y0+pk.Y1)/2,0))*S,3),'top centre',np.round((P+Q@ex(0,(pk.Y0+pk.Y1)/2,pk.Z0))*S,3))
print('wanted filter (render)',np.round((P+Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP]))*S,3),'drawn cigarette verts min/max',np.round(np.vstack([v for v,t,c in ci]).min(0),3),np.round(np.vstack([v for v,t,c in ci]).max(0),3))
print('q_ cigarette',np.round(q_['cigarette'][0],3),'cig_pack T*S',np.round(cig_pack[0]*S,3))
cp,a_=preview.camera(pose,0,rig.rest); IM=[]
for deg in (0,75,-75,150):
    piv=(P+Q@ex(0,(pk.Y0+pk.Y1)/2,0))*S; from scipy.spatial.transform import Rotation as Rr
    Rm=Rr.from_rotvec(a_[:,1]*np.radians(deg)).as_matrix(); oc=piv+Rm@(cp-piv)*3; oa=Rm@a_
    IM.append(preview.render(ci+PI[:2],oc,oa,label=f'pack + taken cigarette only, {deg} deg'))
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/dbg1.png'); print('saved')
