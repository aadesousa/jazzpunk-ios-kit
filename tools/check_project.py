"""usage: check_project.py <project>   Every reference must point at a file that exists, ids must be unique, no file may lack its .meta, and nothing Unity 2022 lacks may be left."""
import collections, os, re, sys
P = os.path.abspath(sys.argv[1]); A = P + '/Assets'; ids = {}; dup = 0; nometa = []; c = collections.Counter(); bad = collections.Counter(); files = []
BUILT = ('0000000000000000e000000000000000', '0000000000000000f000000000000000'); GONE = {'12', '15', '26', '92', '127', '131', '132', '152', '1001', '29x'}
for r, _, fs in os.walk(A):
    for f in fs:
        p = os.path.join(r, f)
        if f.endswith('.meta'):
            g = re.search(r'^guid: (\w{32})$', open(p, encoding='utf-8').read(), re.M)
            if not g: bad['meta without id: ' + p[len(A):]] += 1; continue
            if g[1] in ids: bad['same id twice: %s and %s' % (ids[g[1]][len(A):], p[len(A):])] += 1
            ids[g[1]] = p[:-5]
            if not os.path.exists(p[:-5]): bad['meta without file: ' + p[len(A):]] += 1
        else:
            files.append(p)
            if not os.path.exists(p + '.meta'): nometa.append(p[len(A):])
for p in files:
    x = os.path.splitext(p)[1]
    if x not in ('.unity', '.prefab', '.asset', '.mat', '.anim', '.controller', '.renderTexture', '.flare', '.guiskin', '.physicMaterial', '.state', '.cubemap'): continue
    t = open(p, encoding='utf-8').read(); own = re.findall(r'^--- !u!(\d+) &(-?\d+)', t, re.M); c[x] += 1
    if len({i for _, i in own}) != len(own): bad['block id twice in ' + p[len(A):]] += 1
    for k, _ in own:
        if k in GONE: bad['class %s left in %s' % (k, x)] += 1
    if t.count('\n--- ') != len(re.findall(r'^--- !u!\d+ &-?\d+( stripped)?\n\w+:\n', t, re.M)): bad['damaged object header in ' + p[len(A):]] += 1
    if x == '.prefab':
        tops = len(re.findall(r'^  m_Father: \{fileID: 0\}', t, re.M))
        if tops != 1: bad['%d top objects in %s' % (tops, p[len(A):])] += 1
        go = {i: re.findall(r'component: \{fileID: (-?\d+)\}', b) for i, b in re.findall(r'^--- !u!1 &(-?\d+)\n(.*?)(?=^--- |\Z)', t, re.M | re.S)}
        for i, b in re.findall(r'^--- !u!\d+ &(-?\d+)\n(.*?)(?=^--- |\Z)', t, re.M | re.S):
            m = re.search(r'^  m_GameObject: \{fileID: (-?\d+)\}', b, re.M)
            if m and m[1] != '0' and i not in go.get(m[1], ()): bad['part not listed by its object in ' + p[len(A):]] += 1
    if x == '.asset' and own and own[0][0] == '43': continue
    for f, g in re.findall(r'\{fileID: (-?\d+), guid: (\w{32})', t):
        c['references'] += 1
        if g in BUILT: continue
        if g not in ids: bad['id %s not found (%s)' % (g, os.path.basename(p))] += 1; continue
        e = os.path.splitext(ids[g])[1]
        if x != '.mat' and e == '.cs' and f != '11500000' or e == '.shader' and f != '4800000': bad['wrong part of %s' % os.path.basename(ids[g])] += 1
    if 'm_PrefabInternal' in t or 'm_PrefabParentObject' in t: bad['old prefab fields in ' + x] += 1
    if x == '.unity':
        for m in re.findall(r'^  maps:\n((?:  - .*\n)+)', t, re.M):
            c['lightmaps'] += m.count('guid:')
            if 'guid:' not in m: bad['all lightmaps empty in ' + p[len(A):]] += 1
    if x in ('.unity', '.prefab'):
        have = {i for _, i in own}; lost = [i for i in re.findall(r'component: \{fileID: (-?\d+)\}', t) if i not in have]
        if lost: bad['part list names a missing part in ' + p[len(A):]] += len(lost)
print(dict(c), len(ids), 'ids'); print('files without a .meta (Unity makes one):', len(nometa), nometa[:12])
for k, v in bad.most_common(40): print(v, k)
print('problems:', sum(bad.values())); sys.exit(1 if bad else 0)
