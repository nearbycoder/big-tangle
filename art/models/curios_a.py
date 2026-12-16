"""
Lost things, first half, and the small tools all the curios files share.
Only defines things. `curios.py` is the file to run:  blender -b --factory-startup --python art/models/curios.py -- gnome
"""
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *
from mathutils.geometry import delaunay_2d_cdt, convex_hull_2d, tessellate_polygon
V = Vector


# ---- tools ---------------------------------------------------------------------------------------------------------------
def sketch():
    """A loose Part that belongs to no model: draw in it, change it, then put() it somewhere."""
    return Part(None, "sketch")


def put(p, t, at=(0, 0, 0), rot=(0, 0, 0), scale=1):
    """Copies a sketch into a part with its colours, glow and material."""
    n = len(p.f); p.mesh(t.v, t.f, list(t.fc), at, rot, scale, uv=t.uv); p.fx[n:] = list(t.fx); return p


def aim(d):
    """Euler degrees that turn +Z towards d."""
    return tuple(math.degrees(a) for a in V(d).to_track_quat("Z", "Y").to_euler("XYZ"))


def polar(r, a, b=0):
    """Point on a sphere. a = degrees around Z (0 = front, 90 = +X), b = degrees up."""
    a, b = math.radians(a), math.radians(b); return V((math.sin(a) * math.cos(b), -math.cos(a) * math.cos(b), math.sin(b))) * r


def tree_of(*parts):
    v, f = [], []
    for q in parts: o = len(v); v += q.v; f += [[o + k for k in x] for x in q.f]
    return BVHTree.FromPolygons(v, f)


def compact(p):
    """Forgets faces without area and corners without a face."""
    ok = [sum(((p.v[f[i]] - p.v[f[0]]).cross(p.v[f[(i + 1) % len(f)]] - p.v[f[0]]) for i in range(len(f))), V((0, 0, 0))).length > 1e-9 for f in p.f]
    for name in ("f", "fc", "fx", "uv"): setattr(p, name, [x for x, o in zip(getattr(p, name), ok) if o])
    used = sorted({k for f in p.f for k in f}); m = {k: i for i, k in enumerate(used)}
    p.v = [p.v[k] for k in used]; p.f = [[m[k] for k in f] for f in p.f]


def keep(p, fn):
    """Drops every face for which fn(middle, normal) is false."""
    ok = []
    for f in p.f:
        a, b, c = (p.v[k] for k in f[:3]); n = sum(((p.v[f[i]] - a).cross(p.v[f[(i + 1) % len(f)]] - a) for i in range(len(f))), V((0, 0, 0)))
        ok.append(fn(sum((p.v[k] for k in f), V((0, 0, 0))) / len(f), n.normalized() if n.length > 0 else n))
    for name in ("f", "fc", "fx", "uv"): setattr(p, name, [x for x, o in zip(getattr(p, name), ok) if o])
    compact(p); return p


def loft(p, rings, color, caps=(True, True), closed=True, mat=PAINT, glow=0.0, at=(0, 0, 0), rot=(0, 0, 0), scale=1):
    """Skin over rings with the same number of points. Rings run counter-clockwise around the direction they stack in. color: one, or one per band."""
    n = len(rings[0]); R = [[V(q) for q in r] for r in rings]; faces, cols, uvs = [], [], []; run = 0.0
    many = isinstance(color, list)
    for j in range(len(R) - 1):
        step = sum((R[j + 1][i] - R[j][i]).length for i in range(n)) / n; ua = 0.0; ub = 0.0
        for i in range(n if closed else n - 1):
            k = (i + 1) % n; la, lb = (R[j][k] - R[j][i]).length, (R[j + 1][k] - R[j + 1][i]).length
            faces.append((j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i)); cols.append(color[min(j, len(color) - 1)] if many else color)
            uvs.append([(ua, run), (ua + la, run), (ub + lb, run + step), (ub, run + step)]); ua += la; ub += lb
        run += step
    e = (len(R) - 1) * n
    if caps[0]: faces.append(tuple(range(n - 1, -1, -1))); cols.append(color[0] if many else color); uvs.append([(R[0][i].x + R[0][i].z, R[0][i].y) for i in range(n - 1, -1, -1)])
    if caps[1]: faces.append(tuple(e + i for i in range(n))); cols.append(color[-1] if many else color); uvs.append([(R[-1][i].x + R[-1][i].z, R[-1][i].y) for i in range(n)])
    return p.mesh([q for r in R for q in r], faces, cols, at, rot, scale, mat, glow, uvs)


def oval(rx, ry, z=0.0, n=16, pw=2.0, cx=0.0, cy=0.0, turn=0.0):
    """Super-ellipse ring in the XY plane. pw 2 = ellipse, 4 = soft box."""
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n + math.radians(turn); c, s = math.cos(a), math.sin(a); e = 2 / pw
        out.append(V((cx + rx * math.copysign(abs(c) ** e, c), cy + ry * math.copysign(abs(s) ** e, s), z)))
    return out


def blend(p, draw, tris, voxel, color, smooth=8, mat=PAINT, glow=0.0):
    """Melts everything draw(sketch) draws into one soft skin of about `tris` triangles. For plush, rubber and foam."""
    t = sketch(); draw(t); me = bpy.data.meshes.new("blend"); me.from_pydata(t.v, [], t.f); ob = bpy.data.objects.new("blend", me); bpy.context.collection.objects.link(ob)
    a = ob.modifiers.new("a", "REMESH"); a.mode = "VOXEL"; a.voxel_size = voxel
    b = ob.modifiers.new("b", "SMOOTH"); b.factor = 0.5; b.iterations = smooth
    dg = bpy.context.evaluated_depsgraph_get(); dg.update(); ev = ob.evaluated_get(dg).data; n = sum(len(x.vertices) - 2 for x in ev.polygons)
    d = ob.modifiers.new("d", "DECIMATE"); d.ratio = min(1, tris / max(n, 1))
    dg = bpy.context.evaluated_depsgraph_get(); dg.update(); ev = ob.evaluated_get(dg).data
    vs = [v.co.copy() for v in ev.vertices]; fs = [tuple(x.vertices) for x in ev.polygons]; bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
    return p.mesh(vs, fs, color, mat=mat, glow=glow)


def carve(p, body, cutters, inside, mat=PAINT, glow=0.0):
    """Cuts sketches out of a sketch and puts the rest in p. Cut faces get the colour `inside`."""
    def ob_of(t):
        me = bpy.data.meshes.new("c"); me.from_pydata(t.v, [], t.f); o = bpy.data.objects.new("c", me); bpy.context.collection.objects.link(o); return o
    a = ob_of(body); bm = bmesh.new(); bm.from_mesh(a.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(a.data); bm.free(); bs = [ob_of(c) for c in cutters]
    for b in bs: m = a.modifiers.new("b", "BOOLEAN"); m.operation = "DIFFERENCE"; m.solver = "EXACT"; m.object = b
    dg = bpy.context.evaluated_depsgraph_get(); dg.update(); ev = a.evaluated_get(dg).data
    vs = [v.co.copy() for v in ev.vertices]; fs = [tuple(x.vertices) for x in ev.polygons]; mid = [(x.center.copy(), x.normal.copy()) for x in ev.polygons]
    for o in [a] + bs: bpy.data.objects.remove(o)
    tr = tree_of(body); cols, fx = [], []
    for c, n in mid:
        h = tr.find_nearest(c); near = h[0] is not None and h[3] < 1.5e-3 and h[1].dot(n) > 0.7
        cols.append(body.fc[h[2]] if near else inside); fx.append(body.fx[h[2]] if near else (glow, mat))
    s = len(p.f); p.mesh(vs, fs, cols); p.fx[s:] = fx; return p


CAPS = {}
def glyphs(s, size, depth, font, spacing, bend):
    """Like Part.text, but `size` is the real height of a capital and curves are one step coarser (half the triangles)."""
    def build(body, sz):
        cu = bpy.data.curves.new("t", "FONT"); cu.body = body; cu.font = bpy.data.fonts.load(os.path.join(FONTS, font), check_existing=True); cu.size = sz; cu.extrude = depth / 2
        cu.align_x = "CENTER"; cu.space_character = spacing; cu.resolution_u = 2 if "Pacifico" in font else 1; ob = bpy.data.objects.new("t", cu); bpy.context.collection.objects.link(ob)
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=sz * 0.004)
        bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); v = [V((x.co.x, -x.co.z, x.co.y)) for x in bm.verts]; bm.verts.index_update(); f = [[x.index for x in fa.verts] for fa in bm.faces]; bm.free(); return v, f
    if font not in CAPS: CAPS[font] = max(q.z for q in build("H", 1.0)[0])
    v, f = build(s, size / CAPS[font])
    if bend: v = [V((math.sin(q.x / bend) * (bend + q.z), q.y, math.cos(q.x / bend) * (bend + q.z) - bend)) for q in v]
    return v, f


def letters(p, s, size, at, color, rot=(0, 0, 0), depth=0.012, onto=None, lift=0.0, font="Bungee-Regular.ttf", spacing=1.0, bend=0.0, flat=False, mat=PAINT, glow=0.0):
    """Raised lettering without its hidden back. onto = tree_of(...) makes it hug that surface (looking along the text's own +Y). flat = ink, no sides."""
    t = sketch(); t.mesh(*glyphs(s, size, depth, font, spacing, bend), color, mat=mat, glow=glow)
    keep(t, (lambda c, n: n.y < -0.5) if flat else (lambda c, n: n.y < 0.5))
    M = Matrix.Translation(V(at)) @ rotm(rot); out = []
    for q in t.v:
        front = q.y < 0
        if onto:
            h = onto.ray_cast(M @ V((q.x, -3, q.z)), (M.to_3x3() @ V((0, 1, 0))).normalized())
            base = h[0] if h[0] is not None else M @ V((q.x, 0, q.z)); n = M.to_3x3() @ V((0, -1, 0))
            if h[0] is not None: n = (n + h[1]).normalized()
            out.append(base + n * (lift + (depth if front else -0.002)))
        else: out.append(M @ V((q.x, q.y - lift, q.z)))
    t.v = out; return put(p, t)


