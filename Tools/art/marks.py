"""Edenward - the drawings that go on the models: cracks, planks, panels, rivets, moss, patches, runes.

Each function returns a drawing for a chart (see inkbound.py). Places are fractions of the chart, 0 to 1 from its
lower left, so one drawing fits a crate and a tower. Ink is selective: a few strong marks, never noise all over.
"""
import math

from inkbound import GLOWS, INK, RAMPS


def at(c, f, g):
    k = c.c
    return (k.u0 + (k.u1 - k.u0) * f, k.v0 + (k.v1 - k.v0) * g)


def both(*marks):
    def d(c):
        for m in marks:
            if m is not None:
                m(c)
    return d


def cracks(n=2, long=0.5, light=True):
    """Ink cracks that wander in from an edge, with a chipped highlight beside each."""
    def d(c):
        r = c.rng
        for _ in range(n):
            side = r.random()
            f, g = (r.random(), 1.0) if side < 0.4 else ((0.0, r.random()) if side < 0.7 else (1.0, r.random()))
            a = math.atan2(0.45 - g, 0.5 - f) + r.uniform(-0.5, 0.5)
            step = long / 4
            for _ in range(4):
                f2, g2 = f + math.cos(a) * step * r.uniform(0.6, 1.2), g + math.sin(a) * step * r.uniform(0.6, 1.2)
                if light:
                    x, y = c.px(*at(c, (f + f2) / 2, (g + g2) / 2))
                    c.put(x + 1, y + 1, RAMPS[c.c.mat][0])
                c.line(at(c, f, g), at(c, f2, g2), INK)
                f, g, a = f2, g2, a + r.uniform(-0.9, 0.9)
    return d


def planks(n=4, upright=False, nails=True):
    """Boards: ink between them, a line of grain on each, nails at the ends."""
    def d(c):
        r, ramp = c.rng, RAMPS[c.c.mat]
        for i in range(n):
            lo, hi = i / n, (i + 1) / n
            wob = r.uniform(-0.02, 0.02)
            if i:
                a, b = (at(c, lo + wob, 0), at(c, lo, 1)) if upright else (at(c, 0, lo + wob), at(c, 1, lo))
                c.line(a, b, INK)
            for _ in range(2):
                g, s = lo + (hi - lo) * r.uniform(0.25, 0.75), r.uniform(0.05, 0.6)
                e = min(0.95, s + r.uniform(0.15, 0.35))
                a, b = (at(c, g, s), at(c, g, e)) if upright else (at(c, s, g), at(c, e, g))
                c.line(a, b, ramp[2 if r.random() < 0.6 else 0])
            if nails:
                m = (lo + hi) / 2
                for e in (0.07, 0.93):
                    x, y = c.px(*(at(c, m, e) if upright else at(c, e, m)))
                    c.put(x, y, INK)
    return d


def panel(inset=0.12, bolts='steel', mat=None, ink=True):
    """A plate set into the face, with a bolt in each corner."""
    def d(c):
        k = c.c
        w, h = k.u1 - k.u0, k.v1 - k.v0
        m = inset * min(w, h)
        a, b = (k.u0 + m, k.v0 + m), (k.u1 - m, k.v1 - m)
        if mat:
            c.rect(a[0], a[1], b[0], b[1], mat, (0, 1, 1, 2), ink=ink)
        else:
            for p, q in (((a[0], a[1]), (b[0], a[1])), ((b[0], a[1]), (b[0], b[1])), ((b[0], b[1]), (a[0], b[1])), ((a[0], b[1]), (a[0], a[1]))):
                c.line(p, q, INK)
            c.line((a[0] + 1.2 / c.sx, a[1] + 1.2 / c.sy), (b[0] - 1.2 / c.sx, a[1] + 1.2 / c.sy), RAMPS[k.mat][0])
        if bolts:
            for u in (a[0] + 2.2 / c.sx, b[0] - 3 / c.sx):
                for v in (a[1] + 3 / c.sy, b[1] - 2.2 / c.sy):
                    c.bolt(u, v, bolts)
    return d


def rect(f0, g0, f1, g1, mat, tones=(0, 1, 2), ink=True):
    return lambda c: c.rect(*at(c, f0, g0), *at(c, f1, g1), mat, tones, ink)


def shape(points, mat, tones=(0, 1, 2), ink=True):
    return lambda c: c.poly([at(c, *p) for p in points], mat, tones, ink)


def line(points, mat=None, wide=1, k=1):
    """A line through points; glowing if its material glows, ink if none is named."""
    def d(c):
        colour, glow = (RAMPS[mat][k], 1.0 if mat in GLOWS else 0.0) if mat else (INK, 0.0)
        for p, q in zip(points, points[1:]):
            c.line(at(c, *p), at(c, *q), colour, wide, glow)
    return d


