"""Builds the co-pilot's distress beacon, using the ship's helpers so both share one look.
Run:  blender --background --factory-startup --python build_beacon.py"""
import bpy, math, os, sys, traceback
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import build_ship as S

def circle(r, y, n=8, a0=0): return [(math.cos(a0 + 2 * math.pi * k / n) * r, y, math.sin(a0 + 2 * math.pi * k / n) * r) for k in range(n)]

def beacon():
    b = S.Mesh(); g = S.Mesh()
    # floating pod: white shell above and below a glowing core
    b.loft([circle(.18, 1.02), circle(.46, .86), circle(.62, .46), circle(.58, .34)], "White"); b.loft([circle(.58, -.34), circle(.62, -.46), circle(.40, -.88), circle(.14, -1.10)], "White")
    b.loft([circle(.60, .36), circle(.60, .30), circle(.44, .28), circle(.44, .36)], "Grey", cap=False); b.loft([circle(.60, -.36), circle(.60, -.30), circle(.44, -.28), circle(.44, -.36)], "Grey", cap=False)
    g.loft([circle(.36, .32), circle(.40, 0), circle(.36, -.32)], "Hot")
    for k in range(4):                          # cage around the core, one strut bent from the crash
        a = math.pi / 4 + k * math.pi / 2; c, s = math.cos(a), math.sin(a); bend = .16 if k == 2 else 0
        b.bar((c * .54, -.36, s * .54), (c * (.56 + bend), 0, s * (.56 + bend)), .045, "Grey"); b.bar((c * (.56 + bend), 0, s * (.56 + bend)), (c * .54, .36, s * .54), .045, "Grey")
        g.box((c * .50, .66, s * .50), (.07, .16, .07), "Amber")
        # fins below
        b.prism([(c * .30, -.62, s * .30), (c * .86, -.98, s * .86), (c * .82, -1.24, s * .82), (c * .22, -.98, s * .22)], (-s * .05, 0, c * .05), "Grey")
    # antenna with a warning light, and a scorched panel
    b.bar((0, 1.0, 0), (.05, 1.75, .02), .030, "Grey"); b.bar((.03, 1.42, .01), (.30, 1.58, .01), .018, "Grey"); b.bar((.02, 1.30, .01), (-.22, 1.40, .01), .018, "Grey"); g.box((.05, 1.80, .02), (.11, .11, .11), "Hot")
    b.prism([(-.30, .84, -.36), (.16, .84, -.42), (.24, .56, -.56), (-.36, .56, -.50)], (0, .02, -.035), "Dark")
    return b.build("Beacon_Body", facets=True, bevel=.012), g.build("Beacon_Glow")

def main():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    S.materials(); parts = beacon(); bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); made = []
    for o in parts:
        m = o.evaluated_get(dg).to_mesh(); m.calc_loop_triangles(); v = []; f = []; c = []
        for t in m.loop_triangles:
            col = tuple(m.materials[t.material_index].diffuse_color)[:3]; n = len(v); v += [m.vertices[i].co.copy() for i in t.vertices]; f.append((n, n + 1, n + 2)); c += [(*col, 1)] * 3
        made.append(S.unity_mesh(o.name + "_Mesh", v, f, c, Vector((0, 0, 0)))); S.log.append(f"{o.name}: {len(f)} tris")
    bpy.ops.object.select_all(action='DESELECT')
    for o in made: o.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(HERE, "..", "Assets", "Assets", "Art", "Meshes", "Ship", "Beacon.fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', colors_type='LINEAR', add_leaf_bones=False, bake_anim=False)
    for o in made: bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Beacon.blend"))
try: main(); S.log.append("DONE")
except Exception: S.log.append(traceback.format_exc())
open(os.path.join(HERE, "beacon_log.txt"), "w").write("\n".join(S.log))
