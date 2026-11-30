"""
Kain Na! - low-poly carinderia props for Unity.

Builds every prop from code, all sharing ONE palette texture (palette.png),
then exports each prop as FBX (Unity-ready axes and scale) plus one .blend with everything.

Run in Blender: Scripting tab -> Open this file -> Run Script.
Or headless:  python build_assets.py   (with the bpy module installed)

Env vars (optional):
  CARINDERIA_OUT  output folder (default: ~/carinderia_assets)
  RENDER=1        also render preview images (Cycles, slow-ish)

Conventions: 1 Blender unit = 1 meter. Origin = bottom center (where the prop touches the floor).
Front of each prop faces -Y in Blender (= faces the camera in Unity after export).
"""
import math
import os
import random

import bpy  # must come before bmesh when running as a module
import bmesh
from mathutils import Euler, Matrix, Vector

OUT = os.environ.get("CARINDERIA_OUT") or os.path.join(os.path.expanduser("~"), "carinderia_assets")
DO_RENDER = os.environ.get("RENDER") == "1"

# --------------------------------------------------------------------------------------
# Palette: 8 x 4 swatches. Every face gets its UVs collapsed onto one swatch.
# --------------------------------------------------------------------------------------
PALETTE = [
    ("steel",        (0.84, 0.88, 0.92)),  # 0
    ("steel_dark",   (0.52, 0.56, 0.62)),  # 1
    ("black",        (0.16, 0.13, 0.13)),  # 2
    ("white",        (0.99, 0.99, 0.97)),  # 3
    ("monobloc",     (0.97, 0.97, 0.94)),  # 4
    ("red",          (0.94, 0.45, 0.40)),  # 5
    ("blue",         (0.45, 0.68, 0.93)),  # 6
    ("green",        (0.55, 0.82, 0.48)),  # 7
    ("wood",         (0.78, 0.58, 0.40)),  # 8
    ("wood_dark",    (0.58, 0.40, 0.27)),  # 9
    ("concrete",     (0.88, 0.85, 0.80)),  # 10
    ("wall_cream",   (0.99, 0.94, 0.84)),  # 11
    ("galvanized",   (0.80, 0.84, 0.88)),  # 12
    ("tarp_yellow",  (1.00, 0.86, 0.42)),  # 13
    ("adobo",        (0.33, 0.19, 0.09)),  # 14
    ("sinigang",     (0.84, 0.66, 0.38)),  # 15
    ("menudo",       (0.74, 0.22, 0.11)),  # 16
    ("pinakbet",     (0.47, 0.36, 0.17)),  # 17
    ("kalabasa",     (0.96, 0.58, 0.16)),  # 18
    ("potato",       (0.92, 0.82, 0.52)),  # 19
    ("carrot",       (0.96, 0.46, 0.10)),  # 20
    ("rice",         (0.98, 0.97, 0.93)),  # 21
    ("leaf",         (0.16, 0.42, 0.13)),  # 22
    ("pork_cooked",  (0.55, 0.33, 0.18)),  # 23
    ("pork_light",   (0.86, 0.70, 0.58)),  # 24
    ("lpg_orange",   (1.00, 0.63, 0.34)),  # 25
    ("eggplant",     (0.38, 0.18, 0.42)),  # 26
    ("glass",        (0.80, 0.92, 0.96)),  # 27
    ("paint_green",  (0.47, 0.77, 0.66)),  # 28
    ("sign_red",     (0.88, 0.33, 0.33)),  # 29
    ("tomato",       (0.88, 0.20, 0.14)),  # 30
    ("rust",         (0.76, 0.50, 0.36)),  # 31
    ("skin_light",   (0.96, 0.80, 0.66)),  # 32
    ("skin_mid",     (0.82, 0.62, 0.45)),  # 33
    ("skin_tan",     (0.63, 0.44, 0.30)),  # 34
    ("hair_black",   (0.10, 0.08, 0.07)),  # 35
    ("hair_brown",   (0.30, 0.18, 0.10)),  # 36
    ("denim",        (0.45, 0.57, 0.80)),  # 37
    ("vest_orange",  (1.00, 0.66, 0.33)),  # 38
    ("hardhat",      (1.00, 0.86, 0.32)),  # 39
    ("navy",         (0.33, 0.40, 0.62)),  # 40
    ("khaki",        (0.86, 0.78, 0.60)),  # 41
    ("pink",         (0.99, 0.68, 0.76)),  # 42
    ("teal",         (0.45, 0.82, 0.80)),  # 43
    ("gray_shirt",   (0.74, 0.76, 0.80)),  # 44
    ("shoe",         (0.36, 0.27, 0.24)),  # 45
    ("phone",        (0.05, 0.05, 0.06)),  # 46
    ("lavender",     (0.78, 0.70, 0.94)),  # 47
    # chibi / cozy additions
    ("blush",        (1.00, 0.62, 0.62)),  # 48
    ("eye",          (0.20, 0.14, 0.12)),  # 49
    ("floor_cream",  (0.99, 0.93, 0.84)),  # 50
    ("floor_tan",    (0.92, 0.74, 0.60)),  # 51
    ("mint",         (0.64, 0.88, 0.80)),  # 52
    ("peach",        (1.00, 0.80, 0.68)),  # 53
    ("sky",          (0.68, 0.85, 0.98)),  # 54
    ("butter",       (1.00, 0.93, 0.64)),  # 55
    ("awning_red",   (0.93, 0.42, 0.40)),  # 56
    ("cream_white",  (1.00, 0.97, 0.90)),  # 57
    ("cocoa",        (0.45, 0.30, 0.22)),  # 58
    ("leaf_light",   (0.50, 0.78, 0.42)),  # 59
    ("soy",          (0.24, 0.13, 0.08)),  # 60 soy sauce / dark bottles
    ("chili",        (0.86, 0.22, 0.16)),  # 61
    ("leaf_dark",    (0.30, 0.56, 0.32)),  # 62
    ("cardboard",    (0.80, 0.64, 0.44)),  # 63
    # chibi characters v2: hair, eyes, headphones, extra clothes
    ("hair_orange",  (0.82, 0.48, 0.24)),  # 64
    ("hair_pink",    (0.98, 0.68, 0.76)),  # 65
    ("hair_choco",   (0.50, 0.30, 0.17)),  # 66
    ("hair_cream",   (0.96, 0.92, 0.86)),  # 67
    ("iris_brown",   (0.46, 0.28, 0.17)),  # 68
    ("iris_blue",    (0.32, 0.56, 0.86)),  # 69
    ("iris_teal",    (0.24, 0.62, 0.62)),  # 70
    ("lash",         (0.13, 0.10, 0.13)),  # 71
    ("headphone",    (0.56, 0.37, 0.23)),  # 72
    ("mustard",      (0.96, 0.78, 0.36)),  # 73
    ("coral",        (0.98, 0.56, 0.48)),  # 74
    ("hair_shine",   (1.00, 1.00, 1.00)),  # 75
    ("spare76",      (0.50, 0.50, 0.50)),  # 76
    ("spare77",      (0.50, 0.50, 0.50)),  # 77
    ("spare78",      (0.50, 0.50, 0.50)),  # 78
    ("spare79",      (0.50, 0.50, 0.50)),  # 79
]
C = {name: i for i, (name, _) in enumerate(PALETTE)}
PAL_COLS, PAL_ROWS, SW = 8, 10, 32


def swatch_uv(ci):
    col, row = ci % PAL_COLS, ci // PAL_COLS
    return ((col + 0.5) / PAL_COLS, 1.0 - (row + 0.5) / PAL_ROWS)


def make_palette_image(path):
    w, h = PAL_COLS * SW, PAL_ROWS * SW
    img = bpy.data.images.new("palette", w, h, alpha=False)
    px = [0.0] * (w * h * 4)
    for ci, (_, rgb) in enumerate(PALETTE):
        col, row = ci % PAL_COLS, ci // PAL_COLS
        # Blender image rows start at the bottom; swatch_uv flips rows to match.
        y0 = h - (row + 1) * SW
        for y in range(y0, y0 + SW):
            for x in range(col * SW, (col + 1) * SW):
                i = (y * w + x) * 4
                px[i:i + 4] = [rgb[0], rgb[1], rgb[2], 1.0]
    img.pixels = px
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


GLASS_MAT = None
SOFT_BEVEL = 0.0     # (old modifier bevel; boxes and cylinders are now rounded per part, see ROUND_*)
ROUND_FRAC = 0.24    # every box edge is rounded by this fraction of its smallest side...
ROUND_MAX = 0.09     # ...up to this many metres (big walls stay crisp-ish, small parts become pebbles)
OUTLINE_W = 0.009    # ink outline thickness on people (metres)
OUTLINE_PROPS = True
OUTLINE_PROP_W = 0.006
ROUND_MIN = 0.004    # thinner than this: no rounding (paper-thin trims)
ROUND_SEG = 3
SMOOTH_ANGLE = 38.0  # degrees: edges flatter than this shade smooth (round things), sharper ones stay crisp


def round_segments(seg, r, lo=12, hi=48):
    """More segments for bigger round parts so heads and pots look smooth; tiny details stay light."""
    want = int(round(r * 110))          # ~ one segment per 6 cm of circumference-ish
    return max(lo, min(hi, max(seg * 2, want)))


def make_glass_material():
    mat = bpy.data.materials.new("Glass")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.72, 0.86, 0.92, 1)
    bsdf.inputs["Alpha"].default_value = 0.22
    bsdf.inputs["Roughness"].default_value = 0.05
    try:
        mat.surface_render_method = "BLENDED"
    except Exception:
        pass
    return mat


def make_material(img):
    mat = bpy.data.materials.new("CarinderiaPalette")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.65
    return mat


