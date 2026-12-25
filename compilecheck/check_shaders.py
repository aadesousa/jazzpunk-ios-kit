"""usage: check_shaders.py <dxc> <folder with .shader files>   Compiles every CGPROGRAM vert/frag pair, for each keyword it lists, with DXC and the stub above."""
import concurrent.futures as cf, glob, os, re, subprocess, sys, tempfile
dxc, folder = sys.argv[1:3]; here = os.path.dirname(os.path.abspath(__file__)); stub = open(here + '/UnityStub.hlsl').read(); tmp = tempfile.mkdtemp()
jobs = []
for f in sorted(glob.glob(folder + '/**/*.shader', recursive=True)):
    for k, m in enumerate(re.finditer(r'CGPROGRAM\n(.*?)ENDCG', open(f).read(), re.S)):
        t = m[1]
        if '#pragma surface' in t: continue
        kw = [[]]
        for x in re.findall(r'#pragma multi_compile (.*)', t): kw = [a + [b] for a in kw for b in x.split()]
        if 'multi_compile_fog' in t: kw = [a + [b] for a in kw for b in ('_', 'FOG_LINEAR')]
        ve, fe = re.search(r'#pragma vertex (\w+)', t)[1], re.search(r'#pragma fragment (\w+)', t)[1]; p = '%s/%d.hlsl' % (tmp, len(jobs)); open(p, 'w').write(stub + '\n#line 1\n' + re.sub(r'#include.*|#pragma.*', '', t))
        for a in kw:
            for prof, en in (('vs_6_0', ve), ('ps_6_0', fe)): jobs.append((f, k, p, prof, en, [q for q in a if q != '_']))
def run(j):
    f, k, p, prof, en, a = j; r = subprocess.run([dxc, '-T', prof, '-E', en, '-HV', '2018', '-Vd', '-no-warnings', '-Fo', '/dev/null', p] + ['-D' + x + '=1' for x in a], capture_output=True, text=True); return j, r.returncode, r.stderr
bad = {}
with cf.ThreadPoolExecutor(3) as e:
    for j, c, t in e.map(run, jobs):
        if c: bad.setdefault(os.path.basename(j[0]), (j[1], j[3], j[5], next((l for l in t.split('\n') if 'error' in l), t[:200])))
for k, v in bad.items(): print('BAD', k, v)
print('%d compilations, %d shaders, %d with errors' % (len(jobs), len({j[0] for j in jobs}), len(bad)))
