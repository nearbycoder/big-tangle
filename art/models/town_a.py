"""Town, first half: yarn_barn, gift_shop, slack_shack, cattery, ranch."""
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
rnd = random.Random(212)


# ---- helpers -------------------------------------------------------------------------------------------------
def lerp(a, b, t): return a + (b - a) * t
def clamp(x, a=0.0, b=1.0): return min(max(x, a), b)
def smooth(a, b, x): t = clamp((x - a) / (b - a)); return t * t * (3 - 2 * t)
def const(v): return v if callable(v) else (lambda u: v)
def jitter(c, k=0.07): return shade(c, rnd.uniform(-k, k))


def spread(a, b, n, wonk=0.0):
    """n boards between a and b, not all the same width"""
    out = [lerp(a, b, i / n) for i in range(n + 1)]; w = abs(b - a) / n
    return [o if i in (0, n) else o + rnd.uniform(-wonk, wonk) * w for i, o in enumerate(out)]


def siding(p, O, U, V, us, lo, hi, color, groove=0.035, rows=2, mat=WOOD, jit=0.01, vary=0.07):
    """A wall of boards. U runs across the boards, V along them, U x V points out of the wall. lo and hi may be functions of u.
    A negative groove makes raised seams instead (tin roofs), groove 0 makes cheap flat boards. The outer rows are short, so that
    baked shadows under the trims stay under the trims."""
    O, U, V = Vector(O), Vector(U).normalized(), Vector(V).normalized(); N = U.cross(V); lo, hi = const(lo), const(hi); T = [0, 1] if rows == 1 else [0] + [lerp(0.09, 0.91, i / (rows - 2)) for i in range(rows - 1)] + [1] if rows > 2 else [0, 0.5, 1]
    vs, fs, cs, uv = [], [], [], []
    for i in range(len(us) - 1):
        a, b = us[i], us[i + 1]; g = min(abs(groove), (b - a) * 0.3); d = rnd.uniform(-jit, jit) if groove else 0.0; base = color(i) if callable(color) else color
        c = jitter(base, vary); o = len(vs); off = rnd.uniform(0, 9); cols = ((a, -groove), (a + g, d), (b - g, d), (b, -groove)) if groove else ((a, d), (b, d)); w = len(cols)
        for t in T:
            for u, dd in cols: vs.append(O + U * u + V * lerp(lo(u), hi(u), t) + N * dd)
        for r in range(len(T) - 1):
            for k in range(w - 1):
                f = (o + r * w + k, o + r * w + k + 1, o + r * w + k + 1 + w, o + r * w + k + w); fs.append(f)
                cs.append(c if k == 1 or not groove else shade(c, -0.18)); uv.append([((vs[q] - O).dot(U) + off, (vs[q] - O).dot(V) + off) for q in f])
    return p.mesh(vs, fs, cs, mat=mat, uv=uv)


def sweep(p, P, S, w, t, color, mat=WOOD, ch=(0.02, 0.02), caps=False, uvoff=None, glow=0.0):
    """Flat bar with chamfered corners swept through the points P. S = direction of the width (one, or one per point), w, t = width, thickness."""
    P = [Vector(q) for q in P]; n = len(P); many = isinstance(S, list); L = lambda q, i: q[i] if isinstance(q, (list, tuple)) else q
    vs, fs, cs, uv = [], [], [], []; run = 0; off = rnd.uniform(0, 9) if uvoff is None else uvoff; rings = []
    for i in range(n):
        T = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized(); s = Vector(S[i] if many else S); s = (s - T * s.dot(T)).normalized(); R = T.cross(s)
        if i: run += (P[i] - P[i - 1]).length
        rings.append((P[i], s, R, L(w, i) / 2, L(t, i) / 2, run, ch))
    if caps:
        c = min(ch); P0, s, R, a, b, r, _ = rings[0]; T = (P[1] - P[0]).normalized(); rings[0] = (P0 + T * c, s, R, a, b, r, ch); rings.insert(0, (P0, s, R, a - c, b - c, r, ch))
        P0, s, R, a, b, r, _ = rings[-1]; T = (P[-1] - P[-2]).normalized(); rings[-1] = (P0 - T * c, s, R, a, b, r, ch); rings.append((P0, s, R, a - c, b - c, r, ch))
    for q, s, R, a, b, r, (cx, cy) in rings:
        cx, cy = min(cx, a * 0.8), min(cy, b * 0.8)
        for x, y in ((a, -b + cy), (a, b - cy), (a - cx, b), (-a + cx, b), (-a, b - cy), (-a, -b + cy), (-a + cx, -b), (a - cx, -b)): vs.append(q + s * x + R * y)
    m = len(rings)
    for i in range(m - 1):
        c = color[min(max(i - (1 if caps else 0), 0), len(color) - 1)] if isinstance(color, list) else color; a, b = rings[i][3], rings[i][4]
        us = [-b, b, b + .01, b + 2 * a, b + 2 * a, 3 * b + 2 * a, 3 * b + 2 * a, 3 * b + 4 * a, 3 * b + 4 * a]
        for k in range(8):
            l = (k + 1) % 8; fs.append((i * 8 + k, i * 8 + l, i * 8 + 8 + l, i * 8 + 8 + k)); cs.append(c)
            uv.append([(us[k] + off, rings[i][5] + off), (us[k + 1] + off, rings[i][5] + off), (us[k + 1] + off, rings[i + 1][5] + off), (us[k] + off, rings[i + 1][5] + off)])
    for f, col in ((tuple(range(7, -1, -1)), 0), (tuple((m - 1) * 8 + k for k in range(8)), -1)):
        fs.append(f); cs.append(color[col] if isinstance(color, list) else color); q, s, R = rings[0 if col == 0 else -1][:3]
        uv.append([((vs[v] - q).dot(R) + off, (vs[v] - q).dot(s) + off) for v in f])
    return p.mesh(vs, fs, cs, mat=mat, uv=uv, glow=glow)


def beam(p, a, b, w, t, color, up=Z, ch=0.025, cuts=0, caps=False, mat=WOOD, vary=0.05, inset=0.0):
    """A board from a to b. w = size along `up`, t = the other one. Grain runs along it. inset > 0 adds a ring that far from the
    ends, so that the baked shadow of a joint does not bleed over the whole board."""
    a, b = Vector(a), Vector(b); up = Vector(up)
    if abs((b - a).normalized().dot(up)) > 0.95: up = X if abs((b - a).normalized().x) < 0.9 else Y
    L = (b - a).length; k = min(inset / L, 0.4) if inset else 0; ts = [0] + ([k] if k else []) + [lerp(k, 1 - k, i / (cuts + 1)) for i in range(1, cuts + 1)] + ([1 - k] if k else []) + [1]
    return sweep(p, [a.lerp(b, i) for i in ts], up, w, t, jitter(color, vary), mat, (ch, ch), caps)


def frame(p, x0, x1, z0, z1, y, w, t, color, ch=0.03, sill=0.0, mat=WOOD, bottom=True):
    """Picture frame facing -Y around an opening"""
    for x in (x0 - w / 2, x1 + w / 2): beam(p, (x, y, z0 - w / 2), (x, y, z1 + w / 2), w, t, color, X, ch, mat=mat, inset=w)
    beam(p, (x0 - w * 1.25, y - 0.02, z1 + w / 2), (x1 + w * 1.25, y - 0.02, z1 + w / 2), w * 1.1, t * 1.25, color, Z, ch, caps=True, mat=mat)
    if bottom: beam(p, (x0 - w * (1.25 + sill), y - 0.03 - sill * 0.1, z0 - w / 2), (x1 + w * (1.25 + sill), y - 0.03 - sill * 0.1, z0 - w / 2), w, t * (1.4 + sill), color, Z, ch, caps=True, mat=mat)


def letters(p, s, cap, at, color, side, depth=0.1, drop=(0, 0), rot=(0, 0, 0), bend=0.0, font="Bungee-Regular.ttf", res=1, width=None, mat=PAINT, glow=0.0, align="CENTER", spacing=1.0):
    """Sign lettering facing -Y with true capital height `cap`. at = middle of the baseline of the FRONT face. side = colour of the edges,
    drop = (x, z) offset of the back edge, which gives painted block-shadow letters. width squeezes the line if it gets longer than that."""
    cu = bpy.data.curves.new("t", "FONT"); cu.body = s; cu.font = bpy.data.fonts.load(os.path.join(FONTS, font), check_existing=True); cu.size = 1; cu.resolution_u = res; cu.align_x = align; cu.space_character = spacing
    ob = bpy.data.objects.new("t", cu); bpy.context.collection.objects.link(ob); me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4); bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); bm.verts.index_update()
    k = cap / (0.281 if font.startswith("Bungee") else 0.46); xs = [v.co.x for v in bm.verts]; kx = k * min(1, width / ((max(xs) - min(xs)) * k)) if width else k
    def pt(x, z):
        if not bend: return x, z
        a = x / bend; return math.sin(a) * (bend + z), math.cos(a) * (bend + z) - bend
    front = [pt(v.co.x * kx, v.co.y * k) for v in bm.verts]; n = len(front); vs = [(x, 0, z) for x, z in front] + [(x + drop[0], depth, z + drop[1]) for x, z in front]; fs, cs = [], []
    up = sum(f.normal.z * f.calc_area() for f in bm.faces) > 0                          # one winding for all: thin slivers have no usable normal
    for f in bm.faces:
        l = [v.index for v in f.verts]; l = l if up else l[::-1]; fs.append(tuple(l)); cs.append(color)
    bm.edges.ensure_lookup_table(); bm.verts.ensure_lookup_table()
    for e in bm.edges:
        if len(e.link_faces) != 1: continue
        f = e.link_faces[0]; l = [v.index for v in f.verts]; l = l if up else l[::-1]; a, b = e.verts[0].index, e.verts[1].index
        if l[(l.index(a) + 1) % len(l)] != b: a, b = b, a
        fs.append((b, a, a + n, b + n)); cs.append(side)
    bm.free(); return p.mesh(vs, fs, cs, at, rot, mat=mat, glow=glow)


def lamps(p, pts, r=0.07, rot=(90, 0, 0), color=C.bulb, glow=1.0, seg=8):
    """Marquee bulbs: cheap half domes that face -Y"""
    for q in pts: p.lathe([(r, 0), (r * 0.86, r * 0.62), (0, r * 1.05)], q, color, rot, seg, NEON, glow)


def gear(p, r, n, depth, at, color, rim, hub, phase=0.0, spokes=5, tooth=0.15):
    """Chunky gear around the Y axis, face towards -Y. r = pitch radius, phase in degrees (0 = a tooth at +X)."""
    pr = []; step = 360 / n; a, b = r - tooth * 0.55, r + tooth * 0.5
    for i in range(n):
        for da, rr in ((-0.30, a), (-0.17, b), (0.17, b), (0.30, a)): q = math.radians(phase + (i + da) * step); pr.append((math.cos(q), math.sin(q), rr))
    m = len(pr); vs = []; ce = 0.035; d = depth / 2
    rings = [(lambda q: q, d), (lambda q: q, -d + ce), (lambda q: q - ce, -d), (lambda q: a * 0.80, -d), (lambda q: a * 0.76, -d + depth * 0.4)]
    for f, y in rings: vs += [(x * f(rr), y, z * f(rr)) for x, z, rr in pr]
    fs, cs = [], []
    for j in range(len(rings) - 1):
        for i in range(m): k = (i + 1) % m; fs.append((j * m + i, j * m + k, j * m + m + k, j * m + m + i)); cs.append(color if j < 2 else rim if j == 2 else shade(rim, -0.2))
    fs.append(tuple(range((len(rings) - 1) * m, len(rings) * m))); cs.append(shade(color, -0.35)); 
    p.mesh(vs, fs, cs, at, mat=METAL)
    for i in range(spokes):
        q = math.radians(phase + 360 * i / spokes + 90); c, s = math.cos(q), math.sin(q); yy = at[1] - d + depth * 0.22
        beam(p, (at[0] + c * a * 0.15, yy, at[2] + s * a * 0.15), (at[0] + c * a * 0.79, yy, at[2] + s * a * 0.79), a * 0.2, depth * 0.45, rim, Vector((-s, 0, c)), 0.02, mat=METAL, vary=0)
    p.cyl(a * 0.30, depth * 0.75, (at[0], at[1] - d + depth * 0.5, at[2]), hub, (90, 0, 0), a * 0.24, 8, 0, METAL)
    p.ball(a * 0.13, (at[0], at[1] - d - depth * 0.24, at[2]), C.brass, 8, 4, (1, 0.7, 1), mat=METAL)


