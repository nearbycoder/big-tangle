"""
Big Tangle model kit. Every model in the game is written with this, so they all look like they come from the same town.

    blender -b --factory-startup --python art/models/<file>.py            builds and exports everything in the file
    blender -b --factory-startup --python art/models/<file>.py -- gnome   only the models whose name contains "gnome"

Rules
  * Units are metres, Z is up, and the FRONT of a model faces -Y (towards the preview camera).
  * No textures. Colour lives in the vertices ("Col", sRGB, alpha = baked ambient occlusion).
  * UV "Map" is metric (1 = one metre along the surface) and drives the procedural wood, knit and rope in the game's shader.
  * UV "Fx" is (glow 0..1, material code). Codes are the constants below.
  * A Model is a tree of Parts. Anything that moves in the game must be its own Part with its pivot where it turns.
"""
import bpy, bmesh, math, os, sys, random
import numpy as np
from mathutils import Vector, Matrix, Euler, noise
from mathutils.bvhtree import BVHTree

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.environ.get("BT_MODELS", os.path.join(ROOT, "game", "Assets", "Art", "Models"))
SHOTS = os.environ.get("BT_SHOTS", os.path.join(ROOT, "build", "art"))
FONTS = os.path.join(ROOT, "art", "fonts")

# Material codes (the game's shader draws each of them differently)
PAINT, METAL, KNIT, WOOL, GLASS, NEON, WOOD, ROPE = range(8)


def rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


class C:
    """The town's palette. Stay inside it; use mix() or shade() for in-betweens."""
    sand = rgb("#EBC183"); dune = rgb("#DF9C5C"); mesa = rgb("#C95F3F"); mesa_dark = rgb("#93432F"); dirt = rgb("#B47A4C")
    teal = rgb("#1F8F8E"); teal_dark = rgb("#14605F"); mint = rgb("#9AD8BC"); sky = rgb("#8FD0E0")
    cream = rgb("#FFF0D2"); paper = rgb("#F6E2B8"); mustard = rgb("#F2B134"); tomato = rgb("#E2482E"); coral = rgb("#F47F5C")
    pink = rgb("#F29BB4"); plum = rgb("#5E2C50"); grape = rgb("#8B4C86"); navy = rgb("#25304F"); ink = rgb("#2B2230")
    wood = rgb("#A66B43"); wood_light = rgb("#CB9360"); wood_dark = rgb("#6C4330")
    twine = rgb("#CFA468"); twine_dark = rgb("#9E7442"); twine_light = rgb("#E8C88E")
    chrome = rgb("#CDD6DA"); steel = rgb("#8C979E"); iron = rgb("#4C4F59"); rust = rgb("#A2522F"); rubber = rgb("#34303A")
    asphalt = rgb("#524B57"); concrete = rgb("#B9AC9C")
    cactus = rgb("#4F9160"); cactus_dark = rgb("#356B49"); sage = rgb("#93A876"); leaf = rgb("#6FA858")
    white = rgb("#FFFDF6"); black = rgb("#1D1822"); bulb = rgb("#FFD98A"); brass = rgb("#D9A441")


def mix(a, b, t):
    return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))


def shade(c, k):
    """k > 0 lightens, k < 0 darkens"""
    return mix(c, (1, 1, 1), k) if k > 0 else mix(c, (0.10, 0.05, 0.12), -k)


def _rot(rot):
    return Euler([math.radians(a) for a in rot], "XYZ").to_matrix().to_4x4()


