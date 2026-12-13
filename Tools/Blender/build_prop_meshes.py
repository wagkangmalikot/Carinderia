"""PropMeshes.fbx: meshes the game recolours itself (coins, bills, banderitas, bulbs, the gingham tablecloth, jars,
stains...). The game swaps them into its own objects by name, so each keeps the code's colours and materials.

Mesh spaces (so the game's existing scale vectors still fit):
  "cyl"  = Unity cylinder primitive: radius 0.5, height 2 (Blender z -1..1)
  "cube" = Unity cube primitive: 1 x 1 x 1 centred
  "sph"  = Unity sphere primitive: diameter 1
  "real" = real size in metres (the game sets scale 1)
Blender -> Unity: (x, y, z) -> (-x, z, -y).
Run: python3.11 build_prop_meshes.py OUT.fbx
"""
import sys, math, random
import bpy, bmesh
from mathutils import Vector, noise

OUT = sys.argv[1]
random.seed(11)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
built = []


def obj(name, bm, smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob)
    built.append(ob)
    return ob


def mod(ob, kind, **kw):
    bpy.context.view_layer.objects.active = ob
    for o in scene.objects: o.select_set(False)
    ob.select_set(True)
    m = ob.modifiers.new(kind, kind)
    for k, v in kw.items(): setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier=m.name)


def revolve(bm, profile, seg, rfunc=None):
    """profile: [(r, z)] bottom to top; closed with the axis at both ends if r == 0."""
    rings = []
    for (r, z) in profile:
        ring = []
        for k in range(seg):
            t = k / seg * math.tau
            rr = rfunc(r, z, t) if rfunc else r
            ring.append(bm.verts.new((math.cos(t) * rr, math.sin(t) * rr, z)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg):
            n = (k + 1) % seg
            a, b, c, d = rings[i][k], rings[i][n], rings[i + 1][n], rings[i + 1][k]
            if a == b: continue
            bm.faces.new((a, b, c, d))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    return rings


# ---------------------------------------------------------------- money
# coin (cyl space): raised rim, recessed field, a raised portrait, reeded edge
bm = bmesh.new()
revolve(bm, [(0.47, -1.0), (0.5, -0.8), (0.5, 0.8), (0.47, 1.0), (0.4, 1.0), (0.38, 0.55), (0.25, 0.55), (0.22, 0.8), (0.0, 0.85)],
        72, lambda r, z, t: r * (1 - 0.012 * (math.cos(t * 60) > 0)) if abs(z) < 0.9 and r >= 0.49 else r)
ob = obj("Mesh_Coin", bm)
# the back face (it lies flat, only the top shows; keep it simple)
bm = bmesh.new()
revolve(bm, [(0.5, -1.0), (0.5, 0.6), (0.44, 1.0), (0.0, 1.0)], 48)
obj("Mesh_CoinCenter", bm)

# bill (cube space): thin sheet with a soft curl, a raised printed border and a little bend in the middle
bm = bmesh.new()
nx, ny = 24, 12
top, bot = [], []
for i in range(nx + 1):
    rt, rb = [], []
    for j in range(ny + 1):
        x, y = i / nx - 0.5, j / ny - 0.5
        curl = 0.9 * (x * x) - 0.25 * abs(x) + 0.15 * math.sin(y * 3.0)
        border = 0.18 if (abs(x) > 0.43 or abs(y) > 0.4) else 0.0
        rt.append(bm.verts.new((x, y, 0.5 + curl * 0.6 + border)))
        rb.append(bm.verts.new((x, y, -0.5 + curl * 0.6)))
    top.append(rt); bot.append(rb)
for i in range(nx):
    for j in range(ny):
        bm.faces.new((top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1]))
        bm.faces.new((bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j], bot[i][j]))
for i in range(nx):
    bm.faces.new((bot[i][0], bot[i + 1][0], top[i + 1][0], top[i][0]))
    bm.faces.new((top[i][ny], top[i + 1][ny], bot[i + 1][ny], bot[i][ny]))
for j in range(ny):
    bm.faces.new((bot[0][j + 1], bot[0][j], top[0][j], top[0][j + 1]))
    bm.faces.new((top[nx][j + 1], top[nx][j], bot[nx][j], bot[nx][j + 1]))
obj("Mesh_Bill", bm, smooth=False)
# the white portrait oval on the bill (cube space of its own box)
bm = bmesh.new()
revolve(bm, [(0.0, -0.5), (0.5, -0.5), (0.5, 0.3), (0.42, 0.5), (0.0, 0.5)], 32)
obj("Mesh_BillMark", bm)