def yarn(p, r, at, color, loops=((20, 30, 3), (100, 10, 3), (60, 80, 3)), seg=12, thick=0.1, steps=14, light=0.10):
    """Ball of yarn: a sphere with a few windings on it. loops = [(turn, tilt, how many strands)]"""
    at = Vector(at); p.ball(r, at, color, seg, max(5, seg * 2 // 3), mat=WOOL)
    for j, (a, b, n) in enumerate(loops):
        M = _rotm(b, 0, a); c = shade(color, light if j % 2 == 0 else -light)
        for i in range(n):
            d = (i - (n - 1) / 2) * r * thick * 2.5; rr = math.sqrt(r * r - d * d) * 1.0
            p.tube([at + M @ Vector((math.cos(2 * math.pi * k / steps) * rr, math.sin(2 * math.pi * k / steps) * rr, d)) for k in range(steps)], r * thick, c, 4, True, WOOL)


def _rotm(x, y, z): return Euler((math.radians(x), math.radians(y), math.radians(z)), "XYZ").to_matrix()


def flip(p, start):
    """Turns the faces inside out that were added since `start` (= p.mark()). Needed after a mapping that mirrors."""
    for i in range(start, len(p.f)): p.f[i] = p.f[i][::-1]; p.uv[i] = p.uv[i][::-1]


def warp(p, fn, start=0, end=None):
    """Moves the points that were added since `start` (an index into p.v)"""
    for i in range(start, len(p.v) if end is None else end): p.v[i] = Vector(fn(p.v[i]))


def weather(p, h=1.3, k=0.30, tint=C.mesa_dark, spots=0.05, skip=(NEON,)):
    """Hand painted feel: warmer and darker near the ground, soft blotches everywhere"""
    def fn(w, n, c):
        t = k * (1 - smooth(0, h, w.z)) ** 1.5; b = noise.noise(w * 0.9) * spots
        return shade(mix(c, mix(c, tint, 0.65), t), b)
    return p.paint(fn)


def arc(cx, cz, r, a0, a1, n): return [(cx + r * math.cos(math.radians(lerp(a0, a1, i / n))), cz + r * math.sin(math.radians(lerp(a0, a1, i / n)))) for i in range(n + 1)]


# ---- yarn_barn -----------------------------------------------------------------------------------------------
def yarn_barn():
    m = Model("yarn_barn", ao=0.68, ao_dist=1.8); b = m.part("body")
    red, trim, dark = C.tomato, C.cream, C.wood
    F, B, W = -3.3, 3.4, 4.6                                                         # front wall, back wall, half width
    prof = [(5.15, 3.62), (4.62, 4.15), (3.3, 6.35), (0, 7.8)]                        # roof line, outside in
    def roof(x, d=0.0):
        x = abs(x)
        for (x1, z1), (x0, z0) in zip(prof, prof[1:]):
            if x >= x0: return z0 + (z1 - z0) * (x - x0) / (x1 - x0) - d
        return prof[-1][1] - d
    reds = lambda i: [red, red, shade(red, -0.10), mix(red, C.coral, 0.25)][(i * 7) % 4]

    # floor and inside walls
    shell = len(b.v)
    siding(b, (-W, B, 0.07), -Y, X, spread(0, B - F - 0.05, 9, 0.12), 0, 2 * W, lambda i: C.wood_light, 0, 4, vary=0.12, jit=0.006)
    wood = mix(C.wood_light, C.coral, 0.3)
    siding(b, (-W + 0.12, B - 0.12, 0), X, Z, [0] + spread(W - 3.42, W - 0.12, 6, 0.1) + spread(W - 0.12, W + 3.18, 6, 0.1)[1:] + [2 * W - 0.24], 0, lambda u: roof(W - 0.12 - u, 0.04), wood, 0, 4)
    siding(b, (-W + 0.12, F + 0.1, 0), Y, Z, spread(0, B - F - 0.2, 9, 0.1), 0, 4.2, wood, 0, 4); siding(b, (W - 0.12, B - 0.1, 0), -Y, Z, spread(0, B - F - 0.2, 9, 0.1), 0, 4.2, wood, 0, 4)

    # outside walls
    siding(b, (0, F, 0), X, Z, [-W, -4.15, -3.72], 0.0, lambda u: roof(u, 0.12), reds, 0.035, 3); siding(b, (0, F, 0), X, Z, [3.72, 4.12, W], 0.0, lambda u: roof(u, 0.12), reds, 0.035, 3)
    us = [-3.72] + spread(-3.3, 0, 8, 0.10) + spread(0, 3.3, 8, 0.10)[1:] + [3.72]
    siding(b, (0, F, 0), X, Z, us, 3.75, lambda u: roof(u, 0.12), reds, 0.035, 3)
    siding(b, (W, B, 0), -X, Z, [0] + spread(W - 3.3, W, 6, 0.1) + spread(W, W + 3.3, 6, 0.1)[1:] + [2 * W], 0.0, lambda u: roof(W - u, 0.12), reds, 0.035, 3)
    for s in (1, -1): siding(b, (s * W, F if s > 0 else B, 0), Y * s, Z, spread(0, B - F, 11, 0.12), 0.0, 4.15, reds, 0.035, 3)
    for s in (1, -1):
        beam(b, (s * (W - 0.05), F - 0.04, 0), (s * (W - 0.05), F - 0.04, 4.0), 0.34, 0.2, trim, X, 0.04, 1)                      # corner boards
        beam(b, (s * (W - 0.05), B + 0.02, 0), (s * (W - 0.05), B + 0.02, 4.0), 0.34, 0.2, trim, X, 0.04, 1); beam(b, (s * (W + 0.03), F + 0.12, 0), (s * (W + 0.03), F + 0.12, 3.9), 0.34, 0.12, trim, Y, 0.03, 1)
        beam(b, (s * (W + 0.04), F, 0.22), (s * (W + 0.04), B, 0.22), 0.4, 0.14, C.concrete, Z, 0.04, 2, mat=PAINT)
        # side window with a cross and a flower box full of yarn
        x = s * (W + 0.06); b.box((0.08, 1.25, 1.1), (s * (W + 0.01), 0.2, 2.2), C.navy, bevel=0, mat=GLASS)
        for y in (-0.47, 0.2, 0.87): beam(b, (x, y, 1.6), (x, y, 2.8), 0.17 if y != 0.2 else 0.09, 0.12, trim, Y, 0.02, inset=0.16 if y != 0.2 else 0)
        for z, w in ((1.6, 0.2), (2.2, 0.09), (2.8, 0.2)): beam(b, (x + s * 0.02, -0.62, z), (x + s * 0.02, 1.02, z), w, 0.14, trim, Z, 0.02)

    beam(b, (-3.6, F + 0.02, 0.02), (3.6, F + 0.02, 0.02), 0.13, 0.16, C.wood_dark, Z, 0.02, 2)
    # opening: heavy cream posts, lintel and knee braces
    for s in (1, -1):
        beam(b, (s * 3.70, F - 0.02, 0), (s * 3.66, F - 0.02, 3.85), 0.36, 0.42, trim, X, 0.05, 2)
        beam(b, (s * 3.56, F - 0.06, 2.95), (s * 2.86, F - 0.06, 3.68), 0.26, 0.26, trim, Z, 0.04)
        b.cyl(0.30, 0.22, (s * 3.70, F - 0.02, 0), C.concrete, seg=8, bevel=0.05)
    beam(b, (-3.98, F - 0.05, 3.83), (3.98, F - 0.05, 3.83), 0.36, 0.46, trim, Z, 0.05, 5, caps=True)

    # roof: standing seam tin in weathered teal with a few patched sheets
    tin = [C.teal_dark, mix(C.teal_dark, C.teal, 0.45), mix(C.teal_dark, C.teal, 0.2)]; y0, y1 = F - 0.55, B + 0.45
    for s in (1, -1):
        for q in range(3):
            (xa, za), (xb, zb) = prof[q], prof[q + 1]; V = Vector((s * (xb - xa), 0, zb - za)); L = V.length; k0 = -0.02 if q == 0 else 0
            col = lambda i, q=q, s=s: {(1, 1, 3): C.mustard, (1, 2, 8): C.rust, (-1, 2, 2): mix(C.rust, C.coral, 0.4), (-1, 1, 7): mix(C.teal, C.mint, 0.5), (-1, 1, 1): C.rust}.get((s, q, i), tin[(i * 5 + q) % 3])
            if s > 0: siding(b, (s * xa, y0, za), Y, V, spread(0, y1 - y0, 11, 0), k0, L, col, -0.05, 1, METAL, 0.004, 0.06)
            else: siding(b, (s * xa, y1, za), -Y, V, spread(0, y1 - y0, 11, 0), k0, L, col, -0.05, 1, METAL, 0.004, 0.06)
            # underside and barge boards
            D = Vector((0, 0, -0.13)); A0, A1 = Vector((s * xa, y0, za)) + D, Vector((s * xb, y0, zb)) + D; A2, A3 = Vector((s * xb, y1, zb)) + D, Vector((s * xa, y1, za)) + D
            for j in range(3):
                t0, t1 = j / 3, (j + 1) / 3; f = [A0.lerp(A3, t0), A1.lerp(A2, t0), A1.lerp(A2, t1), A0.lerp(A3, t1)]
                b.mesh(f, [(0, 1, 2, 3) if s > 0 else (3, 2, 1, 0)], shade(dark, -0.25), mat=WOOD)
        beam(b, (s * 5.16, y0, 3.56), (s * 5.16, y1, 3.56), 0.2, 0.14, trim, Z, 0.03, 2)
    half = list(prof[:3]); line = [(x, z - 0.08) for x, z in half] + [(0, 7.72)] + [(-x, z - 0.08) for x, z in half[::-1]]
    for y in (y0 - 0.05, y1 + 0.05):
        S = [Vector((line[max(i - 1, 0)][1] - line[min(i + 1, 6)][1], 0, line[min(i + 1, 6)][0] - line[max(i - 1, 0)][0])) for i in range(7)]
        sweep(b, [(x, y, z) for x, z in line], S, 0.38, 0.17, trim, ch=(0.04, 0.04), caps=True)
    b.tube([(0, y, 7.84) for y in (y0 - 0.1, -1, 1, y1 + 0.1)], 0.15, mix(C.teal_dark, C.teal, 0.5), 8, mat=METAL)

    # hay loft window, shutters and the hoist
    zl0, zl1 = 5.82, 6.82; b.box((1.3, 0.2, 1.1), (0, F + 0.03, 6.3), C.ink, bevel=0)
    b.box((1.05, 0.5, 0.52), (-0.05, F - 0.12, 6.08), C.mustard, (0, -4, 0), 0.09, mat=ROPE, wobble=0.05); b.box((0.6, 0.4, 0.4), (0.16, F - 0.02, 6.5), C.twine_light, (0, 12, 8), 0.06, mat=ROPE, wobble=0.05)
    for x in (-0.36, 0.2): b.box((0.07, 0.56, 0.58), (x, F - 0.12, 6.08), C.plum, (0, -4, 0), 0.02, mat=ROPE)
    for i in range(8): x = -0.5 + i * 0.14; a = Vector((x, F - 0.34, 5.84 + rnd.uniform(0, 0.4))); b.tube([a, a + Vector((rnd.uniform(-0.12, 0.12), -0.16, rnd.uniform(-0.05, 0.16)))], 0.016, C.twine_light, 3, mat=ROPE)
    frame(b, -0.6, 0.6, zl0, zl1, F - 0.08, 0.16, 0.18, trim, 0.03, 0.6)
    for s in (1, -1):
        x0, x1 = 0.80, 1.36; a, c = Vector((s * x0, F - 0.10, 0)), Vector((s * x1, F - 0.30, 0)); zt = 6.72 if s < 0 else 6.62
        for j in range(2): q, w = a.lerp(c, j / 2 + 0.02), a.lerp(c, j / 2 + 0.48); mid = (q + w) / 2; beam(b, mid + Z * 5.86, mid + Z * zt, (w - q).length, 0.08, C.teal, w - q, 0.02)
        for z in (6.0, zt - 0.14): beam(b, a + Z * z - Y * 0.06, c + Z * z - Y * 0.06, 0.12, 0.06, trim, Z, 0.015)
    beam(b, (0, F + 0.3, 7.22), (0, F - 1.15, 7.24), 0.24, 0.22, C.wood_dark, Z, 0.035, caps=True); beam(b, (0, F - 0.05, 6.98), (0, F - 0.6, 7.16), 0.12, 0.14, C.wood_dark, Z, 0.02)
    b.cyl(0.15, 0.12, (-0.06, F - 0.98, 6.98), C.brass, (0, 90, 0), seg=12, bevel=0.03, mat=METAL); b.rope([(0, F - 1.12, 6.98), (0.0, F - 1.13, 6.6), (0.02, F - 1.1, 6.95)], 0.035, C.twine, 5, smooth_steps=0)
    yarn(b, 0.22, (0.02, F - 1.1, 6.72), C.pink, ((30, 60, 2), (120, 20, 1)), 9, 0.13, 9)

    # the big sign
    R = 15.0; base = 4.28; y = F - 0.22
    def band(x, h0, h1, n=8):                                                         # outline of an arched board
        top = [(x * (1 - 2 * i / n), 0) for i in range(n + 1)]; f = lambda u: math.sqrt(R * R - u * u) - R + base
        return [(-u, f(u) + h0) for u, _ in top] + [(u, f(u) + h1) for u, _ in top]
    b.prism(band(3.72, -0.16, 1.24), 0.2, (0, y + 0.02, 0), C.mustard, bevel=0.05); b.prism(band(3.50, 0.05, 1.03), 0.1, (0, y - 0.12, 0), C.plum, bevel=0)
    letters(b, "YARN BARN", 0.74, (-0.03, y - 0.30, base + 0.19), C.cream, C.tomato, 0.17, (0.07, -0.07), bend=R, res=2)
    fz = lambda u: math.sqrt(R * R - u * u) - R + base
    pts = [(-3.61 + i * 7.22 / 13, h) for i in range(14) for h in (-0.055, 1.135)] + [(s * 3.61, h) for s in (1, -1) for h in (0.34, 0.74)]
    lamps(b, [(u, y - 0.08, fz(u) + h) for u, h in pts], 0.08, seg=6)
    # a ball of yarn with two needles sits on the left end
    q = Vector((-3.78, F - 0.78, 5.62)); yarn(b, 0.62, q, C.teal, ((15, 35, 3), (95, 62, 2), (50, 100, 2)), 12, 0.09, 12, 0.16)
    for a, c, k in ((-42, C.mustard, 1), (14, C.coral, -1)):
        d = Vector((math.sin(math.radians(a)), 0.12 * k, math.cos(math.radians(a)))); A, E = q - d * 0.95, q + d * 1.0; b.tube([A, q, E - d * 0.02], [0.015, 0.045, 0.05], c, 6); b.ball(0.12, E, c, 8, 5)
    pts = [(-4.05, 5.3), (-4.08, 4.4), (-3.75, 3.86), (-3.0, 3.74), (-2.0, 3.9), (-1.0, 3.74), (0.1, 3.9), (1.2, 3.74), (2.2, 3.9), (3.0, 3.75), (3.6, 3.82), (3.78, 3.4), (3.66, 2.75)]
    b.tube([(x, F - 0.36 - (0.3 if i == 0 else 0), z) for i, (x, z) in enumerate(pts)], 0.055, shade(C.teal, 0.12), 4, mat=WOOL, smooth_steps=3)

    # moth weather vane
    b.tube([(0, 2.2, 7.8), (0, 2.2, 8.75)], 0.035, C.iron, 6, mat=METAL); wing = [(0, -0.05), (0.18, -0.22), (0.34, -0.16), (0.30, 0.0), (0.52, 0.10), (0.56, 0.34), (0.30, 0.30), (0.06, 0.14)]
    b.prism(wing + [(-x, z) for x, z in wing[:0:-1]], 0.05, (0, 2.2, 8.75), C.brass, bevel=0, mat=METAL); b.ball(0.07, (0, 2.2, 8.8), C.brass, 6, 6, (0.9, 0.9, 2.6), mat=METAL)
    for s in (1, -1): b.tube([(s * 0.03, 2.2, 8.95), (s * 0.12, 2.2, 9.08), (s * 0.26, 2.2, 9.1)], [0.02, 0.03, 0.01], C.brass, 4, mat=METAL)

    # lanterns beside the door
    for s in (1, -1):
        x = s * 4.14; beam(b, (x, F, 3.1), (x, F - 0.42, 3.16), 0.07, 0.07, C.iron, Z, 0.01, mat=METAL); b.lathe([(0, 0.12), (0.28, 0), (0.30, 0), (0.12, 0.16), (0.05, 0.24)], (x, F - 0.42, 2.9), [C.cream, C.teal, C.teal, C.teal], seg=10, mat=METAL); b.ball(0.11, (x, F - 0.42, 2.87), C.bulb, 8, 4, mat=NEON, glow=1)
    warp(b, lambda q: (q.x + 0.022 * q.z + 0.05 * math.sin(q.z * 0.8 + q.y * 0.5), q.y, q.z - 0.20 * smooth(4.5, 7.8, q.z) * max(0, 1 - ((q.y - 0.1) / 3.9) ** 2) - 0.04 * smooth(2, 4, q.z) * math.sin(q.x * 0.7 + 0.6)), shell)
    inside_barn(m, b, F, B, W); weather(b, 1.6, 0.35)
    m.save(view=(22, 9), zoom=1.4)


def inside_barn(m, b, F, B, W):
    # ties under the roof with hanging bulbs
    for y in (-1.6, 0.6, 2.6): beam(b, (-W + 0.1, y, 4.12), (W - 0.1, y, 4.12), 0.24, 0.2, C.wood_dark, Z, 0.03)
    for x, y, z in ((-3.1, -1.6, 3.3), (-1.3, -1.6, 3.5), (3.3, -1.75, 3.62)):
        b.tube([(x, y, 4.05), (x, y, z + 0.12)], 0.015, C.ink, 4); b.lathe([(0.0, 0.10), (0.25, 0.0), (0.27, 0), (0.09, 0.14), (0.04, 0.2)], (x, y, z), [C.cream, C.mustard, C.mustard, C.mustard], seg=10, mat=METAL); b.ball(0.10, (x, y, z - 0.02), C.bulb, 8, 4, mat=NEON, glow=1)

    # ---- hopper: a fat wooden bin on four splayed legs, rim at 1.1 m
    h = m.part("hopper", (2.2, -3.0, 0)); cx, cy = 2.2, -3.0
    def square(z0, r0, z1, r1, col, inner=False):
        for k in range(4):
            a = math.radians(90 * k); U = Vector((math.cos(a), math.sin(a), 0)); O = Vector((math.sin(a), -math.cos(a), 0)); vs = []; n = 4
            for j in range(n):
                t0, t1 = -1 + 2 * j / n, -1 + 2 * (j + 1) / n; c = jitter(col, 0.06)
                for s0, s1 in ((0, 0.2), (0.2, 0.8), (0.8, 1)):
                    g = [(lerp(z0, z1, v), lerp(r0, r1, v), u) for v, u in ((s0, t0), (s0, t1), (s1, t1), (s1, t0))]; f = [Vector((cx, cy, zz)) + O * rr + U * rr * u for zz, rr, u in g]; q = [(u + k, zz) for zz, rr, u in g]
                    h.mesh(f, [(0, 1, 2, 3) if not inner else (3, 2, 1, 0)], c, mat=WOOD, uv=[q[:: 1 if not inner else -1]])
    square(0.64, 0.80, 1.06, 0.84, C.mustard); square(0.28, 0.34, 0.64, 0.80, shade(C.mustard, -0.12)); square(0.62, 0.70, 1.06, 0.76, C.wood_light, True); square(0.34, 0.26, 0.62, 0.70, C.wood, True)
    h.box((0.56, 0.56, 0.02), (cx, cy, 0.35), C.ink, bevel=0)
    for k in range(4):
        a = math.radians(90 * k); U = Vector((math.cos(a), math.sin(a), 0)); O = Vector((math.sin(a), -math.cos(a), 0)); q = Vector((cx, cy, 0))
        e = 0.92 if k % 2 == 0 else 0.74; beam(h, q + O * 0.825 - U * e + Z * 1.03, q + O * 0.825 + U * e + Z * 1.03, 0.14, 0.18, C.coral, Z, 0.035, caps=k % 2 == 0, inset=0.16)
        beam(h, q + O * 0.81 - U * 0.84 + Z * 0.64, q + O * 0.81 + U * 0.84 + Z * 0.64, 0.10, 0.10, C.coral, Z, 0.025)
        c = q + (O + U) * 0.80; e = q + (O + U) * 0.84; beam(h, e + Z * 0.0, c + Z * 1.0, 0.17, 0.17, C.plum, (O - U), 0.03)
    h.box((1.34, 0.05, 0.29), (cx, cy - 0.855, 0.835), C.plum, bevel=0.02); letters(h, "YARN IN", 0.19, (cx, cy - 0.915, 0.74), C.cream, C.tomato, 0.05)
    h.cyl(0.36, 0.14, (cx, cy, 0.18), C.iron, seg=12, bevel=0.03, mat=METAL)
    b.tube([(2.2, -3.0, 0.14), (2.2, -2.6, 0.14), (2.2, -1.9, 0.22), (2.3, -0.9, 0.5)], 0.15, C.plum, 10, mat=METAL, smooth_steps=2)

    # ---- scale dial on the hopper's back
    d = Vector((2.2, -2.06, 1.98)); b.tube([(2.2, -2.02, 0.2), (2.2, -2.0, 1.6)], 0.09, C.brass, 8, mat=METAL); b.cyl(0.2, 0.1, (2.2, -2.02, 0.07), C.brass, seg=10, mat=METAL)
    b.lathe([(0.0, 0), (0.46, 0), (0.50, 0.05), (0.50, 0.17), (0.46, 0.22), (0.41, 0.21), (0.40, 0.17), (0, 0.17)], d + Y * 0.1, [C.tomato] * 5 + [C.cream] * 2, (90, 0, 0), 20, METAL)
    for i in range(9):
        a = math.radians(90 - 36 * i); u = Vector((math.cos(a), 0, math.sin(a))); v = Vector((-u.z, 0, u.x)) * (0.026 if i % 2 == 0 else 0.018); r0 = 0.27 if i % 2 == 0 else 0.31; o = d - Y * 0.083; b.mesh([o + u * r0 - v, o + u * 0.37 - v, o + u * 0.37 + v, o + u * r0 + v], [(0, 1, 2, 3)], C.tomato if i > 6 else C.plum)      # painted ticks
    p = m.part("dial", tuple(d - Y * 0.11)); q = d - Y * 0.11; p.prism([(-0.05, -0.10), (0.05, -0.10), (0.035, 0.18), (0, 0.33), (-0.035, 0.18)], 0.03, tuple(q), C.ink, bevel=0.006); p.cyl(0.065, 0.05, q + Y * 0.01, C.brass, (90, 0, 0), seg=10, mat=METAL)

    # ---- knitting machine, right tower: an arched cabinet with gears on its face
    tx, hw, top = 2.86, 1.27, 2.35; out = lambda k: [(tx - hw + k, 0.1)] + [(tx + hw - k, 0.1)] + arc(tx, top, hw - k, 0, 180, 12)
    b.prism(out(0), 2.2, (0, 0.15, 0), C.teal, bevel=0.10, mat=METAL); b.prism(out(0.13), 0.1, (0, -0.98, 0), C.mustard, bevel=0, mat=METAL); b.prism(out(0.30), 0.1, (0, -1.02, 0), C.cream, bevel=0)
    lamps(b, [(x, -1.03, z) for x, z in arc(tx, top, hw - 0.215, 8, 172, 8)], 0.07, seg=6)
    for y in (-0.55,): b.tube([(x, y, z) for x, z in [(tx + hw + 0.02, 0.1)] + arc(tx, top, hw + 0.02, 0, 180, 10) + [(tx - hw - 0.02, 0.1)]], 0.07, C.brass, 5, mat=METAL)
    ga, gb = (3.10, -1.24, 2.42), None; r1, r2 = 0.78, 0.52; a = 150; gb = (ga[0] + (r1 + r2) * math.cos(math.radians(a)), ga[1], ga[2] + (r1 + r2) * math.sin(math.radians(a)))
    g = m.part("gear_a", ga); gear(g, r1, 12, 0.26, ga, C.brass, C.mustard, C.tomato, 0, 5, 0.2); g = m.part("gear_b", gb); gear(g, r2, 8, 0.26, gb, C.coral, shade(C.coral, 0.15), C.teal, a + 180 + 22.5, 4, 0.2)
    # they mesh: gear_a has a tooth at 150 degrees, towards gear_b, and gear_b has a gap there. 12 : 8 teeth, so gear_b turns 1.5 x as fast the other way
    # ---- left cabinet, the needle bed
    nx, nz = -0.1, 1.45; b.box((3.0, 1.9, 1.25), (nx, 0.25, 0.72), C.teal_dark, bevel=0.09, mat=METAL); b.box((3.16, 2.06, 0.16), (nx, 0.25, 1.38), C.mustard, bevel=0.05, mat=METAL)
    for s in (1, -1): b.box((0.62, 0.08, 0.8), (nx + s * 1.08, -0.72, 0.72), C.cream, bevel=0.03)
    for i, c in enumerate((C.tomato, C.mustard, C.teal)): b.ball(0.085, (nx - 1.26 + i * 0.18, -0.77, 0.95), c, 7, 4, (1, 0.6, 1))
    b.cyl(0.19, 0.06, (nx - 1.08, -0.76, 0.62), C.brass, (90, 0, 0), seg=12, mat=METAL); b.cyl(0.14, 0.02, (nx - 1.08, -0.82, 0.62), C.white, (90, 0, 0), seg=12, bevel=0)
    beam(b, (nx - 1.08, -0.85, 0.60), (nx - 1.0, -0.85, 0.72), 0.03, 0.01, C.tomato, X, 0.003, mat=PAINT)
    for i in range(4): beam(b, (nx + 0.84, -0.77, 0.48 + i * 0.15), (nx + 1.32, -0.77, 0.48 + i * 0.15), 0.07, 0.05, C.plum, Z, 0.015, mat=METAL)
    # spools that feed the needles
    for i, c in enumerate((C.mustard, C.pink, C.mint)):
        x = nx - 0.85 + i * 0.85; b.lathe([(0.32, 0), (0.30, 0.07), (0.24, 0.07), (0.30, 0.19), (0.27, 0.5), (0.13, 0.72), (0.09, 0.74), (0.08, 0.9), (0, 0.9)], (x, 0.35, 1.46), [C.wood, C.wood, c, c, c, c, C.wood, C.wood], seg=8, mat=WOOL)
        b.tube([(x, 0.15, 2.0), (x * 0.6 + nx * 0.4, 0.0, 3.2), (nx, -0.7, 3.95), (nx + (i - 1) * 0.06, -1.1, 3.45)], 0.03, c, 3, mat=WOOL, smooth_steps=3)
    # needles: 3 m long, points up, crossing above the bed
    th = 32
    for name, s, y, c in (("needle_l", 1, -0.95, C.coral), ("needle_r", -1, -1.14, C.mint)):
        P = Vector((nx - s * 1.28, y, nz + 0.12)); n = m.part(name, tuple(P)); n.lathe([(0.0, -0.2), (0.14, -0.15), (0.19, 0), (0.14, 0.14), (0.075, 0.19)], P, C.mustard if s > 0 else C.tomato, (0, s * th, 0), 12)
        n.lathe([(0.075, 0.17), (0.085, 0.3), (0.085, 0.42), (0.085, 1.6), (0.08, 2.55), (0.03, 2.94), (0.0, 3.0)], P, [c, C.cream, c], (0, s * th, 0), 9)
        b.box((0.34, 0.12, 0.30), (P.x, y + (0.22 if s > 0 else 0.30), nz + 0.1), C.brass, bevel=0.04, mat=METAL); b.cyl(0.10, 0.2, (P.x, y + 0.26, P.z), C.iron, (90, 0, 0), seg=8, bevel=0, mat=METAL)
    # pipes
    b.tube([(2.1, 0.35, 3.3), (2.1, 0.35, 4.0), (1.7, 0.4, 4.25), (0.9, 0.6, 4.2), (0.62, 0.7, 3.9), (0.62, 0.75, 2.4), (0.7, 0.75, 1.4)], 0.15, C.coral, 8, mat=METAL, smooth_steps=2)
    b.cyl(0.21, 0.12, (2.1, 0.35, 3.5), C.brass, seg=10, mat=METAL); b.cyl(0.21, 0.12, (0.65, 0.75, 1.5), C.brass, seg=10, mat=METAL)
    b.tube([(3.5, 0.3, 3.3), (3.5, 0.3, 3.95), (3.62, 0.0, 4.15), (3.75, -0.55, 4.2)], [0.10, 0.10, 0.11, 0.13], C.brass, 8, mat=METAL, smooth_steps=2); b.lathe([(0.12, 0), (0.16, 0.16), (0.27, 0.32), (0.44, 0.42), (0.40, 0.42), (0.20, 0.28), (0, 0.2)], (3.75, -0.5, 4.2), [C.brass] * 3 + [C.mustard] + [C.tomato] * 2, (78, 0, 0), 12, METAL)

    # ---- the scarf: hangs off the needles, runs along the floor to the left and piles up
    P, S, w, tk = [], [], [], []
    for z, y, ww in ((3.42, -1.30, 0.34), (3.1, -1.34, 0.55), (2.6, -1.38, 0.86), (2.0, -1.42, 0.98), (1.2, -1.45, 1.0), (0.62, -1.50, 1.0)): P.append((nx, y, z)); S.append((1, 0, 0)); w.append(ww)
    P += [(nx - 0.02, -1.66, 0.28)]; S += [(1, 0, 0)]; w += [1.0]
    for a, r in ((8, 0), (40, 0), (75, 0)): q = math.radians(a); P.append((nx - 0.75 + 0.72 * math.cos(q), -1.85 - 0.62 * math.sin(q), 0.2)); S.append((math.cos(q), -math.sin(q), 0)); w.append(0.95)
    c0 = Vector((-2.62, -0.72, 0)); n = 46
    for i in range(n + 1):
        t = i / n; a = math.radians(-62 - t * 1010); r = lerp(1.32, 0.60, smooth(0.0, 0.9, t)); z = 0.2 + max(0, t - 0.12) * 0.86 + 0.03 * math.sin(i * 1.9); P.append(c0 + Vector((math.cos(a) * r * 1.08, math.sin(a) * r, z))); S.append((math.cos(a), math.sin(a), 0.10 * math.sin(i * 0.8))); w.append(lerp(0.92, 0.72, t))
    # even steps so every stripe has the same length
    D = [0.0]; P = [Vector(q) for q in P]; S = [Vector(q) for q in S]
    for i in range(1, len(P)): D.append(D[-1] + (P[i] - P[i - 1]).length)
    def at(L, s, i=[0]):
        k = max(j for j in range(len(D) - 1) if D[j] <= s + 1e-9); t = (s - D[k]) / (D[k + 1] - D[k]); return L[k] * (1 - t) + L[k + 1] * t
    step = 0.285; N = int(D[-1] / step); ss = [D[-1] * i / N for i in range(N + 1)]; stripes = [C.mustard, C.mustard, C.cream, C.teal, C.teal, C.cream, C.pink, C.pink, C.cream, C.plum]
    Q, SS, WW = [at(P, s) for s in ss], [at(S, s) for s in ss], [at(w, s) * (1 + 0.03 * math.sin(i * 2.1)) for i, s in enumerate(ss)]
    sweep(b, Q, SS, WW, [0.16 if i < 10 else 0.27 for i in range(N + 1)], [stripes[i % len(stripes)] for i in range(N)], KNIT, (0.07, 0.07), uvoff=0)
    T = (Q[-1] - Q[-2]).normalized()
    for i in range(7): k = (i - 3) / 3 * 0.32; a = Q[-1] + SS[-1] * k; b.tube([a, a + T * 0.16 + Z * 0.01, a + T * 0.3 - Z * 0.06], [0.04, 0.045, 0.03], C.cream, 5, mat=WOOL)
    for i in range(5): a = Vector((nx - 0.16 + i * 0.08, -1.18, 3.42)); b.tube([a + Vector((0, -0.14, -0.08)), a + Vector((0, -0.06, 0.16)), a + Vector((0, 0.12, 0.22)), a + Vector((0, 0.3, 0.02))], 0.04, C.mustard, 4, mat=WOOL)

    # ---- back left: shelf with cones of yarn, baskets on the floor
    for z in (1.5, 2.45): beam(b, (-4.4, 2.95, z), (-1.9, 2.95, z), 0.6, 0.09, C.wood_light, Y, 0.02, 1)
    for x in (-4.36, -1.94): beam(b, (x, 2.95, 0), (x, 2.95, 2.9), 0.5, 0.1, C.wood_dark, Y, 0.02, 1)
    cs = [C.tomato, C.mint, C.mustard, C.grape, C.sky, C.coral, C.cream, C.teal, C.pink, C.mustard]
    for i in range(10): x = -4.05 + (i % 5) * 0.47; z = 1.55 if i < 5 else 2.5; b.lathe([(0.17, 0), (0.2, 0.08), (0.1, 0.46), (0, 0.48)], (x, 2.92, z), cs[i], seg=7, mat=WOOL)


# ---- gift_shop -----------------------------------------------------------------------------------------------
SPOT0, SPOT_DX, SPOT_Z = (-3.15, 2.28), 0.90, (1.30, 2.10, 2.90)                     # museum cushions: first spot, spacing, heights of the cushion tops


def gift_shop():
    m = Model("gift_shop", ao=0.58, ao_dist=1.1); b = m.part("body"); teal, trim, pop = C.teal, C.cream, C.tomato; F, B, W, H = -2.55, 2.85, 3.80, 4.05

    # checkerboard floor
    nx, ny = 12, 8; vs, fs, cs = [], [], []
    for j in range(ny + 1):
        for i in range(nx + 1): vs.append((lerp(-W + 0.1, W - 0.1, i / nx), lerp(F - 0.1, B - 0.1, j / ny), 0.07))
    for j in range(ny):
        for i in range(nx): k = j * (nx + 1) + i; fs.append((k, k + 1, k + nx + 2, k + nx + 1)); cs.append(jitter(C.mint if (i + j) % 2 else C.cream, 0.04))
    b.mesh(vs, fs, cs); beam(b, (-W - 0.05, F - 0.16, 0.03), (W + 0.05, F - 0.16, 0.03), 0.14, 0.22, C.concrete, Z, 0.03, 4, mat=PAINT)

    # stucco shell: fat walls with soft corners
    def wall(size, at, col=teal, cuts=2): b.box(size, at, col, bevel=0.09, seg=1, cuts=cuts)
    for s in (1, -1): wall((0.26, B - F + 0.1, H), (s * W, (B + F) / 2, H / 2))
    wall((2 * W + 0.2, 0.26, H), (0, B, H / 2)); b.box((2 * W, B - F, 0.14), (0, (B + F) / 2, 3.72), shade(C.sand, -0.05), bevel=0.02, cuts=2)
    for s in (1, -1):
        b.box((0.10, B - F + 0.24, 0.55), (s * (W + 0.11), (B + F) / 2, 0.27), C.plum, bevel=0.03, cuts=2)                     # painted base band
        b.box((0.56, 0.5, 3.2), (s * (W - 0.08), F, 1.6), teal, bevel=0.10, cuts=2); b.box((0.68, 0.62, 0.55), (s * (W - 0.08), F, 0.27), C.plum, bevel=0.06)
        for y in (-1.7, -0.6, 0.5, 1.6): b.tube([(s * (W + 0.05), y, 3.42), (s * (W + 0.42), y, 3.40 + rnd.uniform(-0.02, 0.03))], 0.12, jitter(C.wood), 7, mat=WOOD)
    b.box((2 * W + 0.4, 0.1, 0.55), (0, B + 0.11, 0.27), C.plum, bevel=0.03, cuts=2)
    for s, y, z in ((1, -1.75, 1.25), (-1, 1.45, 1.0), (-1, -1.9, 2.5)):                                                        # plaster fell off, bricks show
        for j in range(4):
            for i in range(3 if j in (1, 2) else 2): b.box((0.06, 0.30, 0.13), (s * (W + 0.125), y + (i - 1) * 0.33 + (j % 2) * 0.16, z + j * 0.155), jitter(mix(C.mesa, C.coral, 0.4), 0.1), (rnd.uniform(-3, 3), 0, 0), 0)
    for s in (1, -1):                                                                                                            # side windows
        x = s * (W + 0.10); b.box((0.10, 1.3, 1.1), (x, 0.55 if s > 0 else -0.2, 2.05), C.navy, bevel=0, mat=GLASS); y0 = 0.55 if s > 0 else -0.2
        for y in (-0.7, 0.7): beam(b, (x + s * 0.04, y0 + y, 1.42), (x + s * 0.04, y0 + y, 2.68), 0.16, 0.14, trim, Y, 0.03, inset=0.16)
        beam(b, (x + s * 0.04, y0, 1.5), (x + s * 0.04, y0, 2.6), 0.08, 0.10, trim, Y, 0.02)
        for z in (1.42, 2.68): beam(b, (x + s * 0.06, y0 - 0.86, z), (x + s * 0.06, y0 + 0.86, z), 0.17, 0.2, trim, Z, 0.04, caps=True)

    # the building is a present: ribbon around it, bow on the parapet
    rib = C.coral
    for s in (1, -1): sweep(b, [(s * (W + 0.17), 1.75, z) for z in (0.55, 1.2, 2.4, 3.6, H + 0.02)], Y, 0.62, 0.05, rib, PAINT, (0.015, 0.015)); sweep(b, [(s * (W + 0.185), 1.75, z) for z in (0.55, 1.2, 2.4, 3.6, H + 0.02)], Y, 0.20, 0.05, trim, PAINT, (0.015, 0.015))
    sweep(b, [(x, 1.75, H + 0.04) for x in (-W - 0.19, -2, 0, 2, W + 0.19)], Y, 0.62, 0.05, rib, PAINT, (0.015, 0.015))

    sweep(b, [(0, B + 0.16, z) for z in (0.55, 1.2, 2.4, 3.6, H + 0.03)], X, 0.62, 0.05, rib, PAINT, (0.015, 0.015)); sweep(b, [(0, yy, H + 0.02 - (0.0 if i in (0, 3) else 0.2)) for i, yy in enumerate((F, F + 0.5, B - 0.4, B + 0.19))], X, 0.62, 0.05, rib, PAINT, (0.015, 0.015))
    b.box((0.95, 0.10, 2.05), (2.2, B + 0.15, 1.08), C.mustard, bevel=0.03, mat=WOOD); b.ball(0.06, (1.86, B + 0.24, 1.05), C.brass, 6, 4, mat=METAL); b.box((1.25, 0.5, 0.14), (2.2, B + 0.38, 0.07), C.concrete, bevel=0.03)
    for x in (1.66, 2.74): beam(b, (x, B + 0.17, 0.1), (x, B + 0.17, 2.2), 0.15, 0.14, trim, X, 0.03, inset=0.15)
    beam(b, (1.5, B + 0.19, 2.24), (2.9, B + 0.19, 2.24), 0.18, 0.18, trim, Z, 0.03, caps=True)
    q = Vector((-2.35, 0.2, 3.79)); b.box((1.15, 1.0, 0.78), q + Z * 0.47, C.mint, (0, 0, 7), 0.07, mat=METAL); b.box((1.0, 0.85, 0.1), q + Z * 0.05, C.iron, (0, 0, 7), 0.02, mat=METAL)     # swamp cooler
    for i in range(4): b.box((0.85, 0.05, 0.07), q + _rotm(0, 0, 7) @ Vector((0, -0.51, 0.27 + i * 0.13)), C.teal_dark, (0, 0, 7), 0)
    b.cyl(0.32, 0.12, q + Z * 0.84, C.iron, seg=12, bevel=0.03, mat=METAL); b.tube([(2.6, 0.9, 3.75), (2.6, 0.9, 4.35), (2.6, 0.72, 4.5), (2.6, 0.5, 4.5)], 0.13, C.steel, 8, mat=METAL)

    # fascia with stepped top, lettering sits straight on the stucco
    top = [(W + 0.22, 3.08), (W + 0.22, 4.12), (2.75, 4.12), (2.55, 4.36), (1.35, 4.42), (1.2, 4.62)]; y = F - 0.12
    b.prism([(-x, z) for x, z in top] [:1] + top + [(-x, z) for x, z in top[:0:-1]], 0.34, (0, y, 0), teal, bevel=0.07)
    cap = [(-x, z) for x, z in top[1:]] + [(x, z) for x, z in top[:0:-1]]
    S = []
    for i in range(len(cap)): a, c = cap[max(i - 1, 0)], cap[min(i + 1, len(cap) - 1)]; S.append(Vector((a[1] - c[1], 0, c[0] - a[0])))
    sweep(b, [(x, y, z + 0.05) for x, z in cap], S, 0.15, 0.46, C.mustard, PAINT, (0.04, 0.04), caps=True)
    beam(b, (-W - 0.3, y - 0.05, 3.10), (W + 0.3, y - 0.05, 3.10), 0.17, 0.46, C.mustard, Z, 0.04, 5, caps=True, mat=PAINT, inset=0.2)
    letters(b, "GIFT SHOP", 0.70, (-0.04, y - 0.33, 3.32), C.cream, pop, 0.16, (0.07, -0.07), res=2)
    lamps(b, [(x, y - 0.27, 3.11) for x in [lerp(-3.8, 3.8, i / 12) for i in range(13)]], 0.07, seg=6); lamps(b, [(s * x, y - 0.22, z + 0.05) for s in (1, -1) for x, z in ((3.75, 4.12), (3.1, 4.12), (2.2, 4.39), (1.6, 4.41))], 0.07, seg=6)
    for s in (1, -1):                                                                                                            # the bow
        T = Vector((s * 0.12, 0, 1)); n0 = len(b.v); R = [0.13, 0.22, 0.36, 0.46, 0.47, 0.38, 0.20, 0.03]
        b.tube([(s * x, 0, z) for x, z in ((0.10, 4.82), (0.36, 4.88), (0.68, 4.97), (1.00, 5.03), (1.24, 5.05), (1.42, 5.04), (1.53, 5.02), (1.56, 5.02))], R, rib, 11)
        for i in range(n0, len(b.v)): b.v[i].y = y - 0.02 + b.v[i].y * 0.58
        for dz in (0.07, -0.06): sweep(b, [(s * 0.2, y - 0.13, 4.84 + dz), (s * 0.5, y - 0.20, 4.91 + dz * 1.6), (s * 0.82, y - 0.265, 4.99 + dz * 1.8)], T, [0.05, 0.05, 0.015], 0.03, shade(rib, -0.35), PAINT, (0.01, 0.01))
        sweep(b, [(s * 0.1, y - 0.10, 4.78), (s * 0.6, y - 0.16, 4.70), (s * 1.15, y - 0.22, 4.64), (s * 1.75, y - 0.24, 4.53), (s * 2.35, y - 0.26, 4.52)], [(0, 0.5, 1)] * 5, [0.22, 0.34, 0.40, 0.42, 0.46], 0.07, [rib, shade(rib, 0.06), rib, shade(rib, 0.06)], PAINT, (0.02, 0.02))
    b.box((0.44, 0.5, 0.46), (0, y - 0.04, 4.84), shade(rib, 0.1), (0, 0, 0), 0.13, seg=1)

    # awning: fat stripes with a scalloped edge
    n = 13; xs = [lerp(-W - 0.2, W + 0.2, i / n) for i in range(n + 1)]; ya, za, yb, zb = F - 0.28, 3.09, F - 1.10, 2.66
    for i in range(n):
        c = C.cream if i % 2 else C.coral; x0, x1 = xs[i], xs[i + 1]; mx = (x0 + x1) / 2; r = (x1 - x0) / 2; e = 0.05 if i % 2 else 0.0
        lo = [(mx - r * math.cos(math.pi * k / 6), yb - 0.02, zb - 0.14 - r * 0.62 * math.sin(math.pi * k / 6)) for k in range(7)]
        b.mesh([(x0, ya, za), (x1, ya, za), (x0, (ya + yb) / 2, (za + zb) / 2 - 0.02), (x1, (ya + yb) / 2, (za + zb) / 2 - 0.02), (x0, yb, zb), (x1, yb, zb)], [(2, 3, 1, 0), (4, 5, 3, 2)], c)
        b.mesh([(x0, ya, za - 0.05), (x1, ya, za - 0.05), (x0, yb + 0.04, zb - 0.05), (x1, yb + 0.04, zb - 0.05)], [(0, 1, 3, 2)], shade(c, -0.1))
        b.mesh([(x0, yb, zb), (x1, yb, zb)] + lo[::-1], [(0,) + tuple(range(8, 1, -1)) + (1,)], c); b.mesh([(x0, yb + 0.04, zb), (x1, yb + 0.04, zb)] + [(q[0], yb + 0.04, q[2]) for q in lo[::-1]], [(1,) + tuple(range(2, 9)) + (0,)], shade(c, -0.12))
        b.mesh(lo + [(q[0], yb + 0.04, q[2]) for q in lo], [(k + 7, k + 8, k + 1, k) for k in range(6)], shade(c, -0.15))
    for s in (1, -1): beam(b, (s * (W - 0.1), F - 0.2, 2.2), (s * (W - 0.1), yb + 0.1, zb - 0.05), 0.07, 0.07, C.iron, Z, 0.015, mat=METAL)

    # inside: striped wallpaper, shelves, wainscot
    paperc = lambda i: C.white if i % 2 else mix(C.mint, C.white, 0.2)
    siding(b, (-W + 0.14, B - 0.17, 0.07), X, Z, spread(0, 2 * W - 0.28, 26), 0.0, 3.6, paperc, 0, 4, PAINT, 0, 0.01)
    for s in (1, -1): siding(b, (s * (W - 0.16), B - 0.1 if s > 0 else F + 0.1, 0.07), -Y * s, Z, spread(0, B - F - 0.2, 18), 0.0, 3.6, paperc, 0, 3, PAINT, 0, 0.01)
    for s in (1, -1): beam(b, (s * (W - 0.17), F + 0.25, 0.95), (s * (W - 0.17), B - 0.15, 0.95), 0.12, 0.08, C.plum, Z, 0.02, 2)
    sx, sy = SPOT0; x0, x1 = sx - 0.45, sx + 7 * SPOT_DX + 0.45
    for r, z in enumerate(SPOT_Z):
        zt = z - 0.10; beam(b, (x0, sy + 0.08, zt - 0.045), (x1, sy + 0.08, zt - 0.045), 0.66, 0.09, C.paper, Y, 0.02, 3, inset=0.1); beam(b, (x0, sy - 0.27, zt - 0.06), (x1, sy - 0.27, zt - 0.06), 0.15, 0.05, C.teal, Z, 0.015, 3, inset=0.1)
        for i in range(8): b.box((0.20, 0.03, 0.08), (sx + i * SPOT_DX, sy - 0.30, zt - 0.06), C.mustard, bevel=0, mat=METAL)
    for i in range(5): x = lerp(x0, x1, i / 4); beam(b, (x, sy + 0.06, 0.07), (x, sy + 0.06, 3.38), 0.62, 0.09, shade(C.wood_light, 0.25), Y, 0.02, 4)
    beam(b, (x0 - 0.05, sy + 0.02, 3.44), (x1 + 0.05, sy + 0.02, 3.44), 0.74, 0.16, C.teal, Y, 0.03, 3); lamps(b, [(lerp(x0, x1, (i + 0.5) / 12), sy - 0.35, 3.44) for i in range(12)], 0.055, seg=6)
    for i in range(4): xa, xb = lerp(x0, x1, i / 4) + 0.08, lerp(x0, x1, (i + 1) / 4) - 0.08; b.box((xb - xa, 0.5, 0.92), ((xa + xb) / 2, sy + 0.08, 0.60), C.coral, bevel=0.03); b.box((xb - xa - 0.3, 0.04, 0.6), ((xa + xb) / 2, sy - 0.19, 0.60), C.cream, bevel=0); b.ball(0.05, ((xa + xb) / 2, sy - 0.24, 0.72), C.brass, 6, 4, mat=METAL)
    p = m.part("spots"); velvet = mix(C.tomato, C.pink, 0.12)
    for z in SPOT_Z:
        for i in range(8): cushion(p, (sx + i * SPOT_DX, sy, z), 0.45, 0.10, velvet, C.mustard)

    # counter with bell and cash register
    cy = -2.2; xa, xb = -2.95, 1.95; siding(b, (xa, cy - 0.30, 0.05), X, Z, spread(0, xb - xa, 14, 0.06), 0.0, 0.88, C.mustard, 0.02, 3); siding(b, (xb, cy + 0.30, 0.05), -X, Z, spread(0, xb - xa, 6), 0.0, 0.88, C.mustard, 0, 1)
    for s, x in ((-1, xa), (1, xb)): b.box((0.14, 0.72, 0.92), (x, cy, 0.46), C.plum, bevel=0.03, mat=WOOD)
    beam(b, (xa - 0.2, cy, 0.95), (xb + 0.2, cy, 0.95), 0.86, 0.10, C.plum, Y, 0.035, 5, caps=True, inset=0.2); beam(b, (xa, cy - 0.34, 0.12), (xb, cy - 0.34, 0.12), 0.14, 0.07, C.plum, Z, 0.02, 3)
    b.box((3.35, 0.07, 0.46), (-0.5, cy - 0.35, 0.53), C.teal_dark, bevel=0.03); letters(b, "LOST & FOUND", 0.275, (-0.515, cy - 0.45, 0.395), C.cream, C.ink, 0.07, (0.02, -0.025))
    q = Vector((-0.55, cy - 0.05, 1.0)); b.lathe([(0.17, 0), (0.18, 0.03), (0.15, 0.05), (0.15, 0.06), (0.135, 0.13), (0.08, 0.19), (0.025, 0.205), (0.025, 0.25), (0.04, 0.26), (0.0, 0.285)], q, [C.plum] * 2 + [C.brass] * 7, seg=14, mat=METAL)
    register(b, Vector((1.12, cy, 1.0)))

    # souvenirs: rolled posters in a barrel, postcards on a spinner, pennants, two lamps
    q = Vector((-3.15, -1.15, 0.07)); b.lathe([(0.27, 0), (0.34, 0.2), (0.36, 0.38), (0.34, 0.56), (0.28, 0.74), (0.24, 0.74), (0.26, 0.5), (0, 0.5)], q, [C.wood, C.teal_dark, C.wood, C.wood, C.wood_dark, C.ink, C.ink], seg=12, mat=WOOD)
    for i in range(6): a = i * 1.05; v = Vector((math.cos(a), math.sin(a), 0)); c = [C.cream, C.pink, C.sky, C.paper, C.mint, C.cream][i]; b.tube([q + v * 0.09 + Z * 0.45, q + v * 0.22 + Z * (1.05 + 0.06 * (i % 3))], 0.055, c, 6); b.tube([q + v * 0.155 + Z * 0.78, q + v * 0.165 + Z * 0.83], 0.064, [C.tomato, C.teal, C.plum][i % 3], 6)
    q = Vector((3.02, -0.55, 0.07)); b.cyl(0.26, 0.07, q, C.iron, seg=10, mat=METAL); b.tube([q, q + Z * 2.0], 0.035, C.iron, 6, mat=METAL); b.ball(0.07, q + Z * 2.02, C.brass, 8, 5, mat=METAL)
    for j in range(4):
        for i in range(4): a = 90 * i + 25; v = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0)); c = [C.coral, C.sky, C.mustard, C.pink, C.mint, C.cream][(i * 3 + j) % 6]; b.box((0.05, 0.30, 0.22), q + v * 0.17 + Z * (0.62 + j * 0.36), C.white, (0, -10, a), 0, 1); b.box((0.02, 0.25, 0.12), q + v * 0.20 + Z * (0.64 + j * 0.36), c, (0, -10, a), 0)
    for s, y, c in ((-1, 0.0, C.tomato), (-1, 1.05, C.mustard), (1, 0.6, C.teal)):
        x = s * (W - 0.2); beam(b, (x, y - 0.42, 2.2), (x, y + 0.42, 2.2), 0.05, 0.05, C.wood_dark, Z, 0.01); b.mesh([(x - s * 0.02, y - 0.36, 2.2), (x - s * 0.02, y + 0.36, 2.2), (x - s * 0.02, y, 1.35), (x - s * 0.02, y, 2.2)], [(0, 3, 2), (3, 1, 2)] if s > 0 else [(0, 2, 3), (3, 2, 1)], c, mat=KNIT)
        b.ball(0.13, (x - s * 0.03, y, 1.95), C.cream, 8, 5, (0.3, 1, 1), mat=WOOL)
    for x in (-1.7, 1.7): b.tube([(x, -0.6, 3.62), (x, -0.6, 3.2)], 0.015, C.ink, 4); b.lathe([(0, 0.15), (0.32, 0), (0.34, 0), (0.14, 0.17), (0.05, 0.26)], (x, -0.6, 3.0), [C.cream, pop, pop, pop], seg=12, mat=METAL); b.ball(0.11, (x, -0.6, 3.0), C.bulb, 8, 4, mat=NEON, glow=1)
    weather(b, 1.4, 0.30)
    m.save(view=(18, 8), zoom=1.4)