# --------------------------------------------------------------------------------------
# Mesh builder: adds primitive parts to one bmesh, each part tagged with a palette color.
# --------------------------------------------------------------------------------------
class Part:
    def __init__(self):
        self.bm = bmesh.new()
        self.col = self.bm.faces.layers.int.new("pal")
        self.deform = self.bm.verts.layers.deform.verify()
        self.bone = 0          # index into BONES; every new part is weighted 100% to it (rigid skinning)
        self.rigged = False
        self.outline = False   # people: add a thin inverted-hull ink outline when the mesh is made

    @staticmethod
    def _mat(loc, rot, scale):
        return Matrix.Translation(Vector(loc)) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1.0))

    def _finish(self, verts, ci, loc, rot, scale):
        bmesh.ops.transform(self.bm, matrix=self._mat(loc, rot, scale), verts=verts)
        for f in {f for v in verts for f in v.link_faces}:
            f[self.col] = ci
        if self.rigged:
            for v in verts:
                dv = v[self.deform]
                dv.clear()
                dv[self.bone] = 1.0
        return verts

    def _add_outline(self, w):
        """Inverted hull: a copy of every part pushed out along its normals, faces flipped, ink coloured.
        With normal back-face culling (Unity's default) only its rim shows, as a cartoon outline."""
        bm = self.bm
        bm.normal_update()
        old = list(bm.verts)
        normals = {v: v.normal.copy() for v in old}
        ret = bmesh.ops.duplicate(bm, geom=old + list(bm.edges) + list(bm.faces))
        for v_old, v_new in ret["vert_map"].items():
            if v_old in normals:
                v_new.co = v_old.co + normals[v_old] * w
        new_faces = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMFace)]
        bmesh.ops.reverse_faces(bm, faces=new_faces)
        for f in new_faces:
            f[self.col] = C["lash"]

    def on(self, bone_name):
        """Following parts are skinned to this bone."""
        self.rigged = True
        self.bone = BONES.index(bone_name)
        return self

    def _round(self, verts, radius):
        """Bevels every edge of a freshly made part (in its own size, before placing it) so corners are round."""
        if radius < ROUND_MIN:
            return verts
        before = set(self.bm.verts) - set(verts)
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(self.bm, geom=list(verts) + edges, offset=radius, offset_type="OFFSET",
                        segments=ROUND_SEG, profile=0.5, affect="EDGES", clamp_overlap=True)
        return [v for v in self.bm.verts if v not in before]

    def box(self, size, loc, ci, rot=(0, 0, 0), rnd=None):
        verts = bmesh.ops.create_cube(self.bm, size=1.0)["verts"]
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=verts)
        r = min(ROUND_MAX, ROUND_FRAC * min(size)) if rnd is None else rnd
        verts = self._round(verts, r)
        return self._finish(verts, ci, loc, rot, (1, 1, 1))

    def cyl(self, r, h, loc, ci, seg=12, r_top=None, rot=(0, 0, 0), caps=True, rnd=None):
        seg = round_segments(seg, max(r, r_top or 0.0))
        if self.outline:
            seg = max(10, min(18, int(round(max(r, r_top or 0.0) * 90))))
        verts = bmesh.ops.create_cone(self.bm, cap_ends=caps, cap_tris=False, segments=seg,
                                      radius1=r, radius2=r if r_top is None else r_top, depth=h)["verts"]
        if caps:   # round the rim of the caps (only the cap edges, so the sides stay one smooth surface)
            rr = min(ROUND_MAX, ROUND_FRAC * min(h, 2 * min(r, r_top if r_top is not None else r))) if rnd is None else rnd
            if rr >= ROUND_MIN:
                before = set(self.bm.verts) - set(verts)
                for f in {f for v in verts for f in v.link_faces}:
                    f.normal_update()
                rim = [e for e in {e for v in verts for e in v.link_edges}
                       if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.dot(e.link_faces[1].normal)) < 0.5]
                if rim:
                    bmesh.ops.bevel(self.bm, geom=rim + list({v for e in rim for v in e.verts}), offset=rr,
                                    offset_type="OFFSET", segments=ROUND_SEG, profile=0.5, affect="EDGES",
                                    clamp_overlap=True)
                    verts = [v for v in self.bm.verts if v not in before]
        return self._finish(verts, ci, loc, rot, (1, 1, 1))

    def sphere(self, r, loc, ci, scale=(1, 1, 1), seg=10, rings=6, half=False, rot=(0, 0, 0)):
        size = r * max(scale)
        seg = round_segments(seg, size, lo=14, hi=40)
        rings = max(rings * 2, seg // 2) if size > 0.04 else max(rings, 8)
        if self.outline:   # people: lighter (they are small on a phone screen; smooth shading hides facets)
            seg = max(10, min(22, int(round(size * 75))))
            rings = max(6, seg // 2)
        verts = bmesh.ops.create_uvsphere(self.bm, u_segments=seg, v_segments=rings, radius=r)["verts"]
        if half:
            below = [v for v in verts if v.co.z < -1e-4]
            bmesh.ops.delete(self.bm, geom=below, context="VERTS")
            verts = [v for v in verts if v.is_valid]
            # close the bottom
            edges = [e for e in self.bm.edges if e.is_boundary and all(v in verts for v in e.verts)]
            if edges:
                bmesh.ops.holes_fill(self.bm, edges=edges, sides=0)
        return self._finish(verts, ci, loc, rot, scale)

    def grid(self, size, n, z, ca, cb):
        """Flat n x n checkerboard of size x size metres at height z (cozy floor tiles)."""
        res = bmesh.ops.create_grid(self.bm, x_segments=n, y_segments=n, size=size / 2.0)
        verts = res["verts"]
        bmesh.ops.translate(self.bm, vec=(0, 0, z), verts=verts)
        step = size / n
        for f in {f for v in verts for f in v.link_faces}:
            c = f.calc_center_median()
            i, j = int((c.x + size / 2) // step), int((c.y + size / 2) // step)
            f[self.col] = ca if (i + j) % 2 == 0 else cb
        return verts

    def hollow(self, verts, wall, inner_depth):
        """Turn a closed box/cylinder into an open container: inset the top, push it down."""
        top = max({f for v in verts for f in v.link_faces}, key=lambda f: f.calc_center_median().z)
        bmesh.ops.inset_region(self.bm, faces=[top], thickness=wall, depth=0.0)
        ret = bmesh.ops.extrude_face_region(self.bm, geom=[top])
        new_verts = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMVert)]
        bmesh.ops.translate(self.bm, vec=(0, 0, -inner_depth), verts=new_verts)
        if top.is_valid:
            bmesh.ops.delete(self.bm, geom=[top], context="FACES_ONLY")
        return verts + new_verts

    def to_object(self, name, mat, parent=None, coll=None):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        uv = self.bm.loops.layers.uv.new("UVMap")
        if self.outline:
            self._add_outline(OUTLINE_W)
        elif OUTLINE_PROPS and getattr(mat, "name", "") != "Glass":
            self._add_outline(OUTLINE_PROP_W)     # props: a slightly thinner line
        for f in self.bm.faces:
            u = swatch_uv(f[self.col])
            for loop in f.loops:
                loop[uv].uv = u
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        me.materials.append(mat)
        ob = bpy.data.objects.new(name, me)
        (coll or bpy.context.scene.collection).objects.link(ob)
        if parent:
            ob.parent = parent
        if self.rigged:
            for bn in BONES:   # vertex groups in BONES order = the deform-layer indices
                ob.vertex_groups.new(name=bn)
        # Smooth shading everywhere; the EdgeSplit below keeps flat faces flat and corners crisp.
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        if SOFT_BEVEL > 0 and not self.outline:   # rounded, toy-like edges on every hard corner (applied on export)
            bv = ob.modifiers.new("Soft", "BEVEL")
            bv.width = SOFT_BEVEL
            bv.segments = 3
            bv.limit_method = "ANGLE"
            bv.angle_limit = math.radians(50)
            bv.use_clamp_overlap = True
        es = ob.modifiers.new("SmoothEdges", "EDGE_SPLIT")
        es.split_angle = math.radians(SMOOTH_ANGLE)
        es.use_edge_sharp = True
        return ob


def text_object(text, size, loc, rot, ci, mat, parent, coll, extrude=0.01):
    curve = bpy.data.curves.new(text, type="FONT")
    curve.body = text
    curve.size = size
    curve.extrude = extrude
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    tmp = bpy.data.objects.new("tmp_text", curve)
    coll.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp)
    bpy.data.curves.remove(curve)
    p = Part()
    p.bm.free()
    p.bm = bmesh.new()
    p.bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    p.col = p.bm.faces.layers.int.new("pal")
    p._finish(list(p.bm.verts), ci, loc, rot, (1, 1, 1))
    return p.to_object("SignText", mat, parent, coll)


# --------------------------------------------------------------------------------------
# Props
# --------------------------------------------------------------------------------------
def leg_splay(p, x, y, h, r_bot, r_top, ci, a=0.07):
    sx, sy = (1 if x > 0 else -1), (1 if y > 0 else -1)
    p.cyl(r_bot, h, (x, y, h / 2), ci, seg=8, r_top=r_top, rot=(sy * a, -sx * a, 0))


def build_kaldero(mat, coll):
    p = Part()
    body = p.cyl(0.25, 0.24, (0, 0, 0.12), C["steel"], seg=16)
    p.hollow(body, 0.012, 0.21)
    p.cyl(0.253, 0.012, (0, 0, 0.06), C["steel_dark"], seg=16, caps=False)        # base band
    for sx in (-1, 1):
        p.box((0.07, 0.035, 0.025), (sx * 0.28, 0, 0.2), C["black"])
        for dy in (-0.012, 0.012):
            p.sphere(0.007, (sx * 0.252, dy, 0.2), C["steel_dark"], seg=6, rings=4)   # rivets
    ob = p.to_object("Kaldero", mat, coll=coll)
    laman = Part()
    laman.cyl(0.236, 0.02, (0, 0, 0.17), C["white"], seg=16)  # white so Unity can tint it per dish
    laman.to_object("Laman", mat, ob, coll)  # tint/swap this in Unity per dish
    return ob


def build_rice_pot(mat, coll):
    p = Part()
    body = p.cyl(0.22, 0.27, (0, 0, 0.135), C["steel"], seg=16)
    p.hollow(body, 0.01, 0.24)
    p.cyl(0.224, 0.025, (0, 0, 0.09), C["steel_dark"], seg=16, caps=False)        # band
    for sx in (-1, 1):
        p.box((0.06, 0.04, 0.03), (sx * 0.245, 0, 0.23), C["black"])
    ob = p.to_object("RicePot", mat, coll=coll)

    rice = Part()
    rice.sphere(0.205, (0, 0, 0.2), C["rice"], scale=(1, 1, 0.35), seg=14, rings=6, half=True)
    rice.to_object("Kanin", mat, ob, coll)

    lid = Part()
    lid.cyl(0.228, 0.045, (0, 0, 0.0225), C["steel"], seg=16, r_top=0.13)
    lid.cyl(0.03, 0.03, (0, 0, 0.06), C["black"], seg=8)
    lid_ob = lid.to_object("Lid", mat, ob, coll)
    lid_ob.location = (0.0, 0.0, 0.27)
    return ob


def build_sandok(mat, coll):
    p = Part()
    p.cyl(0.045, 0.03, (0, 0, 0.015), C["steel"], seg=10, r_top=0.03)
    p.cyl(0.007, 0.32, (0, 0.13, 0.14), C["steel"], seg=6, rot=(math.radians(-55), 0, 0))
    p.box((0.02, 0.06, 0.012), (0, 0.27, 0.235), C["black"], rot=(math.radians(-55), 0, 0))
    return p.to_object("Sandok", mat, coll=coll)


def tray_part():
    p = Part()
    body = p.box((0.5, 0.3, 0.06), (0, 0, 0.03), C["steel"])
    p.hollow(body, 0.01, 0.045)
    return p


def scatter(p, rng, n, size, ci, z, w=0.42, d=0.22, shape="box"):
    for _ in range(n):
        x, y = rng.uniform(-w / 2, w / 2), rng.uniform(-d / 2, d / 2)
        rot = (rng.uniform(0, 3.14), rng.uniform(0, 3.14), rng.uniform(0, 3.14))
        if shape == "box":
            s = size * rng.uniform(0.8, 1.2)
            p.box((s, s * rng.uniform(0.7, 1.1), s * 0.8), (x, y, z), ci, rot=rot)
        elif shape == "leaf":
            p.box((size, size * 0.45, 0.006), (x, y, z + 0.004), ci, rot=(0, 0, rot[2]))
        elif shape == "disc":
            p.cyl(size, 0.012, (x, y, z), ci, seg=8, rot=(rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 0))
        elif shape == "stick":
            p.cyl(size * 0.18, size, (x, y, z), ci, seg=6, rot=(math.pi / 2, 0, rot[2]))


