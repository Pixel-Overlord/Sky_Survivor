"""Builds every cave mesh for Sky Survivor and exports one FBX per piece.
Run:  blender --background --factory-startup --python build_cave.py
Geometry is written in Unity axes (X right, Y up, Z forward) and converted once in to_blender().
Sizes must match CavePiece settings in Unity: opening radius 26, piece length 160, entrance 200."""
import bpy, math, random, os, traceback
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Assets", "Art", "Meshes", "Cave")
R, L, SEG, FLOOR = 26.0, 160.0, 16, 0.85
log = []

def to_blender(v): return (-v[0], -v[2], v[1])
def smooth(t): t = max(0, min(1, t)); return t * t * (3 - 2 * t)
def bump(t): return math.sin(math.pi * max(0, min(1, t)))

def make(name, verts, faces, facing, mats=("Rock",), fmat=None, shade=(0.62, 1.0)):
    """facing(center, normal) -> True when the face normal already points the right way."""
    good = []; gm = []
    for i, f in enumerate(faces):
        a, b, c = (Vector(verts[k]) for k in f[:3])
        n = (b - a).cross(c - a)
        if n.length < 1e-5: continue
        cen = sum((Vector(verts[k]) for k in f), Vector()) / len(f)
        if not facing(cen, n.normalized()): f = tuple(reversed(f))
        # The axis conversion mirrors space, so flip the winding to keep the normal.
        good.append(tuple(reversed(f))); gm.append(fmat[i] if fmat else 0)
    me = bpy.data.meshes.new(name)
    me.from_pydata([to_blender(v) for v in verts], [], good)
    for m in mats: me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
    rnd = random.Random(name)
    col = me.color_attributes.new("Color", 'BYTE_COLOR', 'CORNER')
    for p in me.polygons:
        p.material_index = gm[p.index]; p.use_smooth = False
        s = rnd.uniform(*shade)
        for li in p.loop_indices: col.data[li].color = (s, s, s, 1)
    me.validate(); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob

def quad(faces, a, b, c, d, rnd):
    faces += [(a, b, c), (a, c, d)] if rnd.random() < .5 else [(a, b, d), (b, c, d)]

def tube(name, off=(0, 0), rx=lambda t: R, ry=lambda t: R, amp=4.0, wedge=False, length=L, open_end=False):
    rnd = random.Random(name); verts = []; faces = []; n = int(length / 10)
    cen = lambda t: (off[0] * smooth(t), off[1] * smooth(t))
    for i in range(n + 1):
        t = i / n; cx, cy = cen(t)
        env = min(1, bump(t) * 1.6) if not open_end else min(1, t * 2.5)
        for k in range(SEG):
            a = 2 * math.pi * k / SEG
            d = amp * env * noise.noise(Vector((math.cos(a) * 1.7, math.sin(a) * 1.7, t * length / 24 + rnd.seed_v)))
            ax, ay = rx(t) + d * 1.6, ry(t) + d * 1.6
            z = t * length + (rnd.uniform(-3, 3) if 0 < i < n else (rnd.uniform(-9, 5) if open_end and i == n else 0))
            y = math.sin(a) * ay
            verts.append((cx + math.cos(a) * ax, cy + (y if y > 0 else y * FLOOR), z))
    for i in range(n):
        for k in range(SEG):
            q = (k + 1) % SEG
            quad(faces, i * SEG + k, i * SEG + q, (i + 1) * SEG + q, (i + 1) * SEG + k, rnd)
    ntube = len(faces)
    if wedge:                                       # rock divider: floor to ceiling, pointed at both ends
        base = len(verts); outline = [(0, 42), (6, 56), (8.5, 78), (6, 102), (0, 118), (-6, 102), (-8.5, 78), (-6, 56)]
        levels = [-40, -14, 0, 14, 40]; flare = [2.2, 1.25, 1, 1.25, 2.2]
        for y, s in zip(levels, flare):
            for x, z in outline: verts.append((x * s + rnd.uniform(-.8, .8), y, 80 + (z - 80) * (1 + (s - 1) * .3)))
        for j in range(4):
            for k in range(8):
                q = (k + 1) % 8
                quad(faces, base + j * 8 + k, base + j * 8 + q, base + (j + 1) * 8 + q, base + (j + 1) * 8 + k, rnd)
    seen = {}
    def facing(c, nrm):
        i = seen.setdefault('i', 0); seen['i'] += 1
        if wedge and abs(c.x) < 24 and 40 < c.z < 120 and i >= ntube: return nrm.dot(Vector((c.x, 0, (c.z - 80) * .2))) > 0
        cx, cy = cen(c.z / length); return nrm.dot(Vector((cx - c.x, cy - c.y, 0))) > 0
    return make(name, verts, faces, facing)

