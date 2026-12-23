"""Edenward - the enemies, modelled in Blender in the Inkbound Retro style (code drop 50).

    python3 Tools/art/make_wardens.py [--sheet FILE] [--only Name,Name] [--draft]

Old-Eden Wardens are halfway between a garden statue and an industrial robot: large rigid limbs, geometric
ornament, overgrown stone plating, Lattice light in the seams. The machines of the raids are the same makers'
work bent by where they have stood: ledgers, weather, rot, sand. Every kind in Data/enemies.csv has a body here.

Bodies face +z and stand on y = 0. Sizes follow the bodies they replace, because radius, reach and the height
of the words over a head are balanced on them; EwEnemyBuilder scales a few of them up.
"""
import functools
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import forge  # noqa: E402
from inkbound import Model  # noqa: E402
from marks import (bands, blocks, both, circuit, corrugate, cracks, drip, eye, folds, grille, hatch, line, panel, patch, planks, rect, rivets,  # noqa: E402
                   shape, spiral, stripes)


def model(name, unit=8.0):
    m = Model(name)
    m.unit = unit
    return m


def wheel(m, key, at, r, half, mat, hub, sides=8, decor=None):
    m.loft(key, [(-half, r * 0.9), (-half * 0.6, r), (half * 0.6, r), (half, r * 0.9)], sides, mat, centre=at, axis='x',
           mats=[mat, mat, mat], caps=(hub, hub), capdecor=(decor, decor), wear=0.3)


def limb(m, key, points, r, mat, sides=5, decor=None, mats=None):
    m.tube(key, points, r, mat, sides=sides, decor=decor, mats=mats)


def ball(m, key, at, r, mat, decor=None, sides=6):
    m.loft(key, [(-r, r * 0.45), (-r * 0.45, r), (r * 0.45, r), (r, r * 0.45)], sides, mat, centre=at, axis='x', caps=(mat, mat), capdecor=(decor, decor), wear=0.2)


# =====================================================================================
# the garden's own machines
# =====================================================================================

def mower(hurt=False):
    """A reel mower that learned to charge: a stone beetle's back, a toothed drum for a jaw, a push bar nobody holds."""
    m = model('DamagedMower' if hurt else 'Mower')
    shell = both(cracks(3 if hurt else 1, 0.5), drip('moss', 0.25, 0.10), rect(0.10, 0.12, 0.40, 0.34, 'bronze'), line([(0.10, 0.44), (0.62, 0.44), (0.72, 0.30), (0.95, 0.30)], 'lattice'),
                 None if not hurt else both(rect(0.42, 0.36, 0.70, 0.74, 'bore', (2, 3)), shape([(0.47, 0.44), (0.60, 0.42), (0.64, 0.56), (0.55, 0.66), (0.46, 0.58)], 'bronze')))
    back = [(-0.95, 0.42), (-0.86, 0.86), (-0.42, 1.10), (0.20, 1.02), (0.62, 0.80), (0.74, 0.52), (0.60, 0.40)]
    m.prism('shell', back, 0.60, 'limestone', rim='limestone', decor=shell, taper=lambda z, y: 0.72 if y > 0.95 else (0.92 if y > 0.7 else 1.0),
            rims={1: ('limestone', drip('moss', 0.5, 0.5)), 2: ('limestone', both(drip('moss', 0.6, 0.35), spiral(None, 1.3, 0.3))), 3: ('limestone', both(drip('moss', 0.3, 0.2), blocks(2, 2))),
                  4: ('limestone', both(rect(0.06, 0.16, 0.94, 0.72, 'bore', (2, 3)), rect(0.12, 0.30, 0.88, 0.56, 'lattice', (0, 1, 2), ink=False), line([(0.5, 0.72), (0.5, 0.16)])))})
    m.block('skirt', (0, 0.36, -0.12), (1.40, 0.20, 1.55), 'bronze', decor=both(rivets(0.5, 5), hatch(0.0, 0.0, 1.0, 0.25)), top=(0.92, 0.94))
    # the drum, with its blades wound round it, in a housing that is bent on the damaged ones
    with m.frame(at=(0, 0, 0), turn=(0, 0, 0)):
        m.loft('drum', [(-0.62, 0.20), (-0.56, 0.27), (0.56, 0.27), (0.62, 0.20)], 8, 'steel', centre=(0, 0.33, 0.96), axis='x', spokes=[1.22, 0.86],
               decors=[None, line([(0, 0.1), (1, 0.9)]), None], caps=('gunmetal', 'gunmetal'), wear=0.4)
    for s in (-1, 1):
        tilt = (0, 0, -9) if hurt and s > 0 else (0, 0, 0)
        m.block('cheek', (s * 0.70, 0.42 + (0.05 if hurt and s > 0 else 0), 0.84), (0.13, 0.46, 0.74), 'bronze', turn=tilt, decor=panel(0.16, 'brass'), top=(1, 0.62), lean=(0, -0.06))
        for z, r in ((-0.62, 0.36), (0.26, 0.25)):
            wheel(m, 'wheel%d' % (r * 100), (s * 0.80, r, z), r, 0.11, 'gunmetal', 'bronze', 8, both(rivets(0.5, 2), spiral(None, 0.9, 0.3)))
    # the push bar: one side of it is gone on the damaged ones
    for s in (-1, 1):
        end = (s * 0.34, 1.06, -1.05) if hurt and s > 0 else (s * 0.34, 1.52, -1.22)
        limb(m, 'bar%d' % (s if hurt else 0), [(s * 0.42, 0.78, -0.78), end], [0.05, 0.045], 'bronze', 4)
    if hurt:
        limb(m, 'grip', [(-0.40, 1.52, -1.22), (0.10, 1.46, -1.20), (0.22, 1.30, -1.16)], [0.055, 0.055, 0.03], 'steel', 4)
    else:
        limb(m, 'grip', [(-0.42, 1.52, -1.22), (0.42, 1.52, -1.22)], 0.055, 'steel', 4)
    return m


def biped(m, stone, metal, blade, glow, moss, hurt=False, wide=1.0, head='helm', arms='pruner', sash=None, plate=None, legs=True):
    """The walking frame the Pruner, the Groundskeeper and several raid machines share: urn for a chest, pot feet."""
    crack = cracks(3 if hurt else 1, 0.5)
    grow = drip(moss, 0.35, 0.12) if moss else None
    if legs:
        for s in (-1, 1):
            x = s * 0.27 * wide
            m.loft('foot', [(0.0, 0.23), (0.07, 0.24), (0.26, 0.15)], 6, stone, centre=(x * 1.12, 0, 0.04), axis='y', squash=(1, 1.25), decors=[None, crack], caps=(None, metal), wear=0.4)
            limb(m, 'shin', [(x * 1.12, 0.22, 0.02), (x * 1.06, 0.52, 0.10)], [0.09, 0.12], metal, 5, rivets(0.5, 2, 'brass'))
            ball(m, 'knee', (x * 1.06, 0.54, 0.10), 0.13, stone, None, 6)
            limb(m, 'thigh', [(x * 1.06, 0.56, 0.08), (x * 0.80, 0.84, -0.02)], [0.12, 0.14], metal, 5)
    m.loft('hip', [(0.74, 0.20 * wide), (0.86, 0.30 * wide), (0.96, 0.24 * wide)], 6, metal, axis='y', squash=(1.15, 0.85), caps=(metal, None), decors=[None, rivets(0.5, 2, 'brass')])
    chest = both(crack, grow, line([(0.5, 0.05), (0.5, 0.45), (0.2, 0.62)], glow), spiral(None, 1.0, 0.2))
    side = both(crack, grow, line([(0.2, 0.0), (0.2, 0.5), (0.8, 0.5)], glow))
    m.loft('chest', [(0.94, 0.26 * wide), (1.16, 0.46 * wide), (1.46, 0.54 * wide), (1.62, 0.34 * wide)], 8, stone, axis='y', squash=(1.05, 0.72), phase=0.5,
           decors=[hatch(0, 0, 0.4, 1), chest, grow], caps=(None, metal), alt=2)
    if hurt:
        m.block('wound', (-0.30 * wide, 1.32, 0.22), (0.34, 0.38, 0.26), 'bore', turn=(0, -26, -14), decor=both(grille(3, 0.2, 0.8, 'bronze'), line([(0.2, 0.9), (0.6, 0.4), (0.9, 0.5)], glow)))
    if plate:
        m.block('plate', (0, 1.28, 0.36 * wide), (0.52 * wide, 0.40, 0.10), plate, decor=dict(front=both(panel(0.14, 'brass'), eye(glow, 0.5, 0.5, 0.2, metal)), x=None), top=(1.15, 1))
    if sash:
        m.block('sash', (0, 1.06, 0.0), (0.92 * wide, 0.14, 0.68 * wide), sash, turn=(0, 0, 8), decor=hatch(0, 0, 1, 0.4))
    # the head: small, low between the shoulders, all brow
    if head == 'helm':
        front = both(rect(0.10, 0.22, 0.90, 0.60, 'bore', (2, 3)), rect(0.18, 0.30, 0.82, 0.52, glow, (0, 1, 2), ink=False), shape([(0.0, 1.0), (1.0, 1.0), (1.0, 0.62), (0.55, 0.50), (0.45, 0.50), (0.0, 0.62)], stone, (0, 1)))
        m.block('head', (0, 1.80, 0.08), (0.46, 0.34, 0.44), stone, decor=dict(front=front, x=both(crack, rect(0.55, 0.25, 0.85, 0.7, metal)), top=grow, back=grille(3, 0.2, 0.8)), top=(0.76, 0.72), lean=(0, -0.04))
        m.block('crest', (0, 2.02, -0.02), (0.10, 0.20, 0.40), metal, top=(1, 0.5), lean=(0, -0.10), decor=rivets(0.4, 2, 'brass'))
    elif head == 'hat':
        front = both(rect(0.12, 0.20, 0.88, 0.62, 'bore', (2, 3)), rect(0.20, 0.32, 0.44, 0.54, glow, (0, 1), ink=False), rect(0.56, 0.32, 0.80, 0.54, glow, (0, 1), ink=False))
        m.block('head', (0, 1.80, 0.08), (0.50, 0.34, 0.46), stone, decor=dict(front=front, x=crack), top=(0.9, 0.9))
        m.loft('brim', [(1.94, 0.52), (2.00, 0.50), (2.02, 0.27), (2.20, 0.20)], 8, stone, axis='y', centre=(0, 0, 0.04), decors=[None, both(crack, hatch(0, 0, 1, 0.3)), bands(metal, (0.0, 0.45))], caps=(stone, moss or stone))
    # the left arm: a heavy one that hangs; the right one is what each machine is for
    for s in (-1, 1):
        big = 0.30 if s < 0 else 0.24
        if hurt and s < 0:
            ball(m, 'bare', (-0.62 * wide, 1.42, 0), 0.15, metal, rivets(0.5, 2, 'brass'))
            continue
        m.loft('pad%d' % s, [(-0.10, big * 0.55), (0.04, big), (0.16, big * 0.80)], 6, stone, centre=(s * 0.60 * wide, 1.44, 0), axis='x', caps=(metal, stone),
               decors=[None, both(crack, grow)], capdecor=(None, spiral(None, 1.2, 0.34)), squash=(1.05, 1.0)) if s > 0 else \
            m.loft('pad%d' % s, [(-0.20, big * 0.80), (-0.06, big), (0.12, big * 0.55)], 6, stone, centre=(s * 0.58 * wide, 1.46, 0), axis='x', caps=(stone, metal),
                   decors=[both(crack, grow), None], capdecor=(spiral(None, 1.2, 0.34), None), squash=(1.05, 1.0))
    left = -0.66 * wide
    if arms in ('pruner', 'keeper', 'claws'):
        limb(m, 'armL', [(left, 1.36, 0), (left - 0.05, 1.02, 0.05)], [0.09, 0.11], metal, 5)
        limb(m, 'foreL', [(left - 0.05, 1.02, 0.05), (left - 0.02, 0.62, 0.20)], [0.13, 0.17], stone, 5, both(crack, line([(0.2, 0.5), (0.8, 0.5)], glow)))
        if arms == 'claws':
            for k in (-1, 0, 1):
                m.prism('talon', [(0.16, 0.62), (0.32, 0.60), (0.52, 0.22), (0.26, 0.40)], 0.035, blade, x=left - 0.02 + k * 0.12)
        else:
            m.block('fist', (left - 0.02, 0.50, 0.26), (0.26, 0.24, 0.28), metal, turn=(24, 0, 0), decor=panel(0.18, 'brass'), top=(1.1, 1.1))
    right = 0.62 * wide
    if arms in ('pruner', 'keeper'):
        limb(m, 'armR', [(right, 1.38, 0.05), (right, 1.22, 0.34)], [0.10, 0.12], metal, 5)
        m.block('gear', (right, 1.21, 0.44), (0.22, 0.30, 0.30), stone, decor=both(crack, rect(0.2, 0.25, 0.8, 0.75, metal), rivets(0.5, 2, 'brass')))
        # secateurs as long as the machine is wide: one great curved blade over a short hooked one
        edge = both(hatch(0.0, 0.0, 0.3, 1.0), line([(0.02, 0.66), (0.5, 0.60), (0.96, 0.30)], None), cracks(2 if hurt else 0, 0.3))
        m.prism('blade', [(0.52, 1.10), (0.56, 1.36), (1.02, 1.46), (1.52, 1.34), (1.88, 1.04), (1.40, 1.16), (0.96, 1.18)], 0.045, blade, x=right, decor=edge, taper=lambda z, y: 0.35 if z > 1.8 else 1.0)
        m.prism('hook', [(0.52, 1.26), (0.54, 1.02), (0.96, 0.90), (1.42, 0.98), (1.60, 1.12), (1.36, 1.06), (0.98, 1.06)], 0.040, metal, x=right + 0.07, taper=lambda z, y: 0.5 if z > 1.5 else 1.0)
        m.loft('pin', [(-0.10, 0.09), (0.14, 0.09)], 6, 'brass', centre=(right + 0.02, 1.18, 0.62), axis='x', caps=('brass', 'brass'))
    elif arms == 'claws':
        limb(m, 'armL', [(right + 0.04, 1.36, 0), (right + 0.09, 1.02, 0.05)], [0.09, 0.11], metal, 5)
        limb(m, 'foreL', [(right + 0.09, 1.02, 0.05), (right + 0.06, 0.62, 0.20)], [0.13, 0.17], stone, 5, both(crack, line([(0.2, 0.5), (0.8, 0.5)], glow)))
        for k in (-1, 0, 1):
            m.prism('talon', [(0.16, 0.62), (0.32, 0.60), (0.52, 0.22), (0.26, 0.40)], 0.035, blade, x=right + 0.06 + k * 0.12)
    if arms == 'keeper':
        # the repair arm: it folds up over the left shoulder and ends in a lit nozzle
        limb(m, 'boom', [(-0.34 * wide, 1.56, -0.16), (-0.42 * wide, 2.10, 0.02), (-0.34 * wide, 2.02, 0.56)], [0.07, 0.065, 0.05], metal, 5)
        m.loft('nozzle', [(0.52, 0.06), (0.64, 0.12), (0.76, 0.10)], 6, metal, centre=(-0.34 * wide, 2.00, 0), axis='z', caps=(None, glow))
        m.loft('tank', [(-0.26, 0.12), (-0.20, 0.17), (0.20, 0.17), (0.26, 0.12)], 6, metal, centre=(0.02, 1.36, -0.46 * wide), axis='x', caps=(metal, metal), decors=[None, both(rect(0.3, 0.1, 0.7, 0.9, glow, (0, 1, 2))), None])
    return m


