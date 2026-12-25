"""Renders the opening story pictures from the game's own models.
Run:  blender --background --factory-startup --python build_story.py"""
import bpy, math, os, sys, random, traceback
from mathutils import Vector, noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import build_ship as S
B = S.B; OUT = os.path.join(HERE, "..", "Assets", "Assets", "Story", "Images"); os.makedirs(OUT, exist_ok=True)

def nodes_of(mat): return mat.node_tree.nodes, mat.node_tree.links
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True); S.M.clear(); S.rnd.seed(7); S.materials()
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900; sc.eevee.use_raytracing = True
    sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 90
    for n, c, e in (("Amber", (1, .30, .03), 1.9), ("Hot", (1, .42, .08), 2.2), ("AmberDeep", (1, .2, .02), 1.6)): i = next(x for x in S.M[n].node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs; i["Emission Color"].default_value = (*c, 1); i["Emission Strength"].default_value = e
    next(x for x in S.M["Flame"].node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs["Emission Strength"].default_value = 2.5; next(x for x in S.M["Flame"].node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs["Emission Color"].default_value = (1, .34, .05, 1)
    return sc
def sky(sc, stops, strength=1.0):
    """Vertical gradient behind everything. stops: (height 0..1, colour)."""
    w = bpy.data.worlds.new("Sky"); sc.world = w; w.use_nodes = True; n, l = w.node_tree.nodes, w.node_tree.links; bg = next(x for x in n if x.type == 'BACKGROUND')
    t = n.new('ShaderNodeTexCoord'); s = n.new('ShaderNodeSeparateXYZ'); r = n.new('ShaderNodeValToRGB'); l.new(t.outputs['Window'], s.inputs[0]); l.new(s.outputs['Y'], r.inputs[0]); l.new(r.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = strength
    e = r.color_ramp.elements
    while len(e) > 1: e.remove(e[0])
    e[0].position, e[0].color = stops[0][0], (*stops[0][1], 1)
    for p, c in stops[1:]: e.new(p).color = (*c, 1)
def emit(name, color, strength):
    m = bpy.data.materials.new(name); m.use_nodes = True; i = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs; i["Base Color"].default_value = (0, 0, 0, 1); i["Emission Color"].default_value = (*color, 1); i["Emission Strength"].default_value = strength; return m
def hazy(name, color, haze, distance, attribute=False):
    """Matte surface that fades into the haze colour with distance."""
    m = bpy.data.materials.new(name); m.use_nodes = True; n, l = nodes_of(m); p = next(x for x in n if x.type == 'BSDF_PRINCIPLED'); out = next(x for x in n if x.type == 'OUTPUT_MATERIAL')
    p.inputs["Base Color"].default_value = (*color, 1); p.inputs["Roughness"].default_value = .85
    if attribute:
        a = n.new('ShaderNodeAttribute'); a.attribute_name = "Color"; x = n.new('ShaderNodeVectorMath'); x.operation = 'MULTIPLY'; x.inputs[1].default_value = color; l.new(a.outputs['Color'], x.inputs[0]); l.new(x.outputs[0], p.inputs["Base Color"])
    cam = n.new('ShaderNodeCameraData'); d = n.new('ShaderNodeMath'); d.operation = 'DIVIDE'; d.inputs[1].default_value = distance; l.new(cam.outputs['View Distance'], d.inputs[0])
    c = n.new('ShaderNodeClamp'); l.new(d.outputs[0], c.inputs[0]); e = n.new('ShaderNodeEmission'); e.inputs[0].default_value = (*haze, 1); mx = n.new('ShaderNodeMixShader'); l.new(c.outputs[0], mx.inputs[0]); l.new(p.outputs[0], mx.inputs[1]); l.new(e.outputs[0], mx.inputs[2]); l.new(mx.outputs[0], out.inputs[0]); return m
def light(kind, pos, color, energy, size=1, target=None, spot=None):
    d = bpy.data.lights.new(kind, kind); d.color = color; d.energy = energy
    if kind == 'AREA': d.size = size
    elif kind == 'SUN': d.angle = .02
    else: d.shadow_soft_size = size
    o = bpy.data.objects.new(kind, d); o.location = B(pos); t = B(target or (0, 0, 0)); o.rotation_euler = (t - o.location).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.collection.objects.link(o); return o
def camera(eye, target, lens, roll=0):
    c = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); bpy.context.scene.collection.objects.link(c); bpy.context.scene.camera = c; c.data.lens = lens; c.data.clip_end = 20000; c.data.clip_start = .02
    e, t = B(eye), B(target); c.location = e; q = (t - e).to_track_quat('-Z', 'Y'); c.rotation_euler = q.to_euler(); c.rotation_euler.rotate_axis('Z', math.radians(roll)); return c
def ship(pos=(0, 0, 0), scale=1, bank=0, pitch=0, yaw=0, mode="cruise", crew=True, copilot=False):
    root = bpy.data.objects.new("Ship", None); bpy.context.scene.collection.objects.link(root); before = set(bpy.data.objects)
    S.body(root); S.engines(root); S.canopies(root); S.wing(root, 1, "R"); S.wing(root, -1, "L"); fl = S.flames(root); S.pose(root, fl, mode)
    mine = [o for o in bpy.data.objects if o not in before]
    if copilot:
        p = next(o for o in mine if o.name.startswith("Pilot")); q = p.copy(); q.data = p.data.copy(); q.location = B((0, .02, -.66)); bpy.context.scene.collection.objects.link(q)
        a = S.M["Suit"].copy(); next(x for x in a.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs["Base Color"].default_value = (.85, .33, .05, 1)
        for i, m in enumerate(q.data.materials):
            if m.name.startswith("Suit"): q.data.materials[i] = a
    root.rotation_euler = (math.radians(pitch), math.radians(bank), math.radians(yaw)); root.location = B(pos); root.scale = (scale,) * 3
    for o in mine: o.name = "done_" + o.name       # so a second ship can be built
    return root
def crystal_glass():
    m = emit("CrystalGlow", (.0, .42, .62), .55); i = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs; i["Base Color"].default_value = (.03, .55, .75, 1); i["Roughness"].default_value = .25; return m
def cave(names, rock):
    with bpy.data.libraries.load(os.path.join(HERE, "Cave.blend")) as (src, dst): dst.objects = [n for n in names]
    r = {}
    for o in dst.objects:
        for i, m in enumerate(o.data.materials): o.data.materials[i] = rock if m.name.startswith("Rock") else bpy.data.materials.get("CrystalGlow") or crystal_glass()
        r[o.name.split(".")[0]] = o
    return r
def put(o, pos, scale=1, up=None, yaw=0):
    c = o.copy(); bpy.context.scene.collection.objects.link(c); c.location = B(pos); c.scale = (scale,) * 3
    if up: c.rotation_mode = 'QUATERNION'; c.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(B(up)); 
    return c
def stars(count, seed, ymin=.05, r=9000, size=14):
    rnd = random.Random(seed); m = emit("Star", (.8, .9, 1), 3); v = []; f = []
    for _ in range(count):
        a = rnd.uniform(0, 6.283); y = rnd.uniform(ymin, .95); q = math.sqrt(1 - y * y); p = Vector(B((math.cos(a) * q * r, y * r, math.sin(a) * q * r))); s = size * rnd.choice((.5, .7, 1, 1.5)); n = p.normalized(); u = n.cross(Vector((0, 0, 1))).normalized() * s; w = n.cross(u).normalized() * s; b = len(v)
        v += [p + u, p + w, p - u, p - w]; f.append((b, b + 1, b + 2, b + 3))
    me = bpy.data.meshes.new("Stars"); me.from_pydata(v, [], f); me.materials.append(m); o = bpy.data.objects.new("Stars", me); o.visible_shadow = False; bpy.context.scene.collection.objects.link(o)
def terrain(size, n, height, freq, mat, base=0, seed=0, valley=0):
    v = []; f = []
    for i in range(n + 1):
        for j in range(n + 1):
            x, z = (i / n - .5) * size, (j / n - .5) * size; p = Vector((x * freq + seed, z * freq, seed)); h = abs(noise.noise(p)) * 1.3 + .45 * noise.noise(p * 2.7) + .2 * noise.noise(p * 6)
            if valley: h *= min(1, (abs(x) / valley) ** 1.4 + .12)
            v.append(B((x + random.Random(i * 991 + j).uniform(-.3, .3) * size / n, base + h * height, z)))
    for i in range(n):
        for j in range(n): a = i * (n + 1) + j; f += [(a, a + 1, a + n + 2), (a, a + n + 2, a + n + 1)]
    me = bpy.data.meshes.new("Land"); me.from_pydata(v, [], f); me.materials.append(mat); o = bpy.data.objects.new("Land", me); bpy.context.scene.collection.objects.link(o); return o
def save(name): bpy.context.scene.render.filepath = os.path.join(OUT, name + ".jpg"); bpy.ops.render.render(write_still=True); S.log.append(name)

def together():
    sc = reset(); sky(sc, [(0, (.55, .24, .16)), (.42, (.95, .46, .22)), (.62, (.38, .26, .42)), (1, (.035, .05, .16))], .9); stars(260, 3, .28)
    terrain(900, 90, 60, .012, hazy("Snow", (.34, .40, .58), (.80, .40, .25), 760), -105, 4, 150)
    m = bpy.data.meshes.new("Moon"); import bmesh; bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=900); bm.to_mesh(m); bm.free(); mo = bpy.data.objects.new("Moon", m); m.materials.append(emit("MoonM", (.95, .72, .58), .75)); mo.location = B((-4700, 1700, -6200)); sc.collection.objects.link(mo)
    ship(bank=-14, pitch=-4, copilot=True); light('SUN', (-6, 2.2, -5), (1, .58, .32), 5); light('AREA', (4, 4, 5), (.45, .55, 1), 260, 4); light('AREA', (1.5, 1.6, 3), (1, .85, .75), 45, 2)
    camera((2.35, .62, 4.3), (-.42, .20, -.2), 39, 6); save("Prologue1")

def vanished():
    sc = reset(); sky(sc, [(0, (.02, .04, .08)), (.55, (.035, .075, .16)), (1, (.006, .012, .04))], 1); stars(420, 9, .1)
    rock = hazy("RockN", (.22, .29, .44), (.03, .06, .12), 2300, True); c = cave(["Entrance", "Crystal2", "Crystal3", "Straight"], rock); put(c["Entrance"], (0, 0, 0)); put(c["Straight"], (0, 0, 200))
    terrain(2400, 80, 34, .006, hazy("SnowN", (.30, .38, .55), (.03, .06, .12), 2300), -72, 2)
    rnd = random.Random(5)
    for i in range(12):
        a = math.radians(200 + i * 13 if i < 7 else -20 + (i - 7) * 9); z = rnd.uniform(-6, 60); t = 1 - max(0, z) / 200; e = t ** 1.7; x, y = math.cos(a) * (26 + 66 * e), math.sin(a) * (26 + 36 * e); y = y if y > 0 else y * .85
        put(c["Crystal3" if i % 2 else "Crystal2"], (x * .98, y * .98, z), rnd.uniform(1.6, 2.8), (-math.cos(a), -math.sin(a) + .3, -.5)); light('POINT', (x * .78, y * .78, z - 6), (.05, .75, 1), 42000, 3)
    light('POINT', (0, 0, 130), (.04, .5, 1), 700000, 10); light('SUN', (-5, 7, -6), (.45, .62, 1), 1.1)
    ship((20, 10, -128), 15, -22, 6, -8, "boost"); light('POINT', (24, 18, -175), (1, .45, .12), 90000, 3)
    camera((62, 4, -330), (6, 26, 0), 31, -3); save("Prologue2")

def empty_seat():
    sc = reset(); sky(sc, [(0, (.004, .008, .018)), (.6, (.012, .028, .06)), (1, (.03, .06, .13))], .8); stars(500, 12, -.6, size=9)
    ship(bank=4); light('AREA', (-3.2, 2.6, 2.4), (.35, .55, 1), 120, 2.5); light('AREA', (3, 1.2, -2.6), (.5, .65, 1), 32, 2); light('POINT', (0, .395, -.02), (1, .42, .10), 7, .03); light('POINT', (0, .36, .70), (1, .6, .25), 1.6, .03)
    camera((.98, 1.62, -1.45), (.0, .24, .06), 50, 5); save("Prologue3")

def signal():
    sc = reset(); sky(sc, [(0, (.002, .004, .008)), (1, (.002, .004, .008))], .4); rock = hazy("RockC", (.30, .38, .54), (.05, .022, .008), 620, True); c = cave(["Straight", "Climb", "Squeeze", "Stalactite2", "Stalactite3", "Stalagmite2", "Crystal2", "Crystal3", "Entrance"], rock)
    for i in range(4): put(c["Straight"], (0, 0, -40 + i * 160))
    for z, a, s in ((58, 200, .95), (74, -24, 1.05), (98, 214, 1.2), (70, 12, 1.1), (140, -20, 1.2)):
        r = math.radians(a); x, y = math.cos(r) * 26, math.sin(r) * 26 * (.85 if a > 180 or a < 0 else 1); put(c["Crystal3" if s > 1.3 else "Crystal2"], (x, y, z), s, (-math.cos(r), -math.sin(r), 0)); light('POINT', (x * .72, y * .72, z), (.04, .72, 1), 5200, 1.5)
    for z, x, n, s in ((64, -9, "Stalactite3", 1), (108, 11, "Stalactite2", 1.1), (150, -4, "Stalactite2", 1)): o = put(c[n], (x, 25, z), s, (0, -1, 0))
    put(c["Stalagmite2"], (-12, -20, 118), 1)
    light('POINT', (0, 2, 265), (1, .42, .08), 900000, 5); light('POINT', (0, 2, 178), (1, .42, .08), 120000, 3); light('POINT', (-6, 8, 30), (.4, .75, 1), 3800, 4); light('POINT', (8, 6, 48), (.3, .7, 1), 3200, 4)
    b = S.Mesh(); S.ring_mesh(b, (0, 1, 260), [(2.0, -2.5), (3, -2.5), (3, 2.5), (2.0, 2.5)], "Hot"); b.build("Beacon")
    ship((1.6, -.9, 17), 2.2, 10, -3); light('AREA', (-3, 9, 2), (.5, .66, 1), 1500, 6, (1.6, -.9, 17))
    camera((-1.6, 1.4, .5), (1.2, .4, 40), 27, -4); save("Prologue4")

if __name__ == "__main__":
    want = os.environ.get("PANELS", "1234")
    try:
        for k, f in (("1", together), ("2", vanished), ("3", empty_seat), ("4", signal)):
            if k in want: f()
        S.log.append("DONE")
    except Exception: S.log.append(traceback.format_exc())
    open(os.path.join(HERE, "story_log.txt"), "w").write("\n".join(S.log))
