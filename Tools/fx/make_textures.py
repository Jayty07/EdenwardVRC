#!/usr/bin/env python3
"""Edenward - draws the particle textures (design document, sections 6 and 18; art style guide, section 9).

Run:  python3 Tools/fx/make_textures.py          writes Assets/Edenward/Art/Fx/EwFx_<key>.png
      python3 Tools/fx/make_textures.py --sheet  also writes /tmp/ewfx_sheet.png to look at

Every texture is small (32 to 128 px), drawn large and shrunk, with hard bands and no soft gradient, so
it keeps crisp texels beside the low-resolution world. The four channels are masks, not a picture:

    red    the core: where the sprite burns white while the particle is young
    green  the body: where the sprite takes the effect's colour
    blue   the ink: a dark line, drawn only by the dithered shader
    alpha  how solid the sprite is

The two particle shaders (Assets/Edenward/Shaders/EwParticle*.shader) turn those into colour, so one
texture serves every class and every ability. SHEETS says how many frames across and down each has;
Tools/data/fx_lines.py reads it.
"""
import os
import sys
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Edenward', 'Art', 'Fx')
SS = 4          # drawn at four times the size, then shrunk

# key: (pixels across, frames across, frames down)
SHEETS = {
    'disc': (64, 1, 1), 'ring': (128, 1, 1), 'ringb': (128, 1, 1), 'band': (128, 1, 1),
    'star': (128, 2, 2), 'spark': (32, 2, 2), 'streak': (64, 1, 1), 'beam': (64, 1, 1),
    'bolt': (128, 4, 1), 'thread': (128, 4, 1), 'slash': (128, 1, 1), 'slashring': (128, 1, 1),
    'claw': (128, 1, 1), 'smoke': (128, 2, 2), 'shard': (64, 2, 2), 'plus': (32, 1, 1),
    'mote': (32, 1, 1), 'hex': (128, 1, 1), 'rune': (128, 1, 1), 'lines': (128, 1, 1),
    'crack': (128, 1, 1), 'petal': (64, 2, 2), 'wisp': (64, 2, 2), 'reticle': (64, 1, 1),
    'chev': (32, 1, 1), 'flame': (64, 2, 2), 'cog': (32, 1, 1), 'pillar': (64, 1, 1),
    'wedge': (128, 1, 1), 'web': (128, 1, 1),
}


def grid(n):
    """x and y from -1 to 1 over a square of n pixels drawn SS times larger; y runs up."""
    m = n * SS
    a = (np.arange(m) + 0.5) / m * 2.0 - 1.0
    x, y = np.meshgrid(a, -a)
    return x, y


def blank(n):
    m = n * SS
    return {k: np.zeros((m, m)) for k in ('core', 'body', 'ink', 'alpha')}


def put(c, mask, alpha=1.0, core=0.0, body=1.0, ink=0.0):
    """Paints where mask is true, over what is there."""
    m = mask.astype(bool)
    c['alpha'][m] = alpha
    c['core'][m] = core
    c['body'][m] = body
    c['ink'][m] = ink


def outline(c, width):
    """An ink line just inside the edge of whatever is solid."""
    solid = c['alpha'] > 0.5
    inner = solid.copy()
    for _ in range(width):
        s = inner
        inner = s & np.roll(s, 1, 0) & np.roll(s, -1, 0) & np.roll(s, 1, 1) & np.roll(s, -1, 1)
    edge = solid & ~inner
    c['ink'][edge] = 1.0
    c['core'][edge] = 0.0


def shrink(c):
    out = []
    for k in ('core', 'body', 'ink', 'alpha'):
        a = c[k]
        m = a.shape[0] // SS
        out.append(a.reshape(m, SS, m, SS).mean(axis=(1, 3)))
    return np.clip(np.stack(out, axis=-1), 0.0, 1.0)


def sheet(n, across, down, draw):
    """A sheet of frames, each drawn by draw(frame number, cell size)."""
    cw, ch = n // across, n // down
    full = np.zeros((n, n, 4))
    for j in range(down):
        for i in range(across):
            cell = draw(j * across + i, cw, ch)
            full[j * ch:(j + 1) * ch, i * cw:(i + 1) * cw] = cell
    return full


