"""
Lost things, second half. Only defines things, `curios.py` is the file to run.
"""
from curios_a import *


# ---- tools ---------------------------------------------------------------------------------------------------------------
def patch(p, outline, centre, R, color, size=1.0, spin=0.0, at=(0, 0, 0), thick=0.006, grid=0.2, mat=PAINT, glow=0.0, squash=1.0):
    """A flat outline [(x, y), ...] (counter-clockwise, about -1..1) laid on a ball of radius R. centre = (degrees around, degrees up)."""
    d = polar(1, *centre); u = V((math.cos(math.radians(centre[0])), math.sin(math.radians(centre[0])), 0)); w = d.cross(u); c, s = math.cos(math.radians(spin)), math.sin(math.radians(spin)); u, w = u * c + w * s, w * c - u * s
    n = len(outline); pts = [V(q) for q in outline]; lo = [min(q[i] for q in outline) for i in (0, 1)]; hi = [max(q[i] for q in outline) for i in (0, 1)]
    inside = lambda q: sum((a.y > q.y) != (b.y > q.y) and q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x for a, b in zip(pts, pts[1:] + pts[:1])) % 2
    away = lambda q: min((q - a - (b - a) * min(1, max(0, (q - a).dot(b - a) / max((b - a).length_squared, 1e-9)))).length for a, b in zip(pts, pts[1:] + pts[:1]))
    extra = [V((lo[0] + grid * (i + 0.5 * (j % 2)), lo[1] + grid * j)) for i in range(int((hi[0] - lo[0]) / grid) + 2) for j in range(int((hi[1] - lo[1]) / grid) + 2)]; extra = [q for q in extra if inside(q) and away(q) > grid * 0.45]
    vs, _, fs = delaunay_2d_cdt([q.to_2d() for q in pts + extra], [], [list(range(n))], 1, 1e-6)[:3]; on = lambda q, r: V(at) + (d + (u * q[0] + w * q[1]) * size).normalized() * r
    V3 = [on(q, R + thick) for q in vs]; F = []
    for f in fs: a, b, c2 = (V3[k] for k in f[:3]); F.append(tuple(f) if (b - a).cross(c2 - a).dot(a - V(at)) > 0 else tuple(f)[::-1])
    p.mesh(V3, F, color, mat=mat, glow=glow); ring = [on(q, R + thick) for q in outline] + [on(q, R - 0.003) for q in outline]; p.mesh(ring, [(i + n, (i + 1) % n + n, (i + 1) % n, i) for i in range(n)], shade(color, -0.2), mat=mat, glow=glow)
    return [on(q, R + thick) for q in outline]


def ribbed(p, pts, r, color, seg=12, depth=0.16, smooth_steps=0, mat=PAINT, glow=0.0):
    """Tube with folds down its length, like a cactus."""
    t = sketch(); t.tube(pts, r, color, seg, False, mat, glow, smooth_steps)
    for i in range(0, len(t.v), seg):
        c = sum(t.v[i:i + seg], V((0, 0, 0))) / seg
        for k in range(1, seg, 2): t.v[i + k] = t.v[i + k].lerp(c, depth)
    return put(p, t)


# ---- the second twelve ---------------------------------------------------------------------------------------------------
def disco_ball():
    m = Model("curio_disco_ball", ground=False); p = m.part(); R, n, k = 0.23, 18, 11; rnd = random.Random(12); tones = [C.chrome, C.white, C.sky, shade(C.chrome, -0.15), mix(C.chrome, C.navy, 0.35), C.pink, C.sky, C.mint, mix(C.mustard, C.white, 0.25), C.steel, C.steel, mix(C.grape, C.pink, 0.5), mix(C.teal, C.sky, 0.5)]
    pt = lambda i, j, r: polar(r, 360 * i / n, -90 + 180 * j / k); core = C.plum; p.ball(R * 0.972, color=core, seg=n, rings=k, rot=(0, 0, -90))
    gone = {(1, 6), (2, 6), (1, 5), (n - 3, 4), (6, 7)}
    for j in range(1, k - 1):
        for i in range(n):
            if (i, j) in gone: continue
            q = [pt(i, j, R), pt(i + 1, j, R), pt(i + 1, j + 1, R), pt(i, j + 1, R)]; c = sum(q, V((0, 0, 0))) / 4; q = [x.lerp(c, 0.09) for x in q]; t = [rnd.uniform(-0.002, 0.004) for _ in range(4)]; nn = c.normalized()
            col = rnd.choice(tones); p.mesh([x + nn * (e + 0.003) for x, e in zip(q, t)], [(0, 1, 2, 3)], shade(col, rnd.uniform(-0.1, 0.12)), mat=METAL, glow=0.45 if rnd.random() < 0.1 else 0.0)
    for s in (-1, 1): p.lathe([(0.0, 0.002), (R * math.sin(math.pi / k) * 0.95, 0.0)][::-1] if s > 0 else [(R * math.sin(math.pi / k) * 0.95, 0.0), (0.0, 0.002)], (0, 0, s * R * math.cos(math.pi / k) * 1.005), C.steel, (0, 0, 0) if s > 0 else (180, 0, 0), n, METAL)
    e = pt(1.5, 5.3, R * 1.02); t = sketch(); t.box((0.062, 0.012, 0.056), color=C.chrome, bevel=0.003, mat=METAL); put(p, t, e + V((0.016, -0.012, -0.012)), (24, 38, 36))           # one tile hangs by the glue
    p.lathe([(0.07, 0.0), (0.072, 0.014), (0.05, 0.02), (0.046, 0.055), (0.0, 0.06)], (0, 0, R * 0.95), [C.brass, C.brass, C.brass, shade(C.brass, 0.15)], seg=12, mat=METAL)
    for i in range(3): p.tube([V((0, 0, R + 0.066 + i * 0.047)) + (V((math.cos(a) * 0.02, 0, math.sin(a) * 0.032)) if i % 2 else V((0, math.cos(a) * 0.02, math.sin(a) * 0.032))) for a in [2 * math.pi * x / 8 for x in range(8)]], 0.0085, C.chrome, 5, True, METAL)
    B = sketch(); B.ball(R, seg=n, rings=k); o = [B]; wrap(p, (0.04, 0, -0.1), (0.45, 0.15, 1), 0.0135, C.twine, of=o); wrap(p, (0.04, 0, -0.125), (0.25, 0.3, 1), 0.0135, C.twine_light, of=o); wrap(p, (0.14, 0, 0), (1, 0.1, -0.15), 0.0135, C.tomato, WOOL, of=o)
    d = polar(1, 30, -28); tail(p, hit(B, (0, 0, 0), d), d, 0.21, 0.0125, C.twine, seed=4); finish(m, (12, 10))


