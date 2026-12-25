"""Compare every value of every component in the converted scenes with the level files of your copy of the game.
usage: check_values.py <game/windows> <ExportedProject> <layout.json> [scene numbers]
Script fields are read from the raw bytes with the field layouts JazzPatch prints, not with the converter's reader."""
import collections, glob, json, os, re, struct, sys
import UnityPy
game, proj, layf = sys.argv[1:4]; D = game + '/jazzpunk_Data/'; LAY = json.load(open(layf))
order = [x.split('/')[-1] for x in re.findall(r'path: (.*\.unity)', open(proj + '/ProjectSettings/EditorBuildSettings.asset').read())]
want = [int(x) for x in sys.argv[4:]] or range(len(order))

GUID = {}
for m in glob.glob(proj + '/Assets/**/*.meta', recursive=True):
    g = re.search(r'^guid: (\w+)', open(m, encoding='utf-8').read(), re.M); GUID[g[1]] = os.path.basename(m)[:-5]

# ---- tiny reader for the YAML dialect Unity 4 uses ----
def scalar(s):
    s = s.strip()
    if s.startswith('{'):
        d = {}
        for p in s[1:-1].split(', '):
            if p: k, _, v = p.partition(': '); d[k] = v
        return d
    if s == '[]': return []
    if s[:1] == '"' or s[:1] == "'": return ('s', s)
    return s
def parse(lines, i, ind):
    out = None
    while i < len(lines):
        l = lines[i]; n = len(l) - len(l.lstrip(' ')); b = l[n:]
        if n < ind or (n == ind and b.startswith('- ') and isinstance(out, dict)): break
        if b.startswith('- ') or b == '-':
            if out is None: out = []
            rest = b[2:]
            if re.match(r'[^{"\'][^:]*:( |$)', rest):
                lines[i] = ' ' * (n + 2) + rest; v, i = parse(lines, i, n + 2); out.append(v)
            else: out.append(scalar(rest)); i += 1
            continue
        if isinstance(out, list): break
        if out is None: out = {}
        m = re.match(r'("(?:[^"\\]|\\.)*"|[^:]*):(?: (.*))?$', b, re.S)
        if not m: # wrapped text
            out[k] = ('s', (out[k][1] if isinstance(out[k], tuple) else str(out[k])) + ' ' + b); i += 1; continue
        k, v = m[1], m[2]; i += 1
        if v: 
            out[k] = scalar(v)
            q = v[0] if v[0] in '"\'' else None
            if q:
                while not closed(out[k][1], q): out[k] = ('s', out[k][1] + '\n' + lines[i].strip()); i += 1
            continue
        if i < len(lines):
            n2 = len(lines[i]) - len(lines[i].lstrip(' '))
            if n2 > n or (n2 == n and lines[i][n2:].startswith('-')): out[k], i = parse(lines, i, n2); continue
        out[k] = ''
    return out, i
def closed(s, q):
    if q == "'": return len(s) > 1 and s.count("'") % 2 == 0
    return re.fullmatch(r'"(?:[^"\\]|\\.)*"', s, re.S) is not None
def text(v):
    if isinstance(v, tuple):
        s = v[1]
        if s[0] == "'": s = s[1:-1].replace("''", "'"); return s
        s = s[1:-1] if s.endswith('"') else s
        return re.sub(r'\\(x..|u....|.)', lambda m: chr(int(m[1][1:], 16)) if m[1][0] in 'xu' and len(m[1]) > 1 else {'n': '\n', 't': '\t', 'r': '\r', '0': '\0', 'e': '\x1b'}.get(m[1], m[1]), s, flags=re.S)
    return str(v)