def pruner(hurt=False):
    return biped(model('DamagedPruner' if hurt else 'Pruner'), 'limestone', 'bronze', 'blade', 'lattice', 'moss', hurt)


def groundskeeper(hurt=False):
    """The head gardener: a stone hat, a hedge that took root on its back, and an arm that mends the others."""
    m = biped(model('DamagedGroundskeeper' if hurt else 'Groundskeeper'), 'limestone', 'bronze', 'blade', 'lattice', 'moss', hurt, wide=1.08, head='hat', arms='keeper')
    m.blob('hedge', (0.24, 1.62, -0.34), (0.34, 0.24, 0.26), 'leaf', seed=4, sides=6, levels=((-1, 0.6), (0, 1.0), (1, 0.5)), decor=hatch(0, 0, 1, 0.5))
    if not hurt:
        m.blob('hedge', (0.40, 1.86, -0.28), (0.20, 0.18, 0.18), 'leaf', seed=9, sides=6, levels=((-1, 0.6), (0, 1.0), (1, 0.5)))
    return m


def harvester():
    """Longacre's great combine, stood up on its own tracks: a reel for a lap, a hopper on its back, a scythe for a hand."""
    m = model('Harvester', 9.0)
    crack, grow = cracks(2, 0.4), drip('moss', 0.3, 0.08)
    # the tracks
    for s in (-1, 1):
        track = [(-0.86, 0.10), (-0.92, 0.30), (-0.70, 0.50), (0.46, 0.46), (0.62, 0.24), (0.50, 0.04), (-0.70, 0.02)]
        m.prism('track', track, 0.15, 'gunmetal', x=s * 0.62, decor=both(rect(0.08, 0.30, 0.90, 0.62, 'bronze'), rivets(0.45, 5, 'brass')), rimtone='dark',
                rims={k: ('gunmetal', corrugate(6)) for k in (1, 2, 3, 6)})
        for z in (-0.58, -0.10, 0.36):
            m.loft('bogie', [(-0.04, 0.17), (0.04, 0.15)] if s > 0 else [(-0.04, 0.15), (0.04, 0.17)], 7, 'bronze', centre=(s * 0.80, 0.22, z), axis='x', caps=('bronze', 'bronze'), capdecor=(spiral(None, 0.9, 0.3), spiral(None, 0.9, 0.3)))
    m.block('deck', (0, 0.56, -0.14), (1.10, 0.22, 1.36), 'bronze', decor=both(rivets(0.6, 6, 'brass'), hatch(0, 0, 1, 0.3)), top=(0.9, 0.9))
    # the header: a trough as wide as the machine, with the reel turning in it
    m.prism('trough', [(0.52, 0.06), (0.60, 0.44), (0.72, 0.40), (0.74, 0.12), (1.16, 0.05), (1.18, 0.01)], 1.02, 'rust', rim='bronze', decor=hatch(0, 0, 1, 1),
            rims={0: ('rust', both(panel(0.2), stripes(9, 'straw', 0.6, 0.4, 0, 1, 0.0, 0.3))), 3: ('rust', corrugate(14))})
    m.loft('reel', [(-0.92, 0.10), (-0.90, 0.30), (0.90, 0.30), (0.92, 0.10)], 10, 'straw', centre=(0, 0.40, 0.96), axis='x', spokes=[1.18, 0.62], decors=[None, both(line([(0, 0.5), (1, 0.5)]), rivets(0.5, 7)), None], caps=('bronze', 'bronze'))
    for s in (-1, 1):
        m.prism('jaw', [(0.50, 0.46), (0.98, 0.62), (1.30, 0.30), (1.44, 0.02), (0.90, 0.10), (0.56, 0.08)], 0.06, 'limestone', x=s * 1.06, rim='bronze', decor=both(crack, spiral(None, 1.4, 0.3), grow))
        limb(m, 'lift', [(s * 0.46, 0.62, 0.34), (s * 0.80, 0.52, 0.80)], [0.07, 0.05], 'steel', 5)
    for k in range(7):
        m.loft('tine', [(1.14, 0.045), (1.42, 0.0)], 4, 'steel', centre=(-0.9 + k * 0.3, 0.06, 0), axis='z')
    # the waist and the great chest
    m.loft('waist', [(0.64, 0.42), (0.80, 0.30), (0.96, 0.34)], 8, 'bronze', centre=(0, 0, -0.18), axis='y', decors=[corrugate(3), None])
    chest = both(crack, grow, line([(0.5, 0.0), (0.5, 0.4), (0.2, 0.6), (0.2, 0.8)], 'lattice'))
    m.loft('chest', [(0.92, 0.36), (1.14, 0.60), (1.46, 0.66), (1.66, 0.46)], 8, 'limestone', centre=(0, 0, -0.16), axis='y', squash=(1.08, 0.72), decors=[hatch(0, 0, 0.5, 1), both(chest, spiral(None, 1.2, 0.22)), grow], caps=(None, 'bronze'), alt=2)
    m.block('grate', (0, 1.24, 0.30), (0.60, 0.42, 0.14), 'bronze', decor=dict(front=both(grille(4, 0.14, 0.86), rect(0.40, 0.14, 0.60, 0.86, 'lattice', (0, 1, 2)))), top=(1.12, 0.8))
    # the cab: a helm with two lamps and a visor like a harvester's windscreen
    face = both(rect(0.06, 0.18, 0.94, 0.66, 'bore', (2, 3)), rect(0.12, 0.28, 0.40, 0.56, 'lattice', (0, 1, 2), ink=False), rect(0.60, 0.28, 0.88, 0.56, 'lattice', (0, 1, 2), ink=False),
                shape([(0, 1), (1, 1), (1, 0.70), (0.55, 0.56), (0.45, 0.56), (0, 0.70)], 'limestone', (0, 1)))
    m.block('head', (0, 1.86, 0.02), (0.60, 0.38, 0.48), 'limestone', decor=dict(front=face, x=both(crack, panel(0.2, 'brass')), back=grille(4)), top=(0.8, 0.74), lean=(0, -0.05))
    m.block('visor', (0, 2.04, 0.06), (0.70, 0.07, 0.60), 'bronze', turn=(-8, 0, 0), decor=rivets(0.5, 5, 'brass'), top=(0.9, 0.9))
    for s in (-1, 1):
        m.prism('horn', [(-0.10, 1.90), (0.06, 1.94), (-0.02, 2.24), (-0.34, 2.46), (-0.20, 2.18)], 0.05, 'bronze', x=s * 0.38, taper=lambda z, y: 0.3 if y > 2.4 else 1.0, move=lambda v, s=s: (v[0] + s * max(0, v[1] - 1.9) * 0.30, v[1], v[2]))
    # the hopper on its back, full
    m.block('hopper', (0, 1.66, -0.66), (0.96, 0.66, 0.52), 'rust', decor=both(panel(0.1), corrugate(6), drip('straw', 0.2, 0.08)), top=(1.24, 1.3))
    m.blob('grain', (0, 2.00, -0.66), (0.58, 0.16, 0.32), 'straw', seed=3, sides=7, levels=((-1, 1.0), (0.2, 0.8), (1, 0.3)), decor=hatch(0, 0, 1, 1, 4))
    for s, tall in ((-1, 2.62), (1, 2.34)):
        limb(m, 'stack%d' % s, [(s * 0.58, 1.40, -0.50), (s * 0.62, 2.20, -0.52), (s * 0.66, tall, -0.62)], [0.08, 0.08, 0.11], 'gunmetal', 6, bands('bronze', (0.40, 0.60), upright=True))
    # shoulders, the scythe arm and the claw
    for s in (-1, 1):
        r = 0.36 if s > 0 else 0.42
        m.loft('pad%d' % s, [(-0.16, r * 0.5), (0.02, r), (0.24, r * 0.72)] if s > 0 else [(-0.24, r * 0.72), (-0.02, r), (0.16, r * 0.5)], 7, 'limestone', centre=(s * 0.80, 1.52, -0.12), axis='x',
               caps=('bronze', 'limestone') if s > 0 else ('limestone', 'bronze'), decors=[both(crack, grow)] * 2, capdecor=(None, spiral(None, 1.4, 0.36)) if s > 0 else (spiral(None, 1.4, 0.36), None))
    limb(m, 'armR', [(0.86, 1.46, -0.10), (0.98, 1.12, 0.14), (0.94, 1.26, 0.56)], [0.13, 0.15, 0.12], 'bronze', 6, rivets(0.5, 2, 'brass'))
    m.block('wrist', (0.94, 1.27, 0.62), (0.30, 0.34, 0.26), 'limestone', decor=both(crack, rect(0.2, 0.3, 0.8, 0.7, 'bronze')))
    m.prism('scythe', [(0.60, 1.10), (0.62, 1.46), (1.00, 1.86), (1.50, 1.92), (1.92, 1.66), (2.10, 1.22), (1.80, 1.48), (1.40, 1.58), (1.04, 1.46), (0.86, 1.20)], 0.05, 'blade', x=0.94,
            decor=both(line([(0.10, 0.45), (0.35, 0.80), (0.66, 0.80), (0.95, 0.30)]), hatch(0, 0, 0.35, 0.7)), taper=lambda z, y: 0.3 if z > 2 else 1.0)
    limb(m, 'armL', [(-0.90, 1.44, -0.10), (-1.06, 1.06, 0.10), (-0.98, 0.98, 0.44)], [0.13, 0.17, 0.15], 'bronze', 6, rivets(0.5, 2, 'brass'))
    m.block('palm', (-0.98, 0.97, 0.56), (0.32, 0.32, 0.24), 'limestone', decor=both(crack, line([(0.2, 0.5), (0.8, 0.5)], 'lattice')))
    for dx, dy, lean in ((-0.13, 0.12, 10), (0.13, 0.12, -10), (0.0, -0.14, 0)):
        up = 1 if dy > 0 else -1
        m.prism('finger%d' % up, [(0.64, 0.97 + dy - 0.06), (0.64, 0.97 + dy + 0.06), (0.86, 0.97 + dy + up * 0.12), (1.06, 0.97 + dy - up * 0.06), (0.86, 0.97 + dy)], 0.05, 'steel', x=-0.98 + dx)
    # the repair arm it raises for Rebuild
    limb(m, 'boom', [(-0.46, 1.66, -0.40), (-0.56, 2.30, -0.20), (-0.42, 2.36, 0.36)], [0.08, 0.07, 0.055], 'bronze', 5)
    m.loft('nozzle', [(0.32, 0.07), (0.46, 0.14), (0.58, 0.11)], 6, 'bronze', centre=(-0.42, 2.34, 0), axis='z', caps=(None, 'lattice'))
    return m