def globe():
    m = Model("curio_globe", ground=False); p = m.part(); R, O = 0.215, V((0, 0, 0.36)); G = sketch(); sea = C.teal; land = C.mustard; G.ball(R, color=sea, seg=22, rings=12)
    sock = [(-0.35, 1.0), (-0.4, 0.2), (-0.42, -0.1), (-0.95, -0.35), (-1.1, -0.65), (-0.95, -0.95), (-0.6, -1.0), (0.1, -0.75), (0.32, -0.4), (0.28, 0.2), (0.3, 1.0)][::1]
    tash = [(0, 0.22), (-0.3, 0.42), (-0.75, 0.2), (-1.05, 0.25), (-1.3, 0.55), (-1.25, 0.05), (-0.95, -0.28), (-0.45, -0.3), (0, 0.0), (0.45, -0.3), (0.95, -0.28), (1.25, 0.05), (1.3, 0.55), (1.05, 0.25), (0.75, 0.2), (0.3, 0.42)]
    mitt = [(-0.4, -1.0), (0.4, -1.0), (0.45, -0.25), (0.75, -0.1), (0.95, 0.25), (0.8, 0.42), (0.45, 0.25), (0.42, 0.7), (0.15, 1.0), (-0.2, 1.0), (-0.45, 0.7), (-0.5, 0.0)]
    duck = [(-1.0, 0.1), (-0.7, -0.5), (0.2, -0.6), (0.6, -0.3), (0.6, 0.1), (0.5, 0.3), (0.62, 0.42), (0.95, 0.4), (0.95, 0.55), (0.65, 0.65), (0.5, 0.85), (0.2, 0.85), (0.05, 0.6), (0.12, 0.25), (-0.3, 0.1), (-0.7, 0.2)]
    blob = lambda k, sd: [(math.cos(2 * math.pi * i / k) * (1 + 0.3 * math.sin(i * 2.3 + sd)), math.sin(2 * math.pi * i / k) * (1 + 0.25 * math.cos(i * 3.1 + sd))) for i in range(k)]
    patch(G, sock, (-9, 21), R, land, 0.5, 4, grid=0.42); patch(G, [(-0.36, 0.72), (0.31, 0.72), (0.31, 1.03), (-0.36, 1.03)], (-9, 21), R, C.tomato, 0.5, 4, grid=9, thick=0.0085); patch(G, [(-0.72, -0.24), (-0.97, -0.34), (-1.13, -0.65), (-0.97, -0.97), (-0.72, -1.0)], (-9, 21), R, C.cream, 0.5, 4, grid=9, thick=0.0085); patch(G, tash, (14, -36), R, C.coral, 0.44, 8, grid=0.4); patch(G, mitt, (86, 12), R, C.sage, 0.5, -14, grid=0.45); patch(G, duck, (190, 5), R, C.pink, 0.62, 5, grid=0.45); patch(G, blob(8, 1), (-70, -25), R, C.cactus, 0.3, grid=0.6); patch(G, blob(7, 4), (26, 40), R, C.sage, 0.11, grid=9); patch(G, blob(6, 2), (36, 33), R, C.sage, 0.07, grid=9); patch(G, blob(9, 3), (0, 90), R, C.white, 0.36, grid=0.7); patch(G, blob(8, 5), (250, 30), R, C.tomato, 0.35, grid=0.6)
    tr = tree_of(G); letters(G, "SEA", 0.035, (0, 0, -0.045), C.cream, (0, 0, -62), depth=0.003, onto=tr, flat=True, lift=0.003)
    letters(G, "MORE SEA", 0.029, (0, 0, 0.004), C.cream, (0, 0, 34), depth=0.003, onto=tr, flat=True, lift=0.003); body = sketch(); body.ball(R)
    d = polar(1, -7, 17); G.tube([d * R, d * (R + 0.075)], 0.005, C.chrome, 5, mat=METAL); G.ball(0.02, d * (R + 0.08), C.tomato, 8, 5)                           # the only place worth a pin
    for s in (-1, 1): G.lathe([(0.03, 0.0), (0.03, 0.02), (0.015, 0.032), (0.0, 0.034)], (0, 0, s * (R - 0.004)), C.brass, (0, 0, 0) if s > 0 else (180, 0, 0), 8, METAL)
    G.tube([(math.sin(a) * (R + 0.034), 0, math.cos(a) * (R + 0.034)) for a in [math.radians(-2 - 176 * i / 12) for i in range(13)]], [0.017] * 13, C.brass, 6, mat=METAL); put(p, G, O, (0, 20, 0))
    p.lathe([(0.0, 0.0), (0.15, 0.0), (0.165, 0.012), (0.16, 0.04), (0.11, 0.06), (0.05, 0.075), (0.036, 0.1), (0.05, 0.118), (0.0, 0.135)], (-0.05, 0, 0), [C.wood_dark, C.wood, C.wood_light, C.wood, C.wood, C.wood_dark, C.brass, C.brass], seg=16, mat=WOOD)
    p.paint(lambda w, n, c: mix(c, C.navy, 0.35 * max(0, -n.z)) if c == sea else c); B = sketch(); put(B, body, O); dusty(p, 0.0, 0.2, 0.2, 0.05, (C.cream,))
    wrap(p, O + V((0, 0.07, 0)), (0.35, 1, 0.3), 0.0135, C.twine, of=[B]); wrap(p, O + V((0, 0.1, 0)), (-0.2, 1, 0.1), 0.0135, C.twine_light, of=[B]); bind(p, (-0.05, 0, 0.098), (0.05, 0, 1), 2, 0.024, 0.013, 5, seed=3)
    tail(p, hit(p, (-0.05, 0, 0.098), (0.75, -0.65, 0)), (0.75, -0.65, 0), 0.16, 0.0125, C.twine, seed=4); finish(m, (10, 12))


def cuckoo_clock():
    m = Model("curio_cuckoo_clock", ground=False); p = m.part(); w, wd = C.wood, C.wood_dark; Z = 0.34
    body = [(-0.17, Z - 0.0), (0.17, Z - 0.0), (0.18, Z + 0.26), (0.0, Z + 0.43), (-0.18, Z + 0.26)]; p.prism(body, 0.19, (0, 0.02, 0), w, bevel=0.01, mat=WOOD)
    for i in range(4): p.box((0.33 + i * 0.004, 0.014, 0.012), (0, -0.078, Z + 0.055 + i * 0.06), wd, bevel=0, mat=WOOD)
    for s in (-1, 1):                                                      # roof: two slabs and three rows of shingles each
        t = sketch(); t.box((0.29, 0.31, 0.03), (0.13, 0, 0), C.teal_dark, bevel=0.007)
        for r in range(3):
            for k in range(5): t.box((0.105, 0.06, 0.022), (0.228 - r * 0.087, -0.132 + k * 0.066, 0.024 + r * 0.004), C.teal if (r + k) % 3 else mix(C.teal, C.mint, 0.45), (0, 7, 0), bevel=0)
        put(p, t, (0, 0.0, Z + 0.46), (0, 42, 0) if s > 0 else (0, 42, 180)); q = sketch()
        q.box((0.295, 0.022, 0.092), (0.137, -0.168, 0.002), C.mustard, bevel=0.006)
        for k in range(4): q.ball(0.02, (0.05 + k * 0.07, -0.168, -0.046), C.mustard, 5, 3, (1, 0.5, 1))
        if s > 0: put(p, q, (0, 0.0, Z + 0.46), (0, 42, 0))
        else: q.v = [V((-v.x, v.y, v.z)) for v in q.v]; q.f = [f[::-1] for f in q.f]; q.uv = [u[::-1] for u in q.uv]; put(p, q, (0, 0.0, Z + 0.46), (0, -42, 0))
    p.box((0.075, 0.37, 0.034), (0, 0, Z + 0.5), C.mustard, bevel=0.009); p.prism([(0.0, -0.062), (0.05, -0.012), (0.05, 0.016), (0.026, 0.034), (0.0, 0.02), (-0.026, 0.034), (-0.05, 0.016), (-0.05, -0.012)], 0.03, (0, -0.172, Z + 0.43), C.tomato, bevel=0.006); F = (0, -0.088, Z + 0.125); p.lathe([(0.122, 0.0), (0.128, 0.012), (0.118, 0.028), (0.1, 0.022), (0.024, 0.021), (0.0, 0.02)], F, [wd, C.mustard, C.mustard, C.cream, C.cream], (90, 0, 0), 16)
    for i in range(12): a = math.radians(30 * i); p.box((0.011 if i % 3 else 0.016, 0.006, 0.016 if i % 3 else 0.028), (math.sin(a) * 0.082, -0.1115, F[2] + math.cos(a) * 0.082), C.ink, (0, math.degrees(a), 0), bevel=0)
    for a, l, ww in ((-52, 0.06, 0.024), (118, 0.088, 0.018)): b = math.radians(a); p.box((ww, 0.006, l), (math.sin(b) * l * 0.42, -0.118, F[2] + math.cos(b) * l * 0.42), C.tomato, (0, a, 0), bevel=0)
    p.cyl(0.014, 0.012, (0, -0.112, F[2]), C.ink, (90, 0, 0), seg=7, bevel=0.003)
    D = Z + 0.318; p.prism([(-0.052, D - 0.052), (0.052, D - 0.052), (0.052, D + 0.02), (0.0, D + 0.055), (-0.052, D + 0.02)], 0.012, (0, -0.078, 0), C.ink, bevel=0)      # hatch, open since 1931
    for s in (-1, 1): p.box((0.05, 0.012, 0.085), (s * 0.072, -0.108, D - 0.014), C.tomato, (0, 0, s * 52), bevel=0.004); p.box((0.026, 0.014, 0.045), (s * 0.073, -0.109, D - 0.014), C.mustard, (0, 0, s * 52), bevel=0)
    n = 24; a0, a1 = V((0, -0.07, D - 0.01)), V((0.03, -0.3, D + 0.02)); sp = []
    for i in range(n + 1): t = i / n; c = a0.lerp(a1, t) + V((0, 0, -0.045 * math.sin(t * math.pi))); a = t * 2 * math.pi * 4; sp.append(c + V((math.cos(a) * 0.026, 0.0, math.sin(a) * 0.026)))
    p.tube(sp, 0.0065, C.chrome, 3, mat=METAL); b = a1 + V((0, -0.035, 0.012))                                                               # the bird
    p.ball(0.062, b, C.sky, 12, 8, (0.95, 1.1, 1)); p.ball(0.045, b + V((0, -0.028, -0.014)), C.cream, 9, 6, (0.95, 0.9, 0.95)); p.lathe([(0.026, 0.0), (0.018, 0.03), (0.0, 0.056)], b + V((0, -0.062, 0.012)), C.mustard, (97, 0, 0), 6)
    for s in (-1, 1): p.ball(0.018, b + V((s * 0.033, -0.048, 0.026)), C.white, 7, 4); p.ball(0.0095, b + V((s * 0.037 + 0.002, -0.062, 0.027 + s * 0.004)), C.ink, 5, 3); p.ball(0.036, b + V((s * 0.06, 0.012, -0.004)), mix(C.sky, C.teal, 0.5), 6, 4, (0.4, 1.1, 0.75), (-30, 0, s * 12))
    for k in (-1, 0, 1): p.tube([b + V((k * 0.008, 0.0, 0.055)), b + V((k * 0.022, 0.018, 0.098 - abs(k) * 0.012))], [0.009, 0.004], C.tomato, 4)
    for s in (-1, 1):                                                      # pine cones on chains, at different heights
        l = 0.14 if s > 0 else 0.22; p.tube([(s * 0.085, -0.02, Z + 0.01), (s * 0.085, -0.02, Z - l)], 0.006, C.brass, 4, mat=METAL); p.lathe([(0.0, 0.0), (0.02, 0.012), (0.034, 0.032), (0.028, 0.036), (0.04, 0.056), (0.032, 0.06), (0.034, 0.08), (0.0, 0.092)], (s * 0.085, -0.02, Z - l - 0.085), [wd, wd, w, wd, w, wd, w], seg=7, mat=WOOD)
    p.tube([(0, 0.0, Z + 0.01), (-0.035, 0.0, Z - 0.16)], 0.007, C.brass, 4, mat=METAL); p.lathe([(0.0, -0.012), (0.044, -0.008), (0.05, 0.0), (0.044, 0.008), (0.0, 0.012)], (-0.044, 0.0, Z - 0.2), C.brass, (90, 0, 0), 12, METAL)
    leaf = [(0.0, -0.06), (0.035, -0.03), (0.03, 0.0), (0.05, 0.02), (0.02, 0.035), (0.0, 0.075), (-0.02, 0.035), (-0.05, 0.02), (-0.03, 0.0), (-0.035, -0.03)]
    for s in (-1, 1): p.prism(leaf, 0.024, (s * 0.165, -0.085, Z + 0.045), C.cactus, (0, s * 140, 0), bevel=0); p.prism(leaf, 0.024, (s * 0.175, -0.088, Z + 0.2), C.leaf, (0, s * 30, 0), bevel=0, scale=0.8)
    p.ball(0.02, (0, -0.1, Z - 0.005), C.tomato, 7, 5); p.box((0.31, 0.2, 0.026), (0, 0.015, Z - 0.005), wd, bevel=0.006, mat=WOOD); dusty(p, 0.0, 0.5, 0.15, 0.07)
    B = sketch(); B.prism(body, 0.19, (0, 0.02, 0), w, bevel=0); bind(p, (0, 0, Z + 0.022), (0.08, 0, 1), 1, 0.03, 0.013, 4, seed=1); wrap(p, (0.14, 0, Z + 0.1), (1, 0.05, 0.1), 0.013, C.twine_light, of=[B])
    tail(p, hit(B, (0.13, 0, Z + 0.02), (0, -1, 0)), (0.2, -1, 0), 0.18, 0.0125, C.twine, seed=5, steps=5); finish(m, (24, 6))


