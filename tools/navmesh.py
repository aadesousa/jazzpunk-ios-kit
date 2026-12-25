"""Reads the walkable polygons out of a Unity 4.7 navigation mesh (Detour tiles). Unity 2022 cannot load that data, so the editor bakes a new
mesh from exactly these polygons."""
import re, struct
def triangles(asset_text):
    d = bytes.fromhex(re.search(r'm_MeshData: (\w+)', asset_text)[1]); magic, ver, tiles = struct.unpack('<4sII', d[:12]); assert magic == b'TESM' and ver == 1
    p = 40; V, T, seen = [], [], 0; radius = height = climb = 0
    for _ in range(tiles):
        ref, size = struct.unpack('<II', d[p:p + 8]); p += 8; t = d[p:p + size]; p += size
        if not size: continue
        h = struct.unpack('<4s15I10f', t[:104]); assert h[0] == b'VAND' and h[1] == 13, h[:2]
        npoly, nvert = h[6], h[7]; height, radius, climb = h[16:19]; bmin, bmax = h[19:22], h[22:25]; o = 104
        vs = [struct.unpack('<3f', t[o + 12 * i:o + 12 * i + 12]) for i in range(nvert)]; o += 12 * nvert; base = len(V); V += vs
        for i in range(npoly):
            q = t[o + 36 * i:o + 36 * i + 36]; link, *w = struct.unpack('<I12HIBB2x', q); vc, at = w[13], w[14]
            if at >> 6 == 1: continue # a jump link
            assert 3 <= vc <= 6 and max(w[:vc]) < nvert, (i, vc, w)
            for k in range(1, vc - 1): T.append((base + w[0], base + w[k], base + w[k + 1]))
        for v in vs: assert all(bmin[a] - 5 <= v[a] <= bmax[a] + 5 for a in (0, 2)), (v, bmin, bmax)
        seen += npoly
    assert p == len(d), (p, len(d)); return V, T, dict(radius=radius, height=height, climb=climb, tiles=tiles, polys=seen)
if __name__ == '__main__':
    import glob, sys
    for f in sorted(glob.glob(sys.argv[1] + '/*.asset')):
        V, T, i = triangles(open(f).read())
        a = sum(abs((V[y][0] - V[x][0]) * (V[z][2] - V[x][2]) - (V[z][0] - V[x][0]) * (V[y][2] - V[x][2])) / 2 for x, y, z in T); up = sum(((V[y][2] - V[x][2]) * (V[z][0] - V[x][0]) - (V[y][0] - V[x][0]) * (V[z][2] - V[x][2])) > 0 for x, y, z in T)
        print(f.split('/')[-1], len(V), 'corners', len(T), 'triangles', i, 'area %.0f' % a, 'facing up %d%%' % (100 * up / max(1, len(T))))