def rotm(rot): return Euler([math.radians(a) for a in rot], "XYZ").to_matrix().to_4x4()


def cut_through(p, start, co, no):
    """Splits the faces from index `start` on along a plane, so the part can be creased there."""
    co, no = V(co), V(no).normalized(); new = {"f": [], "fc": [], "fx": [], "uv": []}; made = {}
    for i in range(start, len(p.f)):
        f, uv = p.f[i], p.uv[i]; d = [(p.v[k] - co).dot(no) for k in f]
        if min(d) > -1e-5 or max(d) < 1e-5: pieces = [(f, uv)]
        else:
            sides = []
            for sg in (1, -1):
                ff, uu = [], []
                for a in range(len(f)):
                    b = (a + 1) % len(f)
                    if d[a] * sg >= 0: ff.append(f[a]); uu.append(uv[a])
                    if d[a] * d[b] < 0:
                        key = (min(f[a], f[b]), max(f[a], f[b])); t = d[a] / (d[a] - d[b])
                        if key not in made: made[key] = len(p.v); p.v.append(p.v[f[a]].lerp(p.v[f[b]], t))
                        ff.append(made[key]); uu.append((uv[a][0] * (1 - t) + uv[b][0] * t, uv[a][1] * (1 - t) + uv[b][1] * t))
                if len(ff) > 2: sides.append((ff, uu))
            pieces = sides
        for ff, uu in pieces: new["f"].append(list(ff)); new["fc"].append(p.fc[i]); new["fx"].append(p.fx[i]); new["uv"].append(uu)
    for k in new: getattr(p, k)[start:] = new[k]


def crease(p, start, co, no, axis, angle):
    """Folds what lies beyond the plane (co, no) around `axis`, like a bent road sign."""
    cut_through(p, start, co, no); co, no = V(co), V(no).normalized(); R = Matrix.Rotation(math.radians(angle), 3, V(axis).normalized())
    for k in {k for f in p.f[start:] for k in f}:
        if (p.v[k] - co).dot(no) > 1e-5: p.v[k] = R @ (p.v[k] - co) + co


def wrap(p, at, axis, r=0.012, color=C.twine, mat=ROPE, seg=5, sink=0.1, of=None):
    """One turn of twine pulled tight around whatever p holds, in the plane through `at` with normal `axis`."""
    n = V(axis).normalized(); o = V(at); u = n.orthogonal().normalized(); w = n.cross(u); pts = []
    for q in (of or [p]):
        d = [(x - o).dot(n) for x in q.v]
        for f in q.f:
            for i in range(len(f)):
                a, b = f[i - 1], f[i]
                if (d[a] < 0) != (d[b] < 0): e = q.v[a].lerp(q.v[b], d[a] / (d[a] - d[b])) - o; pts.append((e.dot(u), e.dot(w)))
    if len(pts) < 3: return None
    h = [V(pts[i]) for i in convex_hull_2d(pts)]
    if sum(h[i - 1].x * h[i].y - h[i].x * h[i - 1].y for i in range(len(h))) < 0: h.reverse()
    again = True
    while again and len(h) > 4:                                             # forget corners a rope this thick would not feel
        again = False
        for i in range(len(h)):
            a, b, c = h[i - 1], h[i], h[(i + 1) % len(h)]; e = c - a
            off = abs(e.x * (b.y - a.y) - e.y * (b.x - a.x)) / max(e.length, 1e-9)
            if (b - a).length < r * 1.5 or off < r * 0.4: del h[i]; again = True; break
    out = []; push = r * (1 - sink)
    for i in range(len(h)):
        d1, d2 = (h[i] - h[i - 1]).normalized(), (h[(i + 1) % len(h)] - h[i]).normalized(); a1 = math.atan2(-d1.x, d1.y); turn = math.atan2(d1.x * d2.y - d1.y * d2.x, d1.dot(d2))
        k = max(1, round(turn / math.radians(62))) if turn > math.radians(42) else 0
        for j in range(k + 1):
            a = a1 + turn * (j / k if k else 0.5); out.append(o + u * (h[i].x + math.cos(a) * push) + w * (h[i].y + math.sin(a) * push))
    p.tube(out, r, color, seg, True, mat); return out


def bind(p, at, axis, turns=3, gap=0.03, r=0.012, tilt=7, color=C.twine, mat=ROPE, seed=1, seg=5, of=None):
    """A few turns side by side, no two quite parallel or quite the same colour."""
    R = random.Random(seed); n = V(axis).normalized(); t = math.tan(math.radians(tilt)); out = []
    for i in range(turns):
        out.append(wrap(p, V(at) + n * (i - (turns - 1) / 2) * gap, n + V([R.uniform(-t, t) for _ in range(3)]), r, shade(color, R.uniform(-0.16, 0.14)), mat, seg, of=of))
    return out


def tail(p, at, out, length=0.25, r=0.012, color=C.twine, mat=ROPE, curl=1.0, seed=1, seg=5, knot=True, steps=6):
    """The loose end: a knot, an arc, a curl and a frayed tip."""
    R = random.Random(seed); S = V(at); out = V(out).normalized(); side = out.cross(V((0, 0, 1))); side = side.normalized() if side.length > 0.1 else V((1, 0, 0)); L = length; pts = []
    for i in range(steps + 1):
        t = i / steps; pts.append(S + out * L * 0.5 * math.sin(min(1, t * 1.25) * math.pi * 0.5) + V((0, 0, -1)) * L * (0.95 * t * t - 0.25 * t) + side * L * 0.22 * math.sin(t * math.pi * 1.7 * curl) * t)
    p.tube(pts, r, color, seg, False, mat)
    if knot: p.ball(r * 2.1, S + out * r * 0.6, shade(color, -0.08), 6, 3, mat=mat)
    d = (pts[-1] - pts[-2]).normalized()
    for k in range(3):
        e = pts[-1] + (d + V([R.uniform(-0.7, 0.7) for _ in range(3)])) * r * 3.2; p.tube([pts[-1] - d * r * 0.5, e], [r * 0.6, r * 0.12], shade(color, 0.12), 3, False, mat)
    return pts


def wound(p, r, color, at=(0, 0, 0), strands=3, groove=0.14, mat=WOOL, glow=0.0, turn=(0, 0, 0), dark=0.42, colors=None, edge=0.55, puff=0.035):
    """A ball of yarn for next to nothing: a closed ball of six woven patches, each a few fat strands, neighbours running crosswise. 48 * strands triangles."""
    M = rotm(turn); X, Y, Z = (V(M.col[i][:3]) for i in range(3)); at = V(at); k = 0; side = 1 - groove * edge
    for n, a, b in ((X, Y, Z), (-X, Y, -Z), (Y, Z, X), (-Y, Z, -X), (Z, X, Y), (-Z, X, -Y)):
        def seam(sa, t):                                                   # where a strand dives under the neighbour: on the neighbour's own edge
            A, B = (n + a * sa + b * math.copysign(1, t or 1)).normalized() * side, (n + a * sa).normalized() * side; return B.lerp(A, abs(t))
        for i in range(strands):
            c = colors[k % len(colors)] if colors else color; k += 1; vs = []
            for sa in (-1, 0, 1):
                for e in (0, 1, 2):
                    t = 2 * (i + e / 2) / strands - 1; rim = abs(t) > 0.999
                    q = seam(sa, t) if sa else (n + b * math.tan(t * math.pi / 4)).normalized() * (1.0 if e == 1 else side if rim else 1 - groove)
                    vs.append(at + (q * (1 + puff) if e == 1 and sa else q) * r)
            L = r * 0.8; us = [[(e * r * 0.3, j * L), (e * r * 0.3, j * L + L), (e * r * 0.3 + r * 0.3, j * L + L), (e * r * 0.3 + r * 0.3, j * L)] for j in (0, 1) for e in (0, 1)]
            p.mesh(vs, [(j * 3 + e, j * 3 + e + 3, j * 3 + e + 4, j * 3 + e + 1) for j in (0, 1) for e in (0, 1)], c, mat=mat, glow=glow, uv=us)
    mine = [tuple(round(x, 4) for x in c) for c in (colors or [color])]; ridges = []
    def groovy(w, nn, c):
        if tuple(round(x, 4) for x in c[:3]) not in mine or (w - at).length > r * 1.06: return c
        d = w - at; q = [d.dot(X) / r, d.dot(Y) / r, d.dot(Z) / r]; m = max(range(3), key=lambda h: abs(q[h])); t = q[(m + 2) % 3] / max(abs(q[m]), 1e-6); t = math.atan(t) / (math.pi / 4)
        return mix(c, shade(c, -dark), abs(((t + 1) * strands) % 2 - 1) ** 1.5) if abs(q[(m + 1) % 3]) < abs(q[m]) * 0.5 else mix(c, shade(c, -dark), 0.55 if (d.length / r) < side + 0.01 else 0.15)
    return p.paint(groovy)