def bathtub():
    m = Model("curio_bathtub", ground=False); p = m.part(); en = C.white; rings = []; T = sketch(); n = 18
    def ring(rx, ry, z, lip=0.0): return [V((q.x, q.y, z + lip * max(0, -q.x / rx) ** 2 * 1.0)) for q in oval(rx, ry, 0, n, 2.7)]
    rs = [ring(0.24, 0.11, 0.085), ring(0.32, 0.165, 0.1), ring(0.37, 0.195, 0.17, 0.02), ring(0.395, 0.212, 0.27, 0.07), ring(0.41, 0.225, 0.345, 0.1), ring(0.435, 0.25, 0.35, 0.105), ring(0.448, 0.262, 0.366, 0.107), ring(0.435, 0.25, 0.382, 0.107), ring(0.395, 0.21, 0.375, 0.105), ring(0.375, 0.195, 0.3, 0.07), ring(0.34, 0.17, 0.22, 0.02)]
    loft(T, rs, [C.teal] * 4 + [en] * 6); t2 = sketch(); put(p, T)

    for x, y in ((-0.25, -0.145), (0.25, -0.145), (-0.25, 0.145), (0.25, 0.145)):                                                                  # lion feet
        s = -1 if y < 0 else 1; p.tube([(x * 1.02, y * 0.95, 0.16), (x * 1.06, y * 1.22, 0.115), (x * 1.06, y * 1.16, 0.06), (x * 1.06, y * 1.2, 0.03)], [0.042, 0.036, 0.026, 0.034], C.brass, 7, mat=METAL)
        for k in (-1, 0, 1): p.ball(0.02, (x * 1.06 + k * 0.026, y * 1.2 + s * 0.028, 0.02), C.brass, 5, 3, (0.9, 1.3, 1), mat=METAL)
    rnd = random.Random(5)                                                 # foam
    for x, y, r, z in ((-0.26, 0.02, 0.12, 0.37), (-0.13, -0.09, 0.1, 0.38), (-0.12, 0.09, 0.11, 0.385), (0.02, -0.03, 0.12, 0.375), (0.1, 0.11, 0.095, 0.37), (0.16, -0.1, 0.1, 0.36), (0.25, 0.03, 0.1, 0.35), (-0.02, 0.13, 0.08, 0.39), (0.04, -0.15, 0.065, 0.375), (-0.25, -0.12, 0.07, 0.4), (-0.06, 0.0, 0.085, 0.45)): p.ball(r, (x, y, z), mix(C.white, rnd.choice([C.sky, C.pink, C.white, C.mint]), 0.4), 8, 5)
    for x, y, r, z in ((0.43, -0.2, 0.05, 0.37), (0.4, -0.26, 0.035, 0.3), (-0.2, -0.3, 0.032, 0.4)): p.ball(r, (x, y, z), mix(C.white, C.sky, 0.4), 7, 5)
    p.tube([(-0.11, -0.02, 0.44), (-0.12, -0.02, 0.62), (-0.11, -0.02, 0.69), (-0.06, -0.02, 0.735), (-0.005, -0.02, 0.715)], 0.023, C.tomato, 8, smooth_steps=1); p.lathe([(0.03, 0), (0.033, 0.02), (0.024, 0.03), (0.018, 0.02), (0.0, 0.0)], (-0.025, -0.02, 0.724), [C.cream, C.cream, C.cream, C.ink], (0, 112, 0), 8)      # somebody is still in there
    p.lathe([(0.0255, 0.0), (0.0275, 0.012), (0.0255, 0.024)], (-0.118, -0.02, 0.585), C.cream, seg=8)
    p.tube([(0.44, 0, 0.36), (0.44, 0, 0.46), (0.415, 0, 0.5), (0.36, 0, 0.5), (0.34, 0, 0.465)], [0.026, 0.024, 0.024, 0.024, 0.028], C.brass, 8, mat=METAL)                                                           # tap
    for s in (-1, 1):
        p.cyl(0.018, 0.05, (0.44, s * 0.085, 0.37), C.brass, seg=7, bevel=0, mat=METAL); p.ball(0.02, (0.44, s * 0.085, 0.43), C.tomato if s < 0 else C.sky, 7, 5)
        for a in (20, 110): p.tube([(0.44 + math.cos(math.radians(a)) * 0.046 * k, s * 0.085 + math.sin(math.radians(a)) * 0.046 * k, 0.425) for k in (-1, 1)], 0.0115, C.brass, 5, mat=METAL)
    p.tube([(0.44, -0.085, 0.395), (0.44, 0.085, 0.395)], 0.014, C.brass, 6, mat=METAL); dusty(p, 0.0, 0.3, 0.3, 0.03)
    wrap(p, (-0.02, 0, 0.2), (1, 0.06, 0.5), 0.0145, C.twine, of=[T]); wrap(p, (0.17, 0, 0.2), (1, -0.08, 0.16), 0.0145, C.twine_light, of=[T]); wrap(p, (0.2, 0, 0.2), (1, 0.1, 0.0), 0.0145, C.twine_dark, of=[T])
    tail(p, hit(T, (0.2, 0, 0.22), (0, -1, 0)), (0.1, -1, 0), 0.22, 0.0135, C.twine, seed=5); finish(m, (22, 20), 0.95)


