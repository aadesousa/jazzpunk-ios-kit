"""Machine translation of the shaders in your copy of the game: the OpenGL assembly text of each pass becomes HLSL that Unity 2022.3 can build for Metal.
The result is made from the game's files, so it only ever goes into the project folder, never into this repository."""
import re
VERT, FRAG = 'vp', 'fp'
RENAME = {'_Object2World': 'unity_ObjectToWorld', '_World2Object': 'unity_WorldToObject', '_LightMatrix0': 'unity_WorldToLight', '_CameraToWorld': 'unity_CameraToWorld'}
# vectors Unity still provides; written as float4
UNITY = {'_Time': '_Time', '_SinTime': '_SinTime', '_CosTime': '_CosTime', 'unity_DeltaTime': 'unity_DeltaTime', '_ProjectionParams': 'JAZZ_PROJ', '_ScreenParams': '_ScreenParams', '_ZBufferParams': '_ZBufferParams', '_WorldSpaceCameraPos': 'float4(_WorldSpaceCameraPos.xyz, 1)',
    '_WorldSpaceLightPos0': '_WorldSpaceLightPos0', '_LightColor0': '(_LightColor0 * 0.5)', 'unity_Scale': 'float4(0, 0, 0, 1 / length(float3(unity_ObjectToWorld[0].x, unity_ObjectToWorld[1].x, unity_ObjectToWorld[2].x)))', 'unity_LightmapST': 'unity_LightmapST', '_LightPositionRange': '_LightPositionRange', '_LightShadowData': '_LightShadowData', 'unity_ShadowFadeCenterAndType': 'unity_ShadowFadeCenterAndType',
    **{k: k for k in ('unity_SHAr', 'unity_SHAg', 'unity_SHAb', 'unity_SHBr', 'unity_SHBg', 'unity_SHBb', 'unity_SHC', 'unity_4LightPosX0', 'unity_4LightPosY0', 'unity_4LightPosZ0', 'unity_4LightAtten0')}, **{'unity_LightColor%d' % i: '(unity_LightColor[%d] * 0.5)' % i for i in range(4)}}
UMAT = {'unity_ObjectToWorld', 'unity_WorldToObject', 'unity_MatrixV', 'unity_MatrixVP', 'unity_CameraToWorld', 'unity_WorldToCamera', '_Projector', '_ProjectorClip', 'unity_CameraInvProjection'}
MVP = {'state.matrix.mvp': 'mul(UNITY_MATRIX_VP, unity_ObjectToWorld)', 'state.matrix.modelview[0]': 'mul(UNITY_MATRIX_V, unity_ObjectToWorld)', 'state.matrix.modelview': 'mul(UNITY_MATRIX_V, unity_ObjectToWorld)', 'state.matrix.projection': 'UNITY_MATRIX_P', 'state.matrix.modelview[0].invtrans': 'transpose(mul(unity_WorldToObject, UNITY_MATRIX_I_V))',
    'state.matrix.modelview[0].transpose': 'transpose(mul(UNITY_MATRIX_V, unity_ObjectToWorld))', 'state.matrix.texture[0]': 'JAZZ_ID', 'state.matrix.texture[1]': 'JAZZ_ID', 'state.matrix.program[0]': 'JAZZ_ID'}
class No(Exception): pass

def split(s):
    out, d, c = [], 0, ''
    for ch in s:
        if ch in '[{(': d += 1
        if ch in ']})': d -= 1
        if ch == ',' and d == 0: out.append(c.strip()); c = ''
        else: c += ch
    return out + [c.strip()] if c.strip() else out