def hollow_out(p):
    """Throws away every face nobody can ever see because it lies inside something else."""
    tris, own = [], []
    for k, f in enumerate(p.f):
        for t in ([(0, i, i + 1) for i in range(1, len(f) - 1)] if len(f) < 5 else tessellate_polygon([[p.v[x] for x in f]])): tris.append([f[x] for x in t]); own.append(k)
    tr = BVHTree.FromPolygons(p.v, tris); dirs = []; seen = [False] * len(p.f)
    for i in range(44): z = 1 - (i + 0.5) / 44 * 0.98; a = i * 2.399963; s = math.sqrt(1 - z * z); dirs.append(V((s * math.cos(a), s * math.sin(a), z)))
    for t, k in zip(tris, own):
        if seen[k]: continue
        f = p.f[k]; P = [p.v[x] for x in f]; face = sum(((P[i] - P[0]).cross(P[(i + 1) % len(P)] - P[0]) for i in range(len(P))), V((0, 0, 0))); a, b, c = (p.v[x] for x in t); n = (b - a).cross(c - a)
        if n.length < 1e-12: continue
        if n.dot(face) < 0: n = -n
        n.normalize(); q = n.to_track_quat("Z", "Y"); m = (a + b + c) / 3; ws = [q @ d for d in dirs]
        for o in (m, a.lerp(m, 0.15), b.lerp(m, 0.15), c.lerp(m, 0.15), a.lerp(b, 0.5).lerp(m, 0.15), b.lerp(c, 0.5).lerp(m, 0.15), c.lerp(a, 0.5).lerp(m, 0.15)):
            if any(tr.ray_cast(o + n * 4e-4, d)[0] is None for d in ws): seen[k] = True; break
    for name in ("f", "fc", "fx", "uv"): setattr(p, name, [x for x, o in zip(getattr(p, name), seen) if o])


def hit(p, at, d):
    """Where a ray from far away along -d towards `at` first touches the part."""
    d = V(d).normalized(); h = tree_of(p).ray_cast(V(at) + d * 3, -d); return h[0] if h[0] is not None else V(at)


def dusty(p, lo, hi, dirt=0.28, dust=0.10, keep=()):
    """A century in a ball of twine: darker and warmer low down, a little sand on everything that faces up."""
    skip = {tuple(round(x, 3) for x in c) for c in keep}
    def fn(w, n, c):
        if tuple(round(x, 3) for x in c) in skip: return c
        t = min(max((w.z - lo) / max(hi - lo, 1e-6), 0), 1); c = mix(c, mix(c, (0.36, 0.16, 0.12), 0.75), dirt * (1 - t) ** 1.5); return mix(c, C.sand, dust * max(0, n.z) ** 2)
    return p.paint(fn)


def finish(m, view=(28, 18), longest=None, zoom=1.0, centre=True, hollow=True):
    """Scales to `longest` metres, moves the centre of mass to the origin, exports."""
    if not wanted(m.name): return
    ps = list(m.parts.values())
    for p in ps:
        if hollow: hollow_out(p)
        compact(p)
    size = lambda: [max(q[i] for p in ps for q in p.v) - min(q[i] for p in ps for q in p.v) for i in range(3)]
    k = longest / max(size()) if longest else 1.0; A, S = 0.0, V((0, 0, 0))
    for p in ps:
        for f in p.f:
            a = p.v[f[0]]
            for i in range(1, len(f) - 1): b, c = p.v[f[i]], p.v[f[i + 1]]; w = (b - a).cross(c - a).length; A += w; S += (a + b + c) / 3 * w
    o = S / A if centre else V((0, 0, 0))
    for p in ps:
        p.v = [(q - o) * k for q in p.v]; p.pivot = V((0, 0, 0)) if p.name == "body" else (p.pivot - o) * k; p.uv = [[(a * k, b * k) for a, b in u] for u in p.uv]
        p.painters = [(lambda w, n, c, fn=fn: fn(w / k + o, n, c)) for fn in p.painters]
    print("[size] %s: %.2f x %.2f x %.2f, tris %d" % (m.name, *size(), sum(len(f) - 2 for p in ps for f in p.f)))
    m.save(view=view, zoom=zoom)


def plug(p, pts, r, color, head=C.ink, seg=6):
    """Electric cord that ends in a chunky two-pin plug."""
    p.tube(pts, r, color, seg, smooth_steps=3); a, b = V(pts[-2]), V(pts[-1]); d = (b - a).normalized(); ro = aim(d); t = sketch()
    t.cyl(r * 2.2, r * 5, (0, 0, -r), head, r2=r * 3.2, seg=8, bevel=r * 0.6)
    for s in (-1, 1): t.box((r * 0.9, r * 1.8, r * 5), (s * r * 1.5, 0, r * 5.5), C.brass, bevel=0, mat=METAL)
    return put(p, t, b, ro)


# ---- the first twelve ----------------------------------------------------------------------------------------------------
def ringpts(r, n, z=0.0, at=(0, 0, 0)): return [V(at) + V((math.cos(2 * math.pi * k / n) * r, math.sin(2 * math.pi * k / n) * r, z)) for k in range(n)]


def bowling_ball():
    m = Model("curio_bowling_ball", ground=False); p = m.part(); R = 0.22; t = sketch(); t.ball(R, color=C.plum, seg=20, rings=12)
    holes = [polar(1, -17, 52), polar(1, 17, 52), polar(1, 0, 25)]; cs = []
    for i, d in enumerate(holes): c = sketch(); c.cyl(0.033 if i == 2 else 0.028, 0.1, d * (R - 0.06), C.ink, aim(d), seg=8, bevel=0); cs.append(c)
    carve(p, t, cs, shade(C.ink, -0.3))
    for i, d in enumerate(holes):
        rr = 0.037 if i == 2 else 0.032; Q = V(d).to_track_quat("Z", "Y").to_matrix(); p.tube([d * (R * math.cos(rr / R)) + Q @ q for q in ringpts(rr, 8)], 0.0085, C.mustard, 4, True)
    def swirl(w, n, c):                                                    # marbled like a cheap candy
        if max(abs(c[i] - C.plum[i]) for i in range(3)) > 0.01: return c
        a = math.atan2(w.y, w.x) / (2 * math.pi); v = math.sin((a * 3 + w.z * 3.4 + 0.10 * noise.noise(w * 9)) * 2 * math.pi); k = min(1, max(0, v * 2.6 + 0.4)); return mix(mix(C.plum, C.ink, 0.15), mix(C.grape, C.pink, 0.6), k)
    p.paint(swirl); letters(p, "EARL", 0.084, (0.004, 0, -0.07), C.cream, font="Pacifico-Regular.ttf", onto=tree_of(t), depth=0.012)
    o = [t]; wrap(p, (0.135, 0, 0), (1, 0.1, 0.3), 0.0135, C.twine, of=o); wrap(p, (-0.15, 0, 0), (1, 0.05, -0.42), 0.0135, C.twine_light, of=o); wrap(p, (0, 0, -0.14), (0.08, 0.2, 1), 0.0135, C.twine_dark, of=o); wrap(p, (0, 0.1, 0), (0.1, 1, 0.2), 0.0135, C.twine, of=o)
    d = polar(1, 52, -28); tail(p, hit(p, (0, 0, 0), d), d, 0.2, 0.012, C.twine); finish(m, (14, 12))


