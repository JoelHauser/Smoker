import re,sys
def load(p):
    d={};n=None
    for l in open(p,encoding='utf-8',errors='replace'):
        m=re.match(r'== (\S+) L ([\d.]+).*differs mm (\S+)',l)
        if m: n=m[1]; d[n]={'L':float(m[2]),'after-join differs mm':float(re.sub(r'[^\d.e-]','',m[3].replace('np.float64','')) or 0)}; continue
        m=re.match(r'\s+(.+?) \((-?[\d.]+), (-?[\d.]+)\)\s*$',l)
        if m and n: d[n][m[1]]=float(m[2])
    return d
a=load(sys.argv[1]); print(len(a),'clips'); 
ks=sorted({k for x in a.values() for k in x})
for k in ks:
    n=max((x for x in a if k in a[x]),key=lambda x:a[x][k]); print(f'{k:28s} worst {a[n][k]:8.2f}  {n}')
if len(sys.argv)>2:
    b=load(sys.argv[2]); print('--- worse than old'); print('missing',set(a)^set(b))
    for n in a:
        for k in a[n]:
            if n in b and k in b[n] and k!='L':
                lim=.3 if ' mm' in k else 3 if 'bend' in k else 10
                if a[n][k]>b[n][k]+lim: print(n,k,'old',b[n][k],'new',a[n][k])
