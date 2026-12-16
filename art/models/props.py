"""
Props of Big Tangle: vehicles, street furniture, fairground things, desert, sky.

    blender -b --factory-startup --python art/models/props.py -- cactus_a
    BT_VIEWS="200,15;90,10"   extra preview angles (turn,tilt[,zoom]), saved as <name>_v1.png, <name>_v2.png ...
    BT_HIDE=cozy               leaves these parts out of the extra previews

Every vehicle drives towards +X, so its right-hand side (the one with the doors) faces -Y.
"""
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *

MODELS = []
TAU = 2 * math.pi
GLASSY = rgb("#3E6F7E")


def model(fn):
    """Decorator: the function's name is the model's name."""
    MODELS.append(fn); return fn


def done(m, view=(28, 18), zoom=1.0):
    m.save(view, zoom)
    if os.environ.get("BT_TRIS"): print("[tris]", m.name, {n: sum(len(f) - 2 for f in p.f) for n, p in m.parts.items()})
    for k, s in enumerate(filter(None, os.environ.get("BT_VIEWS", "").split(";"))):
        for o in [o for o in bpy.data.objects if o.name.split(".")[0] in ("floor", "sun", "cam")]: bpy.data.objects.remove(o)
        a = [float(x) for x in s.split(",")]; name = m.name; m.name = f"{name}_v{k + 1}"
        hide = os.environ.get("BT_HIDE", "").split(",")
        for n in m.parts: bpy.data.objects[n].hide_render = n in hide
        m._shot([bpy.data.objects[n] for n in m.parts if n not in hide], a[:2], a[2] if len(a) > 2 else zoom); m.name = name


def fix_fbx_nesting():
    """Blender's FBX exporter misplaces the grandchildren of an object when bake_space_transform is on (a child of a child lands in the
    wrong spot and turned). In the converted space a child's local matrix is simply G * local * G^-1, at any depth."""
    from io_scene_fbx.fbx_utils import ObjectWrapper as W
    if hasattr(W, "_bt_orig"): return
    W._bt_orig = W.fbx_object_matrix
    def matrix(self, data, rest=False, local_space=False, global_space=False):
        p = self.parent
        if not local_space and not global_space and self._tag == "OB" and p and p._tag == "OB" and self.has_valid_parent(data.objects) and self.use_bake_space_transform(data) and p.use_bake_space_transform(data):
            return data.settings.global_matrix @ (self.matrix_rest_local if rest else self.matrix_local) @ data.settings.global_matrix_inv
        return self._bt_orig(data, rest, local_space, global_space)
    W.fbx_object_matrix = matrix


fix_fbx_nesting()


class Model(Model):
    """The kit's Model, plus two repairs to the baked shadows.
    1. Corners that sit INSIDE another solid (a post in its base, a rail in a post) bake pitch black and that black would bleed over
       the whole visible face. They take the shade of the visible corners instead.
    2. The "cozy" part is hidden until the player earns it, so it must not leave its shadow on the thing underneath."""
    def _objects(self):
        if "cozy" not in self.parts: return self._bake()
        full = self.parts; self.parts = {k: p for k, p in full.items() if k != "cozy"}; obs = self._bake(); shades = {}
        for n, ob in obs.items(): shades[n] = [c.color_srgb[3] for c in ob.data.color_attributes["Col"].data]
        for ob in obs.values(): bpy.data.objects.remove(ob)
        self.parts = full; obs = self._bake()
        for n, a in shades.items():
            col = obs[n].data.color_attributes["Col"].data
            for k, x in enumerate(a): c = col[k].color_srgb; col[k].color_srgb = (c[0], c[1], c[2], x)
        return obs

    def _bake(self):
        obs = super()._objects(); allv, allf = [], []
        for p in self.parts.values(): o = len(allv); allv += p.v; allf += [[o + k for k in f] for f in p.f]
        tree = BVHTree.FromPolygons(allv, allf, epsilon=0.0); dirs = [Vector(d).normalized() for d in ((1, 0.2, 0.1), (-1, 0.1, 0.3), (0.1, 1, 0.2), (0.2, -1, 0.1), (0.1, 0.2, 1), (0.3, 0.1, -1), (1, 1, 1), (-1, -1, 1), (1, -1, -1), (-1, 1, -1))]
        for p in self.parts.values():
            me = obs[p.name].data; col = me.color_attributes["Col"].data
            for poly in me.polygons:
                a = {li: col[li].color_srgb[3] for li in poly.loop_indices}; bad = []
                for li, x in a.items():
                    if x > 0.62 or p.fx[poly.index][1] == NEON: continue
                    v = p.v[me.loops[li].vertex_index]; n = poly.normal; org = v + n * 0.004 + (poly.center + p.pivot - v) * 0.01; hits = 0
                    for d in dirs:
                        d = d if d.dot(n) > 0 else -d; h = tree.ray_cast(org, d, 50.0)
                        if h[0] is not None and h[1].dot(d) > 0: hits += 1
                    if hits >= 5: bad.append(li)
                if bad:
                    ok = [x for li, x in a.items() if li not in bad]; fill = min(0.92, sum(ok) / len(ok)) if ok else 0.80
                    for li in bad: c = col[li].color_srgb; col[li].color_srgb = (c[0], c[1], c[2], fill)
        return obs


# ---- painters ---------------------------------------------------------------------------------------
def weather(h=0.6, amt=0.35, tint=0.05, dust=C.dirt, scale=1.7):
    """Dust creeping up from the ground plus a slow uneven tint, so no face is one dead flat colour."""
    def fn(p, n, c):
        k = max(0.0, 1 - p.z / h); c = mix(c, dust, amt * k * k)
        t = noise.noise(p * scale) * tint
        return shade(c, t) if abs(t) > 1e-4 else c
    return fn


def lit(amt=0.10):
    """Tops a touch lighter, undersides a touch darker and cooler."""
    return lambda p, n, c: shade(c, n.z * amt * (0.8 if n.z > 0 else 1.3))


def fade(z0, z1, low, high, only=None):
    """Vertical gradient that is mixed over the colour: low/high = (rgb, amount)."""
    def fn(p, n, c):
        if only and c not in only: return c
        t = min(max((p.z - z0) / (z1 - z0), 0), 1)
        return mix(mix(c, low[0], low[1] * (1 - t)), high[0], high[1] * t)
    return fn


# ---- shapes -----------------------------------------------------------------------------------------
def rrect(hx, hy, r=0.1, n=3, cx=0.0, cy=0.0, bx=(), by=()):
    """Rounded rectangle as a loop, counter-clockwise from the bottom left. bx, by = extra points on the long sides (absolute)."""
    r = min(r, hx * 0.999, hy * 0.999); P = []
    def corner(x, y, a):
        for k in range(n + 1):
            t = math.radians(a + 90 * k / n); P.append((x + r * math.cos(t), y + r * math.sin(t)))
    for x in bx: P.append((x, cy - hy))
    corner(cx + hx - r, cy - hy + r, -90)
    for y in by: P.append((cx + hx, y))
    corner(cx + hx - r, cy + hy - r, 0)
    for x in reversed(bx): P.append((x, cy + hy))
    corner(cx - hx + r, cy + hy - r, 90)
    for y in reversed(by): P.append((cx - hx, y))
    corner(cx - hx + r, cy - hy + r, 180)
    return P


def volume(V, F):
    c = sum(V, Vector()) / len(V); s = 0.0
    for f in F:
        a = V[f[0]] - c
        for k in range(1, len(f) - 1): s += a.dot((V[f[k]] - c).cross(V[f[k + 1]] - c))
    return s


