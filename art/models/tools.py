"""
First-person view models: the thing in the player's hands.

Exception to the kit's rule: these point AWAY from the player. +Y is forward, +Z is up, +X is right, and the origin is the
point where the right hand holds. The player's eye sits at EYE. Everything that is held with two hands is centred on
x = CENTRE, right in front of the eye, so one view offset works for every model in this file.

Every held model is also rendered from the eye: build/art/<name>_eye.png.
"""
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *
import kit

EYE = Vector((-0.25, -0.45, 0.28))
CENTRE = -0.25
LEATHER = C.mustard
LEATHER_DARK = mix(C.mustard, C.wood, 0.55)
CUFF = C.cream
SLEEVE = C.teal


# ------------------------------------------------------------------------------------------------ helpers
def V(*a): return Vector(a)


def Buf():
    """A loose Part to draw into in a handy frame; stamp() puts the result into a real Part."""
    return Part(None, "buf")


def stamp(dst, src, M, soft=False, ghost=False):
    """
    Copies everything in src into dst through the matrix M (mirrors are fine). soft = round shading all over, for leather and cloth.
    ghost = thin things like lettering that must not throw baked shadow on the big faces underneath.
    """
    M = M.to_4x4(); base = len(dst.v); flip = M.to_3x3().determinant() < 0; n0 = len(dst.f)
    for tag, every in (("soft", soft), ("ghost", ghost)): setattr(dst, tag, getattr(dst, tag, set()) | {n0 + k for k in (range(len(src.f)) if every else getattr(src, tag, ()))})
    dst.v += [M @ v for v in src.v]
    for f, c, fx, uv in zip(src.f, src.fc, src.fx, src.uv):
        idx = [base + k for k in f]; u = list(uv)
        if flip: idx.reverse(); u.reverse()
        dst.f.append(idx); dst.fc.append(c); dst.fx.append(fx); dst.uv.append(u)
    return dst


def frame(at, z, x):
    """Matrix with its local Z along z and its local X as close to x as possible."""
    z = Vector(z).normalized(); x = Vector(x); x = (x - z * x.dot(z)).normalized(); y = z.cross(x)
    M = Matrix((x, y, z)).transposed().to_4x4(); M.translation = Vector(at); return M


def rx(a): return Matrix.Rotation(math.radians(a), 4, "X")
def ry(a): return Matrix.Rotation(math.radians(a), 4, "Y")
def rz(a): return Matrix.Rotation(math.radians(a), 4, "Z")
def tr(x, y, z): return Matrix.Translation((x, y, z))


def loft(p, rings, color, caps=(True, True), mat=PAINT, glow=0.0, closed=True):
    """Skin over rings of points (all the same length, counter-clockwise around the direction of travel). color may be a list per band."""
    n = len(rings[0]); verts = [Vector(q) for r in rings for q in r]; faces, cols, uvs = [], [], []; run = 0.0
    per = [0.0]
    for k in range(n): per.append(per[-1] + (Vector(rings[0][(k + 1) % n]) - Vector(rings[0][k])).length)
    for j in range(len(rings) - 1):
        step = sum((Vector(rings[j + 1][k]) - Vector(rings[j][k])).length for k in range(n)) / n
        for k in range(n if closed else n - 1):
            l = (k + 1) % n
            faces.append((j * n + k, j * n + l, (j + 1) * n + l, (j + 1) * n + k)); cols.append(color[min(j, len(color) - 1)] if isinstance(color, list) else color)
            uvs.append([(per[k], run), (per[k + 1], run), (per[k + 1], run + step), (per[k], run + step)])
        run += step
    c0, c1 = (color[0], color[-1]) if isinstance(color, list) else (color, color)
    if caps[0]: faces.append(tuple(range(n - 1, -1, -1))); cols.append(c0); uvs.append([(0, 0)] * n)
    if caps[1]: o = (len(rings) - 1) * n; faces.append(tuple(o + k for k in range(n))); cols.append(c1); uvs.append([(0, 0)] * n)
    if caps[0] and caps[1]:                      # closed: make sure the outside is outside, whichever way the rings ran
        vol = sum(verts[f[0]].dot(verts[f[k]].cross(verts[f[k + 1]])) for f in faces for k in range(1, len(f) - 1))
        if vol < 0: faces = [f[::-1] for f in faces]; uvs = [u[::-1] for u in uvs]
    return p.mesh(verts, faces, cols, mat=mat, glow=glow, uv=uvs)


def squircle(a, b, n=12, e=0.75, off=0.0):
    """Points (u, v) on a rounded rectangle with half sizes a, b."""
    out = []
    for k in range(n):
        t = 2 * math.pi * (k + off) / n; c, s = math.cos(t), math.sin(t)
        out.append((a * math.copysign(abs(c) ** e, c), b * math.copysign(abs(s) ** e, s)))
    return out


class Path:
    """A curve sampled finely with a frame that does not twist: at(s, u, v) is a point s metres along, u and v sideways."""
    def __init__(self, pts, up=(0, 0, 1)):
        self.p = [Vector(q) for q in pts]; n = len(self.p)
        self.t = [(self.p[min(i + 1, n - 1)] - self.p[max(i - 1, 0)]).normalized() for i in range(n)]
        up = Vector(up); up = up if abs(up.normalized().dot(self.t[0])) < 0.95 else Vector((1, 0, 0)); N = (up - self.t[0] * up.dot(self.t[0])).normalized(); self.n = []; self.s = [0.0]
        for i in range(n):
            if i: N = (N - self.t[i] * N.dot(self.t[i])).normalized(); self.s.append(self.s[-1] + (self.p[i] - self.p[i - 1]).length)
            self.n.append(N)
        self.length = self.s[-1]

    def at(self, s, u=0.0, v=0.0):
        i = 0
        while i < len(self.s) - 2 and self.s[i + 1] < s: i += 1
        k = (s - self.s[i]) / max(self.s[i + 1] - self.s[i], 1e-9); kk = min(max(k, 0), 1)
        o = self.p[i] + (self.p[i + 1] - self.p[i]) * k; t = self.t[i].lerp(self.t[i + 1], kk).normalized(); n = self.n[i].lerp(self.n[i + 1], kk); n = (n - t * n.dot(t)).normalized()
        return o + n * u + t.cross(n) * v

    def ring(self, s, r, seg, off=0.0):
        a, b = r if isinstance(r, tuple) else (r, r)
        return [self.at(s, a * math.cos(2 * math.pi * (k + off) / seg), b * math.sin(2 * math.pi * (k + off) / seg)) for k in range(seg)]


def spline(pts, steps=6):
    """Catmull-Rom through the points."""
    P = [Vector(q) for q in pts]; n = len(P); out = []
    for i in range(n - 1):
        p0, p1, p2, p3 = (P[min(max(k, 0), n - 1)] for k in (i - 1, i, i + 1, i + 2))
        for s in range(steps):
            t = s / steps; out.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return out + [P[-1]]


def sausage(p, pts, r0, color, tip=None, seg=8, rings=6, r1=None, up=(0, 0, 1), bulge=None):
    """A fat finger: a tube that keeps its thickness and ends in a round tip. tip = colour it wears towards at the end."""
    path = Path(spline(pts, 6), up); L = path.length; r1 = r1 or r0 * 0.94; rs, cols = [], []
    for i in range(rings):
        t = i / (rings - 1); r = r0 + (r1 - r0) * t
        if bulge: r *= 1 + bulge * math.cos(t * math.pi * 4) * (1 - t * 0.5)
        rs.append(path.ring((L - r1 * 0.95) * t, r, seg)); cols.append(mix(color, tip or color, max(0, t - 0.55) / 0.45))
    rs.append(path.ring(L - r1 * 0.40, r1 * 0.80, seg)); rs.append(path.ring(L - r1 * 0.06, r1 * 0.38, seg)); cols += [tip or color] * 2
    return loft(p, rs, cols[1:] + [tip or color], (True, True))


def turned(p, prof, at, way, color, seg=12, mat=PAINT, glow=0.0, x=(1, 0, 0), arc=360):
    """A lathe profile [(radius, distance along)] spun around the line from `at` in the direction `way`."""
    if sum((prof[i][0] + prof[i + 1][0]) ** 2 * (prof[i + 1][1] - prof[i][1]) for i in range(len(prof) - 1)) < 0: prof = prof[::-1]; color = color[:len(prof) - 1][::-1] if isinstance(color, list) else color      # never inside out
    w = Vector(way).normalized(); x = Vector(x); x = x if abs(x.normalized().dot(w)) < 0.95 else Vector((0, 0, 1))
    b = Buf(); b.lathe(prof, color=color, seg=seg, mat=mat, glow=glow, arc=arc); return stamp(p, b, frame(at, w, x))


def rod(p, a, b, r, color, seg=8, mat=METAL):
    """A straight round bar with extra rings near the ends, so the baked shadow stays where it belongs."""
    L = (Vector(b) - Vector(a)).length; e = min(0.02, L * 0.2)
    return turned(p, [(r, 0), (r, e), (r, L - e), (r, L)], a, Vector(b) - Vector(a), color, seg, mat)


def bolt(p, at, way, r=0.008, color=C.steel, h=None):
    return turned(p, [(r, -0.002), (r, (h or r * 0.7) * 0.75), (r * 0.72, h or r * 0.7), (0, h or r * 0.7)], at, way, color, 6, METAL)


def ribbon(p, pts, w, t, color, mat=PAINT, up=(0, 0, 1), steps=5, n=8, ends=1.0, e=0.6):
    """A flat band (half width w sideways, half thickness t along `up`) through points, for straps, blades of grass, bows, rake arms."""
    path = Path(spline(pts, steps), up); rings = []
    for i in range(len(path.p)):
        k = i / (len(path.p) - 1); ww = w(k) if callable(w) else w
        rings.append([path.at(path.s[i], v, u) for u, v in squircle(ww, t, n, e, 0.5)])
    return loft(p, rings, color, mat=mat)


def lettering(p, text, size, M, color, depth=0.004, R=None, mat=PAINT, spacing=1.0, font="Bungee-Regular.ttf", glow=0.0):
    """Raised letters. M puts them down: local X = reading direction, Z = up, -Y = out of the surface. R = radius of the cylinder they wrap round."""
    b = Buf(); b.text(text, size, depth=depth, spacing=spacing, mat=mat, color=color, font=font, glow=glow); out = Buf()
    zs = [v.z for v in b.v]; k = size / (max(zs) - min(zs) - depth * 0.0); back = max(v.y for v in b.v)          # size = the real height of a capital
    for v in b.v: v.x *= k; v.z = (v.z - min(zs)) * k
    bm = bmesh.new(); vs = [bm.verts.new(v) for v in b.v]
    for f_ in b.f:
        if any(b.v[k].y < back - 1e-5 for k in f_):                                  # nobody sees the back
            try: bm.faces.new([vs[k] for k in f_])
            except ValueError: pass
    bmesh.ops.dissolve_limit(bm, angle_limit=0.22, verts=bm.verts, edges=bm.edges); bmesh.ops.triangulate(bm, faces=bm.faces); bm.verts.index_update()
    n = Buf(); n.mesh([v.co.copy() for v in bm.verts], [[v.index for v in f_.verts] for f_ in bm.faces], color, mat=mat, glow=glow); bm.free(); b = n; keep = range(len(b.f))
    for v in b.v:
        y = v.y - depth * 0.5
        if R: a = v.x / R; rr = R - y; v = Vector((rr * math.sin(a), R - rr * math.cos(a), v.z))
        else: v = Vector((v.x, y, v.z))
        out.v.append(v)
    out.f = [b.f[i] for i in keep]; out.fc = [b.fc[i] for i in keep]; out.fx = [b.fx[i] for i in keep]; out.uv = [b.uv[i] for i in keep]
    return stamp(p, out, M, ghost=True)


class Shadowless:
    """Stands in for the BVH tree the kit bakes shadows with, and leaves the ghost faces out of it."""
    skip = set()

    @staticmethod
    def FromPolygons(verts, faces, epsilon=0.0): return BVHTree.FromPolygons(verts, [f for i, f in enumerate(faces) if i not in Shadowless.skip], epsilon=epsilon)


kit.BVHTree = Shadowless


class Tool(Model):
    """A Model whose parts may also be turned (rot = Matrix), and that takes a second picture from the player's eye."""
    def __init__(self, name, eye=True, **kw):
        kw.setdefault("ground", False); kw.setdefault("ao_dist", 0.12); super().__init__(name, **kw); self.eye, self.rot = eye, {}

    def part(self, name="body", pivot=(0, 0, 0), parent=None, rot=None):
        p = super().part(name, pivot, parent)
        self.rot[name] = rot.to_3x3().to_4x4() if rot else self.rot[parent].copy() if parent else Matrix.Identity(4)
        return p

    def _objects(self):
        Shadowless.skip = set(); n = 0
        for p in self.parts.values(): Shadowless.skip |= {n + k for k in getattr(p, "ghost", ())}; n += len(p.f)
        obs = super()._objects()
        for p in self.parts.values():
            soft = getattr(p, "soft", None); me = obs[p.name].data
            if not soft: continue
            me.update(); side = {}
            for poly in me.polygons:
                for k in poly.edge_keys: side.setdefault(k, []).append(poly)
            for e in me.edges:
                two = side.get(tuple(sorted(e.vertices)), [])
                if len(two) == 2 and two[0].index in soft and two[1].index in soft and two[0].normal.angle(two[1].normal, 0) < math.radians(80): e.use_edge_sharp = False
            me.update()
        if all(r == Matrix.Identity(4) for r in self.rot.values()): return obs
        world = {p.name: Matrix.Translation(p.pivot) @ self.rot[p.name] for p in self.parts.values()}
        for p in self.parts.values():
            obs[p.name].data.transform(self.rot[p.name].inverted())
            obs[p.name].matrix_basis = world[p.parent].inverted() @ world[p.name] if p.parent else world[p.name]
        bpy.context.view_layer.update(); return obs

    def save(self, view=(-32, 30), zoom=1.15):
        if not wanted(self.name): return
        super().save(view, zoom)
        if self.eye: self._eye()

    def _eye(self):
        """What the player sees: 16:9, 70 degrees high, looking level along +Y, with a wall of dull yarn 2.2 m ahead."""
        sc = bpy.context.scene; size = int(os.environ.get("BT_SIZE", 560)); sc.render.resolution_x, sc.render.resolution_y = int(size * 1.5), int(size * 1.5 * 9 / 16)
        fl = bpy.data.objects["floor"]; s = 30; fl.data.clear_geometry(); fl.data.from_pydata([(-s, -s, -1.4), (s, -s, -1.4), (s, 3, -1.4), (-s, 3, -1.4), (-s, 3, 9), (s, 3, 9)], [], [(0, 1, 2, 3), (3, 2, 5, 4)])
        fm = bpy.data.materials["floor"]; old = fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value[:]; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.30, 0.36, 0.34, 1)
        co = sc.camera; co.data.sensor_fit = "VERTICAL"; co.data.angle = math.radians(70); co.location = EYE; co.rotation_euler = (math.radians(90), 0, 0); co.data.clip_start = 0.01
        sc.render.filepath = os.path.join(SHOTS, self.name + "_eye.png"); bpy.ops.render.render(write_still=True)
        fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = old


# ------------------------------------------------------------------------------------------------ the gloves
FR = 0.0165                                      # how fat a finger is
ROW = ((0.0440, 0.96), (0.0150, 1.04), (-0.0145, 1.0), (-0.0430, 0.86))      # z in the palm and length of index .. little finger
WORN = mix(C.mustard, C.wood, 0.42)


