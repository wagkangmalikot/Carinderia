"""Close-up of every eye style: python3.11 Tools/Blender/eye_sheet.py OUT.png"""
import math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa
import build_assets as B  # noqa
import build_people_looks as L  # noqa
import preview_people as P  # noqa
from build_assets import C, Part  # noqa
from mathutils import Vector  # noqa


def main():
    out = sys.argv[1]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Eyes")
    scene.collection.children.link(coll)
    mat = B.make_material(B.make_palette_image("/tmp/eye_palette.png"))
    P.cull_backfaces(mat)
    styles = L.EYE_STYLES
    irises = ["iris_brown", "iris_blue", "iris_teal"]
    gap = 0.72
    n = len(styles)
    for i, st in enumerate(styles):
        p = Part()
        p.outline = True
        B.chibi_head(p, C["skin_light"], C["hair_choco"], B.HEAD_Z, "short", irises[i % 3], eyes=st)
        ob = p.to_object("E_" + st, mat, coll=coll)
        ob.visible_shadow = False
        ob.location = ((i % 6 - 2.5) * gap, 0, -(i // 6) * 0.8)
    cam = B.setup_render_scene(scene)
    for o in list(bpy.data.objects):
        if o.name == "Ground":
            bpy.data.objects.remove(o)
    scene.cycles.samples = 16
    scene.render.resolution_x = 6 * 230
    rows = math.ceil(n / 6)
    scene.render.resolution_y = int(rows * 0.8 / (6 * gap) * scene.render.resolution_x)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 6 * gap
    cam.location = Vector((0, -6, 1.2 - (rows - 1) * 0.4))
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.render.filepath = out
    bpy.ops.render.render(write_still=True)


main()