def build_tray(mat, coll, dish=None, seed=1):
    p = tray_part()
    rng = random.Random(seed)
    z = 0.045
    if dish == "adobo":
        p.box((0.47, 0.27, 0.02), (0, 0, 0.035), C["adobo"])
        scatter(p, rng, 14, 0.045, C["pork_cooked"], z)
        scatter(p, rng, 4, 0.04, C["leaf"], z + 0.01, shape="leaf")
    elif dish == "sinigang":
        p.box((0.47, 0.27, 0.025), (0, 0, 0.037), C["sinigang"])
        scatter(p, rng, 6, 0.045, C["pork_light"], z)
        scatter(p, rng, 10, 0.06, C["leaf"], z + 0.008, shape="leaf")
        scatter(p, rng, 5, 0.025, C["white"], z, shape="disc")
        scatter(p, rng, 4, 0.03, C["tomato"], z)
        scatter(p, rng, 4, 0.07, C["green"], z, shape="stick")
    elif dish == "menudo":
        p.box((0.47, 0.27, 0.02), (0, 0, 0.035), C["menudo"])
        scatter(p, rng, 8, 0.04, C["pork_cooked"], z)
        scatter(p, rng, 9, 0.034, C["potato"], z)
        scatter(p, rng, 9, 0.03, C["carrot"], z)
    elif dish == "pinakbet":
        p.box((0.47, 0.27, 0.018), (0, 0, 0.034), C["pinakbet"])
        scatter(p, rng, 9, 0.045, C["kalabasa"], z)
        scatter(p, rng, 6, 0.028, C["eggplant"], z, shape="disc")
        scatter(p, rng, 6, 0.06, C["green"], z, shape="stick")
        scatter(p, rng, 5, 0.025, C["leaf"], z, shape="disc")
        scatter(p, rng, 4, 0.035, C["pork_cooked"], z)
    name = "Tray" if dish is None else "Tray_" + dish.capitalize()
    return p.to_object(name, mat, coll=coll)


def build_plate(mat, coll):
    p = Part()
    p.cyl(0.08, 0.018, (0, 0, 0.009), C["white"], seg=16, r_top=0.12)
    p.sphere(0.07, (0, 0.0, 0.018), C["rice"], scale=(1, 1, 0.65), seg=12, rings=6, half=True)
    return p.to_object("Plato_Kanin", mat, coll=coll)


def build_monobloc_chair(mat, coll):
    p = Part()
    ci = C["monobloc"]
    p.box((0.44, 0.42, 0.035), (0, 0, 0.44), ci)
    for x in (-0.2, 0.2):
        for y in (-0.19, 0.19):
            leg_splay(p, x, y, 0.44, 0.022, 0.034, ci)
    p.box((0.42, 0.03, 0.36), (0, 0.21, 0.64), ci, rot=(-0.15, 0, 0))
    p.box((0.46, 0.05, 0.05), (0, 0.24, 0.83), ci, rot=(-0.15, 0, 0))
    for x in (-0.12, 0.0, 0.12):   # back vent slots
        p.box((0.06, 0.035, 0.16), (x, 0.205, 0.66), C["steel"], rot=(-0.15, 0, 0))
    for sx in (-1, 1):
        p.box((0.04, 0.36, 0.03), (sx * 0.23, 0.01, 0.63), ci)
        p.box((0.04, 0.04, 0.18), (sx * 0.23, -0.16, 0.53), ci)
    return p.to_object("MonoblocChair", mat, coll=coll)


def build_monobloc_table(mat, coll):
    p = Part()
    ci = C["monobloc"]
    p.box((0.8, 0.8, 0.035), (0, 0, 0.72), ci)
    p.box((0.72, 0.72, 0.06), (0, 0, 0.675), ci)
    for x in (-0.34, 0.34):
        for y in (-0.34, 0.34):
            leg_splay(p, x, y, 0.67, 0.026, 0.04, ci, a=0.05)
    top = 0.7375
    p.box((0.2, 0.12, 0.012), (0, 0.02, top + 0.006), C["wood"])                       # little tray
    p.cyl(0.022, 0.12, (-0.06, 0.02, top + 0.072), C["soy"], seg=10)                    # toyo
    p.cyl(0.009, 0.03, (-0.06, 0.02, top + 0.147), C["red"], seg=8)
    p.cyl(0.022, 0.12, (0.0, 0.02, top + 0.072), C["cream_white"], seg=10)              # suka
    p.cyl(0.009, 0.03, (0.0, 0.02, top + 0.147), C["blue"], seg=8)
    p.cyl(0.018, 0.06, (0.06, 0.02, top + 0.042), C["leaf_light"], seg=10)              # toothpick jar
    for i in range(5):
        p.cyl(0.0025, 0.05, (0.06 + (i - 2) * 0.006, 0.02, top + 0.09), C["wood"], seg=4, rnd=0)
    p.box((0.1, 0.05, 0.08), (0.0, -0.1, top + 0.04), C["white"])                     # napkin holder
    for i in range(3):
        p.sphere(0.016, (-0.1 + i * 0.03, -0.12, top + 0.016), C["leaf_dark"], seg=8, rings=6)   # calamansi
    return p.to_object("MonoblocTable", mat, coll=coll)


def build_gas_stove(mat, coll):
    p = Part()
    p.box((0.95, 0.42, 0.1), (0, 0, 0.06), C["steel_dark"])
    p.box((0.95, 0.42, 0.01), (0, 0, 0.115), C["black"])
    for x in (-0.25, 0.25):
        p.cyl(0.08, 0.02, (x, 0.02, 0.13), C["black"], seg=12)
        p.cyl(0.04, 0.015, (x, 0.02, 0.145), C["steel_dark"], seg=10)
        for a in range(4):
            ang = a * math.pi / 2
            p.box((0.09, 0.018, 0.02), (x + math.cos(ang) * 0.08, 0.02 + math.sin(ang) * 0.08, 0.15),
                  C["black"], rot=(0, 0, ang))
        p.cyl(0.022, 0.025, (x, -0.22, 0.06), C["black"], seg=8, rot=(math.pi / 2, 0, 0))
        p.box((0.006, 0.01, 0.018), (x, -0.236, 0.07), C["white"], rnd=0)                 # knob marker
        p.cyl(0.11, 0.008, (x, 0.02, 0.122), C["steel_dark"], seg=16, caps=False)         # drip ring
    for x in (-0.42, 0.42):
        for y in (-0.15, 0.15):
            p.box((0.04, 0.04, 0.012), (x, y, 0.006), C["black"])
    p.box((0.16, 0.006, 0.035), (0, -0.212, 0.06), C["red"], rnd=0.004)                   # brand plate
    return p.to_object("GasStove", mat, coll=coll)


def build_lpg_tank(mat, coll):
    p = Part()
    p.cyl(0.14, 0.06, (0, 0, 0.03), C["steel_dark"], seg=12)
    p.cyl(0.15, 0.42, (0, 0, 0.27), C["lpg_orange"], seg=14)
    p.cyl(0.15, 0.07, (0, 0, 0.515), C["lpg_orange"], seg=14, r_top=0.07)
    p.cyl(0.085, 0.08, (0, 0, 0.59), C["lpg_orange"], seg=10, caps=True)
    p.cyl(0.02, 0.05, (0, 0, 0.6), C["steel"], seg=6)
    p.cyl(0.152, 0.07, (0, 0, 0.3), C["cream_white"], seg=14, caps=False)               # label band
    p.cyl(0.1, 0.06, (0, 0, 0.66), C["steel_dark"], seg=12, caps=False)                  # carry collar
    p.box((0.05, 0.03, 0.012), (0.02, 0, 0.64), C["red"])                                # valve lever
    return p.to_object("LPGTank", mat, coll=coll)


def build_electric_fan(mat, coll):
    p = Part()
    p.cyl(0.18, 0.05, (0, 0, 0.025), C["blue"], seg=14)
    p.cyl(0.02, 0.9, (0, 0, 0.5), C["white"], seg=8)
    p.cyl(0.065, 0.14, (0, 0.06, 1.0), C["white"], seg=10, rot=(math.pi / 2, 0, 0))
    p.cyl(0.23, 0.025, (0, -0.04, 1.0), C["white"], seg=16, rot=(math.pi / 2, 0, 0), caps=False)
    p.cyl(0.23, 0.025, (0, -0.12, 1.0), C["white"], seg=16, rot=(math.pi / 2, 0, 0), caps=False)
    ob = p.to_object("ElectricFan", mat, coll=coll)

    blades = Part()
    blades.cyl(0.04, 0.04, (0, 0, 0), C["blue"], seg=10, rot=(math.pi / 2, 0, 0))
    for i in range(3):
        a = i * 2 * math.pi / 3
        blades.box((0.08, 0.008, 0.17), (math.sin(a) * 0.11, 0, math.cos(a) * 0.11), C["blue"], rot=(0, a, 0))
    b_ob = blades.to_object("FanBlades", mat, ob, coll)  # spin this around its local Y axis
    b_ob.location = (0.0, -0.08, 1.0)
    return ob


def build_display_counter(mat, coll):
    p = Part()
    p.box((3.0, 0.6, 0.9), (0, 0, 0.45), C["wood"])
    p.box((3.1, 0.66, 0.04), (0, 0, 0.92), C["wood_dark"])
    p.box((3.0, 0.012, 0.12), (0, -0.305, 0.72), C["paint_green"])
    for i in range(1, 6):                                                               # plank seams
        p.box((0.012, 0.01, 0.56), (-1.5 + i * 0.5, -0.304, 0.36), C["wood_dark"], rnd=0)
    p.box((3.02, 0.04, 0.08), (0, -0.29, 0.04), C["wood_dark"])                        # kick plate
    for x in (-1.1, -0.37, 0.37, 1.1):                                                  # price tags
        p.box((0.16, 0.012, 0.1), (x, -0.335, 0.86), C["white"], rot=(0.25, 0, 0))
        p.box((0.16, 0.014, 0.025), (x, -0.336, 0.9), C["red"], rot=(0.25, 0, 0))
    p.cyl(0.015, 2.9, (0, -0.36, 0.98), C["steel"], seg=10, rot=(0, math.pi / 2, 0))   # handrail
    for x in (-1.3, 1.3):
        p.box((0.025, 0.06, 0.025), (x, -0.335, 0.97), C["steel"])
    # Open top (no roof, posts or glass): in the counter view nothing sits between the camera and the
    # customers' faces, and the food on the trays is in plain view. Just a low red-and-cream rim.
    p.box((3.0, 0.03, 0.05), (0, -0.25, 1.0), C["awning_red"])                          # front rim
    p.box((3.0, 0.032, 0.02), (0, -0.252, 1.035), C["cream_white"])
    ob = p.to_object("DisplayCounter", mat, coll=coll)
    return ob