class Prog:
    """one assembly program -> body text, plus what it reads and writes"""
    def __init__(s, stage, head, body):
        s.stage = stage; s.inp = set(); s.out = set(); s.tex = {}; s.props = {}; s.mats = set(); s.wpos = False
        bind = {}
        for l in head.split('\n'):
            m = re.match(r'\s*(Vector|Matrix|Float|SetTexture) (\d+) \[(\w+)\](.*)', l)
            if not m: continue
            k, i, n = m[1], int(m[2]), m[3]
            if k == 'SetTexture': s.tex[i] = (n, m[4].split()[0]); continue
            if k == 'Matrix':
                n = RENAME.get(n, n)
                if n is None: raise No('shadow matrix')
                if n not in UMAT: s.mats.add(n)
                for r in range(4): bind[i + r] = '%s[%d]' % (n, r)
            elif n in UNITY: bind[i] = UNITY[n]
            else: s.props[n] = k; bind[i] = n if k == 'Vector' else n + '.xxxx'
        body = re.sub(r'#.*', '', body); st = [x.strip() for x in ' '.join(body.split('\n')[1:]).split(';')]
        s.arr = []; s.temps = []; s.code = []; s.addr = []
        for x in st:
            if not x or x == 'END': continue
            op, _, a = x.partition(' ')
            if op == 'OPTION':
                if 'fog' in a.lower(): raise No('option ' + a)
            elif op == 'PARAM': s.param(a, bind)
            elif op == 'TEMP': s.temps += [t.strip() for t in a.split(',')]
            elif op == 'ADDRESS': s.addr += [t.strip() for t in a.split(',')]
            else: s.ins(op, split(a))
    def param(s, a, bind):
        m = re.match(r'(\w+)\[(\d+)\] = \{(.*)\}$', a.strip())
        if not m: raise No('param ' + a[:60])
        items = []
        for it in split(m[3]):
            q = re.match(r'program\.(?:local|env)\[(\d+)(?:\.\.(\d+))?\]$', it)
            if q: items += [bind.get(i, 'float4(0,0,0,0)') for i in range(int(q[1]), int(q[2] or q[1]) + 1)]; continue
            if it.startswith('{'):
                v = [x.strip() for x in it[1:-1].split(',')]; v += ['0', '0', '0', '1'][len(v):]; items.append('float4(%s)' % ', '.join(v)); continue
            q = re.match(r'(state\.matrix\.[\w.\[\]]+?)\.row\[(\d)(?:\.\.(\d))?\]$', it)
            if q and q[1] in MVP: items += ['%s[%d]' % (MVP[q[1]], i) for i in range(int(q[2]), int(q[3] or q[2]) + 1)]; continue
            if it in MVP: items += ['%s[%d]' % (MVP[it], i) for i in range(4)]; continue
            if it == 'state.lightmodel.ambient': items.append('glstate_lightmodel_ambient'); continue
            raise No('constant ' + it)
        if len(items) != int(m[2]): raise No('constant count')
        s.arr.append((m[1], items))
    def reg(s, r):
        m = re.match(r'(\w+)\[(?:(\w+)\.x ?\+ ?)?(\d+)\]$', r)
        if m and any(m[1] == a for a, _ in s.arr): return '%s[%s%s]' % (m[1], m[2] + ' + ' if m[2] else '', m[3])
        m = re.match(r'(\w+)\[(\w+)\.x\]$', r)
        if m and any(m[1] == a for a, _ in s.arr): return '%s[%s]' % (m[1], m[2])
        if r in s.temps: return r
        if s.stage == VERT:
            k = {'vertex.position': 'vertex', 'vertex.normal': 'normal', 'vertex.color': 'color', 'vertex.color.primary': 'color', 'vertex.attrib[14]': 'tangent'}.get(r)
            m = re.match(r'vertex\.texcoord\[(\d)\]$', r); k = 'texcoord' + m[1] if m else 'texcoord0' if r == 'vertex.texcoord' else k
            if k: s.inp.add(k); return 'float4(v.normal, 0)' if k == 'normal' else 'v.' + k
        else:
            m = re.match(r'fragment\.texcoord\[(\d)\]$', r)
            if m or r == 'fragment.texcoord': n = 't' + (m[1] if m else '0'); s.inp.add(n); return 'i.' + n
            if r in ('fragment.color.primary', 'fragment.color'): s.inp.add('color'); return 'i.color'
            if r == 'fragment.position': s.wpos = True; return 'i.pos'
        raise No('register ' + r)
    def src(s, x):
        neg = x.startswith('-'); x = x.lstrip('-').strip(); ab = x.startswith('|'); x = x.strip('|')
        if re.match(r'[-\d.{]', x): raise No('inline constant ' + x)
        m = re.match(r'(.*?)(?:\.([xyzwrgba]{1,4}))?$', x); r, sw = m[1], m[2]
        if r in ('fragment', 'vertex', 'state'): r, sw = x, None
        v = s.reg(r); sw = (sw or 'xyzw').translate(str.maketrans('rgba', 'xyzw')); sw = sw * 4 if len(sw) == 1 else sw
        v = v + ('' if sw == 'xyzw' else '.' + sw); v = 'abs(%s)' % v if ab else v; return '(-%s)' % v if neg else v
    def dst(s, d):
        m = re.match(r'(.*?)(?:\.([xyzw]{1,4}))?$', d); r, w = m[1], m[2] or 'xyzw'
        if r in s.temps: return r, w
        if s.stage == VERT:
            q = re.match(r'result\.texcoord\[(\d)\]$', r)
            if q or r == 'result.texcoord': n = 't' + (q[1] if q else '0'); s.out.add(n); return 'o.' + n, w
            if r == 'result.position': return 'o.pos', w
            if r in ('result.color', 'result.color.primary'): s.out.add('color'); return 'o.color', w
        elif r in ('result.color', 'result.color[0]'): return 'outc', w
        elif r in ('result.depth', 'result.depth.z'): raise No('writes depth')
        raise No('output ' + d)
    def ins(s, op, a):
        sat = op.endswith('_SAT'); op = op[:-4] if sat else op
        if op == 'KIL': s.code.append('clip(%s);' % s.src(a[0])); return
        if op == 'ARL': s.code.append('%s = (int)floor(%s.x);' % (a[0].split('.')[0], s.src(a[1]))); return
        if op == 'SWZ': raise No(op)
        if op in ('TEX', 'TXP', 'TXB', 'TXL'):
            u = int(re.match(r'texture\[(\d+)\]', a[2])[1]); n = s.tex[u][0]; t = a[3]; c = s.src(a[1]); f = {'2D': 'tex2D', 'RECT': 'tex2D', 'CUBE': 'texCUBE', '3D': 'tex3D'}.get(t)
            if not f: raise No('texture kind ' + t)
            s.tex[u] = (n, t); k = 'xy' if f == 'tex2D' else 'xyz'
            if op == 'TEX': e = '%s(%s, (%s).%s)' % (f, n, c, k)
            elif op == 'TXP': e = '%s(%s, (%s).%s / (%s).w)' % (f, n, c, k, c)
            else: e = '%s%s(%s, float4((%s).%s, %s(%s).w))' % (f, {'TXB': 'bias', 'TXL': 'lod'}[op], n, c, k, '0, ' if k == 'xy' else '', c)
        else:
            v = [s.src(x) for x in a[1:]]; sc = lambda i: '(%s).x' % v[i]
            e = {'MOV': '{0}', 'MUL': '{0} * {1}', 'ADD': '{0} + {1}', 'SUB': '{0} - {1}', 'MAD': '{0} * {1} + {2}', 'MAX': 'max({0}, {1})', 'MIN': 'min({0}, {1})', 'ABS': 'abs({0})', 'FRC': 'frac({0})', 'FLR': 'floor({0})', 'SLT': 'jslt({0}, {1})', 'SGE': 'jsge({0}, {1})', 'CMP': 'jcmp({0}, {1}, {2})', 'LRP': 'lerp({2}, {1}, {0})',
                'DP3': 'dot(({0}).xyz, ({1}).xyz).xxxx', 'DP4': 'dot({0}, {1}).xxxx', 'DPH': '(dot(({0}).xyz, ({1}).xyz) + ({1}).w).xxxx', 'XPD': 'float4(cross(({0}).xyz, ({1}).xyz), 1)', 'RCP': 'jrcp(({0}).x)', 'RSQ': 'jrsq(({0}).x)', 'POW': 'jpow(({0}).x, ({1}).x)', 'EX2': 'exp2(({0}).x).xxxx', 'LG2': 'log2(abs(({0}).x)).xxxx', 'SIN': 'sin(({0}).x).xxxx', 'COS': 'cos(({0}).x).xxxx'}.get(op)
            if e is None: raise No('instruction ' + op)
            e = e.format(*v)
        r, w = s.dst(a[0]); e = 'saturate(%s)' % e if sat else e
        s.code.append('%s = %s;' % (r, e) if w == 'xyzw' else '%s.%s = (%s).%s;' % (r, w, e, w))
    def text(s, ind='    '):
        t = [ind + 'float4 %s;' % ', '.join('%s = 0' % x for x in s.temps)] if s.temps else []; t += [ind + 'int %s = 0;' % x for x in s.addr]
        for n, it in s.arr: t.append(ind + 'float4 %s[%d] = { %s };' % (n, len(it), ', '.join(it)))
        return '\n'.join(t + [ind + c for c in s.code]) + '\n'

