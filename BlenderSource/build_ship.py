"""Builds the rescue ship to match References/Ship_concept_v2.png and renders its three flight modes.
Run:  blender --background --factory-startup --python build_ship.py
Geometry is written in Unity axes (X right, Y up, Z forward) and converted in B().
Wings, rings and glows are separate objects so the game can fold and light them."""
import bpy, bmesh, math, os, random, traceback
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "renders"); os.makedirs(OUT, exist_ok=True)
JOINT = (0.63, 0.07, -0.22)      # centre of the right wing ring
FOLD_BACK, FOLD_DOWN = 64, 32    # boost: degrees each wing swings back, then tilts down against the body
log = []; rnd = random.Random(7)
def B(v): return Vector((-v[0], -v[2], v[1]))

# ---------------------------------------------------------------- materials
M = {}
def material(name, color, metal=0.0, rough=0.5, glow=0.0, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*color, alpha)
    i = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs
    i["Base Color"].default_value = (0, 0, 0, 1) if glow else (*color, 1); i["Metallic"].default_value = metal
    i["Roughness"].default_value = rough; i["Alpha"].default_value = alpha
    if glow: i["Emission Color"].default_value = (*color, 1); i["Emission Strength"].default_value = glow
    if alpha < 1: m.surface_render_method = 'BLENDED'
    M[name] = m
def materials():
    for n, c in (("White", (.84, .84, .83)), ("WhiteB", (.775, .775, .77)), ("WhiteC", (.89, .89, .88))): material(n, c, 0, .45)
    material("Grey", (.115, .12, .13), .1, .5); material("Dark", (.045, .048, .055), .2, .5); material("Line", (.50, .52, .55), 0, .6)
    material("Glass", (.09, .21, .26), .0, .08, 0, .38); material("Suit", (.62, .63, .64), 0, .6)
    material("Amber", (1.0, .55, .18), 0, .5, 1.05); material("AmberDeep", (.95, .40, .09), 0, .5, 1.0); material("Seat", (.27, .30, .33), 0, .6); material("Hot", (1.0, .78, .46), 0, .5, 1.05); material("Flame", (1.0, .62, .25), 0, .5, 1.1, .5)
    nt = M["Flame"].node_tree; at_ = nt.nodes.new('ShaderNodeAttribute'); at_.attribute_name = "Fade"   # flames fade out along their length
    nt.links.new(at_.outputs["Fac"], next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED').inputs["Alpha"])

# ---------------------------------------------------------------- mesh helpers
class Mesh:
    def __init__(s): s.v = []; s.f = []; s.m = []
    def add(s, v, f, m):
        b = len(s.v); s.v += [tuple(p) for p in v]
        for i, q in enumerate(f): s.f.append(tuple(k + b for k in q)); s.m.append(m[i] if isinstance(m, list) else m)
    def both(s, fn):                       # fn(sx) builds one side; called for right and left
        for sx in (1, -1): fn(sx)
    def loft(s, rings, m, cap=True, close=True):
        n = len(rings[0]); v = [p for r in rings for p in r]; f = []; mm = []
        for j in range(len(rings) - 1):
            for k in range(n if close else n - 1):
                q = (k + 1) % n; f.append((j * n + k, j * n + q, (j + 1) * n + q, (j + 1) * n + k)); mm.append(m(j, k) if callable(m) else m)
        if cap: f += [tuple(range(n)), tuple(range((len(rings) - 1) * n, len(rings) * n))]; mm += [m(-1, 0) if callable(m) else m] * 2
        s.add(v, f, mm)
    def box(s, c, d, m, front=1.0):        # front scales the +z end
        s.loft([[(c[0] + x * d[0] / 2 * q, c[1] + y * d[1] / 2 * q, c[2] + z * d[2] / 2) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for z, q in ((-1, 1), (1, front))], m)
    def prism(s, pts, off, m):             # slab: polygon plus the same polygon moved by off
        s.loft([pts, [tuple(a + b for a, b in zip(p, off)) for p in pts]], m)
    def bar(s, a, b, r, m):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.cross(Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))).normalized(); w = d.cross(u)
        s.loft([[tuple(p + u * x * r + w * y * r) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for p in (a - d * r * .6, b + d * r * .6)], m)
    def build(s, name, origin=(0, 0, 0), parent=None, facets=False, bevel=0):
        o = Vector(origin); me = bpy.data.meshes.new(name); me.from_pydata([B(Vector(p) - o) for p in s.v], [], s.f)
        used = [k for k in M if k in s.m]; used += [k for k in ("WhiteB", "WhiteC") if facets and k not in used]
        for k in used: me.materials.append(M[k])
        for p, k in zip(me.polygons, s.m): p.material_index = used.index(k); p.use_smooth = False
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if facets:                         # split the white panels into triangles with slightly different whites
            big = [f for f in bm.faces if used[f.material_index] == "White" and f.calc_area() > .012]
            for f in bmesh.ops.triangulate(bm, faces=big)["faces"]: f.material_index = used.index(rnd.choice(("White", "White", "WhiteB", "WhiteC")))
        bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); ob.location = B(o)
        if parent: ob.parent = parent
        if bevel: b = ob.modifiers.new("Bevel", 'BEVEL'); b.width = bevel; b.segments = 1; b.limit_method = 'ANGLE'; b.angle_limit = math.radians(40)
        return ob