def build_stall(mat, coll):
    p = Part()
    p.box((8, 8, 0.12), (0, 0, 0.06), C["concrete"])
    p.box((8, 0.15, 3), (0, 3.925, 1.5), C["wall_cream"])
    for sx in (-1, 1):
        p.box((0.15, 8, 3), (sx * 3.925, 0, 1.5), C["wall_cream"])
        p.box((0.21, 7.96, 0.9), (sx * 3.925, 0, 0.45 + 0.12), C["paint_green"])
        p.box((0.18, 0.18, 3), (sx * 3.9, -3.9, 1.5), C["paint_green"])
    p.box((7.62, 0.21, 0.9), (0, 3.925, 0.45 + 0.12), C["paint_green"])
    p.grid(7.7, 16, 0.122, C["floor_cream"], C["floor_tan"])                      # checkered tiles
    # Striped trim along the top of the walls and the front beam (cozy shop look)
    n = 16
    for i in range(n):
        col = C["awning_red"] if i % 2 == 0 else C["cream_white"]
        x = -4 + (i + 0.5) * 8 / n
        p.box((8 / n, 0.22, 0.32), (x, 3.92, 2.84), col)                          # back wall
        p.box((8 / n, 0.22, 0.28), (x, -3.9, 2.88), col)                          # front beam
        for sx in (-1, 1):
            p.box((0.22, 8 / n, 0.32), (sx * 3.92, x, 2.84), col)                 # side walls
    # Menu board on the back wall (chalkboard in a wooden frame) with "dish lines"
    p.box((1.6, 0.05, 0.9), (-1.6, 3.83, 2.05), C["wood_dark"])
    p.box((1.45, 0.04, 0.76), (-1.6, 3.8, 2.05), C["leaf_dark"])
    for i in range(5):
        p.box((0.8, 0.02, 0.035), (-1.82, 3.78, 2.3 - i * 0.12), C["cream_white"], rnd=0.008)
        p.box((0.22, 0.02, 0.035), (-1.08, 3.78, 2.3 - i * 0.12), C["butter"], rnd=0.008)
    # Wall clock
    p.cyl(0.17, 0.05, (1.9, 3.83, 2.25), C["white"], seg=20, rot=(math.pi / 2, 0, 0))
    p.cyl(0.18, 0.03, (1.9, 3.84, 2.25), C["red"], seg=20, rot=(math.pi / 2, 0, 0), caps=False)
    p.box((0.015, 0.01, 0.1), (1.9, 3.8, 2.29), C["black"], rnd=0)
    p.box((0.08, 0.01, 0.015), (1.93, 3.8, 2.25), C["black"], rnd=0)
    # Shelf with jars on the left side wall, above the green wainscot
    p.box((0.22, 1.6, 0.04), (-3.74, 1.0, 1.65), C["wood"])
    for i, col in enumerate(("chili", "butter", "leaf_light", "soy", "peach", "cream_white", "chili")):
        y = 0.35 + i * 0.22
        p.cyl(0.055, 0.14, (-3.74, y, 1.74), C[col], seg=12)
        p.cyl(0.058, 0.025, (-3.74, y, 1.82), C["steel_dark"], seg=12)                  # lids
    # String lights along the front beam
    for i in range(24):
        x = -3.7 + i * (7.4 / 23)
        sag = 0.1 * math.sin(math.pi * ((i % 6) / 5.0))
        p.sphere(0.035, (x, -3.95, 2.66 - sag), (C["butter"], C["peach"], C["mint"], C["sky"])[i % 4], seg=10, rings=6)
    # Trash bin by the left front post
    p.cyl(0.17, 0.5, (-3.45, -3.35, 0.37), C["leaf_dark"], seg=16, r_top=0.19)
    p.cyl(0.2, 0.04, (-3.45, -3.35, 0.64), C["leaf_dark"], seg=16)
    ob = p.to_object("CarinderiaStall", mat, coll=coll)

    roof = Part()
    tilt = (0.08, 0, 0)
    roof.box((8.6, 8.8, 0.05), (0, 0, 0), C["galvanized"], rot=tilt)
    for i in range(15):
        x = -4.2 + i * 0.6
        roof.box((0.05, 8.8, 0.035), (x, 0, 0.04), C["galvanized"] if i % 4 else C["rust"], rot=tilt)
    r_ob = roof.to_object("Roof", mat, ob, coll)  # hide this in Unity if it blocks the camera
    r_ob.location = (0, 0, 3.2)

    sign = Part()
    sign.box((4.6, 0.04, 0.75), (0, 0, 0), C["tarp_yellow"])
    s_ob = sign.to_object("TarpSign", mat, ob, coll)
    s_ob.location = (0, -4.02, 2.4)
    text_object("CARINDERIA NI INAY", 0.34, (0, -0.03, 0), (math.pi / 2, 0, 0), C["sign_red"], mat, s_ob, coll)
    return ob


def build_work_table(mat, coll):
    p = Part()
    p.box((1.6, 0.65, 0.05), (0, 0, 0.775), C["steel"])
    p.box((1.5, 0.55, 0.03), (0, 0, 0.25), C["wood_dark"])
    for x in (-0.75, 0.75):
        for y in (-0.28, 0.28):
            p.box((0.05, 0.05, 0.75), (x, y, 0.375), C["steel_dark"])
    return p.to_object("WorkTable", mat, coll=coll)


def build_kariton(mat, coll):
    p = Part()
    p.box((1.4, 0.8, 0.5), (0, 0, 0.75), C["wood"])
    p.box((1.5, 0.9, 0.04), (0, 0, 1.02), C["wood_dark"])
    p.box((1.3, 0.012, 0.3), (0, -0.405, 0.75), C["paint_green"])
    for sy in (-1, 1):
        p.cyl(0.3, 0.06, (0.25, sy * 0.45, 0.3), C["black"], seg=14, rot=(math.pi / 2, 0, 0))
        p.cyl(0.08, 0.07, (0.25, sy * 0.45, 0.3), C["steel"], seg=8, rot=(math.pi / 2, 0, 0))
        p.box((0.05, 0.05, 0.5), (-0.62, sy * 0.33, 0.25), C["wood_dark"])
        p.box((0.6, 0.04, 0.04), (1.0, sy * 0.3, 0.9), C["wood_dark"])
    for x in (-0.7, 0.7):
        for y in (-0.42, 0.42):
            p.box((0.03, 0.03, 1.0), (x, y, 1.54), C["steel"])
    for i in range(5):
        p.box((0.34, 1.1, 0.04), (-0.68 + i * 0.34, 0, 2.06), C["red"] if i % 2 == 0 else C["white"])
    return p.to_object("Kariton", mat, coll=coll)



# --------------------------------------------------------------------------------------
# Customers: one base body + outfit variations. Origin at the feet, facing -Y.
# --------------------------------------------------------------------------------------
# Chibi proportions: big round head, short bean-shaped body. Standing origin at the feet.
HEAD_R = 0.30          # head radius (big chibi head)
HEAD_Z = 1.16          # head centre (standing)
TORSO_C = 0.66         # body centre (standing)
TORSO_H = 0.40         # body height
SEAT_DROP = 0.02       # seated: body sits this much lower (chibi legs are short already)

# Shared skeleton for every person (Unity plays the same clips on all of them).
BONES = ["Hips", "Spine", "Head", "Arm.L", "Arm.R", "Thigh.L", "Shin.L", "Thigh.R", "Shin.R"]
BONE_DEF = {  # name: (head, tail, parent)
    "Hips":    ((0, 0, 0.46), (0, 0, 0.56), None),
    "Spine":   ((0, 0, 0.56), (0, 0, 0.86), "Hips"),
    "Head":    ((0, 0, 0.86), (0, 0, 1.38), "Spine"),
    "Arm.L":   ((0.23, 0, 0.82), (0.27, 0, 0.50), "Spine"),
    "Arm.R":   ((-0.23, 0, 0.82), (-0.27, 0, 0.50), "Spine"),
    "Thigh.L": ((0.09, 0, 0.48), (0.09, 0, 0.27), "Hips"),
    "Shin.L":  ((0.09, 0, 0.27), (0.09, 0, 0.0), "Thigh.L"),
    "Thigh.R": ((-0.09, 0, 0.48), (-0.09, 0, 0.27), "Hips"),
    "Shin.R":  ((-0.09, 0, 0.27), (-0.09, 0, 0.0), "Thigh.R"),
}


# ---- Semi-chibi people (approved prototype style: Tools/Blender/proto_person.py) ----
PROTO_HR, PROTO_HZ = 0.235, 1.35   # prototype head; scaled onto the game's HEAD_R / head centre


class _HeadSpace:
    """Wraps a Part so prototype head/hair code (built around PROTO_HZ at PROTO_HR) lands on a game head."""

    def __init__(self, p, hz):
        self.p, self.hz, self.s = p, hz, HEAD_R / PROTO_HR

    def _loc(self, loc):
        x, y, z = loc
        return (x * self.s, y * self.s, (z - PROTO_HZ) * self.s + self.hz)

    def sphere(self, r, loc, ci, **kw):
        return self.p.sphere(r * self.s, self._loc(loc), ci, **kw)

    def box(self, size, loc, ci, rnd=None, **kw):
        return self.p.box(tuple(v * self.s for v in size), self._loc(loc), ci,
                          rnd=None if rnd is None else rnd * self.s, **kw)


def _euler_axes(x, y, z):
    return Matrix((x.normalized(), y.normalized(), z.normalized())).transposed().to_euler("XYZ")


def _lock(h, root, direction, normal, length, width, thick, ci, curl=0.0):
    """One tapered hair lock (fat root blob + thinner tip blob), in prototype head space."""
    d = direction.normalized()
    n = (normal - d * normal.dot(d)).normalized()
    s = d.cross(n).normalized()
    mid = root + d * (length * 0.32)
    h.sphere(1.0, tuple(mid), ci, scale=(width, thick, length * 0.42), seg=12, rings=10, rot=_euler_axes(s, n, d))
    td = (d + n * curl).normalized()
    tip = root + d * (length * 0.62) + n * (curl * length * 0.15)
    h.sphere(1.0, tuple(tip), ci, scale=(width * 0.62, thick * 0.8, length * 0.36), seg=10, rings=8,
             rot=_euler_axes(td.cross(n).normalized(), n, td))


EYE_SPACING = {"bead": 0.085, "dot": 0.09, "happy": 0.084, "sleepy": 0.08, "round": 0.082, "sparkle": 0.082, "lashes": 0.082}


