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


# ---------------------------------------------------------------- building pieces (replace the game's plain boxes)
# Each keeps the game's own colour: the game swaps these in by the object's name (StallBuilder.Detail).
# "cube" space unless marked real. Unity (x, y, z) = Blender (-x, z, -y): Unity's front (-Z) is Blender +Y.

def box(bm, x0, x1, y0, y1, z0, z1):
    return slab(bm, x1 - x0, y1 - y0, z1 - z0, (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)


def bevel(ob, w, seg=2, angle=True):
    if angle:
        mod(ob, "BEVEL", width=w, segments=seg, limit_method="ANGLE")
    else:
        mod(ob, "BEVEL", width=w, segments=seg)


# rounded box (cube)
bm = bmesh.new(); box(bm, -0.5, 0.5, -0.5, 0.5, -0.5, 0.5)
bevel(obj("Mesh_BevelBox", bm, smooth=False), 0.07, 3)

# plaster wall (cube): skirting board at the foot and a thin cap along the top
bm = bmesh.new()
box(bm, -0.5, 0.5, -0.5, 0.5, -0.5, 0.47)
box(bm, -0.5, 0.5, -0.62, 0.62, -0.5, -0.43)      # skirting
box(bm, -0.5, 0.5, -0.56, 0.56, 0.47, 0.5)        # top cap
bevel(obj("Mesh_Wall", bm, smooth=False), 0.025, 2)

# door frame / trim (cube): a moulded frame with a sunken panel on each long side
bm = bmesh.new()
r = bmesh.ops.create_cube(bm, size=1.0)
side = [f for f in bm.faces if abs(f.normal.z) < 0.5]
res = bmesh.ops.inset_individual(bm, faces=side, thickness=0.16, depth=-0.12)
ob = obj("Mesh_Trim", bm, smooth=False)
bevel(ob, 0.03, 2)

# raised door panel (cube)
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
side = [f for f in bm.faces if abs(f.normal.y) > 0.5]
bmesh.ops.inset_individual(bm, faces=side, thickness=0.14, depth=0.35)
bevel(obj("Mesh_Inset", bm, smooth=False), 0.04, 2)

# plank board (cube): four planks with small gaps, on a thinner backing (plywood sign, shelves)
bm = bmesh.new()
box(bm, -0.49, 0.49, -0.3, 0.3, -0.49, 0.49)                    # backing
for k in range(4):
    z0 = -0.5 + k * 0.25
    box(bm, -0.5, 0.5, -0.5, 0.5, z0 + 0.012, z0 + 0.238)
bevel(obj("Mesh_Plank", bm, smooth=False), 0.03, 2)

# shelf board (cube): three boards along the length with a front lip
bm = bmesh.new()
for k in range(3):
    y0 = -0.5 + k / 3
    box(bm, -0.5, 0.5, y0 + 0.01, y0 + 1 / 3 - 0.01, -0.5, 0.5)
box(bm, -0.5, 0.5, 0.42, 0.5, -0.5, 0.9)                         # front lip (Blender +Y = Unity front)
for v in bm.verts: v.co.z = max(-0.5, min(0.5, v.co.z))
bevel(obj("Mesh_Board", bm, smooth=False), 0.04, 2)

# floor boards (cube): planks running along x
bm = bmesh.new()
n = 7
for k in range(n):
    y0 = -0.5 + k / n
    box(bm, -0.5, 0.5, y0 + 0.004, y0 + 1 / n - 0.004, -0.5, 0.5)
bevel(obj("Mesh_FloorBoards", bm, smooth=False), 0.012, 2)

# picture frame (cube): raised rim, sunken middle (sign boards)
bm = bmesh.new()
box(bm, -0.5, 0.5, -0.5, 0.5, 0.38, 0.5); box(bm, -0.5, 0.5, -0.5, 0.5, -0.5, -0.38)
box(bm, -0.5, -0.42, -0.5, 0.5, -0.38, 0.38); box(bm, 0.42, 0.5, -0.5, 0.5, -0.38, 0.38)
box(bm, -0.42, 0.42, -0.25, 0.25, -0.38, 0.38)
bevel(obj("Mesh_Frame", bm, smooth=False), 0.04, 2)

# corrugated rolling-door slat (cube): two rounded ridges along the length, front and back
bm = bmesh.new()
nz = 24
def wave(z):
    return 0.5 - 0.5 * math.cos((z + 0.5) * 2 * math.tau)
prof = []
for i in range(nz + 1):
    z = -0.5 + i / nz
    prof.append((0.1 + 0.4 * wave(z) - 0.5, z))     # front surface y (Blender +Y side is front) mirrored below
front = [(0.5 - 0.42 * (1 - wave(z)), z) for (_, z) in prof]
back = [(y - 0.55, z) for (y, z) in front]
loop = front + back[::-1]
for (y, z) in loop:
    pass
verts = {}
xs = (-0.5, 0.5)
rings = []
for x in xs:
    rings.append([bm.verts.new((x, y, z)) for (y, z) in loop])
m = len(loop)
for k in range(m):
    a, b = rings[0][k], rings[0][(k + 1) % m]
    c, d = rings[1][(k + 1) % m], rings[1][k]
    bm.faces.new((a, b, c, d))
bm.faces.new(rings[0][::-1]); bm.faces.new(rings[1])
obj("Mesh_Slat", bm)

# C-channel rail (cube)
bm = bmesh.new()
box(bm, -0.5, 0.5, 0.25, 0.5, -0.5, 0.5)
box(bm, -0.5, -0.3, -0.5, 0.25, -0.5, 0.5)
box(bm, 0.3, 0.5, -0.5, 0.25, -0.5, 0.5)
bevel(obj("Mesh_Rail", bm, smooth=False), 0.04, 2)

# pull handle (cube): a bar standing off the door on two legs
bm = bmesh.new()
box(bm, -0.5, 0.5, 0.0, 0.5, -0.4, 0.4)
for x in (-0.42, 0.42):
    box(bm, x - 0.08, x + 0.08, -0.5, 0.1, -0.4, 0.4)
bevel(obj("Mesh_Handle", bm, smooth=False), 0.06, 2)

# knob / nail head (cube): round rose on the door with a ball in front
bm = bmesh.new()
revolve(bm, [(0.02, -0.5), (0.46, -0.5), (0.48, -0.42), (0.2, -0.35), (0.16, -0.05), (0.36, 0.05), (0.5, 0.25), (0.42, 0.43), (0.02, 0.5)], 24)
ob = obj("Mesh_Knob", bm)
for v in ob.data.vertices: v.co = Vector((v.co.x, v.co.z, -v.co.y))   # its axis points to the front (+Y)

# glazed floor tile (cube): soft rounded edges and a slightly domed top
bm = bmesh.new()
g = bmesh.ops.create_grid(bm, x_segments=6, y_segments=6, size=0.5)
top = g["verts"]
for v in top:
    v.co.z = 0.5 - 0.35 * (max(abs(v.co.x), abs(v.co.y)) * 2) ** 4
edges = [e for e in bm.edges if e.is_boundary]
ext = bmesh.ops.extrude_edge_only(bm, edges=edges)
for v in [e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)]:
    v.co.z = -0.5