def cushion(p, at, w, h, col, gold):
    """Square pillow, the middle of its top is at `at`"""
    n = 4; vs, fs, cs = [], [], []; r = w / 2; z0 = -h
    for j in range(n + 1):
        for i in range(n + 1):
            u, v = -1 + 2 * i / n, -1 + 2 * j / n; e = max(abs(u), abs(v)); k = abs(u * v); pin = 1 + 0.10 * k * (e == 1) - 0.05 * (e == 1) * (1 - k); z = 0.0 if e == 0 else 0.012 if e < 0.9 else -h * 0.52; vs.append((u * r * pin, v * r * pin, z))
    for j in range(n):
        for i in range(n): k = j * (n + 1) + i; fs.append((k, k + 1, k + n + 2, k + n + 1)); cs.append(col)
    ring = [i for i in range(n)] + [n + j * (n + 1) for j in range(n)] + [(n + 1) * n + n - i for i in range(n)] + [(n - j) * (n + 1) for j in range(n)]; o = len(vs)
    vs += [(vs[k][0] * 1.03, vs[k][1] * 1.03, z0) for k in ring]
    L = len(ring)
    for i in range(L): k = (i + 1) % L; fs.append((o + i, o + k, ring[k], ring[i])); cs.append(gold)
    p.mesh(vs, fs, cs, at)