class Part:
    def __init__(self, model, name, pivot=(0, 0, 0), parent=None):
        self.model, self.name, self.pivot, self.parent = model, name, Vector(pivot), parent
        self.v, self.f, self.fc, self.fx, self.uv = [], [], [], [], []
        self.painters = []

    # ---- the one place where geometry is added -------------------------------------------------
    def mesh(self, verts, faces, color, at=(0, 0, 0), rot=(0, 0, 0), scale=1, mat=PAINT, glow=0.0, uv=None, wobble=0.0):
        """verts: list of points, faces: list of index tuples (counter-clockwise from outside), color: one rgb or one per face"""
        if isinstance(scale, (int, float)): scale = (scale,) * 3
        M = Matrix.Translation(Vector(at)) @ _rot(rot) @ Matrix.Diagonal((*scale, 1))
        base = len(self.v)
        flip = M.determinant() < 0
        pts = []
        for p in verts:
            q = M @ Vector(p)
            if wobble: q = q + noise.noise_vector(q * 2.3) * wobble
            pts.append(q); self.v.append(q)
        many = isinstance(color, list)
        for i, f in enumerate(faces):
            idx = [base + k for k in f]
            fuv = list(uv[i]) if uv else None
            if flip: idx.reverse(); fuv = fuv and fuv[::-1]
            self.f.append(idx)
            self.fc.append(color[i] if many else color)
            self.fx.append((glow, mat))
            if not fuv:
                a, b, c = (pts[f[k]] for k in (0, 1, 2))
                n = (b - a).cross(c - a); ax = max(range(3), key=lambda k: abs(n[k]))
                u, w = ((1, 2), (0, 2), (0, 1))[ax]
                fuv = [(self.v[k][u], self.v[k][w]) for k in idx]
            self.uv.append(fuv)
        return self

    def _bm(self, bm, color, at, rot, scale, mat, glow, uv=None, wobble=0.0):
        bm.normal_update(); bm.verts.index_update()
        v = [x.co.copy() for x in bm.verts]; f = [[x.index for x in fa.verts] for fa in bm.faces]
        bm.free()
        return self.mesh(v, f, color, at, rot, scale, mat, glow, uv, wobble)

    # ---- primitives ------------------------------------------------------------------------------
    def box(self, size, at=(0, 0, 0), color=C.cream, rot=(0, 0, 0), bevel=0.02, seg=1, taper=1.0, mat=PAINT, glow=0.0, wobble=0.0, cuts=0):
        """size = (x, y, z), at = CENTRE of the box. taper shrinks the top. cuts subdivides (for AO on big faces)."""
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            k = taper if v.co.z > 0 else 1
            v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
        b = min(bevel, min(size) * 0.49)
        if b > 0: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, segments=seg, profile=0.6, affect="EDGES", clamp_overlap=True)
        if cuts: bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > max(size) * 0.3], cuts=cuts, use_grid_fill=True)
        return self._bm(bm, color, at, rot, 1, mat, glow, None, wobble)

    def lathe(self, profile, at=(0, 0, 0), color=C.cream, rot=(0, 0, 0), seg=20, mat=PAINT, glow=0.0, scale=1, arc=360, wobble=0.0):
        """profile = [(radius, z), ...] from bottom to top, spun around Z. color may be a list with one entry per ring."""
        n = len(profile); verts, faces, uvs, cols = [], [], [], []
        full = arc >= 360; cnt = seg if full else seg + 1
        for r, z in profile:
            for i in range(cnt):
                a = math.radians(arc) * i / seg
                verts.append((r * math.cos(a), r * math.sin(a), z))
        run = [0.0]
        for i in range(1, n): run.append(run[-1] + math.dist(profile[i], profile[i - 1]))
        for j in range(n - 1):
            r0, r1 = profile[j][0], profile[j + 1][0]
            ring = max(r0, r1) * math.radians(arc)
            for i in range(seg):
                a, b = j * cnt + i, j * cnt + (i + 1) % cnt
                c, d = b + cnt, a + cnt
                u0, u1 = ring * i / seg, ring * (i + 1) / seg
                if r0 < 1e-5 and r1 < 1e-5: continue
                if r0 < 1e-5: faces.append((a, c, d)); uvs.append([(u0, run[j]), (u1, run[j + 1]), (u0, run[j + 1])])
                elif r1 < 1e-5: faces.append((a, b, d)); uvs.append([(u0, run[j]), (u1, run[j]), (u0, run[j + 1])])
                else: faces.append((a, b, c, d)); uvs.append([(u0, run[j]), (u1, run[j]), (u1, run[j + 1]), (u0, run[j + 1])])
                cols.append(color[min(j, len(color) - 1)] if isinstance(color, list) else color)
        return self.mesh(verts, faces, cols, at, rot, scale, mat, glow, uvs, wobble)

    def cyl(self, r, h, at=(0, 0, 0), color=C.cream, rot=(0, 0, 0), r2=None, seg=16, bevel=0.015, mat=PAINT, glow=0.0, wobble=0.0):
        """Solid cylinder or cone along Z, at = centre of the BASE. Rotate with rot to lay it down."""
        r2 = r if r2 is None else r2; b = min(bevel, r * 0.45, h * 0.45)
        prof = [(0, 0), (max(r - b, 1e-6), 0), (r, b), (r2, h - b), (max(r2 - b, 0), h), (0, h)] if b > 0 else [(0, 0), (r, 0), (r2, h), (0, h)]
        return self.lathe(prof, at, color, rot, seg, mat, glow, 1, 360, wobble)

    def ball(self, r, at=(0, 0, 0), color=C.cream, seg=16, rings=None, scale=1, rot=(0, 0, 0), mat=PAINT, glow=0.0, wobble=0.0, cut=0.0):
        """UV sphere. cut 0..1 removes that much of the bottom (domes)."""
        rings = rings or max(5, seg // 2); a0 = -math.pi / 2 + math.pi * cut
        prof = [(r * math.cos(a0 + (math.pi / 2 - a0) * i / rings), r * math.sin(a0 + (math.pi / 2 - a0) * i / rings)) for i in range(rings + 1)]
        prof = [(0 if p[0] < 1e-6 else p[0], p[1]) for p in prof]
        if cut: prof = [(0, prof[0][1])] + prof
        return self.lathe(prof, at, color, rot, seg, mat, glow, scale, 360, wobble)

    def tube(self, pts, r, color=C.twine, seg=8, closed=False, mat=PAINT, glow=0.0, smooth_steps=0):
        """Round tube through points. r may be a list (one per point). smooth_steps > 0 runs a Catmull-Rom curve through the points."""
        P = [Vector(p) for p in pts]; R = list(r) if isinstance(r, (list, tuple)) else [r] * len(P)
        if smooth_steps:
            Q, RR, n = [], [], len(P)
            for i in range(n if closed else n - 1):
                p0, p1, p2, p3 = (P[k % n] if closed else P[min(max(k, 0), n - 1)] for k in (i - 1, i, i + 1, i + 2))
                for s in range(smooth_steps):
                    t = s / smooth_steps
                    Q.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
                    RR.append(R[i] * (1 - t) + R[(i + 1) % n] * t)
            if not closed: Q.append(P[-1]); RR.append(R[-1])
            P, R = Q, RR
        n = len(P); verts, faces, uvs = [], [], []
        T = [((P[(i + 1) % n] - P[i - 1]) if closed else (P[min(i + 1, n - 1)] - P[max(i - 1, 0)])).normalized() for i in range(n)]
        up = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0)); N = (up - T[0] * up.dot(T[0])).normalized(); run = 0; runs = []
        for i in range(n):
            if i: N = (N - T[i] * N.dot(T[i])).normalized(); run += (P[i] - P[i - 1]).length
            runs.append(run); B = T[i].cross(N)
            for k in range(seg):
                a = 2 * math.pi * k / seg; verts.append(P[i] + (N * math.cos(a) + B * math.sin(a)) * R[i])
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            for k in range(seg):
                l = (k + 1) % seg; ru = 2 * math.pi * R[i]
                faces.append((i * seg + k, i * seg + l, j * seg + l, j * seg + k))
                e = runs[j] if j else run + (P[0] - P[-1]).length
                uvs.append([(ru * k / seg, runs[i]), (ru * (k + 1) / seg, runs[i]), (ru * (k + 1) / seg, e), (ru * k / seg, e)])
        if not closed:
            faces.append(tuple(range(seg - 1, -1, -1))); uvs.append([(0, 0)] * seg)
            faces.append(tuple((n - 1) * seg + k for k in range(seg))); uvs.append([(0, 0)] * seg)
        return self.mesh(verts, faces, color, mat=mat, glow=glow, uv=uvs)

    def rope(self, pts, r=0.03, color=C.twine, seg=6, closed=False, smooth_steps=4):
        return self.tube(pts, r, color, seg, closed, ROPE, 0, smooth_steps)

    def prism(self, outline, depth, at=(0, 0, 0), color=C.cream, rot=(0, 0, 0), bevel=0.01, mat=PAINT, glow=0.0, scale=1):
        """2D outline [(x, z), ...] (counter-clockwise seen from the front, -Y) pulled back along +Y by depth. Centred in y."""
        bm = bmesh.new(); vs = [bm.verts.new((x, -depth / 2, z)) for x, z in outline]; face = bm.faces.new(vs)
        r = bmesh.ops.extrude_face_region(bm, geom=[face]); bmesh.ops.translate(bm, verts=[g for g in r["geom"] if isinstance(g, bmesh.types.BMVert)], vec=(0, depth, 0))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bevel: bmesh.ops.bevel(bm, geom=[e for e in bm.edges], offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
        return self._bm(bm, color, at, rot, scale, mat, glow)

    def text(self, s, size, at=(0, 0, 0), color=C.cream, rot=(0, 0, 0), depth=0.04, font="Bungee-Regular.ttf", align="CENTER", spacing=1.0, mat=PAINT, glow=0.0, bend=0.0):
        """Raised lettering facing -Y, size = height of a capital in metres, at = middle of the baseline. bend > 0 arches it (radius in metres)."""
        cu = bpy.data.curves.new("t", "FONT"); cu.body = s; path = os.path.join(FONTS, font)
        cu.font = bpy.data.fonts.load(path, check_existing=True); cu.size = size / 0.72; cu.extrude = depth / 2; cu.align_x = align
        cu.space_character = spacing; cu.resolution_u = 2; ob = bpy.data.objects.new("t", cu); bpy.context.collection.objects.link(ob)
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        bmesh.ops.rotate(bm, verts=bm.verts, matrix=Matrix.Rotation(math.pi / 2, 3, "X"))
        if bend:
            for v in bm.verts:
                a = v.co.x / bend; rr = bend + v.co.z; v.co.x = math.sin(a) * rr; v.co.z = math.cos(a) * rr - bend
        bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
        return self._bm(bm, color, at, rot, 1, mat, glow)

    def bulbs(self, pts, r=0.05, color=C.bulb, glow=1.0):
        """A row of glowing marquee bulbs."""
        for p in pts: self.ball(r, p, color, 8, 5, mat=NEON, glow=glow)
        return self

    def paint(self, fn):
        """fn(point, normal, color) -> color, run for every face corner just before export. For gradients, dirt, stripes."""
        self.painters.append(fn); return self

    def mirror_x(self, start=0):
        """Copies every face from index `start` on to the other side of x = 0. Use n = part.mark() before drawing one side."""
        vs = list(self.v); n = len(self.f); remap = {}
        for i in range(start, n):
            idx = []
            for k in self.f[i]:
                if k not in remap: remap[k] = len(self.v); self.v.append(Vector((-vs[k].x, vs[k].y, vs[k].z)))
                idx.append(remap[k])
            self.f.append(idx[::-1]); self.fc.append(self.fc[i]); self.fx.append(self.fx[i]); self.uv.append(self.uv[i][::-1])
        return self

    def mark(self): return len(self.f)


class Model:
    def __init__(self, name, smooth=38, ao=0.75, ao_dist=None, ground=True):
        """smooth: edges sharper than this many degrees stay crisp. ao: strength. ground: the floor at z=0 darkens the model too."""
        self.name, self.smooth, self.ao, self.ao_dist, self.ground, self.parts = name, smooth, ao, ao_dist, ground, {}

    def part(self, name="body", pivot=(0, 0, 0), parent=None):
        """pivot is in model space, and so are all coordinates you draw with. parent = name of another part."""
        p = Part(self, name, pivot, parent); self.parts[name] = p; return p

    def _objects(self):
        allv, allf = [], []
        for p in self.parts.values():
            o = len(allv); allv += p.v; allf += [[o + k for k in f] for f in p.f]
        tree = BVHTree.FromPolygons(allv, allf, epsilon=0.0)
        size = max((max(v[i] for v in allv) - min(v[i] for v in allv)) for i in range(3)); reach = self.ao_dist or min(max(size * 0.35, 0.15), 2.5)
        rnd = random.Random(7); dirs = []
        for i in range(40):
            z = 1 - (i + 0.5) / 40; a = i * 2.399963; r = math.sqrt(1 - z * z); dirs.append(Vector((r * math.cos(a), r * math.sin(a), z)))
        obs = {}
        for p in self.parts.values():
            me = bpy.data.meshes.new(p.name); me.from_pydata([v - p.pivot for v in p.v], [], p.f)
            col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER"); m1 = me.uv_layers.new(name="Map"); m2 = me.uv_layers.new(name="Fx")
            for poly in me.polygons: poly.use_smooth = True
            me.set_sharp_from_angle(angle=math.radians(self.smooth)); norms = [Vector(n.vector) for n in me.corner_normals]; cache = {}
            for poly in me.polygons:
                i = poly.index; c = p.fc[i]; g, mt = p.fx[i]
                for k, li in enumerate(poly.loop_indices):
                    vi = me.loops[li].vertex_index; n = norms[li]; w = p.v[vi]; key = (vi, round(n.x, 2), round(n.y, 2), round(n.z, 2))
                    if key not in cache:
                        hit = 0.0; q = n.to_track_quat("Z", "Y"); org = w + n * max(size * 0.0015, 0.0015) + (poly.center + p.pivot - w) * 0.02
                        for d in dirs:
                            dd = q @ d; h = tree.ray_cast(org, dd, reach)
                            t = h[3] if h[0] is not None else None
                            if self.ground and dd.z < -1e-3:
                                tg = -org.z / dd.z
                                if 0 <= tg < reach and (t is None or tg < t): t = tg
                            if t is not None: hit += (1 - t / reach) ** 1.0 * d.z
                        cache[key] = max(0.0, 1 - self.ao * hit / sum(d.z for d in dirs) * 1.35)
                    cc = c
                    for fn in p.painters: cc = fn(w, n, cc)
                    ao = 1.0 if mt == NEON else cache[key]
                    col.data[li].color_srgb = (*[min(max(x, 0), 1) for x in cc[:3]], ao)
                    m1.data[li].uv = p.uv[i][k]; m2.data[li].uv = (g, (mt + 0.5) / 8)
            me.update(); ob = bpy.data.objects.new(p.name, me); bpy.context.collection.objects.link(ob); obs[p.name] = ob
        for p in self.parts.values():
            ob = obs[p.name]
            if p.parent: ob.parent = obs[p.parent]; ob.location = p.pivot - self.parts[p.parent].pivot
            else: ob.location = p.pivot
        bpy.context.view_layer.update()
        return obs

    def save(self, view=(28, 18), zoom=1.0):
        """Exports the model and renders a preview to build/art/<name>.png. view = (turn, tilt) of the preview camera in degrees."""
        want = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
        if want and not any(w in self.name for w in want): return
        for ob in list(bpy.data.objects): bpy.data.objects.remove(ob)
        obs = self._objects(); os.makedirs(OUT, exist_ok=True); os.makedirs(SHOTS, exist_ok=True)
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, self.name + ".fbx"), use_selection=True, object_types={"MESH", "EMPTY"}, use_mesh_modifiers=False,
                                 mesh_smooth_type="OFF", use_triangles=True, colors_type="SRGB", axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL",
                                 bake_space_transform=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
        tris = sum(len(f) - 2 for p in self.parts.values() for f in p.f); self._shot(list(obs.values()), view, zoom)
        print(f"[kit] {self.name}: {tris} tris, parts: {', '.join(self.parts)}")

    def _shot(self, obs, view, zoom):
        sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 20; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4; sc.render.threads_mode = "FIXED"; sc.render.threads = 6
        sc.render.resolution_x = sc.render.resolution_y = int(os.environ.get("BT_SIZE", 560)); sc.view_settings.view_transform = "Standard"
        mt = bpy.data.materials.get("preview") or bpy.data.materials.new("preview")
        if not mt.node_tree or "vc" not in mt.node_tree.nodes:
            mt.use_nodes = True; nt = mt.node_tree; bs = nt.nodes["Principled BSDF"]; vc = nt.nodes.new("ShaderNodeVertexColor"); vc.name = "vc"; vc.layer_name = "Col"
            mx = nt.nodes.new("ShaderNodeMixRGB"); mx.blend_type = "MULTIPLY"; mx.inputs[0].default_value = 1; nt.links.new(vc.outputs[0], mx.inputs[1]); nt.links.new(vc.outputs[1], mx.inputs[2])
            uv = nt.nodes.new("ShaderNodeUVMap"); uv.uv_map = "Fx"; sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(uv.outputs[0], sp.inputs[0])
            nt.links.new(mx.outputs[0], bs.inputs["Base Color"]); nt.links.new(vc.outputs[0], bs.inputs["Emission Color"]); ml = nt.nodes.new("ShaderNodeMath"); ml.operation = "MULTIPLY"; ml.inputs[1].default_value = 2.0
            nt.links.new(sp.outputs[0], ml.inputs[0]); nt.links.new(ml.outputs[0], bs.inputs["Emission Strength"]); bs.inputs["Roughness"].default_value = 0.6
        lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
        for ob in obs:
            ob.data.materials.clear(); ob.data.materials.append(mt)
            for v in ob.data.vertices:
                w = ob.matrix_world @ v.co
                for i in range(3): lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
        mid, rad = (lo + hi) / 2, (hi - lo).length / 2
        wd = bpy.data.worlds.get("w") or bpy.data.worlds.new("w"); sc.world = wd; wd.use_nodes = True; wd.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.72, 0.85, 1); wd.node_tree.nodes["Background"].inputs[1].default_value = 0.75
        fl = bpy.data.meshes.new("floor"); s = rad * 30; fl.from_pydata([(-s, -s, min(lo.z, 0)), (s, -s, min(lo.z, 0)), (s, s, min(lo.z, 0)), (-s, s, min(lo.z, 0))], [], [(0, 1, 2, 3)]); fo = bpy.data.objects.new("floor", fl); bpy.context.collection.objects.link(fo)
        fm = bpy.data.materials.get("floor") or bpy.data.materials.new("floor"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.78, 0.55, 0.30, 1); fl.materials.append(fm)
        su = bpy.data.lights.new("sun", "SUN"); su.energy = 3.4; su.angle = 0.06; su.color = (1, 0.93, 0.80); so = bpy.data.objects.new("sun", su); so.rotation_euler = (math.radians(48), math.radians(12), math.radians(-35)); bpy.context.collection.objects.link(so)
        cam = bpy.data.cameras.new("cam"); cam.lens = 60; co = bpy.data.objects.new("cam", cam); bpy.context.collection.objects.link(co); sc.camera = co
        a, t = math.radians(view[0]), math.radians(view[1]); d = Vector((math.sin(a) * math.cos(t), -math.cos(a) * math.cos(t), math.sin(t))); co.location = mid + d * rad * 3.7 / zoom; co.rotation_euler = (mid - co.location).to_track_quat("-Z", "Y").to_euler()
        cam.clip_end = rad * 100; sc.render.filepath = os.path.join(SHOTS, self.name + ".png"); sc.render.image_settings.file_format = "PNG"; bpy.ops.render.render(write_still=True)


def wanted(name):
    """True if the command line asks for this model (or for everything). Lets a file skip expensive models."""
    want = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return not want or any(w in name for w in want)