HELP = '''float4 jslt(float4 a, float4 b) { return float4(a.x < b.x, a.y < b.y, a.z < b.z, a.w < b.w); }
float4 jsge(float4 a, float4 b) { return float4(a.x >= b.x, a.y >= b.y, a.z >= b.z, a.w >= b.w); }
float4 jcmp(float4 a, float4 b, float4 c) { return float4(a.x < 0 ? b.x : c.x, a.y < 0 ? b.y : c.y, a.z < 0 ? b.z : c.z, a.w < 0 ? b.w : c.w); }
float4 jrcp(float a) { return (1 / (a == 0 ? 1e-20 : a)).xxxx; }
float4 jrsq(float a) { return rsqrt(max(abs(a), 1e-20)).xxxx; }
float4 jpow(float a, float b) { return pow(max(abs(a), 1e-20), b).xxxx; }
static const float4x4 JAZZ_ID = float4x4(1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1);
'''
def match(s, i):
    """index after the } closing the { at i, minding quotes"""
    d = 0; q = False
    while True:
        c = s[i]
        if c == '"': q = not q
        elif not q and c == '{': d += 1
        elif not q and c == '}':
            d -= 1
            if d == 0: return i + 1
        i += 1
SUBP = re.compile(r'SubProgram "opengl " \{(.*?)"((?:3\.0-)?!!ARB[vf]p1\.0.*?)\n?"\s*\}', re.S)
def programs(txt):
    d = {}
    for m in SUBP.finditer(txt):
        k = re.search(r'Keywords \{(.*?)\}', m[1]); d.setdefault(frozenset(re.findall(r'"(\w+)"', k[1])) if k else frozenset(), (m[1], m[2]))
    return d
