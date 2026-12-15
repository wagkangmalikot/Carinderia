"""Kain Na! brand set (badge direction): app icons, wordmark, feature graphic."""
import math
import cairocffi as cairo
from draw import (hexc, rrect, stroke_fill, rice_dome, adobo, egg, bowl, BROWN, CREAM)

RED = hexc('e8443a')
ORANGE = hexc('ff8a1f')
ORANGE_D = hexc('d9661a')


def gingham(c, w, h, s=64, base=RED):
    c.rectangle(0, 0, w, h)
    c.set_source_rgb(*base)
    c.fill()
    c.set_source_rgba(1, 1, 1, 0.24)
    for x in range(0, int(w) + s, s * 2):
        c.rectangle(x, 0, s, h)
        c.fill()
    for y in range(0, int(h) + s, s * 2):
        c.rectangle(0, y, w, s)
        c.fill()
    # soft vignette
    g = cairo.RadialGradient(w / 2, h / 2, min(w, h) * 0.3, w / 2, h / 2, max(w, h) * 0.75)
    g.add_color_stop_rgba(0, 0, 0, 0, 0)
    g.add_color_stop_rgba(1, 0.25, 0.02, 0, 0.35)
    c.rectangle(0, 0, w, h)
    c.set_source(g)
    c.fill()


def steam_tinted(c, x, y, h, lw=18, wobble=16, col=hexc('f0a64a')):
    c.save()
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    c.set_source_rgba(*col, 0.95)
    c.set_line_width(lw)
    c.move_to(x, y)
    seg = h / 3
    for i in range(3):
        d = wobble if i % 2 == 0 else -wobble
        c.curve_to(x + d, y - seg * (i + 0.33), x - d, y - seg * (i + 0.66), x, y - seg * (i + 1))
    c.stroke()
    c.restore()


def bowl_scene(c, cx, rim_y, scale):
    """Steaming bowl of rice + adobo + egg; rim at rim_y; scale 1 = bowl width 492."""
    k = scale
    for dx in (-0.16, 0, 0.16):
        steam_tinted(c, cx + dx * 492 * k, rim_y - 235 * k, 135 * k, lw=18 * k, wobble=16 * k)
    rice_dome(c, cx, rim_y, 380 * k, 215 * k)
    egg(c, cx - 88 * k, rim_y - 92 * k, 44 * k)
    adobo(c, cx + 62 * k, rim_y - 118 * k, 40 * k, 0.4)
    adobo(c, cx + 118 * k, rim_y - 62 * k, 34 * k, -0.3)
    adobo(c, cx + 10 * k, rim_y - 52 * k, 30 * k, 0.9)
    c.save()
    c.translate(cx, rim_y)
    c.scale(k, k)
    bowl(c, 0, 0, 492, 195)
    c.restore()


def seal(c, cx, cy, R):
    """Cream round seal with the bowl inside."""
    # drop shadow
    c.arc(cx + R * 0.02, cy + R * 0.05, R, 0, 2 * math.pi)
    c.set_source_rgba(0.2, 0.03, 0, 0.35)
    c.fill()
    c.arc(cx, cy, R, 0, 2 * math.pi)
    g = cairo.RadialGradient(cx - R * 0.3, cy - R * 0.4, R * 0.1, cx, cy, R)
    g.add_color_stop_rgb(0, 1, 0.985, 0.94)
    g.add_color_stop_rgb(1, *hexc('fbe8c6'))
    stroke_fill(c, g, lw=R * 0.06)
    c.arc(cx, cy, R * 0.88, 0, 2 * math.pi)
    c.set_source_rgba(*hexc('f0a64a'), 0.55)
    c.set_line_width(R * 0.025)
    c.set_dash([R * 0.05, R * 0.04])
    c.stroke()
    c.set_dash([])
    bowl_scene(c, cx, cy + R * 0.20, R / 378.0 * 0.97)


def ribbon(c, cx, cy, w, h, text, size, fill=ORANGE):
    """Banner with folded tails; text centred at (cx, cy)."""
    lw = h * 0.1
    tail_w, drop = h * 0.75, h * 0.28
    for side in (-1, 1):
        x_in = cx + side * (w / 2 - tail_w * 0.15)
        x_out = cx + side * (w / 2 + tail_w)
        c.move_to(x_in, cy - h / 2 + drop)
        c.line_to(x_out, cy - h / 2 + drop)
        c.line_to(x_out - side * tail_w * 0.38, cy + drop * 0.5)
        c.line_to(x_out, cy + h / 2 + drop)
        c.line_to(x_in, cy + h / 2 + drop)
        c.close_path()
        stroke_fill(c, ORANGE_D, lw=lw)
        # fold
        c.move_to(cx + side * w / 2, cy + h / 2)
        c.line_to(x_in, cy + h / 2 + drop)
        c.line_to(x_in, cy + h / 2)
        c.close_path()
        stroke_fill(c, hexc('9c4512'), lw=lw * 0.8)
    rrect(c, cx - w / 2, cy - h / 2, w, h, h * 0.16)
    g = cairo.LinearGradient(0, cy - h / 2, 0, cy + h / 2)
    g.add_color_stop_rgb(0, *hexc('ffa13d'))
    g.add_color_stop_rgb(1, *fill)
    stroke_fill(c, g, lw=lw)
    c.rectangle(cx - w / 2 + lw, cy - h / 2 + lw * 0.9, w - 2 * lw, h * 0.12)
    c.set_source_rgba(1, 1, 1, 0.25)
    c.fill()
    word(c, text, cx, cy + size * 0.36, size, fill=(1, 1, 1), lw=size * 0.14, shadow=False)