def gnome():
    m = Model("curio_gnome", ground=False); p = m.part(); skin = mix(C.coral, C.cream, 0.5); sq = (1, 0.88, 1)
    for s in (-1, 1):                                                       # boots
        p.ball(0.088, (s * 0.088, -0.05, 0.05), C.wood_dark, 9, 5, (0.88, 1.35, 0.9), cut=0.25); p.lathe([(0.066, 0.06), (0.074, 0.12), (0.084, 0.135), (0.07, 0.152)], (s * 0.088, 0.005, 0), [C.wood_dark, C.mustard, C.mustard], seg=9)
    p.lathe([(0.0, 0.135), (0.175, 0.125), (0.204, 0.134), (0.204, 0.162), (0.186, 0.168), (0.192, 0.21), (0.184, 0.25), (0.2, 0.256), (0.2, 0.3), (0.182, 0.306), (0.168, 0.36), (0.13, 0.43), (0.08, 0.475)], (0, 0, 0),
            [C.teal_dark, C.mustard, C.mustard, C.mustard, C.teal, C.teal, C.ink, C.ink, C.ink, C.teal, C.teal, C.teal], seg=16, scale=sq)
    p.box((0.09, 0.03, 0.075), (0.02, -0.176, 0.278), C.brass, bevel=0.012, mat=METAL); p.box((0.045, 0.02, 0.034), (0.02, -0.19, 0.278), C.ink, bevel=0)
    p.ball(0.12, (0, 0, 0.552), skin, 13, 7, (1, 1, 1.08))                                  # head
    for s in (-1, 1):
        p.ball(0.034, (s * 0.118, 0.0, 0.545), skin, 7, 4); p.ball(0.03, (s * 0.07, -0.085, 0.525), mix(C.coral, skin, 0.3), 7, 4, (1, 0.7, 0.8))
        p.ball(0.02, (s * 0.044, -0.108, 0.579), C.ink, 7, 5, (1, 0.6, 1.45)); p.tube([(s * 0.015, -0.124, 0.623), (s * 0.05, -0.122, 0.641), (s * 0.09, -0.092, 0.622)], [0.012, 0.018, 0.008], C.white, 5, mat=WOOL)
    p.ball(0.045, (0, -0.138, 0.54), C.coral, 10, 6, (1.1, 1, 0.95))
    t = sketch(); t.lathe([(0.0, -0.24), (0.04, -0.2), (0.078, -0.13), (0.112, -0.03), (0.124, 0.035), (0.10, 0.07), (0.0, 0.075)], color=C.white, seg=18, mat=WOOL)   # beard with big locks
    for q in t.v:
        a = math.atan2(q.y, q.x); k = 1 + 0.11 * math.cos(a * 9) * min(1, max(0, (0.07 - q.z) * 12)); q.x *= k; q.y *= k * 0.72; q.x += 0.035 * max(0, -q.z - 0.08) / 0.16
    put(p, t, (0, -0.075, 0.485), (-9, 0, 0))
    for s in (-1, 1): p.tube([(s * 0.006, -0.155, 0.5), (s * 0.055, -0.165, 0.488), (s * 0.1, -0.14, 0.49), (s * 0.145, -0.105, 0.525)], [0.026, 0.033, 0.022, 0.004], C.white, 6, mat=WOOL)
    p.tube([(0, 0.012, 0.65), (0, 0.014, 0.71), (0.006, 0.017, 0.785), (0.028, 0.02, 0.86), (0.075, 0.02, 0.912), (0.135, 0.015, 0.912), (0.178, 0.01, 0.866)], [0.126, 0.108, 0.082, 0.06, 0.046, 0.034, 0.02], C.tomato, 12, mat=KNIT)
    p.tube([q + V((0, 0.012, 0.655 + 0.12 * q.y)) for q in ringpts(0.121, 12)], 0.026, shade(C.tomato, -0.28), 5, True, KNIT); p.ball(0.036, (0.184, 0.008, 0.84), C.cream, 8, 5, mat=WOOL)
    p.tube([(0.13, 0, 0.40), (0.205, -0.015, 0.385), (0.255, -0.03, 0.43), (0.268, -0.045, 0.54)], [0.054, 0.054, 0.052, 0.05], C.teal, 8)   # he has been waving since 1950
    p.tube([(0.264, -0.042, 0.515), (0.268, -0.047, 0.55)], 0.06, C.mustard, 8); p.ball(0.05, (0.272, -0.05, 0.598), C.cream, 9, 6, (1, 0.62, 1.1))
    for a in (-34, -8, 18): b = math.radians(a); p.tube([(0.272 + math.sin(b) * 0.03, -0.05, 0.6 + math.cos(b) * 0.03), (0.272 + math.sin(b) * 0.088, -0.052, 0.6 + math.cos(b) * 0.09)], [0.02, 0.016], C.cream, 5)
    p.tube([(0.255, -0.055, 0.585), (0.205, -0.065, 0.612)], [0.02, 0.016], C.cream, 5)
    p.tube([(-0.13, 0, 0.4), (-0.212, -0.03, 0.365), (-0.212, -0.11, 0.315), (-0.17, -0.165, 0.315)], [0.054, 0.054, 0.05, 0.05], C.teal, 8); p.ball(0.045, (-0.15, -0.195, 0.318), C.cream, 8, 5)
    dusty(p, 0.0, 0.35, 0.3, 0.08, (C.coral,)); wound(p, 0.088, C.mustard, (-0.135, -0.215, 0.41), 3, 0.18, turn=(20, 30, 10))     # his own small ball of yarn
    bind(p, (0, 0, 0.2), (0.1, 0.05, 1), 2, 0.027, 0.013, 5, seed=4); wrap(p, (0, 0, 0.1), (0.1, 0.0, 1), 0.013, C.twine_light)
    S = hit(p, (0, 0, 0.2), (0.9, -0.45, 0)); tail(p, S, (0.9, -0.45, 0), 0.19, 0.012, C.twine, seed=2, steps=5); finish(m, (16, 8))


def trumpet():
    m = Model("curio_trumpet", ground=False); p = m.part(); br, dk = C.brass, shade(C.brass, -0.28)
    p.lathe([(0.028, 0.0), (0.033, 0.1), (0.045, 0.18), (0.07, 0.25), (0.115, 0.3), (0.165, 0.325), (0.18, 0.338), (0.165, 0.35), (0.115, 0.325), (0.062, 0.26), (0.035, 0.16), (0.0, 0.16)], (0.16, 0, 0.065),
            [br] * 5 + [shade(br, 0.3)] * 2 + [mix(br, C.tomato, 0.3), mix(br, C.tomato, 0.45), mix(dk, C.mesa_dark, 0.6), C.ink], (0, 90, 0), 20, METAL)
    p.tube([(0.2, 0, 0.065), (-0.16, 0, 0.065), (-0.225, 0, 0.045), (-0.255, 0, -0.01), (-0.225, 0, -0.065), (-0.16, 0, -0.085), (0.0, 0, -0.085)], 0.028, br, 8, mat=METAL)
    a = [(0.07, -0.0, -0.085), (0.2, -0.025, -0.085), (0.255, -0.035, -0.065), (0.285, -0.045, -0.01), (0.255, -0.055, 0.045), (0.2, -0.065, 0.065), (-0.2, -0.065, 0.065)]                # somebody tied a knot in it
    th = [math.radians(-80 + 440 * i / 12) for i in range(13)]; loop = [(-0.335 + 0.105 * math.cos(x), -0.09 + 0.085 * i / 12, 0.165 + 0.105 * math.sin(x)) for i, x in enumerate(th)]
    p.tube(a + loop + [(-0.42, 0.0, 0.05), (-0.5, -0.02, 0.06), (-0.56, -0.02, 0.07)], 0.026, br, 8, mat=METAL)
    for x, z, y in ((-0.15, 0.065, 0), (-0.15, -0.085, 0), (0.17, -0.085, -0.018), (0.17, 0.065, -0.065)): p.lathe([(0.026, -0.022), (0.037, -0.017), (0.037, 0.017), (0.026, 0.022)], (x, y, z), C.chrome, (0, 90, 0), 8, METAL)
    p.lathe([(0.024, 0), (0.03, 0.02), (0.026, 0.05), (0.05, 0.085), (0.054, 0.1), (0.044, 0.108), (0.0, 0.08)], (-0.545, -0.02, 0.068), [C.chrome] * 5 + [C.iron], (0, -90, 0), 10, METAL)
    for i, x in enumerate((-0.085, 0, 0.085)):                                # valves
        y = -0.035; d = (0.0, 0.035, 0.0)[i]; p.lathe([(0.0, -0.15), (0.018, -0.146), (0.04, -0.13), (0.044, -0.105), (0.039, -0.095), (0.039, 0.105), (0.045, 0.112), (0.045, 0.135), (0.03, 0.146), (0.0, 0.146)], (x, y, 0), [dk, dk, dk, dk, shade(br, 0.12), dk, dk, dk], seg=10, mat=METAL)
        p.cyl(0.012, 0.06, (x, y, 0.14), C.chrome, seg=6, bevel=0, mat=METAL); p.cyl(0.034, 0.024, (x, y, 0.198 - d), C.cream, seg=10, bevel=0.007)
    p.paint(lambda w, n, c: mix(c, C.teal, 0.2 * max(0, noise.noise(w * 9))) if c != C.cream else c)
    wrap(p, (0.3, 0, 0.065), (1, 0, 0.25), 0.015, C.tomato, WOOL); wrap(p, (0.325, 0, 0.065), (1, 0, -0.1), 0.015, shade(C.tomato, 0.18), WOOL); wrap(p, (-0.19, 0, 0), (1, 0.1, 0.1), 0.014, C.twine)
    tail(p, hit(p, (0.3, 0, 0.065), (0.1, -0.7, -0.6)), (0.1, -0.7, -0.5), 0.22, 0.0145, C.tomato, WOOL); finish(m, (26, 16), 1.0)


def toaster():
    m = Model("curio_toaster", ground=False); p = m.part(); t = sketch(); t.box((0.44, 0.26, 0.28), (0, 0, 0.17), C.mint, bevel=0.085, seg=3); cs = []
    for y in (-0.052, 0.052): c = sketch(); c.box((0.33, 0.052, 0.14), (0, y, 0.28), C.ink, bevel=0); cs.append(c)
    carve(p, t, cs, shade(C.iron, -0.35), METAL)
    for y in (-0.052, 0.052): p.tube([(-0.172, y - 0.033, 0.311), (0.172, y - 0.033, 0.311), (0.172, y + 0.033, 0.311), (-0.172, y + 0.033, 0.311)], 0.0095, C.chrome, 5, True, METAL)
    for s in (-1, 1):                                                      # bakelite ends and feet
        t2 = sketch(); t2.box((0.05, 0.275, 0.29), (s * 0.215, 0, 0.17), C.ink, bevel=0.02); t2.v = [V((q.x, q.y * (1 - 0.35 * max(0, (q.z - 0.2) / 0.11) ** 2), q.z)) for q in t2.v]; put(p, t2)
        for y in (-0.09, 0.09): p.cyl(0.028, 0.04, (s * 0.15, y, 0), C.ink, seg=7, bevel=0)
    p.box((0.40, 0.272, 0.035), (0, 0, 0.055), C.chrome, bevel=0.012, mat=METAL)
    for i in range(3): p.box((0.28 - i * 0.05, 0.014, 0.014), (-0.035, -0.131, 0.115 + i * 0.027), C.chrome, bevel=0.004, mat=METAL)
    p.cyl(0.036, 0.026, (0.14, -0.125, 0.15), C.tomato, (90, 0, 0), 0.03, 10, 0.006); p.box((0.01, 0.008, 0.032), (0.14, -0.153, 0.158), C.cream, bevel=0)
    p.box((0.016, 0.012, 0.15), (0.2425, 0, 0.2), C.iron, bevel=0); p.box((0.055, 0.08, 0.034), (0.265, 0, 0.145), C.tomato, bevel=0.01)
    def toast(brown):
        out = [(-0.115, 0.0), (0.115, 0.0), (0.126, 0.165), (0.15, 0.188), (0.153, 0.23), (0.118, 0.264), (0, 0.262), (-0.118, 0.264), (-0.153, 0.23), (-0.15, 0.188), (-0.126, 0.165)]
        q = sketch(); q.prism(out, 0.038, color=mix(C.wood, C.wood_dark, brown), bevel=0.007)
        for s in (-1, 1): q.prism([(x * 0.86, 0.135 + (z - 0.135) * 0.86) for x, z in out], 0.004, (0, s * 0.0195, 0), mix(C.twine_light, C.wood_light, brown), bevel=0)
        return q
    q = toast(0.15); letters(q, "HI.", 0.08, (0, -0.0222, 0.14), mix(C.wood_dark, C.ink, 0.3), depth=0.003, flat=True); put(p, q, (-0.01, -0.052, 0.235), (3, 6, 0))
    put(p, toast(0.75), (0.015, 0.052, 0.185), (-4, -7, 0)); dusty(p, 0.0, 0.2, 0.25, 0.08)
    wrap(p, (-0.165, 0, 0.12), (1, 0.12, 0.0), 0.0135, C.twine, of=[t]); wrap(p, (-0.14, 0, 0.12), (1, -0.1, 0.1), 0.0135, C.twine_light, of=[t]); wrap(p, (0, 0, 0.085), (0.06, 0.06, 1), 0.0135, C.twine)
    plug(p, [(-0.15, 0.12, 0.08), (-0.2, 0.2, 0.07), (-0.31, 0.16, 0.05), (-0.33, 0.02, 0.07), (-0.31, -0.09, 0.14), (-0.335, -0.15, 0.21)], 0.0135, C.rubber, C.ink)
    tail(p, hit(p, (0.08, 0, 0.085), (0, -1, 0)), (0.2, -1, 0), 0.17, 0.0125, C.twine, seed=3); finish(m, (24, 20))