# keyword sets kept, per light mode; the rest (shadow receiving, light cookies, directional lightmaps) is left out
OFF = {'SHADOWS_OFF', 'LIGHTMAP_OFF', 'DIRLIGHTMAP_OFF', 'SOFTPARTICLES_OFF', 'DIRECTIONAL', 'HDR_LIGHT_PREPASS_OFF'}
def pick(vp, fp, mode):
    keep = {'': ()}
    if any('WATER_SIMPLE' in k for k in vp): keep = {'': ('WATER_SIMPLE',), 'WATER_REFLECTIVE': ('WATER_REFLECTIVE',), 'WATER_REFRACTIVE': ('WATER_REFRACTIVE',)} # the water script switches these
    if mode == 'ForwardBase': keep = {'': (), 'LIGHTMAP_ON': ('LIGHTMAP_ON',), 'VERTEXLIGHT_ON': ('VERTEXLIGHT_ON',)}
    elif mode == 'ForwardAdd': keep = {'': (), 'POINT': ('POINT',), 'SPOT': ('SPOT',)}
    o = {}
    for name, on in keep.items():
        def find(d):
            c = [k for k in d if (k - OFF) == set(on)]
            if not c and name == 'VERTEXLIGHT_ON': c = [k for k in d if not k - OFF]
            return d[min(c, key=len)] if c else None
        a, b = find(vp), find(fp)
        if a and b: o[name] = (a, b)
    return o