def turret(name, stone, metal, glow, kind='sprinkler'):
    """A Sprinkler: a stone dome on three legs, nozzle up. It never moves. The raid's weather stations share its feet."""
    m = model(name)
    for k in range(3):
        a = math.radians(k * 120)
        s, c = math.sin(a), math.cos(a)
        with m.frame(turn=(0, k * 120, 0)):
            m.prism('leg', [(0.34, 0.78), (0.44, 0.92), (0.78, 0.70), (0.86, 0.10), (0.98, 0.0), (0.66, 0.0), (0.66, 0.58)], 0.09, metal, decor=both(rivets(0.7, 2, 'brass'), hatch(0, 0, 1, 0.4)))
            m.prism('claw', [(0.62, 0.0), (0.66, 0.16), (0.94, 0.14), (1.10, 0.0)], 0.14, stone, taper=lambda z, y: 0.5 if z > 1 else 1.0)
    crack, grow = cracks(2, 0.4), drip('moss' if kind == 'sprinkler' else metal, 0.35, 0.10)
    face = both(rect(0.12, 0.20, 0.88, 0.74, 'bore', (2, 3)), rect(0.22, 0.34, 0.78, 0.60, glow, (0, 1, 2), ink=False))
    if kind == 'sprinkler':
        m.loft('bowl', [(0.66, 0.30), (0.80, 0.60), (0.94, 0.70)], 9, metal, axis='y', decors=[None, rivets(0.5, 2, 'brass')], caps=(metal, None))
        m.loft('dome', [(0.94, 0.70), (1.22, 0.58), (1.42, 0.28)], 9, stone, axis='y', decors=[both(crack, line([(0.0, 0.2), (0.4, 0.2), (0.4, 0.9)], glow)), both(grow, crack)], caps=(None, metal), alt=3)
        m.block('eye', (0, 1.06, 0.62), (0.52, 0.30, 0.18), stone, turn=(-14, 0, 0), decor=dict(front=face), top=(0.9, 0.8))
        m.loft('neck', [(1.40, 0.16), (1.62, 0.12)], 6, metal, axis='y')
        # bronze petals round the nozzle, the way the garden's makers finished everything
        for k in range(5):
            with m.frame(at=(0, 1.60, 0), turn=(0, k * 72 + 20, 0)):
                m.prism('petal', [(0.08, 0.0), (0.12, 0.10), (0.40, 0.34), (0.46, 0.22), (0.24, 0.0)], 0.10, metal, taper=lambda z, y: 0.35 if z > 0.38 else 1.0, decor=line([(0.1, 0.1), (0.9, 0.8)]))
        m.loft('jet', [(1.60, 0.09), (1.82, 0.07)], 6, 'steel', axis='y', caps=(None, glow))
    elif kind == 'weather':
        m.loft('bowl', [(0.66, 0.30), (0.84, 0.60), (1.00, 0.60)], 8, metal, axis='y', decors=[None, rivets(0.5, 2, 'brass')], caps=(metal, None))
        m.loft('dome', [(1.00, 0.56), (1.30, 0.50), (1.52, 0.24)], 8, stone, axis='y', decors=[both(eye(glow, 0.5, 0.5, 0.26, metal)), both(hatch(0, 0, 1, 1, 4))], caps=(None, metal), alt=2)
        m.tube('rod', [(0, 1.50, 0), (0, 2.50, 0)], [0.06, 0.04], metal, 5)
        for k in range(4):
            with m.frame(at=(0, 2.10, 0), turn=(0, k * 90 + 20, 0)):
                m.tube('spoke', [(0, 0, 0.0), (0, 0.02, 0.56)], 0.03, metal, 4, caps=False)
                m.loft('cup', [(-0.10, 0.05), (0.02, 0.16), (0.10, 0.15)], 6, stone, centre=(0, 0.02, 0.62), axis='x', caps=(stone, glow))
        m.blob('spark', (0, 2.62, 0), (0.12, 0.18, 0.12), glow, seed=2, sides=5, levels=((-1, 0.2), (0, 1), (1, 0.2)))
    return m


def field_warden():
    """The machine at the breach: a domed keep on four pillars of legs, old, cracked, one eye still lit."""
    m = model('FieldWarden', 20.0)
    crack, grow = cracks(3, 0.45), drip('moss', 0.35, 0.10)
    m.loft('belly', [(2.10, 0.70), (2.40, 1.25), (2.75, 1.45)], 8, 'bronze', axis='y', decors=[hatch(0, 0, 1, 1), both(rivets(0.5, 3, 'brass'), grille(3, 0.2, 0.8))], caps=('gunmetal', None))
    m.loft('skirt', [(2.70, 1.86), (3.05, 1.92), (3.20, 1.74)], 12, 'bronze', axis='y', decors=[both(rivets(0.5, 3, 'brass')), None], caps=('bronze', None))
    m.loft('dome', [(3.15, 1.70), (3.90, 1.52), (4.45, 1.00), (4.72, 0.40)], 12, 'limestone', axis='y',
           decors=[both(blocks(2, 1), crack, line([(0.0, 0.25), (0.6, 0.25), (0.6, 0.8)], 'lattice')), both(grow, blocks(2, 1), crack), both(grow, crack)], caps=(None, 'moss'), alt=3)
    # the eye: a lens in a hooded port
    m.loft('port', [(1.30, 0.62), (1.78, 0.66), (1.92, 0.52)], 10, 'bronze', centre=(0, 3.62, 0), axis='z', decors=[None, rivets(0.5, 1, 'brass')], caps=(None, 'bore'), capdecor=(None, eye('lattice', 0.5, 0.5, 0.36, 'bore')))
    m.prism('hood', [(1.20, 4.02), (1.24, 4.44), (2.12, 4.10), (2.08, 3.94)], 0.72, 'limestone', decor=crack, taper=lambda z, y: 0.8 if z > 2 else 1.0, rims={1: ('limestone', both(grow, blocks(2, 2)))})
    # a plate torn away, and what is under it
    m.block('wound', (1.10, 4.02, -0.62), (0.90, 0.80, 0.90), 'bore', turn=(0, 30, 38), decor=both(grille(4, 0.15, 0.85, 'bronze'), line([(0.1, 0.8), (0.5, 0.3), (0.9, 0.5)], 'lattice')))
    # a spire like a garden lantern, broken off short
    m.loft('spire', [(4.68, 0.34), (5.10, 0.22), (5.30, 0.30)], 6, 'bronze', centre=(-0.16, 0, -0.10), axis='y', squash=(1, 1), caps=(None, 'bore'), decors=[grille(3, 0.2, 0.8, 'lattice', True), None])
    for k in range(4):
        with m.frame(turn=(0, 45 + 90 * k, 0)):
            # hip, thigh up and out, a stone knee guard, a shin like a column, a foot like its base
            m.loft('hip', [(-0.42, 0.40), (-0.2, 0.56), (0.2, 0.56), (0.42, 0.40)], 7, 'bronze', centre=(0, 2.90, 2.05), axis='x', caps=('bronze', 'bronze'), capdecor=(spiral(None, 1.2, 0.3),) * 2)
            m.prism('thigh', [(1.90, 2.72), (2.00, 3.26), (3.70, 4.20), (4.16, 3.98), (4.00, 3.50)], 0.27, 'bronze', decor=both(panel(0.10, 'brass'), hatch(0, 0, 1, 0.3)))
            m.prism('knee', [(3.60, 4.02), (3.92, 4.52), (4.56, 4.18), (4.70, 3.40), (4.30, 3.06), (4.36, 3.74)], 0.42, 'limestone', decor=both(crack, spiral(None, 1.2, 0.2)), rims={1: ('limestone', grow), 2: ('limestone', both(grow, spiral(None, 1.2, 0.34)))}, taper=lambda z, y: 0.75 if y > 4.4 or y < 3.2 else 1.0)
            m.loft('shin', [(0.42, 0.40), (0.80, 0.27), (3.30, 0.34), (3.60, 0.30)], 7, 'limestone', centre=(0, 0, 4.22), axis='y',
                   decors=[None, both(blocks(5, 1), crack, line([(0.0, 0.5), (0.4, 0.5), (0.4, 0.8), (0.95, 0.8)], 'lattice') if k % 2 == 0 else None), None], alt=2)
            m.loft('foot', [(0.0, 0.82), (0.24, 0.84), (0.46, 0.46)], 8, 'bronze', centre=(0, 0, 4.26), axis='y', decors=[rivets(0.5, 3, 'brass'), None], caps=('bronze', None))
    return m


# =====================================================================================
# the Pattern Store and the Deep Lattice: tall things
# =====================================================================================