class SeedRandom(random.Random):
    def __init__(self, s): super().__init__(s); self.seed_v = self.uniform(0, 50)
random.Random, _Base = SeedRandom, random.Random

def entrance():
    """Funnel mouth plus the whole mountain face, as one watertight surface."""
    rnd = random.Random("Entrance"); verts = []; faces = []; n = 20
    for i in range(n + 1):                          # z 0 (mouth) .. 200 (tunnel opening)
        t = i / n; e = (1 - t) ** 1.7
        for k in range(SEG):
            a = 2 * math.pi * k / SEG
            d = 9 * bump(t) * noise.noise(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, t * 7)))
            y = math.sin(a) * (R + 36 * e + d)
            verts.append((math.cos(a) * (R + 66 * e + d), y if y > 0 else y * FLOOR, t * 200 + (rnd.uniform(-3, 3) if 0 < i < n else 0)))
    for i in range(n):
        for k in range(SEG):
            q = (k + 1) % SEG; quad(faces, i * SEG + k, i * SEG + q, (i + 1) * SEG + q, (i + 1) * SEG + k, rnd)
    nt = len(faces); S = 48; base = len(verts)
    rings = [108, 135, 175, 230, 300, 390, 500, 640, 810, 1000]
    for j, r in enumerate(rings):
        for k in range(S):
            a = 2 * math.pi * k / S; jr = r * (1 + (rnd.uniform(-.1, .1) if j else 0)); ry = 74 + (jr - 108) * .3
            v = noise.noise(Vector((math.cos(a) * jr / 90, math.sin(a) * jr / 90, 3.3)))
            verts.append((math.cos(a) * jr, math.sin(a) * ry, -6 + (jr - 108) * .16 + v * min(60, jr * .16) + rnd.uniform(-5, 5)))
    for k in range(SEG):                            # stitch 16 mouth points to 48 cliff points
        i0, i1 = k, (k + 1) % SEG; o = [base + (3 * k + m) % S for m in range(4)]
        faces += [(i0, o[0], o[1]), (i0, o[1], i1), (i1, o[1], o[2]), (i1, o[2], o[3])]
    for j in range(len(rings) - 1):
        for k in range(S):
            q = (k + 1) % S; quad(faces, base + j * S + k, base + j * S + q, base + (j + 1) * S + q, base + (j + 1) * S + k, rnd)
    cnt = {'i': 0}
    def facing(c, nrm):
        i = cnt['i']; cnt['i'] += 1
        return nrm.dot(Vector((-c.x, -c.y, 0))) > 0 if i < nt else nrm.z < 0
    return make("Entrance", verts, faces, facing)

