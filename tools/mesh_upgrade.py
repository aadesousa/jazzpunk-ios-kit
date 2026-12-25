"""Rewrites a Unity 4.7 mesh asset as a Unity 2022.3 one. Vertex bytes are copied, only the description around them changes:
4.7 channels are position, normal, colour, uv, uv2, tangent; 2022 has 14 in another order and keeps skin weights in the vertex data."""
import math, re, struct
ZERO = 'm_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}'
FROM47 = {0: 0, 1: 1, 2: 3, 3: 4, 4: 5, 5: 2}

def section(t, name):
    """the indented text below '  name:' (or what follows it on the line)"""
    m = re.search(r'^  %s:(.*)\n((?:   .*\n|  - .*\n)*)' % re.escape(name), t, re.M)
    return (m[1].strip(), m[2]) if m else ('', '')
def num(t, name): return int(re.search(r'\b%s: (-?\d+)' % name, t)[1])

def packed(cm, name, comps):
    b = section('  ' + cm.replace('\n    ', '\n  ').lstrip(), name)[1]; n = num(b, 'm_NumItems')
    if n == 0: return []
    data = bytes.fromhex(re.search(r'm_Data: ?(\w*)', b)[1]); bits = num(b, 'm_BitSize'); big = int.from_bytes(data, 'little'); mask = (1 << bits) - 1
    v = [big >> i * bits & mask for i in range(n)] if n * bits < 4000 else unpack(data, n, bits)
    r = re.search(r'm_Range: (\S+)', b)
    if not r: return v
    rng, st = float(r[1]), float(re.search(r'm_Start: (\S+)', b)[1]); return [x / mask * rng + st for x in v]
def unpack(data, n, bits):
    out = []; acc = have = p = 0
    for _ in range(n):
        while have < bits: acc |= data[p] << have; have += 8; p += 1
        out.append(acc & (1 << bits) - 1); acc >>= bits; have -= bits
    return out