def translate_pass(p, props):
    """text of one Pass { } -> same with a CG block, or raises No"""
    if 'Program "' not in p: return p
    if 'Program "vp"' in p: vi = p.index('Program "vp"'); ve = match(p, p.index('{', vi)); vp = programs(p[vi:ve])
    else: vi = p.index('Program "fp"'); ve = vi; vp = None # only a picture stage: a plain full-screen vertex stage goes with it
    fp = {}
    if 'Program "fp"' in p: fi = p.index('Program "fp"'); fe = match(p, p.index('{', fi)); fp = programs(p[fi:fe])
    else: fi = fe = None
    if vp is None and fp: vp = {k: ('', '!!ARBvp1.0\nPARAM c[5] = { program.local[0], state.matrix.mvp };\nMOV result.texcoord[0], vertex.texcoord[0];\nDP4 result.position.w, vertex.position, c[4];\nDP4 result.position.z, vertex.position, c[3];\nDP4 result.position.y, vertex.position, c[2];\nDP4 result.position.x, vertex.position, c[1];\nEND') for k in fp}
    if not vp or not fp:
        g = glsl_programs(p)
        if not g: raise No('no readable text')
        return glsl_pass(p, g, vi, fe or ve)
    head = p[:vi]; mode = (re.search(r'"LIGHTMODE"="(\w+)"', head, re.I) or ['', ''])[1]
    var = pick(vp, fp, mode)
    if '' not in var:
        if len(vp) == 1 and len(fp) == 1: var = {'': (list(vp.values())[0], list(fp.values())[0])}
        else: raise No('no plain variant: ' + str([sorted(k) for k in list(vp)[:3]]))
    P = {n: (Prog(VERT, *a), Prog(FRAG, *b)) for n, (a, b) in var.items()}
    fogoff = re.search(r'Fog\s*\{\s*Mode\s+Off', head, re.I); fogc = re.search(r'Fog\s*\{.*?Color\s*\(([^)]*)\)', head, re.S | re.I)
    at = re.search(r'AlphaTest\s+(Greater|GEqual|Less|LEqual)\s+(\[\w+\]|[\d.]+)', head, re.I)
    head = re.sub(r'\n\s*AlphaTest [^\n]*', '', head)
    grab = any('_GrabTexture' in n for v, f in P.values() for n, _ in f.tex.values())
    dec = set(); samp = {}
    for v, f in P.values():
        for q in (v, f):
            for n, k in q.props.items():
                dec.add('float4 %s;' % n if k == 'Vector' else 'float %s;' % n)
            for n in q.mats: dec.add('float4x4 %s;' % n)
            for n, t in q.tex.values(): samp[n] = {'CUBE': 'samplerCUBE', '3D': 'sampler3D'}.get(t, 'sampler2D')
    for n, t in samp.items():
        if n not in ('unity_Lightmap',): dec.add('%s %s;' % (t, n))
    dec = {d for d in dec if re.search(r'(\w+);$', d)[1] not in ('unity_LightmapST', '_SpecColor', '_LightColor0', 'unity_Lightmap', 'unity_ColorSpaceGrey')}
    if at and at[2][0] == '[' and not any(re.search(r'\b%s;$' % at[2][1:-1], d) for d in dec): dec.add('float %s;' % at[2][1:-1])
    test = '' if not at else '    clip(%s);\n' % ('outc.a - %s - 0.0001' % at[2].strip('[]') if at[1].lower()[0] == 'g' else '%s - outc.a' % at[2].strip('[]'))
    names = [re.search(r'(\w+);$', d)[1] for d in dec]
    if len(names) != len(set(names)): dec -= {d for d in dec if d.startswith('float ') and 'float4 ' + d[6:] in dec}
    cg = 'CGPROGRAM\n#pragma vertex vert\n#pragma fragment frag\n#pragma target 3.0\n'
    if mode == 'ForwardBase' and len(P) > 1: cg += '#pragma multi_compile _ %s\n' % ' '.join(n for n in P if n)
    if mode not in ('ForwardBase', 'ForwardAdd') and len(P) > 1: cg += '#pragma multi_compile _ %s\n' % ' '.join(n for n in P if n)
    if mode == 'ForwardAdd' and len(P) > 1: cg += '#pragma multi_compile DIRECTIONAL %s\n' % ' '.join(n for n in P if n)
    if not fogoff: cg += '#pragma multi_compile_fog\n'
    cg += '#include "UnityCG.cginc"\n#include "Lighting.cginc"\n#define JAZZ_PROJ %s\n' % ('float4(-_ProjectionParams.x, _ProjectionParams.yzw)' if grab else '_ProjectionParams') # the copied screen is upside down compared with OpenGL
    if samp.get('unity_Lightmap'): cg += '#define JAZZ_LM(s, uv) UNITY_SAMPLE_TEX2D(unity_Lightmap, uv)\n'
    cg += '\n'.join(sorted(dec)) + '\n' + HELP
    keys = [n for n in P if n] + ['']
    for j, n in enumerate(keys):
        v, f = P[n]
        if len(keys) > 1: cg += ('#if defined(%s)\n' % n if j == 0 else '#elif defined(%s)\n' % n) if n else '#else\n'
        ip = sorted(v.out | f.inp); a = sorted(v.inp | {'vertex'}); sem = {'vertex': 'float4 vertex : POSITION', 'normal': 'float3 normal : NORMAL', 'tangent': 'float4 tangent : TANGENT', 'color': 'float4 color : COLOR'}
        cg += 'struct appdata { %s };\n' % ' '.join(sem.get(x, 'float4 %s : TEXCOORD%s' % (x, x[-1])) + ';' for x in a)
        ts = [x for x in ip if x != 'color']; free = next(i for i in range(9) if 't%d' % i not in ts)
        cg += 'struct v2f { float4 pos : SV_POSITION; %s%s };\n' % (' '.join('float4 %s : %s;' % (x, 'COLOR0' if x == 'color' else 'TEXCOORD' + x[1:]) for x in ip), '' if fogoff else ' UNITY_FOG_COORDS(%d)' % free)
        cg += 'v2f vert(appdata v)\n{\n    v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o);\n' + v.text() + ('' if fogoff else '    UNITY_TRANSFER_FOG(o, o.pos);\n') + '    return o;\n}\n'
        body = f.text().replace('tex2D(unity_Lightmap, ', 'JAZZ_LM(unity_Lightmap, ')
        fog = '' if fogoff else '    UNITY_APPLY_FOG_COLOR(i.fogCoord, outc, float4(%s));\n' % (fogc[1] if fogc else '0,0,0,0') if fogc or mode == 'ForwardAdd' else '    UNITY_APPLY_FOG(i.fogCoord, outc);\n'
        cg += 'float4 frag(v2f i) : SV_Target\n{\n    float4 outc = 0;\n' + body + test + fog + '    return outc;\n}\n'
    if len(keys) > 1: cg += '#endif\n'
    end = p[fe:] if fi else p[ve:]
    head = re.sub(r'"SHADOWSUPPORT"="true"', '', head)
    return head + cg + 'ENDCG\n' + end[end.index('}') :] if end.strip() else head + cg + 'ENDCG\n }'

# ---- the few shaders that only have GLSL text (written by Unity's own optimiser, so very regular) ----
GSUB = re.compile(r'SubProgram "opengl " \{(.*?)"!!GLSL\n(.*?)\n?"\s*\}', re.S)
def glsl_programs(p):
    d = {}
    for m in GSUB.finditer(p):
        if 'FRAGMENT' not in m[2]: continue
        k = re.search(r'Keywords \{(.*?)\}', m[1]); d.setdefault(frozenset(re.findall(r'"(\w+)"', k[1])) if k else frozenset(), m[2])
    return d
GT = [(r'\bvec([234])\b', r'float\1'), (r'\bivec([234])\b', r'int\1'), (r'\bbvec([234])\b', r'bool\1'), (r'\bmat([234])\b', r'float\1x\1'), (r'\bmix\b', 'lerp'), (r'\bfract\b', 'frac'), (r'\binversesqrt\b', 'rsqrt'), (r'\bdFdx\b', 'ddx'), (r'\bdFdy\b', 'ddy'), (r'\bmod\b', 'gmod'), (r'\batan\b', 'gatan'), (r'\bpow \(', 'gpow ('),
    (r'\btexture2DLod \(', 'jtexlod ('), (r'\btextureCubeLod \(', 'jcubelod ('), (r'\btexture2DProj\b', 'jtexproj'), (r'\btexture2D\b', 'jtex'), (r'\btextureCube\b', 'jcube'), (r'\b(lowp|mediump|highp|uniform|varying|attribute) ', '')]
