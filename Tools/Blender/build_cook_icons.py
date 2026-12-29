"""
Kain Na! pictures for the animated cooking screen (CookingMiniGame): knife, cutting board, kawali (frying pan),
sandok (ladle) and a kaldero of soup. Each is rendered on a transparent background to
Assets/Carinderia/Resources/CarinderiaUI/cook_<name>.png (256 x 256); the game moves them around (chop, toss,
stir, bubble) in the cooking screen.

    python3 Tools/Blender/build_cook_icons.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import C, Part  # noqa: E402
from mathutils import Vector  # noqa: E402

UI_DIR = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaUI")


def knife(p):
    # Side view, blade pointing right, edge down. Lying in the XZ plane so the camera sees its side.
    p.box((0.30, 0.012, 0.075), (0.12, 0, 0.0), C["steel"], rnd=0.006)            # blade
    p.box((0.30, 0.014, 0.012), (0.12, 0, 0.033), C["steel_dark"])                 # spine
    p.box((0.13, 0.03, 0.045), (-0.1, 0, 0.005), C["wood_dark"], rnd=0.012)        # handle
    for x in (-0.13, -0.07):
        p.sphere(0.008, (x, -0.016, 0.005), C["steel"], seg=8, rings=6)            # rivets


def board(p):
    p.box((0.46, 0.30, 0.04), (0, 0, 0.02), C["wood"], rnd=0.012)
    p.box((0.40, 0.012, 0.004), (0, -0.13, 0.041), C["wood_dark"])
    p.cyl(0.02, 0.012, (0.19, 0.11, 0.04), C["wood_dark"], seg=12)                 # hanging hole


def kawali(p):
    body = p.cyl(0.24, 0.09, (0, 0, 0.045), C["black"], seg=28, r_top=0.30)
    p.hollow(body, 0.012, 0.08)
    p.cyl(0.24, 0.015, (0, 0, 0.03), C["steel_dark"], seg=28)                      # bottom inside
    for sx in (-1, 1):
        p.box((0.09, 0.04, 0.03), (sx * 0.34, 0, 0.08), C["wood_dark"], rnd=0.01)   # two loop handles


def sandok(p):
    p.cyl(0.06, 0.035, (0, 0, 0.0175), C["steel"], seg=16, r_top=0.045)            # bowl
    p.cyl(0.01, 0.42, (0, 0.17, 0.18), C["steel"], seg=8, rot=(math.radians(-55), 0, 0))
    p.box((0.028, 0.08, 0.016), (0, 0.35, 0.31), C["wood_dark"], rot=(math.radians(-55), 0, 0), rnd=0.006)


def kaldero(p):
    # the cooking pot: a wok with its two loop handles at the sides
    p.lathe([(0, 0.0), (0.09, 0.0), (0.18, 0.025), (0.25, 0.07), (0.295, 0.135), (0.315, 0.175), (0.305, 0.19),
             (0.292, 0.178), (0.27, 0.135), (0.23, 0.085), (0.17, 0.048), (0.09, 0.028), (0, 0.024)],
            C["steel_dark"], seg=48)
    p.lathe([(0.296, 0.19), (0.308, 0.194), (0.316, 0.183)], C["steel"], seg=48)
    p.cyl(0.262, 0.012, (0, 0, 0.12), C["adobo"], seg=48)                          # sauce
    for sx in (-1, 1):
        loop = [(sx * x, y, z) for x, y, z in ((0.295, -0.08, 0.175), (0.35, -0.065, 0.2), (0.372, 0.0, 0.208),
                                               (0.35, 0.065, 0.2), (0.295, 0.08, 0.175))]
        p.tube(loop, 0.016, C["black"])


def basin(p):
    # The lababo's basin from above: steel rim, soapy water
    p.box((0.62, 0.46, 0.04), (0, 0, 0.02), C["steel"], rnd=0.03)
    p.box((0.54, 0.38, 0.03), (0, 0, 0.035), C["glass"], rnd=0.03)
    for i, (x, y) in enumerate([(-0.2, 0.14), (0.21, 0.12), (-0.22, -0.13), (0.18, -0.15), (0.02, 0.16)]):
        p.sphere(0.03 + 0.008 * (i % 2), (x, y, 0.055), C["white"], scale=(1, 1, 0.5), seg=10, rings=6)


def plate(p):
    p.cyl(0.13, 0.012, (0, 0, 0.006), C["white"], seg=32, r_top=0.15)
    p.cyl(0.09, 0.004, (0, 0, 0.013), C["cream_white"], seg=32)


def sponge(p):
    p.box((0.12, 0.08, 0.035), (0, 0, 0.0175), C["butter"], rnd=0.012)
    p.box((0.12, 0.08, 0.015), (0, 0, 0.042), C["green"], rnd=0.006)


ICONS = {"knife": knife, "board": board, "kawali": kawali, "sandok": sandok, "kaldero": kaldero,
         "basin": basin, "plate": plate, "sponge": sponge}
# camera direction per icon (knife is seen from the side, the rest from the front and a little above)
VIEW = {"knife": (0.0, -1.0, 0.05), "board": (0.0, -1.0, 0.9), "kawali": (0.0, -1.0, 0.75),
        "sandok": (0.9, -1.0, 0.25), "kaldero": (0.0, -1.0, 0.8),
        "basin": (0.0, -0.35, 1.0), "plate": (0.0, -0.3, 1.0), "sponge": (0.4, -0.8, 0.8)}


def main():
    B.OUTLINE_PROPS = False
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("CookIcons")
    scene.collection.children.link(coll)
    img = B.make_palette_image("/tmp/cook_palette.png")
    mat = B.make_material(img)
    roots = {}
    for key, build in ICONS.items():
        p = Part()
        build(p)
        roots[key] = p.to_object("Cook_" + key, mat, coll=coll)
    cam = B.setup_render_scene(scene)
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = 256
    scene.cycles.samples = 32
    for o in scene.objects:
        if o.name == "Ground":
            o.hide_render = True
    os.makedirs(UI_DIR, exist_ok=True)
    for key, ob in roots.items():
        for r in roots.values():
            r.hide_render = r is not ob
        bpy.context.view_layer.update()
        lo, hi = B.world_bbox(ob)
        center = (lo + hi) / 2
        size = max((hi - lo).length, 0.15)
        cam.location = center + Vector(VIEW[key]).normalized() * size * (1.7 if key in ("knife", "sponge") else 1.25)
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 50
        cam.data.clip_start = 0.01
        scene.render.filepath = os.path.join(UI_DIR, "cook_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        print("rendered", key)


if __name__ == "__main__":
    main()
