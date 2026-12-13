"""Builds CookPieces.fbx: realistic hands, a wooden sandok and the ingredient pieces for the cooking close-up.

Run:  python3.11 build_cook_pieces.py OUT.fbx [preview.png]

Every object sits at the origin with identity transform; the game picks the meshes by object name.
Blender axes -> Unity (FBX -Z forward, Y up, baked): Unity = (-x, z, -y).

Hands are built for the RIGHT hand, palm down, fingers along +Y, thumb toward -X, forearm toward -Y,
real size (hand ~19 cm). Hand_Grip is a fist around a handle running along X through the origin.
"""
import sys, math, random
import bpy, bmesh
from mathutils import Vector, Matrix, Quaternion, noise

random.seed(7)
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else sys.argv[1]
PREVIEW = None
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
if len(args) > 1: PREVIEW = args[1]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
built = []


# ---------------------------------------------------------------- helpers
def new_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob


def ellipsoid(bm, center, axes, semi, segs=20, rings=12):
    """axes: 3 orthonormal Vectors (local x,y,z), semi: (a,b,c)."""
    m = Matrix((axes[0] * semi[0], axes[1] * semi[1], axes[2] * semi[2])).transposed()
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    for v in ret["verts"]:
        v.co = m @ v.co + Vector(center)


def basis_from(d, up_hint=Vector((0, 0, 1))):
    d = d.normalized()
    lat = d.cross(up_hint)
    if lat.length < 1e-4: lat = d.cross(Vector((1, 0, 0)))
    lat.normalize()
    n = lat.cross(d).normalized()
    return lat, d, n


def apply_mod(ob, kind, **kw):
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects: o.select_set(False)
    ob.select_set(True)
    m = ob.modifiers.new(kind, kind)
    for k, v in kw.items(): setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier=m.name)


def remesh_smooth(ob, voxel, smooth_iter=6, smooth_f=0.5, tris=None):
    apply_mod(ob, "REMESH", mode="VOXEL", voxel_size=voxel, adaptivity=0.0)
    apply_mod(ob, "SMOOTH", factor=smooth_f, iterations=smooth_iter)
    if tris:
        cur = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        if cur > tris: apply_mod(ob, "DECIMATE", ratio=tris / cur)
    shade(ob, True)


def shade(ob, smooth):
    for p in ob.data.polygons: p.use_smooth = smooth


def displace(bm, amount, scale, seed=0.0, axis_scale=(1, 1, 1)):
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
    for v in bm.verts:
        q = Vector((v.co.x * axis_scale[0], v.co.y * axis_scale[1], v.co.z * axis_scale[2])) * scale + off
        n = v.normal if v.normal.length > 0 else v.co.normalized()
        v.co += n * noise.noise(q) * amount


def finish(ob, smooth=True, subsurf=0):
    if subsurf: apply_mod(ob, "SUBSURF", levels=subsurf, render_levels=subsurf)
    shade(ob, smooth)
    built.append(ob)
    return ob


# ---------------------------------------------------------------- hands
FINGERS = [  # x, knuckle y, lengths (prox, mid, dist), radius
    (-0.0295, 0.097, (0.043, 0.026, 0.022), 0.0098),
    (-0.0098, 0.101, (0.047, 0.029, 0.023), 0.0102),
    (0.0098, 0.098, (0.044, 0.028, 0.022), 0.0095),
    (0.0285, 0.089, (0.035, 0.022, 0.020), 0.0084),
]


def rotx(v, deg):
    return Matrix.Rotation(math.radians(deg), 3, "X") @ v


def rotz(v, deg):
    return Matrix.Rotation(math.radians(deg), 3, "Z") @ v


def chain(points, radii):
    """Segments with directions; returns list of (P, Q, r0, r1)."""
    return [(points[i], points[i + 1], radii[i], radii[i + 1]) for i in range(len(points) - 1)]


def superellipsoid(bm, center, semi, ex=(0.5, 0.5, 0.8), taper=None, segs=32, rings=20):
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    for v in ret["verts"]:
        x, y, z = v.co
        f = lambda a, e: math.copysign(abs(a) ** e, a)
        x, y, z = f(x, ex[0]) * semi[0], f(y, ex[1]) * semi[1], f(z, ex[2]) * semi[2]
        if taper: x *= taper((y / semi[1] + 1) / 2)
        v.co = Vector((x, y, z)) + Vector(center)