def spike(name, h, r, seg=7, rings=5, side=2):
    """Main spike with smaller ones around it. Base at the origin, tip towards +Y."""
    rnd = random.Random(name); verts = []; faces = []; cen = []
    def one(cx, cz, h, r, lean):
        b = len(verts); nf = len(faces)
        for j in range(rings):
            t = j / rings; w = r * (1 - t) ** 1.15 * (1.35 if j == 0 else 1)
            for k in range(seg):
                a = 2 * math.pi * (k + .5 * (j % 2)) / seg; q = w * rnd.uniform(.82, 1.15)
                verts.append((cx + math.cos(a) * q + lean[0] * t, t * h - (2.5 if j == 0 else 0), cz + math.sin(a) * q + lean[1] * t))
        verts.append((cx + lean[0], h, cz + lean[1])); tip = len(verts) - 1
        for j in range(rings - 1):
            for k in range(seg): m = (k + 1) % seg; quad(faces, b + j * seg + k, b + j * seg + m, b + (j + 1) * seg + m, b + (j + 1) * seg + k, rnd)
        for k in range(seg): faces.append((b + (rings - 1) * seg + k, b + (rings - 1) * seg + (k + 1) % seg, tip))
        cen.extend([(cx + lean[0] * .4, cz + lean[1] * .4)] * (len(faces) - nf))
    one(0, 0, h, r, (rnd.uniform(-1, 1), rnd.uniform(-1, 1)))
    for s in range(side):
        a = rnd.uniform(0, 6.28); one(math.cos(a) * r, math.sin(a) * r, h * rnd.uniform(.3, .5), r * .5, (0, 0))
    c = iter(cen)
    def facing(p, n): x, z = next(c); return n.dot(Vector((p.x - x, h * .05, p.z - z))) > 0
    return make(name, verts, faces, facing)

def pillar(name, r):
    rnd = random.Random(name); verts = []; faces = []; H = 60; prof = [1.9, 1.35, 1, .85, .95, 1.3, 1.9]
    for j, w in enumerate(prof):
        for k in range(8):
            a = 2 * math.pi * (k + .5 * (j % 2)) / 8; q = r * w * rnd.uniform(.88, 1.12)
            verts.append((math.cos(a) * q, H * j / 6 - H / 2, math.sin(a) * q))
    for j in range(6):
        for k in range(8): m = (k + 1) % 8; quad(faces, j * 8 + k, j * 8 + m, (j + 1) * 8 + m, (j + 1) * 8 + k, rnd)
    return make(name, verts, faces, lambda c, n: n.dot(Vector((c.x, 0, c.z))) > 0)

def boulder(name, r):
    import bmesh
    rnd = random.Random(name); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r)
    vs = []
    for v in bm.verts:
        p = v.co * (1 + .35 * noise.noise(v.co / r * 1.3 + Vector((r, 0, 0)))); vs.append((p.x * 1.2, p.y * .8 + r * .35, p.z))
    fs = [tuple(v.index for v in f.verts) for f in bm.faces]; bm.free()
    return make(name, vs, fs, lambda c, n: n.dot(c - Vector((0, r * .35, 0))) > 0)

def crystal(name, count, h):
    rnd = random.Random(name); verts = []; faces = []; mat = []; axes = []
    for i in range(count):
        tilt = 0 if i == 0 else rnd.uniform(.3, .75); yaw = i * 6.28 / max(1, count - 1) + rnd.uniform(-.3, .3)
        ax = Vector((math.sin(tilt) * math.cos(yaw), math.cos(tilt), math.sin(tilt) * math.sin(yaw)))
        u = ax.cross(Vector((0, 0, 1))).normalized(); w = ax.cross(u); ln = h * (1 if i == 0 else rnd.uniform(.45, .75)); r = ln * .15
        o = Vector((ax.x, 0, ax.z)) * h * .16; b = len(verts); nf = len(faces)
        for d, s in ((-.1, .8), (.72, 1.05)):
            for k in range(6): a = k * math.pi / 3; verts.append(tuple(o + ax * ln * d + (u * math.cos(a) + w * math.sin(a)) * r * s))
        verts.append(tuple(o + ax * ln)); tip = len(verts) - 1
        for k in range(6):
            m = (k + 1) % 6; faces.extend([(b + k, b + m, b + 6 + m), (b + k, b + 6 + m, b + 6 + k), (b + 6 + k, b + 6 + m, tip)])
        axes += [(o, ax)] * (len(faces) - nf); mat += [1] * (len(faces) - nf)
    b = len(verts); nf = len(faces)                 # rock base
    for y, r in ((-1.5, .46), (h * .16, .24)):
        for k in range(8): a = k * math.pi / 4; q = h * r * rnd.uniform(.85, 1.15); verts.append((math.cos(a) * q, y, math.sin(a) * q))
    verts.append((0, h * .24, 0)); top = len(verts) - 1
    for k in range(8): m = (k + 1) % 8; faces += [(b + k, b + m, b + 8 + m), (b + k, b + 8 + m, b + 8 + k), (b + 8 + k, b + 8 + m, top)]
    axes += [(Vector((0, -2, 0)), None)] * (len(faces) - nf); mat += [0] * (len(faces) - nf); it = iter(axes)
    def facing(c, n):
        o, ax = next(it); d = c - o
        return n.dot(d if ax is None else d - ax * d.dot(ax) * .9) > 0
    return make(name, verts, faces, facing, ("Rock", "Crystal"), mat, (.7, 1.0))