# ---------------------------------------------------------------- body
# station: z, deck half width, deck y, shoulder x, shoulder y, side x, side top y, side bottom y, belly x, belly y
ST = [(1.86, .030, .020, .062, .000, .070, -.022, -.050, .045, -.070), (1.42, .080, .110, .175, .068, .215, .012, -.075, .130, -.115),
      (.95, .130, .178, .295, .118, .360, .030, -.098, .225, -.152), (.55, .165, .225, .380, .150, .465, .045, -.115, .280, -.175),
      (.20, .190, .250, .440, .165, .545, .050, -.125, .340, -.190), (.10, .195, .255, .435, .165, .540, .050, -.125, .340, -.190),
      (.07, .195, .255, .335, .195, .350, .060, -.120, .300, -.190), (-.46, .205, .255, .340, .195, .355, .060, -.120, .300, -.190),
      (-.52, .205, .253, .400, .180, .460, .055, -.125, .340, -.190), (-.72, .210, .245, .455, .165, .575, .045, -.130, .380, -.190),
      (-1.10, .215, .225, .470, .150, .590, .035, -.130, .390, -.185), (-1.42, .215, .195, .465, .130, .580, .025, -.130, .390, -.175)]
def at(z):
    for a, b in zip(ST, ST[1:]):
        if b[0] <= z <= a[0]: k = (a[0] - z) / (a[0] - b[0]); return [p + (q - p) * k for p, q in zip(a, b)]
    return list(ST[0] if z > ST[0][0] else ST[-1])
def surf(sx, z, u, off=0):
    """Point on the hull. u: 0 deck edge, 1 shoulder, 2 side top edge, 3 side bottom. Negative u goes onto the deck."""
    s = at(z); P = [(s[1], s[2]), (s[3], s[4]), (s[5], s[6]), (s[5], s[7])]
    if u < 0: x, y, nx, ny = s[1] * (1 + u), s[2], 0, 1
    else:
        i = min(int(u), 2); k = u - i; (x0, y0), (x1, y1) = P[i], P[i + 1]; x, y = x0 + (x1 - x0) * k, y0 + (y1 - y0) * k; dx, dy = x1 - x0, y1 - y0; l = math.hypot(dx, dy); nx, ny = -dy / l, dx / l
    return (sx * (x + nx * off), y + ny * off, z)