def _eye(h, style, sx, ex, ez, fy, iris, skin):
    """One eye in prototype head space. Each person gets a different style so faces read apart at a glance."""
    ink = C["lash"]
    if style == "happy":       # closed, smiling ^ arcs
        for k in (-1, 1):
            h.box((0.046, 0.016, 0.016), (ex + k * 0.019, fy - 0.004, ez - 0.004), ink, rot=(0, k * -0.55, 0), rnd=0.007)
        return
    if style == "dot":         # tiny friendly dots
        h.sphere(0.02, (ex, fy - 0.002, ez - 0.006), ink, scale=(0.85, 0.45, 1.15), seg=12, rings=8)
        h.sphere(0.006, (ex - sx * 0.005, fy - 0.01, ez + 0.003), C["white"], seg=8, rings=6)
        return
    if style == "bead":        # small dark ovals with one shine, no lashes
        h.sphere(0.03, (ex, fy - 0.001, ez - 0.01), ink, scale=(0.85, 0.42, 1.2), seg=14, rings=10)
        h.sphere(0.022, (ex, fy - 0.006, ez - 0.016), C[iris], scale=(0.8, 0.4, 0.9), seg=12, rings=8)
        h.sphere(0.009, (ex - sx * 0.008, fy - 0.014, ez + 0.006), C["white"], seg=8, rings=6)
        return
    big = {"sparkle": 1.0, "lashes": 1.0, "round": 0.85, "sleepy": 0.9}[style]
    o = sx * -0.004
    h.sphere(0.05 * big, (ex, fy + 0.006, ez), C["white"], scale=(1.0, 0.42, 1.1), seg=18, rings=14)
    h.sphere(0.042 * big, (ex + o, fy - 0.004, ez - 0.004), ink, scale=(0.92, 0.42, 1.12), seg=18, rings=14)
    h.sphere(0.034 * big, (ex + o, fy - 0.01, ez - 0.014 * big), C[iris], scale=(0.92, 0.4, 0.95), seg=16, rings=12)
    h.sphere(0.016 * big, (ex + o, fy - 0.016, ez + 0.002), ink, scale=(0.9, 0.5, 1.1), seg=10, rings=8)
    h.sphere(0.012 * big, (ex - sx * 0.014 * big, fy - 0.022, ez + 0.02 * big), C["white"], seg=10, rings=8)
    if style != "round":
        h.sphere(0.005, (ex + sx * 0.012, fy - 0.022, ez - 0.022), C["white"], seg=8, rings=6)
    if style == "sleepy":      # relaxed half-closed lids
        h.sphere(0.054, (ex, fy - 0.004, ez + 0.002), skin, scale=(1.02, 0.5, 1.12), seg=18, rings=10, half=True)
        h.box((0.106, 0.02, 0.014), (ex, fy - 0.022, ez + 0.002), ink, rot=(0, sx * -0.08, 0), rnd=0.006)
        return
    if style == "round":       # thin upper lash line only
        h.box((0.09, 0.016, 0.012), (ex, fy - 0.01, ez + 0.042), ink, rot=(0.25, sx * 0.1, 0), rnd=0.006)
        return
    h.box((0.104, 0.022, 0.016), (ex, fy - 0.012, ez + 0.048), ink, rot=(0.25, sx * 0.12, 0), rnd=0.007)
    h.box((0.026, 0.016, 0.012), (ex + sx * 0.05, fy - 0.006, ez + 0.04), ink, rot=(0.2, sx * 0.6, 0), rnd=0.005)
    if style == "lashes":      # extra lashes + a lower lash
        h.box((0.022, 0.014, 0.011), (ex + sx * 0.058, fy - 0.004, ez + 0.022), ink, rot=(0.2, sx * 0.95, 0), rnd=0.005)
        h.box((0.05, 0.012, 0.009), (ex + sx * 0.022, fy - 0.006, ez - 0.05), ink, rot=(0, sx * -0.25, 0), rnd=0.004)


def chibi_head(p, skin, hair, hz, style, iris, headphones=False, hat=False, eyes="sparkle"):
    """Semi-chibi head: big glossy eyes, small smile, smooth sculpted hair with side-swept bangs. All on the Head bone."""
    p.on("Head")
    h = _HeadSpace(p, hz)
    HR, HZ = PROTO_HR, PROTO_HZ
    h.sphere(HR, (0, 0, HZ), skin, scale=(0.96, 0.98, 1.02), seg=32, rings=22)
    fy = -HR * 0.9
    for sx in (-1, 1):
        ex, ez = sx * EYE_SPACING.get(eyes, 0.082), HZ - 0.02
        if eyes:   # None: eyes are built as separate swappable meshes (staff faces, build_staff_faces.py)
            _eye(h, eyes, sx, ex, ez, fy, iris, skin)
        h.box((0.05, 0.014, 0.011), (ex + sx * 0.004, fy - 0.006, ez + 0.1), hair, rot=(0, sx * 0.16, 0), rnd=0.005)  # brow
        h.sphere(0.034, (sx * 0.135, -HR * 0.72, HZ - 0.075), C["blush"], scale=(1, 0.25, 0.6), seg=10, rings=8)
        h.sphere(0.034, (sx * HR * 0.95, 0.01, HZ - 0.01), skin, scale=(0.4, 0.72, 1.0), seg=12, rings=8)
        h.sphere(0.016, (sx * HR * 0.97, 0.006, HZ - 0.01), C["blush"], scale=(0.35, 0.6, 0.85), seg=8, rings=6)
    h.sphere(0.024, (0, -HR * 0.955, HZ - 0.105), C["cocoa"], scale=(1.0, 0.25, 0.42), seg=14, rings=8, half=True,
             rot=(math.pi, 0, 0))                                                                      # smile
    if style == "none":
        return

    c = Vector((0, 0.025, HZ + 0.035))
    R = HR * 1.1
    h.sphere(R, tuple(c), hair, scale=(1.03, 1.0, 0.98), seg=40, rings=24, half=True, rot=(-0.42, 0, 0))   # main mass
    h.sphere(HR * 0.99, (0, 0.075, HZ - 0.05), hair, scale=(1.03, 0.85, 1.0), seg=32, rings=20)          # back / nape

    def shell(theta, phi, lift=0.0):
        d = Vector((math.sin(phi) * math.sin(theta) * 1.03, -math.sin(phi) * math.cos(theta), math.cos(phi) * 0.98))
        return c + d * (R + lift), d.normalized()

    if style == "curly":   # soft round curls instead of swoops
        for k in range(9):
            t = -1.15 + k * 0.29
            pos, _ = shell(t, 0.95 if k % 2 else 0.8, -0.01)
            h.sphere(0.05, tuple(pos), hair, seg=14, rings=10)
        for k in range(0 if hat else 7):
            pos, _ = shell(k * 0.9, 0.35, -0.01)
            h.sphere(0.055, tuple(pos), hair, seg=14, rings=10)
    elif not hat:          # big bang swoops from a side part, hanging over the forehead (hats cover them)
        for t0, t1, w, l in ((0.62, 0.05, 0.13, 1.2), (0.3, -0.38, 0.13, 1.2), (-0.05, -0.75, 0.12, 1.15),
                             (-0.45, -1.05, 0.1, 1.05)):
            root, nrm = shell(t0, 0.9 if hat else 0.55, -0.01 if hat else -0.005)   # under a hat: start below the brim
            tip, _ = shell(t1, 1.22, 0.012)
            dv = tip - root
            _lock(h, root, dv, nrm, dv.length * l, w, 0.045, hair, curl=0.35)
        if not hat:
            part, nrm = shell(0.75, 0.3, -0.02)
            _lock(h, part, Vector((0.6, 0.2, -0.3)), nrm, 0.16, 0.09, 0.04, hair, curl=0.3)
    side = {"bob": 0.3, "long": 0.36}.get(style, 0.17)
    for sx in (-1, 1):   # side locks framing the cheeks
        root, nrm = shell(sx * 1.25, 0.95, -0.015)
        _lock(h, root, Vector((sx * 0.1, -0.2, -1)), nrm, side, 0.065 if side > 0.2 else 0.06, 0.035, hair, curl=0.15)
    if not hat:
        tuft, nrm = shell(0.3, 0.1, -0.01)
        _lock(h, tuft, Vector((0.2, 0.6, 0.7)), nrm, 0.09, 0.035, 0.022, hair, curl=0.7)
    if style == "bun":
        h.sphere(0.075, (0, 0.17, HZ + 0.2), hair, seg=20, rings=14)
        h.sphere(0.03, (0, 0.13, HZ + 0.16), C["red"], scale=(1.4, 1, 0.7), seg=12, rings=8)         # hair tie
    elif style == "bob":
        h.sphere(HR * 1.05, (0, 0.09, HZ - 0.07), hair, scale=(1.08, 0.88, 0.85), seg=32, rings=20)
    elif style == "long":
        h.sphere(HR * 1.0, (0, 0.13, HZ - 0.2), hair, scale=(1.0, 0.55, 1.3), seg=28, rings=18)
    if headphones:
        k = HEAD_R * 1.16
        for i in range(9):
            ang = -1.3 + i * 0.325
            p.box((0.05, 0.045, 0.045), (math.sin(ang) * k, 0.02, hz + 0.05 + math.cos(ang) * k), C["headphone"],
                  rot=(0, ang, 0), rnd=0.016)
        for sx in (-1, 1):
            p.cyl(0.07, 0.07, (sx * HEAD_R * 1.08, 0.02, hz - 0.01), C["headphone"], seg=20, rot=(0, math.pi / 2, 0))
            p.cyl(0.05, 0.075, (sx * HEAD_R * 1.08, 0.02, hz - 0.01), C["cream_white"], seg=20, rot=(0, math.pi / 2, 0))


def person(p, skin, shirt, pants, hair, skirt=None, hair_style="short", seated=False, iris="iris_brown", headphones=False, hat=False,
           eyes="sparkle"):
    """Semi-chibi person with smooth limbs and a thin ink outline. Standing: origin at the feet, facing -Y.
    Seated: origin at the chair's floor point, hands resting on a table top at ~0.75 m. Returns the seated drop d."""
    p.outline = True
    d = SEAT_DROP if seated else 0.0
    shoe = C["shoe"]
    leg = pants if skirt is None else skin
    lr = 0.072 if skirt is None else 0.052
    if not seated:
        for sx, side in ((1, "L"), (-1, "R")):
            x = sx * 0.09
            p.on("Thigh." + side).cyl(lr, 0.25, (x, 0, 0.375), leg, seg=20, r_top=lr * 1.15)
            p.on("Shin." + side).sphere(lr * 1.05, (x, 0, 0.27), leg, scale=(1, 1, 1.25), seg=16, rings=10)   # knee
            p.cyl(lr * 0.92, 0.2, (x, 0, 0.17), leg, seg=20, r_top=lr)
            if skirt is None:
                p.cyl(lr * 1.08, 0.03, (x, 0, 0.09), pants, seg=20)                                     # rolled cuff
            p.sphere(0.075, (x, -0.04, 0.06), shoe, scale=(0.9, 1.5, 0.75), seg=20, rings=12)           # sneaker
            p.sphere(0.078, (x, -0.04, 0.028), C["cream_white"], scale=(0.92, 1.55, 0.36), seg=20, rings=10)   # sole
        if skirt is not None:
            p.on("Hips").cyl(0.24, 0.28, (0, 0, 0.5), skirt, seg=28, r_top=0.195)
            p.cyl(0.245, 0.03, (0, 0, 0.37), skirt, seg=28)                                             # hem
        else:
            p.on("Hips").cyl(0.2, 0.1, (0, 0, 0.5), pants, seg=28, r_top=0.198)
    else:
        for sx in (-1, 1):
            x = sx * 0.09
            p.cyl(lr * 1.1, 0.4, (x, -0.15, 0.52), leg, seg=20, rot=(math.pi / 2, 0, 0))               # thighs on the seat
            p.sphere(lr * 1.15, (x, -0.33, 0.5), leg, seg=16, rings=10)                                 # knee
            p.cyl(lr * 0.95, 0.42, (x, -0.33, 0.27), leg, seg=20)                                      # shins
            p.sphere(0.075, (x, -0.38, 0.06), shoe, scale=(0.9, 1.5, 0.75), seg=20, rings=12)
            p.sphere(0.078, (x, -0.38, 0.028), C["cream_white"], scale=(0.92, 1.55, 0.36), seg=20, rings=10)
        if skirt is not None:
            p.box((0.42, 0.44, 0.14), (0, -0.12, 0.57), skirt, rnd=0.06)

    tz = TORSO_C - d
    p.on("Spine").cyl(0.2, TORSO_H * 0.92, (0, 0, tz - 0.01), shirt, seg=28, r_top=0.182)               # torso
    p.sphere(0.19, (0, 0, tz + TORSO_H / 2 - 0.03), shirt, scale=(1.05, 0.85, 0.42), seg=28, rings=14)  # shoulders
    p.cyl(0.075, 0.03, (0, 0, tz + TORSO_H / 2 + 0.005), shirt, seg=20, caps=False)                     # collar
    if skirt is None:
        p.cyl(0.204, 0.035, (0, 0, tz - TORSO_H / 2 + 0.03), C["cocoa"], seg=28, caps=False)            # belt
        p.box((0.045, 0.02, 0.032), (0, -0.205, tz - TORSO_H / 2 + 0.03), C["butter"], rnd=0.006)       # buckle
    for i in range(2):                                                                                   # buttons
        p.sphere(0.011, (0, -0.19 + i * 0.006, tz + 0.08 - i * 0.1), C["cream_white"], seg=8, rings=6)
    sh = tz + TORSO_H / 2 - 0.05        # shoulder joint height
    for sx, side in ((1, "L"), (-1, "R")):
        x = sx * 0.215
        if not seated:
            p.on("Arm." + side).sphere(0.072, (x, 0, sh), shirt, seg=18, rings=12)
            p.cyl(0.068, 0.11, (x + sx * 0.01, 0, sh - 0.06), shirt, seg=20, r_top=0.072, rot=(0, sx * 0.12, 0))     # sleeve
            p.sphere(0.068, (x + sx * 0.016, 0, sh - 0.115), shirt, scale=(1, 1, 0.45), seg=18, rings=10)            # hem
            p.cyl(0.04, 0.16, (x + sx * 0.03, -0.004, sh - 0.2), skin, seg=18, r_top=0.047, rot=(0, sx * 0.12, 0))   # arm
            p.sphere(0.052, (x + sx * 0.042, -0.012, sh - 0.3), skin, scale=(0.8, 0.95, 1.1), seg=16, rings=12)      # hand
            p.sphere(0.02, (x + sx * 0.014, -0.05, sh - 0.28), skin, scale=(0.9, 0.9, 1.4), seg=10, rings=8, rot=(0.4, 0, sx * 0.5))
        else:
            p.sphere(0.072, (x, 0, sh), shirt, seg=18, rings=12)
            p.cyl(0.066, 0.3, (sx * 0.215, -0.15, tz + 0.03), shirt, seg=20, rot=(-1.1, 0, 0))
            p.sphere(0.052, (sx * 0.205, -0.32, 0.78), skin, scale=(0.85, 1.1, 0.8), seg=16, rings=12)
    chibi_head(p, skin, hair, HEAD_Z - d, hair_style, iris, headphones, hat, eyes)
    return d