def glove(part, at, axis, back, side="r", r=0.018, arm=(0.25, -0.75, -0.6), skew=0.45, thumb="wrap", fingers="wrap", fpart=None, lite=False,
          curl=(14, 22, 18), spread=5.0, sleeve=0.17, cy=0.0, a0=62, end=None, tight=0.93):
    """
    One work glove. at = middle of the bar it holds, axis = direction of the bar towards the thumb, back = where the back of the hand looks,
    r = half thickness of the bar, or (out of the palm, across the palm) for a flat one, arm = direction from the hand to the elbow,
    skew = how slanted the bar lies in the palm, cy = how far the bar sits towards the fingertips.
    fingers: "wrap" closes round the bar, "open" uses curl = three joint angles (or one triple per finger).
    thumb: "wrap", "along", "open" or points relative to the bar. fpart = separate Part for the four fingers.
    Works in the frame x = back, y = knuckles, z = thumb side. Returns that frame with its origin in the middle of the palm.
    """
    axis = Vector(axis).normalized(); back = Vector(back); back = (back - axis * back.dot(axis)).normalized(); kn = axis.cross(back) * (1 if side == "r" else -1)
    M = Matrix((back, kn, axis)).transposed().to_4x4(); M.translation = Vector(at)
    rx_, ry_ = r if isinstance(r, tuple) else (r, r); wrap = fingers == "wrap"; seg, fr, ps, cs, ss = (7, 6, 10, 10, 8) if lite else (8, 8, 12, 12, 10)
    cx = -(0.017 + rx_) if wrap else 0.0; cy = cy if wrap else 0.0; M = M @ tr(-cx, -cy, 0); armL = (M.to_3x3().inverted() @ Vector(arm)).normalized()
    slant = lambda q: Vector((q[0], q[1], q[2] + skew * min(0.0, q[1] - 0.004)))
    b, fb = Buf(), Buf()
    # palm: a soft pillow from the wrist to the knuckles
    prof = ((-0.086, 0.026, 0.031), (-0.066, 0.0275, 0.041), (-0.036, 0.0265, 0.055), (-0.004, 0.0225, 0.0605), (0.015, 0.0175, 0.059), (0.027, 0.009, 0.052))
    loft(b, [[slant((v + (0.004 if y < -0.02 else 0.0), y, u)) for u, v in squircle(wz, tx, ps, 0.72)] for y, tx, wz in prof], LEATHER)
    for i, (z, ln) in enumerate(ROW):
        if wrap:
            Rx, Ry = rx_ + FR * tight, ry_ + FR * tight; pts = [(-0.001, -0.022, z), (0.003, 0.010, z)]
            if ry_ < 0.03: pts[1] = (0.004, 0.020, z)
            stop = (end or (222 if rx_ < 0.03 else 205)) - (12 if i == 3 else 0)
            for a in np.linspace(a0, stop, 5):
                a = math.radians(a); pts.append((cx + Rx * math.cos(a), cy + Ry * math.sin(a), z * (1 - 0.0125 * a)))
        else:
            sp = math.radians((1.4 - i) * spread); d = Vector((0, math.cos(sp), math.sin(sp))); q = Vector((0.0, 0.012, z)); pts = [q - d * 0.026, q + d * 0.010]; ang = 0.0; q = pts[-1].copy()
            for k, L in enumerate((0.036, 0.031, 0.027)):
                cv = math.radians(curl[i][k] if isinstance(curl[0], tuple) else curl[k]) * 0.5; ang += cv
                q = q + (d * math.cos(ang) + Vector((-1, 0, 0)) * math.sin(ang)) * L * ln; ang += cv; pts.append(q.copy())
        sausage(fb, pts, FR * (1.04 if i < 3 else 0.95), LEATHER, WORN, seg, fr, FR * (0.95 if i < 3 else 0.88), bulge=0.04)
    T = FR * 1.10; base = [slant((0.000, -0.046, 0.006)), slant((-0.004, -0.042, 0.040))]
    if thumb == "wrap":
        Rt = rx_ + T * 0.95; pts = base + [(cx + Rt * math.cos(math.radians(a)), cy + (ry_ + T * 0.95) * math.sin(math.radians(a)), z) for a, z in ((285, 0.068), (235, 0.078), (185, 0.076), (140, 0.070))]
    elif thumb == "along":
        Rt = ry_ + T * 0.9; pts = base + [(cx + rx_ * 0.6 + 0.008, cy - Rt * 0.86, 0.078), (cx + rx_ * 0.1, cy - Rt, 0.107), (cx - rx_ * 0.12, cy - Rt * 0.97, 0.130)]
    elif thumb == "open":
        pts = base + [(-0.012, -0.020, 0.080), (-0.022, 0.004, 0.100), (-0.032, 0.026, 0.108)]
    else:
        pts = base + [Vector(q) + Vector((cx, cy, 0)) for q in thumb]
    sausage(b, pts, T * 1.12, LEATHER, WORN, seg, fr, T * 0.94, up=(1, 0, 0), bulge=0.03)
    # wrist, cuff and sleeve: walk from the wrist and turn towards the elbow
    d0 = Vector((0, -1, -skew)).normalized(); q = slant((0.004, -0.070, 0.0)); walk = [q.copy()]
    for k in range(34):
        t = min(1, max(0, (k - 1) / 13)); t = t * t * (3 - 2 * t); d = d0.lerp(armL, t).normalized(); q = q + d * 0.008; walk.append(q.copy())
    path = Path(walk, (1, 0, 0)); oval = lambda s, w, n: path.ring(s, (w * 0.96, w * 1.04), n)
    loft(b, [oval(s, w, cs) for s, w in ((-0.002, 0.0200), (0.008, 0.0350), (0.036, 0.0425), (0.060, 0.0490), (0.074, 0.0530))], CUFF, (False, False), KNIT)
    loft(b, [oval(s, w, cs) for s, w in ((0.072, 0.0525), (0.074, 0.0565), (0.084, 0.0570), (0.087, 0.0530), (0.080, 0.0440))], LEATHER_DARK, (False, False))
    sl = [(0.078, 0.0455), (0.094, 0.0485), (0.108, 0.0460), (0.126, 0.0510), (0.142, 0.0490), (0.162, 0.0530), (0.090 + sleeve, 0.0530)]
    loft(b, [path.ring(s, w, ss) for s, w in sl], [SLEEVE, SLEEVE, C.mint, SLEEVE, SLEEVE, SLEEVE], (False, True), KNIT)
    # stitched pad on the back of the hand
    pad = [[slant((0.0195 + h, -0.030 + w * v, -0.002 + w * u)) for u, v in squircle(0.040, 0.026, 8, 0.8, 0.5)][::-1] for h, w in ((0.000, 1.08), (0.0120, 1.0), (0.0150, 0.84))]
    loft(b, pad, LEATHER_DARK, (False, True))
    stamp(part, b, M, True); stamp(fpart or part, fb, M, True)
    return M


# ------------------------------------------------------------------------------------------------ shears
def knife(p, st, z0, z1, body, edge, grind=0.55):
    """A blade along +Y. st = [(y, spine x, edge x)], flat side at z0, ground side at z1: thick spine, bevel, sharp edge."""
    rings, zc = [], (z0 + z1) / 2
    for y, sx, ex in st:
        g = sx + (ex - sx) * grind; k = (ex - sx) * 0.10
        rings.append([(sx, y, z0), (sx, y, z1 - (z1 - z0) * 0.25), (sx + k, y, z1), (g, y, z1), (ex, y, z0 + (z1 - z0) * 0.12), (ex, y, z0)])
    n0 = len(p.f); loft(p, rings, body, mat=METAL)
    for k in range(n0, len(p.f) - 2):
        if (k - n0) % 6 == 3: p.fc[k] = edge


def both(m, hinge, angle, left, right):
    """Two halves drawn closed around the origin, opened by angle degrees and put on the hinge."""
    out = []
    for name, src, a in (("blade_l", left, angle), ("blade_r", right, -angle)):
        p = m.part(name, hinge); stamp(p, src, Matrix.Translation(Vector(hinge)) @ rz(a)); out.append(p)
    return out


def rusty(p, low=0.05, amount=0.75, scale=26.0):
    """Rust blooms on metal."""
    def fn(w, n, c):
        if max(c) - min(c) > 0.12: return c
        k = noise.noise(w * scale) * 0.6 + noise.noise(w * scale * 2.3) * 0.4
        return mix(c, mix(C.rust, C.dune, max(0, -k)), min(1, max(0, (k + 0.25 - low) * 2.6)) * amount)
    p.paint(fn)


def squeeze(m, l, r, ry, rx_=0.017, **kw):
    """The hand under a pair of shears: palm and thumb ride on blade_l's handle, the four fingers on blade_r's, so closing the blades squeezes the hand."""
    h = m.part("hand_r", (0, 0, 0), "blade_l"); fi = m.part("fingers_r", (0, 0, 0), "blade_r")
    th = [(0.010, -(ry + 0.010), 0.052), (-0.010, -(ry + 0.011), 0.066), (-(rx_ + 0.013), -(ry - 0.014), 0.074), (-(rx_ + 0.016), -(ry - 0.046), 0.076)]
    glove(h, (0, 0, 0), (0, 1, 0), (-0.16, 0, -1), r=(rx_, ry), arm=(0.55, -0.75, -0.42), skew=0.7, thumb=th, fpart=fi, cy=0.014, a0=38, end=168, **kw)


def shears_1():
    m = Tool("shears_1"); H = V(-0.004, 0.140, 0.004); sides = []
    for s in (1, -1):                            # drawn as blade_l, the other one is the mirror image underneath
        b = Buf()
        st = [(-0.026, -0.015, 0.012), (0.000, -0.028, 0.013), (0.026, -0.036, 0.004), (0.074, -0.042, 0.004), (0.128, -0.037, 0.003), (0.176, -0.026, 0.002), (0.212, -0.010, 0.0005), (0.224, -0.0015, 0.0)]
        if s < 0: st[4] = (0.128, -0.037, -0.007); st.insert(4, (0.112, -0.040, 0.003)); st.insert(6, (0.142, -0.035, 0.002))        # a nick in the edge
        knife(b, st, 0.0003, 0.0115, C.steel, C.chrome)
        path = Path(spline([(0.000, -0.004, 0.005), (0.008, -0.032, 0.005), (0.021, -0.066, 0.002), (0.0225, -0.086, 0.0)], 4))
        loft(b, [path.ring(k * path.length, (0.0080, w), 6, 0.5) for k, w in ((0, 0.017), (0.3, 0.015), (0.65, 0.011), (1, 0.009))], C.iron, mat=METAL)
        g = Buf(); wood = C.wood_light if s > 0 else C.wood
        g.lathe([(0.0115, -0.004), (0.0125, -0.002), (0.0125, 0.010), (0.0110, 0.012)], color=C.brass, seg=10, mat=METAL)
        g.lathe([(0.0115, 0.010), (0.0150, 0.016), (0.0180, 0.040), (0.0165, 0.068), (0.0150, 0.085), (0.0185, 0.108), (0.0170, 0.122), (0.0090, 0.130), (0, 0.131)], color=wood, seg=10, mat=WOOD)
        if s < 0:                                # mended once with twine, years ago
            for k in range(5): g.lathe([(0.0150, -0.0034), (0.0192, 0), (0.0150, 0.0034)], (0, 0, 0.078 + k * 0.0062), C.tomato if k % 2 else C.twine_light, (3, 4 - k, 0), 10, ROPE)
        stamp(b, g, frame((0.0225, -0.080, 0.0), (0.06, -1, 0), (0, 0, 1)))
        sides.append(b)
    r = stamp(Buf(), sides[1], Matrix.Diagonal((-1, 1, -1, 1)))
    sides[0].lathe([(0.0250, 0.009), (0.0250, 0.0150), (0.0165, 0.0165), (0.0165, 0.0210), (0.0120, 0.0245), (0, 0.0250)], color=[C.iron, C.iron, C.brass, C.brass, C.brass], seg=10, mat=METAL)
    sides[0].box((0.0045, 0.022, 0.003), (0, 0, 0.0248), C.ink, (0, 0, 35), 0.0005)
    l, r = both(m, H, 13, sides[0], r); rusty(l); rusty(r)
    squeeze(m, l, r, 0.064); m.save()


def shears_2():
    m = Tool("shears_2"); H = V(-0.004, 0.165, 0.004); sides = []
    for s in (1, -1):                            # s = 1: blade_l, the loop for the thumb side
        b = Buf(); red = C.tomato
        st = [(-0.026, -0.018, 0.012), (0.000, -0.033, 0.013), (0.032, -0.044, 0.005), (0.095, -0.051, 0.004), (0.160, -0.046, 0.003), (0.220, -0.032, 0.002), (0.262, -0.013, 0.0005), (0.276, -0.002, 0.0)]
        knife(b, st, 0.0003, 0.0130, C.steel, C.chrome)
        if s < 0:                                # small teeth for tough strands
            for k in range(8): b.prism([(0.001, 0.045 + k * 0.018), (0.0115, 0.050 + k * 0.018), (0.001, 0.061 + k * 0.018)], 0.006, (0, 0, 0.0030), C.chrome, (-90, 0, 0), 0, METAL)
        # shank and loop, moulded in one fat piece
        neck = Path(spline([(0.002, 0.026, 0.005), (0.006, -0.024, 0.005), (0.024, -0.066, 0.001), (0.034, -0.096, 0.0)], 4))
        loft(b, [neck.ring(k * neck.length, (0.0120, w), 8, 0.5) for k, w in ((0, 0.020), (0.10, 0.027), (0.40, 0.022), (0.75, 0.015), (1, 0.013))], red)
        cx, cy, a, c = 0.044, -0.165, 0.033, 0.074; ring = []
        for k in range(18):
            t = 2 * math.pi * k / 18; x = cx + a * math.cos(t) * (1 + 0.16 * math.sin(t) * (-1)); ring.append((x, cy + c * math.sin(t), 0.0))
        b.tube(ring, 0.0125, red, 8, True)
        b.tube([(cx + (x - cx) * 0.80, cy + (y - cy) * 0.885, 0.0) for x, y, z in ring], 0.0085, C.cream, 6, True)
        ribbon(b, [(0.004, 0.010, 0.0168), (0.010, -0.028, 0.0168), (0.023, -0.062, 0.0126)], 0.0060, 0.0024, C.cream, up=(0, 0, 1), steps=3, n=6)
        sides.append(b)
    r = stamp(Buf(), sides[1], Matrix.Diagonal((-1, 1, -1, 1)))
    turned(sides[0], [(0.0280, 0.010), (0.0280, 0.0200), (0.0245, 0.0245), (0.0155, 0.0250), (0.0140, 0.0310), (0, 0.0325)], (0, 0, 0), (0, 0, 1), [C.mustard, C.mustard, C.mustard, C.brass, C.brass], 12, METAL)
    sides[0].box((0.0050, 0.021, 0.003), (0, 0, 0.0322), C.ink, (0, 0, 20), 0.0005)
    l, r = both(m, H, 13, sides[0], r); squeeze(m, l, r, 0.088); m.save()


def shears_3():
    m = Tool("shears_3"); c = -0.20; H = V(c, 0.330, 0.060); op = 15; sides = []
    g = rz(-op) @ V(0.20, -0.330, -0.060); gd = (rz(-op) @ V(-0.26, 1.0, 0.12)).normalized()              # grip and its direction while closed
    for s in (1, -1):
        b = Buf()
        L = 0.42; st = [(-0.032, -0.024, 0.014), (0.000, -0.044, 0.016), (0.035, -0.060, 0.006)]
        for k in range(9):
            t = k / 8; st.append((0.07 + (L - 0.07) * t, -0.066 + 0.056 * t ** 2.2, 0.005 + (0.012 if k % 2 else -0.001) * (1 - t * 0.7)))
        knife(b, st + [(L + 0.018, -0.003, 0.0005)], 0.0003, 0.0160, C.steel, C.chrome, 0.6)
        bolt(b, (-0.034, 0.085, 0.015), (0, 0, 1), 0.007, C.brass)
        e = g + gd * 0.085
        ribbon(b, [(-0.004, 0.018, 0.006), (0.012, -0.030, 0.004), tuple(V(0.030, -0.100, -0.012).lerp(e, 0.22)), tuple(V(0.044, -0.170, -0.030).lerp(e, 0.55)), tuple(e)], lambda k: 0.021 - 0.010 * k, 0.0078, C.iron, METAL, steps=3)
        turned(b, [(0.0165, -0.006), (0.0215, 0.000), (0.0215, 0.018), (0.0180, 0.024)], g + gd * 0.094, -gd, C.mustard, 10)
        turned(b, [(0.0175, 0.016), (0.0190, 0.026), (0.0180, 0.090), (0.0185, 0.150), (0.0220, 0.185), (0.0205, 0.200), (0.0120, 0.208), (0, 0.209)], g + gd * 0.094, -gd, [C.teal, C.teal, C.teal, C.cream, C.teal, C.teal, C.teal], 10, WOOD)
        # rubber bumper between the handles
        turned(b, [(0.013, -0.004), (0.013, 0.012), (0.009, 0.017), (0, 0.017)], (0.016, -0.088, -0.006), (-1, 0, 0), C.tomato, 8)
        sides.append(b)
    r = stamp(Buf(), sides[1], Matrix.Diagonal((-1, 1, 1, 1)) @ tr(0, 0, 0))
    for v in r.v: v.z -= 0.0158                  # the right blade runs underneath
    turned(sides[0], [(0.0340, 0.013), (0.0340, 0.0230), (0.0280, 0.0280), (0.0180, 0.0285), (0.0165, 0.0370), (0, 0.0385)], (0, 0, 0), (0, 0, 1), [C.tomato, C.tomato, C.tomato, C.brass, C.brass], 12, METAL)
    both(m, H, op, sides[0], r)
    for n, x, sg, par in (("hand_r", 0.0, 1, "blade_l"), ("hand_l", 2 * c, -1, "blade_r")):
        h = m.part(n, (x, 0, 0), par)
        glove(h, (x, 0, 0), (-0.26 * sg, 1.0, 0.12), (0.8 * sg, 0, -0.6), "r" if sg > 0 else "l", 0.019, (0.35 * sg, -0.8, -0.5), 0.6, lite=True)
    m.save()


def gauge(m, p, at, way, r, name=None, up=(0, 0, 1), turn=40, case=C.brass, parent=None):
    """A round dial on a stalk. The needle is its own Part if it gets a name; its local -Y looks out of the glass and it turns around local Y."""
    w = Vector(way).normalized(); u = Vector(up); u = (u - w * u.dot(w)).normalized(); x = u.cross(w); R = Matrix((x, -w, u)).transposed().to_4x4(); M = Matrix.Translation(Vector(at)) @ R
    b = Buf(); t = r * 0.55
    turned(b, [(r * 0.82, t), (r, t * 0.8), (r * 1.04, 0.0), (r * 1.0, -t * 0.12), (r * 0.88, -t * 0.12), (r * 0.86, -t * 0.02), (0, 0.0)], (0, 0, 0), (0, 1, 0), [case, case, case, case, C.ink, C.cream], 14, METAL)
    for f in range(len(b.f)):
        if b.fc[f] == C.cream: b.fx[f] = (0.25, PAINT)
    k0 = len(b.f)
    for k in range(7):
        a = math.radians(-120 + 40 * k); b.box((r * 0.075, r * 0.02, r * 0.20), (math.sin(a) * r * 0.64, -r * 0.012, math.cos(a) * r * 0.64), C.tomato if k > 4 else C.ink, (0, math.degrees(a), 0), 0)
    b.ghost = set(range(k0, len(b.f))); stamp(p, b, M); n = Buf()
    n.prism([(-r * 0.07, -r * 0.18), (r * 0.07, -r * 0.18), (r * 0.02, r * 0.62), (-r * 0.02, r * 0.62)], r * 0.05, (0, -r * 0.06, 0), C.tomato, (0, 0, 0), 0)
    turned(n, [(r * 0.13, 0), (r * 0.13, r * 0.09), (0, r * 0.11)], (0, -r * 0.02, 0), (0, -1, 0), C.ink, 8)
    stamp(m.part(name, at, parent, R) if name else p, n, M @ ry(turn), ghost=True)