def word(c, txt, x, y, size, fill=ORANGE, lw=None, shadow=True, highlight=False):
    lw = lw or size * 0.16
    c.select_font_face('Fredoka', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD)
    c.set_font_size(size)
    xb, yb, tw, th, xa, ya = c.text_extents(txt)
    tx = x - tw / 2 - xb
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    if shadow:
        c.move_to(tx + size * 0.04, y + size * 0.07)
        c.text_path(txt)
        c.set_source_rgba(0.25, 0.08, 0.0, 0.35)
        c.set_line_width(lw)
        c.stroke_preserve()
        c.fill()
    c.move_to(tx, y)
    c.text_path(txt)
    c.set_source_rgb(*BROWN)
    c.set_line_width(lw)
    c.stroke_preserve()
    g = cairo.LinearGradient(0, y - th, 0, y)
    g.add_color_stop_rgb(0, *[min(1, v * 1.15) for v in fill])
    g.add_color_stop_rgb(1, *[v * 0.9 for v in fill])
    c.set_source(g)
    c.fill()
    if highlight:   # glossy top band inside the letters
        c.save()
        c.move_to(tx, y)
        c.text_path(txt)
        c.clip()
        c.rectangle(tx - 10, y - th - 4, tw + 20, th * 0.32)
        c.set_source_rgba(1, 1, 1, 0.35)
        c.fill()
        c.restore()
    return tw


def badge(c, S, cx, cy, k=1.0):
    """Seal + ribbon, sized for a 1024 canvas at k=1."""
    R = 378 * k
    seal(c, cx, cy - 47 * k, R)
    ribbon(c, cx, cy + 260 * k, 760 * k, 150 * k, 'KAIN NA!', 128 * k)


def surface(w, h):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, int(w), int(h))
    return s, cairo.Context(s)


def icon_full(path, S=1024):
    s, c = surface(S, S)
    gingham(c, S, S)
    badge(c, S, S / 2, S / 2, 1.0)
    s.write_to_png(path)


def adaptive_bg(path, S=1024):
    s, c = surface(S, S)
    gingham(c, S, S, s=int(64 * 1.0))
    s.write_to_png(path)


def adaptive_fg(path, S=1024):
    """Foreground layer: everything inside the 66/108 safe circle (launchers crop to a circle or squircle)."""
    s, c = surface(S, S)
    k = 0.56
    badge(c, S, S / 2, S / 2 + 10, k)
    s.write_to_png(path)


def icon_round(path, S=1024):
    s, c = surface(S, S)
    c.arc(S / 2, S / 2, S / 2, 0, 2 * math.pi)
    c.clip()
    gingham(c, S, S)
    badge(c, S, S / 2, S / 2 + 6, 0.82)
    s.write_to_png(path)


def wordmark(path, W=1600, H=800, bowl_side=True):
    """Title-screen / splash logo: the bowl, 'Kain Na!' and a 'Turo-Turo Tycoon' ribbon on transparency."""
    s, c = surface(W, H)
    # bowl, slightly larger, on the left
    bowl_scene(c, W * 0.185, H * 0.64, 0.92)
    word(c, 'Kain Na!', W * 0.665, H * 0.53, 255, fill=ORANGE, lw=40, highlight=True)
    ribbon(c, W * 0.665, H * 0.75, 700, 116, 'Turo-Turo Tycoon', 74)
    s.write_to_png(path)


def feature(path, wordmark_png, W=1024, H=500):
    s, c = surface(W, H)
    g = cairo.LinearGradient(0, 0, 0, H)
    g.add_color_stop_rgb(0, *hexc('fff4dc'))
    g.add_color_stop_rgb(1, *hexc('ffd99a'))
    c.rectangle(0, 0, W, H)
    c.set_source(g)
    c.fill()
    # sun rays from the logo centre
    c.save()
    c.set_source_rgba(1, 1, 1, 0.35)
    cx, cy = W / 2, H * 0.42
    for i in range(24):
        a0 = i * 2 * math.pi / 24
        a1 = a0 + math.pi / 24
        c.move_to(cx, cy)
        c.line_to(cx + math.cos(a0) * 1200, cy + math.sin(a0) * 1200)
        c.line_to(cx + math.cos(a1) * 1200, cy + math.sin(a1) * 1200)
        c.close_path()
        c.fill()
    c.restore()
    # gingham tablecloth along the bottom
    band = 92
    c.save()
    c.rectangle(0, H - band, W, band)
    c.clip()
    c.translate(0, H - band)
    gingham(c, W, band, s=23)
    c.restore()
    c.rectangle(0, H - band - 8, W, 8)
    c.set_source_rgb(*hexc('a52a22'))
    c.fill()
    logo = cairo.ImageSurface.create_from_png(wordmark_png)
    sc = 920 / logo.get_width()
    c.save()
    c.translate((W - 920) / 2, (H - band - logo.get_height() * sc) / 2 + 8)
    c.scale(sc, sc)
    c.set_source_surface(logo, 0, 0)
    c.paint()
    c.restore()
    s.write_to_png(path)


if __name__ == '__main__':
    icon_full('icon.png')
    adaptive_bg('icon_adaptive_bg.png')
    adaptive_fg('icon_adaptive_fg.png')
    icon_round('icon_round.png')
    wordmark('wordmark.png')
    feature('feature.png', 'wordmark.png')
