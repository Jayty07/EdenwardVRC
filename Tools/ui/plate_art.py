"""Draws the rank frames of the enemy plates as pictures, from the same geometry as the design canvas's
nameplate sheet (build_plates.py there). Used by make_ui_art.py.

Each frame is drawn with its colours, since a frame has several (ink, cream, gold, the hazard stripes).
The health fill is a separate white picture of the bar's track, cropped to it, which the game tints
with the stance colour and fills from the left. Positions in design pixels are listed in PLACES for
the builder, which has the same numbers.
"""
from PIL import Image, ImageDraw

INK = (31, 27, 34, 255)
INK_DEEP = (21, 18, 23, 255)
CREAM = (244, 236, 220, 255)
GOLD = (255, 196, 46, 255)
STRIPE_A = (255, 122, 24, 255)
STRIPE_B = (90, 11, 11, 255)
WHITE = (255, 255, 255, 255)
PAD = 12           # design pixels of room round every frame
OUT = 2            # picture pixels for each design pixel
SUPER = 4          # drawn this much larger, then shrunk, for smooth edges


class Pen:
    def __init__(self, w, h, ox, oy, out=OUT):
        self.k = out * SUPER
        self.ox, self.oy = ox, oy
        self.img = Image.new('RGBA', (int(w * self.k), int(h * self.k)), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    def p(self, pts):
        return [((x + self.ox) * self.k, (y + self.oy) * self.k) for x, y in pts]

    def fill(self, pts, colour):
        self.d.polygon(self.p(pts), fill=colour)

    def line(self, pts, colour, width, closed=False):
        q = self.p(pts)
        if closed:
            q = q + [q[0], q[1]]
        self.d.line(q, fill=colour, width=max(1, int(round(width * self.k))), joint='curve')

    def shape(self, pts, colour, stroke=None, width=0):
        self.fill(pts, colour)
        if stroke:
            self.line(pts, stroke, width, closed=True)

    def rect(self, x, y, w, h, colour):
        self.fill([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], colour)

    def done(self):
        w, h = self.img.size
        return self.img.resize((w // SUPER, h // SUPER), Image.LANCZOS)


def framed(w, h, crown, double):
    """An elite's frame, or a champion's with crown and double: as framed_bar on the canvas, without the fill."""
    mid = h / 2.0
    x0, x1 = 58, w - 26
    t, b = mid - 9, mid + 9
    pen = Pen(w + 20 + 2 * PAD, h + 2 * PAD, PAD, PAD)
    for k in ((1, 2) if double else (1,)):
        d = 8 * k
        pen.line([(w - 14 + d, mid - 12), (w - 2 + d, mid), (w - 14 + d, mid + 12)], CREAM, 3)
    frame = [(x0, t - 5), (x1, t - 5), (x1 + 14, mid), (x1, b + 5), (x0, b + 5)]
    pen.shape(frame, INK, CREAM, 3)
    if double:
        pen.line([(x0, t - 10), (x1 + 3, t - 10), (x1 + 22, mid), (x1 + 3, b + 10), (x0, b + 10)], GOLD, 1.5)
    track = [(x0, t), (x1 - 2, t), (x1 + 7, mid), (x1 - 2, b), (x0, b)]
    pen.fill(track, INK_DEEP)
    for i in (0.3, 0.55, 0.8):
        sx = x0 + (x1 - x0) * i
        pen.rect(sx, t - 7.5, 5, 5, CREAM)
        pen.rect(sx, b + 2.5, 5, 5, CREAM)
    cx = 34
    if crown:
        pen.shape([(cx - 14, mid - 20), (cx - 14, mid - 36), (cx - 7, mid - 29), (cx, mid - 40), (cx + 7, mid - 29), (cx + 14, mid - 36), (cx + 14, mid - 20)], GOLD, INK, 2.5)
    pen.shape([(cx, mid - 24), (cx + 24, mid), (cx, mid + 24), (cx - 24, mid)], CREAM, INK, 3)
    fill = Pen((x1 + 7) - x0, b - t, -x0, -t)
    fill.fill(track, WHITE)
    return pen.done(), fill.done()


def stripes(pen, x0, x1, y0, y1, step=16):
    pen.rect(x0, y0, x1 - x0, y1 - y0, STRIPE_B)
    x = x0
    while x + step <= x1:
        pen.fill([(x, y1), (x + step / 2.0, y0), (x + step, y0), (x + step / 2.0, y1)], STRIPE_A)
        x += step


def boss(w, phases, raid=False, out=OUT):
    """A boss's frame, its fill, and what lies over the fill (the phase marks and the crest's frame): as boss_bar on the canvas.
    A raid boss's is larger, with a third pair of horns, a crowned crest, stripes above and below, and two banners."""
    bh, top = (48, 34) if raid else (34, 26)
    above = 66 if raid else 26                 # how far the drawing reaches above the frame's own top
    below = 58 if raid else 30
    x0, x1 = 84, w - 84
    t, b = top, top + bh
    mid = (t + b) / 2.0
    size = (w + 2 * PAD, above + top + bh + below + 2 * PAD)
    oy = above + PAD
    pen = Pen(size[0], size[1], PAD, oy, out)
    if raid:
        for bx in (x0 + 40, x1 - 76):
            pen.shape([(bx, b + 8), (bx + 36, b + 8), (bx + 36, b + 52), (bx + 18, b + 40), (bx, b + 52)], STRIPE_B, GOLD, 3)
            pen.fill([(bx + 18, b + 14), (bx + 28, b + 24), (bx + 18, b + 34), (bx + 8, b + 24)], GOLD)
    for k in range(3 if raid else 2):
        d = 16 * k
        colour, width = (GOLD, 5) if k == 0 else (CREAM, 3)
        pen.line([(x0 - 22 - d, t - 12), (x0 - 52 - d, mid), (x0 - 22 - d, b + 12)], colour, width)
        pen.line([(x1 + 22 + d, t - 12), (x1 + 52 + d, mid), (x1 + 22 + d, b + 12)], colour, width)
    pen.shape([(x0, t - 10), (x1, t - 10), (x1 + 30, mid), (x1, b + 20), (x0, b + 20), (x0 - 30, mid)], INK, GOLD, 4)
    stripes(pen, x0 + 4, x1 - 4, b + 6, b + 16)
    if raid:
        stripes(pen, x0 + 4, x1 - 4, t - 8, t - 2, 12)
    pen.line([(x0, t - 15), (x1 + 3, t - 15), (x1 + 38, mid), (x1 + 3, b + 25), (x0 - 3, b + 25), (x0 - 38, mid)], CREAM, 1.5, closed=True)
    track = [(x0, t), (x1, t), (x1 + 14, mid), (x1, b), (x0, b), (x0 - 14, mid)]
    pen.fill(track, INK_DEEP)
    fill = Pen((x1 + 14) - (x0 - 14), b - t, -(x0 - 14), -t, out)
    fill.fill(track, WHITE)
    over = Pen(size[0], size[1], PAD, oy, out)
    for i in range(1, phases):
        px = x0 + (x1 - x0) * float(i) / phases
        over.line([(px, t - 8), (px, b + 4)], GOLD, 3)
        over.shape([(px, t - 22), (px + 7, t - 15), (px, t - 8), (px - 7, t - 15)], GOLD, INK, 2)
    cx, r = w / 2.0, (30 if raid else 22)
    if raid:
        over.shape([(cx - 22, t - 30), (cx - 22, t - 56), (cx - 11, t - 44), (cx, t - 64), (cx + 11, t - 44), (cx + 22, t - 56), (cx + 22, t - 30)], GOLD, INK, 3)
    over.shape([(cx, t - 8 - r), (cx + r, t - 8), (cx, t - 8 + r), (cx - r, t - 8)], INK, GOLD, 4)
    return pen.done(), fill.done(), over.done()


def mark(kind):
    """The shape that says how an NPC treats you: white inside, so the game can tint it, with an ink edge."""
    pen = Pen(24, 24, 0, 0)
    if kind == 'friendly':
        import math
        pts = [(12 + 8 * math.cos(a * math.pi / 32), 12 + 8 * math.sin(a * math.pi / 32)) for a in range(64)]
    elif kind == 'neutral':
        pts = [(5, 5), (19, 5), (19, 19), (5, 19)]
    else:
        pts = [(3, 5), (21, 5), (12, 21)]
    pen.shape(pts, WHITE, INK, 3)
    return pen.done()


def pip():
    """An armor pip, or the crest's middle: a diamond, white inside, with an ink edge."""
    pen = Pen(16, 16, 0, 0)
    pen.shape([(8, 1.5), (14.5, 8), (8, 14.5), (1.5, 8)], WHITE, INK, 2)
    return pen.done()


INDIGO = (78, 76, 160, 255)
CANVAS = (222, 208, 176, 255)
ASH = (107, 110, 120, 255)
CRIMSON = (179, 38, 46, 255)


def bezier(p0, p1, p2, p3, steps=12):
    out = []
    for i in range(1, steps + 1):
        u = i / float(steps)
        v = 1 - u
        out.append((v ** 3 * p0[0] + 3 * v * v * u * p1[0] + 3 * v * u * u * p2[0] + u ** 3 * p3[0],
                    v ** 3 * p0[1] + 3 * v * v * u * p1[1] + 3 * v * u * u * p2[1] + u ** 3 * p3[1]))
    return out


def crest(faction):
    """A faction's crest frame with an empty middle, as crest() on the canvas: the Outlaws' forked pennant, the Ashcloak's shield."""
    pen = Pen(40, 48, 0, 0)
    if faction == 'outlaws':
        pen.shape([(4, 3), (36, 3), (36, 40), (20, 31), (4, 44)], INDIGO, CANVAS, 3)
    else:
        outer = [(4, 4), (36, 4), (36, 24)] + bezier((36, 24), (36, 34), (29, 40), (20, 45)) + bezier((20, 45), (11, 40), (4, 34), (4, 24))
        pen.shape(outer, ASH, CANVAS, 3)
        inner = [(9, 9), (31, 9), (31, 24)] + bezier((31, 24), (31, 31), (26, 35), (20, 39)) + bezier((20, 39), (14, 35), (9, 31), (9, 24))
        pen.line(inner, CRIMSON, 2.5, closed=True)
    return pen.done()


def all_pictures():
    """Every picture, by file name."""
    out = {}
    out['EwPlate_elite'], out['EwPlate_elite_fill'] = framed(360, 60, False, False)
    out['EwPlate_champion'], out['EwPlate_champion_fill'] = framed(440, 76, True, True)
    out['EwPlate_boss'], out['EwPlate_boss_fill'], out['EwPlate_boss_over'] = boss(1000, 3)
    # the raid boss's, for the top of the screen: drawn at one picture pixel a design pixel, as it is shown smaller than drawn
    out['EwPlate_raid'], out['EwPlate_raid_fill'], out['EwPlate_raid_over'] = boss(1500, 4, raid=True, out=1)
    for kind in ('friendly', 'neutral', 'hostile'):
        out['EwUi_mark_' + kind] = mark(kind)
    out['EwUi_pip'] = pip()
    pen = Pen(32, 32, 0, 0)
    pen.fill([(16, 0), (32, 16), (16, 32), (0, 16)], WHITE)
    out['EwUi_diamond'] = pen.done()
    # the reticle's ring: 64 across with a stroke of 8, so at 24 pixels on screen the stroke is 3
    pen = Pen(64, 64, 0, 0)
    pen.d.ellipse((0, 0, 64 * pen.k - 1, 64 * pen.k - 1), fill=WHITE)
    pen.d.ellipse((8 * pen.k, 8 * pen.k, 56 * pen.k - 1, 56 * pen.k - 1), fill=(0, 0, 0, 0))
    out['EwUi_reticle_ring'] = pen.done()
    out['EwUi_crest_outlaws'] = crest('outlaws')
    out['EwUi_crest_ashcloak'] = crest('ashcloak')
    return out