# ---- raw reader for script fields ----
F = {'Byte': 'B', 'Boolean': 'B', 'SByte': 'b', 'Char': 'H', 'Int16': 'h', 'UInt16': 'H', 'Int32': 'i', 'UInt32': 'I', 'Single': 'f', 'Double': 'd', 'Int64': 'q', 'UInt64': 'Q'}
class R:
    def __init__(s, b, p=0): s.b, s.p = b, p
    def f(s, c): z = struct.calcsize(c); v = struct.unpack_from('<' + c, s.b, s.p); s.p += z; return v[0] if len(v) == 1 else v
    def al(s): s.p = s.p + 3 & ~3
    def st(s): n = s.f('i'); assert 0 <= n <= len(s.b) - s.p, 'string'; v = s.b[s.p:s.p + n]; s.p += n; s.al(); return v.decode('utf-8', 'replace')
    def vec(s, k): return dict(zip(k, s.f('%df' % len(k))))
    def pp(s): return {'m_FileID': s.f('i'), 'm_PathID': s.f('i')}
    def kind(s, k, single=True):
        if isinstance(k, dict):
            if 'cls' in k: return {x['n']: s.kind(x['k']) for x in k['cls']}
            n = s.f('i'); assert 0 <= n <= len(s.b), 'count'; v = [s.kind(k['list'], False) for _ in range(n)]; s.al(); return v
        if k.startswith('Enum:'): k = k[5:]
        if k in F: v = s.f(F[k]); s.al() if single else 0; return v
        if k == 'String': return s.st()
        if k == 'PPtr': return s.pp()
        if k in ('Vector2', 'Vector3', 'Vector4', 'Quaternion'): return s.vec('xyzw'[:{'2': 2, '3': 3}.get(k[-1], 4)])
        if k == 'Color': return s.vec('rgba')
        if k == 'Color32': return {'rgba': s.f('I')}
        if k == 'Rect': return s.vec(('x', 'y', 'width', 'height'))
        if k == 'LayerMask': return {'m_Bits': s.f('I')}
        if k == 'Bounds': return {'m_Center': s.vec('xyz'), 'm_Extent': s.vec('xyz')}
        if k == 'Matrix4x4': return s.vec(['e%d%d' % (i, j) for i in range(4) for j in range(4)])
        if k == 'RectOffset': return dict(zip(('m_Left', 'm_Right', 'm_Top', 'm_Bottom'), s.f('4i')))
        if k == 'AnimationCurve': n = s.f('i'); c = [dict(zip(('time', 'value', 'inSlope', 'outSlope'), s.f('4f'))) for _ in range(n)]; return {'m_Curve': c, 'm_PreInfinity': s.f('i'), 'm_PostInfinity': s.f('i')}
        if k == 'GUIStyle':
            o = {'m_Name': s.st()}
            for q in ('Normal', 'Hover', 'Active', 'Focused', 'OnNormal', 'OnHover', 'OnActive', 'OnFocused'): o['m_' + q] = {'m_Background': s.pp(), 'm_TextColor': s.vec('rgba')}
            for q in ('Border', 'Margin', 'Padding', 'Overflow'): o['m_' + q] = s.kind('RectOffset')
            o['m_Font'] = s.pp()
            for q in ('FontSize', 'FontStyle', 'Alignment'): o['m_' + q] = s.f('i')
            o['m_WordWrap'] = s.f('B'); o['m_RichText'] = s.f('B'); s.al(); o['m_TextClipping'] = s.f('i'); o['m_ImagePosition'] = s.f('i'); o['m_ContentOffset'] = s.vec('xy')
            o['m_FixedWidth'], o['m_FixedHeight'] = s.f('2f'); o['m_StretchWidth'] = s.f('B'); o['m_StretchHeight'] = s.f('B'); s.al(); return o
        raise Exception('kind ' + k)

names = {}
def objname(fn, pid):
    fn = os.path.basename(fn)
    if fn not in names:
        names[fn] = {}; p = D + fn
        if os.path.exists(p):
            f = list(UnityPy.load(p).files.values())[0]
            for k, o in f.objects.items():
                try: names[fn][k] = (o.class_id, o.peek_name() or '')
                except Exception: names[fn][k] = (o.class_id, '?')
    return names[fn].get(pid)

tot = collections.Counter(); bad = collections.defaultdict(list); val = 0
def clean(s): return re.sub(r'[^a-z0-9]', '', s.lower())
def ref(o, y, f, path):
    global val; val += 1
    fid = int(y.get('fileID', '0'))
    if o['m_PathID'] == 0: return None if fid == 0 else 'null became ' + str(y)
    if o['m_FileID'] == 0:
        if fid == o['m_PathID'] and 'guid' not in y: return None
        return ('lost ref to missing object' if o['m_PathID'] not in f.objects else 'local ref %s became %s' % (o['m_PathID'], y))
    ext = f.externals[o['m_FileID'] - 1].path; n = objname(ext, o['m_PathID'])
    if n is None: return None if 'guid' in y and 'unity' in ext.lower() else ('dangling' if fid == 0 else None)
    if fid == 0: return 'lost ref to %s %s' % (n[0], n[1])
    g = GUID.get(y.get('guid', ''), None)
    if y.get('guid', '').startswith('0000000000000000') or n[1] == 'Font Material' and g and g[-4:].lower() in ('.ttf', '.otf'): return None
    if g is None: return 'unknown guid ' + str(y)
    if n[1] and clean(n[1])[:12] not in clean(g) and n[0] not in (114, 1, 4): return 'ref to %s became %s' % (n, g)
