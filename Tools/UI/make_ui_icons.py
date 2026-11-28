"""Draws the game's UI icons (original, simple line icons) as 64x64 PNGs.

    python Tools/UI/make_ui_icons.py

White line icons are tinted in code (GUI.color); star, coin and clock are drawn in colour.
Output: Assets/Carinderia/Resources/CarinderiaUI/icon_<name>.png
"""
import os

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaUI")
FONT = os.path.join(OUT, "Fredoka-Bold.ttf")
SS = 4            # supersampling
N = 64 * SS       # canvas
W = int(6.5 * SS) # line width
WHITE = (255, 255, 255, 255)


def canvas():
    im = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def p(x, y):  # 0..24 icon grid -> pixels (2px margin)
    s = (N - 8 * SS) / 24.0
    return (4 * SS + x * s, 4 * SS + y * s)


def line(d, pts, w=W, fill=WHITE):
    pts = [p(*q) for q in pts]
    d.line(pts, fill=fill, width=w, joint="curve")
    for q in (pts[0], pts[-1]):   # round caps
        r = w / 2
        d.ellipse((q[0] - r, q[1] - r, q[0] + r, q[1] + r), fill=fill)


def circle(d, cx, cy, r, w=W, fill=None, outline=WHITE):
    a, b = p(cx - r, cy - r), p(cx + r, cy + r)
    d.ellipse((a[0], a[1], b[0], b[1]), fill=fill, outline=outline, width=w if outline else 0)


def rect(d, x0, y0, x1, y1, w=W, r=2, fill=None, outline=WHITE):
    a, b = p(x0, y0), p(x1, y1)
    d.rounded_rectangle((a[0], a[1], b[0], b[1]), radius=r * SS * 2, fill=fill, outline=outline, width=w if outline else 0)


def poly(d, pts, fill=None, outline=WHITE, w=W):
    if fill: d.polygon([p(*q) for q in pts], fill=fill)
    if outline: line(d, list(pts) + [pts[0]], w=w, fill=outline)


def save(im, name):
    im.resize((64, 64), Image.LANCZOS).save(os.path.join(OUT, "icon_" + name + ".png"))


ICONS = {}


def icon(fn):
    ICONS[fn.__name__] = fn
    return fn


@icon
def pause():
    im, d = canvas()
    rect(d, 5, 3, 10, 21, fill=WHITE, outline=None, r=1.5)
    rect(d, 14, 3, 19, 21, fill=WHITE, outline=None, r=1.5)
    return im


@icon
def back():
    im, d = canvas()
    line(d, [(15, 5), (8, 12), (15, 19)])
    return im


@icon
def truck():
    im, d = canvas()
    rect(d, 2, 6, 14, 16, r=1)
    line(d, [(14, 9), (18, 9), (22, 13), (22, 16), (14, 16)])
    circle(d, 7, 18, 2.2, fill=(0, 0, 0, 0))
    circle(d, 17, 18, 2.2, fill=(0, 0, 0, 0))
    return im


@icon
def pot():
    im, d = canvas()
    line(d, [(3, 11), (21, 11)])
    d.chord((*p(4, 5), *p(20, 21)), 0, 180, outline=WHITE, width=W)
    line(d, [(9, 3), (9.8, 5.5), (9, 8)], w=int(W * 0.8))
    line(d, [(14, 3), (14.8, 5.5), (14, 8)], w=int(W * 0.8))
    return im


@icon
def table():
    im, d = canvas()
    line(d, [(3, 10), (21, 10)])
    line(d, [(6, 10), (6, 20)])
    line(d, [(18, 10), (18, 20)])
    line(d, [(8, 5), (16, 5)])
    return im


@icon
def basket():
    im, d = canvas()
    poly(d, [(3, 10), (21, 10), (19, 20), (5, 20)])
    d.arc((*p(7, 3), *p(17, 15)), 180, 360, fill=WHITE, width=W)
    return im