def jukebox():
    m = Model("curio_jukebox", ground=False); p = m.part(); W, ZC = 0.27, 0.6; arch = lambda r, z0=0.0, k=12: [(r, z0)] + [(math.cos(math.pi * i / k) * r, ZC + math.sin(math.pi * i / k) * r) for i in range(k + 1)] + [(-r, z0)]
    ring = lambda y, r: [V((x, y, z)) for x, z in arch(r, 0.03)]; B = sketch(); loft(B, [ring(0.15, W - 0.02), ring(0.13, W), ring(-0.11, W), ring(-0.135, W - 0.025)], [C.plum, C.grape, C.plum]); put(p, B)
    p.box((0.6, 0.35, 0.07), (0, 0.0, 0.035), C.mustard, bevel=0.016); p.box((0.57, 0.33, 0.026), (0, 0, 0.082), C.wood_dark, bevel=0.006)
    hot1 = mix(C.tomato, C.coral, 0.45)
    for r, c, g, tr, z0 in ((0.232, hot1, 1.0, 0.0245, 0.1), (0.182, C.mustard, 0.9, 0.019, 0.39), (0.138, mix(C.teal, C.mint, 0.35), 1.0, 0.016, 0.39)): p.tube([(x, -0.142, z) for x, z in arch(r, z0, 10)], tr, c, 7, mat=NEON, glow=g)
    for s in (-1, 1):                                                      # chrome clamps on the glass tube
        for z in (0.12, 0.34, 0.58): p.lathe([(0.029, -0.014), (0.034, -0.01), (0.034, 0.01), (0.029, 0.014)], (s * 0.232, -0.142, z), C.chrome, seg=8, mat=METAL)
    p.box((0.085, 0.07, 0.07), (0, -0.14, ZC + 0.234), C.chrome, bevel=0.014, mat=METAL); p.prism([(0.05 * math.cos(math.radians(90 + 36 * i)) * (1 if i % 2 == 0 else 0.48), 0.05 * math.sin(math.radians(90 + 36 * i)) * (1 if i % 2 == 0 else 0.48)) for i in range(10)], 0.02, (0, -0.182, ZC + 0.234), C.bulb, bevel=0, mat=NEON, glow=1.0)
    p.prism(arch(0.125, 0.45, 8), 0.01, (0, -0.132, 0), C.ink, bevel=0)       # window, record, arm
    p.lathe([(0.1, 0.0), (0.1, 0.01), (0.037, 0.012), (0.036, 0.014), (0.0, 0.014)], (0.0, -0.137, ZC - 0.025), [C.ink, mix(C.ink, C.steel, 0.25), C.tomato, C.tomato], (90, 0, 0), 16); p.cyl(0.009, 0.01, (0, -0.148, ZC - 0.025), C.cream, (90, 0, 0), seg=6, bevel=0)
    p.lathe([(0.072, 0.0), (0.068, 0.002), (0.064, 0.0)], (0.0, -0.1488, ZC - 0.025), mix(C.ink, C.chrome, 0.55), (90, 0, 0), 14); p.tube([(0.1, -0.152, ZC + 0.07), (0.085, -0.16, ZC + 0.02), (0.045, -0.158, ZC - 0.015)], 0.008, C.chrome, 5, mat=METAL)
    p.box((0.41, 0.06, 0.085), (0, -0.14, 0.405), C.teal, bevel=0.01); p.box((0.385, 0.01, 0.062), (0, -0.17, 0.405), C.cream, bevel=0, mat=NEON, glow=0.35); letters(p, "HUMS", 0.046, (0, -0.1755, 0.382), C.tomato, depth=0.01, spacing=1.12)
    for i in range(8): p.box((0.034, 0.03, 0.022), (-0.15 + i * 0.043, -0.15, 0.342), [C.cream, C.tomato, C.cream, C.cream, C.mustard, C.cream, C.tomato, C.cream][i], (-20, 0, 0), bevel=0.004)
    p.box((0.4, 0.03, 0.205), (0, -0.126, 0.21), shade(C.teal, -0.3), bevel=0.006)                                                         # grille with a rising sun
    for i in range(7): a = math.radians(-66 + 22 * i); L = 0.165 if abs(i - 3) < 2 else 0.18; p.box((0.018, 0.018, L), (math.sin(a) * L * 0.55, -0.145, 0.125 + math.cos(a) * L * 0.52), C.brass, (0, math.degrees(a), 0), bevel=0, mat=METAL)
    p.prism([(math.cos(math.pi * i / 8) * 0.062, 0.112 + math.sin(math.pi * i / 8) * 0.062) for i in range(9)], 0.03, (0, -0.146, 0), C.mustard, bevel=0.006); p.box((0.34, 0.016, 0.3), (0, 0.152, 0.33), C.wood_dark, bevel=0.005, mat=WOOD)                                                                      # service hatch
    for i in range(5): p.box((0.28, 0.014, 0.022), (0, 0.163, 0.23 + i * 0.05), C.wood, (28, 0, 0), bevel=0, mat=WOOD)
    p.lathe([(0.05, 0.0), (0.05, 0.012), (0.0, 0.014)], (0, 0.15, ZC), C.brass, (-90, 0, 0), 10, METAL); hot = (hot1, C.mustard, C.cream, C.bulb); dusty(p, 0.0, 0.3, 0.18, 0.04, hot)
    bind(p, (0, 0, 0.14), (0.1, 0, 1), 2, 0.03, 0.0145, 5, seed=4); wrap(p, (0.215, 0, 0.6), (1, 0.05, 0.35), 0.0145, C.twine_light, of=[B])
    tail(p, hit(p, (0.17, 0, 0.13), (0, -1, 0)), (0.2, -1, 0), 0.2, 0.0135, C.twine, seed=5); finish(m, (18, 8))


def wedding_cake():
    m = Model("curio_wedding_cake", ground=False, ao=0.5); p = m.part(); st = mix(C.concrete, C.cream, 0.6); ic = mix(C.concrete, C.white, 0.8); gap0, gap1 = -78, -38        # the missing slice, in degrees from +X
    def tier(r, z, h, n, k, cut=None):
        def warp(t, f):
            for q in t.v: a = math.atan2(q.y, q.x); e = f(a, q); q.x *= e[0]; q.y *= e[0]; q.z += e[1]
        arc = 360 - (cut[1] - cut[0]) if cut else 360; rot = (0, 0, cut[1]) if cut else (0, 0, 0)
        p.lathe([(r * 0.985, z), (r, z + 0.01), (r, z + h - 0.015), (r - 0.015, z + h), (0.0, z + h + 0.002)], color=[st, st, ic, ic], seg=n, arc=arc, rot=rot)
        t = sketch(); t.lathe([(r * 0.99, z + h - 0.06), (r + 0.009, z + h - 0.05), (r + 0.014, z + h - 0.012), (r, z + h + 0.008), (r - 0.08, z + h + 0.004)], color=ic, seg=n, arc=arc, rot=rot)
        for q in t.v:                                                      # icing that ran and then turned to stone
            if q.z < z + h - 0.03: q.z -= 0.022 * (0.5 + 0.5 * math.cos(math.atan2(q.y, q.x) * k)) - 0.004
        put(p, t); t = sketch(); t.lathe([(r - 0.005, z - 0.004), (r + 0.024, z + 0.006), (r + 0.024, z + 0.022), (r - 0.004, z + 0.034)], color=ic, seg=n, arc=arc, rot=rot); warp(t, lambda a, q: (1 + 0.035 * math.cos(a * n / 2), 0)); put(p, t)
        if cut:
            for a, sg in ((cut[0], 1), (cut[1], -1)):
                c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); xs = [0.0, r * 0.5, r + 0.012]; zs = [z, z + h * 0.27, z + h * 0.36, z + h * 0.6, z + h * 0.69, z + h]; vv = [V((c * x, s * x, zz)) for zz in zs for x in xs]; ff = []; cc = []
                for j in range(5):
                    for i in range(2): e = j * 3 + i; f = (e, e + 1, e + 4, e + 3); ff.append(f if sg > 0 else f[::-1]); cc.append([mix(C.mesa_dark, C.concrete, 0.3), mix(C.pink, C.concrete, 0.35)][j % 2])
                p.mesh(vv, ff, cc)
    p.lathe([(0.0, 0.0), (0.27, 0.0), (0.32, 0.012), (0.325, 0.024), (0.28, 0.026), (0.0, 0.024)], color=C.brass, seg=16, mat=METAL)
    tier(0.255, 0.028, 0.165, 20, 10, (gap0, gap1)); tier(0.18, 0.193, 0.135, 18, 9); tier(0.11, 0.328, 0.11, 14, 7); T = sketch(); T.cyl(0.275, 0.17, (0, 0, 0.03), seg=20, bevel=0); T2 = sketch(); T2.cyl(0.19, 0.14, (0, 0, 0.19), seg=20, bevel=0)
    cy = sketch(); cy.cyl(0.2555, 0.2, (0, 0, 0), seg=48, bevel=0); letters(p, "1962", 0.062, (0, 0, 0.066), C.teal_dark, (0, 0, -15), depth=0.012, onto=tree_of(cy), spacing=1.05)
    for a, z, r in ((20, 0.255, 0.18), (-60, 0.25, 0.18), (-25, 0.25, 0.18), (-97, 0.255, 0.18)):                                        # sugar roses, hard as gravel
        b = math.radians(a); p.ball(0.027, (math.cos(b) * r, math.sin(b) * r, z), mix(C.pink, C.concrete, 0.25), 6, 4, rot=(a, 40, 0))
    def crack(r, a, z, pts, w=0.0075):
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]): P = [V((math.sin(math.radians(a + x / r * 57)) * (r + 0.0035), -math.cos(math.radians(a + x / r * 57)) * (r + 0.0035), z + y)) for x, y in ((x0 - w, y0), (x0 + w, y0), (x1 + w, y1), (x1 - w, y1))]; p.mesh(P, [(0, 1, 2, 3) if y1 > y0 else (3, 2, 1, 0)], C.ink)
    crack(0.18, 8, 0.2, [(0, 0.03), (0.018, 0.052), (-0.004, 0.07), (0.012, 0.085)]); crack(0.11, -22, 0.33, [(0, 0.028), (-0.016, 0.045), (0.004, 0.062)], 0.006); crack(0.255, -62, 0.03, [(0, 0.03), (0.02, 0.06), (-0.006, 0.085), (0.02, 0.115)])
    t = sketch()                                                  # nobody ever got further than one slice. the fork is still there
    t.tube([(0, 0, 0.03), (0, 0, 0.1), (0.018, 0, 0.16), (0.05, 0, 0.2)], [0.008, 0.008, 0.01, 0.015], C.chrome, 6, mat=METAL); t.box((0.014, 0.052, 0.018), (0, 0, 0.03), C.chrome, bevel=0, mat=METAL)
    for k in (-1, 0, 1): t.box((0.011, 0.011, 0.05), (0, k * 0.02, 0.0), C.chrome, bevel=0, mat=METAL)
    put(p, t, V((0.135, -0.075, 0.345)), (12, 38, -25)); zt = 0.438
    for s in (-1, 1):                                                      # the couple
        x = s * 0.042; sk = mix(C.coral, C.cream, 0.5)
        if s < 0: p.lathe([(0.0, 0), (0.05, 0.0), (0.052, 0.01), (0.03, 0.05), (0.018, 0.075), (0.025, 0.1), (0.0, 0.112)], (x, 0, zt), C.white, seg=10); p.lathe([(0.04, -0.06), (0.036, 0.0), (0.024, 0.022), (0.0, 0.03)], (x, 0.008, zt + 0.145), C.white, seg=8, scale=(1, 0.9, 1)); 
        else: p.box((0.048, 0.036, 0.052), (x, 0, zt + 0.026), C.ink, bevel=0.008); p.box((0.06, 0.04, 0.062), (x, 0, zt + 0.078), C.ink, bevel=0.012); p.box((0.02, 0.006, 0.036), (x, -0.021, zt + 0.084), C.white, bevel=0); p.lathe([(0.036, 0.0), (0.036, 0.006), (0.024, 0.008), (0.023, 0.04), (0.0, 0.041)], (x, 0, zt + 0.16), C.ink, (0, 8, 0), seg=9)
        p.ball(0.029, (x, -0.004 if s > 0 else -0.012, zt + 0.136), sk, 9, 6)
        for e in (-1, 1): p.ball(0.0045, (x + e * 0.0105, -0.032 if s > 0 else -0.04, zt + 0.139), C.ink, 5, 3)
        p.tube([(x - s * 0.02, -0.006, zt + 0.095), (0.0, -0.022, zt + 0.058)], [0.011, 0.01], C.white if s < 0 else C.ink, 5); p.tube([(x + s * 0.024, 0, zt + 0.095), (x + s * 0.043, -0.008, zt + 0.05)], [0.011, 0.01], C.white if s < 0 else C.ink, 5)
    p.ball(0.014, (0, -0.024, zt + 0.055), mix(C.coral, C.cream, 0.5), 6, 4); p.ball(0.022, (-0.088, -0.012, zt + 0.05), mix(C.coral, C.pink, 0.4), 6, 4)
    p.paint(lambda w, n, c: mix(c, C.sage, 0.4 * max(0, min(1, noise.noise(w * 8 + V((3, 1, 7))) * 2.5 - 0.1))) if c in (st, ic) else c); dusty(p, 0.0, 0.3, 0.2, 0.06)
    wrap(p, (-0.13, 0, 0.1), (1, -0.45, 0.2), 0.0135, C.twine, of=[T]); wrap(p, (0, 0, 0.36), (0.1, 0.1, 1), 0.0135, C.twine_light)
    S = hit(p, (0, 0, 0.36), (-0.6, -0.8, 0)); tail(p, S, (-0.6, -0.8, 0), 0.19, 0.0125, C.twine, seed=7); finish(m, (10, 16))


