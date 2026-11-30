"""
Quick front-view line-up of the people (no rig), for checking looks.

    python3.11 Tools/Blender/preview_people.py OUT.png [names...]

Names: Staff_Cleaner Staff_Stocker Staff_Cook Customer_Worker Customer_Student Customer_Tita
       Customer_Office Customer_Vlogger, or "Customer_<Base>#<seed>" for a randomised customer look.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from mathutils import Vector  # noqa: E402
from build_assets import C  # noqa: E402

try:
    import build_staff_faces as S  # noqa: E402
except Exception:
    S = None


import random  # noqa: E402

try:
    import build_people_looks as L  # noqa: E402
except Exception:
    L = None

SKIN = [(0.98, 0.86, 0.74), (0.96, 0.80, 0.66), (0.82, 0.62, 0.45), (0.72, 0.52, 0.36), (0.63, 0.44, 0.30), (0.48, 0.32, 0.22)]
HAIR = [(0.10, 0.08, 0.07), (0.30, 0.18, 0.10), (0.50, 0.30, 0.17), (0.82, 0.48, 0.24), (0.98, 0.68, 0.76), (0.55, 0.55, 0.58)]
CLOTH = [(0.45, 0.82, 0.80), (0.55, 0.82, 0.48), (0.99, 0.99, 0.97), (0.94, 0.45, 0.40), (0.45, 0.68, 0.93),
         (0.99, 0.68, 0.76), (0.78, 0.70, 0.94), (0.96, 0.78, 0.36), (0.98, 0.56, 0.48), (0.33, 0.40, 0.62)]
PANTS = [(0.45, 0.57, 0.80), (0.33, 0.40, 0.62), (0.86, 0.78, 0.60), (0.25, 0.24, 0.26), (0.55, 0.58, 0.42)]
SHIRT_SW = {"Customer_Schoolgirl": "monobloc", "Customer_Gamer": "steel_dark", "Customer_Athlete": "lpg_orange",
            "Customer_Nurse": "paint_green", "Customer_Lolo": "wall_cream", "Customer_Worker": "gray_shirt", "Customer_Student": "mustard", "Customer_Tita": "coral",
            "Customer_Office": "blue", "Customer_Vlogger": "lavender"}
PANTS_SW = {"Customer_Schoolgirl": "navy", "Customer_Gamer": "black", "Customer_Athlete": "eggplant",
            "Customer_Nurse": "leaf_light", "Customer_Lolo": "steel_dark", "Customer_Worker": "denim", "Customer_Student": "navy", "Customer_Tita": "teal",
            "Customer_Office": "khaki", "Customer_Vlogger": "denim"}


def recoloured(mat, repl, tag):
    """A copy of the palette material with some swatches repainted (what CustomerLook.cs does in the game)."""
    src = mat.node_tree.nodes["Image Texture"].image
    w, h = src.size
    px = list(src.pixels)
    img = bpy.data.images.new("pal_" + tag, w, h, alpha=False)
    for ci, rgb in repl.items():
        col, row = ci % B.PAL_COLS, ci // B.PAL_COLS
        y0 = h - (row + 1) * B.SW
        for y in range(y0, y0 + B.SW):
            for x in range(col * B.SW, (col + 1) * B.SW):
                i = (y * w + x) * 4
                px[i:i + 3] = list(rgb)
    img.pixels = px
    img.pack()
    m = mat.copy()
    m.node_tree.nodes["Image Texture"].image = img
    return m


def build_variant(name, mat, coll):
    base, seed = name.split("#")
    rng = random.Random(int(seed))
    t = L.TYPES[base]
    body, parts = L.build(mat, coll, base)
    pick = {"Eyes_": rng.choice(L.EYE_STYLES), "Mouth_": rng.choice(L.MOUTHS), "Hair_": rng.choice(t["hair_styles"])}
    glasses = rng.random() < (0.75 if base == "Customer_Lolo" else 0.22)
    outs = t.get("outfits", [])
    if outs and rng.random() < 0.75:
        pick["Outfit_"] = rng.choice(outs)
    for e in parts:
        pre = e.name.split("_")[0] + "_"
        e.hide_render = not (pre in pick and e.name.startswith(pre + pick[pre]) or (e.name.startswith("Acc_glasses") and glasses))
    hc = rng.choice(HAIR) if base != "Customer_Lolo" else rng.choice([(0.62, 0.62, 0.64), (0.85, 0.85, 0.86), (0.45, 0.45, 0.47)])
    repl = {C["hair_hi"]: tuple(v + (1 - v) * 0.38 for v in hc), C[t["skin"]]: rng.choice(SKIN), C[t["hair"]]: hc, C[SHIRT_SW[base]]: rng.choice(CLOTH),
            C[PANTS_SW[base]]: rng.choice(PANTS), C["outfit_2nd"]: rng.choice(CLOTH + PANTS)}
    m = recoloured(mat, repl, name)
    for o in [body] + parts:
        o.data.materials[0] = m
    k = rng.uniform(0.93, 1.06)
    for o in [body] + parts:
        o.scale = (k, k, k)
    return [body] + parts


def build(name, mat, coll):
    if "#" in name:
        return build_variant(name, mat, coll)
    if name.startswith("Staff_"):
        body, eyes = S.build(mat, coll, name[6:])
        want = "Eyes_" + {"Cleaner": "happy", "Stocker": "bead", "Cook": "sparkle"}[name[6:]]
        for e in eyes:
            e.hide_render = not e.name.startswith(want)
        return [body] + eyes
    if name.startswith("Customer_") and L is not None and name in L.TYPES:
        body, parts = L.build(mat, coll, name)
        t = L.TYPES[name]
        dflt = {"Customer_Schoolgirl": ("anime", "twintails"), "Customer_Gamer": ("anime", "shonen"),
                "Customer_Athlete": ("sparkle", "short"), "Customer_Nurse": ("round", "bun"),
                "Customer_Lolo": ("happy", "buzz")}.get(name)
        if dflt:
            for e in parts:
                e.hide_render = not (e.name.startswith("Eyes_" + dflt[0]) or e.name.startswith("Hair_" + dflt[1])
                                     or e.name.startswith("Mouth_smile"))
            return [body] + parts
    fn = {
        "Customer_Worker": B.build_customer_worker, "Customer_Student": B.build_customer_student,
        "Customer_Tita": B.build_customer_tita, "Customer_Office": B.build_customer_office,
        "Customer_Vlogger": B.build_customer_vlogger,
    }[name]
    ob = fn(mat, coll)
    return [ob] + list(ob.children_recursive)


def cull_backfaces(mat):
    """Cycles has no back-face culling: hide back faces so the inverted-hull outline shows as a rim (like Unity)."""
    nt = mat.node_tree
    out = nt.nodes["Material Output"]
    bsdf = nt.nodes["Principled BSDF"]
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(geo.outputs["Backfacing"], mix.inputs[0])
    nt.links.new(bsdf.outputs[0], mix.inputs[1])
    nt.links.new(tr.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])


def main():
    out = sys.argv[1]
    names = sys.argv[2:] or ["Staff_Cleaner", "Staff_Stocker", "Staff_Cook", "Customer_Worker", "Customer_Student",
                             "Customer_Tita", "Customer_Office", "Customer_Vlogger"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("People")
    scene.collection.children.link(coll)
    img = B.make_palette_image("/tmp/preview_palette.png")
    mat = B.make_material(img)
    cull_backfaces(mat)
    gap = 0.85
    x0 = -(len(names) - 1) * gap / 2
    for i, n in enumerate(names):
        for ob in build(n, mat, coll):
            ob.visible_shadow = False   # the closed outline hull would otherwise shadow everything inside it
            if ob.parent is None:
                ob.location.x += x0 + i * gap
    cam = B.setup_render_scene(scene)
    scene.cycles.samples = 12
    scene.render.resolution_x = int(260 * len(names))
    scene.render.resolution_y = 600
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = gap * len(names) * 1.02
    cam.location = Vector((0, -6, 1.0))
    cam.rotation_euler = (math.radians(90), 0, 0)
    cam.data.clip_end = 50
    scene.render.filepath = out
    bpy.ops.render.render(write_still=True)
    # close-up of the faces
    scene.render.resolution_y = 300
    cam.data.ortho_scale = gap * len(names) * 1.02
    cam.location = Vector((0, -6, 1.25))
    scene.render.filepath = out.replace(".png", "_faces.png")
    cam.data.shift_y = 0
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