@icon
def box():
    im, d = canvas()
    poly(d, [(3, 8), (12, 4), (21, 8), (21, 18), (12, 21), (3, 18)])
    line(d, [(3, 8), (12, 12), (21, 8)])
    line(d, [(12, 12), (12, 21)])
    return im


@icon
def upgrade():
    im, d = canvas()
    line(d, [(12, 20), (12, 5)])
    line(d, [(5, 11), (12, 4), (19, 11)])
    return im


@icon
def staff():
    im, d = canvas()
    circle(d, 9, 8, 3.4)
    d.arc((*p(2, 13), *p(16, 27)), 180, 360, fill=WHITE, width=W)
    circle(d, 17.5, 9, 2.6)
    d.arc((*p(14, 14), *p(23, 24)), 200, 360, fill=WHITE, width=W)
    return im


@icon
def store():
    im, d = canvas()
    line(d, [(3, 10), (5, 4), (19, 4), (21, 10)])
    rect(d, 4, 10, 20, 20, r=1)
    line(d, [(10, 20), (10, 14), (14, 14), (14, 20)])
    return im


@icon
def close():
    im, d = canvas()
    line(d, [(6, 6), (18, 18)], w=int(W * 1.2))
    line(d, [(18, 6), (6, 18)], w=int(W * 1.2))
    return im


@icon
def plus():
    im, d = canvas()
    line(d, [(12, 5), (12, 19)], w=int(W * 1.3))
    line(d, [(5, 12), (19, 12)], w=int(W * 1.3))
    return im


@icon
def minus():
    im, d = canvas()
    line(d, [(5, 12), (19, 12)], w=int(W * 1.3))
    return im


@icon
def sound():
    im, d = canvas()
    poly(d, [(3, 9), (7, 9), (13, 4), (13, 20), (7, 15), (3, 15)], fill=WHITE)
    d.arc((*p(11, 7), *p(19, 17)), 300, 60, fill=WHITE, width=W)
    d.arc((*p(10, 3), *p(23, 21)), 300, 60, fill=WHITE, width=W)
    return im


@icon
def mute():
    im, d = canvas()
    poly(d, [(3, 9), (7, 9), (13, 4), (13, 20), (7, 15), (3, 15)], fill=WHITE)
    line(d, [(16, 9), (22, 15)])
    line(d, [(22, 9), (16, 15)])
    return im


@icon
def check():
    im, d = canvas()
    line(d, [(5, 12), (10, 17), (19, 7)], w=int(W * 1.2))
    return im


@icon
def broom():
    im, d = canvas()
    line(d, [(18, 3), (11, 13)])
    poly(d, [(8, 12), (14, 15), (11, 21), (4, 18)], fill=WHITE)
    return im


# ---- coloured icons ---------------------------------------------------------------------
@icon
def star():
    im, d = canvas()
    import math
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        r = 10.5 if i % 2 == 0 else 4.6
        pts.append((12 + r * math.cos(a), 12.6 + r * math.sin(a)))
    poly(d, pts, fill=(255, 201, 60, 255), outline=(224, 162, 30, 255), w=int(W * 0.6))
    return im


@icon
def coin():
    im, d = canvas()
    circle(d, 12, 12, 10.5, fill=(255, 201, 60, 255), outline=(224, 162, 30, 255), w=int(W * 0.7))
    circle(d, 12, 12, 7.5, fill=None, outline=(240, 182, 40, 255), w=int(W * 0.35))
    f = ImageFont.truetype(FONT, int(N * 0.5))
    d.text((N / 2, N / 2 + SS), "₱", font=f, fill=(181, 122, 16, 255), anchor="mm")
    return im


@icon
def clock():
    im, d = canvas()
    red = (232, 88, 74, 255)
    circle(d, 12, 12, 9.5, outline=red)
    line(d, [(12, 6.5), (12, 12), (16, 14)], fill=red)
    return im


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, fn in ICONS.items():
        save(fn(), name)
    print(len(ICONS), "icons ->", os.path.normpath(OUT))