GMAT = {'gl_ModelViewProjectionMatrix': 'transpose(mul(UNITY_MATRIX_VP, unity_ObjectToWorld))', '_Object2World': 'transpose(unity_ObjectToWorld)', '_World2Object': 'transpose(unity_WorldToObject)', '_LightMatrix0': 'transpose(unity_WorldToLight)', 'unity_MatrixV': 'transpose(unity_MatrixV)', 'gl_ModelViewMatrix': 'transpose(mul(UNITY_MATRIX_V, unity_ObjectToWorld))'}
def operand(t, i):
    """end of the operand that starts at i"""
    m = re.compile(r'\s*[\w.]*\s*').match(t, i); j = m.end()
    if j < len(t) and t[j] == '(':
        d = 0
        while True:
            d += (t[j] == '(') - (t[j] == ')'); j += 1
            if d == 0: break
        m = re.compile(r'\.\w+').match(t, j); j = m.end() if m else j
    return j
def splat(t):
    """float3 (x) with a single value inside -> a cast, which spreads or cuts as GLSL does"""
    i = 0
    while True:
        m = re.compile(r'(?<![\w.])(float|int|bool)([234])\s*\(').search(t, i)
        if not m: return t
        d = 1; j = m.end(); comma = False
        while d: d += (t[j] == '(') - (t[j] == ')'); comma |= t[j] == ',' and d == 1; j += 1
        if not comma: t = t[:m.start()] + '((%s%s)(' % (m[1], m[2]) + t[m.end():j] + ')' + t[j:]
        i = m.end()
def glsl_body(src, stage, uni):
    t = re.sub(r'#(ifdef|endif|extension|define|version)[^\n]*', '', src)
    for m in re.finditer(r'uniform (?:lowp |mediump |highp )?(\w+) (\w+)(\[\d+\])?;', t): uni[m[2] + (m[3] or '')] = m[1]
    var = {m[2]: m[1] for m in re.finditer(r'varying (?:lowp |mediump |highp )?(\w+) (\w+);', t)}
    t = re.sub(r'^\s*(uniform|varying|attribute) .*;\s*$', '', t, flags=re.M); mats = set(re.findall(r'\bmat[234] (\w+)', t)) | {n for n, k in uni.items() if k.startswith('mat')} | set(GMAT) | {'unity_MatrixVP', 'unity_CameraToWorld', '_CameraToWorld'}
    cols = {}
    # matrix * something -> mul(something, matrix); matrices are held with their columns as rows
    while True:
        m = re.search(r'\b(%s) \* ' % '|'.join(sorted(mats, key=len, reverse=True)), t)
        if not m: break
        e = operand(t, m.end()); t = t[:m.start()] + 'mul(%s, %s\x01)' % (t[m.end():e].strip(), m[1]) + t[e:]
    t = t.replace('\x01', ''); t = re.sub(r'\b(\w+(?:\.\w+)?) \* (%s)\b(?!\[)' % '|'.join(sorted(mats, key=len, reverse=True)), r'mul(\2, \1)', t)
    for a, b in list(GMAT.items()) + [(x, 'transpose(%s)' % x) for x in ('unity_MatrixVP', 'unity_CameraToWorld')]: t = re.sub(r'\b%s\b' % a, b, t)
    for a, b in GT: t = re.sub(a, b, t)
    for a, b in (('gl_Vertex', 'v.vertex'), ('_CameraToWorld', 'transpose(unity_CameraToWorld)'), ('gl_Normal', 'v.normal'), ('gl_Color', 'v.color'), ('gl_Position', 'o.pos'), ('TANGENT', 'v.tangent'), ('gl_FragCoord', 'i.pos')): t = re.sub(r'\b%s\b' % a, b, t)
    t = re.sub(r'gl_MultiTexCoord(\d)', r'v.texcoord\1', t); t = re.sub(r'gl_FragData\[0\]|gl_FragColor', 'outc', t)
    t = re.sub(r'\b(xlv_\w+)', lambda m: ('o.' if stage == 'v' else 'i.') + m[1], t)
    for a, b in UNITY.items(): t = re.sub(r'(?<![\w.])%s\b' % a, lambda m: '_WorldSpaceCameraPos' if a == '_WorldSpaceCameraPos' else b, t)
    t = re.sub(r'unity_LightColor\[(\d)\]', r'(unity_LightColor[\1] * 0.5)', t); t = re.sub(r'gl_LightModel\.ambient', 'glstate_lightmodel_ambient', t)
    t = splat(t); t = re.sub(r'greaterThanEqual ?\((.+?), (.+?)\)', r'(\1 >= \2)', t); t = re.sub(r'lessThan ?\((.+?), (.+?)\)', r'(\1 < \2)', t)
    i = re.search(r'void main\s*\(\s*\)', t).start(); pre = re.sub(r'^\s*(const )?(?=(?:float|int|bool)[\dx]* \w+( =|;))', 'static ', t[:i], flags=re.M); b = t[t.index('{', i) + 1:t.rindex('}')]
    return pre, b, var
