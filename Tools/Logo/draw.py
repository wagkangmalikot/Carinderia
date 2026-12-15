"""Kain Na! icon concepts, drawn with cairo at 1024 px."""
import math, random, sys
import cairocffi as cairo

S = 1024
BROWN = (0.30, 0.17, 0.09)
CREAM = (1.0, 0.965, 0.898)


def hexc(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def rrect(c, x, y, w, h, r):
    c.new_sub_path()
    c.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    c.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    c.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    c.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    c.close_path()


def stroke_fill(c, fill, lw=14, stroke=BROWN):
    c.set_source_rgb(*fill) if isinstance(fill, tuple) else c.set_source(fill)
    c.fill_preserve()
    c.set_source_rgb(*stroke)
    c.set_line_width(lw)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    c.stroke()


def sunburst(c, cx, cy, inner, outer, n=18, col1=hexc('ffb238'), col2=hexc('ff9a1f')):
    g = cairo.RadialGradient(cx, cy, 0, cx, cy, outer)
    g.add_color_stop_rgb(0, *hexc('ffd36e'))
    g.add_color_stop_rgb(1, *col2)
    c.rectangle(0, 0, S, S)
    c.set_source(g)
    c.fill()
    c.save()
    c.set_source_rgba(1, 1, 1, 0.13)
    for i in range(n):
        a0 = i * 2 * math.pi / n
        a1 = a0 + math.pi / n
        c.move_to(cx, cy)
        c.line_to(cx + math.cos(a0) * outer * 2, cy + math.sin(a0) * outer * 2)
        c.line_to(cx + math.cos(a1) * outer * 2, cy + math.sin(a1) * outer * 2)
        c.close_path()
        c.fill()
    c.restore()


def steam(c, x, y, h, lw=22, alpha=1.0, wobble=26):
    c.save()
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    for width, col in ((lw + 12, (*BROWN, 0.0)), (lw, (1, 1, 1, alpha))):
        c.set_source_rgba(*col)
        c.set_line_width(width)
        c.move_to(x, y)
        seg = h / 3
        for i in range(3):
            d = wobble if i % 2 == 0 else -wobble
            c.curve_to(x + d, y - seg * (i + 0.33), x - d, y - seg * (i + 0.66), x, y - seg * (i + 1))
        c.stroke()
    c.restore()


def bowl(c, cx, top, w, h, body=hexc('e8503f'), rim=hexc('ffcc4d')):
    """Bowl whose rim (top edge) is at y=top, centered cx."""
    # shadow
    c.save()
    c.translate(cx, top + h + 18)
    c.scale(w * 0.42, 22)
    c.arc(0, 0, 1, 0, 2 * math.pi)
    c.restore()
    c.set_source_rgba(0.25, 0.1, 0.0, 0.25)
    c.fill()
    # body
    c.move_to(cx - w / 2, top)
    c.curve_to(cx - w / 2, top + h * 0.75, cx - w * 0.22, top + h, cx, top + h)
    c.curve_to(cx + w * 0.22, top + h, cx + w / 2, top + h * 0.75, cx + w / 2, top)
    c.close_path()
    g = cairo.LinearGradient(cx - w / 2, 0, cx + w / 2, 0)
    g.add_color_stop_rgb(0, *[v * 1.0 for v in body])
    g.add_color_stop_rgb(0.65, *body)
    g.add_color_stop_rgb(1, *[v * 0.78 for v in body])
    stroke_fill(c, g)
    # zigzag band (banig-like) on the bowl
    c.save()
    c.move_to(cx - w / 2, top)
    c.curve_to(cx - w / 2, top + h * 0.75, cx - w * 0.22, top + h, cx, top + h)
    c.curve_to(cx + w * 0.22, top + h, cx + w / 2, top + h * 0.75, cx + w / 2, top)
    c.close_path()
    c.clip()
    by = top + h * 0.38
    c.set_source_rgb(*hexc('fff3d6'))
    c.set_line_width(12)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    n = 9
    x0 = cx - w / 2
    c.move_to(x0, by)
    for i in range(n * 2 + 1):
        c.line_to(x0 + i * w / (n * 2), by + (20 if i % 2 else -20))
    c.stroke()
    # gloss
    c.set_source_rgba(1, 1, 1, 0.35)
    c.save()
    c.translate(cx - w * 0.28, top + h * 0.22)
    c.scale(w * 0.08, h * 0.07)
    c.arc(0, 0, 1, 0, 2 * math.pi)
    c.restore()
    c.fill()
    c.restore()
    # base foot
    rrect(c, cx - w * 0.16, top + h - 6, w * 0.32, 34, 14)
    stroke_fill(c, tuple(v * 0.85 for v in body), lw=12)
    # rim
    rrect(c, cx - w / 2 - 14, top - 22, w + 28, 40, 20)
    stroke_fill(c, rim, lw=14)


def rice_dome(c, cx, base, w, h, seed=3):
    c.move_to(cx - w / 2, base)
    c.curve_to(cx - w / 2, base - h * 1.05, cx + w / 2, base - h * 1.05, cx + w / 2, base)
    c.close_path()
    g = cairo.RadialGradient(cx - w * 0.15, base - h * 0.7, 10, cx, base - h * 0.4, w * 0.6)
    g.add_color_stop_rgb(0, 1, 1, 1)
    g.add_color_stop_rgb(1, *hexc('f1e7d2'))
    stroke_fill(c, g)
    rnd = random.Random(seed)
    c.save()
    c.move_to(cx - w / 2, base)
    c.curve_to(cx - w / 2, base - h * 1.05, cx + w / 2, base - h * 1.05, cx + w / 2, base)
    c.close_path()
    c.clip()
    for _ in range(40):
        x = cx + rnd.uniform(-w * 0.42, w * 0.42)
        y = base - rnd.uniform(10, h * 0.75)
        c.save()
        c.translate(x, y)
        c.rotate(rnd.uniform(0, math.pi))
        c.scale(13, 6)
        c.arc(0, 0, 1, 0, 2 * math.pi)
        c.restore()
        c.set_source_rgba(*hexc('d9ccb2'), 0.8)
        c.fill()
    c.restore()


def adobo(c, x, y, r, rot=0.3):
    c.save()
    c.translate(x, y)
    c.rotate(rot)
    rrect(c, -r, -r * 0.8, r * 2, r * 1.6, r * 0.45)
    g = cairo.LinearGradient(0, -r, 0, r)
    g.add_color_stop_rgb(0, *hexc('9a4f22'))
    g.add_color_stop_rgb(1, *hexc('5e2a10'))
    stroke_fill(c, g, lw=12)
    c.set_source_rgba(1, 1, 1, 0.45)
    c.save()
    c.translate(-r * 0.35, -r * 0.35)
    c.scale(r * 0.35, r * 0.15)
    c.arc(0, 0, 1, 0, 2 * math.pi)
    c.restore()
    c.fill()
    c.restore()


def egg(c, x, y, r):
    c.save()
    c.translate(x, y)
    c.scale(1.15, 0.85)
    c.arc(0, 0, r, 0, 2 * math.pi)
    c.restore()
    stroke_fill(c, (1, 1, 1), lw=12)
    c.arc(x + 4, y, r * 0.45, 0, 2 * math.pi)
    stroke_fill(c, hexc('ffb21a'), lw=10)


def chili(c, x, y, rot=-0.6):
    c.save()
    c.translate(x, y)
    c.rotate(rot)
    c.move_to(-50, 0)
    c.curve_to(-30, -22, 30, -22, 55, 4)
    c.curve_to(25, 10, -20, 16, -50, 0)
    c.close_path()
    stroke_fill(c, hexc('3fa34d'), lw=10)
    c.move_to(-50, 0)
    c.line_to(-68, -10)
    c.set_line_width(12)
    c.set_source_rgb(*BROWN)
    c.stroke()
    c.restore()


def text_outlined(c, txt, x, y, size, fill=hexc('ff8a1f'), outline=BROWN, lw=22, center=True, shadow=True):
    c.select_font_face('Fredoka', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD)
    c.set_font_size(size)
    ext = c.text_extents(txt)
    tx = x - ext[2] / 2 - ext[0] if center else x
    if shadow:
        c.move_to(tx + 6, y + 10)
        c.text_path(txt)
        c.set_source_rgba(0.2, 0.08, 0.0, 0.35)
        c.set_line_width(lw)
        c.set_line_join(cairo.LINE_JOIN_ROUND)
        c.stroke_preserve()
        c.fill()
    c.move_to(tx, y)
    c.text_path(txt)
    c.set_source_rgb(*outline)
    c.set_line_width(lw)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    c.stroke_preserve()
    g = cairo.LinearGradient(0, y - size * 0.75, 0, y)
    g.add_color_stop_rgb(0, *[min(1, v * 1.12) for v in fill])
    g.add_color_stop_rgb(1, *[v * 0.92 for v in fill])
    c.set_source(g)
    c.fill()
    return ext


# ------------------------------------------------------------------ concepts
def concept_a(c):
    """Hot rice bowl, polished: sunburst, banig-pattern bowl, adobo + egg + chili, big steam."""
    sunburst(c, S / 2, S * 0.52, 0, S * 0.75)
    for i, (x, h) in enumerate(((S * 0.40, 220), (S * 0.5, 260), (S * 0.60, 220))):
        steam(c, x, S * 0.36, h, lw=26, wobble=24)
    rice_dome(c, S / 2, S * 0.585, S * 0.52, S * 0.26)
    adobo(c, S * 0.60, S * 0.47, 52, 0.4)
    adobo(c, S * 0.67, S * 0.535, 44, -0.3)
    egg(c, S * 0.40, S * 0.50, 52)
    chili(c, S * 0.53, S * 0.43, -0.5)
    bowl(c, S / 2, S * 0.585, S * 0.70, S * 0.27)


def awning(c, y, h, n=7, scallop=True):
    w = S / n
    for i in range(n):
        col = hexc('e8443a') if i % 2 == 0 else (1, 1, 1)
        c.rectangle(i * w, 0, w, y + h)
        c.set_source_rgb(*col)
        c.fill()
        if scallop:
            c.arc(i * w + w / 2, y + h, w / 2, 0, math.pi)
            c.set_source_rgb(*col)
            c.fill()
    # outline of scallops
    c.set_source_rgb(*BROWN)
    c.set_line_width(14)
    c.new_path()
    for i in range(n):
        c.new_sub_path()
        c.arc(i * w + w / 2, y + h, w / 2, 0, math.pi)
    c.stroke()


def tray(c, x, y, w, h, food, steamy=True):
    rrect(c, x, y, w, h, 22)
    stroke_fill(c, hexc('cfd6dc'), lw=14)
    rrect(c, x + 16, y + 14, w - 32, h - 30, 16)
    c.set_source_rgb(*food)
    c.fill()
    return (x + w / 2, y)


def concept_b(c):
    """Turo-turo counter: striped awning, three trays of ulam, a ladle and rice."""
    g = cairo.LinearGradient(0, 0, 0, S)
    g.add_color_stop_rgb(0, *hexc('fff1d6'))
    g.add_color_stop_rgb(1, *hexc('ffd08a'))
    c.rectangle(0, 0, S, S)
    c.set_source(g)
    c.fill()
    awning(c, 0, S * 0.20, n=6)
    # sign
    rrect(c, S * 0.17, S * 0.33, S * 0.66, S * 0.17, 30)
    stroke_fill(c, hexc('3c7a3a'), lw=16)
    text_outlined(c, 'KAIN NA!', S / 2, S * 0.462, 128, fill=hexc('ffd84a'), lw=18, shadow=False)
    # counter
    c.rectangle(0, S * 0.80, S, S * 0.2)
    stroke_fill(c, hexc('a8642f'), lw=16)
    # trays
    foods = [hexc('7a3b17'), hexc('e6c23a'), hexc('6aa84f')]
    tw, th = S * 0.27, S * 0.15
    xs = [S * 0.05, S * 0.365, S * 0.68]
    for x, f in zip(xs, foods):
        cx, ty = tray(c, x, S * 0.66, tw, th, f)
    # rice heap in the middle tray? -> make middle tray rice white
    rrect(c, xs[1] + 16, S * 0.66 + 14, tw - 32, th - 30, 16)
    c.set_source_rgb(1, 1, 1)
    c.fill()
    # food details
    adobo(c, xs[0] + tw * 0.35, S * 0.70, 28, 0.3)
    adobo(c, xs[0] + tw * 0.65, S * 0.715, 26, -0.4)
    egg(c, xs[2] + tw * 0.5, S * 0.70, 26)
    for x in (S * 0.18, S * 0.50, S * 0.82):
        steam(c, x, S * 0.62, 90, lw=16, wobble=14)


def concept_c(c):
    """Badge: the bowl in a round seal with KAIN NA! on a ribbon."""
    c.rectangle(0, 0, S, S)
    c.set_source_rgb(*hexc('e8443a'))
    c.fill()
    # gingham
    s = 64
    c.set_source_rgba(1, 1, 1, 0.22)
    for x in range(0, S, s * 2):
        c.rectangle(x, 0, s, S)
        c.fill()
    for y in range(0, S, s * 2):
        c.rectangle(0, y, S, s)
        c.fill()
    # seal
    c.arc(S / 2, S * 0.46, S * 0.37, 0, 2 * math.pi)
    stroke_fill(c, CREAM, lw=22)
    c.arc(S / 2, S * 0.46, S * 0.33, 0, 2 * math.pi)
    c.set_source_rgba(*hexc('ffb238'), 0.35)
    c.set_line_width(10)
    c.set_dash([18, 14])
    c.stroke()
    c.set_dash([])
    for x in (S * 0.42, S * 0.5, S * 0.58):
        steam(c, x, S * 0.31, 150, lw=18, wobble=16)
        c.set_source_rgba(1, 1, 1, 0)
    # steam white on cream is invisible: tint it
    c.save()
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    for x in (S * 0.42, S * 0.5, S * 0.58):
        c.set_source_rgba(*hexc('f2b35a'), 0.9)
        c.set_line_width(18)
        c.move_to(x, S * 0.31)
        y = S * 0.31
        for i in range(3):
            d = 16 if i % 2 == 0 else -16
            c.curve_to(x + d, y - 50 * (i + 0.33), x - d, y - 50 * (i + 0.66), x, y - 50 * (i + 1))
        c.stroke()
    c.restore()
    rice_dome(c, S / 2, S * 0.47, S * 0.36, S * 0.17)
    adobo(c, S * 0.57, S * 0.40, 36, 0.4)
    adobo(c, S * 0.62, S * 0.445, 30, -0.3)
    bowl(c, S / 2, S * 0.47, S * 0.48, S * 0.19)
    # ribbon
    ry = S * 0.71
    c.move_to(S * 0.06, ry - 10)
    c.line_to(S * 0.94, ry - 10)
    c.line_to(S * 0.90, ry + 70)
    c.line_to(S * 0.94, ry + 150)
    c.line_to(S * 0.06, ry + 150)
    c.line_to(S * 0.10, ry + 70)
    c.close_path()
    stroke_fill(c, hexc('ff8a1f'), lw=18)
    text_outlined(c, 'KAIN NA!', S / 2, ry + 118, 150, fill=(1, 1, 1), lw=20, shadow=False)


def render(fn, path):
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S)
    c = cairo.Context(surf)
    fn(c)
    surf.write_to_png(path)


if __name__ == '__main__':
    render(concept_a, 'a.png')
    render(concept_b, 'b.png')
    render(concept_c, 'c.png')
