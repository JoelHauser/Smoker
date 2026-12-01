# p24: the C hold at the mouth (p23: tipped 45, roll 195) with the head dipping toward the pack, as in Joel's stills
from PIL import Image
R_=pickle.load(open('H:/SPTMods/Smoker/.work/pass9/pack_holdmouth.pkl','rb')); d=[x for x in R_ if x['roll']==195 and x['pitch']==45][0]
IM=[]; d0=dip
try:
    for dd in (0,10,18):
        dip=d0+dd; IM+=views3(d['h'],d['P'],d['Q'],f'7 C hold at the mouth, head dipped {dd} deg')[:1]
finally:
    dip=d0
gi=Image.open('H:/SPTMods/Smoker/.work/pass9/ref/joel_still2.png').convert('RGB'); gi=gi.resize((int(432*gi.size[0]/gi.size[1]),432)); pad_=Image.new('RGB',(1032,432),(70,74,66)); pad_.paste(gi,((1032-gi.size[0])//2,0)); IM.append(pad_)
LB.sheet(IM,2).save('H:/SPTMods/Smoker/.work/pass9/pack_holdmouth_dip.png'); print('saved')
