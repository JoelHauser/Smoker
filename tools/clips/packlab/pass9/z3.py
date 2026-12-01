f0=RES5[1][1]; SH=[]; RES6=[]
for n,C in (('f',(50,54,26)),('f1 a little',(45,45,21)),('f2 more',(41,38,17)),('f3 most',(37,31,13))):
    set_shape(*shape(C,2,.6)); h=sc.with_(f0,curls=CUR,spreads=SPR,thumb_y=TY); h=sc.Hand(f0.pos,f0.fingers,f0.palmar,f0.hint,dict(CUR),dict(SPR),TY); e=ev(h); RES6.append((n,h))
    print(n,'WRIST',[int(x) for x in style.wrist('R',h)],'bend',round(style.wrist_bend('R',h)),{k:round(float(v)) for k,v in e.items() if k!='left'},'gap',round(gap0(h,RF),1),'cross',[round(true_cross(h,(k,)),1) for k in range(len(pr_.hands))])
    SH+=[at(None,None,n+' in game',h),at((-.27,-.01,.12),(.02,-.04,.165),n+' reference angle (mirrored)',h)]
pickle.dump(RES6,open('H:/SPTMods/Smoker/.work/pass9/wrapI.pkl','wb')); LB.sheet(SH,2).save('H:/SPTMods/Smoker/.work/pass9/shield_I.png')
