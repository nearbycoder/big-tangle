"""
Big Tangle: everything that breathes. Cat and its hats, armadillo, moth, Pearl (baby and grown), the cocoon, the townspeople.

The kit's primitives are hard-edged toys; animals need soft ones. So this file adds
  Clay   blobs that melt into each other (a distance field), skinned into one even, smooth mesh
  Skin   that mesh; dye() cuts crisp coloured patterns into it, lift= raises them like felt, take() moves faces to another part
  Rig    a Model whose parts can ignore each other in the baked shadows (open/closed eyes, peelable layers) and that can be previewed posed
Names: _l is the animal's OWN left (+X here).  BT_LAB=<folder> also renders the extra looks listed by each model.
"""
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *
import kit

LAB = os.environ.get("BT_LAB")
V3 = Vector
TAU = math.tau


# ================================================================================================= clay
def _smin(a, b, k):
    if k <= 0: return np.minimum(a, b)
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


class Clay:
    """Blobs that melt together. k = how far they melt (metres)."""
    def __init__(self, k=0.05): self.k, self.ops, self.lo, self.hi = k, [], np.full(3, 1e9), np.full(3, -1e9)

    def _add(self, fn, lo, hi, k, cut):
        self.ops.append((fn, self.k if k is None else k, cut))
        if not cut: self.lo, self.hi = np.minimum(self.lo, lo), np.maximum(self.hi, hi)
        return self

    def egg(self, at, r, rot=(0, 0, 0), k=None, cut=False, both=False):
        """Ellipsoid. both = a second one mirrored to the other side of x = 0."""
        r = np.array((r,) * 3 if isinstance(r, (int, float)) else r, float); c = np.array(at, float)
        R = np.array(Euler([math.radians(a) for a in rot], "XYZ").to_matrix())
        def fn(P):
            q = (P - c) @ R; a = np.linalg.norm(q / r, axis=1); b = np.linalg.norm(q / (r * r), axis=1)
            return np.where(b < 1e-9, -r.min(), a * (a - 1) / np.maximum(b, 1e-9))
        self._add(fn, c - r.max(), c + r.max(), k, cut)
        if both: self.egg((-at[0], at[1], at[2]), tuple(r), (rot[0], -rot[1], -rot[2]), k, cut)
        return self

    def limb(self, pts, r, k=None, cut=False, both=False):
        """Rounded rod through points, r = one radius or one per point."""
        Q = [np.array(p, float) for p in pts]; rs = [r] * len(Q) if isinstance(r, (int, float)) else list(r)
        def fn(P):
            d = None
            for a, b, ra, rb in zip(Q, Q[1:], rs, rs[1:]):
                ab = b - a; t = np.clip((P - a) @ ab / max(ab @ ab, 1e-12), 0, 1); e = np.linalg.norm(P - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)
                d = e if d is None else np.minimum(d, e)
            return d
        m = max(rs); self._add(fn, np.min(Q, 0) - m, np.max(Q, 0) + m, k, cut)
        if both: self.limb([(-p[0], p[1], p[2]) for p in pts], r, k, cut)
        return self

    def add(self, other, k=None, cut=False): return self._add(other, other.lo, other.hi, k, cut)

    def half(self, fn, k=0.01):
        """Keeps only what lies where fn(x, y, z) < 0 (a distance)."""
        self.ops.append((lambda P: fn(P[:, 0], P[:, 1], P[:, 2]), k, "keep")); return self

    def __call__(self, P):
        d = None
        for fn, k, cut in self.ops:
            e = fn(P)
            if d is None: d = e
            elif cut == "keep": d = -_smin(-d, -e, k)
            elif cut: d = -_smin(-d, e, k)
            else: d = _smin(d, e, k)
        return d

    def grad(self, P, e=1e-3):
        g = np.stack([(self(P + o) - self(P - o)) / (2 * e) for o in np.eye(3) * e], 1)
        return g

    def snap(self, P, off=0.0, n=3, lim=0.1):
        for _ in range(n):
            g = self.grad(P); l = np.maximum((g * g).sum(1), 1e-6); P = P - (np.clip((self(P) - off) / l, -lim, lim))[:, None] * g
        return P

    def normal(self, p):
        g = self.grad(np.array([p], float))[0]; return V3(g).normalized()

    def hit(self, org, to):
        """Walks from org in direction to until it touches the surface. Returns (point, normal)."""
        o, d = np.array(org, float), np.array(V3(to).normalized()); t = 0.0
        for _ in range(160):
            s = float(self((o + d * t)[None])[0])
            if abs(s) < 2e-5: break
            t += s * 0.7
            if t > 50: raise ValueError(f"nothing to hit from {org} towards {to}")
        p = V3(o + d * t); return p, self.normal(p)

    def face(self, x, z, far=-5.0): return self.hit((x, far, z), (0, 1, 0))

    def skin(self, h, color, relax=5):
        """One even mesh with cells of about h metres."""
        lo, hi = self.lo - 2.5 * h, self.hi + 2.5 * h
        if abs(lo[0] + hi[0]) < 1e-6: m = math.ceil(hi[0] / h) * h; lo[0], hi[0] = -m, m
        n = np.ceil((hi - lo) / h).astype(int) + 1
        ax = [lo[i] + h * np.arange(n[i]) for i in range(3)]; G = np.stack(np.meshgrid(*ax, indexing="ij"), -1).reshape(-1, 3)
        D = self(G).reshape(n); S = D < 0; acc = np.zeros((*(n - 1), 3)); cnt = np.zeros(n - 1)
        def cut(a, idx): return a[tuple(slice(i, a.shape[k] - 1 + i) for k, i in enumerate(idx))]
        for k in range(3):
            o = [0, 0, 0]
            for u in (0, 1):
                for w in (0, 1):
                    p = [0, 0, 0]; p[(k + 1) % 3], p[(k + 2) % 3] = u, w; q = list(p); q[k] = 1
                    d0, d1 = cut(D, p), cut(D, q); m = (d0 < 0) != (d1 < 0); t = np.where(m, d0 / np.where(m, d0 - d1, 1), 0)
                    e = np.zeros((*m.shape, 3)); e[..., k] = t; e[..., (k + 1) % 3] = u; e[..., (k + 2) % 3] = w
                    acc += e * m[..., None]; cnt += m
        on = cnt > 0; ids = -np.ones(n - 1, int); ids[on] = np.arange(on.sum())
        V = (np.argwhere(on) + acc[on] / cnt[on][:, None]) * h + lo; F = []
        for k in range(3):
            a, b = (k + 1) % 3, (k + 2) % 3; s0 = [slice(None)] * 3; s1 = [slice(None)] * 3; s0[k], s1[k] = slice(0, -1), slice(1, None)
            for g in np.argwhere(S[tuple(s0)] != S[tuple(s1)]):
                def c(u, w): q = g.copy(); q[a] += u; q[b] += w; return ids[tuple(q)]
                f = [c(-1, -1), c(0, -1), c(0, 0), c(-1, 0)]; F.append(f if S[tuple(g)] else f[::-1])
        V = self.snap(V, lim=h * 0.3); F = np.array(F); e = np.concatenate([F[:, [i, (i + 1) % 4]] for i in range(4)])
        for _ in range(relax):
            s = np.zeros_like(V); c = np.zeros(len(V)); np.add.at(s, e[:, 0], V[e[:, 1]]); np.add.at(s, e[:, 1], V[e[:, 0]]); np.add.at(c, e[:, 0], 1); np.add.at(c, e[:, 1], 1)
            V = self.snap(V + 0.5 * (s / c[:, None] - V), n=1, lim=h * 0.3)
        V = self.snap(V, n=2, lim=h * 0.15); T = []
        for f in F:
            a = np.linalg.norm(V[f[0]] - V[f[2]]); b = np.linalg.norm(V[f[1]] - V[f[3]])
            T += [(f[0], f[1], f[2]), (f[0], f[2], f[3])] if a <= b else [(f[0], f[1], f[3]), (f[1], f[2], f[3])]
        return Skin(self, V, T, color)


class Skin:
    """Triangles with a colour each. Everything here keeps the surface closed and smooth."""
    def __init__(self, clay, V, T, color): self.clay, self.V, self.T = clay, [np.array(v, float) for v in V], [tuple(int(i) for i in t) for t in T]; self.c = [color] * len(self.T); self.fx = [None] * len(self.T)

    def dye(self, fn, color=None, mat=None, glow=0.0, lift=0.0, snap=0.22, where=None, fine=1):
        """Colours the part of the surface where fn(x, y, z) > 0, cutting the triangles so that the edge is a clean line.
        lift raises it like a patch of felt. where(color) -> bool limits it to faces that have a certain colour."""
        for _ in range(fine): self._refine(fn, where)
        V = np.array(self.V); d = np.array(fn(V[:, 0], V[:, 1], V[:, 2]), float) + 1e-9; move = {}
        if where: used = {i for t, c in zip(self.T, self.c) if where(c) for i in t}
        for t, c in zip(self.T, self.c):
            if where and not where(c): continue
            for i in range(3):
                a, b = t[i], t[(i + 1) % 3]
                if (d[a] > 0) != (d[b] > 0):
                    s = d[a] / (d[a] - d[b])
                    for v, u, w in ((a, s, b), (b, 1 - s, a)):
                        if u < snap and u < move.get(v, (9,))[0]: move[v] = (u, w)
        for v, (u, w) in move.items(): self.V[v] = V[v] + (V[w] - V[v]) * u; d[v] = 0
        V = np.array(self.V); cuts, T, C_, X, sel = {}, [], [], [], []
        def mid(a, b):
            k = (min(a, b), max(a, b))
            if k not in cuts:
                a, b = k; p, q, dp, dq = V[a], V[b], d[a], d[b]
                for _ in range(4):
                    s = min(max(dp / (dp - dq), 0.05), 0.95); m = p + (q - p) * s; dm = float(fn(*m[:, None])[0] if np.ndim(fn(*m[:, None])) else fn(*m[:, None]))
                    if abs(dm) < 1e-5: break
                    if (dm > 0) == (dp > 0): p, dp = m, dm
                    else: q, dq = m, dm
                cuts[k] = len(self.V); self.V.append(m)
            return cuts[k]
        for t, c, x in zip(self.T, self.c, self.fx):
            sg = [0 if d[i] == 0 else (1 if d[i] > 0 else -1) for i in t]; skip = where and not where(c)
            if not (1 in sg and -1 in sg):
                T.append(t); C_.append(c); X.append(x); on = sum(sg) > 0
                if sum(map(abs, sg)) == 0:
                    g = sum(V[i] for i in t) / 3; on = np.ravel(fn(*g[:, None]))[0] > 0
                sel.append(bool(on) and not skip); continue
            poly = []
            for i in range(3):
                a, b = t[i], t[(i + 1) % 3]; poly.append((a, sg[i]))
                if sg[i] * sg[(i + 1) % 3] < 0: poly.append((mid(a, b), 0))
            for s in (1, -1):
                q = [i for i, g in poly if g * s >= 0]
                if len(q) == 4 and np.linalg.norm(np.subtract(self.V[q[1]], self.V[q[3]])) < np.linalg.norm(np.subtract(self.V[q[0]], self.V[q[2]])): q = q[1:] + q[:1]
                for i in range(1, len(q) - 1): T.append((q[0], q[i], q[i + 1])); C_.append(c); X.append(x); sel.append(s > 0 and not skip)
        self.T, self.c, self.fx = T, C_, X
        if self.clay and cuts: ks = list(cuts.values()); new = self.clay.snap(np.array([self.V[k] for k in ks]), n=2); [self.V.__setitem__(k, p) for k, p in zip(ks, new)]
        self.sel = sel
        for i, s in enumerate(sel):
            if s:
                if color is not None: self.c[i] = color
                if mat is not None or glow: self.fx[i] = (glow, mat if mat is not None else (x[1] if x else PAINT))
        if lift: self._lift(sel, lift, color)
        return self

    def _refine(self, fn, where):
        """Splits edges that the pattern crosses twice, so narrow stripes survive a coarse mesh."""
        V = np.array(self.V); E = {}
        for k, t in enumerate(self.T):
            if where and not where(self.c[k]): continue
            for i in range(3): E.setdefault((min(t[i], t[(i + 1) % 3]), max(t[i], t[(i + 1) % 3])), None)
        K = np.array(list(E)); f = lambda P: np.array(fn(P[:, 0], P[:, 1], P[:, 2]), float); a, b = f(V[K[:, 0]]) > 0, f(V[K[:, 1]]) > 0; M = (V[K[:, 0]] + V[K[:, 1]]) / 2; hit = (a == b) & ((f(M) > 0) != a)
        for t in (0.27, 0.73): P = V[K[:, 0]] * (1 - t) + V[K[:, 1]] * t; h = (a == b) & ~hit & ((f(P) > 0) != a); M[h] = P[h]; hit |= h
        if not hit.any(): return
        new = {}; P = self.clay.snap(M[hit], n=2) if self.clay else M[hit]
        for k, q in zip(K[hit], P): new[(int(k[0]), int(k[1]))] = len(self.V); self.V.append(q)
        T, C_, X = [], [], []
        for t, c, x in zip(self.T, self.c, self.fx):
            mids = [new.get((min(t[i], t[(i + 1) % 3]), max(t[i], t[(i + 1) % 3]))) for i in range(3)]; n = sum(q is not None for q in mids)
            if n == 3: out = [(t[0], mids[0], mids[2]), (mids[0], t[1], mids[1]), (mids[2], mids[1], t[2]), tuple(mids)]
            elif n == 2: i = next(i for i in range(3) if mids[i] is None); A, B, D = t[i], t[(i + 1) % 3], t[(i + 2) % 3]; p, q = mids[(i + 1) % 3], mids[(i + 2) % 3]; out = [(A, B, p), (A, p, q), (q, p, D)]
            elif n == 1: i = next(i for i in range(3) if mids[i] is not None); A, B, D = t[i], t[(i + 1) % 3], t[(i + 2) % 3]; out = [(A, mids[i], D), (mids[i], B, D)]
            else: out = [t]
            T += out; C_ += [c] * len(out); X += [x] * len(out)
        self.T, self.c, self.fx = T, C_, X

    def normals(self):
        if self.clay: g = self.clay.grad(np.array(self.V)); return g / np.maximum(np.linalg.norm(g, axis=1), 1e-9)[:, None]
        V = np.array(self.V); N = np.zeros_like(V)
        for a, b, c in self.T:
            n = np.cross(V[b] - V[a], V[c] - V[a])
            for i in (a, b, c): N[i] += n
        return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]

    def _lift(self, sel, lift, color):
        N = self.normals(); inn = [t for t, s in zip(self.T, sel) if s]; out = {i for t, s in zip(self.T, sel) if not s for i in t}; new = {}
        edges = {(t[i], t[(i + 1) % 3]) for t in inn for i in range(3)}; walls = [(a, b) for a, b in edges if (b, a) not in edges]
        for i in {i for t in inn for i in t}:
            p = self.V[i] + N[i] * lift
            if i in out or any(i in w for w in ()): new[i] = len(self.V); self.V.append(p)
            else: new[i] = i; self.V[i] = p
        low = {}
        for a, b in walls:
            for i in (a, b):
                if new[i] == i and i not in low: low[i] = len(self.V); self.V.append(self.V[i] - N[i] * lift)
        wc = {}
        for k, (t, s) in enumerate(zip(self.T, sel)):
            if s:
                self.T[k] = tuple(new[i] for i in t)
                for i in range(3): wc[(t[i], t[(i + 1) % 3])] = (self.c[k], self.fx[k])
        for a, b in walls:
            c, x = wc[(a, b)]; A, B = low.get(a, a), low.get(b, b); a2, b2 = new[a], new[b]
            self.T += [(A, B, b2), (A, b2, a2)]; self.c += [c, c]; self.fx += [x, x]; self.sel += [True, True]

    def take(self, sel=None):
        """Removes the selected faces (default: those of the last dye) and returns them as a new Skin."""
        sel = self.sel if sel is None else sel; o = Skin(self.clay, self.V, [], None)
        o.T = [t for t, s in zip(self.T, sel) if s]; o.c = [c for c, s in zip(self.c, sel) if s]; o.fx = [x for x, s in zip(self.fx, sel) if s]
        keep = [not s for s in sel]; self.T = [t for t, s in zip(self.T, keep) if s]; self.c = [c for c, s in zip(self.c, keep) if s]; self.fx = [x for x, s in zip(self.fx, keep) if s]
        return o

    def put(self, part, mat=PAINT, glow=0.0):
        used = sorted({i for t in self.T for i in t}); m = {k: i for i, k in enumerate(used)}; s = len(part.f)
        part.mesh([tuple(self.V[i]) for i in used], [tuple(m[i] for i in t) for t in self.T], list(self.c), mat=mat, glow=glow)
        for i, x in enumerate(self.fx):
            if x: part.fx[s + i] = x
        return part


# ================================================================================================= small soft things
def frame(n, up=(0, 0, 1)):
    """Right and up vectors of a plane with normal n."""
    n = V3(n).normalized(); u = V3(up); u = (u - n * n.dot(u))
    if u.length < 1e-4: u = V3((0, 1, 0)) - n * n.y
    u.normalize(); return u.cross(n), u


def dome(part, p, n, rx, ry, depth, color, seg=16, rings=5, sink=0.35, over=100, up=(0, 0, 1), roll=0, mat=PAINT, glow=0.0, pinch=0.0, shape=None):
    """Button-like cap sitting on a surface: centre p, normal n, half width rx, half height ry. color may be fn(u, v) with u, v in -1..1.
    Returns at(u, v) -> (point, normal) on its skin, to put highlights on."""
    n = V3(n).normalized(); r, u = frame(n, up); a = math.radians(roll); r, u = r * math.cos(a) + u * math.sin(a), u * math.cos(a) - r * math.sin(a); c = V3(p) - n * depth * sink
    def pos(phi, th):
        x, y = math.sin(phi) * math.cos(th), math.sin(phi) * math.sin(th); w = 1 + pinch * y
        if shape: x, y = shape(x, y)
        return c + r * (rx * x * w) + u * (ry * y) + n * (depth * math.cos(phi))
    V, F, K = [pos(0, 0)], [], []
    for j in range(1, rings + 1): V += [pos(math.radians(over) * j / rings, TAU * i / seg) for i in range(seg)]
    def col(j, i):
        if not callable(color): return color
        s = math.sin(math.radians(over) * (j + 0.5) / rings); t = TAU * (i + 0.5) / seg; return color(s * math.cos(t), s * math.sin(t))
    for i in range(seg): F.append((0, 1 + i, 1 + (i + 1) % seg)); K.append(col(0, i))
    for j in range(rings - 1):
        for i in range(seg): a, b = 1 + j * seg + i, 1 + j * seg + (i + 1) % seg; F.append((a, a + seg, b + seg, b)); K.append(col(j + 1, i))
    part.mesh(V, F, K, mat=mat, glow=glow)
    def at(x, y):
        s = min(math.hypot(x, y), 1); phi = math.asin(s); th = math.atan2(y, x); q = pos(phi, th); m = (r * (x / rx) + u * (y / ry) + n * (math.cos(phi) / depth)).normalized(); return q, m
    return at


def eye(part, clay, x, z, rx, rz, color=C.black, depth=None, low=None, shine=1.0, seg=18, rings=5, roll=0, spark=(-0.34, 0.42), org=None, to=(0, 1, 0), sink=0.35):
    """Glossy toy eye with two highlights on the same side for both eyes. low = colour of the soft reflection along the bottom."""
    p, n = clay.hit(org or (x, -5, z), to); depth = depth or min(rx, rz) * 0.6
    c = (lambda u, v: mix(color, low, max(0, min(1, (-v - 0.35) * 1.7)) * (1 - abs(u) * 0.5))) if low else color
    at = dome(part, p, n, rx, rz, depth, c, seg, rings, sink, roll=roll)
    if shine:
        q, m = at(spark[0], spark[1]); dome(part, q, m, rx * 0.30 * shine, rz * 0.34 * shine, depth * 0.10, C.white, 10, 2, 0.1, 90, glow=0.5)
        q, m = at(-spark[0] * 1.05, -spark[1] * 0.95); dome(part, q, m, rx * 0.13 * shine, rz * 0.14 * shine, depth * 0.06, C.white, 8, 1, 0.1, 90, glow=0.5)
    return at


def stroke(part, clay, pts, r, color, off=0.0, seg=5, steps=4, taper=0.35, mat=PAINT, glow=0.0, to=(0, 1, 0), far=5.0):
    """A soft line drawn on the surface through (x, z) points seen from the front (or along `to`)."""
    d = V3(to).normalized(); rr, uu = frame(-d); P = []
    for a, b in pts: q, n = clay.hit(rr * a + uu * b - d * far if to != (0, 1, 0) else (a, -far, b), d); P.append(q + n * off)
    R = r if isinstance(r, list) else [r * (taper if i in (0, len(P) - 1) else 1) for i in range(len(P))]
    return part.tube(P, R, color, seg, smooth_steps=steps, mat=mat, glow=glow)


def tuft(part, p, n, to, length, width, color, flat=0.5, seg=6, bend=0.5, sink=0.3, mat=WOOL, glow=0.0, tip=None, blunt=0.80):
    """One soft lock of fur: a fat drop that grows out of the skin at p (normal n) and leans towards `to`. blunt near 1 = round end, near 0.5 = pointed."""
    n = V3(n).normalized(); to = V3(to); t = (to - n * n.dot(to)); t = t.normalized() if t.length > 1e-5 else frame(n)[1]; s = t.cross(n); V, F, K = [], [], []; rows = ((0, 0.74), (blunt * 0.52, 1.0), (blunt, 0.66))
    for a, w in rows:
        w *= width; c = V3(p) - n * (width * sink * (1 - a)) + t * (length * a) + n * (length * bend * a * a); ax = (t + n * (2 * bend * a)).normalized(); m = s.cross(ax) * -1
        for i in range(seg): th = TAU * i / seg; V.append(c + s * (math.cos(th) * w / 2) + m * (math.sin(th) * w / 2 * flat))
    V.append(V3(p) + t * length + n * (length * bend)); last = 2 * seg
    if (V[1] - V[0]).cross(V[seg] - V[0]).dot((V[0] + V[1]) / 2 - sum(V[:seg], V3()) / seg) < 0: turn = -1
    else: turn = 1
    for j in range(2):
        for i in range(seg): a, b = j * seg + i, j * seg + (i + 1) % seg; F.append((a, b, b + seg, a + seg)[::turn]); K.append(mix(color, tip, j / 2) if tip else color)
    for i in range(seg): F.append((last + i, last + (i + 1) % seg, len(V) - 1)[::turn]); K.append(tip or color)
    part.mesh(V, F, K, mat=mat, glow=glow); return part


def scatter(skin, n, keep=None, seed=3, gap=None):
    """Evenly spread points on a skin: [(point, normal)]. keep(point, normal) -> bool."""
    V = np.array(skin.V); T = np.array(skin.T); a = np.linalg.norm(np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]), axis=1); rnd = np.random.RandomState(seed); m = n * 14
    t = rnd.choice(len(T), m, p=a / a.sum()); u, w = rnd.rand(m), rnd.rand(m); f = u + w > 1; u[f], w[f] = 1 - u[f], 1 - w[f]
    P = V[T[t, 0]] + (V[T[t, 1]] - V[T[t, 0]]) * u[:, None] + (V[T[t, 2]] - V[T[t, 0]]) * w[:, None]
    N = skin.clay.grad(P); N /= np.linalg.norm(N, axis=1)[:, None]; gap = gap or math.sqrt(a.sum() / 2 / n) * 0.75; out = []
    for p, q in zip(P, N):
        if keep and not keep(V3(p), V3(q)): continue
        if out and min(np.linalg.norm(np.array([o[0] for o in out]) - p, axis=1)) < gap: continue
        out.append((p, q))
        if len(out) >= n: break
    return [(V3(p), V3(q)) for p, q in out]