def capsule(bm, A, B, r0, r1, flat=0.85, n_hint=Vector((0, 0, 1)), segs=20, rings=10):
    """A tapered capsule from A to B with radii r0 -> r1; the cross-section is squashed along n_hint by flat."""
    A, B = Vector(A), Vector(B)
    d = (B - A); L = d.length; d.normalize()
    n = (n_hint - d * n_hint.dot(d)); n = n.normalized() if n.length > 1e-5 else basis_from(d)[2]
    lat = d.cross(n).normalized()
    rows = []
    # hemisphere at A, the cone, hemisphere at B
    prof = []
    for i in range(rings + 1):
        a = math.pi / 2 * (1 - i / rings)
        prof.append((-math.sin(a) * r0, math.cos(a) * r0))            # (along, radius) at A
    for i in range(1, 6):
        t = i / 6
        prof.append((L * t, r0 + (r1 - r0) * t))
    for i in range(rings + 1):
        a = math.pi / 2 * i / rings
        prof.append((L + math.sin(a) * r1, math.cos(a) * r1))
    for (al, rad) in prof:
        row = []
        for k in range(segs):
            t = k / segs * math.tau
            p = A + d * al + lat * (math.cos(t) * rad) + n * (math.sin(t) * rad * flat)
            row.append(bm.verts.new(p))
        rows.append(row)
    for i in range(len(rows) - 1):
        for k in range(segs):
            bm.faces.new((rows[i][k], rows[i][(k + 1) % segs], rows[i + 1][(k + 1) % segs], rows[i + 1][k]))


