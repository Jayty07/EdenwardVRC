"""Edenward - the Inkbound Retro kit: low-poly parts, hand-inked 128 px textures, painted vertex shading.

Shared by the asset scripts in this folder (make_weapons.py first). It follows the art style guide tab of
the design document: big angular shapes and visible facets, no geometry for bolts, seams or cracks (they
are painted), a small texture that looks like an ink drawing rasterised to pixel art, few colours to a
material, and shadows painted into the texture and the vertex colours.

Everything is modelled in Unity's own axes, in metres: x right, y up, z forward. to_blender() turns that
into Blender's, so that an FBX exported with the usual Unity settings comes back the same way round.

How a texture is made: every face belongs to a chart, a small flat drawing with its own coordinates in
metres. Faces that repeat (the two sides of a frame, the facets of a barrel) share one chart, which is how
128 pixels go round a whole weapon. A chart is filled with its material's four tones in bands, inked round
its edges, lit along the top, hatched in the shade and nicked, and then its own drawing goes on top.
The texture's alpha marks what glows.
"""
import math
import random

import numpy as np

INK = (26, 18, 32)

# four tones to a material: light, body, shade, deep
RAMPS = {
    'steel':   [(186, 200, 212), (126, 141, 162), (84, 94, 118), (52, 56, 80)],
    'gunmetal': [(120, 129, 150), (76, 83, 104), (51, 54, 75), (33, 33, 50)],
    'wood':    [(206, 142, 82), (158, 97, 52), (108, 62, 40), (68, 38, 32)],
    'brass':   [(252, 218, 116), (214, 160, 60), (158, 104, 44), (100, 60, 38)],
    'amber':   [(255, 220, 92), (238, 166, 38), (182, 108, 34), (114, 62, 36)],
    'white':   [(252, 250, 236), (220, 221, 212), (164, 173, 182), (106, 115, 136)],
    'violet':  [(162, 128, 216), (110, 82, 168), (72, 53, 120), (44, 32, 80)],
    'leather': [(166, 104, 66), (116, 68, 46), (78, 44, 38), (48, 27, 30)],
    'plum':    [(110, 94, 134), (68, 56, 88), (43, 35, 60), (27, 22, 40)],
    'blade':   [(244, 248, 252), (202, 212, 228), (142, 155, 184), (86, 95, 130)],
    'orange':  [(255, 186, 88), (242, 124, 38), (180, 76, 34), (110, 45, 36)],
    'teal':    [(128, 220, 206), (58, 160, 156), (36, 108, 116), (24, 68, 82)],
    'bore':    [(58, 50, 66), (40, 33, 48), (30, 24, 38), (22, 17, 28)],
    # the Old-Eden Wardens: limestone, oxidised bronze, moss
    'limestone': [(236, 226, 196), (204, 193, 162), (154, 143, 128), (98, 90, 94)],
    'bronze':  [(146, 202, 176), (86, 138, 124), (58, 95, 95), (37, 57, 68)],
    'moss':    [(160, 190, 92), (102, 138, 64), (64, 96, 58), (39, 60, 48)],
    # the Outlaws: indigo, faded blue, canvas cream, weathered wood, rusted metal
    'indigo':  [(124, 118, 210), (78, 70, 156), (50, 43, 108), (31, 25, 68)],
    'faded':   [(156, 188, 216), (104, 142, 180), (70, 98, 140), (43, 59, 95)],
    'canvas':  [(248, 236, 206), (218, 202, 166), (166, 148, 124), (109, 93, 89)],
    'timber':  [(200, 162, 118), (150, 114, 80), (102, 75, 60), (63, 44, 44)],
    'rust':    [(218, 134, 76), (164, 88, 52), (112, 57, 45), (69, 34, 36)],
    # the Ashcloak: black iron, ash grey, crimson, desaturated steel
    'iron':    [(108, 108, 126), (64, 63, 77), (42, 41, 53), (26, 24, 34)],
    'ash':     [(182, 179, 176), (136, 132, 132), (94, 90, 97), (57, 53, 63)],
    'crimson': [(216, 66, 64), (162, 33, 47), (106, 22, 42), (61, 16, 34)],
    'ashsteel': [(150, 154, 166), (104, 108, 121), (70, 72, 89), (43, 43, 59)],
    # living things and the ground
    'leaf':    [(158, 210, 94), (96, 158, 72), (60, 110, 67), (35, 69, 53)],
    'bark':    [(154, 114, 82), (108, 77, 59), (73, 51, 47), (45, 31, 35)],
    'skin':    [(250, 208, 170), (226, 166, 128), (174, 114, 97), (113, 69, 71)],
    'skindark': [(184, 126, 90), (138, 88, 66), (95, 57, 51), (59, 35, 39)],
    'slate':   [(138, 154, 176), (94, 109, 135), (63, 74, 100), (39, 45, 68)],
    'straw':   [(255, 234, 136), (230, 187, 76), (174, 128, 57), (113, 79, 47)],
    'earth':   [(180, 146, 98), (142, 112, 75), (104, 78, 57), (65, 47, 43)],
    'basalt':  [(100, 93, 102), (65, 58, 67), (44, 38, 48), (27, 23, 32)],
    'ice':     [(228, 247, 255), (168, 210, 235), (113, 157, 201), (71, 102, 152)],
    'turf':    [(108, 164, 86), (66, 116, 68), (43, 80, 55), (27, 51, 43)],
    'loam':    [(116, 91, 74), (77, 58, 49), (52, 38, 39), (32, 23, 29)],
    'rot':     [(146, 84, 160), (95, 47, 109), (62, 29, 78), (37, 17, 51)],
    'glass':   [(194, 215, 238), (133, 159, 193), (92, 115, 155), (59, 74, 112)],
    'sand':    [(250, 227, 164), (219, 187, 121), (169, 137, 94), (114, 88, 73)],
    'paper':   [(250, 242, 217), (224, 212, 181), (175, 161, 137), (118, 106, 99)],
    'inkwell': [(70, 78, 112), (40, 44, 68), (26, 28, 48), (16, 16, 30)],
    'cream':   [(255, 248, 226), (240, 226, 192), (196, 176, 148), (134, 114, 106)],
    'hazard':  [(255, 226, 96), (236, 186, 40), (180, 130, 36), (116, 78, 38)],
    'green':   [(150, 214, 130), (90, 162, 92), (56, 112, 78), (34, 70, 60)],
    'scarlet': [(255, 142, 118), (222, 82, 72), (160, 48, 58), (98, 29, 45)],
    # these glow
    'arc':     [(236, 255, 255), (148, 230, 255), (74, 172, 244), (42, 112, 206)],
    'mend':    [(236, 255, 246), (138, 246, 222), (62, 204, 188), (30, 142, 148)],
    'weave':   [(252, 240, 255), (222, 178, 255), (172, 112, 246), (118, 66, 204)],
    'ember':   [(255, 250, 214), (255, 206, 96), (255, 142, 40), (214, 86, 24)],
    'shade':   [(250, 228, 255), (226, 132, 244), (170, 64, 214), (112, 34, 158)],
    'lattice': [(228, 255, 248), (122, 248, 226), (46, 208, 191), (22, 142, 148)],
    'alarm':   [(255, 228, 210), (255, 136, 108), (238, 74, 64), (160, 37, 53)],
    'ledger':  [(255, 251, 214), (255, 217, 96), (250, 171, 38), (198, 106, 23)],
    'bloom':   [(242, 255, 218), (170, 251, 124), (95, 211, 86), (45, 142, 71)],
    'frost':   [(252, 255, 255), (210, 242, 255), (150, 207, 248), (94, 153, 217)],
    'bolt':    [(255, 255, 230), (255, 243, 132), (242, 207, 58), (187, 145, 35)],
    'mirage':  [(255, 253, 240), (251, 236, 194), (230, 201, 141), (180, 149, 100)],
    'lamp':    [(255, 249, 218), (255, 228, 154), (253, 193, 91), (208, 135, 52)],
    'pearl':   [(255, 255, 255), (232, 238, 246), (198, 208, 226), (150, 162, 190)],
}
GLOWS = {'arc', 'mend', 'weave', 'ember', 'shade', 'lattice', 'alarm', 'ledger', 'bloom', 'frost', 'bolt', 'mirage', 'lamp', 'pearl'}