def loft(p, rings, color, caps=(True, True), mat=PAINT, glow=0.0, cap_color=None, closed=False):
    """Skin over a list of loops with the same number of points. color may be fn(ring, side) -> rgb, (rgb, mat, glow) or None for a hole.
    The outside is found by itself."""
    R = [[Vector(q) for q in r] for r in rings]; m, n = len(R), len(R[0]); V = [q for r in R for q in r]
    F, uv, col = [], [], []
    along = [0.0]
    for i in range(1, m): along.append(along[-1] + sum((R[i][k] - R[i - 1][k]).length for k in range(0, n, max(1, n // 4))) / len(range(0, n, max(1, n // 4))))
    round_ = []
    for r in R:
        u = [0.0]
        for k in range(n): u.append(u[-1] + (r[(k + 1) % n] - r[k]).length)
        round_.append(u)
    for i in range(m if closed else m - 1):
        i2 = (i + 1) % m
        for j in range(n):
            c = color(i, j) if callable(color) else color
            if c is None: continue
            j2 = (j + 1) % n
            F.append((i * n + j, i * n + j2, i2 * n + j2, i2 * n + j)); col.append(c)
            a1 = along[i2] if i2 else along[i] + 0.1
            uv.append([(round_[i][j], along[i]), (round_[i][j + 1], along[i]), (round_[i2][j + 1], a1), (round_[i2][j], a1)])
    if volume(V, F) < 0: F = [f[::-1] for f in F]; uv = [u[::-1] for u in uv]; rev = True
    else: rev = False
    base = len(p.f)
    p.mesh(V, F, [c[0] if isinstance(c[0], tuple) else c for c in col], mat=mat, glow=glow, uv=uv)
    for k, c in enumerate(col):
        if isinstance(c[0], tuple): p.fx[base + k] = (c[2], c[1])
    if not closed:
        for end, r in ((0, R[0]), (1, R[-1])):
            if not caps[end]: continue
            c = cap_color or (color(0 if end == 0 else m - 2, 0) if callable(color) else color)
            if isinstance(c[0], tuple): c = c[0]
            idx = tuple(range(n)) if (end == 1) != rev else tuple(range(n - 1, -1, -1))
            p.mesh(r, [idx], c, mat=mat, glow=glow)
    return p


def curve(pts, radii, steps=4):
    """Catmull-Rom through points; returns dense points and radii."""
    P = [Vector(q) for q in pts]; R = list(radii) if isinstance(radii, (list, tuple)) else [radii] * len(P); Q, S, n = [], [], len(P)
    for i in range(n - 1):
        p0, p1, p2, p3 = (P[min(max(k, 0), n - 1)] for k in (i - 1, i, i + 1, i + 2))
        for s in range(steps):
            t = s / steps
            Q.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)); S.append(R[i] * (1 - t) + R[i + 1] * t)
    return Q + [P[-1]], S + [R[-1]]


def frames(Q, ref=(0, -1, 0.01)):
    n = len(Q); T = [(Q[min(i + 1, n - 1)] - Q[max(i - 1, 0)]).normalized() for i in range(n)]; out = []
    N = Vector(ref); N = (N - T[0] * N.dot(T[0])).normalized()
    for t in T:
        N = (N - t * N.dot(t)).normalized(); out.append((N.copy(), t.cross(N), t))
    return out


def limb(p, Q, R, color, ridge=None, sides=10, depth=0.0, dome0=False, dome1=True, mat=PAINT, caps=None, squash=1.0):
    """Fat tube along dense points. depth > 0 makes ribs: every second vertex sits lower and gets `color`, the ridges get `ridge`."""
    fr = frames(Q); rings = []; n = sides * 2 if depth else sides
    def ring(c, r, N, B):
        out = []
        for k in range(n):
            a = TAU * k / n; rr = r * (1 - depth if depth and k % 2 else 1); out.append(c + N * math.cos(a) * rr * squash + B * math.sin(a) * rr)
        return out
    if dome0:
        N, B, T = fr[0]
        for k in (3, 2, 1): a = math.pi / 2 * k / 3.4; rings.append(ring(Q[0] - T * R[0] * math.sin(a), R[0] * math.cos(a), N, B))
    for c, r, (N, B, T) in zip(Q, R, fr): rings.append(ring(c, r, N, B))
    if dome1:
        N, B, T = fr[-1]
        for k in (1, 2, 3): a = math.pi / 2 * k / 3.4; rings.append(ring(Q[-1] + T * R[-1] * math.sin(a), R[-1] * math.cos(a), N, B))
    start = len(p.v); loft(p, rings, color, caps or (True, True), mat)
    if ridge: RIBS.setdefault(id(p), []).append((start, start + len(rings) * n, n, ridge, color))
    return p


RIBS = {}


def rib_paint(p):
    """Gives the ridges drawn by limb(ridge=...) their lighter colour. Call once, before other painters."""
    if id(p) not in RIBS: return
    tab = {}
    for a, b, n, ridge, color in RIBS[id(p)]:
        for k in range(a, b): q = p.v[k]; tab[(round(q.x, 4), round(q.y, 4), round(q.z, 4))] = ridge if (k - a) % 2 == 0 else color
    p.paint(lambda q, n, c: tab.get((round(q.x, 4), round(q.y, 4), round(q.z, 4)), c))


def band(p, c, T, r, h, color, thick=0.045, sides=16, rib=0.10, squash=1.0, mat=KNIT):
    """A ribbed knitted cuff or hem round the axis T, starting at c."""
    N, B, T = frames([Vector(c), Vector(c) + Vector(T)])[0]; n = sides * 2; rings = []
    for rr, z in ((r - 0.02, 0.0), (r + thick * 0.85, 0.0), (r + thick, h * 0.5), (r + thick * 0.85, h), (r - 0.02, h)):
        ring = []
        for k in range(n):
            a = TAU * k / n; q = rr if rr < r or k % 2 == 0 else rr - thick * rib * 4; ring.append(Vector(c) + T * z + (N * math.cos(a) * squash + B * math.sin(a)) * q)
        rings.append(ring)
    return loft(p, rings, color, (False, False), mat)


def sleeve(p, Q, R, stripes, hem, out=0.03, sides=16, hem_h=0.14, per=1, ends=(True, True), squash=1.0):
    """Knitted tube round dense points Q with radii R. stripes change every `per` rings; both ends get a ribbed cuff."""
    fr = frames(Q); n = sides
    rings = [[c + (N * math.cos(TAU * k / n) * squash + B * math.sin(TAU * k / n)) * (r + out) for k in range(n)] for c, r, (N, B, T) in zip(Q, R, fr)]
    loft(p, rings, lambda i, j: stripes[(i // per) % len(stripes)], (False, False), KNIT)
    if ends[0]: band(p, Q[0] - fr[0][2] * hem_h * 0.5, fr[0][2], R[0] + out + 0.015, hem_h, hem, sides=n // 2 + 4, squash=squash)
    if ends[1]: band(p, Q[-1] - fr[-1][2] * hem_h * 0.5, fr[-1][2], R[-1] + out + 0.015, hem_h, hem, sides=n // 2 + 4, squash=squash)
    return p


def split(Q, R, k):
    """k points between each pair, so knitted stripes get narrower than the limb's own rings."""
    q, r = [], []
    for i in range(len(Q) - 1):
        for s in range(k): t = s / k; q.append(Q[i].lerp(Q[i + 1], t)); r.append(R[i] * (1 - t) + R[i + 1] * t)
    return q + [Q[-1]], r + [R[-1]]


def rr2(w, h, r=0.05, n=3, x=0, z=0):
    return rrect(w / 2, h / 2, r, n, x, z)


def inset(o, d):
    n = len(o); out = []
    for i in range(n):
        a, b, c = Vector((*o[i - 1], 0)), Vector((*o[i], 0)), Vector((*o[(i + 1) % n], 0))
        e, f = (b - a).normalized(), (c - b).normalized(); ne, nf = Vector((-e.y, e.x, 0)), Vector((-f.y, f.x, 0)); m = ne + nf
        m = m / max(m.length_squared, 0.4) * 2; out.append((b.x + m.x * d, b.y + m.y * d))
    return out


def window(p, outline, at, rot=(0, 0, 0), fw=0.05, fd=0.05, frame=C.cream, glass=GLASSY, mat=PAINT, shine=True, gmat=GLASS, glow=0.0):
    """A raised frame with a recessed pane, sitting on a surface that faces -Y. outline = [(x, z)] counter-clockwise."""
    o = outline; i = inset(o, fw); n = len(o); c = inset(o, fw * 0.25)
    V = [(x, 0.02, z) for x, z in o] + [(x, -fd * 0.7, z) for x, z in o] + [(x, -fd, z) for x, z in c] + [(x, -fd, z) for x, z in i] + [(x, -0.008, z) for x, z in i]
    F = [(a * n + k, a * n + (k + 1) % n, (a + 1) * n + (k + 1) % n, (a + 1) * n + k) for a in range(4) for k in range(n)]
    p.mesh(V, F, frame, at, rot, mat=mat)
    p.mesh([(x, -0.01, z) for x, z in i], [tuple(range(n))], glass, at, rot, mat=gmat, glow=glow)
    if shine:
        xs = [q[0] for q in i]; zs = [q[1] for q in i]; w = max(xs) - min(xs); h = max(zs) - min(zs); x0 = min(xs) + w * 0.18; s = min(w * 0.22, h * 0.4); z0, z1 = min(zs) + h * 0.16, max(zs) - h * 0.16; k = min((z1 - z0) * 0.35, w * 0.3)
        p.mesh([(x0, -0.016, z0), (x0 + s, -0.016, z0), (x0 + s + k, -0.016, z1), (x0 + k, -0.016, z1)], [(0, 1, 2, 3)], mix(glass, C.sky, 0.55), at, rot, mat=gmat)
    return p


CAPS = {"Bungee-Regular.ttf": 0.282, "BungeeInline-Regular.ttf": 0.282, "BungeeShade-Regular.ttf": 0.286, "Pacifico-Regular.ttf": 0.453, "Overpass[wght].ttf": 0.458}  # height of an H at font size 1, measured in Blender


def label(p, s, size, at, color, depth=0.05, rot=(0, 0, 0), font="Bungee-Regular.ttf", res=1, align="CENTER", spacing=1.0, mat=PAINT, glow=0.0, width=None, shear=0.0):
    """Raised lettering standing on a surface: `at` is the middle of the baseline ON the surface, whatever way it is turned.
    Like Part.text but lighter: coarser curves and no hidden backs. width squeezes the line into that many metres."""
    cu = bpy.data.curves.new("t", "FONT"); cu.body = s; cu.font = bpy.data.fonts.load(os.path.join(FONTS, font), check_existing=True); cu.size = size / CAPS[font]; cu.extrude = depth / 2; cu.align_x = align
    cu.space_character = spacing; cu.resolution_u = res; cu.shear = shear; ob = bpy.data.objects.new("t", cu); bpy.context.collection.objects.link(ob); me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bm.normal_update(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.9], context="FACES")
    bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); k = 1.0
    if width: xs = [v.co.x for v in bm.verts]; k = min(1.0, width / (max(xs) - min(xs)))
    for v in bm.verts: v.co = Vector((v.co.x * k, -v.co.z, v.co.y))
    n = _rot3(rot) @ Vector((0, -1, 0)); return p._bm(bm, color, Vector(at) + n * (depth / 2 - min(0.012, depth * 0.3)), rot, 1, mat, glow)


def _rot3(rot): return Euler([math.radians(a) for a in rot], "XYZ").to_matrix()


def off(at, rot, d):
    """Point `at` moved by d = (right, out, up) in the frame of a surface that faces -Y before it is turned."""
    return Vector(at) + _rot3(rot) @ Vector((d[0], -d[1], d[2]))


def board(p, w, h, at, color, frame=None, rot=(0, 0, 0), d=0.08, fw=0.07, r=0.06, mat=PAINT, glow=0.0):
    """Sign board with rounded corners, `at` = centre of its FRONT face. The frame stands proud of the face."""
    n = _rot3(rot) @ Vector((0, -1, 0)); c = Vector(at) - n * (d / 2)
    p.prism(rr2(w, h, r), d, c, color, rot, 0.012, mat, glow)
    if frame:
        o = rr2(w + fw * 0.8, h + fw * 0.8, r + fw * 0.4); i = inset(o, fw); k = len(o)
        V = [(x, 0.02, z) for x, z in o] + [(x, -0.035, z) for x, z in o] + [(x, -0.035, z) for x, z in i] + [(x, 0.02, z) for x, z in i]
        p.mesh(V, [(a * k + q, a * k + (q + 1) % k, (a + 1) * k + (q + 1) % k, (a + 1) * k + q) for a in range(3) for q in range(k)], frame, at, rot, mat=mat)
        b = [(x, d + 0.005, z) for x, z in o] + [(x, -0.001, z) for x, z in o]
        p.mesh(b, [(q, (q + 1) % k, k + (q + 1) % k, k + q) for q in range(k)] + [tuple(range(k - 1, -1, -1))], [frame] * k + [C.wood_dark], at, rot, mat=mat)
    return p


def wheel(p, at, r, w, side=-1, hub=C.cream, cap=C.chrome, wall=C.cream, tire=C.rubber, seg=16, bolts=5):
    """A fat tyre with a white wall. `at` = centre of the wheel, the hub cap looks to side * Y."""
    prof = [(r * 0.45, 0), (r * 0.90, 0), (r, w * 0.22), (r, w * 0.78), (r * 0.91, w), (r * 0.80, w * 1.03), (r * 0.62, w * 1.0), (r * 0.58, w * 0.84), (r * 0.31, w * 0.82), (r * 0.27, w * 1.04), (0, w * 1.15)]
    cols = [tire, tire, tire, tire, tire, wall, wall, hub, cap, cap]
    rot = (90, 0, 0) if side < 0 else (-90, 0, 0); c = Vector(at) - Vector((0, side * w / 2, 0)); base = p.mark()
    p.lathe(prof, c, cols, rot, seg)
    for k in range(base + seg * 8, len(p.f)): p.fx[k] = (0, METAL)
    for k in range(bolts):
        a = TAU * k / bolts; p.box((r * 0.11, 0.03, r * 0.11), Vector(at) + Vector((math.cos(a) * r * 0.46, side * w * 0.34, math.sin(a) * r * 0.46)), shade(hub, -0.45), (0, -math.degrees(a), 0), 0)
    return p


def fender(p, c, side, ri, ro, w, a0, a1, color, n=10, tail=0.0, y_in=0.0, edge=None):
    """Fat wheel arch swept round the wheel centre c from angle a0 to a1 (0 = +X, 90 = up). tail > 0 stretches the end at a1 like a teardrop."""
    rings = []
    for k in range(n + 1):
        t = k / n; a = math.radians(a0 + (a1 - a0) * t); s = t ** 2 * tail; d = (ro - ri); taper = 1 - 0.25 * max(0, t - 0.7) / 0.3
        ring = []
        for rr, y in ((ri, -y_in), (ri, w * 0.93), (ri + d * 0.18, w), (ri + d * 0.45, w * 0.98), (ri + d * 0.78, w * 0.84), (ri + d * 0.96, w * 0.55), (ro, 0.1 * w), (ro, -y_in)):
            q = rr + (s if rr > ri + d * 0.3 else 0); ring.append((c[0] + math.cos(a) * (q + (s * 0.4 if rr <= ri + d * 0.3 else 0)), c[1] + side * y * (taper if y > 0 else 1), c[2] + math.sin(a) * q))
        rings.append(ring)
    return loft(p, rings, (lambda i, j: edge if edge and j in (1,) else color))


def awning(p, x0, x1, back, front, n, c1, c2, drop=0.22, sag=0.05, th=0.025):
    """Striped cloth from back = (y, z) to front = (y, z) with a scalloped valance."""
    w = (x1 - x0) / n; steps = 3
    for k in range(n):
        c = c1 if k % 2 == 0 else c2; a, b = x0 + k * w, x0 + (k + 1) * w; rings = []
        for s in range(steps + 1):
            t = s / steps; y = back[0] + (front[0] - back[0]) * t; z = back[1] + (front[1] - back[1]) * t - math.sin(t * math.pi) * sag
            rings.append([(a, y, z - th), (b, y, z - th), (b, y, z), (a, y, z)])
        loft(p, rings, c)
        o = [(a, 0.01)] + [(a + w * (0.5 - 0.5 * math.cos(math.pi * q / 6)), -drop * (0.45 + 0.55 * math.sin(math.pi * q / 6))) for q in range(7)] + [(b, 0.01)]
        p.prism([(x, z + front[1]) for x, z in o], th, (0, front[0] - th * 0.3, 0), shade(c, -0.06), bevel=0)
    return p


def beam(p, a, b, w, color, h=None, bevel=0.012, mat=WOOD, taper=1.0, up=(0, 0, 1)):
    """Square timber or girder between two points. w across, h along `up`."""
    a, b = Vector(a), Vector(b); T = (b - a); L = T.length; T.normalize(); U = Vector(up); U = U if abs(U.dot(T)) < 0.95 else Vector((0, 1, 0)); S = T.cross(U).normalized(); U = S.cross(T)
    h = (h or w) / 2; w = w / 2; e = min(bevel, w * 0.6, h * 0.6); rings = []
    o = [(-w + e, -h), (w - e, -h), (w, -h + e), (w, h - e), (w - e, h), (-w + e, h), (-w, h - e), (-w, -h + e)] if e > 0 else [(-w, -h), (w, -h), (w, h), (-w, h)]
    for t, k in ((0, 1), (L, taper)): rings.append([a + T * t + S * x * k + U * y * k for x, y in o])
    return loft(p, rings, color, mat=mat)


def droop(a, b, sag, n=8):
    a, b = Vector(a), Vector(b); return [a.lerp(b, k / n) - Vector((0, 0, math.sin(math.pi * k / n) * sag)) for k in range(n + 1)]


def lights(p, a, b, sag, n, r=0.045, colors=(C.bulb,), wire=C.ink, wr=0.012, every=1):
    """String lights: a drooping wire with glowing bulbs hanging from it."""
    P = droop(a, b, sag, max(6, n)); p.tube(P, wr, wire, 4)
    for k in range(n):
        t = (k + 0.5) / n; q = Vector(a).lerp(Vector(b), t) - Vector((0, 0, math.sin(math.pi * t) * sag)); c = colors[k % len(colors)]
        p.lathe([(r * 0.62, -r * 0.8), (0, r * 0.35)], q, wire, seg=4); p.ball(r, q - Vector((0, 0, r * 1.4)), c, 6, 3, scale=(1, 1, 1.25), mat=NEON, glow=1.0)
    return p


def blob(p, c, r, color, seg=12, rings=7, scale=(1, 1, 1), bump=0.0, freq=1.0, seed=0.0, mat=PAINT, floor=None, rot=0.0):
    """Lumpy ball. floor flattens everything below that height."""
    V, F = [], []; c = Vector(c)
    for i in range(rings + 1):
        a = -math.pi / 2 + math.pi * i / rings
        for k in range(seg):
            if i in (0, rings) and k: continue
            b = TAU * k / seg + rot; d = Vector((math.cos(a) * math.cos(b), math.cos(a) * math.sin(b), math.sin(a))); rr = r * (1 + bump * noise.noise(d * freq * 1.7 + Vector((seed, seed * 1.3, 4)))); q = Vector((d.x * rr * scale[0], d.y * rr * scale[1], d.z * rr * scale[2])) + c
            if floor is not None and q.z < floor: q.z = floor + (q.z - floor) * 0.06
            V.append(q)
    def ix(i, k): return 0 if i == 0 else (1 + (rings - 1) * seg if i == rings else 1 + (i - 1) * seg + k % seg)
    for i in range(rings):
        for k in range(seg):
            f = [ix(i, k), ix(i, k + 1), ix(i + 1, k + 1), ix(i + 1, k)]; g = []
            for q in f:
                if q not in g: g.append(q)
            F.append(tuple(g))
    return p.mesh(V, F, color, mat=mat)


def coil(p, at, R, r, color, turns=3, seg=14, mat=ROPE, rot=(0, 0, 0)):
    """A coil of hose or rope lying flat."""
    prof = [(R - r, r * 0.5)]
    for k in range(turns): z = k * r * 1.7; prof += [(R + r * 0.55, z + r * 0.1), (R + r, z + r * 0.85)]
    z = turns * r * 1.7; prof += [(R + r * 0.5, z + r * 0.1), (R - r * 0.4, z + r * 0.2), (R - r, z - r * 0.4), (R - r, r * 0.5)]
    return p.lathe(prof, at, color, rot, seg, mat)


def basket(p, at, r, h, color, rim=C.wood_dark, seg=10, fill=None, handle=False):
    p.lathe([(r * 0.78, 0), (r * 0.9, h * 0.35), (r, h), (r * 1.08, h * 1.02), (r * 1.04, h * 1.14), (r * 0.88, h * 1.1), (0, h * 0.78)], at, [color, shade(color, 0.12), rim, rim, rim, shade(color, -0.4)], (0, 0, 0), seg, ROPE)
    if fill:
        rnd = random.Random(len(p.f))
        for k, c in enumerate(fill):
            a = TAU * k / max(1, len(fill) - 1); q = 0 if k == len(fill) - 1 else r * 0.5
            p.ball(r * 0.45, Vector(at) + Vector((math.cos(a) * q, math.sin(a) * q, h * (1.0 if q else 1.25))), c, 7, 4, mat=WOOL, rot=(rnd.random() * 90, 0, 0))
    if handle: p.tube([Vector(at) + Vector((math.cos(a) * r, 0, h + math.sin(a) * r * 1.1)) for a in [math.pi * k / 8 for k in range(9)]], r * 0.07, rim, 5)
    return p


def blade(p, base, tip, w, color, droop_=0.0, side=None, th=0.3):
    """Leaf: a thin three-sided spike from base to tip that bends down by droop_."""
    a, b = Vector(base), Vector(tip); T = (b - a).normalized(); S = Vector(side) if side else T.cross(Vector((0, 0, 1))); S = S.normalized() if S.length > 1e-3 else Vector((1, 0, 0)); U = S.cross(T)
    m = a.lerp(b, 0.5) + Vector((0, 0, droop_ * 0.6)); b = b - Vector((0, 0, droop_ * 0.4)); V = []
    for c, k in ((a, 0.55), (m, 1.0)): V += [c - S * w * k, c + S * w * k, c + U * w * k * 2 * th]
    V.append(b)
    return p.mesh(V, [(3, 4, 1, 0), (4, 5, 2, 1), (5, 3, 0, 2), (6, 4, 3), (6, 5, 4), (6, 3, 5)], color)


# ==== desert =========================================================================================
def flower(p, at, r, c1, c2=C.mustard, n=6, T=(0, 0, 1)):
    """Open cup of fat blunt petals."""
    N, B, T = frames([Vector(at), Vector(at) + Vector(T)])[0]; at = Vector(at); V = [at - T * r * 0.15]; F = []; col = []
    for k in range(n):
        a = TAU * k / n; w = TAU / n * 0.52; d = lambda x: N * math.cos(x) + B * math.sin(x); o = len(V)
        V += [at + d(a - w) * r * 0.62 + T * r * 0.30, at + d(a - w * 0.55) * r * 1.02 + T * r * 0.50, at + d(a + w * 0.55) * r * 1.02 + T * r * 0.50, at + d(a + w) * r * 0.62 + T * r * 0.30, at + T * r * 0.16]
        F += [(o + 4, o, o + 1), (o + 4, o + 1, o + 2), (o + 4, o + 2, o + 3), (0, o + 3, o + 2), (0, o + 2, o + 1), (0, o + 1, o)]; col += [shade(c1, 0.12), c1, shade(c1, 0.12)] + [shade(c1, -0.12)] * 3
    p.mesh(V, F, col); p.ball(r * 0.34, at + T * r * 0.28, c2, 5, 3)


def spines(p, Q, R, n, ribs, color=C.cream, size=0.10, seed=1, lo=0.1, hi=1.0):
    """Fat three-sided thorns along the ridges of a limb."""
    rnd = random.Random(seed); fr = frames(Q)
    for k in range(n):
        i = int((lo + (hi - lo) * (k + rnd.random()) / n) * (len(Q) - 1)); N, B, T = fr[i]; a = TAU * ((k * 4 + rnd.randrange(2)) % ribs) / ribs; d = N * math.cos(a) + B * math.sin(a)
        c = Q[i] + d * R[i] * 0.97 + T * rnd.uniform(-0.1, 0.1); s = size * rnd.uniform(0.8, 1.2); e = d.cross(T); w = size * 0.15
        for tip in (d + T * 0.75, d - T * 0.55): p.mesh([c - e * w, c + e * w, c + T * w * 1.8, c + tip.normalized() * s], [(0, 1, 3), (1, 2, 3), (2, 0, 3)], color)


@model
def cactus_a():
    m = Model("cactus_a", smooth=50); b = m.part("body"); rnd = random.Random(3)
    Q, R = curve([(0, 0, -0.05), (0.03, 0, 0.9), (0.0, 0.02, 2.0), (-0.07, 0, 3.0), (-0.05, 0, 3.62)], [0.36, 0.42, 0.45, 0.42, 0.36], 2)
    limb(b, Q, R, C.cactus_dark, shade(C.cactus, 0.22), 8, 0.18); spines(b, Q, R, 18, 8, seed=5, lo=0.05)
    A = [([(-0.25, 0, 1.45), (-0.72, -0.05, 1.42), (-1.0, -0.08, 1.72), (-1.02, -0.06, 2.3), (-0.97, -0.02, 2.78)], [0.22, 0.25, 0.27, 0.27, 0.23]),
         ([(0.25, 0, 1.95), (0.66, 0.06, 1.95), (0.92, 0.08, 2.2), (0.95, 0.05, 2.65), (0.9, 0.04, 3.2)], [0.2, 0.22, 0.24, 0.24, 0.2])]
    arms = []
    for k, (pts, rr) in enumerate(A):
        q, r = curve(pts, rr, 2); arms.append((q, r)); limb(b, q, r, C.cactus_dark, shade(C.cactus, 0.22), 6, 0.18); spines(b, q, r, 8, 6, seed=k, lo=0.55)
    small = curve([(0.2, -0.22, 0.85), (0.3, -0.52, 0.9), (0.33, -0.6, 1.12), (0.33, -0.6, 1.3)], [0.13, 0.15, 0.15, 0.13], 2); limb(b, *small, C.cactus_dark, shade(C.cactus, 0.22), 5, 0.17)
    for at, r, c, T in (((-0.02, 0.0, 3.94), 0.24, C.pink, (0.1, -0.45, 1)), ((-0.27, -0.10, 3.82), 0.17, C.cream, (-0.6, -0.3, 1)), ((0.14, -0.20, 3.84), 0.16, C.coral, (0.4, -0.6, 1)), ((-0.97, -0.05, 2.97), 0.19, C.pink, (-0.2, -0.5, 1)), ((0.9, 0.01, 3.36), 0.18, C.cream, (0.3, -0.5, 1)), ((0.33, -0.62, 1.41), 0.14, C.pink, (0, -0.4, 1))): flower(b, at, r, c, n=5, T=T)
    for k in range(5): a = TAU * k / 5 + 0.4; blob(b, (math.cos(a) * 0.48, math.sin(a) * 0.44, 0.02), 0.12 + 0.05 * (k % 2), shade(C.dune, -0.1), 6, 4, (1.2, 1, 0.8), 0.4, 1, k)
    rib_paint(b); b.paint(fade(0, 1.2, (C.dirt, 0.4), (C.leaf, 0.0))); b.paint(fade(2.6, 4.0, (C.leaf, 0), (C.leaf, 0.35), (C.cactus_dark, shade(C.cactus, 0.22))))
    z = m.part("cozy"); st = [C.tomato, C.tomato, C.cream, C.mustard, C.mustard, C.cream]
    q, r = split(Q, R, 2); i0, i1 = [min(range(len(q)), key=lambda i: abs(q[i].z - h)) for h in (0.75, 2.92)]
    sleeve(z, q[i0:i1 + 1], r[i0:i1 + 1], st, C.teal, 0.045, 16, 0.2, ends=(True, False))
    band(z, (-0.065, 0, 2.80), (-0.03, 0, 1), 0.46, 0.17, C.teal, 0.06, 10); band(z, (-0.07, 0, 2.95), (-0.03, 0, 1), 0.44, 0.20, C.teal, 0.11, 10)
    for q, r in arms: sleeve(z, q[:6], r[:6], [C.cream, C.mustard, C.mustard, C.cream, C.tomato], C.teal, 0.045, 12, 0.17, ends=(False, True))
    for k in range(3): z.ball(0.06, (-0.0 + 0.01 * k, -0.505, 1.35 + k * 0.42), C.cream, 8, 5, scale=(1, 0.5, 1), mat=PAINT)
    done(m, (24, 8))


@model
def cactus_b():
    m = Model("cactus_b", smooth=50); b = m.part("body"); z = m.part("cozy")
    S = [((-0.28, 0.02), 0.36, 0.72), ((0.33, 0.14), 0.28, 0.55), ((0.14, -0.33), 0.22, 0.40), ((-0.34, -0.42), 0.15, 0.25), ((0.62, -0.22), 0.13, 0.21)]
    knit = [(C.tomato, C.cream, C.teal), (C.mustard, C.plum, C.cream), (C.teal, C.coral, C.mustard), (C.pink, C.cream, C.tomato), (C.mint, C.plum, C.cream)]
    for k, ((x, y), r, h) in enumerate(S):
        n = 6; ribs = 9 if r > 0.3 else 8 if r > 0.25 else 7 if r > 0.2 else 5; Q, R = [], []
        for i in range(n): a = -1.1 + (1.1 + 1.22) * i / (n - 1); Q.append(Vector((x, y, h / 2 + math.sin(a) * h / 2))); R.append(r * max(0.28, math.cos(a) ** 0.75))
        Q[0].z = -0.03; limb(b, Q, R, C.cactus_dark, shade(C.cactus, 0.22), ribs, 0.17, dome1=False); spines(b, Q, R, int(38 * r) + 2, ribs, C.cream, 0.05 + r * 0.10, k, 0.2, 0.85)
        top = h * 0.985
        nf = 5 if r > 0.3 else 3 if r > 0.2 else 1
        for q in range(nf):
            a = TAU * q / nf + 0.5; e = r * (0.30 if nf > 1 else 0); flower(b, (x + math.cos(a) * e, y + math.sin(a) * e, top - 0.02), 0.07 + r * 0.16, C.coral if (q + k) % 2 else C.pink, T=(math.cos(a) * 0.7, math.sin(a) * 0.7, 1), n=5)
        # little bobble hat
        c = knit[k]; R0 = r * 0.84; z0 = h * 0.72; H = h * 0.32 + r * 0.80; prof = [(R0, z0), (R0 * 1.03, z0 + H * 0.12), (R0 * 0.99, z0 + H * 0.3), (R0 * 0.88, z0 + H * 0.5), (R0 * 0.66, z0 + H * 0.72), (R0 * 0.36, z0 + H * 0.88), (0, z0 + H * 0.95)]
        tilt = (6 - 4 * k, 5 - 4 * (k % 3), 0); at = (x, y, 0); z.lathe([(q, w - z0) for q, w in prof], (x, y, z0), [c[0], c[1], c[0], c[1], c[0], c[0]], tilt, 12, KNIT)
        ax = _rot3(tilt) @ Vector((0, 0, 1)); band(z, Vector((x, y, z0 - 0.02)), ax, R0 + 0.01, H * 0.22, c[2], 0.02 + r * 0.08, 8); blob(z, Vector((x, y, z0)) + ax * H, r * 0.30, c[2], 7, 5, bump=0.35, freq=3, seed=k, mat=WOOL)
    for k in range(6): a = TAU * k / 6 + 0.2; blob(b, (math.cos(a) * 0.72 * (1 if k % 2 else 0.8), math.sin(a) * 0.5, 0.0), 0.07 + 0.03 * (k % 3), shade(C.dune, -0.12), 6, 4, (1.2, 1, 0.8), 0.4, 1, k)
    rib_paint(b); b.paint(fade(0, 0.3, (C.dirt, 0.35), (C.leaf, 0.0))); done(m, (20, 22))


def pad(p, base, tip, w, th, color, seg=12, face=None):
    """Prickly pear paddle: a flat egg from base to tip."""
    a, b = Vector(base), Vector(tip); T = (b - a); L = T.length; T.normalize(); U = Vector(face or (0, -1, 0)); S = T.cross(U).normalized(); U = S.cross(T).normalized(); rings = []
    for k, (t, q) in enumerate(((0.0, 0.28), (0.10, 0.55), (0.32, 0.88), (0.58, 1.0), (0.80, 0.86), (0.94, 0.52), (1.0, 0.18))):
        e = th * (0.55 + 0.45 * math.sin(math.pi * min(t + 0.15, 1))); rings.append([a + T * L * t + S * math.cos(TAU * i / seg) * w * q + U * math.sin(TAU * i / seg) * e * (0.5 + 0.5 * q) for i in range(seg)])
    loft(p, rings, color); return a, T, L, S, U


@model
def cactus_c():
    m = Model("cactus_c", smooth=48); b = m.part("body"); rnd = random.Random(11); g1, g2 = C.cactus, shade(C.cactus, 0.16)
    P = [((0, 0, -0.04), (0.02, 0, 0.62), 0.27, 0.11, g1, (0.1, -1, 0)), ((-0.06, 0, 0.5), (-0.42, 0.05, 1.02), 0.23, 0.09, g2, (-0.2, -1, 0.1)), ((0.08, -0.01, 0.52), (0.36, -0.1, 1.12), 0.25, 0.09, g1, (0.4, -1, 0)), ((-0.35, 0.05, 0.92), (-0.52, 0.02, 1.4), 0.18, 0.075, g1, (0.3, -1, 0)),
         ((-0.28, 0.06, 0.98), (-0.02, 0.1, 1.42), 0.19, 0.075, g2, (-0.3, -1, 0.1)), ((0.36, -0.08, 1.02), (0.62, -0.02, 1.44), 0.18, 0.07, g2, (0.5, -1, 0)), ((0.3, -0.06, 1.06), (0.26, -0.04, 1.58), 0.17, 0.07, g1, (0, -1, 0)), ((0.18, -0.02, 0.3), (0.62, -0.16, 0.5), 0.17, 0.07, g2, (0.1, -1, 0.5)), ((-0.14, -0.02, 0.25), (-0.5, -0.22, 0.42), 0.15, 0.065, g1, (0, -1, 0.6))]
    for k, (a, t, w, th, c, f) in enumerate(P):
        A, T, L, S, U = pad(b, a, t, w, th, c, 8, f)
        for q, (u, v) in enumerate(((-0.36, 0.45), (0.36, 0.45), (0.12, 0.22), (-0.3, 0.70), (0.34, 0.69))):
            for d in ((1, -1) if q in (0, 4) else (1,)):  # fat thorns, mostly on the front
                c0 = A + T * L * v + S * w * u + U * d * th * 0.78; e = (U * d + T * 0.55 + S * u).normalized(); r = 0.012; n = e.cross(S).normalized(); b.mesh([c0 - S * r, c0 + S * r, c0 + n * r * 1.7, c0 + e * 0.085], [(0, 1, 3), (1, 2, 3), (2, 0, 3)] if d > 0 else [(1, 0, 3), (2, 1, 3), (0, 2, 3)], C.cream)
        if k >= 2:  # fruit on the rims
            for q, x in enumerate((-0.5, 0.1, 0.62)[: 3 if k in (3, 4, 5, 6) else 2]):
                y = math.sqrt(max(0, 1 - x * x)); c0 = A + T * L * (0.58 + 0.42 * y) + S * w * x * 0.98; d = (T * y + S * x * 0.8).normalized()
                if (k, q) in ((5, 0), (6, 2), (2, 1)): continue
                if (k, q) in ((6, 1), (5, 2), (3, 0), (7, 1)): flower(b, c0 + d * 0.03 - Vector((0, 0.02, 0)), 0.12, C.bulb, C.tomato, 5, d + Vector((0, -0.8, 0)))
                else: e = d.to_track_quat("Z", "Y").to_euler(); b.ball(0.05, c0 + d * 0.045, mix(C.tomato, C.grape, 0.35), 6, 4, (0.95, 0.95, 1.5), [math.degrees(t) for t in e])
    for k in range(5): a = TAU * k / 5 + 0.7; blob(b, (math.cos(a) * 0.36, math.sin(a) * 0.26, 0.0), 0.09 + 0.04 * (k % 2), shade(C.dune, -0.12), 6, 4, (1.2, 1, 0.8), 0.4, 1, k)
    b.paint(fade(0, 0.5, (C.dirt, 0.35), (C.leaf, 0))); b.paint(fade(0.7, 1.6, (C.leaf, 0), (C.leaf, 0.3), (g1, g2)))
    z = m.part("cozy"); n = 20; rings = []
    for k in range(n):  # thick scarf wound once round the lowest paddle
        a = TAU * k / n; c = Vector((0.01 + math.cos(a) * 0.30, math.sin(a) * 0.17, 0.40 + 0.035 * math.sin(a * 1 + 0.6))); d = Vector((math.cos(a), math.sin(a) * 1.3, 0)).normalized()
        rings.append([c + d * x + Vector((0, 0, y)) for x, y in ((-0.10, -0.07), (0.05, -0.1), (0.085, -0.05), (0.085, 0.05), (0.04, 0.1), (-0.16, 0.07))])
    st = [C.tomato, C.cream, C.teal, C.cream]; loft(z, rings, lambda i, j: st[(i // 2) % 4], closed=True, mat=KNIT)
    for x0, dx, L, off_ in ((0.10, 0.08, 0.5, 0), (0.15, 0.36, 0.40, 2)):
        Q = [Vector((x0 + dx * t * 0.9, -0.235 - 0.09 * math.sin(t * 2.6), 0.40 - L * t * 0.72 + 0.03 * math.sin(t * 5))) for t in [k / 8 for k in range(9)]]; rr = []
        for c in Q: rr.append([c + Vector((x, y, 0)) for x, y in ((-0.09, -0.028), (0.0, -0.04), (0.09, -0.028), (0.09, 0.02), (-0.09, 0.02))])
        loft(z, rr, lambda i, j: st[((i + off_) // 2) % 4], mat=KNIT)
        for q in range(5): x = -0.075 + q * 0.0375; b0 = Q[-1] + Vector((x, 0, 0.01)); z.mesh([b0 + Vector((-0.016, -0.015, 0)), b0 + Vector((0.016, -0.015, 0)), b0 + Vector((0, 0.02, 0)), b0 + Vector((x * 0.25, -0.01, -0.09))], [(1, 0, 3), (2, 1, 3), (0, 2, 3)], C.mustard, mat=WOOL)
    z.ball(0.085, (0.12, -0.265, 0.40), C.tomato, 10, 6, scale=(1.1, 0.8, 1.15), mat=KNIT)
    done(m, (14, 12))


def plan(n, rx, ry, seed, rough=0.22, freq=1.4, sharp=0.5):
    """Irregular footprint: angles bunch up, so there are long flat sides and short corners."""
    rnd = random.Random(seed); o = []
    for k in range(n):
        a = TAU * (k + sharp * rnd.uniform(-0.5, 0.5)) / n; q = 1 + rough * noise.noise(Vector((math.cos(a) * freq + seed * 3.1, math.sin(a) * freq, 0.5))); o.append((a, rx * q, ry * q))
    return o


def strata(p, seed, at, outline, layers, jitter=0.05, tilt=(0, 0), turn=0.02, yaw=0.0):
    """Layered sandstone block: one chunky footprint cut by grooves. layers = [(height, scale, colour)]; thin layers read as softer, weathered bands."""
    rnd = random.Random(seed); rings, cols = [], []; z = -0.10; total = sum(l[0] for l in layers); R0 = outline[0][1]; ox = oy = 0.0; M = _rot3((0, 0, yaw))
    def ring(s, zz, k):
        out = []
        for i, (a, rx, ry) in enumerate(outline):
            j = s + jitter * noise.noise(Vector((i * 1.7 + seed, k * 1.3, 2.2))); x, y = math.cos(a) * rx * j + ox, math.sin(a) * ry * j + oy
            out.append(M @ Vector((x, y, zz + (x * tilt[0] + y * tilt[1]) * max(0, zz / total) + 0.05 * h * noise.noise(Vector((i * 0.9, k, seed)))) ) + Vector(at))
        return out
    for k, (h, s, c) in enumerate(layers):
        ox += rnd.uniform(-1, 1) * turn * R0; oy += rnd.uniform(-1, 1) * turn * R0; e = min(h * 0.30, 0.07 * R0); lo = e / R0 * 0.9
        rings += [ring(s - lo, z, k), ring(s, z + e, k), ring(s - 0.02, z + h - e, k + 0.3), ring(s - lo - 0.02, z + h, k + 0.3)]; cols += [shade(c, -0.10), c, shade(c, 0.12), shade(c, 0.05)]; z += h
    t = shade(layers[-1][2], 0.20); s = layers[-1][1]
    rings.append([q.lerp(sum(rings[-1], Vector()) / len(outline), 0.55) + Vector((0, 0, 0.05 * total * 0.5)) for q in rings[-1]]); cols.append(t)
    loft(p, rings, lambda i, j: cols[min(i, len(cols) - 1)], (False, True), cap_color=t)
    return z


ROCK = [C.mesa_dark, C.mesa, C.dune, mix(C.mesa, C.dune, 0.5), C.sand, mix(C.mesa, C.mesa_dark, 0.45), shade(C.dune, 0.12)]


def pebbles(b, L, c):
    for k, (x, y, r) in enumerate(L): blob(b, (x, y, r * 0.22), r, shade(c, -0.05 * (k % 2)), 6, 4, (1.25, 1, 0.8), 0.45, 1.2, k + 3, floor=-0.04, rot=k * 1.3)


@model
def rock_a():
    m = Model("rock_a", smooth=20); b = m.part("body")
    strata(b, 4, (0.12, 0, 0), plan(8, 1.02, 0.74, 4, 0.3), [(0.42, 1.0, ROCK[1]), (0.09, 0.90, ROCK[4]), (0.36, 0.93, ROCK[3]), (0.08, 0.80, ROCK[0]), (0.24, 0.80, ROCK[2])], tilt=(0.16, 0.10))
    strata(b, 8, (-0.98, -0.22, 0), plan(7, 0.5, 0.46, 8, 0.3), [(0.30, 1.0, ROCK[5]), (0.06, 0.88, ROCK[4]), (0.26, 0.88, ROCK[3])], tilt=(-0.25, 0.1), yaw=20)
    pebbles(b, [(0.95, -0.72, 0.22), (0.62, -0.85, 0.12), (-0.55, -0.78, 0.15)], ROCK[3])
    b.paint(weather(0.4, 0.45, 0.14, C.sand, 2.5)); b.paint(lit(0.14)); done(m, (25, 14))


@model
def rock_b():
    m = Model("rock_b", smooth=20); b = m.part("body")  # balanced rock
    strata(b, 9, (0, 0, 0), plan(8, 0.92, 0.80, 9, 0.3), [(0.40, 1.0, ROCK[5]), (0.09, 0.86, ROCK[4]), (0.38, 0.78, ROCK[1]), (0.26, 0.56, ROCK[0]), (0.30, 0.42, ROCK[5])], tilt=(-0.08, 0.04)); s0 = len(b.v)
    strata(b, 21, (0, 0, 0), plan(8, 1.12, 0.86, 22, 0.3), [(0.24, 0.66, ROCK[0]), (0.44, 0.98, ROCK[1]), (0.10, 0.90, ROCK[4]), (0.34, 0.94, ROCK[3]), (0.16, 0.66, ROCK[2])])
    M = _rot3((5, -9, 20))
    for i in range(s0, len(b.v)): b.v[i] = M @ b.v[i] + Vector((0.08, 0, 1.34))
    pebbles(b, [(0.98, -0.5, 0.24), (-0.95, -0.25, 0.2), (0.7, -0.78, 0.12)], ROCK[1])
    b.paint(weather(0.4, 0.45, 0.14, C.sand, 2.5)); b.paint(lit(0.14)); done(m, (25, 8))


@model
def rock_c():
    m = Model("rock_c", smooth=20); b = m.part("body")
    strata(b, 13, (-0.15, 0.1, 0), plan(8, 1.02, 0.86, 13, 0.3), [(0.62, 1.0, ROCK[5]), (0.12, 0.88, ROCK[4]), (0.80, 0.86, ROCK[1]), (0.11, 0.74, ROCK[0]), (0.70, 0.74, ROCK[3]), (0.10, 0.62, ROCK[4]), (0.48, 0.60, ROCK[1])], tilt=(0.16, 0.06), turn=0.04)
    strata(b, 31, (1.02, -0.28, 0), plan(8, 0.78, 0.66, 31, 0.3), [(0.48, 1.0, ROCK[1]), (0.10, 0.86, ROCK[4]), (0.56, 0.86, ROCK[3]), (0.10, 0.72, ROCK[0]), (0.28, 0.70, ROCK[2])], tilt=(-0.18, 0.05))
    strata(b, 37, (-1.15, -0.4, 0), plan(7, 0.58, 0.52, 37, 0.3), [(0.34, 1.0, ROCK[3]), (0.07, 0.86, ROCK[0]), (0.28, 0.86, ROCK[2])], tilt=(0.25, 0.1))
    pebbles(b, [(0.15, -1.05, 0.24), (-0.35, -1.0, 0.13), (1.75, -0.7, 0.16)], ROCK[3])
    b.paint(weather(0.6, 0.45, 0.14, C.sand, 2.0)); b.paint(lit(0.14)); done(m, (25, 8))


def mesa(name, towers, seed, view=(20, 7)):
    """Horizon landform. towers = [(x, y, rx, ry, n, talus_h, [(h, scale, colour)], flute)]; flute = depth of the vertical gullies."""
    m = Model(name, smooth=20, ao=0.6, ao_dist=9, ground=True); b = m.part("body")
    for w, (x, y, rx, ry, n, talus, layers, flute) in enumerate(towers):
        rnd = random.Random(seed * 7 + w); rings, cols = [], []; o = []; k = 0
        while k < n:  # buttresses: pairs of outer points, then one point deep in the gully
            for dk, q in ((0, 1.0), (1, 1.0 - rnd.uniform(0, 0.35) * flute), (2, 1.0 - flute * rnd.uniform(0.7, 1.25))):
                a = TAU * (k + dk + 0.28 * rnd.uniform(-1, 1)) / n; big = 1 + 0.42 * noise.noise(Vector((math.cos(a) * 1.5 + seed, math.sin(a) * 1.5, w * 3.0))); o.append((a, q, big))
            k += 3
        chip = [rnd.uniform(-1, 1) for _ in o]
        def ring(s, z, f, big=1.0, dz=0.0):
            out = []
            for i, (a, q, g) in enumerate(o):
                e = s * (1 + (q - 1) * f) * (1 + (g - 1) * big); out.append((x + math.cos(a) * rx * e, y + math.sin(a) * ry * e, z + dz * chip[i]))
            return out
        rings += [ring(1.50, -0.8, -0.5, 1.2), ring(1.24, talus * 0.42, -0.2, 1.1), ring(1.02, talus, 0.7, 1.0, talus * 0.10)]; cols += [mix(C.dune, C.sand, 0.4), mix(C.dune, C.mesa, 0.4)]; z = talus
        for k, (h, s, c) in enumerate(layers):
            last = k == len(layers) - 1; f = 1 if h > 2 else 0.55
            rings += [ring(s, z + 0.15, f), ring(s * 0.97, z + h, f * 0.95, 1, h * (0.10 if last else 0))]; cols += [shade(c, 0.12), c]; z += h
        cols.append(mix(C.sand, C.dune, 0.35)); rings.append(ring(layers[-1][1] * 0.55, z + 0.5, 0.1)); cols.append(mix(C.sand, C.sage, 0.25))
        loft(b, rings, lambda i, j: cols[min(i, len(cols) - 1)], (False, True), cap_color=mix(C.sand, C.sage, 0.25))
    b.paint(weather(5, 0.35, 0.16, C.sand, 0.16)); b.paint(lit(0.10)); done(m, view)


A_, B_, C_, D_ = C.mesa, shade(C.dune, 0.05), C.mesa_dark, mix(C.mesa, C.dune, 0.5)


@model
def mesa_a(): mesa("mesa_a", [(0, 0, 15, 11, 27, 4.6, [(2.4, 1.0, C_), (5.2, 0.95, A_), (1.1, 0.98, B_), (3.4, 0.88, D_), (1.5, 0.91, C_)], 0.17)], 5)


@model
def mesa_b(): mesa("mesa_b", [(-8, 1, 11, 8, 18, 5.5, [(3.0, 1.0, C_), (9.5, 0.93, A_), (1.3, 0.97, B_), (7.0, 0.84, D_), (2.2, 0.88, A_)], 0.22), (14, -2, 5.8, 5, 12, 4.5, [(2.4, 1.0, C_), (6.5, 0.88, A_), (1.0, 0.94, B_), (4.0, 0.72, D_)], 0.22)], 12)


@model
def mesa_c(): mesa("mesa_c", [(4, 0, 15, 10.5, 21, 4.6, [(2.0, 1.0, C_), (5.0, 0.94, A_), (1.1, 0.98, B_)], 0.16), (6, 1, 8, 6.5, 12, 11.6, [(4.6, 0.95, D_), (1.0, 0.99, C_), (2.0, 0.9, A_)], 0.18), (-19.5, -2, 2.8, 2.6, 9, 3.6, [(3.0, 1.0, C_), (8.5, 0.80, A_), (1.2, 0.98, B_), (2.2, 0.72, D_)], 0.2)], 23)


def bush(b, rnd, c, r, h, n, cols, L, w, seed=0):
    """Dome of short fat leaves growing out of a dark core."""
    x, y = c; blob(b, (x, y, h * 0.36), r * 0.72, shade(cols[0], -0.42), 8, 5, (1, 1, h / r * 0.64), 0.3, 1.5, seed, floor=0.0)
    for k in range(n):
        a = k * 2.39996 + seed; t = (k + 0.5) / n; e = math.asin(0.06 + 0.93 * t); d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))); o = Vector((x + d.x * r * 0.62, y + d.y * r * 0.62, h * 0.10 + d.z * h * 0.62))
        dd = (d + Vector((rnd.uniform(-0.45, 0.45), rnd.uniform(-0.45, 0.45), 0.35))).normalized(); blade(b, o, o + dd * L * rnd.uniform(0.8, 1.2), w, cols[k % len(cols)], 0.03, th=0.45)


@model
def shrub_a():
    m = Model("shrub_a", smooth=60, ao_dist=0.3, ao=0.5); b = m.part("body"); rnd = random.Random(2); cs = [shade(C.sage, 0.06), shade(C.sage, 0.20), mix(C.sage, C.mint, 0.5), C.sage, mix(C.sage, C.cream, 0.35)]
    bush(b, rnd, (0, 0), 0.42, 0.62, 72, cs, 0.27, 0.075, 0); bush(b, rnd, (0.40, -0.12), 0.24, 0.36, 26, cs, 0.2, 0.065, 1.3); bush(b, rnd, (-0.36, -0.2), 0.2, 0.28, 20, cs, 0.18, 0.06, 2.1)
    b.paint(fade(0, 0.7, (C.cactus_dark, 0.25), (C.cream, 0.25))); done(m, (25, 16))


@model
def shrub_b():
    m = Model("shrub_b", smooth=60, ao_dist=0.3, ao=0.5); b = m.part("body"); rnd = random.Random(8); cs = [mix(C.sage, C.leaf, 0.35), C.sage, shade(C.sage, 0.14)]
    for k, (x, y, r, h, n) in enumerate(((0.02, 0.04, 0.30, 0.50, 40), (-0.34, -0.10, 0.2, 0.34, 20), (0.34, -0.14, 0.2, 0.30, 20))):
        bush(b, rnd, (x, y), r, h, n, cs, 0.22, 0.065, k * 1.7)
        for q in range(9 if k == 0 else 5):  # lavender spikes
            a = q * 2.39996 + k; e = r * 0.75 * math.sqrt((q + 0.5) / (9 if k == 0 else 5)); o = Vector((x + math.cos(a) * e, y + math.sin(a) * e, h * 0.75)); T = Vector((math.cos(a) * e * 0.9, math.sin(a) * e * 0.9, 0.34)).normalized(); L = rnd.uniform(0.26, 0.36); c = [C.grape, mix(C.grape, C.pink, 0.5), shade(C.grape, 0.2)][q % 3]
            b.tube([o, o + T * L * 0.5], 0.012, C.sage, 3); N, B, T = frames([o, o + T])[0]
            for j, (t, rr) in enumerate(((0.42, 0.048), (0.62, 0.040), (0.80, 0.030))):
                u = o + T * L * t; tip = o + T * L * (t + 0.26); n4 = [u + (N * math.cos(j + TAU * i / 4) + B * math.sin(j + TAU * i / 4)) * rr for i in range(4)]; b.mesh(n4 + [tip, u - T * 0.02], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)], c)
    b.paint(fade(0, 0.6, (C.cactus_dark, 0.25), (C.cream, 0.14))); done(m, (25, 16))


@model
def dry_grass():
    m = Model("dry_grass", smooth=80, ao_dist=0.3); b = m.part("body"); rnd = random.Random(5)
    for k in range(30):
        a = k * 2.39996; e = 0.5 + 1.0 * (1 - k / 30) ** 0.7; d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))); L = rnd.uniform(0.36, 0.66) * (0.75 + 0.3 * math.sin(e)); o = Vector((math.cos(a) * 0.07 * (k / 30 + 0.3), math.sin(a) * 0.07 * (k / 30 + 0.3), -0.02))
        blade(b, o, o + d * L, 0.022, [C.twine, C.twine_light, C.mustard, C.sand, shade(C.twine, -0.1)][k % 5], 0.16 * math.cos(e), th=0.6)
    b.paint(fade(0, 0.5, (C.twine_dark, 0.6), (C.cream, 0.25))); done(m, (25, 18))


@model
def tumbleweed():
    m = Model("tumbleweed", smooth=80, ao_dist=0.25, ao=0.9, ground=False); b = m.part("body"); rnd = random.Random(6)
    for k in range(30):
        a = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized(); s = a.orthogonal().normalized(); t = a.cross(s); a0 = rnd.uniform(0, TAU); span = rnd.uniform(1.9, 3.4); R = rnd.uniform(0.33, 0.43); lift = rnd.uniform(0.05, 0.20); n = 7; P = []
        for i in range(n + 1): q = a0 + span * i / n; P.append((s * math.cos(q) + t * math.sin(q)) * (R + 0.02 * math.sin(i * 2.1 + k)) * (0.72 if i == 0 else 1) + a * lift * math.sin(i / n * 3.0))
        c = [C.twine, C.twine_dark, C.wood_light, shade(C.twine_dark, -0.15), C.twine_light][k % 5]; b.tube(P, [0.019 - 0.011 * i / n for i in range(n + 1)], c, 3, mat=WOOD)
        if k % 2 == 0: i = 4; o = P[i]; d = (o.normalized() + (P[i + 1] - P[i]).normalized() * 0.8).normalized(); b.mesh([o + s * 0.010, o - s * 0.010, o + t * 0.012, o * 0.97 + d * 0.11], [(0, 1, 3), (1, 2, 3), (2, 0, 3)], c, mat=WOOD)
    b.paint(lambda p, n, c: mix(shade(c, -0.45), c, min(1, max(0, (p.length - 0.18) / 0.2)))); done(m, (25, 12))


@model
def joshua_tree():
    m = Model("joshua_tree", smooth=50, ao_dist=0.6); b = m.part("body"); rnd = random.Random(4); bark, bark2 = C.wood_dark, shade(C.wood, 0.12)
    J = [([(0, 0, -0.05), (0.06, 0, 0.6), (-0.05, 0.02, 1.2), (0.0, 0, 1.75)], [0.30, 0.22, 0.21, 0.20], None),
         ([(-0.02, 0, 1.2), (-0.52, -0.05, 1.5), (-0.86, -0.1, 1.95), (-0.98, -0.12, 2.4)], [0.17, 0.16, 0.15, 0.14], 0.66), ([(0.0, 0, 1.65), (0.42, 0.05, 2.0), (0.66, 0.0, 2.4), (0.72, -0.02, 2.75)], [0.18, 0.16, 0.15, 0.14], 0.68), ([(0, 0, 1.65), (-0.14, 0.1, 2.2), (-0.16, 0.16, 2.75), (-0.10, 0.15, 3.25)], [0.18, 0.16, 0.14, 0.13], 0.74),
         ([(0.5, 0.02, 2.1), (1.02, -0.15, 2.05), (1.32, -0.28, 2.2)], [0.14, 0.13, 0.12], 0.52), ([(0.02, 0, 0.95), (0.26, -0.36, 1.12), (0.34, -0.56, 1.38)], [0.14, 0.12, 0.11], 0.46)]
    for k, (pts, rr, leaf) in enumerate(J):
        Q, R = curve(pts, rr, 2); R = [r * (1.10 if i % 2 else 0.92) for i, r in enumerate(R)]; limb(b, Q, R, bark, bark2, 5, 0.16, mat=WOOD, dome1=False)
        if not leaf: continue
        T = ((Q[-1] - Q[-2]).normalized() + Vector((0, 0, 0.7))).normalized(); c = Q[-1]; n = 34; N, B, T = frames([c, c + T])[0]
        for i in range(n):
            a = i * 2.39996; e = -0.9 + 2.35 * ((i + 0.5) / n); d = (N * math.cos(a) + B * math.sin(a)) * math.cos(e) + T * math.sin(e); col = [C.cactus, mix(C.cactus, C.sage, 0.5), C.leaf, shade(C.leaf, 0.1)][i % 4]; dead = e < -0.35; col = mix(C.twine_dark, col, 0.15) if dead else col
            blade(b, c + d * 0.05 - T * (0.12 if dead else 0), c + d * leaf * (0.95 if not dead else 0.72) - T * (0.1 if dead else 0), 0.06 * leaf / 0.6, col, 0.05, th=0.4)
    pebbles(b, [(0.36, -0.22, 0.14), (-0.34, 0.12, 0.12), (-0.18, -0.36, 0.09)], C.dune)
    rib_paint(b); b.paint(fade(0, 0.9, (C.dirt, 0.35), (C.leaf, 0))); done(m, (20, 8))


# ==== sky ============================================================================================
def cloud(name, puffs, view=(15, 2)):
    m = Model(name, smooth=80, ao=0.5, ao_dist=5, ground=False); b = m.part("body")
    for k, (x, y, z, r, sq) in enumerate(puffs):
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1)
        for v in bm.verts:
            rr = r * (1 + 0.16 * noise.noise(v.co * 1.5 + Vector((k * 3.1, 1, 2)))); q = Vector((v.co.x * rr * 1.12 + x, v.co.y * rr + y, v.co.z * rr * sq + z))
            if q.z < 0: q.z *= 0.10
            v.co = q
        b._bm(bm, C.white, (0, 0, 0), (0, 0, 0), 1, WOOL, 0)
    top = max(p[2] + p[3] for p in puffs); tint = mix(C.pink, C.sky, 0.6)
    b.paint(lambda p, n, c: mix(c, tint, max(0, min(0.5, 0.42 * (1 - p.z / top) ** 2 + 0.30 * max(0, -n.z))))); done(m, view)


@model
def cloud_a(): cloud("cloud_a", [(0, 0, 2.6, 4.4, 0.95), (-5.0, 0.4, 1.8, 3.3, 0.9), (4.8, -0.2, 1.9, 3.5, 0.9), (-8.6, 0, 0.9, 2.1, 0.8), (8.6, 0.3, 1.0, 2.3, 0.8), (1.9, -2.2, 1.2, 2.8, 0.85), (-2.6, -2.0, 1.2, 2.7, 0.85), (-1.4, 1.8, 1.6, 3.0, 0.9)])


@model
def cloud_b(): cloud("cloud_b", [(-0.8, 0, 2.0, 3.2, 1.0), (2.7, 0.2, 1.4, 2.6, 0.9), (-4.0, 0, 0.9, 1.9, 0.85), (5.0, 0, 0.6, 1.6, 0.8), (0.9, -1.6, 0.9, 2.0, 0.85)])


@model
def cloud_c(): cloud("cloud_c", [(-3.2, 0, 3.0, 4.2, 1.0), (2.8, 0.5, 4.0, 4.6, 1.05), (7.2, 0, 2.0, 3.6, 0.9), (-7.8, 0.3, 1.8, 3.2, 0.9), (10.6, 0.2, 0.9, 2.2, 0.8), (-11.0, 0, 0.8, 1.9, 0.8), (0.2, -2.8, 1.6, 3.2, 0.85), (5.0, -2.2, 1.2, 2.7, 0.85), (-5.0, -1.8, 1.1, 2.5, 0.85)])


@model
def hot_air_balloon():
    m = Model("hot_air_balloon", smooth=40, ao_dist=1.5, ground=False); b = m.part("body"); gores = 16; sub = 2; n = gores * sub; cz, R = 6.3, 3.55
    prof = [(0.62, 2.35), (1.15, 3.0), (1.95, 3.95), (2.8, 4.95), (3.4, 5.95), (3.62, 6.9), (3.45, 7.85), (2.85, 8.75), (1.95, 9.4), (0.95, 9.8), (0.28, 9.95)]
    rings = [[(math.cos(TAU * k / n) * r * (1.045 if k % sub else 0.955), math.sin(TAU * k / n) * r * (1.045 if k % sub else 0.955), z) for k in range(n)] for r, z in prof]
    def col(i, j):
        g = (j // sub) % gores; base = [C.tomato, C.cream, C.teal, C.cream][g % 4]
        if i in (4, 5): return C.mustard if (g + i) % 2 else C.plum
        return base if i else C.plum
    loft(b, rings, col, (False, True), KNIT, cap_color=C.mustard); b.lathe([(0.55, 2.37), (0.72, 2.30), (0.66, 2.44)], (0, 0, 0), C.mustard, seg=16); b.lathe([(0.0, 2.75), (0.64, 2.42)], (0, 0, 0), C.plum, seg=16)
    b.lathe([(0, 0.02), (0.62, 0.0), (0.66, 0.08), (0.70, 0.45), (0.74, 0.85), (0.82, 0.88), (0.82, 1.0), (0.70, 1.0), (0.66, 0.2), (0, 0.2)], (0, 0, 0), [C.wood_dark, C.wood_dark, C.twine, C.twine_light, C.tomato, C.tomato, C.tomato, C.twine_dark, C.twine_dark], seg=12, mat=ROPE)
    for k in range(8): a = TAU * (k + 0.5) / 8; b.tube([(math.cos(a) * 0.76, math.sin(a) * 0.76, 0.95), (math.cos(a) * 0.62, math.sin(a) * 0.62, 2.42)], 0.025, C.twine_dark, 4, mat=ROPE)
    b.cyl(0.17, 0.35, (0, 0, 1.75), C.brass, seg=8, mat=METAL); b.ball(0.15, (0, 0, 2.28), C.bulb, 8, 5, scale=(1, 1, 1.7), mat=NEON, glow=1); b.tube([(-0.6, 0, 1.7), (0.6, 0, 1.7)], 0.03, C.iron, 5, mat=METAL)
    for k in range(6): a = TAU * k / 6; b.ball(0.12, (math.cos(a) * 0.8, math.sin(a) * 0.8, 0.45), [C.tomato, C.mustard, C.teal][k % 3], 7, 5, scale=(0.9, 0.9, 1.25), mat=WOOL)
    b.paint(lit(0.10)); b.paint(fade(2.3, 6, (C.plum, 0.18), (C.cream, 0))); done(m, (20, 4))


# ==== yard and street ================================================================================
def plank(p, size, at, color, rot=(0, 0, 0), bevel=0.012, **kw): return p.box(size, at, color, rot, bevel, mat=WOOD, **kw)


@model
def fence_wood():
    m = Model("fence_wood", ao_dist=0.5); b = m.part("body")  # posts at x = -0.75 and 0.75, rails run the full 3 m: segments tile without doubled posts
    for x, r, h, c in ((-0.75, 2, 1.18, C.wood), (0.75, -3, 1.12, shade(C.wood, -0.08))):
        plank(b, (0.17, 0.15, h), (x, 0.03, h / 2 - 0.02), c, (2, r, 4 * r), 0.025, taper=0.9); plank(b, (0.21, 0.19, 0.05), (x + math.sin(math.radians(r)) * h * 0.5, 0.03 - 0.02, h), C.wood_dark, (2, r, 4 * r), 0.015)
    for z, d, c, c2 in ((0.47, 0.025, C.wood_light, shade(C.wood_light, -0.1)), (0.90, -0.02, shade(C.wood_light, 0.1), C.wood_light)):
        rings = []
        for k in range(7): x = -1.5 + k * 0.5; dz = d * math.sin(math.pi * k / 6); h = 0.075 + 0.006 * math.sin(k * 2.0 + z * 9) * (0 < k < 6); rings.append([(x, y - 0.078, z + dz + q * h) for y, q in ((-0.03, -0.75), (-0.03, 0.75), (-0.015, 1), (0.015, 1), (0.03, 0.75), (0.03, -0.75), (0.015, -1), (-0.015, -1))])
        loft(b, rings, lambda i, j: c if i < 3 else mix(c, c2, 0.5), mat=WOOD)
        for x in (-0.79, -0.71, 0.71, 0.79): b.cyl(0.015, 0.02, (x, -0.10, z + d * 0.7 + (0.03 if x in (-0.79, 0.79) else -0.03)), C.iron, (90, 0, 0), seg=5, bevel=0, mat=METAL)
    b.paint(weather(0.5, 0.45, 0.16, C.dirt, 2.2)); done(m, (25, 14))


@model
def fence_post_rope():
    m = Model("fence_post_rope", ao_dist=0.4); b = m.part("body")
    b.lathe([(0, 0), (0.12, 0), (0.105, 0.3), (0.098, 0.9), (0.10, 1.0), (0.085, 1.05), (0, 1.06)], (0, 0, -0.01), [C.wood_dark, C.wood, C.wood, C.cream, C.cream, C.wood_light], seg=9, mat=WOOD)
    for z in (0.80, 0.84, 0.50, 0.54): b.lathe([(0.10, -0.022), (0.135, 0), (0.10, 0.022)], (0, 0, z), C.twine, (3, 2, 0), 10, ROPE)
    b.ball(0.05, (0, -0.125, 0.80), C.twine_light, 7, 5, mat=ROPE); b.rope([(0.02, -0.13, 0.80), (0.05, -0.15, 0.72), (0.035, -0.15, 0.64)], 0.016, C.twine_light, 5, smooth_steps=2)
    r = m.part("rope")
    for z, s in ((0.82, 0.17), (0.52, 0.15)): r.rope(droop((0.08, 0, z), (1.92, 0, z), s, 9), 0.024, C.twine, 5, smooth_steps=0)
    b.paint(weather(0.4, 0.45, 0.12)); done(m, (25, 14))


@model
def hay_bale():
    m = Model("hay_bale", ao_dist=0.5); b = m.part("body"); rnd = random.Random(4)
    for k in range(6):
        w = 0.206; b.box((w, 0.62 + 0.025 * rnd.random(), 0.545 + 0.025 * rnd.random()), (-0.5 + k * 0.2, rnd.uniform(-0.012, 0.012), 0.272), [C.mustard, mix(C.mustard, C.twine_light, 0.25), mix(C.mustard, C.twine, 0.15)][k % 3], (0, rnd.uniform(-1, 1), 0), 0.045 if k in (0, 5) else 0.02, mat=ROPE)
    for x in (-0.3, 0.3): b.tube([(x, -0.335, 0.0), (x, -0.335, 0.5), (x, -0.29, 0.572), (x, 0.29, 0.572), (x, 0.335, 0.5), (x, 0.335, 0.0)], 0.016, C.tomato, 4, mat=ROPE)
    for k in range(44):
        f = rnd.randrange(4); u, v = rnd.uniform(-0.52, 0.52), rnd.uniform(0.05, 0.48)
        if f == 0: o, d = Vector((u, -0.3, v)), Vector((rnd.uniform(-1, 1), -1, rnd.uniform(-0.5, 0.8)))
        elif f == 1: o, d = Vector((0.58, rnd.uniform(-0.28, 0.28), v)), Vector((1, rnd.uniform(-1, 1), rnd.uniform(-0.5, 0.8)))
        elif f == 2: o, d = Vector((-0.58, rnd.uniform(-0.28, 0.28), v)), Vector((-1, rnd.uniform(-1, 1), rnd.uniform(-0.5, 0.8)))
        else: o, d = Vector((u, rnd.uniform(-0.28, 0.28), 0.54)), Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0.7))
        d.normalize(); t = d.cross(Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))).normalized(); blade(b, o - t * 0.06 + d * 0.01, o + t * rnd.uniform(0.06, 0.10) + d * 0.055, 0.011, [C.bulb, C.twine_light, C.cream][k % 3], 0, th=0.6)
    b.paint(fade(0, 0.5, (C.twine_dark, 0.4), (C.cream, 0.08))); done(m, (28, 20))