def build_hand(name, curls, spreads, thumb_pts, palm_cup=0.0):
    """curls: per finger (mcp, pip, dip) degrees toward the palm; spreads: per finger degrees about Z."""
    bm = bmesh.new()
    nails = bmesh.new()
    Z = Vector((0, 0, 1)); X = Vector((1, 0, 0)); Y = Vector((0, 1, 0))
    # palm: a rounded slab, wider at the knuckles than at the wrist, a little thicker on the thumb side
    superellipsoid(bm, (0.001, 0.052, -0.001), (0.043, 0.05, 0.0145), (0.42, 0.55, 0.75), taper=lambda u: 0.8 + 0.2 * u)
    # heel pads and the thenar (thumb ball) on the palm side
    th = Vector((-0.55, 0.83, 0)).normalized()
    capsule(bm, (-0.02, 0.012, -0.007 - palm_cup), (-0.033, 0.05, -0.006 - palm_cup), 0.016, 0.012, 0.75)
    capsule(bm, (0.024, 0.02, -0.006 - palm_cup * 0.5), (0.03, 0.07, -0.005), 0.012, 0.010, 0.75)
    # knuckle bumps on the back of the hand
    for (fx, fy, lens, r) in FINGERS:
        ellipsoid(bm, (fx * 1.0, fy - 0.004, 0.0045), (X, Y, Z), (r * 1.05, r * 1.0, r * 0.9), 14, 10)
    # wrist and forearm: one long smooth taper, flatter at the wrist, rounder toward the elbow
    capsule(bm, (0, 0.012, -0.002), (0, -0.1, -0.003), 0.026, 0.031, 0.68)
    capsule(bm, (0, -0.05, -0.003), (0, -0.36, -0.004), 0.0285, 0.041, 0.76)
    ellipsoid(bm, (0.022, -0.012, 0.004), (X, Y, Z), (0.0065, 0.008, 0.006), 12, 8)  # wrist bone bump

    for (fx, fy, lens, r), (mcp, pip, dip), sp in zip(FINGERS, curls, spreads):
        P = Vector((fx, fy, 0.001))
        pts = [P]; dirs = []; ns = []
        ang = 0.0
        for L, c in zip(lens, (mcp, pip, dip)):
            ang -= c
            d = rotz(rotx(Vector((0, 1, 0)), ang), -sp)
            n = rotz(rotx(Vector((0, 0, 1)), ang), -sp)
            dirs.append(d); ns.append(n)
            P = P + d * L
            pts.append(P)
        rs = [r, r * 0.92, r * 0.84, r * 0.76]
        for i in range(3):
            A, B = pts[i], pts[i + 1]
            # each bone ends just short of the next joint, so the joints read as slight creases
            tip_extra = -rs[i + 1] * 0.55 if i == 2 else 0.0
            capsule(bm, A, B + dirs[i] * tip_extra, rs[i], rs[i + 1], 0.86, ns[i], 18, 8)
            if i > 0:
                ellipsoid(bm, A + ns[i] * rs[i] * 0.1, basis_from(dirs[i], ns[i]), (rs[i] * 1.07, rs[i] * 0.9, rs[i] * 0.98), 14, 8)
        dd, n = dirs[2], ns[2]
        lat = dd.cross(n).normalized()
        B = pts[3]
        rr = rs[3]
        ellipsoid(nails, B - dd * (rr * 0.25 + 0.0075) + n * rr * 0.8, (lat, dd, n), (rr * 0.78, 0.0078, 0.0018), 14, 8)
    # thumb: explicit joint points
    tr = [0.0155, 0.0128, 0.0112, 0.0096]
    up = Vector((-0.55, 0, 0.83))
    for i in range(3):
        A, B = Vector(thumb_pts[i]), Vector(thumb_pts[i + 1])
        d = (B - A).normalized()
        n = (up - d * up.dot(d)).normalized()
        end = B - d * tr[3] * 0.5 if i == 2 else B
        capsule(bm, A, end, tr[i], tr[i + 1], 0.88, n, 18, 8)
        if i == 2:
            lat = d.cross(n).normalized()
            ellipsoid(nails, B - d * (tr[3] * 0.2 + 0.0085) + n * tr[3] * 0.82, (lat, d, n), (tr[3] * 0.8, 0.0085, 0.002), 14, 8)
    skin = new_obj(name, bm)
    remesh_smooth(skin, 0.0009, smooth_iter=12, smooth_f=0.6, tris=8000)
    nob = new_obj(name + "_Nails", nails)
    shade(nob, True)
    built.extend([skin, nob])
    # the sleeve (shirt colour in the game): a loose tube with a rolled cuff, from mid-forearm back
    sb = bmesh.new()
    segs = 28
    rings = [(-0.20, 0.050, 0.044), (-0.215, 0.056, 0.049), (-0.235, 0.055, 0.048), (-0.30, 0.054, 0.047),
             (-0.40, 0.057, 0.05), (-0.52, 0.06, 0.052)]
    vs = []
    for (y, a, c) in rings:
        ring = []
        for k in range(segs):
            t = k / segs * math.tau
            wob = 1 + 0.035 * math.sin(t * 3 + y * 40) + 0.02 * math.sin(t * 7 + y * 90)
            ring.append(sb.verts.new((math.cos(t) * a * wob, y, math.sin(t) * c * wob - 0.002)))
        vs.append(ring)
    for i in range(len(vs) - 1):
        for k in range(segs):
            sb.faces.new((vs[i][k], vs[i][(k + 1) % segs], vs[i + 1][(k + 1) % segs], vs[i + 1][k]))
    sb.faces.new(list(reversed(vs[-1])))
    bmesh.ops.recalc_face_normals(sb, faces=sb.faces)
    sl = new_obj(name + "_Sleeve", sb)
    apply_mod(sl, "SOLIDIFY", thickness=0.004)
    finish(sl, True, 1)
    return skin


# relaxed: a soft natural hand resting palm down
build_hand("Hand_Relaxed",
           curls=[(10, 16, 8), (12, 18, 9), (14, 20, 10), (16, 22, 12)],
           spreads=[-7, -1, 5, 12],
           thumb_pts=[(-0.031, 0.020, -0.006), (-0.051, 0.048, -0.012), (-0.062, 0.077, -0.016), (-0.067, 0.101, -0.018)])
# pinch: fingertips gathered with the thumb, holding something small
build_hand("Hand_Pinch",
           curls=[(38, 42, 18), (36, 44, 20), (40, 48, 22), (44, 50, 24)],
           spreads=[4, 1, -3, -8],
           thumb_pts=[(-0.031, 0.022, -0.006), (-0.045, 0.058, -0.028), (-0.036, 0.092, -0.052), (-0.024, 0.114, -0.064)],
           palm_cup=0.002)
