"""
The app icon: Pearl looks out of the ball. Needs the exported models (blender -b --python art/models/creatures.py first).

    blender -b --factory-startup --python art/icon.py          -> build/icon/front.png (no background), then tools/icons.sh cuts the sizes
"""
import bpy, math, os, random
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.join(ROOT, "build", "icon"); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; random.seed(1911)


def lin(h): return tuple((lambda c: c / 12.92 if c < 0.04045 else ((c + 0.055) / 1.055) ** 2.4)(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5)) + (1,)


def yarn(color, dark, scale=26):
    m = bpy.data.materials.new(color); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links; b = n["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.85
    b.inputs["Sheen Weight"].default_value = 0.4; uv = n.new("ShaderNodeTexCoord"); w = n.new("ShaderNodeTexWave"); w.bands_direction = "DIAGONAL"; w.inputs["Scale"].default_value = scale / 9; w.inputs["Distortion"].default_value = 0.6
    r = n.new("ShaderNodeValToRGB"); r.color_ramp.elements[0].color = lin(dark); r.color_ramp.elements[1].color = lin(color); r.color_ramp.elements[1].position = 0.55; bump = n.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.55; bump.inputs["Distance"].default_value = 0.02
    mp = n.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (17, 0.35, 1); l.new(uv.outputs["UV"], mp.inputs["Vector"]); l.new(mp.outputs["Vector"], w.inputs["Vector"]); l.new(w.outputs["Fac"], r.inputs["Fac"]); l.new(r.outputs["Color"], b.inputs["Base Color"]); l.new(w.outputs["Fac"], bump.inputs["Height"]); l.new(bump.outputs["Normal"], b.inputs["Normal"]); return m


hole = Vector((0.04, -1, 0.10)).normalized(); opening = math.radians(36)


def strand(normal, off, r, mat, thick):
    """A turn around the ball. It leaves the opening alone by bending around it."""
    a = normal.orthogonal().normalized(); b = normal.cross(a); pts = []; sideways = (normal - hole * normal.dot(hole)).normalized(); s0 = 1 if hole.dot(normal) < off else -1
    for i in range(96):
        t = i / 96 * math.tau; p = (a * math.cos(t) + b * math.sin(t) + normal * off).normalized()
        for _ in range(60):  # always the same way round, or it would cross the opening
            q = p - hole * p.dot(hole); want = opening * (1.0 + 0.10 * math.sin(off * 60 + normal.x * 9))
            if p.dot(hole) < 0 or p.angle(hole) >= want: break
            p = (p + sideways * s0 * 0.03).normalized()
        pts.append(p * (r + 0.004 * math.sin(t * 5 + off * 40)))
    c = bpy.data.curves.new("s", "CURVE"); c.dimensions = "3D"; c.bevel_depth = thick; c.bevel_resolution = 3; c.resolution_u = 2; s = c.splines.new("POLY"); s.points.add(len(pts) - 1); s.use_cyclic_u = True
    for k, p in enumerate(pts): s.points[k].co = (*p, 1)
    o = bpy.data.objects.new("s", c); o.data.materials.append(mat); sc.collection.objects.link(o)


twine = [yarn(*c) for c in (("#E3B062", "#8A5526"), ("#EFC27A", "#9C6430"), ("#D69A4E", "#7C4A20"), ("#F5D090", "#A87038"))]
wool = [yarn(c, d, 14) for c, d in (("#E8503A", "#8E2320"), ("#1FA09C", "#0E5557"), ("#F2B134", "#A86A18"), ("#8B4C86", "#4A2350"), ("#F29BB4", "#A85070"))]


def rnd():
    while True:
        v = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1)))
        if v.length > 0.1: return v.normalized()


for k in range(26):  # bright wool, seen at the rim
    n = rnd(); m = wool[k % 5]
    for i in range(6): strand(n, (i - 2.5) * 0.062, 0.90 + k * 0.0012, m, 0.034)
for k in range(44):
    n = rnd(); m = twine[k % 4]
    for i in range(6): strand(n, (i - 2.5) * 0.066, 0.965 + k * 0.0022, m, 0.036)

for n, c in (((0.5, 0.25, 0.83), 0), ((-0.75, 0.1, 0.62), 1), ((0.25, -0.2, 0.9), 2)):  # a few bright ones among the twine
    for i in range(6): strand(Vector(n).normalized(), (-0.62 if c == 2 else 0.60 if c == 0 else 0.66) + (i - 2.5) * 0.052, 1.066, wool[c], 0.036)