def cmp(o, y, f, path, cls):
    global val
    r = None
    if isinstance(o, dict) and 'm_PathID' in o:
        r = ref(o, y, f, path) if isinstance(y, dict) else 'ref became ' + repr(y)[:60]
    elif isinstance(o, dict):
        if not isinstance(y, dict): r = 'struct became ' + repr(y)[:60]
        else:
            for k, v in o.items():
                if k in y: cmp(v, y[k], f, path + '.' + k, cls)
                else: tot['missing field'] += 1; bad['missing ' + cls + path + '.' + k].append('')
            return
    elif isinstance(o, (list, tuple)) :
        if y == '' : y = []
        if isinstance(y, str) and o and isinstance(o[0], (int, bool)): 
            w = 2 if len(y) == 2 * len(o) else 4 if len(y) == 4 * len(o) else 8; y2 = [int.from_bytes(bytes.fromhex(y[i:i + w]), 'little', signed=False) for i in range(0, len(y), w)] if re.fullmatch('[0-9a-f]*', y) else None
            y = [str(v) for v in y2] if y2 is not None else y
            if y2 is not None: o = [v & ((1 << 4 * w) - 1) for v in o]
        if not isinstance(y, list) or len(o) != len(y): r = 'list of %d became %s' % (len(o), repr(y)[:50])
        else:
            for a, b in zip(o, y): cmp(a, b, f, path + '[]', cls)
            return
    elif isinstance(o, str): val += 1; r = None if text(y) == o or text(y).split() == o.split() and not isinstance(y, tuple) else 'text %r became %r' % (o[:60], text(y)[:60])
    elif isinstance(o, (bytes, memoryview)): return
    else:
        val += 1
        try:
            n = float(y)
            if isinstance(o, float): ok = abs(n - o) <= 1e-5 * max(1e-3, abs(o)) or o != o or (abs(o) > 1e30 and n * o > 0)
            else: ok = n == o or n % 2**32 == o % 2**32
            r = None if ok else '%s became %s' % (o, y)
        except (ValueError, TypeError): r = '%s became %r' % (o, y)
    if r: tot['mismatch'] += 1; bad[cls + path].append(r)

for n in want:
    env = UnityPy.load(D + ('mainData' if n == 0 else 'level%d' % (n - 1))); f = list(env.files.values())[0]
    t = open(proj + '/Assets/Scenes/' + order[n], encoding='utf-8').read(); Y = {}
    for b in re.split(r'^--- !u!', t, flags=re.M)[1:]:
        h, _, body = b.partition('\n'); Y[int(h.split('&')[1].split()[0])] = body
    script = {}; seen = 0
    for pid, o in f.objects.items():
        if pid not in Y: tot['original object absent: %s' % ('game-wide setting' if n == 0 and o.class_id not in (1, 4, 114) else 'class %d' % o.class_id)] += 1; continue
        ls = Y[pid].rstrip('\n').split('\n'); y, _ = parse(ls[1:], 0, 2); y = y or {}; seen += 1
        if o.class_id == 114:
            raw = o.get_raw_data(); r = R(bytes(raw)); go = r.pp(); en = r.f('B'); r.al(); sp = r.pp(); nm = r.st()
            key = tuple(sp.values())
            if sp['m_PathID'] == 0: tot['script missing in the original too' if y['m_Script'].get('fileID') == '0' else 'null script changed'] += 1; continue
            if key not in script:
                fn = os.path.basename(f.externals[sp['m_FileID'] - 1].path) if sp['m_FileID'] else None
                ms = list(UnityPy.load(D + fn).files.values())[0].objects[sp['m_PathID']].read_typetree() if fn else f.objects[sp['m_PathID']].read_typetree()
                script[key] = (ms['m_AssemblyName'].replace('.dll', ''), ms['m_Namespace'], ms['m_ClassName'])
            c = script[key]; lay = LAY.get('|'.join(c))
            if lay is None: tot['no layout'] += 1; bad['no layout ' + '|'.join(c)].append(''); continue
            try:
                v = {x['n']: r.kind(x['k']) for x in lay}
                if r.p != len(r.b): raise Exception('read %d of %d bytes' % (r.p, len(r.b)))
            except Exception as e: tot['layout did not fit'] += 1; bad['layout ' + c[2]].append(str(e)[:80]); continue
            v.update(m_GameObject=go, m_Enabled=en, m_Name=nm); tot['scripts compared'] += 1; cls = c[2]
        else:
            try: v = o.read_typetree()
            except Exception as e: tot['unreadable %d' % o.class_id] += 1; continue
            cls = ls[0].rstrip(':'); tot['built-in components compared'] += 1
        if o.class_id == 1:
            v = dict(v); y = dict(y); v.pop('m_Tag', None) # saved by name in a project
            v['m_Component'] = [c['component'] if isinstance(c, dict) else c[1] for c in v['m_Component']]; y['m_Component'] = [list(c.values())[0] for c in y['m_Component']]
        cmp(v, y, f, '', cls)
    print(n, order[n], seen, 'objects', dict(tot), 'values', val, flush=True)
for k, v in sorted(bad.items(), key=lambda x: -len(x[1])): print(len(v), k, '|', ' ; '.join(list(dict.fromkeys(v))[:2])[:220])