# grip: a fist round a handle (handle along X)
grip = build_hand("Hand_Grip",
                  curls=[(72, 92, 40), (74, 94, 42), (76, 96, 44), (78, 98, 46)],
                  spreads=[2, 0, -2, -5],
                  thumb_pts=[(-0.031, 0.022, -0.006), (-0.045, 0.055, -0.030), (-0.036, 0.083, -0.050), (-0.012, 0.092, -0.058)],
                  palm_cup=0.003)
# put the handle line through the origin: it runs along X at (y=0.097, z=-0.024)
GRIP_AXIS = Vector((0, 0.097, -0.023))
for n in ("Hand_Grip", "Hand_Grip_Nails", "Hand_Grip_Sleeve"):
    ob = bpy.data.objects[n]
    for v in ob.data.vertices: v.co -= GRIP_AXIS


# ---------------------------------------------------------------- the wooden sandok (handle along +Z, bowl at the origin)
def build_sandok():
    bm = bmesh.new()
    Z = Vector((0, 0, 1)); X = Vector((1, 0, 0)); Y = Vector((0, 1, 0))
    # the paddle: a long shallow oval, slightly cupped
    ellipsoid(bm, (0, 0, 0.0), (X, Z, Y), (0.034, 0.05, 0.007), 32, 16)
    for v in bm.verts:
        r = math.hypot(v.co.x / 0.034, v.co.z / 0.05)
        if v.co.y > 0: v.co.y -= 0.006 * max(0, 1 - r * r)     # cup the front face
    # neck and handle up to the rounded end
    capsule(bm, (0, 0, 0.035), (0, 0, 0.345), 0.0072, 0.0108, 0.85, Vector((0, 1, 0)), 18, 8)
    ob = new_obj("Sandok", bm)
    remesh_smooth(ob, 0.0012, smooth_iter=6, smooth_f=0.6, tris=2500)
    built.append(ob)


build_sandok()


# ---------------------------------------------------------------- ingredient pieces (game sizes, origin at the middle)
def rock(name, size, sub=1, rough=0.3, flat=True, squash=(1, 1, 1), seed=0):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=size / 2)
    for v in bm.verts:
        v.co.x *= squash[0]; v.co.y *= squash[1]; v.co.z *= squash[2]
        v.co *= 1 + random.uniform(-rough, rough)
    ob = new_obj(name, bm)
    return finish(ob, not flat)


def rounded_box(bm, sx, sy, sz, bevel, z0=0.0):
    ret = bmesh.ops.create_cube(bm, size=1.0)
    vs = ret["verts"]
    for v in vs:
        v.co.x *= sx; v.co.y *= sy; v.co.z = v.co.z * sz + z0
    bmesh.ops.bevel(bm, geom=list(set(e for v in vs for e in v.link_edges)), offset=bevel, segments=3, affect="EDGES", profile=0.5)
    return vs


def lumpy(ob, amount, scale, seed):
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bm.normal_update()
    displace(bm, amount, scale, seed)
    bm.to_mesh(ob.data); bm.free()


# garlic: minced bits (cut facets)
for i in range(3): rock(f"Ing_Garlic{i}", 0.034, sub=1, rough=0.28, flat=True, squash=(1, 0.8, 0.7), seed=i)