def roller_skate():
    m = Model("curio_roller_skate", ground=False); p = m.part(); rs = []; bt, rd = C.cream, C.tomato
    for z, cx, rx, ry in ((0.15, 0.0, 0.212, 0.076), (0.2, 0.0, 0.212, 0.079), (0.235, -0.012, 0.192, 0.075), (0.265, -0.045, 0.152, 0.07), (0.3, -0.078, 0.117, 0.066), (0.35, -0.095, 0.098, 0.064), (0.42, -0.1, 0.098, 0.067), (0.49, -0.1, 0.108, 0.075)): rs.append(oval(rx, ry, z, 18, 2.4, cx))
    boot = sketch(); loft(boot, rs, bt, (False, False)); put(p, boot); top = lambda rx, ry, z: oval(rx, ry, z, 14, 2.4, -0.1)
    loft(p, [top(0.108, 0.075, 0.474), top(0.122, 0.089, 0.483), top(0.122, 0.089, 0.517), top(0.104, 0.072, 0.524), top(0.085, 0.053, 0.5), top(0.08, 0.05, 0.4)], [rd, rd, rd, C.ink, C.ink], (False, True), mat=KNIT)
    loft(p, [oval(0.205, 0.07, 0.116, 18, 2.4), oval(0.224, 0.086, 0.126, 18, 2.4), oval(0.224, 0.086, 0.152, 18, 2.4), oval(0.21, 0.074, 0.158, 18, 2.4)], C.wood, mat=WOOD)
    t = sketch(); loft(t, rs, rd, (False, False)); keep(t, lambda c, n: c.x > 0.12 and c.z < 0.235); t.v = [q + V((0.004, 0, 0)) + (q - V((0.1, 0, 0.19))) * 0.045 for q in t.v]; put(p, t)   # toe cap
    t = sketch(); loft(t, rs[:7], rd, (False, False)); ok = [i % 18 in (7, 8, 9, 10) for i in range(len(t.f))]
    for k in ('f', 'fc', 'fx', 'uv'): setattr(t, k, [x for x, o in zip(getattr(t, k), ok) if o])
    compact(t); t.v = [q + (q - V((-0.1, 0, 0.2))) * 0.05 for q in t.v]; put(p, t)
    body = tree_of(boot)
    for s in (-1, 1):                                                      # a flash down the side
        fl = [(-0.165, 0.45), (-0.045, 0.35), (-0.085, 0.34), (0.085, 0.175), (-0.055, 0.255), (-0.025, 0.268), (-0.12, 0.36)][::-1]; q = sketch(); q.prism(fl, 0.2, color=C.teal, bevel=0); keep(q, lambda c, n: abs(n.y) > 0.5 and c.y * s > 0)
        for z in (0.2, 0.235, 0.265, 0.3, 0.35, 0.42): cut_through(q, 0, (0, 0, z), (0, 0, 1))
        for w in q.v:
            h = body.ray_cast(V((w.x, s, w.z)), V((0, -s, 0)))
            if h[0] is not None: w.y = h[0].y + s * 0.006
        put(p, q)
    for i, (z, x0) in enumerate(((0.262, 0.1), (0.295, 0.048), (0.335, 0.012), (0.385, 0.001), (0.435, 0.002))):   # laces
        s = 1 if i % 2 else -1; p.tube([(x0 - 0.05, -0.062, z - s * 0.014), (x0 + 0.004, -0.028, z - s * 0.004), (x0 + 0.008, 0.028, z + s * 0.004), (x0 - 0.05, 0.062, z + s * 0.014)], 0.0115, C.mustard, 5, mat=ROPE)
    for s in (-1, 1):
        p.tube([(0.008, 0, 0.462), (0.03, s * 0.045, 0.505), (0.045, s * 0.095, 0.485), (0.04, s * 0.085, 0.445), (0.012, 0, 0.452)], 0.0115, C.mustard, 5, mat=ROPE); p.tube([(0.01, 0, 0.46), (0.05, s * 0.03, 0.42), (0.08, s * 0.055, 0.35)], 0.0115, C.mustard, 5, mat=ROPE)
    p.ball(0.022, (0.018, 0, 0.46), C.mustard, 6, 4, mat=ROPE); p.box((0.3, 0.07, 0.022), (0, 0, 0.107), C.chrome, bevel=0.006, mat=METAL)
    for x in (-0.125, 0.115):
        p.box((0.05, 0.045, 0.05), (x, 0, 0.08), C.steel, bevel=0, taper=1.5, mat=METAL); p.cyl(0.013, 0.17, (x, 0.085, 0.056), C.chrome, (90, 0, 0), seg=6, bevel=0, mat=METAL)
        for s in (-1, 1): p.lathe([(0.04, -0.028), (0.06, -0.016), (0.06, 0.016), (0.042, 0.028), (0.034, 0.02), (0.016, 0.02), (0.014, 0.034), (0.0, 0.036)], (x, s * 0.07, 0.056), [C.coral, C.coral, C.coral, C.cream, C.cream, C.brass, C.brass], (-90 * s, 0, 0), 12)
    p.cyl(0.03, 0.05, (0.185, 0, 0.11), C.mustard, (0, 145, 0), 0.04, 9, 0.01); dusty(p, 0.0, 0.3, 0.25, 0.08)
    for at, ax, c in (((-0.1, 0, 0.415), (0.12, 0.1, 1), C.twine_light), ((-0.1, 0, 0.445), (-0.06, 0.08, 1), C.twine), ((0.105, 0, 0.16), (1, 0.12, -0.2), C.twine)): wrap(p, at, ax, 0.013, c, of=[boot, sketch().box((0.4, 0.15, 0.03), (0, 0, 0.14), bevel=0)])
    tail(p, hit(p, (-0.1, 0, 0.415), (-0.6, -1, 0)), (-0.8, -0.8, 0), 0.22, 0.012, C.twine, seed=5); finish(m, (28, 14))


