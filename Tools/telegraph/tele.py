"""Edenward telegraph art: the pixel tiles and a Python copy of the telegraph shader.

The look is the design document's PlayStation-era style applied to telegraphs:
  - small tiles, 32 by 32 texels, at most 16 colours each, every colour a 15-bit value;
  - crisp square texels on the ground, 16 to the metre, so every outline is stair-stepped;
  - stipple in place of blended transparency: a texel is there or it is not;
  - an ordered 4 by 4 dither when a telegraph dissolves.
The style rules leave out vertex jitter and affine warping, and so does this.

Each of the four sources has three tiles:
  edge    the band along the outline, which carries the meaning for colour-blind players
  ground  the part the fill has not reached yet
  fill    the part the fill has swept

make_tiles.py writes the tiles. preview.py draws them the way Assets/Edenward/Shaders/EwTelegraph.shader
does, so the pictures can be judged without Unity. Keep shade() in step with the shader.
"""
import numpy as np

TILE = 32            # texels along one side of a tile
TEXELS = 16.0        # texels per metre on the ground
SOURCES = ('enemy', 'own', 'ally', 'heal')
SHAPES = ('circle', 'cone', 'rect', 'ring')
FLASH_MIX = 0.8      # how far the flash takes a texel toward the flash colour
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]])


def c15(r, g, b, a=255):
    """A 15-bit colour, five bits a channel, as 8-bit RGBA."""
    return (round(r * 255 / 31), round(g * 255 / 31), round(b * 255 / 31), a)


# what each source's material is given besides its tiles: the widths in texels of the edge band, of the
# solid line on the outline (0 for none) and of the fill front, and the colours of the line, the fill
# front and the flash when the telegraph lands
LOOK = {
    'enemy': dict(edge=3, line=0, front=1, line_rgb=c15(31, 24, 6), front_rgb=c15(31, 28, 16), flash_rgb=c15(31, 23, 11)),
    'own':   dict(edge=2, line=0, front=1, line_rgb=c15(31, 31, 31), front_rgb=c15(31, 31, 31), flash_rgb=c15(31, 31, 31)),
    'ally':  dict(edge=2, line=0, front=1, line_rgb=c15(12, 18, 26), front_rgb=c15(14, 20, 28), flash_rgb=c15(20, 26, 31)),
    # heal: a solid bright line on the outline itself, then a dark band that carries the dots
    'heal':  dict(edge=6, line=1, front=1, line_rgb=c15(27, 31, 23), front_rgb=c15(26, 31, 22), flash_rgb=c15(24, 31, 22)),
}


def _blank(rgb):
    """A fully transparent tile. Its hidden colour is the tile's main colour, so filtering never pulls in black."""
    t = np.zeros((TILE, TILE, 4), np.uint8)
    t[:, :, 0], t[:, :, 1], t[:, :, 2] = rgb[0], rgb[1], rgb[2]
    return t


def _plus(t, cx, cy, rgb):
    for dx, dy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
        t[(cy + dy) % TILE, (cx + dx) % TILE] = rgb