def patch(ms, sx, pts, m, h=.008, sink=-.006): ms.loft([[surf(sx, z, u, sink) for z, u in pts], [surf(sx, z, u, h) for z, u in pts]], m)
def stripe(ms, sx, path, w, m, h=.007):
    """Raised strip that follows a (z, u) path on the hull."""
    P = [Vector(surf(sx, z, u, 0)) for z, u in path]; N = [(Vector(surf(sx, z, u, 1)) - Vector(surf(sx, z, u, 0))).normalized() for z, u in path]
    for i in range(len(P) - 1):
        d = (P[i + 1] - P[i]).normalized(); r = []
        for p, n, e in ((P[i], N[i], -1), (P[i + 1], N[i + 1], 1)):
            t = d.cross(n).normalized() * w / 2; q = p + d * e * w * .42; r.append([tuple(q - t - n * .006), tuple(q + t - n * .006), tuple(q + t + n * h), tuple(q - t + n * h)])
        ms.loft(r, m)

def body(root):
    h = Mesh(); rings = []
    for z, dx, dy, shx, shy, sdx, sdy, sby, bx, by in ST:
        half = [(dx, dy), (shx, shy), (sdx, sdy), (sdx, sby), (bx, by)]; rings.append([(x, y, z) for x, y in half] + [(-x, y, z) for x, y in reversed(half)])
    def mat(j, k):
        if j < 0: return "White"
        if j in (5, 6, 7) and k in (1, 2, 6, 7): return "Dark" if k in (2, 6) or j != 6 else "Grey"   # notches holding the wing rings
        return "Grey" if k in (3, 4, 5) else "White"
    h.loft(rings, mat); h.build("Hull", parent=root, facets=True, bevel=.006)

    d = Mesh()
    # white fairing that joins the two canopies
    d.loft([[(x * w, y, z) for x, y in ((-1, .24), (1, .24), (.62, .24 + t), (-.62, .24 + t))] for z, w, t in ((.21, .225, .115), (.12, .235, .175), (.03, .215, .178))], "White")
    # tail collar, raised hump over the main engine
    d.loft([[(x, y, z) for x, y in ((q * .225, .205 + e), (q * .480, .135 + e), (q * .600, .030), (q * .600, -.140), (q * .400, -.190)) for q in (1,)] + [(-x, y, z) for x, y in reversed([(.225, .205 + e), (.480, .135 + e), (.600, .030), (.600, -.140), (.400, -.190)])] for z, e in ((-1.41, .012), (-1.50, .008)) for q in (1,)], "Grey")
    d.loft([[(math.cos(a) * r, .015 + math.sin(a) * r * 1.02, z) for a in [math.pi * k / 6 for k in range(7)]] for z, r in ((-1.26, .195), (-1.37, .238), (-1.52, .248))], "Grey")
    def side(sx):
        # cheek panel ahead of the ring, with its thruster slot
        patch(d, sx, [(.66, 1.0), (.40, .30), (.17, .42), (.17, 1.0)], "Grey"); patch(d, sx, [(.66, 1.0), (.17, 1.0), (.17, 2.0), (.46, 2.0)], "Grey"); patch(d, sx, [(.44, 2.05), (.19, 2.05), (.19, 2.9), (.36, 2.9)], "Grey")
        # vents and side thruster block on the rear body
        for z in (-.70, -.76, -.82): patch(d, sx, [(z, 2.15), (z - .035, 2.15), (z - .035, 2.85), (z, 2.85)], "Dark", .006)
        patch(d, sx, [(-.88, 2.25), (-1.28, 2.2), (-1.30, 2.75), (-.92, 2.8)], "Grey", .045)
        patch(d, sx, [(-.62, 2.05), (-.66, 2.95), (-1.33, 2.95), (-1.33, 2.05)], "Line", .003)
        # small deck plates and hatch handles
        patch(d, sx, [(-.12, .10), (-.12, .75), (-.23, .75), (-.23, .10)], "Grey", .016)
        patch(d, sx, [(-.96, .50), (-.96, .62), (-1.22, .62), (-1.22, .50)], "Grey", .012); patch(d, sx, [(-.93, .44), (-.93, .72), (-.99, .72), (-.99, .44)], "Grey", .018); patch(d, sx, [(-1.19, .44), (-1.19, .72), (-1.25, .72), (-1.25, .44)], "Grey", .018)
        # panel lines
        for path in ([(-.84, .12), (-.84, .84), (-1.31, .84), (-1.31, .12), (-.84, .12)], [(1.30, 1), (1.18, .30), (.98, .30), (.90, 1.0)], [(-.66, -.45), (-.60, .0), (-.66, .30), (-1.33, .02)], [(-.58, .02), (-.52, .95)], [(1.05, 2.0), (.80, 1.0), (.66, 1.0)], [(-.70, 1.0), (-1.34, 1.0)]):
            stripe(d, sx, path, .007, "Line", .0025)
    d.both(side); stripe(d, 1, [(1.52, -.2), (1.42, -.75)], .007, "Line", .0025); stripe(d, -1, [(1.52, -.2), (1.42, -.75)], .007, "Line", .0025)
    d.build("Hull_Details", parent=root)

    g = Mesh()
    def strips(sx):
        stripe(g, sx, [(-1.33, .78), (-.70, .78), (-.56, .22), (-.24, .42)], .020, "Amber"); stripe(g, sx, [(.40, .27), (.155, .42), (.155, 1.0), (.155, 1.98)], .020, "Amber")
        patch(g, sx, [(.36, 2.25), (.24, 2.25), (.24, 2.6), (.33, 2.6)], "Amber", .012)
    g.both(strips); g.build("Glow_Trim", parent=root)