def lava_lamp():
    m = Model("curio_lava_lamp", ground=False); p = m.part(); L1, L2, hot, hot2 = rgb("#4B2468"), rgb("#A23A86"), mix(C.tomato, C.coral, 0.35), mix(C.mustard, C.dune, 0.3)
    p.lathe([(0.0, 0.0), (0.138, 0.0), (0.15, 0.014), (0.146, 0.034), (0.095, 0.17), (0.088, 0.21), (0.1, 0.225), (0.085, 0.235)], color=[C.brass, C.brass, shade(C.brass, 0.15), C.brass, shade(C.brass, -0.2), shade(C.brass, 0.15), C.brass], seg=18, mat=METAL)
    for z, r in ((0.072, 0.133), (0.1, 0.1225)): p.lathe([(r - 0.006, z - 0.009), (r + 0.006, z), (r - 0.01, z + 0.009)], color=C.teal, seg=18)
    prof = [(0.088, 0.222), (0.112, 0.27), (0.126, 0.33), (0.124, 0.40), (0.112, 0.48), (0.094, 0.56), (0.076, 0.63), (0.07, 0.652)]; G = sketch()
    G.lathe(prof, color=[mix(L2, L1, i / 6) for i in range(7)], seg=18, mat=GLASS, glow=0.4); put(p, G)
    def lava(ang, z, w, h, c):                                             # lava squashed against the glass
        R = next(a[0] + (b[0] - a[0]) * (z - a[1]) / (b[1] - a[1]) for a, b in zip(prof, prof[1:]) if a[1] <= z <= b[1]); t = sketch(); t.ball(1, color=c, seg=9, rings=6, mat=NEON, glow=1.0)
        for q in t.v: x, y = q.x * w, q.z * h; zz = z + y; a = math.radians(ang) + x / R; R2 = next((a1[0] + (b1[0] - a1[0]) * (zz - a1[1]) / (b1[1] - a1[1]) for a1, b1 in zip(prof, prof[1:]) if a1[1] <= zz <= b1[1]), R); rr = R2 - 0.012 - q.y * 0.034; q.x, q.y, q.z = math.sin(a) * rr, -math.cos(a) * rr, zz
        put(p, t)
    for ang, z, w, h, c in ((10, 0.37, 0.066, 0.075, hot), (3, 0.475, 0.036, 0.05, hot), (-52, 0.5, 0.044, 0.06, hot2), (50, 0.57, 0.034, 0.044, hot), (-8, 0.595, 0.02, 0.024, hot2), (72, 0.42, 0.04, 0.056, hot2), (-50, 0.345, 0.034, 0.04, hot), (140, 0.4, 0.07, 0.09, hot), (190, 0.54, 0.05, 0.06, hot2), (235, 0.4, 0.05, 0.075, hot)): lava(ang, z, w, h, c)
    t = sketch(); t.lathe([(0.092, 0.222), (0.12, 0.262), (0.128, 0.285), (0.12, 0.302)], color=hot, seg=18, mat=NEON, glow=1.0)
    for q in t.v:
        if q.z > 0.27: q.z += 0.017 * math.sin(math.atan2(q.y, q.x) * 4 + 1)
    put(p, t)
    p.lathe([(0.066, 0.645), (0.082, 0.65), (0.082, 0.67), (0.054, 0.765), (0.044, 0.775), (0.0, 0.778)], color=[shade(C.brass, 0.15), C.brass, C.brass, shade(C.brass, 0.15), C.brass], seg=18, mat=METAL); p.ball(0.022, (0, 0, 0.787), C.teal, 8, 5)
    bind(p, (0, 0, 0.185), (0.06, 0, 1), 2, 0.026, 0.013, 5, seed=7); wrap(p, (0, 0, 0.43), (-0.65, -0.25, 1), 0.013, C.twine_light, of=[G])
    tail(p, hit(p, (0, 0, 0.185), (0.8, -0.6, 0)), (0.8, -0.6, 0), 0.17, 0.0125, C.twine, seed=8)
    plug(p, [(0.0, 0.135, 0.03), (-0.1, 0.2, 0.03), (-0.21, 0.12, 0.03), (-0.2, -0.04, 0.05), (-0.235, -0.12, 0.12)], 0.0135, C.rubber, C.cream); finish(m, (12, 8))


def parking_meter():
    m = Model("curio_parking_meter", ground=False); p = m.part(); hd = C.teal
    p.ball(0.17, (0, 0, 0.07), C.concrete, 9, 6, (1.05, 0.95, 0.62), rot=(0, 0, 10), wobble=0.07); p.ball(0.07, (0.14, -0.09, 0.03), shade(C.concrete, -0.12), 6, 4, wobble=0.04)   # still has its piece of Main Street
    p.box((0.21, 0.19, 0.035), (-0.01, 0, 0.165), C.asphalt, (4, -5, 12), bevel=0.012, wobble=0.03); p.tube([(0, 0, 0.1), (0.004, 0, 0.3), (0.028, 0, 0.45), (0.035, 0, 0.62)], 0.04, C.steel, 9, mat=METAL, smooth_steps=2); p.cyl(0.06, 0.05, (0.034, 0, 0.58), C.iron, (0, 2, 0), 0.064, 10, 0.01, METAL)
    H = sketch(); out = [(math.cos(math.pi * i / 12) * 0.178, 0.2 + math.sin(math.pi * i / 12) * 0.168) for i in range(13)]; out = [(0.10, -0.02), (0.135, 0.0), (0.165, 0.08)] + out + [(-0.165, 0.08), (-0.135, 0.0), (-0.10, -0.02)]
    ring = lambda y, k: [V((x * k, y, 0.16 + (z - 0.16) * k)) for x, z in out]; loft(H, [ring(0.085, 0.82), ring(0.072, 0.94), ring(0.045, 1), ring(-0.045, 1), ring(-0.072, 0.94), ring(-0.085, 0.82)], [shade(hd, -0.12), hd, hd, hd, shade(hd, 0.12)])
    half = lambda r, z, k=9: [(math.cos(math.pi * i / k) * r, z + math.sin(math.pi * i / k) * r) for i in range(k + 1)]
    H.prism(half(0.138, 0.192), 0.02, (0, -0.088, 0), C.chrome, bevel=0.006, mat=METAL); H.prism(half(0.118, 0.201), 0.006, (0, -0.1, 0), C.cream, bevel=0)
    for i in range(7): a = math.pi * (0.08 + 0.84 * i / 6); H.box((0.009, 0.004, 0.028 if i % 3 == 0 else 0.018), (math.cos(a) * 0.1, -0.104, 0.2 + math.sin(a) * 0.1), C.ink, (0, 90 - math.degrees(a), 0), bevel=0)
    H.prism([(-0.014, 0.0), (0.014, 0.0), (0.003, 0.098), (-0.003, 0.098)], 0.006, (0, -0.107, 0.203), C.tomato, (0, 68, 0), bevel=0); H.cyl(0.02, 0.014, (0, -0.1, 0.206), C.ink, (90, 0, 0), seg=8, bevel=0.003)
    H.box((0.3, 0.024, 0.078), (0, -0.085, 0.14), C.tomato, bevel=0.008); letters(H, "EXPIRED", 0.041, (0, -0.1, 0.1195), C.cream, depth=0.01, spacing=1.03)
    H.box((0.12, 0.016, 0.07), (-0.05, -0.085, 0.052), C.chrome, bevel=0.006, mat=METAL); H.box((0.01, 0.006, 0.045), (-0.072, -0.094, 0.052), C.ink, bevel=0); H.cyl(0.013, 0.006, (-0.028, -0.093, 0.052), C.ink, (90, 0, 0), seg=7, bevel=0)
    H.cyl(0.036, 0.02, (0.068, -0.08, 0.05), C.chrome, (90, 0, 0), 0.028, 9, 0.006, METAL); H.box((0.068, 0.024, 0.02), (0.068, -0.107, 0.05), C.chrome, (0, 35, 0), bevel=0.005, mat=METAL)
    H.box((0.15, 0.016, 0.12), (0, 0.085, 0.13), C.chrome, bevel=0.006, mat=METAL); H.cyl(0.018, 0.012, (0, 0.09, 0.13), C.ink, (-90, 0, 0), seg=7, bevel=0.003)   # where the nickels come out
    put(p, H, (0.035, 0, 0.635), (0, 4, 0)); dusty(p, 0.0, 0.5, 0.3, 0.08)
    bind(p, (0.03, 0, 0.42), (0.1, 0, 1), 4, 0.026, 0.0135, 9, seed=9); wrap(p, (0.0, 0, 0.09), (0.6, 0.35, 1), 0.0135, C.twine_light); tail(p, hit(p, (0.025, 0, 0.42), (-0.8, -0.6, 0)), (-0.8, -0.6, 0), 0.24, 0.013, C.twine, seed=8); finish(m, (20, 6))