def mailbox():
    m = Model("curio_mailbox", ground=False); p = m.part(); bl = C.sky; bl = mix(C.teal, C.sky, 0.55); Z = 0.52; L = 0.27
    tun = lambda x, k, zc=0.12: [V((x, yy * k, Z + zc + (zz - zc) * k)) for yy, zz in [(-0.12, 0.0), (0.12, 0.0), (0.135, 0.02), (0.135, 0.13)] + [(math.cos(math.pi * i / 8) * 0.135, 0.14 + math.sin(math.pi * i / 8) * 0.13) for i in range(1, 8)] + [(-0.135, 0.13), (-0.135, 0.02)]]
    xs = [(-L - 0.015, 0.9), (-L, 1.0), (-0.13, 1.0), (0.0, 1.0), (0.13, 1.0), (L, 1.0), (L + 0.012, 1.03), (L + 0.024, 1.03), (L + 0.024, 0.93), (0.05, 0.9), (0.04, 0.5)]
    B = sketch(); loft(B, [tun(*x) for x in xs], [bl, bl, bl, bl, bl, C.chrome, C.chrome, C.chrome, C.ink, C.ink])
    for q in B.v:                                                          # a baseball bat happened to it
        d = (q - V((-0.02, -0.03, Z + 0.3))).length
        if q.z > Z + 0.12 and q.x < 0.2: q.z -= 0.055 * max(0, 1 - d / 0.17)
    put(p, B); p.box((0.5, 0.25, 0.03), (0, 0, Z - 0.012), C.wood, bevel=0.006, mat=WOOD)
    q = sketch(); out = [(y, z) for _, y, z in [(0, *t[1:]) for t in tun(0, 1.02)]]; q.prism([(a, b - Z) for a, b in out], 0.018, color=bl, bevel=0.005); q.box((0.05, 0.03, 0.02), (0, -0.016, 0.235), C.chrome, bevel=0.005, mat=METAL); put(p, q, (L + 0.03, 0, Z + 0.004), (101, 0, 90))      # door hangs open
    for i, (a, b, c) in enumerate(((0.085, 4, C.cream), (0.115, -9, C.pink), (0.15, 7, C.white))):                                    # forty years of post
        t = sketch(); t.box((0.2, 0.15, 0.012), color=c, bevel=0); t.mesh([(-0.1, -0.0751, 0.0075), (0.1, -0.0751, 0.0075), (0, 0.015, 0.0075), (-0.1, 0.075, 0.0064), (0.1, 0.075, 0.0064)], [(0, 1, 2)], shade(c, -0.14)); t.box((0.028, 0.024, 0.004), (0.074, 0.05, 0.008), C.tomato if i else C.teal, bevel=0); put(p, t, (L + 0.03 + i * 0.02, 0.0 + i * 0.012, Z + 0.03 + i * 0.05 + 0.02), (0, 12 + 9 * i, b))
    p.cyl(0.018, 0.02, (-0.145, -0.13, Z + 0.1), C.chrome, (90, 0, 0), seg=7, bevel=0, mat=METAL); p.box((0.022, 0.012, 0.2), (-0.145, -0.152, Z + 0.2), C.tomato, (0, -6, 0), bevel=0); p.box((0.1, 0.014, 0.07), (-0.117, -0.152, Z + 0.285), C.tomato, (0, -6, 0), bevel=0.005)
    letters(p, "LOOMIS", 0.064, (0.068, 0, Z + 0.035), C.cream, depth=0.009, onto=tree_of(B))
    p.box((0.075, 0.075, 0.44), (0.0, 0, Z - 0.235), C.wood_light, (0, 2, 0), bevel=0.01, mat=WOOD); p.box((0.06, 0.06, 0.2), (0.085, 0.0, Z - 0.1), C.wood_light, (0, 42, 0), bevel=0.008, mat=WOOD)
    for x, y, h in ((-0.022, -0.02, 0.07), (0.012, -0.02, 0.11), (-0.01, 0.02, 0.09), (0.024, 0.018, 0.055)): p.lathe([(0.0, -h), (0.021, 0.0)], (x - 0.008, y, Z - 0.452), C.twine_light, seg=4, mat=WOOD)                         # snapped, not sawn
    dusty(p, 0.05, 0.5, 0.25, 0.07); wrap(p, (-0.225, 0, Z + 0.12), (1, 0.06, 0.08), 0.0135, C.twine, of=[B]); wrap(p, (-0.23, 0, Z + 0.12), (1, -0.08, -0.1), 0.0135, C.twine_light, of=[B]); bind(p, (0, 0, Z - 0.27), (0.1, 0, 1), 3, 0.026, 0.0135, 8, seed=3)
    tail(p, hit(p, (0, 0, Z - 0.27), (-0.6, -0.8, 0)), (-0.7, -0.7, 0), 0.22, 0.013, C.twine, seed=3); finish(m, (26, 12))