def export(ob):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Cave_" + ob.name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', colors_type='LINEAR', add_leaf_bones=False, bake_anim=False)
    log.append(f"{ob.name}: {len(ob.data.polygons)} tris, size {tuple(round(d, 1) for d in ob.dimensions)}")

def main():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    squeeze = lambda t: R - 11 * bump(t) ** 2
    pieces = [tube("Straight"), tube("BendLeft", (-38, 0)), tube("BendRight", (38, 0)), tube("Climb", (0, 20)), tube("Dive", (0, -20)),
        tube("Squeeze", rx=squeeze, ry=squeeze, amp=2.0), tube("Split", rx=lambda t: R + 24 * bump(t) ** 1.3, amp=3, wedge=True),
        tube("Exit", rx=lambda t: R + 46 * t ** 1.6, ry=lambda t: R + 26 * t ** 1.6, amp=6, open_end=True)]
    props = [spike("Stalactite1", 11, 3), spike("Stalactite2", 17, 4), spike("Stalactite3", 24, 5, side=3),
        spike("Stalagmite1", 9, 3.6), spike("Stalagmite2", 15, 4.6), spike("Stalagmite3", 21, 5.6, side=3),
        pillar("Pillar1", 4), pillar("Pillar2", 5.2), boulder("Boulder1", 4), boulder("Boulder2", 6),
        crystal("Crystal1", 4, 5), crystal("Crystal2", 6, 7.5), crystal("Crystal3", 8, 10)]
    ent = entrance()
    for o in pieces + props + [ent]: export(o)
    # ---- presentation layout, preview render and the .blend file ----
    rock, cry = bpy.data.materials["Rock"], bpy.data.materials["Crystal"]
    rock.diffuse_color = (.13, .17, .24, 1); cry.diffuse_color = (.1, .85, 1, 1)
    for i, o in enumerate(pieces): o.location = (-(i % 4) * 150, (i // 4) * 210, 0)
    for i, o in enumerate(props): o.location = (60 - i * 42, -260, 0)
    ent.location = (-225, 900, 0)
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_backface_culling = True; sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 8000
    def shot(loc, tgt, f, lens=35):
        cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
        sc.render.filepath = os.path.join(HERE, f); bpy.ops.render.render(write_still=True)
    shot((-225, -560, 420), (-225, 60, 0), "preview_pieces.png", 32)
    shot((-195, -640, 60), (-195, -260, 5), "preview_props.png", 24)
    shot((-225, 2000, 60), (-225, 900, 60), "preview_entrance.png", 30)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Cave.blend"))

try: main(); log.append("DONE")
except Exception: log.append(traceback.format_exc())
open(os.path.join(HERE, "build_log.txt"), "w").write("\n".join(log))