def tiles():
    """Returns {source: {'edge': array, 'ground': array, 'fill': array}} of 32x32 RGBA."""
    out = {}
    ys, xs = np.mgrid[0:TILE, 0:TILE]
    bay = BAYER[ys % 4, xs % 4]

    # ---- enemy: red to orange, hazard stripes ----
    amber, orange, burnt = c15(31, 24, 6), c15(31, 15, 3), c15(26, 9, 2)
    maroon, soot = c15(10, 1, 1), c15(4, 1, 1)
    red, redlit, ember = c15(24, 3, 2), c15(29, 6, 3), c15(30, 9, 2)
    e = _blank(orange)
    k = (xs + ys) % 8
    for kk, col in ((0, amber), (1, orange), (2, orange), (3, burnt), (4, maroon), (5, soot), (6, soot), (7, maroon)):
        e[k == kk] = col
    g = _blank(red)
    on = (xs % 2 == 0) & (ys % 2 == 0)
    g[on] = red
    g[on & ((xs + ys) % 8 == 0)] = redlit
    f = _blank(ember)
    on = ~((xs % 2 == 1) & (ys % 2 == 1))
    f[on & ((xs + ys) % 2 == 0)] = ember
    f[on & ((xs + ys) % 2 == 1)] = red
    f[on & ((xs + ys) % 16 < 2)] = orange
    out['enemy'] = dict(edge=e, ground=g, fill=f)

    # ---- own: blue-white, solid line ----
    white, ice, sky, blue = c15(31, 31, 31), c15(25, 29, 31), c15(15, 24, 31), c15(7, 16, 29)
    e = _blank(ice)
    e[:, :] = ice
    e[bay == 0] = white
    e[(xs + ys) % 8 == 4] = white
    g = _blank(blue)
    on = (xs % 2 == 0) & (ys % 2 == 0)
    g[on] = blue
    g[on & (xs % 8 == 0) & (ys % 8 == 0)] = sky
    f = _blank(sky)
    on = (xs + ys) % 2 == 0
    f[on] = sky
    f[on & (bay < 3)] = ice
    out['own'] = dict(edge=e, ground=g, fill=f)

    # ---- ally: faint blue, outline only ----
    faint, fainter = c15(12, 18, 26), c15(9, 14, 22)
    e = _blank(faint)
    k = (xs + ys) % 8
    e[k < 5] = faint
    e[k == 4] = fainter
    g = _blank(faint)
    f = _blank(faint)
    f[bay == 0] = fainter
    out['ally'] = dict(edge=e, ground=g, fill=f)

    # ---- heal: green, soft dots ----
    leaf, mid, lit, glow = c15(8, 22, 9), c15(12, 26, 11), c15(20, 31, 16), c15(26, 31, 22)
    moss = c15(3, 11, 5)
    e = _blank(moss)
    e[:, :] = moss                                    # a dark band, so the dots read on any ground
    cx, cy = xs % 8, ys % 8
    core = (cx >= 3) & (cx <= 4) & (cy >= 3) & (cy <= 4)
    halo = (cx >= 2) & (cx <= 5) & (cy >= 2) & (cy <= 5) & ~(((cx == 2) | (cx == 5)) & ((cy == 2) | (cy == 5)))
    e[halo] = mid
    e[core] = glow
    g = _blank(leaf)
    g[bay == 0] = leaf
    _plus(g, 8, 8, lit)
    _plus(g, 24, 24, lit)
    f = _blank(mid)
    on = (xs + ys) % 2 == 0
    f[on] = leaf
    f[on & (bay < 3)] = mid
    for px, py in ((8, 8), (24, 24), (24, 8), (8, 24)):
        _plus(f, px, py, glow)
    out['heal'] = dict(edge=e, ground=g, fill=f)

    for src in out:
        for name, t in out[src].items():
            used = {tuple(c) for c in t.reshape(-1, 4) if c[3] > 0}
            assert len(used) <= 16, (src, name, len(used))
    return out


# ---------------------------------------------------------------------------------------------
# The shader, in numpy. p is an (..., 2) array of metres in the shape's own space:
# x to the right, y forward from the shape's origin.
# ---------------------------------------------------------------------------------------------
def shape_fn(shape, a, b, q):
    """For points q: the signed distance to the outline in metres (negative inside), the fill
    coordinate (0 at the origin, 1 at the far edge), and whether the edge tile is mirrored there.

    The edge tile's stripes run diagonally. Where the outline runs the same way, the stripes
    would lie along it and read as a plain band, so the tile is mirrored on those stretches.
    Every stretch of outline is then crossed by its stripes, and the two directions meet in a chevron."""
    x, y = q[..., 0], q[..., 1]
    r = np.hypot(x, y)
    radial = x * y > 0                                # for an outline that curves around the origin
    if shape == 0:                                    # circle: a = radius
        return r - a, r / a, radial
    if shape == 1:                                    # cone: a = radius, b = full angle in degrees
        half = np.radians(b * 0.5)
        ang = np.arctan2(np.abs(x), y)
        side = r * np.sin(np.clip(ang - half, -np.pi / 2, np.pi / 2))
        on_side = side > r - a                        # nearer a straight side than the arc
        side_mirror = (x < 0) if b < 180.0 else (x > 0)
        return np.maximum(r - a, side), r / a, np.where(on_side, side_mirror, radial)
    if shape == 2:                                    # rectangle: a = length forward, b = width
        d = np.maximum(np.abs(x) - b * 0.5, np.maximum(-y, y - a))
        return d, y / a, np.zeros(x.shape, bool)
    return np.maximum(a - r, r - b), (r - a) / max(b - a, 1e-4), radial   # ring: a = inner, b = outer


def box(shape, a, b):
    """The quad that covers the shape: width, length, and how far forward of the origin its centre sits. One texel of margin."""
    m = 1.0 / TEXELS
    if shape == 0:
        return 2 * a + 2 * m, 2 * a + 2 * m, 0.0
    if shape == 1:
        if b >= 180.0:
            return 2 * a + 2 * m, 2 * a + 2 * m, 0.0
        w = 2 * a * np.sin(np.radians(b * 0.5))
        return w + 2 * m, a + 2 * m, a * 0.5
    if shape == 2:
        return b + 2 * m, a + 2 * m, a * 0.5
    return 2 * b + 2 * m, 2 * b + 2 * m, 0.0


def _tile_at(tile, tx, ty):
    return tile[np.mod(ty, TILE).astype(int), np.mod(tx, TILE).astype(int)].astype(np.float32) / 255.0