def canoe():
    m = Model("curio_canoe", ground=False); p = m.part(); H = sketch(); N = 12; L = 0.55; sec = []; rd, wl = C.tomato, C.wood_light
    def half(t): return 0.165 * max(0.0, 1 - abs(t) ** 2.3) ** 0.8 + 0.004
    sheer = lambda t: 0.2 + 0.1 * abs(t) ** 3; keel = lambda t: 0.012 + 0.07 * abs(t) ** 5
    for i in range(N + 1):
        t = -1 + 2 * i / N; w, top, bot = half(t), sheer(t), keel(t); x = t * L; r = []
        ang = [(-1, 1), (-1.04, 0.72), (-0.97, 0.36), (-0.6, 0.05), (0, 0), (0.6, 0.05), (0.97, 0.36), (1.04, 0.72), (1, 1)]
        for a, b in ang: r.append(V((x * (1 - 0.05 * (1 - b) * abs(t) ** 4), a * w, bot + (top - bot) * b)))
        for a, b in ((0.86, 1), (0.84, 0.5), (0.55, 0.16), (-0.55, 0.16), (-0.84, 0.5), (-0.86, 1)): r.append(V((x * 0.965, a * max(w - 0.004, 0.002), bot + (top - bot) * b)))
        sec.append(r)
    loft(H, [r for r in sec], rd); n = len(sec[0])
    for j in range(N):
        for i in range(n): H.fc[j * n + i] = C.cream if i in (0, 7) else rd if i < 8 else wl if i != 8 and i != n - 1 else C.wood; H.fx[j * n + i] = (0.0, PAINT if i < 8 else WOOD)
    put(p, H)
    for s in (-1, 1): p.tube([(-1 * L + 2 * L * i / N, s * half(-1 + 2 * i / N) * 0.95, sheer(-1 + 2 * i / N) + 0.004) for i in range(N + 1)], 0.0125, C.wood, 5, mat=WOOD)
    for s in (-1, 1): p.tube([(s * L * 0.99, 0, sheer(1) + 0.02), (s * L * 1.02, 0, 0.2), (s * L * 0.97, 0, 0.09), (s * L * 0.8, 0, 0.032)], 0.0155, C.wood, 5, mat=WOOD); p.box((0.05, 2 * half(0.45) * 0.9, 0.016), (s * 0.23, 0, 0.165), C.wood, bevel=0.004, mat=WOOD); p.prism([(0.0, 0.0), (0.13, -0.034), (0.13, 0.034)][::1], 0.01, (s * 0.4, 0, sheer(0.8) - 0.004), C.wood, (90, 0, 0 if s < 0 else 180), bevel=0)
    for k in range(5):                                                     # ribs
        t = -0.5 + 0.25 * k; w, top, bot = half(t), sheer(t), keel(t); p.tube([(t * L, a * (w - 0.004), bot + (top - bot) * b) for a, b in ((-0.82, 0.95), (-0.82, 0.5), (-0.53, 0.18), (0.53, 0.18), (0.82, 0.5), (0.82, 0.95))], 0.009, C.wood, 4, mat=WOOD)
    q = sketch(); q.tube([(-0.36, 0, 0), (0.2, 0, 0)], 0.014, C.wood_light, 6, mat=WOOD); loft(q, [[V((x, w * a, 0.013 * b)) for a, b in ((-1, 0), (-0.5, -1), (0.5, -1), (1, 0), (0.5, 1), (-0.5, 1))] for x, w in ((0.17, 0.016), (0.22, 0.044), (0.32, 0.056), (0.39, 0.04), (0.41, 0.015))], [C.mustard, C.mustard, C.tomato, C.tomato], mat=WOOD)
    for i in range(1): q.tube([(-0.375, -0.034, 0), (-0.375, 0.034, 0)], 0.014, C.wood_light, 6, mat=WOOD)
    put(p, q, (0.02, 0.0, 0.232), (0, -2, 21))                              # the paddle
    letters(p, "DRY RUN", 0.07, (0.005, 0, 0.078), C.cream, depth=0.008, onto=tree_of(H), spacing=1.06)
    cen = V((-0.4, -0.085, 0.14)); tr = tree_of(H)
    for a in (45, -45):                                                    # two plasters over the leak
        t = sketch(); t.mesh([(x, 0, z) for z in (-0.016, 0.016) for x in (-0.05, -0.018, 0.018, 0.05)], [(i, i + 1, i + 5, i + 4) for i in range(3)], [C.twine_light, C.cream, C.twine_light]); M = rotm((0, a, 0)); t.v = [M @ v for v in t.v]
        for v in t.v:
            h = tr.ray_cast(V((v.x - 0.36, -1, v.z + 0.15)), V((0, 1, 0)));
            if h[0] is not None: v.xyz = h[0] + V((0, -0.006 - 0.002 * (a < 0), 0))
        put(p, t)
    dusty(p, 0.0, 0.2, 0.22, 0.05); wrap(p, (-0.3, 0, 0.1), (1, 0.1, 0.04), 0.0135, C.twine); wrap(p, (0.3, 0, 0.1), (1, 0.12, -0.12), 0.0135, C.twine); wrap(p, (0.325, 0, 0.1), (1, -0.1, 0.1), 0.0135, C.twine_light)
    tail(p, hit(p, (0.31, 0, 0.12), (0, -1, 0)), (0.2, -1, 0), 0.19, 0.013, C.twine, seed=2); finish(m, (20, 24), 1.1)


def space_helmet():
    m = Model("curio_space_helmet", ground=False); p = m.part(); R = 0.215; O = V((0, 0, 0.22)); B = sketch(); B.ball(R, O, C.white, 22, 13); put(p, B)
    rr = lambda w, h, k: [(math.copysign(abs(math.cos(a)) ** 0.62, math.cos(a)) * w, math.copysign(abs(math.sin(a)) ** 0.62, math.sin(a)) * h) for a in [2 * math.pi * i / k for i in range(k)]]
    vis = mix(C.mustard, C.dune, 0.25); G = sketch(); edge = patch(G, rr(0.95, 0.62, 18), (0, 4), R, vis, 1.0, at=O, thick=0.012, grid=0.3, mat=METAL); put(p, G); p.tube(edge, 0.019, C.chrome, 6, True, METAL); p.tube([O + (q - O) * 1.0 + (q - O).normalized() * -0.006 + V((0, 0, 0)) + ((q - O) - V((0, (q - O).y, 0))) * 0.11 for q in edge], 0.013, C.tomato, 5, True)
    def glint(w, n, c):                                                    # the desert, painted into the gold
        if c != vis: return c
        d = w - O; c = mix(c, C.mesa_dark, 0.75) if d.z < -0.015 + 0.01 * math.sin(d.x * 30) else mix(C.bulb, mix(C.mustard, C.tomato, 0.2), min(1, max(0, d.z / 0.11))); return c
    p.paint(glint); tr = tree_of(p)
    for k, (a, b, l, s0) in enumerate(((0, 0, 0.055, 1), (0, 0, 0.055, -1))):                                                         # a plaster will hold
        t = sketch(); t.mesh([(x, 0, z) for z in (-0.017, 0.017) for x in (-l, -0.02, 0.02, l)], [(i, i + 1, i + 5, i + 4) for i in range(3)], [C.pink, C.cream, C.pink]); M = rotm((0, 38 * s0 + 8, 0)); t.v = [M @ v for v in t.v]
        for v in t.v:
            h = tr.ray_cast(V((v.x - 0.1, -1, v.z + O.z + 0.075)), V((0, 1, 0)))
            if h[0] is not None: v.xyz = h[0] + V((0, -0.005 - 0.002 * k, 0))
        put(p, t)
    for s in (-1, 1):                                                      # ears
        p.lathe([(0.078, 0.0), (0.084, 0.012), (0.08, 0.05), (0.055, 0.06), (0.05, 0.072), (0.0, 0.074)], O + V((s * (R - 0.028), 0.015, -0.01)), [C.teal, C.teal, C.teal, C.mustard, C.mustard], (0, 90 * s, 0), 12)
    a0 = O + V((R + 0.02, 0.02, 0.03)); p.tube([a0, a0 + V((0.03, 0.01, 0.1)), a0 + V((0.01, 0.015, 0.2))], [0.012, 0.009, 0.007], C.chrome, 6, mat=METAL); p.ball(0.03, a0 + V((0.01, 0.015, 0.215)), C.tomato, 8, 6, mat=NEON, glow=0.8)
    for s in (-1, 1):                                                      # racing stripe over the top
        st = [O + V((s * 0.026 + e, 0, 0)) + V((0, -math.cos(a) * (R + 0.004), math.sin(a) * (R + 0.004))) for a in [math.radians(48 + 120 * i / 8) for i in range(9)] for e in (-0.015, 0.015)]; p.mesh(st, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(8)], C.tomato if s < 0 else C.teal)
    p.lathe([(0.135, 0.0), (0.175, 0.0), (0.186, 0.012), (0.186, 0.03), (0.17, 0.038), (0.17, 0.052), (0.178, 0.06), (0.172, 0.085), (0.14, 0.1)], color=[C.ink, C.chrome, C.chrome, C.chrome, C.steel, C.cream, C.cream, C.cream], seg=20, mat=METAL); p.cyl(0.135, 0.01, (0, 0, 0.004), C.ink, seg=14, bevel=0)
    for a in (-42, 42): d = polar(1, a); p.cyl(0.024, 0.035, d * 0.17 + V((0, 0, 0.03)), C.tomato, aim(d), 0.02, 8, 0.005)
    t = sketch(); t.cyl(0.046, 0.01, color=C.teal, seg=12, bevel=0.003); t.prism([(0.034 * math.cos(math.radians(90 + 36 * i)) * (1 if i % 2 == 0 else 0.45), 0.034 * math.sin(math.radians(90 + 36 * i)) * (1 if i % 2 == 0 else 0.45)) for i in range(10)], 0.008, (0, 0, 0.012), C.mustard, (-90, 0, 0), bevel=0); d = polar(1, 46, 46); put(p, t, O + d * (R - 0.004), aim(d))       # mission patch: a ball of twine
    dusty(p, 0.0, 0.2, 0.2, 0.05, (vis,)); wrap(p, O + V((0, 0, -0.145)), (0.05, 0.03, 1), 0.0135, C.twine, of=[B]); wrap(p, O + V((0, 0.085, 0)), (0.2, 1, 0.25), 0.0135, C.twine_light, of=[B]); wrap(p, O + V((-0.02, 0.06, 0)), (-0.35, 1, 0.2), 0.0135, C.twine, of=[B])
    tail(p, hit(p, (0, 0, 0.073), (0.35, -0.9, 0)), (0.35, -0.9, 0), 0.15, 0.0125, C.twine, seed=6); finish(m, (16, 12))


