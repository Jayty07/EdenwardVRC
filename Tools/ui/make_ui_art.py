"""Draws the interface's small pictures as PNG files, from the same shapes as the design canvas.

    python3 Tools/ui/make_ui_art.py

Writes to Assets/Edenward/Art/UI: one white icon for each ability (EwIcon_<key>.png, tinted in the game),
a leaning bar (EwUi_bar.png), a plain white square (EwUi_white.png), a disc (EwUi_disc.png), and a cone and a ring for the
hover card's placeholder clips (EwUi_cone.png, EwUi_ring.png), and the Grid page's hexagon and one of its
sections (EwUi_hexgrid.png, EwUi_wedge.png). Needs Pillow.
icons.json holds each icon as one SVG path on a 24 by 24 grid, drawn with a stroke 2 wide.
"""
import json
import math
import os
import re
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'Edenward', 'Art', 'UI'))
TOKEN = re.compile(r'[MmLlHhVvZzAaCc]|-?\d*\.?\d+(?:[eE][-+]?\d+)?')


def arc(x1, y1, rx, ry, rot, large, sweep, x2, y2, steps=24):
    """The points of an SVG arc, from its two ends to its centre and back."""
    if rx == 0 or ry == 0:
        return [(x2, y2)]
    phi = math.radians(rot)
    c, s = math.cos(phi), math.sin(phi)
    dx, dy = (x1 - x2) / 2.0, (y1 - y2) / 2.0
    xp, yp = c * dx + s * dy, -s * dx + c * dy
    rx, ry = abs(rx), abs(ry)
    lam = xp * xp / (rx * rx) + yp * yp / (ry * ry)
    if lam > 1:
        rx, ry = rx * math.sqrt(lam), ry * math.sqrt(lam)
    num = rx * rx * ry * ry - rx * rx * yp * yp - ry * ry * xp * xp
    den = rx * rx * yp * yp + ry * ry * xp * xp
    k = math.sqrt(max(0.0, num / den)) if den else 0.0
    if large == sweep:
        k = -k
    cxp, cyp = k * rx * yp / ry, -k * ry * xp / rx
    cx, cy = c * cxp - s * cyp + (x1 + x2) / 2.0, s * cxp + c * cyp + (y1 + y2) / 2.0
    a1 = math.atan2((yp - cyp) / ry, (xp - cxp) / rx)
    a2 = math.atan2((-yp - cyp) / ry, (-xp - cxp) / rx)
    da = a2 - a1
    if sweep and da < 0:
        da += 2 * math.pi
    if not sweep and da > 0:
        da -= 2 * math.pi
    pts = []
    for i in range(1, steps + 1):
        a = a1 + da * i / steps
        pts.append((cx + rx * math.cos(a) * c - ry * math.sin(a) * s, cy + rx * math.cos(a) * s + ry * math.sin(a) * c))
    return pts


def lines(d):
    """An SVG path as a list of polylines."""
    t = TOKEN.findall(d)
    i, cmd, x, y, sx, sy = 0, '', 0.0, 0.0, 0.0, 0.0
    out, cur = [], []

    def num():
        nonlocal i
        v = float(t[i])
        i += 1
        return v
    while i < len(t):
        if t[i].isalpha():
            cmd = t[i]
            i += 1
        rel = cmd.islower()
        c = cmd.upper()
        if c == 'Z':
            if cur:
                cur.append((sx, sy))
                out.append(cur)
            cur, x, y = [], sx, sy
            continue
        if c == 'M':
            nx, ny = num(), num()
            x, y = (x + nx, y + ny) if rel else (nx, ny)
            if cur:
                out.append(cur)
            cur, sx, sy = [(x, y)], x, y
            cmd = 'l' if rel else 'L'
        elif c == 'L':
            nx, ny = num(), num()
            x, y = (x + nx, y + ny) if rel else (nx, ny)
            cur.append((x, y))
        elif c == 'H':
            nx = num()
            x = x + nx if rel else nx
            cur.append((x, y))
        elif c == 'V':
            ny = num()
            y = y + ny if rel else ny
            cur.append((x, y))
        elif c == 'A':
            rx, ry, rot, large, sweep, nx, ny = num(), num(), num(), num(), num(), num(), num()
            ex, ey = (x + nx, y + ny) if rel else (nx, ny)
            cur.extend(arc(x, y, rx, ry, rot, int(large), int(sweep), ex, ey))
            x, y = ex, ey
        elif c == 'C':
            p = [num() for _ in range(6)]
            if rel:
                p = [p[0] + x, p[1] + y, p[2] + x, p[3] + y, p[4] + x, p[5] + y]
            for k in range(1, 17):
                u = k / 16.0
                v = 1 - u
                cur.append((v ** 3 * x + 3 * v * v * u * p[0] + 3 * v * u * u * p[2] + u ** 3 * p[4],
                            v ** 3 * y + 3 * v * v * u * p[1] + 3 * v * u * u * p[3] + u ** 3 * p[5]))
            x, y = p[4], p[5]
    if cur:
        out.append(cur)
    return out