@model
def barrel():
    m = Model("barrel"); b = m.part("body"); n = 14
    prof = [(0.29, 0.0), (0.335, 0.2), (0.36, 0.47), (0.335, 0.74), (0.29, 0.94)]; woods = [C.wood, C.wood_light, shade(C.wood, -0.1), shade(C.wood_light, -0.12), C.wood]
    loft(b, [[(math.cos(TAU * (k + 0.5) / n) * r, math.sin(TAU * (k + 0.5) / n) * r, z) for k in range(n)] for r, z in prof], lambda i, j: woods[(j * 3) % 5], (True, False), WOOD)
    b.lathe([(0.29, 0.94), (0.262, 0.94), (0.255, 0.885), (0, 0.89)], (0, 0, 0), [C.wood_light, C.wood_dark, C.wood], seg=n, mat=WOOD)
    for x in (-0.085, 0.085): b.box((0.012, 0.46, 0.012), (x, 0, 0.892), C.wood_dark, bevel=0)
    for z, r in ((0.10, 0.315), (0.30, 0.352), (0.64, 0.352), (0.84, 0.315)): b.lathe([(r - 0.02, z - 0.033), (r + 0.012, z - 0.03), (r + 0.012 + (0.006 if z < 0.5 else -0.006), z + 0.03), (r - 0.02, z + 0.033)], (0, 0, 0), C.iron, seg=n, mat=METAL)
    for z, r in ((0.30, 0.366), (0.64, 0.366)): b.cyl(0.02, 0.02, (0, -r + 0.005, z), C.chrome, (90, 0, 0), seg=6, bevel=0, mat=METAL)
    b.paint(weather(0.35, 0.4, 0.12)); done(m, (25, 22))


@model
def crate():
    m = Model("crate"); b = m.part("body"); s = 0.8; t = 0.05; cols = [C.wood_light, shade(C.wood_light, -0.1), shade(C.wood_light, 0.1), C.wood]
    b.box((s - 0.09, s - 0.09, s - 0.07), (0, 0, s / 2 + 0.005), C.wood_dark, bevel=0)
    for f, rot in enumerate((0, 90, 180, 270)):
        M = _rot3((0, 0, rot))
        for k in range(4): plank(b, (0.163, 0.03, s - 0.1), M @ Vector((-0.26 + k * 0.173, -s / 2 + 0.045, s / 2)), cols[(k * 3 + f) % 4], (0, 0, rot), 0)
        for z in (0.075, s - 0.075): plank(b, (s + 0.02, t, 0.14), M @ Vector((0, -s / 2 + 0.005, z)), C.wood, (0, 0, rot), 0.014)
        for x in (-1, 1): plank(b, (0.12, t - 0.01, s - 0.28), M @ Vector((x * (s / 2 - 0.07), -s / 2 + 0.01, s / 2)), shade(C.wood, -0.1), (0, 0, rot), 0.012)
        if rot in (90, 270): beam(b, M @ Vector((-0.29, -s / 2 + 0.008, 0.17)), M @ Vector((0.29, -s / 2 + 0.008, s - 0.17)), 0.04, C.wood, 0.11, 0.01, up=M @ Vector((-1, 0, 1)))
    for k in range(4): plank(b, (s - 0.02, 0.175, 0.04), (0, -0.285 + k * 0.19, s + 0.005), cols[(k * 2 + 1) % 4], (0, 0, [1, -1, 0, 1.5][k]), 0.01)
    label(b, "UP", 0.15, (0.0, -s / 2 + 0.028, 0.455), C.tomato, 0.03); b.prism([(-0.055, 0.40), (-0.055, 0.29), (-0.14, 0.29), (0, 0.16), (0.14, 0.29), (0.055, 0.29), (0.055, 0.40)], 0.03, (0, -s / 2 + 0.025, 0), C.tomato, bevel=0)
    b.paint(weather(0.35, 0.35, 0.10)); done(m, (28, 22))


@model
def picnic_table():
    m = Model("picnic_table", ao_dist=0.9); b = m.part("body"); W = [C.wood_light, shade(C.wood_light, -0.08), shade(C.wood_light, 0.10), C.wood_light]
    for k in range(4): plank(b, (1.8, 0.19, 0.06), (0.01 * (k % 2), -0.30 + k * 0.2, 0.76), W[k], (0, 0, [0.5, -0.4, 0.3, -0.6][k]), 0.016)
    for s in (-1, 1):
        for k in range(2): plank(b, (1.8, 0.15, 0.055), (0.015 * k, s * (0.68 + 0.16 * k), 0.46), W[(k + 1) % 4], (0, 0, 0.5 * s), 0.016)
    for x in (-0.62, 0.62):
        for s in (-1, 1): beam(b, (x + 0.03 * s, s * 0.62, 0.0), (x + 0.03 * s, s * 0.14, 0.74), 0.07, C.teal, 0.13, 0.016, up=(0, 1, 0))
        plank(b, (0.07, 1.62, 0.12), (x, 0, 0.385), C.teal, (0, 0, 0), 0.016); plank(b, (0.07, 0.72, 0.09), (x, 0, 0.695), C.teal, (0, 0, 0), 0.016)
    b.lathe([(0.034, z) for z in (0.1, 0.3, 0.6, 0.72, 0.8, 1.0, 1.5, 2.0, 2.42)], (0, 0, 0), C.cream, seg=7); b.lathe([(0, 0), (0.24, 0), (0.24, 0.05), (0.06, 0.12), (0.05, 0.2)], (0, 0, 0), C.iron, seg=10, mat=METAL)
    n = 8; z0, z1 = 2.02, 2.52; sub_ = 4  # umbrella
    for k in range(n):
        c = C.tomato if k % 2 == 0 else C.cream; a0, a1 = TAU * k / n, TAU * (k + 1) / n; ring = lambda r, z, d=0.0: [Vector((math.cos(a) * r, math.sin(a) * r, z)) for a in (a0, (a0 + a1) / 2, a1)]
        R = [ring(0.02, z1), ring(0.55, z1 - 0.13), ring(1.18, z0)]; R[1][1] *= 1; R[1][1].z -= 0.02; R[2][1].x *= 0.965; R[2][1].y *= 0.965; V = [q for r in R for q in r] + [q - Vector((0, 0, 0.02)) for r in R for q in r]; F = []
        for i in range(2):
            for j in range(2): a = i * 3 + j; F += [(a, a + 3, a + 4, a + 1), (a + 9, a + 10, a + 13, a + 12)]
        b.mesh(V, F, c); A, B, D = R[2]; N = Vector((math.cos((a0 + a1) / 2), math.sin((a0 + a1) / 2), 0)); pts = []
        for j in range(sub_ * 2 + 1): t = j / (sub_ * 2); q = A.lerp(B, t * 2) if t < 0.5 else B.lerp(D, t * 2 - 1); pts.append((q, q + N * 0.02 - Vector((0, 0, 0.07 + 0.11 * math.sin(math.pi * t)))))
        V = [x for q in pts for x in q]; F = [(2 * j, 2 * j + 1, 2 * j + 3, 2 * j + 2) for j in range(sub_ * 2)]; b.mesh(V, F, shade(c, -0.05)); b.mesh([v - N * 0.012 for v in V], [f[::-1] for f in F], shade(c, -0.2))
    b.ball(0.06, (0, 0, z1 + 0.04), C.mustard, 8, 5)
    b.lathe([(0, 0), (0.11, 0), (0.17, 0.05), (0.16, 0.055), (0.10, 0.02), (0, 0.02)], (0.5, -0.12, 0.79), C.mint, seg=10); b.cyl(0.035, 0.13, (-0.45, 0.1, 0.79), C.tomato, seg=8, bevel=0.01); b.cyl(0.02, 0.05, (-0.45, 0.1, 0.92), C.cream, r2=0.008, seg=6, bevel=0); b.cyl(0.035, 0.13, (-0.36, 0.16, 0.79), C.mustard, seg=8, bevel=0.01); b.cyl(0.02, 0.05, (-0.36, 0.16, 0.92), C.cream, r2=0.008, seg=6, bevel=0)
    b.paint(weather(0.35, 0.35, 0.08)); done(m, (25, 10))