bmesh.ops.contextual_create(bm, geom=[e for e in bm.edges if e.is_boundary])
obj("Mesh_Tile", bm)

# rubber floor mat (cube): base with raised ridges
bm = bmesh.new()
box(bm, -0.5, 0.5, -0.5, 0.5, -0.5, -0.05)
for k in range(9):
    y = -0.44 + k * 0.11
    box(bm, -0.46, 0.46, y - 0.03, y + 0.03, -0.05, 0.5)
bevel(obj("Mesh_Mat", bm, smooth=False), 0.02, 1)

# cooking puff (sph): a soft little cloud
bm = bmesh.new()
for (x, y, z, rr) in ((0, 0, 0, 0.3), (0.2, 0.05, 0.05, 0.22), (-0.2, -0.04, 0.04, 0.22), (0.05, 0.12, 0.2, 0.2), (-0.06, -0.12, 0.18, 0.18)):
    s = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=10, radius=rr)
    for v in s["verts"]: v.co += Vector((x, y, z))
obj("Mesh_Puff", bm)

# ---- street front (real size, origin at the centre of each original box)
# sidewalk 40 x 0.95, 0.1 thick: terracotta pavers in a stretcher bond
bm = bmesh.new()
box(bm, -20, 20, -0.475, 0.475, -0.05, 0.03)
rows = 3
for rw in range(rows):
    y0 = -0.475 + rw * 0.95 / rows
    off = 0.225 if rw % 2 else 0.0
    x = -20 - off
    while x < 20:
        x0, x1 = max(-20, x + 0.008), min(20, x + 0.45 - 0.008)
        if x1 - x0 > 0.05:
            box(bm, x0, x1, y0 + 0.008, y0 + 0.95 / rows - 0.008, 0.0, 0.05)
        x += 0.45
