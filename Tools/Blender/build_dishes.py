"""
Kain Na! dish thumbnails for the Order screen's Quick add tiles.

One small 3D serving per dish (same palette and render setup as the ingredient icons), rendered on a transparent
background to Assets/Carinderia/Resources/CarinderiaUI/dish_<id>.png (256 x 256).

    python3 Tools/Blender/build_dishes.py [-- adobo sinigang ...]
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import C, Part  # noqa: E402
from mathutils import Vector  # noqa: E402

UI_DIR = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaUI")


def bowl(p, soup, rim=C["white"], r=0.16, depth=0.07):
    p.cyl(r * 0.62, 0.012, (0, 0, 0.006), rim, seg=28)                             # foot
    p.cyl(r * 0.62, depth, (0, 0, 0.012 + depth / 2), rim, seg=28, r_top=r)         # bowl wall
    p.cyl(r * 0.97, 0.01, (0, 0, 0.012 + depth + 0.004), soup, seg=28)              # stew filling the bowl
    return 0.012 + depth + 0.006


def plate(p, r=0.19):
    p.cyl(r * 0.7, 0.014, (0, 0, 0.007), C["white"], seg=28, r_top=r)
    return 0.016


def scatter_round(p, rng, n, size, ci, z, rad, shape="box"):
    for _ in range(n):
        a, d = rng.uniform(0, math.tau), rad * math.sqrt(rng.uniform(0, 1))
        x, y = math.cos(a) * d, math.sin(a) * d
        rot = (rng.uniform(0, 3.14), rng.uniform(0, 3.14), rng.uniform(0, 3.14))
        if shape == "box":
            s = size * rng.uniform(0.8, 1.2)
            p.box((s, s * rng.uniform(0.75, 1.1), s * 0.8), (x, y, z), ci, rot=rot)
        elif shape == "leaf":
            p.box((size, size * 0.45, 0.006), (x, y, z + 0.006), ci, rot=(0, 0, rot[2]))
        elif shape == "disc":
            p.cyl(size, 0.012, (x, y, z), ci, seg=10, rot=(rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 0))
        elif shape == "stick":
            p.cyl(size * 0.16, size, (x, y, z), ci, seg=6, rot=(math.pi / 2, 0, rot[2]))


def dish_adobo(p, rng):
    z = bowl(p, C["adobo"])
    scatter_round(p, rng, 9, 0.05, C["pork_cooked"], z + 0.01, 0.1)
    scatter_round(p, rng, 3, 0.045, C["leaf"], z + 0.02, 0.09, "leaf")             # bay leaves
    scatter_round(p, rng, 5, 0.012, C["cream_white"], z + 0.015, 0.1, "disc")      # garlic


def dish_sinigang(p, rng):
    z = bowl(p, C["sinigang"])
    scatter_round(p, rng, 5, 0.045, C["pork_light"], z + 0.01, 0.1)
    scatter_round(p, rng, 6, 0.06, C["leaf"], z + 0.02, 0.1, "leaf")               # kangkong
    scatter_round(p, rng, 3, 0.03, C["tomato"], z + 0.012, 0.09)
    scatter_round(p, rng, 3, 0.07, C["green"], z + 0.015, 0.08, "stick")           # sitaw
    scatter_round(p, rng, 3, 0.022, C["white"], z + 0.012, 0.09, "disc")           # labanos


def dish_menudo(p, rng):
    z = bowl(p, C["menudo"])
    scatter_round(p, rng, 5, 0.042, C["pork_cooked"], z + 0.01, 0.1)
    scatter_round(p, rng, 6, 0.036, C["potato"], z + 0.01, 0.1)
    scatter_round(p, rng, 6, 0.03, C["carrot"], z + 0.01, 0.1)


def dish_pinakbet(p, rng):
    z = bowl(p, C["pinakbet"])
    scatter_round(p, rng, 6, 0.045, C["kalabasa"], z + 0.01, 0.1)
    scatter_round(p, rng, 5, 0.03, C["eggplant"], z + 0.012, 0.1, "disc")
    scatter_round(p, rng, 4, 0.07, C["green"], z + 0.015, 0.08, "stick")
    scatter_round(p, rng, 3, 0.035, C["pork_cooked"], z + 0.01, 0.09)


def dish_tinola(p, rng):
    z = bowl(p, C["sinigang"])
    scatter_round(p, rng, 5, 0.05, C["pork_light"], z + 0.01, 0.1)                   # chicken
    scatter_round(p, rng, 5, 0.04, C["leaf_light"], z + 0.014, 0.1)                  # sayote
    scatter_round(p, rng, 10, 0.035, C["leaf_dark"], z + 0.024, 0.1, "leaf")         # malunggay
    scatter_round(p, rng, 4, 0.06, C["butter"], z + 0.018, 0.08, "stick")            # luya


def dish_bicolexpress(p, rng):
    z = bowl(p, C["cream_white"])
    scatter_round(p, rng, 8, 0.042, C["pork_cooked"], z + 0.01, 0.1)
    scatter_round(p, rng, 7, 0.1, C["green"], z + 0.022, 0.09, "stick")              # siling haba
    scatter_round(p, rng, 3, 0.07, C["chili"], z + 0.028, 0.08, "stick")


def dish_tortangtalong(p, rng):
    z = plate(p)
    for i, (x, y) in enumerate([(-0.055, 0.035), (0.05, -0.045)]):
        p.sphere(0.075, (x, y, z + 0.018), C["mustard"], scale=(1.35, 0.8, 0.25), seg=16, rings=8)
        p.cyl(0.013, 0.05, (x + 0.11, y, z + 0.024), C["eggplant"], seg=8, rot=(0, math.pi / 2, 0))


def dish_caldereta(p, rng):
    z = bowl(p, C["menudo"])
    scatter_round(p, rng, 7, 0.048, C["cocoa"], z + 0.012, 0.1)                      # beef
    scatter_round(p, rng, 4, 0.038, C["potato"], z + 0.012, 0.1)
    scatter_round(p, rng, 4, 0.032, C["carrot"], z + 0.014, 0.1)


def dish_pancit(p, rng):
    z = plate(p)
    scatter_round(p, rng, 40, 0.11, C["butter"], z + 0.02, 0.09, "stick")
    scatter_round(p, rng, 25, 0.1, C["mustard"], z + 0.03, 0.07, "stick")
    scatter_round(p, rng, 6, 0.025, C["carrot"], z + 0.042, 0.08)
    scatter_round(p, rng, 5, 0.04, C["leaf"], z + 0.044, 0.08, "leaf")


def dish_karekare(p, rng):
    z = bowl(p, C["mustard"], rim=C["rust"])                                        # palayok-style clay bowl
    for i, (x, y) in enumerate([(-0.05, -0.03), (0.05, -0.02), (0.0, 0.05)]):
        p.cyl(0.04, 0.03, (x, y, z + 0.012), C["chili"], seg=14, rot=(0.3, 0.2 * i, 0))   # oxtail
        p.cyl(0.016, 0.032, (x, y, z + 0.012), C["cream_white"], seg=10, rot=(0.3, 0.2 * i, 0))
    scatter_round(p, rng, 3, 0.03, C["eggplant"], z + 0.014, 0.1, "disc")
    scatter_round(p, rng, 3, 0.07, C["leaf_light"], z + 0.016, 0.08, "stick")
    scatter_round(p, rng, 3, 0.05, C["leaf_dark"], z + 0.02, 0.09, "leaf")         # pechay
    p.cyl(0.035, 0.03, (0.13, 0.12, 0.015), C["white"], seg=14)                      # bagoong saucer
    p.cyl(0.028, 0.008, (0.13, 0.12, 0.032), C["soy"], seg=14)


def dish_lechonkawali(p, rng):
    z = plate(p)
    for i in range(8):
        a = i / 8 * math.tau + 0.3
        x, y = math.cos(a) * 0.07 * (1 + (i % 2) * 0.35), math.sin(a) * 0.06
        rot = (0, 0, a)
        p.box((0.06, 0.045, 0.03), (x, y, z + 0.015), C["cream_white"], rot=rot)    # fat
        p.box((0.06, 0.045, 0.022), (x, y, z + 0.04), C["pork_cooked"], rot=rot)    # meat
        p.box((0.062, 0.047, 0.01), (x, y, z + 0.056), C["butter"], rot=rot)       # crackling
    p.cyl(0.04, 0.03, (0.13, -0.08, 0.015), C["white"], seg=14)                      # liver sauce dip
    p.cyl(0.032, 0.008, (0.13, -0.08, 0.032), C["cocoa"], seg=14)


def dish_bananacue(p, rng):
    z = plate(p)
    for i in range(3):
        x = -0.06 + i * 0.06
        p.cyl(0.004, 0.32, (x, 0.0, z + 0.03), C["wood"], seg=6, rot=(math.pi / 2, 0, 0))   # skewer
        for k in range(2):
            p.sphere(0.036, (x, -0.05 + k * 0.09, z + 0.03), C["mustard"], scale=(0.8, 1.25, 0.8), seg=12, rings=8)
            p.sphere(0.037, (x, -0.05 + k * 0.09, z + 0.036), C["rust"], scale=(0.78, 1.22, 0.5), seg=12, rings=8, half=True)   # caramel


def dish_turon(p, rng):
    z = plate(p)
    for i in range(3):
        y = -0.07 + i * 0.07
        p.cyl(0.03, 0.2, (0.0, y, z + 0.03), C["butter"], seg=14, rot=(0, math.pi / 2, 0.15 * (i - 1)))   # wrapper roll
        p.cyl(0.031, 0.2, (0.0, y, z + 0.036), C["rust"], seg=14, rot=(0, math.pi / 2, 0.15 * (i - 1)), r_top=0.028)   # caramel glaze


DISHES = {
    "adobo": dish_adobo, "sinigang": dish_sinigang, "menudo": dish_menudo, "pinakbet": dish_pinakbet,
    "tinola": dish_tinola, "bicolexpress": dish_bicolexpress,
    "tortangtalong": dish_tortangtalong, "caldereta": dish_caldereta, "pancit": dish_pancit,
    "karekare": dish_karekare, "lechonkawali": dish_lechonkawali, "bananacue": dish_bananacue, "turon": dish_turon,
}


def main():
    B.OUTLINE_PROPS = False
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Dishes")
    scene.collection.children.link(coll)
    out_tmp = "/tmp/dishes"
    os.makedirs(out_tmp, exist_ok=True)
    img = B.make_palette_image(os.path.join(out_tmp, "palette.png"))
    mat = B.make_material(img)

    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    roots = {}
    for key, build in DISHES.items():
        if only and key not in only:
            continue
        p = Part()
        build(p, random.Random(7))
        roots[key] = p.to_object("Dish_" + key, mat, coll=coll)

    cam = B.setup_render_scene(scene)
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = 256
    scene.cycles.samples = 32
    for o in scene.objects:
        if o.name == "Ground":
            o.hide_render = True
    os.makedirs(UI_DIR, exist_ok=True)
    all_roots = list(roots.values())
    for key, ob in roots.items():
        for r in all_roots:
            r.hide_render = r is not ob
        bpy.context.view_layer.update()
        lo, hi = B.world_bbox(ob)
        center = (lo + hi) / 2
        size = max((hi - lo).length, 0.15)
        direction = Vector((0.55, -1.1, 1.25)).normalized()   # a bit more from above: see into the bowl
        cam.location = center + direction * size * 1.0
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 50
        cam.data.clip_start = 0.01
        scene.render.filepath = os.path.join(UI_DIR, "dish_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        print("rendered", key)


if __name__ == "__main__":
    main()