def shears_4():
    YA = 2.0; m = Tool("shears_4", ao_dist=0.16); b = m.part("body"); Y = rz(YA); B = Buf(); my, ink = C.mustard, C.ink
    # hydraulic tank on its side, hazard band, caps
    z0 = -0.012
    turned(B, [(0, 0.000), (0.034, 0.000), (0.046, 0.004), (0.052, 0.014), (0.052, 0.030)], (0, 0.055, z0), (0, 1, 0), C.iron, 14, METAL)
    turned(B, [(0.048, 0.027), (0.062, 0.028), (0.068, 0.034), (0.070, 0.100), (0.070, 0.175), (0.066, 0.182), (0, 0.182)], (0, 0.055, z0), (0, 1, 0), my, 14)
    for k in range(14):                          # the hazard band
        if k % 2 == 0:
            q = Buf(); tw = 0.22
            f = lambda y, a: (0.0718 * math.cos(a), y, 0.0718 * math.sin(a))
            a0, a1 = 2 * math.pi * k / 14, 2 * math.pi * (k + 1) / 14
            q.mesh([f(0.190, a0), f(0.190, a1), f(0.222, a1 + tw), f(0.222, a0 + tw)], [(0, 3, 2, 1)], ink); stamp(B, q, tr(0, 0, z0))
    for y in (0.084, 0.183, 0.229): turned(B, [(0.066, -0.005), (0.0745, -0.005), (0.0745, 0.005), (0.066, 0.005)], (0, y, z0), (0, 1, 0), C.iron, 14, METAL)
    # head block that carries the hinge
    B.box((0.185, 0.150, 0.044), (0, 0.325, z0 + 0.040), my, (4, 0, 0), 0.014, taper=0.9)
    B.box((0.185, 0.150, 0.036), (0, 0.325, z0 - 0.050), C.iron, (-3, 0, 0), 0.012, mat=METAL)
    B.box((0.130, 0.090, 0.060), (0, 0.272, z0), C.iron, bevel=0.010, mat=METAL)
    for x in (-0.066, 0.066):
        for y in (0.274, 0.378): bolt(B, (x, y, z0 + 0.058), (0, 0, 1), 0.011, C.steel)
    B.box((0.150, 0.056, 0.008), (0, 0.322, z0 + 0.0625), C.cream, (4, 0, 0), 0.003)
    lettering(B, "STRIFE", 0.028, tr(0, 0.3080, z0 + 0.0655) @ rx(-90 + 4), C.tomato, 0.005)
    # rams on both sides, hoses with brass ends
    for x in (-0.082, 0.082):
        turned(B, [(0.016, 0.0), (0.020, 0.004), (0.020, 0.085), (0.015, 0.090)], (x, 0.150, z0 - 0.012), (0, 1, 0), C.steel, 10, METAL)
        turned(B, [(0.009, 0.085), (0.009, 0.150)], (x, 0.150, z0 - 0.012), (0, 1, 0), C.chrome, 8, METAL)
        turned(B, [(0.012, -0.012), (0.014, -0.010), (0.014, 0.004), (0.012, 0.006)], (x, 0.146, z0 - 0.012), (0, 1, 0), C.brass, 6, METAL)
        B.tube([(x, 0.140, z0 - 0.012), (x * 1.10, 0.105, z0 - 0.004), (x * 1.02, 0.074, z0 + 0.030), (x * 0.62, 0.068, z0 + 0.060), (x * 0.25, 0.090, z0 + 0.066)], 0.0085, C.rubber, 7, smooth_steps=3)
    # rear loop handle for the right hand, with a tomato trigger
    B.tube([(0, 0.075, 0.046), (0, 0.030, 0.072), (0, -0.022, 0.070), (0, -0.030, 0.026), (0, -0.018, -0.030), (0, 0.004, -0.078), (0, 0.050, -0.080), (0, 0.075, -0.052)], [0.014, 0.015, 0.0165, 0.017, 0.017, 0.015, 0.014, 0.014], C.rubber, 8, smooth_steps=2)
    B.box((0.016, 0.014, 0.046), (0, 0.004, 0.026), C.tomato, (-14, 0, 0), 0.005)
    # side bar for the left hand
    LH = V(-0.168, 0.190, z0 - 0.004)
    turned(B, [(0.022, -0.004), (0.022, 0.018), (0.013, 0.024), (0.013, 0.036)], (-0.066, 0.190, z0 - 0.010), (-1, 0, 0.06), C.iron, 10, METAL)
    turned(B, [(0.0165, 0.034), (0.0180, 0.040), (0.0165, 0.100), (0.0180, 0.156), (0.0150, 0.166), (0, 0.168)], (-0.066, 0.190, z0 - 0.010), (-1, 0, 0.06), C.rubber, 10)
    stamp(b, B, Y)
    gauge(m, b, Y @ V(0.030, 0.120, z0 + 0.112), Y @ V(-0.30, -1, 0.62), 0.044, "needle", turn=55)
    turned(b, [(0.013, 0), (0.010, 0.050)], Y @ V(0.024, 0.130, z0 + 0.056), (0.1, -0.1, 1), C.brass, 8, METAL)
    # the jaws
    H = Y @ V(0, 0.400, z0); sides = []
    for s in (1, -1):
        j = Buf(); ga = [(-0.050, 0.030), (-0.062, 0.000), (-0.088, 0.060), (-0.098, 0.130), (-0.084, 0.200), (-0.050, 0.258), (-0.006, 0.292), (0.004, 0.286), (-0.008, 0.240), (-0.018, 0.180), (-0.022, 0.110), (-0.012, 0.055), (0.020, 0.030), (0.024, 0.000), (0.000, -0.026)]
        out = [(-0.062, -0.010), (-0.094, 0.060), (-0.104, 0.130), (-0.089, 0.205), (-0.052, 0.266), (-0.003, 0.302), (0.003, 0.290), (-0.030, 0.245), (-0.056, 0.195), (-0.066, 0.130), (-0.056, 0.060), (-0.020, 0.030), (0.0, -0.028)]
        inn = [(-0.030, -0.030), (-0.060, 0.010), (-0.080, 0.070), (-0.086, 0.130), (-0.074, 0.196), (-0.040, 0.250), (-0.002, 0.286), (-0.002, 0.262), (-0.014, 0.205), (-0.020, 0.130), (-0.014, 0.062), (0.026, 0.026), (0.028, -0.012), (0.010, -0.032)]
        j.prism(inn[::-1], 0.034, (0, 0, 0), C.iron, (-90, 0, 0), 0.006, METAL)
        j.prism(out[::-1], 0.056, (0, 0, 0), my, (-90, 0, 0), 0.010)
        for k in range(5):                       # teeth
            t = k / 4; y = 0.078 + 0.172 * t + (0.016 if s < 0 else 0); x = -0.0185 + 0.013 * t ** 2 if y > 0.1 else -0.016; w = 0.017 - 0.003 * t
            q = Buf(); q.lathe([(w, 0), (w * 0.85, 0.006), (0, 0.030 - 0.006 * t)], color=C.cream, seg=5, mat=METAL); stamp(j, q, frame((x - 0.006, y, 0), (1, 0.1, 0), (0, 0, 1)) @ Matrix.Diagonal((1.0, 0.8, 1, 1)))
        for x, y in ((-0.082, 0.120), (-0.076, 0.180)): bolt(j, (x, y, 0.026), (0, 0, 1), 0.0095, C.steel)
        turned(j, [(0.0240, 0.026), (0.0240, 0.0335), (0.0190, 0.0350), (0.0105, 0.0350), (0.0105, 0.0400), (0, 0.0410)], (-0.052, 0.052, 0), (0, 0, 1), [C.cream, C.cream, C.cream, ink, ink], 10)       # looks a bit like an eye
        j2 = Buf(); stamp(j2, j, Matrix.Diagonal((1.30, 1.30, 1.22, 1))); sides.append(j2)
    r = stamp(Buf(), sides[1], Matrix.Diagonal((-1, 1, 1, 1)))
    l = m.part("blade_l", H); stamp(l, sides[0], Matrix.Translation(H) @ rz(YA + 14)); q = m.part("blade_r", H); stamp(q, r, Matrix.Translation(H) @ rz(YA - 14))
    turned(l, [(0.036, 0.030), (0.036, 0.044), (0.027, 0.050), (0, 0.050)], H, (0, 0, 1), C.iron, 8, METAL)
    hr = m.part("hand_r"); glove(hr, (0.0, -0.022, 0.0), (0, -0.22, 1), (1, 0, 0), "r", 0.017, (0.25, -0.75, -0.6), 0.35, lite=True)
    p = Y @ LH; hl = m.part("hand_l", p); glove(hl, p, Y.to_3x3() @ V(1, 0, -0.06), (0, -0.35, 1), "l", 0.0175, (-0.35, -0.75, -0.55), 0.25, lite=True)
    m.save()


# ------------------------------------------------------------------------------------------------ rakes
def tine(p, pts, r, color=C.steel, tip=C.chrome, seg=5, steps=3, mat=METAL):
    """One curved prong that narrows to a point."""
    path = Path(spline(pts, steps)); n = len(path.p); rings = [path.ring(path.s[i], r * (1 - 0.35 * i / (n - 1)), seg) for i in range(n - 1)]; rings.append(path.ring(path.length, r * 0.16, seg))
    return loft(p, rings, [color] * (n - 3) + [tip] * 2, mat=mat)


def lashing(p, at, way, r, n, pitch=0.0075, thick=0.0042, color=C.twine, seg=10, squash=1.0):
    """A few turns of twine around something."""
    b = Buf()
    for k in range(n):
        q = Buf(); q.lathe([(r, -thick), (r + thick * 1.5, -thick * 0.35), (r + thick * 1.5, thick * 0.35), (r, thick)], (0, 0, k * pitch), color if k % 3 else shade(color, 0.12), (4 * (-1) ** k, 5, 0), seg, ROPE); stamp(b, q, Matrix.Diagonal((1, squash, 1, 1)))
    return stamp(p, b, frame(at, way, (1, 0, 0)))


def rake_1():
    m = Tool("rake_1"); b = m.part("body"); d = V(-0.16, 1, 0.30).normalized(); side = d.cross(V(0, 0, 1)).normalized(); up = side.cross(d); at = lambda s, x=0.0, z=0.0: d * s + side * x + up * z
    # a stick somebody found
    pts = [at(-0.17, 0.004, -0.004), at(-0.08), at(0.02), at(0.14, 0.006, 0.004), at(0.26, -0.004, 0.006), at(0.38, 0.004, 0.0), at(0.455, 0.0, 0.0)]
    path = Path(spline(pts, 3)); n = len(path.p)
    loft(b, [path.ring(path.s[i], (0.0172 if i % 5 == 3 else 0.0150) * (0.75 if i in (0, n - 1) else 1), 9) for i in range(n)], [C.wood_light if i % 5 not in (2, 3) else mix(C.wood_light, C.wood, 0.6) for i in range(n - 1)], mat=WOOD)
    q = at(0.215, 0.004, 0.006); turned(b, [(0.008, 0.0), (0.0085, 0.026), (0.006, 0.030), (0, 0.030)], q, side * 0.8 + up * 0.5 + d * 0.3, C.wood_light, 7, WOOD)     # the stub of a twig
    # the hand rake, tied on
    o = at(0.335, 0.0, 0.0300)
    turned(b, [(0, -0.030), (0.013, -0.028), (0.0205, -0.016), (0.0200, 0.006), (0.0185, 0.044), (0.0185, 0.052), (0.0190, 0.064), (0.0192, 0.072), (0.0195, 0.104), (0.0150, 0.112), (0.0120, 0.116)], o, d, C.tomato, 9, WOOD)
    turned(b, [(0.0125, 0.110), (0.0135, 0.114), (0.0150, 0.134), (0.0105, 0.142), (0.0100, 0.185)], o, d, [C.brass, C.brass, C.iron, C.iron], 9, METAL)
    for s0, k in ((0.350, 4), (0.414, 4)): lashing(b, at(s0, 0, 0.0155), d, 0.0215, k, squash=1.70, color=C.twine_light)
    t = Buf(); root = V(0, 0, 0)
    t.box((0.078, 0.034, 0.018), (0, 0.006, 0), C.iron, bevel=0.006, mat=METAL)
    for k in range(5):
        a = (k - 2) / 2; w = 0.125 * a; off = 0.004 * math.sin(k * 2.4)
        tine(t, [(0.026 * a, 0.0, 0), (0.62 * w, 0.056, 0.014), (0.96 * w, 0.128 - abs(a) * 0.014, 0.008 + off), (1.08 * w, 0.170 - abs(a) * 0.022, -0.030), (1.08 * w, 0.160 - abs(a) * 0.022, -0.084 + off)], 0.0092, C.steel, C.chrome, 6)
    stamp(b, t, Matrix.Translation(o + d * 0.182) @ Matrix((side, d, up)).transposed().to_4x4()); rusty(b, 0.12, 0.85)
    h = m.part("hand_r"); glove(h, (0, 0, 0), d, (0.8, 0, -0.6), "r", 0.0155, (0.30, -0.8, -0.5), 0.6, "along"); m.save()


def pole(m, d, grips, lite=True, r=0.018):
    """Right hand at the origin, left hand further along the pole (distance grips)."""
    glove(m.part("hand_r"), (0, 0, 0), d, (0.85, 0, -0.5), "r", r, (0.35, -0.8, -0.5), 0.6, lite=lite)
    p = d * grips; glove(m.part("hand_l", p), p, d, (-0.55, 0, -0.85), "l", r, (-0.35, -0.50, -0.80), 0.5, lite=lite, sleeve=0.36)


def rake_2():
    m = Tool("rake_2"); b = m.part("body"); d = V(-0.30, 1, 0.20).normalized(); side = d.cross(V(0, 0, 1)).normalized(); up = side.cross(d); F = Matrix((side, d, up)).transposed().to_4x4(); t = Buf()
    turned(t, [(0, 0), (0.014, 0.002), (0.0200, 0.010), (0.0200, 0.030), (0.0170, 0.044), (0.0165, 0.090), (0.0170, 0.250), (0.0175, 0.290), (0.0175, 0.400), (0.0170, 0.585), (0.0170, 0.605), (0.0170, 0.655), (0.0165, 0.685)], (0, -0.17, 0), (0, 1, 0), [C.mustard] * 4 + [C.cream] * 8, 10, WOOD)
    turned(t, [(0.0180, 0.0), (0.0235, 0.004), (0.0235, 0.022), (0.0205, 0.030), (0.0185, 0.110), (0.0130, 0.122)], (0, 0.505, 0), (0, 1, 0), [C.mustard, C.mustard, C.mustard, C.teal, C.teal], 10)
    bolt(t, (0, 0.575, 0.018), (0, 0, 1), 0.008, C.chrome)
    ribbon(t, [(0, 0.600, 0.0), (0, 0.650, 0.0)], 0.016, 0.011, C.teal, steps=2)
    for s in (-1, 1): ribbon(t, [(0, 0.612, 0.0), (0.060 * s, 0.640, 0.012), (0.142 * s, 0.685, 0.014), (0.176 * s, 0.745, 0.006), (0.168 * s, 0.800, 0.0)], 0.0105, 0.0070, C.teal, steps=3)
    t.box((0.375, 0.024, 0.030), (0, 0.805, 0), C.teal, bevel=0.008, cuts=1)
    for x in (-0.1875, 0.1875): t.box((0.020, 0.032, 0.038), (x, 0.805, 0), C.mustard, bevel=0.007)
    for k in range(9):
        x = (k - 4) * 0.0405; tine(t, [(x, 0.806, -0.004), (x, 0.812, -0.045), (x * 1.01, 0.804, -0.088), (x * 1.02, 0.786, -0.112)], 0.0088, C.steel, C.chrome, 5, 2)
    stamp(b, t, F); pole(m, d, 0.335); m.save()


def coil(p, a, b, r, turns, wire, color=C.chrome, seg=4, per=9):
    """A coil spring between two points."""
    a, b = Vector(a), Vector(b); F = frame(a, b - a, (1, 0, 0)); L = (b - a).length; n = int(turns * per)
    pts = [F @ V(r * math.cos(2 * math.pi * k / per), r * math.sin(2 * math.pi * k / per), L * k / n) for k in range(n + 1)]
    return p.tube(pts, wire, color, seg, mat=METAL)