def register(b, q):
    """Big old cash register, keys towards the front"""
    side = [(-0.34, 0.0), (0.34, 0.0), (0.34, 0.56), (0.28, 0.72), (0.14, 0.80), (0.0, 0.78), (-0.08, 0.66), (-0.12, 0.50), (-0.33, 0.30)]; w = 0.80; n0 = len(b.v)
    b.prism(side, w, (0, 0, 0), C.tomato, bevel=0.04, mat=METAL)
    for i in range(n0, len(b.v)): v = b.v[i]; b.v[i] = Vector((-v.y, v.x, v.z)) + q                                   # the outline was drawn in (depth, height)
    b.box((0.92, 0.80, 0.07), q + Z * 0.035, C.brass, bevel=0.02, mat=METAL); b.box((0.70, 0.05, 0.16), q + Vector((0, -0.36, 0.17)), C.mustard, bevel=0.02, mat=METAL); b.ball(0.04, q + Vector((0, -0.40, 0.17)), C.plum, 6, 4)
    for j in range(3):
        for i in range(6):
            t = (j + 0.5) / 3; a = q + Vector((-0.28 + i * 0.112, lerp(-0.31, -0.16, t), lerp(0.335, 0.475, t))); c = C.mint if i == 5 else C.cream; b.lathe([(0.038, 0.02), (0.038, 0.07), (0, 0.08)], a, c, (42, 0, 0), 6)
    b.box((0.62, 0.05, 0.20), q + Vector((0, -0.07, 0.64)), C.ink, (-14, 0, 0), 0)
    for i, t in enumerate("$212"): x = -0.21 + i * 0.14; b.box((0.12, 0.03, 0.17), q + Vector((x, -0.105, 0.64)), C.cream, (-14, 0, 0), 0); letters(b, t, 0.10, q + Vector((x, -0.135, 0.60)), C.plum, C.plum, 0.01, rot=(-14, 0, 0), font="Overpass[wght].ttf")
    b.box((0.88, 0.20, 0.06), q + Vector((0, 0.14, 0.81)), C.brass, bevel=0.02, mat=METAL); b.ball(0.07, q + Vector((0, 0.14, 0.88)), C.brass, 8, 5, mat=METAL)
    b.tube([q + Vector((0.40, 0.05, 0.36)), q + Vector((0.52, 0.05, 0.36)), q + Vector((0.52, -0.14, 0.50))], 0.028, C.brass, 6, mat=METAL); b.ball(0.055, q + Vector((0.52, -0.17, 0.52)), C.plum, 8, 5)


