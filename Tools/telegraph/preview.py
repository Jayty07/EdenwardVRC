"""Pictures of the telegraph art, drawn with the Python copy of the shader in tele.py.

    python3 preview.py sheets outdir        # sources.png, sizes.png, life.png, hills.png, slope45.png
    python3 preview.py video out.mp4        # telegraphs filling, landing and clearing on uneven ground

Needs numpy and Pillow, and ffmpeg for the clip.
"""
import os
import subprocess
import sys
import numpy as np
from PIL import Image, ImageDraw
import tele

GROUND = np.array([0.33, 0.40, 0.30], np.float32)
GROUND2 = np.array([0.30, 0.37, 0.28], np.float32)
TS = tele.tiles()


def topdown(src, shape, a, b, z, fill=0.6, flash=0.0, strength=1.0, margin=0.4):
    """One telegraph seen from straight above, z pixels to a texel, pointing up the picture."""
    w, l, off = tele.box(shape, a, b)
    w, l = w + 2 * margin, l + 2 * margin
    ppm = z * tele.TEXELS
    W, H = int(round(w * ppm)), int(round(l * ppm))
    xs = (np.arange(W) + 0.5) / ppm - w / 2
    ys = off + l / 2 - (np.arange(H) + 0.5) / ppm
    p = np.stack(np.meshgrid(xs, ys), -1)
    c = tele.shade(src, TS[src], shape, a, b, p, fill, flash, strength)
    img = np.broadcast_to(GROUND, (H, W, 3)).copy()
    m = c[..., 3:4]
    img = img * (1 - m) + c[..., :3] * m
    return Image.fromarray((img * 255 + 0.5).astype(np.uint8))


