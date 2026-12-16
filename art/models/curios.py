"""
Everything that is lost inside the ball, and every loose ball that comes off it.
    blender -b --factory-startup --python art/models/curios.py -- <optional name filter>

The 24 curios live in curios_a.py and curios_b.py. Here: the button tin, buttons, the nine loose balls, the coin and the postcard.
"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from curios_a import *
from curios_b import *
from mathutils import noise


def in_order(fn):
    fn.model = fn.__name__; return fn


# ---- buttons -------------------------------------------------------------------------------------------------------------
def button(p, r, color, inner, holes, seg=14, lobes=0, pw=2.0, thick=0.034):
    """A coat button with real holes, facing -Y."""
    k = [(0.0, -0.5), (0.88, -0.5), (1.0, -0.1), (0.93, 0.5), (0.74, 0.46), (0.6, 0.1), (0.0, 0.1)]; t = sketch()
    t.lathe([(a * r, b * thick) for a, b in k], color=[color, color, shade(color, 0.08), shade(color, 0.2), inner, inner], seg=seg)
    for q in t.v:
        a = math.atan2(q.y, q.x); f = 1 + 0.07 * math.cos(a * lobes) * min(1, q.to_2d().length / r) ** 4 if lobes else 1.0
        if pw != 2: f = (abs(math.cos(a)) ** pw + abs(math.sin(a)) ** pw) ** (-1 / pw)
        q.x *= f; q.y *= f
    cs = []
    for x, y in holes: c = sketch(); c.cyl(r * 0.135, 0.2, (x * r, y * r, -0.1), seg=6, bevel=0); cs.append(c)
    b = sketch(); carve(b, t, cs, shade(color, -0.45)); return put(p, b, (0, 0, 0), (90, 0, 0))


FOUR = [(-0.21, -0.21), (0.21, -0.21), (0.21, 0.21), (-0.21, 0.21)]; TWO = [(-0.24, 0.0), (0.24, 0.0)]


@in_order
def button_a():
    m = Model("button_a", ground=False); button(m.part(), 0.08, C.tomato, shade(C.tomato, -0.12), FOUR, 14); finish(m, (24, 16), centre=False)


@in_order
def button_b():
    m = Model("button_b", ground=False); button(m.part(), 0.077, C.teal, mix(C.teal, C.mint, 0.55), TWO, 16, lobes=8); finish(m, (24, 16), centre=False)


@in_order
def button_c():
    m = Model("button_c", ground=False); button(m.part(), 0.072, C.mustard, C.cream, FOUR, 12, pw=3.6); finish(m, (24, 16), centre=False)


class Apart(Model):
    """Bakes the shadows of every part on its own, because the game takes the parts away from each other."""
    def _objects(self):
        every, out = self.parts, {}
        for n, q in every.items(): self.parts = {n: q}; out.update(Model._objects(self))
        self.parts = every; return out


@in_order
def button_tin():
    m = Apart("button_tin", ground=False); p = m.part(); R, H = 0.43, 0.17; rnd = random.Random(4); tn = C.navy; tn = mix(C.teal, C.navy, 0.35); n = 24; t = sketch()
    t.lathe([(0.0, -H), (R - 0.02, -H), (R, -H + 0.015), (R, -H + 0.05), (R, -H + 0.07), (R, H - 0.11), (R, H - 0.09), (R, H - 0.02), (R + 0.008, H - 0.008), (R, H + 0.004), (R - 0.014, H - 0.006), (R - 0.016, H - 0.12)],
            color=[tn, tn, tn, C.mustard, C.tomato, C.mustard, tn, C.chrome, C.chrome, C.chrome, C.steel], seg=n)
    for i in range(n // 2):                                                # cream diamonds on the red band
        a = 360 * i / (n // 2) + 180 / n; s = 0.043 if i % 2 else 0.03; d = t.mark(); q = sketch(); q.mesh([(-s * 0.8, 0, 0), (0, 0, -s * 1.15), (s * 0.8, 0, 0), (0, 0, s * 1.15)], [(0, 1, 2, 3)], C.cream); b = math.radians(a); rr = R * math.cos(math.pi / n) + 0.003; at = V((math.sin(b) * rr, -math.cos(b) * rr, -0.02))
        if min((at - V(c)).length for c in ((0.2, -0.38, -0.1), (-0.42, -0.05, 0.05), (0.1, 0.42, 0))) > 0.21: put(t, q, at, (0, 0, a))
    def bash(q, c, r, deep):
        d = (q - V(c)).length
        if d < r: w = (1 - (d / r) ** 2) ** 2 * deep; e = q.to_2d().normalized(); q.x -= e.x * w; q.y -= e.y * w
    for q in t.v: bash(q, (0.2, -0.38, -0.1), 0.24, 0.06); bash(q, (-0.42, -0.05, 0.05), 0.22, 0.05); bash(q, (0.1, 0.42, 0), 0.3, 0.06)
    put(p, t); cols = [C.tomato, C.mustard, C.cream, C.mint, C.pink, C.coral, C.teal, C.sky, C.grape, C.white]; k = 0; bed = [(R - 0.02, H - 0.075), (0.3, H - 0.045), (0.17, H + 0.0), (0.0, H + 0.025)]
    q = sketch(); q.lathe(bed, color=C.plum, seg=15); q.fc = [shade(rnd.choice(cols), -0.5) for _ in q.f]; put(p, crisp(q))                                   # what lies deeper only shows as colours
    for ring, cnt, z, tilt in ((0.335, 14, H - 0.02, 26), (0.195, 8, H + 0.032, 22), (0.055, 3, H + 0.06, 14)):                                # the heap
        for i in range(cnt):
            a = 2 * math.pi * (i + 0.3 * rnd.random()) / cnt + ring * 9; r = rnd.uniform(0.066, 0.088); c = cols[k % len(cols)]; k += 1; b = sketch()
            b.lathe([(r * 0.95, -0.016), (r, 0.013), (r * 0.7, 0.008), (0.0, 0.008)], color=[c, shade(c, 0.1), shade(c, -0.14)], seg=9)
            for x, y in ((FOUR if k % 3 else TWO)): b.mesh([((x + dx) * r, (y + dy) * r, 0.0095) for dx, dy in ((-0.11, 0), (0, -0.11), (0.11, 0), (0, 0.11))], [(0, 1, 2, 3)], shade(c, -0.62))
            put(p, b, (math.cos(a) * ring, math.sin(a) * ring, z + rnd.uniform(-0.008, 0.012)), (rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt), rnd.uniform(0, 90)))
    piv = (0.02, 0.02, H + 0.165); l = m.part("lid", piv); q = sketch(); RL = R + 0.024                                                              # the lid rides on the buttons
    q.lathe([(RL - 0.012, -0.05), (RL, -0.052), (RL + 0.004, -0.02), (RL, 0.012), (RL - 0.02, 0.028), (RL - 0.06, 0.03), (RL - 0.085, 0.02), (RL - 0.12, 0.019), (RL - 0.135, 0.03), (0.0, 0.032), (0.0, 0.012), (RL - 0.03, 0.01), (RL - 0.012, -0.05)],
            color=[C.chrome, tn, tn, tn, tn, C.mustard, C.mustard, C.mustard, C.tomato, C.tomato, C.steel, C.steel], seg=n)
    for i in range(n // 2): a = 2 * math.pi * i / (n // 2); q.lathe([(0.017, 0.0), (0.0, 0.016)], (math.cos(a) * (RL - 0.1), math.sin(a) * (RL - 0.1), 0.019), C.cream, seg=6)
    for v in q.v:
        d = (v - V((-0.24, 0.16, 0.03))).length
        if d < 0.2: v.z -= 0.022 * (1 - (d / 0.2) ** 2) ** 2
    letters(q, "COOKIES", 0.098, (0, -0.03, 0.033), C.cream, (-90, 0, 0), depth=0.016); letters(q, "FINEST", 0.04, (0, -0.135, 0.033), C.mustard, (-90, 0, 0), depth=0.012, spacing=1.1)
    s = [(0.055 * math.cos(math.radians(90 + 36 * i)) * (1 if i % 2 == 0 else 0.45), 0.055 * math.sin(math.radians(90 + 36 * i)) * (1 if i % 2 == 0 else 0.45)) for i in range(10)]; q.prism(s, 0.014, (0, 0.155, 0.035), C.mustard, (-90, 0, 0), bevel=0)
    put(l, q, piv, (-5, -10, -6)); dusty(p, -H, H * 0.4, 0.25, 0.05); finish(m, (20, 38), centre=False)


# ---- the nine loose balls, each under 220 triangles -----------------------------------------------------------------------
# Tubes here have three sides but are shaded round (Model(smooth=125)); anything that must stay crisp goes through crisp().
def crisp(t):
    """Gives every face its own corners, so it stays flat in a model that is shaded round."""
    v, f = [], []
    for x in t.f: f.append(list(range(len(v), len(v) + len(x)))); v += [t.v[k].copy() for k in x]
    t.v, t.f = v, f; return t


def stray(p, pts, r, color, mat=WOOL, seg=3):
    """A loose end for a few triangles."""
    t = sketch(); t.tube(pts, [r] * (len(pts) - 1) + [r * 0.6], color, seg, False, mat)
    for k in ("f", "fc", "fx", "uv"): del getattr(t, k)[-2]
    return put(p, t)


def turn_of(p, R, r, color, at=(0, 0, 0), rot=(0, 0, 0), seg=9, sides=3, mat=ROPE, twist=0, wob=0.0, ph=0.0, zig=0.0):
    """One closed turn of rope, hose or cable. 2 * seg * sides triangles. color: one, or one per side (with twist: a candy-stripe, with zig: one per step). zig pushes every other corner along the ring, which turns the bands into a plait."""
    vs, fs, cs, us = [], [], [], []
    for i in range(seg):
        for k in range(sides): a = 2 * math.pi * (i + zig * (k % 2)) / seg; b = 2 * math.pi * k / sides; c = V((math.cos(a), math.sin(a), 0)); vs.append(c * (R * (1 + wob * math.sin(2 * a + ph)) + math.cos(b) * r) + V((0, 0, wob * R * 1.5 * math.sin(3 * a + ph) + math.sin(b) * r)))
    for i in range(seg):
        for k in range(sides):
            j = (i + 1) % seg; a0, a1 = i * sides + k, i * sides + (k + 1) % sides; b0, b1 = j * sides + k, j * sides + (k + 1) % sides; L = 2 * math.pi * R / seg; w = 2 * math.pi * r / sides
            fs.append((a0, b0, b1, a1)); cs.append(color[(i if zig else k + i * twist) % len(color)] if isinstance(color, list) else color); us.append([(k * w, i * L), (k * w, i * L + L), (k * w + w, i * L + L), (k * w + w, i * L)])
    t = sketch(); t.mesh(vs, fs, cs, mat=mat, uv=us); return put(p, t, at, rot)


@in_order
def yarn_ball():
    m = Model("yarn_ball", smooth=110, ground=False); p = m.part(); wound(p, 0.16, (1, 1, 1), strands=3, groove=0.17, turn=(18, 24, 8), dark=0.5)
    stray(p, [(0.02, -0.15, -0.075), (0.085, -0.15, -0.045), (0.13, -0.115, 0.005), (0.175, -0.07, -0.012)], 0.019, (0.96, 0.96, 0.96)); finish(m, (20, 16), centre=False, hollow=False)


@in_order
def twine_ball():
    m = Model("twine_ball", smooth=125, ground=False); p = m.part(); wound(p, 0.153, C.twine, strands=3, groove=0.15, mat=ROPE, turn=(12, -16, 40), dark=0.4, colors=[C.twine, C.twine_light, mix(C.twine, C.twine_dark, 0.3)])
    turn_of(p, 0.14, 0.023, C.twine_light, rot=(24, 12, 0), seg=10); stray(p, [(0.1, -0.12, -0.055), (0.135, -0.115, -0.01), (0.17, -0.07, 0.02)], 0.017, C.twine, ROPE); finish(m, (20, 16), centre=False, hollow=False)


@in_order
def bulb_ball():
    m = Model("bulb_ball", smooth=110, ground=False); p = m.part(); wire = mix(C.cactus_dark, C.teal_dark, 0.3); wound(p, 0.124, wire, strands=1, groove=0.11, mat=PAINT, turn=(20, 10, 35), dark=0.6, edge=1.0, puff=0.0, colors=[wire, mix(wire, C.leaf, 0.35), shade(wire, -0.25)])
    cols = [C.tomato, C.mustard, mix(C.teal, C.mint, 0.45), mix(C.grape, C.pink, 0.6)]
    for i in range(8):
        z = 1 - (i + 0.5) / 4; a = i * 2.399963 + 0.2; s = math.sqrt(1 - z * z); d = V((math.cos(a) * s, math.sin(a) * s, z)); e = (d + V((math.sin(i * 5.1), math.cos(i * 3.7), math.sin(i * 2.3))) * 0.65).normalized()
        t = sketch(); t.lathe([(0.02, 0.0), (0.038, 0.028), (0.026, 0.06), (0.0, 0.074)], color=cols[i % 4], seg=4, mat=NEON, glow=1.0); put(p, t, d * 0.104, aim(e))
    finish(m, (20, 16), centre=False, hollow=False)


@in_order
def cable_ball():
    m = Model("cable_ball", smooth=125, ground=False); p = m.part(); hi, lo = shade(C.steel, 0.25), mix(C.steel, C.iron, 0.55)
    for z, R, c, r in ((-0.046, 0.112, C.steel, (3, 2, 0)), (0.0, 0.126, hi, (-2, 3, 15)), (0.046, 0.11, C.steel, (2, -4, 30))): turn_of(p, R, 0.035, [shade(c, 0.25), c, lo], (0, 0, z), r, 9, 3, METAL, 1)
    for a in (28, 205): t = sketch(); t.prism([(-0.054, 0.0), (-0.03, -0.085), (0.03, -0.085), (0.054, 0.0), (0.03, 0.085), (-0.03, 0.085)], 0.036, color=C.tomato, bevel=0); b = math.radians(a); put(p, crisp(t), (math.cos(b) * 0.114, math.sin(b) * 0.114, 0), (0, 0, a))
    stray(p, [(-0.06, -0.115, 0.075), (0.02, -0.125, 0.095), (0.09, -0.09, 0.125)], 0.026, hi, METAL); finish(m, (20, 30), centre=False, hollow=False)


@in_order
def hose_ball():
    m = Model("hose_ball", smooth=125, ground=False); p = m.part(); g, d = mix(C.leaf, C.cactus, 0.25), C.cactus_dark; y = mix(C.leaf, C.mustard, 0.45)
    for z, R, r, w in ((-0.042, 0.112, (8, -4, 0), 0.0), (0.004, 0.122, (-9, 5, 20), 0.03), (0.05, 0.1, (12, 8, 40), 0.04)): turn_of(p, R, 0.043, [g, d, y], (0, 0, z), r, 9, 3, PAINT, 0, w, z * 40)
    stray(p, [(0.0, -0.125, 0.06), (0.07, -0.12, 0.085), (0.115, -0.085, 0.125)], 0.034, g, PAINT); t = sketch(); t.lathe([(0.03, 0.0), (0.044, 0.01), (0.044, 0.046), (0.02, 0.046), (0.0, 0.03)], color=[C.brass, C.brass, C.brass, C.ink], seg=6, mat=METAL)
    for k in ("f", "fc", "fx", "uv"): setattr(t, k, getattr(t, k)[6:])
    put(p, crisp(t), (0.1, -0.098, 0.108), aim((0.6, 0.45, 0.6))); finish(m, (20, 30), centre=False, hollow=False)


@in_order
def tape_ball():
    m = Model("tape_ball", smooth=80, ground=False); p = m.part(); tp = mix(C.wood_dark, C.ink, 0.45); B = sketch(); B.box((0.24, 0.045, 0.155), (0, 0, 0), mix(C.ink, C.grape, 0.2), bevel=0)
    for s in (-1, 1):
        q = sketch(); q.mesh([(-0.105, 0, -0.035), (0.105, 0, -0.035), (0.105, 0, 0.062), (-0.105, 0, 0.062)], [(0, 1, 2, 3)], C.cream); q.mesh([(-0.105, -0.0015, 0.034), (0.105, -0.0015, 0.034), (0.105, -0.0015, 0.05), (-0.105, -0.0015, 0.05)], [(0, 1, 2, 3)], C.tomato)
        for x in (-0.05, 0.05): q.mesh([(x + 0.028 * math.cos(math.radians(60 * i)), -0.002, -0.002 + 0.028 * math.sin(math.radians(60 * i))) for i in range(6)], [(0, 1, 2, 3, 4, 5)], C.ink); q.mesh([(x - 0.011, -0.0035, -0.013), (x + 0.011, -0.0035, -0.013), (x + 0.011, -0.0035, 0.009), (x - 0.011, -0.0035, 0.009)], [(0, 1, 2, 3)], C.white)
        put(B, q, (0, s * 0.0245, 0), (0, 0, 0 if s < 0 else 180))
    put(p, B, (0, 0, 0), (0, -14, 0))
    for ax, n, R, w, ph in (((0.25, 0.3, 1), 12, 0.168, 0.032, 0.0), ((1, 0.35, 0.1), 11, 0.155, 0.032, 1.0), ((-0.5, 1, 0.35), 13, 0.175, 0.03, 2.0)):      # loops of tape, two-sided
        ax = V(ax).normalized(); u = ax.orthogonal().normalized(); b = ax.cross(u); P = []
        for i in range(n): a = 2 * math.pi * i / n; r = R * (0.95 + 0.1 * math.sin(a * 2 + ph)); d = u * math.cos(a) + b * math.sin(a); c = d * r + ax * 0.03 * math.sin(a * 3 + ph); t = (ax + d * 0.7 * math.sin(a * 2 + ph * 2)).normalized(); P += [c - t * w / 2, c + t * w / 2]
        F = [(2 * i, 2 * i + 1, (2 * i + 3) % (2 * n), (2 * i + 2) % (2 * n)) for i in range(n)]; p.mesh(P, F, tp, mat=GLASS); p.mesh(P, [f[::-1] for f in F], shade(tp, 0.14), mat=GLASS)
    finish(m, (20, 16), centre=False, hollow=False)


@in_order
def knot_ball():
    m = Model("knot_ball", smooth=110, ground=False); p = m.part(); tar = mix(C.ink, C.wood_dark, 0.3); wound(p, 0.163, shade(tar, 0.18), strands=3, groove=0.2, mat=ROPE, dark=0.85, puff=0.03)
    turn_of(p, 0.038, 0.019, shade(tar, 0.18), (0, 0, 0.172), (90, 0, 0), 8); finish(m, (28, 24), centre=False, hollow=False)


@in_order
def silk_ball():
    m = Model("silk_ball", smooth=110, ground=False); p = m.part(); c = mix(C.white, C.bulb, 0.3); K, N, R, H = 8, 5, 0.152, 0.17; lo = mix(C.bulb, C.dune, 0.45); mid = {}
    for k in range(K):                                                     # a skein twisted shut, top to bottom
        vs = []
        for j in range(N + 1):
            b = math.radians(-90 + 180 * j / N)
            for e, g in ((0, 0.85), (1, 1.0), (2, 0.85)): a = 2 * math.pi * (k + e / 2) / K + 2.2 * j / N; q = math.cos(b) * R * g; vs.append(V((math.cos(a) * q, math.sin(a) * q, math.sin(b) * H * (0.94 if 0 < j < N and e != 1 else 1))))
        p.mesh(vs, [(j * 3 + e, j * 3 + e + 1, j * 3 + e + 4, j * 3 + e + 3) if 0 < j < N - 1 else ((j * 3 + e, j * 3 + e + 4, j * 3 + e + 3) if j == 0 else (j * 3 + e, j * 3 + e + 1, j * 3 + e + 4)) for j in range(N) for e in (0, 1)], c, mat=WOOL, glow=0.22)
    def deep(w, n, x):
        if abs(x[0] - c[0]) + abs(x[2] - c[2]) > 0.01: return x
        z = min(0.99, abs(w.z) / H); return mix(x, lo, min(1, max(0, (0.98 - math.hypot(w.x, w.y) / (R * math.sqrt(1 - z * z))) / 0.12))) if z < 0.95 else mix(x, lo, 0.4)
    p.paint(deep); t = sketch(); t.lathe([(0.14, -0.024), (0.163, -0.015), (0.163, 0.015), (0.14, 0.024)], color=mix(C.brass, C.bulb, 0.25), seg=10, rot=(10, 8, 0), mat=WOOL, glow=0.1); put(p, t); finish(m, (20, 16), centre=False, hollow=False)


@in_order
def braid_ball():
    m = Model("braid_ball", smooth=20, ground=False); p = m.part(); a, b = shade(C.brass, 0.32), shade(C.brass, -0.3)
    for z, R, r, n in ((-0.045, 0.108, (4, 3, 0), 12), (0.045, 0.108, (-5, 4, 15), 12)): turn_of(p, R, 0.054, [a, C.brass, b], (0, 0, z), r, n, 4, METAL, zig=0.8)
    p.lathe([(0.0, -0.01), (0.027, 0.0), (0.017, 0.02), (0.04, 0.085), (0.0, 0.075)], (0.085, -0.125, 0.0), [b, b, a, C.brass], aim((0.45, -0.1, -0.85)), 4, METAL); finish(m, (20, 30), centre=False, hollow=False)


# ---- money and mail --------------------------------------------------------------------------------------------------------
@in_order
def coin():
    m = Model("coin", ground=False); p = m.part(); br = C.brass; t = sketch(); n = 24
    t.lathe([(0.0, -0.006), (0.078, -0.006), (0.084, -0.0125), (0.095, -0.0125), (0.1, -0.008), (0.1, 0.008), (0.095, 0.0125), (0.084, 0.0125), (0.078, 0.006), (0.052, 0.006), (0.0, 0.006)], color=[shade(br, -0.22), br, shade(br, 0.25), shade(br, 0.1), br, shade(br, 0.1), shade(br, 0.25), br, shade(br, -0.22), shade(br, -0.22)], seg=n, mat=METAL)
    for i in range(0, n): t.fc[4 * n + i] = shade(br, -0.28 if i % 2 else 0.1)
    for s in (0, 180):
        q = sketch(); w = sketch(); wound(w, 0.05, shade(br, 0.2), strands=3, groove=0.2, mat=METAL, turn=[math.degrees(a) for a in V((1, 1, 1)).rotation_difference(V((0, 0, 1))).to_euler()]); keep(w, lambda c, nn: c.z > 0.006); w.v = [V((v.x, v.y, v.z * 0.36)) if v.z > 0.012 else V((*(v.to_2d().normalized() * 0.051), 0.0)) for v in w.v]
        w.fc = [shade(br, 0.32) if i % 2 else shade(br, 0.0) for i in range(len(w.f))]; put(q, w, (-0.004, 0.006, 0.0055)); q.tube([(0.012, -0.036, 0.007), (0.032, -0.047, 0.007), (0.048, -0.042, 0.007), (0.052, -0.03, 0.007), (0.066, -0.026, 0.006)], [0.0065, 0.006, 0.006, 0.006, 0.003], shade(br, 0.25), 4, mat=METAL)
        for i in range(9): a = math.radians(20 + 17.5 * i); q.lathe([(0.0038, 0), (0.0, 0.0035)], (math.cos(a) * 0.068, math.sin(a) * 0.068, 0.006), shade(br, 0.3), seg=4, mat=METAL)
        put(t, q, (0, 0, 0), (s, 0, 0))
    put(p, t, (0, 0, 0), (90, 0, 0)); finish(m, (24, 12), centre=False)


@in_order
def postcard():
    m = Model("postcard", ao=0.12, ground=False); p = m.part(); W, H = 0.25, 0.175; t = sketch(); T = 0.0035
    def flat(q, pts, y, color, **k):                                       # a paper shape on the front, at depth y
        q.mesh([(x, y, z) for x, z in pts], [tuple(range(len(pts)))], color, **k)
    t.mesh([(x, y, z) for y in (-T, T) for x, z in ((-W, -H), (W, -H), (W, H), (-W, H))], [(0, 1, 2, 3), (5, 4, 7, 6), (4, 5, 1, 0), (5, 6, 2, 1), (6, 7, 3, 2), (7, 4, 0, 3)], C.white)
    f = sketch(); w, h = W - 0.016, H - 0.016; hz = -0.045; bands = [(h, 0.1, C.plum), (0.1, 0.055, mix(C.plum, C.grape, 0.8)), (0.055, 0.015, mix(C.grape, C.coral, 0.6)), (0.015, -0.018, C.coral), (-0.018, hz, C.mustard)]
    for a, b, c in bands: flat(f, [(-w, b), (w, b), (w, a), (-w, a)], -T - 0.0008, c)
    arc = lambda r, cx, cz, a0, a1, k: [(cx + math.cos(math.radians(a0 + (a1 - a0) * i / k)) * r, cz + math.sin(math.radians(a0 + (a1 - a0) * i / k)) * r) for i in range(k + 1)]
    flat(f, arc(0.088, 0.055, hz, 0, 180, 12), -T - 0.0016, C.bulb, glow=0.0); flat(f, arc(0.07, 0.055, hz, 0, 180, 12), -T - 0.0022, C.cream)
    flat(f, [(-w, hz), (-0.06, hz), (-0.085, hz + 0.045), (-0.155, hz + 0.05), (-0.175, hz + 0.02), (-w, hz + 0.024)], -T - 0.0024, C.mesa_dark); flat(f, [(0.13, hz), (w, hz), (w, hz + 0.05), (0.185, hz + 0.046), (0.165, hz + 0.018), (0.142, hz + 0.014)], -T - 0.0024, C.mesa)
    flat(f, [(-w, -h), (w, -h), (w, hz), (-w, hz)], -T - 0.0012, C.dune); flat(f, [(-0.05, -h), (0.16, -h), (0.07, hz), (0.045, hz)], -T - 0.0018, C.sand)
    flat(f, arc(0.062, 0.005, hz + 0.048, 0, 348, 15), -T - 0.0032, C.twine)                                                       # the ball itself
    for (cx, cz, r, a0, a1) in ((-0.07, 0.048, 0.09, -40, 42), (-0.07, 0.048, 0.112, -32, 34), (0.02, -0.06, 0.1, 62, 122), (0.02, -0.06, 0.124, 68, 116), (0.09, 0.1, 0.09, 178, 246)):
        o = arc(r, 0.005 + cx, hz + cz, a0, a1, 5); i2 = arc(r - 0.0065, 0.005 + cx, hz + cz, a0, a1, 5); f.mesh([(x, -T - 0.0038, z) for x, z in o + i2], [(i, i + 1, i + 7, i + 6) for i in range(5)], C.twine_dark)
    for x, z, r in ((-0.17, 0.125, 0.006), (-0.1, 0.095, 0.0045), (0.19, 0.13, 0.006), (0.13, 0.105, 0.0045), (-0.03, 0.14, 0.005), (0.06, 0.135, 0.004)): flat(f, [(x - r, z), (x, z - r), (x + r, z), (x, z + r)], -T - 0.0018, C.cream)
    flat(f, [(-0.2, hz), (-0.192, hz), (-0.192, hz + 0.05), (-0.2, hz + 0.05)], -T - 0.0034, C.cactus_dark); flat(f, [(-0.216, hz + 0.018), (-0.2, hz + 0.018), (-0.2, hz + 0.026), (-0.209, hz + 0.026), (-0.209, hz + 0.04), (-0.216, hz + 0.04)], -T - 0.0034, C.cactus_dark)
    letters(f, "BIG TANGLE", 0.04, (0, -T - 0.0018, -0.138), C.cream, depth=0.004, flat=True, spacing=1.02); letters(f, "BIG TANGLE", 0.04, (0.003, -T - 0.0008, -0.1415), C.plum, depth=0.004, flat=True, spacing=1.02); put(t, f)
    b = sketch()                                                           # the other side: stamp, address, gossip
    flat(b, [(-0.003, -0.13), (0.0, -0.13), (0.0, 0.14), (-0.003, 0.14)], -T - 0.0008, C.steel); flat(b, [(0.155, 0.055), (0.228, 0.055), (0.228, 0.15), (0.155, 0.15)], -T - 0.0008, C.tomato); flat(b, [(0.162, 0.062), (0.221, 0.062), (0.221, 0.143), (0.162, 0.143)], -T - 0.0014, C.cream)
    for s in (-1, 1): flat(b, [(0.1915 + s * x, z) for x, z in (((0.001, 0.1), (0.018, 0.078), (0.026, 0.095), (0.027, 0.13), (0.012, 0.122)) if s > 0 else ((0.012, 0.122), (0.027, 0.13), (0.026, 0.095), (0.018, 0.078), (0.001, 0.1)))], -T - 0.002, C.grape)
    flat(b, [(0.188, 0.08), (0.195, 0.08), (0.195, 0.128), (0.188, 0.128)], -T - 0.0026, C.ink)
    for r in (0.034, 0.024): o, i2 = arc(r, 0.142, 0.1, 0, 360, 14), arc(r - 0.003, 0.142, 0.1, 0, 360, 14); b.mesh([(x, -T - 0.003, z) for x, z in o + i2], [(i, i + 1, i + 16, i + 15) for i in range(14)], C.navy)
    def scrawl(x0, x1, z, amp, freq, k, c, seed):
        rr = random.Random(seed); P = [(x0 + (x1 - x0) * i / k, z + amp * math.sin(i * freq) * rr.uniform(0.5, 1)) for i in range(k + 1)]; b.mesh([(x, -T - 0.001, zz + e) for x, zz in P for e in (-0.0021, 0.0021)], [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(k)], c)
    letters(b, "Dear Pearl,", 0.022, (-0.138, -T - 0.001, 0.103), C.navy, depth=0.002, flat=True, font="Pacifico-Regular.ttf")
    for j, (x0, x1) in enumerate(((-0.222, -0.03), (-0.222, -0.045), (-0.222, -0.028), (-0.222, -0.11))): scrawl(x0, x1, 0.06 - j * 0.042, 0.009, 2.1, 17 if j < 3 else 10, C.navy, j)
    for j, x1 in enumerate((0.222, 0.2, 0.215)): scrawl(0.03, x1, 0.005 - j * 0.044, 0.007, 2.0, 14, C.ink, 9 + j); flat(b, [(0.025, -0.012 - j * 0.044), (0.23, -0.012 - j * 0.044), (0.23, -0.0105 - j * 0.044), (0.025, -0.0105 - j * 0.044)], -T - 0.0006, C.steel)
    put(t, b, (0, 0, 0), (0, 0, 180))
    for k in range(1, 8): cut_through(t, 0, (-W + 2 * W * k / 8, 0, 0), (1, 0, 0))
    for v in t.v: x = v.x / W; v.y += 0.03 * x * x - 0.012 * max(0, x) ** 3                                                      # a hundred years in a ball bends anything
    d = V((0.75, 0, 0.66)).normalized(); crease(t, 0, V((0.2, 0.012, 0.125)), d, V((0.66, 0, -0.75)), 38)
    for v in t.v: v.y -= 0.01
    put(p, t); finish(m, (16, 8), centre=False, hollow=False)


LOOSE = [button_tin, button_a, button_b, button_c, yarn_ball, bulb_ball, cable_ball, tape_ball, hose_ball, knot_ball, silk_ball, braid_ball, twine_ball, coin, postcard]
for fn in FIRST + SECOND: fn.model = "curio_" + fn.__name__
ALL = FIRST + SECOND + LOOSE

if __name__ == "__main__":
    for fn in ALL:
        if wanted(fn.model): noise.seed_set(11); fn()                       # unseeded, `wobble` differs on every run