# ---- slack_shack ---------------------------------------------------------------------------------------------
def slack_shack():
    m = Model("slack_shack", ao=0.68, ao_dist=1.3); b = m.part("body"); wall, trim, roof = C.mustard, C.plum, C.plum
    F, B, W = -1.25, 1.15, 1.28; cx = -0.18
    def lean(q): return Vector((cx + (q.x - cx) * (1 - 0.045 * q.z) + 0.085 * q.z - 0.10, q.y * (1 - 0.03 * q.z), q.z))          # tapers to the top and leans to the right

    # ---- tower: crooked boards between plum posts, a few of them replaced
    tones = lambda i: [wall, shade(wall, 0.12), mix(wall, C.dune, 0.35), wall, mix(wall, C.cream, 0.35), shade(wall, 0.05)][(i * 5) % 6]
    for O, U, w in (((cx - W, F, 0), X, 2 * W), ((cx + W, F, 0), Y, B - F), ((cx + W, B, 0), -X, 2 * W), ((cx - W, B, 0), -Y, B - F)): siding(b, O, U, Z, spread(0, w, 9, 0.16), 0.1, 3.5, tones, 0.03, 3)
    for sx in (1, -1):
        for y in (F, B): beam(b, (cx + sx * W, y, 0), (cx + sx * W, y, 3.5), 0.26, 0.26, trim, X, 0.05, 1, inset=0.2)
    for z, h, t in ((0.2, 0.3, 0.16), (3.48, 0.26, 0.16)):
        for y, o in ((F, -0.04), (B, 0.04)): beam(b, (cx - W - 0.16, y + o, z), (cx + W + 0.16, y + o, z), h, t, trim, Z, 0.04, 1, caps=True)
        for sx in (1, -1): beam(b, (cx + sx * (W + 0.04), F, z), (cx + sx * (W + 0.04), B, z), h, t, trim, Z, 0.04, 1)
    # door on the left, crooked window on the right
    x = cx - W - 0.06; b.box((0.10, 0.92, 1.95), (x, 0.0, 1.1), C.teal, bevel=0.03, mat=WOOD); b.ball(0.06, (x - 0.1, -0.32, 1.05), C.brass, 6, 4, mat=METAL)
    for y in (-0.52, 0.52): beam(b, (x - 0.03, y, 0.1), (x - 0.03, y, 2.15), 0.13, 0.12, C.cream, Y, 0.025, inset=0.15)
    beam(b, (x - 0.05, -0.7, 2.18), (x - 0.05, 0.7, 2.24), 0.16, 0.15, C.cream, Z, 0.03, caps=True)
    for z in (0.5, 1.75): beam(b, (x - 0.07, -0.42, z), (x - 0.07, 0.42, z), 0.12, 0.05, shade(C.teal, -0.25), Z, 0.015)
    b.box((0.45, 1.1, 0.14), (x - 0.24, 0, 0.07), C.concrete, bevel=0.04)
    x = cx + W + 0.05; b.box((0.06, 0.62, 0.62), (x, 0.15, 2.65), C.bulb, (4, 0, 0), 0, mat=GLASS, glow=0.35)
    for a in range(4):
        q = Vector((x + 0.03 + 0.012 * (a % 2), 0.15, 2.65)); R = _rotm(4 + 90 * a, 0, 0); beam(b, q + R @ Vector((0, -0.42, 0.34)), q + R @ Vector((0, 0.42, 0.34)), 0.13, 0.12, C.cream, R @ Z, 0.025)
    beam(b, (x + 0.03, 0.15 - 0.3, 2.65 - 0.02), (x + 0.03, 0.45, 2.67), 0.06, 0.08, C.cream, Z, 0.01)

    # ---- shingled hat with a bent tip
    lv = [(1.62, 3.46), (1.33, 3.94), (1.07, 4.42), (0.80, 4.88), (0.53, 5.32), (0.24, 5.74)]; n = 5
    for j in range(len(lv)):
        r0, z0 = lv[j]; r1, z1 = (lv[j + 1][0] - 0.10, lv[j + 1][1] + 0.08) if j + 1 < len(lv) else (0.04, 6.06)
        for k in range(4):
            a = math.radians(90 * k); U = Vector((math.cos(a), math.sin(a), 0)); O = Vector((math.sin(a), -math.cos(a), 0)); c0 = Vector((cx, -0.05, 0)); cnt = max(2, n - j)
            for i in range(cnt):
                t0, t1 = -1 + 2 * i / cnt, -1 + 2 * (i + 1) / cnt; dz = rnd.uniform(-0.05, 0.02) if 0 < i < cnt - 1 else 0; c = jitter([roof, mix(roof, C.grape, 0.5), roof, mix(roof, C.grape, 0.25)][(i + j * 2 + k) % 4], 0.06); d = 0.93
                q = lambda r, t, z: c0 + O * (r * d) + U * (r * t) * (1 if k % 2 else 1) + Z * z
                T0, T1, A, D = q(r1, t0, z1), q(r1, t1, z1), q(r0, t0, z0 + dz), q(r0, t1, z0 + dz); E, G = A - Z * 0.07 - O * 0.03, D - Z * 0.07 - O * 0.03
                b.mesh([E, G, D, A, T1, T0], [(0, 1, 2, 3), (3, 2, 4, 5), (0, 3, 5), (2, 1, 4), (1, 0, 5, 4)], [shade(c, -0.25), c, shade(c, -0.25), shade(c, -0.25), shade(c, -0.4)], mat=WOOD)
    for sx in (1, -1):
        for sy in (1, -1): b.tube([(cx + sx * r * 0.94, -0.05 + sy * r * 0.94, z) for r, z in [(1.66, 3.38)] + [(r - 0.01, z + 0.03) for r, z in lv[1:]] + [(0.05, 6.03)]], [0.08] * 4 + [0.07, 0.06, 0.04], mix(roof, C.grape, 0.35), 5, mat=WOOD)
    b.mesh([(cx - 1.49, -1.54, 3.42), (cx + 1.49, -1.54, 3.42), (cx + 1.49, 1.44, 3.42), (cx - 1.49, 1.44, 3.42)], [(3, 2, 1, 0)], shade(C.wood, -0.2), mat=WOOD)
    warp(b, lean); bend = lambda q: Vector((q.x + 0.17 * max(0, q.z - 4.3) ** 1.7, q.y, q.z - 0.04 * max(0, q.z - 4.5) ** 2)); warp(b, bend); q = bend(lean(Vector((cx, -0.05, 6.02))))
    b.ball(0.17, q + Vector((0.02, 0, 0.08)), C.brass, 10, 7, mat=METAL); b.tube([q + Z * 0.1, q + Vector((0.16, 0, 0.50))], [0.05, 0.012], C.brass, 6, mat=METAL)

    # ---- sign: two lines, and the first one is slack
    n0 = len(b.v); sc = cx + 0.22; y = F - 0.40; bd = [(-1.38, 3.29), (1.36, 3.22), (1.48, 4.60), (0.7, 4.62), (-0.7, 4.65), (-1.46, 4.66)]; inn = [(x * 0.93, 3.94 + (z - 3.94) * 0.86) for x, z in bd]
    b.prism([(sc + x, z) for x, z in bd], 0.16, (0, y, 0), C.cream, bevel=0.045, mat=WOOD); b.prism([(sc + x, z) for x, z in inn], 0.08, (0, y - 0.09, 0), C.teal_dark, bevel=0.02)
    letters(b, "SLACK", 0.42, (sc - 0.02, y - 0.23, 3.965), C.cream, C.tomato, 0.12, (0.04, -0.05), bend=-4.4, res=2); letters(b, "SHACK", 0.43, (sc, y - 0.23, 3.425), C.mustard, C.tomato, 0.12, (0.04, -0.05), (0, 0.8, 0), res=2)
    lamps(b, [(sc + x * 0.955, y - 0.08, 3.94 + (z - 3.94) * 0.915) for (x0, z0), (x1, z1), n in ((bd[0], bd[1], 6), (bd[1], bd[2], 3), (bd[2], bd[3], 2), (bd[3], bd[4], 3), (bd[4], bd[5], 2), (bd[5], bd[0], 3)) for x, z in [(lerp(x0, x1, i / n), lerp(z0, z1, i / n)) for i in range(n)]], 0.055, seg=6)
    for x in (-0.9, 0.9): beam(b, (sc + x, y + 0.06, 3.6), (sc + x * 0.8, 0.6 + y, 3.75), 0.12, 0.12, trim, Z, 0.02)

    # ---- tension gauge: half circle with three bands, the needle hangs on its own pivot
    g = Vector((cx + 0.10, F - 0.26, 2.40)); R = 0.80; yy = g.y
    outl = [(R + 0.12, -0.16)] + [(x, z) for x, z in arc(0, 0, R + 0.12, 0, 180, 16)] + [(-R - 0.12, -0.16)]
    b.prism([(g.x + x, g.z + z) for x, z in outl], 0.26, (0, yy + 0.10, 0), C.brass, bevel=0.05, mat=METAL); b.prism([(g.x + x * 0.89, g.z + z * 0.89) for x, z in outl], 0.06, (0, yy - 0.04, 0), C.cream, bevel=0.01)
    for a0, a1, c, n in ((180, 112, C.leaf, 6), (112, 58, C.mustard, 5), (58, 0, C.tomato, 5)):
        vs = []
        for i in range(n + 1): a = math.radians(lerp(a0, a1, i / n)); vs += [(g.x + math.cos(a) * 0.50, yy - 0.075, g.z + math.sin(a) * 0.50), (g.x + math.cos(a) * 0.74, yy - 0.075, g.z + math.sin(a) * 0.74)]
        b.mesh(vs, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2)[::-1] for i in range(n)], c)
    for i in range(13): a = math.radians(180 - 15 * i); u = Vector((math.cos(a), 0, math.sin(a))); beam(b, g + u * (0.60 if i % 3 == 0 else 0.67) - Y * 0.08, g + u * 0.755 - Y * 0.08, 0.045 if i % 3 == 0 else 0.028, 0.02, C.ink, Vector((-u.z, 0, u.x)), 0, mat=PAINT, vary=0)
    b.ball(0.09, (g.x - 0.47, yy - 0.06, g.z - 0.02), C.leaf, 8, 4, (1, 0.4, 1)); b.ball(0.09, (g.x + 0.47, yy - 0.06, g.z - 0.02), C.tomato, 8, 4, (1, 0.4, 1), mat=NEON, glow=0.5)
    nd = m.part("needle", (g.x, yy - 0.13, g.z)); nd.prism([(-0.06, -0.14), (0.06, -0.14), (0.045, 0.40), (0.0, 0.70), (-0.045, 0.40)], 0.04, (g.x, yy - 0.12, g.z), C.ink, bevel=0.01); nd.cyl(0.12, 0.09, (g.x, yy - 0.09, g.z), C.tomato, (90, 0, 0), seg=12, bevel=0.03, mat=METAL); nd.ball(0.05, (g.x, yy - 0.185, g.z), C.brass, 8, 4, mat=METAL)

    # ---- crank wheel
    k = Vector((cx, F - 0.42, 1.40)); b.cyl(0.36, 0.14, (k.x, F + 0.02, k.z), C.iron, (90, 0, 0), seg=14, bevel=0.04, mat=METAL); b.cyl(0.17, 0.36, (k.x, F - 0.05, k.z), C.steel, (90, 0, 0), seg=12, bevel=0.03, mat=METAL)
    for i in range(6): a = math.radians(60 * i + 30); b.ball(0.045, (k.x + math.cos(a) * 0.27, F - 0.12, k.z + math.sin(a) * 0.27), C.brass, 6, 3, (1, 0.6, 1), mat=METAL)
    c = m.part("crank", tuple(k)); RR = 0.64; n = 26
    c.tube([(k.x + math.cos(2 * math.pi * i / n) * RR, k.y, k.z + math.sin(2 * math.pi * i / n) * RR) for i in range(n)], 0.085, C.brass, 7, True, METAL)
    for i in range(6): a = math.radians(60 * i + 90); u = Vector((math.cos(a), 0, math.sin(a))); beam(c, k + u * 0.12, k + u * 0.60, 0.11, 0.09, C.mustard, Vector((-u.z, 0, u.x)), 0.025, mat=METAL, vary=0, inset=0.10)
    c.cyl(0.19, 0.22, k + Y * 0.10, C.tomato, (90, 0, 0), 0.15, 12, 0.04, METAL); c.ball(0.08, k - Y * 0.13, C.brass, 8, 4, mat=METAL)
    h = k + Vector((0, 0, RR)); c.cyl(0.05, 0.16, h, C.steel, (90, 0, 0), seg=8, mat=METAL); c.lathe([(0.0, 0), (0.07, 0.01), (0.085, 0.10), (0.065, 0.2), (0.09, 0.30), (0.06, 0.37), (0, 0.38)], h - Y * 0.12, C.tomato, (90, 0, 0), 10, WOOD)

    # ---- winch on the right: drum, rope, pulley on a beam under the roof, and a weight that says what it is
    q = Vector((1.60, -0.35, 0.62)); r = 0.30
    for sx in (-1, 1):
        x = q.x + sx * 0.36; b.cyl(0.46, 0.08, (x - 0.04, q.y, q.z), C.teal, (0, 90, 0), seg=14, bevel=0.025, mat=METAL)
        for d in (-1, 1): beam(b, (x + sx * 0.07, q.y + d * 0.42, 0), (x + sx * 0.07, q.y, q.z + 0.1), 0.13, 0.09, trim, Y, 0.025)
    prof = [(r * 0.8, -0.33)]
    for i in range(6): z = -0.32 + i * 0.107; prof += [(r + 0.055, z + 0.053), (r, z + 0.107)]
    b.lathe(prof, q, C.twine, (0, 90, 0), 12, ROPE); b.tube([q - X * 0.55, q + X * 0.5], 0.06, C.iron, 6, mat=METAL)
    b.tube([(q.x + 0.5, q.y, q.z), (q.x + 0.56, q.y, q.z), (q.x + 0.56, q.y - 0.22, q.z - 0.16)], 0.035, C.brass, 5, mat=METAL)
    pz = 4.05; rp = 0.27; px = 1.62; py = q.y - r - 0.05 - rp + 0.10; 
    beam(b, (0.55, py, pz + 0.36), (2.02, py, pz + 0.42), 0.22, 0.2, C.wood_dark, Z, 0.035, 1, caps=True); beam(b, (1.0, py, 3.4), (1.5, py, pz + 0.32), 0.14, 0.14, C.wood_dark, Z, 0.025)
    for s in (-1, 1): b.box((0.05, 0.16, 0.50), (px + s * 0.13, py, pz + 0.12), C.iron, bevel=0.015, mat=METAL)
    b.lathe([(rp + 0.07, -0.09), (rp, -0.03), (rp, 0.03), (rp + 0.07, 0.09)], (px, py, pz), C.brass, (0, 90, 0), 14, METAL)
    for s in (-1, 1): b.cyl(rp + 0.07, 0.02, (px + s * 0.10 - 0.01, py, pz), C.brass, (0, 90, 0), seg=14, bevel=0, mat=METAL)
    wz = 2.62; P = [(px - 0.05, q.y + r * 0.9, q.z + 0.05), (px - 0.05, q.y + r * 0.85, q.z + 0.30)] + [(px, py + (rp + 0.05) * math.cos(math.radians(t)), pz + (rp + 0.05) * math.sin(math.radians(t))) for t in range(0, 181, 30)] + [(px, py - rp - 0.05, 3.4), (px, py - rp - 0.05, wz)]
    b.tube(P, 0.055, C.twine, 7, mat=ROPE); w = Vector((px, py - rp - 0.05, wz)); b.lathe([(0.0, -0.05), (0.09, -0.06), (0.10, 0.02), (0.07, 0.10), (0, 0.12)], w, C.twine_dark, seg=8, mat=ROPE)
    b.tube([w + Vector((math.cos(t) * 0.12, 0, -0.14 + math.sin(t) * 0.12)) for t in [2 * math.pi * i / 10 for i in range(10)]], 0.03, C.iron, 5, True, METAL)
    b.lathe([(0.0, -1.05), (0.31, -1.05), (0.36, -1.0), (0.36, -0.84), (0.27, -0.36), (0.22, -0.30), (0.08, -0.27), (0, -0.25)], w, C.iron, seg=12, mat=METAL); b.box((0.52, 0.06, 0.20), w + Vector((0, -0.35, -0.84)), C.cream, (0, -4, 0), 0.02); letters(b, "HEAVY", 0.10, w + Vector((0, -0.40, -0.89)), C.plum, C.ink, 0.03, rot=(0, -4, 0))
    weather(b, 1.2, 0.32)
    m.save(view=(22, 9), zoom=1.35)


