"""
Cut-out pictures for the website: the staff, Hank and what he sells. Needs the exported models.

    blender -b --factory-startup --python art/site.py [-- staff goods hank]      -> build/site-art/*.png, then tools/pictures.sh makes them small
"""
import bpy, math, os, sys
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.join(ROOT, "build", "site-art"); os.makedirs(OUT, exist_ok=True)
MODELS = os.path.join(ROOT, "game/Assets/Art/Models"); want = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["staff", "goods", "hank"]


def lin(h): return tuple((lambda c: c / 12.92 if c < 0.04045 else ((c + 0.055) / 1.055) ** 2.4)(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5)) + (1,)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; b = w.node_tree.nodes["Background"]; b.inputs[0].default_value = lin("#CFE0EA"); b.inputs[1].default_value = 0.62
    sc.render.engine = "CYCLES"; sc.cycles.samples = int(os.environ.get("SAMPLES", 64)); sc.cycles.use_denoising = True; sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"; return sc


def lamp(sc, at, energy, color, size, to):
    d = bpy.data.lights.new("l", "AREA"); d.energy = energy; d.color = lin(color)[:3]; d.size = size; o = bpy.data.objects.new("l", d); o.location = at; o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); sc.collection.objects.link(o)


def paint(tint):
    m = bpy.data.materials.new("toy"); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links; a = n.new("ShaderNodeVertexColor"); a.layer_name = "site"; b = n["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.55; l.new(a.outputs["Color"], b.inputs["Base Color"]); l.new(a.outputs["Color"], b.inputs["Emission Color"]); l.new(a.outputs["Alpha"], b.inputs["Emission Strength"]); return m


def load(name, tint=None, hide=()):
    """Parts by name, with their colours made ready. Grey becomes the tint, the way the game does it."""
    sc = bpy.context.scene; before = set(sc.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, name + ".fbx")); new = [o for o in sc.objects if o not in before]; mat = paint(tint); t = lin(tint)[:3] if tint else None; bpy.context.view_layer.update(); parts = {}
    for o in new:
        parts[o.name.split(".")[0]] = o
        if o.type != "MESH": continue
        if any(h in o.name for h in hide): o.hide_render = True; continue
        src = o.data.color_attributes[0]; n = len(src.data); col = [0.0] * (4 * n); src.data.foreach_get("color", col); out = list(col)
        for i in range(n):
            r, g, b, a = col[4 * i:4 * i + 4]
            if t and abs(r - g) < 0.003 and abs(g - b) < 0.003 and r > 0.05: out[4 * i:4 * i + 3] = [r * t[0], g * t[1], b * t[2]]
            out[4 * i + 3] = 0.0 if a > 0.995 else a * 1.5
        dst = o.data.color_attributes.new("site", "FLOAT_COLOR", src.domain); dst.data.foreach_set("color", out); o.data.materials.clear(); o.data.materials.append(mat)
    return new, parts


def pose(parts, moves, parents):
    """moves: part -> (turn around X in degrees, (x, y, z) in Blender axes). The same numbers as the game's."""
    rest = {k: o.matrix_world.copy() for k, o in parts.items()}; done = {}
    def d(k):
        if k in done: return done[k]
        up = d(parents[k]) if k in parents else Matrix.Identity(4); turn, by = moves.get(k, (0, (0, 0, 0))); p = rest[k].translation; done[k] = up @ Matrix.Translation(p + Vector(by)) @ Matrix.Rotation(math.radians(turn), 4, "X") @ Matrix.Translation(-p); return done[k]
    for k in parts: d(k)
    def deep(k): return 1 + deep(parents[k]) if k in parents else 0
    for k in sorted(parts, key=deep): parts[k].matrix_world = done[k] @ rest[k]; bpy.context.view_layer.update()  # parents first, or the children move twice
    return done