def typewriter():
    m = Model("curio_typewriter", ground=False); p = m.part(); bd = C.coral; w = 0.5
    side = [(-0.25, 0.0), (0.2, 0.0), (0.225, 0.03), (0.215, 0.17), (0.17, 0.205), (0.04, 0.215), (-0.02, 0.195), (-0.06, 0.125), (-0.235, 0.07), (-0.258, 0.05)]; B = sketch(); B.prism(side, w, color=bd, rot=(0, 0, 90), bevel=0.02); put(p, B)
    for x in (-0.19, 0.19):
        for y in (-0.2, 0.17): p.cyl(0.03, 0.03, (x, y, -0.02), C.ink, seg=7, bevel=0)
    for s in (-1, 1): p.prism([(-0.262, 0.018), (0.2, 0.018), (0.2, 0.04), (-0.262, 0.04)], 0.012, (s * 0.252, 0, 0), C.cream, (0, 0, 90), bevel=0)
    sl = math.atan2(0.055, 0.175); ro = (math.degrees(sl), 0, 0); p.box((0.43, 0.185, 0.02), (0, -0.148, 0.094), C.ink, ro, bevel=0.006)
    for r in range(3):
        n = 8 - r % 2
        for i in range(n): y = -0.21 + r * 0.05; x = (i - (n - 1) / 2) * 0.051; z = 0.094 + (y + 0.148) * math.tan(sl) + 0.006; p.lathe([(0.013, 0), (0.0235, 0.004), (0.0235, 0.02), (0.0, 0.0175)], (x, y, z), [C.iron] + ([C.cream, C.cream] if (r * 5 + i * 3) % 11 else [C.teal, C.teal]), ro, 7)
    p.box((0.25, 0.03, 0.022), (0, -0.244, 0.076), C.cream, ro, bevel=0.007); p.lathe([(0.125, 0.0), (0.135, 0.01), (0.0, 0.0105)], (0, -0.005, 0.2), C.ink, (28, 0, 0), 14, scale=(1, 0.62, 1))
    for i in range(7): a = math.radians(-60 + 20 * i); p.box((0.009, 0.07, 0.007), (math.sin(a) * 0.075, 0.015 - math.cos(a) * 0.045, 0.222 - 0.02 * math.cos(a)), C.chrome, (30, 0, math.degrees(a)), bevel=0, mat=METAL)
    for s in (-1, 1): p.lathe([(0.056, 0), (0.056, 0.018), (0.048, 0.024), (0.022, 0.024), (0.016, 0.036), (0.0, 0.036)], (s * 0.165, 0.065, 0.203), [C.ink, C.ink, C.ink, C.chrome, C.chrome], seg=10)
    y, z = 0.135, 0.272                                                     # carriage
    p.box((0.56, 0.075, 0.04), (0.02, y + 0.005, 0.228), C.chrome, bevel=0.01, mat=METAL); p.cyl(0.042, 0.55, (-0.255, y, z), C.rubber, (0, 90, 0), seg=12, bevel=0.006)
    for s, x in ((-1, -0.255), (1, 0.295)): p.cyl(0.014, 0.05, (x, y, z), C.chrome, (0, 90 * s, 0), seg=6, bevel=0, mat=METAL); p.cyl(0.036, 0.035, (x + s * 0.03, y, z), C.ink, (0, 90 * s, 0), seg=9, bevel=0.008)
    p.tube([(-0.262, y - 0.02, 0.25), (-0.29, y - 0.07, 0.27), (-0.3, y - 0.15, 0.31)], [0.011, 0.011, 0.016], C.chrome, 6, mat=METAL)
    path = [(-0.045, 0.262), (-0.052, 0.29), (-0.035, 0.36), (-0.005, 0.43), (0.04, 0.5), (0.1, 0.55), (0.16, 0.565)]; q = sketch()      # the letter
    for k, sg in ((0, 1), (1, -1)):
        V2 = []; F = []
        for yy, zz in path: V2 += [V((-0.155, y + yy + k * 0.004, zz)), V((0.0, y + yy + k * 0.004 - 0.004, zz)), V((0.155, y + yy + k * 0.004, zz))]
        for j in range(len(path) - 1):
            for i in range(2): a = j * 3 + i; f = (a, a + 1, a + 4, a + 3); F.append(f if sg > 0 else f[::-1])
        q.mesh(V2, F, C.white if k == 0 else C.paper)
    put(p, q); tr = tree_of(q); ink = mix(C.ink, C.navy, 0.5)
    for s, zz, sz in (("DEAR PEARL,", 0.425, 0.031), ("HOLD ON.", 0.368, 0.031)): letters(p, s, sz, (0, 0, zz), ink, depth=0.002, onto=tr, flat=True)
    p.tube([(-0.145, y - 0.054, 0.315), (0.145, y - 0.054, 0.315)], 0.0085, C.chrome, 5, mat=METAL); dusty(p, 0.0, 0.2, 0.28, 0.06)
    wrap(p, (0.222, 0, 0.1), (1, 0.06, 0.0), 0.0135, C.twine); wrap(p, (-0.225, 0, 0.12), (1, -0.05, -0.03), 0.0135, C.twine_light); wrap(p, (0, 0, 0.035), (0.05, 0.02, 1), 0.0135, C.twine, of=[B])
    tail(p, hit(p, (0.215, 0, 0.035), (0.0, -1, 0)), (0.3, -1, 0.2), 0.17, 0.0125, C.twine, seed=3); finish(m, (20, 24))


def rubber_duck():
    m = Model("curio_rubber_duck", ground=False); p = m.part(); y = mix(C.mustard, rgb("#FFDC4A"), 0.6)
    def torso(t):
        t.ball(0.2, (-0.02, 0, 0.155), y, 20, 12, (1.22, 0.92, 0.78)); t.ball(0.13, (0.09, 0, 0.19), y, 16, 10, (1, 1.0, 0.95)); t.tube([(-0.12, 0, 0.19), (-0.22, 0, 0.23), (-0.29, 0, 0.31)], [0.11, 0.075, 0.028], y, 10, smooth_steps=2)
    def body(t): torso(t); t.ball(0.145, (0.105, 0, 0.4), y, 18, 12, (1.02, 1, 0.98)); t.cyl(0.095, 0.15, (0.095, 0, 0.2), y, seg=14, bevel=0)
    blend(p, body, 700, 0.016, y, 6); T = sketch(); torso(T)
    for s in (-1, 1):                                                      # wings
        t = sketch(); t.ball(0.105, color=shade(y, -0.1), seg=10, rings=6, scale=(1.35, 0.35, 0.78))
        for q in t.v: q.z += 0.2 * max(0, -q.x - 0.02)
        put(p, t, (-0.06, s * 0.172, 0.19), (s * 8, 12, s * 6))
    t = sketch(); loft(t, [oval(0.03, 0.05, 0.0, 12), oval(0.028, 0.066, 0.05, 12, 2.3), oval(0.02, 0.078, 0.1, 12, 2.4), oval(0.008, 0.055, 0.132, 12, 2.3)], C.coral); t.v = [q - V((0.18 * q.z * q.z * 4, 0, 0)) for q in t.v]; put(p, t, (0.222, 0, 0.392), (0, 92, 0))      # flat, unimpressed
    t = sketch(); loft(t, [oval(0.02, 0.045, 0.0, 12), oval(0.02, 0.058, 0.05, 12), oval(0.008, 0.048, 0.095, 12)], shade(C.coral, -0.25)); put(p, t, (0.222, 0, 0.362), (0, 102, 0))
    for s in (-1, 1):
        o = V((0.105, 0, 0.4)); d = V((0.80, s * 0.58, 0.22)).normalized(); e = o + d * 0.131; t = sketch(); t.ball(0.04, color=C.white, seg=10, rings=6, scale=(1, 1, 0.5)); t.ball(0.021, (0.0, -0.004, 0.013), C.ink, 8, 5, (1, 1, 0.5)); put(p, t, e, aim(d))
        t = sketch(); t.ball(0.045, color=shade(y, -0.16), seg=12, rings=7, scale=(1, 1, 0.62)); keep(t, lambda c, n: c.y > 0.004); up = (V((0, 0, 1)) - d * d.z).normalized(); M = Matrix((up.cross(d), up, d)).transposed(); t.v = [e + M @ q for q in t.v]; put(p, t)
    br = [[V((c.x, c.y * 0.86, z + 0.06 * (rr / 0.215) ** 2 * (abs(c.y) / rr) ** 2.2 - 0.02 * (rr / 0.215) ** 2 * (abs(c.x) / rr) ** 2)) for c in oval(rr, rr, 0, 16)] for rr, z in ((0.09, -0.002), (0.16, -0.008), (0.215, 0.0), (0.222, 0.01), (0.16, 0.01), (0.09, 0.016))]
    hat = C.wood; t = sketch(); loft(t, br, hat, (False, False)); loft(t, [oval(0.105, 0.088, 0.04, 14, 2.2), oval(0.099, 0.072, 0.1, 14, 2.3), oval(0.085, 0.055, 0.132, 14, 2.3), oval(0.05, 0.026, 0.122, 14), oval(0.02, 0.008, 0.108, 14)], hat, (False, True))
    loft(t, [oval(0.112, 0.095, 0.006, 14, 2.2), oval(0.114, 0.097, 0.044, 14, 2.2), oval(0.1, 0.084, 0.05, 14, 2.2)], C.tomato, (False, False)); put(p, t, (0.085, 0, 0.505), (-5, -9, 4)); dusty(p, 0.0, 0.25, 0.2, 0.0)
    wrap(p, (-0.1, 0, 0.15), (1, 0.12, -0.2), 0.0135, C.twine, of=[T]); wrap(p, (-0.135, 0, 0.15), (1, -0.1, 0.05), 0.0135, C.twine_light, of=[T]); wrap(p, (0, 0, 0.1), (-0.1, 0.1, 1), 0.0135, C.twine_dark, of=[T])
    sc = [V((0.1 + math.cos(a) * 0.116, math.sin(a) * 0.122, 0.283 - 0.02 * math.cos(a))) for a in [2 * math.pi * k / 14 for k in range(14)]]; p.tube(sc, 0.02, C.teal, 6, True, KNIT); p.tube([q * 1.0 + V((-0.002, 0, 0.03)) for q in sc], 0.018, C.cream, 6, True, KNIT)     # scarf
    tail(p, hit(p, (0.1, 0, 0.283), (0.65, -0.75, 0)), (0.6, -0.8, 0), 0.2, 0.017, C.teal, KNIT, seed=4); finish(m, (36, 12))


