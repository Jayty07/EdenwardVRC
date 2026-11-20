"""Edenward cinematic blockout: the preview renderer.

Draws the same sets, camera moves and captions that the Unity player shows,
with a small flat-shaded software renderer. It exists so framing and timing can
be checked, and a preview video made, without opening Unity.

  python3 render.py sheet out.png            one frame per shot, as a contact sheet
  python3 render.py frame 123.4 out.png      one frame at a time in seconds
  python3 render.py seq A,B outdir           one mp4 per sequence letter
  python3 render.py concat outdir out.mp4    join the sequence files
  python3 render.py concat outdir out.mp4 0  join only the sequences of cut 0
  python3 render.py bench                    time a few frames

Needs numpy, Pillow and, for video, ffmpeg.
"""
import glob
import math
import os
import subprocess
import sys
import time

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from cinelib import Scene
import cine01

W, H, FPS, SS = 1280, 720, 30, 2
NEAR = 0.3
LIGHT = np.array([0.42, 0.82, -0.38])          # direction toward the light
LIGHT = LIGHT / np.linalg.norm(LIGHT)
AMBIENT, DIFFUSE = 0.46, 0.54


# ---- shapes, in the sizes of Unity's built-in primitives ----------------------
def _ring(y, r, n):
    return [(r * math.cos(2 * math.pi * i / n), y, r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def _bands(rings, n):
    quads = []
    for a, b in zip(rings[:-1], rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            quads.append((a[i], a[j], b[j], b[i]))
    return quads


def _cap_fan(ring):
    n = len(ring)
    return [(ring[0], ring[2 * k + 1], ring[2 * k + 2], ring[(2 * k + 3) % n]) for k in range((n - 2) // 2)]


def mesh_cube():
    c = 0.5
    p = [(-c, -c, -c), (c, -c, -c), (c, c, -c), (-c, c, -c), (-c, -c, c), (c, -c, c), (c, c, c), (-c, c, c)]
    f = [(0, 1, 2, 3), (5, 4, 7, 6), (4, 0, 3, 7), (1, 5, 6, 2), (3, 2, 6, 7), (4, 5, 1, 0)]
    return np.array([[p[i] for i in q] for q in f], dtype=np.float64)


def mesh_sphere(n=10, m=6):
    rings = [_ring(0.5 * math.cos(math.pi * j / m), 0.5 * math.sin(math.pi * j / m), n) for j in range(m + 1)]
    return np.array(_bands(rings, n), dtype=np.float64)


def mesh_cyl(n=12):
    top, bot = _ring(1.0, 0.5, n), _ring(-1.0, 0.5, n)
    return np.array(_bands([top, bot], n) + _cap_fan(top) + _cap_fan(bot), dtype=np.float64)


def mesh_capsule(n=8):
    k = 0.5 * math.cos(math.pi / 4)
    rings = [_ring(1.0, 0.0, n), _ring(0.5 + k, k, n), _ring(0.5, 0.5, n),
             _ring(-0.5, 0.5, n), _ring(-0.5 - k, k, n), _ring(-1.0, 0.0, n)]
    return np.array(_bands(rings, n), dtype=np.float64)


MESH = {'cube': mesh_cube(), 'sphere': mesh_sphere(), 'cyl': mesh_cyl(), 'capsule': mesh_capsule()}
MESH_HI = {1: mesh_sphere(28, 14), 2: mesh_sphere(28, 2)}     # 2: for spheres squashed flat into discs


def rot3(r):
    """Rotation matrix for Unity Euler angles in degrees: Y * X * Z."""
    x, y, z = math.radians(r[0]), math.radians(r[1]), math.radians(r[2])
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return ry @ rx @ rz


def trs(p, r, s):
    m = np.eye(4)
    m[:3, :3] = rot3(r) * np.array(s)[None, :]
    m[:3, 3] = p
    return m


def world_faces(mesh, m):
    """Mesh quads in world space, with outward unit normals."""
    v = mesh @ m[:3, :3].T + m[:3, 3]
    n = np.cross(v[:, 2] - v[:, 0], v[:, 3] - v[:, 1])
    ln = np.linalg.norm(n, axis=1)
    ln[ln < 1e-12] = 1.0
    n = n / ln[:, None]
    flip = np.einsum('ij,ij->i', n, v.mean(axis=1) - m[:3, 3]) < 0
    n[flip] *= -1.0
    return v, n


def shade(n, rgb, unlit):
    if unlit:
        return np.tile(np.array(rgb, dtype=np.float64), (len(n), 1))
    k = AMBIENT + DIFFUSE * np.clip(n @ LIGHT, 0.0, 1.0)
    return np.clip(np.array(rgb, dtype=np.float64)[None, :] * k[:, None], 0, 255)


class SetCache:
    """Everything in one set: the still parts worked out once, the rest per frame."""

    def __init__(self, scene, set_ix):
        self.scene = scene
        self.nodes = [n for n in scene.nodes if n.set == set_ix]
        self.moving = set()
        for n in self.nodes:
            if n.keys or n.parent in self.moving:
                self.moving.add(n.ix)
        self.world = {}
        self.labels = []     # words that never move: (node, world matrix)
        sv, sc, sl, sn = [], [], [], []
        for n in self.nodes:
            if n.ix in self.moving:
                continue
            m = trs(n.pos, n.rot, n.scl)
            if n.parent >= 0:
                m = self.world[n.parent] @ m
            self.world[n.ix] = m
            if n.prim == 'text':
                self.labels.append((n, m))
            elif n.prim:
                v, nn = world_faces(self._mesh(n), m)
                name, rgb, unlit = scene.mats[n.mat]
                sv.append(v)
                sn.append(nn)
                sc.append(shade(nn, rgb, unlit))
                sl.append(np.full(len(v), n.layer))
        self.sv = np.concatenate(sv) if sv else np.zeros((0, 4, 3))
        self.sn = np.concatenate(sn) if sn else np.zeros((0, 3))
        self.sc = np.concatenate(sc) if sc else np.zeros((0, 3))
        self.sl = np.concatenate(sl) if sl else np.zeros((0,))
        self.movers = [n for n in self.nodes if n.ix in self.moving]

    @staticmethod
    def _mesh(n):
        if n.prim == 'sphere' and n.detail:
            return MESH_HI[n.detail]
        return MESH[n.prim]

    def faces(self, t):
        vs, cs, ls, ns = [self.sv], [self.sc], [self.sl], [self.sn]
        labels = list(self.labels)
        world = {}
        for n in self.movers:
            p, r, s = n.local_at(t)
            parent = None
            if n.parent >= 0:
                parent = world.get(n.parent) if n.parent in self.moving else self.world[n.parent]
                if parent is None:
                    world[n.ix] = None
                    continue
            if abs(s[0]) + abs(s[1]) + abs(s[2]) < 1e-9:
                world[n.ix] = None
                continue
            m = trs(p, r, s)
            if parent is not None:
                m = parent @ m
            world[n.ix] = m
            if n.prim == 'text':
                labels.append((n, m))
            elif n.prim:
                v, nn = world_faces(self._mesh(n), m)
                name, rgb, unlit = self.scene.mats[n.mat]
                vs.append(v)
                ns.append(nn)
                cs.append(shade(nn, rgb, unlit))
                ls.append(np.full(len(v), n.layer))
        return np.concatenate(vs), np.concatenate(cs), np.concatenate(ls), np.concatenate(ns), labels


def clip_near(q):
    """Clip one view-space polygon against the near plane."""
    out = []
    for i in range(len(q)):
        a, b = q[i], q[(i + 1) % len(q)]
        ina, inb = a[2] >= NEAR, b[2] >= NEAR
        if ina:
            out.append(a)
        if ina != inb:
            u = (NEAR - a[2]) / (b[2] - a[2])
            out.append(a + (b - a) * u)
    return out


class Renderer:
    def __init__(self, scene, w=W, h=H, ss=SS):
        self.s, self.w, self.h, self.ss = scene, w, h, ss
        self.sets = {}
        self.fonts = {}

    def font(self, weight, size):
        key = (weight, size)
        if key not in self.fonts:
            path = None
            for pat in ('/usr/share/fonts/opentype/inter/Inter-%s.otf' % weight,
                        '/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf' % ('-Bold' if weight != 'Regular' else '')):
                hit = glob.glob(pat)
                if hit:
                    path = hit[0]
                    break
            self.fonts[key] = ImageFont.truetype(path, size) if path else ImageFont.load_default()
        return self.fonts[key]

    def picture(self, t):
        s = self.s
        _, sh = s.shot_at(t)
        if sh.set not in self.sets:
            self.sets[sh.set] = SetCache(s, sh.set)
        v, c, layer, n, labels = self.sets[sh.set].faces(t)
        pos, look, fov = s.camera_at(t)
        pos, look = np.array(pos), np.array(look)
        f = look - pos
        f = f / np.linalg.norm(f)
        r = np.cross(np.array([0.0, 1.0, 0.0]), f)
        r = r / np.linalg.norm(r)
        u = np.cross(f, r)
        roll = math.radians(s.roll_at(t))
        if abs(roll) > 1e-6:                        # a Dutch angle: turn right and up about the view
            r, u = r * math.cos(roll) + u * math.sin(roll), u * math.cos(roll) - r * math.sin(roll)
        basis = np.stack([r, u, f], axis=1)
        sw, shh = self.w * self.ss, self.h * self.ss
        img = Image.new('RGB', (sw, shh), sh.bg)
        fy = 1.0 / math.tan(math.radians(fov) * 0.5)
        fx = fy * self.h / self.w
        if len(v) == 0:
            self.words(img, labels, pos, basis, fx, fy)
            return img
        centre = v.mean(axis=1)
        vv = (v - pos) @ basis                       # view space
        zc = vv[:, :, 2]
        zmin, zmax = zc.min(axis=1), zc.max(axis=1)
        # drop faces that point away from the camera or sit behind it
        keep = (zmax > NEAR) & (np.einsum('ij,ij->i', n, centre - pos) < 0.0)
        draw = ImageDraw.Draw(img)
        if s.sets[sh.set] in s.flat_sets:
            depth = centre[:, 2]             # flat art on a wall: nearer the wall is drawn first, as a depth buffer would have it
        else:
            depth = vv[:, :, 2].mean(axis=1)
        order = np.argsort(layer * 1e7 - depth, kind='stable')
        cint = np.rint(c).astype(np.int32)
        # project everything at once, then walk only the faces that reach the screen
        zsafe = np.where(zc > 1e-6, zc, 1e-6)
        sx = (vv[:, :, 0] / zsafe * fx * 0.5 + 0.5) * sw
        sy = (0.5 - vv[:, :, 1] / zsafe * fy * 0.5) * shh
        cut = zmin < NEAR
        seen = (sx.max(axis=1) >= 0) & (sx.min(axis=1) <= sw) & (sy.max(axis=1) >= 0) & (sy.min(axis=1) <= shh)
        order = order[(keep & (cut | seen))[order]]
        for i in order:
            if cut[i]:
                pts = clip_near(list(vv[i]))
                if len(pts) < 3:
                    continue
                q = np.array(pts)
                x = (q[:, 0] / q[:, 2] * fx * 0.5 + 0.5) * sw
                y = (0.5 - q[:, 1] / q[:, 2] * fy * 0.5) * shh
                if x.max() < 0 or x.min() > sw or y.max() < 0 or y.min() > shh:
                    continue
            else:
                x, y = sx[i], sy[i]
            xy = np.empty(len(x) * 2)
            xy[0::2], xy[1::2] = x, y
            col = cint[i]
            draw.polygon(xy.tolist(), fill=(int(col[0]), int(col[1]), int(col[2])))
        self.words(img, labels, pos, basis, fx, fy)
        return img

    def words(self, img, labels, pos, basis, fx, fy):
        """Signs and stamps. Unity's 3D text draws over everything, so these go on last."""
        sw, shh = img.size
        for n, m in labels:
            p = (m[:3, 3] - pos) @ basis
            if p[2] <= NEAR:
                continue
            scale = float(np.linalg.norm(m[:3, 0]))
            px = int(round(n.height * scale / p[2] * fy * 0.5 * shh / 2.0)) * 2
            if px < 6:
                continue
            x = (p[0] / p[2] * fx * 0.5 + 0.5) * sw
            y = (0.5 - p[1] / p[2] * fy * 0.5) * shh
            font = self.font('SemiBold', min(px, 600))
            ax = m[:3, 0] @ basis                       # the text's reading direction, as it lies on the screen
            roll = math.degrees(math.atan2(ax[1], ax[0]))
            if abs(roll) < 1.0:
                ImageDraw.Draw(img).text((x, y), n.text, font=font, fill=n.rgb, anchor='mm')
                continue
            box = font.getbbox(n.text)
            tw, th = box[2] - box[0] + 8, box[3] - box[1] + 8
            tile = Image.new('RGBA', (tw, th), (0, 0, 0, 0))
            ImageDraw.Draw(tile).text((tw / 2, th / 2), n.text, font=font, fill=n.rgb + (255,), anchor='mm')
            tile = tile.rotate(roll, expand=True, resample=Image.BICUBIC)
            img.paste(tile, (int(x - tile.size[0] / 2), int(y - tile.size[1] / 2)), tile)

    def frame(self, t, slate=True):
        s = self.s
        img = self.picture(t)
        if self.ss > 1:
            img = img.reduce(self.ss)
        rgb, a = s.fade_at(t)
        if a > 0.001:
            img = Image.blend(img, Image.new('RGB', img.size, tuple(int(x) for x in rgb)), min(1.0, a))
        d = ImageDraw.Draw(img)
        k = self.h / 720.0
        card = Scene.cue_at(s.cards, t)
        if card:
            d.text((self.w / 2, self.h * 0.44), card[2], font=self.font('SemiBold', int(64 * k)), fill=(245, 245, 245),
                   anchor='mm', stroke_width=int(2 * k), stroke_fill=(0, 0, 0))
            if card[3]:
                d.text((self.w / 2, self.h * 0.56), card[3], font=self.font('Regular', int(30 * k)), fill=(225, 225, 225),
                       anchor='mm', stroke_width=int(2 * k), stroke_fill=(0, 0, 0))
        line = Scene.cue_at(s.lines, t)
        if line:
            name = line[2]
            d.text((self.w / 2, self.h * 0.805), name, font=self.font('SemiBold', int(22 * k)),
                   fill=cine01.speaker_colour(name), anchor='mm', stroke_width=int(2 * k), stroke_fill=(0, 0, 0))
            rows = wrap(d, line[3], self.font('Regular', int(32 * k)), self.w * 0.82)
            for i, row in enumerate(rows):
                d.text((self.w / 2, self.h * 0.862 + i * 40 * k), row, font=self.font('Regular', int(32 * k)),
                       fill=(255, 255, 255), anchor='mm', stroke_width=int(3 * k), stroke_fill=(0, 0, 0))
        note = Scene.cue_at(s.notes, t)
        if note:
            d.text((28 * k, 26 * k), note[2], font=self.font('Regular', int(22 * k)), fill=(235, 225, 190),
                   anchor='la', stroke_width=int(2 * k), stroke_fill=(0, 0, 0))
        if slate:
            i, sh = s.shot_at(t)
            head = sh.sid                 # no time here: the same frames serve every cut
            d.text((self.w - 28 * k, 26 * k), head, font=self.font('SemiBold', int(20 * k)), fill=(255, 255, 255),
                   anchor='ra', stroke_width=int(2 * k), stroke_fill=(0, 0, 0))
            d.text((self.w - 28 * k, 54 * k), sh.slate, font=self.font('Regular', int(18 * k)), fill=(215, 215, 215),
                   anchor='ra', stroke_width=int(2 * k), stroke_fill=(0, 0, 0))
        return img


def wrap(d, text, font, width):
    rows, cur = [], ''
    for word in text.split():
        trial = (cur + ' ' + word).strip()
        if d.textlength(trial, font=font) <= width or not cur:
            cur = trial
        else:
            rows.append(cur)
            cur = word
    if cur:
        rows.append(cur)
    return rows


def clock(t):
    t = max(0.0, t)
    return '%d:%02d' % (int(t) // 60, int(t) % 60)


def sequences(scene):
    """Shots grouped by the first letter of their id: {letter: (t0, t1)}."""
    out = {}
    for sh in scene.shots:
        k = sh.sid[0]
        a, b = out.get(k, (sh.t0, sh.t0))
        out[k] = (min(a, sh.t0), max(b, sh.t0 + sh.dur))
    return out


def cmd_sheet(scene, path, cols=5, rows=5, only=None):
    """Two frames per shot, near its start and its end, on numbered pages."""
    tw, th = 512, 288
    r = Renderer(scene, tw, th, 2)
    tiles = []
    for sh in scene.shots:
        if only and not sh.sid.startswith(tuple(only)):
            continue
        for tag, frac in (('a', 0.12), ('b', 0.88)):
            im = r.frame(sh.t0 + sh.dur * frac, slate=False)
            d = ImageDraw.Draw(im)
            d.text((8, 6), sh.sid + tag, font=r.font('SemiBold', 26), fill=(255, 255, 0), stroke_width=2, stroke_fill=(0, 0, 0))
            tiles.append(im)
    per = cols * rows
    pages = (len(tiles) + per - 1) // per
    for pg in range(pages):
        sheet = Image.new('RGB', (cols * tw, rows * th), (20, 20, 20))
        for i, im in enumerate(tiles[pg * per:(pg + 1) * per]):
            sheet.paste(im, ((i % cols) * tw, (i // cols) * th))
        out = path.replace('.png', '_%d.png' % (pg + 1))
        sheet.save(out)
    print('sheet: %d tiles on %d pages -> %s' % (len(tiles), pages, path))


def cmd_seq(scene, letters, outdir):
    os.makedirs(outdir, exist_ok=True)
    seqs = sequences(scene)
    r = Renderer(scene)
    for k in letters:
        t0, t1 = seqs[k]
        f0, f1 = int(math.ceil(t0 * FPS - 1e-6)), int(math.ceil(t1 * FPS - 1e-6))     # frames with t0 <= time < t1
        tmp, final = os.path.join(outdir, 'tmp_%s.mp4' % k), os.path.join(outdir, 'seq_%s.mp4' % k)
        p = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24',
                              '-s', '%dx%d' % (W, H), '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-crf', '20',
                              '-preset', 'veryfast', '-pix_fmt', 'yuv420p', tmp], stdin=subprocess.PIPE)
        start = time.time()
        for f in range(f0, f1):
            p.stdin.write(r.frame(f / FPS).tobytes())
        p.stdin.close()
        if p.wait() != 0:
            raise SystemExit('ffmpeg failed on sequence %s' % k)
        os.replace(tmp, final)
        print('seq %s: %d frames in %.0f s' % (k, f1 - f0, time.time() - start), flush=True)


def cmd_concat(scene, outdir, out, cut=None):
    """Join sequence files. With a cut number, join only that cut's sequences."""
    seqs = sequences(scene)
    letters = sorted(seqs, key=lambda k: seqs[k][0])
    if cut is not None:
        name, keep = scene.cuts[cut]
        kept = [sh for sh in scene.shots if keep(sh)]
        whole = set(sh.sid[0] for sh in kept)
        for sh in scene.shots:
            if sh.sid[0] in whole and not keep(sh):
                raise SystemExit('cut %d (%s) drops single shots, so it cannot be joined from whole sequences' % (cut, name))
        letters = [k for k in letters if k in whole]
    lst = os.path.join(outdir, 'list.txt')
    with open(lst, 'w') as fh:
        for k in letters:
            fh.write("file 'seq_%s.mp4'\n" % k)
    tmp = out[:-4] + '.tmp.mp4'
    subprocess.check_call(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', lst, '-c', 'copy', tmp])
    os.replace(tmp, out)
    print('joined %s -> %s' % (' '.join(letters), out))


def main(argv):
    scene = cine01.build()
    cmd = argv[1] if len(argv) > 1 else 'bench'
    if cmd == 'sheet':
        cmd_sheet(scene, argv[2], only=argv[3].split(',') if len(argv) > 3 else None)
    elif cmd == 'frame':
        Renderer(scene).frame(float(argv[2])).save(argv[3])
    elif cmd == 'seq':
        cmd_seq(scene, argv[2].split(','), argv[3])
    elif cmd == 'concat':
        cmd_concat(scene, argv[2], argv[3], int(argv[4]) if len(argv) > 4 else None)
    else:
        r = Renderer(scene)
        for sh in scene.shots[::7]:
            start = time.time()
            r.frame(sh.t0 + sh.dur * 0.5)
            print('%-4s %.0f ms' % (sh.sid, (time.time() - start) * 1000))


if __name__ == '__main__':
    main(sys.argv)
