"""Builds the Dark Cave extras: glowing mushrooms, floating islands and the wide hall. Matches References/Props_dark.png.
Run:  blender --background --factory-startup --python build_dark.py
Shares its helpers with build_cave.py, so shapes, axes and export settings stay the same."""
import bpy, math, os, traceback
from mathutils import Vector, noise
HERE = os.path.dirname(os.path.abspath(__file__))
# Load only the helpers: everything before build_cave's own "try: main()" line.
src = open(os.path.join(HERE, "build_cave.py")).read().split("\ntry: main()")[0]
exec(compile(src, "build_cave.py", "exec"))

class Parts:
    """Collects several solid shapes; each keeps a centre line so faces can be turned outwards."""
    def __init__(s): s.v, s.f, s.m, s.c = [], [], [], []
    def lathe(s, origin, axis, profile, seg, mat, rnd, rough=0.06, close=True):
        """Rings of (height, radius) around an axis."""
        ax = Vector(axis).normalized(); u = ax.cross(Vector((0, 0, 1)) if abs(ax.z) < .9 else Vector((1, 0, 0))).normalized(); w = ax.cross(u)
        o = Vector(origin); b = len(s.v); nf = len(s.f)
        for h, r in profile:
            for k in range(seg):
                a = 2 * math.pi * k / seg; q = r * rnd.uniform(1 - rough, 1 + rough)
                s.v.append(tuple(o + ax * h + (u * math.cos(a) + w * math.sin(a)) * q))
        for j in range(len(profile) - 1):
            for k in range(seg):
                m = (k + 1) % seg; quad(s.f, b + j * seg + k, b + j * seg + m, b + (j + 1) * seg + m, b + (j + 1) * seg + k, rnd)
        if close:
            for j, d in ((0, -1), (len(profile) - 1, 1)):
                s.v.append(tuple(o + ax * profile[j][0])); t = len(s.v) - 1
                s.f += [(b + j * seg + k, b + j * seg + (k + 1) % seg, t) for k in range(seg)]
        lo, hi = min(p[0] for p in profile), max(p[0] for p in profile)
        s.c += [(o + ax * (lo + hi) / 2, ax)] * (len(s.f) - nf); s.m += [mat] * (len(s.f) - nf)
    def mushroom(s, at, h, lean, rnd):
        ax = Vector((lean[0], 1, lean[1])).normalized(); r = h * .42
        s.lathe(at, ax, [(-h * .12, h * .11), (h * .35, h * .075), (h * .74, h * .085)], 6, 1, rnd)
        top = Vector(at) + ax * h * .66
        s.lathe(top, ax, [(h * .06, r * .35), (0, r), (h * .10, r * .97), (h * .22, r * .70), (h * .31, r * .28)], 9, 1, rnd, .04)
    def build(s, name, shade=(.62, 1)):
        it = iter(s.c)
        def facing(c, n):
            o, ax = next(it); return n.dot(c - o) > 0
        return make(name, s.v, s.f, facing, ("Rock", "Crystal"), s.m, shade)

def cluster(p, at, count, h, rnd, spread):
    for i in range(count):
        a = i * 2.4 + rnd.uniform(-.3, .3); d = 0 if i == 0 else spread * rnd.uniform(.55, 1)
        size = h if i == 0 else h * rnd.uniform(.38, .68)
        p.mushroom((at[0] + math.cos(a) * d, at[1], at[2] + math.sin(a) * d), size, (math.cos(a) * d / spread * .28, math.sin(a) * d / spread * .28), rnd)

def shroom(name, count, h):
    rnd = random.Random(name); p = Parts(); w = h * .62
    p.lathe((0, 0, 0), (0, 1, 0), [(-2.5, w * 1.15), (h * .05, w), (h * .13, w * .72)], 9, 0, rnd, .1)
    cluster(p, (0, h * .1, 0), count, h, rnd, w * .72)
    return p.build(name)

def island(name, w, depth, shrooms):
    """Flat top at y 0, ragged point underneath. Wider than long, so it reads as a ledge from behind the ship."""
    rnd = random.Random(name); p = Parts()
    p.lathe((0, 0, 0), (0, 1, 0), [(-depth, w * .08), (-depth * .68, w * .42), (-depth * .3, w * .86), (-depth * .1, w), (0, w * .93)], 11, 0, rnd, .12)
    p.v = [(x, y, z * .6) for x, y, z in p.v]
    for sx, n, h in shrooms: cluster(p, (sx * w * .55, -.1, 0), n, h, rnd, h * .5)
    return p.build(name)

def main():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    obs = [shroom("Mushroom1", 2, 5), shroom("Mushroom2", 4, 6.5), shroom("Mushroom3", 8, 8),
           island("Island1", 9, 7, [(-1, 3, 4.2), (1, 2, 3.4)]), island("Island2", 12, 9, [(-1, 3, 5), (.9, 4, 4.4)]),
           tube("Hall", rx=lambda t: R + 24 * bump(t) ** .8, ry=lambda t: R + 11 * bump(t) ** .8, amp=5)]
    for o in obs: export(o)
    rock, cry = bpy.data.materials["Rock"], bpy.data.materials["Crystal"]
    rock.diffuse_color = (.06, .065, .075, 1); cry.diffuse_color = (.12, .8, .25, 1)
    for i, o in enumerate(obs[:5]): o.location = (-(i * 17 - 34), 0, 0)
    obs[5].location = (0, 200, 0); obs[5].hide_render = True
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_backface_culling = True; sc.display.shading.show_cavity = True; sc.render.resolution_x, sc.render.resolution_y = 1600, 700
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 2000
    cam.location = (0, 95, 22); cam.rotation_euler = (Vector((0, 0, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 38
    sc.render.filepath = os.path.join(HERE, "renders", "dark_props.png"); bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Dark.blend"))

try: main(); log.append("DONE")
except Exception: log.append(traceback.format_exc())
open(os.path.join(HERE, "dark_log.txt"), "w").write("\n".join(log))