def custodian(lapse=False):
    """A process that keeps, and its twin that erases: a slab of dark glass, bound like a book, with a lit page."""
    m = model('Lapse' if lapse else 'Ledger', 22.0)
    glow = 'alarm' if lapse else 'ledger'
    page = both(panel(0.06, None), line([(0.12, 0.90), (0.88, 0.90)], glow), *[line([(0.16, 0.12 + 0.07 * k), (0.16 + (0.3 + 0.5 * ((k * 37) % 10) / 10) * (0.5 if lapse and k > 5 else 1), 0.12 + 0.07 * k)], glow, k=1 + k % 2) for k in range(10)])
    core = both(rect(0.18, 0.08, 0.82, 0.92, glow, (0, 1, 2, 3)), eye(glow, 0.5, 0.66, 0.34, 'bore'), line([(0.5, 0.08), (0.5, 0.44)], 'bore', wide=2))
    if not lapse:
        m.block('slab', (0, 3.45, 0), (2.10, 5.20, 0.86), 'inkwell', decor=dict(front=page, back=both(panel(0.08, None), spiral(glow, 2.0, 0.34)), x=corrugate(5)), mats=dict(x='paper'), top=(1.06, 0.8), lean=(0, 0))
    else:
        # half of its page has been struck out: the slab ends in a torn edge, and pieces hang where the rest was
        m.plate('slab', [(-1.05, 0.90), (0.80, 1.10), (0.62, 1.90), (0.96, 2.60), (0.50, 3.30), (0.84, 4.10), (0.34, 4.90), (0.56, 5.60), (-0.10, 6.05), (-1.10, 5.95)], 0.40, 'inkwell', decor=page, rim='paper')
        for k, (x, y, s) in enumerate(((1.24, 5.20, 0.34), (1.10, 3.30, 0.26), (1.40, 4.20, 0.20), (0.90, 6.30, 0.24), (1.30, 2.10, 0.22))):
            m.block('shard', (x, y, 0.10 * (k % 3 - 1)), (s * 1.5, s * 2, 0.34), 'inkwell', turn=(8 * k, 14 * k, 25 - 17 * k), decor=line([(0.2, 0.3), (0.8, 0.3)], glow), top=(0.4, 0.8))
    m.block('core', (0, 3.75, 0.46), (0.92, 2.50, 0.20), 'gunmetal', decor=dict(front=core), top=(0.8, 0.8))
    m.block('coreback', (0, 3.75, -0.44), (0.56, 1.50, 0.14), 'gunmetal', decor=dict(back=rect(0.2, 0.1, 0.8, 0.9, glow)), top=(0.8, 0.8))
    for y, w in ((5.45, 1.0), (1.55, 1.06)):
        for s in ((-1, 1) if not lapse else (-1,)):
            m.block('clasp', (s * 0.78 * w, y, 0), (1.10, 0.42, 1.26), 'steel', decor=both(rivets(0.5, 3, 'brass'), hatch(0, 0, 1, 0.3)), top=(0.96, 0.9))
    if lapse:
        m.block('clasp', (0.30, 1.55, 0), (1.10, 0.42, 1.26), 'steel', decor=both(rivets(0.5, 3, 'brass'), hatch(0, 0, 1, 0.3)), top=(0.96, 0.9), turn=(0, 0, 6))
    # what each one works with: a quill that stands ready, or an eraser's hooked blade
    if not lapse:
        m.plate('quill', [(-0.06, 0.0), (0.06, 0.0), (0.42, 1.10), (0.34, 1.90), (0.0, 2.50), (-0.12, 1.60), (-0.02, 0.90)], 0.07, 'cream', centre=(1.36, 3.10, 0.2), turn=(0, 20, -12), decor=both(line([(0.35, 0.0), (0.55, 0.95)]), hatch(0, 0, 0.5, 1)))
        m.loft('nib', [(-0.7, 0.0), (-0.1, 0.13), (0.1, 0.10)], 5, 'brass', centre=(1.34, 3.02, 0.2), axis='y')
        m.block('crown', (0, 6.55, 0), (1.50, 0.34, 1.0), 'steel', decor=rivets(0.5, 4, 'brass'), top=(0.72, 0.7))
        m.blob('jewel', (0, 7.12, 0), (0.34, 0.42, 0.34), glow, seed=5, sides=5, levels=((-1, 0.2), (0, 1), (1, 0.15)))
    else:
        m.plate('hook', [(-0.10, 0.0), (0.12, 0.0), (0.16, 1.70), (0.70, 2.20), (1.30, 2.10), (1.70, 1.60), (1.56, 2.40), (0.90, 2.86), (0.10, 2.66), (-0.14, 1.90)], 0.08, 'blade', centre=(-1.46, 2.60, 0.2), turn=(0, 180, 0), decor=hatch(0, 0, 0.5, 1))
        m.blob('jewel', (-0.40, 6.72, 0), (0.30, 0.40, 0.30), glow, seed=8, sides=5, levels=((-1, 0.2), (0, 1), (1, 0.15)))
    m.loft('foot', [(0.30, 0.10), (0.56, 0.62), (0.80, 0.50)], 6, 'steel', axis='y', caps=(glow, 'steel'), decors=[None, line([(0, 0.5), (1, 0.5)], glow)])
    return m


def ring(m, key, y, r, thick, high, mat, sides=10, tilt=(0, 0, 0), decor=None, at=(0, 0, 0)):
    with m.frame(at=(at[0], y + at[1], at[2]), turn=tilt):
        for k in range(sides):
            a = 2 * math.pi * (k + 0.5) / sides
            w = 2 * math.tan(math.pi / sides) * r
            m.block(key, (math.sin(a) * r, 0, math.cos(a) * r), (w * 1.02, high, thick), mat, turn=(0, math.degrees(a), 0), decor=decor, skip=('left', 'right'), wear=0.3)


STEWARDS = {
    'Stone': ('basalt', 'limestone', 'cream', 'pearl'), 'Ember': ('basalt', 'rust', 'crimson', 'ember'), 'Tide': ('faded', 'ice', 'teal', 'arc'),
    'Gale': ('ash', 'steel', 'white', 'pearl'), 'Bloom': ('turf', 'bark', 'leaf', 'bloom'), 'Reason': ('inkwell', 'steel', 'paper', 'arc'), 'Frostbinder': ('glass', 'steel', 'ice', 'frost'),
}


def steward(kind):
    """The six that keep the garden's elements, and the Frostbinder: robed pillars with a lit heart and a halo askew."""
    shell, trim, robe, glow = STEWARDS[kind]
    m = model(kind if kind == 'Frostbinder' else 'Steward' + kind, 22.0)
    crack = cracks(2, 0.4)
    hem = both(folds(3), line([(0.0, 0.12), (1.0, 0.12)], glow), crack)
    m.loft('robe', [(0.10, 1.40), (0.60, 1.34), (2.30, 0.80), (3.00, 0.86)], 8, shell, axis='y', decors=[both(rivets(0.5, 3, 'brass')), hem, None], caps=(trim, None), mats=[trim, shell, trim], alt=2)
    m.loft('cage', [(3.00, 0.66), (4.70, 0.62)], 8, glow, axis='y', decors=[both(line([(0.0, 0.05), (1.0, 0.05)], 'bore', wide=2), line([(0.0, 0.95), (1.0, 0.95)], 'bore', wide=2))], caps=(trim, trim))
    for k in range(4):
        with m.frame(turn=(0, 45 + 90 * k, 0)):
            m.prism('rib', [(0.66, 2.90), (1.02, 3.20), (0.98, 4.50), (0.62, 4.84), (0.62, 4.60), (0.78, 4.30), (0.80, 3.40)], 0.15, shell, decor=both(crack, rivets(0.5, 2, 'brass')))
    m.loft('collar', [(4.66, 0.80), (4.94, 1.06), (5.24, 0.56)], 8, trim, axis='y', decors=[None, both(hatch(0, 0, 1, 0.4), rivets(0.4, 2, 'brass'))], caps=(trim, trim))
    face = both(rect(0.14, 0.16, 0.86, 0.62, 'bore', (2, 3)), rect(0.22, 0.30, 0.42, 0.50, glow, (0, 1), ink=False), rect(0.58, 0.30, 0.78, 0.50, glow, (0, 1), ink=False), line([(0.5, 0.62), (0.5, 0.98)]))
    m.block('head', (0, 5.70, 0.10), (1.16, 1.06, 1.00), shell, decor=dict(front=face, x=both(crack, panel(0.18, 'brass'))), top=(0.70, 0.66))
    m.block('brow', (0, 5.94, 0.50), (1.02, 0.20, 0.36), trim, turn=(14, 0, 0), decor=rivets(0.5, 4, 'brass'), top=(0.8, 0.8))
    ring(m, 'halo', 5.90, 1.50, 0.16, 0.24, trim, 12, (78, 0, 0), line([(0, 0.5), (1, 0.5)], glow), at=(0, 0, -0.62))
    # hands without arms: a cuff, a palm and three thick fingers, held out ready
    for s in (-1, 1):
        with m.frame(at=(s * 1.72, 3.55 + 0.25 * s, 0.78), turn=(-24, s * -16, s * 10), flip=s < 0):
            m.loft('cuff', [(-0.62, 0.26), (-0.50, 0.44), (-0.06, 0.34)], 7, trim, axis='y', caps=(glow, trim), decors=[None, both(rivets(0.6, 1, 'brass'), hatch(0, 0, 1, 0.4))])
            m.block('palm', (0, 0.22, 0), (0.62, 0.56, 0.34), shell, decor=both(crack, spiral(None, 1.2, 0.26)), top=(1.12, 1.0))
            for k in range(3):
                m.tube('finger', [(-0.22 + 0.22 * k, 0.46, 0.0), (-0.26 + 0.25 * k, 0.80, 0.10), (-0.24 + 0.23 * k, 1.04, 0.36)], [0.12, 0.13, 0.05], shell, 5, decor=line([(0, 0.5), (1, 0.5)], glow))
            m.tube('thumb', [(-0.30, 0.10, 0.02), (-0.56, 0.36, 0.16), (-0.50, 0.62, 0.32)], [0.12, 0.13, 0.05], shell, 5)
    if kind == 'Stone':
        for s, y, z in ((-1, 5.10, 0.0), (1, 4.90, 0.1)):
            m.blob('boulder', (s * 1.40, y, z), (0.72, 0.66, 0.66), 'limestone', seed=3, sides=6, decor=both(crack, drip('moss', 0.3, 0.15)))
        for x, h, l in ((-0.42, 1.5, 12), (0.0, 2.1, 0), (0.42, 1.3, -14)):
            m.block('menhir', (x, 6.10 + h * 0.4, -0.10), (0.40, h, 0.40), 'limestone', turn=(0, 0, l), decor=both(crack, spiral(None, 1.2, 0.3)), top=(0.7, 0.7))
    elif kind == 'Ember':
        m.loft('brazier', [(6.10, 0.40), (6.60, 0.80), (6.80, 0.70)], 8, 'iron', axis='y', decors=[grille(3, 0.2, 0.8, 'ember', True), None], caps=(None, 'ember'))
        for k, (a, h) in enumerate(((0, 1.5), (80, 1.1), (160, 1.3), (230, 0.9), (300, 1.2))):
            m.blob('flame', (math.sin(math.radians(a)) * 0.34, 6.8 + h * 0.4, math.cos(math.radians(a)) * 0.34), (0.26, h * 0.62, 0.26), 'ember', seed=2, sides=5, levels=((-1, 0.6), (-0.3, 1), (1, 0.05)))
        for s in (-1, 1):
            m.prism('fin', [(-0.5, 4.6), (0.4, 4.7), (0.2, 5.6), (-0.7, 6.4), (-0.4, 5.4)], 0.10, 'crimson', x=s * 1.12, decor=hatch(0, 0, 1, 0.6))
    elif kind == 'Tide':
        for s in (-1, 1):
            for k in range(3):
                m.prism('wave%d' % k, [(-0.3 - k * 0.24, 4.5 + k * 0.5), (0.5 - k * 0.2, 4.7 + k * 0.6), (0.7 - k * 0.2, 5.4 + k * 0.6), (0.1 - k * 0.2, 5.9 + k * 0.66), (0.24 - k * 0.2, 5.4 + k * 0.6), (-0.2 - k * 0.24, 5.0 + k * 0.5)], 0.10, 'ice', x=s * (1.10 + k * 0.22), decor=line([(0.2, 0.1), (0.8, 0.4), (0.6, 0.8)], glow))
        m.blob('drop', (0, 6.95, 0), (0.42, 0.72, 0.42), 'arc', seed=1, sides=7, levels=((-1, 0.4), (-0.3, 1), (1, 0.05)))
    elif kind == 'Gale':
        for k in range(3):
            with m.frame(at=(0, 6.70, 0), turn=(0, k * 120 + 15, 0)):
                m.prism('vane', [(0.10, -0.06), (0.10, 0.12), (1.20, 0.60), (1.70, 0.30), (1.40, 0.02)], 0.07, 'white', decor=both(line([(0.05, 0.2), (0.95, 0.5)], None), hatch(0, 0, 1, 0.4)))
        m.tube('mast', [(0, 6.0, 0), (0, 7.5, 0)], [0.14, 0.05], 'steel', 5)
        for s in (-1, 1):
            m.prism('wing', [(0.3, 4.5), (0.5, 5.0), (-0.6, 6.2), (-1.4, 6.5), (-0.7, 5.5), (-0.9, 5.4), (-0.4, 4.9)], 0.07, 'white', x=s * 1.16, decor=both(line([(0.9, 0.1), (0.1, 0.9)]), line([(0.8, 0.3), (0.3, 0.7)])))
    elif kind == 'Bloom':
        for k in range(6):
            with m.frame(at=(0, 6.05, 0), turn=(0, k * 60, 0)):
                m.prism('petal', [(0.20, 0.0), (0.50, 0.50), (1.10, 0.90), (1.44, 0.70), (0.90, 0.24), (0.40, -0.10)], 0.30, 'violet', taper=lambda z, y: 0.3 if z > 1.3 or z < 0.3 else 1.0, decor=line([(0.05, 0.1), (0.95, 0.8)], 'bloom'))
        m.blob('pollen', (0, 6.60, 0), (0.40, 0.44, 0.40), 'bloom', seed=1, sides=6)
        for s in (-1, 1):
            m.tube('root', [(s * 0.8, 4.8, 0), (s * 1.5, 4.6, 0.2), (s * 1.7, 3.6, 0.5), (s * 1.5, 2.9, 0.9)], [0.22, 0.2, 0.15, 0.03], 'bark', 5, decor=hatch(0, 0, 1, 0.5))
            m.blob('leafy', (s * 1.36, 5.0, -0.1), (0.62, 0.42, 0.56), 'leaf', seed=6, sides=6, decor=hatch(0, 0, 1, 0.5))
    elif kind == 'Reason':
        for k, (x, y, z, s, t) in enumerate(((0, 7.0, 0, 0.62, 45), (-0.7, 6.7, 0.2, 0.34, 20), (0.66, 6.9, -0.2, 0.30, 70), (0.2, 7.7, 0.1, 0.26, 10))):
            m.block('cube', (x, y, z), (s, s, s), 'paper', turn=(t, 45 - k * 15, 0), decor=both(panel(0.2, None), rect(0.35, 0.35, 0.65, 0.65, 'arc')))
        for s in (-1, 1):
            m.block('slate', (s * 1.42, 4.7, 0.25), (0.84, 1.24, 0.12), 'paper', turn=(8, s * 24, s * -8), decor=dict(z=both(*[line([(0.14, 0.15 + 0.14 * k), (0.4 + 0.08 * ((k * 5) % 6), 0.15 + 0.14 * k)]) for k in range(6)])))
    else:
        for k, (x, h, l) in enumerate(((-0.5, 1.4, 22), (-0.2, 2.0, 8), (0.2, 1.8, -8), (0.5, 1.2, -24))):
            m.block('icicle', (x, 6.1 + h * 0.45, -0.05), (0.30, h, 0.30), 'ice', turn=(0, 0, l), decor=line([(0.3, 0.1), (0.5, 0.9)], 'frost'), top=(0.1, 0.1))
        for s in (-1, 1):
            m.blob('snow', (s * 1.10, 5.0, 0), (0.60, 0.40, 0.60), 'white', seed=4, sides=6)
            m.prism('claw', [(0.2, 4.4), (0.7, 4.6), (1.3, 3.8), (1.5, 2.8), (1.0, 3.5), (0.6, 4.0)], 0.12, 'ice', x=s * 1.30, taper=lambda z, y: 0.3 if y < 3 else 1.0, decor=line([(0.1, 0.8), (0.8, 0.3)], 'frost'))
    return m