# ---- cattery --------------------------------------------------------------------------------------------------
def cattery():
    m = Model("cattery", ao=0.60, ao_dist=1.1); b = m.part("body"); wall, trim, roof = C.coral, C.cream, C.plum; F, B, W, H = -1.05, 1.75, 1.85, 2.55

    # ---- clapboard box
    cols = lambda i: [wall, shade(wall, 0.08), wall, mix(wall, C.tomato, 0.15)][(i * 3) % 4]
    for O, V, w in (((-W, F, H + 0.1), X, 2 * W), ((W, F, H + 0.1), Y, B - F), ((W, B, H + 0.1), -X, 2 * W), ((-W, B, H + 0.1), -Y, B - F)): siding(b, O, -Z, V, spread(0, H + 0.1, 9, 0.05), 0, w, cols, 0.03, 4, jit=0.006)
    for sx in (1, -1):
        for y in (F, B): beam(b, (sx * W, y, 0), (sx * W, y, H), 0.24, 0.24, trim, X, 0.05, 1, inset=0.2)
    b.box((2 * W + 0.3, B - F + 0.3, 0.2), (0, (F + B) / 2, 0.10), C.concrete, bevel=0.05, cuts=1)

    # ---- roof: low hip with two ears in front and a tail for a chimney
    e = 0.34; zr = H; v = [(-W - e, F - e, zr), (W + e, F - e, zr), (W + e, B + e, zr), (-W - e, B + e, zr), (-0.9, 0.35, 3.45), (0.9, 0.35, 3.45)]
    def roofside(a, c, d, f, n, rows=4):                                                                # shingles in rows on the quad a c d f (bottom left, bottom right, top right, top left)
        a, c, d, f = (Vector(v[k]) for k in (a, c, d, f)); N = (c - a).cross(f - a).normalized()
        for j in range(rows):
            t0, t1 = j / rows, (j + 1) / rows + 0.04
            for i in range(n):
                u0, u1 = i / n, (i + 1) / n; P = lambda u, t: a.lerp(c, u).lerp(f.lerp(d, u), min(t, 1)); col = jitter([roof, mix(roof, C.grape, 0.45), mix(roof, C.grape, 0.2)][(i * 2 + j * 4) % 3], 0.06); l = 0.07
                b.mesh([P(u0, t0), P(u1, t0), P(u1, t0) + N * l, P(u0, t0) + N * l, P(u1, t1), P(u0, t1)], [(0, 1, 2, 3), (3, 2, 4, 5)], [shade(col, -0.3), col], mat=WOOD)
    roofside(0, 1, 5, 4, 8); roofside(2, 3, 4, 5, 8); roofside(1, 2, 5, 5, 6); roofside(3, 0, 4, 4, 6)
    b.mesh([(x, y, z - 0.02) for x, y, z in v[:4]], [(3, 2, 1, 0)], shade(trim, -0.15), mat=WOOD); b.tube([(-0.95, 0.35, 3.50), (0.95, 0.35, 3.50)], 0.11, mix(roof, C.grape, 0.4), 8)
    for x0, y0, x1, y1 in ((-W - e, F - e, W + e, F - e), (W + e, B + e, -W - e, B + e), (W + e, F - e, W + e, B + e), (-W - e, B + e, -W - e, F - e)): beam(b, (x0, y0, zr - 0.03), (x1, y1, zr - 0.03), 0.2, 0.1, trim, Z, 0.03, 2, caps=True)
    for k, t in ((0, 4), (1, 5), (2, 5), (3, 4)): a, c = Vector(v[k]), Vector(v[t]); b.tube([a + Z * 0.03 + (c - a) * 0.0, a.lerp(c, 0.5) + Z * 0.07, c + Z * 0.05], 0.085, mix(roof, C.grape, 0.4), 7, mat=WOOD)
    c = Vector((-0.75, B + 0.04, 1.55)); b.cyl(0.36, 0.03, c, C.navy, (-90, 0, 0), seg=14, bevel=0, mat=GLASS); ring(b, c + Y * 0.04, 0.40, 0.09, trim, 14); beam(b, c + Vector((-0.36, 0.05, 0)), c + Vector((0.36, 0.05, 0)), 0.07, 0.06, trim, Z, 0.01); beam(b, c + Vector((0, 0.05, -0.36)), c + Vector((0, 0.05, 0.36)), 0.07, 0.06, trim, X, 0.01)
    b.box((0.78, 0.07, 1.5), (0.85, B + 0.05, 0.95), C.teal, bevel=0.03, mat=WOOD); beam(b, (0.38, B + 0.07, 0.2), (0.38, B + 0.07, 1.75), 0.13, 0.12, trim, X, 0.025, inset=0.13); beam(b, (1.32, B + 0.07, 0.2), (1.32, B + 0.07, 1.75), 0.13, 0.12, trim, X, 0.025, inset=0.13); beam(b, (0.25, B + 0.09, 1.78), (1.45, B + 0.09, 1.78), 0.15, 0.15, trim, Z, 0.03, caps=True); b.ball(0.05, (1.1, B + 0.12, 0.95), C.brass, 6, 4, mat=METAL)
    for s in (1, -1):                                                                                    # ears: fat curved triangles, pink inside
        out = [(0.30, 2.58), (1.92, 2.58), (2.02, 3.10), (2.00, 3.62), (1.86, 4.10), (1.74, 4.22), (1.58, 4.18), (1.12, 3.80), (0.66, 3.28)]; out = [(x * s, z) for x, z in out]; out = out if s > 0 else out[::-1]
        mid = Vector((1.36 * s, 0, 3.22)); inner = [((x - mid.x) * 0.66 + mid.x, (z - mid.z) * 0.70 + mid.z - 0.02) for x, z in out]; n0 = len(b.v)
        b.prism(out, 0.62, (0, F - 0.02, 0), mix(roof, C.grape, 0.35), bevel=0.11); b.prism(inner, 0.10, (0, F - 0.33, 0), C.pink, bevel=0.04); n1 = len(b.v)
        for i in range(n0, n1): q = b.v[i]; b.v[i] = Vector((q.x, q.y + 0.22 * max(0, q.z - 2.6) if q.y > F else q.y + 0.10 * max(0, q.z - 2.6), q.z))
        for i in range(3): x = s * (1.10 + i * 0.22); b.tube([(x, F - 0.38, 2.62), (x + s * 0.04, F - 0.39, 3.1 + 0.12 * i), (x + s * 0.12, F - 0.32, 3.3 + 0.16 * i)], [0.05, 0.04, 0.008], C.cream, 4, mat=WOOL)
    P = [(1.1, 1.35, 2.7), (1.2, 1.4, 3.4), (1.5, 1.45, 3.9), (1.95, 1.45, 4.15), (2.25, 1.4, 4.5), (2.1, 1.35, 4.88), (1.72, 1.3, 4.9), (1.6, 1.28, 4.66)]; n0 = b.mark()
    b.tube(P, [0.26, 0.25, 0.24, 0.23, 0.22, 0.20, 0.16, 0.07], wall, 12, mat=WOOL, smooth_steps=2)
    for f in range(n0, b.mark()): z = (f - n0) // 12; b.fc[f] = C.cream if z >= 12 else C.tomato if z % 4 < 2 else wall

    # ---- the face: window eyes with slit pupils, pink nose, two round doors as a muzzle
    for s in (1, -1):
        c = Vector((s * 0.95, F - 0.04, 1.78)); r = 0.40; b.cyl(r, 0.03, c, mix(C.bulb, C.mustard, 0.4), (90, 0, 0), seg=16, bevel=0, mat=GLASS, glow=0.30)
        ring(b, c - Y * 0.05, r + 0.04, 0.095, trim, 16); beam(b, c + Vector((0, -0.05, -r)), c + Vector((0, -0.05, r)), 0.085, 0.07, C.ink, X, 0.02)
        b.ball(0.35, c + Vector((0, -0.13, -r + 0.08)), C.teal if s > 0 else C.grape, 10, 6, (1.05, 0.55, 0.36), mat=KNIT); beam(b, c + Vector((-0.5, -0.16, -r - 0.07)), c + Vector((0.5, -0.16, -r - 0.07)), 0.36, 0.09, trim, Y, 0.03, caps=True)
        for dx in (-0.3, 0.3): beam(b, c + Vector((dx, 0.0, -r - 0.34)), c + Vector((dx, -0.26, -r - 0.12)), 0.08, 0.07, trim, X, 0.015)
        d = Vector((s * 0.47, F - 0.05, 0.62)); r = 0.33; b.cyl(r, 0.03, d, C.ink, (90, 0, 0), seg=16, bevel=0); ring(b, d - Y * 0.06, r + 0.06, 0.12, trim, 18)
        n0 = len(b.v); b.lathe([(0, 0), (r * 0.94, 0), (r * 0.94, 0.04), (0, 0.04)], (0, 0, 0), C.mint if s > 0 else C.mustard, (90, 0, 0), 14); paw(b, Vector((0, -0.045, -0.07)), 0.17, C.plum if s < 0 else C.teal); R = _rotm(-20 if s > 0 else 0, 0, 0)        # flaps, one of them swings
        for i in range(n0, len(b.v)): b.v[i] = d + Vector((0, -0.05, r)) + R @ (b.v[i] - Vector((0, 0, r)))
    n0 = len(b.v); b.ball(0.2, (0, 0, 0), C.pink, 10, 6, (1.25, 0.8, 0.8)); 
    for i in range(n0, len(b.v)): q = b.v[i]; b.v[i] = Vector((q.x * (1 + 1.6 * q.z), q.y + F - 0.12, q.z + 1.13))
    b.tube([(0, F - 0.13, 1.0), (0, F - 0.13, 0.82)], 0.035, C.plum, 5)

    # ---- sign with a paw at each end
    y = F - e - 0.20; b.prism([(-1.78, 2.42), (1.78, 2.46), (1.86, 2.80), (1.72, 3.10), (0.9, 3.17), (0, 3.20), (-0.9, 3.17), (-1.72, 3.08), (-1.86, 2.78)], 0.14, (0, y, 0), C.teal, bevel=0.04, mat=WOOD)
    letters(b, "CATTERY", 0.40, (-0.015, y - 0.19, 2.61), C.cream, C.plum, 0.12, (0.035, -0.045), res=2); paw(b, Vector((-1.56, y - 0.09, 2.77)), 0.15, C.pink, -14); paw(b, Vector((1.56, y - 0.09, 2.79)), 0.15, C.pink, 14)
    for x in (-1.2, 1.2): beam(b, (x, y + 0.04, 2.62), (x, F, 2.62), 0.12, 0.1, trim, Z, 0.02)

    # ---- whiskers: carpeted shelves that cats walk on
    for s in (1, -1):
        for z, t, l in ((1.22, 5, 0.98), (0.86, -2, 1.06)):
            a = Vector((s * 1.00, F - 0.20, z)); c = a + Vector((s * l, -0.10, math.sin(math.radians(t)) * l)); beam(b, a, c, 0.36, 0.08, C.wood_light, Y, 0.02, caps=True); beam(b, a + Z * 0.06, c + Z * 0.06, 0.33, 0.07, C.mint if s > 0 else C.mustard, Y, 0.03, caps=True, mat=WOOL)
            beam(b, a + Vector((s * 0.3, 0.14, -0.22)), a + Vector((s * 0.3, -0.12, -0.03)), 0.06, 0.06, trim, X, 0.01)

    # ---- climbing posts: rope, carpet decks, one with a box to sit in
    def post(x, y, z0, z1, r=0.12):
        n = max(3, int((z1 - z0) / 0.16)); prof = []
        for i in range(n): z = lerp(z0, z1, i / n); d = (z1 - z0) / n; prof += [(r * 0.86, z), (r * 1.06, z + d * 0.5)]
        b.lathe(prof + [(r * 0.86, z1)], (x, y, 0), C.twine, seg=8, mat=ROPE)
    def deck(x, y, z, r, c, sq=1.0): b.lathe([(0, 0), (r - 0.02, 0), (r, 0.03), (r, 0.08), (r - 0.04, 0.13), (r * 0.5, 0.145), (0, 0.14)], (x, y, z), [C.wood_light, C.wood_light, C.wood_light, c, c, c], (0, 0, 0), 12, WOOL, scale=(1, sq, 1))
    for x, y, r, c in ((-2.22, -1.72, 0.40, C.teal), (2.20, -1.74, 0.42, C.grape)): b.lathe([(0, 0), (r, 0), (r, 0.10), (r - 0.05, 0.14), (0, 0.15)], (x, y, 0), [C.wood_dark, C.wood_dark, c, c], seg=12, mat=WOOL)
    post(-2.22, -1.72, 0.14, 1.60); deck(-2.22, -1.72, 1.60, 0.38, C.teal); post(-2.22, -1.72, 1.72, 2.50, 0.10); deck(-2.22, -1.72, 2.50, 0.30, C.mustard)
    post(2.20, -1.74, 0.14, 1.95); deck(2.20, -1.74, 1.95, 0.40, C.grape)
    b.lathe([(0.0, 0.0), (0.30, 0.0), (0.36, 0.12), (0.37, 0.24), (0.32, 0.25), (0.29, 0.10), (0, 0.07)], (2.20, -1.74, 2.06), [C.pink, C.pink, C.pink, C.cream, C.cream, C.cream], seg=12, mat=KNIT)
    b.tube([(-2.48, -1.95, 2.5), (-2.50, -1.97, 2.15)], 0.012, C.ink, 4); yarn(b, 0.12, (-2.50, -1.97, 2.03), C.tomato, ((20, 40, 2),), 9, 0.14, 8)
    # porch, ramp and bowls
    siding(b, (-1.15, F - 0.1, 0.16), -Y, X, spread(0, 0.72, 4, 0.1), 0, 2.3, lambda i: C.wood_light, 0.02, 3); beam(b, (-1.17, F - 0.83, 0.08), (1.17, F - 0.83, 0.08), 0.16, 0.07, C.wood, Z, 0.02, 2); 
    for s in (1, -1): beam(b, (s * 1.16, F, 0.08), (s * 1.16, F - 0.85, 0.08), 0.16, 0.06, C.wood, Z, 0.02)
    for x, y, c, f in ((-0.75, -2.22, C.tomato, 0), (-0.22, -2.34, C.teal, 1), (0.34, -2.24, C.mustard, 2)):
        b.lathe([(0.20, 0), (0.155, 0.11), (0.135, 0.11), (0.12, 0.07), (0, 0.065)], (x, y, 0), [c, shade(c, 0.2), shade(c, -0.2), shade(c, -0.2)], seg=12)
        if f < 2: b.lathe([(0.12, 0.07), (0.09, 0.12), (0, 0.145)], (x, y, 0), C.wood_dark, seg=8, wobble=0.02)
        else: b.lathe([(0.125, 0.085), (0, 0.086)], (x, y, 0), C.sky, seg=12, mat=GLASS)
    q = Vector((0.82, -2.18, 0.05)); b.tube([q, q + Vector((0.34, 0.06, 0.0))], 0.022, C.white, 5); b.prism([(0, 0), (0.12, 0.09), (0.12, -0.09)], 0.03, q + Vector((0.32, 0.055, 0)), C.white, (90, 0, 10), 0.008); b.ball(0.06, q, C.white, 7, 5, (1.2, 0.9, 0.5))
    for i in range(3): beam(b, q + Vector((0.10 + i * 0.08, -0.06 + i * 0.015, 0)), q + Vector((0.10 + i * 0.08, 0.09 + i * 0.015, 0)), 0.025, 0.02, C.white, X, 0)
    # side windows
    for s in (1, -1):
        x = s * (W + 0.03); b.box((0.06, 0.8, 0.75), (x, 0.5, 1.6), C.navy, bevel=0, mat=GLASS); b.ball(0.36, (x + s * 0.08, 0.5, 1.28), C.mustard if s > 0 else C.mint, 10, 6, (0.5, 1.05, 0.35), mat=KNIT)
        for yy in (0.06, 0.94): beam(b, (x + s * 0.02, yy, 1.2), (x + s * 0.02, yy, 2.0), 0.13, 0.12, trim, Y, 0.025, inset=0.13)
        for z in (1.18, 2.02): beam(b, (x + s * 0.05, -0.05, z), (x + s * 0.05, 1.05, z), 0.14, 0.2 if z < 1.5 else 0.14, trim, Z, 0.03, caps=True)
    weather(b, 1.2, 0.30)
    m.save(view=(18, 9), zoom=1.35)