def stripes(n, mat, lean=0.5, share=0.5, f0=0.0, f1=1.0, g0=0.0, g1=1.0):
    """Slanted bars of a second colour: hazard paint, awnings, bandages."""
    def d(c):
        step = (f1 - f0) / n
        for i in range(-1, n + 1):
            a = f0 + i * step
            pts = [(a, g0), (a + step * share, g0), (a + step * share + lean * step, g1), (a + lean * step, g1)]
            pts = [(min(max(f, f0), f1), g) for f, g in pts]
            if pts[0][0] < pts[1][0] or pts[3][0] < pts[2][0]:
                c.poly([at(c, *p) for p in pts], mat, (0, 1, 1, 2), ink=False)
    return d


def bands(mat, *spans, ink=True, upright=False):
    """Straps across the face: (from, to) pairs."""
    def d(c):
        for a, b in spans:
            if upright:
                c.rect(*at(c, a, 0), *at(c, b, 1), mat, (0, 1, 1, 2), ink)
            else:
                c.rect(*at(c, 0, a), *at(c, 1, b), mat, (0, 1, 2), ink)
    return d


def rivets(g=0.5, n=5, mat='steel', f0=0.08, f1=0.92):
    def d(c):
        for i in range(n):
            c.bolt(*at(c, f0 + (f1 - f0) * i / max(1, n - 1), g), mat)
    return d


def corrugate(n=8, upright=True):
    """Ribbed sheet: a dark line and a light one for each rib."""
    def d(c):
        ramp = RAMPS[c.c.mat]
        for i in range(n):
            f = (i + 0.5) / n
            a, b = ((f, 0.02), (f, 0.98)) if upright else ((0.02, f), (0.98, f))
            c.line(at(c, *a), at(c, *b), ramp[3])
            o = 1.2 / (c.w if upright else c.h)
            a, b = ((f + o, 0.02), (f + o, 0.98)) if upright else ((0.02, f + o), (0.98, f + o))
            c.line(at(c, *a), at(c, *b), ramp[0])
    return d


def blocks(rows=4, cols=3, chip=0.35):
    """Dressed stone: courses of blocks, some corners knocked off."""
    def d(c):
        r, ramp = c.rng, RAMPS[c.c.mat]
        for i in range(rows):
            g0, g1 = i / rows, (i + 1) / rows
            if i:
                c.line(at(c, 0, g0), at(c, 1, g0), INK)
            for j in range(cols + 1):
                f = (j + (0.5 if i % 2 else 0.0)) / cols + r.uniform(-0.03, 0.03)
                if 0.03 < f < 0.97:
                    c.line(at(c, f, g0), at(c, f, g1), INK)
                if r.random() < chip:
                    x, y = c.px(*at(c, min(max(f, 0.05), 0.95), g1))
                    for k in range(3):
                        c.put(x + 1 + k, y + 1, ramp[0])
                        c.put(x + 1, y + 1 + k, ramp[0])
    return d


def drip(mat='moss', deep=0.3, thick=0.12, seed=0):
    """What grows over the top edge and hangs down: moss, snow, rust, sand."""
    def d(c):
        ramp = RAMPS[mat]
        phase = c.rng.random() * 6.28 + seed
        for x in range(c.w):
            t = x / max(1, c.w - 1)
            fall = thick + deep * max(0.0, 0.5 + 0.5 * math.sin(t * 9 + phase)) * (0.5 + 0.5 * math.sin(t * 23 + phase * 2)) ** 2
            col = [y for y in range(c.h) if c.mask[y, x]]
            if not col or col[0] > c.h * 0.12:                # under a slanted edge nothing hangs
                continue
            n = max(1, int(len(col) * fall))
            for i, y in enumerate(col[:n]):
                c.put(x, y, ramp[0 if i < n * 0.35 else 1 if i < n * 0.8 else 2], 1.0 if mat in GLOWS else 0.0)
            if len(col) > n:
                c.put(x, col[n], INK, 0.0)
    return d


def patch(f0, g0, f1, g1, mat, stitch='cream'):
    """A piece of something else, sewn or riveted on."""
    def d(c):
        c.rect(*at(c, f0, g0), *at(c, f1, g1), mat, (0, 1, 1, 2))
        for i in range(1, 5):
            t = i / 5
            for p in ((f0 + (f1 - f0) * t, g0), (f0 + (f1 - f0) * t, g1), (f0, g0 + (g1 - g0) * t), (f1, g0 + (g1 - g0) * t)):
                x, y = c.px(*at(c, *p))
                c.put(x, y, RAMPS[stitch][0])
    return d