def gaze(kind):
    """PROCTOR, the Unfiling, the Forecaster and the Memory Probe: eyes, each dressed for its office."""
    shell, trim, glow = {'Proctor': ('inkwell', 'paper', 'alarm'), 'Unfiling': ('inkwell', 'steel', 'arc'), 'Forecaster': ('glass', 'steel', 'bolt'), 'MemoryProbe': ('inkwell', 'steel', 'arc')}[kind]
    m = model(kind, 22.0)
    # the mast: a cable spine that rises from a round foot
    m.loft('foot', [(0.0, 1.30), (0.22, 1.24), (0.50, 0.60)], 8, trim if trim != 'paper' else 'steel', axis='y', decors=[line([(0, 0.5), (1, 0.5)], glow), rivets(0.4, 2, 'brass')], caps=(None, 'steel'))
    m.tube('spine', [(0, 0.40, 0), (0, 1.30, -0.36), (0, 2.30, -0.30), (0, 3.00, -0.05)], [0.44, 0.34, 0.30, 0.46], 'steel', 7, decor=both(corrugate(5), hatch(0, 0, 1, 0.3)))
    ball_y = 4.60
    iris = both(eye(glow, 0.5, 0.5, 0.33, 'gunmetal'), rect(0.46, 0.30, 0.54, 0.70, 'bore', (2, 3)) if kind != 'Forecaster' else shape([(0.56, 0.72), (0.38, 0.48), (0.50, 0.48), (0.42, 0.26), (0.64, 0.54), (0.52, 0.54)], 'bore', (2, 3)))
    # the ball, and the ring of plates round the lens
    m.loft('ball', [(-1.30, 0.70), (-0.90, 1.45), (0.0, 1.95), (0.55, 1.90), (0.80, 1.50)], 10, shell, centre=(0, ball_y, 0), axis='z', decors=[None, both(cracks(1), circuit(glow, 1)), both(rivets(0.5, 2, 'brass'), hatch(0, 0, 1, 0.3)), None],
           caps=('steel', 'bore'), capdecor=(both(eye(glow, 0.5, 0.5, 0.26, 'gunmetal')), iris), alt=2)
    if kind != 'MemoryProbe':
        for s in (-1, 1):
            # lids: the brow comes down hard, the lower one sits level
            up = s > 0
            m.prism('lid%d' % s, [(0.30, ball_y + s * 1.90), (0.98, ball_y + s * 1.56), (1.12, ball_y + s * (0.86 if up else 1.10)), (0.96, ball_y + s * (0.80 if up else 1.04)), (0.70, ball_y + s * 1.30)], 1.46, shell if not up else trim,
                    decor=cracks(1), taper=lambda z, y: 0.72 if abs(y - ball_y) > 1.7 else (1.0 if z < 1.05 else 0.86), rims={1: (trim if up else shell, both(rivets(0.8, 5, 'brass'), hatch(0, 0, 1, 0.4)))})
    if kind == 'Proctor':
        # the examiner: a mortarboard, and long sheets of paper for sleeves
        m.block('cap', (0, 6.55, -0.1), (1.70, 0.60, 1.70), 'inkwell', decor=line([(0, 0.2), (1, 0.2)], 'alarm'), top=(0.9, 0.9))
        m.block('board', (0, 6.96, -0.1), (3.30, 0.16, 3.30), 'inkwell', turn=(-6, 45, 0), decor=dict(top=both(panel(0.06, None), spiral(None, 1.2, 0.2)), x=None))
        m.tube('tassel', [(0.1, 7.06, 0), (1.5, 7.10, 1.0), (1.72, 6.6, 1.24), (1.74, 5.9, 1.28)], [0.05, 0.05, 0.05, 0.12], 'alarm', 4)
        for s in (-1, 1):
            m.plate('sleeve', [(-0.60, -2.4), (-0.10, -2.7), (0.30, -2.3), (0.62, -2.6), (0.72, 0.6), (0.20, 1.0), (-0.5, 0.7)], 0.07, 'paper', centre=(s * 2.30, 4.9, -0.1), turn=(0, s * 24, s * 7),
                    decor=both(*[line([(0.16, 0.25 + 0.09 * k), (0.5 + 0.06 * ((k * 7) % 6), 0.25 + 0.09 * k)]) for k in range(7)], line([(0.60, 0.72), (0.68, 0.62), (0.88, 0.90)], 'alarm', wide=2)))
            m.block('hinge', (s * 1.98, 5.2, -0.1), (0.40, 0.60, 0.50), 'steel', decor=rivets(0.5, 2, 'brass'))
    elif kind == 'Unfiling':
        # the lens the room is deleted through: file drawers thrown open all round it
        for k in range(8):
            a = k * 45 + 22.5
            with m.frame(at=(0, ball_y, -0.2), turn=(0, 0, a)):
                far = 2.16 + 0.16 * (k % 3)
                m.block('drawer', (far, 0, 0), (1.10, 0.62, 0.80), 'steel' if k % 2 else 'inkwell', decor=dict(right=both(panel(0.14, None), rect(0.35, 0.55, 0.65, 0.8, 'paper'), rect(0.4, 0.2, 0.6, 0.36, 'brass')), z=both(line([(0.0, 0.5), (0.9, 0.5)], glow))), mats=dict(right='steel'))
                if k % 2 == 0:
                    m.block('file', (far + 0.35, 0.42, 0), (0.50, 0.46, 0.05), 'paper', turn=(0, 0, 14), decor=line([(0.15, 0.6), (0.7, 0.6)]))
    elif kind == 'Forecaster':
        for k in range(5):
            a = math.radians(k * 72 + 36)
            m.blob('cloud', (math.sin(a) * 1.3, 2.75, math.cos(a) * 1.1 - 0.1), (0.80, 0.50, 0.70), 'white', seed=k % 2 + 3, sides=6, decor=hatch(0, 0, 1, 0.4, 4))
        for s in (-1, 1):
            m.plate('bolt%d' % s, [(0.0, 0.0), (0.50, 0.9), (0.24, 0.9), (0.80, 2.0), (0.16, 1.16), (0.44, 1.16), (-0.10, 0.4)], 0.09, 'bolt', centre=(s * 1.95, 5.0, 0), turn=(0, 0, s * -26))
        m.tube('rod', [(0, 6.4, -0.1), (0, 8.0, -0.1)], [0.10, 0.06], 'steel', 5)
        m.plate('cock', [(-0.9, 0.0), (-0.7, 0.5), (-0.3, 0.16), (0.5, 0.16), (0.5, 0.36), (1.0, 0.06), (0.5, -0.24), (0.5, -0.06)], 0.05, 'brass', centre=(0, 7.7, -0.1), turn=(0, 30, 0))
    else:
        for k in range(3):
            with m.frame(at=(0, ball_y, 0), turn=(0, 0, k * 120 + 90)):
                m.prism('prong', [(-0.9, 1.5), (0.2, 1.8), (0.8, 2.5), (2.0, 2.2), (2.5, 1.3), (1.9, 1.7), (1.0, 1.9), (0.7, 1.5)], 0.16, 'steel', decor=both(rivets(0.6, 3, 'brass'), line([(0.2, 0.3), (0.7, 0.8)], glow)), taper=lambda z, y: 0.4 if z > 2.4 else 1.0)
        for s in (-1, 1):
            m.loft('reel', [(-0.14, 0.70), (0.14, 0.70)], 8, 'gunmetal', centre=(s * 1.95, ball_y + 0.5, -0.6), axis='x', caps=('steel', 'steel'), capdecor=(spiral('arc', 1.4, 0.3),) * 2)
    return m


def filing_pillar():
    """A column of file drawers with its arms full: one of the four that hold the Unfiling's room together."""
    m = model('FilingPillar')
    for k in range(5):
        lean = (-2, 3, -1, 4, -3)[k]
        m.block('stack%d' % (k % 2), (0.03 * lean, 0.26 + k * 0.48, 0), (1.00 - k * 0.04, 0.46, 0.92 - k * 0.04), 'paper' if k % 2 else 'steel', turn=(0, lean * 4, lean),
                decor=dict(z=both(panel(0.12, None), rect(0.34, 0.52, 0.66, 0.80, 'cream'), rect(0.42, 0.18, 0.58, 0.36, 'brass')), x=hatch(0, 0, 1, 0.5)))
    m.block('open', (0.02, 1.22, 0.56), (0.80, 0.34, 0.60), 'steel', decor=dict(front=both(panel(0.12, None), rect(0.34, 0.5, 0.66, 0.8, 'cream'))), mats=dict(top='alarm'))
    m.block('head', (0, 2.62, 0.02), (0.72, 0.44, 0.66), 'inkwell', turn=(0, 0, -5), decor=dict(front=both(rect(0.1, 0.2, 0.9, 0.7, 'bore', (2, 3)), line([(0.28, 0.44), (0.42, 0.28), (0.74, 0.62)], 'alarm', wide=2))), top=(0.8, 0.8))
    for s in (-1, 1):
        m.tube('arm', [(s * 0.46, 1.9, 0), (s * 0.86, 1.6, 0.16), (s * 0.80, 1.16, 0.44)], [0.09, 0.08, 0.10], 'steel', 5)
        m.block('sheaf', (s * 0.80, 1.06, 0.56), (0.40, 0.10, 0.52), 'paper', turn=(12, s * 14, 0), decor=corrugate(3, False))
    return m


# =====================================================================================
# hounds, crawlers and other things that run
# =====================================================================================