# cash drawer tray (real): an open tray with 4 x 2 compartments, origin at the middle of its bottom
bm = bmesh.new()
def slab(bm, sx, sy, sz, cx, cy, cz):
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((v.co.x * sx + cx, v.co.y * sy + cy, v.co.z * sz + cz))
    return r["verts"]
slab(bm, 0.8, 0.44, 0.012, 0, 0, 0.006)
for s in (-1, 1):
    slab(bm, 0.8, 0.016, 0.06, 0, s * 0.212, 0.03)
    slab(bm, 0.016, 0.44, 0.06, s * 0.392, 0, 0.03)
for x in (0.19, 0.0, -0.19):
    slab(bm, 0.01, 0.42, 0.045, x, 0, 0.0225)
slab(bm, 0.78, 0.01, 0.045, 0, 0, 0.0225)
ob = obj("Mesh_DrawerTray", bm, smooth=False)
mod(ob, "BEVEL", width=0.003, segments=2)

# change plate (real): a shallow rounded dish
bm = bmesh.new()
nx, ny = 20, 10
for_rings = []
ob_bm = bm
revolve(bm, [(0.0, -0.0075), (0.47, -0.0075), (0.5, 0.0), (0.5, 0.0075), (0.47, 0.0075), (0.42, 0.0), (0.0, 0.0)], 40)
ob = obj("Mesh_ChangePlate", bm)
for v in ob.data.vertices: v.co.x *= 0.44; v.co.y *= 0.18

# ---------------------------------------------------------------- decorations
# banderita (real): a paper pennant hanging from the string, origin at the string
bm = bmesh.new()
w, h = 0.17, 0.2
pts = []
n = 10
for i in range(n + 1):
    u = i / n
    pts.append((-w / 2 + w * u, 0, -0.01 - 0.003 * math.sin(u * math.pi)))
tip = (0.0, 0.0, -h)
vs = [bm.verts.new(p) for p in pts]
vt = bm.verts.new(tip)
for i in range(n):
    bm.faces.new((vs[i], vs[i + 1], vt))
for v in bm.verts:   # a gentle flutter
    v.co.y += 0.012 * math.sin(v.co.x * 25) * (-v.co.z / h)
ob = obj("Mesh_Banderita", bm, smooth=True)
mod(ob, "SOLIDIFY", thickness=0.003)
fold = bmesh.new()
bmesh.ops.create_cone(fold, cap_ends=True, segments=10, radius1=0.006, radius2=0.006, depth=w)
for v in fold.verts: v.co = Vector((v.co.z, v.co.y, v.co.x - 0.006))
me = bpy.data.meshes.new("t"); fold.to_mesh(me); fold.free()
bm = bmesh.new(); bm.from_mesh(ob.data); bm.from_mesh(me)
bm.to_mesh(ob.data); bm.free()

# bulb (sph space): a pear-shaped bulb, narrow neck at the top
bm = bmesh.new()
prof = []
for i in range(17):
    t = i / 16
    z = -0.5 + t
    r = 0.5 * math.sin(math.pi * min(1.0, t / 0.7)) if t < 0.7 else 0.5 * (0.62 - (t - 0.7) / 0.3 * 0.32)
    if t < 0.7: r = 0.5 * math.sin(math.pi * 0.5 * min(1.0, t / 0.35)) if t < 0.35 else 0.5 * (1 - 0.38 * ((t - 0.35) / 0.35) ** 2)
    prof.append((max(r, 0.0), z))
prof[0] = (0.0, -0.5)
prof.append((0.0, 0.5))
revolve(bm, prof, 24)
obj("Mesh_Bulb", bm)

# tablecloth (real): the top and a short drop on every side with soft folds; planar UVs for the gingham
bm = bmesh.new()
S, drop, n = 0.88, 0.075, 16
uv = bm.loops.layers.uv.new("UVMap")
grid = [[bm.verts.new(((i / n - 0.5) * S, (j / n - 0.5) * S, 0.0)) for j in range(n + 1)] for i in range(n + 1)]
for i in range(n):
    for j in range(n):
        f = bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
        for l in f.loops:
            l[uv].uv = (l.vert.co.x / S + 0.5, l.vert.co.y / S + 0.5)
edge_pts = []
for side in range(4):
    for i in range(n):
        u0, u1 = i / n, (i + 1) / n
        def pt(u, side=side):
            a = (u - 0.5) * S
            return [(a, -S / 2), (S / 2, a), (-a, S / 2), (-S / 2, -a)][side]
        rows = []
        for u in (u0, u1):
            x, y = pt(u)
            out = Vector([(0, -1), (1, 0), (0, 1), (-1, 0)][side] + (0,))
            col = []
            for k in range(4):
                d = k / 3
                fold = 0.006 * math.sin(u * math.pi * 10) * d
                col.append(bm.verts.new((x + out.x * (0.004 + fold + d * 0.012), y + out.y * (0.004 + fold + d * 0.012), -d * drop)))
            rows.append(col)
        for k in range(3):
            f = bm.faces.new((rows[0][k], rows[1][k], rows[1][k + 1], rows[0][k + 1]))
            for l, (uu, vv) in zip(f.loops, ((u0, 1), (u1, 1), (u1, 1 - (k + 1) / 3 * 0.15), (u0, 1 - (k + 1) / 3 * 0.15))):
                l[uv].uv = (uu, vv - k / 3 * 0.15)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