def icon(d, size=128, stroke=2.0, over=4):
    big = size * over
    k = big / 24.0
    img = Image.new('L', (big, big), 0)
    draw = ImageDraw.Draw(img)
    w = max(1, int(round(stroke * k)))
    for poly in lines(d):
        pts = [(px * k, py * k) for px, py in poly]
        if len(pts) > 1:
            draw.line(pts, fill=255, width=w, joint='curve')
        for px, py in pts:                       # round every corner and end
            draw.ellipse([px - w / 2.0, py - w / 2.0, px + w / 2.0, py + w / 2.0], fill=255)
    alpha = img.resize((size, size), Image.LANCZOS)
    white = Image.new('RGBA', (size, size), (255, 255, 255, 0))
    white.putalpha(alpha)
    return white


def bar(w=256, h=32, over=4):
    """A bar that leans forward 11 degrees, like the type."""
    lean = h * math.tan(math.radians(11))
    img = Image.new('L', (w * over, h * over), 0)
    ImageDraw.Draw(img).polygon([(lean * over, 0), (w * over, 0), ((w - lean) * over, h * over), (0, h * over)], fill=255)
    white = Image.new('RGBA', (w, h), (255, 255, 255, 0))
    white.putalpha(img.resize((w, h), Image.LANCZOS))
    return white


def disc(size=128, over=4):
    """A filled circle, for the round slots of the VR wheels."""
    img = Image.new('L', (size * over, size * over), 0)
    ImageDraw.Draw(img).ellipse([0, 0, size * over - 1, size * over - 1], fill=255)
    white = Image.new('RGBA', (size, size), (255, 255, 255, 0))
    white.putalpha(img.resize((size, size), Image.LANCZOS))
    return white


def cone(size=220, over=4):
    """A cone 60 degrees wide with its point at the middle of the bottom edge, for the hover card's clip."""
    big = size * over
    img = Image.new('L', (big, big), 0)
    ImageDraw.Draw(img).pieslice([big / 2 - big, 0, big / 2 + big, 2 * big], 240, 300, fill=255)
    white = Image.new('RGBA', (size, size), (255, 255, 255, 0))
    white.putalpha(img.resize((size, size), Image.LANCZOS))
    return white


def ring(size=256, over=4):
    """A ring whose hole is half as wide as the ring, for the hover card's clip."""
    big = size * over
    img = Image.new('L', (big, big), 0)
    draw = ImageDraw.Draw(img)
    draw.ellipse([0, 0, big - 1, big - 1], fill=255)
    draw.ellipse([big / 4, big / 4, big * 3 / 4, big * 3 / 4], fill=0)
    white = Image.new('RGBA', (size, size), (255, 255, 255, 0))
    white.putalpha(img.resize((size, size), Image.LANCZOS))
    return white


def hexgrid(width=1024, over=2, line=3):
    """The Grid page's hexagon, flat at the top and bottom: its outline, the tier 1 and tier 2 rings
    inside it at 50% and 76% of its size, and the six spokes from the middle to its corners. White
    lines on a faint white fill, tinted in the game. As wide as two radii and as tall as two apothems."""
    height = int(round(width * math.sqrt(3) / 2))
    W, H = width * over, height * over
    img = Image.new('L', (W, H), 0)
    draw = ImageDraw.Draw(img)
    cx, cy, r = W / 2.0, H / 2.0, W / 2.0 - line * over

    def corners(k):
        return [(cx + r * k * math.cos(math.radians(60 * i)), cy - r * k * math.sin(math.radians(60 * i))) for i in range(6)]

    draw.polygon(corners(1.0), fill=26)
    w = line * over
    for k in (1.0, 0.76, 0.5):
        pts = corners(k)
        draw.line(pts + [pts[0]], fill=255, width=w if k == 1.0 else max(1, w * 2 // 3), joint='curve')
    for x, y in corners(1.0):
        draw.line([(cx, cy), (x, y)], fill=150, width=max(1, w // 2))
    white = Image.new('RGBA', (width, height), (255, 255, 255, 0))
    white.putalpha(img.resize((width, height), Image.LANCZOS))
    return white


def wedge(width=512, over=4):
    """One section of the hexagon: a triangle with its point at the middle of the bottom edge and the
    hexagon's edge along the top. EwTablet tints it and turns it to its section."""
    height = int(round(width * math.sqrt(3) / 2))
    W, H = width * over, height * over
    img = Image.new('L', (W, H), 0)
    ImageDraw.Draw(img).polygon([(W / 2.0, H), (0, 0), (W, 0)], fill=255)
    white = Image.new('RGBA', (width, height), (255, 255, 255, 0))
    white.putalpha(img.resize((width, height), Image.LANCZOS))
    return white


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    icons = json.load(open(os.path.join(HERE, 'icons.json')))
    for key, v in sorted(icons.items()):
        icon(v['d']).save(os.path.join(OUT, 'EwIcon_%s.png' % key))
    bar().save(os.path.join(OUT, 'EwUi_bar.png'))
    Image.new('RGBA', (8, 8), (255, 255, 255, 255)).save(os.path.join(OUT, 'EwUi_white.png'))
    disc().save(os.path.join(OUT, 'EwUi_disc.png'))
    cone().save(os.path.join(OUT, 'EwUi_cone.png'))
    ring().save(os.path.join(OUT, 'EwUi_ring.png'))
    hexgrid().save(os.path.join(OUT, 'EwUi_hexgrid.png'))
    wedge().save(os.path.join(OUT, 'EwUi_wedge.png'))
    import plate_art
    for name, picture in plate_art.all_pictures().items():
        picture.save(os.path.join(OUT, name + '.png'))
    print('wrote', len(icons), 'icons, the bar, the square, the disc, the cone and the ring to', OUT)