def hound(name, hide, bone, claw, glow, grow=None, high=1.0, long=1.0, horns=0, spines=0, jaw='wolf', tail=True, bulk=1.0, hurtle=False):
    """Four legs, a wedge of a head and a back that carries whatever its hall grew on it. About 1 m at the shoulder."""
    m = model(name)
    crack = cracks(1, 0.4)
    top = both(crack, drip(grow, 0.4, 0.14) if grow else hatch(0, 0, 1, 0.3), line([(0.12, 0.40), (0.5, 0.40), (0.62, 0.62), (0.90, 0.62)], glow))
    L, H = long, high
    body = [(-0.74 * L, 0.52 * H), (-0.80 * L, 0.80 * H), (-0.40 * L, 0.92 * H), (0.12 * L, 1.10 * H), (0.52 * L, 0.98 * H), (0.60 * L, 0.66 * H), (0.30 * L, 0.42 * H), (-0.30 * L, 0.50 * H)]
    m.prism('body', body, 0.30 * bulk, hide, rim=hide, decor=top, taper=lambda z, y: (0.62 if y > 1.0 * H or y < 0.46 * H else 1.0) * (1.12 if z > 0 else 0.86), rims={2: (hide, both(drip(grow, 0.3, 0.4) if grow else None, line([(0.0, 0.5), (1.0, 0.5)], glow))), 3: (hide, both(drip(grow, 0.3, 0.4) if grow else None))})
    # the head, low and forward
    z0, y0 = 0.56 * L, 0.80 * H
    skull = [(z0 - 0.06, y0 - 0.14), (z0 - 0.04, y0 + 0.24), (z0 + 0.22, y0 + 0.24), (z0 + 0.58, y0 + 0.02), (z0 + 0.56, y0 - 0.10), (z0 + 0.20, y0 - 0.12)]
    m.prism('skull', skull, 0.19 * bulk, bone, decor=both(shape([(0.26, 0.62), (0.56, 0.52), (0.50, 0.40), (0.28, 0.46)], glow, (0, 1), ink=True), crack), taper=lambda z, y: 0.55 if z > z0 + 0.5 else 1.0, rims={2: (bone, line([(0.1, 0.5), (0.9, 0.5)]))})
    if jaw == 'wolf':
        m.prism('jaw', [(z0 + 0.02, y0 - 0.14), (z0 + 0.50, y0 - 0.16), (z0 + 0.48, y0 - 0.24), (z0 + 0.10, y0 - 0.30)], 0.14 * bulk, claw, taper=lambda z, y: 0.6 if z > z0 + 0.4 else 1.0)
    else:
        for s in (-1, 1):
            m.prism('mandible', [(z0 + 0.30, y0 - 0.16), (z0 + 0.34, y0 + 0.02), (z0 + 0.74, y0 + 0.10), (z0 + 1.02, y0 - 0.14), (z0 + 0.72, y0 - 0.04)], 0.05, claw, move=lambda v, s=s: (s * (0.10 + 0.55 * math.sin(max(0, v[2] - z0 - 0.3) * 3.4)) + v[0], v[1], v[2]))
    for s in (-1, 1):
        # front legs planted, back legs coiled
        m.prism('foreleg', [(0.28 * L, 0.94 * H), (0.52 * L, 0.86 * H), (0.48 * L, 0.48 * H), (0.40 * L, 0.10), (0.64 * L, 0.0), (0.26 * L, 0.0), (0.28 * L, 0.46 * H)], 0.10 * bulk, hide, x=s * 0.38 * bulk, decor=both(crack, rect(0.3, 0.36, 0.7, 0.5, bone)))
        m.prism('hindleg', [(-0.72 * L, 0.90 * H), (-0.36 * L, 0.84 * H), (-0.40 * L, 0.44 * H), (-0.70 * L, 0.30 * H), (-0.56 * L, 0.10), (-0.36 * L, 0.0), (-0.70 * L, 0.0), (-0.88 * L, 0.34 * H), (-0.62 * L, 0.52 * H)], 0.11 * bulk, hide, x=s * 0.34 * bulk, decor=both(crack, rect(0.3, 0.3, 0.6, 0.42, bone)))
        for h in range(horns):
            m.prism('horn%d' % h, [(z0 + 0.02 - h * 0.1, y0 + 0.18), (z0 + 0.18 - h * 0.1, y0 + 0.20), (z0 - 0.02 - h * 0.14, y0 + 0.46), (z0 - 0.34 - h * 0.16, y0 + 0.60 + h * 0.1), (z0 - 0.18 - h * 0.14, y0 + 0.40)], 0.045, claw, move=lambda v, s=s: (s * (0.14 * bulk + 0.22 * max(0, v[1] - y0 - 0.18)) + v[0], v[1], v[2]))
    for k in range(spines):
        t = k / max(1, spines - 1)
        z = (0.36 - 0.96 * t) * L
        h = (0.34 + 0.26 * math.sin(t * 3.14)) * H
        m.prism('spine', [(z - 0.12, 0.90 * H), (z + 0.12, 0.96 * H), (z - 0.14, 0.96 * H + h)], 0.05, claw, taper=lambda zz, y: 0.3 if y > 1.1 * H else 1.0)
    if tail:
        m.tube('tail', [(0, 0.78 * H, -0.74 * L), (0, 0.96 * H, -1.06 * L), (0, 0.84 * H, -1.40 * L)], [0.10, 0.08, 0.02], hide, 5)
    return m


def seed_hound():
    m = hound('SeedHound', 'bark', 'leaf', 'timber', 'bloom', 'leaf', horns=0, spines=0)
    # a seed head on its back, ready to burst
    m.blob('pod', (0, 1.22, -0.16), (0.30, 0.30, 0.36), 'leaf', seed=5, sides=6, decor=line([(0.5, 0.1), (0.5, 0.9)], 'bloom'))
    for s in (-1, 1):
        m.prism('ear', [(0.52, 1.0), (0.66, 1.02), (0.44, 1.36), (0.30, 1.30)], 0.03, 'leaf', x=s * 0.14)
    return m


def dune_stalker():
    return hound('DuneStalker', 'sand', 'limestone', 'steel', 'mirage', None, high=0.86, long=1.1, spines=5, jaw='wolf')


def rot_mauler():
    m = hound('RotMauler', 'rot', 'paper', 'plum', 'shade', None, horns=1, spines=0, bulk=1.1)
    for x, y, z, r in ((0.16, 1.12, 0.10, 0.20), (-0.18, 1.04, -0.24, 0.24), (0.10, 0.98, -0.52, 0.15)):
        m.blob('boil', (x, y, z), (r, r * 0.9, r), 'shade', seed=3, sides=6, wear=0)
    return m


def rot_ravager():
    # the bodies of the elites were the Pruner's frame at 1.3: this one runs on all fours and is as tall
    m = hound('RotRavager', 'rot', 'paper', 'plum', 'shade', 'plum', high=1.45, long=1.25, horns=2, spines=5, bulk=1.5)
    return m


