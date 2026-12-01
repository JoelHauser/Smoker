# p12: Joel's orientation (logo down, lid up: palm under the FRONT face) = p8's roll 100 fit; fillers as copies of the drawn one.
from PIL import Image
D=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_under4.pkl','rb')); h,P,Q,r=D['h'],D['P'],D['Q'],D['roll']
up_back=rig.dir_to_cam(Q[:,1]); print('back (lid hinge) face normal in camera',np.round(up_back,2),'-> lid up' if up_back[1]>0 else '-> lid DOWN')
cf,b,w,el,eye=comfort2(h); print('bend',round(b),[int(x) for x in style.wrist('L',h)],'elbow below',round(el,1),'eye',round(eye,1),'worst glove mm',round(clear(h,P,Q,range(len(pr_.hands)))*1000,1))
IM=views3(h,P,Q,f'7 pack to the mouth: logo down, lid up (roll {r})')
hb=sc.with_(h,move=tuple(rig.dir_to_cam(ax)*.05*np.linalg.norm(SQv)/np.sqrt(3)))
IM+=views3(hb,P+ax*.05,Q,'8 pack drawn off, the cigarette stays in the lips')[:1]
g=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/start_ref.gif'); g.seek(62); gi=g.convert('RGB').crop((40,25,380,215)).resize((772,432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,(130,0)); IM.append(pad_)
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_mouth_joel.png'); print('saved')