def decode(t):
    """(vertex count, {modern channel: (format, dimension, [bytes per vertex])}, index bytes, submeshes)"""
    vd = section(t, 'm_VertexData')[1]; n = num(vd, 'm_VertexCount'); raw = bytes.fromhex(re.search(r'_typelessdata: ?(\w*)', vd)[1])
    chans = [tuple(map(int, c)) for c in re.findall(r'- stream: (\d+)\n      offset: (\d+)\n      format: (\d+)\n      dimension: (\d+)', vd)]
    streams = [tuple(map(int, s)) for s in re.findall(r'- channelMask: (\d+)\n      offset: (\d+)\n      stride: (\d+)', vd)]
    ib = bytes.fromhex(re.search(r'^  m_IndexBuffer: ?(\w*)', t, re.M)[1]); ch = {}
    if n:
        for i, (s, off, fmt, dim) in enumerate(chans):
            if not dim: continue
            if fmt == 2: dim2, size = 4, 4 * dim  # colour: one item of four bytes
            else: assert fmt == 0, fmt; dim2, size = dim, 4 * dim
            _, so, st = streams[s]; ch[FROM47[i]] = (fmt, dim2, [raw[so + k * st + off:so + k * st + off + size] for k in range(n)])
    subs = [tuple(num(b, k) for k in ('firstByte', 'indexCount', 'topology', 'firstVertex', 'vertexCount')) + (b[b.index('    localAABB'):],) for b in re.split(r'^  - serializedVersion: 2\n', section(t, 'm_SubMeshes')[1], flags=re.M)[1:]]
    cm = section(t, 'm_CompressedMesh')[1]; cv = packed(cm, 'm_Vertices', 3)
    if cv:
        n = len(cv) // 3; f = lambda v, d: [struct.pack('<%df' % d, *v[i * d:i * d + d]) for i in range(len(v) // d)]
        ch[0] = (0, 3, f(cv, 3)); uv = packed(cm, 'm_UV', 2)
        if uv: ch[4] = (0, 2, f(uv[:n * 2], 2)); 
        if len(uv) >= n * 4: ch[5] = (0, 2, f(uv[n * 2:n * 4], 2))
        def unit(name, sign, w=None):
            v, s = packed(cm, name, 2), packed(cm, sign, 1); o = []
            for i in range(len(v) // 2):
                x, y = v[2 * i], v[2 * i + 1]; z2 = 1 - x * x - y * y; z = math.sqrt(z2) if z2 > 0 else 0.0
                if z2 <= 0: l = math.hypot(x, y); x, y = x / l, y / l
                if s[i * (2 if w else 1)] == 0: z = -z
                o.append(struct.pack('<4f', x, y, z, 1.0 if s[2 * i + 1] else -1.0) if w else struct.pack('<3f', x, y, z))
            return o
        nn = unit('m_Normals', 'm_NormalSigns'); tt = unit('m_Tangents', 'm_TangentSigns', True)
        if nn: ch[1] = (0, 3, nn)
        if tt: ch[2] = (0, 4, tt)
        assert not packed(cm, 'm_Weights', 1) and not packed(cm, 'm_Colors', 1); ib = struct.pack('<%dH' % len(tr := packed(cm, 'm_Triangles', 1)), *tr)
    sk = section(t, 'm_Skin')[1]
    if sk:
        w = [struct.pack('<4f', *map(float, x)) for x in re.findall(r'weight\[0\]: (\S+)\n    weight\[1\]: (\S+)\n    weight\[2\]: (\S+)\n    weight\[3\]: (\S+)', sk)]
        b = [struct.pack('<4I', *map(int, x)) for x in re.findall(r'boneIndex\[0\]: (\d+)\n    boneIndex\[1\]: (\d+)\n    boneIndex\[2\]: (\d+)\n    boneIndex\[3\]: (\d+)', sk)]
        assert len(w) == len(b) == n; ch[12] = (0, 4, w); ch[13] = (10, 4, b)
    return n, ch, ib, subs

def bone_boxes(n, ch, bind):
    """box of the vertices each bone moves, in that bone's space"""
    if 12 not in ch: return ''
    box = [None] * len(bind)
    for k in range(n):
        p = struct.unpack('<3f', ch[0][2][k])
        for w, b in zip(struct.unpack('<4f', ch[12][2][k]), struct.unpack('<4I', ch[13][2][k])):
            if w <= 0 or b >= len(bind): continue
            m = bind[b]; q = [sum(m[4 * r + c] * (p[c] if c < 3 else 1) for c in range(4)) for r in range(3)]
            box[b] = [[min(a, x) for a, x in zip(box[b][0], q)], [max(a, x) for a, x in zip(box[b][1], q)]] if box[b] else [q, q]
    return ''.join('  - m_Min: {x: %r, y: %r, z: %r}\n    m_Max: {x: %r, y: %r, z: %r}\n' % (*(b[0] if b else [float('inf')] * 3), *(b[1] if b else [float('-inf')] * 3)) for b in box).replace('-inf', '-Infinity').replace('inf', 'Infinity')

def upgrade(t):
    n, ch, ib, subs = decode(t)
    # one stream for the geometry, one for the skin, each starting on a 16 byte line
    chans = ['    - stream: 0\n      offset: 0\n      format: 0\n      dimension: 0\n'] * 14; data = bytearray()
    for s, ids in enumerate(([i for i in range(12) if i in ch], [i for i in (12, 13) if i in ch])):
        if not ids: continue
        data += bytes(-len(data) % 16); off = 0
        for i in ids: chans[i] = '    - stream: %d\n      offset: %d\n      format: %d\n      dimension: %d\n' % (s, off, ch[i][0], ch[i][1]); off += len(ch[i][2][0])
        data += b''.join(map(b''.join, zip(*(ch[i][2] for i in ids))))
    out_ib = bytearray(); st = ''
    for fb, ic, topo, fv, vc, box in subs:
        d = ib[fb:fb + 2 * ic]
        if topo == 1:
            s = struct.unpack('<%dH' % ic, d); tri = []
            for i in range(ic - 2):
                a, b, c = s[i:i + 3]
                if a != b and b != c and a != c: tri += (a, b, c) if i % 2 == 0 else (b, a, c)
            d = struct.pack('<%dH' % len(tri), *tri); topo = 0
        st += '  - serializedVersion: 2\n    firstByte: %d\n    indexCount: %d\n    topology: %d\n    baseVertex: 0\n    firstVertex: %d\n    vertexCount: %d\n%s' % (len(out_ib), len(d) // 2, topo, fv, vc, box); out_ib += d
    bp = section(t, 'm_BindPose'); mats = [[float(x) for x in re.findall(r'e\d\d: (\S+)', b)] for b in re.split(r'^  - ', bp[1], flags=re.M)[1:]]
    assert all(len(m) == 16 for m in mats)
    boxes = bone_boxes(n, ch, mats); shapes = section(t, 'm_Shapes'); name = re.search(r'^  m_Name:.*(?:\n    .*)*', t, re.M)[0]
    bones = re.search(r'^  m_BoneNameHashes:.*', t, re.M)[0]; root = re.search(r'^  m_RootBoneNameHash:.*', t, re.M)[0]
    v = lambda k: section(t, k)[0]; pk = lambda k, f: '    %s:\n      m_NumItems: 0\n%s      m_Data:\n      m_BitSize: 0\n' % (k, '      m_Range: 0\n      m_Start: 0\n' if f else '')
    comp = ''.join(pk(k, f) for k, f in (('m_Vertices', 1), ('m_UV', 1), ('m_Normals', 1), ('m_Tangents', 1), ('m_Weights', 0), ('m_NormalSigns', 0), ('m_TangentSigns', 0), ('m_FloatColors', 1), ('m_BoneIndices', 0), ('m_Triangles', 0)))
    return (t[:t.index('Mesh:\n')] + 'Mesh:\n  m_ObjectHideFlags: 0\n  ' + ZERO + '\n' + name + '\n  serializedVersion: 11\n  m_SubMeshes:' + ('\n' + st if st else ' []\n') +
        '  m_Shapes:\n' + shapes[1] + '  m_BindPose:' + ('\n' + bp[1] if mats else ' []\n') + bones + '\n' + root + '\n  m_BonesAABB:' + ('\n' + boxes if boxes else ' []\n') +
        '  m_VariableBoneCountWeights:\n    m_Data:\n  m_MeshCompression: 0\n  m_IsReadable: 1\n  m_KeepVertices: 1\n  m_KeepIndices: 1\n  m_IndexFormat: 0\n  m_IndexBuffer: ' + out_ib.hex() + '\n'
        '  m_VertexData:\n    serializedVersion: 3\n    m_VertexCount: %d\n    m_Channels:\n%s    m_DataSize: %d\n    _typelessdata: %s\n' % (n, ''.join(chans), len(data), data.hex()) +
        '  m_CompressedMesh:\n' + comp + '    m_UVInfo: 0\n  m_LocalAABB:\n' + section(t, 'm_LocalAABB')[1] + '  m_MeshUsageFlags: %s\n  m_CookingOptions: 30\n  m_BakedConvexCollisionMesh:\n  m_BakedTriangleCollisionMesh:\n  m_MeshMetrics[0]: 1\n  m_MeshMetrics[1]: 1\n  m_MeshOptimizationFlags: 1\n  m_StreamData:\n    serializedVersion: 2\n    offset: 0\n    size: 0\n    path:\n' % v('m_MeshUsageFlags')), (n, sum(len(ch[i][2][0]) for i in ch) if n else 0, len(out_ib) // 2)

def check(new):
    """reads the 2022 layout back from scratch: every channel must stay inside its stream and every index inside the vertices"""
    vd = section(new, 'm_VertexData')[1]; n = num(vd, 'm_VertexCount'); raw = bytes.fromhex(re.search(r'_typelessdata: ?(\w*)', vd)[1]); size = {0: 4, 2: 1, 10: 4}
    c = [tuple(map(int, x)) for x in re.findall(r'- stream: (\d+)\n      offset: (\d+)\n      format: (\d+)\n      dimension: (\d+)', vd)]; assert len(c) == 14
    stride = [sum(size[f] * d for s, o, f, d in c if s == k) for k in (0, 1)]; start = [0, stride[0] * n + 15 & ~15]
    assert len(raw) == (start[1] + stride[1] * n if stride[1] else stride[0] * n), 'size'
    ib = bytes.fromhex(re.search(r'^  m_IndexBuffer: ?(\w*)', new, re.M)[1]); assert not ib or max(struct.unpack('<%dH' % (len(ib) // 2), ib)) < n, 'index'
    return {i: [raw[start[s] + k * stride[s] + o:start[s] + k * stride[s] + o + size[f] * d] for k in range(n)] for i, (s, o, f, d) in enumerate(c) if d}
if __name__ == '__main__':
    import collections, glob, sys
    c = collections.Counter()
    for f in glob.glob(sys.argv[1] + '/**/*.asset', recursive=True):
        t = open(f, encoding='utf-8').read()
        if '--- !u!43 ' not in t[:200]: continue
        new, (n, st, ni) = upgrade(t); got = check(new); want = decode(t)[1]; assert got == {i: x[2] for i, x in want.items()} or n == 0, f
        lo = section(t, 'm_LocalAABB')[1]; ctr, ext = [[float(x) for x in re.findall(r'[xyz]: ([^,}]+)', l)] for l in lo.strip().split('\n')]
        if n:
            p = [struct.unpack('<3f', x) for x in got[0]]; e = max(abs(max(q[a] for q in p) + min(q[a] for q in p) - 2 * ctr[a]) for a in range(3)); c['box agrees' if e <= 1e-3 * max(1, max(ext)) else 'box differs'] += 1
        c['meshes'] += 1; c['vertices'] += n; c['triangles'] += ni // 3
    print(dict(c))