def crawler(name, shell, trim, glow, kind):
    """The little ones: a parasite that hops, a clerk's index on legs, a devourer that is mostly mouth."""
    m = model(name)
    if kind == 'parasite':
        m.blob('body', (0, 0.62, -0.10), (0.52, 0.42, 0.60), shell, seed=7, sides=7, decor=both(cracks(1), line([(0.5, 0.0), (0.4, 0.6)], glow)))
        m.blob('sac', (0, 1.00, -0.34), (0.36, 0.34, 0.40), glow, seed=2, sides=6, wear=0)
        mouth = both(eye(glow, 0.5, 0.62, 0.20, 'bore'), rect(0.2, 0.12, 0.8, 0.36, 'bore', (2, 3)), *[shape([(0.24 + 0.14 * k, 0.36), (0.36 + 0.14 * k, 0.36), (0.30 + 0.14 * k, 0.18)], 'cream', (0,), False) for k in range(4)])
        m.block('face', (0, 0.62, 0.44), (0.62, 0.50, 0.24), shell, turn=(-10, 0, 0), decor=dict(front=mouth), top=(0.8, 0.7))
        legs = 6
    elif kind == 'indexer':
        m.block('case', (0, 0.72, 0), (0.62, 0.50, 0.94), shell, decor=dict(z=both(panel(0.12, None), eye(glow, 0.5, 0.52, 0.28, 'steel')), x=both(panel(0.1, None), rivets(0.5, 4, 'brass'))), top=(0.94, 0.96))
        # the cards it carries, some of them already filed wrongly
        for k in range(5):
            m.block('card%d' % (k % 2), (0.02 * (k % 2), 1.08 + 0.03 * (k % 3), -0.34 + k * 0.17), (0.50, 0.32, 0.03), 'paper' if k != 3 else 'scarlet', turn=(-8 + 3 * k, 0, (k % 3 - 1) * 5), decor=dict(z=both(line([(0.15, 0.7), (0.7, 0.7)]), line([(0.15, 0.45), (0.85, 0.45)]))))
        m.plate('stamp', [(-0.08, 0), (0.08, 0), (0.05, 0.3), (0.14, 0.42), (-0.14, 0.42), (-0.05, 0.3)], 0.07, 'timber', centre=(0.44, 0.80, 0.30), turn=(0, 0, -20))
        legs = 6
    else:
        jaw = both(grille(5, 0.1, 0.9, 'arc'), *[shape([(0.04 + 0.16 * k, 1.0), (0.18 + 0.16 * k, 1.0), (0.11 + 0.16 * k, 0.55)], 'white', (0, 1)) for k in range(6)])
        m.prism('upper', [(-0.70, 0.62), (-0.62, 1.10), (0.10, 1.34), (0.66, 1.10), (0.84, 0.76), (0.30, 0.84)], 0.46, shell, decor=both(circuit(glow, 2), eye(glow, 0.72, 0.62, 0.16, 'steel')), taper=lambda z, y: 0.7 if y > 1.2 or z > 0.8 else 1.0, rims={2: (shell, circuit(glow, 3)), 3: (shell, both(eye(glow, 0.5, 0.26, 0.20, 'steel'), eye(glow, 0.5, 0.74, 0.20, 'steel'))), 4: ('bore', jaw)})
        m.prism('lower', [(-0.70, 0.60), (0.20, 0.66), (0.80, 0.50), (0.60, 0.32), (-0.50, 0.30)], 0.40, 'steel', decor=both(rivets(0.3, 5, 'brass')), rims={1: ('bore', jaw)}, taper=lambda z, y: 0.8 if z > 0.7 else 1.0)
        legs = 4
    for k in range(legs):
        s = -1 if k % 2 else 1
        z = 0.42 - (k // 2) * (0.84 / max(1, legs // 2 - 1))
        with m.frame(at=(0, 0, z), turn=(0, s * (24 - 24 * (k // 2)), 0), flip=s < 0):
            m.plate('leg', [(0.24, 0.52), (0.28, 0.66), (0.66, 0.84), (0.78, 0.74), (0.92, 0.0), (0.66, 0.64)], 0.05, trim, decor=rivets(0.7, 2, 'brass'))
    return m


def bloom_essence():
    """A seed of light in a cup of leaves, drifting. It is the only soft thing in the raid, and it is not on your side."""
    m = model('BloomEssence')
    m.blob('heart', (0, 1.06, 0), (0.30, 0.38, 0.30), 'bloom', seed=1, sides=7, levels=((-1, 0.4), (-0.2, 1), (0.5, 0.7), (1, 0.1)))
    for k in range(5):
        with m.frame(at=(0, 0.74, 0), turn=(0, k * 72, 0)):
            m.prism('sepal', [(0.10, -0.10), (0.22, 0.10), (0.52, 0.30), (0.62, 0.72), (0.70, 0.34), (0.50, -0.02)], 0.15, 'leaf', taper=lambda z, y: 0.3 if y > 0.6 or z < 0.15 else 1.0, decor=line([(0.1, 0.2), (0.9, 0.7)], 'bloom'))
    m.tube('stalk', [(0, 0.78, 0), (0.05, 0.40, -0.05), (-0.04, 0.14, 0.02)], [0.11, 0.06, 0.02], 'bark', 5)
    m.block('mask', (0, 1.08, 0.31), (0.36, 0.34, 0.08), 'timber', decor=dict(front=both(rect(0.16, 0.42, 0.40, 0.66, 'bloom'), rect(0.60, 0.42, 0.84, 0.66, 'bloom'))), top=(1.1, 1), wide=(0.6, 1))
    for s in (-1, 1):
        m.prism('wing', [(-0.10, 1.10), (0.02, 1.30), (-0.44, 1.66), (-0.70, 1.52), (-0.40, 1.24)], 0.02, 'leaf', move=lambda v, s=s: (s * (0.24 + 0.7 * max(0, 0.02 - v[2])) + v[0], v[1], v[2]), decor=line([(0.9, 0.2), (0.1, 0.8)]))
    return m


def sand_reaper():
    """An antlion the size of a cart, plated like a dry well: wide jaws first."""
    m = hound('SandReaper', 'sand', 'limestone', 'steel', 'mirage', None, high=1.0, long=1.2, spines=0, jaw='mandible', tail=False, bulk=1.5)
    m.blob('abdomen', (0, 0.84, -1.10), (0.56, 0.48, 0.66), 'sand', seed=6, sides=7, decor=both(cracks(1), line([(0, 0.5), (1, 0.5)])))
    for k in range(3):
        m.block('plate', (0, 1.16 + 0.10 * (1 - abs(k - 1)), 0.34 - 0.42 * k), (0.86 - 0.08 * k, 0.12, 0.40), 'limestone', turn=(-12 + 10 * k, 0, 0), decor=both(cracks(1), rivets(0.5, 3, 'brass')), top=(0.8, 0.8))
    for s in (-1, 1):
        with m.frame(at=(0, 0, 0.0), flip=s < 0):
            m.plate('side', [(0.40, 0.70), (0.46, 0.90), (1.00, 1.14), (1.14, 1.00), (1.40, 0.0), (1.02, 0.86)], 0.07, 'sand', decor=rect(0.3, 0.6, 0.6, 0.8, 'limestone'))
    return m


# =====================================================================================
# the raid's walkers
# =====================================================================================

def boulder():
    """An avalanche that stands up: ice and packed snow round a frozen heart. Its body was the Pruner's at 1.3."""
    m = model('FrostBoulder')
    ice = both(cracks(2, 0.5), line([(0.2, 0.1), (0.5, 0.5), (0.4, 0.9)], 'frost'))
    m.blob('mass', (0, 1.50, 0), (0.86, 0.80, 0.72), 'ice', seed=11, sides=7, decor=ice, mats=['ice', 'ice', 'white'])
    m.blob('hips', (0, 0.72, 0), (0.50, 0.34, 0.44), 'glass', seed=4, sides=6, decor=cracks(1))
    m.block('heart', (0, 1.44, 0.62), (0.56, 0.52, 0.22), 'glass', decor=dict(front=eye('frost', 0.5, 0.5, 0.32, 'steel')), top=(0.8, 0.8))
    m.blob('head', (0, 2.26, 0.22), (0.34, 0.26, 0.32), 'white', seed=2, sides=6)
    m.block('brow', (0, 2.24, 0.46), (0.50, 0.26, 0.16), 'glass', decor=dict(front=both(rect(0.1, 0.1, 0.9, 0.6, 'bore', (2, 3)), rect(0.18, 0.22, 0.42, 0.5, 'frost', ink=False), rect(0.58, 0.22, 0.82, 0.5, 'frost', ink=False))))
    for s in (-1, 1):
        m.blob('shoulder', (s * 0.92, 1.96, 0), (0.44, 0.40, 0.42), 'white', seed=8, sides=6, decor=hatch(0, 0, 1, 0.4))
        m.tube('arm', [(s * 0.98, 1.80, 0), (s * 1.10, 1.24, 0.16)], [0.20, 0.24], 'glass', 6, decor=cracks(1))
        m.blob('fist', (s * 1.08, 0.86, 0.32), (0.38, 0.42, 0.40), 'ice', seed=5, sides=6, decor=ice)
        m.blob('leg', (s * 0.40, 0.30, 0.04), (0.30, 0.36, 0.34), 'glass', seed=9, sides=6, decor=cracks(1))
        for k in range(2):
            m.block('spike', (s * (0.80 + 0.24 * k), 2.44 - 0.2 * k, -0.08), (0.20, 0.72 - 0.16 * k, 0.20), 'ice', turn=(-12, 0, s * -(14 + 22 * k)), decor=line([(0.4, 0.1), (0.5, 0.9)], 'frost'), top=(0.1, 0.1))
    return m


def redactor(grand=False):
    """An editor in black: a hood, a burnt robe, and a bar of ink as long as it is tall to strike things out with."""
    m = model('GrandRedactor' if grand else 'Redactor')
    robe, trim, glow = ('inkwell', 'paper', 'alarm') if grand else ('basalt', 'iron', 'ember')
    burnt = both(folds(4), line([(0, 0.06), (1, 0.06)], glow), rect(0.1, 0.5, 0.7, 0.62, 'bore', (3,), ink=False), rect(0.3, 0.3, 0.9, 0.4, 'bore', (3,), ink=False))
    m.loft('robe', [(0.0, 0.62), (0.34, 0.54), (1.10, 0.34), (1.56, 0.50), (1.74, 0.24)], 8, robe, axis='y', squash=(1.0, 0.8), decors=[burnt, burnt, both(folds(2), hatch(0, 0, 1, 0.5)), None], alt=2, caps=(None, robe))
    m.block('sash', (0, 1.12, 0), (0.80, 0.16, 0.64), trim, turn=(0, 0, -6), decor=both(rivets(0.5, 4, 'brass')))
    m.prism('hood', [(-0.36, 1.62), (-0.42, 2.02), (-0.14, 2.32), (0.20, 2.26), (0.42, 2.02), (0.28, 1.68)], 0.27, robe, decor=both(folds(2), hatch(0, 0, 0.5, 1)), taper=lambda z, y: 0.7 if y > 2.2 else 1.0, rims={3: (robe, None), 4: ('bore', both(shape([(0.24, 0.12), (0.30, 0.42), (0.52, 0.38), (0.46, 0.14)], glow, (0, 1), False), shape([(0.24, 0.88), (0.30, 0.58), (0.52, 0.62), (0.46, 0.86)], glow, (0, 1), False)))})
    for s in (-1, 1):
        m.prism('pauldron', [(-0.34, 1.44), (-0.30, 1.74), (0.16, 1.84), (0.40, 1.60), (0.26, 1.38)], 0.16, trim, x=s * 0.56, decor=both(cracks(1), panel(0.16, 'brass')))
        m.tube('sleeve', [(s * 0.60, 1.58, 0.04), (s * 0.70, 1.22, 0.16), (s * 0.44, 1.10, 0.52)], [0.16, 0.19, 0.22], robe, 6, decor=folds(2))
        m.block('hand', (s * 0.36, 1.12, 0.64), (0.18, 0.18, 0.20), 'steel', decor=grille(3, 0.1, 0.9, upright=True))
    # the bar
    with m.frame(at=(0, 1.13, 0.66), turn=(0, 0, 14)):
        m.block('bar', (0.62, 0, 0), (2.20, 0.13, 0.13), 'gunmetal', decor=rivets(0.5, 6, 'brass'))
        m.block('bar_end', (1.44, 0, 0), (0.90, 0.44, 0.20), 'bore', decor=both(line([(0.05, 0.12), (0.95, 0.12)], glow, wide=2), hatch(0, 0.5, 1, 1)))
        m.loft('pommel', [(-0.62, 0.05), (-0.50, 0.14), (-0.40, 0.08)], 6, 'brass', axis='x', caps=('brass', None))
    if grand:
        # the author of the redactions wears the pages
        for s in (-1, 1):
            m.plate('wing', [(0, 0), (0.24, 0.16), (0.70, 0.86), (0.56, 0.90), (0.74, 1.22), (0.40, 1.02), (0.44, 1.30), (0.02, 0.70)], 0.03, 'paper', centre=(s * 0.40, 1.60, -0.30), turn=(0, 0 if s > 0 else 180, 0), decor=both(*[line([(0.15 + 0.05 * k, 0.2 + 0.1 * k), (0.5 + 0.05 * k, 0.3 + 0.1 * k)], None, 2) for k in range(6)]))
        m.loft('crown', [(2.24, 0.24), (2.44, 0.32)], 6, 'brass', centre=(0, 0, 0.0), axis='y', caps=(None, 'bore'), decors=[rivets(0.3, 1, 'steel')])
        for k in range(6):
            a = math.radians(60 * k + 30)
            m.block('point', (math.cos(a) * 0.28, 2.52, math.sin(a) * 0.28), (0.12, 0.26, 0.10), 'brass', turn=(0, -60 * k + 60, 0), top=(0.1, 0.4))
    return m


def tilt_construct():
    """A thing built from every view of itself at once: blocks that do not agree which way is up."""
    m = model('TiltConstruct')
    face = both(panel(0.12, None), circuit('alarm', 2))
    m.block('low', (0.06, 0.52, 0), (0.86, 0.70, 0.72), 'inkwell', turn=(0, 20, 12), decor=face)
    m.block('mid', (-0.08, 1.22, 0.04), (1.00, 0.72, 0.80), 'paper', turn=(8, -14, -16), decor=both(blocks(2, 2), spiral(None, 1.5, 0.3)))
    m.block('high', (0.10, 1.92, 0), (0.74, 0.62, 0.66), 'inkwell', turn=(-8, 26, 14), decor=dict(front=eye('alarm', 0.5, 0.5, 0.32, 'steel'), x=face, back=face))
    for s, y, t in ((-1, 1.60, 30), (1, 1.30, -24)):
        m.block('arm', (s * 0.78, y, 0.16), (0.30, 0.30, 0.96), 'steel', turn=(t, s * 10, 0), decor=both(rivets(0.5, 4, 'brass'), hatch(0, 0, 1, 0.3)))
        m.block('hand', (s * 0.82, y - math.sin(math.radians(t)) * 0.60, 0.72), (0.44, 0.44, 0.40), 'paper', turn=(t, 30, s * 18), decor=panel(0.2, None))
    for k, (x, y, z, r) in enumerate(((-0.62, 2.30, -0.1, 0.24), (0.66, 2.36, 0.2, 0.18), (0.0, 2.66, 0.0, 0.26))):
        m.block('stray', (x, y, z), (r, r, r), 'inkwell' if k % 2 else 'paper', turn=(30 * k, 45, 20), decor=line([(0.2, 0.5), (0.8, 0.5)], 'alarm'))
    m.block('foot', (0.40, 0.12, 0.10), (0.40, 0.24, 0.56), 'steel', turn=(0, 20, 0), decor=rivets(0.5, 3, 'brass'))
    m.block('foot', (-0.34, 0.12, -0.06), (0.40, 0.24, 0.56), 'steel', turn=(0, -16, 0), decor=rivets(0.5, 3, 'brass'))
    return m


def holo_hand():
    """PROCTOR's own hand, projected: an open palm on a lit cuff, taller than a player, that says stop and means it."""
    m = model('HoloHand')
    lit = both(line([(0, 0.25), (1, 0.25)], 'alarm'), line([(0, 0.75), (1, 0.75)], 'alarm'))
    m.loft('beam', [(0.04, 0.10), (0.30, 0.34)], 8, 'alarm', axis='y', caps=(None, 'steel'))
    m.loft('cuff', [(0.30, 0.42), (0.52, 0.56), (0.86, 0.44)], 8, 'steel', axis='y', squash=(1.05, 0.72), decors=[rivets(0.5, 2, 'brass'), lit], caps=('alarm', 'steel'))
    m.block('palm', (0, 1.28, 0), (1.06, 0.92, 0.42), 'inkwell', decor=dict(front=both(panel(0.10, None), eye('alarm', 0.5, 0.46, 0.30, 'steel')), back=both(panel(0.10, None), spiral('alarm', 1.6, 0.3)), x=circuit('alarm', 1)), top=(1.12, 1.0), wide=(0.80, 0.9))
    for k, (x, tall, lean) in enumerate(((-0.45, 0.62, -9), (-0.15, 0.84, -3), (0.16, 0.90, 3), (0.46, 0.76, 10))):
        with m.frame(at=(x, 1.72, 0), turn=(8, 0, -lean)):
            m.block('knuckle', (0, 0.05, 0), (0.29, 0.20, 0.38), 'steel', decor=rivets(0.5, 2, 'brass'))
            m.block('bone%d' % k, (0, 0.14 + tall * 0.30, 0.01), (0.26, tall * 0.54, 0.30), 'inkwell', decor=lit, top=(0.94, 0.94))
            m.block('tip%d' % k, (0, 0.14 + tall * 0.76, 0.09), (0.24, tall * 0.42, 0.26), 'inkwell', turn=(26, 0, 0), decor=dict(front=rect(0.2, 0.3, 0.8, 0.9, 'alarm'), x=lit), top=(0.72, 0.70))
    with m.frame(at=(-0.52, 1.10, 0.06), turn=(10, -20, 52)):
        m.block('thumb', (0, 0.26, 0), (0.30, 0.50, 0.32), 'inkwell', decor=lit, top=(0.94, 0.94))
        m.block('thumbtip', (0.02, 0.64, 0.06), (0.26, 0.36, 0.28), 'inkwell', turn=(20, 0, -20), decor=lit, top=(0.7, 0.7))
    return m


def wellkeeper():
    """The keeper of a dry well: a stone kerb it still wears round its waist, a bucket arm, and a face of cracked glaze."""
    m = biped(model('Wellkeeper'), 'sand', 'bronze', 'blade', 'mirage', None, wide=1.04, head='none', arms='claws', plate='limestone')
    m.loft('kerb', [(0.78, 0.60), (1.02, 0.70), (1.06, 0.54)], 10, 'limestone', axis='y', decors=[both(blocks(2, 1), cracks(1)), None], caps=('limestone', None))
    face = both(rect(0.10, 0.14, 0.90, 0.60, 'bore', (2, 3)), eye('mirage', 0.5, 0.40, 0.22, 'bronze'), cracks(2, 0.4))
    m.block('head', (0, 1.84, 0.08), (0.52, 0.46, 0.44), 'limestone', decor=dict(front=face, x=cracks(2)), top=(0.72, 0.8), wide=(0.86, 1))
    # the well's roof, for a hat, with its winding gear
    for s in (-1, 1):
        m.block('roof', (s * 0.30, 2.24, 0.0), (0.72, 0.08, 0.86), 'timber', turn=(0, 0, s * -34), decor=dict(top=planks(4), x=None))
    m.tube('axle', [(-0.52, 2.12, 0), (0.52, 2.12, 0)], 0.05, 'bronze', 5)
    m.tube('rope', [(0.40, 2.12, 0.02), (0.72, 1.90, 0.24), (0.74, 1.50, 0.40)], 0.03, 'canvas', 4)
    m.loft('bucket', [(1.22, 0.13), (1.46, 0.18)], 7, 'timber', centre=(0.76, 0, 0.42), axis='y', decors=[both(planks(2, True, False), bands('bronze', (0.55, 0.8), upright=True))], caps=('timber', 'mirage'))
    m.plate('cloak', [(-0.56, 0.0), (-0.20, 0.10), (0.10, -0.06), (0.44, 0.08), (0.62, 1.10), (0.40, 1.60), (-0.40, 1.60), (-0.62, 1.0)], 0.05, 'canvas', centre=(0, 0.16, -0.46), turn=(8, 0, 0), decor=both(folds(5), cracks(1)))
    return m


def brood_matron():
    """The mother of the hounds: a heavier frame, bark for hide, seed pods along her flanks."""
    m = hound('BroodMatron', 'bark', 'leaf', 'timber', 'shade', 'moss', high=1.36, long=1.25, horns=2, spines=0, bulk=1.7)
    for s in (-1, 1):
        for k, (z, y, r) in enumerate(((0.30, 1.22, 0.24), (-0.20, 1.10, 0.30), (-0.68, 1.00, 0.24))):
            m.blob('pod', (s * 0.52, y, z), (r * 0.8, r, r * 1.1), 'leaf', seed=5 + k, sides=6, decor=line([(0.5, 0.05), (0.5, 0.95)], 'shade'))
    m.blob('bloom', (0, 1.66, -0.10), (0.44, 0.24, 0.50), 'violet', seed=3, sides=7, levels=((-1, 0.5), (0.3, 1.0), (1, 0.6)), decor=line([(0.5, 0.2), (0.5, 0.9)], 'shade'))
    return m


def rootrot():
    """What the rot made of a hall's tallest thing: a stooped tree with hands. Its frame was the Pruner's at 2.8."""
    m = model('Rootrot', 9.0)
    skin = both(hatch(0, 0, 1, 0.5), cracks(2, 0.5), line([(0.1, 0.2), (0.4, 0.45), (0.3, 0.8)], 'shade'))
    for s in (-1, 1):
        m.tube('leg', [(s * 0.20, 0.92, -0.10), (s * 0.44, 0.60, 0.06), (s * 0.36, 0.20, -0.04)], [0.20, 0.19, 0.15], 'bark', 6, decor=skin)
        for k, (dx, dz) in enumerate(((0.30, 0.34), (0.0, 0.46), (-0.26, 0.30), (0.10, -0.36))):
            m.tube('toe', [(s * 0.36, 0.22, -0.02), (s * (0.36 + dx * 0.6), 0.12, dz * 0.6), (s * (0.36 + dx), 0.0, dz)], [0.12, 0.08, 0.02], 'bark', 5, caps=False)
    m.tube('trunk', [(0, 0.80, -0.14), (0, 1.16, -0.20), (0, 1.52, -0.02), (0, 1.70, 0.24)], [0.30, 0.40, 0.48, 0.30], 'rot', 9, decor=skin)
    m.blob('hump', (0, 1.72, -0.24), (0.56, 0.34, 0.46), 'plum', seed=9, sides=8, decor=both(cracks(1), drip('leaf', 0.4, 0.1)))
    # a hollow in its chest where the seed core was
    m.block('hollow', (0, 1.30, 0.32), (0.46, 0.54, 0.20), 'bark', turn=(-16, 0, 0), decor=dict(front=both(shape([(0.2, 0.1), (0.8, 0.1), (0.92, 0.55), (0.6, 0.95), (0.3, 0.9), (0.08, 0.5)], 'bore', (2, 3)), eye('shade', 0.5, 0.48, 0.26, 'plum'))), top=(1.1, 0.8))
    face = both(shape([(0.08, 0.50), (0.44, 0.40), (0.40, 0.62)], 'shade', (0, 1)), shape([(0.92, 0.50), (0.56, 0.40), (0.60, 0.62)], 'shade', (0, 1)), shape([(0.14, 0.30), (0.86, 0.30), (0.74, 0.06), (0.60, 0.20), (0.50, 0.04), (0.40, 0.20), (0.26, 0.06)], 'bore', (2, 3)))
    m.block('head', (0, 1.74, 0.50), (0.44, 0.46, 0.34), 'bark', turn=(14, 0, 0), decor=dict(front=face, x=skin), top=(1.16, 1.0), wide=(0.7, 0.8))
    for s in (-1, 1):
        m.tube('antler', [(s * 0.18, 1.92, 0.44), (s * 0.42, 2.24, 0.36), (s * 0.40, 2.56, 0.20)], [0.07, 0.05, 0.01], 'bark', 5, caps=False)
        m.tube('tine', [(s * 0.40, 2.20, 0.36), (s * 0.68, 2.36, 0.46), (s * 0.80, 2.60, 0.44)], [0.05, 0.035, 0.01], 'bark', 4, caps=False)
        m.blob('leaves', (s * 0.56, 2.36, 0.22), (0.20, 0.14, 0.18), 'plum', seed=4, sides=5)
        big = 1.25 if s > 0 else 0.9
        m.blob('shoulder%d' % s, (s * 0.64, 1.66, 0.0), (0.26 * big, 0.26 * big, 0.28 * big), 'rot', seed=6, sides=7, decor=skin)
        m.tube('arm%d' % s, [(s * 0.68, 1.60, 0.02), (s * 0.96, 1.14, 0.16), (s * 0.90, 0.66, 0.50)], [0.16 * big, 0.17 * big, 0.21 * big], 'bark', 7, decor=skin)
        for k, (dx, dy, dz) in enumerate(((-0.20, -0.30, 0.34), (0.04, -0.36, 0.42), (0.26, -0.30, 0.30), (-0.26 * s, -0.10, 0.36))):
            m.tube('talon', [(s * 0.90, 0.60, 0.54), (s * 0.90 + dx * 0.6, 0.52 + dy * 0.4, 0.54 + dz * 0.8), (s * 0.90 + dx, 0.56 + dy, 0.54 + dz)], [0.10, 0.08, 0.01], 'plum', 4, caps=False)
    for x, y, z, r in ((0.30, 1.96, -0.34, 0.17), (-0.26, 2.00, -0.20, 0.22), (0.02, 1.92, -0.60, 0.15), (-0.50, 1.40, -0.38, 0.14)):
        m.loft('stem', [(y - r, r * 0.35), (y, r * 0.30)], 5, 'paper', centre=(x, 0, z), axis='y')
        m.loft('cap', [(y, r * 1.25), (y + r * 0.45, r * 1.0), (y + r * 0.8, r * 0.4)], 7, 'violet', centre=(x, 0, z), axis='y', caps=('shade', 'violet'), decors=[rivets(0.5, 1, 'cream'), None])
    return m


# =====================================================================================
# the dummies
# =====================================================================================

def dummy():
    """A practice dummy: a sack on a post with a barrel for a chest and a face somebody drew. The paint says whose side it is on."""
    m = model('Dummy')
    face = both(line([(0.18, 0.72), (0.36, 0.52)], None, 2), line([(0.36, 0.72), (0.18, 0.52)], None, 2), line([(0.64, 0.72), (0.82, 0.52)], None, 2), line([(0.82, 0.72), (0.64, 0.52)], None, 2), line([(0.24, 0.28), (0.42, 0.22), (0.58, 0.30), (0.76, 0.24)], None, 2))
    m.loft('barrel', [(0.40, 0.34), (0.62, 0.46), (1.04, 0.46), (1.26, 0.36)], 9, 'timber', axis='y', decors=[None, both(planks(2, False, False), bands('gunmetal', (0.02, 0.14), upright=True)), None], caps=('timber', 'timber'), mats=['timber', 'green', 'timber'])
    m.block('target', (0, 0.84, 0.44), (0.46, 0.46, 0.06), 'canvas', turn=(0, 0, 45), decor=dict(front=both(eye('scarlet', 0.5, 0.5, 0.30, 'cream'))))
    m.tube('neck', [(0, 1.22, 0), (0, 1.44, 0)], 0.10, 'timber', 5)
    m.block('head', (0, 1.60, 0), (0.44, 0.42, 0.40), 'canvas', turn=(0, 0, 4), decor=dict(front=face, x=both(folds(2), patch(0.3, 0.3, 0.7, 0.7, 'faded')), back=folds(3)), top=(0.8, 0.8))
    m.loft('hat', [(1.76, 0.30), (1.80, 0.29), (1.96, 0.16)], 7, 'gunmetal', centre=(0.02, 0, 0), axis='y', caps=('gunmetal', 'gunmetal'), decors=[None, both(cracks(1), rivets(0.3, 1, 'brass'))])
    m.tube('arms', [(-0.80, 1.16, 0), (0.80, 1.06, 0)], 0.075, 'timber', 5, decor=hatch(0, 0, 1, 0.4))
    for s in (-1, 1):
        m.tube('glove', [(s * 0.72, 1.11 - s * 0.05, 0), (s * 0.94, 1.11 - s * 0.06, 0)], [0.10, 0.14], 'canvas', 6, decor=folds(2))
    m.at('Foot')
    m.loft('foot', [(0.0, 0.60), (0.10, 0.58), (0.12, 0.30)], 8, 'timber', axis='y', decors=[None, planks(2, True)], caps=(None, 'gunmetal'))
    m.tube('post', [(0, 0.08, 0), (0, 0.46, 0)], 0.09, 'timber', 5)
    return m


ALL = [mower, functools.partial(mower, True), pruner, functools.partial(pruner, True), groundskeeper, functools.partial(groundskeeper, True), functools.partial(turret, 'Sprinkler', 'limestone', 'bronze', 'lattice'),
       field_warden, harvester, custodian, functools.partial(custodian, True)]
ALL += [functools.partial(steward, k) for k in STEWARDS]
ALL += [functools.partial(gaze, k) for k in ('Forecaster', 'Unfiling', 'Proctor', 'MemoryProbe')]
ALL += [functools.partial(turret, 'WeatherStation', 'glass', 'steel', 'bolt', 'weather'), filing_pillar, rootrot, wellkeeper, redactor, functools.partial(redactor, True), brood_matron, rot_ravager, rot_mauler,
        functools.partial(crawler, 'RotParasite', 'rot', 'plum', 'shade', 'parasite'), functools.partial(crawler, 'DataDevourer', 'inkwell', 'steel', 'arc', 'devourer'), functools.partial(crawler, 'Indexer', 'inkwell', 'steel', 'arc', 'indexer'),
        bloom_essence, seed_hound, dune_stalker, sand_reaper, boulder, tilt_construct, holo_hand, dummy]

BIG = ['FieldWarden', 'Harvester', 'Ledger', 'Lapse', 'Frostbinder', 'Forecaster', 'Unfiling', 'Proctor', 'MemoryProbe', 'Rootrot', 'Wellkeeper', 'GrandRedactor', 'BroodMatron'] + ['Steward' + k for k in STEWARDS]
SIZES = {n: 256 for n in BIG}
# the dummies' paint: friendly green as modelled, neutral and hostile as the words over them are coloured
SKINS = {'Dummy': {'Wary': {'green': 'hazard'}, 'Foe': {'green': 'scarlet'}}}

if __name__ == '__main__':
    forge.run(ALL, 'Wardens', 'EwWarden_', 'EwWardens.blend', SIZES, SKINS, apart=False, columns=7)