def turned(p, turn):
    """A point turned by Unity's Euler angles, in degrees: about z, then x, then y."""
    x, y, z = p
    a, b, c = (math.radians(t) for t in turn)
    x, y = x * math.cos(c) - y * math.sin(c), x * math.sin(c) + y * math.cos(c)
    y, z = y * math.cos(a) - z * math.sin(a), y * math.sin(a) + z * math.cos(a)
    x, z = x * math.cos(b) + z * math.sin(b), -x * math.sin(b) + z * math.cos(b)
    return (x, y, z)


class Chart:
    """One small drawing: a polygon in metres and what goes on it."""

    def __init__(self, key, poly, mat, decor=None, ink='all', tone='fall', scale=1.0, wear=1.0):
        self.key, self.poly, self.mat, self.decor = key, [tuple(p) for p in poly], mat, decor
        self.ink, self.tone, self.scale, self.wear = ink, tone, scale, wear
        us = [p[0] for p in poly]
        vs = [p[1] for p in poly]
        self.u0, self.u1, self.v0, self.v1 = min(us), max(us), min(vs), max(vs)

    def size(self, density):
        d = density * self.scale
        return (max(3, int(round((self.u1 - self.u0) * d))), max(3, int(round((self.v1 - self.v0) * d))))


class Canvas:
    """A chart while it is being painted. Coordinates are the chart's own, in metres, v up."""

    def __init__(self, chart, density, rng):
        self.c, self.rng = chart, rng
        self.w, self.h = chart.size(density)
        self.sx = self.w / max(1e-9, chart.u1 - chart.u0)
        self.sy = self.h / max(1e-9, chart.v1 - chart.v0)
        self.rgb = np.zeros((self.h, self.w, 3), np.float32)
        self.glow = np.zeros((self.h, self.w), np.float32)
        yy, xx = np.mgrid[0:self.h, 0:self.w]
        self.mask = self._inside(xx + 0.5, yy + 0.5)
        if not self.mask.any():
            self.mask[:] = True

    def px(self, u, v):
        return ((u - self.c.u0) * self.sx, (self.c.v1 - v) * self.sy)

    def _inside(self, x, y):
        pts = [self.px(*p) for p in self.c.poly]
        inside = np.zeros(x.shape, bool)
        j = len(pts) - 1
        for i in range(len(pts)):
            xi, yi = pts[i]
            xj, yj = pts[j]
            cross = ((yi > y) != (yj > y)) & (x < (xj - xi) * (y - yi) / ((yj - yi) or 1e-9) + xi)
            inside ^= cross
            j = i
        return inside

    # ---- the brushes ----
    def put(self, x, y, colour, glow=None):
        x, y = int(x), int(y)
        if 0 <= x < self.w and 0 <= y < self.h and self.mask[y, x]:
            self.rgb[y, x] = colour
            if glow is not None:
                self.glow[y, x] = glow

    def tone(self, mat, k):
        return RAMPS[mat][k]

    def line(self, a, b, colour=INK, wide=1, glow=0.0):
        x0, y0 = self.px(*a)
        x1, y1 = self.px(*b)
        n = int(max(abs(x1 - x0), abs(y1 - y0)) * 1.5) + 1
        for i in range(n + 1):
            t = i / n
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            for k in range(wide):
                if abs(x1 - x0) >= abs(y1 - y0):
                    self.put(x - 0.01, y - 0.01 + k, colour, glow)
                else:
                    self.put(x - 0.01 + k, y - 0.01, colour, glow)

    def poly(self, pts, mat, tones=(0, 1, 2), ink=True):
        """A painted panel: filled in the material's bands from top to bottom, with an ink edge."""
        p = [self.px(*q) for q in pts]
        yy, xx = np.mgrid[0:self.h, 0:self.w]
        x, y = xx + 0.5, yy + 0.5
        inside = np.zeros(x.shape, bool)
        j = len(p) - 1
        for i in range(len(p)):
            xi, yi = p[i]
            xj, yj = p[j]
            inside ^= ((yi > y) != (yj > y)) & (x < (xj - xi) * (y - yi) / ((yj - yi) or 1e-9) + xi)
            j = i
        inside &= self.mask
        if not inside.any():
            return
        ys = np.where(inside.any(axis=1))[0]
        top, bottom = ys[0], ys[-1] + 1
        for r in range(top, bottom):
            k = tones[min(len(tones) - 1, int((r - top) / max(1, bottom - top) * len(tones)))]
            self.rgb[r][inside[r]] = RAMPS[mat][k]
            self.glow[r][inside[r]] = 1.0 if mat in GLOWS else 0.0
        if ink:
            for i in range(len(pts)):
                self.line(pts[i], pts[(i + 1) % len(pts)], INK)

    def rect(self, u0, v0, u1, v1, mat, tones=(0, 1, 2), ink=True):
        self.poly([(u0, v0), (u1, v0), (u1, v1), (u0, v1)], mat, tones, ink)

    def bolt(self, u, v, mat='steel'):
        """A bolt is painted: a light dot, a dark one under it."""
        x, y = self.px(u, v)
        self.put(x, y, RAMPS[mat][0])
        self.put(x + 1, y, RAMPS[mat][1])
        self.put(x, y + 1, INK)
        self.put(x + 1, y + 1, INK)

    def hatch(self, u0, v0, u1, v1, step=3, colour=INK, every=1.0):
        """Ink hatching: short diagonal strokes, the comic-book shadow."""
        x0, y1 = self.px(u0, v0)
        x1, y0 = self.px(u1, v1)
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                if (x + y) % step == 0 and self.rng.random() < every:
                    self.put(x, y, colour, 0.0)

    # ---- the ground every chart starts from ----
    def base(self):
        c, rng = self.c, self.rng
        ramp = [np.array(t, np.float32) for t in RAMPS[c.mat]]
        glows = c.mat in GLOWS
        phase, wave = rng.random() * 6.28, 0.35 + rng.random() * 0.3
        for x in range(self.w):
            wob = math.sin(x * wave + phase) * 0.05 + math.sin(x * 0.17 + phase * 2) * 0.05
            col = np.where(self.mask[:, x])[0]
            if len(col) == 0:
                continue
            top, tall = col[0], col[-1] - col[0] + 1
            for y in col:
                f = (y - top + 0.5) / tall
                if c.tone == 'flat':
                    k = 1 if f < 0.72 + wob else 2
                elif c.tone == 'round':
                    k = 1 if 0.22 + wob < f < 0.68 + wob else (0 if f <= 0.22 + wob else 2)
                elif c.tone == 'dark':
                    k = 2 if f < 0.6 + wob else 3
                elif c.tone == 'light':
                    k = 0 if f < 0.45 + wob else 1
                else:
                    k = 0 if f < 0.16 + wob else (1 if f < 0.62 + wob else (2 if f < 0.9 + wob else 3))
                self.rgb[y, x] = ramp[k]
        if glows:
            self.glow[self.mask] = 1.0

    def wear(self):
        """Hatching in the low corner, a few scratches: selective, never noise all over."""
        c, rng = self.c, self.rng
        if c.wear <= 0 or c.mat in GLOWS or self.w < 10 or self.h < 7:
            return
        ramp = RAMPS[c.mat]
        deep = ramp[3]
        # a wedge of hatching that thins out from the lower right corner
        reach = min(self.w * 0.45, self.h * 1.3)
        for y in range(self.h):
            for x in range(self.w):
                d = (self.w - 1 - x) / max(1, reach) + (self.h - 1 - y) / max(1, self.h * 0.8)
                if d < 0.85 and (x + y) % 3 == 0:
                    self.put(x, y, deep)
        for _ in range(int(c.wear * (self.w * self.h) / 420.0 + 0.5)):
            x = rng.randrange(2, max(3, self.w - 4))
            y = rng.randrange(2, max(3, self.h - 2))
            n = rng.randrange(2, 5)
            for i in range(n):
                self.put(x + i, y - i // 2, ramp[0])
                self.put(x + i, y - i // 2 + 1, deep)

    def edges(self):
        """The ink line round the drawing, and the painted light just inside its top edge."""
        c = self.c
        if c.ink == 'none' or min(self.w, self.h) < 4:
            return
        m = np.pad(self.mask, 1)
        up, down = ~m[:-2, 1:-1], ~m[2:, 1:-1]
        left, right = ~m[1:-1, :-2], ~m[1:-1, 2:]
        if c.ink == 'ends':
            rim = (left | right) & self.mask
            top = np.zeros_like(rim)
        else:
            rim = (up | down | left | right) & self.mask
            top = np.zeros_like(rim)
            top[1:] = (up & self.mask)[:-1]
            top &= self.mask & ~rim
        if c.mat in GLOWS:
            self.rgb[rim] = RAMPS[c.mat][2]
            return
        light = np.array(RAMPS[c.mat][0], np.float32)
        if self.h >= 6:
            self.rgb[top] = light
        self.rgb[rim] = INK
        self.glow[rim] = 0.0

    def paint(self):
        self.base()
        self.wear()
        self.edges()
        if self.c.decor is not None:
            self.c.decor(self)
        # a 15-bit colour, as the telegraph tiles use
        rgb = np.round(np.clip(self.rgb, 0, 255) / 255 * 31) / 31 * 255
        return rgb, self.glow, self.mask


class Model:
    """The parts of one asset. Each mesh object has its own faces; all of them share one texture."""

    def __init__(self, name):
        self.name = name
        self.objects = {}
        self.order = []
        self.charts = {}
        self.markers = {}
        self.fine = 1.0                 # texels for every drawing but those marked otherwise, against the coarsest
        self.unit = 1.0                 # how much bigger than a weapon this is: sizes the shared strips
        self.frames = []
        self.at('Body')

    def at(self, obj):
        self.now = obj
        if obj not in self.objects:
            self.objects[obj] = dict(verts=[], faces=[], pivot=(0.0, 0.0, 0.0))
            self.order.append(obj)

    def pivot(self, p):
        self.objects[self.now]['pivot'] = tuple(p)

    def marker(self, name, p):
        self.markers[name] = self.placed(p)

    def frame(self, at=(0, 0, 0), turn=(0, 0, 0), size=1.0, flip=False):
        """with m.frame(...): everything made inside is moved, turned (Unity's Euler angles) and sized as one."""
        return Frame(self, at, turn, size, flip)

    def placed(self, p):
        for f in reversed(self.frames):
            x, y, z = (p[i] * f.size[i] for i in range(3))
            x, y, z = turned((-x if f.flip else x, y, z), f.turn)
            p = (x + f.at[0], y + f.at[1], z + f.at[2])
        return tuple(p)

    def chart(self, key, poly, mat, **kw):
        if key not in self.charts:
            kw['scale'] = kw.get('scale', 1.0) * (self.fine if key not in ('blade',) else 1.0)
            self.charts[key] = Chart(key, poly, mat, **kw)
        return key

    def part(self, verts, faces, shade=1.0, raw=False):
        """verts in Unity's axes; faces as (indices, chart key, uv in the chart's metres).

        raw faces keep the way they were wound (clockwise from their front, as Unity has it), for walls and
        cloth that are not closed shapes; all others are turned to face outward when the mesh is made."""
        o = self.objects[self.now]
        base = len(o['verts'])
        o['verts'] += [self.placed(v) for v in verts]
        flipped = sum(f.flip for f in self.frames) % 2 == 1
        centre = np.mean(np.array(verts, float), axis=0)
        for idx, key, uv in faces:
            idx, uv = [base + i for i in idx], [tuple(q) for q in uv]
            if raw and flipped:
                idx, uv = idx[::-1], uv[::-1]
            o['faces'].append(dict(idx=idx, key=key, uv=uv, shade=shade, raw=raw))
        return centre

    # ---- the shapes ----
    def prism(self, key, profile, half, mat, rim=None, decor=None, x=0.0, taper=None, move=None, tone='fall',
              shade=1.0, scale=1.0, wear=1.0, rimtone='flat', skip=(), rims=None):
        """A side profile in (z, y), given a thickness across x: frames, grips, stocks, guards.

        taper(z, y) scales the thickness at each corner, which is what keeps a slab from looking like one.
        Both faces share one drawing. skip leaves out rim faces nobody can see, by their first corner, and
        rims gives a rim face its own material and drawing: u runs from its first corner to its second, v
        across the thickness, both from the face's middle."""
        n = len(profile)
        area = sum(profile[i][0] * profile[(i + 1) % n][1] - profile[(i + 1) % n][0] * profile[i][1] for i in range(n))
        if area < 0:
            profile = profile[::-1]
            skip = tuple((n - 2 - k) % n for k in skip)
            rims = {(n - 2 - k) % n: v for k, v in (rims or {}).items()}
            turned = -1
        else:
            turned = 1
        rims = rims or {}
        verts = []
        for side in (1, -1):
            for z, y in profile:
                w = half * (taper(z, y) if taper else 1.0)
                verts.append((x + side * w, y, z))
        if move is not None:
            verts = [move(v) for v in verts]
        self.chart(key, profile, mat, decor=decor, tone=tone, scale=scale, wear=wear)
        faces = []
        # +x face: seen from +x, z runs to the left, so the order (z, y) counter-clockwise is clockwise from there
        faces.append((list(range(n))[::-1], key, [profile[i] for i in range(n)][::-1]))
        faces.append((list(range(n, 2 * n)), key, list(profile)))
        rim = rim or mat
        for i in range(n):
            if i in skip:
                continue
            j = (i + 1) % n
            long = math.dist(profile[i], profile[j])
            if i in rims:
                rmat, rdecor = rims[i]
                wa = half * (taper(*profile[i]) if taper else 1.0)
                wb = half * (taper(*profile[j]) if taper else 1.0)
                rk = '%s_rim%d' % (key, i)
                # as seen from outside: along the edge one way, across the thickness the other
                quad = [(-turned * long / 2, wa), (turned * long / 2, wb), (turned * long / 2, -wb), (-turned * long / 2, -wa)]
                self.chart(rk, quad, rmat, decor=rdecor, tone=rimtone, scale=scale, wear=0.5)
                faces.append(([i, j, n + j, n + i], rk, quad))
                continue
            rk = self.strip(rim, long, half * 2, rimtone)
            c = self.charts[rk]
            faces.append(([i, j, n + j, n + i], rk, [(c.u0, c.v0), (c.u1, c.v0), (c.u1, c.v1), (c.u0, c.v1)]))
        self.part(verts, faces, shade)

    def strip(self, mat, long, wide, tone='flat'):
        """The narrow faces round a slab share a few strips of plain material, sorted by length."""
        band = min([b * self.unit for b in (0.03, 0.07, 0.16)], key=lambda b: abs(math.log(b / max(long, 1e-4))))
        w = min([b * self.unit for b in (0.02, 0.045)], key=lambda b: abs(b - wide))
        key = '_strip_%s_%s_%g_%g' % (mat, tone, band, w)
        self.chart(key, [(0, 0), (band, 0), (band, w), (0, w)], mat, tone=tone, wear=0.0)
        return key

    def loft(self, key, rings, sides, mat, centre=(0, 0, 0), axis='z', phase=0.5, mats=None, decors=None, caps=(None, None),
             capdecor=(None, None), shade=1.0, tone='flat', squash=(1.0, 1.0), wear=0.6, scale=1.0, spokes=None, alt=1):
        """A turned shape: rings of (position along the axis, radius), with a flat facet for each side.

        mats and decors name each length's material and drawing. caps gives the material of a closed end.
        spokes multiplies the radius corner by corner (a fluted cylinder, a gear). Every facet of a length
        shares one drawing, or alt of them in turn."""
        def place(t, r, k):
            a = 2 * math.pi * (k + phase) / sides
            f = spokes[k % len(spokes)] if spokes else 1.0
            p, q = math.cos(a) * r * f * squash[0], math.sin(a) * r * f * squash[1]
            if axis == 'z':
                v = (p, q, t)
            elif axis == 'x':
                v = (t, q, -p)
            else:
                v = (p, t, -q)
            return (v[0] + centre[0], v[1] + centre[1], v[2] + centre[2])
        verts, start = [], []
        for t, r in rings:
            start.append(len(verts))
            if r <= 1e-6:
                verts.append(place(t, 0, 0))
            else:
                verts += [place(t, r, k) for k in range(sides)]
        faces = []
        for s in range(len(rings) - 1):
            (t0, r0), (t1, r1) = rings[s], rings[s + 1]
            m = mats[s] if mats else mat
            long = math.hypot(t1 - t0, r1 - r0)
            f = 2 * math.sin(math.pi / sides)
            w0, w1 = r0 * f / 2, r1 * f / 2
            poly = [(0, -w0), (long, -w1), (long, w1), (0, w0)]
            for k in range(sides):
                j = (k + 1) % sides
                ck = '%s_%d_%d' % (key, s, k % alt)
                dec = decors[s] if decors else None
                self.chart(ck, poly, m, decor=dec, ink='ends', tone=tone, wear=wear, scale=scale)
                a, b = start[s], start[s + 1]
                if r0 <= 1e-6:
                    faces.append(([a, b + k, b + j], ck, [(0, 0), (long, -w1), (long, w1)]))
                elif r1 <= 1e-6:
                    faces.append(([a + k, b, a + j], ck, [(0, -w0), (long, 0), (0, w0)]))
                else:
                    faces.append(([a + k, b + k, b + j, a + j], ck, poly))
        for end in (0, 1):
            if caps[end] is None:
                continue
            t, r = rings[0] if end == 0 else rings[-1]
            pts = []
            for k in range(sides):
                a = 2 * math.pi * (k + phase) / sides
                g = spokes[k % len(spokes)] if spokes else 1.0
                pts.append((math.cos(a) * r * g * squash[0], math.sin(a) * r * g * squash[1]))
            ck = '%s_cap%d' % (key, end)
            self.chart(ck, pts, caps[end], decor=capdecor[end], tone='flat', wear=0.0, scale=scale)
            b = start[0] if end == 0 else start[-1]
            idx = [b + k for k in range(sides)]
            uv = list(pts)
            if end == 1:
                idx, uv = idx[::-1], uv[::-1]
            faces.append((idx, ck, uv))
        self.part(verts, faces, shade)

    def box(self, key, centre, size, mat, turn=(0, 0, 0), decor=None, shade=1.0, taper=1.0, rim=None, wear=0.6, tone='fall'):
        """A block, turned about its own middle (degrees about x, then y, then z); taper narrows its front end."""
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        rx, ry, rz = (math.radians(a) for a in turn)

        def move(v):
            x, y, z = v
            if z > 0:
                x, y = x * taper, y * taper
            y, z = y * math.cos(rx) - z * math.sin(rx), y * math.sin(rx) + z * math.cos(rx)
            x, z = x * math.cos(ry) + z * math.sin(ry), -x * math.sin(ry) + z * math.cos(ry)
            x, y = x * math.cos(rz) - y * math.sin(rz), x * math.sin(rz) + y * math.cos(rz)
            return (x + centre[0], y + centre[1], z + centre[2])
        self.prism(key, [(-hz, -hy), (hz, -hy), (hz, hy), (-hz, hy)], hx, mat, rim=rim, decor=decor, move=move, shade=shade, wear=wear, tone=tone)

    # ---- the shapes of buildings, machines and growing things ----
    def block(self, key, centre, size, mat, turn=(0, 0, 0), decor=None, mats=None, top=(1.0, 1.0), lean=(0.0, 0.0), tone='fall',
              wear=1.0, scale=1.0, skip=(), shade=1.0, wide=None):
        """A block with a drawing for each pair of faces. top narrows its upper face, lean moves it.

        decor and mats are for every side, or a dict by face: x, z, front (+z), back, right (+x), left, top, bottom.
        wide stretches the bottom the same way as top."""
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        bx, bz = wide or (1.0, 1.0)
        low = [(-hx * bx, -hz * bz), (hx * bx, -hz * bz), (hx * bx, hz * bz), (-hx * bx, hz * bz)]
        high = [(-hx * top[0] + lean[0], -hz * top[1] + lean[1]), (hx * top[0] + lean[0], -hz * top[1] + lean[1]),
                (hx * top[0] + lean[0], hz * top[1] + lean[1]), (-hx * top[0] + lean[0], hz * top[1] + lean[1])]
        verts = []
        for y, ring in ((-hy, low), (hy, high)):
            for x, z in ring:
                p = turned((x, y, z), turn)
                verts.append((p[0] + centre[0], p[1] + centre[1], p[2] + centre[2]))

        def pick(what, *names):
            if not isinstance(what, dict):
                return what
            for n in names:
                if n in what:
                    return what[n]
            return None
        # face: corners in order from its lower left as seen from outside, its name, its family, and its flat drawing
        sides = [
            ('back', 'z', (0, 1, 5, 4), lambda i: ((low + high)[i][0], -hy if i < 4 else hy)),
            ('front', 'z', (2, 3, 7, 6), lambda i: (-(low + high)[i][0], -hy if i < 4 else hy)),
            ('right', 'x', (1, 2, 6, 5), lambda i: ((low + high)[i][1], -hy if i < 4 else hy)),
            ('left', 'x', (3, 0, 4, 7), lambda i: (-(low + high)[i][1], -hy if i < 4 else hy)),
            ('top', 'y', (4, 5, 6, 7), lambda i: (low + high)[i]),
            ('bottom', 'y', (3, 2, 1, 0), lambda i: (-(low + high)[i][0], (low + high)[i][1])),
        ]
        faces = []
        for name, family, corners, flat in sides:
            if name in skip or family in skip:
                continue
            uv = [flat(i) for i in corners]
            d = pick(decor, name, family) if isinstance(decor, dict) else (decor if family != 'y' else None)
            m = (pick(mats, name, family) if mats else None) or mat
            own = isinstance(decor, dict) and name in decor or isinstance(mats, dict) and name in mats
            ck = '%s_%s' % (key, name if own or family == 'y' else family)
            self.chart(ck, uv, m, decor=d, wear=wear, scale=scale, tone='light' if name == 'top' else ('dark' if name == 'bottom' else tone))
            # those corners run anticlockwise; a front face in Unity runs clockwise. Left as wound, because a block
            # with most of its faces left out gives Blender nothing to tell its outside by
            faces.append((list(corners)[::-1], ck, uv[::-1]))
        self.part(verts, faces, shade, raw=True)

    def plate(self, key, outline, half, mat, centre=(0, 0, 0), turn=(0, 0, 0), **kw):
        """An outline in (x, y) given a thickness along z: gears, signs, fins, cloth."""
        def move(v):
            p = turned((v[2], v[1], -v[0]), turn)
            return (p[0] + centre[0], p[1] + centre[1], p[2] + centre[2])
        self.prism(key, outline, half, mat, move=move, **kw)

    def gear(self, key, centre, r, teeth, half, mat, turn=(0, 0, 0), decor=None, rim=None, deep=0.2, scale=1.0):
        """A gear facing along z, with square chunky teeth."""
        pts = []
        for t in range(teeth):
            for f, k in ((-0.30, 1 - deep), (-0.22, 1.0), (0.22, 1.0), (0.30, 1 - deep)):
                a = 2 * math.pi * (t + f) / teeth
                pts.append((math.cos(a) * r * k, math.sin(a) * r * k))
        self.plate(key, pts, half, mat, centre, turn, decor=decor, rim=rim, scale=scale)

    def blob(self, key, centre, radii, mat, seed=1, sides=6, levels=((-1, 0.45), (-0.35, 0.95), (0.4, 0.85), (1, 0.35)), jitter=0.12, tone='fall',
             decor=None, turn=(0, 0, 0), wear=0.6, scale=1.0, alt=2, shade=1.0, mats=None):
        """A chunky, uneven lump: rocks, leaf clumps, heaps, smoke. levels are (height, girth) from bottom to top."""
        rng = random.Random(seed)
        rings = []
        for t, r in levels:
            ring = []
            for k in range(sides):
                a = 2 * math.pi * (k + 0.5 * (len(rings) % 2)) / sides
                f = r * (1 + rng.uniform(-jitter, jitter) * 1.6)
                p = turned((math.cos(a) * radii[0] * f, (t + rng.uniform(-jitter, jitter) * 0.5) * radii[1], math.sin(a) * radii[2] * f), turn)
                ring.append((p[0] + centre[0], p[1] + centre[1], p[2] + centre[2]))
            rings.append(ring)
        verts = [v for ring in rings for v in ring]
        faces = []
        girth = (radii[0] + radii[2]) / 2
        for i in range(len(rings) - 1):
            w0, w1 = (levels[i + j][1] * girth * math.pi / sides for j in (0, 1))
            h = math.hypot((levels[i + 1][0] - levels[i][0]) * radii[1], (levels[i + 1][1] - levels[i][1]) * girth)
            poly = [(-w0, 0), (w0, 0), (w1, h), (-w1, h)]
            for k in range(sides):
                j = (k + 1) % sides
                ck = '%s_%d_%d' % (key, i, k % alt)
                self.chart(ck, poly, mats[i] if mats else mat, decor=decor, ink='ends', tone=tone, wear=wear, scale=scale)
                a, b = i * sides, (i + 1) * sides
                faces.append(([a + j, a + k, b + k, b + j], ck, poly))
        for end, ring in ((0, 0), (1, len(rings) - 1)):
            r = levels[ring][1] * girth
            poly = [(math.cos(2 * math.pi * k / sides) * r, math.sin(2 * math.pi * k / sides) * r) for k in range(sides)]
            ck = '%s_end%d' % (key, end)
            self.chart(ck, poly, (mats[0] if end == 0 else mats[-1]) if mats else mat, ink='none', tone='light' if end else 'dark', wear=0.0, scale=scale * 0.7)
            faces.append(([ring * sides + k for k in range(sides)], ck, poly))
        self.part(verts, faces, shade)

    def tube(self, key, points, r, mat, sides=6, decor=None, mats=None, caps=True, wear=0.4, scale=1.0, shade=1.0, tone='round'):
        """A pipe, limb or root through points; r is one radius or one for each point."""
        P = [np.array(p, float) for p in points]
        R = list(r) if isinstance(r, (list, tuple)) else [r] * len(P)
        verts, side = [], None
        for i, p in enumerate(P):
            t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)])
            t = t / (np.linalg.norm(t) or 1)
            if side is None:
                side = np.cross(t, (0, 1, 0) if abs(t[1]) < 0.9 else (1, 0, 0))
            side = side - t * np.dot(side, t)
            side = side / (np.linalg.norm(side) or 1)
            up = np.cross(side, t)
            for k in range(sides):
                a = 2 * math.pi * (k + 0.5) / sides
                verts.append(tuple(p + (side * math.cos(a) + up * math.sin(a)) * R[i]))
        faces = []
        for i in range(len(P) - 1):
            long = float(np.linalg.norm(P[i + 1] - P[i]))
            w0, w1 = (R[i + j] * math.sin(math.pi / sides) for j in (0, 1))
            poly = [(0, -w0), (long, -w1), (long, w1), (0, w0)]
            ck = '%s_%d' % (key, i)
            self.chart(ck, poly, mats[i] if mats else mat, decor=decor, ink='ends', tone=tone, wear=wear, scale=scale)
            for k in range(sides):
                j = (k + 1) % sides
                a, b = i * sides, (i + 1) * sides
                faces.append(([a + k, b + k, b + j, a + j], ck, poly))
        if caps:
            for end, i in ((0, 0), (1, len(P) - 1)):
                if R[i] < 1e-4:
                    continue
                poly = [(math.cos(2 * math.pi * k / sides) * R[i], math.sin(2 * math.pi * k / sides) * R[i]) for k in range(sides)]
                ck = '%s_cap%d' % (key, end)
                self.chart(ck, poly, (mats[0] if end == 0 else mats[-1]) if mats else mat, tone='flat', wear=0.0, scale=scale)
                faces.append(([i * sides + k for k in range(sides)], ck, poly))
        self.part(verts, faces, shade)

    def sheet(self, key, rows, size, mat, decor=None, double=True, tone='flat', scale=1.0, wear=1.0, ink='all'):
        """A skin over a grid of points, rows from the bottom up and each from left to right as its front shows them."""
        w, h = size
        self.chart(key, [(0, 0), (w, 0), (w, h), (0, h)], mat, decor=decor, tone=tone, scale=scale, wear=wear, ink=ink)
        n, m = len(rows), len(rows[0])
        verts = [p for row in rows for p in row]
        faces = []
        for i in range(n - 1):
            for j in range(m - 1):
                c = [i * m + j, (i + 1) * m + j, (i + 1) * m + j + 1, i * m + j + 1]          # clockwise from the front
                uv = [((q % m) / (m - 1) * w, (q // m) / (n - 1) * h) for q in c]
                faces.append((c, key, uv))
        self.part(verts, faces, raw=True)
        if double:
            self.part(verts, [(c[::-1], k, uv[::-1]) for c, k, uv in faces], raw=True)

    def arc(self, key, a0, a1, r0, y0, r1, y1, n, mat, decor=None, tone='fall', scale=1.0, wear=1.0, out=False, repeat=1):
        """A piece of a round room, between two angles in degrees from the north (+z): a wall seen from inside, a roof
        that narrows as it rises, a flat ring that faces up (y0 = y1, r1 above r0). out turns it to face outward.
        repeat lays its drawing that many times along the arc."""
        reach = math.radians(a1 - a0)
        w, h = reach * max(r0, r1) / repeat, math.hypot(r1 - r0, y1 - y0)
        w0, w1 = reach * r0 / repeat, reach * r1 / repeat
        self.chart(key, [(-w0 / 2, 0), (w0 / 2, 0), (w1 / 2, h), (-w1 / 2, h)] if min(w0, w1) > 0 else [(-w / 2, 0), (w / 2, 0), (w / 2, h), (-w / 2, h)],
                   mat, decor=decor, tone=tone, scale=scale, wear=wear)
        verts, faces = [], []
        for k in range(n + 1):
            a = math.radians(a0) + reach * k / n
            verts.append((math.sin(a) * r0, y0, math.cos(a) * r0))
            verts.append((math.sin(a) * r1, y1, math.cos(a) * r1))
        per = n // repeat
        for k in range(n):
            f0, f1 = (k % per) / per - 0.5, (k % per + 1) / per - 0.5
            v = k * 2
            idx = [v, v + 1, v + 3, v + 2]
            uv = [(f0 * w0, 0), (f0 * w1, h), (f1 * w1, h), (f1 * w0, 0)]
            if out:
                idx, uv = idx[::-1], uv[::-1]
            faces.append((idx, key, uv))
        self.part(verts, faces, raw=True)

    # ---- the texture ----
    def paint(self, size=128, seed=7, pad=1, skin=None):
        """Packs every chart into one square and paints it. Finds the largest scale at which they all fit.

        skin swaps materials for this painting: the same model in another palette."""
        if skin:
            kept = {k: RAMPS[k] for k in skin}
            RAMPS.update({k: RAMPS[v] for k, v in skin.items()})
            try:
                return self.paint(size, seed, pad)
            finally:
                RAMPS.update(kept)
        charts = list(self.charts.values())
        lo, hi, best = 2.0, 3000.0, None
        for _ in range(28):
            mid = math.sqrt(lo * hi)
            got = self._pack(charts, mid, size, pad)
            if got is None:
                hi = mid
            else:
                lo, best = mid, (mid, got)
        density, spots = best
        image = np.zeros((size, size, 4), np.float32)
        image[..., :3] = INK
        used = np.zeros((size, size), bool)
        for i, c in enumerate(charts):
            x, y, turned = spots[c.key]
            rgb, glow, mask = Canvas(c, density, random.Random(seed * 1000 + i)).paint()
            block = np.dstack([rgb, glow * 255])
            block, mask = grow(block, mask, pad)
            if turned:
                block, mask = np.rot90(block, axes=(0, 1)), np.rot90(mask)
            h, w = mask.shape
            sub = image[y:y + h, x:x + w]
            sub[mask] = block[mask]
            used[y:y + h, x:x + w] |= mask
        self.density, self.spots, self.size, self.pad = density, spots, size, pad
        self.fill = float(used.mean())
        return np.clip(np.round(image), 0, 255).astype(np.uint8)

    def _pack(self, charts, density, size, pad):
        """Skyline packing, tallest first, each chart either way up."""
        sky = [0] * size
        spots = {}
        for c in sorted(charts, key=lambda c: -max(c.size(density))):
            w, h = c.size(density)
            w, h = w + 2 * pad, h + 2 * pad
            best = None
            for turned in (False, True):
                cw, ch = (h, w) if turned else (w, h)
                if cw > size or ch > size:
                    continue
                for x in range(size - cw + 1):
                    y = max(sky[x:x + cw])
                    if y + ch <= size and (best is None or (y + ch, x) < best[:2]):
                        best = (y + ch, x, y, cw, turned)
            if best is None:
                return None
            top, x, y, cw, turned = best
            for i in range(x, x + cw):
                sky[i] = top
            spots[c.key] = (x, y, turned)
        return spots

    def uv(self, key, p):
        """A chart point as a texture coordinate, v up."""
        c = self.charts[key]
        x, y, turned = self.spots[key]
        w, h = c.size(self.density)
        # half a texel in from the edge, so a facet never picks up its neighbour
        px = (p[0] - c.u0) / max(1e-9, c.u1 - c.u0) * w
        py = (c.v1 - p[1]) / max(1e-9, c.v1 - c.v0) * h
        px, py = min(max(px, 0.15), w - 0.15) + self.pad, min(max(py, 0.15), h - 0.15) + self.pad
        if turned:
            # np.rot90 turns the block a quarter anticlockwise
            px, py = py, (w + 2 * self.pad) - px
        return ((x + px) / self.size, 1.0 - (y + py) / self.size)

    def triangles(self, obj=None):
        names = [obj] if obj else self.order
        return sum(len(f['idx']) - 2 for n in names for f in self.objects[n]['faces'])


class Frame:
    """A place, a turn and a size that apply to everything a model is given while it is open."""

    def __init__(self, model, at, turn, size, flip):
        self.model, self.at, self.turn, self.flip = model, at, turn, flip
        self.size = size if isinstance(size, (list, tuple)) else (size, size, size)

    def __enter__(self):
        self.model.frames.append(self)
        return self

    def __exit__(self, *_):
        self.model.frames.pop()


def grow(block, mask, pad):
    """The drawing's edge texels copied outward, so mipmaps never bleed the gap between charts in."""
    h, w = mask.shape
    b = np.zeros((h + 2 * pad, w + 2 * pad, block.shape[2]), np.float32)
    m = np.zeros((h + 2 * pad, w + 2 * pad), bool)
    b[pad:pad + h, pad:pad + w] = block
    m[pad:pad + h, pad:pad + w] = mask
    for _ in range(pad + max(h, w)):
        if m.all():
            break
        nb, nm = b.copy(), m.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sm = np.roll(m, (dy, dx), (0, 1))
            sb = np.roll(b, (dy, dx), (0, 1))
            if dy == 1: sm[0] = False
            if dy == -1: sm[-1] = False
            if dx == 1: sm[:, 0] = False
            if dx == -1: sm[:, -1] = False
            take = sm & ~nm
            nb[take] = sb[take]
            nm |= take
        b, m = nb, nm
    return b, m


def painted_light(normal):
    """The vertex colour of a face: light from above and a little ahead, shadows that lean violet.

    Three steps, as the guide's three shading bands. The value multiplies the texture in linear light."""
    x, y, z = normal
    d = 0.86 * y + 0.18 * z + 0.12 * x
    if d > 0.45:
        c = (1.0, 1.0, 1.0)
    elif d > -0.25:
        c = (0.93, 0.92, 0.96)
    else:
        c = (0.66, 0.62, 0.74)
    return tuple(v ** 2.2 for v in c)


def to_blender(p):
    """Unity (x, y, z) to Blender. Unity's FBX import turns it back."""
    return (-p[0], -p[2], p[1])
