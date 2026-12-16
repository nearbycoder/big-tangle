"""
The south and north edge of town: entrance_arch, ticket_booth, diner, motel, water_tower, boom_shed, bus_stop.

Extra previews while working:  BT_VIEWS="turn,tilt,distance,x,y,z ..." BT_EXTRA=<folder>  (camera looks at x,y,z from that distance; a leading n hides the cozy part)
BT_BACK=1 paints the wrong side of faces magenta in those.
"""
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *
from mathutils import geometry

rnd = random.Random(1911)
TAU = math.tau


class Town(Model):
    """A Model whose cozy part does not darken what is under it: the game hides the cover until it is earned, so the bare thing must look clean."""
    def _objects(self):
        if "cozy" not in self.parts: return super()._objects()
        every = self.parts; self.parts = {k: p for k, p in every.items() if k != "cozy"}; obs = super()._objects(); self.parts = every
        full = super()._objects(); obs["cozy"] = full.pop("cozy")
        for ob in full.values(): bpy.data.objects.remove(ob)
        return obs


# ---- helpers -------------------------------------------------------------------------------------------------------
def clamp(x, a=0.0, b=1.0): return max(a, min(b, x))
def lerp(a, b, t): return a + (b - a) * t
def jit(c, k=0.07): return shade(c, rnd.uniform(-k, k))


def weather(h=1.2, k=0.30, tint=mix(C.mesa_dark, C.dirt, 0.4), mottled=0.06):
    """Painter: warm dust near the ground and a little unevenness everywhere."""
    def fn(p, n, c):
        t = clamp(1 - p.z / h)
        return shade(mix(c, tint, k * t * t), noise.noise(p * 0.9) * mottled)
    return fn