def cactus_lamp():
    m = Model("curio_cactus_lamp", ground=False); p = m.part(); gr = mix(C.cactus, rgb("#6FE08A"), 0.4); g = 0.35
    p.lathe([(0.0, 0.0), (0.095, 0.0), (0.105, 0.01), (0.125, 0.12), (0.14, 0.124), (0.142, 0.16), (0.124, 0.164), (0.118, 0.145), (0.0, 0.15)], color=[C.mesa, C.mesa, C.mesa, C.coral, C.coral, C.coral, C.mesa_dark, C.sand], seg=16)
    for a in range(8): b = math.radians(45 * a); p.prism([(-0.02, 0), (0.02, 0), (0, 0.04)], 0.012, (math.sin(b) * 0.1165, -math.cos(b) * 0.1165, 0.045), C.mustard, (0, 0, 45 * a), bevel=0)
    ribbed(p, [(0, 0, 0.14), (0, 0, 0.22), (0, 0, 0.34), (0, 0, 0.44), (0, 0, 0.5), (0, 0, 0.535)], [0.072, 0.084, 0.086, 0.08, 0.062, 0.03], gr, 16, mat=NEON, glow=g)
    ribbed(p, [(0.06, 0, 0.27), (0.13, -0.005, 0.265), (0.17, -0.01, 0.3), (0.178, -0.01, 0.37), (0.178, -0.01, 0.41), (0.178, -0.01, 0.43)], [0.036, 0.038, 0.04, 0.04, 0.032, 0.014], gr, 10, mat=NEON, glow=g, smooth_steps=1)
    ribbed(p, [(-0.06, 0, 0.35), (-0.12, -0.01, 0.345), (-0.155, -0.015, 0.375), (-0.16, -0.015, 0.45), (-0.16, -0.015, 0.49), (-0.16, -0.015, 0.508)], [0.034, 0.036, 0.037, 0.036, 0.028, 0.012], gr, 10, mat=NEON, glow=g)
    for c, r, zs in (((0, 0), 0.085, (0.2, 0.25, 0.3, 0.35, 0.4, 0.45)), ((0.178, -0.01), 0.041, (0.33, 0.375)), ((-0.16, -0.015), 0.037, (0.41, 0.455))):                                     # prickles
        for j, z in enumerate(zs):
            for k in range(6 if r > 0.05 else 4): a = math.radians((60 if r > 0.05 else 90) * k + (30 if j % 2 else 0)); d = V((math.sin(a), -math.cos(a), 0.15)); b = V((c[0], c[1], z)) + d * r * 0.95; p.lathe([(0.007, 0.0), (0.0, 0.028)], b, C.cream, aim(d), 3)
    for k in range(5): a = math.radians(72 * k); p.ball(0.02, (0.178 + math.cos(a) * 0.022, -0.01 + math.sin(a) * 0.022, 0.437), C.pink, 5, 3, (1, 1, 0.7))
    p.ball(0.014, (0.178, -0.01, 0.45), C.mustard, 6, 4); hot = mix(C.bulb, C.dune, 0.25); t = sketch()                                                                                  # the shade, worn like a hat
    n = 16; t.lathe([(0.2, 0.0), (0.172, 0.07), (0.144, 0.14), (0.115, 0.2)], color=hot, seg=n, mat=NEON, glow=0.7); t.lathe([(0.108, 0.2), (0.19, 0.004)], color=C.bulb, seg=n, mat=NEON, glow=0.85)
    for i in range(len(t.f)):
        if i % n % 4 == 0 and i < n * 3: t.fc[i] = C.coral; t.fx[i] = (0.55, NEON)
    for r, z in ((0.201, 0.0), (0.114, 0.2)): t.tube(ringpts(r, n if r > 0.15 else 14, z), 0.0115, C.tomato, 5, True)
    for q in ringpts(0.202, 10, -0.024): t.ball(0.0195, q, C.mustard, 5, 3, mat=WOOL)
    t.ball(0.018, (0, 0, 0.225), C.brass, 7, 5, mat=METAL); t.tube([(0, 0, 0.205), (0.11, 0, 0.2)], 0.006, C.brass, 4, mat=METAL); t.tube([(0, 0, 0.205), (-0.11, 0, 0.2)], 0.006, C.brass, 4, mat=METAL); t.tube([(0, 0, 0.0), (0, 0, 0.22)], 0.01, C.brass, 5, mat=METAL); t.ball(0.045, (0, 0, 0.1), C.white, 6, 4, (1, 1, 1.2), mat=NEON, glow=1.0)
    put(p, t, (0.004, 0, 0.5), (5, 11, 0)); p.tube([(0.06, -0.09, 0.53), (0.062, -0.1, 0.44), (0.06, -0.1, 0.4)], 0.004, C.brass, 4, mat=METAL); p.ball(0.015, (0.06, -0.1, 0.392), C.tomato, 7, 5)
    dusty(p, 0.0, 0.16, 0.25, 0.04, (gr, hot, C.bulb, C.coral)); bind(p, (0, 0, 0.065), (0.07, 0, 1), 2, 0.027, 0.013, 5, seed=2); wrap(p, (0, 0, 0.235), (0.35, 0.1, 1), 0.0125, C.twine_light)
    tail(p, hit(p, (0, 0, 0.065), (-0.7, -0.7, 0)), (-0.7, -0.7, 0.1), 0.16, 0.0125, C.twine, seed=2); plug(p, [(0.0, 0.11, 0.03), (0.1, 0.17, 0.02), (0.2, 0.1, 0.02), (0.21, -0.03, 0.03), (0.245, -0.1, 0.1)], 0.0125, C.rubber, C.cream); finish(m, (10, 4))


def time_capsule():
    m = Model("curio_time_capsule", ground=False); p = m.part(); R, L = 0.175, 0.35; st = mix(C.steel, C.chrome, 0.35); bs = C.brass; S = sketch()
    prof = [(0.0, -L - 0.125), (0.06, -L - 0.12), (0.12, -L - 0.09), (0.158, -L - 0.045), (0.168, -L - 0.005), (0.192, -L - 0.002), (0.192, -L + 0.045), (R, -L + 0.05), (R, 0.0), (R, L - 0.05), (0.192, L - 0.045), (0.192, L + 0.002), (0.168, L + 0.005), (0.158, L + 0.045), (0.12, L + 0.085), (0.1, L + 0.09), (0.0, L + 0.095)]
    S.lathe(prof, color=[st, st, st, st, bs, bs, bs, st, st, bs, bs, bs, st, st, st, shade(st, -0.2)], seg=20, rot=(0, 90, 0), mat=METAL); put(p, S)
    for s in (-1, 1):
        for k in range(12): a = math.radians(30 * k + 11); d = V((0, math.cos(a), math.sin(a))); p.lathe([(0.0135, 0.0), (0.0, 0.0115)], d * 0.1905 + V((s * (L - 0.022), 0, 0)), shade(bs, 0.25), aim(d), 6, METAL)
    x = L + 0.125; p.tube([(L + 0.08, 0, 0), (x + 0.02, 0, 0)], 0.02, C.iron, 6, mat=METAL); p.tube([(x, math.cos(a) * 0.085, math.sin(a) * 0.085) for a in [2 * math.pi * k / 11 for k in range(11)]], 0.0155, C.tomato, 5, True)            # the wheel nobody could turn
    for k in range(3): a = math.radians(20 + 60 * k); p.tube([(x, math.cos(a) * 0.08 * s, math.sin(a) * 0.08 * s) for s in (-1, 1)], 0.009, C.tomato, 4)
    cy = sketch(); cy.cyl(R, 0.8, (-0.4, 0, 0), rot=(0, 90, 0), seg=64, bevel=0); tr = tree_of(cy); ink = mix(C.ink, C.navy, 0.4)
    q = sketch(); letters(q, "1911-2011", 0.072, (-0.008, 0, 0.018), ink, depth=0.008, onto=tr); letters(q, "OPEN LATE", 0.058, (0, 0, -0.078), C.tomato, depth=0.008, onto=tr, spacing=1.08); put(p, q)
    for z in (0.112, -0.1):
        a = math.asin(z / (R + 0.002)); t = sketch(); t.box((0.54, 0.007, 0.009), color=C.brass, bevel=0, mat=METAL); put(p, t, (0, -math.cos(a) * (R + 0.001), math.sin(a) * (R + 0.001)), (-math.degrees(a), 0, 0))
    for s in (-1, 1): p.tube([(s * 0.1, 0, R - 0.005), (s * 0.085, 0, R + 0.045), (s * 0.03, 0, R + 0.058), (0, 0, R + 0.058)], 0.0145, C.iron, 6, mat=METAL)                                                                       # handle
    for s in (-1, 1): p.box((0.05, 0.05, 0.014), (s * 0.1, 0, R + 0.004), C.iron, bevel=0, mat=METAL)
    p.paint(lambda w, n, c: mix(c, C.rust, 0.7 * max(0, min(1, noise.noise(w * 9 + V((5, 2, 1))) * 2.4 - 0.35 - n.z * 0.3))) if c == st else c); dusty(p, -R, 0.1, 0.22, 0.08)
    wrap(p, (-0.385, 0, 0), (1, 0.1, 0.08), 0.0145, C.twine, of=[S]); wrap(p, (0.39, 0, 0), (1, -0.08, -0.1), 0.0145, C.twine, of=[S])
    tail(p, hit(p, (0.385, 0, -0.04), (0, -1, -0.3)), (0.2, -1, 0), 0.2, 0.0135, C.twine, seed=9, steps=5); finish(m, (18, 12))