def accordion():
    m = Model("curio_accordion", ground=False); p = m.part(); rd = C.tomato; rings = []; n = 10; A = 46
    def frame(a): a = math.radians(a); return V((math.sin(a), 0, math.cos(a))), V((math.cos(a), 0, -math.sin(a)))
    def rect(a, hy, r0, r1, ch): u, t = frame(a); return [u * r + V((0, yy, 0)) for yy, r in [(-hy + ch, r0), (hy - ch, r0), (hy, r0 + ch), (hy, r1 - ch), (hy - ch, r1), (-hy + ch, r1), (-hy, r1 - ch), (-hy, r0 + ch)]]
    for i in range(2 * n + 1): k = i % 2; rings.append(rect(-A + 2 * A * i / (2 * n), 0.106 + 0.026 * k, 0.216 - 0.018 * k, 0.47 + 0.034 * k, 0.03))            # bellows
    t = sketch(); loft(t, rings, [mix(C.mustard, C.cream, 0.25) if (i // 2) % 2 else C.cream for i in range(2 * n)], (False, False)); put(p, t); E = sketch(); put(E, t)
    for i in range(1, 2 * n, 2):
        u, tt = frame(-A + 2 * A * i / (2 * n))
        for s in (-1, 1): p.box((0.016, 0.034, 0.016), u * 0.501 + V((0, s * 0.112, 0)), C.brass, (0, -A + 2 * A * i / (2 * n), 0), bevel=0, mat=METAL)
    for s in (-1, 1):
        q = sketch(); q.box((0.11, 0.3, 0.36), (s * 0.055, 0, 0.35), rd, bevel=0.028); q.box((0.02, 0.306, 0.368), (s * 0.004, 0, 0.35), C.brass, bevel=0.004, mat=METAL); q.box((0.03, 0.312, 0.374), (s * 0.085, 0, 0.35), shade(rd, -0.35), bevel=0.008)
        if s > 0:                                                          # piano side
            q.box((0.09, 0.05, 0.36), (0.135, -0.11, 0.35), C.ink, bevel=0.01)
            for i in range(8): q.box((0.078, 0.024, 0.037), (0.142, -0.142, 0.199 + i * 0.0428), C.white, bevel=0)
            for i in (0, 1, 3, 4, 5): q.box((0.046, 0.032, 0.021), (0.124, -0.153, 0.2205 + i * 0.0428), C.ink, bevel=0)
            for i in range(4): q.box((0.054, 0.014, 0.02), (0.052, -0.153, 0.25 + i * 0.066), C.brass, (0, 20, 0), bevel=0, mat=METAL)
        else:
            for i in range(5):
                for j in range(2): q.lathe([(0.0185, 0.0), (0.0185, 0.01), (0.01, 0.018), (0.0, 0.018)], (-0.033 - j * 0.044, -0.148, 0.225 + i * 0.062), C.cream if (i + j) % 3 else C.teal, (90, 0, 0), 7)
            q.tube([(-0.1, 0, 0.2), (-0.16, 0, 0.24), (-0.17, 0, 0.35), (-0.16, 0, 0.46), (-0.1, 0, 0.5)], 0.018, C.wood_dark, 6)
        put(p, q, (0, 0, 0), (0, s * A, 0))
    dusty(p, 0.0, 0.3, 0.22, 0.06); bind(p, (0.0, 0, 0.35), (1, 0.08, 0.1), 2, 0.036, 0.0135, 8, seed=2, of=[E]); wrap(p, (0.13, 0, 0.35), (1, -0.1, -0.5), 0.0135, C.twine_light, of=[E])
    tail(p, hit(p, (0.0, 0, 0.25), (0, -1, -0.3)), (0.1, -1, 0), 0.22, 0.013, C.twine, seed=6); finish(m, (16, 14))


def stop_sign():
    m = Model("curio_stop_sign", ground=False); p = m.part(); Z = 0.68; octo = lambda r: [(math.cos(math.radians(22.5 + 45 * i)) * r, Z + math.sin(math.radians(22.5 + 45 * i)) * r) for i in range(8)]
    p.tube([(0.0, 0.035, 0.0), (0.004, 0.035, 0.12), (-0.03, 0.04, 0.24), (-0.004, 0.035, 0.36), (0.0, 0.035, 0.62), (0.0, 0.035, 0.9)], 0.028, C.steel, 6, mat=METAL); p.ball(0.09, (0, 0.035, 0.0), C.dirt, 8, 5, (1.2, 1.1, 0.85), wobble=0.05)
    S = sketch(); S.prism(octo(0.325), 0.024, (0, 0.0, 0), C.steel, bevel=0.005, mat=METAL); S.prism(octo(0.313), 0.012, (0, -0.015, 0), C.cream, bevel=0); S.prism(octo(0.28), 0.012, (0, -0.021, 0), C.tomato, bevel=0.004)
    letters(S, "WHOA", 0.12, (0, -0.033, Z - 0.06), C.cream, depth=0.018)
    for x, z in ((0.0, Z + 0.225), (0.0, Z - 0.225)): S.cyl(0.019, 0.014, (x, -0.026, z), C.chrome, (90, 0, 0), seg=7, bevel=0.005, mat=METAL)
    for x, z, r in ((0.145, Z + 0.15, 0.02), (-0.15, Z - 0.13, 0.022), (-0.095, Z - 0.175, 0.016)): S.lathe([(r * 1.9, 0.0), (r * 1.5, 0.009), (r * 0.9, 0.004), (0.0, 0.0035)], (x, -0.026, z), [C.chrome, C.chrome, C.ink], (90, 0, 0), 8, METAL)      # somebody practised here
    d = V((-0.78, 0, 0.62)).normalized(); crease(S, 0, V((0, 0, Z)) + d * 0.232, d, V((0.62, 0, 0.78)), -48); d = V((0.9, 0, -0.42)).normalized(); crease(S, 0, V((0, 0, Z)) + d * 0.262, d, V((0.42, 0, 0.9)), 20); put(p, S)
    q = sketch(); q.box((0.32, 0.02, 0.1), (0, 0, 0), C.mustard, bevel=0.005); letters(q, "PLEASE", 0.05, (0, -0.01, -0.025), C.ink, depth=0.01); put(p, q, (0.0, -0.006, 0.275), (0, -7, 0)); dusty(p, 0.0, 0.5, 0.25, 0.05)
    bind(p, (0, 0.03, 0.13), (0.1, 0, 1), 3, 0.026, 0.0135, 10, seed=1); wrap(p, (0, 0, Z - 0.185), (0.22, 0, 1), 0.0135, C.twine, of=[S]); wrap(p, (0.0, 0, Z + 0.165), (-0.3, 0, 1), 0.0135, C.twine_light, of=[S])
    tail(p, hit(p, (0.16, 0, Z - 0.218), (0, -1, 0)), (0.1, -1, -0.2), 0.24, 0.013, C.twine, seed=3); finish(m, (18, 6))


def anvil():
    m = Model("curio_anvil", ground=False); p = m.part(); ir, hi = C.iron, mix(C.iron, C.steel, 0.65); sq = lambda rx, ry, z, cx=0.0: oval(rx, ry, z, 16, 5.5, cx)
    loft(p, [sq(0.175, 0.115, 0.0), sq(0.187, 0.127, 0.012), sq(0.187, 0.127, 0.05), sq(0.172, 0.112, 0.068), sq(0.115, 0.075, 0.1), sq(0.092, 0.06, 0.14), sq(0.092, 0.06, 0.17), sq(0.115, 0.075, 0.205), sq(0.195, 0.098, 0.238)], ir, (True, False), mat=METAL)
    loft(p, [sq(0.195, 0.098, 0.236), sq(0.205, 0.106, 0.25), sq(0.205, 0.106, 0.335), sq(0.196, 0.098, 0.348)], [ir, ir, hi], (False, True), mat=METAL); rr = []
    for x, ry, zt, zb in ((0.19, 0.085, 0.335, 0.245), (0.25, 0.08, 0.334, 0.252), (0.31, 0.062, 0.334, 0.268), (0.365, 0.04, 0.337, 0.29), (0.405, 0.018, 0.34, 0.317), (0.418, 0.006, 0.338, 0.328)): rr.append([V((x, math.cos(a) * ry, (zt + zb) / 2 + math.sin(a) * (zt - zb) / 2 * (1.0 if math.sin(a) < 0 else 0.92))) for a in [2 * math.pi * k / 12 for k in range(12)]])
    loft(p, rr, hi, (False, True), mat=METAL); p.box((0.1, 0.17, 0.065), (-0.235, 0, 0.31), hi, bevel=0.014, mat=METAL); p.box((0.036, 0.036, 0.006), (-0.24, 0.02, 0.343), C.ink, bevel=0)
    for x, y in ((-0.15, -0.09), (0.15, -0.09), (-0.15, 0.09), (0.15, 0.09)): p.cyl(0.018, 0.014, (x, y, 0.062), C.rust, seg=6, bevel=0.004, mat=METAL)
    t = sketch(); red = [(-0.16, 0.018), (0.16, 0.018), (0.16, 0.028)]; y0 = -0.006; W, H = 0.152, 0.054                                        # one sheet, cut in stripes so nothing covers a corner
    for a, b, c in ((-H, -H + 0.016, C.tomato), (-H + 0.016, H - 0.016, C.white), (H - 0.016, H, C.tomato)): t.mesh([(x, y0, z) for z in (a, b) for x in (-W, -0.05, 0.05, W)], [(i, i + 1, i + 5, i + 4) for i in range(3)], c)
    t.mesh([(-W, y0, -H), (W, y0, -H), (W, y0, H), (-W, y0, H), (-W, 0.006, -H), (W, 0.006, -H), (W, 0.006, H), (-W, 0.006, H)], [(4, 5, 1, 0), (5, 6, 2, 1), (6, 7, 3, 2), (7, 4, 0, 3), (5, 4, 7, 6)], C.paper); letters(t, "FRAGILE", 0.043, (0, y0, -0.0215), C.tomato, depth=0.003, flat=True, spacing=0.98)
    crease(t, 0, (0.128, 0, 0.028), V((0.8, 0, 0.6)), V((0.6, 0, -0.8)), 55); put(p, t, (-0.005, -0.111, 0.291), (0, -5, 0))
    p.paint(lambda w, n, c: mix(c, C.rust, 0.75 * max(0, min(1, noise.noise(w * 11) * 2.2 + 0.12 - w.z * 0.9))) if c in (ir, hi) else c); dusty(p, 0.0, 0.25, 0.15, 0.06, (C.white,))
    bind(p, (0.0, 0, 0.145), (0.08, 0, 1), 3, 0.027, 0.0135, 7, seed=2); wrap(p, (0.182, 0, 0.17), (1, 0.1, -0.2), 0.0135, C.twine_light)
    tail(p, hit(p, (0.0, 0, 0.145), (-0.4, -0.9, 0)), (-0.4, -0.9, 0.1), 0.2, 0.013, C.twine, seed=7); finish(m, (22, 14))


FIRST = [bowling_ball, gnome, trumpet, toaster, roller_skate, lava_lamp, parking_meter, typewriter, rubber_duck, accordion, stop_sign, anvil]