# ================================================================================================= rig
class Rig(Model):
    def __init__(self, name, smooth=50, **kw):
        super().__init__(name, smooth, **kw); self.blind, self.hide, self.looks, self.bright = {}, set(), [], {}

    def ignore(self, names, others):
        """The baked shadows on these parts behave as if the other parts did not exist."""
        for n in names.split(): self.blind.setdefault(n, set()).update(others.split())
        return self

    def save(self, *a, **kw):
        """Blender's FBX exporter turns grandchildren (body > head > ear) by 90 degrees and puts them in the wrong place when it bakes the axes.
        While this model is exported, a corrected version of that one function takes its place: child = G * local * G^-1, at any depth."""
        from io_scene_fbx.fbx_utils import ObjectWrapper as W
        old = W.fbx_object_matrix
        def fixed(ob, data, rest=False, local_space=False, global_space=False):
            up = ob.parent
            if not local_space and not global_space and up and ob._tag == up._tag == "OB" and ob.has_valid_parent(data.objects) and ob.use_bake_space_transform(data) and up.use_bake_space_transform(data):
                return data.settings.global_matrix @ ob.matrix_local @ data.settings.global_matrix_inv
            return old(ob, data, rest, local_space, global_space)
        W.fbx_object_matrix = fixed
        try: return super().save(*a, **kw)
        finally: W.fbx_object_matrix = old

    def _objects(self):
        full, par, groups, keep = self.parts, {n: p.parent for n, p in self.parts.items()}, {}, {}
        for n in full: groups.setdefault(frozenset(self.blind.get(n, ())), []).append(n)
        for p in full.values(): p.parent = None
        for blind, mine in groups.items():
            self.parts = {n: p for n, p in full.items() if n in mine or n not in blind}; obs = super()._objects()
            for n, o in obs.items():
                if n in mine: keep[n] = o; o.name = "tmp_" + n
                else: bpy.data.objects.remove(o)
        self.parts = full
        for n, o in keep.items(): o.name = n; o.data.name = n; full[n].parent = par[n]
        for n, k in self.bright.items():                                                              # bright[part] = how much of the baked shadow stays (0..1)
            for d in keep[n].data.color_attributes["Col"].data: c = d.color_srgb; d.color_srgb = (c[0], c[1], c[2], 1 - (1 - c[3]) * k)
        for n, o in keep.items():
            if par[n]: o.parent = keep[par[n]]; o.location = full[n].pivot - full[par[n]].pivot
        bpy.context.view_layer.update(); return {n: keep[n] for n in full}

    def _shot(self, obs, view, zoom):
        for o in obs: o.hide_render = o.name in self.hide
        if not LAB: return super()._shot(obs, view, zoom)
        self._lab(obs, [dict(view=view, zoom=zoom)] + self.looks)

    def _lab(self, obs, looks):
        """Work preview: every look (view, zoom, pose, hide, at) as its own quick picture in BT_LAB."""
        print("[kit]  ", " ".join(f"{n}:{sum(len(f) - 2 for f in p.f)}" for n, p in self.parts.items()))
        sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE_NEXT"; sc.eevee.taa_render_samples = 24; sc.render.resolution_x = sc.render.resolution_y = int(os.environ.get("BT_SIZE", 560)); sc.view_settings.view_transform = "Standard"
        mt = bpy.data.materials.new("lab"); mt.use_nodes = True; nt = mt.node_tree; bs = nt.nodes["Principled BSDF"]; vc = nt.nodes.new("ShaderNodeVertexColor"); vc.layer_name = "Col"; mx = nt.nodes.new("ShaderNodeMixRGB"); mx.blend_type = "MULTIPLY"; mx.inputs[0].default_value = 1
        nt.links.new(vc.outputs[0], mx.inputs[1]); nt.links.new(vc.outputs[1], mx.inputs[2]); uv = nt.nodes.new("ShaderNodeUVMap"); uv.uv_map = "Fx"; sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(uv.outputs[0], sp.inputs[0]); ml = nt.nodes.new("ShaderNodeMath"); ml.operation = "MULTIPLY"; ml.inputs[1].default_value = 2
        nt.links.new(sp.outputs[0], ml.inputs[0]); nt.links.new(mx.outputs[0], bs.inputs["Base Color"]); nt.links.new(vc.outputs[0], bs.inputs["Emission Color"]); nt.links.new(ml.outputs[0], bs.inputs["Emission Strength"]); bs.inputs["Roughness"].default_value = 0.6; mt.use_backface_culling = True
        for o in obs: o.data.materials.clear(); o.data.materials.append(mt)
        wd = bpy.data.worlds.new("w"); sc.world = wd; wd.use_nodes = True; bg = wd.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.55, 0.72, 0.85, 1); bg.inputs[1].default_value = 0.75
        su = bpy.data.lights.new("sun", "SUN"); su.energy = 3.4; su.angle = 0.06; su.color = (1, 0.93, 0.80); so = bpy.data.objects.new("sun", su); bpy.context.collection.objects.link(so); cam = bpy.data.cameras.new("cam"); cam.lens = 60; co = bpy.data.objects.new("cam", cam); bpy.context.collection.objects.link(co); sc.camera = co
        fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-99, -99, 0), (99, -99, 0), (99, 99, 0), (-99, 99, 0)], [], [(0, 1, 2, 3)]); fo = bpy.data.objects.new("floor", fl); bpy.context.collection.objects.link(fo); fm = bpy.data.materials.new("floor"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.78, 0.55, 0.30, 1); fl.materials.append(fm)
        home = {o: o.location.copy() for o in obs}; by = {o.name: o for o in obs}
        for n, look in enumerate(looks):
            for o in obs: o.rotation_euler = (0, 0, 0); o.location = home[o]; o.scale = (1, 1, 1); o.hide_render = o.name in look.get("hide", self.hide)
            for part, ps in look.get("pose", {}).items(): o = by[part]; o.rotation_euler = [math.radians(a) for a in ps.get("rot", (0, 0, 0))]; o.location = home[o] + V3(ps.get("move", (0, 0, 0))); o.scale = ps.get("scale", (1, 1, 1))
            bpy.context.view_layer.update(); P = [o.matrix_world @ V3(c) for o in obs if not o.hide_render for c in o.bound_box]; lo, hi = (V3([f(p[i] for p in P) for i in range(3)]) for f in (min, max)); mid, rad = look.get("at", (lo + hi) / 2), (hi - lo).length / 2; mid = V3(mid)
            fo.location.z = min(lo.z, 0) if self.ground or self.name == "cat" else lo.z - rad * 0.5; a, t = (math.radians(q) for q in look.get("view", (28, 18))); d = V3((math.sin(a) * math.cos(t), -math.cos(a) * math.cos(t), math.sin(t)))
            so.rotation_euler = (math.radians(48), math.radians(12), math.radians(-35 + (look.get("view", (0, 0))[0] if look.get("follow") else 0)))
            co.location = mid + d * rad * 3.7 / look.get("zoom", 1); co.rotation_euler = (mid - co.location).to_track_quat("-Z", "Y").to_euler(); cam.clip_end = 1000; cam.clip_start = 0.01
            fo.hide_render = look.get("view", (0, 0))[1] < 0
            sc.render.filepath = os.path.join(LAB, f"{self.name}__{n}.png"); sc.render.image_settings.file_format = "PNG"; bpy.ops.render.render(write_still=True)


# ================================================================================================= cat
def gray(v): return (v, v, v)


PAW = mix(C.cream, C.white, 0.35)
CAT_HEAD = (0, -0.235, 0.415)


def cat_head_clay():
    h = Clay(0.05); x, y, z = CAT_HEAD
    h.egg((0, y, z), (0.182, 0.150, 0.148)).egg((0.088, y - 0.052, z - 0.050), (0.088, 0.085, 0.078), both=True).egg((0, y + 0.02, z + 0.06), (0.135, 0.12, 0.095))
    h.egg((0.031, y - 0.142, z - 0.053), (0.044, 0.036, 0.035), k=0.018, both=True).egg((0, y - 0.122, z - 0.088), (0.036, 0.032, 0.026), k=0.016)
    return h


def resize(m, names, about, k):
    """Scales finished parts (and their pivots) about a point."""
    o = V3(about)
    for n in names.split(): p = m.parts[n]; p.v = [o + (v - o) * k for v in p.v]; p.pivot = o + (p.pivot - o) * k


def band2(u, v, u0, v0, u1, v1, r0, r1):
    """Distance-like function of a round-ended tapered bar in the plane (u, v): > 0 inside."""
    du, dv = u1 - u0, v1 - v0; t = np.clip(((u - u0) * du + (v - v0) * dv) / (du * du + dv * dv), 0, 1)
    return r0 + (r1 - r0) * t - np.hypot(u - u0 - t * du, v - v0 - t * dv)


def cat():
    m = Rig("cat", smooth=100, ao=0.62); base, dark = gray(0.93), gray(0.50); hx, hy, hz = CAT_HEAD; plain = lambda k: k == base
    # body: one fat bean
    b = m.part("body", (0, 0.165, 0.21)); c = Clay(0.08)
    c.egg((0, -0.075, 0.245), (0.142, 0.150, 0.138)).egg((0, 0.055, 0.232), (0.168, 0.17, 0.148)).egg((0, 0.170, 0.248), (0.164, 0.138, 0.155)).limb([(0, -0.08, 0.28), (0, -0.175, 0.36)], [0.105, 0.085])
    s = c.skin(0.041, base)
    s.dye(lambda x, y, z: 0.082 - np.hypot(x * 0.8, (z - 0.205) * 0.6) - np.maximum(y + 0.10, 0) * 0.55 - np.maximum(z - 0.30, 0) * 0.6, PAW, snap=0.35)          # bib
    for y0, r0, r1, end in ((-0.052, 0.026, 0.023, 0.300), (0.048, 0.031, 0.022, 0.225), (0.150, 0.031, 0.022, 0.225), (0.243, 0.026, 0.021, 0.262)):
        s.dye(lambda x, y, z: band2(y, z, y0, 0.42, y0 + (0.42 - end) * 0.22, end, r0, r1), dark, where=plain, snap=0.35)
    s.put(b, WOOL)
    for k in range(3): a = k - 1; q, n = c.face(a * 0.040, 0.268 - 0.014 * abs(a)); tuft(b, q, n, (a * 0.45, -0.1, -1), 0.085 - 0.012 * abs(a), 0.082, PAW, bend=0.16, seg=6)
    # head
    h = m.part("head", (0, -0.150, 0.335), "body"); c = cat_head_clay(); s = c.skin(0.0355, base)
    s.dye(lambda x, y, z: np.where(y < hy - 0.03, np.maximum(0.056 - np.hypot(x * 0.74, (z - hz + 0.066) * 0.86), 0.027 - np.abs(x) - np.maximum(z - hz + 0.005, 0) * 0.37), -0.02), PAW, snap=0.35)   # muzzle and blaze
    s.dye(lambda x, y, z: np.where(y < hy, 0.068 - np.hypot(x - 0.090, (z - hz - 0.014) * 0.86), -0.02), dark, where=plain, snap=0.35)      # a patch over one eye
    for x0, r, lo in ((0, 0.0165, 0.100), (0.052, 0.0145, 0.112), (-0.052, 0.0145, 0.112)):
        s.dye(lambda x, y, z: np.where(z > hz + 0.05, band2(x, y, x0, hy - 0.124 + abs(x0) * 0.35, x0 * 1.1, hy - 0.02, r * 0.9, r * 1.2), -0.02), dark, where=plain, snap=0.25, fine=2)
    s.dye(lambda x, y, z: np.where(np.abs(x) > 0.07, band2(y, z, hy - 0.030, hz - 0.066, hy + 0.12, hz - 0.030, 0.017, 0.024), -0.02), dark, where=plain, snap=0.3, fine=2)
    s.put(h, WOOL)
    for sx in (1, -1):
        for k in range(2): q, n = c.face(sx * 0.058, hz - 0.054 - k * 0.018); h.tube([q - n * 0.004, q + V3((sx * 0.070, -0.012, 0.010 - k * 0.026)), q + V3((sx * 0.135, 0.022, 0.006 - k * 0.048))], [0.0036, 0.0032, 0.0014], gray(0.99), 3, smooth_steps=2)
    q, n = c.face(0, hz - 0.030); dome(h, q + n * 0.002, n + V3((0, 0, 0.35)), 0.0195, 0.0130, 0.013, C.coral, 10, 3, 0.2, pinch=0.45)
    for sx in (1, -1): stroke(h, c, [(0, hz - 0.044), (sx * 0.004, hz - 0.066), (sx * 0.021, hz - 0.075), (sx * 0.039, hz - 0.063)], 0.0035, C.ink, 0.0006, seg=4, steps=2)
    q, n = c.face(0, hz - 0.082); dome(h, q, n, 0.0125, 0.0115, 0.006, C.pink, 8, 2, 0.2)
    # ears
    for sx, nm in ((1, "ear_l"), (-1, "ear_r")):
        o = V3((sx * 0.100, hy + 0.012, hz + 0.092)); e = m.part(nm, o, "head"); ec = Clay(0.02); R = Euler((math.radians(-8), math.radians(sx * 19), math.radians(sx * 10))).to_matrix(); w = lambda a, b, c: o + R @ V3((a, b, c))
        tip = w(sx * 0.006, 0.002, 0.104); [ec.limb([w(a, 0.010 * (a != 0), -0.030), tip], [0.028, 0.0125]) for a in (-0.070, -0.024, 0.024, 0.070)]; ec.egg(w(0, -0.053, 0.008), (0.054, 0.038, 0.060), k=0.016, cut=True)
        es = ec.skin(0.0235, dark if sx > 0 else base); RT = np.array(R)
        L = (np.array(es.V) - np.array(o)) @ RT; t = np.clip((L[:, 2] - 0.050) / (L[:, 2].max() - 0.050), 0, 1); L[:, 0] = sx * 0.006 + (L[:, 0] - sx * 0.006) * (1 - 0.70 * t ** 2.4); L[:, 1] *= 1 - 0.50 * t ** 2.4; L[:, 2] += 0.010 * t * t; es.V = [np.array(q) for q in L @ RT.T + np.array(o)]; es.clay = None      # a soft point
        def inner(x, y, z): q = (np.stack([x, y, z], -1) - np.array(o)) @ RT; a, b, c = q[..., 0], q[..., 1], q[..., 2]; return np.where(b < 0.004, np.minimum(0.060 - np.abs(a) - np.maximum(c, -0.05) * 0.62, 0.078 - c), -0.02)
        es.dye(inner, mix(C.pink, C.cream, 0.35), snap=0.35); es.put(e, WOOL)
    # eyes: huge, warm, a little surprised
    e = m.part("eyes", (0, hy - 0.1, hz + 0.01), "head"); ring, iris = C.ink, mix(C.mustard, C.leaf, 0.28)
    for sx in (1, -1):
        q, n = c.face(sx * 0.076, hz + 0.004); n = (n + V3((0, -0.45, 0))).normalized(); at = dome(e, q, n, 0.0465, 0.0510, 0.024, lambda u, v: ring if math.hypot(u, v) > 0.88 else (shade(iris, 0.28) if v < -0.3 else iris), 18, 5, 0.45)
        q, n2 = at(0, 0.02); dome(e, q, n2, 0.0305, 0.0385, 0.0052, C.black, 14, 2, 0.35, 96)
        q, n2 = at(-0.30, 0.40); dome(e, q + n2 * 0.0035, n2, 0.0135, 0.0150, 0.003, C.white, 9, 2, 0.2, 90, glow=0.5)
        q, n2 = at(0.30, -0.36); dome(e, q + n2 * 0.0025, n2, 0.0065, 0.0070, 0.002, C.white, 7, 1, 0.2, 90, glow=0.5)
    z = m.part("eyes_shut", (0, hy - 0.1, hz + 0.01), "head")
    for sx in (1, -1): stroke(z, c, [(sx * 0.076 + a * 0.042, hz - 0.012 + 0.034 * (1 - a * a)) for a in (-1, -0.6, 0, 0.6, 1)], 0.0068, C.ink, 0.002, seg=5, steps=2, taper=0.6)
    # collar and bell
    k = m.part("collar", (0, -0.150, 0.335), "head"); R = Euler((math.radians(62), 0, 0)).to_matrix(); o = V3((0, -0.148, 0.327)); P = [o + R @ V3((math.cos(TAU * i / 16) * 0.114, math.sin(TAU * i / 16) * 0.106, 0)) for i in range(16)]
    k.tube(P, 0.0175, C.tomato, 5, True, mat=KNIT); q = min(P, key=lambda p: p.z + p.y) + V3((0, -0.026, -0.016)); k.ball(0.032, q, C.mustard, 10, 6, mat=METAL); k.tube([q + V3((math.cos(TAU * i / 10) * 0.032, math.sin(TAU * i / 10) * 0.032, 0)) for i in range(10)], 0.0046, C.brass, 3, True, mat=METAL)
    dome(k, q + V3((0, -0.025, -0.018)), (0, -0.8, -0.55), 0.0080, 0.0080, 0.004, C.ink, 7, 1, 0.1)
    # legs: long stumps whose upper half hides in the body, so sitting can slide them out
    for nm, x, y, top, fr in (("leg_fl", 0.080, -0.110, 0.23, 1), ("leg_fr", -0.080, -0.110, 0.23, 1), ("leg_bl", 0.092, 0.180, 0.20, 0), ("leg_br", -0.092, 0.180, 0.20, 0)):
        l = m.part(nm, (x, y, 0.19), "body"); c = Clay(0.03); c.limb([(x * 0.86, y + 0.006, top), (x, y, 0.06)], [0.056, 0.052])
        if not fr: c.egg((x * 1.02, y - 0.012, 0.155), (0.064, 0.094, 0.080))
        c.egg((x, y - 0.026, 0.040), (0.058, 0.072, 0.041)).half(lambda x, y, z: 0.003 - z, 0.012); s = c.skin(0.0355, base); s.dye(lambda x, y, z: 0.086 - z + 0.008 * np.sin(x * 110), PAW, snap=0.35); s.put(l, WOOL)
        for d in (-1, 1): stroke(l, c, [(x + d * 0.019, 0.050), (x + d * 0.020, 0.024)], 0.0034, mix(C.sand, C.dune, 0.5), 0, seg=3, steps=1, taper=1)
        for d, f, r in ((0, 0.010, 0.017), (-1, -0.024, 0.0085), (0, -0.034, 0.0085), (1, -0.024, 0.0085)): q, n = c.hit((x + d * 0.020, y - 0.026 + f, -2), (0, 0, 1)); dome(l, q, n, r * 1.15, r, 0.003, C.pink, 7, 1, 0.2, 90, up=(0, -1, 0))
    # tail, three links along one curve
    Q = [(0, 0.262, 0.290), (0, 0.330, 0.306), (0, 0.380, 0.350), (0, 0.400, 0.415), (0, 0.398, 0.485), (0, 0.388, 0.555), (0, 0.392, 0.625), (0, 0.425, 0.685), (0, 0.480, 0.705)]; par = "body"
    for nm, i, j in (("tail_1", 0, 3), ("tail_2", 3, 6), ("tail_3", 6, 8)):
        t = m.part(nm, Q[i], par); par = nm; c = Clay(0.02); c.limb(Q[i:j + 1], 0.0425); s = c.skin(0.031, base); a = V3(Q[i]); d = (V3(Q[j]) - a); L = d.length; d = d.normalized(); along = lambda x, y, z: (x - a.x) * d.x + (y - a.y) * d.y + (z - a.z) * d.z
        if i < 6: s.dye(lambda x, y, z: 0.023 - np.abs(along(x, y, z) - L * 0.60), dark, snap=0.35)
        else: s.dye(lambda x, y, z: along(x, y, z) - L * 0.05, dark, snap=0.35)
        s.put(t, WOOL)
    global CAT_TOP; o = V3((0, -0.150, 0.335)); CAT_TOP = o + (cat_head_clay().hit((0, hy + 0.004, 3), (0, 0, -1))[0] - o) * 1.10; print("[kit]   cat head top", tuple(round(v, 3) for v in CAT_TOP))
    resize(m, "head ear_l ear_r eyes eyes_shut", (0, -0.150, 0.335), 1.10)
    m.ignore("body head ear_l ear_r collar tail_1 leg_fl leg_fr leg_bl leg_br", "eyes eyes_shut").ignore("eyes", "eyes_shut").ignore("eyes_shut", "eyes"); m.ignore("body", "leg_fl leg_fr leg_bl leg_br collar").ignore("leg_fl leg_fr leg_bl leg_br", "body"); m.hide = {"eyes_shut"}
    th = 43; sit = {"body": dict(rot=(-th, 0, 0), move=(0, 0, -0.065)), "head": dict(rot=(th - 2, 0, 0)), "leg_fl": dict(rot=(th, 0, 0), move=(-0.012, 0.065, -0.114)), "leg_fr": dict(rot=(th, 0, 0), move=(0.012, 0.065, -0.114)),
           "leg_bl": dict(rot=(th, 0, 0), move=(0.035, -0.114, -0.01)), "leg_br": dict(rot=(th, 0, 0), move=(-0.035, -0.114, -0.01)), "tail_1": dict(rot=(20, 0, 0))}
    m.looks = [dict(view=(0, 5)), dict(view=(90, 10)), dict(view=(150, 30)), dict(view=(25, 12), pose=sit, hide=["eyes"]), dict(view=(80, 8), pose=sit, hide=["eyes"])]
    m.save(view=(28, 14))