def shoot(sc, objs, name, yaw=-28, pitch=14, res=(720, 720), lens=85, pad=1.06, warm="#FFE9C8"):
    bpy.context.view_layer.update(); pts = [o.matrix_world @ v.co for o in objs if o.type == "MESH" and not o.hide_render for v in o.data.vertices]; lo = Vector(tuple(min(p[i] for p in pts) for i in range(3))); hi = Vector(tuple(max(p[i] for p in pts) for i in range(3))); mid = (lo + hi) / 2; size = max((p - mid).length for p in pts)
    y, p = math.radians(yaw), math.radians(pitch); ray = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))); c = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(c); sc.camera = c; c.data.lens = lens; c.rotation_euler = (-ray).to_track_quat("-Z", "Y").to_euler(); rot = c.rotation_euler.to_matrix(); rx, ry = rot @ Vector((1, 0, 0)), rot @ Vector((0, 1, 0)); far = size * 6; c.data.clip_end = far * 4; c.data.clip_start = size * 0.1
    us, vs = [], []  # centre the silhouette, then get as close as it allows
    for q in pts: z = far - (q - mid).dot(ray); us.append((q - mid).dot(rx) / z); vs.append((q - mid).dot(ry) / z)
    cu, cv = (min(us) + max(us)) / 2, (min(vs) + max(vs)) / 2; aspect = res[0] / res[1]; need = max((max(us) - min(us)) / min(1, aspect), (max(vs) - min(vs)) * max(1, aspect)) * pad if aspect >= 1 else max((max(us) - min(us)) / aspect, max(vs) - min(vs)) * pad
    c.location = mid + ray * far + rx * cu * far + ry * cv * far; c.data.sensor_fit = "AUTO"; c.data.lens = 36 / need
    for at, e, col, s in (((-2.2, -2.6, 2.6), 46, warm, 1.6), ((2.6, 0.9, 1.8), 56, "#FFB08A", 1.2), ((-1.8, 2.2, 0.6), 34, "#A98BFF", 1.5)): k = Vector((at[0] * math.cos(y) - at[1] * math.sin(y), at[0] * math.sin(y) + at[1] * math.cos(y), at[2])); lamp(sc, mid + k * size, e * size * size, col, s * size, mid)
    sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True); print("picture", name)


CAT = dict(head="body", leg_fl="body", leg_fr="body", leg_bl="body", leg_br="body", tail_1="body", tail_2="tail_1", tail_3="tail_2", eyes="head", eyes_shut="head")
SIT = dict(body=(-43, (0, 0, -0.065)), head=(41, (0, 0, 0)), leg_fl=(43, (-0.012, 0.065, -0.114)), leg_fr=(43, (0.012, 0.065, -0.114)), leg_bl=(43, (0.035, -0.114, -0.010)), leg_br=(43, (-0.035, -0.114, -0.010)), tail_1=(20, (0, 0, 0)))
if "staff" in want:
    for name, tint, hat, yaw, sit, shut in (("bobbin", "#F0934E", None, -24, 1, 0), ("purl", "#B9A6D6", 1, 26, 1, 1), ("tuft", "#FFF3DD", None, -60, 0, 0), ("selvedge", "#6E6A7C", 3, 30, 1, 0), ("moxie", "#C98C5E", 2, -20, 1, 0), ("gus", "#8FBFC4", 4, 16, 1, 0)):
        sc = fresh(); objs, parts = load("cat", tint, hide=("eyes_shut",) if not shut else ()); real = {k: v for k, v in parts.items()}; par = {k: v for k, v in CAT.items() if k in real and v in real}
        if shut and "eyes" in parts: parts["eyes"].hide_render = True
        moves = pose(real, SIT if sit else {}, par)
        if hat: new, hp = load(f"cat_hat_{hat}"); head = (moves["head"].inverted() @ parts["head"].matrix_world).translation; [setattr(o, "matrix_world", moves["head"] @ Matrix.Translation(head + Vector((0, -0.089, 0.268))) @ o.matrix_world) for o in new if o.parent is None]; objs += new
        shoot(sc, objs, "staff-" + name, yaw=yaw, pitch=8)
    for name, model, tint, yaw in (("roly", "armadillo", None, -52), ("margaret", "armadillo_ball", None, -18)): sc = fresh(); objs, parts = load(model, tint); shoot(sc, objs, "staff-" + name, yaw=yaw, pitch=12)
if "goods" in want:
    for name, yaw, pitch, hide in (("rake_1", -35, 30, 1), ("basket_2", -30, 28, 1), ("can_1", -40, 25, 1), ("shears_3", -30, 40, 1), ("pin_1", -40, 35, 1), ("rocket_1", -20, 10, 1), ("grinder_1", -50, 28, 1), ("shears_4", -35, 42, 1), ("rake_4", 150, 24, 1), ("rocket_3", -12, 8, 1)):
        sc = fresh(); objs, parts = load(name, hide=("hand_", "fill")); shoot(sc, objs, "goods-" + name, yaw=yaw, pitch=pitch)
if "hank" in want: sc = fresh(); objs, parts = load("hank"); shoot(sc, objs, "hank", yaw=-16, pitch=5, res=(840, 1080))