bevel(obj("Mesh_Sidewalk40", bm, smooth=False), 0.01, 1)

# curb 40 long, 0.08 deep, 0.1 tall: 1 m blocks
bm = bmesh.new()
for k in range(40):
    box(bm, -20 + k + 0.006, -19 + k - 0.006, -0.04, 0.04, -0.05, 0.05)
bevel(obj("Mesh_Curb40", bm, smooth=False), 0.015, 2)

# street 40 x 3.4: asphalt with patches, manholes and drain grates by the curb
bm = bmesh.new()
box(bm, -20, 20, -1.7, 1.7, -0.05, 0.05)
rnd = random.Random(5)
for k in range(7):                                    # repaired patches (slightly raised)
    cx, cy = rnd.uniform(-17, 17), rnd.uniform(-1.2, 0.4)
    w, d = rnd.uniform(0.6, 1.6), rnd.uniform(0.4, 0.9)
    box(bm, cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2, 0.05, 0.054)
for cx in (-11.0, 6.5):                               # manhole covers
    s = bmesh.ops.create_cone(bm, cap_ends=True, segments=28, radius1=0.36, radius2=0.34, depth=0.012)
    for v in s["verts"]: v.co += Vector((cx, -0.3, 0.056))
    s = bmesh.ops.create_cone(bm, cap_ends=True, segments=28, radius1=0.22, radius2=0.21, depth=0.008)
    for v in s["verts"]: v.co += Vector((cx, -0.3, 0.064))
for cx in (-15.0, -4.0, 9.0, 17.0):                   # drain grates near the curb (Unity z = -5.4)
    box(bm, cx - 0.32, cx + 0.32, -0.75, -0.45, 0.05, 0.056)
    for k in range(6):
        x = cx - 0.25 + k * 0.1
        box(bm, x - 0.02, x + 0.02, -0.72, -0.48, 0.056, 0.064)
bevel(obj("Mesh_Street40", bm, smooth=False), 0.006, 1)

# stall lot 15 x 9.8: concrete slabs with joints
bm = bmesh.new()
box(bm, -7.5, 7.5, -4.9, 4.9, -0.05, 0.03)
nx, ny = 6, 4
for i in range(nx):
    for j in range(ny):
        x0 = -7.5 + i * 15 / nx; y0 = -4.9 + j * 9.8 / ny
        box(bm, x0 + 0.012, x0 + 15 / nx - 0.012, y0 + 0.012, y0 + 9.8 / ny - 0.012, 0.0, 0.05)
bevel(obj("Mesh_Lot", bm, smooth=False), 0.012, 1)

# ground 40 x 30: gently bumpy grass with tufts (none on the lot or the street)
bm = bmesh.new()
g = bmesh.ops.create_grid(bm, x_segments=80, y_segments=60, size=1.0)
for v in g["verts"]:
    v.co.x *= 20; v.co.y *= 15
    v.co.z = 0.05 + 0.012 * noise.noise(Vector((v.co.x * 0.4, v.co.y * 0.4, 0.3)))