def folds(n=5, g0=0.0, g1=1.0):
    """Cloth that hangs: long soft creases, darker toward the hem."""
    def d(c):
        r, ramp = c.rng, RAMPS[c.c.mat]
        for i in range(n):
            f = (i + 0.5 + r.uniform(-0.25, 0.25)) / n
            c.line(at(c, f, g0 + 0.03), at(c, f + r.uniform(-0.05, 0.05), g1 - r.uniform(0.05, 0.4)), ramp[2])
            c.line(at(c, f + 1.2 / c.w, g0 + 0.03), at(c, f + 1.2 / c.w, g1 - r.uniform(0.2, 0.6)), ramp[0])
    return d


def eye(mat='lattice', f=0.5, g=0.5, r=0.3, ring='bronze', lid=0.0):
    """A lit lens in a dark socket; lid lowers a brow over it, which is what gives a machine a temper."""
    def d(c):
        k = c.c
        s = min(k.u1 - k.u0, k.v1 - k.v0)
        u, v = at(c, f, g)
        for q, m in ((r * 1.35, ring), (r * 1.1, 'bore'), (r * 0.85, mat)):
            c.poly([(u + math.cos(a * math.pi / 5) * q * s, v + math.sin(a * math.pi / 5) * q * s) for a in range(10)], m, (0, 1, 2) if m != 'bore' else (2, 3), ink=m != mat)
        c.rect(u - r * 0.2 * s, v + r * 0.15 * s, u + r * 0.12 * s, v + r * 0.45 * s, mat, (0,), ink=False)
        if lid:
            c.poly([(u - r * 1.3 * s, v + r * 1.4 * s), (u + r * 1.3 * s, v + r * 1.4 * s), (u + r * 1.2 * s, v + r * (1.1 - lid) * s), (u - r * 1.2 * s, v + r * (1.1 - lid * 0.4) * s)], c.c.mat, (1, 2))
    return d


def circuit(mat='lattice', n=3, k=1):
    """Lattice energy in the seams of Old-Eden work: straight runs with square corners that end in a node."""
    def d(c):
        r = c.rng
        for i in range(n):
            f, g = (i + 0.5) / n, 0.04
            up = r.uniform(0.25, 0.5)
            f2 = min(0.94, max(0.06, f + r.choice((-1, 1)) * r.uniform(0.08, 0.22)))
            top = r.uniform(up + 0.15, 0.94)
            line([(f, g), (f, up), (f2, up), (f2, top)], mat, k=k)(c)
            u, v = at(c, f2, top)
            c.rect(u - 1.2 / c.sx, v - 1.2 / c.sy, u + 1.2 / c.sx, v + 1.2 / c.sy, mat, (0,), ink=False)
    return d


def spiral(mat, turns=1.6, r=0.38, wide=1):
    """The geometric ornament on Old-Eden stone: a square-cornered spiral."""
    def d(c):
        pts, n = [], int(turns * 8)
        s = min(c.c.u1 - c.c.u0, c.c.v1 - c.c.v0)
        u, v = at(c, 0.5, 0.5)
        for i in range(n + 1):
            a, q = i * math.pi / 4 + math.pi / 8, r * s * (1 - i / (n + 2))
            pts.append((u + math.cos(a) * q, v + math.sin(a) * q))
        colour, glow = (RAMPS[mat][1], 1.0 if mat in GLOWS else 0.0) if mat else (INK, 0.0)
        for p, q in zip(pts, pts[1:]):
            c.line(p, q, colour, wide, glow)
    return d


def grille(n=5, g0=0.2, g1=0.8, mat='bore', upright=False):
    def d(c):
        for i in range(n):
            a, b = (i + 0.15) / n, (i + 0.7) / n
            if upright:
                a, b = 0.12 + 0.76 * a, 0.12 + 0.76 * b
                c.rect(*at(c, a, g0), *at(c, b, g1), mat, (1, 2) if mat == 'bore' else (0, 1), ink=False)
            else:
                a, b = g0 + (g1 - g0) * a, g0 + (g1 - g0) * b
                c.rect(*at(c, 0.14, a), *at(c, 0.86, b), mat, (1, 2) if mat == 'bore' else (0, 1), ink=False)
    return d


def hatch(f0, g0, f1, g1, step=3, k=3):
    return lambda c: c.hatch(*at(c, f0, g0), *at(c, f1, g1), step, RAMPS[c.c.mat][k])


def fill(mat, tones=(1,)):
    return lambda c: c.rect(c.c.u0, c.c.v0, c.c.u1, c.c.v1, mat, tones, ink=False)