def seg_dist(x, y, ax, ay, bx, by):
    """Distance from each pixel to the line from a to b."""
    dx, dy = bx - ax, by - ay
    t = np.clip(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy + 1e-9), 0.0, 1.0)
    return np.hypot(x - (ax + t * dx), y - (ay + t * dy))


def poly(x, y, points):
    """Inside a convex polygon given counter-clockwise."""
    inside = np.ones_like(x, dtype=bool)
    k = len(points)
    for i in range(k):
        ax, ay = points[i]
        bx, by = points[(i + 1) % k]
        inside &= ((bx - ax) * (y - ay) - (by - ay) * (x - ax)) >= 0
    return inside


# ---------------------------------------------------------------------------------------------

def t_disc(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    put(c, r < 0.95, alpha=0.28)
    put(c, r < 0.66, alpha=0.6, core=0.35)
    put(c, r < 0.36, alpha=1.0, core=1.0)
    return shrink(c)


def t_ring(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    put(c, (r > 0.72) & (r < 0.79), alpha=0.4)
    put(c, (r > 0.85) & (r < 0.97), alpha=1.0, core=0.0)
    put(c, (r > 0.89) & (r < 0.93), alpha=1.0, core=1.0)
    return shrink(c)


def t_ringb(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    put(c, (r > 0.6) & (r < 0.72), alpha=0.3)
    put(c, (r > 0.72) & (r < 0.84), alpha=0.55)
    put(c, (r > 0.84) & (r < 0.98), alpha=1.0)
    put(c, (r > 0.88) & (r < 0.94), alpha=1.0, core=1.0)
    return shrink(c)


def t_band(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    put(c, (r > 0.5) & (r < 0.99), alpha=0.32)
    put(c, (r > 0.5) & (r < 0.56), alpha=0.9, core=0.6)
    put(c, (r > 0.93) & (r < 0.99), alpha=0.9, core=0.6)
    put(c, (r > 0.72) & (r < 0.76), alpha=0.6)
    return shrink(c)


def t_star(n):
    spikes = [(8, 0.0, 0.42, 0.55), (11, 0.4, 0.5, 0.45), (7, 1.1, 0.36, 0.6), (13, 0.2, 0.55, 0.4)]

    def draw(f, cw, ch):
        x, y = grid(cw)
        r = np.hypot(x, y)
        th = np.arctan2(y, x)
        k, phase, low, amp = spikes[f]
        rng = np.random.RandomState(40 + f)
        jitter = rng.uniform(0.75, 1.0, k)
        saw = (th + np.pi + phase) / (2 * np.pi) * k
        which = np.floor(saw).astype(int) % k
        tri = 1.0 - np.abs((saw % 1.0) * 2.0 - 1.0)
        edge = low + amp * tri * jitter[which]
        c = blank(cw)
        put(c, r < edge * 0.97, alpha=1.0)
        put(c, r < edge * 0.55, alpha=1.0, core=1.0)
        outline(c, 3)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_spark(n):
    def draw(f, cw, ch):
        x, y = grid(cw)
        c = blank(cw)
        if f == 0:
            put(c, (np.abs(x) < 0.62) & (np.abs(y) < 0.62))
            put(c, (np.abs(x) < 0.3) & (np.abs(y) < 0.3), core=1.0)
        elif f == 1:
            d = np.abs(x) + np.abs(y)
            put(c, d < 0.9)
            put(c, d < 0.42, core=1.0)
        elif f == 2:
            put(c, ((np.abs(x) < 0.26) & (np.abs(y) < 0.88)) | ((np.abs(y) < 0.26) & (np.abs(x) < 0.88)))
            put(c, (np.abs(x) < 0.26) & (np.abs(y) < 0.26), core=1.0)
        else:
            put(c, (np.abs(x) < 0.3) & (np.abs(y) < 0.9))
            put(c, (np.abs(x) < 0.14) & (np.abs(y) < 0.5), core=1.0)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_streak(n):
    x, y = grid(n)
    v = (y + 1.0) * 0.5
    c = blank(n)
    width = 0.34 * np.minimum(1.0, v * 6.0) * np.minimum(1.0, (1.0 - v) * 1.6)
    put(c, np.abs(x) < width, alpha=0.6)
    put(c, np.abs(x) < width * 0.55, alpha=1.0, core=0.4)
    put(c, (np.abs(x) < width * 0.3) & (v > 0.3), alpha=1.0, core=1.0)
    # a hot head at the far end
    head = np.hypot(x * 1.2, (v - 0.9) * 3.2)
    put(c, head < 0.3, alpha=1.0, core=1.0)
    return shrink(c)


def t_beam(n):
    x, y = grid(n)
    v = (y + 1.0) * 0.5
    c = blank(n)
    ends = (v > 0.03) & (v < 0.985)
    put(c, (np.abs(x) < 0.9) & ends, alpha=0.3)
    put(c, (np.abs(x) > 0.74) & (np.abs(x) < 0.9) & ends, alpha=0.75)
    put(c, (np.abs(x) < 0.52) & ends, alpha=0.7, core=0.3)
    put(c, (np.abs(x) < 0.26) & ends, alpha=1.0, core=1.0)
    return shrink(c)


def t_bolt(n):
    def draw(f, cw, ch):
        m_w, m_h = cw * SS, ch * SS
        ax = (np.arange(m_w) + 0.5) / m_w * 2.0 - 1.0
        ay = (np.arange(m_h) + 0.5) / m_h
        x, v = np.meshgrid(ax, ay[::-1])
        rng = np.random.RandomState(70 + f)
        kinks = 7
        xs = np.concatenate([[0.0], rng.uniform(-0.6, 0.6, kinks - 1), [0.0]])
        vs = np.linspace(0.0, 1.0, kinks + 1)
        near = np.full_like(x, 9.0)
        for i in range(kinks):
            near = np.minimum(near, seg_dist(x, v * 4.0, xs[i], vs[i] * 4.0, xs[i + 1], vs[i + 1] * 4.0))
        # one side branch
        b = rng.randint(2, kinks - 1)
        side = 1.0 if xs[b] < 0 else -1.0
        twig = seg_dist(x, v * 4.0, xs[b], vs[b] * 4.0, xs[b] + side * 0.7, (vs[b] + 0.12) * 4.0)
        alpha = np.zeros_like(x)
        core = np.zeros_like(x)
        alpha[near < 0.34] = 0.55
        alpha[twig < 0.12] = 0.8
        alpha[near < 0.2] = 1.0
        core[near < 0.1] = 1.0
        body = (alpha > 0).astype(float)
        out = []
        for a in (core, body, np.zeros_like(x), alpha):
            out.append(a.reshape(ch, SS, cw, SS).mean(axis=(1, 3)))
        return np.stack(out, axis=-1)
    return sheet(n, 4, 1, draw)


def t_thread(n):
    def draw(f, cw, ch):
        m_w, m_h = cw * SS, ch * SS
        ax = (np.arange(m_w) + 0.5) / m_w * 2.0 - 1.0
        ay = (np.arange(m_h) + 0.5) / m_h
        x, v = np.meshgrid(ax, ay[::-1])
        alpha = np.zeros_like(x)
        core = np.zeros_like(x)
        taper = np.minimum(1.0, v * 8.0) * np.minimum(1.0, (1.0 - v) * 8.0)
        for s in range(3):
            wave = 0.42 * np.sin(v * np.pi * (2.0 + s) + f * 1.57 + s * 2.1) * (0.6 + 0.4 * np.sin(v * 3.0 + s))
            d = np.abs(x - wave)
            alpha[(d < 0.2) & (taper > 0.2)] = np.maximum(alpha[(d < 0.2) & (taper > 0.2)], 0.6)
            alpha[(d < 0.11) & (taper > 0.4)] = 1.0
            if s == 0:
                core[(d < 0.06) & (taper > 0.5)] = 1.0
        body = (alpha > 0).astype(float)
        out = []
        for a in (core, body, np.zeros_like(x), alpha):
            out.append(a.reshape(ch, SS, cw, SS).mean(axis=(1, 3)))
        return np.stack(out, axis=-1)
    return sheet(n, 4, 1, draw)


def t_slash(n):
    x, y = grid(n)
    c = blank(n)
    outer = np.hypot(x, y) < 0.96
    cut1 = np.hypot(x, y + 0.2) < 0.9
    cut2 = np.hypot(x, y + 0.33) < 0.86
    cut3 = np.hypot(x, y + 0.5) < 0.86
    front = y > -0.25
    put(c, outer & ~cut3 & front, alpha=0.35)
    put(c, outer & ~cut2 & front, alpha=0.7)
    put(c, outer & ~cut1 & front, alpha=1.0, core=1.0)
    lead = np.hypot(x, y) > 0.9
    c['ink'][outer & lead & front & ~cut1] = 1.0
    c['core'][outer & lead & front & ~cut1] = 0.0
    return shrink(c)


def t_slashring(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    th = np.arctan2(y, x)
    c = blank(n)
    for arm in range(3):
        a = (th - arm * 2.094) % (2 * np.pi)
        along = a / 2.3                       # 0 at the head, 1 at the tail
        live = along < 1.0
        thick = 0.2 * np.clip(1.0 - along, 0.0, 1.0) ** 0.8
        mid = 0.78 - 0.05 * along
        put(c, live & (np.abs(r - mid) < thick), alpha=0.6)
        put(c, live & (np.abs(r - mid) < thick * 0.6) & (along < 0.6), alpha=1.0, core=0.3)
        put(c, live & (np.abs(r - mid) < thick * 0.35) & (along < 0.3), alpha=1.0, core=1.0)
    return shrink(c)


def t_claw(n):
    x, y = grid(n)
    c = blank(n)
    # three long cuts across the square, each a lens that leans the same way
    rot = np.deg2rad(-35.0)
    u = x * np.cos(rot) - y * np.sin(rot)
    w = x * np.sin(rot) + y * np.cos(rot)
    for i, off in enumerate((-0.42, 0.0, 0.42)):
        reach = 0.9 - 0.12 * abs(i - 1)
        bow = 0.1 * (1.0 - (u / reach) ** 2)
        d = np.abs(w - off - bow)
        thick = 0.13 * np.clip(1.0 - (u / reach) ** 2, 0.0, 1.0) ** 0.7
        live = np.abs(u) < reach
        put(c, live & (d < thick), alpha=1.0)
        put(c, live & (d < thick * 0.45), alpha=1.0, core=1.0)
    outline(c, 2)
    return shrink(c)


def t_smoke(n):
    def draw(f, cw, ch):
        x, y = grid(cw)
        rng = np.random.RandomState(110 + f)
        c = blank(cw)
        solid = np.hypot(x, y) < 0.5
        lit = np.hypot(x + 0.12, y - 0.14) < 0.34
        for _ in range(6):
            ang = rng.uniform(0, 2 * np.pi)
            dist = rng.uniform(0.3, 0.52)
            rad = rng.uniform(0.24, 0.38)
            cx, cy = np.cos(ang) * dist, np.sin(ang) * dist
            solid |= np.hypot(x - cx, y - cy) < rad
            lit |= np.hypot(x - cx + 0.1, y - cy - 0.12) < rad * 0.62
        put(c, solid, alpha=1.0)
        put(c, solid & lit, alpha=1.0, core=0.55)
        outline(c, 3)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_shard(n):
    def draw(f, cw, ch):
        x, y = grid(cw)
        rng = np.random.RandomState(150 + f)
        k = 3 if f % 2 == 0 else 4
        angles = np.linspace(0, 2 * np.pi, k, endpoint=False) + rng.uniform(-0.35, 0.35, k) + rng.uniform(0, 6.28)
        pts = [(np.cos(a) * rng.uniform(0.7, 0.92), np.sin(a) * rng.uniform(0.7, 0.92)) for a in angles]
        c = blank(cw)
        inside = poly(x, y, pts)
        put(c, inside, alpha=1.0)
        put(c, inside & (x + y > 0.15), alpha=1.0, core=0.6)
        outline(c, 3)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_plus(n):
    x, y = grid(n)
    c = blank(n)
    cross = ((np.abs(x) < 0.34) & (np.abs(y) < 0.9)) | ((np.abs(y) < 0.34) & (np.abs(x) < 0.9))
    put(c, cross, alpha=1.0)
    put(c, ((np.abs(x) < 0.14) & (np.abs(y) < 0.62)) | ((np.abs(y) < 0.14) & (np.abs(x) < 0.62)), alpha=1.0, core=1.0)
    outline(c, 3)
    return shrink(c)


def t_mote(n):
    x, y = grid(n)
    c = blank(n)
    put(c, (np.abs(x) < 0.8) & (np.abs(y) < 0.8), alpha=0.45)
    put(c, (np.abs(x) < 0.45) & (np.abs(y) < 0.45), alpha=1.0, core=1.0)
    return shrink(c)


def t_hex(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    # a honeycomb: the lines where the two nearest cell middles are equally near
    s = 0.3
    first = np.full_like(x, 9.0)
    second = np.full_like(x, 9.0)
    for cx in range(-5, 6):
        for cy in range(-5, 6):
            hx = cx * 1.5 * s
            hy = (cy + (0.5 if cx % 2 else 0.0)) * np.sqrt(3.0) * s
            d = np.hypot(x - hx, y - hy)
            closer = d < first
            second = np.where(closer, first, np.minimum(second, d))
            first = np.where(closer, d, first)
    line = (second - first) < 0.05
    dome = r < 0.96
    put(c, dome, alpha=0.1)
    put(c, dome & line, alpha=0.75, core=0.2)
    put(c, (r > 0.9) & (r < 0.96), alpha=1.0, core=0.7)
    return shrink(c)


def t_rune(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    th = np.arctan2(y, x)
    c = blank(n)
    put(c, (r > 0.9) & (r < 0.95), alpha=1.0, core=0.5)
    put(c, (r > 0.62) & (r < 0.65), alpha=0.8)
    put(c, (r > 0.3) & (r < 0.33), alpha=0.6)
    # eight circuit traces that run out from the middle ring and turn a corner
    for k in range(8):
        a = k * np.pi / 4.0 + np.pi / 8.0
        ca, sa = np.cos(a), np.sin(a)
        u = x * ca + y * sa
        w = -x * sa + y * ca
        put(c, (np.abs(w) < 0.022) & (u > 0.33) & (u < 0.5), alpha=0.9)
        put(c, (np.abs(u - 0.5) < 0.022) & (w > 0.0) & (w < 0.14), alpha=0.9)
        put(c, (np.abs(w - 0.14) < 0.022) & (u > 0.5) & (u < 0.62), alpha=0.9)
        put(c, (np.abs(u - 0.78) < 0.05) & (np.abs(w) < 0.05), alpha=1.0, core=1.0)
    return shrink(c)


def t_lines(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    th = np.arctan2(y, x)
    c = blank(n)
    rng = np.random.RandomState(200)
    k = 16
    saw = (th + np.pi) / (2 * np.pi) * k
    which = np.floor(saw).astype(int) % k
    frac = np.abs((saw % 1.0) - 0.5)
    starts = rng.uniform(0.34, 0.6, k)[which]
    ends = rng.uniform(0.8, 0.99, k)[which]
    wide = rng.uniform(0.1, 0.24, k)[which]
    taper = np.clip((ends - r) / (ends - starts + 1e-6), 0.0, 1.0)
    put(c, (r > starts) & (r < ends) & (frac < wide * (0.4 + 0.6 * taper)), alpha=1.0, core=0.5)
    return shrink(c)


def t_crack(n):
    x, y = grid(n)
    v = (y + 1.0) * 0.5
    c = blank(n)
    rng = np.random.RandomState(230)
    kinks = 9
    xs = np.concatenate([[0.0], rng.uniform(-0.3, 0.3, kinks - 1), [0.0]])
    vs = np.linspace(0.02, 0.98, kinks + 1)
    near = np.full_like(x, 9.0)
    for i in range(kinks):
        near = np.minimum(near, seg_dist(x, v * 2.0, xs[i], vs[i] * 2.0, xs[i + 1], vs[i + 1] * 2.0))
    twigs = np.full_like(x, 9.0)
    for i in range(2, kinks - 1, 2):
        side = 1.0 if i % 4 == 0 else -1.0
        twigs = np.minimum(twigs, seg_dist(x, v * 2.0, xs[i], vs[i] * 2.0, xs[i] + side * 0.42, (vs[i] + 0.07) * 2.0))
    wide = 0.11 * np.minimum(1.0, v * 5.0) * np.minimum(1.0, (1.0 - v) * 5.0)
    put(c, near < wide * 1.9, alpha=1.0, body=1.0)
    put(c, twigs < 0.035, alpha=1.0, body=0.0, ink=1.0)
    put(c, near < wide, alpha=1.0, body=0.0, ink=1.0)
    return shrink(c)


def t_petal(n):
    def draw(f, cw, ch):
        x, y = grid(cw)
        rot = np.deg2rad((20, 110, 200, 290)[f])
        u = x * np.cos(rot) - y * np.sin(rot)
        w = x * np.sin(rot) + y * np.cos(rot)
        c = blank(cw)
        leaf = (np.hypot(u, w - 0.55) < 0.98) & (np.hypot(u, w + 0.55) < 0.98) & (np.abs(u) < 0.86)
        put(c, leaf, alpha=1.0)
        put(c, leaf & (np.abs(w) < 0.07), alpha=1.0, core=1.0)
        outline(c, 3)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_wisp(n):
    def draw(f, cw, ch):
        x, y = grid(cw)
        if f % 2:
            x = -x
        if f >= 2:
            y = -y
        r = np.hypot(x - 0.1, y + 0.05)
        th = np.arctan2(y + 0.05, x - 0.1)
        along = ((th + np.pi) / (2 * np.pi) + 0.15) % 1.0
        c = blank(cw)
        live = along < 0.78
        mid = 0.34 + 0.34 * along
        thick = 0.2 * np.clip(1.0 - along / 0.78, 0.0, 1.0) ** 0.7
        put(c, live & (np.abs(r - mid) < thick), alpha=1.0)
        put(c, live & (np.abs(r - mid) < thick * 0.4) & (along < 0.4), alpha=1.0, core=0.7)
        outline(c, 2)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_reticle(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    put(c, (r > 0.62) & (r < 0.74), alpha=1.0, core=0.4)
    put(c, r < 0.12, alpha=1.0, core=1.0)
    tick = ((np.abs(x) < 0.07) & (np.abs(y) > 0.5) & (np.abs(y) < 0.96)) | ((np.abs(y) < 0.07) & (np.abs(x) > 0.5) & (np.abs(x) < 0.96))
    put(c, tick, alpha=1.0, core=0.8)
    return shrink(c)


def t_chev(n):
    x, y = grid(n)
    c = blank(n)
    arm = np.abs(y - (0.5 - np.abs(x) * 1.1))
    put(c, (arm < 0.3) & (np.abs(x) < 0.85), alpha=1.0)
    put(c, (arm < 0.12) & (np.abs(x) < 0.7), alpha=1.0, core=1.0)
    return shrink(c)


def t_flame(n):
    def draw(f, cw, ch):
        x, y = grid(cw)
        lean = (-0.18, 0.12, 0.2, -0.08)[f]
        v = (y + 1.0) * 0.5
        mid = lean * v * v
        wide = 0.62 * np.sqrt(np.clip(v * 3.0, 0.0, 1.0)) * np.clip(1.0 - v, 0.0, 1.0) ** (0.6 + 0.15 * f)
        c = blank(cw)
        put(c, np.abs(x - mid) < wide, alpha=0.75)
        put(c, np.abs(x - mid * 0.7) < wide * 0.55, alpha=1.0, core=0.4)
        put(c, (np.abs(x - mid * 0.4) < wide * 0.28) & (v < 0.55), alpha=1.0, core=1.0)
        return shrink(c)
    return sheet(n, 2, 2, draw)


def t_cog(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    th = np.arctan2(y, x)
    c = blank(n)
    teeth = (np.cos(th * 8.0) > 0.1)
    put(c, (r < 0.68) | ((r < 0.94) & teeth), alpha=1.0)
    put(c, (r < 0.5) & (r > 0.3), alpha=1.0, core=0.6)
    outline(c, 2)
    hole = r < 0.24
    for k in c:
        c[k][hole] = 0.0
    return shrink(c)


def t_pillar(n):
    x, y = grid(n)
    v = (y + 1.0) * 0.5
    c = blank(n)
    flare = 1.0 + 1.2 * np.clip(0.12 - v, 0.0, 1.0) / 0.12
    put(c, (np.abs(x) < 0.5 * flare) & (v < 0.55), alpha=0.25)
    put(c, (np.abs(x) < 0.34 * flare) & (v < 0.8), alpha=0.45)
    put(c, (np.abs(x) < 0.2 * flare) & (v < 0.94), alpha=0.8, core=0.4)
    put(c, (np.abs(x) < 0.09 * flare) & (v < 0.99), alpha=1.0, core=1.0)
    return shrink(c)


def t_wedge(n):
    # the fan mesh runs x from -1 to 1 and z from 0 to 1: its point is at the bottom middle
    x, y = grid(n)
    z = (y + 1.0) * 0.5
    d = np.hypot(x, z)
    c = blank(n)
    inside = (np.abs(x) < z * 0.98) & (d < 1.0)
    put(c, inside, alpha=0.2)
    for lo, hi, a, core in ((0.3, 0.36, 0.5, 0.0), (0.56, 0.64, 0.7, 0.3), (0.8, 0.88, 0.9, 0.6), (0.94, 1.0, 1.0, 1.0)):
        put(c, inside & (d > lo) & (d < hi), alpha=a, core=core)
    edge = (np.abs(np.abs(x) - z * 0.95) < 0.03) & (d < 1.0) & (z > 0.05)
    put(c, edge, alpha=0.8)
    return shrink(c)


def t_web(n):
    x, y = grid(n)
    r = np.hypot(x, y)
    c = blank(n)
    inside = r < 0.95
    a = np.abs(((x + y) * 3.2) % 1.0 - 0.5)
    b = np.abs(((x - y) * 3.2) % 1.0 - 0.5)
    put(c, inside, alpha=0.08)
    put(c, inside & ((a < 0.07) | (b < 0.07)), alpha=0.7)
    put(c, inside & (a < 0.09) & (b < 0.09), alpha=1.0, core=1.0)
    put(c, (r > 0.89) & (r < 0.95), alpha=1.0, core=0.5)
    return shrink(c)


DRAW = {
    'disc': t_disc, 'ring': t_ring, 'ringb': t_ringb, 'band': t_band, 'star': t_star, 'spark': t_spark,
    'streak': t_streak, 'beam': t_beam, 'bolt': t_bolt, 'thread': t_thread, 'slash': t_slash,
    'slashring': t_slashring, 'claw': t_claw, 'smoke': t_smoke, 'shard': t_shard, 'plus': t_plus,
    'mote': t_mote, 'hex': t_hex, 'rune': t_rune, 'lines': t_lines, 'crack': t_crack, 'petal': t_petal,
    'wisp': t_wisp, 'reticle': t_reticle, 'chev': t_chev, 'flame': t_flame, 'cog': t_cog,
    'pillar': t_pillar, 'wedge': t_wedge, 'web': t_web,
}


def main():
    os.makedirs(OUT, exist_ok=True)
    made = {}
    for key, (n, across, down) in SHEETS.items():
        a = DRAW[key](n)
        assert a.shape == (n, n, 4), (key, a.shape)
        img = Image.fromarray((a * 255.0 + 0.5).astype(np.uint8), 'RGBA')
        img.save(os.path.join(OUT, 'EwFx_' + key + '.png'))
        made[key] = a
    print('wrote', len(made), 'textures to', os.path.normpath(OUT))

    if '--sheet' in sys.argv:
        # how they look through the two shaders: additive in aqua on the left, dithered in rose on the right
        cell = 136
        keys = list(SHEETS.keys())
        cols = 6
        rows = (len(keys) + cols - 1) // cols
        page = np.zeros((rows * cell, cols * cell * 2, 3))
        page[:] = (0.13, 0.12, 0.16)
        for i, key in enumerate(keys):
            a = made[key]
            n = a.shape[0]
            big = np.kron(a, np.ones((128 // n, 128 // n, 1))) if n < 128 else a
            core, body, ink, alpha = big[..., 0], big[..., 1], big[..., 2], big[..., 3]
            r, c = divmod(i, cols)
            for side, tint in ((0, np.array([0.38, 0.92, 0.86])), (1, np.array([1.0, 0.45, 0.6]))):
                y0, x0 = r * cell + 4, (c * 2 + side) * cell + 4
                colour = tint[None, None, :] * (1 - core[..., None]) + core[..., None]
                bg = page[y0:y0 + 128, x0:x0 + 128]
                if side == 0:
                    bg[:] = np.clip(bg + colour * (alpha * np.maximum(body, core))[..., None], 0, 1)
                else:
                    colour = colour * (1 - ink[..., None]) + np.array([0.1, 0.08, 0.14])[None, None, :] * ink[..., None]
                    solid = (alpha > 0.5)[..., None]
                    bg[:] = np.where(solid, colour, bg)
        Image.fromarray((page * 255).astype(np.uint8), 'RGB').save('/tmp/ewfx_sheet.png')
        print('wrote /tmp/ewfx_sheet.png')


if __name__ == '__main__':
    main()
