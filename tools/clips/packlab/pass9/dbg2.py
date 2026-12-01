# dbg2: views3 fixed: the filler model is the cigarette ONLY (scene0.items(show=['cigarette']) also carries the arms)
def cig_only(verts,q_):
    a=scene0.items(verts,q_,show=['cigarette']); b=scene0.items(verts,q_,show=[]); return a[len(b):] if len(a)>len(b) else a
def views3(h,P,Q,label,back=0.,R_=None):
    q=choreo.q_from_m(Q); Pb=P+ax*back; pp=(Pb,q)
    cig_pack=(P+Q@np.array([pk.DRAW_X,pk.DRAW_Y,pk.TOP_Z-pk.POP])-rigfk.qrot(q,preview.cig_local(q,(0,0,0))),q)
    row=base.copy(); choreo.write_frame(rig,idx,row,{'L':h,'R':R_ or RLOW},{},{})
    choreo.write_frame(rig,idx,row,{},{'cigarette':cig_pack},{build.FLAG_PATHS['cigarette']:True,build.FLAG_PATHS['lighter']:False}); row[idx[(rig.find('Camera_animated'),2)]]=style.cam_rotation(dip)
    pose,verts,q_=scene0.evaluate(row); every=scene0.items(verts,q_,show=['cigarette']); co=cig_only(verts,q_)
    sh=(ax*back)*np.asarray(choreo.SQ,float)
    fill=[(v+sh,t,c) for v,t,c in fillers_copy(co,Q,pk.POP)]
    it=every+pack_items(pp,Q,85)[:2]+fill
    cp,a_=preview.camera(pose,0,rig.rest); oc,oa=orbit(pose,h,P,Q)
    return [preview.render(it,cp,a_,label=label),preview.render(it,oc,oa,label=label+' (from the left)')]
T=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_top.pkl','rb'))[0]; h,P,Q=T['h'],T['P'],T['Q']
row=base.copy(); choreo.write_frame(rig,idx,row,{'L':h,'R':RLOW},{},{}); pose,verts,q_=scene0.evaluate(row)
co=cig_only(verts,q_); print('cigarette-only parts',len(co),'extent',np.round(np.ptp(np.vstack([v for v,t,c in co]),0),3))
from PIL import Image
IM=views3(h,P,Q,'7 palm on top, knuckles up, forearm from the left (roll 190)')
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_top_fixed.png'); print('saved')