def build_customer_worker(mat, coll, seated=False):
    p = Part()
    d = person(p, C["skin_tan"], C["gray_shirt"], C["denim"], C["hair_black"], seated=seated, iris="iris_brown", hat=True, eyes="bead")
    tz, hz = TORSO_C - d, HEAD_Z - d
    p.on("Spine").cyl(0.222, 0.26, (0, 0, tz + 0.03), C["vest_orange"], seg=16, r_top=0.195)    # safety vest
    p.cyl(0.224, 0.04, (0, 0, tz + 0.0), C["butter"], seg=16)                                  # reflective band
    p.on("Head").sphere(HEAD_R * 1.24, (0, 0.03, hz + 0.08), C["hardhat"], scale=(1.08, 1.06, 0.84), seg=20, rings=10, half=True)
    p.cyl(HEAD_R * 1.36, 0.03, (0, -0.02, hz + 0.08), C["hardhat"], seg=28)
    return p.to_object("Customer_Worker" + ("_Seated" if seated else ""), mat, coll=coll)


def build_customer_student(mat, coll, seated=False):
    p = Part()
    d = person(p, C["skin_light"], C["mustard"], C["navy"], C["hair_orange"], seated=seated, iris="iris_blue", headphones=True, eyes="round")
    tz = TORSO_C - d
    p.on("Spine").box((0.32, 0.14, 0.34), (0, 0.25, tz + 0.04), C["sky"])                     # backpack
    for sx in (-1, 1):
        p.box((0.035, 0.03, 0.34), (sx * 0.12, -0.2, tz + 0.03), C["sky"])
    return p.to_object("Customer_Student" + ("_Seated" if seated else ""), mat, coll=coll)


def build_customer_tita(mat, coll, seated=False):
    p = Part()
    d = person(p, C["skin_mid"], C["coral"], C["pink"], C["hair_choco"], skirt=C["teal"], hair_style="bun", seated=seated, iris="iris_brown", eyes="happy")
    if seated:
        p.box((0.16, 0.08, 0.13), (0.33, 0.05, 0.62), C["red"])                               # bag beside her
    else:
        p.on("Arm.L").box((0.16, 0.08, 0.13), (0.33, 0, 0.42), C["red"])                       # handbag
        p.box((0.02, 0.02, 0.22), (0.30, 0, 0.55), C["red"], rot=(0, 0.3, 0))
    return p.to_object("Customer_Tita" + ("_Seated" if seated else ""), mat, coll=coll)


def build_customer_office(mat, coll, seated=False):
    p = Part()
    d = person(p, C["skin_light"], C["blue"], C["khaki"], C["hair_choco"], seated=seated, iris="iris_teal", eyes="sleepy")
    tz = TORSO_C - d
    p.on("Spine").box((0.16, 0.03, 0.05), (0, -0.19, tz + 0.18), C["white"])                  # collar
    p.box((0.05, 0.012, 0.24), (0, -0.21, tz + 0.03), C["navy"])                              # tie
    return p.to_object("Customer_Office" + ("_Seated" if seated else ""), mat, coll=coll)


def build_customer_vlogger(mat, coll, seated=False):
    p = Part()
    d = person(p, C["skin_light"], C["lavender"], C["denim"], C["hair_pink"], hair_style="bob", seated=seated,
               iris="iris_teal", headphones=True, eyes="lashes")
    tz, hz = TORSO_C - d, HEAD_Z - d
    if seated:
        p.box((0.075, 0.012, 0.14), (0.2, -0.36, 0.95), C["phone"], rot=(0.5, 0, 0))             # filming the food
    else:
        p.on("Arm.L").box((0.075, 0.012, 0.14), (0.27, -0.13, tz - 0.08), C["phone"], rot=(0.3, 0, 0))
    return p.to_object("Customer_Vlogger" + ("_Seated" if seated else ""), mat, coll=coll)

def build_motorbike(mat, coll):
    """Delivery scooter. Front faces -Y (like every prop). Origin on the ground between the wheels."""
    p = Part()
    for y in (-0.62, 0.58):
        p.cyl(0.24, 0.12, (0, y, 0.24), C["black"], seg=16, rot=(0, math.pi / 2, 0))     # tyre
        p.cyl(0.12, 0.13, (0, y, 0.24), C["steel"], seg=12, rot=(0, math.pi / 2, 0))    # hub
    p.box((0.18, 0.36, 0.05), (0, -0.62, 0.5), C["red"])                                  # front fender
    p.box((0.32, 0.62, 0.09), (0, -0.05, 0.34), C["steel_dark"])                          # floorboard
    p.box((0.40, 0.64, 0.38), (0, 0.38, 0.56), C["red"])                                  # rear body
    p.box((0.34, 0.60, 0.09), (0, 0.32, 0.78), C["cocoa"])                                # seat
    p.box((0.38, 0.13, 0.62), (0, -0.42, 0.66), C["red"], rot=(-0.25, 0, 0))              # leg shield
    p.cyl(0.035, 0.42, (0, -0.52, 0.95), C["steel"], seg=8, rot=(-0.3, 0, 0))             # steering column
    p.box((0.64, 0.06, 0.06), (0, -0.48, 1.13), C["cocoa"])                               # handlebar
    p.sphere(0.08, (0, -0.58, 0.98), C["butter"], seg=10, rings=6)                        # headlight
    p.box((0.18, 0.04, 0.07), (0, 0.69, 0.62), C["awning_red"])                           # tail light
    p.box((0.48, 0.46, 0.42), (0, 0.6, 1.03), C["lpg_orange"])                            # delivery box
    p.box((0.49, 0.47, 0.05), (0, 0.6, 1.25), C["cream_white"])                           # lid stripe
    return p.to_object("Motorbike", mat, coll=coll)


def build_rider(mat, coll, seated=False):
    """Delivery rider: orange jacket, red helmet. Seated version rides the Motorbike."""
    p = Part()
    d = person(p, C["skin_mid"], C["lpg_orange"], C["navy"], C["hair_black"], hair_style="none", seated=seated, eyes="dot")
    tz, hz = TORSO_C - d, HEAD_Z - d
    p.on("Head").sphere(HEAD_R * 1.13, (0, 0.01, hz + 0.0), C["red"], scale=(1.04, 1.06, 1.06), seg=16, rings=8, half=True)   # helmet
    p.cyl(HEAD_R * 1.13, 0.06, (0, 0.01, hz - 0.01), C["red"], seg=16)
    p.box((0.30, 0.04, 0.07), (0, -HEAD_R * 1.08, hz + 0.1), C["black"])                                           # visor (up)
    p.on("Spine").cyl(0.215, 0.06, (0, 0, tz + 0.08), C["cream_white"], seg=16)                                    # jacket stripe
    return p.to_object("Rider" + ("_Seated" if seated else ""), mat, coll=coll)


def build_collector(mat, coll, seated=False):
    """5-6 collector ("Kuya Raj"): rides in on his motorbike at closing for the daily hulog.
    Neat white polo, slacks, trimmed beard and moustache, sling bag and his little listahan notebook."""
    p = Part()
    d = person(p, C["skin_tan"], C["white"], C["navy"], C["hair_black"], seated=seated, iris="iris_brown", eyes="bead")
    tz, hz = TORSO_C - d, HEAD_Z - d
    s = HEAD_R / PROTO_HR
    fy = -HEAD_R * 0.93
    p.on("Head")
    for sx in (-1, 1):   # moustache: two soft curls
        p.sphere(0.034 * s, (sx * 0.03 * s, fy - 0.005, hz - 0.075 * s), C["hair_black"], scale=(1.3, 0.45, 0.55),
                 seg=12, rings=8, rot=(0, sx * 0.25, 0))
    p.sphere(HEAD_R * 0.42, (0, -HEAD_R * 0.68, hz - HEAD_R * 0.78), C["hair_black"], scale=(1.15, 0.5, 0.36),
             seg=20, rings=10, half=True, rot=(math.pi, 0, 0))                                                   # short chin beard
    p.on("Spine").box((0.05, 0.4, 0.02), (0.06, -0.06, tz + 0.06), C["cocoa"], rot=(0, 0, 0.0), rnd=0.008)             # bag strap
    p.box((0.2, 0.08, 0.16), (-0.17, -0.06, tz - 0.16), C["cocoa"], rnd=0.03)                              # sling bag
    p.box((0.05, 0.02, 0.03), (-0.17, -0.105, tz - 0.12), C["butter"], rnd=0.006)                          # bag clasp
    p.on("Arm.R").box((0.1, 0.13, 0.018), (-0.27, -0.06, tz - 0.25), C["red"], rot=(0.3, 0, 0), rnd=0.008)   # listahan
    p.box((0.085, 0.115, 0.02), (-0.27, -0.062, tz - 0.248), C["cream_white"], rot=(0.3, 0, 0), rnd=0.006)
    return p.to_object("Collector" + ("_Seated" if seated else ""), mat, coll=coll)