@model
def trash_can():
    m = Model("trash_can", smooth=45); b = m.part("body"); n = 12
    b.lathe([(0, 0), (0.25, 0.0), (0.272, 0.02), (0.272, 0.06), (0.255, 0.08), (0.275, 0.355), (0.30, 0.375), (0.30, 0.405), (0.278, 0.425), (0.298, 0.68), (0.325, 0.70), (0.325, 0.74), (0.295, 0.74), (0.24, 0.2), (0, 0.2)], (0, 0, 0), [C.iron, C.steel, C.steel, C.steel, C.teal, C.chrome, C.chrome, C.chrome, C.teal, C.chrome, C.chrome, C.steel, C.iron, C.iron], seg=18, mat=METAL)
    for k in range(n):
        a = TAU * (k + 0.5) / n; d = Vector((math.cos(a), math.sin(a), 0))
        for r0, z0, r1, z1 in ((0.253, 0.09, 0.275, 0.35), (0.277, 0.43, 0.295, 0.675)):
            if z0 > 0.4 and abs(a - 1.5 * math.pi) < 0.6: continue
            beam(b, d * r0 + Vector((0, 0, z0)), d * r1 + Vector((0, 0, z1)), 0.05, shade(C.teal, 0.14), 0.035, 0, METAL, up=d)
    for s in (-1, 1): b.tube([(s * 0.29, -0.08, 0.56), (s * 0.37, -0.08, 0.54), (s * 0.37, 0.08, 0.54), (s * 0.29, 0.08, 0.56)], 0.014, C.iron, 5, mat=METAL)
    at, rot = (0.04, 0.02, 0.775), (7, 9, 0)
    b.lathe([(0, -0.02), (0.33, -0.02), (0.345, 0.0), (0.335, 0.03), (0.24, 0.085), (0.12, 0.11), (0, 0.115)], at, [C.iron, C.chrome, C.chrome, C.steel, C.chrome, C.steel], rot, 16, METAL)
    M = _rot3(rot); b.tube([Vector(at) + M @ Vector(q) for q in ((-0.08, 0, 0.10), (-0.07, 0, 0.17), (0.07, 0, 0.17), (0.08, 0, 0.10))], 0.016, C.tomato, 5)
    b.lathe([(0.05, 0), (0.19, 0.02), (0.22, 0.09), (0.15, 0.11), (0, 0.09)], (-0.10, -0.12, 0.70), C.pink, (12, -12, 0), 9, WOOL); b.rope([(-0.22, -0.24, 0.76), (-0.27, -0.31, 0.66), (-0.24, -0.335, 0.52), (-0.28, -0.35, 0.42)], 0.013, C.pink, 5, smooth_steps=3)
    b.prism(rr2(0.31, 0.17, 0.03, 2, 0, 0), 0.05, (0, -0.288, 0.555), C.cream, (4, 0, 0), 0.006); label(b, "TA!", 0.10, (0, -0.31, 0.505), C.tomato, 0.03, (4, 0, 0))
    b.paint(weather(0.3, 0.4, 0.08)); done(m, (22, 18))


@model
def mailbox():
    m = Model("mailbox", ao_dist=0.4); b = m.part("body")
    plank(b, (0.13, 0.13, 1.06), (0, 0, 0.51), C.cream, (0, 2, 5), 0.02, taper=0.94, cuts=3); plank(b, (0.10, 0.55, 0.08), (0.01, 0, 1.03), C.wood, (0, 0, 0), 0.012); beam(b, (0.01, 0, 0.72), (0.01, -0.22, 1.0), 0.07, C.wood, 0.07)
    o = [(-0.15, 0.0), (0.15, 0.0), (0.16, 0.15)] + [(0.16 * math.cos(a), 0.15 + 0.16 * math.sin(a)) for a in [math.pi * k / 8 for k in range(1, 8)]] + [(-0.16, 0.15)]
    b.prism(o, 0.54, (0.01, 0.0, 1.07), C.teal, bevel=0.012, mat=METAL)
    for y, d in ((-0.262, 0.04), (0.262, 0.04), (0.0, 0.03)): b.prism([(x * 1.07, z * 1.05 - 0.006) for x, z in o], d, (0.01, y, 1.07), C.teal_dark if y else C.mustard, bevel=0.006, mat=METAL)
    b.prism([(x * 0.84, z * 0.86 + 0.02) for x, z in o], 0.03, (0.01, -0.28, 1.07), C.mint, bevel=0.008); b.box((0.06, 0.03, 0.03), (0.01, -0.31, 1.31), C.brass, bevel=0.008, mat=METAL)
    b.cyl(0.02, 0.03, (0.18, 0.05, 1.20), C.brass, (0, 90, 0), seg=7, bevel=0.004, mat=METAL); b.box((0.018, 0.03, 0.26), (0.195, 0.05, 1.33), C.tomato, bevel=0.004); b.box((0.018, 0.14, 0.09), (0.195, 0.0, 1.43), C.tomato, bevel=0.006)
    label(b, "DOT", 0.09, (-0.148, 0.128, 1.10), C.cream, 0.025, (0, 0, -90), width=0.175); label(b, "DOT", 0.09, (0.168, 0.128, 1.10), C.cream, 0.025, (0, 0, 90), width=0.175); label(b, "1911", 0.075, (0.01, -0.294, 1.15), C.tomato, 0.025)
    for k in range(5): a = TAU * k / 5; blob(b, (math.cos(a) * 0.13, math.sin(a) * 0.12, 0.0), 0.07, shade(C.dune, -0.15), 6, 4, (1.2, 1, 0.8), 0.4, 1, k)
    b.paint(weather(0.35, 0.4, 0.06)); done(m, (32, 14))


@model
def chalkboard():
    m = Model("chalkboard", ao_dist=0.4); b = m.part("body"); tilt = 13
    for s in (-1, 1):
        rot = (tilt * s, 0, 0); M = _rot3(rot); at = Vector((0, s * 0.145, 0.55))
        for x in (-0.31, 0.31): plank(b, (0.075, 0.05, 1.12), at + M @ Vector((x, 0, 0)), C.wood, rot, 0.014)
        plank(b, (0.69, 0.055, 0.09), at + M @ Vector((0, 0, 0.50)), C.wood_light, rot, 0.016); plank(b, (0.56, 0.045, 0.075), at + M @ Vector((0, 0, -0.34)), C.wood_light, rot, 0.014); b.box((0.58, 0.02, 0.80), at + M @ Vector((0, s * -0.008, 0.08)), C.wood_dark, rot, 0.004)
    top = Vector((0, 0, 1.085)); b.tube([(-0.26, 0, 1.085), (0.26, 0, 1.085)], 0.018, C.brass, 6, mat=METAL)
    for x in (-0.335, 0.335): b.tube(droop((x, -0.19, 0.36), (x, 0.19, 0.36), 0.06, 5), 0.008, C.brass, 4, mat=METAL)
    b.ball(0.03, (0.36, -0.10, 0.98), C.tomato, 7, 5, mat=WOOL); b.rope([(0.36, -0.12, 0.97), (0.38, -0.17, 0.85), (0.36, -0.2, 0.74)], 0.007, C.tomato, 4, smooth_steps=2); b.cyl(0.013, 0.07, (0.36, -0.2, 0.68), C.white, seg=6, bevel=0.003)
    rot = (-tilt, 0, 0); c = Vector((0, -0.145, 0.55)) + _rot3(rot) @ Vector((0, -0.022, 0.08)); f = m.part("face", c); w, h = 0.56, 0.755
    V = [(-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2)]; f.mesh(V, [(0, 1, 2, 3)], mix(C.ink, C.teal_dark, 0.35), c, rot)
    b.paint(weather(0.3, 0.35, 0.10)); done(m, (25, 12))