pts = [(0.55 + 0.50 * t + 0.10 * math.sin(t * 7), -0.62 - 0.25 * t, -0.70 - 0.42 * t + 0.14 * math.sin(t * 9)) for t in (i / 40 for i in range(41))]  # the loose end
c = bpy.data.curves.new("end", "CURVE"); c.dimensions = "3D"; c.bevel_depth = 0.036; s = c.splines.new("POLY"); s.points.add(40)
for k, p in enumerate(pts): s.points[k].co = (*p, 1)
o = bpy.data.objects.new("end", c); o.data.materials.append(twine[3]); sc.collection.objects.link(o)

# the dark inside, with light in it
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.86, segments=48, ring_count=32); core = bpy.context.object; mi = bpy.data.materials.new("in"); mi.use_nodes = True; p = mi.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = lin("#3A1838"); p.inputs["Emission Color"].default_value = lin("#8A2F5A"); p.inputs["Emission Strength"].default_value = 0.10; core.data.materials.append(mi)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.66, location=hole * 0.84); cut = bpy.context.object; mod = core.modifiers.new("b", "BOOLEAN"); mod.object = cut; mod.operation = "DIFFERENCE"; cut.hide_render = True

# Pearl
before = set(sc.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, "game/Assets/Art/Models/pearl.fbx")); new = [o for o in sc.objects if o not in before]
mp = bpy.data.materials.new("pearl"); mp.use_nodes = True; n, l = mp.node_tree.nodes, mp.node_tree.links; a = n.new("ShaderNodeVertexColor"); g = n.new("ShaderNodeGamma"); g.inputs["Gamma"].default_value = 1; b = n["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.5; l.new(a.outputs["Color"], g.inputs["Color"]); l.new(g.outputs["Color"], b.inputs["Base Color"])
lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
for o in new:
    if o.type != "MESH": continue
    if "eyes_shut" in o.name or "wing" in o.name or "body" in o.name: o.hide_render = True; continue
    o.data.materials.clear(); o.data.materials.append(mp); a.layer_name = o.data.color_attributes[0].name
    for v in o.bound_box: q = o.matrix_world @ Vector(v); lo = Vector(map(min, lo, q)); hi = Vector(map(max, hi, q))
print("pearl", lo, hi, [o.name for o in new]); mid = (lo + hi) / 2; k = 2.55; root = bpy.data.objects.new("root", None); sc.collection.objects.link(root); bpy.context.view_layer.update()
for o in new:
    m = o.matrix_world.copy()
    if "arm" in o.name: side = -1 if m.translation.x < mid.x else 1; m = Matrix.Translation(Vector((side * 0.30, -1.02, -0.43))) @ Matrix.Rotation(math.radians(-50), 4, "X") @ Matrix.Rotation(math.radians(side * -14), 4, "Y") @ Matrix.Scale(k * 1.35, 4) @ Matrix.Translation(-m.translation) @ m
    else: m = Matrix.Translation(Vector((0.015, -0.66, 0.13))) @ Matrix.Rotation(math.radians(5), 4, "Y") @ Matrix.Rotation(math.radians(6), 4, "X") @ Matrix.Scale(k, 4) @ Matrix.Translation(-Vector((mid.x, mid.y, lo.z + 0.17))) @ m
    if o.parent is None: o.matrix_world = m


def lamp(kind, at, energy, color, size=1.0, to=(0, 0, 0)):
    d = bpy.data.lights.new("l", kind); d.energy = energy; d.color = lin(color)[:3]
    if kind == "AREA": d.size = size
    else: d.shadow_soft_size = size
    o = bpy.data.objects.new("l", d); o.location = at; o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); sc.collection.objects.link(o)


lamp("AREA", (-3.2, -3.6, 3.6), 420, "#FFE3B8", 2.2); lamp("AREA", (3.8, 1.2, 2.2), 420, "#FF8A6A", 1.6); lamp("AREA", (-3, 2.5, -1), 160, "#9A6BFF", 2); lamp("POINT", hole * 0.30 + Vector((0, 0, 0.45)), 16, "#FFB050", 0.2); lamp("AREA", (0.3, -4, 0.4), 60, "#FFF2DC", 1.2)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = lin("#6D4A78"); w.node_tree.nodes["Background"].inputs[1].default_value = 0.55
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); cam.data.lens = 96; cam.location = (0.0, -7.6, 0.35); cam.rotation_euler = (Vector((0, 0, 0.0)) - cam.location).to_track_quat("-Z", "Y").to_euler(); sc.collection.objects.link(cam); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = int(os.environ.get("SAMPLES", 96)); sc.cycles.use_denoising = True; sc.render.threads_mode = "FIXED"; sc.render.threads = 8; res = int(os.environ.get("RES", 1024)); sc.render.resolution_x = sc.render.resolution_y = res; sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"; sc.render.filepath = os.path.join(OUT, "front.png"); bpy.ops.render.render(write_still=True)