def glsl_pass(p, g, vi, fe):
    head = p[:vi]; mode = (re.search(r'"LIGHTMODE"="(\w+)"', head, re.I) or ['', ''])[1]
    var = pick(g, g, mode); srcs = {n: a for n, (a, _) in var.items()}
    if '' not in srcs:
        if len(g) == 1: srcs = {'': list(g.values())[0]}
        else: raise No('no plain GLSL variant')
    fogoff = re.search(r'Fog\s*\{\s*Mode\s+Off', head, re.I); at = re.search(r'AlphaTest\s+(Greater|GEqual)\s+(\[\w+\]|[\d.]+)', head, re.I); head = re.sub(r'\n\s*AlphaTest [^\n]*', '', head)
    fogc = re.search(r'Fog\s*\{.*?Color\s*\(([^)]*)\)', head, re.S | re.I)
    uni = {}; txt = ''; keys = [n for n in srcs if n] + ['']
    for j, n in enumerate(keys):
        a, b = srcs[n].split('#ifdef FRAGMENT'); vp_, vb, vv = glsl_body(a, 'v', uni); fp_, fb, fv = glsl_body(b, 'f', uni); vv = {**fv, **vv}
        if len(keys) > 1: txt += ('#if defined(%s)\n' % n if j == 0 else '#elif defined(%s)\n' % n) if n else '#else\n'
        txt += 'struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 color : COLOR; float4 texcoord0 : TEXCOORD0; float4 texcoord1 : TEXCOORD1; };\n'
        ty = lambda k: k.replace('vec', 'float'); txt += 'struct v2f { float4 pos : SV_POSITION; ' + ' '.join('%s %s : %s;' % (ty(k), x, 'COLOR0' if 'COLOR' in x else 'TEXCOORD%d' % q) for q, (x, k) in enumerate(sorted(vv.items()))) + ('' if fogoff else ' UNITY_FOG_COORDS(%d)' % len(vv)) + ' };\n'
        txt += vp_.strip() + '\nv2f vert(appdata v)\n{\n    v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o);\n' + vb + ('' if fogoff else '    UNITY_TRANSFER_FOG(o, o.pos);\n') + '    return o;\n}\n' + fp_.strip() + '\nfloat4 frag(v2f i) : SV_Target\n{\n    float4 outc = 0;\n' + fb
        txt += ('    clip(outc.a - %s - 0.0001);\n' % at[2].strip('[]') if at else '') + ('' if fogoff else '    UNITY_APPLY_FOG_COLOR(i.fogCoord, outc, float4(%s));\n' % (fogc[1] if fogc else '0,0,0,0') if fogc or mode == 'ForwardAdd' else '    UNITY_APPLY_FOG(i.fogCoord, outc);\n') + '    return outc;\n}\n'
    if len(keys) > 1: txt += '#endif\n'
    if at and at[2][0] == '[': uni.setdefault(at[2][1:-1], 'float')
    known = set(UNITY) | set(GMAT) | UMAT | {'_SpecColor', 'unity_ColorSpaceGrey', '_SpecColor', 'unity_Lightmap', 'unity_LightColor', 'unity_LightColor[8]', '_CameraToWorld', 'unity_LightColor[4]'}; GTY = {'sampler2DShadow': 'sampler2D', 'samplerCube': 'samplerCUBE'}
    dec = ''.join('%s %s;\n' % (GTY.get(k, k.replace('ivec', 'int').replace('vec', 'float').replace('mat4', 'float4x4')), n) for n, k in sorted(uni.items()) if n not in known and not n.startswith('gl_'))
    txt = txt.replace('jtex (unity_Lightmap,', 'JAZZ_LMS(')
    if '_LightMatrix0' in uni: dec += 'float4x4 unity_WorldToLight;\n'
    cg = 'CGPROGRAM\n#pragma vertex vert\n#pragma fragment frag\n#pragma target 3.0\n'
    if mode == 'ForwardBase' and len(keys) > 1: cg += '#pragma multi_compile _ %s\n' % ' '.join(keys[:-1])
    if mode == 'ForwardAdd' and len(keys) > 1: cg += '#pragma multi_compile DIRECTIONAL %s\n' % ' '.join(keys[:-1])
    if not fogoff: cg += '#pragma multi_compile_fog\n'
    cg += '#include "UnityCG.cginc"\n#include "Lighting.cginc"\n#define JAZZ_PROJ _ProjectionParams\n' + dec + GHELP + txt; end = p[fe:]
    return re.sub(r'"SHADOWSUPPORT"="true"', '', head) + cg + 'ENDCG\n' + end[end.index('}'):]