def rake_3():
    m = Tool("rake_3", ao_dist=0.16); b = m.part("body"); d = V(-0.30, 1, 0.16).normalized(); side = d.cross(V(0, 0, 1)).normalized(); up = side.cross(d); F = Matrix((side, d, up)).transposed().to_4x4(); t = Buf(); co = C.coral
    turned(t, [(0, 0), (0.016, 0.002), (0.0225, 0.012), (0.0225, 0.028), (0.0190, 0.034), (0.0180, 0.150), (0.0205, 0.165), (0.0165, 0.172)], (0, -0.16, 0), (0, 1, 0), [C.plum] * 5 + [C.cream] * 2, 10)
    rod(t, (0, 0.005, 0), (0, 0.232, 0), 0.0160, C.chrome, 10)
    turned(t, [(0.0160, 0.384), (0.0205, 0.392), (0.0180, 0.400), (0.0180, 0.560), (0.0210, 0.568), (0.0210, 0.580), (0.016, 0.586)], (0, -0.16, 0), (0, 1, 0), [C.cream, C.plum, C.plum, C.cream, C.cream, C.cream], 10)
    rod(t, (0, 0.418, 0), (0, 0.500, 0), 0.0160, C.chrome, 10)
    # frame: a yoke, two cheeks, a name plate
    t.box((0.090, 0.070, 0.046), (0, 0.515, 0.0), co, bevel=0.014, taper=0.9); bolt(t, (0.024, 0.515, 0.022), (0, 0, 1), 0.009); bolt(t, (-0.024, 0.515, 0.022), (0, 0, 1), 0.009)
    for s in (-1, 1):
        ribbon(t, [(0.030 * s, 0.525, 0), (0.110 * s, 0.550, 0.010), (0.172 * s, 0.580, 0.012), (0.186 * s, 0.640, 0.006), (0.186 * s, 0.865, -0.002)], lambda k: 0.013, 0.021, co, steps=3)
        bolt(t, (0.200 * s, 0.850, 0), (s, 0, 0), 0.012)
    t.tube([(-0.150, 0.585, 0.026), (0.150, 0.585, 0.026)], 0.009, C.iron, 7, mat=METAL)
    for r in range(3):                           # three rows, each on its own sprung bar
        y = 0.660 + 0.082 * r; z = -0.004 - 0.006 * r; R = F.to_3x3().to_4x4(); row = m.part(f"tines_{r + 1}", F @ V(0, y, z), "body", R); q = Buf()
        q.box((0.352, 0.026, 0.022), (0, y, z), C.steel if r != 1 else C.cream, bevel=0.006, mat=METAL); cnt = 7 - r % 2
        for k in range(cnt):
            x = (k - (cnt - 1) / 2) * 0.0500; tine(q, [(x, y, z - 0.004), (x, y + 0.010, z - 0.050), (x, y + 0.004, z - 0.090), (x, y - 0.020, z - 0.118)], 0.0078, C.steel, C.chrome, 4, 2)
        stamp(row, q, F)
        for x in (-0.095, 0.095) if r < 2 else (0.0,):
            coil(t, (x, y, z + 0.010), (x, y - 0.012, z + 0.062), 0.0125, 3.5, 0.0034, C.chrome)
        ribbon(t, [(-0.186, y - 0.012, z + 0.010), (-0.130, y - 0.013, z + 0.066), (0.130, y - 0.013, z + 0.066), (0.186, y - 0.012, z + 0.010)], 0.012, 0.0065, co, steps=2, n=6)
    stamp(b, t, F); pole(m, d, 0.315, r=0.0185); m.save()


def rake_4():
    m = Tool("rake_4", ao_dist=0.18); b = m.part("body"); c = CENTRE + 0.02; te, to, my = C.teal, C.tomato, C.mustard; X = lambda x: c + x; g = -c
    # handlebars like a little garden tiller
    for s in (-1, 1):
        b.tube([(X(g * s), -0.085, -0.016), (X(g * s), 0.0, 0.0), (X(g * s), 0.105, 0.020), (X(0.165 * s), 0.205, 0.008), (X(0.088 * s), 0.262, -0.040), (X(0.060 * s), 0.300, -0.050)], 0.0135, te, 8, smooth_steps=3)
        turned(b, [(0, 0), (0.015, 0.002), (0.0205, 0.010), (0.0185, 0.020), (0.0185, 0.150), (0.0215, 0.156), (0.0215, 0.166), (0.014, 0.170)], (X(g * s), -0.092, -0.0175), (0, 1, 0.19), C.rubber, 10)
    # belly frame and fork
    b.box((0.190, 0.235, 0.034), (c, 0.345, -0.052), te, (0, 0, 0), 0.012, taper=0.94)
    for s in (-1, 1):
        ribbon(b, [(X(0.080 * s), 0.400, -0.052), (X(0.185 * s), 0.462, -0.052), (X(0.288 * s), 0.540, -0.056), (X(0.290 * s), 0.640, -0.060)], lambda k: 0.010 + 0.0, 0.022, te, steps=3)
        turned(b, [(0, 0), (0.030, 0), (0.030, 0.012), (0.020, 0.018), (0, 0.018)], (X(0.296 * s), 0.625, -0.060), (s, 0, 0), my, 10, METAL); bolt(b, (X(0.314 * s), 0.625, -0.060), (s, 0, 0), 0.012)
    # engine: crank case, finned cylinder, cowl, tank
    b.box((0.150, 0.130, 0.090), (c, 0.335, 0.005), C.iron, bevel=0.016, mat=METAL)
    for k in range(4): b.box((0.104 - 0.006 * k, 0.112 - 0.004 * k, 0.0085), (X(0.016), 0.350, 0.060 + k * 0.0165), C.chrome, bevel=0.003, mat=METAL)
    b.box((0.074, 0.080, 0.075), (X(0.016), 0.350, 0.085), C.steel, bevel=0.006, mat=METAL)
    b.box((0.118, 0.126, 0.050), (X(0.016), 0.350, 0.142), to, (-5, 0, 3), 0.018, 2, taper=0.82)
    b.box((0.022, 0.132, 0.006), (X(0.016), 0.349, 0.166), C.cream, (-5, 0, 3), 0.002)
    turned(b, [(0.009, 0), (0.011, 0.004), (0.011, 0.022), (0.008, 0.028), (0.0045, 0.030), (0.0045, 0.040), (0, 0.041)], (X(0.016), 0.418, 0.126), (0, 1, 0.35), [C.cream] * 4 + [C.brass] * 2, 8)
    tank = Buf(); tank.lathe([(0, -0.062), (0.026, -0.060), (0.040, -0.048), (0.043, 0.0), (0.040, 0.048), (0.026, 0.060), (0, 0.062)], color=my, seg=12); stamp(b, tank, frame((X(-0.070), 0.330, 0.092), (0, 1, 0), (1, 0, 0)))
    for y in (0.300, 0.360): turned(b, [(0.042, -0.006), (0.0455, -0.005), (0.0455, 0.005), (0.042, 0.006)], (X(-0.070), y, 0.092), (0, 1, 0), C.iron, 12, METAL)
    turned(b, [(0.013, 0), (0.013, 0.008), (0.019, 0.011), (0.019, 0.022), (0.015, 0.026), (0, 0.026)], (X(-0.070), 0.330, 0.130), (0, 0, 1), C.ink, 10)
    # pull starter on the near side, its handle hangs ready
    turned(b, [(0.052, 0), (0.052, 0.014), (0.044, 0.024), (0.020, 0.026), (0.016, 0.032), (0, 0.032)], (X(0.004), 0.272, 0.014), (0, -1, 0), [to, to, to, C.cream, C.cream], 14)
    for k in range(6):
        a = math.radians(30 + 60 * k); b.box((0.007, 0.004, 0.020), (X(0.004 + 0.033 * math.sin(a)), 0.2465, 0.014 + 0.033 * math.cos(a)), C.ink, (0, math.degrees(a), 0), 0)
    P = V(X(0.004), 0.236, 0.014); cd = m.part("cord", P); cd.rope([P + V(0, 0.010, 0), P + V(0.004, -0.018, -0.004), P + V(0.016, -0.026, -0.030)], 0.0038, C.cream, 5, smooth_steps=3)
    turned(cd, [(0, -0.034), (0.0105, -0.031), (0.0120, -0.020), (0.0095, 0.0), (0.0120, 0.020), (0.0105, 0.031), (0, 0.034)], P + V(0.016, -0.028, -0.036), (1, 0, 0.28), C.mint, 8)
    # exhaust, sooty at the top
    ex = [(X(0.062), 0.370, 0.030), (X(0.112), 0.380, 0.030), (X(0.128), 0.390, 0.060), (X(0.128), 0.392, 0.120), (X(0.132), 0.385, 0.190)]
    b.tube(ex, [0.013, 0.013, 0.014, 0.020, 0.013], C.chrome, 9, mat=METAL, smooth_steps=3)
    turned(b, [(0.0125, 0), (0.0180, 0.003), (0.0180, 0.013), (0.0120, 0.014), (0.0110, 0.0)], (X(0.132), 0.385, 0.188), (0.04, -0.1, 1), [C.iron, C.iron, C.ink, C.black], 9, METAL)
    b.box((0.034, 0.036, 0.005), (X(0.133), 0.402, 0.211), C.iron, (52, 0, 0), 0.002, mat=METAL)
    # mud guard over the drum
    gd = Buf(); n = 6; rings = []
    for k in range(n):
        a = math.radians(168 + 42 * k / (n - 1)); ro, ri = 0.130, 0.119; rings.append([(X(x), 0.625 + r * math.cos(a), -0.060 + r * math.sin(a)) for x, r in ((-0.262, ri), (-0.266, ro), (0.266, ro), (0.262, ri))])
    loft(gd, rings, te); stamp(b, gd, Matrix.Identity(4))
    for s in (-1, 0, 1): ribbon(b, [(X(0.185 * s), 0.625 + 0.130 * math.cos(math.radians(a)), -0.060 + 0.130 * math.sin(math.radians(a))) for a in (169, 182, 195, 208)], 0.010, 0.0035, C.cream, steps=2, n=6)
    # the drum
    D = V(c, 0.625, -0.060); dr = m.part("drum", D); turned(dr, [(0, -0.276), (0.012, -0.276), (0.012, -0.258), (0.048, -0.256), (0.055, -0.247), (0.055, -0.090), (0.055, 0.090), (0.055, 0.247), (0.048, 0.256), (0.012, 0.258), (0.012, 0.276), (0, 0.276)], D, (1, 0, 0), [C.iron, C.iron, my, my, my, my, my, my, my, C.iron, C.iron], 12, METAL)
    for k in (-1, 0, 1): turned(dr, [(0.050, -0.006), (0.060, -0.005), (0.060, 0.005), (0.050, 0.006)], D + V(0.152 * k, 0, 0), (1, 0, 0), C.iron, 12, METAL)
    for k in range(7):
        for j in range(4):
            A = Matrix.Translation(D) @ rx(90 * j + 26 * k); x = -0.228 + 0.076 * k
            q = Buf(); tine(q, [(x, 0, 0.050), (x, 0.004, 0.084), (x, 0.024, 0.114)], 0.0105, C.steel, C.chrome, 4, 1); stamp(dr, q, A)
    for s, n in ((1, "hand_r"), (-1, "hand_l")):
        p = V(X(g * s), 0, 0); glove(m.part(n, p), p, (0, 1, 0.19), (0.85 * s, 0, -0.5), "r" if s > 0 else "l", 0.0185, (0.35 * s, -0.8, -0.5), 0.6, lite=True)
    m.save()


# ------------------------------------------------------------------------------------------------ baskets
def ring_at(a, b, z, n, e=0.62, off=0.0):
    return [V(x, y, z) for x, y in squircle(a, b, n, e, off)]


def vessel(m, at, tilt):
    """body is turned: its local Z is the axis of the basket, its local origin the middle of the inside bottom. Draw into it with the returned matrix."""
    R = rx(tilt); b = m.part("body", at, rot=R); return b, Matrix.Translation(Vector(at)) @ R


def yarn_heap(m, F, size, depth, dome, r=0.034, e=0.62, taper=1.0, seed=3, n=28, sides=False):
    """The Part "fill": a heap of little balls of yarn, child of body, so local Z runs up the basket. size = half width and half depth at the full level."""
    p = m.part("fill", F.translation, "body"); b = Buf(); rnd = random.Random(seed); A, B = size; rings = []
    levels = (0.0, 0.10, 0.28, 0.46, 0.64, 0.82, 0.97) if sides else (0.0, 0.14, 0.97)
    for j, t in enumerate(levels):
        k = taper + (1 - taper) * t - (0.05 if j == 0 else 0); ring = ring_at(A * k, B * k, depth * t, n, e, 0.0)
        if sides and 0 < j < len(levels) - 1:
            for i, q in enumerate(ring): d = 0.010 * (math.cos((i + (j % 2) * 2) * math.pi / 2) + math.cos(j * math.pi)) - 0.010; l = math.hypot(q.x, q.y); q.x += q.x / l * d; q.y += q.y / l * d
        rings.append(ring)
    top = lambda rho: depth + (dome - r) * (1 - min(rho, 1) ** 2.4)                  # where the middle of a ball sits
    for k in (0.86, 0.62, 0.32): rings.append(ring_at(A * k, B * k, top(k) + r * 0.04, n, e))
    loft(b, rings, C.white, mat=WOOL)
    # balls on a staggered grid that leans on the rim
    sx = r * 1.80; sy = r * 1.58; spots = []
    ny = round((B - r * 0.95) / sy)
    for iy in range(-ny, ny + 1):
        y = iy * (B - r * 0.95) / ny; w = (A - r * 0.95) * (1 - min(1, abs(y) / (B * 1.02)) ** (2 / e)) ** (e / 2); c = max(2, int(w * 2 / sx + 1.45)); c = c - 1 if (c % 2 == 0) == (iy % 2 == 0) and c > 3 else c
        for ix in range(c): spots.append((w * (2 * ix / (c - 1) - 1), y))
    for x, y in spots:
        x += rnd.uniform(-1, 1) * r * 0.14; y += rnd.uniform(-1, 1) * r * 0.14; u, v = abs(x) / A, abs(y) / B; rho = (u ** (2 / e) + v ** (2 / e)) ** (e / 2)
        z = top(rho) - r * 0.06 + rnd.uniform(-1, 1) * r * 0.20; q = Buf(); rr = r * rnd.uniform(0.98, 1.12)
        q.lathe([(rr * math.cos(t), rr * math.sin(t)) for t in (-0.50, 0.22, 0.84)] + [(0, rr)], color=C.white, seg=10, mat=WOOL)
        stamp(b, q, tr(x, y, z) @ rx(rnd.uniform(-9, 9)) @ ry(rnd.uniform(-9, 9)) @ rz(rnd.uniform(0, 36)))
    return stamp(p, b, F, True)


def over_rim(m, x, y, z, arm=0.5, **kw):
    """Both hands closed over a bar that runs left to right at x = CENTRE +- x."""
    for s, n in ((1, "hand_r"), (-1, "hand_l")):
        p = V(CENTRE + x * s, y, z); glove(m.part(n, p), p, (-s, 0, 0), (0.12 * s, -0.42, 1), "r" if s > 0 else "l", arm=(0.40 * s, -0.75, -0.5), skew=0.25, lite=True, **kw)