ob = obj("Mesh_TableCloth", bm)
mod(ob, "SOLIDIFY", thickness=0.003)

# spice jar (cyl space): body, shoulder, neck, lid with ridges
bm = bmesh.new()
revolve(bm, [(0.0, -1.0), (0.46, -1.0), (0.5, -0.9), (0.5, 0.35), (0.42, 0.55), (0.36, 0.6), (0.4, 0.62), (0.41, 1.0), (0.0, 1.0)], 28,
        lambda r, z, t: r * (1 + 0.025 * math.cos(t * 24)) if z > 0.6 else r)
obj("Mesh_Jar", bm)

# ---------------------------------------------------------------- take-out
# styro clamshell (real 0.2 x 0.15 x 0.04, centred)
bm = bmesh.new()
for (z0, z1, inset0, inset1) in ((-0.02, 0.0, 0.012, 0.0), (0.0015, 0.02, 0.0, 0.008)):
    vs = []
    for z, ins in ((z0, inset0), (z1, inset1)):
        ring = []
        for k in range(24):
            t = k / 24 * math.tau
            c, s = math.cos(t), math.sin(t)
            px = math.copysign(abs(c) ** 0.25, c) * (0.1 - ins)
            py = math.copysign(abs(s) ** 0.25, s) * (0.075 - ins)
            ring.append(bm.verts.new((px, py, z)))
        vs.append(ring)
    for k in range(24):
        n = (k + 1) % 24
        bm.faces.new((vs[0][k], vs[0][n], vs[1][n], vs[1][k]))
    bm.faces.new(vs[0][::-1]); bm.faces.new(vs[1])
r = bmesh.ops.create_cube(bm, size=1.0)
for v in r["verts"]: v.co = Vector((v.co.x * 0.03, v.co.y * 0.012 - 0.081, v.co.z * 0.012))   # latch tab (front)
ob = obj("Mesh_Styro", bm)
mod(ob, "BEVEL", width=0.0015, segments=2)

# paper bag (real 0.1 x 0.08 x 0.18, centred): folded top and side gussets
bm = bmesh.new()
W, D, H = 0.1, 0.08, 0.18
prof = [(-W / 2, -D / 2), (W / 2, -D / 2), (W / 2, -0.004), (W / 2 - 0.012, 0.0), (W / 2, 0.004), (W / 2, D / 2),
        (-W / 2, D / 2), (-W / 2, 0.004), (-W / 2 + 0.012, 0.0), (-W / 2, -0.004)]
rows = []
for z in (-H / 2, H / 2 - 0.03, H / 2):
    pinch = 0.0 if z < H / 2 - 0.035 else 0.012
    rows.append([bm.verts.new((x, y * (1 - pinch * 25 if z >= H / 2 else 1), z)) for (x, y) in prof])
for i in range(2):
    for k in range(len(prof)):
        n = (k + 1) % len(prof)
        bm.faces.new((rows[i][k], rows[i][n], rows[i + 1][n], rows[i + 1][k]))
bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
obj("Mesh_PaperBag", bm, smooth=False)

# ---------------------------------------------------------------- messes
# crumpled napkin (real, origin at its middle)
bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.06)
for v in bm.verts:
    v.co.z *= 0.45
    v.co *= 1 + random.uniform(-0.28, 0.28)
obj("Mesh_Napkin", bm, smooth=False)

# splat (cyl space): an irregular puddle / sauce stain, thickness -1..1
bm = bmesh.new()
seg = 48
lob = [random.uniform(0.75, 1.0) for _ in range(7)]
def splat_r(t):
    return 0.5 * (0.82 + 0.1 * math.sin(3 * t + 1) + 0.06 * math.sin(7 * t) + 0.04 * math.sin(11 * t + 2))
rings = []
for (k, z) in ((1.0, -1.0), (1.0, 0.6), (0.92, 1.0)):
    rings.append([bm.verts.new((math.cos(t) * splat_r(t) * k, math.sin(t) * splat_r(t) * k, z)) for t in [i / seg * math.tau for i in range(seg)]])