def shade(src, tset, shape, a, b, p, fill=0.5, flash=0.0, strength=1.0):
    """RGBA (floats, straight alpha, alpha 0 or 1) for points p, sampled at texel centres as the shader does up close."""
    look = LOOK[src]
    t = p * TEXELS
    cell = np.floor(t)
    q = (cell + 0.5) / TEXELS
    d, g, mirror = shape_fn(shape, a, b, q)
    inside = d < 0
    edge = d > -look['edge'] / TEXELS
    extent = (b - a) if shape == 3 else a
    filled = g <= fill
    front = filled & (g > fill - look['front'] / (TEXELS * max(extent, 1e-4)))
    tx, ty = cell[..., 0], cell[..., 1]
    cg = _tile_at(tset['ground'], tx, ty)
    cf = _tile_at(tset['fill'], tx, ty)
    ce = _tile_at(tset['edge'], np.where(mirror, -tx - 1, tx), ty)
    c = np.where(filled[..., None], cf, cg)
    fr = np.array(look['front_rgb'], np.float32) / 255.0
    c = np.where(front[..., None], fr, c)
    c = np.where(edge[..., None], ce, c)
    if look['line'] > 0:
        ln = np.array(look['line_rgb'], np.float32) / 255.0
        c = np.where((d > -look['line'] / TEXELS)[..., None], ln, c)
    if flash > 0:
        fl = np.array(look['flash_rgb'], np.float32) / 255.0
        k = flash * FLASH_MIX                          # the pattern still shows through the flash
        c[..., :3] = c[..., :3] * (1 - k) + fl[:3] * k
        c[..., 3] = np.maximum(c[..., 3], 1.0 if flash > 0.5 else 0.0)
    bay = (BAYER[np.mod(ty, 4).astype(int), np.mod(tx, 4).astype(int)] + 0.5) / 16.0
    alive = inside & (bay < strength) & (c[..., 3] > 0.5)
    c[..., 3] = alive.astype(np.float32)
    return c


# ---------------------------------------------------------------------------------------------
# Uneven ground. Telegraphs are projected straight down onto it, so a hit test stays a test on
# the map and a telegraph covers the same ground whatever the ground's height.
# ---------------------------------------------------------------------------------------------
GRID = 2.0           # metres between the test ground's vertices: a low-poly field


def ground_smooth(x, z):
    """The test ground before it is cut into flat triangles. EwProvingGroundBuilder.cs has the same formula.
    Flat for x below 0, rolling beyond x = 8, with a ramp of exactly 45 degrees at z from 30 to 36."""
    x = np.asarray(x, np.float64)
    z = np.asarray(z, np.float64)
    hills = 0.8 * np.sin(0.31 * x + 0.4) * np.cos(0.27 * z - 0.3) + 0.45 * np.sin(0.83 * x + 0.62 * z) + 0.3 * np.cos(0.5 * z - 1.1 * x)
    u = np.clip(x / 8.0, 0.0, 1.0)
    blend = u * u * (3 - 2 * u)
    ramp = np.clip(z - 30.0, 0.0, 6.0)                # rises 1 m for each metre: 45 degrees
    return hills * blend + ramp


def ground(x, z):
    """The test ground as the low-poly mesh has it: vertices every GRID metres, each square cut into two flat triangles."""
    x = np.asarray(x, np.float64)
    z = np.asarray(z, np.float64)
    ix, iz = np.floor(x / GRID), np.floor(z / GRID)
    fx, fz = x / GRID - ix, z / GRID - iz
    h00 = ground_smooth(ix * GRID, iz * GRID)
    h10 = ground_smooth((ix + 1) * GRID, iz * GRID)
    h01 = ground_smooth(ix * GRID, (iz + 1) * GRID)
    h11 = ground_smooth((ix + 1) * GRID, (iz + 1) * GRID)
    lower = h00 + (h10 - h00) * fx + (h11 - h10) * fz      # the triangle under the diagonal
    upper = h00 + (h11 - h01) * fx + (h01 - h00) * fz      # the triangle over it
    return np.where(fx >= fz, lower, upper)


def ground_normal(x, z):
    """The unit normal of the triangle under (x, z)."""
    x = np.asarray(x, np.float64)
    z = np.asarray(z, np.float64)
    ix, iz = np.floor(x / GRID), np.floor(z / GRID)
    fx, fz = x / GRID - ix, z / GRID - iz
    h00 = ground_smooth(ix * GRID, iz * GRID)
    h10 = ground_smooth((ix + 1) * GRID, iz * GRID)
    h01 = ground_smooth(ix * GRID, (iz + 1) * GRID)
    h11 = ground_smooth((ix + 1) * GRID, (iz + 1) * GRID)
    low = fx >= fz
    dhdx = np.where(low, h10 - h00, h11 - h01) / GRID
    dhdz = np.where(low, h11 - h10, h01 - h00) / GRID
    n = np.stack([-dhdx, np.ones_like(dhdx), -dhdz], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)
