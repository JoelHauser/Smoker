pk2=K.PackStart(style); style.using('v')
L,fr,ev,_,_=pk2.build(style.rolled(style.start('shield'),'v'),'smoker_start')
for t in np.arange(.1,.4,1/30):
    H,P,_,_=fr(t); sp=P['cigarette']; p,q=(sp[1],sp[2]) if sp[0]=='pose' else choreo.attach(rig, rig.to_root(H[sp[1]].pos), choreo.palm_rotation(rig, H[sp[1]].fingers, H[sp[1]].palmar), *sp[2])
    print(round(t,3), sp[0], sp[1] if sp[0]!='pose' else '', np.round(choreo.cig_point(p,q,(0,0,0))*100,1), 'L pos', np.round(H['L'].pos*100,1))
