"""
Close-up sheet of every hair style and hat (front row + three-quarter row), for checking hair and hats.

    python3.11 Tools/Blender/hair_sheet.py OUT.png
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
import build_people_looks as L  # noqa: E402
import build_staff_faces as S  # noqa: E402
import preview_people as P  # noqa: E402
from build_assets import C, Part  # noqa: E402
from mathutils import Vector  # noqa: E402

HAIRS = [("short", "hair_choco"), ("curly", "hair_black"), ("bob", "hair_pink"), ("long", "hair_black"),
         ("bun", "hair_choco"), ("spiky", "hair_orange"), ("pigtails", "hair_choco"), ("buzz", "hair_black"),
         ("twintails", "hair_pink"), ("ponytail", "hair_orange"), ("hime", "hair_black"), ("shonen", "hair_cream")]


def head_only(mat, coll, name, hair, hair_ci):
    p = Part()
    p.outline = True
    B.chibi_head(p, C["skin_light"], C[hair_ci], B.HEAD_Z, None, "iris_teal", eyes="anime")
    B.chibi_hair(p, C[hair_ci], B.HEAD_Z, hair)
    p.on("Spine").cyl(0.2, 0.36, (0, 0, 0.66), C["mint"], seg=28, r_top=0.182)
    rgb = B.PALETTE[C[hair_ci]][1]
    m = P.recoloured(mat, {C["hair_hi"]: tuple(v + (1 - v) * (0.28 if sum(rgb) < 0.6 else 0.4) for v in rgb)}, name)
    return [p.to_object(name, m, coll=coll)]


def main():
    out = sys.argv[1]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Sheet")
    scene.collection.children.link(coll)
    img = B.make_palette_image("/tmp/sheet_palette.png")
    mat = B.make_material(img)
    P.cull_backfaces(mat)

    def items():
        for h, ci in HAIRS:
            yield lambda h=h, ci=ci: head_only(mat, coll, "H_" + h, h, ci)
        if os.environ.get("ALL"):
          yield lambda: [B.build_customer_worker(mat, coll)]
          for role in ("Cook", "Cleaner", "Stocker"):
            def f(role=role):
                body, eyes = S.build(mat, coll, role)
                for e in eyes:
                    e.hide_render = not e.name.startswith("Eyes_sparkle")
                return [body] + eyes
            yield f

    gap = 0.95
    makers = list(items())
    n = len(makers)
    objs = []
    for i, mk in enumerate(makers):
        for ob in mk():
            ob.visible_shadow = False
            if ob.parent is None:
                ob.location = (-(n - 1) * gap / 2 + i * gap, 0, 0)
                objs.append(ob)
    cam = B.setup_render_scene(scene)
    for o in list(bpy.data.objects):
        if o.name == "Ground":
            bpy.data.objects.remove(o)
    scene.cycles.samples = 16
    scene.render.resolution_x = 260 * n
    scene.render.resolution_y = 260
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = gap * n
    cam.location = Vector((0, -6, 1.38))
    cam.rotation_euler = (math.radians(90), 0, 0)
    cam.data.clip_end = 50
    paths = []
    for k, yaw in enumerate((0.0, 0.8, 2.6)):
        for ob in objs:
            ob.rotation_euler = (0, 0, yaw)
        scene.render.filepath = out.replace(".png", f"_{k}.png")
        bpy.ops.render.render(write_still=True)
        paths.append(scene.render.filepath)
    from PIL import Image
    ims = [Image.open(q) for q in paths]
    sheet = Image.new("RGB", (ims[0].width, sum(i.height for i in ims)))
    y = 0
    for im in ims:
        sheet.paste(im, (0, y))
        y += im.height
    sheet.save(out)


if __name__ == "__main__":
    main()