def finish(m, view=(28, 18), zoom=1.0):
    m.save(view, zoom)
    folder = os.environ.get("BT_EXTRA")
    if not folder: return
    sc = bpy.context.scene; cam = sc.camera
    if os.environ.get("BT_BACK"):  # shows the wrong side of every face in magenta
        nt = bpy.data.materials["preview"].node_tree; g, e, x = (nt.nodes.new("ShaderNode" + k) for k in ("NewGeometry", "Emission", "MixShader")); e.inputs[0].default_value = (1, 0, 1, 1); e.inputs[1].default_value = 3
        nt.links.new(g.outputs["Backfacing"], x.inputs[0]); nt.links.new(nt.nodes["Principled BSDF"].outputs[0], x.inputs[1]); nt.links.new(e.outputs[0], x.inputs[2]); nt.links.new(x.outputs[0], nt.nodes["Material Output"].inputs[0])
    for i, spec in enumerate(os.environ.get("BT_VIEWS", "").split()):
        if "cozy" in bpy.data.objects: bpy.data.objects["cozy"].hide_render = spec[0] == "n"
        spec = spec.lstrip("n")
        a, t, d, x, y, z = (float(s) for s in spec.split(",")); a, t = math.radians(a), math.radians(t); to = Vector((x, y, z))
        cam.location = to + Vector((math.sin(a) * math.cos(t), -math.cos(a) * math.cos(t), math.sin(t))) * d
        cam.rotation_euler = (to - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 35
        sc.render.filepath = os.path.join(folder, f"{m.name}_{i}.png"); bpy.ops.render.render(write_still=True)


def place(p, start, at=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    """Moves every vertex added since start = len(p.v)."""
    M = Matrix.Translation(Vector(at)) @ Euler([math.radians(a) for a in rot], "XYZ").to_matrix().to_4x4() @ Matrix.Scale(scale, 4)
    for i in range(start, len(p.v)): p.v[i] = M @ p.v[i]


def rrect(hx, hy, r, z=0.0, n=3, sub=(0, 0), c=(0, 0)):
    """Rounded rectangle, counter-clockwise from above, starting at the +x -y corner."""
    r = max(0.001, min(r, hx, hy)); pts = []
    cs = [(hx - r, r - hy, -90), (hx - r, hy - r, 0), (r - hx, hy - r, 90), (r - hx, r - hy, 180)]
    at = lambda q, a: (q[0] + r * math.cos(math.radians(a)), q[1] + r * math.sin(math.radians(a)))
    for k, q in enumerate(cs):
        pts += [at(q, q[2] + 90 * i / n) for i in range(n + 1)]
        e = at(cs[(k + 1) % 4], cs[(k + 1) % 4][2]); s = sub[1] if k % 2 == 0 else sub[0]; b = pts[-1]
        pts += [(lerp(b[0], e[0], i / (s + 1)), lerp(b[1], e[1], i / (s + 1))) for i in range(1, s + 1)]
    return [(x + c[0], y + c[1], z) for x, y in pts]


def circ(r, z=0.0, n=16, c=(0, 0), phase=0.0):
    return [(c[0] + r * math.cos(TAU * i / n + phase), c[1] + r * math.sin(TAU * i / n + phase), z) for i in range(n)]


def loft(p, loops, color, mat=PAINT, glow=0.0, closed=True, caps=(False, False)):
    """Skin over loops of equal length (counter-clockwise seen from the side they move towards). color: one, one per band, or fn(band, i)."""
    n = len(loops[0]); v = [q for l in loops for q in l]; f, c, uv = [], [], []
    big = max(loops, key=lambda l: sum(math.dist(l[i], l[i - 1]) for i in range(1, n))); u = [0.0]
    for i in range(n): u.append(u[-1] + math.dist(big[i], big[(i + 1) % n]))
    h = [0.0]
    for a, b in zip(loops, loops[1:]): h.append(h[-1] + sum(math.dist(a[i], b[i]) for i in range(n)) / n)
    for j in range(len(loops) - 1):
        for i in range(n if closed else n - 1):
            k = (i + 1) % n; f.append((j * n + i, j * n + k, j * n + n + k, j * n + n + i))
            c.append(color(j, i) if callable(color) else color[j % len(color)] if isinstance(color, list) else color)
            uv.append([(u[i], h[j]), (u[i + 1], h[j]), (u[i + 1], h[j + 1]), (u[i], h[j + 1])])
    for on, l, j in ((caps[0], list(range(n))[::-1], 0), (caps[1], [(len(loops) - 1) * n + i for i in range(n)], -1)):
        if on: f.append(l); c.append(c[0] if j == 0 else c[-1]); uv.append([(v[q][0], v[q][1]) for q in l])
    return p.mesh(v, f, c, mat=mat, glow=glow, uv=uv)


def upright(l, y=0.0):
    """Turns a loop drawn on the floor into one standing up and facing -Y (its height becomes the distance to the front)."""
    return [(a, y - h, b) for a, b, h in l]


def ring(p, w, h, at, t=0.08, depth=0.1, r=0.1, color=C.chrome, mat=METAL, n=3, glow=0.0):
    """Rounded window frame standing in the XZ plane, at = centre, outer size w x h, sits from at.y to at.y - depth."""
    o, i = lambda z, d=0: rrect(w / 2 - d, h / 2 - d, r, z, n), lambda z, d=0: rrect(w / 2 - t + d, h / 2 - t + d, max(r - t, 0.02), z, n)
    e = min(0.02, t * 0.25, depth * 0.3); n0 = len(p.v)
    loft(p, [upright(q) for q in (o(0), o(depth - e), o(depth, e), i(depth, e), i(depth - e), i(0))], color, mat, glow); place(p, n0, at)


def grid(p, o, u, v, nu, nv, color, mat=PAINT, glow=0.0):
    """Flat sheet from corner o along u and v, normal u x v. color may be fn(i, j)."""
    o, u, v = Vector(o), Vector(u), Vector(v); pts = [o + u * (i / nu) + v * (j / nv) for j in range(nv + 1) for i in range(nu + 1)]; f, c = [], []
    for j in range(nv):
        for i in range(nu): a = j * (nu + 1) + i; f.append((a, a + 1, a + nu + 2, a + nu + 1)); c.append(color(i, j) if callable(color) else color)
    return p.mesh(pts, f, c, mat=mat, glow=glow)


def room(p, x0, x1, y0, y1, z0, z1, wall, floor, ceil, glow=0.0, step=1.0):
    """The inside of a box, open towards -Y."""
    n = lambda a, b: max(1, round(abs(b - a) / step)); X, Y, Z = (x1 - x0, 0, 0), (0, y1 - y0, 0), (0, 0, z1 - z0)
    grid(p, (x0, y1, z0), X, Z, n(x0, x1), n(z0, z1), wall, glow=glow)
    grid(p, (x0, y0, z0), Y, Z, n(y0, y1), n(z0, z1), wall, glow=glow)
    grid(p, (x1, y1, z0), (0, y0 - y1, 0), Z, n(y0, y1), n(z0, z1), wall, glow=glow)
    if floor: grid(p, (x0, y0, z0), X, Y, n(x0, x1), n(y0, y1), floor, glow=glow * 0.5)
    grid(p, (x0, y1, z1), X, (0, y0 - y1, 0), n(x0, x1), n(y0, y1), ceil, glow=glow)


def wall(p, x0, x1, z0, z1, y, holes=(), color=C.cream, reveal=0.15, step=1.2, edge=None, mat=PAINT, rev_mat=PAINT, margin=0.0, marks=()):
    """Upright wall facing -Y with rectangular holes (x0, x1, z0, z1). color may be fn(x, z). margin: extra cuts around the holes (and marks, same format) so that their shadow stays close."""
    def cuts(a, b, marks):
        s = sorted({a, b, *[m for m in marks if a < m < b]}); out = [s[0]]
        for q in s[1:]:
            k = max(1, round((q - out[-1]) / step)); b0 = out[-1]; out += [lerp(b0, q, i / k) for i in range(1, k + 1)]
        return out
    near = [*holes, *[(h[0] - margin, h[1] + margin, h[2] - margin, h[3] + margin) for h in [*holes, *marks] if margin]]; xs, zs = cuts(x0, x1, [round(h[i], 3) for h in near for i in (0, 1)]), cuts(z0, z1, [round(h[i], 3) for h in near for i in (2, 3)]); v, f, c = [], [], []
    for z in zs: v += [(x, y, z) for x in xs]
    for j in range(len(zs) - 1):
        for i in range(len(xs) - 1):
            mx, mz = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
            if any(h[0] < mx < h[1] and h[2] < mz < h[3] for h in holes): continue
            a = j * len(xs) + i; f.append((a, a + 1, a + 1 + len(xs), a + len(xs))); c.append(color(mx, mz) if callable(color) else color)
    p.mesh(v, f, c, mat=mat)
    for a, b, s, t in holes:
        q = edge or C.cream; k = dict(mat=rev_mat)
        p.mesh([(a, y, s), (a, y + reveal, s), (a, y + reveal, t), (a, y, t)], [(0, 1, 2, 3)], q, **k); p.mesh([(b, y, s), (b, y + reveal, s), (b, y + reveal, t), (b, y, t)], [(3, 2, 1, 0)], q, **k)
        p.mesh([(a, y, s), (b, y, s), (b, y + reveal, s), (a, y + reveal, s)], [(0, 1, 2, 3)], q, **k); p.mesh([(a, y, t), (b, y, t), (b, y + reveal, t), (a, y + reveal, t)], [(3, 2, 1, 0)], q, **k)


def round_poly(pts, r=0.15, n=3):
    out = []
    for i, q in enumerate(pts):
        a, b = Vector(pts[i - 1]), Vector(pts[(i + 1) % len(pts)]); q = Vector(q); rr = r[i] if isinstance(r, (list, tuple)) else r
        s, e = q + (a - q).normalized() * min(rr, (a - q).length * 0.45), q + (b - q).normalized() * min(rr, (b - q).length * 0.45)
        out += [tuple(s.lerp(q, t).lerp(q.lerp(e, t), t)) for t in (k / n for k in range(n + 1))]
    return out


def inset(pts, d):
    """Moves every edge of a counter-clockwise outline inwards by d."""
    out = []
    for i in range(len(pts)):
        a, q, b = (Vector(pts[k % len(pts)]) for k in (i - 1, i, i + 1)); u, w = (q - a).normalized(), (b - q).normalized()
        m, n = Vector((-u.y, u.x)), Vector((-w.y, w.x)); k = (m + n); out.append(tuple(q + k * (d / max(0.3, k.dot(m)))))
    return out


def board(p, pts, depth, frame, face, y=0.0, border=0.16, r=0.25, lip=0.03, bevel=0.03, n=3, mat=PAINT, glow=0.0, both=True):
    """Sign board: a fat frame with a raised panel on both sides."""
    p.prism(round_poly(pts, r, n), depth, (0, y, 0), frame, bevel=bevel, mat=mat)
    r = [max(q - border * 0.6, 0.05) for q in (r if isinstance(r, (list, tuple)) else [r] * len(pts))]
    p.prism(round_poly(inset(pts, border), r, n), (depth + 2 * lip) if both else depth, (0, y if both else y - lip, 0), face, bevel=0.012, mat=mat, glow=glow)


def walk(pts, step, closed=False):
    """Evenly spaced points along a line."""
    P = [Vector(q) for q in pts] + ([Vector(pts[0])] if closed else []); L = [0.0]
    for a, b in zip(P, P[1:]): L.append(L[-1] + (b - a).length)
    k = max(1, round(L[-1] / step)); out = []
    for i in range(k if closed else k + 1):
        d = L[-1] * i / k; j = 0
        while j < len(L) - 2 and L[j + 1] < d: j += 1
        out.append(P[j].lerp(P[j + 1], (d - L[j]) / max(1e-6, L[j + 1] - L[j])))
    return out


def domes(p, pts, r=0.06, back=False, color=C.bulb, glow=1.0, seg=7, solid=False):
    """Cheap marquee bulbs: little domes that sit on a board."""
    for q in pts: p.lathe([(0, 0)] * solid + [(r, 0), (r * 0.8, r * 0.65), (0, r * 0.95)], q, color, (-90 if back else 90, 0, 0), seg, NEON, glow)


def both(p, pts2, yf, r=0.06, yb=None, **k):
    """Bulbs on the front (y = yf) and on the back (y = yb)."""
    domes(p, [(a, yf, b) for a, b in pts2], r, **k); domes(p, [(a, -yf if yb is None else yb, b) for a, b in pts2], r, True, **k)


_glyphs = {}


def glyphs(s, font="Bungee-Regular.ttf", spacing=1.0, res=1):
    """Flat mesh of a line of text with capitals exactly 1 high: (points, triangles, outline edges). Cached. res = how round the curves are (0 for small print)."""
    key = (s, font, spacing, res)
    if key not in _glyphs:
        cu = bpy.data.curves.new("t", "FONT"); cu.body = s; cu.font = bpy.data.fonts.load(os.path.join(FONTS, font), check_existing=True); cu.align_x = "CENTER"; cu.space_character = spacing; cu.resolution_u = max(res, 1)
        ob = bpy.data.objects.new("t", cu); bpy.context.collection.objects.link(ob); me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bmesh.ops.dissolve_limit(bm, angle_limit=0.02, verts=bm.verts, edges=bm.edges)
        if res == 0:  # small print: chamfered corners become square ones
            rim = [e for e in bm.edges if len(e.link_faces) == 1]; nb = {}
            for e in rim:
                for x in (0, 1): nb.setdefault(e.verts[x], []).append(e.verts[1 - x])
            for e in sorted(rim, key=lambda e: e.calc_length()):
                a, b = e.verts; l = e.calc_length()
                if not 1e-5 < l < 0.045 or len(nb[a]) != 2 or len(nb[b]) != 2: continue
                a0, b0 = next(q for q in nb[a] if q is not b), next(q for q in nb[b] if q is not a)
                if (a.co - a0.co).length < l * 0.8 or (b.co - b0.co).length < l * 0.8: continue
                hit = geometry.intersect_line_line_2d(a0.co.xy, a0.co.xy + (a.co - a0.co).xy * 9, b0.co.xy, b0.co.xy + (b.co - b0.co).xy * 9)
                if hit and (hit - a.co.xy).length < 0.08: a.co.xy = b.co.xy = hit
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        for v in list(bm.verts):  # nearly straight corners cost triangles and show nothing
            if len(v.link_edges) == 2:
                a, b = (e.other_vert(v).co for e in v.link_edges)
                if (v.co - a).cross(b - a).length < (0.012 if "Pacifico" in font else 0.002) * (b - a).length: bmesh.ops.dissolve_verts(bm, verts=[v])
        bm.verts.index_update(); line = [(e.verts[0].co.xy.copy(), e.verts[1].co.xy.copy()) for e in bm.edges if len(e.link_faces) == 1]
        P, _, F, *_ = geometry.delaunay_2d_cdt([v.co.xy for v in bm.verts], [(e.verts[0].index, e.verts[1].index) for e in bm.edges if len(e.link_faces) == 1], [], 0, 1e-5)
        inside = lambda q: sum((a.y > q.y) != (b.y > q.y) and q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x for a, b in line) % 2
        area = lambda f: (P[f[1]] - P[f[0]]).cross(P[f[2]] - P[f[0]]); F = [list(f) if area(f) > 0 else list(f)[::-1] for f in F if abs(area(f)) > 1e-7 and inside((P[f[0]] + P[f[1]] + P[f[2]]) / 3)]
        E = {(a, b) for q in F for a, b in zip(q, q[1:] + q[:1])}; k = 1.0 if s == "H" else 1 / cap_height(font)
        _glyphs[key] = [(q.x * k, q.y * k) for q in P], F, [(a, b) for a, b in E if (b, a) not in E]
        bm.free(); bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
    return _glyphs[key]


def cap_height(font): return max(q[1] for q in glyphs("H", font)[0])


def letters(p, s, h, x, z, face, depth=0.08, col=C.cream, side=None, back=False, font="Bungee-Regular.ttf", spacing=1.0, glow=0.0, mat=PAINT, sink=None, width=None, res=1, squeeze=None, backs=False):
    """Raised lettering that stands depth proud of a board whose surface is at y = face; (x, z) = middle of the baseline, h = height of a capital.
    side = colour of the edges, width squeezes the line to fit, squeeze(x, z 0..1) -> z bends it into a shape. Letters have no backs unless you ask."""
    P, F, E = glyphs(s, font, spacing, res); v0 = len(p.v); side = side or shade(col, -0.45); sink = min(0.012, depth * 0.3) if sink is None else sink; w = max(q[0] for q in P) - min(q[0] for q in P); kx = width / w if width else h
    pos = lambda q: (q[0] * kx * (-1 if back else 1) + x, squeeze(q[0] * kx * (-1 if back else 1) + x, q[1]) if squeeze else q[1] * h + z); k = len(P); d = 1 if back else -1
    v = [(pos(q)[0], face + (depth - sink) * d, pos(q)[1]) for q in P] + [(pos(q)[0], face - sink * d, pos(q)[1]) for q in P]
    p.mesh(v, F + [(a, k + a, k + b, b) for a, b in E], [col] * len(F) + [side] * len(E), mat=mat, glow=glow)
    if backs: p.mesh(v[k:], [f[::-1] for f in F], side)
    return v0


def star(n, r1, r2, phase=90.0, wob=0.0):
    """Star outline with n points, counter-clockwise."""
    out = []
    for i in range(2 * n):
        a = math.radians(phase) + math.pi * i / n; r = (r1 if i % 2 == 0 else r2) * (1 + (rnd.uniform(-wob, wob) if wob else 0)); out.append((r * math.cos(a), r * math.sin(a)))
    return out


def slab(p, pts, o, u, v, t, color, mat=PAINT, glow=0.0):
    """Flat plate: 2D outline (counter-clockwise) on the plane o + u*a + v*b, thickness t around it. No bevel."""
    o, u, v = Vector(o), Vector(u), Vector(v); n = u.cross(v).normalized() * t / 2; k = len(pts); P = [o + u * a + v * b for a, b in pts]
    return p.mesh([q + n for q in P] + [q - n for q in P], [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)], color, mat=mat, glow=glow)


SCALLOP = [(0, 0), (0, -0.55), (0.14, -0.86), (0.5, -1.0), (0.86, -0.86), (1, -0.55), (1, 0)]


def valance(p, a, b, n, drop, cols, t=0.035, mat=PAINT, shape=SCALLOP):
    a, b = Vector(a), Vector(b); w = (b - a).length / n; u = (b - a).normalized()
    for i in range(n): slab(p, [(x * w, z * drop) for x, z in shape], a + u * w * i, u, (0, 0, 1), t, cols[i % len(cols)], mat)


def awning(p, x0, x1, y0, z0, y1, z1, n, cols, drop=0.2, sag=0.05, t=0.05):
    """Striped awning from the wall (y0, z0) out to (y1, z1), with a scalloped edge."""
    line = [(lerp(y0, y1, k / 4), lerp(z0, z1, k / 4) + math.sin(k / 4 * math.pi) * sag) for k in range(5)]
    for i in range(n):
        a, b = lerp(x0, x1, i / n), lerp(x0, x1, (i + 1) / n); c = cols[i % len(cols)]
        loft(p, [[(q, y, z) for y, z in line] for q in (a, b)], c, closed=False)
        loft(p, [[(q, y, z - t) for y, z in line[::-1]] for q in (a, b)], shade(c, -0.12), closed=False)
    for x, f in ((x0, 0), (x1, 1)):
        l = [(x, y, z) for y, z in line] + [(x, y, z - t) for y, z in line[::-1]]; idx = tuple(range(len(l))); p.mesh(l, [idx if f else idx[::-1]], cols[0])
    valance(p, (x0, y1, z1 + 0.012), (x1, y1, z1 + 0.012), n, drop, cols)


def twine_ball(p, r, at, bundles=3, strands=5, seg=12, seed=5):
    """The town's emblem: a ball wound with bundles of parallel strands that cross each other."""
    at = Vector(at); p.ball(r * 0.96, at, C.twine, seg, 8, mat=ROPE); q = random.Random(seed); ax = [Vector(a).normalized() for a in ((0.25, 0.35, 1), (1, 0.45, 0.15), (-0.75, 0.3, 0.8), (0.5, 0.5, -0.8))]
    for k in range(bundles):
        n = ax[k % 4]; u = n.orthogonal().normalized(); w = n.cross(u); R = r * (1 + 0.035 * k)
        for i in range(strands):
            d = ((i - (strands - 1) / 2) * 0.185 + q.uniform(-0.02, 0.02)) * r; rr = math.sqrt(R * R - d * d); f = q.uniform(0, 6)
            p.tube([at + n * d + (u * math.cos(TAU * j / seg + f) + w * math.sin(TAU * j / seg + f)) * rr for j in range(seg)], r * 0.1, (C.twine, C.twine_light, C.twine, mix(C.twine, C.twine_dark, 0.5), C.twine_light)[(i + k) % 5], 3, True, ROPE)


def rod(p, a, b, r, color=C.chrome, seg=6, mat=METAL, r2=None, glow=0.0):
    return p.tube([a, b], [r, r if r2 is None else r2], color, seg, mat=mat, glow=glow)


def soft(pts, d=0.03, closed=False):
    """Cuts the corners off a line so that a tube can follow it without turning inside out."""
    P = [Vector(q) for q in pts]; n = len(P); out = []
    for i in range(n):
        if not closed and i in (0, n - 1): out.append(P[i]); continue
        a, b = P[i - 1], P[(i + 1) % n]; out += [P[i] + (a - P[i]).normalized() * min(d, (a - P[i]).length * 0.4), P[i] + (b - P[i]).normalized() * min(d, (b - P[i]).length * 0.4)]
    return out


def knit(p, rows, ribbed=0.018):
    """rows = [(loop function(offset), offset, rib?, colour of the band up to the next row)]. Everything knitted goes through here."""
    loops = []
    for fn, off, rib, _ in rows:
        a = fn(off)
        if rib: b = fn(off + ribbed); a = [b[i] if i % 2 else a[i] for i in range(len(a))]
        loops.append(a)
    return loft(p, loops, [r[3] for r in rows[:-1]] or None, KNIT)


def sleeve(p, at, z0, z1, cols, off=0.04, bands=6, hem=0.14, slouch=0.02, ribbed=0.018):
    """Knitted tube around anything: at(z, offset) returns the loop. Ribbed hems at both ends, stripes between."""
    f = lambda z: (lambda o: at(z, o)); h = hem; rows = [(f(z0 + 0.01), 0.004, False, cols[0]), (f(z0), off, True, cols[0]), (f(z0 + h * 0.5), off + 0.012, True, cols[0]), (f(z0 + h), off - 0.006, True, cols[1 % len(cols)])]
    body = cols[1:] if len(cols) > 1 else cols
    for i in range(1, bands):
        z = lerp(z0 + h, z1 - h, i / bands); rows.append((f(z), off + slouch * (1 if i % 2 else 0.25), False, body[i % len(body)]))
    rows += [(f(z1 - h), off - 0.006, True, cols[0]), (f(z1 - h * 0.5), off + 0.012, True, cols[0]), (f(z1), off, True, cols[0]), (f(z1 - 0.01), 0.004, False, cols[0])]
    knit(p, rows, ribbed)


def axis_ring(a, b, r, n=10):
    """Loop function for sleeve() around a round post from a to b: z is the distance from a."""
    a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = (Vector((0, 1, 0)).cross(d) if abs(d.y) < 0.9 else Vector((1, 0, 0)).cross(d)).normalized(); w = d.cross(u)
    return lambda z, o: [tuple(a + d * z + (u * math.cos(TAU * i / n) + w * math.sin(TAU * i / n)) * (r + o)) for i in range(n)]


def pompom(p, r, at, cols, seg=10, rings=7):
    """Woolly bobble: a ball whose every face is pulled out into a tuft. cols = one main colour and a few stray ones."""
    q = random.Random(3); B = [[(0, 0, -r * 0.92)]] + [[(math.cos(a) * math.cos(b) * r * 0.92, math.cos(a) * math.sin(b) * r * 0.92, math.sin(a) * r * 0.92) for b in (TAU * (i + (j % 2) * 0.5) / seg for i in range(seg))] for j, a in ((j, -math.pi / 2 + math.pi * j / rings) for j in range(1, rings))] + [[(0, 0, r * 0.92)]]
    v, f, c = [x for l in B for x in l], [], []; at0 = lambda j, i: 0 if j == 0 else len(v0) - 1 if j == rings else 1 + (j - 1) * seg + i % seg; v0 = list(v); T = []
    for j in range(rings):
        for i in range(seg):
            if j == 0: T.append((0, at0(1, i + 1), at0(1, i)))
            elif j == rings - 1: T.append((at0(j, i), at0(j, i + 1), at0(rings, 0)))
            elif j % 2: T += [(at0(j, i), at0(j, i + 1), at0(j + 1, i + 1)), (at0(j, i), at0(j + 1, i + 1), at0(j + 1, i))]
            else: T += [(at0(j, i), at0(j, i + 1), at0(j + 1, i)), (at0(j, i + 1), at0(j + 1, i + 1), at0(j + 1, i))]
    for t in T:
        n = sum((Vector(v0[k]) for k in t), Vector()).normalized() * r * q.uniform(0.99, 1.10); v.append(tuple(n)); k = len(v) - 1; cc = jit(cols[0] if q.random() < 0.72 else cols[q.randrange(len(cols))], 0.05)
        for x, y in ((0, 1), (1, 2), (2, 0)): f.append((t[x], t[y], k)); c.append(cc)
    p.mesh(v, f, c, at, mat=WOOL)


def tassel(p, at, l=0.14, r=0.03, color=C.cream):
    x, y, z = at; p.lathe([(0, -l), (r, -l * 0.94), (r * 0.55, -l * 0.28), (r * 0.8, -l * 0.12), (0, 0)], at, color, seg=4, mat=WOOL)


def stones(p, hx, hy, h, rows, c, cols=(C.mesa, C.dune, C.sand, C.mesa_dark, C.dirt)):
    """Desert flagstone plinth: every course is four fat stones that meet at a wandering joint."""
    z = 0.0
    for j in range(rows):
        t = h / rows * rnd.uniform(0.85, 1.15) if j < rows - 1 else h - z; k = lerp(1.0, 0.88, j / max(1, rows - 1)); jx, jy = rnd.uniform(-0.35, 0.35) * hx, rnd.uniform(-0.35, 0.35) * hy
        for sx, sy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
            ax, ay = sx * hx * k * rnd.uniform(0.96, 1.05), sy * hy * k * rnd.uniform(0.96, 1.05)
            p.box((abs(ax - jx) - 0.015, abs(ay - jy) - 0.015, t - 0.015), (c[0] + (ax + jx) / 2, c[1] + (ay + jy) / 2, z + t / 2), jit(cols[rnd.randrange(len(cols))], 0.1), (0, 0, rnd.uniform(-1.5, 1.5)), 0.045, taper=0.97)
        z += t


def rocket(p, at, l=0.6, r=0.06, cols=(C.tomato, C.cream), rot=(0, 0, 0), stick=True, seg=8, bands=5, cone=C.mustard, fins=True):
    n0 = len(p.v); b = 0.35 * l if stick else 0.0
    if stick: p.box((0.02, 0.02, l * 0.75), (r + 0.004, 0, l * 0.3), C.wood_light, bevel=0, mat=WOOD)
    h = l * 0.48; p.lathe([(0, b)] + [(r, b + h * i / bands) for i in range(bands + 1)] + [(r * 1.28, b + h), (r * 0.6, b + h + l * 0.11), (0, b + h + l * 0.2)], (0, 0, 0), [cols[0]] + [cols[i % len(cols)] for i in range(bands)] + [cone] * 3, seg=seg)
    if fins:
        for a in (0, 120, 240):
            q = math.radians(a + 60); u = (math.cos(q), math.sin(q), 0); slab(p, [(r * 0.8, b - 0.02), (r * 2.2, b - 0.06), (r * 2.2, b + h * 0.12), (r * 0.8, b + h * 0.35)], (0, 0, 0), u, (0, 0, 1), 0.018, cone)
    place(p, n0, at, rot)


def sandbag(p, at, rot=0.0, s=1.0, c=mix(C.sand, C.paper, 0.4)):
    n0 = len(p.v); L = []
    for hx, hy, z in ((0.20, 0.10, 0.0), (0.29, 0.17, 0.045), (0.31, 0.185, 0.10), (0.27, 0.15, 0.165), (0.15, 0.06, 0.195)): L.append(rrect(hx, hy, min(hx, hy) * 0.75, z, 2))
    loft(p, L, jit(c, 0.08), caps=(True, True)); p.box((0.05, 0.11, 0.06), (0.325, 0, 0.1), C.tomato, (0, 12, 0), 0.015); place(p, n0, at, (rnd.uniform(-3, 3), rnd.uniform(-3, 3), rot), s)


# ---- entrance_arch -------------------------------------------------------------------------------------------------
def entrance_arch():
    m = Town("entrance_arch", ao_dist=1.4, ao=0.65); b, lamps, cz = m.part("body"), m.part("bulbs"), m.part("cozy")
    main = [(-5.72, 5.16), (4.95, 5.06), (5.2, 6.48), (-5.45, 6.92)]
    lo, hi = lambda x: lerp(5.16, 5.06, (x + 5.72) / 10.67), lambda x: lerp(6.92, 6.48, (x + 5.45) / 10.65)
    # legs: flagstone feet, posts that get wider towards the top, with holes punched in them
    hx, hy, cx = lambda z: lerp(0.33, 0.52, clamp((z - 1.2) / 4)), lambda z: lerp(0.27, 0.33, clamp((z - 1.2) / 4)), lambda z: lerp(5.08, 4.98, z / 5)
    leg = lambda s, n=2, sub=(1, 1): (lambda z, o=0.0: rrect(hx(z) + o, hy(z) + o, 0.12 + o, z, n, sub, (s * cx(z), 0)))
    for s in (-1, 1):
        at = leg(s); stones(b, 0.74, 0.62, 1.1, 3, (s * 5.06, 0))
        loft(b, [rrect(0.64, 0.52, 0.06, z, 1, c=(s * 5.06, 0)) for z in (1.06, 1.22)] + [rrect(0.58, 0.46, 0.05, 1.27, 1, c=(s * 5.06, 0))], C.concrete, caps=(False, True))
        loft(b, [at(z) for z in (1.2, 2.2, 3.2, 4.2, 5.0, 5.4)], C.teal)
        for yy in (-1, 1):
            for dx in (-1, 1): b.tube([(s * cx(z) + dx * (hx(z) - 0.07), yy * (hy(z) + 0.004), z) for z in (1.3, 5.0)], 0.03, C.cream, 4)
            for z, r in ((4.02, 0.15), (4.42, 0.17), (4.86, 0.19)):
                b.lathe([(r, 0), (r * 0.9, 0.05), (r * 0.66, 0.05), (r * 0.6, 0.015), (0, 0.015)], (s * cx(z), yy * (hy(z) - 0.004), z), [C.mustard] * 3 + [C.teal_dark], (-90 * yy, 0, 0), 9)
    # the big board
    board(b, main, 0.5, C.mustard, C.tomato, border=0.2, r=[0.5, 0.3, 0.45, 0.3], lip=0.035, n=4)
    for back in (False, True):
        f = 1 if back else -1; letters(b, "BALL OF TWINE", 1.0, -0.12, 0, 0.285 * f, 0.15, C.cream, C.plum, back, width=9.65, res=2, squeeze=lambda x, t: lerp(lo(x) + 0.34, hi(x) - 0.33, t))
    # the small board, leaning on it
    board(b, [(-3.95, 6.72), (2.45, 6.46), (2.95, 7.4), (-3.6, 7.66)], 0.4, C.cream, C.teal, border=0.1, r=[0.15, 0.1, 0.35, 0.3], lip=0.03)
    for back in (False, True): letters(b, "WORLD'S LARGEST", 1.0, -0.5, 0, (1 if back else -1) * 0.23, 0.1, C.cream, C.navy, back, width=5.85, squeeze=lambda x, t: 6.865 - 0.0405 * x + 0.46 * t)
    # arrow that swings round the end of the sign and points at the way in
    c, R = (4.42, 5.88), 1.28; mid = [(3.1, 7.02), (3.7, 7.13)] + [(c[0] + R * math.cos(a), c[1] + R * math.sin(a)) for a in [math.pi / 2 - math.pi * i / 12 for i in range(13)]] + [(4.0, 4.6)]
    def arrow(w, head, tip, tail, back):
        P = [Vector(q) for q in mid]; T = [(P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized() for i in range(len(P))]; N = [Vector((-t.y, t.x)) for t in T]; ww = [lerp(w * 0.72, w, clamp(i / 6)) for i in range(len(P))]
        left, right = [P[i] + N[i] * ww[i] for i in range(len(P))], [P[i] - N[i] * ww[i] for i in range(len(P))]; left[0] -= T[0] * tail; right[0] -= T[0] * tail; e, t, n = P[-1] - T[-1] * back, T[-1], N[-1]
        return [tuple(q) for q in right + [e - n * head, e + t * tip, e + n * head] + left[::-1] + [P[0] + T[0] * (0.16 - tail)]]
    b.prism(arrow(0.27, 0.54, 1.02, 0.0, 0.0), 0.92, color=C.mustard, bevel=0.03); b.prism(arrow(0.18, 0.37, 0.72, -0.1, -0.1), 0.98, color=C.plum, bevel=0)
    both(lamps, walk([(3.36, 7.07)] + mid[1:] + [(3.4, 4.6)], 0.33), -0.49, 0.095)
    edge = [q for q in walk(round_poly(inset(main, 0.1), [0.42, 0.22, 0.37, 0.22], 4), 0.5, True) if not (q[0] < -4.2 and q[1] > 6.6) and not (-3.95 < q[0] < 2.9 and q[1] > 6.3)]
    both(lamps, [tuple(q) for q in edge], -0.25, 0.085)
    # star-burst with the ball of twine in its heart
    sx, sz = -4.9, 7.06
    for n, r1, r2, d, cc in ((10, 0.94, 0.5, 0.22, C.mustard), (10, 0.76, 0.46, 0.3, C.coral)): b.prism(star(n, r1, r2, 90 if n else 0), d, (sx, 0, sz), cc, (0, 0 if cc == C.mustard else 18, 0), 0.02)
    for i in range(10):
        a = 36 * i; u = Vector((math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        if u.z > -0.4: b.ball(0.075, Vector((sx, 0, sz)) + u * 0.9, C.cream, 6, 5)
    twine_ball(b, 0.44, (sx, 0, sz), seg=11)
    # a strand comes off the ball, runs round the end of the board and holds up the crooked sign
    b.rope([(sx - 0.2, -0.35, sz - 0.2), (-5.5, -0.36, 6.5), (-5.86, -0.2, 5.8), (-5.8, -0.28, 5.2), (-5.35, -0.5, 4.78), (-4.5, -0.5, 4.66), (-3.6, -0.3, 4.68), (-3.0, -0.1, 4.9), (-2.72, -0.02, 5.02)], 0.03, C.twine_light, 5, smooth_steps=3)
    n0 = len(b.v); w = 2.0
    for i, (z0, z1) in enumerate(((-0.43, -0.01), (0.01, 0.43))): b.box((2 * w + (0.1, -0.05, 0.06)[i], 0.11, z1 - z0), ((0.02, -0.03, 0.03)[i], 0, (z0 + z1) / 2), (C.cream, C.paper, C.cream)[i], (0, (0.5, -0.3, 0.2)[i], 0), 0.02, mat=WOOD)
    for back in (False, True):
        f = 1 if back else -1; letters(b, "STILL WINDING", 0.262, 0, 0.09, 0.055 * f, 0.05, C.plum, C.ink, back, res=0); letters(b, "SINCE 1911", 0.262, 0, -0.35, 0.055 * f, 0.05, C.tomato, C.mesa_dark, back, res=0)
    place(b, n0, (-1.0, 0, 4.59), (0, 2.4, 0))
    for x, zt in ((-2.74, 5.12), (0.74, 5.08)):
        zb = 4.59 - (x + 1.0) * 0.042
        for k in (-0.05, 0.05): b.tube([(x + k, 0, zt + 0.05), (x + k * 0.4, 0, (zt + zb + 0.4) / 2), (x + k, 0, zb + 0.4)], 0.026, C.twine, 5, mat=ROPE)
        for k in range(4): b.tube(soft([(x + 0.055 * (k - 1.5), y, zb + z) for y, z in ((-0.085, -0.45), (0.085, -0.45), (0.085, 0.45), (-0.085, 0.45))], 0.04, True), 0.028, (C.twine, C.twine_light)[k % 2], 4, True, ROPE)
    # leg warmers
    for s in (-1, 1):
        sleeve(cz, leg(s, 3, (3, 2)), 1.45, 3.72, [C.pink, C.mustard, C.teal, C.cream] if s < 0 else [C.mint, C.tomato, C.cream, C.plum], 0.08, 6, 0.36, 0.06, 0.035)
        for dx, l, yy in ((-0.16, 0.36, -1), (0.12, 0.5, -1)):  # a bow of cord with two bobbles
            cz.tube([(s * cx(3.5) + dx * 0.2, yy * 0.42, 3.54), (s * cx(3.4) + dx * 0.8, yy * 0.47, 3.5 - l * 0.4), (s * cx(3.3) + dx, yy * 0.46, 3.5 - l)], 0.022, C.cream, 4, mat=KNIT); pompom(cz, 0.12, (s * cx(3.3) + dx, yy * 0.48, 3.46 - l), [C.tomato, C.coral] if s < 0 else [C.mustard, C.bulb], 8, 6)
    b.paint(weather(1.6, 0.35)); finish(m, (16, 8), 1.25)


if wanted("entrance_arch"): entrance_arch()


# ---- ticket_booth --------------------------------------------------------------------------------------------------
def ticket_booth():
    m = Town("ticket_booth", ao_dist=0.9); b, cz = m.part("body"), m.part("cozy"); A, ox, oy = 1.05, -0.3, 0.3; side = 2 * A * math.tan(math.pi / 8)
    def octo(a, z, n=1):
        P = [(a / math.cos(math.pi / 8) * math.cos(math.radians(45 * k - 112.5)), a / math.cos(math.pi / 8) * math.sin(math.radians(45 * k - 112.5))) for k in range(9)]
        return [(lerp(p[0], q[0], t / n), lerp(p[1], q[1], t / n), z) for p, q in zip(P, P[1:]) for t in range(n)]
    # floor
    loft(b, [octo(A + 0.20, 0), octo(A + 0.20, 0.09), octo(A + 0.17, 0.12)], C.wood_dark, WOOD, caps=(False, True))
    # walls: fat carnival stripes, three open windows at the front, a door at the back
    w = side / 4
    for k in range(8):
        n0 = len(b.v)
        if k == 4:
            b.box((side - 0.08, 0.07, 1.93), (0, -A + 0.02, 1.215), C.teal, bevel=0.02, cuts=1); b.box((side - 0.3, 0.03, 0.7), (0, -A - 0.02, 0.65), C.mint, bevel=0.012); b.box((side - 0.3, 0.03, 0.7), (0, -A - 0.02, 1.6), C.mint, bevel=0.012); b.ball(0.05, (0.3, -A - 0.06, 1.12), C.brass, 7, 5, mat=METAL)
        else:
            for i in range(4):
                top = 0.925 if k in (0, 1, 7) else 2.185
                b.box((w + 0.004, 0.08, top - 0.24), ((i - 1.5) * w, -A + 0.02 - 0.012 * (i % 2), (top + 0.24) / 2), C.tomato if i % 2 else C.cream, bevel=0.016, cuts=1)
        if k in (0, 1, 7):
            for sx in (-1, 1): b.prism([(0, 0), (0.17 * sx, 0), (0.14 * sx, -0.05), (0.04 * sx, -0.1), (0, -0.2)][::sx * -1], 0.06, (-sx * (side / 2 - 0.05), -A + 0.02, 2.19), C.cream, bevel=0.01)
        for z0, z1 in (((0.24, 1.01), (1.08, 2.19)) if k in (0, 1, 2, 7) else ((0.24, 2.19),)): b.box((0.13, 0.13, z1 - z0), (-side / 2, -A + 0.02, (z0 + z1) / 2), C.mustard, (0, 0, 22.5), 0.025, cuts=1)
        place(b, n0, (0, 0, 0), (0, 0, 45 * k))
    for z0, z1 in ((0.12, 0.235), (2.19, 2.36)): loft(b, [octo(A + o, z) for o, z in ((-0.05, z0), (0.04, z0), (0.065, z0 + 0.025), (0.065, z1 - 0.025), (0.04, z1), (-0.05, z1), (-0.05, z0))], C.teal)
    for o0, o1, z0, z1, c, t in ((-0.12, 0.30, 1.01, 1.085, C.wood_light, WOOD), (-0.04, 0.10, 0.93, 1.0, C.teal, PAINT)):  # the counter goes round three sides
        L = [[octo(A + o, z)[i] for i in (7, 0, 1, 2)] for o, z in ((o0, z0), (o1 - 0.02, z0), (o1, z0 + 0.02), (o1, z1 - 0.02), (o1 - 0.02, z1), (o0, z1), (o0, z0))]
        loft(b, L, c, t, closed=False); b.mesh([l[0] for l in L[:-1]], [(0, 1, 2, 3, 4, 5)], c, mat=t); b.mesh([l[3] for l in L[:-1]], [(5, 4, 3, 2, 1, 0)], c, mat=t)
    # what you see through the windows
    loft(b, [octo(0.02, 2.22), octo(A - 0.04, 2.22)], C.cream, glow=0.35)
    b.cyl(0.015, 0.3, (0.15, 0.1, 1.95), C.ink, seg=5, bevel=0); b.ball(0.085, (0.15, 0.1, 1.92), C.bulb, 8, 6, mat=NEON, glow=1)
    b.box((1.1, 0.22, 0.05), (0, 0.82, 1.5), C.wood, bevel=0.01, mat=WOOD)
    for i, (x, r, h, c) in enumerate(((-0.4, 0.1, 0.12, C.pink), (-0.15, 0.1, 0.12, C.mint), (0.12, 0.1, 0.12, C.mustard), (0.42, 0.08, 0.26, C.teal))): b.cyl(r, h, (x, 0.78, 1.525), c, seg=10)
    # things on the counter: roll of tickets, bell, megaphone
    b.cyl(0.1, 0.1, (-0.22, -A - 0.1, 1.085), C.tomato, seg=12, bevel=0.012); b.cyl(0.035, 0.012, (-0.22, -A - 0.1, 1.183), C.ink, seg=8, bevel=0)
    grid(b, (-0.2, -A - 0.2, 1.09), (0.26, -0.085, 0), (0.02, 0.075, 0), 4, 1, lambda i, j: (C.coral, C.tomato)[i % 2])
    b.lathe([(0.065, 0), (0.06, 0.03), (0.035, 0.055), (0.012, 0.06), (0.012, 0.08), (0, 0.085)], (0.2, -A - 0.14, 1.083), C.brass, seg=10, mat=METAL)
    n0 = len(b.v); b.lathe([(0.0, 0.0), (0.035, 0.0), (0.05, 0.12), (0.12, 0.285), (0.135, 0.295), (0.135, 0.31), (0.115, 0.31), (0.0, 0.12)], color=[C.teal, C.teal, C.cream, C.tomato, C.tomato, C.tomato, C.ink], seg=12); b.box((0.03, 0.09, 0.12), (0, 0.08, 0.1), C.teal, bevel=0.01); place(b, n0, (0.78, -0.95, 1.22), (78, 0, 62))
    # roof: a small circus tent with a scalloped edge
    prof = [(1.36, 2.36), (1.30, 2.46), (0.98, 2.70), (0.66, 2.93), (0.38, 3.18), (0.16, 3.46), (0.07, 3.58)]
    loft(b, [octo(a, z, 2) for a, z in prof], lambda j, i: C.tomato if i % 2 else C.cream); loft(b, [octo(A - 0.02, 2.35, 2), octo(1.36, 2.35, 2)], C.paper)
    E = octo(1.375, 2.40)
    for k in range(8): valance(b, E[k], E[(k + 1) % 8], 4, 0.2, [C.cream, C.tomato])
    b.lathe([(0.09, 3.54), (0.09, 3.58), (0.04, 3.62), (0.04, 3.66), (0.1, 3.73), (0.115, 3.79), (0.08, 3.87), (0, 3.9)], color=[C.mustard], seg=10)
    # the sign, hung on the front of the roof
    y = -1.5; out = [(-0.98, 2.46), (0.98, 2.40), (1.08, 2.86), (0.55, 2.98), (0, 3.04), (-0.55, 3.0), (-1.06, 2.9)]
    board(b, out, 0.1, C.mustard, C.teal, y, border=0.07, r=[0.06, 0.06, 0.1, 0.3, 0.3, 0.3, 0.1], lip=0.015, bevel=0.02, n=2, both=False)
    letters(b, "TICKETS", 1, 0, 0, y - 0.065, 0.06, C.cream, C.navy, width=1.66, squeeze=lambda x, t: 2.525 - 0.02 * x + t * (0.335 - 0.05 * abs(x)), glow=0.1)
    for x in (-0.6, 0.6): rod(b, (x, y, 2.7), (x, -1.05, 2.62), 0.03, C.iron)
    domes(b, [(x, y - 0.05, z) for x, z in walk([(-1.0, 2.92), (-0.55, 3.0), (0, 3.04), (0.55, 2.98), (1.0, 2.88)], 0.22)], 0.045, solid=True)
    # loudspeaker horn on a pole
    rod(b, (0.72, 0.5, 2.6), (0.72, 0.5, 3.72), 0.035, C.iron, 6); b.box((0.14, 0.14, 0.05), (0.72, 0.5, 2.9), C.iron, bevel=0.01)
    n0 = len(b.v); b.lathe([(0, -0.16), (0.075, -0.15), (0.085, -0.02), (0.045, 0.0), (0.06, 0.12), (0.11, 0.25), (0.21, 0.36), (0.28, 0.4), (0.285, 0.415), (0.2, 0.37), (0.09, 0.24), (0, 0.14)], color=[C.iron, C.iron, C.iron, C.teal, C.teal, C.teal, C.teal, C.cream, C.cream, C.teal_dark, C.teal_dark], seg=14, mat=METAL)
    rod(b, (-0.1, 0, 0.0), (0.1, 0, 0.0), 0.03, C.iron); place(b, n0, (0.72, 0.45, 3.72), (96, 0, 14))
    # everything up to here belongs to the booth; it stands a little to the left so there is room for Dot
    place(b, 0, (ox, oy, 0))
    # price list, crossed out again and again
    n0 = len(b.v)
    for s in (-1, 1):
        n1 = len(b.v); b.box((0.72, 0.045, 1.08), (0, 0, 0.56), C.wood, bevel=0.018, mat=WOOD)
        if s < 0:
            b.box((0.62, 0.02, 0.94), (0, -0.024, 0.58), C.cream, bevel=0.008); letters(b, "ADMIT ONE", 0.068, 0, 0.94, -0.034, 0.016, C.teal, res=0)
            for (t, x, z, tilt) in (("5¢", -0.14, 0.77, 6), ("25¢", 0.12, 0.64, -7), ("$2", -0.14, 0.48, 5), ("$4", 0.13, 0.36, -4)):
                letters(b, t, 0.115, x, z, -0.034, 0.016, C.navy); b.box((0.30, 0.012, 0.02), (x, -0.055, z + 0.05), C.tomato, (0, tilt, 0), 0.004)
            letters(b, "PLEASE", 0.095, 0, 0.17, -0.034, 0.018, C.tomato, res=0)
        place(b, n1, (0, 0.17 * s, 0), (-10, 0, 0) if s < 0 else (10, 0, 0))
    place(b, n0, (-1.22, -1.22, 0), (0, 0, -16))
    # Dot's folding chair
    n0 = len(b.v); f = C.chrome
    for s in (-1, 1):
        x = 0.28 * s; b.tube(soft([(x, 0.26, 0.02), (x, -0.24, 0.42), (x, -0.26, 0.62), (x, 0.1, 0.66), (x, 0.2, 0.62)], 0.05), 0.02, f, 5, mat=METAL); b.tube([(x, -0.24, 0.02), (x, 0.2, 0.42), (x, 0.34, 0.98)], 0.02, f, 5, mat=METAL); b.box((0.065, 0.34, 0.035), (x, -0.06, 0.675), C.wood_light, bevel=0.012, mat=WOOD)
    for y0, z0 in ((-0.24, 0.42), (0.2, 0.42), (0.34, 0.97), (-0.24, 0.05), (0.25, 0.05)): rod(b, (-0.28, y0, z0), (0.28, y0, z0), 0.018, f, 5)
    for i in range(5):
        c = (C.tomato, C.cream, C.mint, C.cream, C.tomato)[i]; x = (i - 2) * 0.1
        slab(b, [(-0.045, 0), (0.045, 0), (0.045, 0.45), (-0.045, 0.45)], (x, -0.24, 0.44), (1, 0, 0), (0, 1, 0), 0.02, c); slab(b, [(-0.045, 0), (0.045, 0), (0.045, 0.5), (-0.045, 0.5)], (x, 0.21, 0.47), (1, 0, 0), Vector((0, 0.14, 0.5)).normalized(), 0.02, c)
    for z in (0.6, 0.78): b.box((0.56, 0.012, 0.085), (0, 0.21 + (z - 0.47) * 0.28 - 0.014, z), C.teal, (-15, 0, 0), 0)
    place(b, n0, (1.18, -0.85, 0), (0, 0, 24))
    # cooler with a bottle on it
    n0 = len(b.v); b.box((0.58, 0.4, 0.34), (0, 0, 0.19), C.teal, bevel=0.035); b.box((0.6, 0.42, 0.05), (0, 0, 0.35), C.cream, bevel=0.015); b.box((0.61, 0.43, 0.09), (0, 0, 0.41), C.cream, bevel=0.03, taper=0.95); b.box((0.2, 0.02, 0.12), (0, -0.205, 0.2), C.tomato, bevel=0.008)
    b.tube([(-0.31, 0, 0.3), (-0.33, 0, 0.5), (-0.2, 0, 0.56), (0.2, 0, 0.56), (0.33, 0, 0.5), (0.31, 0, 0.3)], 0.018, C.chrome, 5, mat=METAL)
    b.lathe([(0, 0), (0.035, 0), (0.037, 0.1), (0.015, 0.16), (0.015, 0.2), (0, 0.2)], (0.15, -0.08, 0.455), [C.cactus, C.cactus, C.cactus, C.cactus, C.mustard], seg=8, mat=GLASS); place(b, n0, (1.32, 0.12, 0), (0, 0, -12))
    # bobble hat for the roof
    R = [(p[0] + 0.05, p[1] + 0.035) for p in prof]; f = lambda a, z: (lambda o: [(x + ox, y + oy, h) for x, y, h in octo(a + o, z, 4)])
    rows = [(f(1.28, 2.46), 0.0, False, C.mustard), (f(1.36, 2.475), 0.05, True, C.mustard), (f(1.33, 2.56), 0.075, True, C.mustard), (f(1.22, 2.68), 0.05, True, C.teal)]
    cols = [C.teal, C.cream, C.teal, C.coral, C.teal, C.cream, C.mustard]
    for i, (a, z) in enumerate(((1.1, 2.76), (0.93, 2.88), (0.77, 2.99), (0.62, 3.11), (0.47, 3.26), (0.32, 3.45), (0.2, 3.62), (0.1, 3.72))): rows.append((f(a, z), 0.03 if i % 2 else 0.05, False, cols[min(i, 6)]))
    knit(cz, rows, 0.03); pompom(cz, 0.27, (ox, oy, 3.86), [C.coral, C.pink, C.tomato], 12, 8)
    b.paint(weather(0.9, 0.28)); finish(m, (24, 12), 1.15)


if wanted("ticket_booth"): ticket_booth()


# ---- diner ---------------------------------------------------------------------------------------------------------
def diner():
    m = Town("diner", ao_dist=1.1); b, cz = m.part("body"), m.part("cozy"); HX, HY, RC, N = 5.1, 1.8, 1.4, 5; F = -HY; oy = 0.42
    car = lambda o, z: rrect(HX + o, HY + o, max(RC + o, 0.1), z, N, (7, 1)); front = lambda l: l[:-7]  # the last 7 points are the straight front
    glow_in = mix(C.mustard, C.coral, 0.22); pane = mix(C.bulb, C.mustard, 0.45)
    # seams over the roof
    for x in (-3.24, -2.31, -0.46, 0.46, 1.39, 2.31, 3.24):
        for s in (-1, 1): b.tube([(x, s * (HY + o), z + 0.012) for o, z in ((0.25, 3.3), (0.0, 3.42), (-0.4, 3.56), (-0.9, 3.66), (-1.2, 3.69))], 0.03, C.chrome, 4, mat=METAL)
    # undercarriage and fluted steel skirt
    loft(b, [car(-0.12, 0), car(-0.12, 0.36)], C.ink)
    rows = [(-0.13, 0.3), (0.0, 0.3)]
    for i in range(4): z = 0.33 + i * 0.21; rows += [(0.05, z + 0.025), (0.05, z + 0.145), (0.0, z + 0.18)]
    loft(b, [car(o, z) for o, z in rows + [(0.0, 1.2)]], lambda j, i: shade(C.chrome, -0.22) if j % 3 == 0 else C.chrome, METAL)
    loft(b, [car(o, z) for o, z in ((0.0, 1.17), (0.07, 1.18), (0.07, 1.33), (-0.05, 1.35))], C.teal)
    # upper band, eaves and barrel roof
    loft(b, [car(o, z) for o, z in ((0.0, 2.72), (0.06, 2.74), (0.06, 2.88), (0.02, 2.9), (0.02, 3.06))], [C.teal, C.teal, C.teal, C.cream])
    loft(b, [car(o, z) for o, z in ((0.0, 3.06), (0.26, 3.08), (0.3, 3.12), (0.3, 3.24), (0.24, 3.3), (0.0, 3.42), (-0.4, 3.56), (-0.9, 3.66), (-1.35, 3.7))], [C.cream, C.chrome, C.chrome, C.chrome, C.teal, C.teal, C.teal, C.teal], caps=(False, True))
    loft(b, [rrect(4.0 + o, 0.62 + o, 0.45, z, 4, (5, 0), (0, 0.15)) for o, z in ((0, 3.6), (0, 3.86), (0.1, 3.87), (0.1, 3.94), (-0.1, 4.04), (-0.4, 4.08))], [C.cream, C.teal, C.teal, C.teal, C.teal], caps=(False, True))
    for i in range(8):
        for s in (-1, 1): b.box((0.6, 0.03, 0.13), (-3.15 + i * 0.9, 0.15 + s * 0.625, 3.74), pane, bevel=0, glow=0.45)
    loft(b, [car(0.215 + 0.035 * math.sin(a), 3.045 + 0.035 * math.cos(a)) for a in (-math.pi * k / 2 for k in range(5))], C.tomato, NEON, 0.9)
    # walls behind the glass bricks, the ends and the back
    skin = lambda o, z: front(car(o, z)); loft(b, [skin(-0.03, z) for z in (1.33, 1.8, 2.3, 2.74)], lambda j, i: shade(C.chrome, -0.1) if i < N or N + 2 <= i < 2 * N + 2 or 2 * N + 10 <= i < 3 * N + 10 or i >= 3 * N + 12 else C.cream, closed=False)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for c in range(6):
                for r in range(4):
                    a = math.radians((c + 0.5) * 15); x, y = HX - RC + RC * math.sin(a), HY - RC + RC * math.cos(a); n0 = len(b.v); w, h = 0.16, 0.15
                    v = [(-w, 0.05, -h), (w, 0.05, -h), (w, 0.05, h), (-w, 0.05, h), (-w * 0.78, -0.035, -h * 0.78), (w * 0.78, -0.035, -h * 0.78), (w * 0.78, -0.035, h * 0.78), (-w * 0.78, -0.035, h * 0.78)]
                    b.mesh(v, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mix(pane, (C.mint, C.cream, C.coral, C.cream, C.sky)[(c * 2 + r * 3) % 5], 0.55), mat=GLASS, glow=0.3)
                    place(b, n0, (sx * x, sy * y, 1.53 + r * 0.34), (0, 0, math.degrees(math.atan2(sx * math.sin(a), -sy * math.cos(a)))))
    # front: door and four windows you can look through
    wins = [(-3.6, -2.5), (-0.95, 0.5), (0.65, 2.1), (2.25, 3.6)]; DX = -1.72
    wall(b, -HX + RC, HX - RC, 1.33, 2.74, F + 0.0, [(a, c, 1.46, 2.64) for a, c in wins], C.cream, 0.14, 1.0, C.chrome)
    for a, c in wins: ring(b, c - a + 0.1, 1.28, ((a + c) / 2, F + 0.03, 2.05), 0.1, 0.1, 0.17, C.chrome, n=2)
    room(b, -3.68, 3.68, F + 0.13, 0.75, 0.5, 2.73, lambda i, j: glow_in if j else C.coral, None, C.cream, 0.6, 0.75); grid(b, (-3.68, F + 0.13, 0.5), (7.36, 0, 0), (0, 2.42, 0), 14, 5, lambda i, j: C.cream if (i + j) % 2 else C.teal, glow=0.15)
    b.box((6.9, 0.5, 1.3), (0.1, 0.1, 1.15), C.tomato, bevel=0.03, cuts=1); b.box((7.0, 0.66, 0.09), (0.1, 0.06, 1.84), C.cream, bevel=0.03); b.box((7.02, 0.05, 0.05), (0.1, -0.28, 1.84), C.chrome, bevel=0.01, mat=METAL)
    for i, x in enumerate((-3.1, -2.6, -0.65, -0.1, 0.45, 1.0, 1.55, 2.1, 2.65, 3.2)):
        rod(b, (x, -0.72, 0.5), (x, -0.72, 1.58), 0.045, C.chrome, 6); b.lathe([(0, 1.54), (0.15, 1.54), (0.185, 1.6), (0.17, 1.7), (0, 1.72)], (x, -0.72, 0), [C.chrome, C.chrome, C.tomato, C.tomato], seg=9)
    b.box((6.6, 0.3, 0.06), (0.1, 0.6, 2.12), C.chrome, bevel=0.01, mat=METAL)
    for i, (x, r, h, c) in enumerate(((-3.0, 0.09, 0.2, C.teal), (-2.7, 0.07, 0.14, C.cream), (-0.5, 0.2, 0.3, C.chrome), (0.1, 0.07, 0.14, C.pink), (0.3, 0.07, 0.14, C.cream), (1.2, 0.2, 0.1, C.mustard), (1.75, 0.2, 0.1, C.coral), (2.6, 0.1, 0.28, C.plum), (3.1, 0.08, 0.18, C.teal))): b.cyl(r, h, (x, 0.56, 2.15), c, seg=9, bevel=0.02)
    for x in (-3.0, -0.2, 1.4, 2.95): b.lathe([(0, 2.36), (0.2, 2.3), (0.17, 2.4), (0.05, 2.5), (0.02, 2.75)], (x, -0.45, 0), C.tomato, seg=10); b.ball(0.1, (x, -0.45, 2.33), C.bulb, 8, 5, mat=NEON, glow=1)
    # door with a porthole, steps and rails
    b.box((1.16, 0.12, 2.2), (DX, F - 0.03, 1.62), C.chrome, bevel=0.04, mat=METAL, cuts=1); b.box((0.94, 0.06, 2.0), (DX, F - 0.09, 1.56), C.tomato, bevel=0.03, cuts=1)
    b.cyl(0.33, 0.05, (DX, F - 0.1, 2.03), C.chrome, (90, 0, 0), seg=14, mat=METAL); b.cyl(0.26, 0.05, (DX, F - 0.115, 2.03), pane, (90, 0, 0), seg=14, bevel=0.01, mat=GLASS, glow=0.5)
    rod(b, (DX + 0.36, F - 0.19, 1.15), (DX + 0.36, F - 0.19, 1.6), 0.03, C.chrome, 6)
    for z in (1.17, 1.58): rod(b, (DX + 0.36, F - 0.1, z), (DX + 0.36, F - 0.19, z), 0.02, C.chrome, 5)
    b.box((0.9, 0.03, 0.26), (DX, F - 0.115, 0.72), C.chrome, bevel=0.01, mat=METAL)
    for i in range(3): d = 0.42 + 0.34 * (2 - i); b.box((1.7, d, 0.17), (DX, F - d / 2 + 0.02, 0.085 + i * 0.17), (C.concrete, shade(C.concrete, 0.12), shade(C.concrete, 0.2))[i], bevel=0.03)
    for s in (-1, 1): x = DX + s * 0.76; b.tube([(x, F - 0.96, 0.15), (x, F - 0.96, 1.02), (x, F - 0.8, 1.16), (x, F - 0.12, 1.48)], 0.035, C.chrome, 6, mat=METAL)
    # cards in the window
    b.box((0.72, 0.02, 0.46), (-3.05, F + 0.1, 1.78), C.cream, (0, -4, 0), 0.006); n0 = len(b.v)
    for t, h, z, c in (("HELP WANTED", 0.056, 0.1, C.tomato), ("MUST BE ABLE", 0.046, -0.02, C.navy), ("TO PULL.", 0.046, -0.12, C.navy)): letters(b, t, h, 0, z, 0, 0.012, c, res=0, sink=0.004)
    place(b, n0, (-3.05, F + 0.088, 1.78), (0, -4, 0))
    n0 = len(b.v); letters(b, "OPEN", 0.2, 0, 0, 0, 0.04, C.tomato, mat=NEON, glow=0.9); b.tube(soft([(-0.46, 0.0, -0.08), (0.46, 0.0, -0.08), (0.5, 0.0, 0.1), (0.46, 0, 0.28), (-0.46, 0, 0.28), (-0.5, 0, 0.1)], 0.04, True), 0.018, C.teal, 5, True, NEON, 0.9); place(b, n0, (2.92, F + 0.08, 2.3))
    # the fin: a tall blade over the door with a neon cup, and DINER running away from it
    y = -1.15; fin = [(DX - 0.5, 3.1), (DX + 0.5, 3.1), (DX + 0.66, 5.35), (DX - 0.62, 5.5)]
    b.prism(round_poly(fin, [0.05, 0.05, 0.3, 0.55], 5), 0.42, (0, y, 0), C.cream, bevel=0.04); b.prism(round_poly(inset(fin, 0.1), [0.05, 0.05, 0.22, 0.45], 5), 0.48, (0, y, 0), C.tomato, bevel=0.012)
    yy = y - 0.27; cx, cz0 = DX + 0.0, 4.42
    b.tube([(cx - 0.3, yy, cz0 + 0.36), (cx - 0.27, yy, cz0 + 0.1), (cx - 0.13, yy, cz0), (cx + 0.13, yy, cz0), (cx + 0.27, yy, cz0 + 0.1), (cx + 0.3, yy, cz0 + 0.36)], 0.032, C.cream, 6, True, NEON, 0.9)
    b.tube([(cx + 0.29, yy, cz0 + 0.3), (cx + 0.44, yy, cz0 + 0.28), (cx + 0.42, yy, cz0 + 0.12), (cx + 0.26, yy, cz0 + 0.1)], 0.026, C.cream, 5, False, NEON, 0.9); b.tube([(cx - 0.38, yy, cz0 - 0.08), (cx + 0.38, yy, cz0 - 0.08)], 0.028, C.mint, 5, False, NEON, 0.9)
    for i, dx in enumerate((-0.16, 0.02, 0.2)): b.tube([(cx + dx, yy, cz0 + 0.46), (cx + dx - 0.06, yy, cz0 + 0.56), (cx + dx + 0.05, yy, cz0 + 0.68), (cx + dx - 0.01, yy, cz0 + 0.8)], 0.022, C.bulb, 5, False, NEON, 0.9, 2)
    for i in range(4): b.tube([(DX - 0.36 + 0.03 * i, yy, 3.5 + 0.17 * i), (DX + 0.4, yy, 3.5 + 0.17 * i)], 0.026, C.mustard, 5, False, NEON, 0.8)
    x0, x1 = DX + 0.5, 3.75
    for i, z in enumerate((3.82, 4.28, 4.74)): b.box((x1 - x0 + 0.25 * (1 - i), 0.12, 0.09), ((x0 + x1) / 2 + 0.125 * (1 - i), y + 0.05, z), C.chrome, bevel=0.025, mat=METAL)
    for x in (-0.3, 1.3, 2.9): b.box((0.09, 0.1, 1.25), (x, y + 0.13, 4.15), C.iron, bevel=0.015, mat=METAL)
    letters(b, "DINER", 0.98, 1.28, 3.8, y - 0.01, 0.2, C.teal_dark, C.navy, width=4.3, backs=True); letters(b, "DINER", 0.98, 1.28, 3.8, y - 0.2, 0.05, mix(C.tomato, C.coral, 0.5), C.tomato, font="BungeeInline-Regular.ttf", width=4.3, mat=NEON, glow=0.6)
    # back: kitchen door, vent, gas bottles
    n0 = len(b.v); b.box((1.05, 0.14, 2.1), (1.6, F - 0.03, 1.57), C.chrome, bevel=0.03, cuts=1); b.box((0.85, 0.06, 1.95), (1.6, F - 0.1, 1.52), C.tomato, bevel=0.03, cuts=1); b.ball(0.055, (1.28, F - 0.17, 1.5), C.chrome, 7, 5, mat=METAL); b.box((1.2, 0.5, 0.17), (1.6, F - 0.2, 0.4), C.concrete, bevel=0.03); b.box((1.2, 0.8, 0.3), (1.6, F - 0.35, 0.16), C.concrete, bevel=0.03)
    for x in (-2.4, -0.6): b.box((1.1, 0.06, 0.6), (x, F - 0.0, 2.25), pane, bevel=0.02, glow=0.4, mat=GLASS); ring(b, 1.22, 0.72, (x, F + 0.05, 2.25), 0.09, 0.13, 0.1, C.chrome, n=1)
    for x in (-3.1, -2.7): b.lathe([(0, 0), (0.17, 0.02), (0.18, 0.1), (0.18, 0.85), (0.1, 1.0), (0.05, 1.02), (0.05, 1.1), (0, 1.1)], (x, F - 0.32, 0), C.cream, seg=10)
    b.box((0.8, 0.35, 0.5), (0.4, F - 0.16, 1.7), C.steel, bevel=0.04, mat=METAL); place(b, n0, (0, 0, 0), (0, 0, 180))
    b.cyl(0.2, 0.6, (2.7, 0.9, 3.5), C.steel, seg=10, mat=METAL); b.cyl(0.28, 0.1, (2.7, 0.9, 4.1), C.steel, seg=10, mat=METAL)
    # awning scarf
    X0, X1 = -4.1, 4.15; cols = [C.mustard, C.tomato, C.cream, C.teal, C.pink, C.cream];
    def drape(x, o, under=False):
        t = (x - X0) / (X1 - X0); dip = 0.05 * math.sin(t * 8 * math.pi); pts = [(F - 0.05, 3.0), (F - 0.36, 3.055 - o), (F - 0.72, 2.95 + dip * 0.5), (F - 1.02, 2.76 + dip), (F - 1.1, 2.56 + dip)]
        return [(x, y, z) for y, z in pts] + [(x, y + 0.035, z - 0.055) for y, z in pts[::-1]]
    # stripes run along the scarf, ribs across it
    xs = [lerp(X0, X1, i / 34) for i in range(35)]; loft(cz, [drape(x, 0.012 * (i % 2)) for i, x in enumerate(xs)], lambda j, i: cols[(j // 2) % 6], KNIT, caps=(True, True))
    for i in range(26): tassel(cz, (lerp(X0, X1, (i + 0.5) / 26), F - 1.085, 2.55 + 0.05 * math.sin((i + 0.5) / 26 * 8 * math.pi)), 0.19, 0.05, (C.cream, C.mustard)[i % 2])
    for x, l, k in ((X0 + 0.02, 1.05, 1), (X1 - 0.64, 0.8, 3)):  # both ends hang down, like any scarf
        rows = [[(x + 0.62 * (i if i < 6 else 11 - i) / 5, F - 1.14 + (0.0 if i < 6 else 0.06) - 0.03 * math.sin(j * 1.1) - 0.02 * (i % 2 if i < 6 else 0), 2.66 - l * j / 8) for i in range(12)] for j in range(9)]
        loft(cz, rows[::-1], lambda j, i: cols[(j + k) % 6], KNIT, caps=(True, True))
        for i in range(5): tassel(cz, (x + 0.08 + 0.115 * i, F - 1.12, 2.68 - l), 0.2, 0.05, (C.cream, C.mustard)[i % 2])
    place(b, 0, (0, oy, 0)); place(cz, 0, (0, oy, 0)); b.paint(weather(0.9, 0.35)); finish(m, (22, 9), 1.25)


if wanted("diner"): diner()


# ---- motel ---------------------------------------------------------------------------------------------------------
def motel():
    m = Town("motel", ao_dist=1.2, ao=0.6); b = m.part("body"); doors = [m.part(f"door_{i}", (-8.45 + (i - 1) * 2.55, -0.9, 0.15)) for i in range(1, 6)]; cz = m.part("cozy")
    F, G, X0, X1, U = -0.9, 0.14, -8.75, 8.75, 2.55; pink = mix(C.pink, C.cream, 0.42); low = mix(C.coral, C.pink, 0.45); W = X0 + 5 * U + 0.1  # lounge starts at W
    pastel = [C.mint, mix(C.mustard, C.cream, 0.35), C.sky, mix(C.coral, C.pink, 0.2), mix(C.grape, C.cream, 0.45)]
    # walkway
    for i in range(7): w = (X1 - X0 + 0.1) / 7; b.box((w - 0.012, 2.0, G), (X0 - 0.05 + w * (i + 0.5), -1.8, G / 2), jit(C.concrete, 0.06), bevel=0.025)
    # front wall with everything that opens in it
    holes = []
    for i in range(5): x = X0 + i * U; holes += [(x + 0.3, x + 1.26, 0.15, 2.3), (x + 1.58, x + 2.42, 1.0, 2.05)]
    LX0, LX1 = 4.95, 8.45; holes.append((LX0, LX1, 0.05, 2.55))
    wall(b, X0, X1, 0.05, 3.0, F, holes, lambda x, z: low if z < 0.95 and x < W else pink if x < W else C.teal, 0.12, 1.6, C.cream, margin=0.14)
    # side and back walls
    for x0, x1, y, rot, at in ((-2.15, 2.15, 0, 90, (X1, F + 2.15, 0)), (-2.15, 2.15, 0, -90, (X0, F + 2.15, 0)), (X0, X1, 0, 180, (0, F + 4.3, 0))):
        n0 = len(b.v); wall(b, x0, x1, 0.0, 3.0, 0, [], lambda x, z: low if z < 1.0 else pink, step=1.5, margin=0.12, marks=[(0, 0, 1.12, 2.88)] + ([(X0 + 1.4 + i * 3.75 - 0.4, X0 + 1.4 + i * 3.75 + 0.4, 1.95, 2.45) for i in range(5)] if rot == 180 else []))
        if rot == 180:
            for i in range(5): x = X0 + 1.4 + i * 3.75; b.box((0.87, 0.06, 0.62), (x, -0.01, 2.2), C.cream, bevel=0); b.box((0.7, 0.03, 0.46), (x, -0.04, 2.2), mix(C.bulb, C.mustard, 0.5), bevel=0, glow=0.3, mat=GLASS); b.box((0.6, 0.35, 0.4), (x + 0.9, -0.15, 0.62), C.steel, bevel=0, mat=METAL)
        place(b, n0, at, (0, 0, rot))
    for i in range(5):
        x = X0 + i * U; d = doors[i]; c = pastel[i]; px = d.pivot.x + 0.0
        # the dim little room behind the door
        room(b, x + 0.3, x + 1.26, F + 0.12, F + 1.1, 0.15, 2.3, C.plum, C.wood, C.plum, 0.0, 1.0)
        for s, w, h, t in ((0.78, 1.16, 0.12, 2.37), ): b.box((w, 0.1, h), (x + s, F - 0.02, t), C.cream, bevel=0.02)
        for s in (0.25, 1.31): b.box((0.11, 0.1, 2.15), (x + s, F - 0.02, 1.225), C.cream, bevel=0.02)
        # the door itself: everything relative to the hinge on its left edge
        d.box((0.94, 0.07, 2.12), (x + 0.78, F + 0.035, 1.22), c, bevel=0.02, cuts=1)
        for z, h in ((0.62, 0.62),): d.box((0.7, 0.03, h), (x + 0.78, F - 0.008, z), shade(c, 0.3), bevel=0.012)
        for q in (1.05, 1.16): d.box((0.7, 0.025, 0.05), (x + 0.78, F - 0.006, q), C.cream, bevel=0.008)
        d.prism(star(8, 0.37, 0.26, 90), 0.05, (x + 0.78, F - 0.012, 1.72), C.cream, bevel=0); letters(d, str(i + 1), 0.3, x + 0.78, 1.57, F - 0.037, 0.035, C.navy if i != 4 else C.plum, res=2)
        d.ball(0.05, (x + 1.15, F - 0.06, 1.12), C.brass, 7, 5, mat=METAL)
        for z in (0.5, 1.95): d.cyl(0.025, 0.14, (x + 0.315, F - 0.012, z), C.brass, seg=6, bevel=0, mat=METAL)
        # window with curtains, the lamp is on
        wx = x + 2.0; grid(b, (x + 1.58, F + 0.115, 1.0), (0.84, 0, 0), (0, 0, 1.05), 2, 2, mix(C.bulb, C.mustard, 0.45), glow=0.5 if i != 2 else 0.12); ring(b, 1.0, 1.21, (wx, F + 0.02, 1.525), 0.09, 0.09, 0.07, C.cream, PAINT, 1)
        for s in (-1, 1):
            Z = [(wx + s * (0.42 - 0.052 * k), F + 0.06 + (0.03 if k % 2 else 0)) for k in range(6)]; L = [[(wx + (px_ - wx) * (1 if z > 1.6 else 0.82 if z > 1.2 else 0.92) + s * (0 if z > 1.6 else 0.03), y, z) for px_, y in (Z[::-1] if s > 0 else Z)] for z in (1.02, 1.35, 2.04)]
            loft(b, L, [c, shade(c, 0.12)], closed=False)
        b.box((0.72, 0.28, 0.34), (wx, F - 0.12, 0.72), C.paper, bevel=0.035); b.box((0.56, 0.02, 0.2), (wx, F - 0.265, 0.74), C.steel, bevel=0.005, mat=METAL)
        for k in range(3): b.box((0.56, 0.02, 0.022), (wx, F - 0.278, 0.68 + 0.06 * k), C.cream, bevel=0)
        b.lathe([(0.0, 0), (0.07, 0), (0.1, 0.16), (0.05, 0.2), (0, 0.2)], (x + 1.42, F - 0.13, 1.9), mix(C.bulb, C.mustard, 0.3), seg=8, mat=NEON, glow=0.7); b.box((0.05, 0.12, 0.05), (x + 1.42, F - 0.05, 2.12), C.brass, bevel=0.01, mat=METAL)
    # the lounge: open front, checkered floor, free corner for the arcade cabinet
    a0, a1, y1 = W + 0.1, X1 - 0.12, F + 4.1
    room(b, a0, a1, F + 0.12, y1, G, 2.86, lambda i, j: C.teal if j else C.plum, None, C.navy, 0.2, 0.8); k = 9; tw, td = (a1 - a0) / k, (y1 - F) / k
    grid(b, (a0, F, G + 0.006), (a1 - a0, 0, 0), (0, y1 - F, 0), k, k, lambda i, j: C.cream if (i + j) % 2 else C.tomato, glow=0.06)
    b.box((a1 - a0, 0.05, 0.1), ((a0 + a1) / 2, y1 - 0.03, 0.98), C.mustard, bevel=0.01); b.box((0.05, 3.9, 0.1), (a0 + 0.03, F + 2.15, 0.98), C.mustard, bevel=0.01); b.box((0.05, 3.9, 0.1), (a1 - 0.03, F + 2.15, 0.98), C.mustard, bevel=0.01)
    for x in (LX0 - 0.06, LX1 + 0.06): b.box((0.14, 0.2, 2.42), (x, F, 1.36), C.cream, bevel=0.03, cuts=1)
    b.box((LX1 - LX0 + 0.28, 0.2, 0.16), ((LX0 + LX1) / 2, F, 2.63), C.cream, bevel=0.03)
    # sofa along the left wall, table, lamp, clock, cactus
    n0 = len(b.v); b.box((1.9, 0.75, 0.2), (0, 0, 0.36), C.mustard, bevel=0.06); b.box((1.95, 0.22, 0.55), (0, 0.33, 0.68), C.mustard, (-8, 0, 0), 0.07); b.box((0.9, 0.6, 0.12), (-0.47, -0.04, 0.49), shade(C.mustard, 0.2), bevel=0.045); b.box((0.9, 0.6, 0.12), (0.47, -0.04, 0.49), shade(C.mustard, 0.2), bevel=0.045)
    for s in (-1, 1): b.box((0.16, 0.78, 0.4), (s * 1.0, 0, 0.52), C.wood, bevel=0.05, mat=WOOD)
    for sx in (-0.85, 0.85):
        for sy in (-0.28, 0.28): b.cyl(0.02, 0.28, (sx, sy, 0), C.ink, r2=0.035, seg=5, bevel=0)
    b.box((0.36, 0.14, 0.36), (0.55, 0.12, 0.72), C.tomato, (-14, 12, 0), 0.06); place(b, n0, (a0 + 0.5, F + 2.45, G), (0, 0, 90))
    b.lathe([(0, 0), (0.2, 0.01), (0.03, 0.05), (0.03, 0.42), (0.36, 0.44), (0.38, 0.465), (0.36, 0.49), (0, 0.49)], (a0 + 1.45, F + 2.6, G), [C.ink, C.ink, C.ink, C.wood_light], seg=12); b.cyl(0.05, 0.12, (a0 + 1.4, F + 2.5, G + 0.49), C.tomato, seg=8)
    for i in range(12): a = TAU * i / 12; b.cyl(0.025, 0.5 if i % 2 else 0.36, (a0 + 1.0, y1 - 0.05, 2.0), C.mustard, (0, math.degrees(a), 0), 0.012, 4, 0)
    b.cyl(0.17, 0.07, (a0 + 1.0, y1 - 0.02, 2.0), C.cream, (90, 0, 0), seg=12, bevel=0.015)
    for x, y, z in ((a0 + 1.3, F + 1.9, 2.1), (a1 - 1.3, F + 1.2, 2.25)): b.lathe([(0.02, 0.5), (0.2, 0.22), (0.24, 0.1), (0.16, 0.02), (0.02, 0.0)][::-1], (x, y, z), mix(C.bulb, C.mustard, 0.5), seg=10, mat=NEON, glow=0.7); rod(b, (x, y, z + 0.45), (x, y, 2.87), 0.012, C.ink, 4)
    b.lathe([(0, 0), (0.2, 0), (0.26, 0.34), (0.22, 0.34), (0, 0.3)], (a0 + 0.4, F + 3.75, G), [C.tomato, C.tomato, C.cream, C.dirt], seg=10); b.lathe([(0.1, 0), (0.15, 0.2), (0.15, 0.7), (0.08, 0.85), (0, 0.88)], (a0 + 0.4, F + 3.75, G + 0.28), C.cactus, seg=8)
    b.tube([(a0 + 0.5, F + 3.75, G + 0.7), (a0 + 0.72, F + 3.75, G + 0.74), (a0 + 0.72, F + 3.75, G + 1.05)], 0.07, C.cactus, 6)
    # roof: a thin slab that tips up towards the road, with a painted fascia and a neon line
    prof = [(-2.62, 2.98), (-0.9, 2.99), (1.2, 2.99), (3.6, 2.97), (3.7, 3.2), (1.2, 3.3), (-0.9, 3.38), (-2.78, 3.44), (-2.86, 3.41), (-2.7, 3.0)]
    L = [[(x, y, z) for y, z in prof] for x in (lerp(X0 - 0.3, X1 + 0.3, i / 12) for i in range(13))]; loft(b, L, lambda j, i: [C.cream, C.cream, C.cream, C.teal, shade(C.paper, -0.08), shade(C.paper, -0.08), C.paper, C.cream, C.teal, C.teal][i]); b.mesh(L[0], [tuple(range(len(prof)))[::-1]], C.teal); b.mesh(L[-1], [tuple(range(len(prof)))], C.teal)
    b.tube([(x, -2.80, 3.1) for x in (X0 - 0.2, -4, 0, 4, X1 + 0.2)], 0.035, mix(C.tomato, C.pink, 0.2), 5, mat=NEON, glow=0.7)
    for x in (-5.2, 2.4): b.box((0.9, 0.8, 0.55), (x, 1.6, 3.5), C.steel, bevel=0.05, mat=METAL); b.cyl(0.28, 0.04, (x, 1.6, 3.77), C.iron, seg=10, bevel=0)
    # posts
    P = [(x, (x - 0.16, -2.5, 3.0), (x + 0.12, -2.45, G)) for x in (-8.5, -6.0, -3.45, -0.9, 1.65, 4.62, 8.6)]
    for x, t, q in P: b.tube([Vector(q).lerp(Vector(t), k) for k in (0.02, 0.1, 0.5, 0.88, 0.985)], [0.078, 0.08, 0.088, 0.098, 0.103], C.mustard, 7); b.lathe([(0.15, 0), (0.12, 0.07), (0.06, 0.08)], (q[0], q[1], G), C.cream, seg=7); b.lathe([(0.1, -0.09), (0.19, -0.02), (0.19, 0.01)], (t[0], t[1], 2.97), C.cream, seg=7)
    # breeze-block screen at the far end of the walk
    sx = X0 - 0.06
    for k in range(5): b.box((0.13, 0.07, 1.96), (sx, -2.46 + k * 0.38, G + 0.98), C.cream, bevel=0)
    for k in range(6): b.box((0.12, 1.5, 0.07), (sx, -1.7, G + 0.035 + k * 0.378), C.cream, bevel=0)
    for k in range(4):
        for h in range(5): b.box((0.1, 0.22, 0.22), (sx, -2.27 + k * 0.38, G + 0.224 + h * 0.378), (C.mint, C.mustard, C.mint, C.coral)[(k + 2 * h) % 4], (45, 0, 0), 0)
    # ice machine
    n0 = len(b.v); b.box((0.82, 0.66, 1.5), (0, 0, 0.83), C.sky, bevel=0.06, cuts=1); b.box((0.84, 0.68, 0.34), (0, 0, 1.72), C.white, bevel=0.06); b.box((0.62, 0.04, 0.4), (0, -0.33, 1.13), C.white, bevel=0.02); b.box((0.5, 0.05, 0.3), (0, -0.335, 0.55), C.navy, bevel=0.02); b.box((0.56, 0.2, 0.05), (0, -0.4, 0.38), C.chrome, bevel=0.015, mat=METAL)
    letters(b, "ICE", 0.27, 0, 1.0, -0.35, 0.05, C.tomato, res=2); 
    for i, (x, y) in enumerate(((-0.1, -0.4), (0.06, -0.38), (-0.02, -0.46), (0.16, -0.43))): b.box((0.09, 0.09, 0.09), (x, y, 0.45), mix(C.sky, C.white, 0.6), (12 * i, 20, 31 * i), 0.015, mat=GLASS)
    for i in range(6): x = -0.36 + 0.145 * i; b.cyl(0.045, 0.12 + 0.07 * (i % 3), (x, -0.335, 1.58), C.white, (180, 0, 0), 0.008, 5, 0)
    place(b, n0, (4.36, F - 0.38, G))
    # a pair of shell chairs outside number 3 and 5
    for x, c, r in ((-2.0, C.tomato, -8), (3.1, C.teal, 10)):
        n0 = len(b.v); prof2 = [(-0.3, 0.40, 0.25), (-0.1, 0.365, 0.29), (0.1, 0.37, 0.30), (0.2, 0.5, 0.31), (0.26, 0.72, 0.30), (0.33, 0.94, 0.2)]
        rows2 = [[(hw * t, y - 0.03 * abs(t) * 2 * (z > 0.45), z + 0.07 * t * t * (z < 0.45)) for t in (-1, -0.5, 0, 0.5, 1)] for y, z, hw in prof2]
        loft(b, [r_ + [(q[0], q[1] + (0.03 if q[2] > 0.5 else 0), q[2] - (0.03 if q[2] <= 0.5 else 0)) for q in r_][::-1] for r_ in rows2], lambda j, i: c if i < 4 else shade(c, -0.2), caps=(True, True))
        for s in (-1, 1): b.tube([(s * 0.28, 0.2, 0.62), (s * 0.31, -0.2, 0.6), (s * 0.29, -0.26, 0.04), (s * 0.29, 0.3, 0.02)], 0.018, C.chrome, 5, mat=METAL)
        place(b, n0, (x - 0.42, -1.35, G), (0, 0, r))
    # crown over the lounge
    n0 = len(b.v); z = [(4.6, 3.3), (8.95, 3.3), (9.0, 3.95), (8.3, 4.35), (7.55, 4.0), (6.8, 4.5), (6.05, 4.0), (5.3, 4.35), (4.5, 3.95)]
    board(b, z, 0.3, C.mustard, C.plum, -2.45, 0.09, 0.03, 0.02, 0.025, 1, both=False)
    letters(b, "LOUNGE", 0.5, 6.78, 3.44, -2.63, 0.06, mix(C.mustard, C.tomato, 0.25), C.tomato, mat=NEON, glow=0.6, width=3.5)
    for x in (4.95, 8.6): b.prism([(-0.35, 0), (0.35, 0), (0.05, 0.6)], 0.06, (x, -2.0, 3.35), C.iron, (0, 0, 90), 0.01)
    # a star painted on the roof for whoever stands on top of the ball
    slab(b, star(5, 1.9, 0.8, 100), (-1.4, 0.9, 3.318), (1, 0, 0), (0, 1, -0.035), 0.03, C.teal)
    # roadside sign
    sx, sy = -6.1, -3.15; stones(b, 0.62, 0.4, 0.55, 2, (sx, sy)); b.box((1.1, 0.66, 0.08), (sx, sy, 0.56), C.concrete, bevel=0.02)
    loft(b, [rrect(lerp(0.3, 0.17, z / 6.6), lerp(0.15, 0.1, z / 6.6), 0.06, z, 1, c=(sx, sy)) for z in (0.6, 1.2, 2.4, 3.6, 5.2, 6.6)], C.teal, caps=(False, True))
    for f in (-1, 1): b.tube([(sx, sy + f * lerp(0.15, 0.1, z / 6.6), z) for z in (0.75, 2.0, 3.6)], 0.035, C.cream, 4)
    boom = [(sx - 2.3, 5.2), (sx + 1.9, 5.45), (sx + 2.45, 6.75), (sx - 2.0, 6.5)]; board(b, boom, 0.34, C.mustard, C.navy, sy, 0.12, [0.5, 0.35, 0.3, 0.4], 0.02, 0.03, 3)
    for back in (False, True):
        f = 1 if back else -1; letters(b, "Starlite", 0.78, sx + 0.07, 5.6, sy + 0.19 * f, 0.07, mix(C.pink, C.tomato, 0.35), C.tomato, back, "Pacifico-Regular.ttf", mat=NEON, glow=0.6, width=3.35)
        for k, ch in enumerate("MOTEL"):
            x = sx + (k - 2) * 0.72 * (1 if not back else -1); z = 4.62 + 0.03 * (k % 2)
            if not back: b.box((0.68, 0.26, 0.74), (x, sy, z), (C.tomato, C.teal, C.mustard, C.teal, C.tomato)[k], (0, (-3, 2, -2, 3, -2)[k], 0), 0.05)
            letters(b, ch, 0.46, x, z - 0.23, sy + 0.13 * f, 0.06, C.cream, C.navy, back, glow=0.15)
        letters(b, "VACANCY", 0.18, sx, 3.85, sy + 0.17 * f, 0.04, C.mustard, C.tomato, back, mat=NEON, glow=0.6, res=0)
    b.box((1.6, 0.34, 0.36), (sx, sy, 3.94), C.ink, bevel=0.04)
    P5 = star(5, 0.92, 0.44, 90 + 8); b.prism(P5, 0.24, (sx - 1.35, sy, 7.05), C.mustard, bevel=0.04); b.prism([(x * 0.72, z * 0.72) for x, z in P5], 0.3, (sx - 1.35, sy, 7.05), C.cream, bevel=0.015)
    for f in (-1, 1): b.tube(soft([(sx - 1.35 + x * 0.86, sy + f * 0.135, 7.05 + z * 0.86) for x, z in P5], 0.05, True), 0.03, mix(C.tomato, C.pink, 0.3), 5, True, NEON, 0.9)
    for dx, z, r in ((0.55, 7.1, 0.26), (1.35, 7.25, 0.2)):
        b.prism(star(4, r, r * 0.35), 0.12, (sx + dx, sy, z), C.cream, bevel=0.01, glow=0.2); rod(b, (sx + dx, sy, 6.5), (sx + dx, sy, z - r * 0.5), 0.02, C.iron, 5)
    for f in (-1, 1): domes(b, [(x, sy + 0.17 * f, z) for x, z in walk(round_poly(inset(boom, 0.06), [0.45, 0.3, 0.26, 0.35], 3), 0.62, True)], 0.055, f > 0, seg=6)
    # cozy: a mat for every door, a warmer for every post, a scarf for the sign
    S = [[C.pink, C.teal, C.cream], [C.mustard, C.tomato, C.cream], [C.mint, C.plum, C.cream], [C.coral, C.navy, C.cream], [C.teal, C.mustard, C.cream]]
    for i in range(5):
        x = X0 + i * U + 0.78; s = S[i]; cz.mesh([], [], C.cream); n = 8
        loft(cz, [[(x - 0.48 + 0.96 * j / n, y, z) for y, z in ((-1.62, G + 0.004), (-1.02, G + 0.004), (-1.03, G + 0.04), (-1.32, G + 0.05), (-1.61, G + 0.04))] for j in range(n + 1)], lambda j, i_: s[(0, 1, 2, 1)[j % 4]], KNIT, caps=(True, True))
        for e in (-1, 1):
            for k in range(4): cz.box((0.08, 0.05, 0.02), (x + e * 0.515, -1.53 + k * 0.14, G + 0.014), s[0], bevel=0, mat=WOOL)
    for k, (x, t, q) in enumerate(P):
        s = S[k % 5]; sleeve(cz, axis_ring(q, t, 0.09, 8), 0.35, 1.75, [s[0], s[1], s[2]], 0.035, 5, 0.18, 0.025)
    b.paint(weather(1.0, 0.28)); finish(m, (-20, 10), 1.25)


if wanted("motel"): motel()


# ---- water_tower ---------------------------------------------------------------------------------------------------
def water_tower():
    """Ladder: x = 0, climb at y = -4.0 (rails at x = +-0.27), from the ground to the platform. Platform: floor top z = 14.0, radius 2.4 (tank) to 3.8 (rail), opening in the rail 0.95 m wide at -Y."""
    m = Town("water_tower", ao_dist=2.2, ao=0.7); b, cz = m.part("body"), m.part("cozy"); R, RO, FL = 2.4, 3.8, 14.0
    leg = lambda z: lerp(2.75, 1.72, z / 13.6)  # half distance between the legs at height z
    H = (4.5, 9.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            loft(b, [rrect(a, a, 0.08, z, 1, c=(sx * leg(0), sy * leg(0))) for a, z in ((0.55, 0), (0.5, 0.4), (0.42, 0.48))], C.concrete, caps=(False, True))
            b.tube([(sx * leg(z), sy * leg(z), z) for z in (0.44, 0.9, 2.5, 4.3, 4.7, 6.8, 8.8, 9.2, 11.4, 13.2, 13.85)], [0.2, 0.17, 0.17, 0.17, 0.165, 0.16, 0.16, 0.16, 0.155, 0.15, 0.15], C.teal, 8)
            for z in H: b.cyl(0.25, 0.26, (sx * leg(z), sy * leg(z), z - 0.13), C.teal_dark, seg=8, bevel=0.04)
            b.cyl(0.26, 0.14, (sx * leg(0.5), sy * leg(0.5), 0.46), C.teal_dark, seg=8, bevel=0.03)
    bays = [0.75, *H, 13.5]
    for k in range(4):
        rot = lambda q: (q[0], q[1]) if k == 0 else (-q[1], q[0]) if k == 1 else (-q[0], -q[1]) if k == 2 else (q[1], -q[0]); at = lambda t, z, out=0.0: (*rot((t * leg(z), -leg(z) - out)), z)
        for z in H: b.tube([at(t, z) for t in (-0.93, -0.5, 0, 0.5, 0.93)], 0.1, C.teal, 6)
        for z0, z1 in zip(bays, bays[1:]):
            for s in (-1, 1): b.tube([at(s * lerp(-0.92, 0.92, t), lerp(z0 + 0.15, z1 - 0.15, t), 0.03 * s) for t in (0, 0.1, 0.9, 1)], 0.045, C.rust, 4, mat=METAL)
            b.cyl(0.14, 0.14, (*rot((0, -leg((z0 + z1) / 2) - 0.07)), (z0 + z1) / 2), C.mustard, (90, 0, 90 * k), seg=8, bevel=0.02)
    # riser pipe
    b.lathe([(0.5, 0), (0.5, 0.35), (0.3, 0.5), (0.3, 3), (0.3, 6), (0.3, 9), (0.3, 11.2), (0.45, 11.9)], (0, 0, 0), [C.concrete, C.concrete, C.cream], seg=10)
    for z in (4.5, 9.0):
        b.cyl(0.38, 0.2, (0, 0, z - 0.1), C.tomato, seg=10, bevel=0.04)
        for k in range(4): a = math.radians(45 + 90 * k); rod(b, (0.3 * math.cos(a), 0.3 * math.sin(a), z), (leg(z) * 1.35 * math.cos(a), leg(z) * 1.35 * math.sin(a), z), 0.035, C.rust, 5)
    # bowl, tank and roof
    n = 28; drip = random.Random(8); D = [drip.random() for _ in range(n)]
    b.lathe([(0.42, 11.75), (1.0, 12.15), (1.65, 12.7), (2.12, 13.3), (2.36, 13.9)], color=[C.teal_dark, C.teal, C.teal, C.teal], seg=n)
    body = [(R, 13.9), (R, 14.35), (R + 0.06, 14.38), (R + 0.06, 14.62), (R, 14.65), (R, 14.85), (R, 16.11), (R, 17.6), (R, 18.35), (R + 0.06, 18.38), (R + 0.06, 18.6)]
    b.lathe(body, color=[C.mint, C.teal, C.teal, C.teal, C.cream, C.cream, C.cream, C.cream, C.teal, C.teal], seg=n)
    b.lathe([(R + 0.05, 18.56), (R + 0.38, 18.5), (R + 0.42, 18.58), (R + 0.36, 18.68), (1.75, 19.45), (1.0, 20.2), (0.3, 20.85)], color=[C.cream, C.cream, C.cream, C.tomato, C.tomato, C.tomato], seg=n)
    for k in range(14): a = TAU * (k + 0.25) / 14; b.tube([((r + 0.005) * math.cos(a), (r + 0.01) * math.sin(a), z + 0.02) for r, z in ((R + 0.36, 18.68), (1.75, 19.45), (1.0, 20.2), (0.3, 20.85))], 0.045, C.mesa_dark, 4)
    b.lathe([(0.36, 20.78), (0.36, 20.95), (0.2, 21.0), (0.2, 21.15), (0.28, 21.18)], color=[C.cream, C.cream, C.teal, C.teal], seg=10); b.ball(0.24, (0, 0, 21.32), C.tomato, 10, 7, mat=NEON, glow=0.8); rod(b, (0, 0, 21.5), (0, 0, 22.0), 0.025, C.iron, 5)
    # the name, three times round so that there is always one to read
    def wrapped(s, h, z, ang, width, depth=0.11):
        v0 = len(b.v); f0 = len(b.f); P, F, E = glyphs(s, res=1); w = max(q[0] for q in P) - min(q[0] for q in P); t = Part(None, "t"); t.mesh([(x * width / w, 0, y * h) for x, y in P], F, C.tomato)
        bm = bmesh.new(); vs = [bm.verts.new(q) for q in t.v]; [bm.faces.new([vs[i] for i in q]) for q in t.f]
        for i in range(1, 13):
            x = width * (i / 13 - 0.5); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0), dist=0.012)
        bmesh.ops.triangulate(bm, faces=[q for q in bm.faces if len(q.verts) > 4]); bm.normal_update(); bm.verts.index_update(); k = len(bm.verts); Q = [q.co.copy() for q in bm.verts]
        F = [[q.index for q in (fa.verts if fa.normal.y < 0 else reversed(fa.verts))] for fa in bm.faces if fa.calc_area() > 1e-6]; e = {(a, c) for q in F for a, c in zip(q, q[1:] + q[:1])}; e = [(a, c) for a, c in e if (c, a) not in e]; bm.free()
        on = lambda q, r: (r * math.sin(q.x / R + ang), -r * math.cos(q.x / R + ang), q.z + z)
        b.mesh([on(q, R + depth) for q in Q] + [on(q, R - 0.02) for q in Q], F + [(a, k + a, k + c, c) for a, c in e], [C.tomato] * len(F) + [C.plum] * len(e))
    for k in range(3): wrapped("BIG", 1.12, 16.28, TAU * k / 3, 2.75); wrapped("TANGLE", 0.95, 15.0, TAU * k / 3, 4.35)
    # walkway: planks on a steel ring, rail with a gap where the ladder arrives
    b.lathe([(R - 0.2, FL - 0.2), (RO - 0.02, FL - 0.2), (RO + 0.03, FL - 0.17), (RO + 0.03, FL - 0.03), (RO - 0.02, FL - 0.006), (R - 0.02, FL - 0.006)], color=[C.teal_dark, C.teal, C.teal, C.teal, C.wood_dark], seg=32)
    for i in range(32):
        a0, a1 = TAU * (i - 0.5) / 32 - math.pi / 2 + 0.004, TAU * (i + 0.5) / 32 - math.pi / 2 - 0.004; c = jit((C.wood_light, C.wood, C.wood_light)[i % 3], 0.1)
        v = [(r * math.cos(a), r * math.sin(a), FL) for r, a in ((R - 0.02, a0), (3.1, a0), (RO - 0.01, a0), (RO - 0.01, a1), (3.1, a1), (R - 0.02, a1))]; b.mesh(v, [(0, 1, 4, 5), (1, 2, 3, 4)], c, mat=WOOD)
    for k in range(8): a = TAU * (k + 0.5) / 8; u = (math.cos(a), math.sin(a), 0); slab(b, [(0, 0), (1.25, 0.55), (1.25, 0.68), (0, 0.68)], (2.05 * u[0], 2.05 * u[1], 13.12), u, (0, 0, 1), 0.09, C.teal)
    gap = math.degrees(0.5 / RO) + 0.2; ang = [math.radians(-90 + gap + (360 - 2 * gap) * i / 20) for i in range(21)]; RR = RO - 0.08
    for z, r in ((FL + 1.1, 0.05), (FL + 0.58, 0.032)): b.tube([(RR * math.cos(a), RR * math.sin(a), z) for a in (lerp(ang[0], ang[-1], i / 40) for i in range(41))], r, C.mustard, 6 if r > 0.04 else 4)
    for i, a in enumerate(ang): b.tube([(RR * math.cos(a), RR * math.sin(a), z) for z in (FL, FL + 0.15, FL + 1.1)], 0.045 if i % 20 == 0 else 0.032, C.mustard, 5)
    for i in range(20):
        p0, p1 = ((RR * math.cos(a), RR * math.sin(a)) for a in (ang[i], ang[i + 1])); l = math.dist(p0, p1); slab(b, [(0, 0), (l, 0), (l, 0.13), (0, 0.13)], (*p0, FL + 0.01), ((p1[0] - p0[0]) / l, (p1[1] - p0[1]) / l, 0), (0, 0, 1), 0.02, C.cream if i % 2 else C.tomato)
    # ladder with a safety cage
    y = -4.0; w = 0.27
    for s in (-1, 1):
        b.tube([(s * w, y, z) for z in (0, 0.2, 3, 6, 9, 12, FL, FL + 1.0)] + [(s * (w + 0.05), y + 0.06, FL + 1.14), (s * 0.47, y + 0.28, FL + 1.12)], 0.042, C.mustard, 6)
        for z in H: b.tube([(s * w, y + 0.02, z), (s * (w + 0.1), y + 0.4, z), (s * 0.55, 0.08 - leg(z), z)], 0.035, C.teal, 5)
        b.tube([(s * w, y + 0.02, 13.6), (s * w, -3.6, 13.85)], 0.035, C.teal, 5); b.box((0.2, 0.3, 0.12), (s * w, y, 0.06), C.concrete, bevel=0.02)
    for i in range(1, 47): b.tube([(-w, y, 0.3 * i), (w, y, 0.3 * i)], 0.028, C.cream if i % 5 else C.tomato, 4)
    rr = 0.46; arc = lambda z, k=1.0: [(rr * k * math.cos(a), y - 0.28 + rr * k * -math.sin(a) * 1.12, z) for a in (math.radians(-38 + 256 * i / 10) for i in range(11))]
    Z = [2.6 + 1.3 * i for i in range(10)]
    for i, z in enumerate(Z): A = arc(z, 1.18 if i == 0 else 1.0); b.tube([(w, y, z)] + A + [(-w, y, z)], 0.026, C.mustard, 4)
    for i in (1, 3, 5, 7, 9): b.tube([arc(z, 1.18 if z == Z[0] else 1.0)[i] for z in (Z[0], Z[1], Z[4], Z[7], Z[9])], 0.02, C.mustard, 4)
    # tea cosy: hem, stripes, gathers, bobble
    N = 48; f = lambda r, z, g=0.0: (lambda o: [((r + o + g * math.cos(12 * TAU * i / N)) * math.cos(TAU * i / N), (r + o + g * math.cos(12 * TAU * i / N)) * math.sin(TAU * i / N), z) for i in range(N)])
    hem = C.mustard; rows = [(f(R - 0.03, 17.58), 0.0, False, hem), (f(R + 0.12, 17.55), 0.06, True, hem), (f(R + 0.14, 17.75), 0.1, True, hem), (f(R + 0.14, 17.98), 0.07, True, C.tomato)]
    for r, z, g, c in ((2.72, 18.15, 0.03, C.tomato), (2.95, 18.45, 0.04, C.cream), (2.98, 18.8, 0.05, C.teal), (2.72, 19.15, 0.06, C.cream), (2.35, 19.5, 0.07, C.pink), (1.95, 19.88, 0.08, C.cream), (1.52, 20.25, 0.09, C.teal), (1.1, 20.6, 0.09, C.cream), (0.72, 20.95, 0.08, C.tomato), (0.46, 21.22, 0.06, C.mustard), (0.42, 21.4, 0.04, C.mustard)): rows.append((f(r, z, g), 0.0, False, c))
    knit(cz, rows, 0.05); pompom(cz, 0.78, (0, 0, 21.85), [C.tomato, C.coral, C.pink], 14, 10)
    def rust(p, n_, c):
        if c == C.cream and abs(math.hypot(p.x, p.y) - R) < 0.02 and p.z > 14.6: i = int((math.atan2(p.y, p.x) / TAU % 1) * n + 0.5) % n; return mix(c, C.dune, 0.5 * D[i] * clamp((p.z - 16.2) / 2.2))
        return c
    b.paint(rust); b.paint(weather(2.5, 0.3)); finish(m, (22, 2), 1.15)


if wanted("water_tower"): water_tower()


# ---- boom_shed -----------------------------------------------------------------------------------------------------
def boom_shed():
    m = Town("boom_shed", ao_dist=0.9); b = m.part("body"); W, F, B = 1.72, -0.55, 1.35; night = mix(C.navy, C.plum, 0.35)
    col = lambda i: C.wood_light if i in (3, 11) else C.wood if i == 7 else jit(night, 0.1)
    # floor on bricks
    for i in range(6): b.box((0.61, 2.15, 0.1), (-1.56 + i * 0.625, 0.4, 0.17), jit(C.wood, 0.1), bevel=0.02, mat=WOOD, cuts=1)
    for x in (-1.5, 0, 1.5):
        for y in (-0.45, 1.25): b.box((0.34, 0.3, 0.14), (x, y, 0.07), C.mesa, bevel=0.03)
    # plank walls: front below and beside the counter, sides, back
    def planks(x0, x1, n, z0, z1, y, rot=0, at=(0, 0, 0), k0=0):
        n0 = len(b.v); w = (x1 - x0) / n
        for i in range(n): b.box((w + 0.004, 0.06, z1 - z0 + (rnd.uniform(-0.02, 0.02) if z1 > 2 else 0)), (x0 + w * (i + 0.5), y + rnd.uniform(-0.012, 0.012), (z0 + z1) / 2), col(i + k0), (0, rnd.uniform(-0.6, 0.6), 0), 0.014, mat=WOOD, cuts=1)
        place(b, n0, at, (0, 0, rot))
    planks(-1.3, 1.3, 10, 0.21, 0.98, F); planks(-W, -1.3, 2, 0.21, 2.4, F, k0=3); planks(1.3, W, 2, 0.21, 2.4, F, k0=5)
    planks(-0.95, 0.95, 7, 0.21, 2.4, -W, 90, (0, 0.4, 0), 8); planks(-0.95, 0.95, 7, 0.21, 2.4, -W, -90, (0, 0.4, 0), 2); planks(-W, W, 12, 0.21, 2.4, -B, 180, (0, 0, 0), 1)
    grid(b, (-W, B - 0.05, 0.22), (2 * W, 0, 0), (0, 0, 2.2), 4, 3, C.plum, glow=0.1); b.box((2 * W + 0.02, B - F + 0.03, 0.14), (0, (B + F) / 2, 2.425), night, (-3.6, 0, 0), 0)
    for x in (-W, W):
        for y in (F - 0.02, B): b.box((0.13, 0.13, 2.16), (x, y, 1.31), C.mustard, bevel=0.025, cuts=1)
    # counter and the dark inside with a shelf of merchandise
    b.box((2.85, 0.55, 0.09), (0, F - 0.1, 1.03), C.wood_light, bevel=0.025, mat=WOOD, cuts=1); b.box((2.6, 0.05, 0.1), (0, F - 0.05, 0.93), C.mustard, bevel=0.015)
    b.box((2.9, 0.3, 0.06), (0, 0.5, 1.42), C.wood, bevel=0.01, mat=WOOD); rocket_cols = [(C.tomato, C.cream), (C.teal, C.cream), (C.mustard, C.tomato), (C.pink, C.plum), (C.mint, C.teal)]
    for i in range(9): rocket(b, (-1.2 + i * 0.3, 0.48, 1.45), 0.72 + 0.14 * (i % 3), 0.075 + 0.012 * (i % 2), rocket_cols[i % 5], (0, rnd.uniform(-5, 5), 0), False, 7, 4, (C.mustard, C.coral)[i % 2], False)
    b.lathe([(0.0, 0.0), (0.06, 0.02), (0.07, 0.1), (0.0, 0.16)], (0.1, 0.1, 2.08), C.bulb, seg=7, mat=NEON, glow=0.8); rod(b, (0.1, 0.1, 2.2), (0.1, 0.1, 2.38), 0.012, C.ink, 4)
    # boarded up, badly
    for (x0, z0, x1, z1, hw) in ((-1.42, 1.22, 1.42, 1.5, 0.1), (-1.42, 2.14, 1.44, 1.98, 0.09)):
        a = math.degrees(math.atan2(z1 - z0, x1 - x0)); l = math.hypot(x1 - x0, z1 - z0); n0 = len(b.v); b.box((l, 0.05, hw * 2), (0, 0, 0), C.wood_light, bevel=0.015, mat=WOOD, cuts=1)
        for s in (-1, 1):
            for q in (-0.05, 0.05): b.cyl(0.018, 0.02, (s * (l / 2 - 0.1), -0.02, q), C.iron, (90, 0, 0), seg=5, bevel=0)
        place(b, n0, ((x0 + x1) / 2, F - 0.075, (z0 + z1) / 2), (0, -a, 0))
    n0 = len(b.v); b.box((0.92, 0.04, 0.5), (0, 0, 0), C.cream, bevel=0.015, mat=WOOD); letters(b, "SOLD OUT", 0.1, 0, 0.07, -0.02, 0.02, C.tomato, width=0.74); letters(b, "OF SMALL ONES", 0.07, 0, -0.1, -0.02, 0.02, C.navy, width=0.76, res=0); place(b, n0, (0.62, F - 0.13, 1.5), (0, 6, 0))
    # awning on two poles
    awning(b, -1.9, 1.9, F - 0.02, 2.52, F - 1.0, 2.14, 10, [C.tomato, C.cream], 0.2, 0.05)
    for x in (-1.8, 1.8): b.tube([(x * 1.02, F - 0.96, z) for z in (0, 0.15, 1.1, 2.0, 2.16)], 0.045, C.mustard, 7); b.cyl(0.1, 0.05, (x * 1.02, F - 0.96, 0), C.iron, seg=7, bevel=0.015)
    # tin roof, tipped back
    n = 22; L = [[(lerp(-1.98, 1.98, i / n), y, z + (0.035 if i % 2 else 0)) for i in range(n + 1)] for y, z in ((F - 0.12, 2.58), (0.4, 2.50), (B + 0.2, 2.42))]
    loft(b, [l + [(x, y, z - 0.04) for x, y, z in l[::-1]] for l in L], lambda j, i: shade(C.teal, -0.12 * (i % 2)) if i < n else C.teal_dark, METAL, caps=(True, True)); b.box((3.98, 0.05, 0.12), (0, F - 0.13, 2.56), C.mustard, bevel=0.015)
    # the sign is an explosion
    rr = random.Random(4); P = []
    for i in range(36): a = TAU * i / 36 + 0.04; k = (1.0 + rr.uniform(-0.07, 0.1)) if i % 2 == 0 else 0.72; P.append((1.95 * k * math.cos(a), 0.80 * k * math.sin(a)))
    n0 = len(b.v); b.prism(P, 0.1, (0, 0.05, 0), C.tomato, bevel=0.02); b.prism([(x * 0.86, z * 0.83) for x, z in P], 0.1, (0, -0.02, 0), C.mustard, bevel=0.015); b.prism([(x * 0.70, z * 0.64) for x, z in P], 0.1, (0, -0.06, 0), C.cream, bevel=0.01)
    letters(b, "BOOM", 1, 0, 0, -0.11, 0.1, C.tomato, C.plum, width=1.9, res=2, squeeze=lambda x, t: -0.10 + 0.04 * math.cos(x * 2) + t * (0.44 + 0.09 * abs(x))); letters(b, "SHED", 0.27, 0, -0.44, -0.11, 0.08, C.navy, C.ink, width=1.05, res=2)
    for x in (-0.9, 0.9): b.box((0.08, 0.06, 1.1), (x, 0.14, -0.2), C.wood_dark, bevel=0.01, mat=WOOD)
    place(b, n0, (0, F - 0.28, 2.98), (-6, -2, 0))
    # crates with rockets
    def crate(at, s, rot, stock):
        n0 = len(b.v); w, d, h = s
        for yy in (-1, 1):
            for k in range(3): b.box((w - 0.13, 0.035, h / 3 - 0.02), (0, yy * d / 2, h / 3 * (k + 0.5)), jit(C.wood_light, 0.1), bevel=0.01, mat=WOOD)
        for xx in (-1, 1):
            for k in range(3): b.box((0.035, d - 0.04, h / 3 - 0.02), (xx * (w / 2 - 0.02), 0, h / 3 * (k + 0.5)), jit(C.wood, 0.1), bevel=0, mat=WOOD)
            for yy in (-1, 1): b.box((0.075, 0.06, h + 0.02), (xx * (w / 2 - 0.03), yy * (d / 2 + 0.005), h / 2), C.wood_dark, bevel=0.01, mat=WOOD)
        grid(b, (-w / 2 + 0.03, -d / 2 + 0.02, h * 0.72), (w - 0.06, 0, 0), (0, d - 0.04, 0), 3, 2, C.twine_light, ROPE)
        for q in stock: rocket(b, *q)
        place(b, n0, at, (0, 0, rot))
    R3 = rocket_cols; crate((-1.35, -1.12, 0), (0.78, 0.55, 0.46), 9, [((-0.22, 0.05, 0.1), 0.95, 0.065, R3[0], (4, -9, 0)), ((0.0, -0.05, 0.12), 1.05, 0.07, R3[1], (-3, 2, 40), True, 8, 5, C.coral), ((0.21, 0.04, 0.1), 0.88, 0.06, R3[2], (3, 10, 10), True, 8, 5, C.teal), ((0.08, 0.13, 0.2), 1.0, 0.055, R3[3], (-8, 4, 70))])
    crate((1.28, -1.2, 0), (0.62, 0.52, 0.4), -14, [((-0.12, 0.0, 0.1), 0.9, 0.065, R3[4], (4, -8, 0), True, 8, 5, C.tomato), ((0.12, 0.05, 0.1), 0.8, 0.06, R3[0], (-5, 9, 30), True, 8, 5, C.mustard)])
    rocket(b, (2.0, -0.2, 0.15), 2.1, 0.17, (C.tomato, C.cream), (-4, -7, 25), True, 10, 6, C.mustard)
    # sandbags and a fire bucket
    for x, y, z, r in ((-1.95, -0.35, 0, 84), (-1.97, 0.28, 0, 95), (-1.93, 0.9, 0, 88), (-1.96, -0.02, 0.185, 90), (-1.95, 0.6, 0.185, 86), (-1.94, 0.3, 0.37, 93), (1.98, 0.75, 0, 92), (1.95, 1.3, 0, 84), (1.96, 1.02, 0.185, 95)): sandbag(b, (x, y, z), r, 1.02)
    b.lathe([(0, 0.0), (0.11, 0.0), (0.15, 0.27), (0.165, 0.275), (0.165, 0.29), (0.14, 0.29), (0, 0.24)], (0.72, -1.15, 0), [C.tomato, C.tomato, C.tomato, C.cream, C.cream, C.sand], seg=10); b.tube([(0.57, -1.15, 0.27), (0.6, -1.22, 0.12), (0.72, -1.31, 0.06), (0.84, -1.22, 0.12), (0.87, -1.15, 0.27)], 0.012, C.chrome, 4, mat=METAL)
    n0 = len(b.v); b.box((0.7, 0.035, 0.42), (0, 0, 0), C.mustard, bevel=0.012, mat=WOOD); letters(b, "NO SMOKING", 0.066, 0, 0.06, -0.018, 0.016, C.ink, width=0.58, res=0); letters(b, "WE MEAN IT", 0.066, 0, -0.11, -0.018, 0.016, C.tomato, width=0.58, res=0); place(b, n0, (0.0, F - 0.06, 0.62), (0, -3, 0))
    b.paint(weather(0.9, 0.35)); finish(m, (24, 12), 1.2)


if wanted("boom_shed"): boom_shed()


# ---- bus_stop ------------------------------------------------------------------------------------------------------
def bus_stop():
    m = Town("bus_stop", ao_dist=0.8); b = m.part("body")
    b.box((3.0, 1.5, 0.1), (0, 0, 0.05), C.concrete, bevel=0.03, cuts=2)
    # posts lean forward under the roof like the arms of a V
    for x in (-0.86, 1.26):
        b.tube([(x, 0.52, 0.1), (x, 0.53, 0.5), (x, 0.55, 1.4), (x, 0.57, 2.28)], [0.07, 0.065, 0.06, 0.055], C.teal, 7); b.tube([(x, 0.46, 0.1), (x, 0.2, 0.9), (x, -0.22, 1.9), (x, -0.42, 2.38)], [0.07, 0.06, 0.055, 0.05], C.teal, 7); b.cyl(0.14, 0.06, (x, 0.5, 0.1), C.teal_dark, seg=8, bevel=0.02)
    # roof: a wing with stripes along the front edge
    prof = [(-0.78, 2.44), (0.0, 2.34), (0.74, 2.22), (0.78, 2.27), (0.72, 2.31), (0.0, 2.46), (-0.74, 2.62), (-0.84, 2.57)]
    L = [[(x, y, z) for y, z in prof] for x in (lerp(-1.08, 1.5, i / 9) for i in range(10))]; loft(b, L, lambda j, i: C.cream if i in (0, 1, 2) else (C.tomato, C.cream)[j % 2] if i in (6, 7) else C.mustard); b.mesh(L[0], [tuple(range(8))[::-1]], C.mustard); b.mesh(L[-1], [tuple(range(8))], C.mustard)
    # back: planks below, a frame with a view above
    for i in range(3): b.box((2.0, 0.05, 0.27), (0.2, 0.57, 0.36 + i * 0.285), (C.mint, C.cream, C.mint)[i], (0, (0.5, -0.4, 0.3)[i], 0), 0.018, mat=WOOD, cuts=1)
    b.box((2.02, 0.06, 0.07), (0.2, 0.57, 1.12), C.teal, bevel=0.015); b.box((2.02, 0.06, 0.09), (0.2, 0.585, 2.1), C.teal, bevel=0.015)
    b.box((0.06, 0.05, 0.93), (-0.3, 0.575, 1.6), C.teal, bevel=0.012)
    # bench
    for i in range(3): b.box((1.6, 0.12, 0.055), (0.12, 0.36 - i * 0.14, 0.52 + 0.006 * i), jit(C.wood_light, 0.06), (0, (0.4, -0.3, 0.2)[i], 0), 0.016, mat=WOOD, cuts=1)
    for x in (-0.5, 0.74): b.tube([(x, 0.4, 0.5), (x, 0.06, 0.5), (x, 0.0, 0.42), (x, 0.1, 0.25), (x, 0.04, 0.1)], 0.028, C.iron, 5, mat=METAL); rod(b, (x, 0.38, 0.5), (x, 0.4, 0.1), 0.028, C.iron, 5)
    # a suitcase somebody left, tied with twine
    n0 = len(b.v); b.box((0.46, 0.17, 0.32), (0, 0, 0.16), C.coral, bevel=0.035); b.box((0.47, 0.18, 0.03), (0, 0, 0.2), C.plum, bevel=0.005); b.tube(soft([(-0.08, 0, 0.31), (-0.07, 0, 0.37), (0.07, 0, 0.37), (0.08, 0, 0.31)], 0.02), 0.014, C.plum, 5)
    for x in (-0.13, 0.13): b.tube(soft([(x, -0.095, 0.0), (x, 0.095, 0.0), (x, 0.095, 0.33), (x, -0.095, 0.33)], 0.03, True), 0.014, C.twine, 4, True, ROPE)
    place(b, n0, (-0.36, 0.2, 0.555), (0, 0, -9))
    # timetable on the right, BUS flag on top
    n0 = len(b.v); b.box((0.72, 0.05, 0.98), (0, 0, 0), C.teal_dark, bevel=0.02); b.box((0.64, 0.02, 0.9), (0, -0.026, 0), C.cream, bevel=0.005); b.box((0.64, 0.015, 0.2), (0, -0.034, 0.35), C.tomato, bevel=0)
    letters(b, "BUSES", 0.105, 0, 0.3, -0.04, 0.014, C.cream, res=0)
    for i, (d, t) in enumerate((("MON", "NO"), ("TUE", "NO"), ("WED", "MAYBE"), ("THU", "NO"))): z = 0.115 - i * 0.145; letters(b, d, 0.072, -0.19, z, -0.035, 0.012, C.navy, res=0); letters(b, t, 0.068, 0.125, z, -0.035, 0.012, C.tomato if t == "MAYBE" else C.teal, res=0); b.box((0.58, 0.006, 0.01), (0, -0.037, z - 0.037), C.dune, bevel=0)
    place(b, n0, (0.62, 0.5, 1.6), (0, 0, 0))
    b.tube([(-1.4, -0.52, z) for z in (0.1, 0.3, 1.2, 2.0, 2.5)], 0.038, C.cream, 6); b.cyl(0.1, 0.05, (-1.4, -0.52, 0.1), C.teal_dark, seg=8); n0 = len(b.v); b.cyl(0.285, 0.06, (0, 0.03, 0), C.mustard, (90, 0, 0), seg=16, bevel=0.015); b.cyl(0.23, 0.09, (0, 0.045, 0), C.navy, (90, 0, 0), seg=16, bevel=0.01)
    for back in (False, True): letters(b, "BUS", 0.145, 0, -0.075, 0.045 if back else -0.045, 0.025, C.cream, back=back)
    place(b, n0, (-1.42, -0.52, 2.27), (0, 0, -6))
    b.paint(weather(0.7, 0.35)); finish(m, (24, 12), 1.15)


if wanted("bus_stop"): bus_stop()