def ring(p, at, r, t, col, seg=16):
    """Fat round frame facing -Y"""
    at = Vector(at); p.tube([at + Vector((math.cos(2 * math.pi * i / seg) * r, 0, math.sin(2 * math.pi * i / seg) * r)) for i in range(seg)], t, col, 6, True)


def paw(p, at, r, col, turn=0):
    """Raised paw print facing -Y"""
    for x, z, k, sz in ((0, -0.25, 0.55, 0.85), (-0.72, 0.28, 0.25, 1.2), (-0.26, 0.66, 0.27, 1.25), (0.26, 0.66, 0.27, 1.25), (0.72, 0.28, 0.25, 1.2)):
        q = _rotm(0, turn, 0) @ Vector((x * r, 0, z * r)); p.lathe([(k * r, 0), (k * r * 0.85, 0.025), (0, 0.035)], Vector(at) + q, col, (90, 0, 0), 8, scale=(1, sz, 1))


# ---- ranch ----------------------------------------------------------------------------------------------------
def ranch():
    m = Model("ranch", ao=0.68, ao_dist=0.9); b = m.part("body"); post, rail = C.wood, C.wood_light
    # trampled ground
    n = 22; vs, fs, cs = [(0, 0, 0.05)], [], []
    for f, z in ((0.25, 0.05), (0.62, 0.05), (0.9, 0.045), (1.0, -0.02)):
        for i in range(n): a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a); k = (abs(c) ** 3.2 + abs(s) ** 3.2) ** (-1 / 3.2) * (1 + 0.04 * math.sin(i * 2.3)); vs.append((3.05 * c * k * f, 2.55 * s * k * f, z))
    for i in range(n): fs.append((0, 1 + i, 1 + (i + 1) % n)); cs.append(mix(C.dirt, C.sand, 0.15))
    for j in range(3):
        for i in range(n): k = (i + 1) % n; o = 1 + j * n; fs.append((o + i, o + n + i, o + n + k, o + k)); cs.append(mix(C.dirt, C.sand, (0.15, 0.30, 0.6)[j]))
    b.mesh(vs, fs, cs)

    # ---- fence: fat crooked posts, two rails each, 2.5 m gap in front
    X0, Y0, Y1 = 2.85, -2.35, 2.35; ps = [(-1.55, Y0), (-X0, Y0), (-X0, -0.8), (-X0, 0.75), (-X0, Y1), (-0.95, Y1 + 0.05), (0.95, Y1 + 0.05), (X0, Y1), (X0, 0.75), (X0, -0.8), (X0, Y0), (1.55, Y0)]; tops = []
    for i, (x, y) in enumerate(ps):
        h = 1.12 + rnd.uniform(-0.08, 0.10); t = Vector((x + rnd.uniform(-0.07, 0.07), y + rnd.uniform(-0.07, 0.07), h)); tops.append((Vector((x, y, 0)), t)); r = 0.12
        if i in (0, 11): continue
        c = jitter(post, 0.08); b.tube([(x, y, -0.02), Vector((x, y, 0)).lerp(t, 0.5), t - Z * 0.05, t], [r * 1.15, r, r * 0.95, r * 0.6], c, 7, mat=WOOD)
    for i in range(len(ps) - 1):
        (a0, a1), (c0, c1) = tops[i], tops[i + 1]
        for k in (0.42, 0.80): d = rnd.uniform(-0.05, 0.05); a, c = a0.lerp(a1, k + d), c0.lerp(c1, k - d); o = (c - a).normalized() * 0.12; beam(b, a - o, c + o, 0.17, 0.09, rail, Z, 0.025, 1, vary=0.10)
    beam(b, tops[7][0].lerp(tops[7][1], 0.3) + Y * 0.06, tops[6][0].lerp(tops[6][1], 0.95) + Y * 0.06, 0.15, 0.07, rail, Z, 0.02)
    b.rope([tops[8][1] - Z * 0.12 + Vector((0.12 * math.cos(t * 1.3), 0.12 * math.sin(t * 1.3), -0.02 * t)) * 1.05 for t in range(10)], 0.03, C.twine, 5, smooth_steps=1)

    # ---- gate arch: two posts and a sign, the armadillo lies on top of it
    for s in (1, -1):
        x = s * 1.52; b.tube([(x, Y0, -0.02), (x + s * 0.02, Y0, 1.2), (x - s * 0.02, Y0, 2.30), (x - s * 0.02, Y0, 2.40)], [0.19, 0.16, 0.15, 0.09], C.wood, 8, mat=WOOD); b.lathe([(0.27, 0), (0.25, 0.14), (0.17, 0.2)], (x, Y0, 0), C.concrete, seg=8)
        for k in range(3): b.lathe([(0.165, 0), (0.195, 0.03), (0.165, 0.06)], (x + s * 0.005, Y0, 1.42 + k * 0.058), C.twine, seg=8, mat=ROPE)
        beam(b, (x - s * 0.05, Y0, 1.62), (x - s * 0.5, Y0, 1.98), 0.14, 0.12, C.wood, Z, 0.025)
    y = Y0 - 0.19; R = 6.0; f = lambda u: math.sqrt(R * R - u * u) - R; w = 1.86
    out = [(u, 2.02 + f(u)) for u in [lerp(-w, w, i / 8) for i in range(9)]] + [(u, 2.74 + f(u)) for u in [lerp(w, -w, i / 8) for i in range(9)]]
    b.prism(out, 0.13, (0, y, 0), C.teal, bevel=0.04, mat=WOOD); letters(b, "ARMADILLO", 0.37, (-0.01, y - 0.16, 2.24), C.cream, C.plum, 0.10, (0.03, -0.04), bend=R, width=3.3)
    b.prism([(-0.80, 1.70), (0.82, 1.72), (0.78, 2.12), (-0.76, 2.10)], 0.12, (0, y - 0.03, 0), C.mustard, bevel=0.035, mat=WOOD); letters(b, "RANCH", 0.26, (-0.01, y - 0.17, 1.79), C.plum, C.tomato, 0.09, (0.02, -0.03), (0, 0.6, 0))
    # the armadillo: banded shell, head on the left, tail on the right
    base = lambda u: 2.74 + f(u); n = 11; W2 = 1.05; shell = mix(C.dune, C.coral, 0.35)
    for i in range(n):
        t0, t1 = -1 + 2 * i / n, -1 + 2 * (i + 1) / n; hh = lambda t: 0.60 * math.sqrt(max(0, 1 - (t * 0.97) ** 2)) ** 0.9; c = [shell, mix(shell, C.mesa, 0.45)][i % 2]; x0, x1 = t0 * W2 - 0.015, t1 * W2 + 0.05; vs, fs = [], []; m1 = 7
        for x, h, r in ((x0, hh(t0), 0.96), (x1, hh(t1), 1.04)):
            for k in range(m1): a = math.pi * k / (m1 - 1); vs.append((x, y + 0.02 - math.cos(a) * (0.10 + 0.26 * h) * r, base(x) - 0.04 + math.sin(a) * (h * r + 0.05)))
        fs = [(m1 + k, m1 + k + 1, k + 1, k) for k in range(m1 - 1)] + [tuple(range(m1)), tuple(range(2 * m1 - 1, m1 - 1, -1))]; b.mesh(vs, fs, c)
    h = Vector((-1.16, y - 0.02, base(-1.2) + 0.20)); skin = mix(C.sand, C.pink, 0.25); b.lathe([(0.0, -0.16), (0.13, -0.12), (0.19, 0.0), (0.16, 0.14), (0.09, 0.30), (0.055, 0.42), (0, 0.45)], h, skin, (0, -100, 0), 10); b.ball(0.05, h + Vector((-0.45, 0, -0.08)), C.plum, 6, 5)
    for s in (1, -1): b.lathe([(0.02, 0), (0.06, 0.06), (0.05, 0.17), (0, 0.24)], h + Vector((0.02, s * 0.07, 0.12)), C.pink, (-s * 14, 6, 0), 7, scale=(0.6, 1, 1)); b.ball(0.032, h + Vector((-0.15, s * 0.145, 0.04)), C.ink, 6, 4)
    b.tube([(0.98, y, base(1.0) + 0.14), (1.28, y, base(1.28) + 0.10), (1.58, y, base(1.58) + 0.12), (1.82, y, base(1.8) + 0.30)], [0.12, 0.085, 0.055, 0.015], shell, 7, smooth_steps=2)
    for x in (-0.72, 0.66): b.ball(0.13, (x, y - 0.17, base(x) + 0.06), skin, 8, 5, (1.2, 1, 0.75))

    # ---- three dens: corrugated pipes that stick out of mounds
    for x, yy, t, c, nm, r in ((-1.74, 0.85, 15, C.tomato, "ROLY", 0.60), (0.0, 1.32, -2, C.mustard, "DOZER", 0.68), (1.74, 0.85, -16, C.teal, "PILL", 0.58)):
        M = _rotm(0, 0, t); o = Vector((x, yy, 0)); n0 = len(b.v); zc = 0.10; tin = shade(C.chrome, 0.25); prof = []; L = 1.30
        for i in range(8): d = L * i / 8; prof += [(r, d), (r + 0.06, d + L / 16)]
        prof = [(r - 0.07, 0.05), (r - 0.06, -0.04), (r + 0.10, -0.04), (r + 0.10, 0.12)] + prof[1:] + [(r, L)]; cl = [c, c, c] + [tin if i % 2 else shade(tin, -0.14) for i in range(len(prof))]
        n1 = len(b.v); fm = b.mark(); b.lathe(prof, (0, 0, 0), cl, seg=18, arc=212, mat=METAL); b.lathe([(r - 0.05, L), (r - 0.07, 0.05)], (0, 0, 0), [shade(C.iron, -0.2)], seg=18, arc=212, mat=METAL); flip(b, fm); b.lathe([(0, L - 0.25), (r, L - 0.25)][::-1], (0, 0, 0), C.ink, seg=14, arc=212)
        for i in range(n1, len(b.v)): q = b.v[i]; a = math.radians(-16); u, v2 = q.x * math.cos(a) - q.y * math.sin(a), q.x * math.sin(a) + q.y * math.cos(a); b.v[i] = o + M @ Vector((u, q.z - 0.75, v2 + zc))      # pipe axis along +Y, opening to the front
        k0 = len(b.v); dirt = mix(C.dirt, C.dune, 0.35); b.lathe([(0, 1.30), (0.45, 1.24), (r + 0.18, 1.0), (r + 0.40, 0.60), (r + 0.38, 0.22), (r + 0.22, 0.0), (r + 0.02, -0.12)], (0, 0, 0), [dirt, dirt, dirt, shade(dirt, 0.05), shade(dirt, 0.08), dirt], seg=16, arc=200)      # earth: wraps around the pipe like a collar, so the mouth stays open
        for i in range(k0, len(b.v)): q = b.v[i]; a = math.radians(-10); u, w = q.x * math.cos(a) - q.y * math.sin(a), q.x * math.sin(a) + q.y * math.cos(a); nn = noise.noise(q * 1.7 + o) * 0.12 * smooth(-0.2, 0.3, q.z); b.v[i] = o + M @ Vector((u * (1.12 + nn), q.z, w * (1 + nn) - 0.02))
        for i in range(5): a = math.radians(200 - 55 * i); tuft(b, o + M @ Vector((math.cos(a) * (r + 0.1) * 0.9, 0.45 + 0.15 * math.sin(i * 2), math.sin(math.radians(40 + 28 * i)) * (r + 0.36))) if i in (1, 2) else o + M @ Vector((math.cos(a) * (r + 0.42), 0.45 - 0.25 * (i % 2), 0.02)), 0.24)
        q = o + M @ Vector((0, -0.80, r + zc + 0.22)); wd = 0.20 * len(nm) + 0.16; b.box((wd, 0.07, 0.27), q, C.cream, (0, rnd.uniform(-5, 5), t), 0.025, mat=WOOD); letters(b, nm, 0.15, q + M @ Vector((0, -0.065, -0.075)), C.plum, C.ink, 0.03, rot=(0, 0, t)); beam(b, q + M @ Vector((0, 0.04, 0.02)), q + M @ Vector((0, 0.10, -0.25)), 0.1, 0.06, C.wood, X, 0.01)

    # ---- trough with a hand pump, hay, and the dirt mound that belongs to Margaret
    q = Vector((-2.12, -1.15, 0.05)); n0 = len(b.v); b.lathe([(0.30, 0), (0.36, 0.06), (0.40, 0.34), (0.44, 0.37), (0.44, 0.42), (0.38, 0.42), (0.35, 0.30)], (0, 0, 0), [C.steel, C.steel, C.chrome, C.chrome, C.chrome, C.iron], seg=16, mat=METAL); b.lathe([(0.37, 0.33), (0, 0.33)], (0, 0, 0), mix(C.sky, C.teal, 0.3), seg=16, mat=GLASS)
    for i in range(n0, len(b.v)): v = b.v[i]; v = Vector((v.x + (0.42 if v.x > 0.01 else -0.42 if v.x < -0.01 else 0), v.y * 0.9, v.z)); b.v[i] = q + _rotm(0, 0, 78) @ v
    p0 = q + Vector((-0.16, 0.95, 0)); b.lathe([(0.12, 0), (0.12, 0.05), (0.07, 0.09), (0.075, 0.62), (0.10, 0.64), (0.10, 0.74), (0.04, 0.82), (0, 0.82)], p0, C.tomato, seg=8, mat=METAL); b.tube([p0 + Vector((0.02, 0, 0.60)), p0 + Vector((0.05, -0.24, 0.62)), p0 + Vector((0.06, -0.28, 0.50))], 0.045, C.tomato, 6, mat=METAL); b.tube([p0 + Z * 0.80, p0 + Vector((0, 0.14, 0.86)), p0 + Vector((0, 0.44, 0.62))], 0.028, C.iron, 5, mat=METAL)
    q = Vector((1.95, -1.25, 0)); k0 = len(b.v); b.lathe([(0.92, 0), (0.80, 0.14), (0.58, 0.36), (0.36, 0.54), (0.15, 0.62), (0, 0.63)], (0, 0, 0), [C.dirt, shade(C.dirt, 0.06), mix(C.dirt, C.sand, 0.3), shade(C.dirt, 0.06), C.dirt], seg=14)
    for i in range(k0, len(b.v)): v = b.v[i]; b.v[i] = q + Vector((v.x, v.y * 0.85, v.z)) * (1 + 0.28 * noise.noise(v * 2.0 + q))
    for i in range(6): a = i * 1.1; b.ball(rnd.uniform(0.05, 0.10), q + Vector((math.cos(a) * 0.92, math.sin(a) * 0.80, 0.05)), jitter(C.dirt, 0.1), 6, 4, wobble=0.02)
    f0 = q + Vector((0.05, 0.05, 0.45)); beam(b, f0, f0 + Vector((0.03, 0, 0.78)), 0.07, 0.06, C.wood, X, 0.012); b.prism([(-0.62, -0.14), (0.60, -0.15), (0.72, 0.0), (0.60, 0.15), (-0.62, 0.14)], 0.06, f0 + Vector((0.02, -0.05, 0.62)), C.pink, (0, 3, 0), 0.02, WOOD); letters(b, "MARGARET", 0.135, f0 + Vector((0.0, -0.105, 0.55)), C.plum, C.ink, 0.03, rot=(0, 3, 0), width=1.06)
    b.box((0.62, 0.42, 0.36), (2.48, -0.22, 0.22), C.mustard, (0, 0, 24), 0.07, mat=ROPE, wobble=0.04)
    for s in (-0.16, 0.16): b.box((0.05, 0.45, 0.39), Vector((2.48, -0.22, 0.22)) + _rotm(0, 0, 24) @ Vector((s, 0, 0)), C.tomato, (0, 0, 24), 0.02, mat=ROPE)
    for x, yy in ((-2.6, -2.05), (2.62, 1.9), (-2.55, 2.1), (-1.3, 2.1), (2.62, -2.05), (1.0, 2.2)): tuft(b, Vector((x, yy, 0.03)), 0.3)
    weather(b, 0.5, 0.18)
    m.save(view=(-18, 22), zoom=1.35)


def tuft(p, at, h):
    for i in range(4):
        a = i * 1.7 + at.x * 3; d = Vector((math.cos(a), math.sin(a), 0)); c = jitter(C.sage if i % 2 else C.leaf, 0.1); s = Vector((-d.y, d.x, 0)) * h * 0.14; t = at + d * h * 0.55 + Z * h * rnd.uniform(0.8, 1.1); o = at + d * h * 0.1
        p.mesh([o - s, o + s, at + d * h * 0.3 + s * 0.9 + Z * h * 0.5, at + d * h * 0.3 - s * 0.9 + Z * h * 0.5, t, o + d * h * 0.16, at + d * h * 0.40 + Z * h * 0.42], [(1, 0, 3, 2), (2, 3, 4), (0, 5, 6, 3), (5, 1, 2, 6), (3, 6, 4), (6, 2, 4)], c)


if __name__ == "__main__":
    for fn in (yarn_barn, gift_shop, slack_shack, cattery, ranch):
        if wanted(fn.__name__): rnd.seed(fn.__name__); fn()                          # same boards every time, whatever else is built