for i in range(2):
    for k2 in range(seg):
        n = (k2 + 1) % seg
        bm.faces.new((rings[i][k2], rings[i][n], rings[i + 1][n], rings[i + 1][k2]))
bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
obj("Mesh_Splat", bm)
# drops round the splat
for i in range(5):
    pass

# crumbs (cyl space): a scatter of small bits
bm = bmesh.new()
for i in range(22):
    a = random.uniform(0, math.tau); r = math.sqrt(random.random()) * 0.45
    s = random.uniform(0.03, 0.07)
    c = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=s)
    for v in c["verts"]:
        v.co = Vector((v.co.x * random.uniform(0.8, 1.2) + math.cos(a) * r, v.co.y + math.sin(a) * r, v.co.z * 12 + 0.0))
obj("Mesh_Crumbs", bm, smooth=False)

# ---------------------------------------------------------------- garnish & tray extras
# herb leaf (sph space): flat pointed leaf with a midrib
bm = bmesh.new()
nl, nw = 12, 6
grid = []
for i in range(nl + 1):
    u = i / nl
    half = 0.5 * math.sin(math.pi * u) ** 0.9
    row = []
    for j in range(nw + 1):
        v = j / nw * 2 - 1
        row.append(bm.verts.new(((u - 0.5), v * half * 0.5 + 0.0, 0.25 * (v * v) - 0.2 * (1 - abs(v)) ** 6 + 0.1 * math.sin(u * 6))))
    grid.append(row)
for i in range(nl):
    for j in range(nw):
        bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
ob = obj("Mesh_Herb", bm)
for v in ob.data.vertices: v.co = Vector((v.co.x, v.co.z * 0.4, v.co.y))   # lie flat: width in y -> Unity z
mod(ob, "SOLIDIFY", thickness=0.12)

# chili ring (sph space)
bm = bmesh.new()
seg, sides = 20, 10
rings = []
for i in range(seg):
    a = i / seg * math.tau
    ring = []
    for k in range(sides):
        b = k / sides * math.tau
        R, rr = 0.33, 0.17
        ring.append(bm.verts.new(((R + rr * math.cos(b)) * math.cos(a), (R + rr * math.cos(b)) * math.sin(a), rr * 1.3 * math.sin(b))))
    rings.append(ring)
for i in range(seg):
    for k in range(sides):
        bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[(i + 1) % seg][(k + 1) % sides], rings[(i + 1) % seg][k]))
obj("Mesh_Chili", bm)

# little sauce bowl (real) and its sauce
bm = bmesh.new()
revolve(bm, [(0.0, -0.03), (0.04, -0.03), (0.05, -0.024), (0.064, 0.0), (0.067, 0.028), (0.06, 0.03), (0.056, 0.004), (0.0, -0.016)], 32)
obj("Mesh_SauceBowl", bm)
bm = bmesh.new()
revolve(bm, [(0.0, -0.002), (0.058, -0.002), (0.058, 0.002), (0.0, 0.004)], 32)
obj("Mesh_SauceSurface", bm)

# kare-kare peanut sauce pool (real 0.7 x 0.44, centred)
bm = bmesh.new()
seg = 40
rings = []
for (k, z) in ((1.0, -0.015), (1.0, 0.008), (0.94, 0.015)):
    ring = []
    for i in range(seg):
        t = i / seg * math.tau
        c, s = math.cos(t), math.sin(t)
        x = math.copysign(abs(c) ** 0.5, c) * 0.35 * k * (1 + 0.03 * math.sin(5 * t))
        y = math.copysign(abs(s) ** 0.5, s) * 0.22 * k * (1 + 0.03 * math.sin(4 * t + 1))
        ring.append(bm.verts.new((x, y, z)))
    rings.append(ring)
for i in range(2):
    for k in range(seg):
        n = (k + 1) % seg
        bm.faces.new((rings[i][k], rings[i][n], rings[i + 1][n], rings[i + 1][k]))
bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
ob = obj("Mesh_SaucePool", bm)
mod(ob, "SUBSURF", levels=1)

# bamboo skewer (real, 0.36 long along Unity x, centred), pointed at one end
bm = bmesh.new()
prof = [(0.0, -0.18), (0.0045, -0.165), (0.0045, 0.18), (0.0, 0.18)]
revolve(bm, prof, 8)
ob = obj("Mesh_Skewer", bm)
for v in ob.data.vertices: v.co = Vector((v.co.z, v.co.y, v.co.x))


# ---------------------------------------------------------------- export
for o in scene.objects: o.select_set(o in built)
tris = 0
for o in built:
    o.data.calc_loop_triangles(); tris += len(o.data.loop_triangles)
print("objects", len(built), "tris", tris)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                         use_mesh_modifiers=True, bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=OUT.replace(".fbx", ".blend"))