def build_staff(mat, coll, role):
    """Carinderia staff: apron + cap, shirt colour by job. role: Cleaner / Stocker / Cook."""
    shirt, cap, skin, hair = {
        "Cleaner": (C["teal"], C["teal"], C["skin_mid"], C["hair_cream"]),
        "Stocker": (C["green"], C["paint_green"], C["skin_tan"], C["hair_black"]),
        "Cook":    (C["white"], C["red"], C["skin_light"], C["hair_orange"]),
    }[role]
    p = Part()
    person(p, skin, shirt, C["navy"], hair, hair_style="curly" if role == "Cleaner" else "short", hat=True,
           iris={"Cleaner": "iris_blue", "Stocker": "iris_brown", "Cook": "iris_teal"}[role],
           eyes={"Cleaner": "happy", "Stocker": "bead", "Cook": "sparkle"}[role])
    tz, hz = TORSO_C, HEAD_Z
    p.on("Spine").box((0.30, 0.03, 0.40), (0, -0.205, tz - 0.06), C["cream_white"])   # apron
    p.box((0.34, 0.02, 0.035), (0, -0.19, tz + 0.12), C["steel_dark"])                # apron tie
    p.on("Head").sphere(HEAD_R * 1.22, (0, 0.03, hz + 0.08), cap, scale=(1.06, 1.06, 0.8), seg=28, rings=14, half=True)  # cap
    p.box((0.32, 0.18, 0.03), (0, -0.36, hz + 0.1), cap, rot=(-0.15, 0, 0), rnd=0.012)                         # cap visor
    if role == "Cleaner":
        p.on("Arm.L").cyl(0.018, 0.92, (0.33, -0.05, 0.52), C["wood"], seg=6)         # broom handle
        p.box((0.24, 0.07, 0.11), (0.33, -0.05, 0.07), C["butter"])                   # broom head
    elif role == "Stocker":
        p.on("Arm.R").box((0.13, 0.02, 0.17), (-0.25, -0.12, tz - 0.12), C["steel"])  # clipboard
    else:
        p.on("Arm.L").box((0.035, 0.035, 0.30), (0.28, -0.1, tz - 0.12), C["wood"], rot=(0.4, 0, 0))   # sandok
    return p.to_object("Staff_" + role, mat, coll=coll)


# --------------------------------------------------------------------------------------
# Skeleton + animation clips (shared by every person)
# --------------------------------------------------------------------------------------
RIGGED = {"Customer_Worker", "Customer_Student", "Customer_Tita", "Customer_Office", "Customer_Vlogger",
          "Rider", "Collector", "Staff_Cleaner", "Staff_Stocker", "Staff_Cook"}
FPS = 30


def make_armature(name, coll):
    data = bpy.data.armatures.new(name)
    arm = bpy.data.objects.new(name, data)
    coll.objects.link(arm)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    bpy.context.view_layer.objects.active = arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for bn in BONES:
        head, tail, parent = BONE_DEF[bn]
        eb = data.edit_bones.new(bn)
        eb.head, eb.tail, eb.roll = head, tail, 0.0
        if parent:
            eb.parent = data.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
    return arm


def rig_character(mesh_ob, coll):
    """Parent a person mesh to its own copy of the skeleton (rigid skinning by vertex groups)."""
    name = mesh_ob.name
    mesh_ob.name = name + "_Body"
    arm = make_armature(name, coll)      # the root keeps the character name (FBX file name, showcase lookup)
    mesh_ob.parent = arm
    mod = mesh_ob.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    return arm


def build_actions(coll):
    """Keyframes the clips on a template rig. Every clip keys every bone, so clips never leak into each other.
    Angles are degrees of forward swing (negative = backward); hips_up lifts the whole body."""
    tmpl = make_armature("RigTemplate", coll)
    # Which way does +X rotation swing each bone? Forward = the tail moves toward -Y (the face side).
    sign = {}
    for bn in BONES:
        pb = tmpl.pose.bones[bn]
        bpy.context.view_layer.update()
        before = (tmpl.matrix_world @ pb.tail).y
        pb.rotation_euler = (0.3, 0, 0)
        bpy.context.view_layer.update()
        after = (tmpl.matrix_world @ pb.tail).y
        sign[bn] = 1.0 if after < before else -1.0
        pb.rotation_euler = (0, 0, 0)

    def key(frame, rots, hips_up=0.0):
        for bn in BONES:
            pb = tmpl.pose.bones[bn]
            v = rots.get(bn, 0.0)
            rx, ry = (v if isinstance(v, tuple) else (v, 0.0))     # (pitch, yaw) in degrees; yaw only for Head/Spine
            pb.rotation_euler = (math.radians(rx) * sign[bn], math.radians(ry), 0)
            pb.keyframe_insert("rotation_euler", frame=frame)
        hp = tmpl.pose.bones["Hips"]
        hp.location = (0, hips_up, 0)          # Hips points up: local Y is world up
        hp.keyframe_insert("location", frame=frame)

    def clip(name, keys):
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        tmpl.animation_data_create()
        tmpl.animation_data.action = act
        for frame, rots, up in keys:
            key(frame, rots, up)
        tmpl.animation_data.action = None
        return act

    def legs(l, r, sl=0.0, sr=0.0):
        return {"Thigh.L": l, "Thigh.R": r, "Shin.L": sl, "Shin.R": sr}

    def merge(*ds):
        out = {}
        for d in ds:
            out.update(d)
        return out

    sit = {"Thigh.L": 90, "Thigh.R": 90, "Shin.L": -90, "Shin.R": -90, "Arm.L": 60, "Arm.R": 60}
    clip("Idle", [
        (1,  {"Spine": 0, "Head": 0, "Arm.L": 3, "Arm.R": 3}, 0.0),
        (31, {"Spine": 2, "Head": -3, "Arm.L": -1, "Arm.R": -1}, -0.006),
        (61, {"Spine": 0, "Head": 0, "Arm.L": 3, "Arm.R": 3}, 0.0),
    ])
    a = 28
    clip("Walk", [
        (1,  merge(legs(a, -a, 0, -10), {"Arm.L": -a, "Arm.R": a}), 0.0),
        (6,  merge(legs(0, 0, -5, -40), {"Arm.L": 0, "Arm.R": 0}), 0.035),
        (11, merge(legs(-a, a, -10, 0), {"Arm.L": a, "Arm.R": -a}), 0.0),
        (16, merge(legs(0, 0, -40, -5), {"Arm.L": 0, "Arm.R": 0}), 0.035),
        (21, merge(legs(a, -a, 0, -10), {"Arm.L": -a, "Arm.R": a}), 0.0),
    ])
    c = 22
    hold = {"Arm.L": 75, "Arm.R": 75}
    clip("Carry", [
        (1,  merge(legs(c, -c, 0, -8), hold), 0.0),
        (6,  merge(legs(0, 0, -4, -32), hold), 0.025),
        (11, merge(legs(-c, c, -8, 0), hold), 0.0),
        (16, merge(legs(0, 0, -32, -4), hold), 0.025),
        (21, merge(legs(c, -c, 0, -8), hold), 0.0),
    ])
    clip("Sit", [(1, sit, 0.05), (11, sit, 0.05)])
    lean = {"Spine": 6, "Head": 10}
    clip("Eat", [                                  # spoon to mouth, chew, look down at the plate again
        (1,  merge(sit, lean), 0.05),
        (10, merge(sit, {"Arm.L": 125, "Head": 3, "Spine": 3}), 0.05),
        (15, merge(sit, {"Arm.L": 118, "Head": 9, "Spine": 3}), 0.045),
        (20, merge(sit, {"Arm.L": 124, "Head": 4, "Spine": 3}), 0.05),
        (28, merge(sit, lean), 0.05),
        (40, merge(sit, lean), 0.05),
    ])
    clip("Wipe", [                                 # napkin across the mouth
        (1,  merge(sit, lean), 0.05),
        (8,  merge(sit, {"Arm.R": 118, "Head": (4, 8)}), 0.05),
        (14, merge(sit, {"Arm.R": 110, "Head": (4, -8)}), 0.05),
        (20, merge(sit, {"Arm.R": 118, "Head": (4, 8)}), 0.05),
        (30, merge(sit, lean), 0.05),
    ])
    full = merge(sit, {"Spine": -14, "Head": -10, "Arm.L": 25, "Arm.R": 25})
    clip("Full", [                                 # leaning back, satisfied
        (1, full, 0.05),
        (30, merge(full, {"Spine": -17, "Head": -13}), 0.06),
        (60, full, 0.05),
    ])
    up = {"Arm.L": 165, "Arm.R": 165}
    clip("Cheer", [
        (1,  {}, 0.0),
        (6,  up, 0.06),
        (12, {"Arm.L": 130, "Arm.R": 130}, 0.0),
        (18, up, 0.06),
        (25, {}, 0.0),
    ])
    hop_up = {"Arm.L": 140, "Arm.R": 140}
    crouch = merge(legs(22, 22, -42, -42), {"Arm.L": -10, "Arm.R": -10})
    clip("Hop", [                                  # happy little jump
        (1,  {}, 0.0),
        (5,  crouch, -0.05),
        (10, hop_up, 0.13),
        (15, crouch, -0.04),
        (20, {}, 0.0),
        (26, {}, 0.0),
    ])
    sad = {"Spine": 16, "Head": 22, "Arm.L": -4, "Arm.R": -4}
    clip("Sad", [                                  # slumped shoulders, head down
        (1, sad, -0.01),
        (30, merge(sad, {"Spine": 19, "Head": 26}), -0.018),
        (60, sad, -0.01),
    ])
    clip("IdleLook", [                             # glance around the stall
        (1,   {}, 0.0),
        (20,  {"Head": (-4, 35), "Spine": (0, 6)}, 0.0),
        (45,  {"Head": (-4, 35), "Spine": (0, 6)}, 0.0),
        (65,  {"Head": (2, -30), "Spine": (0, -5)}, 0.0),
        (90,  {"Head": (2, -30), "Spine": (0, -5)}, 0.0),
        (110, {}, 0.0),
        (120, {}, 0.0),
    ])
    phone = {"Arm.L": 78, "Arm.R": 92, "Head": 20, "Spine": 4}
    clip("IdlePhone", [                            # scrolling on the phone
        (1,  phone, 0.0),
        (25, merge(phone, {"Arm.R": 97, "Head": 22}), -0.004),
        (50, phone, 0.0),
    ])
    cross = {"Arm.L": 38, "Arm.R": 38}
    clip("IdleTap", [                              # relaxed foot tap
        (1,  cross, 0.0),
        (6,  merge(cross, legs(10, 0, -18, 0)), 0.0),
        (11, cross, 0.0),
        (16, merge(cross, legs(10, 0, -18, 0)), 0.0),
        (21, cross, 0.0),
        (40, cross, 0.0),
    ])
    clip("Impatient", [                            # fast taps + head shake: "ang tagal!"
        (1,  merge(cross, {"Spine": -3}), 0.0),
        (4,  merge(cross, legs(12, 0, -22, 0), {"Head": (0, 12)}), 0.0),
        (7,  merge(cross, {"Spine": -3}), 0.0),
        (10, merge(cross, legs(12, 0, -22, 0), {"Head": (0, -12)}), 0.0),
        (13, merge(cross, {"Spine": -3}), 0.0),
        (20, merge(cross, {"Spine": -3}), 0.0),
    ])
    clip("IdleStretch", [
        (1,  {}, 0.0),
        (15, {"Arm.L": 172, "Arm.R": 172, "Spine": -10, "Head": -12}, 0.025),
        (35, {"Arm.L": 176, "Arm.R": 176, "Spine": -12, "Head": -14}, 0.03),
        (50, {}, 0.0),
        (70, {}, 0.0),
    ])
    clip("Place", [                                # reach over the counter and set something down
        (1,  {"Arm.L": 20, "Arm.R": 20}, 0.0),
        (10, {"Spine": 18, "Arm.R": 88, "Arm.L": 30, "Head": 10}, 0.0),
        (20, {"Spine": 18, "Arm.R": 82, "Arm.L": 30, "Head": 12}, 0.0),
        (30, {}, 0.0),
        (40, {}, 0.0),
    ])
    clip("Work", [
        (1,  {"Spine": 10, "Arm.L": 40, "Arm.R": 75}, 0.0),
        (16, {"Spine": 10, "Arm.L": 75, "Arm.R": 40}, -0.01),
        (31, {"Spine": 10, "Arm.L": 40, "Arm.R": 75}, 0.0),
    ])
    bpy.data.objects.remove(tmpl)   # the clips stay (fake user)


