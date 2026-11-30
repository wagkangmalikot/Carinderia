"""
Kain Na! staff models with customisable looks.

Same staff as build_assets.build_staff, but:
  - the uniform uses swatches no other part of a staff model uses (shirt = "lavender", cap = "peach",
    apron = "mint"), so the game can recolour them per person by repainting those swatches in a copy of the
    palette texture (see StaffLook.cs). Skin, hair and iris use the role's own swatches the same way.
  - the eyes are separate meshes skinned to the Head bone, one per style ("Eyes_happy", "Eyes_dot", ...);
    the game shows the one the player picked.

Writes Assets/Carinderia/Resources/CarinderiaModels/Staff_<Role>.fbx

    python3 Tools/Blender/build_staff_faces.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import C, Part  # noqa: E402

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaModels")
EYE_STYLES = ["happy", "dot", "bead", "sparkle", "round", "sleepy", "lashes"]
ROLES = {
    "Cleaner": dict(skin="skin_mid", hair="hair_cream", hair_style="curly", iris="iris_blue"),
    "Stocker": dict(skin="skin_tan", hair="hair_black", hair_style="short", iris="iris_brown"),
    "Cook":    dict(skin="skin_light", hair="hair_orange", hair_style="short", iris="iris_teal"),
}


def build(mat, coll, role):
    r = ROLES[role]
    p = Part()
    B.person(p, C[r["skin"]], C["lavender"], C["navy"], C[r["hair"]], hair_style=r["hair_style"], hat=True,
             iris=r["iris"], eyes=None)
    tz, hz = B.TORSO_C, B.HEAD_Z
    p.on("Spine").box((0.30, 0.03, 0.40), (0, -0.205, tz - 0.06), C["mint"])           # apron
    p.box((0.34, 0.02, 0.035), (0, -0.19, tz + 0.12), C["steel_dark"])                 # apron tie
    p.on("Head").sphere(B.HEAD_R * 1.22, (0, 0.03, hz + 0.08), C["peach"], scale=(1.06, 1.06, 0.8), seg=28, rings=14, half=True)
    p.box((0.32, 0.18, 0.03), (0, -0.36, hz + 0.1), C["peach"], rot=(-0.15, 0, 0), rnd=0.012)   # visor
    if role == "Cleaner":
        p.on("Arm.L").cyl(0.018, 0.92, (0.33, -0.05, 0.52), C["wood"], seg=6)
        p.box((0.24, 0.07, 0.11), (0.33, -0.05, 0.07), C["butter"])
    elif role == "Stocker":
        p.on("Arm.R").box((0.13, 0.02, 0.17), (-0.25, -0.12, tz - 0.12), C["steel"])
    else:
        p.on("Arm.L").box((0.035, 0.035, 0.30), (0.28, -0.1, tz - 0.12), C["wood"], rot=(0.4, 0, 0))
    body = p.to_object("Staff_" + role, mat, coll=coll)

    eyes = []
    for st in EYE_STYLES:
        q = Part()
        q.outline = True
        q.on("Head")
        h = B._HeadSpace(q, hz)
        fy = -B.PROTO_HR * 0.9
        for sx in (-1, 1):
            ex, ez = sx * B.EYE_SPACING.get(st, 0.082), B.PROTO_HZ - 0.02
            B._eye(h, st, sx, ex, ez, fy, r["iris"], C[r["skin"]])
        eyes.append(q.to_object("Eyes_" + st, mat, coll=coll))
    return body, eyes


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Staff")
    scene.collection.children.link(coll)
    img = B.make_palette_image("/tmp/staff_palette.png")
    mat = B.make_material(img)
    built = [build(mat, coll, role) for role in ROLES]
    B.build_actions(coll)
    scene.render.fps = B.FPS
    for body, eyes in built:
        arm = B.rig_character(body, coll)
        for e in eyes:
            e.parent = arm
            mod = e.modifiers.new("Armature", "ARMATURE")
            mod.object = arm
        B.export_fbx(arm, os.path.join(OUT, arm.name + ".fbx"))
        print("exported", arm.name, B.tri_count(arm))


if __name__ == "__main__":
    main()