GHELP = """float gmod(float a, float b) { return a - b * floor(a / b); } float2 gmod(float2 a, float2 b) { return a - b * floor(a / b); } float2 gmod(float2 a, float b) { return a - b * floor(a / b); } float3 gmod(float3 a, float3 b) { return a - b * floor(a / b); } float3 gmod(float3 a, float b) { return a - b * floor(a / b); } float4 gmod(float4 a, float4 b) { return a - b * floor(a / b); }
float gatan(float a, float b) { return atan2(a, b); } float gatan(float a) { return atan(a); }
float gpow(float a, float b) { return pow(max(abs(a), 1e-20), b); } float2 gpow(float2 a, float2 b) { return pow(max(abs(a), 1e-20), b); } float3 gpow(float3 a, float3 b) { return pow(max(abs(a), 1e-20), b); } float4 gpow(float4 a, float4 b) { return pow(max(abs(a), 1e-20), b); }
#define jtex(s, uv) tex2D(s, (uv).xy)
#define jcube(s, d) texCUBE(s, (d).xyz)
#define jtexlod(s, uv, l) tex2Dlod(s, float4((uv).xy, 0, l))
#define jcubelod(s, d, l) texCUBElod(s, float4((d).xyz, l))
#define JAZZ_LMS(uv) UNITY_SAMPLE_TEX2D(unity_Lightmap, (uv).xy)
#define jtexproj(s, uv) tex2D(s, (uv).xy / (uv).w)
"""
SKIP = {'prepassbase', 'prepassfinal', 'shadowcollector', 'shadowcaster'}
CASTER = ' UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"\n'
def translate(s, notes):
    """whole shader text -> whole shader text"""
    i = s.index('SubShader'); out = s[:i]; good = 0; why = []
    while True:
        m = re.compile(r'SubShader\s*\{').search(s, i)
        if not m: break
        e = match(s, m.end() - 1); sub = s[m.start():e]; new = ''; j = 0; ok = True; cast = False
        for pm in re.finditer(r'\bPass\s*\{', sub):
            if pm.start() < j: continue
            pe = match(sub, pm.end() - 1); pt = sub[pm.start():pe]; mode = (re.search(r'"LIGHTMODE"="(\w+)"', pt, re.I) or ['', ''])[1].lower(); new += sub[j:pm.start()]; j = pe
            if mode in SKIP: cast |= mode == 'shadowcaster'; continue
            if mode in ('vertex', 'vertexlm', 'vertexlmrgbm') : continue
            try: new += translate_pass(pt, None)
            except No as x: ok = False; why.append(str(x)); break
        if ok:
            new += sub[j:]
            if cast: new = new.rstrip()[:-1] + CASTER + '}'
            if 'Pass' in new: out += new + '\n'; good += 1
        i = e
    if not good: raise No('; '.join(why) or 'nothing usable')
    tail = s[i:]; tail = re.sub(r'Fallback "([^"]+)"', lambda m: 'Fallback "%s"' % {'Diffuse': 'Legacy Shaders/Diffuse', 'VertexLit': 'Legacy Shaders/VertexLit', 'Specular': 'Legacy Shaders/Specular', 'Transparent/VertexLit': 'Legacy Shaders/Transparent/VertexLit', 'Transparent/Diffuse': 'Legacy Shaders/Transparent/Diffuse', 'Transparent/Cutout/VertexLit': 'Legacy Shaders/Transparent/Cutout/VertexLit', 'Bumped Diffuse': 'Legacy Shaders/Bumped Diffuse', 'Bumped Specular': 'Legacy Shaders/Bumped Specular', 'Reflective/VertexLit': 'Legacy Shaders/Reflective/VertexLit', 'Self-Illumin/VertexLit': 'Legacy Shaders/Self-Illumin/VertexLit'}.get(m[1], 'Legacy Shaders/VertexLit') if m[1] != 'Off' else 'Off', tail)
    tail = re.sub(r'CustomEditor "[^"]*"', '', tail); out = out + tail
    if why: notes.append('a sub-shader was dropped: ' + '; '.join(why))
    return out
if __name__ == '__main__':
    import glob, os, sys
    os.makedirs(sys.argv[2], exist_ok=True); ok = bad = 0
    for f in sorted(glob.glob(sys.argv[1] + '/*.txt')):
        n = []
        try: open(os.path.join(sys.argv[2], os.path.basename(f)[:-4] + '.shader'), 'w').write(translate(open(f).read(), n)); ok += 1; [print(os.path.basename(f)[:-4], x) for x in n]
        except No as x: bad += 1; print('NO', os.path.basename(f)[:-4], '|', str(x)[:200])
    print(ok, 'translated', bad, 'not')