def moose_head():
    m = Model("curio_moose_head", ground=False); p = m.part(); fur = mix(C.wood, C.mesa, 0.25); pale = mix(C.twine_light, C.wood_light, 0.25); ant = mix(C.mustard, C.cream, 0.35)
    sh = [(0.0, -0.31), (0.12, -0.23), (0.2, -0.1), (0.225, 0.06), (0.2, 0.2), (0.11, 0.235), (0.0, 0.215), (-0.11, 0.235), (-0.2, 0.2), (-0.225, 0.06), (-0.2, -0.1), (-0.12, -0.23)]
    p.prism(sh, 0.05, (0, 0.2, 0), C.wood_dark, bevel=0.015, mat=WOOD); p.prism([(x * 0.84, z * 0.84) for x, z in sh], 0.02, (0, 0.172, 0), C.wood, bevel=0, mat=WOOD)
    def head(t): t.ball(0.145, (0, 0.075, -0.02), fur, 14, 9, (1, 0.85, 1.15)); t.ball(0.135, (0, -0.02, 0.08), fur, 16, 10, (1, 1.05, 0.95)); t.tube([(0, -0.03, 0.07), (0, -0.14, 0.025), (0, -0.22, -0.01)], [0.12, 0.105, 0.1], fur, 14)
    blend(p, head, 375, 0.016, fur, 6, WOOL); t = sketch()
    t.ball(0.125, (0, 0, 0), pale, 12, 8, (1.15, 0.82, 0.88), mat=WOOL); put(p, t, (0, -0.235, -0.02), (14, 0, 0))                                                                     # big soft nose
    for s in (-1, 1):
        p.ball(0.023, (s * 0.056, -0.332, 0.025), C.ink, 8, 5, (1, 0.5, 1.25), (0, s * 18, 0)); t = sketch()                                                       # nostrils, ears, antlers
        t.ball(0.055, color=fur, seg=7, rings=5, scale=(0.75, 0.42, 1.5), mat=WOOL); t.ball(0.042, (0, -0.013, 0.0), C.pink, 6, 4, (0.6, 0.35, 1.35)); put(p, t, (s * 0.165, 0.02, 0.13), (12, s * 66, s * -10))
        q = sketch(); mit = [(-0.03, 0.0), (0.035, 0.0), (0.05, 0.1), (0.1, 0.125), (0.2, 0.1), (0.235, 0.13), (0.21, 0.165), (0.17, 0.175), (0.225, 0.235), (0.205, 0.275), (0.165, 0.265), (0.125, 0.225), (0.13, 0.31), (0.095, 0.335), (0.062, 0.31), (0.05, 0.235), (0.005, 0.28), (-0.032, 0.262), (-0.03, 0.22), (-0.01, 0.15)]
        q.prism(mit, 0.062, color=ant, bevel=0.018, mat=KNIT); q.lathe([(0.04, -0.012), (0.05, 0.0), (0.05, 0.016), (0.038, 0.03)], (0.004, 0, 0.012), C.tomato, seg=8, mat=KNIT)
        for v in q.v: v.y -= 0.9 * v.x * v.x
        if s < 0: q.v = [V((-v.x, v.y, v.z)) for v in q.v]; q.f = [f[::-1] for f in q.f]; q.uv = [u[::-1] for u in q.uv]
        put(p, q, (s * 0.085, 0.03, 0.17), (0, s * 34 if s > 0 else s * 52, 0), 1.16)
    p.ball(0.034, (-0.062, -0.135, 0.145), C.white, 8, 5); p.ball(0.019, (-0.06, -0.164, 0.15), C.ink, 7, 5)                                                                          # one eye, and one button
    t = sketch(); t.lathe([(0.04, 0.0), (0.044, 0.008), (0.036, 0.018), (0.028, 0.012), (0.0, 0.012)], color=[C.teal, C.teal, C.teal, shade(C.teal, -0.15)], seg=12)
    for x, y in ((-0.0105, 0.0105), (0.0105, -0.0105)): t.cyl(0.0065, 0.003, (x, y, 0.0115), C.ink, seg=6, bevel=0)
    t.tube([(-0.0105, 0.0105, 0.014), (0.0105, -0.0105, 0.014)], 0.0045, C.cream, 4); d = V((0.36, -0.85, 0.36)).normalized(); e = tree_of(p).ray_cast(V((0.064, -0.142, 0.15)) + d * 0.2, -d); d = (d + e[1]).normalized(); put(p, t, e[0] - d * 0.003, aim(d))
    tr = tree_of(p); sm = []
    for i in range(9): a = math.radians(-58 + 14.5 * i); x, z = math.sin(a) * 0.1, -0.005 - math.cos(a) * 0.078; h = tr.ray_cast(V((x, -2, z)), V((0, 1, 0))); sm.append((h[0] if h[0] is not None else V((x, -0.3, z))) + V((0, -0.003, 0)))
    p.tube(sm, 0.0065, C.ink, 4); 
    for i in (1, 3, 5, 7): d = (sm[i] - sm[i - 1]).cross(V((0, 1, 0))).normalized(); p.tube([sm[i] - d * 0.015 + V((0, -0.002, 0)), sm[i] + d * 0.015 + V((0, -0.002, 0))], 0.005, C.ink, 3)
    t = sketch(); t.ball(0.034, color=C.pink, seg=8, rings=5, scale=(0.9, 0.4, 1.15), mat=KNIT); put(p, t, sm[6] + V((0, -0.006, -0.022)), (-12, 14, 0))
    pa = sketch(); pa.box((0.06, 0.012, 0.06), color=C.coral, bevel=0.004, mat=KNIT)
    for x, z, r in ((-0.032, 0.0, 0), (0.032, 0.0, 0), (0.0, 0.032, 90), (0.0, -0.032, 90)): pa.box((0.022, 0.006, 0.007), (x, -0.007, z), C.cream, (0, r, 0), bevel=0)
    put(p, pa, (0.135, 0.0, 0.03), (0, 12, 78))                                                                                                                                         # darned cheek
    p.ball(0.05, (0, -0.06, 0.205), fur, 8, 5, (1.1, 1, 0.8), mat=WOOL); p.ball(0.036, (0.028, -0.085, 0.215), fur, 7, 5, mat=WOOL); p.box((0.13, 0.014, 0.045), (0, 0.156, -0.2), C.brass, bevel=0.005, mat=METAL); letters(p, "GARY", 0.028, (0, 0.148, -0.214), C.ink, depth=0.004, flat=True)
    dusty(p, -0.25, 0.1, 0.18, 0.05)
    q = sketch(); q.prism(mit, 0.06, color=ant, bevel=0.0); q.v = [v * 1.16 for v in q.v]; QQ = sketch(); put(QQ, q, (0.085, 0.03, 0.17), (0, 34, 0)); wrap(p, (0.225, 0, 0.33), (1, -0.05, 0.42), 0.0145, C.twine, of=[QQ])
    W = sketch(); W.prism(sh, 0.05, (0, 0.2, 0), bevel=0); W.ball(0.14, (0, 0.1, -0.02), seg=12); wrap(p, (0, 0.1, -0.12), (0.15, 0.25, 1), 0.0135, C.twine, of=[W]); tail(p, V((0.25, -0.0, 0.27)), (0.5, -0.8, 0), 0.22, 0.0125, C.twine, seed=2); finish(m, (20, 4))


SECOND = [disco_ball, globe, cuckoo_clock, bathtub, jukebox, wedding_cake, mailbox, canoe, space_helmet, cactus_lamp, time_capsule, moose_head]