def basket_1():
    m = Tool("basket_1", ao_dist=0.14); W, D, H = 0.205, 0.150, 0.200; b, F = vessel(m, (CENTRE, 0.125, -0.205), 12); t = Buf(); rnd = random.Random(5)
    grow = lambda z: 0.80 + 0.20 * (max(z, 0) / H) ** 0.8; n = 36; rows = 8
    # woven wall: every strand bows out over one stake and in behind the next
    rings, cols = [ring_at((W + 0.004) * 0.74, (D + 0.004) * 0.74, -0.016, n)], []
    for j in range(rows):
        z0, z1 = -0.012 + j * (H + 0.004) / rows, -0.012 + (j + 1) * (H + 0.004) / rows
        for f in (0.16, 0.5, 0.84):
            z = z0 + (z1 - z0) * f; ring = []
            for i, q in enumerate(ring_at(W * grow(z) + 0.013, D * grow(z) + 0.013, z, n)):
                d = (0.0075 if (i // 2 + j) % 2 else -0.0035) * (1 if f == 0.5 else 0.45) + (0.004 if f == 0.5 else -0.002); l = math.hypot(q.x, q.y); ring.append(V(q.x + q.x / l * d, q.y + q.y / l * d, q.z))
            rings.append(ring)
    loft(t, rings, C.twine, (True, False), ROPE)
    w = [C.twine_light, C.twine, mix(C.twine, C.wood_light, 0.5), C.twine_dark]; base = 0
    for j in range(len(rings) - 1):
        row = max(0, (j - 1) // 3); seam = j % 3 == 0
        for i in range(n):
            c = w[(i // 2 + row) % 2]; c = C.tomato if row == 5 and (i // 2 + row) % 2 == 0 else C.coral if row == 5 else c; t.fc[j * n + i] = shade(c, -0.32) if seam else c
    inner = [ring_at(W * grow(z), D * grow(z), z, 24) for z in (H, H * 0.6, H * 0.25, 0.004)]; inner.append(ring_at(W * 0.4, D * 0.4, 0.0, 24)); loft(t, [r[::-1] for r in inner], [C.twine_dark, shade(C.twine_dark, -0.1)], (False, True), ROPE)
    # rolled rim with a wrapped strand, two rope loops to hold it
    rim = ring_at(W + 0.008, D + 0.008, H + 0.004, 24); t.tube(rim, 0.0155, C.twine_dark, 7, True, ROPE)
    P = Path(rim + [rim[0]]); tw = [P.at(P.length * k / 78, 0.0135 * math.cos(k * math.pi * 2 / 6), 0.0135 * math.sin(k * math.pi * 2 / 6)) for k in range(78)]; t.tube(tw, 0.0072, C.twine_light, 3, True, ROPE)
    G = F.inverted()
    for s in (-1, 1):
        hp = G @ V(CENTRE + 0.25 * s, 0, 0); hd = (G.to_3x3() @ V(0, 1, 0.10)).normalized(); rx0 = (W + 0.004) * s
        t.rope([(rx0 * 0.97, hp.y - 0.066, H - 0.030), (rx0 * 1.06, hp.y - 0.074, H + 0.004), tuple(hp - hd * 0.052), tuple(hp), tuple(hp + hd * 0.052), (rx0 * 1.06, hp.y + 0.080, H + 0.004), (rx0 * 0.97, hp.y + 0.074, H - 0.030)], 0.0125, C.twine_light, 7, smooth_steps=3)
    stamp(b, t, F); yarn_heap(m, F, (W - 0.006, D - 0.006), H, 0.085, r=0.039, taper=0.80)
    for s, n_ in ((1, "hand_r"), (-1, "hand_l")):
        p = V(CENTRE + 0.25 * s, 0, 0); glove(m.part(n_, p), p, (0, 1, 0.10), (0.85 * s, 0, -0.5), "r" if s > 0 else "l", 0.0130, (0.40 * s, -0.75, -0.5), 0.6, lite=True)
    m.save()


def basket_2():
    m = Tool("basket_2", ao_dist=0.14); W, D, H = 0.262, 0.182, 0.235; b, F = vessel(m, (CENTRE, 0.150, -0.232), 12); t = Buf(); mint, dk = C.mint, shade(C.mint, -0.22)
    g = lambda z: 0.80 + 0.20 * z / H; n = 36
    def hoop(z0, z1, th, c):                     # a solid band of wall
        loft(t, [ring_at(W * g(z) + o, D * g(z) + o, z, n) for z, o in ((z0, 0.0), (z0, th), (z1, th), (z1, 0.0))] + [ring_at(W * g(z0), D * g(z0), z0, n)], c, (False, False))
    loft(t, [ring_at(W * 0.62, D * 0.62, -0.012, n), ring_at(W * 0.79, D * 0.79, -0.010, n), ring_at(W * 0.80 + 0.009, D * 0.80 + 0.009, 0.004, n), ring_at(W * g(0.05) + 0.009, D * g(0.05) + 0.009, 0.050, n), ring_at(W * g(0.05), D * g(0.05), 0.050, n), ring_at(W * 0.80, D * 0.80, 0.006, n), ring_at(W * 0.5, D * 0.5, 0.0, n)], [dk, dk, mint, mint, dk, dk])
    hoop(0.118, 0.142, 0.010, mint)
    loft(t, [ring_at(W * g(z) + o, D * g(z) + o, z, n) for z, o in ((0.192, 0.0), (0.192, 0.009), (0.222, 0.010), (0.226, 0.026), (0.236, 0.031), (0.247, 0.026), (0.250, 0.010), (0.244, 0.0), (0.192, 0.0))], [dk, mint, mint, mint, shade(mint, 0.25), shade(mint, 0.25), mint, dk], (False, False))
    P = Path(ring_at(W * g(0.12) + 0.004, D * g(0.12) + 0.004, 0.0, 72) + [ring_at(W * g(0.12) + 0.004, D * g(0.12) + 0.004, 0.0, 72)[0]]); slots = 34
    for k in range(slots):                       # slats with real holes between them
        q = P.at(P.length * k / slots); u = P.at(P.length * k / slots + 0.004) - q; u = u.normalized(); o = V(u.y, -u.x, 0); lean = 0.20 * V(W, D, 0).length / H * 0.72
        for z0, z1 in ((0.046, 0.122), (0.138, 0.196)):
            pts = []
            for z in (z0, z1):
                c = q + o * ((z - 0.12) * lean) + V(0, 0, z); pts += [c - u * 0.0085 - o * 0.003, c + u * 0.0085 - o * 0.003, c + u * 0.0085 + o * 0.0045, c - u * 0.0085 + o * 0.0045]
            t.mesh(pts, [(0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], [dk, mint, mint, mint])
    # a strip of masking tape with somebody's name on it
    tape = Buf(); tape.box((0.150, 0.004, 0.030), (0, 0, 0), C.paper, (0, 0, 0), 0.001); lettering(tape, "Dot's", 0.023, tr(0.0, -0.0025, -0.0115), C.navy, 0.0025, font="Pacifico-Regular.ttf")
    stamp(t, tape, tr(-0.045, -(D * g(0.168) + 0.0085), 0.168) @ rx(-9) @ ry(-4))
    stamp(b, t, F); yarn_heap(m, F, (W - 0.006, D - 0.006), H - 0.004, 0.095, r=0.041, taper=0.80, seed=8, sides=True)
    G = F.inverted()
    for s, n_ in ((1, "hand_r"), (-1, "hand_l")):
        p = F @ V((W + 0.016) * s, (G @ V(0, 0.010, 0)).y, 0.237); glove(m.part(n_, p), p, (0.0, 1, 0.20), (0.75 * s, 0, -0.66), "r" if s > 0 else "l", (0.018, 0.016), (0.40 * s, -0.75, -0.5), 0.6, lite=True)
    m.save()


def basket_3():
    m = Tool("basket_3", ao_dist=0.14); W, D, H = 0.285, 0.215, 0.290; b, F = vessel(m, (CENTRE, 0.275, -0.320), 12); t = Buf(); ch, dk = C.chrome, C.steel; wr = 0.0046
    half = lambda z: (W * (0.86 + 0.14 * z / H), -D * (0.94 + 0.06 * z / H), D * (0.86 + 0.14 * z / H))       # half width, near side, far side
    def loop(z, r, c, seg=5):
        w, y0, y1 = half(z); k = 0.030; t.tube([(-w + k, y0, z), (w - k, y0, z), (w, y0 + k, z), (w, y1 - k, z), (w - k, y1, z), (-w + k, y1, z), (-w, y1 - k, z), (-w, y0 + k, z)], r, c, seg, True, METAL)
    loop(H, 0.0095, ch, 6); loop(0.0, 0.0075, ch, 6)
    for z in (0.070, 0.145, 0.220): loop(z, wr, dk if z == 0.145 else ch, 4)
    def wire(p0, p1, r=wr): t.tube([p0, V(*p0).lerp(V(*p1), 0.5), p1], r, ch, 4, mat=METAL)
    w0, a0, c0 = half(0); w1, a1, c1 = half(H)
    for k in range(9): f = (k - 4) / 4.6; wire((w0 * f, a0, 0), (w1 * f, a1, H)); wire((w0 * f, c0, 0), (w1 * f, c1, H))
    for k in range(6):
        f = (k + 0.5) / 6
        for s in (-1, 1): wire((w0 * s, a0 + (c0 - a0) * f, 0), (w1 * s, a1 + (c1 - a1) * f, H))
        t.tube([(-w0, a0 + (c0 - a0) * f, 0), (0, a0 + (c0 - a0) * f, -0.002), (w0, a0 + (c0 - a0) * f, 0)], wr, ch, 4, mat=METAL)
    for k in range(7): x = w0 * (k - 3) / 3.5; t.tube([(x, a0, 0.005), (x, 0, 0.004), (x, c0, 0.005)], wr, ch, 4, mat=METAL)
    # the saw went through here: stumps of the missing half, painted with tape
    for s in (-1, 1):
        for z, l in ((H - 0.020, 0.052), (0.070, 0.034)): w, y0, y1 = half(z); t.tube([(w * s * 0.98, y1 - 0.02, z), (w * s, y1 + l, z + 0.002)], 0.0085, ch, 6, mat=METAL); turned(t, [(0.0095, -0.010), (0.0125, -0.008), (0.0125, 0.008), (0.0095, 0.010), (0, 0.0105)], (w * s, y1 + l, z + 0.002), (0, 1, 0), C.tomato, 8)
    # one front wheel that never agreed with the others
    wx, wy = -w0 * 0.78, a0 + 0.050; turned(t, [(0.014, 0), (0.014, 0.018), (0.006, 0.020), (0.006, 0.034)], (wx, wy, 0.002), (0, 0, -1), dk, 8, METAL)
    # push bar with a plastic sleeve, held by two bent arms
    G = F.inverted(); bar = G @ V(CENTRE, 0, 0)
    for s in (-1, 1):
        x = 0.330 * s; t.tube([(w1 * s, a1 + 0.085, H - 0.004), (x * 0.985, a1 + 0.055, H + 0.010), (x, bar.y + 0.030, bar.z + 0.004), (x, bar.y, bar.z)], 0.0110, ch, 7, mat=METAL, smooth_steps=3)
        turned(t, [(0, 0), (0.0130, 0), (0.0215, 0.003), (0.0215, 0.022), (0.0160, 0.030)], (0.345 * s, bar.y, bar.z), (-s, 0, 0), C.ink, 10)
    turned(t, [(0.0160, -0.316), (0.0165, -0.295), (0.0165, -0.172), (0.0165, -0.146), (0.0165, 0.146), (0.0165, 0.172), (0.0165, 0.295), (0.0160, 0.316)], bar, (1, 0, 0), C.tomato, 10)
    t.box((0.250, 0.060, 0.030), tuple(bar + V(0, 0.004, 0.002)), C.tomato, (0, 0, 0), 0.010); t.box((0.230, 0.050, 0.004), tuple(bar + V(0, 0.002, 0.0175)), C.cream, (0, 0, 0), 0.001)
    lettering(t, "HALF OFF", 0.030, Matrix.Translation(bar + V(0, -0.013, 0.0195)) @ rx(-90), C.tomato, 0.003)
    stamp(b, t, F)
    c = F @ V(wx, wy, -0.034); whl = m.part("wheel", c + V(0, 0, -0.030))
    for s in (-1, 1): b.box((0.004, 0.024, 0.052), tuple(c + V(0.014 * s, 0, -0.016)), dk, bevel=0.001, mat=METAL)
    b.box((0.032, 0.026, 0.006), tuple(c + V(0, 0, 0.009)), dk, bevel=0.002, mat=METAL); turned(whl, [(0, -0.011), (0.020, -0.011), (0.030, -0.007), (0.030, 0.007), (0.020, 0.011), (0, 0.011)], c + V(0, 0, -0.030), (1, 0, 0), [C.cream, C.rubber, C.rubber, C.rubber, C.cream], 12)
    yarn_heap(m, F, (W - 0.012, D - 0.010), H - 0.006, 0.100, r=0.044, e=0.36, taper=0.86, seed=2, n=32, sides=True)
    over_rim(m, 0.25, 0, 0, r=0.0165); m.save()


def basket_4():
    m = Tool("basket_4", ao_dist=0.18); W, D, H = 0.360, 0.225, 0.290; b, F = vessel(m, (CENTRE, 0.298, -0.325), 12); t = Buf(); n = 32; e = 0.80; out, inn = C.coral, C.white
    prof_in = ((0.0, 0.50), (0.006, 0.66), (0.034, 0.80), (0.090, 0.89), (0.180, 0.95), (H - 0.008, 1.0))
    rise = lambda q, z: V(q.x, q.y, q.z + 0.034 * max(0, abs(q.x) / W - 0.45) ** 1.6 * (z / H) ** 3 * 2.2)      # the ends sweep up
    R = lambda k, o, z: [rise(q, z) for q in ring_at(W * k + o, D * k + o, z, n, e)]
    rings = [R(0.50, 0.0, -0.022), R(0.70, 0.006, -0.018), R(0.84, 0.014, 0.020), R(0.91, 0.016, 0.085), R(0.96, 0.016, 0.170), R(0.99, 0.015, 0.225), R(1.0, 0.016, H - 0.026)]
    rings += [R(1.0, 0.040, H - 0.022), R(1.0, 0.050, H - 0.004), R(1.0, 0.040, H + 0.014), R(1.0, 0.016, H + 0.018), R(1.0, 0.0, H - 0.004)]; rings += [R(k, 0.0, z) for z, k in prof_in[::-1][1:]]
    loft(t, rings, [out] * 5 + [C.cream] + [C.cream] * 5 + [inn] * 6, mat=PAINT)
    for s in (-1, 1):                            # brass claw feet
        for q in (-1, 1):
            x, y = 0.240 * s, 0.135 * q; o = V(s * 0.75, q * 0.65, 0)
            t.tube([(x * 0.94, y * 0.94, 0.030), tuple(V(x, y, -0.010) + o * 0.034), tuple(V(x, y, -0.040) + o * 0.030), tuple(V(x, y, -0.062) + o * 0.040)], [0.030, 0.026, 0.017, 0.022], C.brass, 8, mat=METAL, smooth_steps=2)
            for k in (-1, 0, 1):
                d = (rz(k * 34).to_3x3() @ o).normalized(); t.ball(0.0125, tuple(V(x, y, -0.070) + o * 0.040 + d * 0.022), C.brass, 7, 5, mat=METAL)
    # taps at the far end, and the plug on its chain
    for x, c in ((-0.040, C.tomato), (0.040, C.sky)):
        turned(t, [(0.010, 0), (0.010, 0.022), (0.006, 0.024), (0.006, 0.034)], (x, D + 0.026, H + 0.012), (0, 0, 1), C.brass, 8, METAL); turned(t, [(0, 0), (0.016, 0.001), (0.019, 0.008), (0.014, 0.014), (0, 0.015)], (x, D + 0.026, H + 0.044), (0, 0, 1), c, 6)
    t.tube([(0, D + 0.028, H + 0.008), (0, D + 0.028, H + 0.050), (0, D + 0.004, H + 0.074), (0, D - 0.030, H + 0.066), (0, D - 0.040, H + 0.048)], [0.012, 0.012, 0.0115, 0.011, 0.0125], C.brass, 8, mat=METAL, smooth_steps=3)
    # towel bar on the near side: this is what the hands hold
    G = F.inverted(); bar = G @ V(CENTRE, 0, 0)
    turned(t, [(0, -0.342), (0.014, -0.340), (0.019, -0.330), (0.014, -0.320), (0.0130, -0.312), (0.0130, -0.140), (0.0130, 0.140), (0.0130, 0.312), (0.014, 0.320), (0.019, 0.330), (0.014, 0.340), (0, 0.342)], bar, (1, 0, 0), C.brass, 10, METAL)
    for x in (-0.135, 0.135):
        t.tube([(x, bar.y, bar.z), (x, bar.y + 0.030, bar.z - 0.004), (x, -D * 0.97, H - 0.052)], [0.010, 0.0105, 0.012], C.brass, 7, mat=METAL, smooth_steps=2); turned(t, [(0.026, -0.006), (0.026, 0.004), (0.018, 0.009), (0.010, 0.011)], (x, -D - 0.012, H - 0.050), (0, -1, -0.1), C.brass, 10, METAL)
    stamp(b, t, F); yarn_heap(m, F, (W - 0.008, D - 0.008), H - 0.010, 0.120, r=0.050, e=0.80, taper=0.90, seed=11)
    over_rim(m, 0.25, 0, 0, r=0.0130); m.save()


# ------------------------------------------------------------------------------------------------ power tools
def grinder_1():
    m = Tool("grinder_1", ao_dist=0.14); b = m.part("body"); pitch = 14; T = rx(pitch); t = Buf(); red = C.tomato; ink = C.rubber
    along = lambda prof, c, seg=14, mat=PAINT, at=(0, 0, 0): turned(t, prof, at, (0, 1, 0), c, seg, mat)
    along([(0.026, -0.085), (0.0315, -0.078), (0.0300, -0.040), (0.0285, 0.010), (0.0310, 0.060), (0.0330, 0.075)], ink, 12)
    along([(0.0330, 0.070), (0.0450, 0.084), (0.0480, 0.098), (0.0480, 0.170), (0.0450, 0.186), (0.0400, 0.194)], red)
    along([(0.0470, 0.104), (0.0500, 0.106), (0.0500, 0.116), (0.0470, 0.118)], C.cream)
    for k in range(5):                           # cooling slots on both flanks
        for s in (-1, 1): t.box((0.006, 0.0085, 0.044), (0.0455 * s, 0.130 + k * 0.0125, 0.004), C.ink, (0, 0, 0), 0.002)
    # battery at the near end, with three little lamps
    t.box((0.072, 0.062, 0.088), (0, -0.112, -0.012), red, (0, 0, 0), 0.012, taper=0.94); t.box((0.076, 0.030, 0.060), (0, -0.112, -0.018), C.cream, bevel=0.008); t.box((0.052, 0.006, 0.030), (0, -0.1425, -0.002), C.ink, bevel=0.003)
    for k in range(3): t.ball(0.0062, (-0.015 + 0.015 * k, -0.1455, -0.002), C.mint if k < 2 else C.mustard, 7, 4, mat=NEON, glow=0.8)
    lettering(t, "40V", 0.014, tr(0, -0.1430, -0.0335), C.cream, 0.003)
    # gear head
    along([(0.0400, 0.190), (0.0420, 0.196), (0.0420, 0.206), (0.034, 0.212), (0, 0.212)], C.steel, 12, METAL); t.box((0.070, 0.074, 0.066), (0, 0.246, 0), C.iron, bevel=0.016, mat=METAL)
    for y in (0.222, 0.270):
        for z in (-0.022, 0.022): bolt(t, (0.034, y, z), (1, 0, 0), 0.0065, C.chrome)
    turned(t, [(0.026, 0.030), (0.028, 0.034), (0.028, 0.046), (0.016, 0.048), (0, 0.048)], (0, 0.256, 0), (-1, 0, 0), C.steel, 12, METAL)
    turned(t, [(0.012, 0), (0.0120, 0.012), (0.0215, 0.014), (0.0215, 0.022), (0.0165, 0.030), (0.0180, 0.110), (0.0205, 0.118), (0.0140, 0.126), (0, 0.127)], (0.032, 0.250, 0.004), (1, -0.10, 0.22), [C.steel, C.steel] + [ink] * 6, 10)
    # switch and guard
    t.box((0.018, 0.052, 0.012), (-0.006, 0.048, 0.034), C.mustard, (5, 0, 0), 0.004); dx = -0.062; c0 = V(dx, 0.256, 0); R = 0.112
    th = [math.radians(a) for a in range(62, 247, 23)]
    g1 = Buf(); loft(g1, [[(x, 0.256 + r * math.cos(a), r * math.sin(a)) for x, r in ((dx + 0.022, R + 0.004), (dx - 0.020, R + 0.004), (dx - 0.020, R + 0.010), (dx + 0.027, R + 0.010), (dx + 0.027, 0.028), (dx + 0.022, 0.028))] for a in th], C.mustard); stamp(t, g1, Matrix.Identity(4))
    stamp(b, t, T); P = T @ c0; d = m.part("disc", P); q = Buf(); n = 14; pts = []
    for k in range(n):
        for a, r in ((0.00, 0.105), (0.70, 0.105), (0.74, 0.097), (0.96, 0.097)): an = 2 * math.pi * (k + a) / n; pts.append((r * math.sin(an), r * math.cos(an)))
    loft(q, [[(x, z, y) for x, z in pts] for y in (-0.0032, 0.0032)], C.steel, mat=METAL)
    for s in (-1, 1):
        rr = [(0.062, 0.0032 * s), (0.060, 0.0050 * s), (0.020, 0.0052 * s)]; w = Buf()
        for k in range(12):
            a0, a1 = 2 * math.pi * k / 12, 2 * math.pi * (k + 1) / 12; f = lambda r, y, a: (r * math.sin(a), r * math.cos(a), y); fc = [(0, 1, 2, 3), (3, 2, 4, 5)]
            w.mesh([f(*rr[0], a0), f(*rr[0], a1), f(*rr[1], a1), f(*rr[1], a0), f(*rr[2], a1), f(*rr[2], a0)], [x[::-1] for x in fc] if s > 0 else fc, red if k % 2 else C.cream)
        stamp(q, w, Matrix.Identity(4)); turned(q, [(0.022, 0.003), (0.022, 0.009), (0.013, 0.010), (0.013, 0.017), (0, 0.018)], (0, 0, 0), (0, 0, s), C.iron, 6, METAL)
    stamp(d, q, Matrix.Translation(P) @ ry(90))
    ax = T.to_3x3() @ V(0, 1, 0); glove(m.part("hand_r"), (0, 0, 0), ax, (0.9, 0, -0.35), "r", 0.0295, (0.30, -0.80, -0.5), 0.6, "along", lite=True); m.save()


def grinder_2():
    m = Tool("grinder_2", ao_dist=0.14); b = m.part("body"); te, br, cr = C.teal, C.brass, C.cream; ba = V(0, 0, 0.092); pitch = 3; T = Matrix.Translation(ba) @ rx(pitch); t = Buf()
    along = lambda prof, c, seg=14, mat=PAINT, **k: turned(t, prof, (0, 0, 0), (0, 1, 0), c, seg, mat, **k)
    along([(0, -0.128), (0.020, -0.126), (0.024, -0.118), (0.040, -0.108), (0.046, -0.092), (0.046, -0.020), (0.044, 0.030), (0.036, 0.050), (0.030, 0.058)], [br, br, br, te, te, te, te, te], 14)
    along([(0.0455, -0.084), (0.0495, -0.080), (0.0495, -0.070), (0.0455, -0.066)], cr); along([(0.0455, -0.056), (0.0495, -0.053), (0.0495, -0.048), (0.0455, -0.045)], br, 14, METAL)
    # brass rings like a stack of washers, then the nozzle
    for k, r in enumerate((0.047, 0.043, 0.039, 0.035)): along([(0.024, 0.056 + k * 0.021), (r, 0.058 + k * 0.021), (r, 0.066 + k * 0.021), (0.024, 0.068 + k * 0.021)], br, 14, METAL)
    along([(0.0215, 0.050), (0.0215, 0.100), (0.0215, 0.142)], C.iron, 10, METAL)
    along([(0.020, 0.138), (0.031, 0.142), (0.033, 0.152), (0.033, 0.190), (0.030, 0.198)], te); along([(0.0325, 0.164), (0.0360, 0.166), (0.0360, 0.178), (0.0325, 0.180)], br, 14, METAL)
    along([(0.029, 0.196), (0.030, 0.206), (0.018, 0.262), (0.0205, 0.268), (0.0205, 0.278), (0.0150, 0.282), (0.0110, 0.276)], [br, br, cr, cr, cr, C.iron], 12, METAL)
    # glass chamber on top, where the plasma lives
    cap = lambda y, w: turned(t, [(0, 0), (0.018, 0), (0.0215, 0.002), (0.0215, 0.010), (0.018, 0.012)], (0, y, 0.0660), (0, w, 0), br, 10, METAL)
    cap(-0.078, 1); cap(0.030, -1); t.box((0.020, 0.018, 0.026), (0, -0.070, 0.046), br, bevel=0.004, mat=METAL); t.box((0.020, 0.018, 0.026), (0, 0.022, 0.046), br, bevel=0.004, mat=METAL)
    # dorsal fin and side wings, very atomic age
    t.prism([(-0.040, 0.0), (0.034, 0.0), (-0.018, 0.040), (-0.052, 0.046)], 0.010, (0, 0.158, 0.028), C.tomato, (0, 0, 90), 0.003)
    for s in (-1, 1): stamp(t, Buf().prism([(-0.052, 0.0), (0.040, 0.0), (-0.030, 0.030), (-0.066, 0.034)], 0.009, (0, 0, 0), C.tomato, (0, 0, 90), 0.003), tr(0.040 * s, -0.050, 0) @ ry(90 * s + 12 * s))
    stamp(b, t, T)
    # face of the player's side: a little dial with a needle and two lamps
    gauge(m, b, T @ V(0, -0.130, 0.0), (0, -1, 0.16), 0.027, "needle", turn=-35)
    for s in (-1, 1): b.ball(0.0065, tuple(T @ V(0.030 * s, -0.110, 0.026)), C.mint if s < 0 else C.mustard, 7, 4, mat=NEON, glow=0.9)
    # grip, trigger, hose
    ax = V(0, 0.26, 1).normalized(); G = frame((0, 0, 0), ax, (1, 0, 0))
    h = Buf(); loft(h, [[V(x, y - 0.004, z) for x, y in squircle(0.0175 * k, 0.0235 * k, 10, 0.8)] for z, k in ((-0.084, 0.82), (-0.080, 1.04), (-0.040, 0.98), (0.0, 0.96), (0.045, 1.04), (0.066, 1.10))], [br] + [C.plum] * 4); stamp(b, h, G)
    b.box((0.013, 0.015, 0.036), (0, 0.046, 0.030), C.tomato, (-10, 0, 0), 0.005); b.tube([(0, 0.024, -0.006), (0, 0.062, -0.002), (0, 0.078, 0.028), (0, 0.072, 0.058)], 0.0055, br, 7, mat=METAL, smooth_steps=3)
    e = G @ V(0, -0.004, -0.084); turned(b, [(0.015, -0.004), (0.017, 0.0), (0.017, 0.014), (0.012, 0.018)], e, -ax, br, 8, METAL); b.tube([tuple(e), tuple(e - ax * 0.040), (0.010, -0.080, -0.170), (0.060, -0.200, -0.230), (0.100, -0.340, -0.260)], 0.0105, C.rubber, 8, smooth_steps=3)
    # everything that glows is its own part, so it can flicker
    gp = T @ V(0, 0.285, 0); gl = m.part("glow", gp); q = Buf(); sky = C.sky
    turned(q, [(0.0130, 0.270), (0.0150, 0.282), (0.0125, 0.296), (0, 0.306)], (0, 0, 0), (0, 1, 0), sky, 10, NEON, 1.0)
    turned(q, [(0, -0.070), (0.0140, -0.066), (0.0165, -0.050), (0.0165, 0.006), (0.0140, 0.020), (0, 0.024)], (0, 0, 0.0660), (0, 1, 0), sky, 10, NEON, 0.85)
    for k in range(3): turned(q, [(0.0222, -0.002), (0.0236, 0.0), (0.0222, 0.002)], (0, 0.072 + 0.021 * k, 0), (0, 1, 0), sky, 10, NEON, 0.7)
    stamp(gl, q, T); glove(m.part("hand_r"), (0, 0, 0), ax, (1, 0, 0), "r", (0.020, 0.023), (0.22, -0.78, -0.58), 0.45, lite=True); m.save()


# ------------------------------------------------------------------------------------------------ listening devices
def tin(p, M, r, h, color=C.chrome, seg=16, open_end=True, ribs=True):
    """A tin can along local Z from 0 (closed, with rings) to h (open)."""
    b = Buf(); e = r * 0.06
    b.lathe([(0, 0.004), (r * 0.62, 0.004), (r * 0.66, 0.0005), (r * 0.90, 0.0005), (r * 0.94, 0.004), (r * 0.97, -0.003), (r * 1.06, -0.003), (r * 1.06, 0.004), (r, 0.008)], color=[C.steel, C.steel, color, C.steel, color, color, color, color], seg=seg, mat=METAL)
    zs = [(r, 0.008)]
    if ribs:
        for k in (0.34, 0.42, 0.50, 0.58): zs += [(r, h * k - h * 0.018), (r * 0.965, h * k), (r, h * k + h * 0.018)]
    zs += [(r, h - 0.010), (r * 1.06, h - 0.006), (r * 1.06, h), (r * 0.97, h), (r * 0.95, h - 0.006)]; b.lathe(zs, color=color, seg=seg, mat=METAL)
    b.lathe([(r * 0.95, h - 0.006), (r * 0.95, h * 0.5), (r * 0.95, 0.012), (0, 0.010)], color=[shade(color, -0.25), shade(color, -0.45), shade(color, -0.6)], seg=seg, mat=METAL)
    return stamp(p, b, M)


def can_1():
    m = Tool("can_1", ao_dist=0.14); b = m.part("body"); d = V(-0.16, 1, 0.34).normalized(); R, L = 0.058, 0.235; z0 = -0.075; F = frame((0, 0, 0), d, (1, 0, 0)); Fz = F @ tr(0, 0, z0)
    tin(b, Fz, R, L)
    # the paper label, torn at one edge and curling away
    q = Buf(); n = 15; a0, a1 = math.radians(-160), math.radians(66); rows = ((0.052, C.tomato), (0.074, C.tomato), (0.080, C.cream), (0.150, C.cream), (0.156, C.tomato), (0.196, C.tomato))
    f = lambda a, z, o=0.0: V((R + 0.0016 + o) * math.sin(a), -(R + 0.0016 + o) * math.cos(a), z); rag = (0.0, 0.010, -0.004, 0.013, 0.004, 0.016)
    for k in range(n):
        u0, u1 = a0 + (a1 - a0) * k / n, a0 + (a1 - a0) * (k + 1) / n; w = lambda a: 0.036 * max(0, (a - a1 + 0.56) / 0.56) ** 2
        for j in range(5):
            r0, r1 = (rag[j] if k == 0 else 0) * 4, (rag[j + 1] if k == 0 else 0) * 4; zA, zB = rows[j][0], rows[j + 1][0]
            pts = [f(u0 + r0, zA, w(u0)), f(u1, zA, w(u1)), f(u1, zB, w(u1)), f(u0 + r1, zB, w(u0))]; c = rows[j][1]
            q.mesh(pts, [(0, 1, 2, 3)], c)
            if k > n - 6: q.mesh([p_ * V(1, 1, 1).length / math.sqrt(3) - V(p_.x, p_.y, 0).normalized() * 0.0011 for p_ in pts], [(3, 2, 1, 0)], C.paper)
    stamp(b, q, Fz @ Matrix.Diagonal((1, 1, 1, 1)))
    lettering(b, "SOUP", 0.034, Fz @ rz(-27) @ tr(0, -R - 0.0018, 0.097), C.navy, 0.003, R, spacing=0.92)
    # string: knotted through the bottom, off to the player's ear
    k0 = Fz @ V(0, 0, -0.002); bk = -d
    b.ball(0.0115, tuple(k0 + bk * 0.006), C.twine, 7, 5, mat=ROPE); turned(b, [(0.010, -0.0035), (0.0150, 0), (0.010, 0.0035)], k0 + bk * 0.006, (0.3, 0.6, 1), C.twine_light, 8, ROPE)
    b.rope([tuple(k0), tuple(k0 + bk * 0.030), (-0.055, -0.185, -0.085), (-0.140, -0.285, -0.120), (-0.270, -0.400, -0.130), (-0.420, -0.520, -0.050)], 0.0058, C.twine_light, 7, smooth_steps=4)
    b.rope([tuple(k0 + bk * 0.010), tuple(k0 + bk * 0.022 + V(0.018, 0, -0.016)), tuple(k0 + bk * 0.030 + V(0.026, 0, -0.040))], [0.0052, 0.0046, 0.0066], C.twine, 6, smooth_steps=2)
    glove(m.part("hand_r"), (0, 0, 0), d, (0.72, 0, -0.70), "r", R, (0.34, -0.78, -0.5), 0.5, [(0.030, -0.066, 0.060), (0.004, -0.078, 0.084), (-0.016, -0.076, 0.112), (-0.026, -0.072, 0.132)], end=150, lite=True); m.save()


def can_2():
    m = Tool("can_2", ao_dist=0.15); b = m.part("body"); o = V(0, 0.0, 0.138); T = Matrix.Translation(o) @ rx(6); t = Buf(); br = C.brass
    # the horn, a flower of eight petals
    n = 24; prof = ((0.016, 0.030), (0.019, 0.090), (0.026, 0.140), (0.040, 0.190), (0.064, 0.232), (0.098, 0.262), (0.128, 0.274)); pet = lambda k, r: 1 + 0.075 * max(0, (r - 0.03) / 0.1) * math.cos(k * math.pi * 2 / 3)
    ring = lambda r, y: [V(r * pet(k, r) * math.cos(2 * math.pi * k / n), y - (0.010 * max(0, (r - 0.05) / 0.08) * math.cos(k * math.pi * 2 / 3)), r * pet(k, r) * math.sin(2 * math.pi * k / n)) for k in range(n)]
    outer = [ring(r, y)[::-1] for r, y in prof]; inner = [ring(r * 0.93, y + 0.005)[::-1] for r, y in prof[::-1]]
    loft(t, outer, [br, br, br, br, br, br, shade(br, 0.2)], (False, False), METAL); loft(t, [outer[-1], ring(0.134, 0.279)[::-1], inner[0]], shade(br, 0.25), (False, False), METAL); loft(t, inner, [C.tomato, C.tomato, C.tomato, shade(C.tomato, -0.4), shade(C.tomato, -0.6), C.black], (False, True))
    for y, r in ((0.060, 0.024), (0.128, 0.030)): turned(t, [(r - 0.006, -0.006), (r, -0.004), (r, 0.004), (r - 0.006, 0.006)], (0, y, 0), (0, 1, 0), br, 12, METAL)
    # two cans, taped on either side of the neck, mouths towards the player
    for s in (-1, 1):
        F = Matrix.Translation(V(0.050 * s, 0.104, 0.004)) @ rx(90); tin(t, F, 0.042, 0.150, C.chrome if s < 0 else C.steel, 14)
        if s > 0:
            lb = [V(0.0436 * math.cos(a), 0.0436 * math.sin(a), 0) for a in np.linspace(math.radians(-20), math.radians(200), 11)]
            w = Buf(); loft(w, [[q + V(0, 0, z) for q in lb] for z in (0.032, 0.062, 0.068, 0.104)], [C.mint, C.cream, C.mint], (False, False), closed=False); stamp(t, w, F)
    for y, tilt_ in ((0.074, 3), (-0.012, -4)):  # tomato tape all the way round
        band = [(x, z) for x, z in squircle(0.0985, 0.0480, 20, 0.60)]; w = Buf(); loft(w, [[V(x * k, y_, z * k) for x, z in band][::-1] for y_, k in ((-0.014, 0.985), (-0.013, 1.012), (0.013, 1.012), (0.014, 0.985), (-0.014, 0.985))], C.tomato, (False, False)); stamp(t, w, tr(0, y, 0.004) @ rz(tilt_))
    t.box((0.026, 0.020, 0.004), (0.060, 0.078, 0.0530), C.tomato, (8, 0, 24), 0.001)
    # dial box between the cans
    t.box((0.050, 0.060, 0.046), (0, -0.026, 0.058), C.wood, (0, 0, 0), 0.008, mat=WOOD); t.box((0.054, 0.010, 0.050), (0, 0.000, 0.058), br, bevel=0.002, mat=METAL)
    stamp(b, t, T); P = T @ V(0, -0.058, 0.060); gauge(m, b, P, (0, -1, 0), 0.034, "dial", turn=-30)
    turned(b, [(0.010, 0), (0.0115, 0.002), (0.0115, 0.012), (0.008, 0.015), (0, 0.015)], T @ V(0.0, -0.026, 0.080), (0, 0, 1), C.ink, 8)
    # turned wooden grip
    ax = V(0, 0.16, 1).normalized(); turned(b, [(0, -0.082), (0.016, -0.081), (0.0235, -0.070), (0.0215, -0.058), (0.0185, -0.030), (0.0195, 0.015), (0.0180, 0.050), (0.0230, 0.062), (0.0230, 0.104)], (0, 0, 0), ax, [C.wood_dark] * 2 + [C.wood] * 5 + [br], 10, WOOD)
    glove(m.part("hand_r"), (0, 0, 0), ax, (1, 0, 0), "r", 0.0195, (0.22, -0.78, -0.58), 0.45, lite=True); m.save()


# ------------------------------------------------------------------------------------------------ rockets
def on_ball(p, text, size, R, z, color, centre, depth=0.004, tilt=0.0):
    """Lettering that hugs a sphere of radius R around `centre`, z = height of the baseline over its equator."""
    b = Buf(); lettering(b, text, size, Matrix.Identity(4), color, depth)
    for v in b.v: a, e, rr = v.x / R, (v.z + z) / R, R - v.y; v.x, v.y, v.z = rr * math.sin(a) * math.cos(e), -rr * math.cos(a) * math.cos(e), rr * math.sin(e)
    return stamp(p, b, tr(*centre) @ ry(tilt))


def candy(p, r0, r1, z0, z1, a, b_, seg=16, rows=6, twist=1.0, every=4):
    """A paper tube with a spiral stripe."""
    n0 = len(p.f); rings = [[V((r0 + (r1 - r0) * j / rows) * math.cos(2 * math.pi * (k + j * twist) / seg), (r0 + (r1 - r0) * j / rows) * math.sin(2 * math.pi * (k + j * twist) / seg), z0 + (z1 - z0) * j / rows) for k in range(seg)] for j in range(rows + 1)]
    loft(p, rings, a, (False, False))
    for j in range(rows):
        for k in range(seg):
            if k % every < every / 2: p.fc[n0 + j * seg + k] = b_


def fin(p, pts, ang, th, color, bevel=0.003):
    """A flat fin, outline (distance from the middle, height), turned to the angle ang."""
    return stamp(p, Buf().prism(pts[::-1] if sum(pts[i - 1][0] * pts[i][1] - pts[i][0] * pts[i - 1][1] for i in range(len(pts))) < 0 else pts, th, color=color, bevel=bevel), rz(ang))


def fuse_tip(p, at, way, color=C.twine_dark):
    turned(p, [(0.0062, -0.004), (0.0085, 0.0), (0.0075, 0.010), (0.0035, 0.016), (0, 0.017)], at, way, [color, C.mustard, C.tomato, C.tomato], 7, NEON, 0.5)


def cherry_bomb(b, f):
    """Looks like a cherry, stands on four leaves. The stalk is the fuse."""
    leaf, red = C.leaf, C.tomato
    turned(b, [(0, 0.006), (0.020, 0.006), (0.029, 0.004), (0.024, 0.030)], (0, 0, 0), (0, 0, 1), [C.black, C.black, C.iron], 12, METAL)
    candy(b, 0.0360, 0.0340, 0.026, 0.160, C.cream, C.pink, 16, 6)
    turned(b, [(0.024, 0.024), (0.0385, 0.024), (0.0405, 0.028), (0.0405, 0.036), (0.0385, 0.040), (0.0350, 0.040)], (0, 0, 0), (0, 0, 1), red, 16)
    for k in range(4):
        fin(b, [(0.028, 0.030), (0.052, 0.006), (0.078, 0.000), (0.100, 0.018), (0.104, 0.046), (0.088, 0.082), (0.062, 0.102), (0.030, 0.108)], 45 + 90 * k, 0.012, leaf if k % 2 else shade(leaf, -0.12), 0.004)
        fin(b, [(0.034, 0.048), (0.092, 0.036), (0.096, 0.042), (0.034, 0.060)], 45 + 90 * k, 0.0155, shade(leaf, 0.30), 0.0)
    c = V(0, 0, 0.232); R = 0.086; prof = []
    for k in range(10):
        e = math.radians(-76 + 152 * k / 9); prof.append((R * math.cos(e) * (1 + 0.03 * math.cos(e)), R * math.sin(e) * 0.96))
    prof += [(0.013, R * 0.84), (0.004, R * 0.76), (0, R * 0.75)]; turned(b, prof, c, (0, 0, 1), [shade(red, -0.22), shade(red, -0.12)] + [red] * 6 + [shade(red, -0.15)] * 3, 18)
    for k in range(6):                           # green collar
        a = 60 * k + 30; q = Buf(); q.mesh([(0.026, -0.020, 0.146), (0.026, 0.020, 0.146), (0.056, 0.020, 0.160), (0.056, -0.020, 0.160), (0.083, 0.0, 0.196), (0.050, 0.0, 0.153)], [(0, 1, 5), (1, 2, 5), (2, 4, 5), (4, 3, 5), (3, 0, 5), (1, 0, 3, 4, 2)], leaf); stamp(b, q, rz(a))
    g = Buf(); sk = lambda a, e, o=0.0016: V((R * math.cos(e) * (1 + 0.03 * math.cos(e)) + o) * math.sin(a), -(R * math.cos(e) * (1 + 0.03 * math.cos(e)) + o) * math.cos(a), R * math.sin(e) * 0.96 + o * 0.5)
    for k in range(5):                           # the painted glint
        a0, a1 = -1.12 + 0.16 * k, -1.12 + 0.16 * (k + 1); w0, w1 = (0.03, 0.085, 0.105, 0.105, 0.085, 0.03)[k:k + 2]; m0, m1 = (0.50 + 0.05 * math.sin(math.pi * j / 5) for j in (k, k + 1)); g.mesh([sk(a0, m0 - w0), sk(a1, m1 - w1), sk(a1, m1 + w1), sk(a0, m0 + w0)], [(0, 1, 2, 3)], mix(red, C.white, 0.82))
    q = Buf(); q.mesh([sk(-0.22, 0.46), sk(-0.12, 0.42), sk(-0.04, 0.48), sk(-0.06, 0.58), sk(-0.17, 0.60)], [(0, 1, 2, 3, 4)], mix(red, C.white, 0.82)); stamp(g, q, Matrix.Identity(4))
    stamp(b, g, tr(*c), ghost=True); on_ball(b, "CHERRY", 0.0275, R * 1.028, -0.012, C.cream, c, 0.0045, -3); on_ball(b, "BOMB", 0.0250, R * 1.026, -0.046, C.cream, c, 0.0045, -3)
    P = c + V(0, 0, R * 0.74); f.tube([P - V(0, 0, 0.004), P + V(0.003, 0, 0.030), P + V(0.016, -0.004, 0.064), P + V(0.042, -0.010, 0.088), P + V(0.062, -0.014, 0.092)], [0.0070, 0.0055, 0.0052, 0.0054, 0.0060], C.cactus_dark, 7, mat=ROPE, smooth_steps=3)
    fuse_tip(f, P + V(0.064, -0.0145, 0.092), (1, -0.2, 0.1), C.cactus_dark); return P


def grand_finale(b, f):
    """One paper tube wearing a crown of five small rockets and a star."""
    pl, my, cr = C.plum, C.mustard, C.cream; R = 0.047
    turned(b, [(0, 0.008), (0.026, 0.008), (0.036, 0.004), (0.030, 0.036)], (0, 0, 0), (0, 0, 1), [C.black, C.black, C.iron], 14, METAL)
    candy(b, R, R, 0.034, 0.182, my, pl, 16, 6); turned(b, [(0.030, 0.030), (R + 0.003, 0.030), (R + 0.005, 0.034), (R + 0.005, 0.042), (R + 0.002, 0.046)], (0, 0, 0), (0, 0, 1), C.coral, 16)
    for k in range(4): fin(b, [(R - 0.010, 0.036), (0.088, 0.000), (0.112, 0.000), (0.108, 0.034), (0.082, 0.072), (R - 0.010, 0.112)], 45 + 90 * k, 0.011, C.coral, 0.003); fin(b, [(0.092, 0.010), (0.106, 0.010), (0.103, 0.030), (0.092, 0.044)], 45 + 90 * k, 0.0145, cr, 0.0)
    turned(b, [(R, 0.180), (R + 0.0045, 0.181), (R + 0.0045, 0.190), (R + 0.0025, 0.191), (R + 0.0025, 0.302), (R + 0.0045, 0.303), (R + 0.0045, 0.312), (R, 0.313)], (0, 0, 0), (0, 0, 1), [C.tomato, C.tomato, C.tomato, cr, C.tomato, C.tomato, C.tomato], 18)
    for txt, z, sz, c in (("GRAND", 0.2730, 0.0210, pl), ("FINALE", 0.2440, 0.0200, pl), ("JR.", 0.2015, 0.0330, C.tomato)): lettering(b, txt, sz, tr(0, -R - 0.0025, z), c, 0.003, R + 0.0025, spacing=0.92)
    turned(b, [(R, 0.310), (R, 0.326), (0.040, 0.344), (0.028, 0.400), (0.019, 0.432), (0.012, 0.440), (0, 0.441)], (0, 0, 0), (0, 0, 1), [pl, pl, my, pl, my, my], 14)
    for k, c in enumerate((C.teal, C.tomato, C.mint, C.coral, C.pink)):
        a = math.radians(-90 + 72 * k + 36); o = V(math.cos(a), math.sin(a), 0); w = (o * 0.17 + V(0, 0, 1)).normalized()
        turned(b, [(0, 0.0), (0.0165, 0.001), (0.0165, 0.052), (0.0195, 0.054), (0.0195, 0.060), (0.0085, 0.086), (0, 0.096)], o * 0.056 + V(0, 0, 0.318), w, [cr, c, cr, cr, shade(c, -0.1), shade(c, -0.1)], 9)
    turned(b, [(R + 0.022, 0.325), (R + 0.030, 0.328), (R + 0.030, 0.338), (R + 0.022, 0.341)], (0, 0, 0), (0, 0, 1), my, 16)
    star = [(math.sin(math.pi * k / 5) * (0.036 if k % 2 == 0 else 0.0165), math.cos(math.pi * k / 5) * (0.036 if k % 2 == 0 else 0.0165)) for k in range(10)][::-1]
    turned(b, [(0.0055, 0), (0.0045, 0.030)], (0, 0, 0.436), (0, 0, 1), my, 6); b.prism(star, 0.018, (0.002, 0, 0.477), my, (0, 6, 0), 0.004)
    P = V(math.cos(math.radians(200)) * R, math.sin(math.radians(200)) * R, 0.295); f.tube([P + V(0.006, 0.002, 0), P + V(-0.018, -0.006, 0.000), P + V(-0.040, -0.016, 0.016), P + V(-0.052, -0.020, 0.046), P + V(-0.044, -0.026, 0.074), P + V(-0.054, -0.030, 0.096)], 0.0055, C.twine_light, 7, mat=ROPE, smooth_steps=3)
    fuse_tip(f, P + V(-0.0545, -0.030, 0.097), (-0.4, -0.15, 1), C.twine_light); return P


def reverend(b, f):
    """Black robe, gold buttons, a white collar, and an expression. The rope belt is the fuse."""
    bk, gd, wh = mix(C.black, C.navy, 0.25), C.brass, C.white; S = 18
    turned(b, [(0, 0.010), (0.038, 0.010), (0.050, 0.004), (0.044, 0.044)], (0, 0, 0), (0, 0, 1), [C.black, C.black, gd], 14, METAL)
    turned(b, [(0.040, 0.040), (0.070, 0.040), (0.0755, 0.044), (0.0755, 0.056), (0.070, 0.060), (0.0800, 0.110), (0.0885, 0.170), (0.0880, 0.215), (0.0820, 0.275), (0.0740, 0.318), (0.0700, 0.330)], (0, 0, 0), (0, 0, 1), [gd] * 4 + [bk] * 6, S)
    for k in range(4):
        fin(b, [(0.060, 0.060), (0.118, 0.000), (0.152, 0.000), (0.156, 0.026), (0.142, 0.090), (0.112, 0.142), (0.075, 0.176)], 45 + 90 * k, 0.015, bk, 0.004); fin(b, [(0.116, 0.004), (0.152, 0.004), (0.1585, 0.026), (0.1445, 0.091), (0.1145, 0.143), (0.104, 0.136), (0.130, 0.084), (0.140, 0.030), (0.134, 0.018), (0.116, 0.018)], 45 + 90 * k, 0.019, gd, 0.0)
    # collar with the dark gap at the throat
    turned(b, [(0.066, 0.322), (0.0765, 0.322), (0.0785, 0.326), (0.0770, 0.356), (0.0745, 0.360), (0.066, 0.360)], (0, 0, 0), (0, 0, 1), wh, S); q = Buf(); g = [V(0.0800 * math.sin(a), -0.0800 * math.cos(a), 0) for a in (-0.27, -0.13, 0.0, 0.13, 0.27)]
    loft(q, [[v * k + V(0, 0, z) for v in g] for z, k in ((0.3205, 0.97), (0.3215, 1.0), (0.3600, 0.985), (0.3620, 0.95))], bk, (False, False), closed=False); stamp(b, q, Matrix.Identity(4))
    turned(b, [(0.068, 0.356), (0.0760, 0.366), (0.0790, 0.400), (0.0760, 0.440), (0.0660, 0.482), (0.0480, 0.524), (0.0375, 0.540), (0.0400, 0.541), (0.0400, 0.549), (0.0345, 0.551), (0.0220, 0.574), (0.0070, 0.588), (0, 0.589)], (0, 0, 0), (0, 0, 1), [bk] * 6 + [gd] * 6, S)
    rad = lambda z: np.interp(z, (0.366, 0.400, 0.440, 0.482, 0.524), (0.0760, 0.0790, 0.0760, 0.0660, 0.0480))
    def decal(pts, color, o=0.0035, fan=None):   # flat shapes that hug the head, slightly raised
        n = len(pts); cx = sum(p_[0] for p_ in pts) / n; cz = sum(p_[1] for p_ in pts) / n; q = Buf()
        g = lambda x, z, k: V(math.sin(x / rad(z)) * (rad(z) + k), -math.cos(x / rad(z)) * (rad(z) + k), z)
        vs = [g(x, z, o) for x, z in pts] + [g(x, z, -0.002) for x, z in pts] + [g(cx, cz, o)]; fs = [(k, (k + 1) % n, 2 * n) for k in range(n)] + [(k, n + k, n + (k + 1) % n, (k + 1) % n) for k in range(n)]; q.mesh(vs, fs, color); stamp(b, q, Matrix.Identity(4), ghost=True)
    for s in (-1, 1):                            # eyes that have heard it all, the left one a little higher
        h = 0.003 if s < 0 else 0.0; e = [(0.010, 0.432), (0.018, 0.426), (0.034, 0.430), (0.045, 0.446), (0.046, 0.458), (0.034, 0.450), (0.016, 0.440)]; e = [(x * s, z + h) for x, z in e]; e = e if s > 0 else e[::-1]; decal(e, wh)
        u = [(0.021, 0.430), (0.029, 0.431), (0.031, 0.440), (0.028, 0.4475), (0.021, 0.443)]; u = [(x * s, z + h) for x, z in u]; decal(u if s > 0 else u[::-1], C.tomato, 0.0052)
        br_ = [(0.005, 0.442), (0.018, 0.446), (0.036, 0.456), (0.051, 0.470), (0.048, 0.477), (0.032, 0.466), (0.006, 0.452)]; br_ = [(x * s, z + h) for x, z in br_]; decal(br_ if s > 0 else br_[::-1], gd, 0.0070)
    for k in range(7):                           # teeth, painted one by one with a shaky hand
        x = -0.039 + 0.013 * k; up = 0.0105 * (abs(k - 3) / 3) ** 1.7; w = 0.0054; j = 0.0016 * math.sin(k * 5.1); decal([(x - w, 0.385 + up + j), (x + w, 0.384 + up * 1.05 - j), (x + w * 0.9, 0.400 + up * 0.9 + j), (x - w * 0.9, 0.401 + up * 0.9)], wh, 0.0030)
    for k in range(4): bz = 0.305 - 0.032 * k; br2 = np.interp(bz, (0.17, 0.215, 0.275, 0.318), (0.0885, 0.0880, 0.0820, 0.0740)); turned(b, [(0.0085, -0.002), (0.0085, 0.003), (0.005, 0.006), (0, 0.006)], (0, -br2, bz), (0, -1, 0.12), gd, 8, METAL)
    # a little halo, cut from tin, painted by hand, held up with wire
    H = V(0.004, 0.004, 0.640); T = Matrix.Translation(H) @ rx(13) @ ry(-9); q = Buf(); n = 18; w = lambda k: 0.0015 * math.sin(k * 2.7)
    loft(q, [[V((r + w(k + j)) * math.cos(2 * math.pi * k / n), (r + w(k + j)) * math.sin(2 * math.pi * k / n), z) for k in range(n)] for j, (r, z) in enumerate(((0.046, -0.004), (0.062, -0.004), (0.065, 0.0), (0.062, 0.004), (0.046, 0.004), (0.043, 0.0), (0.046, -0.004)))], [C.mustard] * 3 + [C.bulb] * 3, (False, False)); stamp(b, q, T)
    for a in (70, 110): e = T @ V(0.050 * math.cos(math.radians(a)), 0.050 * math.sin(math.radians(a)), 0); b.tube([(0.010 * (1 if a < 90 else -1), 0.030, 0.545), (0.016 * (1 if a < 90 else -1), 0.052, 0.590), tuple(e)], 0.0024, C.iron, 4, mat=METAL, smooth_steps=2)
    # rope belt, its tail is the fuse
    zb = 0.196; ring = [(0.0935 * math.cos(2 * math.pi * k / 20), 0.0935 * math.sin(2 * math.pi * k / 20), zb + 0.003 * math.sin(k)) for k in range(20)]
    b.tube(ring, 0.0085, C.twine_light, 6, True, ROPE); P = V(-0.052, -0.083, zb - 0.002); b.ball(0.0150, tuple(P), C.twine_light, 8, 6, mat=ROPE); b.tube([tuple(P), tuple(P + V(0.010, -0.012, -0.030)), tuple(P + V(0.008, -0.012, -0.056))], [0.0070, 0.0065, 0.0085], C.twine_light, 6, mat=ROPE, smooth_steps=2)
    f.tube([P, P + V(-0.014, -0.016, -0.016), P + V(-0.040, -0.028, -0.030), P + V(-0.066, -0.026, -0.016), P + V(-0.080, -0.024, 0.016), P + V(-0.074, -0.026, 0.044)], 0.0070, C.twine_light, 7, mat=ROPE, smooth_steps=3); fuse_tip(f, P + V(-0.0735, -0.026, 0.045), (0.15, -0.1, 1), C.twine_light); return P


ROCKETS = {"rocket_1": (cherry_bomb, 0.098, 0.035, 22, -20), "rocket_2": (grand_finale, 0.102, 0.047, 24, -20), "rocket_3": (reverend, 0.215, 0.0885, 20, 0)}       # drawing, grip height, grip radius, lean, turn


def rocket(name):
    draw, g, r, lean, yaw = ROCKETS[name]
    if wanted(name):
        m = Tool(name, ao_dist=0.14); b, f = Buf(), Buf(); P = draw(b, f); two = name == "rocket_3"; at = V(CENTRE, 0.110, 0.030) if two else V(0, 0, 0)
        M = Matrix.Translation(at) @ rz(yaw) @ rx(-lean) @ tr(0, 0, -g); stamp(m.part("body"), b, M); stamp(m.part("fuse", M @ P, "body"), f, M); ax = M.to_3x3() @ V(0, 0, 1)
        if two:
            for s, n in ((1, "hand_r"), (-1, "hand_l")):
                c = at - ax * 0.030; pa = c + M.to_3x3() @ V(0.1 * s, 0, 0); glove(m.part(n, pa), c, ax, M.to_3x3() @ V(s, -0.30, 0), "r" if s > 0 else "l", 0.092, (0.35 * s, -0.80, -0.5), 0.35, [(0.094, -0.066, 0.058), (0.074, -0.082, 0.086), (0.060, -0.090, 0.116), (0.050, -0.092, 0.140)], lite=True, a0=34, end=92)
        else: glove(m.part("hand_r"), (0, 0, 0), ax, (1, 0.1, 0), "r", r + 0.001, (0.25, -0.78, -0.55), 0.4, lite=True, end=196)
        m.save()
    if wanted(name + "_prop"):
        m = Tool(name + "_prop", eye=False, ground=True, ao_dist=0.14); b, f = Buf(), Buf(); P = draw(b, f); stamp(m.part("body"), b, Matrix.Identity(4)); stamp(m.part("fuse", P, "body"), f, Matrix.Identity(4)); m.save(view=(14, 14), zoom=1.0)


def rocket_1(): rocket("rocket_1")
def rocket_2(): rocket("rocket_2")
def rocket_3(): rocket("rocket_3")


# ------------------------------------------------------------------------------------------------ the giant safety pin
def pin(p, M, arm, bend=0.0, length=0.85, wire=0.0135):
    """Needle along local Z from the coil (0) to the point (length), the other arm leans towards +X by `arm` degrees and carries the head."""
    b = Buf(); cx = 0.034; pts, rs = [], []; a = math.radians(arm)
    for t in (1.0, 0.985, 0.955, 0.90, 0.60, 0.32, 0.10): pts.append(V(bend * 4 * t * (1 - t), 0, 0.02 + (length - 0.02) * t)); rs.append(wire * (0.12 if t == 1 else 0.50 if t > 0.98 else 0.86 if t > 0.95 else 1))
    for k in range(17): u = math.radians(180 + (540 + arm * 0) * k / 16); pts.append(V(cx + cx * math.cos(u), -0.030 * k / 16, -0.02 + cx * math.sin(u))); rs.append(wire)
    L = length - 0.130; d = V(math.sin(a), 0, math.cos(a))
    for t in (0.06, 0.16, 0.30, 0.50, 0.70, 0.90): pts.append(V(2 * cx, -0.030 * (1 - t), 0.0) + d * L * t + V(0.022 * math.sin(math.pi * t) * math.cos(a), 0, 0)); rs.append(wire)
    path = Path(pts, (0, 1, 0)); loft(b, [path.ring(path.s[k], rs[k], 8) for k in range(len(pts))], C.chrome, mat=METAL)
    e = V(2 * cx, 0, 0) + d * (L * 0.90); H = frame(e, d, (d.z, 0, -d.x)); h = Buf()             # the head, local X away from the needle
    ob = lambda w, t, z, o=0.0: [V(x + o, y, z) for x, y in squircle(w, t, 12, 0.8)]
    loft(h, [ob(0.016, 0.016, -0.030, 0.0), ob(0.022, 0.0205, -0.026, 0.0), ob(0.022, 0.0205, -0.008, -0.001), ob(0.030, 0.0230, -0.002, -0.006)], C.brass, mat=METAL)
    loft(h, [ob(0.034, 0.0230, -0.004, -0.008), ob(0.049, 0.0285, 0.018, -0.015), ob(0.056, 0.0300, 0.052, -0.020), ob(0.053, 0.0290, 0.086, -0.020), ob(0.041, 0.0240, 0.112, -0.017), ob(0.022, 0.0140, 0.124, -0.012)], C.tomato)
    loft(h, [ob(0.0530, 0.0318, 0.016, -0.015), ob(0.0560, 0.0328, 0.020, -0.0155), ob(0.0575, 0.0332, 0.030, -0.017), ob(0.0560, 0.0318, 0.034, -0.0175)], C.brass, mat=METAL)
    h.box((0.016, 0.022, 0.070), (-0.0700, 0, 0.054), C.ink, (0, 2, 0), 0.004)                     # the slot the needle belongs in
    for s in (-1, 1): stamp(h, Buf().prism([(math.sin(math.pi * k / 5) * (0.021 if k % 2 == 0 else 0.0095), math.cos(math.pi * k / 5) * (0.021 if k % 2 == 0 else 0.0095)) for k in range(10)][::-1], 0.008, (0, 0, 0), C.brass, bevel=0.002, mat=METAL), tr(-0.018, 0.029 * s, 0.070))
    stamp(b, h, H @ Matrix.Scale(1.38, 4)); return stamp(p, b, M)


def pin_1():
    m = Tool("pin_1", ao_dist=0.12); b = m.part("body"); d = V(-0.10, 1, 0.20).normalized(); x = V(-1, 0, 0.22); M = frame((0, 0, 0), d, x) @ tr(-0.036, 0.010, -0.075); pin(b, M, 13)
    glove(m.part("hand_r"), (0, 0, 0), d, (-0.10, 0, -1), "r", (0.0225, 0.054), (0.50, -0.75, -0.45), 0.65, [(0.010, -0.062, 0.052), (-0.010, -0.063, 0.066), (-0.034, -0.038, 0.074), (-0.037, -0.006, 0.076)], cy=0.014, a0=38, end=166); m.save()


def pin_prop():
    m = Tool("pin_prop", eye=False, ground=True, ao_dist=0.14); d = V(0.20, 0, -1).normalized(); M = frame(-d * 0.52, d, (-1, 0, -0.2)); b = m.part("body"); pin(b, M, 60, bend=-0.030); m.save(view=(30, 22), zoom=1.2)


# ------------------------------------------------------------------------------------------------ mothballs
def mothball_1():
    m = Tool("mothball_1", ao_dist=0.10); b = m.part("body"); c = V(-0.004, 0.030, 0.090); net = C.coral; B = Buf(); rnd = random.Random(4); rb = 0.0335
    R = lambda t: np.interp(t, (0, 0.10, 0.30, 0.52, 0.72, 0.86, 0.93, 1.0), (0.018, 0.052, 0.079, 0.080, 0.056, 0.020, 0.0135, 0.034)); Z = lambda t: -0.070 + 0.200 * t
    for n, z, r, o in ((4, -0.036, 0.036, 0.3), (6, 0.000, 0.047, 0.0), (4, 0.040, 0.036, 0.6), (1, 0.066, 0.0, 0)):
        for k in range(n):
            a = 2 * math.pi * (k + o) / n; B.ball(rb * rnd.uniform(0.96, 1.05), (r * math.cos(a), r * math.sin(a), z + rnd.uniform(-1, 1) * 0.004), C.white if k % 3 else mix(C.white, C.sky, 0.12), 8, 5)
    for s in (-1, 1):                            # the net, two sets of slanted strands
        for k in range(9):
            pts = []
            for j in range(9): t = j / 8; a = 2 * math.pi * k / 9 + s * t * 1.9; pts.append((R(t) * math.cos(a), R(t) * math.sin(a), Z(t)))
            B.tube(pts, 0.0026, net, 3, mat=ROPE)
    turned(B, [(0.010, -0.010), (0.0195, -0.006), (0.0195, 0.006), (0.010, 0.010), (0, 0.010)], (0, 0, Z(0.93)), (0.05, 0, 1), C.teal, 9, KNIT)
    for s in (-1, 1): ribbon(B, [(0.006 * s, -0.016, Z(0.93)), (0.030 * s, -0.026, Z(0.93) + 0.016), (0.044 * s, -0.024, Z(0.93) - 0.002), (0.026 * s, -0.022, Z(0.93) - 0.012), (0.006 * s, -0.016, Z(0.93))], 0.0075, 0.0022, C.teal, KNIT, (0, -1, 0), 2, 6)
    # a tag with instructions for moths
    B.tube([(0.004, -0.018, Z(0.93)), (-0.016, -0.050, Z(0.80)), (-0.020, -0.080, Z(0.66))], 0.0018, C.twine, 3, mat=ROPE); tg = Buf(); tg.prism([(-0.034, -0.044), (0.034, -0.044), (0.034, 0.000), (0.020, 0.014), (-0.020, 0.014), (-0.034, 0.000)], 0.003, (0, 0, 0), C.cream, bevel=0.001); lettering(tg, "SHOO", 0.0155, tr(0, -0.0015, -0.030), C.navy, 0.0022, spacing=0.95)
    stamp(B, tg, tr(-0.020, -0.088, Z(0.60)) @ rx(-24) @ ry(8) @ rz(-18)); stamp(b, B, tr(*c) @ rz(-18) @ rx(-6))
    glove(m.part("hand_r"), (0.0, 0.016, 0.0), (1, 0.45, 0.10), (0.10, 0.10, -1), "r", arm=(0.30, -0.80, -0.5), skew=0.1, fingers="open", thumb=[(-0.024, -0.020, 0.084), (-0.050, 0.000, 0.096), (-0.078, 0.014, 0.096)], curl=(34, 40, 30), spread=8, lite=True); m.save()


def mothball_prop():
    m = Tool("mothball_prop", eye=False, ground=True, ao=0.6, ao_dist=0.10); c = V(0, 0, 0.125); b = m.part("ball", c); R = 0.1235; white = C.white; cool = mix(C.white, C.sky, 0.22)
    prof = []
    for k in range(15): e = math.pi * (k / 14 - 0.5); prof.append((R * math.cos(e) if 0 < k < 14 else 0, R * math.sin(e)))
    prof[7:8] = [(R * 0.999, -0.0075), (R * 1.012, -0.0050), (R * 1.012, 0.0050), (R * 0.999, 0.0075)]
    turned(b, prof, c, (0.18, 0.10, 1), [white] * 7 + [cool] * 3 + [white] * 8, 22)
    wing = [[(0.004, 0.010), (0.020, 0.034), (0.052, 0.046), (0.070, 0.036), (0.062, 0.014), (0.034, -0.002), (0.004, -0.002)], [(0.004, -0.004), (0.032, -0.006), (0.050, -0.018), (0.044, -0.040), (0.024, -0.042), (0.006, -0.018)]]
    Q = rx(-10) @ ry(9)
    for flip_ in (0, 180):                       # a moth stamped into both sides, so nobody eats it
        q = Buf(); f = lambda x, z, o: V(math.sin(x / R) * math.cos(z / R), -math.cos(x / R) * math.cos(z / R), math.sin(z / R)) * (R + o)
        def blob(pts, color, o):
            n = len(pts); mx, mz = sum(x for x, z in pts) / n, sum(z for x, z in pts) / n
            vs = [f(x, z, -0.002) for x, z in pts] + [f(x, z, o) for x, z in pts] + [f(mx, mz, o * 1.4)]; fs = [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)] + [(n + k, n + (k + 1) % n, 2 * n) for k in range(n)]
            area = sum(pts[k - 1][0] * pts[k][1] - pts[k][0] * pts[k - 1][1] for k in range(n)); q.mesh(vs, fs if area > 0 else [x[::-1] for x in fs], color)
        for s in (-1, 1):
            for w in wing: blob([(x * s, z + 0.020) for x, z in w], cool, 0.0045)
            blob([(x * s, z + 0.020) for x, z in ((0.040, 0.024), (0.048, 0.030), (0.054, 0.024), (0.048, 0.018))], mix(C.white, C.sky, 0.45), 0.0068)
            blob([(x * s, z + 0.020) for x, z in ((0.001, 0.028), (0.010, 0.046), (0.022, 0.054), (0.023, 0.058), (0.008, 0.050), (-0.001, 0.032))], mix(C.white, C.sky, 0.40), 0.0050)
        blob([(0.0, 0.048), (0.0065, 0.036), (0.0060, 0.004), (0.0, -0.012), (-0.0060, 0.004), (-0.0065, 0.036)], mix(C.white, C.sky, 0.40), 0.0075); stamp(b, q, Matrix.Translation(c) @ rz(flip_) @ Q, True, True)
    m.save(view=(20, 16), zoom=0.9)


# ------------------------------------------------------------------------------------------------ bare gloves and the clipboard
def palms(name, gap, y, z, roll, turn, curl, spread, thumb):
    m = Tool(name)
    for s, n in ((1, "hand_r"), (-1, "hand_l")):
        p = V(CENTRE + gap * s, y, z); Q = rz(turn * s) @ ry(roll * s); d3 = Q.to_3x3()
        glove(m.part(n, p), p, d3 @ V(s, 0, 0), d3 @ V(0, 0.12, -1), "r" if s > 0 else "l", arm=(0.30 * s, -0.85, -0.45), skew=0.05, fingers="open", thumb=thumb, curl=curl, spread=spread)
    m.save()


def empty_hands(): palms("empty_hands", 0.205, 0.030, 0.0, -20, 14, ((14, 20, 16), (17, 24, 18), (20, 28, 22), (24, 32, 26)), 7, "open")
def pearl_hands(): palms("pearl_hands", 0.088, 0.050, 0.012, -34, 24, ((24, 30, 26), (28, 34, 28), (32, 36, 30), (36, 38, 32)), 4, [(-0.026, -0.014, 0.080), (-0.044, 0.010, 0.092), (-0.060, 0.032, 0.094)])


def clipboard_1():
    m = Tool("clipboard_1", ao_dist=0.10); c = V(-0.285, 0.110, 0.020); R = rz(-3) @ rx(-32) @ ry(-4); F = Matrix.Translation(c) @ R; b = m.part("body", c, rot=R); t = Buf(); W, H = 0.250, 0.340
    t.box((W, 0.0085, H), (0, 0.006, 0), C.wood, bevel=0.004, mat=WOOD, cuts=2)
    for i in range(len(t.v)):                    # rounded corners
        v = t.v[i]; kx, kz = W / 2 - 0.022, H / 2 - 0.022
        if abs(v.x) > kx and abs(v.z) > kz: dx, dz = abs(v.x) - kx, abs(v.z) - kz; l = math.hypot(dx, dz); k = min(1, 0.022 / l); v.x = math.copysign(kx + dx * k, v.x); v.z = math.copysign(kz + dz * k, v.z)
    # spring clip with a tomato lever
    t.box((0.112, 0.012, 0.030), (0, -0.0035, 0.152), C.steel, bevel=0.004, mat=METAL); t.prism([(-0.050, 0.0), (0.050, 0.0), (0.030, 0.030), (0.012, 0.042), (-0.012, 0.042), (-0.030, 0.030)], 0.010, (0, -0.008, 0.152), C.tomato, (12, 0, 0), 0.003)
    turned(t, [(0, -0.047), (0.0075, -0.046), (0.0075, 0.046), (0, 0.047)], (0, -0.012, 0.150), (1, 0, 0), C.chrome, 8, METAL); turned(t, [(0.0075, -0.0065), (0.0115, 0), (0.0075, 0.0065)], (0, -0.0155, 0.180), (0, 1, 0), C.ink, 10)
    # pencil on a string
    pa, pw = V(W / 2 + 0.010, -0.004, 0.020), V(0.10, 0.05, -1).normalized()
    turned(t, [(0, 0), (0.0062, 0.001), (0.0066, 0.010), (0.0066, 0.018), (0.0064, 0.020), (0.0064, 0.118), (0.0020, 0.138), (0, 0.142)], pa, pw, [C.pink, C.pink, C.chrome, C.mustard, C.mustard, C.cream, C.ink], 6)
    t.rope([(0.050, -0.006, 0.160), (0.090, -0.008, 0.168), (W / 2 + 0.006, -0.004, 0.130), (W / 2 + 0.022, -0.004, 0.070), tuple(pa + pw * 0.014)], 0.0026, C.twine_light, 5, smooth_steps=3)
    stamp(b, t, F); p = m.part("sheet", F @ V(0, 0.0010, -0.016), "body"); q = Buf(); nx, nz, w, h = 6, 8, 0.214, 0.286
    for j in range(nz + 1):                      # blank, one-sided, with one corner that will not lie down
        for i in range(nx + 1): x, z = w * (i / nx - 0.5), h * (j / nz - 0.5); k = max(0, (x / w + 0.5) - (z / h + 0.5) * 1.15 - 0.62); q.v.append(V(x, -0.0002 - 0.085 * k * k, z + 0.04 * k * k))
    for j in range(nz):
        for i in range(nx):
            a = j * (nx + 1) + i; f_ = [a, a + 1, a + nx + 2, a + nx + 1]; q.f.append(f_); q.fc.append(C.cream); q.fx.append((0.0, PAINT)); q.uv.append([(q.v[k].x, q.v[k].z) for k in f_])
    stamp(p, q, F @ tr(0, 0.0010, -0.016))
    g = F @ V(-W / 2 + 0.028, 0.0105 + 0.022, -0.070); d3 = R.to_3x3(); glove(m.part("hand_l", g), g, d3 @ V(0.28, 0, 1), d3 @ V(0, 1, 0), "l", arm=(-0.40, -0.45, -0.85), skew=0.25, fingers="open", curl=(4, 6, 4), spread=5, thumb=[(-0.016, -0.054, 0.060), (-0.044, -0.054, 0.078), (-0.052, -0.026, 0.094), (-0.050, 0.004, 0.104)])
    m.save()


# ------------------------------------------------------------------------------------------------ everything
ALL = [shears_1, shears_2, shears_3, shears_4, rake_1, rake_2, rake_3, rake_4, basket_1, basket_2, basket_3, basket_4, grinder_1, grinder_2, can_1, can_2,
       rocket_1, rocket_2, rocket_3, pin_1, pin_prop, mothball_1, mothball_prop, empty_hands, pearl_hands, clipboard_1]
if __name__ == "__main__":
    for fn in ALL:
        if wanted(fn.__name__) or any(w.startswith(fn.__name__) for w in sys.argv): fn()
