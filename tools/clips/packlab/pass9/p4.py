M1,M2=lips_low(210)[1],lips_low(210,.055)[1]
S_[6:9]=[draw2(M1,RLOW,85,pk.POP,'7 pack to the mouth, lips take it',True),draw2(M2,RLOW,85,pk.POP,'8 drawn straight off it',True)]
pickle.dump(dict(OPEN=OPEN,CLOSE=CLOSE,mouth=M1,off=M2,roll=210,hold=H,clap_l=cl,clap_r=ps.clap_r,RLOW=RLOW,RNEAR=RNEAR),open('H:/SPTMods/Smoker/.work/pass9/pack_new.pkl','wb'))
LB.sheet(S_,3).save('H:/SPTMods/Smoker/.work/pass9/pack_stills.png'); print(len(S_))