def grid(cells, labels_top, labels_left, cell_w, cell_h, title=None, note=None):
    padl, padt = 86, 30 + (22 if title else 0)
    W = padl + cell_w * len(labels_top)
    H = padt + cell_h * len(labels_left) + (26 if note else 0)
    sheet = Image.new('RGB', (W, H), tuple(int(v * 255) for v in GROUND))
    dr = ImageDraw.Draw(sheet)
    if title:
        dr.text((12, 8), title, fill=(245, 245, 245))
    for j, t in enumerate(labels_top):
        dr.text((padl + j * cell_w + 10, padt - 18), t, fill=(235, 235, 235))
    for i, t in enumerate(labels_left):
        dr.text((10, padt + i * cell_h + cell_h // 2 - 6), t, fill=(235, 235, 235))
        for j in range(len(labels_top)):
            im = cells[i][j]
            if im is None:
                continue
            x = padl + j * cell_w + (cell_w - im.width) // 2
            y = padt + i * cell_h + (cell_h - im.height) // 2
            sheet.paste(im, (x, y))
    if note:
        dr.text((12, H - 20), note, fill=(235, 235, 235))
    return sheet


def sheets(outdir):
    os.makedirs(outdir, exist_ok=True)
    z = 3
    shapes = [(0, 2.0, 0), (1, 5.0, 60), (2, 6.0, 1.2), (3, 1.5, 3.0)]
    names = ['circle, 2 m radius', 'cone, 60 degrees by 5 m', 'rectangle, 1.2 m by 6 m', 'ring, 1.5 m to 3 m']
    cells = [[topdown(s, sh, a, b, z) for (sh, a, b) in shapes] for s in tele.SOURCES]
    grid(cells, names, ['enemy', 'your own', 'ally', 'heal'], 330, 340,
         'The four sources on the four shapes, each 60% filled. One square is one texel: 16 to the metre.').save(
        os.path.join(outdir, 'sources.png'))

    z = 2
    sizes = [[topdown('enemy', 0, r, 0, z) for r in (1.0, 2.5, 5.0)],
             [topdown('enemy', 1, r, 60, z) for r in (3.0, 6.0, 10.0)],
             [topdown('own', 2, l, w, z) for (l, w) in ((4.0, 0.6), (8.0, 1.2), (10.0, 3.0))]]
    grid(sizes, ['small', 'medium', 'large'], ['circle', 'cone', 'line'], 470, 400,
         'Sizes. The texels, the stripes and the edge band stay the same size; a bigger attack shows more of the pattern.').save(
        os.path.join(outdir, 'sizes.png'))

    z = 3
    steps = [('empty', 0.0, 0, 1), ('a third', 0.33, 0, 1), ('two thirds', 0.66, 0, 1), ('full', 1.0, 0, 1),
             ('lands: flash', 1.0, 1.0, 1), ('clearing', 1.0, 0.35, 0.6), ('almost gone', 1.0, 0.0, 0.25)]
    life = [[topdown(s, 0, 1.6, 0, z, f, fl, st) for (_, f, fl, st) in steps] for s in ('enemy', 'heal')]
    grid(life, [s[0] for s in steps], ['enemy', 'heal'], 200, 210,
         'The life of a telegraph: it fills from its origin, flashes when it lands, and clears through an ordered dither.').save(
        os.path.join(outdir, 'life.png'))

    View(HILLS, 1280, 720).frame(2.0).save(os.path.join(outdir, 'hills.png'))
    View(RAMP, 1280, 720).frame(2.2).save(os.path.join(outdir, 'slope45.png'))
    print('wrote sources.png, sizes.png, life.png, hills.png, slope45.png to', outdir)


# ---------------------------------------------------------------------------------------------
# scenes in perspective, on the uneven test ground: what a player standing in a fight would see.
# A telegraph is projected straight down, as the Unity projector does, and is not drawn on ground
# steeper than STEEP.
# ---------------------------------------------------------------------------------------------
STEEP = 0.35         # the smallest upward part of the ground's normal that still shows a telegraph: about 70 degrees
FLASH = 0.16
CLEAR = 0.3
LOOP = 7.0

# source, shape, a, b, origin (x, z), yaw degrees, start, cast seconds, seconds it stays after landing
HILLS = dict(
    eye=(18.0, -1.5), look=0.0, pitch=24.0, fov=66.0,
    events=[
        ('own',   2, 30.0, 1.2, (18.4, -0.4), -3.0, 0.7, 1.5, 0.0),     # a held Line Shot
        ('enemy', 1, 8.0, 60.0, (15.5, 9.5), 165.0, 0.4, 2.6, 0.0),     # a cone sweeping toward the player
        ('enemy', 0, 1.2, 0.0, (20.3, 2.4), 0.0, 1.0, 1.9, 0.0),        # a small circle
        ('enemy', 0, 5.0, 0.0, (24.5, 9.5), 0.0, 1.2, 2.8, 0.0),        # a large one
        ('heal',  0, 5.0, 0.0, (12.0, 3.0), 0.0, 0.8, 0.5, 4.2),        # Field Dressing
        ('ally',  3, 4.0, 7.0, (18.0, 19.0), 0.0, 1.2, 0.6, 3.4),       # an ally's Perimeter
        ('enemy', 2, 14.0, 2.0, (10.0, 12.0), 100.0, 3.9, 1.7, 0.0),    # a late line across the field
        ('own',   1, 8.0, 60.0, (18.0, -0.4), 6.0, 4.6, 0.4, 0.0),      # Scatter Shot
    ])
# flat ground running into a slope of exactly 45 degrees that starts at z = 30
RAMP = dict(
    eye=(-12.0, 19.5), look=14.0, pitch=10.0, fov=66.0,
    events=[
        ('enemy', 0, 4.0, 0.0, (-13.0, 30.5), 0.0, 0.3, 2.6, 0.0),      # half on the flat, half on the slope
        ('own',   2, 30.0, 1.2, (-11.6, 20.6), 2.0, 0.6, 1.5, 0.0),     # a Line Shot fired up the slope
        ('heal',  0, 3.5, 0.0, (-5.5, 32.5), 0.0, 0.8, 0.5, 4.2),       # a heal lying wholly on the slope
        ('enemy', 1, 8.0, 60.0, (-18.5, 35.5), 170.0, 1.0, 2.4, 0.0),   # a cone aimed down the slope
        ('ally',  3, 2.0, 3.5, (-8.0, 26.0), 0.0, 1.2, 0.6, 3.4),
        ('enemy', 2, 12.0, 2.0, (-22.0, 28.0), 80.0, 3.6, 1.8, 0.0),    # a line along the foot of the slope
    ])


def state(ev, t):
    """fill, flash, strength at time t, or None when the telegraph is not there."""
    start, cast, stay = ev[6], ev[7], ev[8]
    u = t - start
    if u < 0:
        return None
    if u < cast:
        return u / cast, 0.0, 1.0
    u -= cast
    flash = max(0.0, 1.0 - u / FLASH)
    if u < stay:
        return 1.0, flash, 1.0
    u -= stay
    if u < CLEAR:
        return 1.0, flash, 1.0 - u / CLEAR
    return None


class View:
    """Where each pixel's ray meets the test ground. Worked out once; every frame then only draws telegraphs."""

    def __init__(self, scene, W, H):
        self.scene, self.W, self.H = scene, W, H
        ex, ez = scene['eye']
        eye = np.array([ex, float(tele.ground(ex, ez)) + 1.65, ez])
        yaw, pitch = np.radians(scene['look']), np.radians(scene['pitch'])
        fwd = np.array([np.sin(yaw) * np.cos(pitch), -np.sin(pitch), np.cos(yaw) * np.cos(pitch)])
        right = np.array([np.cos(yaw), 0.0, -np.sin(yaw)])
        up = np.cross(fwd, right)
        th = np.tan(np.radians(scene['fov']) / 2)
        xs = ((np.arange(W) + 0.5) / W * 2 - 1) * th * (W / H)
        ys = (1 - (np.arange(H) + 0.5) / H * 2) * th
        X, Y = np.meshgrid(xs, ys)
        d = fwd[None, None, :] + X[..., None] * right + Y[..., None] * up
        d /= np.linalg.norm(d, axis=-1, keepdims=True)
        d = d.reshape(-1, 3)
        n = d.shape[0]
        # march each ray until it is under the ground, then close in on the crossing
        lo = np.zeros(n)
        hi = np.full(n, np.nan)
        s = np.full(n, 0.3)
        live = np.ones(n, bool)
        while live.any() and s[live].min() < 160.0:
            idx = np.nonzero(live)[0]
            pos = eye[None, :] + d[idx] * s[idx, None]
            under = pos[:, 1] < tele.ground(pos[:, 0], pos[:, 2])
            got = idx[under]
            hi[got] = s[got]
            live[got] = False
            rest = idx[~under]
            lo[rest] = s[rest]
            s[rest] += 0.04 + s[rest] * 0.012
            live[rest] &= s[rest] < 160.0
        hit = ~np.isnan(hi)
        a, b = lo[hit], hi[hit]
        dh = d[hit]
        for _ in range(12):
            m = (a + b) / 2
            pos = eye[None, :] + dh * m[:, None]
            under = pos[:, 1] < tele.ground(pos[:, 0], pos[:, 2])
            b = np.where(under, m, b)
            a = np.where(under, a, m)
        pos = eye[None, :] + dh * b[:, None]
        self.hit = hit
        self.gx, self.gz = pos[:, 0], pos[:, 2]
        nrm = tele.ground_normal(self.gx, self.gz)
        self.up = nrm[:, 1]
        # the ground: flat-shaded facets in two close greens, the way painted vertex colour reads
        sun = np.array([0.35, 0.86, -0.36])
        sun /= np.linalg.norm(sun)
        lit = 0.62 + 0.38 * np.clip(nrm @ sun, 0, 1)
        ix, iz = np.floor(self.gx / tele.GRID), np.floor(self.gz / tele.GRID)
        low = (self.gx / tele.GRID - ix) >= (self.gz / tele.GRID - iz)
        tint = np.where((ix + iz + low) % 2 == 0, 1.0, 0.94)
        base = np.where(((np.floor(self.gx / 4.0) + np.floor(self.gz / 4.0)) % 2 == 0)[:, None], GROUND, GROUND2)
        self.base = (base * (lit * tint)[:, None] * 1.25).astype(np.float32)
        dist = np.hypot(self.gx - eye[0], self.gz - eye[2])
        self.haze = np.clip((dist - 35.0) / 80.0, 0, 1)[:, None] * 0.7
        self.sky = np.array([0.62, 0.74, 0.86], np.float32)

    def frame(self, t):
        img = self.base.copy()
        order = {'ally': 0, 'heal': 1, 'own': 2, 'enemy': 3}
        for ev in sorted(self.scene['events'], key=lambda e: order[e[0]]):
            st = state(ev, t)
            if st is None:
                continue
            src, shape, a, b, (ox, oz), yaw = ev[0], ev[1], ev[2], ev[3], ev[4], np.radians(ev[5])
            rx, rz = self.gx - ox, self.gz - oz
            px = rx * np.cos(yaw) - rz * np.sin(yaw)
            py = rx * np.sin(yaw) + rz * np.cos(yaw)
            w, l, off = tele.box(shape, a, b)
            near = (np.abs(px) < w / 2) & (np.abs(py - off) < l / 2) & (self.up >= STEEP)
            if not near.any():
                continue
            c = tele.shade(src, TS[src], shape, a, b, np.stack([px[near], py[near]], -1), st[0], st[1], st[2])
            m = c[:, 3:4]
            img[near] = img[near] * (1 - m) + c[:, :3] * m
        img = img * (1 - self.haze) + self.sky * self.haze
        out = np.broadcast_to(self.sky, (self.W * self.H, 3)).copy()
        out[self.hit] = img
        return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8).reshape(self.H, self.W, 3))


def video(out, W=960, H=540, fps=30):
    """One clip: the rolling ground, then the 45 degree slope."""
    tmp = out[:-4] + '.part.mp4'
    n = int(LOOP * fps)
    ff = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '%dx%d' % (W, H),
                           '-r', str(fps), '-i', '-', '-c:v', 'libx264', '-crf', '18', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', tmp],
                          stdin=subprocess.PIPE)
    for scene in (HILLS, RAMP):
        view = View(scene, W, H)
        for i in range(n):
            ff.stdin.write(view.frame(i / fps).tobytes())
    ff.stdin.close()
    if ff.wait() != 0:
        raise SystemExit('ffmpeg failed')
    os.replace(tmp, out)
    print('wrote', out, 2 * n, 'frames')


if __name__ == '__main__':
    if len(sys.argv) >= 3 and sys.argv[1] == 'sheets':
        sheets(sys.argv[2])
    elif len(sys.argv) >= 3 and sys.argv[1] == 'video':
        video(sys.argv[2])
    else:
        print(__doc__)