# --------------------------------------------------------------------------------------
# Export + render
# --------------------------------------------------------------------------------------
def hierarchy(ob):
    return [ob] + [c for c in ob.children_recursive]


def tri_count(ob):
    n = 0
    for o in hierarchy(ob):
        if o.type == "MESH":
            n += sum(len(poly.vertices) - 2 for poly in o.data.polygons)
    return n


def export_fbx(ob, path):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in hierarchy(ob):
        o.select_set(True)
    bpy.context.view_layer.objects.active = ob
    if ob.type == "ARMATURE":
        # Rigged person: skeleton + mesh + every clip (Idle, Walk, Carry, Sit, Eat, Cheer, Work).
        # (bake_space_transform is unreliable with armatures, so the axis conversion stays on the nodes.)
        ob.animation_data_create()
        ob.animation_data.action = None
        for pb in ob.pose.bones:
            pb.rotation_euler = (0, 0, 0)
            pb.location = (0, 0, 0)
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
            apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
            bake_space_transform=False, mesh_smooth_type="FACE", use_mesh_modifiers=True,
            add_leaf_bones=False, use_armature_deform_only=True, primary_bone_axis="Y", secondary_bone_axis="X",
            bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
            bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
            path_mode="COPY", embed_textures=True)
        return
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, mesh_smooth_type="FACE",
        path_mode="COPY", embed_textures=True, use_mesh_modifiers=True, bake_anim=False)


def world_bbox(ob):
    pts = []
    for o in hierarchy(ob):
        if o.type == "MESH":
            pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def setup_render_scene(scene):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    try:
        scene.cycles.use_denoising = True
    except Exception:
        pass
    scene.render.resolution_x = scene.render.resolution_y = 420
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.85, 0.9, 0.95, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    rc = bpy.data.collections.new("RenderOnly")
    scene.collection.children.link(rc)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35))
    rc.objects.link(sun)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    rc.objects.link(cam)
    scene.camera = cam
    ground_me = bpy.data.meshes.new("Ground")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=50)
    bm.to_mesh(ground_me)
    bm.free()
    gmat = bpy.data.materials.new("GroundMat")
    gmat.use_nodes = True
    gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.8, 0.8, 0.78, 1)
    ground_me.materials.append(gmat)
    ground = bpy.data.objects.new("Ground", ground_me)
    rc.objects.link(ground)
    return cam


def render_preview(scene, cam, ob, all_roots, path):
    for r in all_roots:
        for o in hierarchy(r):
            o.hide_render = r is not ob
    lo, hi = world_bbox(ob)
    center = (lo + hi) / 2
    size = max((hi - lo).length, 0.2)
    direction = Vector((0.9, -1.4, 0.85)).normalized()
    cam.location = center + direction * size * 1.55
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50
    cam.data.clip_start = 0.01
    cam.data.clip_end = 200
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def contact_sheet(items, path, cols=6):
    from PIL import Image, ImageDraw, ImageFont
    thumbs = [(name, Image.open(p).convert("RGB")) for name, p in items]
    tw, th = thumbs[0][1].size
    label_h = 34
    rows = math.ceil(len(thumbs) / cols)
    sheet = Image.new("RGB", (cols * tw, rows * (th + label_h)), (250, 248, 242))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("DejaVuSans-Bold.ttf", 20)
    except Exception:
        font = ImageFont.load_default()
    for i, (name, im) in enumerate(thumbs):
        x, y = (i % cols) * tw, (i // cols) * (th + label_h)
        sheet.paste(im, (x, y))
        draw.text((x + 12, y + th + 6), name, fill=(40, 30, 20), font=font)
    sheet.save(path)


def copy_hierarchy(ob, coll, parent=None):
    new = ob.copy()  # shares mesh data
    coll.objects.link(new)
    new.parent = parent
    for m in new.modifiers:            # a copied person deforms with its copied skeleton
        if m.type == "ARMATURE" and parent is not None and parent.type == "ARMATURE":
            m.object = parent
    for child in ob.children:
        copy_hierarchy(child, coll, new)
    return new


def build_showcase(scene, roots):
    """The props assembled into a carinderia (roof hidden, like the game camera). Also a layout reference."""
    by = {r.name: r for r in roots}
    coll = bpy.data.collections.new("Showcase")
    scene.collection.children.link(coll)
    placed = []
    floor = 0.12

    def place(name, loc, rz=0.0):
        ob = copy_hierarchy(by[name], coll)
        ob.location = loc
        ob.rotation_euler = (0, 0, math.radians(rz))
        placed.append(ob)
        return ob

    stall = place("CarinderiaStall", (0, 0, 0))
    for c in stall.children_recursive:
        if c.name.startswith("Roof"):
            c.hide_render = True
            c.hide_viewport = True

    place("DisplayCounter", (0, -3.2, floor))
    for i, dish in enumerate(["Adobo", "Sinigang", "Menudo", "Pinakbet"]):
        place("Tray_" + dish, (-0.96 + i * 0.64, -3.18, floor + 0.94))

    place("WorkTable", (-1.6, 3.25, floor))
    place("GasStove", (-1.75, 3.25, floor + 0.8))
    place("Kaldero", (-2.0, 3.27, floor + 0.96))
    place("Kaldero", (-1.5, 3.27, floor + 0.96))
    place("LPGTank", (-2.85, 3.35, floor))
    place("WorkTable", (1.6, 3.25, floor))
    place("RicePot", (1.2, 3.25, floor + 0.8))
    for k in range(3):
        place("Plato_Kanin", (1.85, 3.2, floor + 0.8 + k * 0.02))
    place("Sandok", (2.2, 3.1, floor + 0.8), 30)

    for tx in (-1.9, 1.9):
        place("MonoblocTable", (tx, -0.2, floor))
        place("MonoblocChair", (tx - 0.25, -0.85, floor), 180)
        place("MonoblocChair", (tx + 0.25, 0.45, floor), 0)
        place("MonoblocChair", (tx + 0.6, -0.95, floor), 160)
    place("ElectricFan", (3.3, 1.6, floor), -130)
    place("Customer_Student_Seated", (-1.9 - 0.25, -0.85, floor), 180)
    place("Plato_Kanin", (-1.9 - 0.15, -0.42, floor + 0.74))
    place("Customer_Tita_Seated", (1.9 + 0.25, 0.45, floor), 0)
    place("Plato_Kanin", (1.9 + 0.2, 0.0, floor + 0.74))
    place("Kariton", (-5.6, -5.2, 0), 20)
    for i, name in enumerate(["Customer_Worker", "Customer_Student", "Customer_Tita", "Customer_Office"]):
        place(name, (-1.8 + i * 1.2, -4.6, 0), 180 + (i - 1.5) * 12)
    place("Customer_Vlogger", (3.0, -5.6, 0), 210)
    return placed


def render_showcase(scene, cam, roots, showcase, path):
    for r in roots:
        for o in hierarchy(r):
            o.hide_render = True
    for r in showcase:
        for o in hierarchy(r):
            if not o.name.startswith("Roof"):
                o.hide_render = False
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 12.5
    target = Vector((0, -0.6, 0.6))
    cam.location = Vector((0, -15, 12))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.cycles.samples = 48
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    cam.data.type = "PERSP"
    scene.render.resolution_x = scene.render.resolution_y = 420
    scene.cycles.samples = 24


def main():
    os.makedirs(os.path.join(OUT, "fbx"), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("CarinderiaAssets")
    scene.collection.children.link(coll)

    img = make_palette_image(os.path.join(OUT, "palette.png"))
    mat = make_material(img)
    global GLASS_MAT
    GLASS_MAT = make_glass_material()

    builders = [
        build_kaldero, build_rice_pot, build_sandok,
        lambda m, c: build_tray(m, c),
        lambda m, c: build_tray(m, c, "adobo", 1),
        lambda m, c: build_tray(m, c, "sinigang", 2),
        lambda m, c: build_tray(m, c, "menudo", 3),
        lambda m, c: build_tray(m, c, "pinakbet", 4),
        build_plate, build_monobloc_chair, build_monobloc_table, build_gas_stove,
        build_lpg_tank, build_electric_fan, build_display_counter, build_work_table, build_kariton, build_stall,
        build_customer_worker, build_customer_student, build_customer_tita, build_customer_office, build_customer_vlogger,
        lambda m, c: build_customer_worker(m, c, True), lambda m, c: build_customer_student(m, c, True),
        lambda m, c: build_customer_tita(m, c, True), lambda m, c: build_customer_office(m, c, True),
        lambda m, c: build_customer_vlogger(m, c, True),
        build_motorbike, build_rider, lambda m, c: build_rider(m, c, True),
        build_collector, lambda m, c: build_collector(m, c, True),
        lambda m, c: build_staff(m, c, "Cleaner"), lambda m, c: build_staff(m, c, "Stocker"),
        lambda m, c: build_staff(m, c, "Cook"),
    ]
    roots = [b(mat, coll) for b in builders]
    build_actions(coll)
    roots = [rig_character(r, coll) if r.name in RIGGED else r for r in roots]
    bpy.context.scene.render.fps = FPS

    # Lay them out in a row in the .blend so they don't overlap (export resets nothing: origins stay at 0).
    report = []
    for r in roots:
        export_fbx(r, os.path.join(OUT, "fbx", r.name + ".fbx"))
        report.append((r.name, tri_count(r)))

    x = 0.0
    for r in roots:
        lo, hi = world_bbox(r)
        width = hi.x - lo.x
        r.location.x = x - lo.x
        x += width + 0.6

    bpy.context.view_layer.update()
    showcase_roots = build_showcase(scene, roots)
    bpy.context.view_layer.update()

    with open(os.path.join(OUT, "triangle_counts.txt"), "w") as f:
        for name, n in report:
            f.write(f"{name}: {n} tris\n")

    if DO_RENDER:
        cam = setup_render_scene(scene)
        os.makedirs(os.path.join(OUT, "previews"), exist_ok=True)
        items = []
        everything = roots + showcase_roots
        for r in roots:
            path = os.path.join(OUT, "previews", r.name + ".png")
            render_preview(scene, cam, r, everything, path)
            items.append((r.name, path))
        render_showcase(scene, cam, roots, showcase_roots, os.path.join(OUT, "showcase.png"))
        for r in everything:
            for o in hierarchy(r):
                o.hide_render = False
        contact_sheet(items, os.path.join(OUT, "preview_sheet.png"))
        bpy.data.collections.remove(bpy.data.collections["RenderOnly"])

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Carinderia_Assets.blend"))
    for name, n in report:
        print(f"{name}: {n} tris")


if __name__ == "__main__":
    main()
