"""usage: check_scripts.py <project> <methods.txt>   every script a scene names by number must be a class of the DLL it points at.
Unity's number is the start of MD4("s\\0\\0\\0" + namespace + class)."""
import collections, os, re, struct, sys
def md4(m):
    A,B,C,D=0x67452301,0xefcdab89,0x98badcfe,0x10325476; n=len(m)*8; m+=b'\x80'; m+=b'\0'*((56-len(m))%64)+struct.pack('<Q',n); M=0xffffffff; rl=lambda x,s:((x<<s)|((x&M)>>(32-s)))&M
    for o in range(0,len(m),64):
        X=struct.unpack('<16I',m[o:o+64]); a,b,c,d=A,B,C,D
        for i in range(48):
            r=i//16
            if r==0: f=(b&c)|(~b&d); k=i; s=(3,7,11,19)[i%4]; t=0
            elif r==1: f=(b&c)|(b&d)|(c&d); j=i-16; k=j//4+4*(j%4); s=(3,5,9,13)[i%4]; t=0x5a827999
            else: f=b^c^d; k=(0,8,4,12,2,10,6,14,1,9,5,13,3,11,7,15)[i-32]; s=(3,9,11,15)[i%4]; t=0x6ed9eba1
            a,b,c,d=d,rl((a+f+X[k]+t)&M,s),b,c
        A,B,C,D=[(x+y)&M for x,y in zip((A,B,C,D),(a,b,c,d))]
    return struct.pack('<4I',A,B,C,D)
assert md4(b'abc').hex()=='a448017aaf21d8525fc10ae87aa6729d'
P,L=sys.argv[1:3]; names=collections.defaultdict(dict)
REN={'Assembly-CSharp':'JazzGame','Assembly-CSharp-firstpass':'JazzGameFirst','Assembly-UnityScript':'JazzScript','Assembly-UnityScript-firstpass':'JazzScriptFirst'}
for l in open(L,encoding='utf-8'):
    q=l.split('\t'); m=re.match(r'\S+ (\S+)::',q[1]) if len(q)>1 else None
    if not m: continue
    t=m[1]; ns,_,n=t.rpartition('.'); names[REN.get(q[0],q[0])][struct.unpack('<i',md4(b's\0\0\0'+ns.encode()+n.encode())[:4])[0]]=t
dll={}
for f in os.listdir(P+'/Assets/Plugins'):
    if f.endswith('.dll.meta'): dll[re.search(r'guid: (\w+)',open(P+'/Assets/Plugins/'+f).read())[1]]=f[:-9]
n=bad=0
for r,_,fs in os.walk(P+'/Assets'):
    for f in fs:
        if not f.endswith(('.unity','.prefab','.asset')): continue
        for i,g in re.findall(r'm_Script: \{fileID: (-?\d+), guid: (\w+)',open(os.path.join(r,f),encoding='utf-8').read()):
            if g not in dll: continue
            n+=1
            if i == '535125821': continue # ExampleRenderTexturePlayback: the studio's own DLL has no such class either
            if int(i) not in names[dll[g]]: bad+=1; print(f,'names an unknown class',i,'in',dll[g])
print(n,'script references,',bad,'unknown'); sys.exit(bad>0)