@model
def paddling_pool():
    m = Model("paddling_pool", ao_dist=0.5); b = m.part("body"); n = 28
    def tor(R, r, z, fn): loft(b, [[(math.cos(TAU * i / n) * (R + r * math.cos(TAU * j / 8)), math.sin(TAU * i / n) * (R + r * math.cos(TAU * j / 8)), z + r * 0.92 * math.sin(TAU * j / 8)) for j in range(8)] for i in range(n)], fn, closed=True)
    tor(1.02, 0.145, 0.13, lambda i, j: C.teal if (i // 2) % 2 else shade(C.teal, 0.18)); tor(1.0, 0.135, 0.355, lambda i, j: C.cream if (i // 2) % 2 else C.coral)
    b.lathe([(0.95, 0.30), (0.5, 0.315), (0, 0.31)], (0, 0, 0), [C.sky, mix(C.sky, C.teal, 0.25)], seg=n, mat=GLASS); b.lathe([(0, 0.01), (1.0, 0.01)], (0, 0, 0), C.teal_dark, (0, 0, 0), 12)
    for k in range(3): a = 1.0 + k * 1.9; o = Vector((math.cos(a) * 0.45, math.sin(a) * 0.4, 0.318)); b.lathe([(0.17 + 0.03 * k, 0), (0.15 + 0.03 * k, 0.008), (0.13 + 0.03 * k, 0)], o, C.white, seg=12)
    # a rubber armadillo, floating on its back
    o = Vector((0.18, -0.15, 0.36)); b.ball(0.17, o, C.mustard, 10, 7, scale=(1.35, 0.95, 0.85), rot=(0, 0, 25)); M = _rot3((0, 0, 25))
    for k in range(3): b.lathe([(0.155, -0.018), (0.172, 0), (0.155, 0.018)], o + M @ Vector((-0.09 + k * 0.08, 0, 0.0)), C.tomato, (0, 90, 25), 10)
    b.ball(0.09, o + M @ Vector((0.27, 0, 0.03)), shade(C.mustard, 0.15), 8, 6, scale=(1.2, 0.9, 0.9), rot=(0, 0, 25)); b.cyl(0.035, 0.07, o + M @ Vector((0.33, 0, 0.02)), shade(C.mustard, 0.15), (0, 80, 25), r2=0.02, seg=6, bevel=0)
    for s in (-1, 1): b.ball(0.016, o + M @ Vector((0.31, s * 0.065, 0.06)), C.ink, 6, 4); b.cyl(0.03, 0.08, o + M @ Vector((0.22, s * 0.05, 0.09)), C.coral, (s * -20, 0, 25), r2=0.008, seg=5, bevel=0)
    b.cyl(0.035, 0.04, (1.14, -0.05, 0.36), C.mustard, (0, 70, 0), seg=7, bevel=0.008)
    b.paint(lit(0.10)); done(m, (20, 24))


@model
def porch_speaker():
    m = Model("porch_speaker", ao_dist=0.6); b = m.part("body"); plank(b, (0.13, 0.13, 2.95), (0, 0, 1.46), C.wood, (0, 1.2, 4), 0.02, taper=0.85)
    b.lathe([(0.0, 0), (0.17, 0), (0.15, 0.10), (0.09, 0.16)], (0, 0, 0), C.concrete, seg=8); b.box((0.16, 0.16, 0.07), (0, 0, 2.95), C.tomato, (0, 1.2, 4), 0.02)
    at, rot = Vector((0.0, -0.12, 2.62)), (97, 0, 0)
    b.lathe([(0.0, -0.17), (0.10, -0.17), (0.125, -0.13), (0.125, 0.0), (0.075, 0.04), (0.085, 0.12), (0.125, 0.24), (0.21, 0.36), (0.315, 0.43), (0.335, 0.45), (0.315, 0.465), (0.20, 0.385), (0.10, 0.25), (0.05, 0.12), (0.0, 0.10)], at, [C.iron, C.iron, C.iron, C.teal, C.mint, C.mint, C.mint, C.mint, C.tomato, C.tomato, C.cream, shade(C.cream, -0.12), shade(C.cream, -0.35), C.ink], rot, 16, METAL)
    M = _rot3(rot); b.lathe([(0.0, 0.46), (0.035, 0.44), (0.055, 0.36), (0.05, 0.2)][::-1], at, C.mustard, rot, 8, METAL)
    b.box((0.06, 0.22, 0.06), (0, -0.02, 2.46), C.iron, (0, 0, 0), 0.01, mat=METAL); b.box((0.16, 0.10, 0.24), (0.0, -0.09, 1.45), C.steel, (0, 0, 2), 0.018, mat=METAL); b.cyl(0.02, 0.02, (-0.03, -0.14, 1.50), C.tomato, (90, 0, 0), seg=7, bevel=0.004, glow=0.0); b.cyl(0.014, 0.02, (0.04, -0.14, 1.50), C.bulb, (90, 0, 0), seg=6, bevel=0, mat=NEON, glow=1)
    b.tube([(0.05, -0.05, 2.62), (0.11, -0.03, 2.3), (0.085, -0.08, 1.9), (0.03, -0.09, 1.57)], 0.013, C.ink, 5, smooth_steps=3)
    for z in (1.75, 2.15): b.box((0.15, 0.15, 0.03), (0.01, 0, z), C.iron, (0, 1.2, 4), 0.004, mat=METAL)
    b.paint(weather(0.6, 0.35, 0.08)); done(m, (28, 4))


@model
def flag_line():
    m = Model("flag_line", ao=0.3, ao_dist=0.3); b = m.part("body"); P = droop((-3, 0, 3.5), (3, 0, 3.5), 0.42, 16); b.tube(P, 0.014, C.cream, 4, mat=ROPE); cols = [C.tomato, C.cream, C.teal, C.mustard, C.pink, C.mint, C.coral]; n = 15
    for k in range(n):
        t = (k + 0.5) / n; c = Vector((-3 + 6 * t, 0, 3.5 - math.sin(math.pi * t) * 0.42)); s = math.cos(math.pi * t) * -0.42 * math.pi / 6; w, h = 0.145, 0.36; f = 0.05 * math.sin(k * 2.1); col = cols[k % 7]
        V = [c + Vector((-w, 0, -w * s)), c + Vector((w, 0, w * s)), c + Vector((w * 0.52, f, -h * 0.5)), c + Vector((-w * 0.52, f, -h * 0.5)), c + Vector((0, f * 1.6, -h))]; e = Vector((0, 0.014, 0)); n5 = 5
        b.mesh([v - e for v in V] + [v + e for v in V], [(3, 2, 1, 0), (4, 2, 3), (5, 6, 7, 8), (8, 7, 9), (1, 2, 7, 6), (2, 4, 9, 7), (4, 3, 8, 9), (3, 0, 5, 8)], col); b.mesh([v + Vector((0, -0.016, 0)) for v in (c + Vector((-w, 0, 0.028 - w * s)), c + Vector((-w, 0, -0.03 - w * s)), c + Vector((w, 0, -0.03 + w * s)), c + Vector((w, 0, 0.028 + w * s)))], [(0, 1, 2, 3)], shade(col, -0.2))
    for s in (-1, 1): b.ball(0.05, (s * 2.98, 0, 3.5), C.cream, 6, 4, mat=ROPE)
    done(m, (15, 2), 1.6)

def bulbs(p, pts, r=0.05, color=C.bulb, glow=1.0):
    """Marquee bulbs, lighter than the kit's: for long rows."""
    for q in pts: p.ball(r, q, color, 6, 3, mat=NEON, glow=glow)


def legwarmer(p, pts, radii, stripes, hem, out=0.03, sides=14, per=2, k=2, slouch=0.012, hem_h=0.16):
    """Slouchy knitted tube: like sleeve(), with folds."""
    Q, R = split([Vector(q) for q in pts], radii, k); R = [r + slouch * (1 if i % 2 else 0) for i, r in enumerate(R)]; return sleeve(p, Q, R, stripes, hem, out, sides, hem_h, per)


@model
def telephone_pole():
    m = Model("telephone_pole", ao_dist=0.8); b = m.part("body"); lean = lambda z: Vector((0.012 * z, 0.0, z)); zs = [-0.1, 0.3, 1.0, 2.1, 3.4, 4.8, 6.0, 7.0, 7.45]
    loft(b, [[lean(z) + Vector((math.cos(TAU * k / 9) * r, math.sin(TAU * k / 9) * r, 0)) for k in range(9)] for z, r in [(z, 0.165 - 0.008 * z) for z in zs]], lambda i, j: [C.wood_dark, shade(C.wood_dark, 0.08), mix(C.wood, C.wood_dark, 0.4)][j % 3], mat=WOOD, cap_color=C.wood_light)
    c = lean(6.95); b.box((0.14, 1.96, 0.16), c + Vector((-0.11, 0, 0)), C.wood, (0, 0, 1.5), 0.025, mat=WOOD, cuts=1); b.box((0.12, 1.2, 0.13), lean(6.35) + Vector((-0.11, 0, 0)), shade(C.wood, -0.1), (0, 0, -1), 0.02, mat=WOOD)
    for s in (-1, 1): beam(b, c + Vector((-0.2, s * 0.62, -0.06)), lean(6.42) + Vector((-0.2, s * 0.05, 0)), 0.03, C.steel, 0.05, 0, METAL)
    for y, z0 in ((-0.86, 7.03), (-0.45, 7.03), (0.45, 7.03), (0.86, 7.03), (-0.48, 6.415), (0.48, 6.415)):
        o = lean(z0) + Vector((-0.11, y, 0)); b.cyl(0.022, 0.12, o - Vector((0, 0, 0.02)), C.iron, seg=5, bevel=0, mat=METAL); b.lathe([(0.04, 0), (0.07, 0.01), (0.075, 0.05), (0.045, 0.07), (0.062, 0.10), (0.055, 0.14), (0.0, 0.165)], o + Vector((0, 0, 0.07)), mix(C.teal, C.mint, 0.5), seg=8, mat=GLASS)
    o = lean(5.55) + Vector((0.02, -0.31, 0)); b.lathe([(0, 0), (0.17, 0), (0.19, 0.04), (0.19, 0.52), (0.205, 0.54), (0.205, 0.59), (0.12, 0.66), (0, 0.67)], o, [C.steel, C.steel, C.chrome, C.steel, C.steel, C.steel, C.chrome], seg=10, mat=METAL); b.box((0.14, 0.14, 0.08), o + Vector((0, 0.17, 0.14)), C.iron, bevel=0); b.box((0.14, 0.14, 0.08), o + Vector((0, 0.17, 0.44)), C.iron, bevel=0)
    for k in (-1, 1): b.lathe([(0.03, 0), (0.05, 0.03), (0.03, 0.06), (0.045, 0.09), (0.02, 0.14)], o + Vector((k * 0.08, 0, 0.62)), C.cream, seg=6); b.tube([o + Vector((k * 0.08, 0, 0.76)), o + Vector((k * 0.12, 0.10, 1.15)), lean(7.12) + Vector((-0.11, -0.45 + 0.02 * k, 0.08))], 0.012, C.ink, 4, smooth_steps=3)
    b.prism(rr2(0.30, 0.34, 0.05, 2), 0.02, lean(2.9) + Vector((0, -0.16, 0)), C.mustard, (0, 0, 0), 0.004); label(b, "212", 0.10, lean(2.85) + Vector((0, -0.168, 0)), C.ink, 0.02)
    for k in range(6): z = 2.5 + k * 0.42; s = 1 if k % 2 else -1; b.tube([lean(z) + Vector((s * 0.10, 0, 0)), lean(z) + Vector((s * 0.25, 0, 0)), lean(z) + Vector((s * 0.25, 0, 0.04))], 0.014, C.iron, 4, mat=METAL)
    b.paint(weather(0.8, 0.45, 0.10)); b.paint(fade(5, 7.5, (C.wood, 0), (C.sand, 0.12)))
    z = m.part("cozy"); q = [lean(t) for t in (0.12, 0.45, 0.8, 1.15, 1.5, 1.95)]; legwarmer(z, q, [0.185, 0.17, 0.165, 0.163, 0.16, 0.155], [C.tomato, C.tomato, C.cream, C.teal, C.teal, C.cream], C.mustard, 0.025, 12, 1, 3, 0.016, 0.20)
    z.tube([(0.02, -0.215, 1.9), (0.06, -0.235, 1.72), (0.03, -0.245, 1.55)], 0.012, C.mustard, 4, mat=ROPE); blob(z, (0.03, -0.25, 1.5), 0.065, C.mustard, 8, 6, bump=0.3, freq=4, mat=WOOL)
    done(m, (40, 4))


@model
def street_lamp():
    m = Model("street_lamp", ao_dist=0.6, smooth=45); b = m.part("body")
    b.lathe([(0, 0), (0.24, 0), (0.25, 0.06), (0.22, 0.10), (0.17, 0.14), (0.155, 0.42), (0.17, 0.46), (0.17, 0.50), (0.10, 0.56), (0.072, 0.62), (0.062, 1.2), (0.058, 2.0), (0.054, 2.8), (0.085, 2.82), (0.085, 2.90), (0.052, 2.92), (0.05, 3.1)], (0, 0, 0), [C.teal_dark] * 8 + [C.mustard, C.teal, C.teal, C.teal, C.mustard, C.mustard, C.mustard, C.teal], seg=10)
    Q = [Vector((0, 0, 3.05)), Vector((0, 0, 3.45)), Vector((0, -0.14, 3.80)), Vector((0, -0.46, 3.94)), Vector((0, -0.78, 3.82)), Vector((0, -0.88, 3.58))]; b.tube(Q, [0.05, 0.05, 0.046, 0.044, 0.044, 0.05], C.teal, 8, smooth_steps=3)
    S = [Vector((0, -0.02, 3.18)), Vector((0, -0.26, 3.24)), Vector((0, -0.40, 3.44)), Vector((0, -0.27, 3.58)), Vector((0, -0.17, 3.46)), Vector((0, -0.25, 3.38))]; b.tube(S, [0.026, 0.026, 0.024, 0.022, 0.018, 0.014], C.mustard, 6, smooth_steps=3)
    o = (0, -0.88, 3.60); b.lathe([(0.0, 0.03), (0.055, 0.02), (0.075, -0.05), (0.13, -0.10), (0.25, -0.17), (0.335, -0.27), (0.35, -0.29), (0.33, -0.295), (0.22, -0.185), (0.10, -0.11), (0.0, -0.09)][::-1], o, [C.cream, C.cream, C.cream, C.cream, C.mustard, C.teal, C.teal, C.teal, C.mustard, C.mustard], seg=14)
    b.ball(0.125, (0, -0.88, 3.34), C.bulb, 12, 8, scale=(1, 1, 1.1), mat=NEON, glow=1.0)
    b.prism(rr2(0.34, 0.20, 0.04, 2), 0.025, (0.0, -0.085, 2.50), C.cream, bevel=0.005); label(b, "YARN ST", 0.075, (0, -0.095, 2.465), C.teal_dark, 0.02, width=0.28)
    b.paint(weather(0.5, 0.4, 0.06)); b.paint(fade(0.4, 3.2, (C.teal_dark, 0.35), (C.mint, 0.10), (C.teal,)))
    z = m.part("cozy"); legwarmer(z, [(0, 0, t) for t in (0.66, 1.0, 1.35, 1.7, 2.1)], [0.085, 0.078, 0.072, 0.07, 0.068], [C.pink, C.pink, C.cream, C.tomato, C.tomato, C.cream], C.plum, 0.03, 12, 1, 3, 0.012, 0.16)
    z.tube([(0.0, -0.11, 2.07), (0.06, -0.13, 1.95), (0.07, -0.12, 1.8)], 0.01, C.plum, 4, mat=ROPE); blob(z, (0.07, -0.13, 1.76), 0.055, C.plum, 8, 6, bump=0.3, freq=4, mat=WOOL)
    done(m, (58, 4))


@model
def string_light_pole():
    m = Model("string_light_pole", ao_dist=0.5); b = m.part("body")
    b.lathe([(0.0, 0), (0.21, 0), (0.27, 0.05), (0.28, 0.12), (0.25, 0.2), (0.20, 0.215), (0.16, 0.2), (0, 0.2)], (0, 0, 0), [C.rubber] * 5 + [C.concrete] * 3, seg=12); b.lathe([(0, 0.2), (0.17, 0.2), (0.15, 0.235), (0, 0.24)], (0, 0, 0), C.concrete, seg=9)
    Q = [Vector((0.0, 0, 0.18)), Vector((0.02, 0, 1.0)), Vector((-0.02, 0, 2.0)), Vector((0.0, 0, 3.38))]; b.tube(Q, [0.062, 0.056, 0.05, 0.044], C.wood, 7, mat=WOOD, smooth_steps=3)
    for k in range(5): t = k / 5; z = 0.55 + t * 2.6; b.lathe([(0.048, -0.05), (0.068 - 0.014 * t, -0.04), (0.066 - 0.014 * t, 0.04), (0.045, 0.05)], (0.02 * math.sin(z * 1.5), 0, z), [C.tomato, C.cream][k % 2], seg=8)
    b.tube([(0, 0, 3.34), (0, 0, 3.46), (0.05, 0, 3.50), (0.08, 0, 3.46), (0.065, 0, 3.41)], 0.013, C.brass, 5, mat=METAL, smooth_steps=2); b.lathe([(0, -0.04), (0.06, -0.04), (0.066, 0.02), (0.02, 0.045)], (0, 0, 3.36), C.mustard, seg=8)
    o = Vector((0, -0.20, 3.02)); b.tube([(0, -0.03, 3.18), (0, -0.16, 3.22), o + Vector((0, 0, 0.10))], 0.012, C.iron, 5, mat=METAL, smooth_steps=3); b.lathe([(0.10, 0.015), (0.075, 0.07), (0.035, 0.10), (0.0, 0.11)], o, C.teal, seg=10); b.lathe([(0.0, 0.06), (0.1, 0.012)], o, C.cream, seg=10); b.ball(0.062, o - Vector((0, 0, 0.02)), C.bulb, 9, 6, scale=(1, 1, 1.25), mat=NEON, glow=1)
    b.mesh([(-0.02, -0.07, 2.72), (-0.02, -0.07, 2.50), (0.30, -0.10, 2.58), (-0.02, -0.05, 2.72), (-0.02, -0.05, 2.50), (0.30, -0.09, 2.58)], [(0, 1, 2), (5, 4, 3), (0, 2, 5, 3), (1, 4, 5, 2)], C.mustard)
    b.paint(weather(0.4, 0.4, 0.06)); done(m, (35, 5))


@model
def signpost():
    m = Model("signpost", ao_dist=0.5); b = m.part("body"); b.lathe([(0.13, -0.02), (0.12, 0.4), (0.105, 1.6), (0.095, 3.1), (0.10, 3.2), (0.0, 3.34)], (0, 0, 0), [C.wood, C.wood, C.wood, C.wood, C.tomato], seg=8, mat=WOOD)
    b.lathe([(0.12, 0), (0.15, 0.02), (0.14, 0.09), (0.105, 0.10)], (0, 0, 2.97 + 0.02), C.twine, seg=8, mat=ROPE)
    S = [("BARN", 2.74, 1, -14, 2, C.tomato, C.cream, 1.15), ("SHOP", 2.35, 1, 12, -3, C.teal, C.cream, 1.10), ("DINER", 1.97, -1, 10, 2, C.mustard, C.plum, 1.20), ("MOTEL", 1.58, 1, -8, 1, C.pink, C.plum, 1.22), ("NOWHERE", 1.13, -1, -10, -15, C.cream, C.tomato, 1.45)]
    for k, (t, z, d, yaw, roll, c, tc, w) in enumerate(S):
        h = 0.15; x0, x1 = -0.28, w - 0.28; o = [(x0, -h), (x1 - 0.14, -h), (x1, 0), (x1 - 0.14, h), (x0, h), (x0 + 0.05, 0.02)]; o = o if d > 0 else [(-x, y) for x, y in o][::-1]; rot = (0, roll, yaw); at = Vector((0, -0.135, z))
        b.prism(o, 0.06, at, c, rot, 0.012, WOOD); q = off(at, rot, (d * (w / 2 - 0.33), 0.03, -0.083)); label(b, t, 0.165, q, tc, 0.04, rot, width=w - 0.36)
    pebbles(b, [(0.2, -0.1, 0.12), (-0.18, -0.12, 0.14), (0.05, 0.2, 0.12), (0.02, -0.24, 0.08)], C.dune); b.paint(weather(0.5, 0.4, 0.10)); done(m, (12, 4))


@model
def phone_booth():
    m = Model("phone_booth", ao_dist=0.9); b = m.part("body"); w = 0.50; red, cr = C.teal, C.cream
    b.box((1.10, 1.10, 0.14), (0, 0, 0.07), C.concrete, bevel=0.03); b.box((0.98, 0.98, 0.04), (0, 0, 0.155), C.iron, bevel=0.01)
    for x in (-1, 1):
        for y in (-1, 1): b.box((0.10, 0.10, 2.05), (x * (w - 0.05), y * (w - 0.05), 1.16), red, bevel=0.018, cuts=1)
    for rot in (90, 180, 270):  # three glazed sides
        M = _rot3((0, 0, rot)); b.box((0.82, 0.045, 0.52), M @ Vector((0, -w + 0.05, 0.43)), red, (0, 0, rot), 0.012); b.box((0.60, 0.05, 0.32), M @ Vector((0, -w + 0.045, 0.43)), mix(red, C.mint, 0.35), (0, 0, rot), 0.018)
        for z in (0.71, 1.28, 1.85): b.box((0.82, 0.055, 0.05), M @ Vector((0, -w + 0.05, z)), red, (0, 0, rot), 0.01)
        b.box((0.82, 0.06, 0.20), M @ Vector((0, -w + 0.05, 2.06)), red, (0, 0, rot), 0.012); V = [(-0.41, 0.055, 0.72), (0.41, 0.055, 0.72), (0.41, 0.055, 1.96), (-0.41, 0.055, 1.96)]; V = [M @ (Vector(v) + Vector((0, -w, 0))) for v in V]
        b.mesh(V, [(0, 1, 2, 3)], mix(C.sky, C.white, 0.3), mat=GLASS) if rot == 180 else None
    # folded door, standing open on the left
    for k, (p0, p1) in enumerate((((-0.42, -0.47), (-0.27, -0.78)), ((-0.27, -0.78), (-0.16, -0.48)))):
        a, e = Vector((*p0, 0)), Vector((*p1, 0)); L = (e - a).length; yaw = math.degrees(math.atan2(e.y - a.y, e.x - a.x)); c = (a + e) / 2
        for z, h in ((0.24, 0.10), (1.15, 0.06), (2.0, 0.10)): b.box((L, 0.035, h), c + Vector((0, 0, z)), red, (0, 0, yaw), 0.008)
        for t in (0.07, 0.93): b.box((0.05, 0.04, 1.84), a.lerp(e, t) + Vector((0, 0, 1.12)), red, (0, 0, yaw), 0.008)
    b.box((1.14, 1.14, 0.10), (0, 0, 2.21), red, bevel=0.03); b.box((1.06, 1.06, 0.30), (0, 0, 2.40), C.mustard, bevel=0.03); b.box((1.16, 1.16, 0.09), (0, 0, 2.58), red, bevel=0.035); b.box((0.90, 0.90, 0.09), (0, 0, 2.66), red, bevel=0.04, taper=0.8); b.ball(0.07, (0, 0, 2.74), C.mustard, 8, 5)
    for rot in (0, 90, 180, 270):
        M = _rot3((0, 0, rot)); b.box((0.90, 0.03, 0.21), M @ Vector((0, -0.535, 2.40)), C.bulb, (0, 0, rot), 0.01, mat=NEON, glow=0.45)
        if rot != 180: label(b, "PHONE", 0.135, M @ Vector((0, -0.548, 2.335)), C.plum, 0.03, (0, 0, rot), width=0.78)
    # the telephone
    b.box((0.46, 0.04, 0.80), (0, 0.40, 1.38), cr, bevel=0.012); b.box((0.28, 0.14, 0.44), (-0.03, 0.33, 1.46), C.ink, bevel=0.03); b.cyl(0.085, 0.025, (-0.03, 0.262, 1.42), C.chrome, (90, 0, 0), seg=12, bevel=0.006, mat=METAL); b.cyl(0.05, 0.015, (-0.03, 0.24, 1.42), C.ink, (90, 0, 0), seg=10, bevel=0.0); b.box((0.20, 0.03, 0.05), (-0.03, 0.262, 1.60), C.chrome, bevel=0.006, mat=METAL)
    b.tube([(-0.235, 0.27, 1.30), (-0.22, 0.23, 1.35), (-0.22, 0.23, 1.57), (-0.235, 0.27, 1.62)], [0.042, 0.026, 0.026, 0.042], C.tomato, 7); b.tube([(-0.235, 0.27, 1.28), (-0.20, 0.22, 1.10), (-0.08, 0.24, 1.03), (0.02, 0.30, 1.22)], 0.010, C.iron, 4, smooth_steps=3)
    b.box((0.56, 0.24, 0.04), (0, 0.30, 1.0), C.wood, bevel=0.01, mat=WOOD); b.box((0.22, 0.16, 0.05), (0.14, 0.29, 1.045), C.mustard, (0, 0, 8), 0.01); b.ball(0.06, (0, 0, 2.13), C.bulb, 8, 5, mat=NEON, glow=1.0)
    b.paint(weather(0.5, 0.35, 0.06)); b.paint(lit(0.06)); done(m, (28, 8))


@model
def gas_pump():
    m = Model("gas_pump", ao_dist=0.9, smooth=42); b = m.part("body")
    loft(b, [[(x, y, z) for x, y in rrect(1.5 - i, 0.6 - i, 0.45, 4)] for i, z in ((0.0, 0), (0.0, 0.12), (0.035, 0.155), (0.12, 0.16))], lambda i, j: (C.mustard if (j // 1) % 2 else C.cream) if i == 0 else C.cream, (False, True), cap_color=C.concrete)
    for s, c, c2, num in ((-1, C.tomato, C.cream, "15"), (1, C.teal, C.cream, "17")):
        x = s * 0.66; o = Vector((x, 0.02, 0.16)); sec = [(0.0, 0.31, 0.25, 0.06), (0.05, 0.31, 0.25, 0.06), (0.09, 0.27, 0.215, 0.07), (0.62, 0.26, 0.205, 0.08), (0.70, 0.285, 0.22, 0.09), (1.22, 0.275, 0.21, 0.10), (1.40, 0.235, 0.185, 0.12), (1.49, 0.14, 0.12, 0.10)]
        loft(b, [[(x + u, 0.02 + v, 0.16 + z) for u, v in rrect(hx, hy, r, 3)] for z, hx, hy, r in sec], lambda i, j: [C.iron, C.iron, c, c2, c, c, c][i], cap_color=c)
        b.box((0.36, 0.05, 0.34), o + Vector((0, -0.205, 0.97)), C.chrome, bevel=0.018, mat=METAL); b.box((0.30, 0.05, 0.28), o + Vector((0, -0.214, 0.97)), C.cream, bevel=0.008); label(b, num, 0.12, o + Vector((0, -0.238, 0.96)), C.ink, 0.02); b.box((0.26, 0.02, 0.07), o + Vector((0, -0.237, 0.88)), C.ink, bevel=0.0)
        for k in range(4): b.box((0.045, 0.02, 0.05), o + Vector((-0.09 + k * 0.06, -0.245, 0.88)), C.cream, bevel=0)
        for z in (0.18, 0.28, 0.38, 0.48): b.box((0.40, 0.03, 0.03), o + Vector((0, -0.215, z)), C.chrome if z < 0.5 else c, bevel=0.008, mat=METAL)
        b.lathe([(0.08, 0), (0.09, 0.05), (0.07, 0.08)], o + Vector((0, 0, 1.48)), C.chrome, seg=12, mat=METAL); b.lathe([(0, -0.07), (0.17, -0.065), (0.215, -0.03), (0.215, 0.03), (0.17, 0.065), (0, 0.07)], o + Vector((0, 0, 1.76)), [C.white, C.white, c, C.white, C.white], (90, 0, 0), 18, mat=NEON, glow=0.35); label(b, "GAS", 0.115, o + Vector((0, -0.060, 1.705)), c, 0.04, width=0.30)
        h = o + Vector((s * 0.285, -0.02, 0.0)); b.box((0.08, 0.13, 0.17), h + Vector((s * 0.01, 0, 0.98)), C.iron, bevel=0.015); N = h + Vector((s * 0.07, 0, 1.02)); b.tube([N + Vector((0, 0.05, -0.12)), N + Vector((0, 0.02, 0.06)), N + Vector((0, -0.06, 0.13)), N + Vector((0, -0.16, 0.08))], [0.026, 0.03, 0.022, 0.016], C.chrome, 6, mat=METAL, smooth_steps=2)
        b.tube([N + Vector((0, 0.05, -0.12)), N + Vector((s * 0.07, 0.07, -0.5)), N + Vector((s * 0.10, 0.04, -0.88)), N + Vector((s * 0.03, -0.14, -0.94)), h + Vector((-s * 0.03, -0.16, 0.45)), h + Vector((-s * 0.06, -0.10, 0.60))], 0.024, C.rubber, 6, smooth_steps=4)
    b.cyl(0.11, 0.26, (0.0, 0.08, 0.16), C.steel, seg=10, bevel=0.012, mat=METAL); b.tube([(-0.1, 0.08, 0.42), (-0.07, 0.08, 0.52), (0.07, 0.08, 0.52), (0.1, 0.08, 0.42)], 0.009, C.iron, 4, mat=METAL); b.cyl(0.018, 0.30, (0.03, 0.08, 0.38), C.wood_light, (12, 18, 0), seg=5, bevel=0, mat=WOOD); b.box((0.20, 0.04, 0.05), (0.12, 0.015, 0.69), C.tomato, (12, 18, 0), 0.008)
    b.paint(weather(0.5, 0.35, 0.05)); b.paint(lit(0.06)); done(m, (22, 12))

@model
def windmill():
    m = Model("windmill", ao_dist=0.9); b = m.part("body"); H = 6.55; leg = lambda sx, sy, z: Vector((sx * (0.95 - 0.80 * z / H), sy * (0.95 - 0.80 * z / H), z)); cols = [C.wood_light, C.wood]
    for sx in (-1, 1):
        for sy in (-1, 1): beam(b, leg(sx, sy, -0.05), leg(sx, sy, H), 0.13, C.wood, 0.13, 0.015, taper=0.75); b.box((0.28, 0.28, 0.14), leg(sx, sy, 0.05), C.concrete, (0, 0, 0), 0.03)
    Z = [0.9, 2.5, 3.9, 5.1]
    for z in Z:
        for rot in (0, 90, 180, 270): M = _rot3((0, 0, rot)); beam(b, M @ leg(-1, -1, z), M @ leg(1, -1, z), 0.055, C.wood_light, 0.09, 0, up=(0, 0, 1))
    for z0, z1 in zip(Z, Z[1:]):
        for rot in (0, 90, 180, 270): M = _rot3((0, 0, rot)); beam(b, M @ leg(-1, -1, z0 + 0.06), M @ leg(1, -1, z1 - 0.06), 0.03, C.steel, 0.05, 0, METAL); beam(b, M @ leg(1, -1, z0 + 0.06), M @ leg(-1, -1, z1 - 0.06), 0.03, C.steel, 0.05, 0, METAL)
    for k in range(5): plank(b, (1.10, 0.205, 0.05), (0, -0.44 + k * 0.22, 5.90), cols[k % 2], (0, 0, 0.8 * (-1) ** k), 0.01)
    for s in (-1, 1): plank(b, (1.12, 0.05, 0.10), (0, s * 0.5, 5.86), C.tomato, bevel=0.012); plank(b, (0.05, 1.0, 0.10), (s * 0.5, 0, 5.86), C.tomato, bevel=0.012)
    for k in range(12): z = 0.45 + k * 0.45; w = 0.16; c = (leg(1, -1, z) + leg(1, 1, z)) / 2 + Vector((0.05, 0, 0)); b.box((0.035, 2 * w, 0.035), c, C.iron, bevel=0, mat=METAL)
    for s in (-1, 1): beam(b, (leg(1, 0, 0.0).x + 0.05, s * 0.16, 0.0), (leg(1, 0, 5.7).x + 0.05, s * 0.16, 5.75), 0.03, C.iron, 0.04, 0, METAL)
    hub = Vector((0, -0.74, 6.92)); b.cyl(0.13, 0.35, (0, 0, 6.45), C.iron, r2=0.10, seg=9, mat=METAL); b.box((0.34, 0.74, 0.34), (0, -0.08, 6.92), C.tomato, bevel=0.06, mat=METAL); b.cyl(0.05, 0.34, (0, -0.36, 6.92), C.chrome, (90, 0, 0), seg=8, mat=METAL)
    b.cyl(0.03, 5.6, (0, 0, 0.9), C.chrome, seg=6, bevel=0, mat=METAL)  # pump rod
    beam(b, (0, 0.2, 6.98), (0, 1.42, 7.05), 0.05, C.iron, 0.07, 0, METAL); tail = [(0.95, 6.83), (1.95, 6.58), (2.08, 7.05), (1.95, 7.52), (0.95, 7.27), (1.06, 7.05)]
    b.prism(tail, 0.035, (0, 0, 0), C.cream, (0, 0, 90), 0.008, METAL); b.prism([(1.55, 6.685), (1.72, 6.645), (1.84, 7.05), (1.72, 7.455), (1.55, 7.415), (1.64, 7.05)], 0.045, (0, 0, 0), C.tomato, (0, 0, 90), 0.0, METAL)
    for s in (-1, 1): label(b, "212", 0.20, (s * 0.0175, 1.31, 6.95), C.teal, 0.03, (0, 0, 90 * s))
    # pump head, trough
    b.cyl(0.20, 0.12, (0, 0, 0), C.concrete, seg=10, bevel=0.03); b.cyl(0.10, 0.85, (0, 0, 0.1), C.teal, seg=10, bevel=0.02); b.lathe([(0.10, 0), (0.14, 0.02), (0.14, 0.08), (0.06, 0.14)], (0, 0, 0.93), C.teal, seg=10); b.tube([(0, -0.05, 0.70), (0, -0.35, 0.74), (0, -0.52, 0.66), (0, -0.55, 0.52)], 0.05, C.teal, 7, smooth_steps=3)
    n = 14; b.lathe([(0.0, 0.02), (0.50, 0.0), (0.53, 0.06), (0.53, 0.40), (0.56, 0.42), (0.56, 0.47), (0.49, 0.47), (0.48, 0.36), (0.0, 0.36)], (0, -0.75, 0), [C.steel, C.steel, C.chrome, C.chrome, C.steel, C.chrome, C.steel, C.sky], seg=n, scale=(1.5, 1, 1), mat=METAL)
    for q in (0.15, 0.28): b.lathe([(0.528, -0.014), (0.548, 0), (0.528, 0.014)], (0, -0.75, q), C.steel, seg=n, scale=(1.5, 1, 1), mat=METAL)
    b.paint(weather(0.8, 0.4, 0.08)); f = m.part("fan", hub); N = 12; R = 1.18
    for k in range(N):
        a = 360 * k / N; M = _rot3((0, a, 0)); c = C.tomato if k % 4 == 0 else C.cream; V = []
        for x, r, y in ((-0.075, 0.30, 0.03), (0.075, 0.30, -0.045), (0.235, R, -0.11), (-0.235, R, 0.07)): V.append(hub + M @ Vector((x, y, r)))
        n_ = (V[1] - V[0]).cross(V[3] - V[0]).normalized() * 0.012; V = [v + n_ for v in V] + [v - n_ for v in V]; n_ = (V[1] - V[0]).cross(V[3] - V[0])
        F = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]; f.mesh(V, F, c, mat=METAL)
    for r in (0.42, 1.0): f.tube([hub + Vector((math.cos(TAU * i / 18) * r, -0.01, math.sin(TAU * i / 18) * r)) for i in range(18)], 0.018, C.iron, 4, closed=True, mat=METAL)
    f.lathe([(0, 0.10), (0.13, 0.08), (0.17, 0.0), (0.17, -0.07), (0.0, -0.10)][::-1], hub, C.mustard, (90, 0, 0), 12)
    for k in range(6): M = _rot3((0, 60 * k + 15, 0)); beam(f, hub + M @ Vector((0, 0, 0.1)), hub + M @ Vector((0, 0, 1.03)), 0.03, C.iron, 0.03, 0, METAL, up=(0, 1, 0))
    done(m, (32, 4))


def moth(p, at, w, c1, c2, c3, rot=(0, 0, 0), d=0.015):
    """The town's moth as a flat emblem, w = wingspan."""
    s = w / 2
    for q in (-1, 1):
        f = lambda o: [(x * s * q, z * s) for x, z in (o if q > 0 else o[::-1])]
        p.prism(f([(0.05, -0.05), (0.40, -0.18), (0.86, 0.12), (1.0, 0.60), (0.70, 0.62), (0.28, 0.40), (0.05, 0.22)]), d, off(at, rot, (0, 0, 0)), c1, rot, 0); p.prism(f([(0.05, 0.02), (0.05, -0.30), (0.25, -0.66), (0.55, -0.62), (0.66, -0.30), (0.45, -0.10)]), d, off(at, rot, (0, d * 0.5, 0)), c2, rot, 0)
        o = [(0.66 + 0.13 * math.cos(TAU * k / 7), 0.33 + 0.13 * math.sin(TAU * k / 7)) for k in range(7)]; p.prism(f(o), d, off(at, rot, (0, d * 0.6, 0)), c3, rot, 0); o = [(0.38 + 0.09 * math.cos(TAU * k / 6), -0.38 + 0.09 * math.sin(TAU * k / 6)) for k in range(6)]; p.prism(f(o), d, off(at, rot, (0, d, 0)), c3, rot, 0)
        p.prism(f([(0.0, 0.30), (0.10, 0.42), (0.26, 0.66), (0.20, 0.68), (0.06, 0.50)]), d, off(at, rot, (0, d * 0.5, 0)), c3, rot, 0)
    p.prism([(x * s, z * s) for x, z in ((-0.05, -0.45), (0.05, -0.45), (0.10, -0.1), (0.10, 0.22), (0.07, 0.36), (-0.07, 0.36), (-0.10, 0.22), (-0.10, -0.1))], d * 2, off(at, rot, (0, d * 0.8, 0)), c3, rot, 0)


@model
def arcade_cabinet():
    m = Model("arcade_cabinet", ao_dist=0.35); b = m.part("body")
    side = [(0.43, 0.0), (0.44, 1.80), (0.36, 1.90), (-0.30, 1.90), (-0.37, 1.84), (-0.335, 1.56), (-0.18, 1.50), (-0.245, 1.03), (-0.43, 0.955), (-0.445, 0.85), (-0.36, 0.74), (-0.36, 0.0)][::-1]  # (y, z), front on the left
    core = [(0.40, 0.03), (0.41, 1.79), (0.34, 1.865), (-0.28, 1.865), (-0.33, 1.82), (-0.30, 1.60), (-0.07, 1.535), (-0.19, 0.975), (-0.40, 0.905), (-0.40, 0.85), (-0.31, 0.72), (-0.31, 0.06), (-0.27, 0.03)][::-1]
    b.prism([(x, z) for x, z in core][::-1], 0.80, (0, 0, 0), C.ink, (0, 0, 90), 0)
    for s in (-1, 1): b.prism(side[::-1], 0.055, (s * 0.415, 0, 0), C.plum, (0, 0, 90), 0.012); b.prism([(q[0], q[1]) for q in inset(side[::-1], -0.012)], 0.026, (s * 0.415, 0, 0), C.teal, (0, 0, 90), 0.004)
    b.box((0.78, 0.03, 0.62), (0, -0.315, 0.37), C.plum, bevel=0.01); b.box((0.80, 0.08, 0.06), (0, -0.30, 0.03), C.iron, bevel=0.01)  # front panel and kick plate
    b.box((0.30, 0.03, 0.36), (0, -0.335, 0.40), C.iron, bevel=0.015, mat=METAL)
    for x in (-0.07, 0.07): b.box((0.085, 0.02, 0.11), (x, -0.352, 0.48), C.tomato, bevel=0.01, mat=NEON, glow=0.5); b.box((0.012, 0.012, 0.055), (x, -0.365, 0.485), C.ink, bevel=0)
    b.box((0.20, 0.02, 0.10), (0, -0.352, 0.31), C.steel, bevel=0.008, mat=METAL)
    # control panel: slopes from (-0.40, 0.905) up to (-0.19, 0.975)
    tilt = math.degrees(math.atan2(0.07, 0.21)); rot = (tilt, 0, 0); c = Vector((0, -0.31, 0.945)); M = _rot3(rot); b.box((0.78, 0.23, 0.03), c, C.teal, rot, 0.008); up = M @ Vector((0, 0, 1)); b.box((0.78, 0.035, 0.09), (0, -0.425, 0.885), C.mustard, bevel=0.012)
    j = c + M @ Vector((-0.22, -0.005, 0.015)); b.lathe([(0.06, 0), (0.055, 0.012), (0.022, 0.018)], j, C.ink, rot, 10); b.tube([j, j + up * 0.085 + Vector((0.012, 0, 0))], 0.012, C.chrome, 6, mat=METAL); b.ball(0.036, j + up * 0.11 + Vector((0.014, 0, 0)), C.tomato, 10, 7)
    for k, (x, y, col) in enumerate(((0.06, -0.015, C.mustard), (0.155, 0.015, C.tomato), (0.25, 0.015, C.pink), (0.33, 0.07, C.cream), (-0.33, 0.07, C.cream))):
        r = 0.032 if k < 3 else 0.018; o = c + M @ Vector((x, y, 0.014)); b.lathe([(r * 1.35, 0), (r * 1.3, 0.010), (r, 0.012), (r * 0.95, 0.028), (r * 0.6, 0.036), (0, 0.037)], o, [C.ink, C.ink, col, col, col], rot, 9, mat=NEON if k < 3 else PAINT, glow=0.25 if k < 3 else 0)
    # screen: leans back like the front of the cabinet between (-0.19, 0.975) and (-0.07, 1.535)
    lean = math.degrees(math.atan2(0.12, 0.56)); srot = (-lean, 0, 0); sc = Vector((0, -0.145, 1.25)); w, h = 0.60, 0.45
    fr = [(x, z) for x, z in rr2(0.78, 0.56, 0.02, 1)]; n = len(fr); hole = rr2(w - 0.01, h - 0.01, 0.015, 1); V = [off(sc, srot, (x, 0.025, z)) for x, z in fr] + [off(sc, srot, (x * 1.03, 0.025, z * 1.04)) for x, z in hole] + [off(sc, srot, (x, -0.006, z)) for x, z in hole]
    b.mesh(V, [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)] + [(n + k, n + (k + 1) % n, 2 * n + (k + 1) % n, 2 * n + k) for k in range(n)], [C.ink] * n + [shade(C.ink, 0.12)] * n)
    for s in (-1, 1): b.prism([(s * 0.375 - 0.012, -0.26), (s * 0.375 + 0.012, -0.26), (s * 0.375 + 0.012, 0.26), (s * 0.375 - 0.012, 0.26)], 0.012, off(sc, srot, (0, 0.03, 0)), C.coral, srot, 0, NEON, 0.7)
    t = m.part("screen", sc); V = [off(sc, srot, (x, 0, z)) for x, z in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))]; t.mesh(V, [(0, 1, 2, 3)], mix(C.teal_dark, C.ink, 0.35), mat=NEON, glow=0.25, uv=[[(0, 0), (1, 0), (1, 1), (0, 1)]])
    # marquee
    mt = math.degrees(math.atan2(0.035, 0.28)); mrot = (mt, 0, 0); mc = Vector((0, -0.335, 1.71)); b.prism(rr2(0.77, 0.27, 0.02, 1), 0.04, mc + Vector((0, 0.005, 0)), C.mustard, mrot, 0.006); b.prism(rr2(0.72, 0.225, 0.015, 1), 0.02, off(mc, mrot, (0, 0.02, 0)), C.plum, mrot, 0.0)
    label(b, "MOTH", 0.082, off(mc, mrot, (0, 0.03, 0.013)), C.bulb, 0.03, mrot, mat=NEON, glow=0.8); label(b, "PANIC", 0.082, off(mc, mrot, (0, 0.03, -0.092)), C.coral, 0.03, mrot, mat=NEON, glow=0.8)
    for s in (-1, 1): moth(b, off(mc, mrot, (s * 0.285, 0.035, 0.0)), 0.11, C.mint, C.teal, C.cream, mrot, 0.006)
    for s in (-1, 1):
        r = (0, 0, 90 * s); x = s * 0.4425; moth(b, (x, 0.14, 1.20), 0.54, C.coral, C.tomato, C.cream, r, 0.010)
        for k, c_ in enumerate((C.teal, C.mustard, C.coral)): b.prism([(-0.36 * s, 0.10 + k * 0.11), (0.42 * s, 0.30 + k * 0.11), (0.42 * s, 0.37 + k * 0.11), (-0.36 * s, 0.17 + k * 0.11)] if s > 0 else [(-0.42, 0.30 + k * 0.11), (0.36, 0.10 + k * 0.11), (0.36, 0.17 + k * 0.11), (-0.42, 0.37 + k * 0.11)], 0.012, (x, 0, 0), c_, r, 0)
    b.prism([(-0.15, 0), (0.15, 0), (0.15, 0.10), (-0.15, 0.10)], 0.012, (0, -0.335, 0.60), C.cream, bevel=0); label(b, "1 BUTTON", 0.05, (0, -0.34, 0.625), C.plum, 0.012, width=0.27)
    b.box((0.6, 0.02, 1.2), (0, 0.415, 0.9), C.iron, bevel=0.01)
    b.paint(fade(0, 0.9, (C.ink, 0.22), (C.ink, 0))); done(m, (28, 10))


@model
def high_striker():
    m = Model("high_striker", ao_dist=0.7); b = m.part("body"); y0 = 0.22
    b.box((1.36, 1.36, 0.10), (0, 0, 0.05), C.wood_dark, bevel=0.02, mat=WOOD); n = 8
    for rot in (0, 90, 180, 270):
        M = _rot3((0, 0, rot))
        for k in range(n): b.box((1.28 / n, 0.04, 0.30), M @ Vector((-0.64 + 1.28 * (k + 0.5) / n, -0.63, 0.24)), C.tomato if k % 2 else C.cream, (0, 0, rot), 0)
    b.box((1.40, 1.40, 0.07), (0, 0, 0.41), C.mustard, bevel=0.025); b.box((1.24, 1.24, 0.03), (0, 0, 0.45), C.wood, bevel=0.01, mat=WOOD)
    b.lathe([(0.27, 0), (0.28, 0.06), (0.25, 0.09), (0.22, 0.10)], (0, -0.36, 0.46), C.iron, seg=16, mat=METAL); b.lathe([(0.235, 0.0), (0.24, 0.10), (0.20, 0.145), (0.0, 0.16)], (0, -0.36, 0.46), [C.tomato, C.tomato, C.tomato], seg=16); b.lathe([(0.15, 0), (0.14, 0.012), (0, 0.016)], (0, -0.36, 0.612), C.cream, seg=12)
    T = [(0.46, 0.39), (0.62, 0.386), (1.6, 0.36), (2.8, 0.33), (4.0, 0.30), (5.20, 0.275)]  # tower board, gets slimmer
    loft(b, [[(-w, y0 + 0.02, z), (w, y0 + 0.02, z), (w, y0 + 0.16, z), (-w, y0 + 0.16, z)] for z, w in T], lambda i, j: [C.teal, C.teal, shade(C.teal, 0.08), shade(C.teal, 0.16), shade(C.teal, 0.24)][i])
    W = lambda z: 0.39 - (z - 0.46) / 4.74 * 0.115
    for s in (-1, 1):
        beam(b, (s * W(0.46), y0 + 0.07, 0.46), (s * W(5.2), y0 + 0.07, 5.2), 0.075, C.cream, 0.22, 0.015, PAINT, up=(0, 1, 0)); beam(b, (s * W(0.46) * 1.35, y0 + 0.40, 0.46), (s * W(2.4), y0 + 0.14, 2.6), 0.07, C.wood, 0.07, 0.01)
        bulbs(b, [(s * W(z), y0 - 0.055, z) for z in [0.72 + k * 0.405 for k in range(11)]], 0.036, C.bulb)
        beam(b, (s * 0.058, y0 - 0.005, 0.50), (s * 0.058, y0 - 0.005, 4.95), 0.022, C.chrome, 0.05, 0, METAL, up=(0, 1, 0))
    b.box((0.10, 0.02, 4.45), (0, y0 + 0.012, 2.72), C.ink, bevel=0)
    for k in range(1, 11):
        z = 0.62 + k * 0.40; s = -1 if k % 2 else 1; t = k / 10; c = mix(C.mint, C.mustard, min(1, t * 2)) if t < 0.5 else mix(C.mustard, C.tomato, (t - 0.5) * 2); w = W(z) - 0.12
        b.box((w, 0.03, 0.055), (-s * (0.085 + w / 2), y0 + 0.012, z + 0.02), c, bevel=0); label(b, str(k * 10), 0.15, (s * (0.088 + w / 2), y0 + 0.02, z - 0.055), c, 0.04, width=w * 0.98)
    # crown with the lettering, bell hanging in front of it
    cy = y0 + 0.07; b.prism(rrect(0.70, 0.30, 0.10, 3, 0, 5.62), 0.09, (0, cy, 0), C.tomato, bevel=0.015); b.prism(rrect(0.655, 0.255, 0.075, 3, 0, 5.62), 0.03, (0, cy - 0.045, 0), C.plum, bevel=0.0)
    label(b, "TEST YOUR", 0.125, (0, cy - 0.058, 5.70), C.cream, 0.04, width=1.02); label(b, "PULL", 0.24, (0, cy - 0.058, 5.405), C.mustard, 0.05, width=0.95)
    P = rrect(0.68, 0.28, 0.09, 1, 0, 5.62, bx=(-0.36, -0.12, 0.12, 0.36)); bulbs(b, [(x, cy - 0.06, z) for x, z in P], 0.032); b.ball(0.07, (0, cy, 5.96), C.mustard, 8, 5)
    b.tube([(0, y0 + 0.05, 5.30), (0, y0 - 0.10, 5.36), (0, y0 - 0.115, 5.28)], 0.022, C.iron, 6, mat=METAL, smooth_steps=3)
    a, e = Vector((0.50, -0.25, 0.60)), Vector((0.44, 0.17, 1.52)); b.tube([a, e], [0.028, 0.022], C.wood_light, 7, mat=WOOD); d = (e - a).normalized(); q = d.to_track_quat("Z", "Y"); q = q @ Euler((0, math.pi / 2, 0)).to_quaternion(); r = [math.degrees(v) for v in q.to_euler()]; o = a - q @ Vector((0, 0, 0.17)); b.lathe([(0, 0), (0.10, 0), (0.115, 0.03), (0.115, 0.08), (0.10, 0.09), (0.10, 0.25), (0.115, 0.26), (0.115, 0.31), (0.10, 0.34), (0, 0.34)], o, [C.wood, C.mustard, C.mustard, C.mustard, C.wood, C.mustard, C.mustard, C.mustard, C.wood], r, 10)  # mallet leaning on the tower
    b.paint(weather(0.6, 0.3, 0.05))
    bell = m.part("bell", (0, y0 - 0.115, 5.28)); bell.lathe([(0.0, -0.04), (0.16, -0.17), (0.21, -0.22), (0.225, -0.21), (0.20, -0.155), (0.165, -0.08), (0.14, 0.0), (0.085, 0.05), (0.0, 0.065)], (0, y0 - 0.115, 5.21), [C.twine_dark, C.twine_dark, C.brass, C.brass, C.mustard, C.mustard, C.mustard, C.mustard], seg=16, mat=METAL); bell.ball(0.045, (0, y0 - 0.115, 5.015), C.iron, 8, 5, mat=METAL)
    p = m.part("puck", (0, y0 - 0.05, 0.60)); c = Vector((0, y0 - 0.05, 0.60)); p.lathe([(0, 0), (0.10, 0.0), (0.12, 0.02), (0.12, 0.055), (0.095, 0.075), (0, 0.08)], c + Vector((0, 0.02, 0.0)), [C.ink, C.ink, C.tomato, C.tomato, C.cream], (90, 0, 0), 14); p.box((0.075, 0.05, 0.16), c + Vector((0, 0.03, 0)), C.iron, bevel=0.01, mat=METAL); p.cyl(0.025, 0.05, c + Vector((0, -0.02, 0.11)), C.chrome, seg=7, bevel=0.006, mat=METAL); p.prism([(math.cos(math.pi / 2 + k * math.pi / 5) * (0.07 if k % 2 == 0 else 0.032), math.sin(math.pi / 2 + k * math.pi / 5) * (0.07 if k % 2 == 0 else 0.032)) for k in range(10)], 0.012, c + Vector((0, -0.063, 0)), C.mustard, bevel=0)
    done(m, (24, 4))


@model
def billboard():
    m = Model("billboard", ao_dist=1.2); b = m.part("body"); z0, z1, W = 2.35, 5.55, 3.4; zc = (z0 + z1) / 2
    for x in (-2.6, 0, 2.6):
        beam(b, (x, 0.12, -0.1), (x, 0.12, z1 - 0.2), 0.20, C.wood_dark, 0.20, 0.02); beam(b, (x, 0.46, -0.1), (x, 0.20, 3.4), 0.12, C.wood_dark, 0.14, 0.015)
        b.lathe([(0.0, 0.0), (0.26, 0), (0.22, 0.14), (0.0, 0.18)], (x, 0.14, 0), C.concrete, seg=8)
    for s in (-1, 1): beam(b, (s * 2.55, 0.10, 0.45), (s * 0.08, 0.10, 2.2), 0.06, C.wood, 0.12, 0.01); beam(b, (s * 0.08, 0.14, 0.45), (s * 2.55, 0.14, 2.2), 0.06, C.wood, 0.12, 0.01)
    n = 8; grey = [shade(C.sand, 0.28), shade(C.sand, 0.34)]
    for k in range(n): h = (z1 - z0) / n; b.box((2 * W - 0.16, 0.10, h - 0.012), (0, -0.04, z0 + h * (k + 0.5)), mix(C.paper, C.concrete, 0.16 if k % 2 else 0.05), bevel=0.012, mat=PAINT)
    fw = 0.17
    for z in (z0 - 0.02, z1 + 0.02): b.box((2 * W + 0.12, 0.22, fw), (0, -0.05, z), C.navy, bevel=0.035)
    for s in (-1, 1): b.box((fw, 0.20, z1 - z0 + 0.1), (s * (W - 0.02), -0.05, zc), C.navy, bevel=0.035)
    f = -0.092; b.prism([(-W + 0.1, z0 + 0.08), (W - 0.1, z0 + 0.08), (W - 0.1, z0 + 0.98), (-W + 0.1, z0 + 0.78)], 0.03, (0, f, 0), C.navy, bevel=0); b.prism([(-W + 0.1, z0 + 0.78), (W - 0.1, z0 + 0.98), (W - 0.1, z0 + 1.06), (-W + 0.1, z0 + 0.86)], 0.032, (0, f, 0), C.steel, bevel=0)
    label(b, "WORSTED", 0.62, (0.50, f + 0.005, 4.43), C.navy, 0.08, width=4.1); label(b, "& SONS", 0.48, (0.50, f + 0.005, 3.76), C.navy, 0.08, width=4.1)
    label(b, "TEXTILE MILLS", 0.16, (0.50, f + 0.005, 3.48), C.iron, 0.05, width=4.0); label(b, "WE BUY THREAD", 0.42, (0.62, f - 0.012, z0 + 0.23), C.cream, 0.06, width=5.1, rot=(0, -1.6, 0))
    # a spool of plain grey thread, standing very straight
    o = Vector((-2.42, -0.20, 0)); g = C.steel; prof = [(0.0, 3.28), (0.46, 3.28), (0.50, 3.32), (0.50, 3.42), (0.40, 3.48)]; b.lathe(prof, o, C.wood_dark, seg=14, scale=(1, 0.45, 1)); rings = [(0.40, 3.48)]
    for k in range(6): z = 3.48 + k * 0.205; rings += [(0.47, z + 0.04), (0.47, z + 0.165), (0.42, z + 0.205)]
    b.lathe(rings, o, [g if k % 3 == 1 else shade(g, -0.22) for k in range(len(rings) - 1)], seg=14, scale=(1, 0.45, 1), mat=ROPE); b.lathe([(0.40, 4.71), (0.50, 4.77), (0.50, 4.87), (0.46, 4.91), (0.0, 4.91)], o, C.wood_dark, seg=14, scale=(1, 0.45, 1))
    b.tube([o + Vector((0.40, -0.12, 3.9)), o + Vector((0.64, -0.14, 3.5)), o + Vector((0.52, -0.13, 3.0)), o + Vector((0.15, -0.10, 2.82)), (-2.72, f - 0.02, 2.72)], 0.028, shade(g, 0.2), 5, mat=ROPE, smooth_steps=4)
    for k in range(4): plank(b, (1.72, 0.16, 0.05), (-2.6 + k * 1.735, -0.30, z0 - 0.22), C.wood_light if k % 2 else C.wood, bevel=0.01); plank(b, (1.72, 0.16, 0.05), (-2.6 + k * 1.735, -0.12, z0 - 0.22), C.wood if k % 2 else C.wood_light, bevel=0.01)
    for x in (-2.6, 0, 2.6): beam(b, (x, 0.1, z0 - 0.29), (x, -0.42, z0 - 0.27), 0.07, C.iron, 0.07, 0.0, METAL)
    for x in (-2.3, -0.77, 0.77, 2.3): b.tube([(x, -0.30, z0 - 0.2), (x, -0.46, z0 - 0.02), (x, -0.48, z0 + 0.12)], 0.022, C.iron, 5, mat=METAL, smooth_steps=2); b.lathe([(0.04, -0.10), (0.09, -0.06), (0.15, 0.06), (0.0, 0.03)], (x, -0.47, z0 + 0.16), [C.iron, C.iron, C.bulb], (30, 0, 0), 9); b.lathe([(0.14, 0.055), (0, 0.06)], (x, -0.47, z0 + 0.16), C.bulb, (30, 0, 0), 9, NEON, 0.8)
    b.paint(weather(1.2, 0.4, 0.05)); b.paint(fade(2.3, 5.6, (C.dirt, 0.16), (C.white, 0.06), None))
    z = m.part("cozy"); st = [C.tomato, C.cream, C.mustard, C.cream, C.teal, C.cream, C.pink, C.cream]  # a scarf thrown over the top, both ends hanging down the front
    def drape(x0, x1, sag):  # a saddle of knitting over the top edge between x0 and x1
        pr = [(-0.205, -0.34 - sag), (-0.215, -0.10), (-0.20, 0.06), (-0.13, 0.135), (0.03, 0.135), (0.10, 0.06), (0.115, -0.22)]; k = max(2, int((x1 - x0) / 0.22)); R = []
        for q in range(k + 1): x = x0 + (x1 - x0) * q / k; w = 0.04 * math.sin(x * 2.6) + 0.03 * math.sin(x * 5.1); R.append([(x, -0.05 + y + (-0.0), 5.57 + zz + (w if i in (0, 6) else w * 0.2)) for i, (y, zz) in enumerate(pr)] + [(x, -0.05 + y * 0.80, 5.57 + zz * 0.86 + (w if i in (0, 6) else 0)) for i, (y, zz) in reversed(list(enumerate(pr)))])
        loft(z, R, lambda i, j: st[(i // 2) % 8], mat=KNIT)
    drape(-3.3, 3.3, 0.0)
    for x, L, o_ in ((-2.95, 1.55, 0), (2.95, 1.15, 3)):
        R = []; k = 10
        for q in range(k + 1): t = q / k; zz = 5.50 - t * L; dx = 0.05 * math.sin(t * 4 + o_); yy = -0.285 - 0.02 * math.sin(t * 6); R.append([(x + dx - 0.24, yy, zz), (x + dx, yy - 0.025, zz), (x + dx + 0.24, yy, zz), (x + dx + 0.24, yy + 0.045, zz), (x + dx - 0.24, yy + 0.045, zz)])
        loft(z, R, lambda i, j: st[(i + o_) % 8], mat=KNIT); e = Vector(R[-1][1])
        for q in range(6): xx = -0.2 + q * 0.08; b0 = e + Vector((xx, 0.02, 0.01)); z.mesh([b0 + Vector((-0.03, -0.02, 0)), b0 + Vector((0.03, -0.02, 0)), b0 + Vector((0, 0.03, 0)), b0 + Vector((xx * 0.2, 0, -0.22))], [(1, 0, 3), (2, 1, 3), (0, 2, 3)], C.mustard, mat=WOOL)
    done(m, (18, 4))

# ==== vehicles (all of them drive towards +X) ========================================================
def lamp(p, at, r, ring=C.chrome, lens=C.bulb, glow=0.7, rot=(0, 90, 0), pod=None, deep=0.14, seg=10):
    """Round head lamp looking along +X (or wherever rot sends Z)."""
    p.lathe([(0, -deep), (r * 0.55, -deep * 0.9), (r * 0.95, -deep * 0.35), (r * 1.06, 0.0), (r * 1.04, 0.03), (r * 0.86, 0.03)], at, [pod or ring] * 3 + [ring] * 2, rot, seg, METAL)
    p.lathe([(r * 0.87, 0.02), (0, 0.065)], at, lens, rot, seg, NEON, glow)


def bumper(p, hx, hy, r, z, t=0.08, x0=0.0, sign=1, color=C.chrome, h=1.35):
    """Chrome bar wrapped round the front (sign = 1) or rear (-1) corners of a body with half sizes hx, hy."""
    P = [(x0 * sign, -hy)] + [((hx - r + r * math.cos(a)) * sign, (hy - r) * s + r * math.sin(a)) for s, aa in ((-1, (-90, -60, -30, 0)), (1, (0, 30, 60, 90))) for a in [math.radians(q) for q in aa]] + [(x0 * sign, hy)]
    rings = []; V = [Vector((x, y, z)) for x, y in P]
    for (c, (N, B, T)) in zip(V, frames(V, (0, 0, 1))): rings.append([c + N * t * h * math.sin(TAU * k / 8) + B * t * math.cos(TAU * k / 8) * 0.8 for k in range(8)])
    loft(p, rings, color, mat=METAL)


def wheels(m, name, x, z, r, w, ys, **kw):
    """One axle as a part: spins round Y."""
    p = m.part(name, (x, 0, z))
    for y in ys: wheel(p, (x, y, z), r, w, 1 if y > 0 else -1, **kw)
    p.cyl(0.05, abs(ys[-1] - ys[0]), (x, min(ys), z), C.iron, (-90, 0, 0), seg=6, bevel=0, mat=METAL); return p


def suitcase(p, at, size, c, rot=(0, 0, 0)):
    M = _rot3(rot); at = Vector(at); x, y, z = size; p.box(size, at, c, rot, 0.03)
    for s in (-1, 1): p.box((0.04, y + 0.015, z + 0.015), at + M @ Vector((s * x * 0.28, 0, 0)), shade(c, -0.35), rot, 0.005)


def zx(prof, z):
    """Half width (or any column) of a body at height z, linear between its sections [(z, value)]."""
    for (a, u), (b, v) in zip(prof, prof[1:]):
        if a <= z <= b: return u + (v - u) * (z - a) / (b - a)
    return prof[-1][1] if z > prof[-1][0] else prof[0][1]


@model
def tour_bus():
    m = Model("tour_bus", ao_dist=1.0, smooth=40); b = m.part("body"); D0, D1 = 2.98, 3.74
    S = [(0.42, 4.28, 1.14, 0.42, C.iron), (0.50, 4.40, 1.24, 0.5, C.coral), (0.80, 4.45, 1.27, 0.5, C.coral), (1.22, 4.45, 1.28, 0.5, C.cream), (1.76, 4.42, 1.27, 0.5, C.cream), (1.86, 4.40, 1.265, 0.5, C.coral), (2.62, 4.16, 1.20, 0.55, C.coral), (2.78, 4.06, 1.16, 0.58, C.cream), (2.96, 3.86, 1.02, 0.6, C.cream), (3.08, 3.5, 0.78, 0.6, C.cream), (3.12, 3.0, 0.45, 0.4, C.cream)]
    hy = [(s[0], s[2]) for s in S]; hx = [(s[0], s[1]) for s in S]; cut_ = (-2.9, -1.4, 0.0, 1.4, D0, D1)
    rings = [[(x, y, z) for x, y in rrect(X, Y, r, 4, bx=[min(max(q, r - X + 0.02 * (k + 1)), X - r - 0.02 * (6 - k)) for k, q in enumerate(cut_)], by=(-min(0.4, Y - r), min(0.4, Y - r)) if Y - r > 0.05 else (-0.02, 0.02))] for z, X, Y, r, c in S]
    loft(b, rings, lambda i, j: None if j == 4 and 1 <= i <= 5 else S[i][4], cap_color=C.cream)
    lv = [0.50, 0.80, 1.22, 1.76, 1.86, 2.62]; n = len(lv); fr = lambda x: [(x, -zx(hy, z), z) for z in lv]; dark = C.plum  # stairwell behind the door
    V = fr(D0) + [(D0, -0.5, z) for z in lv] + fr(D1) + [(D1, -0.5, z) for z in lv]; F = [(k, k + 1, n + k + 1, n + k) for k in range(n - 1)] + [(2 * n + k + 1, 2 * n + k, 3 * n + k, 3 * n + k + 1) for k in range(n - 1)] + [(n, 2 * n - 1, 4 * n - 1, 3 * n), (n - 1, 3 * n - 1, 4 * n - 1, 2 * n - 1), (0, n, 3 * n, 2 * n)]
    b.mesh(V, F, dark); b.box((0.76, 0.30, 0.26), (3.36, -0.95, 0.63), C.steel, bevel=0.01); b.box((0.76, 0.34, 0.52), (3.36, -0.66, 0.76), C.steel, bevel=0.01); b.tube([(3.08, -1.0, 0.8), (3.08, -1.0, 1.6), (3.08, -0.7, 1.9)], 0.022, C.brass, 6, mat=METAL)
    # chrome belts
    for z, t in ((1.22, 0.030), (1.80, 0.030), (0.62, 0.022)):
        R = rrect(zx(hx, z), zx(hy, z), 0.5, 4, bx=(D0 - 0.02, D1 + 0.02)); V = [Vector((x, y, z)) for x, y in R]; V = V[1:] + V[:1]; fr_ = frames(V, (0, 0, 1)); loft(b, [[c + N * t * math.sin(TAU * k / 4) + B * t * 0.8 * math.cos(TAU * k / 4) for k in range(4)] for c, (N, B, T) in zip(V, fr_)], C.chrome, mat=METAL)
    tl = math.degrees(math.atan2(zx(hy, 1.86) - zx(hy, 2.62), 0.76)); zc = 2.23; ys = zx(hy, zc) + 0.004; o = rr2(0.86, 0.60, 0.14, 2)
    for s in (-1, 1):
        for k in range(6 if s < 0 else 7):
            x = -2.38 + k * 0.97; window(b, o, (x, s * ys, zc), (-tl, 0, 0 if s < 0 else 180), 0.06, 0.05, C.cream)
        x = -3.42; y = s * (zx(hy, 1.6) + 0.0); rot = (90 * (1 if s < 0 else -1), 0, 0)  # the ball, with one strand escaping along the side
        b.lathe([(0.60, -0.02), (0.60, 0.02), (0.565, 0.035), (0.0, 0.035)], (x, y, 1.62), [C.teal, C.teal, C.teal], rot, 20); b.lathe([(0.49, 0.03), (0.485, 0.06), (0.40, 0.085), (0.22, 0.105), (0, 0.11)], (x, y, 1.62), [C.twine_dark, C.twine_dark, C.twine, C.twine], rot, 16, ROPE)
        for k, (a, q, c) in enumerate(((38, 0.36, C.twine_dark), (38, 0.25, C.twine_light), (38, 0.13, C.cream), (38, 0.01, C.twine_light), (-48, -0.36, C.twine_light), (-48, -0.25, C.cream), (-48, -0.13, C.twine_light), (100, -0.22, C.twine_light), (100, -0.33, C.cream))):
            a = math.radians(a); L = math.sqrt(0.47 ** 2 - q * q); P = []
            for i in range(7): u = -L + 2 * L * i / 6; e = q * (1 + 0.35 * (1 - (u / L) ** 2)); X, Z = math.cos(a) * u - math.sin(a) * e, math.sin(a) * u + math.cos(a) * e; rr = math.hypot(X, Z); P.append((x + X, y + s * (0.108 - 0.05 * (rr / 0.49) ** 2.5 + 0.004 * k), 1.62 + Z))
            b.tube(P, 0.030, c, 3, mat=ROPE)
        P = [(x + 0.42, 0.06, 1.38), (x + 0.75, 0.03, 1.28), (-2.2, 0.03, 1.36), (-1.2, 0.03, 1.285), (0.0, 0.03, 1.35), (1.2, 0.03, 1.285), (2.2, 0.03, 1.36), (2.75, 0.03, 1.50), (2.84, 0.03, 1.62)]; b.tube([(q[0], s * (zx(hy, q[2]) + q[1] * 0.8), q[2]) for q in P], 0.021, C.twine, 5, mat=ROPE, smooth_steps=3)
        label(b, "BIG TANGLE TOURS", 0.29, (-0.12, s * zx(hy, 1.55), 1.425), C.plum, 0.045, (0, 0, 0 if s < 0 else 180), width=5.0)
        for x in (-2.55, 2.2):  # arches
            b.prism([(math.cos(a) * 0.60, math.sin(a) * 0.60) for a in [math.pi * k / 12 for k in range(-1, 14)]], 0.03, (x, s * 1.262, 0.50), C.ink, bevel=0); fender(b, (x, s * 1.20, 0.50), s, 0.58, 0.72, 0.14, -8, 188, C.coral, 10, edge=C.ink)
        for k in range(3): b.box((0.62, 0.03, 0.045), (-3.75, s * 1.275, 0.72 + k * 0.09), C.chrome, bevel=0.008, mat=METAL)
        b.prism(rr2(1.2, 0.36, 0.05, 2), 0.02, (-0.9, s * 1.272, 0.92), shade(C.coral, -0.12), bevel=0.0); b.prism(rr2(1.2, 0.36, 0.05, 2), 0.02, (0.65, s * 1.272, 0.92), shade(C.coral, -0.12), bevel=0.0)
        for x in (-0.9, 0.65): b.box((0.16, 0.03, 0.035), (x, s * 1.285, 1.02), C.chrome, bevel=0.006, mat=METAL)
    # face
    fl = math.degrees(math.atan2(zx(hx, 1.86) - zx(hx, 2.62), 0.76)); X = zx(hx, zc) + 0.006
    for s in (-1, 1): window(b, rr2(0.80, 0.66, 0.16, 2), (X, s * 0.405, zc), (-fl, 0, 90), 0.06, 0.06, C.cream); window(b, rr2(0.74, 0.42, 0.14, 2), (-X, s * 0.40, zc + 0.05), (-fl, 0, -90), 0.06, 0.05, C.cream)
    for s in (-1, 1): b.tube([(X + 0.10, s * 0.10, 1.90), (X + 0.04, s * 0.36, 2.22)], 0.014, C.ink, 4)
    g = (zx(hx, 1.0)); b.prism(rr2(1.00, 0.46, 0.20, 4), 0.06, (g, 0, 0.98), C.chrome, (0, 0, 90), 0.02, METAL); b.prism(rr2(0.90, 0.36, 0.16, 4), 0.05, (g + 0.02, 0, 0.98), C.ink, (0, 0, 90), 0.0)
    for z in (0.86, 0.98, 1.10): b.box((0.03, 0.90 - abs(z - 0.98) * 1.2, 0.045), (g + 0.045, 0, z), C.chrome, bevel=0.01, mat=METAL)
    for s in (-1, 1):
        lamp(b, (g - 0.015, s * 0.80, 1.00), 0.15, deep=0.2); lamp(b, (g - 0.155, s * 1.04, 1.00), 0.115, lens=C.cream, glow=0.5, rot=(0, 90, s * 38), deep=0.2); b.ball(0.06, (zx(hx, 1.5) - 0.02, s * 0.80, 1.52), C.mustard, 8, 5, mat=NEON, glow=0.5)
        b.ball(0.085, (-zx(hx, 1.0) - 0.005, s * 0.72, 1.06), C.tomato, 8, 5, scale=(0.6, 1, 1.4), mat=NEON, glow=0.5)
        b.tube([(4.20, s * 1.0, 2.55), (4.38, s * 1.32, 2.62), (4.42, s * 1.36, 2.40)], 0.018, C.chrome, 5, mat=METAL, smooth_steps=2); b.box((0.05, 0.16, 0.26), (4.42, s * 1.36, 2.28), C.chrome, (0, 0, s * -12), 0.02, mat=METAL)
    b.prism(rrect(0.64, 0.14, 0.05, 2), 0.16, (4.06, 0, 2.83), C.plum, (0, 0, 90), 0.02); label(b, "TWINE!", 0.16, (4.14, 0, 2.75), C.bulb, 0.04, (0, 0, 90), mat=NEON, glow=0.8, width=1.1)
    bumper(b, 4.56, 1.34, 0.55, 0.52, 0.10, 3.8, 1); bumper(b, 4.56, 1.34, 0.55, 0.52, 0.10, 3.8, -1)
    b.prism(rr2(0.44, 0.20, 0.03, 2), 0.03, (4.66, 0, 0.54), C.mustard, (0, 0, 90), 0.005); label(b, "KNOT 1", 0.10, (4.675, 0, 0.49), C.plum, 0.02, (0, 0, 90), width=0.36)
    # roof rack with luggage
    for s in (-1, 1): b.tube([(-2.6, s * 0.62, 3.05), (-2.6, s * 0.62, 3.20), (1.2, s * 0.62, 3.20), (1.2, s * 0.62, 3.05)], 0.024, C.chrome, 5, mat=METAL)
    for x in (-2.6, -1.65, -0.7, 0.25, 1.2): b.tube([(x, -0.62, 3.2), (x, 0.62, 3.2)], 0.02, C.chrome, 5, mat=METAL)
    for s in (-0.3, 0.0, 0.3): b.box((3.9, 0.10, 0.03), (-0.7, s, 3.135), C.wood_light, bevel=0.0, mat=WOOD)
    suitcase(b, (-2.1, -0.15, 3.27), (0.72, 0.55, 0.24), C.teal, (0, 0, 6)); suitcase(b, (-1.25, 0.18, 3.25), (0.62, 0.48, 0.20), C.mustard, (0, 0, -9)); suitcase(b, (-0.45, -0.1, 3.265), (0.60, 0.5, 0.23), C.plum, (0, 0, 4)); b.ball(0.17, (0.25, 0.1, 3.23), C.twine, 10, 7, mat=ROPE); b.cyl(0.10, 0.75, (0.45, -0.32, 3.24), C.tomato, (0, 90, 8), seg=9, mat=KNIT)
    b.paint(weather(0.9, 0.35, 0.05)); b.paint(lit(0.06))
    d = m.part("door", (D1, -zx(hy, 1.3), 0.52)); g_ = 0.018; R = [[(D0 + g_, -zx(hy, z) - 0.012, z), (D1 - g_, -zx(hy, z) - 0.012, z), (D1 - g_, -zx(hy, z) + 0.045, z), (D0 + g_, -zx(hy, z) + 0.045, z)] for z in [0.53] + lv[1:-1] + [2.60]]
    loft(d, R, lambda i, j: [C.coral, C.coral, C.cream, C.cream, C.coral][i]); x = (D0 + D1) / 2; window(d, rr2(0.56, 0.60, 0.12, 3), (x, -ys - 0.012, zc), (-tl, 0, 0), 0.05, 0.04, C.cream); window(d, rr2(0.56, 0.62, 0.12, 3), (x, -zx(hy, 1.2) - 0.014, 1.30), (0, 0, 0), 0.05, 0.035, C.cream)
    d.tube([(D0 + 0.09, -1.30, 1.72), (D0 + 0.09, -1.36, 1.74), (D0 + 0.09, -1.36, 1.88), (D0 + 0.09, -1.30, 1.90)], 0.016, C.brass, 5, mat=METAL); d.paint(weather(0.9, 0.35, 0.05)); d.paint(lit(0.06))
    wheels(m, "wheels_f", 2.2, 0.50, 0.50, 0.28, (-1.17, 1.17), hub=C.coral); wheels(m, "wheels_r", -2.55, 0.50, 0.50, 0.28, (-1.17, 1.17), hub=C.coral)
    done(m, (28, 12))


@model
def grey_car():
    m = Model("grey_car", ao_dist=0.7, smooth=42); b = m.part("body"); G, G2, G3 = mix(C.steel, C.navy, 0.28), mix(C.steel, C.chrome, 0.25), mix(C.iron, C.navy, 0.4)
    S = [(-2.50, 0.26, 0.52, 0.74, 0.10), (-2.42, 0.46, 0.42, 0.90, 0.2), (-2.15, 0.62, 0.36, 1.02, 0.28), (-1.6, 0.74, 0.33, 1.08, 0.22), (-1.0, 0.80, 0.32, 1.08, 0.14), (0.02, 0.80, 0.32, 1.08, 0.12), (0.62, 0.76, 0.32, 1.09, 0.16), (1.05, 0.62, 0.33, 1.10, 0.24), (1.7, 0.46, 0.36, 1.06, 0.24), (2.25, 0.33, 0.40, 1.00, 0.2), (2.42, 0.25, 0.44, 0.95, 0.16)]
    loft(b, [[(x, y, z) for y, z in rrect(w, (z1 - z0) / 2, r, 3, 0, (z0 + z1) / 2, by=((z0 + z1) / 2,))] for x, w, z0, z1, r in S], lambda i, j: G, cap_color=G)
    K = [(1.00, -1.95, 0.72, 0.775, 0.30), (1.10, -1.86, 0.68, 0.765, 0.30), (1.14, -1.80, 0.64, 0.755, 0.30), (1.42, -1.32, 0.40, 0.665, 0.28), (1.52, -1.10, 0.20, 0.58, 0.28), (1.585, -0.86, 0.0, 0.42, 0.26), (1.605, -0.66, -0.2, 0.22, 0.15)]
    loft(b, [[(x, y, z) for x, y in rrect((x1 - x0) / 2, hy, r, 3, (x0 + x1) / 2, 0)] for z, x0, x1, hy, r in K], lambda i, j: G2 if i == 1 else G, cap_color=G); khy = [(k[0], k[3]) for k in K]; kx = [(k[0], k[2]) for k in K]; kb = [(k[0], k[1]) for k in K]
    tl = math.degrees(math.atan2(0.755 - 0.665, 0.28)); zc = 1.28; ys = zx(khy, zc) + 0.003
    W = {"f": [(-0.02, -0.105), (0.50, -0.105), (0.28, 0.105), (-0.02, 0.105)], "r": [(-0.86, -0.105), (-0.10, -0.105), (-0.10, 0.105), (-0.80, 0.105)], "q": [(-1.36, -0.105), (-0.94, -0.105), (-0.88, 0.105), (-1.10, 0.105)]}
    for s in (-1, 1):
        for k, o in W.items():
            if s < 0 and k == "r": continue
            window(b, o if s < 0 else [(-x, z) for x, z in o][::-1], (0, s * ys, zc), (-tl, 0, 0 if s < 0 else 180), 0.028, 0.025, C.chrome, C.ink, METAL)
        # wings: long teardrops over the wheels, joined by the running board
        fender(b, (1.62, s * 0.42, 0.38), s, 0.42, 0.60, 0.54, -12, 186, G, 12, tail=0.52, y_in=0.1, edge=C.ink); fender(b, (-1.55, s * 0.50, 0.38), s, 0.42, 0.60, 0.47, -8, 168, G, 12, tail=0.40, y_in=0.1, edge=C.ink)
        b.prism([(math.cos(a) * 0.47, max(-0.08, math.sin(a) * 0.47)) for a in [math.pi * k / 10 for k in range(11)]], 0.035, (-1.55, s * 0.935, 0.38), shade(G, -0.10), bevel=0.01); b.prism([(math.cos(a) * 0.44, math.sin(a) * 0.44) for a in [math.pi * k / 9 for k in range(10)]], 0.03, (1.62, s * 0.60, 0.38), C.ink, bevel=0)
        b.box((2.0, 0.24, 0.07), (0.08, s * 0.83, 0.315), G3, bevel=0.025); b.box((2.0, 0.02, 0.03), (0.08, s * 0.955, 0.33), C.chrome, bevel=0.006, mat=METAL)
        beam(b, (1.02, s * 0.655, 0.90), (2.34, s * 0.305, 0.83), 0.018, C.chrome, 0.035, 0, METAL); beam(b, (-0.98, s * 0.812, 0.88), (0.98, s * 0.68, 0.90), 0.018, C.chrome, 0.03, 0, METAL) if s > 0 else None
        for k in range(5): t = k / 4; x = 1.18 + t * 0.62; b.box((0.09, 0.03, 0.18), (x, s * (0.585 - t * 0.155), 0.70), G3, (0, 18, s * -14), 0.004)
        lamp(b, (2.16, s * 0.70, 0.86), 0.125, glow=0.55, pod=G, deep=0.34);
        c = Vector((2.16, s * 0.70, 0.86)); R_ = []  # heavy eyelid: the top half of each lamp is hooded, so the car always looks bored
        for q in range(8): a = math.radians(6 + 168 * q / 7); R_.append([c + Vector((x, math.cos(a) * r, math.sin(a) * r)) for x, r in ((-0.07, 0.10), (0.095, 0.10), (0.105, 0.142), (-0.02, 0.152), (-0.10, 0.12))])
        loft(b, R_, G2); b.prism([(math.cos(math.radians(q)) * 0.125, math.sin(math.radians(q)) * 0.125) for q in (22, 50, 90, 130, 158)], 0.02, c + Vector((0.085, 0, 0)), G, (0, 0, 90), 0)
        b.ball(0.05, (-2.42, s * 0.60, 0.78), C.tomato, 8, 5, scale=(0.8, 0.8, 1.5), mat=NEON, glow=0.5); b.tube([(0.55, s * 0.76, 1.06), (0.62, s * 0.86, 1.14)], 0.012, C.chrome, 4, mat=METAL); b.cyl(0.05, 0.025, (0.62, s * 0.88, 1.17), C.chrome, (0, -90, 0), seg=8, bevel=0.005, mat=METAL)
    b.box((1.15, 1.30, 0.06), (1.72, 0, 0.83), G, bevel=0.0); b.box((1.0, 1.36, 0.06), (-1.75, 0, 0.83), G, bevel=0.0)
    # split windscreen, rear slit
    fl = math.degrees(math.atan2(zx(kx, 1.14) - zx(kx, 1.42), 0.28)); X = zx(kx, zc) + 0.004
    for s in (-1, 1): window(b, [(-0.205, -0.12), (0.205, -0.12), (0.19, 0.12), (-0.19, 0.12)], (X, s * 0.215, zc), (-fl, 0, 90), 0.026, 0.025, C.chrome, C.ink, METAL)
    fb = math.degrees(math.atan2(zx(kb, 1.42) - zx(kb, 1.14), 0.28)); window(b, rr2(0.52, 0.20, 0.08, 3), (zx(kb, zc) - 0.004, 0, zc), (-fb, 0, -90), 0.026, 0.025, C.chrome, C.ink, METAL)
    # the grille: tall, narrow, too many teeth
    o = [(-0.14, 0.36), (0.14, 0.36), (0.22, 0.62), (0.22, 0.88), (0.11, 1.01), (-0.11, 1.01), (-0.22, 0.88), (-0.22, 0.62)]; b.prism(o, 0.10, (2.44, 0, 0), C.chrome, (0, -4, 90), 0.02, METAL); b.prism([(x * 0.80, 0.69 + (z - 0.69) * 0.86) for x, z in o], 0.04, (2.485, 0, 0), C.ink, (0, -4, 90), 0)
    for k in range(7): y = -0.138 + k * 0.046; h = 0.50 - abs(y) * 1.0; b.box((0.035, 0.018, h), (2.515 - (0.0), y, 0.675 + 0.0), C.chrome, (0, -4, 0), 0.004, mat=METAL)
    # a long needle for a mascot, thread and all
    b.tube([(1.95, 0, 1.05), (2.30, 0, 1.115), (2.66, 0, 1.155)], [0.022, 0.018, 0.004], C.chrome, 6, mat=METAL); b.tube([(1.95 + 0.07 * math.cos(a), 0, 1.06 + 0.03 * math.sin(a)) for a in [TAU * k / 8 for k in range(8)]], 0.010, C.chrome, 4, closed=True, mat=METAL); b.tube([(1.94, 0, 1.07), (1.75, 0.03, 1.12), (1.5, -0.02, 1.10), (1.25, 0.02, 1.125)], 0.009, C.tomato, 4, mat=ROPE, smooth_steps=3)
    bumper(b, 2.64, 0.94, 0.34, 0.40, 0.055, 2.2, 1, h=1.5); bumper(b, 2.62, 0.90, 0.34, 0.42, 0.055, 2.2, -1, h=1.5)
    for s in (-1, 1): b.box((0.08, 0.07, 0.24), (2.66, s * 0.36, 0.42), C.chrome, bevel=0.03, mat=METAL); b.box((0.08, 0.07, 0.22), (-2.64, s * 0.36, 0.44), C.chrome, bevel=0.03, mat=METAL)
    b.prism(rr2(0.42, 0.14, 0.02, 2), 0.02, (-2.69, 0, 0.45), C.cream, (0, 0, -90), 0.004); label(b, "WARP", 0.09, (-2.70, 0, 0.405), C.navy, 0.02, (0, 0, -90), width=0.34); b.box((3.9, 1.2, 0.12), (0, 0, 0.32), C.ink, bevel=0.0)
    b.prism([(-0.93, 0.40), (-0.06, 0.40), (-0.06, 1.06), (-0.93, 1.06)], 0.02, (0, -0.800, 0), C.ink, bevel=0); V = [(-0.84, -zx(khy, 1.16) - 0.006, 1.16), (-0.10, -zx(khy, 1.16) - 0.006, 1.16), (-0.10, -zx(khy, 1.40) - 0.006, 1.40), (-0.78, -zx(khy, 1.40) - 0.006, 1.40)]; b.mesh(V, [(0, 1, 2, 3)], C.ink)
    for s in (-1, 1): b.box((0.014, 0.012, 0.64), (0.62, s * 0.765, 0.73), G3, bevel=0); b.box((0.10, 0.03, 0.025), (0.06, s * 0.822, 0.93), C.chrome, bevel=0.005, mat=METAL)
    b.paint(weather(0.5, 0.22, 0.04)); b.paint(lit(0.12))
    d = m.part("door", (-0.94, -0.83, 0.40)); d.prism([(-0.94, 0.385), (-0.05, 0.385), (-0.05, 1.075), (-0.94, 1.075)], 0.05, (0, -0.812, 0), G, bevel=0.016); d.box((0.11, 0.035, 0.028), (-0.15, -0.85, 0.93), C.chrome, bevel=0.006, mat=METAL); d.box((0.89, 0.02, 0.03), (-0.495, -0.845, 0.875), C.chrome, bevel=0.004, mat=METAL)
    window(d, [(-0.88, -0.14), (-0.08, -0.14), (-0.08, 0.115), (-0.81, 0.115)], (0, -ys - 0.012, zc), (-tl, 0, 0), 0.038, 0.03, G, C.ink, PAINT); d.paint(weather(0.5, 0.22, 0.04)); d.paint(lit(0.12))
    kw = dict(hub=G3, wall=C.paper, cap=C.chrome, seg=16); wheels(m, "wheels_f", 1.62, 0.38, 0.38, 0.20, (-0.79, 0.79), **kw); wheels(m, "wheels_r", -1.55, 0.38, 0.38, 0.20, (-0.79, 0.79), **kw)
    done(m, (28, 12))


@model
def cherry_picker():
    m = Model("cherry_picker", ao_dist=0.8, smooth=40); b = m.part("body"); T, K_ = C.tomato, C.cream
    S = [(0.42, 0.72, 2.00, 0.84, 0.22), (0.52, 0.70, 2.05, 0.90, 0.25), (1.04, 0.70, 2.08, 0.92, 0.25), (1.12, 0.71, 2.07, 0.915, 0.25), (1.66, 0.76, 1.90, 0.83, 0.26), (1.80, 0.83, 1.80, 0.74, 0.26), (1.87, 0.98, 1.64, 0.56, 0.2)]
    loft(b, [[(x, y, z) for x, y in rrect((x1 - x0) / 2, hy, r, 3, (x0 + x1) / 2, 0)] for z, x0, x1, hy, r in S], lambda i, j: [T, T, K_, K_, K_, K_][i], cap_color=K_); hy = [(s[0], s[3]) for s in S]; fx = [(s[0], s[2]) for s in S]
    zc = 1.40; tl = math.degrees(math.atan2(0.085, 0.54)); fl = math.degrees(math.atan2(0.17, 0.54)); X = zx(fx, zc) + 0.004; ys = zx(hy, zc) + 0.004
    window(b, rr2(1.16, 0.44, 0.12, 3), (X, 0, zc), (-fl, 0, 90), 0.05, 0.05, C.cream)
    for s in (-1, 1):
        rz = 0 if s < 0 else 180; window(b, rr2(0.66, 0.40, 0.10, 3), (1.33, s * ys, zc), (-tl, 0, rz), 0.045, 0.04, C.cream); b.prism(rr2(0.80, 0.50, 0.06, 2), 0.02, (1.30, s * 0.915, 0.80), mix(T, C.plum, 0.12), bevel=0.0); b.box((0.12, 0.035, 0.03), (1.02, s * 0.935, 0.96), C.chrome, bevel=0.006, mat=METAL)
        lamp(b, (2.06, s * 0.60, 0.82), 0.12, deep=0.12); b.ball(0.045, (2.05, s * 0.60, 1.0), C.mustard, 7, 4, scale=(0.6, 1, 1), mat=NEON, glow=0.5); b.tube([(1.82, s * 0.80, 1.58), (1.95, s * 0.98, 1.60), (1.96, s * 1.0, 1.46)], 0.013, C.iron, 4, mat=METAL); b.box((0.03, 0.10, 0.18), (1.96, s * 1.0, 1.40), C.iron, bevel=0.012)
        for x in (1.36, -1.32): fender(b, (x, s * 0.62, 0.38), s, 0.43, 0.54, 0.37, -14, 194, K_ if x > 0 else T, 10, edge=C.ink); b.prism([(math.cos(a) * 0.45, math.sin(a) * 0.45) for a in [math.pi * k / 10 for k in range(-1, 12)]], 0.03, (x, s * (0.905 if x > 0 else 0.66), 0.38), C.ink, bevel=0)
        # tool lockers
        b.box((0.62, 0.34, 0.50), (-0.28, s * 0.76, 0.86), T, bevel=0.03); b.box((0.50, 0.04, 0.38), (-0.28, s * 0.925, 0.86), K_, bevel=0.015); b.box((0.14, 0.03, 0.03), (-0.28, s * 0.95, 0.94), C.chrome, bevel=0.005, mat=METAL); b.box((0.86, 0.34, 0.24), (-1.62, s * 0.76, 1.02), T, bevel=0.03); b.box((0.72, 0.04, 0.15), (-1.62, s * 0.925, 1.02), K_, bevel=0.012); b.box((0.14, 0.03, 0.025), (-1.62, s * 0.95, 1.04), C.chrome, bevel=0.005, mat=METAL)
        for x in (0.28, -0.72):  # stabiliser jacks, folded up
            b.box((0.16, 0.14, 0.62), (x, s * 0.90, 0.74), C.mustard, bevel=0.02); b.cyl(0.045, 0.24, (x, s * 0.90, 0.24), C.chrome, seg=7, bevel=0, mat=METAL); b.cyl(0.12, 0.05, (x, s * 0.90, 0.20), C.iron, seg=9, bevel=0.012)
            for k in range(2): b.box((0.17, 0.15, 0.07), (x, s * 0.90, 0.62 + k * 0.2), C.ink, (0, 0, 0), 0)
    b.box((2.84, 1.30, 0.20), (-0.66, 0, 0.62), C.iron, bevel=0.02); b.box((2.80, 1.24, 0.05), (-0.67, 0, 0.75), C.steel, bevel=0.01, mat=METAL)
    b.box((0.10, 1.84, 0.26), (-2.06, 0, 0.60), K_, bevel=0.02)
    for k in range(7): b.prism([(-0.09, -0.13), (0.02, -0.13), (0.10, 0.13), (-0.01, 0.13)], 0.02, (-2.112, -0.78 + k * 0.26, 0.60), T, (0, 0, -90), 0)
    for s in (-1, 1): b.box((0.05, 0.16, 0.09), (-2.12, s * 0.80, 0.82), C.tomato, bevel=0.015, mat=NEON, glow=0.5)
    b.lathe([(0.52, 0.76), (0.50, 0.86), (0.43, 0.92), (0.41, 1.30), (0.46, 1.36), (0.46, 1.48), (0.0, 1.50)], (0, 0, 0), [C.iron, C.iron, K_, C.mustard, C.mustard, C.iron], seg=18)
    for k in range(9): a = TAU * k / 9; b.box((0.07, 0.03, 0.10), (math.cos(a) * 0.455, math.sin(a) * 0.455, 1.42), C.ink, (0, 18, math.degrees(a) + 90), 0)
    bumper(b, 2.12, 0.96, 0.28, 0.46, 0.06, 1.8, 1, C.cream); b.prism(rr2(0.86, 0.20, 0.08, 3), 0.04, (2.07, 0, 0.82), C.ink, (0, 0, 90), 0.01)
    for k in range(5): b.box((0.03, 0.05, 0.15), (2.095, -0.30 + k * 0.15, 0.82), C.chrome, bevel=0.008, mat=METAL)
    b.lathe([(0, 0), (0.10, 0), (0.095, 0.03), (0.075, 0.035), (0.07, 0.13), (0.04, 0.17), (0, 0.175)], (1.30, 0.40, 1.86), [C.iron, C.iron, C.iron, C.mustard, C.mustard, C.mustard], seg=10, mat=NEON, glow=0.5)
    for k, x in enumerate((-1.35, -1.72)): b.lathe([(0.15, 0), (0.15, 0.02), (0.10, 0.03), (0.075, 0.14), (0.055, 0.24), (0.028, 0.36), (0, 0.37)], (x, 0.22 - 0.1 * k, 0.775), [C.iron, C.tomato, C.tomato, C.cream, C.tomato, C.tomato], seg=9)
    coil(b, (-1.25, -0.28, 0.78), 0.20, 0.045, C.twine, 3, 12); b.cyl(0.13, 0.22, (-1.75, -0.30, 0.78), C.teal, r2=0.16, seg=9, mat=METAL)
    b.paint(weather(0.6, 0.35, 0.05)); b.paint(lit(0.07))
    t = m.part("turret", (0, 0, 1.5), "body"); t.lathe([(0.0, 1.50), (0.40, 1.505), (0.42, 1.53), (0.40, 1.60), (0.0, 1.61)], (0, 0, 0), [C.iron, C.steel, C.steel, T], seg=16, mat=METAL)
    for s in (-1, 1): t.prism([(-0.30, 1.58), (0.30, 1.58), (0.20, 1.96), (0.12, 2.06), (-0.12, 2.06), (-0.20, 1.96)], 0.08, (0, s * 0.345, 0), T, bevel=0.02); t.cyl(0.10, 0.05, (0, s * 0.385, 1.90), C.chrome, (90 * -s, 0, 0), seg=10, bevel=0.01, mat=METAL)
    t.box((0.26, 0.40, 0.30), (-0.42, 0, 1.76), K_, bevel=0.03); t.box((0.04, 0.26, 0.03), (-0.555, 0, 1.82), C.ink, bevel=0); t.box((0.04, 0.26, 0.03), (-0.555, 0, 1.74), C.ink, bevel=0)
    a = m.part("boom_a", (0, 0, 1.9), "turret"); a.cyl(0.07, 0.56, (0, -0.28, 1.9), C.chrome, (-90, 0, 0), seg=10, bevel=0.0, mat=METAL)
    R = [(1.74, 0.12), (1.90, 0.19), (2.6, 0.23), (4.4, 0.21), (6.75, 0.18), (7.0, 0.14), (7.07, 0.08)]
    for s in (-1, 1): loft(a, [[(-w, s * 0.25 - 0.065, z), (w, s * 0.25 - 0.065, z), (w, s * 0.25 + 0.065, z), (-w, s * 0.25 + 0.065, z)] for z, w in R], lambda i, j: T); a.box((0.16, 0.02, 4.0), (0, s * 0.32, 4.4), shade(T, -0.14), bevel=0); a.cyl(0.15, 0.05, (0, s * 0.315, 6.90), C.chrome, (90 * -s, 0, 0), seg=10, bevel=0.01, mat=METAL)
    for k in range(6): z = 2.45 + k * 0.78; a.box((0.06, 0.40, 0.09), (-0.18, 0, z), K_, bevel=0.012); beam(a, (-0.18, -0.2 * (-1) ** k, z + 0.05), (-0.18, 0.2 * (-1) ** k, z + 0.73), 0.035, C.iron, 0.05, 0, METAL, up=(1, 0, 0)) if k < 5 else None
    a.cyl(0.065, 1.5, (-0.36, 0, 2.15), C.steel, (0, 0, 0), seg=8, bevel=0.01, mat=METAL); a.cyl(0.035, 1.0, (-0.36, 0, 3.6), C.chrome, seg=7, bevel=0, mat=METAL); a.box((0.26, 0.16, 0.10), (-0.28, 0, 4.58), C.iron, bevel=0.015); a.box((0.26, 0.16, 0.10), (-0.28, 0, 2.15), C.iron, bevel=0.015)
    for s in (-1,): label(a, "CAREFUL", 0.13, (0.065, s * 0.33, 3.0), K_, 0.02, (0, -90, 0) if s < 0 else (0, 90, 180))
    e = m.part("boom_b", (0, 0, 6.9), "boom_a"); e.cyl(0.11, 0.30, (0, -0.15, 6.9), C.iron, (-90, 0, 0), seg=10, bevel=0.015, mat=METAL)
    R = [(6.72, 0.10, 0.11), (6.84, 0.16, 0.14), (7.6, 0.18, 0.15), (9.6, 0.15, 0.135), (9.62, 0.125, 0.115), (11.42, 0.11, 0.10), (11.62, 0.06, 0.06)]
    loft(e, [[(-w, -d, z), (w, -d, z), (w, d, z), (-w, d, z)] for z, w, d in R], lambda i, j: [K_, K_, K_, K_, C.chrome, C.chrome][i]); e.box((0.36, 0.32, 0.12), (0, 0, 9.58), C.iron, bevel=0.02)
    for k in range(5): e.prism([(-0.182 + 0.004 * k, 7.75 + k * 0.30), (0.182 - 0.004 * k, 7.95 + k * 0.30), (0.182 - 0.004 * k, 8.09 + k * 0.30), (-0.182 + 0.004 * k, 7.89 + k * 0.30)], 0.312 - 0.003 * k, (0, 0, 0), T, bevel=0)
    e.tube([(-0.16, 0, 7.0), (-0.19, 0.0, 8.2), (-0.17, 0, 9.3), (-0.20, 0, 10.4), (-0.12, 0, 11.4)], 0.018, C.ink, 5, smooth_steps=2)
    p = m.part("platform", (0, 0, 11.9), "boom_b"); w = 0.80; p.lathe([(0.0, 11.50), (0.10, 11.50), (0.13, 11.56), (0.13, 11.66), (0.30, 11.80), (0.0, 11.80)], (0, 0, 0), [C.iron, C.iron, C.mustard, C.iron, C.iron], seg=12, mat=METAL)
    p.box((1.60, 1.60, 0.09), (0, 0, 11.855), C.iron, bevel=0.02)
    for k in range(8): p.box((0.185, 1.50, 0.02), (-0.69 + k * 0.197, 0, 11.892), C.wood_light if k % 2 else shade(C.wood_light, -0.1), bevel=0.004, mat=WOOD)
    for x in (-1, 1):
        for y in (-1, 1): p.tube([(x * 0.77, y * 0.77, 11.86), (x * 0.77, y * 0.77, 12.88)], 0.032, T, 7); p.ball(0.045, (x * 0.77, y * 0.77, 12.90), C.mustard, 7, 5)
    zt = 12.87; p.tube([(-0.77, -0.77, zt), (-0.77, 0.77, zt), (0.77, 0.77, zt), (0.77, -0.77, zt)], 0.034, T, 7); p.tube([(-0.77, -0.77, zt - 0.33), (-0.77, 0.77, zt - 0.33), (0.77, 0.77, zt - 0.33), (0.77, -0.77, zt - 0.33)], 0.022, T, 6)
    for rot in (0, 90, 180, 270):
        M = _rot3((0, 0, rot)); n = 6; p.box((1.54, 0.035, 0.05), M @ Vector((0, -0.775, 12.275)) , C.mustard if rot == 0 else T, (0, 0, rot), 0.012)
        for k in range(n): p.box((1.50 / n, 0.024, 0.34), M @ Vector((-0.75 + 1.5 * (k + 0.5) / n, -0.775, 12.08)), (K_ if k % 2 else T) if rot else (C.ink if k % 2 else C.mustard), (0, 0, rot), 0)
    c = Vector((0.70, 0.10, 12.86)); p.box((0.20, 0.34, 0.20), c, C.mustard, (0, -18, 0), 0.025); M = _rot3((0, -18, 0)); up = M @ Vector((0, 0, 1))
    for k, (y, col) in enumerate(((-0.10, C.tomato), (0.0, C.teal))): p.cyl(0.03, 0.03, c + M @ Vector((0.04, y, 0.10)), col, (0, -18, 0), seg=8, bevel=0.006, mat=NEON, glow=0.35)
    p.tube([c + M @ Vector((-0.02, 0.10, 0.10)), c + M @ Vector((-0.05, 0.10, 0.22))], 0.012, C.chrome, 5, mat=METAL); p.ball(0.03, c + M @ Vector((-0.055, 0.10, 0.235)), C.ink, 8, 5); p.tube([c + Vector((0.05, 0, -0.1)), (0.74, 0.05, 12.4), (0.70, 0.0, 11.95)], 0.014, C.ink, 4, smooth_steps=2)
    p.lathe([(0, 0), (0.10, 0), (0.13, 0.20), (0.14, 0.21), (0.11, 0.2), (0, 0.16)], (-0.58, 0.58, 11.90), C.teal, seg=9, mat=METAL); coil(p, (0.52, 0.56, 11.90), 0.14, 0.032, C.twine, 2, 10)
    p.paint(lit(0.06)); kw = dict(hub=C.cream, seg=14, bolts=5); wheels(m, "wheels_f", 1.36, 0.38, 0.38, 0.24, (-0.86, 0.86), **kw); wheels(m, "wheels_r", -1.32, 0.38, 0.38, 0.24, (-0.86, 0.86), **kw)
    done(m, (28, 8))

def shears(p, at, L, c, rot=(0, 0, 0)):
    """Big tailor's shears, standing on their points, flat against -Y. at = the screw."""
    for s in (-1, 1):
        p.prism([(x * L, z * L) for x, z in (((-0.05, 0.10), (0.0, -0.55), (0.05, -0.52), (0.07, 0.05), (0.02, 0.14)) if s > 0 else ((-0.07, 0.05), (-0.05, -0.52), (0.0, -0.55), (0.05, 0.10), (-0.02, 0.14)))], 0.018, off(at, rot, (0, 0.01 * s, 0)), C.chrome, rot, 0.0, METAL)
        M = _rot3(rot); Q = [Vector(at) + M @ Vector((s * L * x, 0, L * z)) for x, z in ((0.0, 0.08), (0.07, 0.17), (0.20, 0.22), (0.24, 0.34), (0.15, 0.43), (0.05, 0.35), (0.06, 0.2))]; p.tube(Q, L * 0.032, c, 5)
    p.cyl(L * 0.035, 0.03, off(at, rot, (0, 0.01, 0.02)), C.brass, (90 + rot[0], rot[1], rot[2]), seg=6, bevel=0, mat=METAL)


def rake(p, a, b, c, w=0.34):
    """Garden rake from the foot of the handle a to the head b."""
    a, b = Vector(a), Vector(b); T = (b - a).normalized(); p.tube([a, b], 0.018, C.wood_light, 5, mat=WOOD); S = T.cross(Vector((0, 1, 0))).normalized(); U = S.cross(T); beam(p, b - S * w / 2, b + S * w / 2, 0.035, c, 0.045, 0, METAL, up=T)
    for k in range(6): q = b + S * (-w / 2 + w * (k + 0.5) / 6); p.mesh([q - S * 0.012 - T * 0.01, q + S * 0.012 - T * 0.01, q + T * 0.012, q - U * 0.12], [(0, 1, 2), (1, 0, 3), (2, 1, 3), (0, 2, 3)], c, mat=METAL)


def safety_pin(p, at, L, rot=(0, 0, 0)):
    M = _rot3(rot); P = [(0.0, -0.42), (-0.11, -0.46), (-0.12, -0.36), (-0.10, 0.38), (0.0, 0.46), (0.10, 0.38), (0.10, -0.30)]; p.tube([Vector(at) + M @ Vector((x * L, 0, z * L)) for x, z in P], 0.022 * L / 0.6, C.chrome, 5, mat=METAL); p.prism(rr2(0.30 * L, 0.16 * L, 0.06 * L, 2), 0.06 * L, Vector(at) + M @ Vector((0, 0, 0.42 * L)), C.mustard, rot, 0)


def till(p, at):
    x, y, z = at; p.prism([(-0.16, 0.0), (0.16, 0.0), (0.16, 0.30), (0.08, 0.36), (0.0, 0.33), (-0.13, 0.14), (-0.16, 0.13)], 0.36, (x, y, z), C.tomato, (0, 0, 90), 0.012); p.box((0.40, 0.36, 0.04), (x, y, z + 0.02), C.wood_dark, bevel=0.01, mat=WOOD)
    for i in range(3):
        for j in range(4): t = (i + 0.5) / 3; p.box((0.045, 0.04, 0.03), (x - 0.105 + j * 0.07, y - 0.13 + 0.13 * t, z + 0.14 + 0.19 * t + 0.01), C.cream if j < 3 else C.mustard, (55, 0, 0), 0)
    p.box((0.30, 0.10, 0.16), (x, y + 0.06, z + 0.43), C.brass, bevel=0.02, mat=METAL); p.box((0.25, 0.02, 0.10), (x, y + 0.008, z + 0.43), C.ink, bevel=0); [p.box((0.032, 0.012, 0.055), (x - 0.07 + q * 0.07, y - 0.005, z + 0.43), C.bulb, bevel=0, mat=NEON, glow=0.6) for q in range(3)]; p.box((0.30, 0.02, 0.06), (x, y - 0.165, z + 0.075), C.brass, bevel=0.006, mat=METAL)
    p.tube([(x + 0.18, y + 0.04, z + 0.2), (x + 0.24, y + 0.04, z + 0.2), (x + 0.24, y - 0.04, z + 0.36)], 0.012, C.chrome, 4, mat=METAL); p.ball(0.025, (x + 0.24, y - 0.04, z + 0.37), C.ink, 6, 4)


@model
def hank_truck():
    m = Model("hank_truck", ao_dist=0.8, smooth=40, ao=0.62); b = m.part("body"); Y = 1.35; MI, MD, CR = C.mint, mix(C.mint, C.teal, 0.42), C.cream
    # ---- the old pickup, nose to +X
    S = [(0.50, 0.60, 1.98, 0.84, 0.18), (0.62, 0.56, 2.02, 0.91, 0.2), (1.28, 0.56, 2.02, 0.94, 0.2), (1.36, 0.58, 2.00, 0.92, 0.2), (1.94, 0.68, 1.80, 0.79, 0.26), (2.10, 0.79, 1.67, 0.68, 0.28), (2.18, 0.95, 1.50, 0.52, 0.26), (2.205, 1.12, 1.33, 0.32, 0.2)]
    loft(b, [[(x, Y + y, z) for x, y in rrect((x1 - x0) / 2, hy, r, 3, (x0 + x1) / 2, 0)] for z, x0, x1, hy, r in S], lambda i, j: MI if i < 2 else CR, cap_color=CR); hy = [(q[0], q[3]) for q in S]; fx = [(q[0], q[2]) for q in S]
    H = [(1.90, 0.74, 0.55, 1.33, 0.26), (2.35, 0.64, 0.55, 1.33, 0.30), (2.85, 0.50, 0.57, 1.26, 0.30), (3.06, 0.40, 0.62, 1.17, 0.26), (3.14, 0.28, 0.70, 1.06, 0.18)]
    loft(b, [[(x, Y + y, z) for y, z in rrect(w, (z1 - z0) / 2, r, 3, 0, (z0 + z1) / 2)] for x, w, z0, z1, r in H], MI, cap_color=MI); b.tube([(1.95, Y, 1.345), (2.4, Y, 1.345), (2.88, Y, 1.268), (3.06, Y, 1.18)], 0.025, C.chrome, 5, mat=METAL)
    zc, tl, fl = 1.65, math.degrees(math.atan2(0.13, 0.58)), math.degrees(math.atan2(0.20, 0.58)); window(b, rr2(1.24, 0.40, 0.12, 2), (zx(fx, zc) + 0.004, Y, zc), (-fl, 0, 90), 0.05, 0.05, MI); b.box((0.04, 0.05, 0.42), (zx(fx, zc) + 0.02, Y, zc), MI, (0, -fl, 0), 0.01)
    for s in (-1, 1):
        rz = 0 if s < 0 else 180; window(b, rr2(0.74, 0.40, 0.11, 2), (1.25, Y + s * (zx(hy, zc) + 0.004), zc), (-tl, 0, rz), 0.045, 0.04, MI); b.prism(rr2(0.90, 0.62, 0.08, 2), 0.02, (1.22, Y + s * 0.935, 0.95), mix(MI, C.teal, 0.12), bevel=0); b.box((0.14, 0.04, 0.035), (0.90, Y + s * 0.955, 1.16), C.chrome, bevel=0.008, mat=METAL)
        fender(b, (2.35, Y + s * 0.42, 0.42), s, 0.47, 0.64, 0.56, -18, 190, MD, 9, tail=0.30, y_in=0.1, edge=C.ink); fender(b, (-1.95, Y + s * 0.55, 0.42), s, 0.47, 0.63, 0.45, -10, 190, MD, 9, tail=0.05, y_in=0.1, edge=C.ink); b.prism([(math.cos(a) * 0.49, math.sin(a) * 0.49) for a in [math.pi * k / 9 for k in range(10)]], 0.03, (2.35, Y + s * 0.62, 0.42), C.ink, bevel=0)
        b.box((2.7, 0.30, 0.07), (0.35, Y + s * 0.86, 0.46), CR, bevel=0.02); lamp(b, (2.86, Y + s * 0.70, 0.98), 0.14, pod=MD, deep=0.26, glow=0.6); wheel(b, (2.35, Y + s * 0.80, 0.42), 0.42, 0.26, s, hub=C.tomato, seg=13); wheel(b, (-1.95, Y + s * 0.82, 0.42), 0.42, 0.26, s, hub=C.tomato, seg=13)
        b.prism([(math.cos(math.pi / 2 + k * math.pi / 5) * (0.20 if k % 2 == 0 else 0.085), math.sin(math.pi / 2 + k * math.pi / 5) * (0.20 if k % 2 == 0 else 0.085)) for k in range(10)], 0.02, (1.22, Y + s * 0.95, 0.90), CR, bevel=0)
    b.prism([(-0.30, 0.60), (0.30, 0.60), (0.36, 0.80), (0.28, 1.10), (-0.28, 1.10), (-0.36, 0.80)], 0.08, (3.12, Y, 0), CR, (0, 0, 90), 0.02)
    for k in range(6): b.box((0.05, 0.05, 0.40 - 0.03 * abs(k - 2.5)), (3.16, Y - 0.225 + k * 0.09, 0.85), C.iron, bevel=0.01, mat=METAL)
    b.tube([(3.02, Y - 0.98, 0.46), (3.20, Y - 0.72, 0.46), (3.22, Y, 0.46), (3.20, Y + 0.72, 0.46), (3.02, Y + 0.98, 0.46)], 0.065, C.chrome, 7, mat=METAL); b.prism(rr2(0.40, 0.16, 0.02, 2), 0.02, (3.23, Y, 0.60), C.mustard, (0, 0, 90), 0)
    # bed
    b.box((3.62, 1.86, 0.22), (-1.30, Y, 0.69), MI, bevel=0.03); b.box((3.64, 1.88, 0.05), (-1.30, Y, 0.655), CR, bevel=0.01); b.box((3.4, 0.9, 0.22), (-1.2, Y, 0.50), C.iron, bevel=0.02); plank(b, (3.58, 1.80, 0.04), (-1.30, Y, 0.80), C.wood, bevel=0.005)
    b.box((3.62, 0.07, 0.46), (-1.30, Y + 0.91, 1.02), MI, bevel=0.02); b.box((3.64, 0.10, 0.07), (-1.30, Y + 0.91, 1.25), CR, bevel=0.02)
    for s in (-0.62, 0.62): b.box((0.05, 0.14, 0.10), (-3.13, Y + s, 0.95), C.tomato, bevel=0.012, mat=NEON, glow=0.45)
    b.box((0.08, 1.76, 0.44), (-3.10, Y, 1.0), MI, bevel=0.02); b.box((0.03, 1.2, 0.24), (-3.145, Y, 1.0), CR, bevel=0.008); label(b, "AS IS", 0.16, (-3.158, Y, 0.92), C.tomato, 0.03, (0, 0, -90), width=1.1)
    # ---- the shop on the bed
    X0, X1 = -3.02, 0.42; inside = [C.teal, shade(C.teal, -0.10), shade(C.teal, 0.06)]
    for k in range(10): w = (X1 - X0) / 10; plank(b, (w - 0.008, 0.05, 1.50), (X0 + w * (k + 0.5), Y + 0.86, 2.0), inside[k % 3], bevel=0)
    for x in (X0, X1):
        for k in range(4): plank(b, (0.05, 0.235, 1.90), (x, Y + 0.02 + 0.24 * k, 1.78), inside[(k + 1) % 3], bevel=0)
        for y in (0.50, Y + 0.86): plank(b, (0.11, 0.11, 2.0), (x, y, 1.78), CR, bevel=0.018)
    b.box((3.84, 2.10, 0.10), (-1.30, Y - 0.02, 2.80), CR, (1.2, 0, 0), 0.025); b.box((3.92, 2.18, 0.06), (-1.30, Y - 0.02, 2.87), MI, (1.2, 0, 0), 0.02); plank(b, (3.46, 0.07, 0.12), (-1.30, 0.50, 2.69), CR, bevel=0.015)
    flap = 0.06; plank(b, (3.42, 0.60, 0.06), (-1.30, 0.10, 0.83), C.wood_light, bevel=0.015); b.box((3.46, 0.05, 0.11), (-1.30, -0.20, 0.82), MI, bevel=0.015)
    for x in (X0 + 0.12, X1 - 0.12): b.tube([(x, -0.17, 0.87), (x, 0.46, 1.52)], 0.012, C.brass, 4, mat=METAL)
    shelves = [(1.22, 0.92, 0.42, C.wood_light), (1.66, 1.48, 0.44, C.wood), (2.14, 1.88, 0.40, C.wood_light)]
    for z, y, d, c in shelves: plank(b, (3.38, d, 0.045), (-1.30, y, z), c, bevel=0.01); b.box((3.38, 0.02, 0.085), (-1.30, y - d / 2 - 0.005, z - 0.005), MI, bevel=0.006)
    b.box((3.36, 0.02, 0.40), (-1.30, 0.74, 1.02), inside[1], bevel=0); b.box((3.36, 0.02, 0.40), (-1.30, 1.28, 1.44), inside[1], bevel=0)
    # goods: fold-out shelf (z 0.86)
    z = 0.86; yarn = [C.tomato, C.mustard, C.pink, C.mint, C.coral, C.plum, C.cream]
    basket(b, (-2.62, 0.12, z), 0.20, 0.20, C.twine, fill=[C.tomato, C.cream, C.mustard, C.pink, C.coral]); basket(b, (-0.12, 0.12, z), 0.20, 0.20, C.twine, fill=[C.plum, C.mint, C.cream, C.coral, C.mustard]); coil(b, (-2.06, 0.14, z), 0.17, 0.055, C.twine_light, 2, 11); coil(b, (-1.56, 0.12, z), 0.18, 0.06, C.cactus, 2, 11, PAINT)
    b.box((0.46, 0.24, 0.18), (-1.02, 0.13, z + 0.09), C.tomato, (0, 0, 4), 0.02, mat=METAL); b.prism([(-0.23, 0), (0.23, 0), (0.17, 0.08), (-0.17, 0.08)], 0.23, (-1.02, 0.13, z + 0.185), shade(C.tomato, -0.15), (0, 0, 4), 0.01, METAL); b.tube([(-1.10, 0.13, z + 0.26), (-1.10, 0.13, z + 0.32), (-0.94, 0.13, z + 0.32), (-0.94, 0.13, z + 0.26)], 0.013, C.chrome, 5, mat=METAL); b.cyl(0.07, 0.17, (-0.56, 0.06, z), C.mustard, seg=9, bevel=0.01, mat=METAL); b.cyl(0.07, 0.17, (-0.48, 0.22, z), C.teal, seg=9, bevel=0.01, mat=METAL)
    z = 1.245  # first step: shears, cans, a lantern
    for k, c in enumerate((C.tomato, C.mustard)): shears(b, (-2.62 + k * 0.42, 0.98, z + 0.26), 0.46, c, (-10, 0, 0))
    for k, c in enumerate((C.coral, C.cream, C.plum)): b.lathe([(0, 0), (0.085, 0), (0.085, 0.15), (0.092, 0.155), (0.092, 0.175), (0, 0.175)], (-1.78 + k * 0.205, 0.92 + 0.03 * (k % 2), z), [c, c, C.chrome, C.chrome, C.chrome], seg=9, mat=METAL)
    for k, c in enumerate((C.pink, C.mustard, C.tomato)): q = (-0.98 + k * 0.2, 0.92, z); b.lathe([(0, 0), (0.075, 0), (0.085, 0.03), (0.085, 0.15), (0.06, 0.18)], q, mix(c, C.white, 0.35), seg=8, mat=GLASS); b.cyl(0.066, 0.035, (q[0], q[1], z + 0.175), C.brass, seg=8, bevel=0, mat=METAL)
    for q in (-0.20, 0.10): b.lathe([(0, 0), (0.08, 0), (0.07, 0.04), (0.045, 0.05)], (q, 0.94, z), C.teal, seg=8, mat=METAL); b.ball(0.06, (q, 0.94, z + 0.11), C.bulb, 8, 5, scale=(1, 1, 1.2), mat=NEON, glow=0.8); b.lathe([(0.065, 0.17), (0.07, 0.185), (0.03, 0.23), (0, 0.235)], (q, 0.94, z), C.teal, seg=8, mat=METAL); b.tube([(q - 0.075, 0.94, z + 0.04), (q - 0.085, 0.94, z + 0.15), (q, 0.94, z + 0.30), (q + 0.085, 0.94, z + 0.15), (q + 0.075, 0.94, z + 0.04)], 0.008, C.iron, 4, mat=METAL)
    z = 1.685  # second step: boots, pins, coils standing up
    for k in range(2): q = -2.72 + k * 0.17; b.prism([(-0.13, 0), (0.07, 0), (0.07, 0.30), (-0.05, 0.30), (-0.045, 0.12), (-0.13, 0.09)], 0.11, (q, 1.46, z), C.plum, (0, 0, 78 + 8 * k), 0.018); b.box((0.12, 0.22, 0.025), (q, 1.43, z + 0.012), C.cream, (0, 0, -12 + 8 * k), 0.005)
    for k in range(3): safety_pin(b, (-2.16 + k * 0.23, 1.56, z + 0.22), 0.42, (-8, 0, 0))
    for k, c in enumerate((C.coral, C.teal_dark, C.mustard)): coil(b, (-1.30 + k * 0.36, 1.52, z + 0.17), 0.125, 0.045, c, 1, 11, PAINT, (80, 0, 0))
    basket(b, (0.08, 1.46, z), 0.17, 0.15, C.twine_light, fill=[C.mustard, C.teal, C.tomato])
    z = 2.163  # top shelf: cartons, yarn
    for k, (x, w, c) in enumerate(((-2.72, 0.40, C.wood_light), (-2.30, 0.30, C.paper), (-0.55, 0.36, C.wood_light), (0.0, 0.50, C.mustard))): b.box((w, 0.28, 0.20 + 0.06 * (k % 2)), (x, 1.90, z + 0.10 + 0.03 * (k % 2)), c, (0, 0, [3, -5, -3, 2][k]), 0.012); b.box((0.05, 0.285, 0.205 + 0.06 * (k % 2)), (x, 1.90, z + 0.10 + 0.03 * (k % 2)), shade(c, -0.25), (0, 0, [3, -5, -3, 2][k]), 0)
    for k in range(5): b.ball(0.095, (-1.95 + k * 0.205, 1.88, z + 0.09), yarn[k], 7, 5, mat=WOOL)
    for k in range(3): b.ball(0.09, (-1.74 + k * 0.2, 1.88, z + 0.24), yarn[(k + 4) % 7], 7, 5, mat=WOOL)
    label(b, "Open", 0.17, (-1.30, 0.455, 2.42), C.pink, 0.03, (0, 0, 0), "Pacifico-Regular.ttf", mat=NEON, glow=1.0)
    # ---- awning, poles, sign
    awning(b, X0 - 0.16, X1 + 0.16, (0.34, 2.80), (-1.72, 2.30), 11, C.tomato, CR, 0.22, 0.07)
    for x in (X0 - 0.08, X1 + 0.08): b.tube([(x, -1.66, 0.0), (x, -1.66, 2.29)], 0.034, CR, 7); b.lathe([(0, 0), (0.15, 0), (0.12, 0.09), (0.04, 0.13)], (x, -1.66, 0), C.concrete, seg=9)
    sy, sz = 0.46, 3.35; board(b, 3.60, 0.86, (-1.30, sy, sz), C.plum, C.mustard, (0, 0, 0), 0.10, 0.10, 0.12); label(b, "Hank's", 0.31, (-1.36, sy, sz + 0.02), C.mustard, 0.06, font="Pacifico-Regular.ttf"); label(b, "TAILGATE", 0.30, (-1.30, sy, sz - 0.35), CR, 0.06, width=2.75)
    for x in (-2.7, 0.1): beam(b, (x, sy + 0.12, 2.85), (x, sy + 0.12, 3.6), 0.07, C.wood, 0.07, 0); beam(b, (x, 1.35, 2.88), (x, sy + 0.14, 3.45), 0.06, C.wood, 0.06, 0)
    P = [(-1.30 + sx * (1.60 - 0.457 * k), sz + sy_ * 0.43) for sx in (-1, 1) for k in range(4) for sy_ in (-1, 1)] + [(-1.30 + sx * 1.80, sz + q) for sx in (-1, 1) for q in (-0.2, 0.2)]; bulbs(b, [(x, sy - 0.045, z) for x, z in P], 0.036); b.prism([(math.cos(math.pi / 2 + k * math.pi / 5) * (0.17 if k % 2 == 0 else 0.075), math.sin(math.pi / 2 + k * math.pi / 5) * (0.17 if k % 2 == 0 else 0.075)) for k in range(10)], 0.04, (-2.62, sy - 0.02, sz + 0.12), C.tomato, (0, 8, 0), 0); b.prism([(math.cos(math.pi / 2 + k * math.pi / 5) * (0.17 if k % 2 == 0 else 0.075), math.sin(math.pi / 2 + k * math.pi / 5) * (0.17 if k % 2 == 0 else 0.075)) for k in range(10)], 0.04, (0.02, sy - 0.02, sz + 0.12), C.tomato, (0, -8, 0), 0)
    # ---- counter: top at 1.0 m
    cx, cy, w = -1.75, -1.18, 2.10; b.box((w, 0.48, 0.90), (cx, cy, 0.47), C.wood_dark, bevel=0)
    for k in range(9): plank(b, (w / 9 - 0.006, 0.03, 0.86), (cx - w / 2 + w * (k + 0.5) / 9, cy - 0.25, 0.46), [MI, shade(MI, -0.06), shade(MI, 0.12)][k % 3], bevel=0)
    for s in (-1, 1): plank(b, (0.03, 0.46, 0.86), (cx + s * w / 2, cy, 0.46), MI, bevel=0); plank(b, (0.09, 0.05, 0.90), (cx + s * (w / 2 - 0.03), cy - 0.265, 0.46), CR, bevel=0.01)
    plank(b, (w + 0.16, 0.66, 0.07), (cx, cy, 0.965), C.wood_light, bevel=0.02); b.box((w + 0.06, 0.05, 0.11), (cx, cy - 0.285, 0.055), C.teal, bevel=0.01)
    label(b, "OFFERS?", 0.24, (cx, cy - 0.266, 0.41), C.tomato, 0.03, width=1.72); till(b, (cx - 0.62, cy + 0.02, 1.0))
    b.lathe([(0, 0), (0.085, 0), (0.085, 0.015), (0.075, 0.025), (0.07, 0.055), (0.045, 0.085), (0, 0.095)], (cx + 0.15, cy - 0.12, 1.0), [C.iron, C.iron, C.iron, C.brass, C.brass, C.brass], seg=12, mat=METAL); b.cyl(0.016, 0.03, (cx + 0.15, cy - 0.12, 1.09), C.tomato, seg=6, bevel=0)
    b.lathe([(0, 0), (0.09, 0), (0.105, 0.04), (0.105, 0.2), (0.07, 0.24), (0.075, 0.26)], (cx + 0.62, cy + 0.04, 1.0), mix(C.sky, C.white, 0.3), seg=10, mat=GLASS); b.cyl(0.08, 0.04, (cx + 0.62, cy + 0.04, 1.25), C.tomato, seg=10, bevel=0.008)
    for k in range(7): a = k * 2.4; b.cyl(0.026, 0.012, (cx + 0.62 + math.cos(a) * 0.104, cy + 0.04 + math.sin(a) * 0.104, 1.05 + 0.02 * k), yarn[k], (90, 0, math.degrees(a) + 90), seg=6, bevel=0)
    # ---- price list, umbrella stand of rakes, lights
    e = Vector((1.36, -0.55, 0.78)); rot = (-12, 0, 8); M = _rot3(rot); b.prism(rr2(0.82, 1.06, 0.04, 2), 0.05, e, C.ink, rot, 0.008); fr = [(x, z) for x, z in rr2(0.90, 1.14, 0.05, 2)]; window(b, fr, off(e, rot, (0, 0.02, 0)), rot, 0.07, 0.04, C.wood_light, mix(C.ink, C.teal_dark, 0.3), WOOD, False, PAINT)
    for s in (-1, 1): plank(b, (0.06, 0.05, 1.55), e + M @ Vector((s * 0.33, 0.045, -0.03)), C.wood, rot, 0.01)
    beam(b, e + M @ Vector((0, 0.08, 0.5)), (e.x - 0.06, e.y + 0.62, 0.0), 0.05, C.wood, 0.05, 0); f = lambda x, z: off(e, rot, (x, 0.028, z)); label(b, "Prices", 0.15, f(0, 0.27), C.cream, 0.02, rot, "Pacifico-Regular.ttf")
    for k, t in enumerate(("$", "$$", "$$$")): label(b, t, 0.105, f(0.31, 0.08 - k * 0.19), C.mustard, 0.02, rot, align="RIGHT")
    chalk = lambda pts, c=C.cream: b.tube([off(e, rot, (x, 0.034, z)) for x, z in pts], 0.010, c, 3)
    chalk([(-0.33, 0.09), (-0.19, 0.19)]); chalk([(-0.19, 0.09), (-0.33, 0.19)]); chalk([(-0.33, -0.06), (-0.15, -0.06)]); chalk([(-0.24, -0.06), (-0.24, -0.15)]); [chalk([(-0.32 + q * 0.053, -0.06), (-0.32 + q * 0.053, -0.10)]) for q in range(4)]; chalk([(-0.31, -0.22), (-0.31, -0.33), (-0.17, -0.33), (-0.17, -0.22)]); chalk([(-0.34, -0.22), (-0.14, -0.22)])
    for k in range(3): chalk([(-0.10, 0.12 - k * 0.19), (0.02 - 0.02 * k, 0.12 - k * 0.19)], C.mint)
    chalk([(-0.32, -0.43), (-0.15, -0.415), (0.05, -0.435), (0.30, -0.42)], C.pink)
    b.lathe([(0, 0), (0.17, 0), (0.20, 0.25), (0.215, 0.5), (0.195, 0.5), (0.18, 0.35), (0, 0.35)], (-0.30, -1.15, 0), [C.teal, C.teal, C.mint, C.steel, C.iron, C.iron], seg=12, mat=METAL); rake(b, (-0.33, -1.12, 0.1), (-0.50, -1.02, 1.62), C.tomato); rake(b, (-0.26, -1.18, 0.1), (-0.12, -1.06, 1.50), C.mustard); rake(b, (-0.28, -1.10, 0.1), (-0.26, -0.92, 1.78), C.teal)
    mast = Vector((2.95, -1.45, 0)); b.lathe([(0, 0), (0.20, 0), (0.22, 0.28), (0.19, 0.28), (0, 0.26)], mast, [C.tomato, C.tomato, C.cream, C.concrete], seg=10, mat=METAL); b.tube([mast, mast + Vector((0, 0, 2.9))], [0.038, 0.030], CR, 7); b.ball(0.06, mast + Vector((0, 0, 2.93)), C.mustard, 8, 5); T = mast + Vector((0, 0, 2.86)); cs = (C.bulb, C.coral, C.mint, C.mustard, C.pink)
    lights(b, (X1 + 0.08, -1.66, 2.28), T, 0.28, 7, 0.048, cs); lights(b, (0.50, sy, 3.70), T, 0.45, 9, 0.048, cs); lights(b, (X0 + 0.1, 0.42, 2.62), (X1 - 0.1, 0.42, 2.62), 0.10, 8, 0.04)
    plank(b, (0.62, 0.46, 0.34), (2.15, -0.35, 0.17), C.wood_light, (0, 0, -8), 0.02)
    for k in range(2): plank(b, (0.64, 0.48, 0.05), (2.15, -0.35, 0.10 + k * 0.16), C.wood, (0, 0, -8), 0.01)
    basket(b, (2.15, -0.35, 0.34), 0.22, 0.20, C.twine, fill=[C.teal, C.tomato, C.mustard, C.cream, C.pink])
    b.paint(weather(0.7, 0.32, 0.06)); b.paint(lit(0.06)); done(m, (16, 10))

# ==== build ==========================================================================================
for fn in MODELS:
    if wanted(fn.__name__): fn()