rnd = random.Random(9)
placed = 0
while placed < 520:
    x, y = rnd.uniform(-19.5, 19.5), rnd.uniform(-14.5, 14.5)
    ux, uz = -x, -y                                    # Unity local (x, z); ground centre is at Unity z = -2
    if abs(ux) < 7.8 and -2.6 < uz < 7.8: continue     # the stall lot
    if -6.0 < uz < -2.0: continue                      # street and sidewalk
    for t in range(3):
        a = rnd.uniform(0, math.tau); h = rnd.uniform(0.07, 0.14)
        c = bmesh.ops.create_cone(bm, cap_ends=False, segments=5, radius1=0.018, radius2=0.0, depth=h)
        lean = Vector((math.cos(a) * 0.03, math.sin(a) * 0.03, 0))
        for v in c["verts"]:
            k = (v.co.z + h / 2) / h
            v.co += Vector((x + math.cos(a) * 0.025, y + math.sin(a) * 0.025, 0.05 + h / 2)) + lean * k * 1.5
    placed += 1
obj("Mesh_Ground", bm)


# pot liquid (cyl: radius 0.5, z -1..1): a soft meniscus up the rim and a few gentle ripples on top
bm = bmesh.new()
prof = [(0.02, -1.0), (0.5, -1.0), (0.5, 1.0), (0.47, 0.94)]
for k in range(1, 9):
    r = 0.47 * (1 - k / 9)
    prof.append((r, 0.9 + 0.012 * math.sin(k * 1.9)))
prof.append((0.02, 0.9))
revolve(bm, prof, 40)
obj("Mesh_Liquid", bm)

# pouring stream (cyl): narrows as it falls and wobbles a little, with a splash crown at the bottom
bm = bmesh.new()
prof = [(0.02, -1.0), (0.55, -0.98), (0.35, -0.9)]
for k in range(12):
    z = -0.86 + k * 0.16
    prof.append((0.32 + 0.12 * (k / 11) + 0.03 * math.sin(k * 2.3), z))
prof.append((0.02, 1.0))
revolve(bm, prof, 20)
obj("Mesh_Stream", bm)

# parol (real, metres; origin at the centre of the star, facing the street = Blender +Y):
# a five-pointed star with a bamboo-frame rim and a round centre, and two tasselled tails
bm = bmesh.new()
pts = []
for i in range(10):
    a = math.pi / 2 + i * math.pi / 5
    r = 0.34 if i % 2 == 0 else 0.15
    pts.append((math.cos(a) * r, math.sin(a) * r))
front = [bm.verts.new((x, 0.04, z)) for (x, z) in pts]
back = [bm.verts.new((x, -0.04, z)) for (x, z) in pts]
c_f = bm.verts.new((0, 0.07, 0)); c_b = bm.verts.new((0, -0.07, 0))
for i in range(10):
    j = (i + 1) % 10
    bm.faces.new((front[i], front[j], c_f))
    bm.faces.new((back[j], back[i], c_b))
    bm.faces.new((front[j], front[i], back[i], back[j]))
s = bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.08, radius2=0.08, depth=0.03)
for v in s["verts"]: v.co = Vector((v.co.x, v.co.z + 0.08, v.co.y))
obj("Mesh_ParolStar", bm, smooth=False)
bm = bmesh.new()
for x in (-0.07, 0.07):
    for k in range(6):
        z = -0.22 - k * 0.09
        w = 0.035 - k * 0.004
        box(bm, x - w / 2 + 0.01 * math.sin(k), x + w / 2 + 0.01 * math.sin(k), -0.006, 0.006, z - 0.045, z + 0.045)
    s = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.025)
    for v in s["verts"]: v.co += Vector((x, 0, -0.78))
bevel(obj("Mesh_ParolTails", bm, smooth=False), 0.004, 1)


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