# onion: curved slivers (a slice of a ring, layered)
for i in range(2):
    bm = bmesh.new()
    R = 0.05 + i * 0.012; w = 0.007; h = 0.022; span = math.radians(80 + i * 20); seg = 14
    rows = []
    for k in range(seg + 1):
        t = -span / 2 + span * k / seg
        taper = 0.35 + 0.65 * math.sin(math.pi * k / seg)
        ring = []
        for (dr, dz) in ((-w / 2, -h / 2 * taper), (w / 2, -h / 2 * taper), (w / 2, h / 2 * taper), (-w / 2, h / 2 * taper)):
            ring.append(bm.verts.new((math.cos(t) * (R + dr) - R, math.sin(t) * (R + dr), dz)))
        rows.append(ring)
    for k in range(seg):
        for j in range(4):
            bm.faces.new((rows[k][j], rows[k][(j + 1) % 4], rows[k + 1][(j + 1) % 4], rows[k + 1][j]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    finish(new_obj(f"Ing_Onion{i}", bm), True, 1)


# tomato wedge: outer skin + juicy flesh with seeds
def tomato():
    bm = bmesh.new()
    R = 0.042; ang = math.radians(55); nu, nv = 10, 12
    grid = []
    for i in range(nv + 1):
        phi = math.pi * i / nv - math.pi / 2           # bottom to top
        row = []
        for j in range(nu + 1):
            th = -ang / 2 + ang * j / nu
            r = R * math.cos(phi) * (1 + 0.04 * math.sin(phi * 6))
            row.append(bm.verts.new((math.cos(th) * r, math.sin(th) * r, R * 0.85 * math.sin(phi))))
        grid.append(row)
    skin = []
    for i in range(nv):
        for j in range(nu):
            f = bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
            skin.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    sk = new_obj("Ing_TomatoSkin", bm)
    apply_mod(sk, "SOLIDIFY", thickness=0.004, offset=-1)
    finish(sk, True, 1)
    # flesh: the two cut faces filled in (a thick fan) + the gel and seeds
    fb = bmesh.new()
    for th in (-ang / 2, ang / 2):
        c = fb.verts.new((0, 0, 0))
        prev = None; first = None
        pts = []
        for i in range(nv + 1):
            phi = math.pi * i / nv - math.pi / 2
            r = R * math.cos(phi) * 0.96
            pts.append(fb.verts.new((math.cos(th) * r, math.sin(th) * r, R * 0.85 * math.sin(phi) * 0.96)))
        for i in range(nv): fb.faces.new((c, pts[i], pts[i + 1]))
    ellipsoid(fb, (R * 0.45, 0, 0), (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (R * 0.35, R * 0.22, R * 0.6), 14, 10)
    bmesh.ops.recalc_face_normals(fb, faces=fb.faces)
    finish(new_obj("Ing_TomatoFlesh", fb), True, 0)
    sb = bmesh.new()
    for k in range(9):
        z = random.uniform(-0.6, 0.6) * R * 0.7
        for side in (-1, 1):
            th = side * ang / 2 * 0.98
            r = random.uniform(0.35, 0.7) * R
            ellipsoid(sb, (math.cos(th) * r, math.sin(th) * r, z), (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (0.0035, 0.0022, 0.0025), 8, 6)
    finish(new_obj("Ing_TomatoSeeds", sb), True, 0)


tomato()


# pork cube: meat with a cap of fat (irregular, rounded cuts)
for i in range(2):
    bm = bmesh.new(); rounded_box(bm, 0.08, 0.072, 0.056, 0.008, z0=-0.008)
    ob = new_obj(f"Ing_PorkMeat{i}", bm); apply_mod(ob, "SUBSURF", levels=1); lumpy(ob, 0.006, 40, i); finish(ob)
    bm = bmesh.new(); rounded_box(bm, 0.081, 0.073, 0.016, 0.006, z0=0.028)
    ob = new_obj(f"Ing_PorkFat{i}", bm); apply_mod(ob, "SUBSURF", levels=1); lumpy(ob, 0.003, 50, i + 3); finish(ob)

# liempo slab: meat / fat / meat / fat / skin layers
lay = [("Meat", -0.03, 0.02), ("Fat", -0.012, 0.012), ("Meat", 0.004, 0.018), ("Fat", 0.019, 0.012), ("Skin", 0.029, 0.007)]
parts = {"Meat": bmesh.new(), "Fat": bmesh.new(), "Skin": bmesh.new()}
for kind, z, h in lay:
    rounded_box(parts[kind], 0.15, 0.075, h, min(0.0045, h * 0.4), z0=z)
for kind, bm in parts.items():
    ob = new_obj("Ing_Liempo" + kind, bm)
    apply_mod(ob, "SUBSURF", levels=1); lumpy(ob, 0.0025, 45, len(kind)); finish(ob)


# oxtail round: meat ring round a lobed bone with marrow
def oxtail():
    bm = bmesh.new()
    seg = 32
    outer = [0.058 * (1 + 0.12 * math.sin(3 * t) + 0.06 * math.sin(7 * t + 1)) for t in [k / seg * math.tau for k in range(seg)]]
    inner = 0.022
    top, bot, itop, ibot = [], [], [], []
    for k in range(seg):
        t = k / seg * math.tau
        c, s = math.cos(t), math.sin(t)
        top.append(bm.verts.new((c * outer[k], s * outer[k], 0.016)))
        bot.append(bm.verts.new((c * outer[k], s * outer[k], -0.016)))
        itop.append(bm.verts.new((c * inner, s * inner, 0.014)))
        ibot.append(bm.verts.new((c * inner, s * inner, -0.014)))
    for k in range(seg):
        n = (k + 1) % seg
        bm.faces.new((top[k], top[n], itop[n], itop[k]))
        bm.faces.new((bot[n], bot[k], ibot[k], ibot[n]))
        bm.faces.new((bot[k], bot[n], top[n], top[k]))
        bm.faces.new((itop[k], itop[n], ibot[n], ibot[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = new_obj("Ing_OxtailMeat", bm)
    apply_mod(ob, "SUBSURF", levels=2); lumpy(ob, 0.004, 35, 2); finish(ob)
    bb = bmesh.new()
    for k in range(4):
        t = k / 4 * math.tau + 0.4
        ellipsoid(bb, (math.cos(t) * 0.012, math.sin(t) * 0.012, 0), basis_from(Vector((math.cos(t), math.sin(t), 0)), Vector((0, 0, 1))), (0.012, 0.016, 0.017), 14, 10)
    ellipsoid(bb, (0, 0, 0), (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (0.019, 0.019, 0.0172), 18, 10)
    ob = new_obj("Ing_OxtailBone", bb)
    remesh_smooth(ob, 0.0012, 4, 0.5, tris=900)
    built.append(ob)
    mb = bmesh.new()
    ellipsoid(mb, (0, 0, 0), (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (0.009, 0.0075, 0.0176), 14, 8)
    finish(new_obj("Ing_OxtailMarrow", mb))


oxtail()

# potato: rounded uneven cubes; carrot: roll-cut chunks (an angled slice of a tapering cone)
for i in range(2):
    bm = bmesh.new(); rounded_box(bm, 0.068, 0.062, 0.058, 0.009)
    ob = new_obj(f"Ing_Potato{i}", bm); apply_mod(ob, "SUBSURF", levels=1); lumpy(ob, 0.004, 30, 10 + i); finish(ob)
for i in range(2):
    bm = bmesh.new()
    seg = 20; h = 0.055
    ring_b, ring_t = [], []
    for k in range(seg):
        t = k / seg * math.tau
        rb, rt = 0.026, 0.021
        zb = -h / 2 + math.cos(t) * 0.012
        zt = h / 2 + math.cos(t + 2.2 + i) * 0.014
        ring_b.append(bm.verts.new((math.cos(t) * rb, math.sin(t) * rb, zb)))
        ring_t.append(bm.verts.new((math.cos(t) * rt, math.sin(t) * rt, zt)))
    for k in range(seg):
        n = (k + 1) % seg
        bm.faces.new((ring_b[k], ring_b[n], ring_t[n], ring_t[k]))
    bm.faces.new(ring_b[::-1]); bm.faces.new(ring_t)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = new_obj(f"Ing_Carrot{i}", bm)
    apply_mod(ob, "BEVEL", width=0.003, segments=2); finish(ob)


# leaves: an arrow-shaped kangkong leaf and a broad pechay leaf; both a little curled with a midrib
def leaf(name, length, width, shape, curl, wave, stem=None):
    bm = bmesh.new()
    nl, nw = 16, 8
    grid = []
    for i in range(nl + 1):
        u = i / nl
        half = width / 2 * shape(u)
        row = []
        for j in range(nw + 1):
            v = j / nw * 2 - 1
            x = v * half
            y = (u - 0.5) * length
            z = curl * (x / max(width / 2, 1e-4)) ** 2 * width * 0.5 + wave * math.sin(u * 9 + v * 3) * 0.004 - abs(v) * 0.0
            z += -0.0025 * (1 - abs(v)) ** 4   # midrib sits slightly below
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for i in range(nl):
        for j in range(nw):
            bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
    ob = new_obj(name, bm)
    apply_mod(ob, "SOLIDIFY", thickness=0.0025)
    finish(ob, True, 1)
    if stem:
        sb = bmesh.new()
        ellipsoid(sb, (0, -length / 2 - stem[0] / 2 + 0.01, -0.002), (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (stem[1], stem[0] / 2 + 0.01, stem[1] * 0.7), 12, 8)
        finish(new_obj(name + "Stem", sb))


leaf("Ing_Kangkong", 0.12, 0.045, lambda u: (math.sin(math.pi * min(1, u * 1.25)) if u < 0.8 else max(0.0, (1 - u) / 0.2) * 0.59) ** 0.8, 0.25, 0.4, stem=(0.05, 0.005))
leaf("Ing_Pechay", 0.13, 0.08, lambda u: math.sin(math.pi * u) ** 0.6 * (0.55 + 0.45 * u), 0.3, 1.0)
# pechay's thick white stem under the leaf
bm = bmesh.new(); rounded_box(bm, 0.03, 0.09, 0.008, 0.003, z0=-0.002)
for v in bm.verts: v.co.y -= 0.03; v.co.x *= 1 - (v.co.y + 0.075) * 2.0
ob = new_obj("Ing_PechayStem", bm); apply_mod(ob, "SUBSURF", levels=1); finish(ob)

# labanos (radish) rounds and eggplant rounds (skin ring + flesh)
for name, r, h in (("Ing_Radish", 0.04, 0.012), ("Ing_EggplantFlesh", 0.04, 0.014)):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=28, radius1=r, radius2=r, depth=h)
    ob = new_obj(name, bm)
    apply_mod(ob, "BEVEL", width=0.0025, segments=2)
    lumpy(ob, 0.0012, 60, len(name)); finish(ob)
bm = bmesh.new()
seg = 28
rings = []
for (rr, z) in ((0.0405, -0.0072), (0.0435, -0.006), (0.0435, 0.006), (0.0405, 0.0072), (0.0395, 0.0072), (0.0395, -0.0072)):
    rings.append([bm.verts.new((math.cos(k / seg * math.tau) * rr, math.sin(k / seg * math.tau) * rr, z)) for k in range(seg)])
for i in range(len(rings)):
    a, b = rings[i], rings[(i + 1) % len(rings)]
    for k in range(seg):
        bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
finish(new_obj("Ing_EggplantSkin", bm), True, 0)


# sitaw (long bean) pieces and okra (ridged pods)
def pod(name, length, radius, ridges, bumps, cap=False):
    bm = bmesh.new()
    seg, nl = 20, 14
    rows = []
    for i in range(nl + 1):
        u = i / nl
        y = (u - 0.5) * length
        taper = 1.0 if not cap else (0.55 + 0.45 * math.sin(math.pi * min(1, u * 1.1)) if u > 0.08 else 0.7)
        row = []
        for k in range(seg):
            t = k / seg * math.tau
            r = radius * taper * (1 + (0.12 * abs(math.cos(t * ridges / 2)) if ridges else 0) + bumps * math.sin(u * 30) * 0.06)
            row.append(bm.verts.new((math.cos(t) * r, y, math.sin(t) * r)))
        rows.append(row)
    for i in range(nl):
        for k in range(seg):
            bm.faces.new((rows[i][k], rows[i][(k + 1) % seg], rows[i + 1][(k + 1) % seg], rows[i + 1][k]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = new_obj(name, bm)
    apply_mod(ob, "BEVEL", width=0.002, segments=2)
    finish(ob)


pod("Ing_Sitaw", 0.07, 0.0075, 0, 1)
pod("Ing_Okra", 0.07, 0.0135, 5, 0, cap=True)

# kalabasa (squash) cubes with the green-skinned side; ampalaya crescent slices
for i in range(2):
    bm = bmesh.new(); rounded_box(bm, 0.06, 0.058, 0.056, 0.006)
    ob = new_obj(f"Ing_Squash{i}", bm); apply_mod(ob, "SUBSURF", levels=1); lumpy(ob, 0.003, 30, 20 + i); finish(ob)
bm = bmesh.new(); rounded_box(bm, 0.062, 0.06, 0.006, 0.002, z0=-0.029)
ob = new_obj("Ing_SquashSkin", bm); apply_mod(ob, "SUBSURF", levels=1); finish(ob)

bm = bmesh.new()
seg = 18
pts_o, pts_i = [], []
for k in range(seg + 1):
    t = math.pi * k / seg
    ro = 0.034 * (1 + 0.07 * abs(math.sin(t * 9)))
    for (lst, r) in ((pts_o, ro), (pts_i, 0.021)):
        lst.append((bm.verts.new((math.cos(t) * r, math.sin(t) * r - 0.015, -0.006)), bm.verts.new((math.cos(t) * r, math.sin(t) * r - 0.015, 0.006))))
for k in range(seg):
    o0, o1, i0, i1 = pts_o[k], pts_o[k + 1], pts_i[k], pts_i[k + 1]
    bm.faces.new((o0[1], o1[1], i1[1], i0[1])); bm.faces.new((i0[0], i1[0], o1[0], o0[0]))
    bm.faces.new((o0[0], o1[0], o1[1], o0[1])); bm.faces.new((i0[1], i1[1], i1[0], i0[0]))
for (o, i) in ((pts_o[0], pts_i[0]), (pts_o[-1], pts_i[-1])):
    bm.faces.new((o[0], o[1], i[1], i[0]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
ob = new_obj("Ing_Ampalaya", bm); apply_mod(ob, "BEVEL", width=0.0015, segments=2); finish(ob)


# saba: a banana halved lengthwise (curved, flat cut face); turon: a rolled spring-roll wrapper
def saba():
    bm = bmesh.new()
    nl, seg = 18, 16
    rows = []
    for i in range(nl + 1):
        u = i / nl
        y = (u - 0.5) * 0.11
        bend = (u - 0.5) ** 2 * 0.05
        r = 0.02 * math.sin(math.pi * (0.08 + 0.84 * u)) ** 0.6
        row = []
        for k in range(seg + 1):
            t = math.pi * k / seg          # half round: flat face down
            # five-sided banana: a little faceting
            rr = r * (1 + 0.05 * math.cos(t * 5))
            row.append(bm.verts.new((math.cos(t) * rr * 1.25, y, math.sin(t) * rr - bend)))
        rows.append(row)
    for i in range(nl):
        for k in range(seg):
            bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
        bm.faces.new((rows[i][0], rows[i + 1][0], rows[i + 1][seg], rows[i][seg]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = new_obj("Ing_Saba", bm); finish(ob, True, 1)


saba()
bm = bmesh.new()
seg, nl = 22, 14
rows = []
for i in range(nl + 1):
    u = i / nl
    y = (u - 0.5) * 0.12
    pinch = 1.0 if 0.12 < u < 0.88 else 0.55 + 0.45 * math.sin(min(u, 1 - u) / 0.12 * math.pi / 2)
    row = []
    for k in range(seg):
        t = k / seg * math.tau
        r = 0.026 * pinch * (1 + 0.05 * (k == 0) + 0.02 * math.sin(u * 40 + t * 3))
        row.append(bm.verts.new((math.cos(t) * r, y, math.sin(t) * r * 0.9)))
    rows.append(row)
for i in range(nl):
    for k in range(seg):
        bm.faces.new((rows[i][k], rows[i][(k + 1) % seg], rows[i + 1][(k + 1) % seg], rows[i + 1][k]))
bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
ob = new_obj("Ing_Turon", bm); finish(ob, True, 1)
# peanuts (crushed bits) and bagoong (shrimp paste lumps)
for i in range(3): rock(f"Ing_Peanut{i}", 0.022, sub=1, rough=0.25, flat=True, squash=(1.2, 0.9, 0.75), seed=i)
for i in range(2):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.018)
    ob = new_obj(f"Ing_Bagoong{i}", bm); lumpy(ob, 0.006, 90, 30 + i)
    for v in ob.data.vertices: v.co.z *= 0.6
    finish(ob)
for i in range(2):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.03)
    ob = new_obj(f"Ing_Chunk{i}", bm); lumpy(ob, 0.008, 40, 40 + i); finish(ob)


# ---------------------------------------------------------------- export
tris = 0
for ob in built:
    ob.data.calc_loop_triangles()
    tris += len(ob.data.loop_triangles)
    ob.location = (0, 0, 0)
print("objects", len(built), "tris", tris)
for o in bpy.data.objects: o.select_set(o in built)
bpy.ops.export_scene.fbx(
    filepath=OUT, use_selection=True, object_types={"MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True, bake_anim=False)
print("wrote", OUT)

if PREVIEW:
    import json
    json.dump([o.name for o in built], open(PREVIEW + ".json", "w"))
    bpy.ops.wm.save_as_mainfile(filepath=PREVIEW + ".blend")