# ---------------------------------------------------------------- engines
def engines(root):
    e = Mesh(); g = Mesh(); cy = .015; N = 12; A = [math.pi / 12 + 2 * math.pi * k / N for k in range(N)]
    ring = lambda r, z: [(math.cos(a) * r, cy + math.sin(a) * r, z) for a in A]
    e.loft([ring(.235, -1.46), ring(.240, -1.58), ring(.205, -1.60), ring(.180, -1.86), ring(.150, -1.86)], "Grey", cap=False)
    g.loft([ring(.150, -1.855), ring(.108, -1.62)], lambda j, k: "AmberDeep" if k % 2 else "Amber", cap=False); g.add(ring(.108, -1.62), [tuple(range(N))], "Hot")
    def side(sx):
        P = [(.270, .125), (.430, .125), (.575, .040), (.575, -.110), (.300, -.130)]; c = (sum(p[0] for p in P) / 5, sum(p[1] for p in P) / 5)
        r = lambda q, z: [(sx * (c[0] + (x - c[0]) * q), c[1] + (y - c[1]) * q, z) for x, y in P]
        e.loft([r(1.02, -1.44), r(1.04, -1.56), r(.95, -1.70), r(.74, -1.70)], "Grey", cap=False)
        g.loft([r(.74, -1.695), r(.60, -1.54)], "AmberDeep", cap=False); g.add(r(.60, -1.54), [tuple(range(5))], "Hot")
    e.both(side); e.build("Engines", parent=root, bevel=.005); g.build("Glow_Engines", parent=root)