# ---- hats: origin = the top of the cat's head (CAT_TOP); each dips a little below it, following the skull
def cat_hat_1():
    """Party hat, a bit crooked, striped like a barber's pole, with a wool bobble."""
    m = Rig("cat_hat_1", smooth=50, ao=0.6, ground=False); b = m.part("hat"); seg = 18; V, F, K, n = [], [], [], 8; cols = [C.teal, C.cream, C.tomato, C.cream, C.mustard, C.cream]
    for j in range(n + 1):
        t = j / n; r = 0.078 * (1 - t) ** 0.94 + 0.004; cx = 0.020 * t * t
        for i in range(seg): a = TAU * (i / seg + t * 0.36); V.append((cx + r * math.cos(a), r * math.sin(a) * 0.96, -0.018 + 0.178 * t))
    for j in range(n):
        for i in range(seg): a, c = j * seg + i, j * seg + (i + 1) % seg; F.append((a, c, c + seg, a + seg)); K.append(cols[(i // 3) % 6])
    b.mesh(V, F, K); b.mesh(V[:seg], [tuple(range(seg))[::-1]], C.plum)
    b.tube([(0.079 * math.cos(TAU * i / 18), 0.076 * math.sin(TAU * i / 18), -0.016 + 0.004 * math.sin(i * 1.4)) for i in range(18)], 0.0075, C.mustard, 6, True, mat=WOOL)
    rnd = random.Random(2); o = V3((0.021, 0, 0.170)); b.ball(0.023, o, C.coral, 10, 6, mat=WOOL)
    for k in range(15): z = 1 - (k + 0.5) / 7.5; a = k * 2.4; r = math.sqrt(1 - z * z); b.ball(0.0115, o + V3((r * math.cos(a), r * math.sin(a), z)) * 0.0185, C.coral if k % 3 else C.pink, 6, 4, mat=WOOL)
    m.looks = [dict(view=(70, 5))]; m.save(view=(20, 14))


def cat_hat_2():
    """A very small cowboy hat with a very large opinion of itself."""
    m = Rig("cat_hat_2", smooth=45, ao=0.65, ground=False); b = m.part("hat"); felt, under = C.dune, shade(C.dune, -0.28); seg = 28
    def brim(r, a, top): x, y = math.cos(a), math.sin(a); s = r / 0.135; return (x * r * 1.02, y * r * 0.92, 0.002 + 0.046 * abs(x) ** 2.4 * max(s - 0.45, 0) ** 1.3 * 2.0 - 0.014 * abs(y) ** 3 * s * s + (0.007 if top else 0))
    R = [0.058, 0.080, 0.104, 0.126, 0.135]; V, F, K = [], [], []
    for top in (1, 0):
        for r in R: V += [brim(r, TAU * i / seg, top) for i in range(seg)]
    for s in (0, 1):
        for j in range(4):
            for i in range(seg):
                a, c = (s * 5 + j) * seg + i, (s * 5 + j) * seg + (i + 1) % seg; f = (a, a + seg, c + seg, c); F.append(f if s == 0 else f[::-1]); K.append(felt if s == 0 else under)
    for i in range(seg): a, c = 4 * seg + i, 4 * seg + (i + 1) % seg; F.append((a, a + 5 * seg, c + 5 * seg, c)); K.append(C.wood_dark)
    b.mesh(V, F, K)
    c = Clay(0.02); c.egg((0, 0, 0.035), (0.066, 0.070, 0.070)).egg((0, -0.004, 0.070), (0.056, 0.060, 0.046)).limb([(0, -0.07, 0.122), (0, 0.06, 0.128)], [0.023, 0.020], k=0.03, cut=True).egg((0.052, -0.050, 0.092), 0.020, k=0.028, cut=True, both=True).half(lambda x, y, z: -0.012 - z, 0.004)
    s = c.skin(0.0155, felt); s.dye(lambda x, y, z: 0.012 - np.abs(z - 0.020), C.tomato, lift=0.005); s.put(b)
    p, n = c.face(0, 0.024); star = [(math.sin(TAU * i / 10) * r, math.cos(TAU * i / 10) * r) for i in range(10)[::-1] for r in [0.019 if i % 2 == 0 else 0.0085]]; b.prism(star, 0.008, p + n * 0.006, C.mustard, (-8, 0, 0), bevel=0.0015, mat=METAL)
    q = c.hit((1, 0.0, 0.026), (-1, 0, 0))[0]; fe = [(0, 0), (0.012, 0.012), (0.018, 0.034), (0.016, 0.060), (0.004, 0.092), (-0.010, 0.066), (-0.013, 0.036), (-0.008, 0.012)]; b.prism(fe, 0.007, q + V3((0.004, 0, -0.004)), C.teal, (0, 14, 62), bevel=0.0025); b.tube([q + V3((0.004, 0, 0)), q + V3((0.022, 0.0, 0.080))], [0.0030, 0.0012], C.cream, 4)
    m.looks = [dict(view=(80, 8))]; m.save(view=(24, 20))


def cat_hat_3():
    """Hard hat. Safety first."""
    m = Rig("cat_hat_3", smooth=45, ao=0.65, ground=False); b = m.part("hat"); y = C.mustard; seg = 24; R = [(0.094, -0.016), (0.096, 0.000), (0.092, 0.026), (0.079, 0.052), (0.056, 0.072), (0.028, 0.083), (0, 0.086)]
    b.lathe(R, (0, 0.004, 0), y, seg=seg, scale=(1, 1.1, 1)); b.lathe([(0, 0.02), (0.086, -0.015)], (0, 0.004, 0), shade(y, -0.45), seg=seg, scale=(1, 1.1, 1), rot=(180, 0, 0))
    out = []                                                                                                        # brim: long in front
    for i in range(seg): a = TAU * i / seg; f = max(0, -math.sin(a)) ** 2.2; r = 0.108 + 0.046 * f; out.append((r * math.cos(a), 0.004 + r * 1.06 * math.sin(a), -0.013 - 0.010 * f))
    inn = [(0.090 * math.cos(TAU * i / seg), 0.004 + 0.099 * math.sin(TAU * i / seg), -0.008) for i in range(seg)]; V = inn + out + [(p[0], p[1], p[2] - 0.010) for p in out] + [(p[0], p[1], p[2] - 0.010) for p in inn]; F = []
    for j in range(3):
        for i in range(seg): a, c = j * seg + i, j * seg + (i + 1) % seg; F.append((a, a + seg, c + seg, c))
    b.mesh(V, F, shade(y, -0.06)); b.tube(out, 0.0068, shade(y, 0.15), 5, True)
    for x, h in ((0, 1.0), (0.034, 0.93), (-0.034, 0.93)):                                                              # ribs
        P = [(x * (1 - 0.35 * abs(math.cos(t)) ** 4), 0.004 - math.cos(t) * 0.100 * h, 0.002 + math.sin(t) * 0.084 * h) for t in [math.radians(14 + 152 * k / 8) for k in range(9)]]; b.tube(P, [0.005] + [0.0095 if not x else 0.0078] * 7 + [0.005], shade(y, 0.12), 6)
    b.cyl(0.023, 0.016, (0, -0.094, 0.030), C.iron, (78, 0, 0), seg=12, bevel=0.004, mat=METAL); b.cyl(0.0175, 0.006, (0, -0.1085, 0.033), C.bulb, (78, 0, 0), seg=12, bevel=0.002, mat=NEON, glow=0.9)
    for sx in (1, -1): b.box((0.004, 0.044, 0.026), (sx * 0.0975, 0.006, 0.010), C.tomato, (0, sx * -8, 0), bevel=0.0015)
    m.looks = [dict(view=(80, 8))]; m.save(view=(26, 22))


def cat_hat_4():
    """A crown, upholstered."""
    m = Rig("cat_hat_4", smooth=45, ao=0.65, ground=False); b = m.part("hat"); g = C.mustard; n = 7; seg = n * 6; V, F, K = [], [], []
    def top(i): t = (i % 6) / 6; return 0.046 + 0.054 * (1 - abs(t - 0.5) * 2) ** 0.9 if t else 0.046
    ring = [(0.074, lambda i: -0.010), (0.078, lambda i: 0.022), (0.088, lambda i: 0.022 + (top(i) - 0.022) * 0.55), (0.100, top), (0.092, top), (0.0805, lambda i: 0.022 + (top(i) - 0.022) * 0.55), (0.071, lambda i: 0.022), (0.068, lambda i: -0.010)]
    for r, f in ring:
        for i in range(seg): a = TAU * i / seg + TAU * 3 / seg - math.pi / 2 - TAU / n; k = 1 + (f(i) - 0.046) * 0.9 if f(i) > 0.046 else 1; V.append((r * k * math.cos(a), r * k * math.sin(a), f(i)))
    for j in range(len(ring) - 1):
        for i in range(seg): a, c = j * seg + i, j * seg + (i + 1) % seg; F.append((a, c, c + seg, a + seg)); K.append(g if j < 4 else C.brass)
    b.mesh(V, F, K, mat=METAL)
    for i in range(n):
        a = TAU * (i + 0) / n - math.pi / 2; d = V3((math.cos(a), math.sin(a), 0)); b.ball(0.0115, d * 0.108 + V3((0, 0, 0.106)), C.cream, 7, 4); dome(b, d * 0.086 + V3((0, 0, 0.040)), d + V3((0, 0, -0.2)), 0.0125, 0.0165, 0.010, [C.tomato, C.teal, C.grape][i % 3], 8, 3, 0.2)
    c = Clay(0.02); c.egg((0, 0, 0.030), (0.074, 0.074, 0.050)); [c.egg((0.045 * math.cos(TAU * k / 5), 0.045 * math.sin(TAU * k / 5), 0.052), (0.034, 0.034, 0.030)) for k in range(5)]; s = c.skin(0.026, C.tomato); s.put(b, WOOL); dome(b, (0, 0, 0.076), (0, 0, 1), 0.013, 0.013, 0.010, C.mustard, 8, 3, 0.2, up=(0, 1, 0))
    for i in range(14): a = TAU * (i + 0.5) / 14; b.ball(0.0200, (0.077 * math.cos(a), 0.077 * math.sin(a), -0.004 + 0.003 * (i % 2)), C.white, 7, 4, mat=WOOL)
    for i in range(7): a = TAU * (i + 0.5) / 7; d = V3((math.cos(a), math.sin(a), 0)); dome(b, d * 0.0965 + V3((0, 0, -0.001)), d, 0.0045, 0.0085, 0.003, C.ink, 6, 1, 0.2)
    m.looks = [dict(view=(80, 8))]; m.save(view=(22, 22))



# ================================================================================================= armadillo
SHELL, SHELL2, GROOVE, HIDE, LACE = mix(C.mesa, C.coral, 0.42), mix(C.dune, C.coral, 0.55), mix(C.mesa_dark, C.plum, 0.25), mix(C.sand, C.coral, 0.36), C.cream


def plate(part, at, a0, a1, v0, v1, seg, color, zig=0.5, lift=0.012, lace=0.030, step=9, groove=0.016):
    """One curved shell plate: at(a, v, h) -> point. A fat strip with sunk edges and a zigzag braid sewn along it.
    a runs across the back, v along the spine, h is height above the body. zig: where the braid sits (0..1, None: no braid), lace its width in v, step the longest smooth row."""
    d = v1 - v0; g = groove / abs(d); rows = [(0.0, -lift, GROOVE), (g * 0.5, lift * 0.2, GROOVE), (g * 1.6, lift * 0.95, color)]
    def fill(t0, t1): k = math.ceil((t1 - t0) * abs(d) / step); return [(t0 + (t1 - t0) * i / k, lift, color) for i in range(1, k)]
    if zig is None: rows += fill(g * 1.6, 1 - g * 1.6)
    else: w = lace / abs(d); rows += fill(g * 1.6, zig - w) + [((zig - w, w * 0.9), lift * 1.1, color), ((zig + w * 0.1, w * 0.9), lift * 1.25, LACE)] + fill(zig + w, 1 - g * 1.6)
    rows += [(1 - g * 1.6, lift * 0.95, color), (1 - g * 0.5, lift * 0.2, color), (1.0, -lift, GROOVE)]; V, O, F, K = [], [], [], []
    for r, h, _ in rows:
        for i in range(seg + 1):
            t = r if not isinstance(r, tuple) else r[0] + (r[1] if i % 2 else 0); q = (a0 + (a1 - a0) * i / seg, v0 + d * t); V.append(V3(at(*q, h if 0 < i < seg else -lift))); O.append(V3(at(*q, 0.05)) - V3(at(*q, 0)))
    n = seg + 1
    for j in range(len(rows) - 1):
        for i in range(seg): a = j * n + i; F.append((a, a + 1, a + 1 + n, a + n)); K.append(rows[j + 1][2] if j + 1 < len(rows) - 1 else GROOVE)
    if sum((V[f[1]] - V[f[0]]).cross(V[f[3]] - V[f[0]]).dot(O[f[0]]) for f in F) < 0: F = [f[::-1] for f in F]
    part.mesh(V, F, K)


def armadillo():
    m = Rig("armadillo", smooth=65, ao=0.7); b = m.part("body", (0, 0.06, 0.16))
    c = Clay(0.05); c.egg((0, 0.045, 0.150), (0.112, 0.205, 0.090)).egg((0, -0.10, 0.165), (0.085, 0.10, 0.08)); s = c.skin(0.042, mix(HIDE, C.cream, 0.45)); s.put(b, WOOL)
    prof = [(0.268, 0.0), (0.262, 0.052), (0.235, 0.098), (0.190, 0.130), (0.130, 0.150), (0.060, 0.158), (-0.010, 0.152), (-0.075, 0.136), (-0.130, 0.112), (-0.165, 0.086), (-0.178, 0.060)]; cum = [0]
    for p, q in zip(prof, prof[1:]): cum.append(cum[-1] + math.dist(p, q))
    def at(a, v, h):
        v = max(0, min(v, cum[-1] - 1e-6)); i = max(k for k in range(len(cum) - 1) if cum[k] <= v); t = (v - cum[i]) / (cum[i + 1] - cum[i]); y, r = (prof[i][k] * (1 - t) + prof[i + 1][k] * t for k in (0, 1)); g = 0.020 * max(0, abs(math.degrees(a)) - 72) / 30
        r = r + h; return ((r + g) * math.sin(a) * 1.02, y + (h * 0.5 if v < 0.06 else 0), 0.128 + r * math.cos(a) * 1.06)
    A = math.radians(103); L = cum[-1]; cuts = [0.012, 0.205, 0.262, 0.319, 0.376, 0.433, L]
    for k in range(6): plate(b, at, -A, A, cuts[k], cuts[k + 1] + (0.004 if k < 5 else 0), 18, [SHELL, SHELL2, SHELL, SHELL2, SHELL, SHELL][k], zig=[0.80, 0.5, 0.5, 0.5, 0.5, 0.36][k], lift=0.011, lace=0.014, step=0.045, groove=0.009)
    for v, n, r in ((0.065, 4, 0.015), (0.112, 5, 0.017)):
        for i in range(n): a = math.radians(-66 + 132 * (i + (0 if n == 5 else 0.0)) / (n - 1)); q = V3(at(a, v, 0.010)); dome(b, q, q - V3(at(a, v, -0.05)), r, r, 0.0055, SHELL2, 8, 2, 0.4, up=(0, -1, 0.3))
    # head: long curious nose under a little cap
    h = m.part("head", (0, -0.150, 0.170), "body"); hc = Clay(0.035); hc.egg((0, -0.222, 0.186), (0.066, 0.080, 0.062)).limb([(0, -0.25, 0.178), (0, -0.330, 0.152), (0, -0.355, 0.149)], [0.052, 0.032, 0.029]).egg((0.040, -0.262, 0.166), (0.030, 0.034, 0.028), both=True)
    s = hc.skin(0.026, HIDE); s.dye(lambda x, y, z: 0.047 - np.hypot(x * 0.95, (y + 0.215) * 0.62) - np.maximum(0.205 - z, 0) * 2, SHELL, lift=0.009, snap=0.35); s.put(h, WOOL)
    for k, w in ((0, 0.030), (1, 0.022)): q = [hc.hit((x * w, -0.235 + k * 0.040 - 0.012 * (i % 2), 2), (0, 0, -1))[0] + V3((0, 0, 0.010)) for i, x in enumerate((-1, -0.5, 0, 0.5, 1))]; h.tube(q, 0.0042, LACE, 4)
    q, n = hc.hit((0, -2, 0.150), (0, 1, 0)); dome(h, q + V3((0, 0.004, 0.004)), n + V3((0, 0, 0.25)), 0.0185, 0.0145, 0.014, C.plum, 10, 3, 0.2)
    for sx in (1, -1):
        q, n = hc.hit((sx * 0.5, -0.5, 0.200), (-sx * 0.5 + sx * 0.045, 0.5 - 0.262, 0)); at_ = dome(h, q, n, 0.0250, 0.0290, 0.016, C.black, 12, 4, 0.35); p2, n2 = at_(-0.05 - 0.30 * sx, 0.40); dome(h, p2, n2, 0.0085, 0.0095, 0.002, C.white, 7, 1, 0.2, 90, glow=0.5)
        q, n = hc.hit((sx * 0.5, -0.5, 0.160), (-sx * 0.5 + sx * 0.046, 0.5 - 0.284, 0)); dome(h, q, n, 0.0140, 0.0100, 0.0035, C.coral, 8, 1, 0.1)
        stroke(h, hc, [(sx * 0.012, 0.128), (sx * 0.026, 0.131), (sx * 0.040, 0.142)], 0.0030, GROOVE, 0.0004, seg=4, steps=2)
        o = V3((sx * 0.038, -0.185, 0.228)); e = Clay(0.012); R = Euler((math.radians(-4), math.radians(sx * 20), math.radians(sx * 16))).to_matrix(); w = lambda a, b_, c_: o + R @ V3((a, b_, c_))          # ears like two tall spoons
        e.limb([w(0, 0.004, -0.018), w(0, 0.002, 0.040), w(0, 0, 0.068)], [0.015, 0.031, 0.026]).egg(w(0, -0.034, 0.044), (0.023, 0.026, 0.046), rot=(4, sx * 20, 0), k=0.008, cut=True).egg(w(0, 0.036, 0.04), (0.06, 0.022, 0.09), k=0.01, cut=True)
        es = e.skin(0.0150, HIDE); es.dye(lambda x, y, z: np.where((np.stack([x, y, z], -1) - np.array(o)) @ np.array(R)[:, 1] < 0.001, 0.024 - np.hypot((np.stack([x, y, z], -1) - np.array(o)) @ np.array(R)[:, 0], ((np.stack([x, y, z], -1) - np.array(o)) @ np.array(R)[:, 2] - 0.045) * 0.6), -0.01), C.pink, snap=0.35); es.put(h, WOOL)
    # legs with three fat claws
    for nm, x, y, r in (("leg_fl", 0.080, -0.085, 0.040), ("leg_fr", -0.080, -0.085, 0.040), ("leg_bl", 0.088, 0.165, 0.046), ("leg_br", -0.088, 0.165, 0.046)):
        l = m.part(nm, (x, y, 0.125), "body"); lc = Clay(0.025); lc.limb([(x * 0.95, y, 0.130), (x, y, 0.038)], [r * 1.05, r * 0.88]).egg((x, y - 0.018, 0.028), (r * 0.98, r * 1.25, 0.029)).half(lambda x, y, z: 0.002 - z, 0.01); lc.skin(0.030, HIDE).put(l, WOOL)
        for d in (-1, 0, 1): p0 = V3((x + d * r * 0.58, y - 0.018 - r * (1.02 if d == 0 else 0.86), 0.022)); l.tube([p0 + V3((0, 0.016, 0.004)), p0 + V3((d * 0.002, -0.012, 0)), p0 + V3((d * 0.003, -0.024, -0.014))], [0.012, 0.0105, 0.0035], C.cream, 6)
    # ringed tail
    t = m.part("tail", (0, 0.245, 0.135), "body"); P, R, K = [], [], []; n = 7
    for i in range(n):
        for j, k in ((0.0, 0.80), (0.12, 1.12), (0.85, 1.0)): u = (i + j) / n; P.append((0, 0.232 + 0.165 * u, 0.135 - 0.095 * u + 0.040 * u * u)); R.append(0.036 * (1 - u * 0.78) * k)
    P.append((0, 0.404, 0.079)); R.append(0.004); f0 = len(t.f); t.tube(P, R, SHELL, 9)
    for i in range(len(P) - 1):
        for k in range(9): t.fc[f0 + i * 9 + k] = GROOVE if i % 3 == 2 else (SHELL if (i // 3) % 2 else SHELL2)
    m.ignore("leg_fl leg_fr leg_bl leg_br head tail", "body").ignore("body", "leg_fl leg_fr leg_bl leg_br")
    m.looks = [dict(view=(0, 6)), dict(view=(90, 10)), dict(view=(155, 35)), dict(view=(20, 55))]; m.save(view=(35, 16))


def armadillo_ball():
    """Rolled up. Rolls around X. The seam with the tucked face and the tail looks forward (-Y)."""
    m = Rig("armadillo_ball", smooth=65, ao=0.7, ground=False); b = m.part("body"); R = 0.405
    def at(a, v, h): r = R + h * 1.5; return (r * math.sin(a), -r * math.cos(a) * math.cos(v), r * math.cos(a) * math.sin(v))
    A = math.radians(74); rad = math.radians; cuts = [29, 112, 133, 154, 175, 196, 217, 323]
    for k in range(7): plate(b, at, -A, A, rad(cuts[k]), rad(cuts[k + 1] + (0.6 if k < 6 else 0)), 16, [SHELL, SHELL, SHELL2, SHELL, SHELL2, SHELL, SHELL][k], zig=[0.84, 0.5, 0.5, 0.5, 0.5, 0.5, 0.14][k], lift=0.010, lace=rad(5.2), step=rad(15), groove=rad(2.4))
    for v, n in ((50, 4), (74, 5), (257, 5), (282, 4), (304, 3)):
        for i in range(n): a = rad(-50 + 100 * i / (n - 1)); q = V3(at(a, rad(v), 0.008)); dome(b, q, q, 0.036, 0.036, 0.012, SHELL2, 8, 2, 0.25, up=(1, 0, 0))
    # soft inside, and the round sides where the plates meet
    b.ball(0.372, (0, 0, 0), shade(HIDE, -0.18), 18, 10, rot=(0, 90, 0), mat=WOOL)
    for sx in (1, -1):
        b.lathe([(0.140, 0.325), (0.126, 0.386), (0.108, 0.397), (0.070, 0.404), (0.064, 0.398), (0.036, 0.406), (0, 0.410)], (0, 0, 0), [GROOVE, SHELL2, SHELL2, GROOVE, LACE, LACE], (0, sx * 90, 0), seg=14)
        for k in range(4): a = rad(45 + 90 * k); dome(b, (sx * 0.4085, 0.026 * math.cos(a), 0.026 * math.sin(a)), (sx, 0, 0), 0.010, 0.010, 0.003, GROOVE, 6, 1, 0.1)
    # the face, half asleep
    hc = Clay(0.05); P = lambda v, r, x=0.0: (x, -r * math.cos(rad(v)), r * math.sin(rad(v))); hx = 0.075
    hc.egg(P(12, 0.325, hx), (0.120, 0.085, 0.115)).limb([P(0, 0.335, hx), P(-24, 0.365, hx), P(-34, 0.368, hx)], [0.085, 0.046, 0.040]).egg(P(-4, 0.340, hx + 0.07), 0.052).egg(P(-4, 0.340, hx - 0.07), 0.052)
    s = hc.skin(0.046, HIDE); s.dye(lambda x, y, z: 0.092 - np.hypot((x - hx) * 0.92, (z - 0.130) * 1.1) - (y > -0.30) * 0.05, SHELL, lift=0.012, snap=0.35); s.put(b, WOOL)
    for zz, w in ((0.094, 0.066), (0.130, 0.055)): b.tube([hc.face(hx + w * a, zz + 0.016 * (i % 2))[0] + V3((0, -0.014, 0.002)) for i, a in enumerate((-1, -0.6, -0.2, 0.2, 0.6, 1))], 0.0075, LACE, 4)
    q, n = hc.face(hx, -0.190); dome(b, q + V3((0, 0.006, 0)), n, 0.036, 0.030, 0.022, C.plum, 10, 3, 0.2)
    q, n = hc.face(hx - 0.066, 0.028); at_ = dome(b, q, n, 0.031, 0.036, 0.016, C.black, 12, 4, 0.35); p2, n2 = at_(-0.32, 0.40); dome(b, p2, n2, 0.0105, 0.0115, 0.003, C.white, 8, 1, 0.2, 90, glow=0.5)
    stroke(b, hc, [(hx + 0.066 + a * 0.034, 0.016 + 0.020 * (1 - a * a)) for a in (-1, -0.5, 0, 0.5, 1)], 0.0075, GROOVE, 0.002, seg=5, steps=1, taper=0.6)                    # ... one eye is watching you
    for sx in (1, -1):
        q, n = hc.face(hx + sx * 0.090, -0.030); dome(b, q, n, 0.024, 0.017, 0.005, C.coral, 8, 1, 0.1); ea = V3(P(22, 0.385, hx + sx * 0.112)); dome(b, ea, V3((sx * 0.25, -1, 0.35)), 0.040, 0.066, 0.020, lambda u, v: C.pink if math.hypot(u, v) < 0.7 else HIDE, 12, 4, 0.25, roll=-sx * 34)
        for d in (-1, 0, 1): p0 = V3(P(-34, 0.375, hx - 0.02 + sx * 0.098 + d * 0.024)); b.tube([p0 + V3((0, 0.02, 0.03)), p0 + V3((0, -0.004, -0.004)), p0 + V3((0, 0.008, -0.030))], [0.016, 0.014, 0.005], C.cream, 6)
    # the tail wraps up beside it
    T, RR = [], []; n = 8
    for i in range(n):
        for j, k in ((0.0, 0.82), (0.12, 1.10), (0.85, 1.0)): u = (i + j) / n; T.append(P(-50 + 88 * u, 0.372 - 0.006 * u, -0.125 - 0.030 * math.sin(u * 2.6) + 0.055 * u * u)); RR.append(0.056 * (1 - 0.72 * u) * k)
    T.append(P(41, 0.366, -0.085)); RR.append(0.006); f0 = len(b.f); b.tube(T, RR, SHELL, 8)
    for i in range(len(T) - 1):
        for k in range(8): b.fc[f0 + i * 8 + k] = GROOVE if i % 3 == 2 else (SHELL if (i // 3) % 2 else SHELL2)
    m.looks = [dict(view=(0, 0)), dict(view=(90, 10)), dict(view=(180, 20)), dict(view=(-35, 10))]; m.save(view=(25, 15))



# ================================================================================================= wings and feathers
def curve(pts, n, closed=True):
    """Catmull-Rom through 2D or 3D points, n steps per span."""
    P = [np.array(p, float) for p in pts]; m = len(P); out = []
    for i in range(m if closed else m - 1):
        a, b, c, d = (P[k % m] if closed else P[min(max(k, 0), m - 1)] for k in (i - 1, i, i + 1, i + 2))
        for s in range(n): t = s / n; out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    if not closed: out.append(P[-1])
    return out


def rim_dist(outline):
    """fn(u, v): distance to the edge of a closed 2D outline (vectorised)."""
    A = np.array(outline); B = np.roll(A, -1, 0); D = B - A; L = np.maximum((D * D).sum(1), 1e-12)
    def fn(u, v):
        u, v = np.atleast_1d(np.asarray(u, float)), np.atleast_1d(np.asarray(v, float)); P = np.stack([u, v], -1)[:, None]; t = np.clip(((P - A) * D).sum(-1) / L, 0, 1); return np.linalg.norm(P - A - t[..., None] * D, axis=-1).min(1)
    return fn


def wing(part, outline, centre, rings, lift3d, thick, dyes, color, rim=None, rim_color=None, mat=WOOL, glow=0.0, rim_glow=None, under=None, fine=1):
    """Closed wing: polar mesh inside a 2D outline (u, v), patterned with dyes [(fn(u, v) > 0, color)], bent into space by lift3d(u, v) -> point.
    rim = radius of the piping around the edge. under(color) recolours the lower side."""
    if sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(outline, outline[1:] + outline[:1])) < 0: outline = outline[::-1]
    n = len(outline); c = np.array(centre, float); V = [(*c, 0.0)]; T = []
    for j in range(1, rings + 1): V += [(*(c + (np.array(p) - c) * (j / rings) ** 0.85), 0.0) for p in outline]
    for i in range(n): T.append((0, 1 + i, 1 + (i + 1) % n))
    for j in range(rings - 1):
        for i in range(n): a, b = 1 + j * n + i, 1 + j * n + (i + 1) % n; T += [(a, a + n, b), (b, a + n, b + n)] if (i + j) % 2 else [(a, a + n, b + n), (a, b + n, b)]
    s = Skin(None, V, T, color)
    for fn, col in dyes: s.dye(lambda x, y, z: fn(x, y), col, snap=0.35, fine=fine)
    Q = [V3(lift3d(v[0], v[1])) for v in s.V]; e = 1e-3; N = []
    for v in s.V: a, b, d = (V3(lift3d(v[0] + du, v[1] + dv)) for du, dv in ((0, 0), (e, 0), (0, e))); N.append((b - a).cross(d - a).normalized())
    top = [q + k * (thick / 2) for q, k in zip(Q, N)]; bot = [q - k * (thick / 2) for q, k in zip(Q, N)]; used = sorted({i for t in s.T for i in t})
    part.mesh(top, s.T, list(s.c), mat=mat, glow=glow); part.mesh(bot, [t[::-1] for t in s.T], [under(c_) if under else c_ for c_ in s.c], mat=mat, glow=glow)
    if rim: part.tube([V3(lift3d(*p)) for p in outline], rim, rim_color, 5, True, mat=mat, glow=glow if rim_glow is None else rim_glow)
    return part


def ring_wing(part, outline, centre, rings, R0, lift3d, thick, rim, rim_color, hem=None, hem_color=None, mat=WOOL, glow=0.0):
    """Wing whose pattern is its mesh: circles around `centre` that slowly turn into the outline, like the rings of a tree.
    rings = [(f, color)] from the middle (f > 0) to the edge (f = 1), R0 = radius that the circles would have at f = 1, hem = f of a running stitch."""
    if sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(outline, outline[1:] + outline[:1])) < 0: outline = outline[::-1]
    n = len(outline); c = np.array(centre, float); O = [np.array(p) - c for p in outline]
    def at(i, f):
        i0 = int(math.floor(i)) % n; o = O[i0] * (1 - i % 1) + O[(i0 + 1) % n] * (i % 1); L = np.linalg.norm(o); w = min(1, f * 1.35) ** 1.6; return c + o / L * (f * R0 * (1 - w) + f * L * w)
    V2 = [c] + [at(i, f) for f, _ in rings for i in range(n)]; T, K = [], []
    for i in range(n): T.append((0, 1 + i, 1 + (i + 1) % n)); K.append(rings[0][1])
    for j in range(len(rings) - 1):
        for i in range(n): a, b = 1 + j * n + i, 1 + j * n + (i + 1) % n; T.append((a, a + n, b + n, b)); K.append(rings[j + 1][1])
    e = 1e-3; Q = [V3(lift3d(*v)) for v in V2]; N = [(V3(lift3d(v[0] + e, v[1])) - q).cross(V3(lift3d(v[0], v[1] + e)) - q).normalized() for v, q in zip(V2, Q)]
    part.mesh([q + k * (thick / 2) for q, k in zip(Q, N)], T, K, mat=mat, glow=glow); part.mesh([q - k * (thick / 2) for q, k in zip(Q, N)], [t[::-1] for t in T], K, mat=mat, glow=glow)
    part.tube([V3(lift3d(*p)) for p in outline], rim, rim_color, 4, True, mat=mat, glow=glow)
    if hem:
        for i in range(n):
            A, B = at(i + 0.22, hem), at(i + 0.78, hem)
            if min(A[0], B[0]) > R0 * 0.22: part.tube([V3(lift3d(*A)), V3(lift3d(*B))], thick * 0.95, hem_color, 3, mat=mat, glow=glow)
    return at


def feather(part, pts, side, length, n, color, rib, r=0.004, barb=0.0045, sweep=0.55, mat=WOOL, glow=0.0, steps=3, curl=0.0):
    """Moth antenna: a curved rib with soft barbs to both sides. side = direction of the barbs, length = the longest barb."""
    P = [V3(p) for p in curve(pts, steps, False)]; m = len(P) - 1; part.tube(P, [r * (1 - 0.65 * i / m) for i in range(m + 1)], rib, 4, mat=mat, glow=glow); side = V3(side).normalized()
    for k in range(n):
        u = 0.10 + 0.88 * k / (n - 1); f = u * m; i = min(int(f), m - 1); p = P[i].lerp(P[i + 1], f - i); t = (P[i + 1] - P[i]).normalized(); L = length * math.sin(math.pi * min(1, 0.16 + 0.80 * u)) ** 0.75
        for sg in (1, -1):
            d = (side * sg + t * sweep); d = (d - t * 0).normalized(); up = d.cross(t).normalized() * sg; q = p + d * L + up * (curl * L) + t * (L * 0.22); mid = p + d * (L * 0.5) + up * (curl * L * 0.2)
            b0 = [p + t * barb * 0.8, p - t * barb * 0.8, p + up * barb * 0.7]; b1 = [mid + t * barb * 1.25, mid - t * barb * 1.1, mid + up * barb * 1.0]; V = b0 + b1 + [q]; c = mix(rib, color, 0.35 + 0.65 * u)
            F = [(0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5), (3, 4, 6), (4, 5, 6), (5, 3, 6)]; cc = sum(V, V3()) / 7
            if (V[1] - V[0]).cross(V[3] - V[0]).dot((V[0] + V[1] + V[3] + V[4]) / 4 - cc) < 0: F = [f_[::-1] for f_ in F]
            part.mesh(V, F, c, mat=mat, glow=glow)
    return part


def sew_button(part, p, n, r, h, ring, face, hole, up=(0, 1, 0), seg=12, mat=PAINT, glow=0.0):
    """A real four-hole button lying on a surface. The moths of Big Tangle carry them on their wings."""
    n = V3(n).normalized(); x, y = frame(n, up); V, F, K = [], [], []; prof = [(1.0, -0.2), (0.90, 1.0), (0.72, 1.0), (0.62, 0.45)]
    for q, z in prof: V += [V3(p) + (x * math.cos(TAU * i / seg) + y * math.sin(TAU * i / seg)) * (q * r) + n * (z * h) for i in range(seg)]
    for j in range(3):
        for i in range(seg): a, b = j * seg + i, j * seg + (i + 1) % seg; F.append((a, b, b + seg, a + seg)); K.append(ring)
    F.append(tuple(3 * seg + i for i in range(seg))); K.append(face); part.mesh(V, F, K, mat=mat, glow=glow)
    for k in range(4): a = math.pi / 4 + k * math.pi / 2; dome(part, V3(p) + (x * math.cos(a) + y * math.sin(a)) * (r * 0.27) + n * (h * 0.46), n, r * 0.12, r * 0.12, h * 0.15, hole, 6, 1, 0.1, 90, up=up, mat=mat, glow=glow)


# ================================================================================================= moth
def moth():
    """Flies along -Y, wings lie in the XY plane and flap around Y at the shoulders. Origin = the middle of the thorax."""
    m = Rig("moth", smooth=180, ao=0.5, ground=False); dusk, dusk2, milk, rose = mix(C.plum, C.grape, 0.55), mix(mix(C.grape, C.pink, 0.50), C.cream, 0.22), mix(C.cream, C.white, 0.2), mix(C.pink, C.cream, 0.45)
    b = m.part("body"); c = Clay(0.03); c.egg((0, -0.005, 0), (0.050, 0.054, 0.048)).egg((0, 0.090, -0.008), (0.043, 0.086, 0.040), rot=(-6, 0, 0)).egg((0, -0.072, 0.012), (0.062, 0.050, 0.052)); s = c.skin(0.0250, dusk2)
    for y0 in (0.074, 0.114, 0.150): s.dye(lambda x, y, z: 0.0100 - np.abs(y - y0 + 2.5 * x * x), milk, snap=0.35)
    s.dye(lambda x, y, z: np.where(y < -0.06, np.maximum(0.033 - np.hypot(np.abs(x) - 0.026, (z - 0.016) * 0.9), 0.026 - np.hypot(x, z + 0.006)), -0.02), milk, snap=0.35); s.put(b, WOOL); rnd = random.Random(5)
    for row, (y, n, L, W, col) in enumerate(((0.026, 7, 0.060, 0.062, dusk), (-0.004, 8, 0.054, 0.058, milk), (-0.032, 7, 0.046, 0.052, milk))):                     # a fur collar like a winter coat
        for i in range(n): a = TAU * (i + 0.5 * (row % 2)) / n; o = V3((math.sin(a) * 0.5, y, math.cos(a) * 0.5)); q, nn = c.hit(o, V3((0, y, 0)) - o); tuft(b, q, nn, (rnd.uniform(-0.2, 0.2), 1, rnd.uniform(-0.2, 0.2)), L * rnd.uniform(0.9, 1.1), W, col, bend=0.30, seg=5, tip=mix(col, milk if col == dusk else rose, 0.25))
    for x, L in ((0, 0.040), (0.022, 0.032), (-0.022, 0.032)): q, nn = c.hit((x, -0.066, 1), (0, 0, -1)); tuft(b, q, nn, (x * 12, 0.75, 0), L, 0.032, dusk2, bend=0.6, seg=5, flat=0.7)
    for sx in (1, -1):
        q, n = c.hit((sx * 0.045, -2, 0.018), (-sx * 0.0075, 1, 0)); n = (n + V3((0, -0.25, 0))).normalized(); at_ = dome(b, q, n, 0.0240, 0.0275, 0.016, lambda u, v: mix(C.black, C.grape, max(0, -v - 0.30) * (1 - abs(u) * 0.8) * 0.9), 16, 5, 0.48)
        q2, n2 = at_(-0.30, 0.42); dome(b, q2, n2, 0.0080, 0.0092, 0.002, C.white, 9, 1, 0.2, 90, glow=0.6); q2, n2 = at_(0.30, -0.34); dome(b, q2, n2, 0.0036, 0.0040, 0.001, C.white, 6, 1, 0.2, 90, glow=0.6)
        feather(b, [(sx * 0.022, -0.086, 0.054), (sx * 0.046, -0.112, 0.092), (sx * 0.092, -0.130, 0.110), (sx * 0.140, -0.126, 0.096)], (sx * 0.2, -0.55, 0.8), 0.034, 8, milk, rose, 0.0040, 0.0060, steps=2)
        for y, l in ((-0.026, 0.036), (0.010, 0.040)): b.tube([(sx * 0.020, y, -0.034), (sx * 0.034, y - 0.010, -0.054), (sx * 0.028, y - 0.018, -0.040 - l * 0.8)], [0.0100, 0.0105, 0.0105], dusk, 6, mat=WOOL); b.ball(0.0125, (sx * 0.028, y - 0.020, -0.040 - l * 0.8), dusk, 7, 5, mat=WOOL)
        q, n = c.hit((sx * 0.060, -2, -0.014), (-sx * 0.0085, 1, 0)); dome(b, q, n, 0.0095, 0.0062, 0.0015, C.pink, 7, 1, 0.2)
    stroke(b, c, [(-0.0090, -0.0030), (-0.0048, -0.0068), (0, -0.0046), (0.0048, -0.0068), (0.0090, -0.0030)], 0.0015, C.plum, 0.0003, seg=4, steps=1)
    # wings: u runs outward, v runs forward
    up_ = curve([(0.000, 0.034), (0.070, 0.092), (0.160, 0.128), (0.238, 0.126), (0.262, 0.098), (0.246, 0.064), (0.238, 0.036), (0.216, 0.008), (0.192, -0.018), (0.160, -0.030), (0.126, -0.040), (0.060, -0.030), (0.000, -0.022)], 2)
    lo_ = curve([(0.000, 0.012), (0.070, 0.004), (0.140, -0.014), (0.182, -0.046), (0.186, -0.078), (0.164, -0.098), (0.146, -0.124), (0.112, -0.136), (0.086, -0.150), (0.052, -0.128), (0.026, -0.086), (0.000, -0.036)], 2)
    for sx, w, l in ((1, "wing_l", "lower_l"), (-1, "wing_r", "lower_r")):
        for nm, out, cen, zz, spot, rr, yy in ((l, lo_, (0.112, -0.062), -0.006, (0.112, -0.062), 0.033, 0.016), (w, up_, (0.172, 0.054), 0.008, (0.172, 0.054), 0.039, -0.012)):
            p = m.part(nm, (sx * 0.034, yy, zz), "body"); rd = rim_dist(out)
            dy = [(lambda u, v: 0.072 - np.hypot(u, v * 0.9), mix(dusk2, dusk, 0.45)), (lambda u, v: np.where(u > 0.03, 0.024 - rd(u, v), -0.01), milk), (lambda u, v: np.where(u > 0.02, 0.0135 - rd(u, v), -0.01), dusk)]
            P3 = lambda u, v, sx=sx, zz=zz, yy=yy: V3((sx * (0.034 + u), yy - v, zz + 0.10 * u - 0.55 * u * u + 0.006 * math.sin(v * 46) * min(u / 0.1, 1)))
            wing(p, out, cen, 3, P3, 0.005, dy, dusk2, 0.0055, dusk, under=lambda k: mix(k, milk, 0.25))
            q = P3(*spot); [sew_button(p, q + V3((0, 0, s_ * 0.0025)), (P3(spot[0] + 0.01, spot[1]) - q).cross(P3(spot[0], spot[1] - 0.01) - q) * (s_ * sx), rr * 0.92, 0.0065, dusk, rose, dusk) for s_ in (1, -1)]
    flap = lambda a: {"wing_l": dict(rot=(0, -a, 0)), "wing_r": dict(rot=(0, a, 0)), "lower_l": dict(rot=(0, -a * 0.8, 0)), "lower_r": dict(rot=(0, a * 0.8, 0))}
    m.looks = [dict(view=(0, 8), pose=flap(35)), dict(view=(0, 80)), dict(view=(60, 20), pose=flap(50)), dict(view=(10, 14), pose=flap(25), zoom=2.6, at=(0, -0.08, 0.01)), dict(view=(150, 40), pose=flap(-25))]; m.save(view=(24, 34))


# ================================================================================================= Pearl
SNOW, BLUSH, GOLD = (0.995, 0.985, 0.965), mix(C.pink, C.cream, 0.12), mix(C.mustard, C.bulb, 0.35)


def pearl():
    """The heart of the game. Sits on the ground, looks at you."""
    m = Rig("pearl", smooth=180, ao=0.34); shadow = mix(SNOW, C.pink, 0.16)
    b = m.part("body", (0, 0, 0)); c = Clay(0.05)
    c.egg((0, 0.012, 0.102), (0.118, 0.106, 0.102)).egg((0, 0.004, 0.185), (0.082, 0.074, 0.070)).egg((0, 0.092, 0.074), (0.070, 0.080, 0.060), rot=(24, 0, 0)).half(lambda x, y, z: 0.002 - z, 0.02)
    s = c.skin(0.030, SNOW)
    for k in (0.094, 0.136): s.dye(lambda x, y, z: np.where(z < 0.14, 0.0085 - np.abs(y + 0.30 * (z - 0.07) - k), -0.01), shadow, snap=0.35)
    s.put(b, WOOL)
    for sx in (1, -1):
        dome(b, (sx * 0.056, -0.082, 0.026), (sx * 0.12, -1, 0.42), 0.036, 0.030, 0.030, mix(SNOW, C.pink, 0.22), 12, 4, 0.5, 120, mat=WOOL)                                                        # feet
    rnd = random.Random(11)                                                                                                                                # the ruff: long soft locks in three layers
    for row, (z, n, L, W, off) in enumerate(((0.162, 15, 0.072, 0.054, 0.0), (0.190, 15, 0.078, 0.054, 0.5), (0.214, 13, 0.064, 0.050, 0.2))):
        for i in range(n):
            a = TAU * (i + off + rnd.uniform(-0.2, 0.2)) / n; o = V3((math.sin(a), math.cos(a), z + rnd.uniform(-0.006, 0.006))); q, nn = c.hit(o, (-o.x, -o.y, 0))
            tuft(b, q + nn * 0.011 * row, nn, (o.x * 0.6 + rnd.uniform(-0.5, 0.5), o.y * 0.6, -1), L * rnd.uniform(0.82, 1.22), W * rnd.uniform(0.9, 1.15), SNOW, bend=rnd.uniform(0.30, 0.48), seg=5, flat=0.75, blunt=0.70, tip=mix(SNOW, C.cream, 0.25))
    # head
    h = m.part("head", (0, 0.004, 0.212), "body"); hc = Clay(0.05); hc.egg((0, -0.008, 0.322), (0.143, 0.124, 0.122)).egg((0.080, -0.046, 0.284), (0.078, 0.074, 0.064), both=True).egg((0, -0.002, 0.350), (0.114, 0.102, 0.084))
    s = hc.skin(0.0285, SNOW); s.put(h, WOOL); ex, ez = 0.075, 0.299
    for k in range(8):                                                                                                                                     # baby hair, slept on
        a = TAU * (k + rnd.uniform(-0.2, 0.2)) / 8; q, nn = hc.hit((math.sin(a) * 0.020, 0.004 + math.cos(a) * 0.020, 2), (0, 0, -1)); tuft(h, q, nn, (math.sin(a), math.cos(a), 0), rnd.uniform(0.062, 0.084), 0.050, SNOW, bend=rnd.uniform(0.28, 0.50), seg=5, flat=0.75, blunt=0.72)
    for x, y, L, tx in ((0.004, -0.010, 0.066, 0.5), (-0.012, 0.006, 0.054, -0.8)): q, nn = hc.hit((x, y, 2), (0, 0, -1)); tuft(h, q + nn * 0.014, nn, (tx, -1, 0), L, 0.046, SNOW, bend=0.62, seg=5, flat=0.8, blunt=0.72)
    for sx in (1, -1):
        for z, y, L in ((0.250, -0.010, 0.060), (0.272, 0.026, 0.066), (0.246, 0.048, 0.060)): q, nn = hc.hit((sx * 2, y, z), (-sx, 0, 0)); tuft(h, q, nn, (sx * 0.2, 0.5, -0.8), L, 0.050, SNOW, bend=0.42, seg=5, flat=0.75, blunt=0.70)
    for sx in (1, -1):
        q, n = hc.hit((sx * 0.236, -2, 0.2400), (-sx * 0.064, 1, 0)); dome(h, q, n, 0.0255, 0.0170, 0.0040, BLUSH, 12, 2, 0.25)
    stroke(h, hc, [(-0.0225, 0.2700), (-0.0125, 0.2590), (0, 0.2665), (0.0125, 0.2590), (0.0225, 0.2700)], 0.0030, C.plum, 0.0005, seg=5, steps=3, taper=0.6)
    # eyes
    e = m.part("eyes", (0, -0.10, ez), "head")
    def night(u, v): return mix(C.black, mix(C.grape, C.sky, 0.15), max(0.0, min(1.0, (-v - 0.30) * 1.25)) * max(0, 1 - abs(u) * 0.9) * 0.85)
    for sx in (1, -1):
        q, n = hc.hit((sx * ex * 1.5, -2, ez), (-sx * ex * 0.25, 1, 0)); n = (n + V3((0, -0.35, 0))).normalized(); at_ = dome(e, q, n, 0.0560, 0.0610, 0.034, night, 22, 7, 0.50)
        q2, n2 = at_(-0.30, 0.42); dome(e, q2, n2, 0.0175, 0.0200, 0.0035, C.white, 12, 2, 0.1, 90, glow=0.6); q2, n2 = at_(0.30, -0.34); dome(e, q2, n2, 0.0080, 0.0088, 0.002, C.white, 9, 1, 0.1, 90, glow=0.6); q2, n2 = at_(0.02, 0.62); dome(e, q2, n2, 0.0045, 0.0050, 0.001, C.white, 7, 1, 0.1, 90, glow=0.6)
    z_ = m.part("eyes_shut", (0, -0.10, ez), "head")
    for sx in (1, -1):
        stroke(z_, hc, [(sx * (ex + a * 0.044), ez - 0.016 + 0.034 * (1 - a * a)) for a in (-1, -0.62, 0, 0.62, 1)], 0.0062, C.plum, 0.002, seg=6, steps=3, taper=0.55)
    # antennae: two golden feathers that do the work of eyebrows
    for sx, nm in ((1, "ant_l"), (-1, "ant_r")):
        o = V3((sx * 0.046, -0.062, 0.412)); a = m.part(nm, o, "head"); feather(a, [o + V3((-sx * 0.006, 0.012, -0.016)), o + V3((sx * 0.022, -0.012, 0.042)), o + V3((sx * 0.074, -0.026, 0.074)), o + V3((sx * 0.132, -0.020, 0.062)), o + V3((sx * 0.160, -0.006, 0.030))], (0.25 * sx, -0.45, 1), 0.046, 13, GOLD, C.brass, 0.0055, 0.0072, sweep=0.5, glow=0.12)
    # wings, still creased from the cocoon
    for sx, nm in ((1, "wing_l"), (-1, "wing_r")):
        o = V3((sx * 0.058, 0.062, 0.196)); w = m.part(nm, o, "body"); out = [(q[0] * 1.22, q[1] * 1.15) for q in curve([(0.0, 0.016), (0.040, 0.060), (0.092, 0.078), (0.134, 0.058), (0.140, 0.018), (0.112, -0.012), (0.118, -0.048), (0.096, -0.082), (0.058, -0.078), (0.028, -0.046), (0.0, -0.018)], 2)]; rd = rim_dist(out)
        dy = [(lambda u, v: np.where(u > 0.02, 0.0130 - rd(u, v), -0.01), mix(SNOW, C.mustard, 0.40)), (lambda u, v: 0.0270 - np.hypot(u - 0.114, v - 0.034), mix(SNOW, C.pink, 0.80)), (lambda u, v: 0.0150 - np.hypot(u - 0.114, v - 0.034), SNOW)]
        P3 = lambda u, v, sx=sx, o=o: o + V3((sx * u * 0.96, 0.030 * (u / 0.14) + 0.010 * math.sin(u * 62 + v * 34) * min(u / 0.05, 1) + 0.006 * math.sin(v * 95 - u * 20), v + 0.004 * math.sin(u * 80)))
        wing(w, out, (0.114, 0.034), 4, P3, 0.005, dy, mix(SNOW, C.cream, 0.45), 0.0052, GOLD, glow=0.14)
    # arms
    for sx, nm in ((1, "arm_l"), (-1, "arm_r")):
        o = V3((sx * 0.082, -0.040, 0.176)); a = m.part(nm, o, "body"); ac = Clay(0.02); ac.limb([o + V3((-sx * 0.010, 0.014, 0.004)), o + V3((sx * 0.016, -0.036, -0.022)), o + V3((sx * 0.000, -0.076, -0.030))], [0.034, 0.032, 0.029]); t = ac.skin(0.0215, SNOW); t.dye(lambda x, y, z: -(y - o.y) - 0.066, mix(SNOW, C.pink, 0.30), snap=0.35); t.put(a, WOOL)
    m.ignore("body head ant_l ant_r wing_l wing_r arm_l arm_r", "eyes eyes_shut").ignore("eyes", "eyes_shut").ignore("eyes_shut", "eyes").ignore("body", "arm_l arm_r head").ignore("arm_l arm_r", "body"); m.hide = {"eyes_shut"}
    m.looks = [dict(view=(0, 4)), dict(view=(62, 12)), dict(view=(150, 25)), dict(view=(8, 10), hide=["eyes"], pose={"arm_l": dict(rot=(-60, 0, 0)), "arm_r": dict(rot=(-60, 0, 0)), "head": dict(rot=(0, 8, 0))}), dict(view=(15, 40))]; m.save(view=(22, 10))



def pearl_grown():
    """The finale: nine metres of silk and light. Same face, same colours as the baby. Flies along -Y, wings flap around Y. Origin = the middle of the thorax."""
    m = Rig("pearl_grown", smooth=180, ao=0.40, ground=False); G = 0.35; silk, rose, gold = mix(SNOW, C.cream, 0.75), mix(C.pink, C.coral, 0.15), mix(C.mustard, C.bulb, 0.25); rnd = random.Random(4)
    b = m.part("body"); c = Clay(0.16)
    c.egg((0, 0.02, 0), (0.33, 0.40, 0.32)).egg((0, 0.78, -0.06), (0.29, 0.66, 0.27), rot=(-5, 0, 0)).egg((0, 1.28, -0.14), (0.17, 0.32, 0.16), rot=(-12, 0, 0)).egg((0, -0.60, 0.16), (0.43, 0.36, 0.38)).egg((0.22, -0.70, 0.06), (0.22, 0.22, 0.19), both=True)
    s = c.skin(0.128, SNOW)
    for k, y0 in enumerate((0.56, 0.84, 1.12, 1.38)): s.dye(lambda x, y, z: 0.055 - np.abs(y - y0 + 0.5 * x * x), [gold, rose][k % 2], snap=0.35)
    s.put(b, WOOL, glow=0.10)
    for row, (y, n, L, W) in enumerate(((0.12, 11, 0.50, 0.34), (-0.07, 11, 0.48, 0.33), (-0.26, 10, 0.40, 0.31))):
        for i in range(n): a = TAU * (i + 0.5 * (row % 2) + rnd.uniform(-0.2, 0.2)) / n; o = V3((math.sin(a) * 3, y, math.cos(a) * 3)); q, nn = c.hit(o, V3((0, y, 0)) - o); tuft(b, q + nn * 0.03 * row, nn, (rnd.uniform(-0.3, 0.3), 1, rnd.uniform(-0.3, 0.3)), L * rnd.uniform(0.85, 1.2), W, SNOW, bend=rnd.uniform(0.28, 0.42), seg=5, flat=0.75, blunt=0.70, tip=mix(SNOW, C.cream, 0.5), glow=0.10)
    for k in range(7): a = TAU * k / 7; q, nn = c.hit((math.sin(a) * 0.05, -0.56 + math.cos(a) * 0.05, 5), (0, 0, -1)); tuft(b, q, nn, (math.sin(a), math.cos(a), 0), rnd.uniform(0.20, 0.27), 0.16, SNOW, bend=0.4, seg=5, flat=0.75, blunt=0.72, glow=0.10)
    for sx in (1, -1):
        q, n = c.hit((sx * 0.30, -6, 0.17), (-sx * 0.015, 1, 0)); n = (n + V3((0, -0.3, 0))).normalized()
        at_ = dome(b, q, n, 0.168, 0.185, 0.10, lambda u, v: mix(C.black, mix(C.grape, C.sky, 0.15), max(0.0, min(1.0, (-v - 0.30) * 1.25)) * max(0, 1 - abs(u) * 0.9) * 0.85), 18, 5, 0.50); q2, n2 = at_(-0.30, 0.42); dome(b, q2, n2, 0.053, 0.060, 0.010, C.white, 10, 2, 0.1, 90, glow=0.6); q2, n2 = at_(0.30, -0.34); dome(b, q2, n2, 0.024, 0.027, 0.006, C.white, 8, 1, 0.1, 90, glow=0.6)
        q, n = c.hit((sx * 0.37, -6, -0.015), (-sx * 0.02, 1, 0)); dome(b, q, n, 0.072, 0.046, 0.010, BLUSH, 10, 2, 0.25)
        for y, l in ((-0.22, 0.30), (0.02, 0.34), (0.26, 0.30)): dome(b, (sx * 0.17, y - 0.05, -0.30), (sx * 0.25, -0.35, -1), 0.085, 0.085, l * 0.62, mix(SNOW, C.pink, 0.22), 8, 3, 0.1, 100, mat=WOOL, glow=0.05)
    stroke(b, c, [(-0.058, 0.080), (-0.033, 0.052), (0, 0.070), (0.033, 0.052), (0.058, 0.080)], 0.0085, C.plum, 0.002, seg=5, steps=3, taper=0.6)
    for sx, nm in ((1, "ant_l"), (-1, "ant_r")):
        o = V3((sx * 0.15, -0.70, 0.47)); a = m.part(nm, o, "body"); feather(a, [o + V3((-sx * 0.02, 0.04, -0.06)), o + V3((sx * 0.10, -0.12, 0.20)), o + V3((sx * 0.36, -0.28, 0.36)), o + V3((sx * 0.68, -0.34, 0.38)), o + V3((sx * 0.94, -0.28, 0.26))], (0.25 * sx, -0.55, 0.8), 0.20, 14, gold, C.brass, 0.020, 0.026, sweep=0.5, glow=0.30)
    up_ = curve([(0.00, 0.30), (0.95, 0.90), (2.10, 1.56), (3.15, 2.02), (3.95, 2.04), (4.22, 1.66), (4.04, 1.20), (3.86, 0.80), (3.56, 0.42), (3.34, 0.02), (2.72, -0.22), (1.90, -0.42), (0.95, -0.40), (0.00, -0.28)], 2)
    lo_ = curve([(0.00, 0.12), (0.95, 0.06), (1.85, -0.14), (2.50, -0.56), (2.70, -1.10), (2.46, -1.56), (2.16, -1.92), (2.12, -2.45), (2.34, -3.00), (2.16, -3.34), (1.80, -3.08), (1.62, -2.45), (1.40, -1.96), (0.92, -1.56), (0.46, -1.02), (0.12, -0.46)], 2)
    s0, s1, r0, r1, g0 = (0.96, 0.87, 0.72), (0.98, 0.92, 0.82), (0.93, 0.56, 0.60), (0.95, 0.74, 0.70), (0.93, 0.68, 0.28)
    rings = [(0.08, r0), (0.135, s1), (0.19, g0), (0.28, s1), (0.36, r1), (0.47, s1), (0.525, g0), (0.69, s0), (0.75, g0), (0.86, s1), (0.955, r0), (1.0, g0)]
    for sx, w, l in ((1, "wing_l", "lower_l"), (-1, "wing_r", "lower_r")):
        for nm, out, cen, R0, zz, yy, veins in ((l, lo_, (1.66, -0.88), 1.9, -0.05, 0.22, (7, 12, 18, 25)), (w, up_, (2.86, 0.98), 2.4, 0.07, -0.06, (5, 9, 14, 18, 22))):
            p = m.part(nm, (sx * 0.24, yy, zz), "body")
            P3 = lambda u, v, sx=sx, zz=zz, yy=yy: V3((sx * (0.24 + u), yy - v, zz + 0.22 * u - 0.052 * u * u + 0.035 * math.sin(v * 3.1 + u) * min(u, 1)))
            at_ = ring_wing(p, out, cen, rings, R0, P3, 0.030, 0.040, g0, 0.912, SNOW, glow=G); n = len(out); flip = sum(p_[0] * q[1] - q[0] * p_[1] for p_, q in zip(out, out[1:] + out[:1])) < 0
            for i in veins: e = at_((n - 1 - i) if flip else i, 0.86); a_ = np.array((0.05, 0.0 if nm == w else -0.10)); q = [P3(*(a_ + (e - a_) * t + np.array((0, 0.10 if nm == w else 0.0)) * math.sin(t * math.pi) * e[0] / 4)) for t in (0.0, 0.35, 0.70, 1.0)]; p.tube(q, [0.046, 0.036, 0.028, 0.018], mix(g0, s0, 0.30), 4, mat=WOOL, glow=G, smooth_steps=2)
            def tint(q, n_, col): u = abs(q.x) - 0.24; return mix(col, mix(r0, col, 0.25), max(0, 1 - u / 1.5) * 0.8) if col != SNOW else col
            p.paint(tint)
    flap = lambda a: {"wing_l": dict(rot=(0, -a, 0)), "wing_r": dict(rot=(0, a, 0)), "lower_l": dict(rot=(0, -a * 0.8, 0)), "lower_r": dict(rot=(0, a * 0.8, 0))}
    m.ignore("wing_l wing_r lower_l lower_r", "body")
    m.looks = [dict(view=(0, 80), zoom=1.2), dict(view=(0, 10), pose=flap(30), zoom=1.2), dict(view=(20, -35), pose=flap(15), zoom=1.2), dict(view=(50, 20), pose=flap(45), zoom=1.2), dict(view=(12, 12), zoom=3.6, at=(0, -0.5, 0.1), pose=flap(25))]; m.save(view=(26, 38), zoom=1.2)


# ================================================================================================= the cocoon
DROP_H, DROP_A, DROP_Z = 2.72, 1.40, 0.10


def drop(th, ph, h=0.0, H=DROP_H, A=DROP_A, z0=DROP_Z):
    """Point on the teardrop: th around, ph 0 (tip) .. pi (bottom), h metres above the surface."""
    def rz(p): return A * math.sin(p) * math.sin(p / 2), z0 + H / 2 * (1 + math.cos(p))
    (r, z), (r1, z1) = rz(ph), rz(ph + 1e-3); d = math.hypot(r1 - r, z1 - z); nr, nz = -(z1 - z) / d, (r1 - r) / d
    return V3(((r + nr * h) * math.sin(th), -(r + nr * h) * math.cos(th), z + nz * h))


def cocoon():
    """Pearl's cocoon. Peel band_1 (outermost) to band_8, then hide body, then open bud_l and bud_r like a locket (hinge at the back, around Z)."""
    m = Rig("cocoon", smooth=75, ao=0.80); G = 0.25; amber = mix(C.bulb, C.mustard, 0.35); pale, gold, rose, wheat = (0.95, 0.88, 0.75), (0.93, 0.74, 0.42), (0.94, 0.75, 0.70), (0.90, 0.80, 0.60)
    # the wound core: one endless strand from the tip to the bottom, light leaking out between the turns
    b = m.part("body"); turns, seg = 18, 30; phis = [0.10 + (math.pi - 0.16) * k / 400 for k in range(401)]; arc = [0.0]
    for p, q in zip(phis, phis[1:]): arc.append(arc[-1] + (drop(0, q) - drop(0, p)).length)
    def ph_at(s): s = max(0, min(s, arc[-1])); return float(np.interp(s, arc, phis))
    pitch = arc[-1] / turns; row = ((0.00, -0.035), (0.24, 0.036), (0.68, 0.040), (0.93, -0.035)); N = turns * seg; V, F, K, X, UV = [], [], [], [], []; run = 0
    for i in range(N + 1):
        th = TAU * i / seg; s = pitch * (i / seg); wob = 0.035 * math.sin(th * 1.0 + 1.1) * math.sin(math.pi * i / N) + 0.03 * math.sin(i * 0.31)
        for t, h in row: V.append(drop(th, ph_at(s + pitch * (t - 0.5) + wob), h * (1 + 0.25 * math.sin(i * 0.9))))
    m_ = len(row)
    for i in range(N):
        ln = (V[i * m_ + 2] - V[(i + 1) * m_ + 2]).length; tone = mix(pale, wheat, 0.5 + 0.5 * math.sin(i * 0.083)); tone = mix(tone, rose, max(0, math.sin(i * 0.031 + 2)) * 0.5)
        for j in range(m_ - 1): a = i * m_ + j; F.append((a, a + m_, a + m_ + 1, a + 1)); K.append(tone); X.append((G, ROPE)); w0, w1 = row[j][0] * pitch, row[j + 1][0] * pitch; UV.append([(w0, run), (w0, run + ln), (w1, run + ln), (w1, run)])
        if i + seg <= N - 1: a = i * m_ + m_ - 1; c_ = (i + seg) * m_; F.append((a, a + m_, c_ + m_, c_)); K.append(amber); X.append((0.85, PAINT)); UV.append([(0, 0)] * 4)
        run += ln
    f0 = len(b.f); ok = (V[F[200][1]] - V[F[200][0]]).cross(V[F[200][2]] - V[F[200][0]]).dot(V[F[200][0]] - V3((0, 0, 1.2))) > 0
    b.mesh(V, F if ok else [f[::-1] for f in F], K, uv=UV if ok else [u[::-1] for u in UV]); b.fx[f0:] = X
    b.tube([drop(0, 0.16, -0.06), V3((0.02, 0.0, DROP_Z + DROP_H - 0.02)), V3((0.0, 0.02, 2.93)), V3((0.05, 0.0, 3.0))], [0.13, 0.10, 0.055, 0.03], wheat, 8, mat=ROPE, glow=G, smooth_steps=3)
    # eight bands wound over it: a height map keeps each one lying on whatever is already there
    TH, PH = 160, 110; HM = np.zeros((TH, PH)) + 0.030
    def ground(th, ph): i = int(round(th / TAU * TH)); j = int(round(ph / math.pi * PH)); return float(np.mean([HM[(i + a) % TH, max(0, min(PH - 1, j + q))] for a in (-2, 0, 2) for q in (-1, 0, 1)]))
    bands = [  # centre latitude, tilt, where the tilt peaks, where the loose end hangs (degrees around, 0 = front), turns, colour
        (1.96, 0.30, 40, 22, 1.10, pale), (1.46, 0.44, 160, -38, 1.10, gold), (2.28, 0.20, 250, 48, 1.10, rose), (1.74, 0.46, 300, -14, 1.10, wheat), (1.16, 0.28, 70, 34, 1.12, pale), (2.10, 0.36, 200, -52, 1.10, gold), (1.58, 0.34, 10, 8, 1.10, rose), (0.92, 0.22, 120, -26, 1.14, wheat)]
    built = {}
    for k in range(7, -1, -1):
        ph0, tilt, peak, end, nt, col = bands[k]; W, h = 0.48, 0.078; n = int(nt * 28); P = []
        for i in range(n + 1): t = i / n; th = math.radians(end) - TAU * nt * (1 - t); P.append((th, ph0 + tilt * math.cos(th - math.radians(peak)) + 0.16 * (t - 0.5)))
        base = [drop(*q) for q in P]; ups = [(drop(*q, 0.1) - o).normalized() for q, o in zip(P, base)]; fws = [(base[min(i + 1, n)] - base[max(i - 1, 0)]).normalized() for i in range(n + 1)]; sds = [u.cross(f).normalized() for u, f in zip(ups, fws)]
        def sph(o):                                                                                                                               # nearest (th, ph) of a point near the surface
            th = math.atan2(o.x, -o.y); r = math.hypot(o.x, o.y); ps = np.linspace(0.05, math.pi - 0.05, 120); return th, float(ps[np.argmin((DROP_A * np.sin(ps) * np.sin(ps / 2) - r) ** 2 + (DROP_Z + DROP_H / 2 * (1 + np.cos(ps)) - o.z) ** 2)])
        lat = (-0.40, 0.0, 0.40); H = np.array([[ground(*sph(o + s_ * (W * a))) for a in lat] for o, s_ in zip(base, sds)])
        for _ in range(2): H = np.concatenate([H[:1], np.maximum(H[1:-1], (H[:-2] + H[2:]) / 2), H[-1:]])
        for _ in range(2): H = np.concatenate([H[:1], (H[:-2] + 2 * H[1:-1] + H[2:]) / 4, H[-1:]])
        H[0] = -0.06; H[1] *= 0.5; sec = [(-0.5, -0.15), (-0.36, 1.0), (-0.17, 0.30), (0.0, 1.05), (0.17, 0.30), (0.36, 1.0), (0.5, -0.15), (0.25, -0.35), (-0.25, -0.35)]; ms = len(sec); V, F, K, UV = [], [], [], []; run = 0; lay = []
        for i in range(n + 1):
            t = i / n; q = max(0, (i - (n - 5)) / 5); up, fw, sd = ups[i], fws[i], sds[i]; w = W * (1 - 0.62 * q) * min(1, 0.4 + i / 3); hs = np.interp([a * w / W for a, _ in sec], lat, H[i]); bow = up * (0.20 * q * q); lay.append(base[i] + up * (float(H[i][1]) + h * 0.4) + bow)
            for (a, g), e in zip(sec, hs): V.append(base[i] + sd * (a * w) + up * (float(e) + g * h) + bow)
        for i in range(n):
            ln = (lay[i + 1] - lay[i]).length
            for j in range(ms): a, c_ = i * ms + j, i * ms + (j + 1) % ms; F.append((a, a + ms, c_ + ms, c_)); K.append(col if j < 6 else shade(col, -0.15)); UV.append([(j * 0.08, run), (j * 0.08, run + ln), ((j + 1) * 0.08, run + ln), ((j + 1) * 0.08, run)])
            run += ln
        F.append(tuple(range(ms))); F.append(tuple(n * ms + j for j in range(ms))[::-1]); K += [col] * 2; UV += [[(0, 0)] * ms] * 2; mid = ms * (n // 2); cc = sum(V[mid:mid + ms], V3()) / ms; f = F[(n // 2) * ms + 3]
        if (V[f[1]] - V[f[0]]).cross(V[f[2]] - V[f[0]]).dot(V[f[0]] - cc) < 0: F = [q[::-1] for q in F]; UV = [q[::-1] for q in UV]
        built[k] = (V, F, K, UV, sum(q.z for q in lay) / len(lay), lay[-1], (lay[-1] - lay[-2]).normalized(), ups[-1]); new = HM.copy()
        for i in range((n + 1) * 2):
            j = min(i // 2, n); o, o2 = base[j], base[min(j + 1, n)]; o = (o + o2) / 2 if i % 2 else o
            for a in np.linspace(-0.5, 0.5, 9):
                th, ph = sph(o + sds[j] * (W * a)); i0 = int(round(th / TAU * TH)); j0 = int(round(ph / math.pi * PH)); top = float(np.interp(a, lat, H[j])) + h * 1.18
                for x in (-2, -1, 0, 1, 2): new[(i0 + x) % TH, max(0, min(PH - 1, j0))] = max(new[(i0 + x) % TH, max(0, min(PH - 1, j0))], top)
        HM[:] = new
    for k in range(8):
        V, F, K, UV, z, tip, fw, up = built[k]; p = m.part(f"band_{k + 1}", (0, 0, round(z, 3))); p.mesh(V, F, K, mat=ROPE, glow=G, uv=UV); dn = (fw * 0.5 + V3((0, 0, -1)) + up * 0.25).normalized(); o = tip + fw * 0.03   # a coral tassel says: pull me
        p.ball(0.074, o, C.coral, 8, 5, mat=WOOL, glow=G); sd = dn.orthogonal().normalized(); s2 = dn.cross(sd)
        for j in range(4): a = TAU * j / 4; d = sd * math.cos(a) + s2 * math.sin(a); p.tube([o + d * 0.028 + dn * 0.04, o + d * 0.050 + dn * 0.13, o + d * 0.062 + dn * 0.23], [0.028, 0.038, 0.013], C.coral if j % 2 else mix(C.coral, C.pink, 0.6), 4, mat=WOOL, glow=G)
        print(f"[kit]   band_{k + 1} pivot z {z - 0.053:.2f}, loose end at ({tip.x:.2f}, {tip.y:.2f}, {tip.z - 0.053:.2f})")
    # the bud: a silk locket on a thread
    zb = 0.86; bud = m.part("bud", (0, 0, zb)); bud.lathe([(0, -0.015), (0.10, -0.012), (0.165, 0.016), (0.172, 0.040), (0.150, 0.056), (0.09, 0.046), (0, 0.040)], (0, 0, zb), mix(C.pink, C.cream, 0.35), seg=18, mat=WOOL, glow=0.15)
    P_ = [0.0, 0.06, 0.14, 0.25, 0.37, 0.50, 0.63, 0.75, 0.85, 0.93, 1.0]                                                                                # pleated and twisted shut like a flower bud
    def petal(i, t, sg, a0, off=0.0):
        a = math.radians(a0 - 90 + 180 * i / sg); ph = math.pi * (1 - t) * 0.985 + 0.012; r = 0.335 * math.sin(ph) ** 0.92 * math.sin(ph / 2) ** 1.25; z = 0.645 * (1 + math.cos(ph)) / 2; tw = a + 1.5 * t * t
        r = (0.0 if t in (0.0, 1.0) else max(r - off, 0.004)) * (1 + (0.085 * math.sin(math.pi * t) ** 0.5 if not off else 0.0) * math.cos(tw * 9)); return V3((r * math.cos(a), r * math.sin(a), zb + 0.006 + z + (off * (0.9 - 1.6 * t))))
    for nm, a0 in (("bud_l", 0), ("bud_r", 180)):
        p = m.part(nm, (0, 0.250, zb + 0.30), "bud"); sg = 27; si = 11; V = [petal(i, t, sg, a0) for t in P_ for i in range(sg + 1)]; F, K = [], []; n = sg + 1
        for j in range(len(P_) - 1):
            for i in range(sg): a = j * n + i; F.append((a, a + 1, a + n + 1, a + n)); K.append(pale)
        p.mesh(V, F, K, mat=ROPE, glow=G); I = [petal(i, t, si, a0, 0.030) for t in P_ for i in range(si + 1)]; F = []
        for j in range(len(P_) - 1):
            for i in range(si): a = j * (si + 1) + i; F.append((a, a + si + 1, a + si + 2, a + 1))
        p.mesh(I, F, mix(C.pink, C.bulb, 0.55), mat=WOOL, glow=0.45); R = []; F = []
        for e in (0, 1):                                                                                                                          # the rim where the halves meet
            q0 = len(R); R += [petal(e * sg, t, sg, a0) for t in P_] + [petal(e * si, t, si, a0, 0.030) for t in P_]; m2 = len(P_); F += [((q0 + j, q0 + m2 + j, q0 + m2 + j + 1, q0 + j + 1) if e else (q0 + j, q0 + j + 1, q0 + m2 + j + 1, q0 + m2 + j)) for j in range(m2 - 1)]
        p.mesh(R, F, gold, mat=ROPE, glow=G)
        def blush(q, n_, col):
            if col != pale: return col
            t = max(0, min(1, (q.z - zb - 0.006) / 0.645)); k = 0.5 + 0.5 * math.cos((math.atan2(q.y, q.x) + 1.5 * t * t) * 9); return mix(mix(mix(rose, C.pink, 0.5), gold, max(0, 1 - t * 4)), pale, 0.15 + 0.85 * k)
        p.paint(blush)
    kb = 1.55                                                                                                                                                # room for Pearl, antennae and all
    for nm in ("bud", "bud_l", "bud_r"): q = m.parts[nm]; q.v = [V3((v.x * kb, v.y * kb, zb + (v.z - zb) * kb)) for v in q.v]; q.pivot = V3((q.pivot.x * kb, q.pivot.y * kb, zb + (q.pivot.z - zb) * kb))
    bud.tube([(0, 0.400, zb + 0.09), (0.0, 0.440, zb + 0.52), (0, 0.250, zb + 1.02), (0, 0.03, zb + 1.40), (0, 0, 2.70)], [0.030, 0.027, 0.023, 0.020, 0.016], C.cream, 5, mat=ROPE, glow=G, smooth_steps=3)
    warp(m, lambda x, y, z: (x, y, z - 0.053)); b.pivot = V3((0, 0, 0))                                                                                                              # sit on the ground
    names = [f"band_{k}" for k in range(1, 9)]
    for k in range(8): m.ignore(names[k], " ".join(names[:k]))
    m.ignore("body", " ".join(names)).ignore("bud bud_l bud_r", "body " + " ".join(names)).ignore("bud bud_l", "bud_r").ignore("bud bud_r", "bud_l")
    op = {"bud_l": dict(rot=(0, 0, 80)), "bud_r": dict(rot=(0, 0, -80))}
    m.looks = [dict(view=(0, 5)), dict(view=(180, 20)), dict(view=(25, 10), hide=names[:4]), dict(view=(25, 10), hide=names), dict(view=(20, 20), hide=names + ["body"], pose=op, zoom=2.1, at=(0, 0, 1.30)), dict(view=(25, 10), hide=names + ["body"], zoom=2.1, at=(0, 0, 1.30))]; m.save(view=(28, 14))



# ================================================================================================= the people of Big Tangle: clothes-peg dolls with big heads
PEACH, TAN, PALE, BROWN, DEEP, PINKISH = mix(mix(C.sand, C.cream, 0.45), C.coral, 0.20), mix(mix(C.dune, C.sand, 0.35), C.coral, 0.22), mix(mix(C.paper, C.cream, 0.4), C.coral, 0.10), mix(C.wood, C.mesa, 0.18), mix(C.wood_dark, C.mesa_dark, 0.30), mix(mix(C.sand, C.cream, 0.3), C.coral, 0.42)


def warp(m, fn):
    """Bends a finished model (pivots too). For leaning and other bad habits."""
    for p in m.parts.values(): p.v = [V3(fn(*v)) for v in p.v]; p.pivot = V3(fn(*p.pivot))


def along(pts):
    """fn(x, y, z): distance travelled along a polyline, for cuffs and socks."""
    Q = [np.array(p, float) for p in pts]; L = np.cumsum([0] + [np.linalg.norm(b - a) for a, b in zip(Q, Q[1:])])
    def fn(x, y, z):
        P = np.stack(np.broadcast_arrays(x, y, z), -1).astype(float).reshape(-1, 3); best = np.full(len(P), 1e9); out = np.zeros(len(P))
        for i, (a, b) in enumerate(zip(Q, Q[1:])): ab = b - a; l = np.linalg.norm(ab); t = (P - a) @ ab / (l * l); u = np.clip(t, 0 if i else -9, 1 if i < len(Q) - 2 else 9); d = np.linalg.norm(P - a - np.clip(t, 0, 1)[:, None] * ab, axis=1); k = d < best; best[k] = d[k]; out[k] = L[i] + u[k] * l
        return out
    fn.length = L[-1]; return fn


def arm(m, name, pts, skin, sleeve, cut, r=(0.062, 0.052, 0.042), hand=1.0, thumb=(0, -1, 0.3), cuff=None, mat=PAINT, h=0.047, lift=0.010, grip=False, parent="body"):
    """Mitten arm through shoulder, elbow, wrist. cut = how much of it (0..1) the sleeve covers. Pivot = shoulder."""
    p = m.part(name, pts[0], parent); c = Clay(0.02); c.limb(pts, list(r)); a, b = V3(pts[-2]), V3(pts[-1]); d = (b - a).normalized(); w = b + d * 0.045 * hand; t = V3(thumb); t = (t - d * t.dot(d)).normalized()
    c.egg(tuple(w), 0.052 * hand); c.limb([tuple(w - d * 0.01 * hand), tuple(w + (d * 0.75 + t) * 0.050 * hand)], [0.021 * hand, 0.017 * hand], k=0.012)
    if not grip: c.egg(tuple(w + d * 0.040 * hand), 0.041 * hand, k=0.02)
    s = c.skin(h, skin); s0 = along(pts); L = s0.length
    if cut > 0: s.dye(lambda x, y, z: L * cut - s0(x, y, z), sleeve, mat=mat, lift=lift, snap=0.35)
    s.put(p)
    if cuff and cut > 0: f = L * cut; k = min(int(np.searchsorted(np.cumsum([(V3(q) - V3(o)).length for o, q in zip(pts, pts[1:])]), f - 1e-6)), len(pts) - 2); o, q = V3(pts[k]), V3(pts[k + 1]); f -= sum((V3(y_) - V3(x_)).length for x_, y_ in zip(pts[:k], pts[1:k + 1])); t = min(f / (q - o).length, 1); e = o.lerp(q, t); rr = r[k] + (r[k + 1] - r[k]) * t + lift + 0.004; dd = (q - o).normalized(); u_, v_ = frame(dd, (0, 1, 0.2)); p.tube([e + (u_ * math.cos(TAU * i / 12) + v_ * math.sin(TAU * i / 12)) * rr for i in range(12)], 0.012, cuff, 5, True, mat=mat)
    return w, d, t


def head(m, pivot, c, skin, mouth, h=0.047, lip=None, lip_r=0.006, up_r=None, cheeks=None, hair=(), parent="body", taper=0.35):
    """Head with a puppet jaw. mouth = (z, half width, smile, y behind which the jaw ends). hair = list of dye arguments.
    Parts: head (pivot neck) and jaw (pivot under the ears; turn around X to open, 8 to 16 degrees)."""
    hd = m.part("head", pivot, parent); z0, w, smile, yb = mouth; s = c.skin(h, skin); curve_ = lambda x: z0 + smile * (np.abs(x) / w) ** 2
    s.dye(lambda x, y, z: np.where(y < yb, np.minimum(curve_(x) - z, (w - np.abs(x)) * 1.0), -0.05), skin, snap=0.35, fine=2)
    jaw = Skin(c, s.V, [t for t, q in zip(s.T, s.sel) if q], None); jaw.c = [skin] * len(jaw.T); jaw.fx = [None] * len(jaw.T)
    s.c = [mix(C.plum, C.mesa_dark, 0.35) if q else k for k, q in zip(s.c, s.sel)]; s._lift(s.sel, -0.034, None)
    for a, kw in hair: s.dye(*a, **kw)
    s.put(hd); N = jaw.normals(); E = {(t[i], t[(i + 1) % 3]) for t in jaw.T for i in range(3)}; low = {}
    for a, b in [e for e in E if (e[1], e[0]) not in E]:
        for i in (a, b):
            if i not in low: low[i] = len(jaw.V); jaw.V.append(jaw.V[i] - N[i] * 0.026)
        jaw.T += [(low[a], low[b], b), (low[a], b, a)]; jaw.c += [shade(skin, -0.25)] * 2; jaw.fx += [None] * 2
    j = m.part("jaw", (0, pivot[1] + 0.03, z0 + 0.035), "head"); jaw.put(j); P = [(x * w * 0.97, float(curve_(x * w * 0.97))) for x in (-1, -0.66, -0.33, 0, 0.33, 0.66, 1)]
    stroke(hd, c, [(x, z + 0.002) for x, z in P], up_r or lip_r, lip or C.plum, 0.0015, seg=5, steps=2, taper=taper)
    stroke(j, c, [(x * 0.90, z - lip_r * 0.9) for x, z in P], lip_r, lip or shade(skin, -0.22), 0.001, seg=5, steps=2, taper=taper)
    stroke(hd, c, [(x * 0.80, z - 0.010) for x, z in P], 0.012, C.white, -0.021, seg=5, steps=1, taper=0.8)
    for x, z, rx, rz, col in cheeks or (): 
        for sx in (1, -1): q, n = c.hit((sx * x * 1.5, -3, z), (-sx * x * 0.5 / 3, 1, 0)); dome(hd, q, n, rx, rz, 0.004, col, 12, 2, 0.3)
    m.ignore("head", "jaw").ignore("jaw", "head"); return hd


def bead_eyes(part, c, x, z, rx, rz, lid=None, lid_r=0.011, lash=None, look=0.0, iris=None):
    """Two glossy beads. lid = colour of a heavy upper lid, lash = colour of flicked-up lashes."""
    for sx in (1, -1):
        q, n = c.face(sx * x, z); at = dome(part, q, n, rx, rz, min(rx, rz) * 0.75, C.black, 14, 5, 0.42); q2, n2 = at(-0.28, 0.40); dome(part, q2, n2, rx * 0.30, rz * 0.28, 0.0016, C.white, 8, 1, 0.2, 90, glow=0.5)
        if lid: part.tube([at(u, v)[0] + at(u, v)[1] * 0.002 for u, v in ((-0.98, 0.05), (-0.72, 0.52), (0, 0.72), (0.72, 0.52), (0.98, 0.05))], [lid_r * 0.5, lid_r, lid_r * 1.1, lid_r, lid_r * 0.5], lid, 5, smooth_steps=2)
        if lash:
            for k in range(3): u = sx * (0.45 + 0.24 * k); v = 0.82 - 0.26 * k; q3, n3 = at(u, v); part.tube([q3 - n3 * 0.004, q3 + n3 * 0.010 + V3((sx * (0.010 + 0.006 * k), 0, 0.020 - 0.004 * k))], [0.0050, 0.0015], lash, 4)


def flower(part, p, n, r, petal, mid, spin=0.0):
    """Five-petal print, barely raised."""
    x, y = frame(n); V = [V3(p) + V3(n) * 0.006]; V += [V3(p) + V3(n) * 0.0015 + (x * math.cos(a) + y * math.sin(a)) * (r * 0.55 if i % 3 == 0 else r) for i in range(15) for a in [spin + TAU * (i // 3 + (0, 0.28, 0.72)[i % 3]) / 5]]; part.mesh(V, [(0, 1 + i, 1 + (i + 1) % 15) for i in range(15)], petal); dome(part, V3(p) + V3(n) * 0.005, n, r * 0.30, r * 0.30, 0.004, mid, 6, 1, 0.1)


def shoe(c_or_part, x, y, col, sole, r=(0.062, 0.115, 0.055), turn=0):
    """Round toy shoe with a thick sole."""
    s = 1 if x > 0 else -1; c = Clay(0.03); c.egg((x, y - 0.035, 0.052), r, rot=(0, 0, s * turn)).egg((x, y + 0.02, 0.075), (r[0] * 0.85, r[1] * 0.6, r[2])).half(lambda x, y, z: 0.002 - z, 0.008); k = c.skin(0.050, col); k.dye(lambda x, y, z: 0.028 - z, sole, lift=0.008, snap=0.4); k.put(c_or_part)


def skein(part, pts, r, colors, twist=5.0, seg=6, steps=3, mat=WOOL):
    """A twisted hank of yarn along a curve."""
    P = [V3(q) for q in curve(pts, steps, False)]; n = len(P); m = len(colors)
    T = [(P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized() for i in range(n)]; N = T[0].orthogonal().normalized(); fr = []
    for t in T: N = (N - t * N.dot(t)).normalized(); fr.append((N.copy(), t.cross(N)))
    for k, col in enumerate(colors):
        Q = []
        for i in range(n): u = i / (n - 1); a = TAU * (k / m + twist * u); e = math.sin(math.pi * min(1, max(0, 0.06 + 0.88 * u))) ** 0.5; Q.append(P[i] + (fr[i][0] * math.cos(a) + fr[i][1] * math.sin(a)) * (r * 0.62 * e))
        part.tube(Q, [r * (0.35 if i in (0, n - 1) else 0.72) for i in range(n)], col, seg, mat=mat)


def cap_bill(part, c, r_in, r_out, width, color, drop_=0.05, curl=0.03, thick=0.016, seg=12, dy=0.0):
    """The peak of a cap or visor: c = centre of the head opening, facing -Y, width = half angle in degrees."""
    V, F = [], []
    for j, r in enumerate((0.0, 0.5, 1.0)):
        for lay in (0, 1):
            for i in range(seg + 1): a = math.radians(-width + 2 * width * i / seg); e = r * math.cos(math.radians(90 * (2 * i / seg - 1))) ** 0.55; V.append((c[0] + math.sin(a) * (r_in + 0.15 * e * (r_out - r_in)), c[1] - math.cos(a) * (r_in + dy) - e * (r_out - r_in), c[2] - drop_ * e * e - curl * math.sin(a) ** 2 * (0.3 + 0.7 * r) - lay * thick))
    k = seg + 1
    for j in range(2):
        for i in range(seg): a = j * 2 * k + i; F.append((a, a + 2 * k, a + 2 * k + 1, a + 1)); a += k; F.append((a, a + 1, a + 2 * k + 1, a + 2 * k))
    for i in range(seg): a = 4 * k + i; F.append((a, a + k, a + k + 1, a + 1))
    part.mesh(V, F, color)


def ring(part, c, n, r, w, color, seg=14, up=(0, 0, 1), ry=None, **kw):
    """Tube ring around c in the plane with normal n."""
    x, y = frame(n, up); return part.tube([V3(c) + x * (math.cos(TAU * i / seg) * r) + y * (math.sin(TAU * i / seg) * (ry or r)) for i in range(seg)], w, color, kw.pop("sides", 5), True, **kw)


def belt(part, c, z, r, color, n=18, tilt=0.0, off=0.0, sides=4, **kw):
    """Band around a body at height z, always touching it. tilt lowers the front."""
    P = [c.hit((math.sin(a) * 3, -math.cos(a) * 3, z - tilt * math.cos(a)), (-math.sin(a), math.cos(a), 0)) for a in [TAU * i / n for i in range(n)]]; part.tube([q + k * off for q, k in P], r, color, sides, True, **kw)


def hank():
    """Sells out of a pickup. Leans to his right, elbow at 0.87 m, made to rest on a tailgate."""
    m = Rig("hank", smooth=60, ao=0.55); skin = TAN; duck, duck2, shirt, hair = mix(C.dune, C.wood, 0.50), mix(C.sand, C.dune, 0.4), C.cactus, mix(C.concrete, C.wood_dark, 0.30)
    b = m.part("body", (0, 0, 0)); c = Clay(0.06); c.egg((0, -0.030, 0.740), (0.238, 0.222, 0.235)).egg((0, 0.005, 0.955), (0.205, 0.160, 0.150)).limb([(0.105, 0, 0.56), (0.118, 0, 0.12)], [0.112, 0.094], both=True).limb([(0, 0.0, 1.00), (0, -0.01, 1.12)], [0.100, 0.090])
    s = c.skin(0.060, shirt)
    s.dye(lambda x, y, z: np.minimum(z - 1.000 + np.abs(x) * 0.55, -y - 0.01), C.cream, snap=0.35)
    s.dye(lambda x, y, z: z - 1.065 + y * 0.25, skin, snap=0.35)
    bib = lambda x, y, z: np.maximum(np.maximum(0.775 - z + 0.10 * np.clip(y * 4, -0.2, 1), np.where(y < 0, np.minimum(0.125 - np.abs(x), 0.975 - z), -1)), -1)
    s.dye(bib, duck, lift=0.014, snap=0.35, fine=2); s.put(b)
    for sx in (1, -1):
        P = [c.hit((sx * (0.079 + 0.019 * math.sin(a)), -math.sin(a) * 1.5, 0.900 + math.cos(a) * 1.5), (0, math.sin(a), -math.cos(a))) for a in [math.radians(94 - 212 * i / 12) for i in range(13)]]; b.tube([q + n * 0.002 for q, n in P], 0.0215, duck, 5)      # braces
        q, n = c.face(sx * 0.098, 0.935); dome(b, q + n * 0.020, n, 0.019, 0.019, 0.009, C.brass, 8, 2, 0.1, mat=METAL)
        shoe(b, sx * 0.120, -0.02, C.mesa_dark, C.ink, (0.082, 0.128, 0.064), 10); ring(b, (sx * 0.117, 0, 0.135), (0, 0, 1), 0.108, 0.022, duck2, 10, up=(0, 1, 0))
    P = [(-0.075, 0.905), (-0.070, 0.820), (0, 0.806), (0.070, 0.820), (0.075, 0.905), (-0.075, 0.905)]
    for q, r in zip(P, P[1:]): stroke(b, c, [(q[0] + (r[0] - q[0]) * t, q[1] + (r[1] - q[1]) * t) for t in (0, 0.5, 1)], 0.0060, C.cream, 0.018, seg=3, steps=1, taper=1)                                                        # pocket
    for x, L, col in ((-0.030, 0.10, C.tomato), (0.012, 0.125, C.teal)): q, n = c.face(x, 0.895); o = q + n * 0.020; e = o + V3((x * 0.5 + 0.02, -0.01, L)); b.tube([o, e], 0.0062, C.wood_light, 4, mat=WOOD); b.ball(0.0135, e, col, 7, 4)                   # knitting needles
    skein(b, [(0.150, -0.222, 0.760), (0.155, -0.205, 0.900), (0.150, -0.120, 1.045), (0.145, 0.010, 1.105), (0.150, 0.130, 1.020), (0.155, 0.185, 0.860)], 0.052, [C.coral, C.cream, C.coral], 3.2)                             # a hank on Hank
    # head
    hz = 1.320; hc = Clay(0.045); hc.egg((0, -0.015, hz + 0.02), (0.196, 0.196, 0.200)).egg((0, -0.035, hz - 0.095), (0.178, 0.170, 0.125)).egg((0.200, 0.010, hz - 0.015), (0.026, 0.044, 0.056), k=0.015, both=True)
    hd = head(m, (0, 0, 1.11), hc, skin, (hz - 0.122, 0.100, 0.004, -0.06), lip_r=0.010, cheeks=[(0.132, hz - 0.040, 0.036, 0.025, mix(skin, C.coral, 0.6))],
              hair=[((lambda x, y, z: np.where(np.abs(x) < 0.199, np.minimum(y + 0.030, z - hz + 0.100 - np.clip(y, 0, 1) * 0.25), -0.05), hair), dict(lift=0.016, snap=0.35))])
    q, n = hc.face(0, hz - 0.028); dome(hd, q, (0, -1, 0.05), 0.058, 0.052, 0.064, mix(skin, C.coral, 0.40), 12, 5, 0.15, 115)
    for sx in (1, -1):                                                                                                                                      # the moustache: a yard brush
        mc = Clay(0.02); f = lambda x, z, o: tuple(hc.face(sx * x, hz + z)[0] + hc.face(sx * x, hz + z)[1] * o); mc.limb([f(0.012, -0.076, 0.030), f(0.070, -0.084, 0.036), f(0.126, -0.118, 0.030), f(0.138, -0.160, 0.034)], [0.037, 0.047, 0.032, 0.013])
        mc.skin(0.034, hair).put(hd, WOOL)
        stroke(hd, hc, [(sx * x, hz + z) for x, z in ((0.030, 0.076), (0.074, 0.088), (0.122, 0.062))], [0.014, 0.021, 0.010], hair, 0.006, seg=6, steps=2, mat=WOOL)
    bead_eyes(hd, hc, 0.076, hz + 0.020, 0.0280, 0.0350)
    # feed-store cap
    cz = hz + 0.118; pr = [(0.214, -0.014), (0.213, 0.040), (0.198, 0.092), (0.160, 0.134), (0.095, 0.160), (0, 0.170)]; hd.lathe(pr, (0, -0.015, cz), C.mustard, seg=8, arc=180, scale=(1, 1.04, 1.02)); pf = [(r * 1.015, z * (1.16 if z > 0.05 else 1)) for r, z in pr]; hd.lathe(pf, (0, -0.015, cz), C.cream, (0, 0, 180), seg=8, arc=180, scale=(1, 1.04, 1.0))
    hd.ball(0.018, (0, -0.005, cz + 0.180), C.mustard, 8, 4, scale=(1, 1, 0.6)); cap_bill(hd, (0, -0.015, cz + 0.020), 0.212, 0.350, 74, C.tomato, -0.012, 0.042); ring(hd, (0, -0.015, cz - 0.004), (0, 0, 1), 0.217, 0.010, C.tomato, 18, up=(0, 1, 0), ry=0.226)
    q = V3((0, -0.232, cz + 0.092)); n = V3((0, -1, 0.35)); dome(hd, q, n, 0.052, 0.046, 0.016, C.teal, 12, 3, 0.4)
    for a, e in ((0.5, 0.0), (0.5, 0.022), (0.5, -0.022), (-0.7, 0.012), (-0.7, -0.012)): x_, y_ = frame(n); d = x_ * math.cos(a) + y_ * math.sin(a); o = x_ * -math.sin(a) + y_ * math.cos(a); nn = n.normalized(); hd.tube([q + o * e + d * t * 0.040 + nn * (0.0115 - 0.006 * abs(t) - abs(e) * 0.08) for t in (-1, 0, 1)], 0.0036, C.twine_light, 4)       # a ball of twine
    resize(m, "head jaw", (0, 0, 1.10), 1.16)
    # arms: one elbow on the tailgate, one hand on the hip
    arm(m, "arm_r", [(-0.205, 0.0, 1.000), (-0.385, 0.020, 0.865), (-0.330, -0.200, 0.885)], skin, shirt, 0.62, (0.080, 0.066, 0.050), 1.15, (0, 0, 1), C.cream); arm(m, "arm_l", [(0.205, 0.0, 1.000), (0.385, 0.040, 0.840), (0.250, -0.135, 0.740)], skin, shirt, 0.62, (0.080, 0.066, 0.050), 1.15, (0, -0.3, 1), C.cream)
    warp(m, lambda x, y, z: (x - 0.155 * max(0, (z - 0.12) / 1.3) ** 1.2, y + 0.03 * max(0, z - 0.3) ** 2, z))
    m.looks = [dict(view=(0, 4)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(12, 6), zoom=2.4, at=(-0.14, 0, 1.38), pose={"jaw": dict(rot=(13, 0, 0))})]; m.save(view=(26, 8))


def lawn_chair(p):
    """Folding lawn chair: tube frame, woven webbing, sagging exactly as much as it should."""
    w = 0.275; ch = C.chrome
    for sx in (1, -1):
        p.tube([(sx * w, -0.30, 0.020), (sx * w, -0.02, 0.300), (sx * w, 0.20, 0.620)], 0.016, ch, 6, mat=METAL); p.tube([(sx * (w + 0.03), 0.30, 0.020), (sx * (w + 0.03), 0.0, 0.290), (sx * (w + 0.03), -0.24, 0.590)], 0.016, ch, 6, mat=METAL)
        p.tube([(sx * w, -0.250, 0.400), (sx * w, 0.185, 0.385)], 0.016, ch, 6, mat=METAL); p.tube([(sx * w, 0.170, 0.370), (sx * w, 0.235, 0.620), (sx * w * 0.97, 0.335, 1.000)], 0.016, ch, 6, mat=METAL)
        p.box((0.060, 0.46, 0.030), (sx * (w + 0.022), -0.015, 0.628), C.wood_light, bevel=0.010, mat=WOOD); p.ball(0.022, (sx * (w + 0.015), -0.005, 0.305), C.steel, 7, 4, mat=METAL)
    for q, r in (((-w, 0.335, 1.000), (w, 0.335, 1.000)), ((-w - 0.03, 0.30, 0.020), (w + 0.03, 0.30, 0.020)), ((-w, -0.30, 0.020), (w, -0.30, 0.020)), ((-w, -0.250, 0.400), (w, -0.250, 0.400))): p.tube([q, r], 0.016, ch, 6, mat=METAL)
    def strap(q, r, wid, col, sag, n, off):                                                                                                          # one ribbon of webbing
        q, r, wid = V3(q), V3(r), V3(wid); nn = (r - q).cross(wid).normalized(); P = [q.lerp(r, i / 4) + nn * (sag * math.sin(math.pi * i / 4) + off) for i in range(5)]; V = [a + wid * s_ + nn * t for a in P for s_, t in ((-0.5, 0.005), (0.5, 0.005), (0.5, -0.005), (-0.5, -0.005))]; F = []
        for i in range(4):
            for k in range(4): a, b = i * 4 + k, i * 4 + (k + 1) % 4; F.append((a, b, b + 4, a + 4))
        cc = sum(V, V3()) / len(V); f = F[4]
        if (V[f[1]] - V[f[0]]).cross(V[f[2]] - V[f[0]]).dot(V[f[0]] - sum(V[4:8], V3()) / 4) < 0: F = [f[::-1] for f in F]
        p.mesh(V, F, col, mat=KNIT)
    cols = [C.teal, C.cream, C.tomato, C.cream, C.teal]
    for i, x in enumerate((-0.20, -0.10, 0, 0.10, 0.20)): strap((x, -0.25, 0.405), (x, 0.185, 0.390), (0.082, 0, 0), cols[i], 0.035, 5, 0.0); strap((x, 0.205, 0.455), (x, 0.332, 0.995), (0.082, 0, 0), cols[i], 0.03, 5, 0.0)
    for k, t in enumerate((0.12, 0.36, 0.60, 0.84)): y = -0.25 + 0.435 * t; strap((-w, y, 0.403 - 0.015 * t), (w, y, 0.403 - 0.015 * t), (0, 0.066, 0), [C.cream, C.mustard][k % 2], -0.033, 5, 0.006)
    for k, t in enumerate((0.30, 0.55, 0.80)): y, z = 0.205 + 0.127 * t, 0.455 + 0.54 * t; strap((-w, y, z), (w, y, z), (0, 0.015, 0.066), [C.mustard, C.cream][k % 2], 0.026, 5, -0.006)


def dot():
    """Dot Loomis, 74, owner. The chair is its own part, so she can fidget without it."""
    m = Rig("dot", smooth=60, ao=0.55); skin = PEACH; shirt, slack = C.teal, C.mustard; ch = m.part("chair", (0, 0, 0)); lawn_chair(ch)
    b = m.part("body", (0, 0.06, 0.44)); c = Clay(0.06); c.egg((0, 0.070, 0.545), (0.225, 0.185, 0.135)).egg((0, 0.030, 0.700), (0.200, 0.165, 0.190)).egg((0, 0.045, 0.850), (0.172, 0.130, 0.110)).egg((0.075, -0.075, 0.760), (0.090, 0.075, 0.075), both=True)
    c.limb([(0.092, 0.02, 0.520), (0.102, -0.275, 0.505), (0.104, -0.300, 0.200)], [0.098, 0.082, 0.066], both=True, k=0.03).limb([(0, 0.04, 0.90), (0, 0.02, 0.985)], [0.076, 0.070])
    s = c.skin(0.056, slack); s.dye(lambda x, y, z: np.minimum(z - 0.585, y + 0.145 + np.maximum(z - 0.625, 0) * 4), shirt, lift=0.014, snap=0.35)
    neck = lambda x, y, z: z - 0.905 + np.maximum(-y, 0) * 0.45 - np.abs(x) * 0.15; s.dye(lambda x, y, z: np.minimum(neck(x, y, z) + 0.040, 0.06) - np.where(y < 0, np.maximum(0.016 - np.abs(x), 0) * 3, 0), C.cream, lift=0.010, snap=0.35); s.dye(neck, skin, snap=0.35); s.put(b)
    for sx in (1, -1):
        k = Clay(0.02); k.limb([(sx * 0.104, -0.300, 0.235), (sx * 0.104, -0.300, 0.085)], [0.050, 0.044]); k = k.skin(0.047, skin); k.dye(lambda x, y, z: 0.128 - z, C.cream, snap=0.4); k.put(b); ring(b, (sx * 0.104, -0.300, 0.140), (0, 0, 1), 0.048, 0.013, C.coral, 10, up=(0, 1, 0), mat=KNIT); ring(b, (sx * 0.104, -0.300, 0.205), (0, 0, 1), 0.067, 0.011, shade(slack, -0.12), 12, up=(0, 1, 0)); shoe(b, sx * 0.106, -0.315, C.tomato, C.cream, (0.056, 0.100, 0.050), 8)
    pts = [(p_, n) for p_, n in scatter(s, 60, lambda p_, n: p_.z > 0.61 and neck(p_.x, p_.y, p_.z) < -0.075 and abs(p_.x) < 0.20 and n.z < 0.8, seed=8, gap=0.100)]
    for i, (p_, n) in enumerate(pts[:16]): flower(b, p_ + n * 0.003, n, 0.043, [C.coral, C.cream, C.pink][i % 3], C.mustard if i % 3 else C.tomato, i * 0.7)
    for z in (0.800, 0.725, 0.650): q, n = c.face(0, z); dome(b, q + n * 0.011, n, 0.0105, 0.0105, 0.005, C.cream, 7, 1, 0.1)
    # head
    hz = 1.155; hc = Clay(0.045); hc.egg((0, 0.005, hz + 0.02), (0.186, 0.185, 0.190)).egg((0.070, -0.060, hz - 0.070), (0.105, 0.105, 0.090), both=True).egg((0, -0.075, hz - 0.125), (0.072, 0.075, 0.055))
    hd = head(m, (0, 0.025, 0.975), hc, skin, (hz - 0.102, 0.080, 0.022, -0.05), lip=C.tomato, lip_r=0.0095, up_r=0.008, cheeks=[(0.132, hz - 0.050, 0.034, 0.026, mix(skin, C.coral, 0.65))])
    q, n = hc.face(0, hz - 0.044); dome(hd, q, (0, -1, 0.10), 0.044, 0.036, 0.062, mix(skin, C.coral, 0.45), 10, 4, 0.2, 110)
    for sx in (1, -1): stroke(hd, hc, [(sx * 0.092, hz - 0.040), (sx * 0.112, hz - 0.070), (sx * 0.104, hz - 0.098)], 0.0035, shade(skin, -0.22), 0, seg=4, steps=2)                      # a life of laughing at people
    bead_eyes(hd, hc, 0.076, hz + 0.014, 0.0285, 0.0345, lash=C.ink)
    hair = Clay(0.022); rnd = random.Random(6); hair.egg((0, 0.045, hz + 0.065), (0.192, 0.165, 0.165))                                                       # a perm you could lose a comb in
    for i in range(46):
        z = 1 - (i + 0.5) / 46 * 1.55; a = i * 2.39996; r = math.sqrt(max(0, 1 - z * z)); d = V3((r * math.cos(a), r * math.sin(a), z))
        if d.y < -0.45 and z < 0.56 or d.y < -0.05 and z < 0.10: continue
        hair.egg(tuple(V3((0, 0.030, hz + 0.050)) + V3((d.x * 0.205, d.y * 0.190, d.z * 0.200))), rnd.uniform(0.046, 0.060))
    for sx in (1, -1): hair.egg((sx * 0.188, -0.045, hz + 0.040), 0.046).egg((sx * 0.196, -0.010, hz - 0.030), 0.044)
    [hair.egg((x, -0.135 + abs(x) * 0.25, hz + 0.142 - abs(x) * 0.12), 0.047) for x in (-0.135, -0.068, 0, 0.068, 0.135)]; hair.skin(0.045, mix(C.white, C.sky, 0.10), relax=3).put(hd, WOOL)
    ring(hd, (0, -0.030, hz + 0.130), (0, 0.10, 1), 0.222, 0.020, C.tomato, 20, up=(0, 1, 0), ry=0.186, mat=KNIT); cap_bill(hd, (0, 0.010, hz + 0.165), 0.212, 0.370, 78, C.mint, 0.010, 0.050, 0.012)     # sun visor
    for sx in (1, -1):                                                                                                                                      # glasses like two television sets
        o = V3((sx * 0.080, -0.216, hz + 0.010)); n = V3((sx * 0.22, -1, 0.04)).normalized(); x, y = frame(n); P = [o + x * (math.copysign(abs(math.cos(t)) ** 0.72, math.cos(t)) * 0.066 * (1 + 0.10 * (math.sin(t) > 0.3) * (math.cos(t) * sx > 0))) + y * (math.copysign(abs(math.sin(t)) ** 0.72, math.sin(t)) * 0.058 + 0.016 * max(0, math.cos(t) * sx) * max(0, math.sin(t))) for t in [TAU * i / 18 for i in range(18)]]
        hd.tube(P, 0.0105, C.plum, 5, True); hd.tube([o + x * (sx * 0.070) + y * 0.016, V3((sx * 0.192, -0.060, hz + 0.028)), V3((sx * 0.186, 0.060, hz + 0.020))], 0.0075, C.plum, 5); hd.ball(0.019, (sx * 0.205, -0.012, hz - 0.085), C.mustard, 8, 5, mat=WOOL)
    hd.tube([(-0.018, -0.222, hz + 0.026), (0, -0.228, hz + 0.034), (0.018, -0.222, hz + 0.026)], 0.0085, C.plum, 5)
    resize(m, "head jaw", (0, 0.025, 0.975), 1.14)
    # arms: the left one holds on to the chair, the right one holds the megaphone
    arm(m, "arm_l", [(0.172, 0.040, 0.865), (0.300, 0.070, 0.720), (0.285, -0.125, 0.680)], skin, shirt, 0.40, (0.066, 0.052, 0.041), 0.95, (-1, 0, 0.2), C.cream); w, d, t = arm(m, "arm_r", [(-0.172, 0.040, 0.865), (-0.345, 0.000, 0.750), (-0.320, -0.200, 0.830)], skin, shirt, 0.40, (0.066, 0.052, 0.041), 0.95, (1, 0, 0.3), C.cream, grip=True)
    ar = m.parts["arm_r"]; o = w + V3((0.020, -0.020, 0.045)); ax = V3((-0.06, -1, 0.36)).normalized(); R = ax.to_track_quat("Z", "Y").to_matrix(); e = R.to_euler(); rot = tuple(math.degrees(a) for a in e)
    ar.lathe([(0.0, -0.105), (0.030, -0.105), (0.036, -0.090), (0.030, -0.075), (0.036, -0.010), (0.056, 0.090), (0.094, 0.190), (0.122, 0.235), (0.134, 0.245), (0.134, 0.262), (0.118, 0.258), (0.086, 0.190), (0.044, 0.080), (0, 0.060)], o, [C.ink, C.ink, C.ink, C.cream, C.mustard, C.mustard, C.mustard, C.tomato, C.tomato, C.tomato, C.tomato, shade(C.tomato, -0.35), shade(C.tomato, -0.6)], rot, seg=16)
    ar.tube([o + R @ V3((0, 0.034, -0.030)), o + R @ V3((0, 0.085, -0.020)), o + R @ V3((0, 0.085, 0.060)), o + R @ V3((0, 0.044, 0.075))] if (R @ V3((0, 1, 0))).z < 0 else [o + R @ V3((0, -0.034, -0.030)), o + R @ V3((0, -0.085, -0.020)), o + R @ V3((0, -0.085, 0.060)), o + R @ V3((0, -0.044, 0.075))], 0.012, C.ink, 5, smooth_steps=2)
    m.looks = [dict(view=(0, 6)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(14, 6), zoom=2.3, at=(0, 0, 1.18), pose={"jaw": dict(rot=(13, 0, 0))})]; m.save(view=(30, 10))



def worsted():
    """Mr. Worsted of Worsted & Sons. Very polite. Briefcase in his left hand, a calling card in his right."""
    m = Rig("worsted", smooth=60, ao=0.55); skin = PALE; suit, suit2, vest, hair = mix(C.steel, C.navy, 0.42), mix(C.steel, C.navy, 0.62), mix(C.steel, C.chrome, 0.35), mix(C.steel, C.chrome, 0.30)
    b = m.part("body", (0, 0, 0)); c = Clay(0.05); c.egg((0, 0.0, 0.930), (0.142, 0.112, 0.200)).egg((0, 0.005, 1.130), (0.150, 0.105, 0.130)).egg((0, 0.010, 1.215), (0.190, 0.088, 0.062)).limb([(0.072, 0, 0.82), (0.078, 0, 0.10)], [0.080, 0.062], both=True).limb([(0, 0.0, 1.24), (0, -0.015, 1.38)], [0.060, 0.055])
    s = c.skin(0.052, suit2); v = lambda x, y, z: np.where(y < 0.0, 0.066 * np.clip((z - 0.915) / 0.30, 0, 1) - np.abs(x), -0.1)                        # the V of the jacket
    s.dye(lambda x, y, z: z - 0.660 - 0.10 * np.maximum(0, 0.06 - np.abs(x)) / 0.06 * (y < 0), suit, mat=WOOL, lift=0.016, snap=0.35)
    s.dye(lambda x, y, z: np.where(z > 0.90, v(x, y, z), -0.1), vest, mat=WOOL, snap=0.35, fine=2); s.dye(lambda x, y, z: np.where(y < 0.02, np.minimum(0.060 * np.clip((z - 1.090) / 0.14, 0, 1) - np.abs(x), 1), -0.1), C.white, snap=0.35, fine=2)
    s.dye(lambda x, y, z: np.minimum(z - 1.250, 0.088 - np.hypot(x, y)), C.white, lift=0.010, snap=0.35); s.dye(lambda x, y, z: z - 1.300 - np.maximum(y, 0) * 0.2, skin, snap=0.35); s.put(b)
    for sx in (1, -1):
        shoe(b, sx * 0.080, -0.02, C.ink, C.black, (0.056, 0.125, 0.046), 8); V = [c.face(sx * x, z)[0] + V3((0, -o, 0)) for x, z, o in ((0.010, 0.905, 0.018), (0.040, 0.985, 0.024), (0.076, 1.070, 0.025), (0.108, 1.130, 0.024), (0.074, 1.148, 0.026), (0.098, 1.185, 0.024), (0.072, 1.255, 0.020), (0.054, 1.150, 0.023), (0.034, 1.040, 0.022))]; F = [(0, 1, 8), (1, 2, 8), (2, 7, 8), (2, 3, 4), (2, 4, 7), (4, 5, 6), (4, 6, 7)]
        n = len(V); nm = sum(((V[g[1]] - V[g[0]]).cross(V[g[2]] - V[g[0]]) for g in F), V3()); F = F if nm.y < 0 else [g[::-1] for g in F]; W = [q + V3((0, 0.020, 0)) for q in V]; R_ = [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)]; f = F + [g if nm.y < 0 else g[::-1] for g in R_]
        b.mesh(V + W, f, shade(suit, 0.16), mat=WOOL)                                                                                                        # lapels
        for x in (0.035, 0.075, 0.112): stroke(b, c, [(sx * x * (0.9 + 0.2 * t), 0.70 + t * (0.40 if x > 0.05 else 0.20)) for t in (0, 0.33, 0.66, 1)], 0.0028, shade(suit, 0.35), 0.0165, seg=3, steps=1, taper=1)    # pinstripes
    tie = [(-0.014, 1.268), (0.014, 1.268), (0.010, 1.238), (0.026, 1.060), (0.0, 1.030), (-0.026, 1.060), (-0.010, 1.238)]; T = [c.face(x, min(z, 1.258))[0] + V3((0, -0.020 - 0.006 * (abs(x) < 0.012), z - min(z, 1.258))) for x, z in tie]; b.mesh(T + [q + V3((0, 0.02, 0)) for q in T], [(0, 2, 1), (0, 6, 2), (6, 5, 2), (2, 5, 3), (3, 5, 4)] + [(i, (i + 1) % 7, (i + 1) % 7 + 7, i + 7) for i in range(7)], C.plum)
    q, n = c.face(0, 1.262); dome(b, q + V3((0, -0.012, 0)), n, 0.021, 0.019, 0.015, C.plum, 8, 2, 0.1, pinch=0.25)
    for z in (0.940, 0.985, 1.030): q, n = c.face(0, z); dome(b, q + n * 0.015, n, 0.009, 0.009, 0.005, C.ink, 6, 1, 0.1)
    q, n = c.face(0.099, 1.052); r = c.face(0.086, 1.050)[0]; u = c.face(0.112, 1.050)[0]; b.tube([r + n * 0.017, q + n * 0.018, u + n * 0.017], 0.0055, shade(suit, 0.16), 4, mat=WOOL)
    for k, (x, z) in enumerate(((0.089, 1.054), (0.099, 1.056), (0.109, 1.054))): q, n = c.face(x, z); tuft(b, q + n * 0.019, n, ((k - 1) * 0.28, 0, 1), 0.040 - 0.006 * (k != 1), 0.024, C.tomato, flat=0.6, bend=0.10, seg=5, mat=PAINT)                            # the only colour he owns
    # head: long, thin, patient
    hz = 1.585; hc = Clay(0.035); hc.egg((0, 0.0, hz + 0.030), (0.140, 0.158, 0.170)).egg((0, -0.035, hz - 0.090), (0.104, 0.112, 0.120)).egg((0, -0.095, hz - 0.180), (0.046, 0.044, 0.040)).egg((0.142, 0.020, hz - 0.010), (0.018, 0.036, 0.056), k=0.012, both=True).limb([(0, -0.140, hz + 0.045), (0, -0.215, hz - 0.030)], [0.016, 0.027], k=0.02).egg((0.072, -0.100, hz - 0.030), (0.040, 0.036, 0.030), k=0.03, both=True)
    hd = head(m, (0, 0.0, 1.335), hc, skin, (hz - 0.112, 0.066, 0.016, -0.03), h=0.040, lip=shade(skin, -0.42), lip_r=0.0045, taper=0.25,
              hair=[((lambda x, y, z: np.where(np.abs(x) < 0.146, np.minimum(y - 0.030, z - hz + 0.100), -0.05), hair), dict(lift=0.012, snap=0.35))])
    hr = Clay(0.022); part_ = 0.062                                                                                                                         # a side parting you could rule lines with
    for x0, r in ((0.030, 0.030), (-0.018, 0.033), (-0.066, 0.033), (-0.108, 0.028)): P = [hc.hit((x * 0.9, y, 3), (0, 0, -1))[0] for x, y in ((x0 + 0.018, -0.122 + abs(x0) * 0.45), (x0 - 0.004, -0.050), (x0 - 0.010, 0.030), (x0 * 0.9, 0.100))]; hr.limb([tuple(q + V3((0, 0, dz))) for q, dz in zip(P, (0.016, 0.012, 0.004, -0.006))], [r * 0.80, r, r, r * 0.9])
    for x0, r in ((0.088, 0.024), (0.118, 0.024)): P = [hc.hit((x * 0.96, y, 3), (0, 0, -1))[0] for x, y in ((x0 - 0.010, -0.085 + (x0 - 0.088) * 0.8), (x0, -0.010), (x0, 0.070))]; hr.limb([tuple(q) for q in P], [r * 0.8, r, r])
    hr.egg((0, 0.070, hz + 0.075), (0.146, 0.104, 0.128)).egg((0.010, 0.0, hz + 0.105), (0.122, 0.105, 0.108)); hs = hr.skin(0.034, hair); hs.put(hd, WOOL)
    for sx in (1, -1): P = [hc.hit((sx * 2, y, hz + z), (-sx, 0, 0)) for y, z in ((-0.030, 0.105), (-0.010, 0.060), (0.0, 0.010), (-0.012, -0.030))]; hd.tube([q - n * 0.006 + V3((0, 0.012, 0)) for q, n in P], [0.016, 0.022, 0.019, 0.008], mix(hair, C.white, 0.45), 6, mat=WOOL, smooth_steps=2)                    # silver temples
    bead_eyes(hd, hc, 0.056, hz + 0.028, 0.0190, 0.0235, lid=shade(skin, -0.13), lid_r=0.0095)
    for sx in (1, -1): stroke(hd, hc, [(sx * 0.026, hz + 0.062), (sx * 0.060, hz + 0.086), (sx * 0.100, hz + 0.070)], [0.005, 0.0075, 0.003], shade(hair, -0.35), 0.003, seg=5, steps=2); stroke(hd, hc, [(sx * 0.040, hz - 0.052), (sx * 0.072, hz - 0.088), (sx * 0.078, hz - 0.118)], 0.0030, shade(skin, -0.20), 0, seg=4, steps=2)
    resize(m, "head jaw", (0, 0, 1.335), 1.10)
    arm(m, "arm_l", [(0.185, 0.010, 1.205), (0.232, 0.030, 0.960), (0.236, -0.030, 0.745)], skin, suit, 0.94, (0.056, 0.048, 0.040), 0.90, (0, -1, 0), C.white, mat=WOOL, grip=True); arm(m, "arm_r", [(-0.185, 0.010, 1.205), (-0.235, 0.020, 0.980), (-0.150, -0.195, 1.020)], skin, suit, 0.92, (0.056, 0.048, 0.040), 0.90, (0.3, 0, 1), C.white, mat=WOOL)
    al = m.parts["arm_l"]; o = V3((0.240, -0.045, 0.500)); al.box((0.095, 0.400, 0.270), o, C.wood_dark, (0, 0, 0), bevel=0.020, cuts=1); al.box((0.104, 0.410, 0.030), o + V3((0, 0, 0.055)), shade(C.wood_dark, -0.35), bevel=0.006)                # briefcase
    for y in (-0.130, 0.130): al.box((0.112, 0.036, 0.052), o + V3((0, y, 0.050)), C.brass, bevel=0.006, mat=METAL)
    for y in (-0.195, 0.195):
        for z in (-0.125, 0.125): al.box((0.103, 0.034, 0.034), o + V3((0, y, z)), C.brass, bevel=0.006, mat=METAL)
    al.tube([o + V3((0, -0.065, 0.130)), o + V3((0, -0.060, 0.176)), o + V3((0, 0.060, 0.176)), o + V3((0, 0.065, 0.130))], 0.013, C.ink, 6, smooth_steps=2); al.text("W&S", 0.062, o + V3((0.0475, 0, -0.070)), C.brass, (0, 0, 90), 0.010)
    ar = m.parts["arm_r"]; ar.box((0.094, 0.006, 0.058), (-0.095, -0.285, 1.085), C.white, (-16, 0, 14), bevel=0.0); ar.box((0.056, 0.004, 0.007), (-0.0955, -0.2895, 1.088), C.ink, (-16, 0, 14), bevel=0.0)                                                    # his card
    m.looks = [dict(view=(0, 4)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(14, 4), zoom=2.9, at=(0, 0, 1.58), pose={"jaw": dict(rot=(10, 0, 0))})]; m.save(view=(30, 8))


def waitress():
    """Runs the diner. The hair is load-bearing."""
    m = Rig("waitress", smooth=75, ao=0.55); skin = BROWN; dress, hair = mix(C.mint, C.teal, 0.28), mix(C.mesa, C.mustard, 0.25)
    b = m.part("body", (0, 0, 0)); c = Clay(0.05); c.egg((0, 0.0, 0.900), (0.145, 0.120, 0.120)).egg((0, 0.005, 1.015), (0.165, 0.105, 0.085)).egg((0.062, -0.070, 0.945), (0.080, 0.070, 0.072), both=True).egg((0, 0.015, 0.720), (0.195, 0.165, 0.110)).limb([(0, 0.0, 1.04), (0, -0.01, 1.14)], [0.060, 0.056])
    s = c.skin(0.052, dress); nk = lambda x, y, z: z - 1.068 + np.maximum(-y, 0) * 0.75 - np.abs(x) * 0.25; s.dye(lambda x, y, z: nk(x, y, z) + 0.050 - np.where(y < 0, np.maximum(0.018 - np.abs(x), 0) * 4, 0), C.cream, lift=0.010, snap=0.35); s.dye(nk, skin, snap=0.35); s.put(b)
    sk = [(0.150, 0.800), (0.200, 0.725), (0.238, 0.620), (0.262, 0.500), (0.270, 0.440), (0.262, 0.428), (0.200, 0.470), (0, 0.520)]; P = []; seg = 24; V, F, K = [], [], []                                                                # skirt with box pleats
    for r, z in sk: V += [(math.sin(TAU * i / seg) * r * (1 + (0.045 if i % 2 else -0.02) * max(0, (0.76 - z) / 0.33)), 0.010 - math.cos(TAU * i / seg) * r * 0.90 * (1 + (0.045 if i % 2 else -0.02) * max(0, (0.76 - z) / 0.33)), z) for i in range(seg)]
    for j in range(len(sk) - 2):
        for i in range(seg): a, q = j * seg + i, j * seg + (i + 1) % seg; F.append((q, a, a + seg, q + seg)); K.append(dress if j < 3 else (C.cream if j < 5 else shade(dress, -0.4)))
    b.mesh(V[:-seg], F, K)
    ap = lambda a, z, o: (math.sin(a) * (np.interp(z, [q[1] for q in sk[:5]][::-1], [q[0] for q in sk[:5]][::-1]) * 1.045 + o), 0.010 - math.cos(a) * (np.interp(z, [q[1] for q in sk[:5]][::-1], [q[0] for q in sk[:5]][::-1]) * 0.945 + o), z); V, F = [], []                  # apron
    zs = [0.800, 0.720, 0.640, 0.560, 0.520, 0.500]; ws = [0.75, 0.80, 0.80, 0.76, 0.62, 0.40]; n = 9
    for lay in (0.012, 0.0):
        for z, w in zip(zs, ws): V += [ap(w * (2 * i / (n - 1) - 1), z, lay) for i in range(n)]
    for j in range(5):
        for i in range(n - 1): a = j * n + i; F.append((a, a + n, a + n + 1, a + 1)); a += 6 * n; F.append((a, a + 1, a + n + 1, a + n))
    for i in range(n - 1): a = 5 * n + i; F.append((a, a + 6 * n, a + 6 * n + 1, a + 1))
    for j in range(5):
        a = j * n; F.append((a, a + 6 * n, a + 7 * n, a + n)); a = j * n + n - 1; F.append((a, a + n, a + 7 * n, a + 6 * n))
    b.mesh(V, F, C.cream); ring(b, (0, 0.004, 0.808), (0, 0, 1), 0.160, 0.016, C.cream, 16, up=(0, 1, 0), ry=0.132); [b.tube([ap(a0, 0.660, 0.016), ap(a0 * 0.95, 0.600, 0.016), ap(0, 0.585, 0.016), ap(-a0 * 0.95, 0.600, 0.016), ap(-a0, 0.660, 0.016)], 0.0055, C.coral, 4) for a0 in (0.42,)]
    for sx in (1, -1): q = V3((sx * 0.030, 0.140, 0.810)); b.tube([(0, 0.150, 0.810), (sx * 0.075, 0.185, 0.850), (sx * 0.095, 0.185, 0.800), (0, 0.155, 0.805)], [0.016, 0.024, 0.022, 0.012], C.cream, 5, smooth_steps=2); b.tube([(sx * 0.010, 0.155, 0.800), (sx * 0.045, 0.215, 0.700), (sx * 0.055, 0.255, 0.600)], [0.014, 0.022, 0.026], C.cream, 5)      # bow
    for sx in (1, -1): b.tube([(sx * 0.082, 0.010, 0.560), (sx * 0.086, 0.005, 0.240), (sx * 0.086, 0.0, 0.070)], [0.064, 0.056, 0.042], skin, 9, smooth_steps=2); shoe(b, sx * 0.088, -0.015, C.white, C.coral, (0.052, 0.100, 0.044), 10)
    q, n = c.face(0.082, 0.950); b.box((0.070, 0.010, 0.030), q + n * 0.006, C.coral, (-12, 0, 14), bevel=0.004); [b.box((0.046, 0.004, 0.005), q + n * 0.012 + V3((0, -0.001, dz)), C.cream, (-12, 0, 14), bevel=0) for dz in (0.006, -0.006)]
    # head
    hz = 1.335; hc = Clay(0.04); hc.egg((0, 0.0, hz + 0.020), (0.176, 0.178, 0.188)).egg((0.060, -0.060, hz - 0.070), (0.100, 0.098, 0.085), both=True).egg((0, -0.080, hz - 0.125), (0.062, 0.062, 0.050)).egg((0.176, 0.022, hz - 0.010), (0.020, 0.034, 0.046), k=0.012, both=True)
    hd = head(m, (0, 0.0, 1.130), hc, skin, (hz - 0.086, 0.070, 0.020, -0.05), lip=C.tomato, lip_r=0.0105, up_r=0.009, cheeks=[(0.122, hz - 0.045, 0.032, 0.022, mix(skin, C.coral, 0.55))])
    q, n = hc.face(0, hz - 0.028); dome(hd, q, (0, -1, 0.15), 0.030, 0.027, 0.036, mix(skin, C.coral, 0.18), 10, 4, 0.2, 110)
    bead_eyes(hd, hc, 0.072, hz + 0.018, 0.0275, 0.0330, lid=C.teal, lid_r=0.011, lash=C.ink)
    for sx in (1, -1): stroke(hd, hc, [(sx * x, hz + z) for x, z in ((0.036, 0.074), (0.078, 0.098), (0.118, 0.080))], [0.005, 0.007, 0.003], shade(hair, -0.45), 0.003, seg=5, steps=2); ring(hd, (sx * 0.190, 0.005, hz - 0.088), (1, 0, 0), 0.026, 0.0055, C.mustard, 10, mat=METAL)
    dome(hd, *hc.face(0.066, hz - 0.066), 0.0052, 0.0052, 0.003, C.ink, 6, 1, 0.1)                                                                          # beauty spot
    hc2 = Clay(0.018)                                                                                                                                       # the beehive, five storeys
    for dz, r, rz, y in ((0.060, 0.196, 0.085, 0.030), (0.165, 0.196, 0.072, 0.034), (0.262, 0.180, 0.066, 0.038), (0.350, 0.150, 0.060, 0.040), (0.425, 0.106, 0.050, 0.042), (0.480, 0.056, 0.034, 0.042)): hc2.egg((0.004, y, hz + dz), (r, r * 0.95, rz), rot=(0, 7, 0))
    hc2.egg((0.152, -0.030, hz + 0.020), (0.042, 0.056, 0.060), k=0.03, both=True).egg((0, -0.105, hz + 0.140), (0.135, 0.075, 0.050), k=0.03)
    hs = hc2.skin(0.044, hair); hs.dye(lambda x, y, z: 0.026 - np.abs(x - 0.045 - 0.20 * (z - hz - 0.25) + 0.02 * np.sin(z * 30)) - (y > 0.02) * 0.1, mix(hair, C.white, 0.62), snap=0.35); hs.put(hd, WOOL)
    for sx in (1, -1): stroke(hd, hc, [(sx * 0.084, hz - 0.040), (sx * 0.104, hz - 0.070), (sx * 0.096, hz - 0.100)], 0.0035, shade(skin, -0.28), 0, seg=4, steps=2); stroke(hd, hc, [(sx * 0.128, hz + 0.018), (sx * 0.146, hz + 0.008)], 0.003, shade(skin, -0.25), 0, seg=3, steps=1)
    hd.tube([(0.115, -0.170, hz + 0.130), (0.205, 0.090, hz + 0.205)], 0.0110, C.mustard, 6); hd.tube([(0.115, -0.170, hz + 0.130), (0.104, -0.202, hz + 0.121)], [0.0110, 0.002], C.sand, 6); hd.ball(0.0135, (0.207, 0.096, hz + 0.207), C.pink, 7, 4)                                      # order pencil
    P = [(math.sin(a) * 0.190, 0.012 - math.cos(a) * 0.196, hz + 0.112 + 0.052 * math.cos(a)) for a in [math.radians(-62 + 124 * i / 8) for i in range(9)]]; V = [V3(p_) + V3((0, 0, dz)) + V3((p_[0], p_[1], 0)).normalized() * o for p_, i in zip(P, range(9)) for dz, o in ((0, 0.006), (0.052 * math.sin(math.pi * (0.12 + 0.76 * i / 8)) , 0.016), (0, -0.010))]; F = []
    for i in range(8):
        for k in range(3): a, q = i * 3 + k, i * 3 + (k + 1) % 3; F.append((a, q, q + 3, a + 3))
    cc = V3((0, 0.012, hz + 0.14)); f = F[12]; F = F if (V[f[1]] - V[f[0]]).cross(V[f[2]] - V[f[0]]).dot(V[f[0]] - cc) > 0 else [f[::-1] for f in F]; hd.mesh(V, F, C.cream)                                                                                                         # diner cap
    resize(m, "head jaw", (0, 0.0, 1.130), 1.12)
    # arms: hand on the hip, pot at the ready
    arm(m, "arm_l", [(0.158, 0.010, 1.020), (0.318, 0.050, 0.900), (0.215, -0.040, 0.800)], skin, dress, 0.36, (0.058, 0.046, 0.037), 0.88, (0, -0.5, 1), C.cream); w, d, t = arm(m, "arm_r", [(-0.158, 0.010, 1.020), (-0.265, 0.000, 0.860), (-0.245, -0.205, 0.935)], skin, dress, 0.36, (0.058, 0.046, 0.037), 0.88, (0, 0, 1), C.cream, grip=True)
    ar = m.parts["arm_r"]; o = V3((-0.250, -0.395, 0.840)); coffee = mix(C.wood_dark, C.ink, 0.45); ar.lathe([(0, 0.0), (0.078, 0.0), (0.094, 0.014), (0.098, 0.060), (0.092, 0.092)], o, coffee, seg=16); ar.lathe([(0.092, 0.092), (0.074, 0.130), (0.054, 0.152)], o, mix(C.sky, C.white, 0.4), seg=16); ar.lathe([(0.052, 0.150), (0.060, 0.150), (0.062, 0.176), (0.052, 0.182), (0.030, 0.190), (0, 0.192)], o, C.tomato, seg=16)
    ring(ar, o + V3((0, 0, 0.094)), (0, 0, 1), 0.0935, 0.0065, C.chrome, 14, up=(0, 1, 0), mat=METAL); ar.ball(0.014, o + V3((0, 0, 0.200)), C.ink, 7, 5); ar.tube([o + V3((0, 0.052, 0.162)), o + V3((0, 0.150, 0.165)), o + V3((0, 0.162, 0.080)), o + V3((0, 0.094, 0.040))], 0.014, C.tomato, 6, smooth_steps=2); ar.prism([(-0.022, 0), (0.022, 0), (0, -0.034)], 0.05, o + V3((0, -0.062, 0.166)), C.tomato, bevel=0.0)
    m.looks = [dict(view=(0, 4)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(14, 4), zoom=2.1, at=(0, 0, 1.46), pose={"jaw": dict(rot=(13, 0, 0))})]; m.save(view=(30, 8))



# ---- tourists
def tourist_a():
    """The one with the camera. It hangs in his right hand's part; both arms rise together around X to take the picture."""
    m = Rig("tourist_a", smooth=60, ao=0.55); skin = PINKISH; polo, shorts, hair = C.sky, mix(C.sand, C.cream, 0.25), mix(C.mesa, C.wood, 0.4)
    b = m.part("body", (0, 0, 0)); c = Clay(0.055); c.egg((0, -0.030, 0.760), (0.222, 0.215, 0.205)).egg((0, 0.010, 0.955), (0.190, 0.142, 0.125)).limb([(0.092, 0, 0.60), (0.105, 0, 0.40)], [0.112, 0.108], both=True).limb([(0.105, 0, 0.42), (0.108, 0, 0.10)], [0.060, 0.050], both=True, k=0.03).limb([(0, 0.0, 1.00), (0, -0.01, 1.12)], [0.088, 0.080])
    s = c.skin(0.056, skin); s.dye(lambda x, y, z: np.minimum(z - 0.345, 0.70 - z), shorts, lift=0.016, snap=0.35); s.dye(lambda x, y, z: 0.250 - z, C.cream, lift=0.006, snap=0.35)
    s.dye(lambda x, y, z: z - 0.655, polo, lift=0.012, snap=0.35); s.dye(lambda x, y, z: 0.033 - np.abs(z - 0.850), C.white, snap=0.35)
    nk = lambda x, y, z: z - 1.040 + np.maximum(-y, 0) * 0.5 - np.abs(x) * 0.2; s.dye(lambda x, y, z: nk(x, y, z) + 0.052 - np.where(y < 0, np.maximum(0.016 - np.abs(x), 0) * 4, 0), C.teal, lift=0.010, snap=0.35); s.dye(nk, skin, snap=0.35); s.put(b)
    for sx in (1, -1):
        for z, col in ((0.232, C.tomato), (0.205, C.tomato)): ring(b, (sx * 0.1065, 0, z), (0, 0, 1), 0.058, 0.0065, col, 9, up=(0, 1, 0), sides=4)
        k = Clay(0.03); k.egg((sx * 0.110, -0.045, 0.060), (0.058, 0.104, 0.050)).egg((sx * 0.108, 0.0, 0.085), (0.052, 0.058, 0.055)).half(lambda x, y, z: 0.02 - z, 0.005); k.skin(0.050, C.cream).put(b); b.prism([(sx * 0.110 + math.copysign(abs(math.cos(t)) ** 0.8, math.cos(t)) * 0.066, math.sin(t) * 0.122 - 0.048) for t in [TAU * i / 12 for i in range(12)]], 0.026, (0, 0, 0.015), C.wood, (90, 0, 0), bevel=0.006)                         # socks in sandals
        for y0 in (-0.092, -0.020): Q = [k.hit((sx * 0.110 + math.sin(a) * 0.3, y0, 0.030 + math.cos(a) * 0.3), (-math.sin(a), 0, -math.cos(a))) for a in [math.radians(-82 + 164 * i / 6) for i in range(7)]]; b.tube([q + n * 0.004 for q, n in Q], 0.0125, C.wood_dark, 4)
    belt(b, c, 0.705, 0.015, C.ink, 16, off=0.014); q, n = c.face(0.02, 0.705); fp = Clay(0.02); fp.egg(tuple(q + V3((0, -0.030, -0.005))), (0.105, 0.048, 0.056)); fp.skin(0.042, C.coral).put(b); stroke(b, fp, [(0.02 + x, 0.722) for x in (-0.07, 0, 0.07)], 0.0055, C.mustard, 0.001, seg=4, steps=2, taper=1); b.box((0.012, 0.010, 0.034), fp.face(0.085, 0.708)[0], C.mustard, bevel=0.003)     # fanny pack
    hz = 1.315; hc = Clay(0.045); hc.egg((0, 0.0, hz + 0.02), (0.184, 0.184, 0.190)).egg((0, -0.030, hz - 0.090), (0.172, 0.165, 0.120)).egg((0, -0.060, hz - 0.165), (0.115, 0.105, 0.060)).egg((0.190, 0.015, hz - 0.005), (0.026, 0.042, 0.056), k=0.015, both=True)
    hd = head(m, (0, 0, 1.11), hc, skin, (hz - 0.088, 0.088, 0.030, -0.05), lip=shade(skin, -0.30), lip_r=0.007, cheeks=[(0.128, hz - 0.035, 0.036, 0.026, mix(skin, C.tomato, 0.45))], hair=[((lambda x, y, z: np.where(np.abs(x) < 0.188, np.minimum(y + 0.045, z - hz + 0.075 - np.clip(y, 0, 1) * 0.2), -0.05), hair), dict(lift=0.012, snap=0.35))])
    q, n = hc.face(0, hz - 0.022); dome(hd, q, (0, -1, 0.12), 0.042, 0.038, 0.052, mix(skin, C.tomato, 0.50), 12, 4, 0.2, 110); dome(hd, q + V3((0, -0.046, 0.022)), (0, -0.8, 0.8), 0.022, 0.010, 0.006, C.white, 8, 2, 0.1)                                                          # zinc on the nose
    bead_eyes(hd, hc, 0.072, hz + 0.030, 0.0270, 0.0330); [stroke(hd, hc, [(sx * x, hz + z) for x, z in ((0.040, 0.088), (0.076, 0.106), (0.112, 0.088))], [0.008, 0.011, 0.005], hair, 0.004, seg=5, steps=2, mat=WOOL) for sx in (1, -1)]
    cz = hz + 0.108; hat = mix(C.sage, C.cactus, 0.35); hd.lathe([(0.196, 0.0), (0.186, 0.085), (0.165, 0.128), (0.110, 0.146), (0, 0.150)], (0, 0.0, cz), hat, (-5, 0, 0), seg=18); hd.lathe([(0.196, 0.016), (0.262, -0.040), (0.272, -0.058), (0.264, -0.062), (0.192, 0.0)], (0, 0.0, cz), [hat, hat, shade(hat, -0.2), shade(hat, -0.25)], (-5, 0, 0), seg=18)
    ring(hd, (0, 0.002, cz + 0.026), (0, 0.087, 1), 0.197, 0.012, C.mustard, 18, up=(0, 1, 0), sides=4); sew_button(hd, (0.085, -0.178, cz + 0.070), (0.42, -1, 0.25), 0.026, 0.010, C.tomato, C.coral, C.ink, up=(0, 0, 1), seg=10)
    resize(m, "head jaw", (0, 0, 1.11), 1.12)
    w1, _, _ = arm(m, "arm_l", [(0.188, 0.010, 0.985), (0.290, -0.040, 0.800), (0.135, -0.300, 0.870)], skin, polo, 0.42, (0.066, 0.054, 0.043), 0.95, (0, 0, 1), C.white, grip=True); w2, _, _ = arm(m, "arm_r", [(-0.188, 0.010, 0.985), (-0.290, -0.040, 0.800), (-0.135, -0.300, 0.870)], skin, polo, 0.42, (0.066, 0.054, 0.043), 0.95, (0, 0, 1), C.white, grip=True)
    ar = m.parts["arm_r"]; o = V3((0, -0.345, 0.895)); ar.box((0.190, 0.070, 0.110), o, C.ink, bevel=0.014); ar.box((0.192, 0.074, 0.030), o + V3((0, 0, 0.034)), C.chrome, bevel=0.008, mat=METAL); ar.box((0.070, 0.060, 0.034), o + V3((0, 0, 0.066)), C.ink, bevel=0.010); ar.cyl(0.046, 0.050, o + V3((0, -0.030, -0.006)), C.iron, (90, 0, 0), seg=14, mat=METAL); ar.cyl(0.037, 0.030, o + V3((0, -0.076, -0.006)), C.chrome, (90, 0, 0), r2=0.041, seg=14, mat=METAL); dome(ar, o + V3((0, -0.106, -0.006)), (0, -1, 0), 0.032, 0.032, 0.012, mix(C.navy, C.teal, 0.4), 12, 3, 0.1); dome(ar, o + V3((-0.010, -0.1175, 0.006)), (0, -1, 0.2), 0.008, 0.008, 0.003, C.white, 6, 1, 0.1, glow=0.4)
    ar.box((0.040, 0.012, 0.022), o + V3((0.062, -0.036, 0.036)), C.bulb, bevel=0.004, mat=NEON, glow=0.3); ar.cyl(0.011, 0.012, o + V3((-0.070, 0, 0.050)), C.tomato, seg=8, bevel=0.003)
    b.tube([(0.095, -0.340, 0.930), (0.135, -0.205, 1.000), (0.120, -0.020, 1.095), (0, 0.095, 1.115), (-0.120, -0.020, 1.095), (-0.135, -0.205, 1.000), (-0.095, -0.340, 0.930)], 0.0085, C.tomato, 4, smooth_steps=2)
    m.looks = [dict(view=(0, 4)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(14, 4), zoom=2.4, at=(0, 0, 1.35), pose={"jaw": dict(rot=(13, 0, 0))})]; m.save(view=(30, 8))


def tourist_b():
    """The one with the hat. And the map, which is of another county."""
    m = Rig("tourist_b", smooth=60, ao=0.55); skin = DEEP; dress, hair = C.mustard, mix(C.ink, C.wood_dark, 0.35)
    b = m.part("body", (0, 0, 0)); c = Clay(0.05); c.egg((0, 0.0, 0.880), (0.150, 0.122, 0.130)).egg((0, 0.005, 0.995), (0.160, 0.102, 0.080)).egg((0.060, -0.068, 0.925), (0.078, 0.068, 0.070), both=True).limb([(0, 0.0, 1.02), (0, -0.01, 1.13)], [0.058, 0.054])
    s = c.skin(0.052, dress); s.dye(lambda x, y, z: z - 0.962 - np.maximum(-y, 0) * 0.12, skin, snap=0.35); s.put(b)
    for sx in (1, -1): P = [c.hit((sx * (0.092 - 0.016 * math.cos(a)), -math.sin(a) * 1.5, 0.960 + math.cos(a) * 1.5), (0, math.sin(a), -math.cos(a))) for a in [math.radians(-88 + 176 * i / 8) for i in range(9)]]; b.tube([q + n * 0.004 for q, n in P], 0.0130, C.tomato, 4)
    belt(b, c, 0.962, 0.0105, C.tomato, 16, tilt=-0.012, off=0.002)
    sk = [(0.140, 0.800), (0.185, 0.700), (0.228, 0.560), (0.262, 0.420), (0.285, 0.300)]; seg = 24; V, F, K = [], [], []
    fl = lambda i, z: 1 + (0.07 if i % 3 == 0 else -0.03) * max(0, (0.80 - z) / 0.5); rows = sk + [(0.282, 0.272), (0.262, 0.266), (0.220, 0.320)]
    for j, (r, z) in enumerate(rows): V += [(math.sin(TAU * i / seg) * r * fl(i, z), 0.010 - math.cos(TAU * i / seg) * r * 0.92 * fl(i, z), z - (0.020 if j in (4, 5, 6) and i % 3 == 0 else 0)) for i in range(seg)]
    for j in range(len(rows) - 1):
        for i in range(seg): a, q = j * seg + i, j * seg + (i + 1) % seg; F.append((q, a, a + seg, q + seg)); K.append([dress, dress, dress, C.tomato, C.tomato, C.tomato, shade(dress, -0.45)][j])
    b.mesh(V, F, K); b.mesh(V[-seg:], [tuple(range(seg))], shade(dress, -0.6)); ring(b, (0, 0.004, 0.805), (0, 0, 1), 0.150, 0.017, C.tomato, 16, up=(0, 1, 0), ry=0.128, sides=4)
    for row, (z, n) in enumerate(((0.735, 9), (0.665, 10), (0.595, 11), (0.525, 12), (0.458, 12))):                                                             # polka dots
        for k in range(n): a = TAU * (k + 0.5 * (row % 2)) / n + 0.15; r = float(np.interp(z, [q[1] for q in sk][::-1], [q[0] for q in sk][::-1])) * 1.030; dome(b, (math.sin(a) * r, 0.010 - math.cos(a) * r * 0.92, z), (math.sin(a), -math.cos(a), 0.30), 0.0170, 0.0170, 0.005, C.cream, 6, 1, 0.1)
    for i in range(13): a = math.radians(-100 + 200 * i / 12); q, n = c.hit((math.sin(a) * 2, -math.cos(a) * 2, 1.030 - 0.035 * math.cos(a)), (-math.sin(a), math.cos(a), 0)); b.ball(0.0155, q + n * 0.008, [C.tomato, C.cream, C.teal][i % 3], 7, 4)                                                         # wooden beads
    for sx in (1, -1): b.tube([(sx * 0.080, 0.010, 0.40), (sx * 0.084, 0.005, 0.20), (sx * 0.084, 0.0, 0.07)], [0.058, 0.050, 0.040], skin, 8, smooth_steps=2); shoe(b, sx * 0.086, -0.015, C.teal, C.cream, (0.050, 0.096, 0.040), 10)
    hz = 1.320; hc = Clay(0.04); hc.egg((0, 0.0, hz + 0.020), (0.176, 0.176, 0.186)).egg((0.062, -0.060, hz - 0.070), (0.098, 0.098, 0.085), both=True).egg((0, -0.080, hz - 0.125), (0.062, 0.062, 0.050)).egg((0.176, 0.022, hz - 0.010), (0.020, 0.034, 0.046), k=0.012, both=True)
    hd = head(m, (0, 0.0, 1.120), hc, skin, (hz - 0.100, 0.070, 0.024, -0.05), lip=mix(C.grape, C.tomato, 0.45), lip_r=0.0105, up_r=0.009, cheeks=[(0.124, hz - 0.055, 0.030, 0.021, mix(skin, C.tomato, 0.35))])
    q, n = hc.face(0, hz - 0.030); dome(hd, q, (0, -1, 0.12), 0.034, 0.028, 0.038, mix(skin, C.mesa, 0.35), 10, 4, 0.2, 110)
    puff = Clay(0.014); rnd = random.Random(9)
    for i in range(40):
        z = 1 - (i + 0.5) / 40 * 1.75; a = i * 2.39996; r = math.sqrt(max(0, 1 - z * z)); d = V3((r * math.cos(a), r * math.sin(a), z))
        if d.y < -0.25 or z > 0.65: continue
        puff.egg((d.x * 0.235, 0.050 + d.y * 0.195, hz + 0.010 + d.z * 0.190), rnd.uniform(0.050, 0.062))
    puff.egg((0, 0.060, hz + 0.02), (0.200, 0.160, 0.165)); puff.skin(0.048, hair, relax=3).put(hd, WOOL)
    for sx in (1, -1):                                                                                                                                      # sunglasses for two eclipses
        o = V3((sx * 0.076, -0.206, hz + 0.022)); n = V3((sx * 0.20, -1, 0.02)).normalized(); dome(hd, o, n, 0.064, 0.060, 0.012, lambda u, v: mix(mix(C.plum, C.ink, 0.6), mix(C.grape, C.coral, 0.25), max(0, min(1, 0.45 - v * 0.6))), 16, 4, 0.2); ring(hd, o, n, 0.064, 0.0115, C.coral, 16, ry=0.060); dome(hd, o + n * 0.0105 + V3((-0.022, 0, 0.022)), n, 0.014, 0.009, 0.002, C.white, 8, 1, 0.1, roll=35, glow=0.4); hd.tube([o + V3((sx * 0.060, 0.012, 0.010)), V3((sx * 0.185, -0.060, hz + 0.030))], 0.008, C.coral, 4)
        stroke(hd, hc, [(sx * x, hz + z) for x, z in ((0.040, 0.100), (0.080, 0.114), (0.118, 0.094))], [0.005, 0.0075, 0.003], hair, 0.003, seg=5, steps=2); hd.ball(0.017, (sx * 0.190, 0.004, hz - 0.075), C.tomato, 7, 4)
    cz = hz + 0.128; tilt = (-9, 5, 0); straw = C.paper; hd.lathe([(0.190, 0.0), (0.184, 0.070), (0.160, 0.118), (0.100, 0.140), (0, 0.146)], (0, 0.015, cz), straw, tilt, seg=18); R = Euler([math.radians(a) for a in tilt]).to_matrix(); bands = [(0.186, 0.012), (0.260, 0.010), (0.330, -0.006), (0.385, -0.034), (0.412, -0.062), (0.404, -0.070), (0.186, -0.006)]; seg = 24; V, F, K = [], [], []
    for j, (r, z) in enumerate(bands): V += [V3((0, 0.015, cz)) + R @ V3((math.cos(TAU * i / seg) * r, math.sin(TAU * i / seg) * r, z + (0.016 * math.sin(TAU * i / seg * 4) * (r - 0.18) / 0.22 if 0 < j < 6 else 0))) for i in range(seg)]
    for j in range(len(bands) - 1):
        for i in range(seg): a, q = j * seg + i, j * seg + (i + 1) % seg; F.append((a, a + seg, q + seg, q)); K.append([straw, C.coral, straw, C.coral, C.coral, shade(straw, -0.25)][j])
    hd.mesh(V, F, K); ring(hd, V3((0, 0.015, cz)) + R @ V3((0, 0, 0.030)), R @ V3((0, 0, 1)), 0.190, 0.018, C.teal, 18, up=(0, 1, 0), sides=4); q = V3((0, 0.015, cz)) + R @ V3((0.135, -0.140, 0.045)); n = R @ V3((0.7, -0.75, 0.25)); flower(hd, q, n, 0.062, C.tomato, C.mustard); flower(hd, q + V3((-0.070, -0.030, -0.012)), n + V3((-0.5, 0, 0)), 0.045, C.cream, C.coral, 1)
    resize(m, "head jaw", (0, 0.0, 1.120), 1.10)
    arm(m, "arm_l", [(0.156, 0.010, 1.000), (0.255, -0.010, 0.820), (0.160, -0.210, 0.880)], skin, dress, 0.0, (0.055, 0.046, 0.037), 0.88, (0, 0, 1), grip=True); arm(m, "arm_r", [(-0.156, 0.010, 1.000), (-0.290, 0.010, 0.900), (-0.345, -0.060, 1.085)], skin, dress, 0.0, (0.055, 0.046, 0.037), 0.88, (1, 0, 0.2))
    al = m.parts["arm_l"]; V, F, K = [], [], []; n = 6; o = V3((0.125, -0.262, 0.905))                                                                                        # folded map
    for lay in (0, 1):
        for i in range(n + 1):
            for z in (-0.085, 0.085): V.append(o + V3((-0.165 + 0.055 * i, -0.020 * (i % 2) + 0.004 * lay, z + 0.012 * math.sin(i * 1.3))))
    for i in range(n): a = i * 2; F.append((a, a + 2, a + 3, a + 1)); K.append([C.cream, C.mint, C.cream, C.sky, C.cream, C.mint][i]); a += 2 * (n + 1); F.append((a, a + 1, a + 3, a + 2)); K.append(C.cream)
    al.mesh(V, F, K); al.tube([o + V3((-0.150 + 0.050 * i, -0.0215 - 0.002, 0.05 * math.sin(i * 2.1))) for i in range(7)], 0.0035, C.tomato, 3)
    m.looks = [dict(view=(0, 4)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(14, 4), zoom=2.2, at=(0, 0, 1.38), pose={"jaw": dict(rot=(13, 0, 0))})]; m.save(view=(30, 8))


def tourist_c():
    """The kid. 1.15 m, plus a souvenir balloon (its own part, hinged in the fist)."""
    m = Rig("tourist_c", smooth=60, ao=0.55); skin = mix(PEACH, TAN, 0.45); tee, hair = C.teal, mix(C.wood_dark, C.mesa, 0.25)
    b = m.part("body", (0, 0, 0)); c = Clay(0.045); c.egg((0, -0.012, 0.490), (0.142, 0.128, 0.130)).egg((0, 0.0, 0.600), (0.125, 0.095, 0.080)).limb([(0.064, 0, 0.40), (0.070, 0, 0.27)], [0.078, 0.076], both=True).limb([(0.070, 0, 0.30), (0.072, 0, 0.08)], [0.042, 0.038], both=True, k=0.02).limb([(0, 0.0, 0.64), (0, -0.005, 0.72)], [0.058, 0.054])
    s = c.skin(0.045, skin); s.dye(lambda x, y, z: np.minimum(z - 0.235, 0.46 - z), C.tomato, lift=0.012, snap=0.35); nk = lambda x, y, z: z - 0.655 + np.maximum(-y, 0) * 0.3; s.dye(lambda x, y, z: np.minimum(z - 0.425, -nk(x, y, z)), tee, lift=0.010, snap=0.35)
    for zz in (0.478, 0.558): s.dye(lambda x, y, z: np.minimum(0.0190 - np.abs(z - zz), 0.64 - z), C.cream, snap=0.30, fine=2)
    s.put(b)
    for sx in (1, -1): ring(b, (sx * 0.072, 0, 0.100), (0, 0, 1), 0.043, 0.013, C.white, 9, up=(0, 1, 0), mat=KNIT, sides=4); shoe(b, sx * 0.076, -0.010, C.mustard, C.white, (0.052, 0.090, 0.046), 12)
    q, n = c.face(0.070, 0.195); b.box((0.044, 0.006, 0.017), q + n * 0.002, C.sand, (0, 24, 0), bevel=0.002); b.box((0.044, 0.006, 0.017), q + n * 0.003, C.sand, (0, -50, 0), bevel=0.002)                                                # plasters on the knee
    hz = 0.895; hc = Clay(0.045); hc.egg((0, 0.0, hz + 0.02), (0.180, 0.176, 0.180)).egg((0.070, -0.060, hz - 0.065), (0.100, 0.100, 0.085), both=True).egg((0.182, 0.015, hz - 0.015), (0.024, 0.040, 0.050), k=0.015, both=True)
    hd = head(m, (0, 0, 0.705), hc, skin, (hz - 0.085, 0.076, 0.034, -0.05), lip=shade(skin, -0.35), lip_r=0.0065, cheeks=[(0.126, hz - 0.050, 0.034, 0.024, mix(skin, C.coral, 0.6))])
    q, n = hc.face(0, hz - 0.030); dome(hd, q, (0, -1, 0.25), 0.027, 0.023, 0.028, mix(skin, C.coral, 0.35), 10, 3, 0.2, 110); stroke(hd, hc, [(-0.012, hz - 0.103), (0.014, hz - 0.103)], 0.011, C.white, 0.0035, seg=4, steps=1, taper=1)                                                                    # one tooth, proudly
    for sx in (1, -1):
        for x, z in ((0.060, -0.036), (0.078, -0.028), (0.072, -0.050)): q, n = hc.face(sx * x, hz + z); dome(hd, q, n, 0.0048, 0.0048, 0.0015, shade(skin, -0.30), 5, 1, 0.1)
        stroke(hd, hc, [(sx * x, hz + z) for x, z in ((0.040, 0.090), (0.074, 0.106), (0.108, 0.092))], [0.006, 0.009, 0.004], hair, 0.003, seg=5, steps=2, mat=WOOL)
    bead_eyes(hd, hc, 0.074, hz + 0.022, 0.0295, 0.0365); mop = Clay(0.02); mop.egg((0, 0.030, hz + 0.045), (0.196, 0.176, 0.170))
    for x, dx, L, W in ((-0.130, -0.5, 0.085, 0.085), (-0.070, -0.15, 0.092, 0.088), (0.000, 0.30, 0.080, 0.084), (0.062, 0.10, 0.098, 0.088), (0.126, 0.5, 0.082, 0.085)): q, n = hc.face(x, hz + 0.150 - abs(x) * 0.15); tuft(hd, q + n * 0.004, n, (dx, 0, -1), L, W, hair, bend=0.12, seg=7, flat=0.55, blunt=0.72)
    for sx in (1, -1): q, n = hc.hit((sx * 2, -0.02, hz + 0.095), (-sx, 0, 0)); tuft(hd, q + n * 0.01, n, (0, 0.2, -1), 0.110, 0.085, hair, bend=0.22, seg=7, flat=0.6)
    mop.half(lambda x, y, z: -(z - hz + 0.095 + np.minimum(y, 0.05) * 0.0 - np.maximum(-y - 0.02, 0) * 1.35), 0.02); mop.skin(0.046, hair).put(hd, WOOL)
    cz = hz + 0.135; cols = [C.tomato, C.mustard, C.teal, C.cream, C.coral, C.mint]; V, F, K = [], [], []; pr = [(0.190, 0.0), (0.180, 0.040), (0.140, 0.080), (0.075, 0.102), (0.0, 0.108)]; seg = 18                              # propeller beanie
    for r, z in pr: V += [(math.cos(TAU * i / seg) * r, 0.020 + math.sin(TAU * i / seg) * r, cz + z) for i in range(seg)]
    for j in range(4):
        for i in range(seg): a, q = j * seg + i, j * seg + (i + 1) % seg; F.append((a, q, q + seg, a + seg) if j < 3 else (a, q, a + seg)); K.append(cols[i // 3])
    hd.mesh(V, F, K); ring(hd, (0, 0.020, cz + 0.002), (0, 0, 1), 0.192, 0.014, C.teal, 18, up=(0, 1, 0), sides=4); hd.cyl(0.008, 0.045, (0, 0.020, cz + 0.100), C.chrome, seg=6, bevel=0, mat=METAL); hd.ball(0.014, (0, 0.020, cz + 0.150), C.tomato, 7, 4)
    for sx in (1, -1): hd.box((0.110, 0.034, 0.007), (sx * 0.056, 0.020, cz + 0.146), C.mustard, (sx * 24, 0, 20), bevel=0.003)
    resize(m, "head jaw", (0, 0, 0.705), 1.14)
    w, d, t = arm(m, "arm_l", [(0.124, 0.005, 0.625), (0.215, 0.000, 0.560), (0.260, -0.075, 0.690)], skin, tee, 0.46, (0.050, 0.042, 0.035), 0.82, (-1, 0, 0), C.cream, grip=True); w2, _, _ = arm(m, "arm_r", [(-0.124, 0.005, 0.625), (-0.205, -0.010, 0.515), (-0.160, -0.160, 0.570)], skin, tee, 0.46, (0.050, 0.042, 0.035), 0.82, (0, 0, 1), C.cream, grip=True)
    ar = m.parts["arm_r"]; o = w2 + V3((0.004, -0.022, -0.030)); ar.cyl(0.006, 0.110, o, C.dune, r2=0.036, seg=9, bevel=0); ar.ball(0.044, o + V3((0, 0, 0.130)), C.pink, 10, 6); ar.ball(0.034, o + V3((0.010, -0.006, 0.180)), C.mint, 9, 5); ar.tube([o + V3((0.030, -0.026, 0.120)), o + V3((0.034, -0.032, 0.085)), o + V3((0.026, -0.028, 0.055))], [0.012, 0.010, 0.006], C.pink, 5)
    bl = m.part("balloon", tuple(w), "arm_l"); top = w + V3((0.060, 0.020, 0.700)); r = 0.205; bl.tube([w + V3((0.004, 0, -0.10)), w, w + V3((0.030, 0.004, 0.22)), w + V3((0.025, 0.012, 0.40)), top + V3((0, 0, -r - 0.030))], 0.0050, C.cream, 3, smooth_steps=2); bl.ball(r, top, C.mustard, 18, 11, scale=(1, 1, 1.08)); bl.cyl(0.026, 0.034, top + V3((0, 0, -r * 1.08 - 0.030)), shade(C.mustard, -0.15), r2=0.010, seg=8, bevel=0)
    for k, (ax, off) in enumerate((((1, 0.2, 0.5), -0.30), ((1, 0.2, 0.5), 0.0), ((1, 0.2, 0.5), 0.30), ((-0.6, 0.3, 1), -0.15), ((-0.6, 0.3, 1), 0.15), ((0.2, 1, -0.4), 0.0))): a = V3(ax).normalized(); x, y = frame(a); q = math.sqrt(1 - off * off); bl.tube([top + V3((p_.x, p_.y, p_.z * 1.08)) * (r * 1.004) for p_ in [a * off + (x * math.cos(TAU * i / 18) + y * math.sin(TAU * i / 18)) * q for i in range(18)]], 0.0085, C.twine_dark if k % 2 else C.twine_light, 3, True, mat=ROPE)
    dome(bl, top + V3((-0.075, -0.150, 0.115)), (-0.36, -0.73, 0.56), 0.040, 0.026, 0.005, C.white, 10, 1, 0.1, roll=-25)
    m.bright = {"balloon": 0.35}
    m.looks = [dict(view=(0, 4)), dict(view=(75, 8)), dict(view=(165, 15)), dict(view=(14, 4), zoom=2.6, at=(0, 0, 0.93), pose={"jaw": dict(rot=(13, 0, 0))})]; m.save(view=(30, 8))


ALL = [cat, cat_hat_1, cat_hat_2, cat_hat_3, cat_hat_4, armadillo, armadillo_ball, moth, pearl, pearl_grown, cocoon, dot, hank, worsted, waitress, tourist_a, tourist_b, tourist_c]
if __name__ == "__main__":
    for fn in ALL:
        if wanted(fn.__name__): fn()
