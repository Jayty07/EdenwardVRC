"""Edenward - painted ground and floor tiles, 128 px for 8 m (code drop 50).

    python3 Tools/art/make_tiles.py [--sheet FILE]

Floors are where telegraphs are drawn, so these stay quiet: three close tones of one material, few marks, no black
ink except where two plates meet, and nothing red or orange. Every tile meets itself on all four sides, so the
terrain can repeat it and an arena can lay its two versions like a chequerboard.
"""
import math
import os
import random
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from forge import ROOT, save  # noqa: E402
from inkbound import INK, RAMPS  # noqa: E402

N = 128
OUT = os.path.join(ROOT, 'Assets', 'Edenward', 'Art', 'Tiles')


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


class Tile:
    def __init__(self, seed, body, light, shade, ink=None):
        self.r = random.Random(seed)
        self.body, self.light, self.shade = body, light, shade
        self.ink = ink or mix(shade, INK, 0.55)
        self.rgb = np.zeros((N, N, 3), np.float32) + np.array(body, np.float32)
        self.glow = np.zeros((N, N), np.float32)

    def put(self, x, y, c, glow=0.0):
        x, y = int(math.floor(x)) % N, int(math.floor(y)) % N
        self.rgb[y, x] = c
        self.glow[y, x] = glow

    def patches(self, amount=0.32, waves=5, k=(1, 2, 3)):
        """Broad soft shapes in a lighter and a darker tone, from a few waves that close on themselves."""
        yy, xx = np.mgrid[0:N, 0:N] * 2 * math.pi / N
        f = np.zeros((N, N))
        for _ in range(waves):
            a, b = self.r.choice(k) * self.r.choice((-1, 1)), self.r.choice(k) * self.r.choice((-1, 1))
            f += np.sin(xx * a + yy * b + self.r.random() * 6.28)
        hi, lo = np.quantile(f, 1 - amount), np.quantile(f, amount)
        self.rgb[f > hi] = self.light
        self.rgb[f < lo] = self.shade
        return self

    def strokes(self, n, long, lean, colour, wide=0.6):
        for _ in range(n):
            x, y, a = self.r.uniform(0, N), self.r.uniform(0, N), math.radians(lean + self.r.uniform(-25, 25))
            for i in range(int(long * self.r.uniform(0.6, 1.3))):
                self.put(x + math.cos(a) * i, y - math.sin(a) * i, colour)
        return self

    def tufts(self, n, colour, top=None):
        for _ in range(n):
            x, y = self.r.uniform(0, N), self.r.uniform(0, N)
            for dx, h in ((-2, 3), (0, 5), (2, 3)):
                for i in range(h):
                    self.put(x + dx + dx * i * 0.25, y - i, colour if i < h - 1 or not top else top)
        return self

    def stones(self, n, r=4):
        for _ in range(n):
            x, y, w = self.r.uniform(0, N), self.r.uniform(0, N), self.r.uniform(r * 0.5, r)
            for j in range(-int(w), int(w) + 1):
                for i in range(-int(w * 1.4), int(w * 1.4) + 1):
                    d = (i / (w * 1.4)) ** 2 + (j / w) ** 2
                    if d <= 1:
                        self.put(x + i, y + j, self.ink if d > 0.72 and j > -w * 0.2 else (self.light if j < 0 else self.shade))
        return self

    def cracks(self, n, steps=16, light=True):
        for _ in range(n):
            x, y, a = self.r.uniform(0, N), self.r.uniform(0, N), self.r.uniform(0, 6.28)
            for i in range(steps):
                if i % 4 == 0:
                    a += self.r.uniform(-0.9, 0.9)
                x, y = x + math.cos(a), y + math.sin(a)
                self.put(x, y, self.ink)
                if light:
                    self.put(x, y + 1, self.light)
        return self

    def lines(self, step, upright=False, dark=None, wave=0.0, light=True):
        """Furrows, planks, ripples: a dark line and a light one beside it, every so many texels."""
        for k in range(0, N, step):
            for i in range(N):
                o = k + wave * math.sin(i * 2 * math.pi / N * 2 + k)
                p, q = ((o, i), (o + 1, i)) if upright else ((i, o), (i, o + 1))
                self.put(*p, dark or self.ink)
                if light:
                    self.put(*q, self.light)
        return self

    def slabs(self, cols, rows, offset=False, bolts=False, inset=True):
        """Plates: the ink line falls on the tile's own edge, so it is where two tiles meet too."""
        w, h = N // cols, N // rows
        for j in range(rows):
            for i in range(-1, cols + 1):
                x0, y0 = i * w + (w // 2 if offset and j % 2 else 0), j * h
                for x in range(w):
                    self.put(x0 + x, y0, self.ink)
                    if inset:
                        self.put(x0 + x, y0 + 1, self.light)
                for y in range(h):
                    self.put(x0, y0 + y, self.ink)
                if bolts:
                    for x, y in ((4, 5), (w - 5, 5), (4, h - 5), (w - 5, h - 5)):
                        self.put(x0 + x, y0 + y, self.light)
                        self.put(x0 + x, y0 + y + 1, self.ink)
        return self

    def circuit(self, colour, n=3):
        for _ in range(n):
            x, y = self.r.randrange(N), self.r.randrange(N)
            for _ in range(3):
                dx, dy = self.r.choice(((1, 0), (0, 1), (-1, 0), (0, -1)))
                for _ in range(self.r.randrange(10, 26)):
                    x, y = x + dx, y + dy
                    self.put(x, y, colour)
        return self

    def save(self, name):
        # not rounded to 15 bits as the models' textures are: tones this close would shift in hue
        rgb = np.clip(self.rgb, 0, 255)
        img = np.dstack([rgb, self.glow * 255])
        save(np.clip(np.round(img), 0, 255).astype(np.uint8), os.path.join(OUT, 'EwTile_%s.png' % name))
        return name, np.clip(np.round(rgb), 0, 255).astype(np.uint8)


def tones(mat, lift=0.30, drop=0.30, k=1, pull=None, by=0.0):
    """The three close tones a floor may use: the material's body, and a little either way."""
    ramp = RAMPS[mat]
    body = mix(ramp[k], pull, by) if pull else ramp[k]
    return body, mix(body, ramp[max(0, k - 1)], lift), mix(body, ramp[min(3, k + 1)], drop)


def all_tiles():
    made = []
    # ---- the terrain ----
    t = Tile(1, *tones('green', 0.26, 0.34, 1, (92, 110, 84), 0.45)).patches()
    made.append(t.tufts(16, mix(t.shade, (34, 70, 60), 0.4), t.light).strokes(10, 5, 80, t.light).save('Meadow'))
    t = Tile(2, *tones('slate', 0.22, 0.28)).patches()
    made.append(t.cracks(3, 14).stones(4, 4).strokes(12, 7, 20, t.shade).save('OutlawGround'))
    t = Tile(3, *tones('canvas', 0.10, 0.30, 2, (140, 134, 122), 0.6)).patches(0.25)
    made.append(t.stones(9, 3).strokes(8, 6, 0, t.shade).save('OutlawPath'))
    t = Tile(4, *tones('slate', 0.20, 0.35, 2)).patches(0.3)
    made.append(t.strokes(34, 16, 62, t.shade).strokes(14, 12, 62, t.light).cracks(4, 20).save('OutlawRock'))
    # deep maroon and rust-brown, well away from a telegraph's orange
    t = Tile(5, *tones('loam', 0.26, 0.30, 1, (88, 58, 56), 0.5)).patches()
    made.append(t.cracks(5, 18).stones(3, 4).strokes(10, 8, 10, t.shade).save('AshGround'))
    t = Tile(6, *tones('ash', 0.10, 0.28, 2, (112, 106, 104), 0.7)).patches(0.25)
    made.append(t.stones(8, 3).lines(32, True, t.shade, 3.0, False).save('AshPath'))
    t = Tile(7, *tones('basalt', 0.22, 0.30, 2)).patches(0.3)
    made.append(t.lines(16, False, t.shade, 2.0).cracks(4, 20).save('AshRock'))
    t = Tile(8, *tones('bore', 0.35, 0.35, 1)).patches(0.3)
    made.append(t.cracks(8, 22).stones(4, 3).save('Scorch'))
    # ---- the arenas: two of each, laid like a chequerboard ----
    for k, name in enumerate('AB'):
        t = Tile(20 + k, *tones('earth', 0.20, 0.26, 1 if k == 0 else 1, (120, 92, 62), 0.25 * k)).patches(0.2)
        made.append(t.lines(16, True, mix(t.shade, t.ink, 0.35), 1.5).strokes(16, 5, 80, RAMPS['straw'][2]).save('Earth' + name))
        t = Tile(30 + k, *tones('inkwell', 0.09, 0.16, 1, (48, 56, 74), 0.4 + 0.3 * k)).patches(0.18)
        made.append(t.slabs(2, 2, False, True).circuit(mix(t.light, RAMPS['lattice'][2], 0.35), 3).save('Slate' + name))
        t = Tile(40 + k, *tones('inkwell', 0.08 + 0.05 * k, 0.16, 1)).patches(0.18)
        made.append(t.slabs(1, 1, False, True).lines(32, True, t.shade, 0, False).circuit(mix(t.light, RAMPS['arc'][3], 0.35), 2).save('Ink' + name))
        t = Tile(50 + k, *tones('basalt', 0.12, 0.18, 1, (50, 44, 53), 0.6 * (1 - k))).patches(0.26)
        made.append(t.slabs(2, 2, True).cracks(4, 18).save('Basalt' + name))
        t = Tile(60 + k, *tones('ice', 0.28, 0.24, 1, (136, 180, 214), 0.5 * k)).patches(0.26)
        made.append(t.cracks(5, 24, True).strokes(16, 12, 35, t.light).save('Ice' + name))
        t = Tile(70 + k, *tones('turf', 0.18, 0.30, 1, (52, 88, 54), 0.4 + 0.4 * k)).patches(0.28)
        made.append(t.tufts(18, t.shade, t.light).save('Turf' + name))
        t = Tile(80 + k, *tones('loam', 0.18, 0.30, 1, (56, 44, 38), 0.25 + 0.4 * k)).patches(0.28)
        made.append(t.lines(32, False, t.shade, 3.0).stones(4, 3).strokes(12, 6, 60, mix(t.shade, RAMPS['rot'][2], 0.5)).save('Loam' + name))
        t = Tile(90 + k, *tones('glass', 0.14, 0.14, 1, (112, 138, 172), 0.6 * k)).patches(0.16)
        made.append(t.slabs(1, 1, False, True).strokes(8, 22, 45, t.light).save('Glass' + name))
        t = Tile(100 + k, *tones('paper', 0.18, 0.13, 1, (198, 186, 158), 0.6 * k)).patches(0.14)
        made.append(t.slabs(2, 2, False, True).lines(64, False, t.ink).strokes(5, 20, 0, t.shade).save('Paper' + name))
        t = Tile(110 + k, *tones('sand', 0.22, 0.22, 1, (204, 172, 110), 0.6 * k)).patches(0.24)
        made.append(t.lines(16, False, t.shade, 3.5).stones(2, 3).save('Sand' + name))
    return made


if __name__ == '__main__':
    made = all_tiles()
    print(len(made), 'tiles,', ', '.join(n for n, _ in made))
    if '--sheet' in sys.argv:
        from PIL import Image, ImageDraw
        cols = 7
        page = Image.new('RGB', (cols * 266, ((len(made) + cols - 1) // cols) * 280), (92, 107, 117))
        pen = ImageDraw.Draw(page)
        for i, (name, rgb) in enumerate(made):
            x, y = (i % cols) * 266 + 5, (i // cols) * 280 + 5
            page.paste(Image.fromarray(np.tile(rgb, (2, 2, 1))), (x, y))
            pen.text((x, y + 258), name, fill=(255, 255, 255))
        page.save(sys.argv[sys.argv.index('--sheet') + 1])