# ---------------------------------------------------------------- canopies, seats, pilot
def canopies(root):
    gl, fr, c = Mesh(), Mesh(), Mesh()
    def canopy(st, rows):                   # st: z, base half width, base y, top half width, top y
        R = [[(-b, y0, z), (-t, y1, z), (t, y1, z), (b, y0, z)] for z, b, y0, t, y1 in st]
        gl.loft(R, "Glass", cap=False, close=False)
        for q in (1, -1): fr.loft([[(q * (b + .016), y0 - .10, z), (q * (b + .016), y0 + .012, z), (q * (b - .012), y0 + .012, z), (q * (b - .012), y0 - .10, z)] for z, b, y0, t, y1 in st], "Grey")   # solid rim
        for z, b, y0, t, y1 in (st[0], st[-1]): fr.box((0, y0 - .044, z), (2 * b + .03, .112, .028), "Grey")
        for i, r in enumerate(R):
            if i in rows:
                for k in range(3): fr.bar(r[k], r[k + 1], .0095, "Grey")
            if i:
                for k in range(4): fr.bar(R[i - 1][k], r[k], .0095, "Grey")
    canopy([(1.20, .100, .128, .060, .150), (.92, .195, .150, .090, .335), (.56, .230, .190, .115, .425), (.20, .200, .235, .120, .375)], (0, 1, 2, 3))
    canopy([(.03, .180, .245, .120, .420), (-.25, .195, .245, .125, .430), (-.60, .180, .245, .130, .280)], (0, 1, 2))
    fr.build("Canopy_Frames", parent=root); gl.build("Canopy_Glass", parent=root)
    c.loft([[(-w, y, z), (w, y, z), (w, y + .006, z), (-w, y + .006, z)] for z, w, y in ((1.19, .092, .140), (.92, .185, .186), (.56, .220, .230), (.20, .190, .256))], "Dark")
    c.prism([(-.165, .257, .02), (.165, .257, .02), (.165, .257, -.55), (-.165, .257, -.55)], (0, .005, 0), "Dark")
    def seat(z, y, k):
        c.box((0, y + .022, z), (.15 * k, .030, .15), "Seat"); c.box((0, y + .075, z - .075), (.14 * k, .12, .035), "Seat"); c.box((0, y + .112, z - .078), (.075 * k, .028, .032), "Seat")
        for q in (1, -1): c.box((q * .078 * k, y + .045, z - .01), (.022, .030, .12), "Seat")
    seat(.44, .240, 1.15); seat(-.20, .256, 1.35)
    c.box((0, .235, .80), (.13, .06, .05), "Dark"); c.build("Cockpit", parent=root)
    s = Mesh(); s.box((0, .290, .770), (.120, .062, .008), "Amber"); s.build("Glow_Screen", parent=root)
    p = Mesh(); p.box((0, .288, .455), (.105, .085, .07), "Suit", .8)
    for q in (1, -1): p.bar((q * .052, .305, .46), (q * .055, .262, .54), .014, "Suit"); p.bar((q * .055, .262, .54), (q * .030, .270, .62), .012, "Suit")
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=.052); p.add([(v.co.x, .352 + v.co.z, .465 + v.co.y) for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces], "White"); bm.free()
    for i, q in enumerate(p.v): p.v[i] = (q[0] * 1.28, .238 + (q[1] - .238) * 1.18, .455 + (q[2] - .455) * 1.15)
    p.build("Pilot", parent=root)

# ---------------------------------------------------------------- ring joints and wings
def ring_mesh(ms, c, prof, m, n=20, a0=0, a1=2 * math.pi):
    full = abs(a1 - a0 - 2 * math.pi) < 1e-3; R = [[(c[0] + math.cos(a) * r, c[1] + y, c[2] + math.sin(a) * r) for r, y in prof] for a in [a0 + (a1 - a0) * k / n for k in range(n + 1)]]
    ms.loft(R, m, cap=not full)
