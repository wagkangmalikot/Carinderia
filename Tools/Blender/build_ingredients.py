"""
Kain Na! ingredient models -> thumbnails for the Order panel.

Builds one small 3D model per ingredient with the same palette, rounded parts and smooth shading as the
rest of the game (build_assets.py), renders each on a transparent background, and writes
Assets/Carinderia/Resources/CarinderiaUI/ing_<id>.png (256 x 256).

    python3 Tools/Blender/build_ingredients.py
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


def bottle(p, body, cap, label, h=0.3, r=0.065):
    p.cyl(r, h * 0.62, (0, 0, h * 0.31), body, seg=20)                       # body
    p.cyl(r, h * 0.12, (0, 0, h * 0.68), body, seg=20, r_top=r * 0.42)       # shoulder
    p.cyl(r * 0.42, h * 0.16, (0, 0, h * 0.82), body, seg=16)                # neck
    p.cyl(r * 0.5, h * 0.08, (0, 0, h * 0.94), cap, seg=16)                  # cap
    p.cyl(r * 1.01, h * 0.24, (0, 0, h * 0.33), label, seg=20, caps=False)   # label


def ing_baboy(p):
    p.cyl(0.17, 0.05, (0, 0, 0.025), C["steel"], seg=24, r_top=0.2)          # basin
    spots = [(-0.06, -0.03, 0), (0.05, -0.05, 0), (0.0, 0.05, 0), (-0.07, 0.06, 1), (0.07, 0.04, 1), (0.0, -0.01, 2)]
    for i, (x, y, layer) in enumerate(spots):
        z = 0.08 + layer * 0.055
        p.box((0.085, 0.075, 0.06), (x, y, z), C["pork_light"], rot=(0.2 * i, 0.15, 0.6 * i))
        p.box((0.087, 0.077, 0.018), (x, y, z + 0.032), C["cream_white"], rot=(0.2 * i, 0.15, 0.6 * i))   # fat cap


def ing_toyo(p):
    bottle(p, C["soy"], C["red"], C["cream_white"])


def ing_suka(p):
    bottle(p, C["cream_white"], C["blue"], C["sky"])


def ing_mantika(p):
    bottle(p, C["butter"], C["leaf_dark"], C["red"], h=0.34, r=0.07)


def ing_bawang(p):
    for k in range(7):
        a = k * math.tau / 7
        p.sphere(0.06, (math.cos(a) * 0.05, math.sin(a) * 0.05, 0.08), C["cream_white"], scale=(0.8, 0.8, 1.2), seg=16, rings=12)
    p.sphere(0.07, (0, 0, 0.1), C["white"], scale=(1, 1, 1.25), seg=18, rings=12)
    p.cyl(0.012, 0.06, (0, 0, 0.2), C["khaki"], seg=8, r_top=0.006)              # dry stem


def ing_sibuyas(p):
    p.sphere(0.1, (0, 0, 0.1), C["eggplant"], scale=(1, 1, 0.9), seg=22, rings=14)
    p.cyl(0.03, 0.06, (0, 0, 0.2), C["eggplant"], seg=12, r_top=0.008)          # tapered top
    p.sphere(0.02, (0, 0, 0.012), C["khaki"], scale=(1, 1, 0.5), seg=8, rings=6)   # roots


def ing_kamatis(p):
    p.sphere(0.1, (0, 0, 0.09), C["tomato"], scale=(1, 1, 0.82), seg=22, rings=14)
    for k in range(5):
        a = k * math.tau / 5
        p.box((0.05, 0.016, 0.008), (math.cos(a) * 0.025, math.sin(a) * 0.025, 0.172), C["leaf"], rot=(0, 0, a))
    p.cyl(0.006, 0.03, (0, 0, 0.185), C["leaf"], seg=6)


def ing_sampalok(p):
    p.box((0.2, 0.03, 0.26), (0, 0, 0.13), C["leaf_light"], rot=(0.15, 0, 0))     # sachet
    p.box((0.21, 0.032, 0.03), (0, 0, 0.255), C["leaf_dark"], rot=(0.15, 0, 0))   # crimped top
    p.sphere(0.05, (0, -0.03, 0.12), C["cocoa"], scale=(1.3, 0.3, 0.7), seg=12, rings=8)   # tamarind pod print
    p.sphere(0.03, (0.04, -0.033, 0.18), C["kalabasa"], scale=(1, 0.3, 1), seg=10, rings=6)


def ing_gulay_sinigang(p):
    for k in range(4):                                                         # kangkong leaves
        p.sphere(0.06, (-0.06 + k * 0.035, 0.03, 0.1 + 0.03 * (k % 2)), C["leaf_light"] if k % 2 else C["leaf_dark"],
                 scale=(0.5, 0.25, 1.4), seg=12, rings=8, rot=(0.3, 0.4 - k * 0.25, 0))
    p.cyl(0.035, 0.2, (0.06, -0.04, 0.05), C["white"], seg=16, r_top=0.012, rot=(0, math.pi / 2.2, 0.4))   # labanos
    for k in range(3):                                                         # sitaw
        p.cyl(0.008, 0.26, (-0.02 + k * 0.02, -0.07, 0.025), C["green"], seg=8, rot=(0, math.pi / 2, 0.2 + k * 0.1))


def ing_tomato_sauce(p):
    p.cyl(0.075, 0.17, (0, 0, 0.085), C["red"], seg=24)
    p.cyl(0.076, 0.08, (0, 0, 0.09), C["cream_white"], seg=24, caps=False)
    p.cyl(0.07, 0.01, (0, 0, 0.175), C["steel"], seg=24)
    p.sphere(0.03, (0, -0.075, 0.09), C["tomato"], scale=(1, 0.3, 1), seg=12, rings=8)   # tomato print


def ing_patatas_karot(p):
    p.sphere(0.075, (-0.05, 0.02, 0.06), C["potato"], scale=(1.3, 1, 0.8), seg=18, rings=12)
    for k in range(4):
        p.sphere(0.008, (-0.05 + (k - 1.5) * 0.03, -0.055, 0.07 + (k % 2) * 0.015), C["cocoa"], seg=6, rings=4)
    p.cyl(0.035, 0.24, (0.06, -0.03, 0.04), C["carrot"], seg=16, r_top=0.006, rot=(0, math.pi / 2.3, -0.5))
    for k in range(3):
        p.box((0.012, 0.012, 0.07), (-0.0 - k * 0.01, 0.025 + k * 0.012, 0.09), C["leaf"], rot=(0.4 * (k - 1), -0.6, 0))


def ing_gulay_pinakbet(p):
    p.sphere(0.05, (-0.04, 0.02, 0.05), C["eggplant"], scale=(2.4, 1, 1), seg=18, rings=12, rot=(0, 0, 0.4))   # talong
    p.cyl(0.02, 0.03, (-0.15, -0.025, 0.05), C["leaf"], seg=10, rot=(0, math.pi / 2, 0.4))
    p.box((0.13, 0.05, 0.08), (0.08, 0.06, 0.04), C["kalabasa"], rot=(0, 0, -0.3))                           # kalabasa
    p.box((0.13, 0.052, 0.02), (0.08, 0.06, 0.085), C["leaf_dark"], rot=(0, 0, -0.3))
    p.cyl(0.018, 0.13, (0.04, -0.08, 0.02), C["leaf_light"], seg=8, r_top=0.006, rot=(0, math.pi / 2, 0.1))     # okra
    p.cyl(0.03, 0.18, (0.02, 0.0, 0.11), C["green"], seg=12, r_top=0.018, rot=(0, math.pi / 2, 1.2))           # ampalaya


def ing_bagoong(p):
    p.cyl(0.075, 0.13, (0, 0, 0.065), C["glass"], seg=24)
    p.cyl(0.07, 0.09, (0, 0, 0.05), C["coral"], seg=24)                        # paste inside
    p.cyl(0.08, 0.035, (0, 0, 0.145), C["red"], seg=24)                        # lid
    p.cyl(0.076, 0.05, (0, 0, 0.07), C["cream_white"], seg=24, caps=False)


def ing_bigas(p):
    p.box((0.22, 0.16, 0.24), (0, 0, 0.12), C["cream_white"], rnd=0.05)        # sack
    p.cyl(0.05, 0.05, (0, 0, 0.265), C["cream_white"], seg=14, r_top=0.03)     # gathered top
    p.cyl(0.035, 0.02, (0, 0, 0.255), C["khaki"], seg=12, caps=False)          # tie
    p.box((0.18, 0.012, 0.07), (0, -0.081, 0.12), C["blue"], rnd=0.008)        # label band
    p.sphere(0.03, (0, -0.088, 0.12), C["rice"], scale=(1, 0.3, 0.6), seg=10, rings=6)


def ing_saba(p):
    for k in range(4):                                                          # a hand of saba bananas
        y = (k - 1.5) * 0.055
        p.cyl(0.034, 0.24, (0.0, y, 0.05 + abs(k - 1.5) * 0.012), C["tarp_yellow"], seg=14, r_top=0.024,
              rot=(0.0, math.pi / 2 - 0.25, (k - 1.5) * 0.12))
        p.sphere(0.014, (0.115, y, 0.085 + abs(k - 1.5) * 0.012), C["cocoa"], seg=8, rings=6)   # tip
    p.box((0.05, 0.22, 0.05), (-0.12, 0.0, 0.035), C["leaf_dark"], rnd=0.015)  # crown


def ing_asukal(p):
    p.box((0.2, 0.15, 0.2), (0, 0, 0.1), C["cardboard"], rnd=0.03)            # paper bag
    p.sphere(0.085, (0, 0, 0.2), C["cocoa"], scale=(1.05, 0.8, 0.45), seg=18, rings=10)   # brown sugar heap
    p.box((0.12, 0.012, 0.06), (0, -0.077, 0.1), C["red"], rnd=0.006)          # label


def ing_lumpia_wrapper(p):
    for k in range(6):                                                          # a stack of square wrappers
        p.box((0.22, 0.22, 0.012), (0, 0, 0.01 + k * 0.014), C["cream_white"], rot=(0, 0, k * 0.08), rnd=0.004)
    p.box((0.24, 0.05, 0.1), (0, 0, 0.05), C["blue"], rnd=0.01)                # paper band


def ing_softdrinks(p):
    p.box((0.3, 0.2, 0.12), (0, 0, 0.06), C["red"], rnd=0.02)                  # plastic crate
    for bx in range(3):
        for by in range(2):
            x, y = -0.09 + bx * 0.09, -0.045 + by * 0.09
            p.cyl(0.03, 0.16, (x, y, 0.16), C["soy"], seg=14)                  # bottle
            p.cyl(0.016, 0.05, (x, y, 0.265), C["soy"], seg=10)                # neck
            p.cyl(0.018, 0.012, (x, y, 0.295), C["red"], seg=10)               # cap


def ing_gulaman(p):
    p.cyl(0.07, 0.17, (0, 0, 0.085), C["cocoa"], seg=24)                        # arnibal drink in a glass
    p.cyl(0.074, 0.025, (0, 0, 0.17), C["glass"], seg=24, caps=False)          # glass rim
    for k in range(6):                                                          # sago pearls on top
        a = k * 1.05
        p.sphere(0.013, (math.cos(a) * 0.035, math.sin(a) * 0.035, 0.172), C["cream_white"], seg=8, rings=6)
    p.box((0.032, 0.032, 0.03), (0.0, 0.0, 0.175), C["green"], rnd=0.006)      # gulaman cube
    p.cyl(0.007, 0.2, (0.03, 0.02, 0.22), C["red"], seg=8, rot=(0.25, 0.15, 0))  # straw


def ing_liempo(p):
    p.box((0.3, 0.2, 0.03), (0, 0, 0.015), C["wood"], rnd=0.008)                # chopping board
    for k, col in enumerate(("pork_light", "cream_white", "pork_light", "cream_white", "pork_cooked")):
        p.box((0.2, 0.12, 0.022), (0, 0, 0.042 + k * 0.022), C[col], rnd=0.004)  # layered pork belly
    p.box((0.2, 0.12, 0.006), (0, 0, 0.152), C["butter"], rnd=0.002)           # skin


def ing_lechon_sauce(p):
    p.cyl(0.07, 0.15, (0, 0, 0.075), C["cocoa"], seg=24)                        # thick liver sauce in the jar
    p.cyl(0.071, 0.03, (0, 0, 0.135), C["glass"], seg=24, caps=False)          # empty glass at the top
    p.cyl(0.074, 0.035, (0, 0, 0.165), C["mustard"], seg=24)                    # lid
    p.cyl(0.071, 0.05, (0, 0, 0.08), C["red"], seg=24, caps=False)             # label


def ing_buntot(p):
    p.cyl(0.17, 0.05, (0, 0, 0.025), C["steel"], seg=24, r_top=0.2)            # basin
    for i, (x, y, z) in enumerate([(-0.06, -0.03, 0.07), (0.06, -0.02, 0.07), (0.0, 0.06, 0.07), (0.0, 0.0, 0.12)]):
        rot = (0.3 * i, 0.4, 0.5 * i)
        p.cyl(0.055, 0.045, (x, y, z), C["chili"], seg=16, rot=rot)            # oxtail slice
        p.cyl(0.024, 0.047, (x, y, z), C["cream_white"], seg=12, rot=rot)      # bone


def ing_mani(p):
    p.cyl(0.07, 0.14, (0, 0, 0.07), C["mustard"], seg=24)                       # peanut butter in the jar
    p.cyl(0.071, 0.025, (0, 0, 0.128), C["glass"], seg=24, caps=False)
    p.cyl(0.074, 0.03, (0, 0, 0.152), C["red"], seg=24)                         # lid
    for k in range(5):                                                         # a few peanuts in front
        x, y = -0.11 + k * 0.05, -0.1 + (k % 2) * 0.03
        p.sphere(0.02, (x, y, 0.02), C["khaki"], scale=(1.6, 1, 1), seg=10, rings=6, rot=(0, 0, k * 0.7))


def ing_gulay_karekare(p):
    for k in range(5):                                                         # sitaw bundle
        p.cyl(0.009, 0.28, (-0.02, -0.07 + k * 0.012, 0.02 + (k % 2) * 0.012), C["leaf_light"], seg=8,
              rot=(0, math.pi / 2, 0.08 * (k - 2)))
    p.box((0.02, 0.08, 0.02), (-0.02, -0.046, 0.03), C["red"], rnd=0.005)     # tie
    p.sphere(0.04, (0.06, 0.05, 0.04), C["eggplant"], scale=(2.4, 1, 1), seg=18, rings=12, rot=(0, 0, -0.3))   # talong
    p.cyl(0.03, 0.12, (-0.08, 0.06, 0.06), C["cream_white"], seg=12, rot=(0, math.pi / 2, 0.3))               # pechay stem
    for k in range(3):
        p.sphere(0.045, (-0.13 + k * 0.025, 0.06 + (k - 1) * 0.03, 0.07), C["leaf_dark"], scale=(1.4, 0.9, 0.4), seg=12, rings=8)


def ing_lpg(p):
    p.cyl(0.11, 0.26, (0, 0, 0.15), C["red"], seg=24)                             # LPG cylinder
    p.sphere(0.11, (0, 0, 0.28), C["red"], scale=(1, 1, 0.45), seg=24, rings=12)  # domed top
    p.cyl(0.115, 0.03, (0, 0, 0.02), C["steel_dark"], seg=24)                      # foot ring
    p.cyl(0.075, 0.07, (0, 0, 0.34), C["steel_dark"], seg=20, caps=False)          # collar (handle guard)
    p.cyl(0.02, 0.05, (0, 0, 0.33), C["steel"], seg=12)                            # valve
    p.box((0.06, 0.02, 0.015), (0.025, 0, 0.36), C["mustard"], rnd=0.004)          # valve lever
    p.box((0.12, 0.004, 0.06), (0, -0.111, 0.16), C["white"], rnd=0.003)           # label


def ing_supot(p):
    for i in range(3):                                                             # stack of styro boxes
        z = 0.03 + i * 0.065
        p.box((0.26, 0.2, 0.05), (-0.03, 0.02, z), C["white"], rnd=0.012)
        p.box((0.262, 0.202, 0.006), (-0.03, 0.02, z + 0.012), C["monobloc"], rnd=0.002)   # lid seam
    p.box((0.13, 0.05, 0.2), (0.12, -0.08, 0.1), C["blue"], rnd=0.02)              # plastic bag (sando)
    p.box((0.03, 0.052, 0.05), (0.08, -0.08, 0.22), C["blue"], rnd=0.01)           # bag handles
    p.box((0.03, 0.052, 0.05), (0.16, -0.08, 0.22), C["blue"], rnd=0.01)


def ing_manok(p):
    for x, y, a in [(-0.07, 0.03, 0.5), (0.07, -0.03, -0.7)]:                        # two drumsticks
        p.sphere(0.075, (x, y, 0.06), C["butter"], scale=(1.25, 0.9, 0.8), seg=16, rings=10)
        dx, dy = math.cos(a), math.sin(a)
        p.cyl(0.018, 0.11, (x + dx * 0.11, y + dy * 0.11, 0.06), C["cream_white"], seg=10, rot=(0, math.pi / 2, a))
        p.sphere(0.028, (x + dx * 0.17, y + dy * 0.17, 0.06), C["cream_white"], seg=10, rings=8)


def ing_luya(p):
    for x, y, r in [(0.0, 0.0, 0.07), (0.085, 0.02, 0.048), (-0.08, -0.015, 0.052), (0.02, 0.07, 0.036), (0.13, 0.055, 0.03)]:
        p.sphere(r, (x, y, r * 0.8), C["potato"], scale=(1.2, 0.9, 0.8), seg=14, rings=8)


def ing_gulay_tinola(p):
    p.sphere(0.075, (-0.06, 0.0, 0.08), C["leaf_light"], scale=(0.85, 0.85, 1.1), seg=16, rings=10)   # sayote
    for i in range(12):                                                              # malunggay
        a = i / 12 * math.tau
        p.sphere(0.028, (0.08 + math.cos(a) * 0.055, math.sin(a) * 0.055, 0.025 + (i % 3) * 0.012), C["leaf_dark"], scale=(1.3, 0.9, 0.35), seg=10, rings=6)


def ing_gata(p):
    p.cyl(0.08, 0.17, (0.0, 0.0, 0.085), C["white"], seg=20)                          # can of coconut milk
    p.cyl(0.082, 0.08, (0.0, 0.0, 0.085), C["leaf"], seg=20)
    p.cyl(0.07, 0.008, (0.0, 0.0, 0.173), C["cream_white"], seg=20)


def ing_sili(p):
    for i, col in enumerate(["green", "green", "chili"]):
        y = -0.055 + i * 0.055
        p.cyl(0.026, 0.22, (0.0, y, 0.03), C[col], seg=10, rot=(0, math.pi / 2, 0.18 * (i - 1)), r_top=0.006)
        p.cyl(0.008, 0.035, (-0.12, y - 0.02 * (i - 1), 0.03), C["leaf_dark"], seg=8, rot=(0, math.pi / 2, 0.18 * (i - 1)))


def ing_talong(p):
    for y, a in [(-0.04, 0.12), (0.045, -0.1)]:
        p.cyl(0.038, 0.2, (0.0, y, 0.045), C["eggplant"], seg=14, rot=(0, math.pi / 2, a), r_top=0.026)
        p.sphere(0.039, (-0.1 * math.cos(a), y - 0.1 * math.sin(a), 0.045), C["eggplant"], seg=12, rings=8)
        p.cyl(0.014, 0.04, (0.115 * math.cos(a), y + 0.115 * math.sin(a), 0.045), C["leaf_dark"], seg=8, rot=(0, math.pi / 2, a))


def ing_itlog(p):
    for x, y in [(-0.07, 0.0), (0.04, 0.05), (0.05, -0.055)]:
        p.sphere(0.055, (x, y, 0.065), C["cream_white"], scale=(0.9, 0.9, 1.2), seg=16, rings=10)


def ing_baka(p):
    for x, y, z in [(-0.06, 0.02, 0.045), (0.055, 0.035, 0.045), (0.01, -0.06, 0.045), (0.0, 0.005, 0.115)]:
        p.box((0.085, 0.08, 0.07), (x, y, z), C["chili"], rnd=0.016, rot=(0, 0, x * 5))
        p.box((0.087, 0.082, 0.012), (x, y, z + 0.035), C["cream_white"], rnd=0.004, rot=(0, 0, x * 5))


def ing_pancit(p):
    p.box((0.24, 0.17, 0.06), (0.0, 0.0, 0.03), C["butter"], rnd=0.025)               # dried noodle cake
    for i in range(9):
        p.cyl(0.006, 0.23, (0.0, -0.068 + i * 0.017, 0.064), C["mustard"], seg=6, rot=(0, math.pi / 2, 0.05 * ((i % 3) - 1)))
    p.box((0.07, 0.175, 0.068), (0.0, 0.0, 0.032), C["chili"], rnd=0.006)             # wrapper band


INGREDIENTS = {
    "talong": ing_talong, "itlog": ing_itlog, "baka": ing_baka, "pancit": ing_pancit,
    "manok": ing_manok, "luya": ing_luya, "gulay_tinola": ing_gulay_tinola, "gata": ing_gata, "sili": ing_sili,
    "baboy": ing_baboy, "toyo": ing_toyo, "suka": ing_suka, "bawang": ing_bawang, "sibuyas": ing_sibuyas,
    "kamatis": ing_kamatis, "mantika": ing_mantika, "sampalok": ing_sampalok, "gulay_sinigang": ing_gulay_sinigang,
    "tomato_sauce": ing_tomato_sauce, "patatas_karot": ing_patatas_karot, "gulay_pinakbet": ing_gulay_pinakbet,
    "bagoong": ing_bagoong, "bigas": ing_bigas,
    "saba": ing_saba, "asukal": ing_asukal, "lumpia_wrapper": ing_lumpia_wrapper,
    "softdrinks": ing_softdrinks, "gulaman": ing_gulaman,
    "liempo": ing_liempo, "lechon_sauce": ing_lechon_sauce, "buntot": ing_buntot, "mani": ing_mani,
    "gulay_karekare": ing_gulay_karekare, "lpg": ing_lpg, "supot": ing_supot,
}


def main():
    B.OUTLINE_PROPS = False   # no ink hulls on icons: in a Cycles render they shade the whole model dark
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Ingredients")
    scene.collection.children.link(coll)
    out_tmp = "/tmp/ingredients"
    os.makedirs(out_tmp, exist_ok=True)
    img = B.make_palette_image(os.path.join(out_tmp, "palette.png"))
    mat = B.make_material(img)

    roots = {}
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    for key, build in INGREDIENTS.items():
        if only and key not in only:
            continue
        p = Part()
        build(p)
        roots[key] = p.to_object("Ing_" + key, mat, coll=coll)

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
        direction = Vector((0.75, -1.4, 0.95)).normalized()
        cam.location = center + direction * size * 1.34
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 50
        cam.data.clip_start = 0.01
        scene.render.filepath = os.path.join(UI_DIR, "ing_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        print("rendered", key)


if __name__ == "__main__":
    main()