def wing(root, sx, sd):
    J = (sx * JOINT[0], JOINT[1], JOINT[2])
    arm = Mesh(); arm.box((sx * .40, .055, JOINT[2] - .02), (.14, .10, .24), "Grey"); arm.box((sx * .40, .055, JOINT[2] + .13), (.10, .05, .05), "Dark"); arm.build("Ring_Arm_" + sd, parent=root)
    k = Mesh(); ring_mesh(k, J, [(.150, -.040), (.195, -.050), (.215, -.025), (.215, .025), (.195, .050), (.150, .040)], "Grey")
    for a in (.6, 2.2, 3.8, 5.4): ring_mesh(k, J, [(.150, .038), (.205, .044), (.205, .060), (.150, .055)], "Dark", 3, a, a + .42)
    k.build("Ring_" + sd, J, root)
    g = Mesh(); ring_mesh(g, J, [(.118, -.030), (.152, -.034), (.152, .034), (.118, .030)], "Hot"); ring_mesh(g, J, [(.166, .040), (.182, .044), (.182, .053), (.166, .049)], "Amber"); g.build("Glow_Ring_" + sd, J, root)

    # plan view around the ring centre (x outwards, z forward): root curls around the ring, tip is clipped
    arc = [(math.cos(a) * .232, math.sin(a) * .232) for a in [math.radians(d) for d in (62, 40, 18, -4, -26, -48, -66)]]
    plan = [(.115, .285), (.205, .275), (1.330, -.260), (1.395, -.370), (1.285, -.640), (1.170, -.645), (1.080, -.590), (.215, -.400), (.130, -.330)] + arc[::-1]
    cx, cz = .64, -.20
    def lift(x, z):                            # thickest near the root and mid chord
        return .046 * (1 - .62 * min(1, max(0, x) / 1.36))
    P = lambda x, z, y: (J[0] + sx * x, J[1] + y - .035 * max(0, x - .2), J[2] + z)
    ins = [(x + (cx - x) * .045 if x > .3 else x + .012, z + (cz - z) * (.10 if x > .3 else .06)) for x, z in plan]
    n = len(plan); w = Mesh()
    w.add([P(x, z, 0) for x, z in plan] + [P(x, z, lift(x, z)) for x, z in ins] + [P(x, z, -lift(x, z)) for x, z in ins], [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [(i, (i + 1) % n, 2 * n + (i + 1) % n, 2 * n + i) for i in range(n)], "White")
    # top and bottom skins run from the leading edge to the trailing edge in strips, so facets look natural
    lead = [ins[0], ins[1]] + [tuple(a + (b - a) * t for a, b in zip(ins[1], ins[2])) for t in (.33, .66)] + [ins[2], ins[3]]
    tail = [ins[8], ins[7]] + [tuple(a + (b - a) * t for a, b in zip(ins[7], ins[6])) for t in (.4, .8)] + [ins[5], ins[4]]
    w.loft([[P(x, z, s * lift(x, z)) for x, z in lead] for s in (0,)] * 0 or [[P(*q, lift(*q)) for q in (a, b)] for a, b in zip(lead[1:], tail[1:])], "White", cap=False, close=False)
    w.loft([[P(*q, -lift(*q)) for q in (a, b)] for a, b in zip(lead[1:], tail[1:])], "Grey", cap=False, close=False)
    inner = [ins[1], ins[0]] + [ins[i] for i in range(n - 1, 8, -1)] + [ins[8], ins[7]]
    for s, m in ((1, "White"), (-1, "Grey")): w.add([P(*q, s * lift(*q)) for q in inner], [tuple(range(len(inner)))], m)
    ob = w.build("Wing_" + sd, J, root, facets=True)
    d = Mesh()
    def inlay(q, m="Grey"):
        for s in (1, -1): d.loft([[P(x, z, s * (lift(x, z) - .008)) for x, z in q], [P(x, z, s * (lift(x, z) + .006)) for x, z in q]], m)
    L = lambda t, f: tuple(a + (b - a) * f for a, b in zip([u + (v - u) * t for u, v in zip((.205, .245), (1.31, -.270))], [u + (v - u) * t for u, v in zip((.215, -.375), (1.13, -.600))]))
    inlay([L(.16, .05), L(.93, .05), L(.93, .20), L(.13, .14)]); inlay([L(.13, .70), L(.88, .64), L(.92, .95), L(.09, .96)])
    for a, b in (((.10, .20), (.10, .70)), ((.95, .02), (.95, .98))): d.loft([[P(x, z, lift(x, z) + h) for x, z in (L(a[0], a[1]), L(a[0] + .006, a[1]))] + [P(x, z, lift(x, z) + h) for x, z in (L(b[0] + .006, b[1]), L(b[0], b[1]))] for h in (-.004, .002)], "Line")
    o2 = d.build("Wing_Panels_" + sd, J, ob); o2.location = (0, 0, 0)

# ---------------------------------------------------------------- flames (renders only; the game will use particles)
def flames(root):
    fl = {"cruise": [], "boost": [], "dodge": []}
    def cone(mode, base, d, r, ln):
        d = Vector(d).normalized(); u = Vector((0, 1, 0)); w = d.cross(u); b = Vector(base); A = [k * math.pi / 5 for k in range(10)]
        for q, l, fade in ((1, 1, (.55, .42, .16, 0)), (.55, .62, (1, .85, .4, 0))):
            f = Mesh(); f.loft([[tuple(b + d * ln * l * t + w * math.cos(a) * r * q * s + u * math.sin(a) * r * q * s) for a in A] for t, s in ((0, .9), (.22, 1), (.6, .55), (1, .03))], "Flame", cap=False); ob = f.build("Fx", parent=root); fl[mode].append(ob)
            a = ob.data.attributes.new("Fade", 'FLOAT', 'POINT')
            for i in range(40): a.data[i].value = fade[i // 10]
            for p in ob.data.polygons: p.use_smooth = True
    cone("cruise", (0, .015, -1.87), (0, 0, -1), .115, .42); cone("boost", (0, .015, -1.87), (0, 0, -1), .125, 1.5); cone("dodge", (0, .015, -1.87), (0, 0, -1), .11, .35)
    cone("dodge", (.62, -.03, -1.00), (1, .02, -.12), .060, .75); cone("dodge", (-.62, -.03, -1.00), (-1, -.05, -.45), .060, .75)
    return fl

def fold(ob, sx, t):
    """t = 0 spread, 1 folded. Swing back about the up axis first, then tilt about the ship's forward axis."""
    ob.rotation_mode = 'QUATERNION'
    ob.rotation_quaternion = (Matrix.Rotation(-sx * math.radians(FOLD_DOWN * t), 4, 'Y') @ Matrix.Rotation(-sx * math.radians(FOLD_BACK * t), 4, 'Z')).to_quaternion()

def pose(root, fl, mode):
    for sx, sd in ((1, "R"), (-1, "L")): fold(bpy.data.objects["Wing_" + sd], sx, 1 if mode == "boost" else 0)
    root.rotation_euler = (0, math.radians(24) if mode == "dodge" else 0, 0)
    for k, l in fl.items():
        for o in l: o.hide_render = o.hide_viewport = k != mode

# ---------------------------------------------------------------- Unity export
def export():
    """Merges the parts into a few meshes with their colours baked into the vertices, then writes Ship.fbx."""
    J = {"R": (JOINT[0], JOINT[1], JOINT[2]), "L": (-JOINT[0], JOINT[1], JOINT[2])}; groups = {}
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.startswith(("Fx", "Floor")): continue
        n = o.name
        if n.startswith("Wing_"): k = ("Wing_" + n[-1], J[n[-1]])
        elif n == "Canopy_Glass": k = ("Glass", (0, 0, 0))
        elif n == "Glow_Engines": k = ("Glow_Engines", (0, 0, 0))
        elif n.startswith("Glow"): k = ("Glow_Trim", (0, 0, 0))
        else: k = ("Body", (0, 0, 0))
        groups.setdefault(k, []).append(o)
    dg = bpy.context.evaluated_depsgraph_get(); made = []
    for (name, origin), objs in groups.items():
        v, f, c = [], [], []; org = B(Vector(origin))
        for o in objs:
            e = o.evaluated_get(dg); m = e.to_mesh(); m.calc_loop_triangles(); mw = o.matrix_world
            for t in m.loop_triangles:                       # unshared vertices keep the flat shading
                col = tuple(m.materials[t.material_index].diffuse_color)[:3]; b = len(v)
                v += [mw @ m.vertices[i].co - org for i in t.vertices]; f.append((b, b + 1, b + 2)); c += [col] * 3
            e.to_mesh_clear()
        made.append(unity_mesh("Ship_" + name, v, f, [(*q, 1) for q in c], org))
    A = [k * math.pi / 5 for k in range(10)]; v = []; c = []      # flame: unit length along -Z, unit radius, alpha fades out
    for t, q, a in ((0, .85, .9), (.18, 1, .75), (.55, .6, .3), (1, .04, 0)):
        v += [B((math.cos(x) * q, math.sin(x) * q, -t)) for x in A]; c += [(1, 1, 1, a)] * 10
    f = [(j * 10 + k, j * 10 + (k + 1) % 10, j * 10 + 10 + (k + 1) % 10, j * 10 + 10 + k) for j in range(3) for k in range(10)]
    made.append(unity_mesh("Ship_Flame", v, f, c, Vector((0, 0, 0)), True))
    bpy.ops.object.select_all(action='DESELECT')
    for o in made: o.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(HERE, "..", "Assets", "Assets", "Art", "Meshes", "Ship", "Ship.fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', colors_type='LINEAR', add_leaf_bones=False, bake_anim=False)
    for o in made: log.append(f"export {o.name}: {len(o.data.polygons)} faces"); bpy.data.objects.remove(o)

def unity_mesh(name, v, f, c, org, smooth=False):
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); a = me.color_attributes.new("Color", 'FLOAT_COLOR', 'POINT')
    for i, q in enumerate(c): a.data[i].color = q
    for p in me.polygons: p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); ob.location = org; return ob

def main():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    materials(); root = bpy.data.objects.new("Ship", None); sc = bpy.context.scene; sc.collection.objects.link(root)
    body(root); engines(root); canopies(root); wing(root, 1, "R"); wing(root, -1, "L"); fl = flames(root)
    sc.render.engine = 'BLENDER_EEVEE'; sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("W"); sc.world = world; world.use_nodes = True; bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.70, .74, .80, 1); bg.inputs[1].default_value = .60
    if hasattr(sc.eevee, "use_raytracing"): sc.eevee.use_raytracing = True
    f = Mesh(); f.add([(-40, -1.0, -40), (40, -1.0, -40), (40, -1.0, 40), (-40, -1.0, 40)], [(0, 1, 2, 3)], "White"); floor = f.build("Floor"); material("Floor", (.74, .76, .80), 0, .95); floor.data.materials[0] = M["Floor"]
    for loc, e, sz in (((-3.5, 5, 1.5), 262, 3.5), ((4, 3, -3), 50, 4), ((0, 2.5, -6), 40, 3)):
        l = bpy.data.lights.new("Key", 'AREA'); l.energy = e; l.size = sz; lo = bpy.data.objects.new("Key", l); p = B(loc); lo.location = p; lo.rotation_euler = (-p).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(lo)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    def shot(name, az, el, dist, tgt, lens, w, h):
        a, b = math.radians(az), math.radians(el); eye = Vector(tgt) + Vector((math.sin(a) * math.cos(b), math.sin(b), -math.cos(a) * math.cos(b))) * dist
        e, t = B(eye), B(tgt); cam.location = e; cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
        sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)
    dg = bpy.context.evaluated_depsgraph_get
    def ships(): return [o for o in bpy.data.objects if o.type == 'MESH' and not o.name.startswith(("Fx", "Floor"))]
    pose(root, fl, "cruise"); bpy.context.view_layer.update(); tris = 0
    for o in ships(): m = o.evaluated_get(dg()).to_mesh(); m.calc_loop_triangles(); tris += len(m.loop_triangles)
    shot("main.png", 33, 32, 9, (-.06, 0, -.02), 77, 1200, 1080); shot("front.png", 145, 25, 9, (0, 0, 0), 62, 1200, 1080); shot("cockpit.png", 38, 38, 9, (0, .3, .3), 260, 1200, 900)
    for m in ("cruise", "boost", "dodge"):
        pose(root, fl, m); bpy.context.view_layer.update(); xs = [(o.matrix_world @ v.co).x for o in ships() for v in o.data.vertices]
        log.append(f"{m} width {max(xs) - min(xs):.2f}"); shot(m + ".png", 0, 25, 9, (0, 0, -.35 if m != "boost" else -.5), 70, 720, 360)
    pose(root, fl, "cruise"); log.append(f"tris {tris}"); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Ship.blend")); export()

if __name__ == "__main__":
    try: main(); log.append("DONE")
    except Exception: log.append(traceback.format_exc())
    open(os.path.join(OUT, "log.txt"), "w").write("\n".join(log))
