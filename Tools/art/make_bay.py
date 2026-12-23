"""Edenward - the printing bay, the Landing's posts and stations, doors and small effects, in Blender (code drop 50).

    python3 Tools/art/make_bay.py [--sheet FILE] [--only Name,Name] [--draft]

The bay is Driftborn work: cobbled from whatever fell, every plate a different metal, nothing plumb, its works on
show. Bay pieces that hold a canvas keep their front faces where EwStartBuilder puts the canvas. Gears, the fan, the
needle and the vane are pieces of their own, at their own pivots, because EwSpin turns them.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import forge  # noqa: E402
from inkbound import Model  # noqa: E402
from make_battlefield import crate  # noqa: E402
from marks import (bands, blocks, both, circuit, corrugate, cracks, drip, eye, folds, grille, hatch, line, panel, patch, planks, rect, rivets,  # noqa: E402
                   shape, spiral, stripes)


def kit(name, unit=14.0):
    m = Model(name)
    m.unit = unit
    return m


def spokes(n, mat=None):
    return both(*[line([(0.5 + 0.40 * math.cos(2 * math.pi * k / n), 0.5 + 0.40 * math.sin(2 * math.pi * k / n)), (0.5, 0.5)], mat, 2) for k in range(n)])


def yard():
    """The bay's ground and the fence round it: big surfaces, on a texture of their own."""
    m = kit('BayYard')
    # ---- the ground: a round deck of plates that were never one floor ----
    m.at('Deck')
    plate = both(panel(0.05, 'steel'), cracks(1, 0.3), hatch(0, 0, 0.4, 0.3, 4))
    m.arc('deckA', 0, 360, 0.0, 0, 7.0, 0, 36, 'gunmetal', both(line([(0.5, 0), (0.5, 1)]), hatch(0, 0, 1, 1, 5)), repeat=12, tone='flat')
    m.arc('deckB', 0, 360, 7.0, 0, 16.0, 0, 36, 'gunmetal', both(plate, patch(0.55, 0.2, 0.85, 0.5, 'steel', 'steel')), repeat=12, tone='flat')
    m.arc('deckC', 0, 360, 16.0, 0, 26.0, 0, 36, 'gunmetal', both(plate, grille(4, 0.55, 0.85), rect(0.1, 0.15, 0.4, 0.45, 'timber')), repeat=12, tone='flat')
    rng = random.Random(46)
    for k in range(22):
        a, far = rng.uniform(0, 6.28), rng.uniform(6.5, 21)
        kind = k % 4
        mat = ('ashsteel', 'steel', 'timber', 'limestone')[kind]       # no rust: orange on the ground means a telegraph
        m.block('loose%d' % kind, (math.sin(a) * far, 0.014 + k * 0.0012, math.cos(a) * far), (3.0, 0.04, 2.2), mat, turn=(0, rng.uniform(0, 180), 0),
                decor=dict(top=(both(corrugate(9), rivets(0.9, 4)), panel(0.1), planks(4), both(blocks(2, 2), cracks(2), circuit('lattice', 1)))[kind]), skip=('bottom', 'x', 'z'), wear=0.8)
    m.at('PrintPad')
    m.arc('padring', 0, 360, 1.7, 0.06, 2.2, 0.03, 16, 'limestone', both(blocks(1, 1), cracks(1)), repeat=8, tone='flat')
    m.arc('padlit', 0, 360, 1.45, 0.06, 1.7, 0.06, 16, 'lattice', None, repeat=8, wear=0)
    m.arc('padcore', 0, 360, 0.0, 0.06, 1.45, 0.06, 16, 'limestone', both(line([(0, 0.6), (1, 0.6)]), line([(0.5, 0.65), (0.5, 0.95)], 'lattice')), repeat=8, tone='flat')
    for k in range(8):
        a = math.radians(k * 45 + 12)
        m.block('stripe', (math.sin(a) * 2.95, 0.03, math.cos(a) * 2.95), (0.95, 0.04, 0.38), 'hazard', turn=(0, k * 45 + 12, 0), decor=dict(top=stripes(4, 'bore', 0.4, 0.5)), skip=('bottom', 'x', 'z'))

    # ---- the fence: five plates of different wreckage, 8 m tall, each braced by whoever was holding it up ----
    fences = {
        'FenceA': ('rust', both(corrugate(12), rivets(0.94, 8), rivets(0.5, 8), patch(0.55, 0.30, 0.90, 0.52, 'faded', 'steel'), drip('bore', 0.1, 0.02), cracks(1))),
        'FenceB': ('faded', both(panel(0.05), line([(0, 0.62), (1, 0.62)]), line([(0, 0.3), (1, 0.3)]), rect(0.18, 0.68, 0.44, 0.86, 'bore', (2, 3)), rect(0.21, 0.70, 0.41, 0.84, 'glass', (0, 1, 2)), bands('indigo', (0.36, 0.44)), drip('rust', 0.12, 0.03), cracks(2))),
        'FenceC': ('timber', both(planks(6, True), rivets(0.8, 6, 'gunmetal'), rivets(0.2, 6, 'gunmetal'), patch(0.1, 0.5, 0.42, 0.68, 'canvas'))),
        'FenceD': ('limestone', both(blocks(6, 2), cracks(3), drip('moss', 0.15, 0.04), circuit('lattice', 2), spiral(None, 1.6, 0.2))),
        'FenceE': ('indigo', both(panel(0.06), stripes(5, 'hazard', 0.5, 0.45, 0, 1, 0.0, 0.10), shape([(0.3, 0.55), (0.5, 0.80), (0.7, 0.55), (0.58, 0.55), (0.58, 0.32), (0.42, 0.32), (0.42, 0.55)], 'cream', (0, 1)), cracks(2))),
    }
    for k, (name, (mat, art)) in enumerate(fences.items()):
        m.at(name)
        cut = [(-2.6, -0.3), (2.6, -0.3), (2.6, 7.7 - 0.5 * (k % 2)), (1.2, 8.0 - 0.3 * k), (-0.6, 7.5 + 0.2 * k), (-2.6, 7.9 - 0.4 * (k % 3))]
        m.plate('f%d' % k, cut, 0.12, mat, decor=art, scale=0.8)
        m.block('brace%d' % (k % 2), (-1.3 + 0.7 * k, 2.6, -0.62), (0.24, 5.8, 0.22), 'timber' if k % 2 else 'gunmetal', turn=(11, 0, 5 - 3 * k), decor=both(hatch(0, 0, 1, 0.3), rivets(0.9, 1)))
        m.block('kerb', (0, 0.12, -0.30), (5.0, 0.30, 0.44), 'timber', turn=(0, 0, 1), decor=planks(1))

    m.at('Body')
    return m


def bay():
    m = kit('Bay')
    # ---- the Printer ----
    m.at('Printer')
    lean = (0, 0, 2.5)
    belt = both(rivets(0.5, 3), hatch(0, 0, 1, 0.3))
    with m.frame(turn=lean):
        m.loft('tank', [(-0.1, 3.9), (0.5, 3.7), (4.4, 3.8), (8.4, 3.7)], 14, 'rust', axis='y', wear=0.7, alt=3,
               decors=[belt, both(patch(0.16, 0.3, 0.42, 0.8, 'faded', 'steel'), rivets(0.04, 2), rivets(0.96, 2), drip('bore', 0.0, 0.0)), both(rivets(0.04, 2), circuit('ember', 1), cracks(1))])
        m.loft('dome', [(8.4, 3.75), (9.4, 3.1), (10.2, 1.7), (10.5, 0.5)], 14, 'gunmetal', axis='y', decors=[both(rivets(0.2, 2), hatch(0, 0, 1, 0.3)), rivets(0.5, 1), None], caps=(None, 'brass'), alt=2)
        for y, mat, tilt in ((2.0, 'steel', 0), (5.1, 'brass', 1.5), (7.6, 'steel', -1.5)):
            with m.frame(at=(0, y, 0), turn=(0, 0, tilt)):
                m.loft('hoop_%s' % mat, [(-0.22, 3.86), (-0.16, 4.02), (0.16, 4.02), (0.22, 3.86)], 14, mat, axis='y', decors=[None, rivets(0.5, 2, 'gunmetal'), None], wear=0.2)
    m.block('patchA', (2.62, 3.4, -2.86), (2.3, 1.7, 0.26), 'limestone', turn=(0, -43, 7), decor=both(cracks(2), circuit('lattice', 1), spiral(None, 1.2, 0.3)))
    m.block('patchB', (-1.2, 6.2, -3.74), (1.9, 1.4, 0.24), 'indigo', turn=(0, 18, -9), decor=both(panel(0.1), shape([(0.3, 0.2), (0.7, 0.2), (0.6, 0.8), (0.4, 0.8)], 'cream', (0, 1))))
    with m.frame(at=(1.1, 4.2, -3.72), turn=(0, -17, 0)):
        m.loft('port', [(-0.26, 1.02), (-0.18, 1.22), (0.3, 1.24)], 10, 'brass', axis='z', decors=[None, rivets(0.5, 1, 'gunmetal')], caps=('lattice', None), capdecor=(both(line([(0.1, 0.42), (0.35, 0.52), (0.6, 0.42), (0.9, 0.50)], 'lattice', 2, 0), eye('lattice', 0.62, 0.64, 0.10, 'lattice'), eye('lattice', 0.34, 0.26, 0.07, 'lattice')), None))
        m.block('lid', (1.36, 0.1, -0.5), (0.22, 2.2, 1.6), 'brass', turn=(0, 24, 0), decor=dict(x=both(rivets(0.1, 3, 'gunmetal'), eye('glass', 0.5, 0.5, 0.36, 'gunmetal'))), top=(1, 0.8), wide=(1, 0.8))
    # stacks: foot to top, as EwStartBuilder works out where the steam goes
    for k, (x, tall, l) in enumerate(((-1.8, 5.5, -6), (0.6, 7.5, 3), (2.4, 4.0, 9))):
        foot = (x, 9.4, 0.8 - k * 0.9)
        top = (x + l * 0.03 * tall + l * 0.01, 9.4 + tall, 0.8 - k * 0.9)
        r = 0.55 - k * 0.075
        mid = tuple((a + b) / 2 for a, b in zip(foot, top))
        m.tube('stack%d' % k, [(foot[0], foot[1] - 0.6, foot[2]), mid, (mid[0], mid[1] + 0.02, mid[2]), top], [r * 1.25, r, r * 1.12, r], ('gunmetal', 'steel', 'rust')[k], 8, decor=both(rivets(0.9, 2), rivets(0.1, 2), hatch(0, 0, 1, 0.3), cracks(1)))
        with m.frame(at=top, turn=(8, 0, -l)):
            m.loft('hat', [(0.34, r * 1.7), (0.42, r * 1.7), (0.78, 0.05)], 8, 'brass', axis='y', caps=('bore', None), decors=[None, rivets(0.15, 1, 'gunmetal')])
            for s in (-1, 1):
                m.block('hatleg', (0, 0.2, s * r * 0.85), (0.10, 0.5, 0.08), 'gunmetal')
    # a firebox, because something has to be burning
    m.block('firebox', (-2.9, 1.1, -3.1), (2.0, 2.0, 1.2), 'gunmetal', turn=(0, 40, 0), decor=dict(back=both(panel(0.1), grille(4, 0.22, 0.70, 'ember'), rivets(0.86, 3, 'brass'))), top=(0.84, 0.8))
    m.tube('feed', [(3.2, 6.0, -2.0), (6.5, 6.8, -6.0), (11.0, 6.2, -13.0), (13.0, 5.2, -16.6)], [0.24, 0.24, 0.22, 0.26], 'brass', 7, decor=both(rivets(0.1, 1, 'gunmetal'), bands('rust', (0.46, 0.52), upright=True), bands('steel', (0.0, 0.04), (0.96, 1.0), upright=True)))
    for p in ((6.5, 6.8, -6.0), (11.0, 6.2, -13.0)):
        m.blob('elbow', p, (0.36, 0.36, 0.36), 'steel', seed=1, sides=6, jitter=0.0)
    m.loft('nozzle', [(3.78, 0.26), (4.0, 0.42), (4.7, 0.52), (5.2, 0.34)], 8, 'steel', centre=(13, 0, -16.92), axis='y', decors=[None, both(rivets(0.8, 1, 'brass'), hatch(0, 0, 0.5, 1)), stripes(2, 'hazard', 0.3, 0.5)], caps=('lattice', None))
    m.block('nbrace', (9.0, 3.3, -12.0), (0.26, 7.2, 0.26), 'timber', turn=(24, 30, 0), decor=both(hatch(0, 0, 1, 0.3), cracks(1)))
    m.block('nrope', (11.2, 5.95, -13.5), (0.56, 0.34, 0.56), 'canvas', turn=(10, 30, 20), decor=folds(4))

    # ---- moving parts ----
    for n in range(6, 11):
        m.at('Gear%d' % n)
        mat, hub = (('brass', 'gunmetal') if n % 2 == 0 else ('steel', 'brass')) if n != 7 else ('rust', 'steel')
        m.gear('gear%d' % n, (0, 0, 0), 1.0, n, 0.15, mat, decor=both(spokes(n if n < 8 else 5), eye(hub, 0.5, 0.5, 0.16, 'bore'), cracks(1, 0.3), hatch(0.0, 0.0, 1.0, 0.35, 4)), rim='gunmetal', deep=0.17, scale=0.8)
        m.loft('ghub', [(-0.24, 0.20), (0.24, 0.20)], 6, hub, axis='z', caps=(hub, hub), capdecor=(eye('bore', 0.5, 0.5, 0.2, hub), None))
        m.block('gpin', (0.52, 0.10, -0.17), (0.14, 0.14, 0.08), hub, turn=(0, 0, 20))
    m.at('Needle')
    m.plate('needle', [(-0.035, -0.10), (0.035, -0.10), (0.012, 0.40), (-0.012, 0.40)], 0.012, 'scarlet')
    m.loft('npin', [(-0.03, 0.05), (0.02, 0.05)], 6, 'bore', axis='z', caps=('bore', None))
    m.at('Fan')
    for k in range(4):
        with m.frame(turn=(0, 0, 90 * k)):
            m.block('fanblade', (0.33, 0, 0), (0.48, 0.24, 0.03), 'steel', turn=(28, 0, 0), decor=both(hatch(0, 0, 1, 0.4), cracks(1) if k == 1 else None), wear=0.4)
    m.loft('fboss', [(-0.12, 0.05), (-0.06, 0.12), (0.06, 0.12)], 6, 'brass', axis='z', caps=('brass', 'brass'))
    m.at('Vane')
    m.plate('arrow', [(-0.9, -0.05), (-0.9, 0.05), (0.62, 0.05), (0.62, 0.20), (0.98, 0.0), (0.62, -0.20), (0.62, -0.05)], 0.035, 'brass', decor=hatch(0, 0, 1, 0.4))
    m.plate('vtail', [(-1.10, -0.10), (-0.55, 0.04), (-0.55, 0.36), (-1.10, 0.60), (-0.92, 0.24)], 0.02, 'indigo', decor=line([(0.2, 0.3), (0.9, 0.5)], 'cream'))
    m.tube('vmast', [(0, -1.0, 0), (0, 0.16, 0)], 0.045, 'steel', 5)

    # ---- the fuel pod, on its side because that is where it fitted ----
    m.at('FuelPod')
    m.loft('pod', [(-4.4, 0.7), (-3.6, 1.3), (-2.0, 1.5), (2.4, 1.5), (3.8, 1.05), (4.6, 0.25)], 10, 'canvas', axis='x', mats=['canvas', 'canvas', 'canvas', 'indigo', 'canvas'], alt=2,
           decors=[None, both(rivets(0.9, 2, 'gunmetal', 0.5, 0.95), bands('indigo', (0.4, 0.62), upright=True)), both(panel(0.06, None), cracks(1), stripes(1, 'hazard', 0, 0.12, 0.8, 0.95), rect(0.2, 0.3, 0.42, 0.7, 'bore', (2, 3))), both(rivets(0.1, 2, 'gunmetal')), None], caps=('gunmetal', 'canvas'))
    m.loft('bell', [(-5.7, 1.15), (-5.0, 0.85), (-4.3, 0.62)], 9, 'gunmetal', axis='x', caps=('ember', None), decors=[both(hatch(0, 0, 0.5, 1), rivets(0.5, 1, 'brass')), None])
    for a, mat in ((90, 'rust'), (215, 'rust'), (325, 'steel')):
        with m.frame(turn=(a - 90, 0, 0)):
            m.plate('fin_%s' % mat, [(-4.6, 1.0), (-2.4, 1.3), (-2.9, 2.5), (-4.4, 3.0), (-4.9, 2.6)], 0.07, mat, decor=both(panel(0.1), stripes(3, 'hazard', 0.3, 0.4, 0.0, 1.0, 0.0, 0.2), cracks(1)))
    for x in (-1.2, 1.7):
        m.loft('strap', [(x - 0.14, 1.58), (x + 0.14, 1.58)], 10, 'leather', axis='x', decors=[rivets(0.5, 1, 'brass')])
        m.block('stay', (x, -2.7, 0.1), (0.30, 5.6, 0.30), 'timber', turn=(4 * x, 0, 8 - 8 * x), decor=both(hatch(0, 0, 1, 0.3), cracks(1)))

    # ---- the pipes along the ground, in the bay's own coordinates ----
    m.at('Pipework')
    runs = [([(13.4, 4.6, 10.2), (11, 3.2, 8.5), (11, 0.4, 8.5), (5.5, 0.3, 9.6), (4.6, 0.3, 12)], 0.17, 'rust', 'brass'),
            ([(-9.6, 3.2, 8.4), (-7.2, 3.2, 6.7), (-7.2, 7.4, 6.7), (-4.6, 7.2, 6.6)], 0.15, 'brass', 'steel'),
            ([(-9.2, 0.7, 8.6), (-6, 0.5, 7.4), (5.6, 0.5, 7.5), (6.4, 2.6, 7.2)], 0.21, 'gunmetal', 'brass')]
    for pts, r, mat, joint in runs:
        for a, b in zip(pts, pts[1:]):
            m.tube('pipe_%s' % mat, [a, b], r, mat, 6, decor=both(bands(joint, (0.0, 0.05), (0.95, 1.0), upright=True), cracks(1, 0.2)), caps=False)
        for p in pts[1:-1]:
            m.blob('joint_%s' % joint, p, (r * 1.5,) * 3, joint, seed=1, sides=6, jitter=0.0)

    # ---- the title board: a gantry, a patchwork back, bulbs on a wire ----
    m.at('TitleBoard')
    m.block('legA', (-4.35, 3.4, 0.55), (0.55, 7.1, 0.5), 'timber', turn=(0, 0, 3), decor=both(planks(1, True), cracks(1), rivets(0.95, 2)))
    m.block('legB', (4.35, 3.3, 0.55), (0.50, 6.9, 0.6), 'gunmetal', turn=(0, 0, -2), decor=both(rivets(0.95, 1), rivets(0.5, 1), rivets(0.1, 1), hatch(0, 0, 1, 0.2), rect(0, 0.6, 1, 0.68, 'hazard')))
    m.block('legC', (-5.45, 1.6, 0.9), (0.25, 3.9, 0.25), 'timber', turn=(0, 0, -34), decor=hatch(0, 0, 1, 0.3))
    m.block('legC', (5.35, 1.5, 0.9), (0.22, 3.7, 0.22), 'timber', turn=(0, 0, 31), decor=hatch(0, 0, 1, 0.3))
    m.block('gantry', (0, 6.75, 0.55), (9.9, 0.55, 0.62), 'rust', turn=(0, 0, 1.2), decor=both(rivets(0.5, 12), cracks(2, 0.2), patch(0.62, 0.0, 0.76, 1.0, 'steel', 'steel')))
    m.block('slate', (0, 3.4, 0.32), (6.7, 4.3, 0.22), 'inkwell', turn=(0, 0, 0.6), decor=dict(z=both(panel(0.03, 'steel'))), wear=0.0, tone='flat', scale=0.35)
    m.block('sideA', (-3.62, 3.2, 0.40), (1.0, 4.7, 0.24), 'rust', turn=(0, 0, 2.5), decor=both(corrugate(5), rivets(0.96, 3), rivets(0.04, 3)))
    m.block('sideB', (3.66, 3.5, 0.40), (0.9, 4.4, 0.24), 'faded', turn=(0, 0, -3), decor=both(panel(0.12), grille(5, 0.55, 0.8), cracks(1), bands('indigo', (0.2, 0.3))))
    m.block('head', (0.3, 5.82, 0.38), (7.4, 0.66, 0.28), 'timber', turn=(0, 0, -1), decor=both(planks(2), rivets(0.5, 6)))
    m.block('sill', (-0.2, 1.05, 0.385), (7.2, 0.62, 0.30), 'bronze', turn=(0, 0, 0), decor=both(rivets(0.84, 10, 'brass')))
    for k in range(9):
        x = -3.6 + k * 0.9
        sag = 0.12 * (16 - (k - 4) ** 2) / 16
        r = 0.17 if k in (2, 7) else 0.12
        m.loft('bulb', [(6.25 - sag - r * 1.2, r * 0.5), (6.25 - sag - r * 0.2, r), (6.25 - sag + r * 0.8, r * 0.5)], 6, 'lamp', centre=(x, 0, 0.1), axis='y', caps=('lamp', 'gunmetal'), wear=0)
    m.tube('wire', [(-3.9, 6.42, 0.12), (-2.0, 6.32, 0.12), (0, 6.26, 0.12), (2.0, 6.32, 0.12), (3.9, 6.42, 0.12)], 0.018, 'bore', 3)
    m.loft('gauge', [(0.02, 0.44), (0.0, 0.54), (0.26, 0.54)], 10, 'brass', centre=(-4.3, 5.2, 0.05), axis='z', caps=('cream', None), capdecor=(both(*[line([(0.5 + 0.34 * math.cos(a), 0.5 + 0.34 * math.sin(a)), (0.5 + 0.44 * math.cos(a), 0.5 + 0.44 * math.sin(a))]) for a in (0.2, 0.9, 1.6, 2.3, 3.0)], shape([(0.80, 0.52), (0.94, 0.52), (0.88, 0.76), (0.74, 0.70)], 'scarlet', (0, 1))), None))
    m.loft('fanring', [(-0.10, 0.62), (-0.10, 0.74), (0.22, 0.72)], 10, 'gunmetal', centre=(4.35, 5.3, 0.2), axis='z', caps=(None, 'bore'), decors=[None, rivets(0.5, 1, 'brass')])

    # ---- buttons and cards: their faces are where the words are ----
    for name, w, h, mat in (('ButtonGold', 2.0, 0.6, 'hazard'), ('ButtonQuiet', 1.1, 0.42, 'canvas')):
        m.at(name)
        m.block('%s_rim' % name, (0, 0, 0.02), (w + 0.10, h + 0.10, 0.12), 'gunmetal', turn=(0, 0, 0.8), decor=dict(z=rivets(0.5, 2, 'steel', 0.012, 0.985)))
        m.block('%s_face' % name, (0, 0, -0.05), (w, h, 0.14), mat, decor=dict(back=both(line([(0.02, 0.06), (0.98, 0.06)], mat, 2, 2), rect(0.0, 0.0, 0.05, 1.0, mat, (0, 1), False))), top=(0.985, 0.8), lean=(0, 0.0), wear=0.2, tone='light')
    for name, mat, art in (('CardA', 'steel', both(panel(0.05), cracks(1, 0.3))), ('CardB', 'rust', both(corrugate(3, False), panel(0.05))), ('CardC', 'timber', both(planks(5), rivets(0.96, 2, 'steel'), rivets(0.04, 2, 'steel')))):
        m.at(name)
        m.block(name, (0, 0, 0.0), (2.5, 2.9, 0.1), mat, turn=(0, 0, 0.8 if name == 'CardA' else -0.6 if name == 'CardB' else 1.1), decor=dict(back=both(art, rect(0.08, 0.08, 0.92, 0.94, 'inkwell', (1,)))), wear=0.0)
        m.block('peg', (0.9, 1.5, 0.0), (0.12, 0.24, 0.16), 'brass', turn=(0, 0, 12))
        m.block('peg', (-0.9, 1.5, 0.0), (0.12, 0.24, 0.16), 'brass', turn=(0, 0, -8))

    # ---- the creation screen under its awning ----
    m.at('Kiosk')
    m.block('slateK', (0, 2.7, 0.34), (8.7, 4.5, 0.22), 'inkwell', turn=(0, 0, -0.5), decor=dict(z=panel(0.03, 'steel')), wear=0, tone='flat', scale=0.35)
    m.block('legA', (-4.55, 2.6, 0.2), (0.55, 5.5, 0.6), 'timber', turn=(0, 0, 2), decor=both(planks(1, True), cracks(1), rivets(0.95, 2)))
    m.block('sideK', (4.55, 2.5, 0.2), (0.55, 5.3, 0.6), 'rust', turn=(0, 0, -3), decor=both(corrugate(3), rivets(0.96, 2), cracks(1)))
    awn = both(stripes(8, 'indigo', 0.0, 0.5), folds(8), patch(0.62, 0.3, 0.74, 0.62, 'faded'))
    m.sheet('awning', [[(-4.9 + 1.4 * j, 4.98 + (0.80 * i / 2) - 0.10 * (j % 2) * (i < 2) + 0.02 * j, -2.75 + 1.6 * i) for j in range(8)] for i in range(3)], (9.8, 3.3), 'canvas', awn)
    m.sheet('valance', [[(-4.9 + 0.98 * j, 4.98 - 0.5 * (1 - i) - (0.14 if j % 2 and i == 0 else 0.0) + 0.014 * j, -2.76) for j in range(11)] for i in range(2)], (9.8, 0.6), 'indigo', both(line([(0, 0.2), (1, 0.2)], 'cream'), folds(10)))
    m.tube('poleK', [(-4.55, 0, -2.6), (-4.4, 5.0, -2.6)], 0.08, 'timber', 5, decor=hatch(0, 0, 1, 0.3))
    m.tube('poleS', [(4.6, 0, -2.6), (4.3, 5.1, -2.6)], 0.08, 'steel', 5)
    for k in range(5):
        r = 0.16 if k == 3 else 0.12
        m.loft('bulb', [(5.05 - r * 1.2, r * 0.5), (5.05 - r * 0.2, r), (5.05 + r * 0.8, r * 0.5)], 6, 'lamp', centre=(-3.4 + k * 1.7, 0, -0.2), axis='y', caps=('lamp', 'gunmetal'), wear=0)

    # ---- the rest of the yard ----
    m.at('Crane')
    with m.frame(turn=(0, 20, 3)):
        m.block('mast', (0, 5.0, 0), (0.9, 10.2, 0.9), 'rust', decor=both(*[line([(0.1, 0.02 + 0.12 * k), (0.9, 0.14 + 0.12 * k)], None, 2) if k % 2 else line([(0.9, 0.02 + 0.12 * k), (0.1, 0.14 + 0.12 * k)], None, 2) for k in range(8)], rivets(0.5, 2, 'steel', 0.1, 0.9)), top=(0.8, 0.8))
        m.block('foot', (0, 0.25, 0), (2.4, 0.5, 2.4), 'limestone', decor=both(blocks(1, 2), cracks(2)), top=(0.8, 0.8))
    m.block('jib', (3.4, 9.6, 1.2), (9.2, 0.56, 0.5), 'steel', turn=(0, -20, 8), decor=both(*[line([(0.02 + 0.12 * k, 0.1), (0.14 + 0.12 * k, 0.9)], None) if k % 2 else line([(0.02 + 0.12 * k, 0.9), (0.14 + 0.12 * k, 0.1)], None) for k in range(8)]))
    m.block('counter', (-1.7, 9.1, -0.6), (1.7, 1.5, 1.5), 'limestone', turn=(0, 20, 8), decor=both(blocks(2, 1), cracks(2), circuit('lattice', 1)))
    m.block('cab', (0.5, 7.6, -0.9), (1.5, 1.4, 1.2), 'indigo', turn=(0, 20, 3), decor=dict(back=both(rect(0.12, 0.35, 0.88, 0.88, 'bore', (2, 3)), rect(0.18, 0.42, 0.82, 0.82, 'glass', (0, 1, 2))), x=panel(0.12)), top=(0.9, 0.8))
    m.tube('cable', [(7.1, 10.2, 2.55), (7.1, 5.3, 2.55)], 0.035, 'bore', 3, caps=False)
    m.block('hook', (7.1, 5.5, 2.55), (0.34, 0.44, 0.20), 'brass', top=(0.5, 0.8))
    with m.frame(at=(7.1, 3.95, 2.55), turn=(4, 30, -6)):
        crate(m, 'load', (0, 0, 0), 1.35, 'timber', 'hazard')
    m.at('Bench')
    m.block('btop', (0, 1.0, 0), (4.5, 0.18, 1.7), 'timber', turn=(0, 0, 1.5), decor=dict(top=both(planks(4), rect(0.55, 0.2, 0.7, 0.5, 'bore', (3,), False)), x=None))
    m.block('bleg', (-1.9, 0.48, 0), (0.24, 0.98, 1.4), 'timber', turn=(0, 0, 4), decor=dict(x=both(rect(0.2, 0, 0.8, 0.6, 'bore', (2, 3)))))
    m.loft('drum', [(0.0, 0.42), (0.10, 0.45), (0.80, 0.45), (0.92, 0.42)], 9, 'rust', centre=(1.9, 0, 0), axis='y', decors=[None, both(bands('hazard', (0.4, 0.6), upright=True), rivets(0.5, 1)), None], caps=(None, 'gunmetal'))
    m.block('vice', (-1.4, 1.28, 0.3), (0.5, 0.42, 0.44), 'steel', decor=both(rect(0.42, 0.3, 0.58, 1.0, 'bore', (3,)), rivets(0.2, 2)), top=(0.8, 0.8))
    m.loft('canister', [(1.09, 0.20), (1.14, 0.17), (1.80, 0.17), (1.86, 0.21), (1.98, 0.21)], 7, 'lattice', centre=(0.6, 0, -0.2), axis='y', mats=['brass', 'lattice', 'brass', 'brass'], caps=('brass', 'brass'))
    m.block('plan', (-0.3, 1.105, 0), (1.35, 0.02, 0.95), 'indigo', turn=(0, 12, 1.5), decor=dict(top=both(*[line([(0.0, 0.2 * k), (1.0, 0.2 * k)], 'indigo', k=0) for k in range(1, 5)], line([(0.2, 0.2), (0.2, 0.7), (0.5, 0.85), (0.8, 0.7), (0.8, 0.2), (0.2, 0.2)], 'cream', 2), line([(0.4, 0.2), (0.4, 0.5), (0.6, 0.5), (0.6, 0.2)], 'cream'))))
    m.plate('wrench', [(-0.45, -0.05), (0.30, -0.05), (0.36, -0.13), (0.50, -0.11), (0.42, 0.0), (0.50, 0.11), (0.36, 0.13), (0.30, 0.05), (-0.45, 0.05)], 0.03, 'steel', centre=(1.4, 1.17, 0.3), turn=(90, -30, 0), decor=hatch(0, 0, 1, 0.5))
    m.block('toolbox', (-0.9, 1.28, -0.45), (0.66, 0.34, 0.36), 'scarlet', turn=(0, -10, 1), decor=both(line([(0, 0.66), (1, 0.66)], None), rivets(0.45, 2, 'brass')), top=(0.9, 0.7))
    for name, seed in (('ScrapA', 5), ('ScrapB', 17), ('ScrapC', 29)):
        m.at(name)
        r = random.Random(seed)
        m.blob('heap', (0, 0.15, 0), (1.9, 0.55, 1.8), 'gunmetal', seed=seed, sides=8, levels=((-0.6, 1.0), (0.3, 0.75), (1, 0.35)), decor=both(cracks(1), hatch(0, 0, 1, 0.5)))
        for k in range(8):
            a, f = r.uniform(0, 6.28), r.uniform(0.2, 1.6)
            at, t = (math.sin(a) * f, 0.55 - f * 0.18 + r.uniform(0, 0.4), math.cos(a) * f), (r.uniform(-28, 28), r.uniform(0, 360), r.uniform(-28, 28))
            if k % 4 == 0:
                m.gear('gear%d' % (6 + k % 5), at, 0.62, 6 + k % 5, 0.09, ('brass', 'brass', 'brass', 'brass', 'brass')[0], turn=(t[0] + 70, t[1], t[2]), rim='gunmetal', deep=0.17)
            elif k % 4 == 1:
                m.block('bit1', at, (1.4, 0.10, 0.9), 'rust', turn=t, decor=dict(y=corrugate(7), top=corrugate(7), bottom=corrugate(7)))
            elif k % 4 == 2:
                m.block('bit2', at, (0.8, 0.5, 0.6), 'faded', turn=t, decor=both(panel(0.14), cracks(1)))
            else:
                m.tube('bit3', [(at[0] - 0.6, at[1], at[2]), (at[0] + 0.5, at[1] + 0.35, at[2] + 0.3)], 0.13, 'steel', 6, decor=rivets(0.5, 2, 'brass'))
    m.at('WaterTank')
    for k in range(4):
        lx, lz = (-1.3 if k % 2 == 0 else 1.3), (-1.3 if k < 2 else 1.3)
        m.block('stilt', (lx, 3.0, lz), (0.28, 6.3, 0.28), 'timber', turn=(lz * 2.4, 0, -lx * 2.8), decor=both(hatch(0, 0, 1, 0.3), rivets(0.95, 1), cracks(1)))
    for z in (-1.45, 1.45):
        m.block('xbrace', (0, 3.0, z), (0.14, 3.6, 0.12), 'timber', turn=(0, 0, 40 if z > 0 else -42))
    m.loft('wtank', [(5.9, 2.0), (6.1, 2.15), (9.1, 2.15), (9.25, 2.0)], 11, 'bronze', axis='y', decors=[None, both(planks(2, False, False), rivets(0.9, 2, 'brass', 0.3, 0.7), drip('moss', 0.0, 0.0), bands('brass', (0.32, 0.38), (0.78, 0.84), upright=True)), None], caps=('gunmetal', None))
    m.loft('wlid', [(9.2, 2.4), (9.35, 2.4), (10.0, 0.2)], 11, 'rust', centre=(-0.1, 0, 0), axis='y', decors=[None, both(corrugate(3, False), rivets(0.1, 1))], caps=('gunmetal', 'brass'))
    m.tube('leak', [(-1.6, 6.4, 0.4), (-3.0, 6.0, 0.6), (-3.0, 1.6, 0.6)], 0.13, 'steel', 6, decor=bands('brass', (0.0, 0.1), (0.9, 1.0), upright=True))
    m.loft('barrel', [(0.0, 0.46), (0.6, 0.60), (1.2, 0.48)], 9, 'timber', centre=(-3.0, 0, 0.6), axis='y', decors=[both(planks(2, False, False), bands('gunmetal', (0.6, 0.78), upright=True))] * 2, caps=(None, 'lattice'))
    m.at('SignBoard')
    m.block('board', (0, 0, 0.05), (3.4, 1.3, 0.08), 'timber', decor=dict(z=both(planks(3), rivets(0.9, 2, 'gunmetal'))), tone='light', wear=0.3)
    m.at('SignCanvas')
    m.block('boardC', (0, 0, 0.05), (3.4, 1.3, 0.08), 'canvas', decor=dict(z=both(folds(4), rivets(0.9, 2, 'gunmetal'), rivets(0.1, 2, 'gunmetal'))), tone='light', wear=0.3)
    m.at('SignPost')
    m.block('spost', (0, -1.55, 0.14), (0.18, 3.1, 0.13), 'timber', decor=hatch(0, 0, 1, 0.3), top=(0.9, 0.9))
    m.blob('sfoot', (0, -3.05, 0.14), (0.42, 0.18, 0.36), 'limestone', seed=4, sides=6)
    m.at('Body')
    return m


def landing():
    """The proving ground's furniture: posts, stations, the task board, crates, the sword's stand, pads."""
    m = kit('Landing', 9.0)
    wood, iron, brass = 'timber', 'gunmetal', 'brass'

    def post(name, crown):
        m.at(name)
        m.block('foot', (0, 0.05, 0), (0.44, 0.10, 0.44), 'limestone', decor=cracks(1), top=(0.8, 0.8))
        m.block('stem', (0, 0.52, 0), (0.28, 0.90, 0.28), iron, decor=both(panel(0.12, 'brass'), hatch(0, 0, 1, 0.3), line([(0.5, 0.12), (0.5, 0.8)], 'lattice')), top=(0.78, 0.78))
        m.block('neck', (0, 0.98, 0), (0.32, 0.07, 0.32), brass, decor=rivets(0.5, 3, 'steel'))
        crown()

    def lever():
        m.loft('dial', [(1.0, 0.13), (1.05, 0.13)], 8, 'cream', axis='y', caps=(None, 'cream'), capdecor=(None, line([(0.5, 0.5), (0.86, 0.5)], None, 2)))
        m.tube('lever', [(0, 1.03, 0), (0.10, 1.26, -0.03)], [0.028, 0.022], 'steel', 5)
        m.blob('knob', (0.11, 1.30, -0.03), (0.055, 0.055, 0.055), 'scarlet', seed=1, sides=6, jitter=0)

    def button():
        m.loft('mushroom', [(1.0, 0.09), (1.05, 0.09), (1.06, 0.15), (1.12, 0.11)], 8, 'alarm', axis='y', mats=['steel', 'alarm', 'alarm'], caps=(None, 'alarm'), wear=0)
        for s in (-1, 1):
            m.plate('guard', [(-0.16, 1.0), (-0.13, 1.0), (-0.10, 1.16), (0.10, 1.16), (0.13, 1.0), (0.16, 1.0), (0.12, 1.20), (-0.12, 1.20)], 0.012, 'hazard', centre=(0, 0, s * 0.10))

    def tablet():
        m.block('desk', (0, 1.07, 0), (0.38, 0.05, 0.30), brass, turn=(-22, 0, 0), decor=dict(top=both(rect(0.08, 0.08, 0.92, 0.92, 'ledger', (0, 1, 1)), *[line([(0.18, 0.24 + 0.16 * k), (0.60 + 0.06 * k, 0.24 + 0.16 * k)], 'bore') for k in range(4)])))

    def key():
        m.loft('lock', [(1.0, 0.13), (1.10, 0.11)], 8, 'ledger', axis='y', caps=(None, 'ledger'), capdecor=(None, both(eye('bore', 0.5, 0.58, 0.14, 'bore'), rect(0.44, 0.24, 0.56, 0.52, 'bore', (2, 3)))))
        m.plate('keyring', [(-0.02, 0.0), (0.02, 0.0), (0.02, 0.10), (0.07, 0.14), (0.07, 0.24), (-0.07, 0.24), (-0.07, 0.14), (-0.02, 0.10)], 0.012, brass, centre=(0, 1.08, 0), decor=eye('bore', 0.5, 0.7, 0.18, 'brass'))
    post('PostSwitch', lever)
    post('PostReset', button)
    post('PostTablet', tablet)
    post('PostKey', key)

    def counter(name, mat, art, trim='brass'):
        m.at(name)
        m.block('%s_box' % name, (0, 0.62, 0), (0.80, 1.22, 0.42), mat, decor=dict(front=art, x=panel(0.14, 'brass'), back=both(hatch(0, 0, 1, 0.4))), top=(1.04, 1.0))
        m.block('ledge', (0, 1.27, 0.02), (0.94, 0.08, 0.54), trim, decor=dict(z=rivets(0.5, 5, 'steel'), top=line([(0.04, 0.5), (0.96, 0.5)])))
        m.block('kick', (0, 0.05, 0), (0.92, 0.10, 0.52), 'limestone', decor=cracks(1), top=(0.94, 0.9))
    counter('StationVendor', wood, both(planks(5), rect(0.10, 0.30, 0.90, 0.78, 'bore', (2, 3)), rect(0.14, 0.34, 0.36, 0.62, 'scarlet'), rect(0.40, 0.34, 0.58, 0.70, 'teal'), rect(0.62, 0.34, 0.86, 0.56, 'brass')))
    m.sheet('stall', [[(-0.52 + 0.26 * j, 2.02 + 0.16 * i - 0.03 * (j % 2), 0.34 - 0.60 * i) for j in range(5)][::-1] for i in range(2)], (1.04, 0.62), 'canvas', both(stripes(4, 'scarlet', 0, 0.5), folds(3)))
    for s in (-1, 1):
        m.tube('stallpole', [(s * 0.46, 1.28, 0.0), (s * 0.47, 2.10, 0.02)], 0.022, wood, 4)
    counter('StationBank', iron, both(panel(0.06, 'brass'), eye('steel', 0.5, 0.52, 0.30, 'brass'), *[line([(0.5, 0.52), (0.5 + 0.26 * math.cos(a), 0.52 + 0.17 * math.sin(a))], None, 1) for a in (0.5, 2.6, 4.7)], line([(0.1, 0.92), (0.9, 0.92)], 'ledger')))
    m.loft('coins', [(1.31, 0.09), (1.40, 0.09)], 7, 'brass', centre=(0.26, 0, 0.06), axis='y', caps=(None, 'brass'), decors=[corrugate(3, False)])
    m.loft('coins', [(1.31, 0.09), (1.36, 0.09)], 7, 'brass', centre=(0.06, 0, -0.04), axis='y', caps=(None, 'brass'), decors=[corrugate(3, False)])
    counter('StationMail', 'faded', both(panel(0.08, 'brass'), rect(0.18, 0.66, 0.82, 0.76, 'bore', (2, 3)), shape([(0.22, 0.22), (0.78, 0.22), (0.78, 0.52), (0.22, 0.52)], 'cream', (0, 1)), line([(0.22, 0.52), (0.5, 0.34), (0.78, 0.52)], None), rect(0.46, 0.30, 0.54, 0.38, 'scarlet', (0, 1))))
    m.loft('mailroof', [(-0.44, 0.26), (0.44, 0.26)], 8, 'faded', centre=(0, 1.31, 0), axis='x', caps=('faded', 'faded'), decors=[rivets(0.5, 2, 'brass')], squash=(1.0, 0.9))
    m.plate('mailflag', [(0, 0), (0.05, 0), (0.05, 0.22), (0.24, 0.24), (0.24, 0.38), (0, 0.38)], 0.012, 'scarlet', centre=(0.46, 1.30, 0.05), turn=(0, 90, 0))
    m.block('parcel', (-0.2, 1.62, 0.0), (0.30, 0.20, 0.24), wood, turn=(0, 18, 0), decor=both(line([(0.5, 0), (0.5, 1)], 'cream', 2)))
    counter('StationCharacters', 'indigo', both(panel(0.07, 'brass'), *[both(rect(0.12 + 0.28 * k, 0.30, 0.34 + 0.28 * k, 0.72, 'arc' if k == 0 else 'glass', (0, 1, 2)), eye('bore', 0.23 + 0.28 * k, 0.58, 0.06, 'bore'), rect(0.18 + 0.28 * k, 0.34, 0.28 + 0.28 * k, 0.48, 'bore', (2, 3), False)) for k in range(3)]))
    for k in range(3):
        m.plate('bust%d' % (k == 0), [(-0.09, 0), (0.09, 0), (0.07, 0.09), (0.03, 0.12), (0.05, 0.20), (0.0, 0.25), (-0.05, 0.20), (-0.03, 0.12), (-0.07, 0.09)], 0.03, 'arc' if k == 0 else 'steel', centre=(-0.27 + 0.27 * k, 1.31, 0.02))
    counter('StationTest', 'limestone', both(blocks(4, 2), circuit('shade', 3), eye('shade', 0.5, 0.60, 0.26, 'bronze')), 'bronze')
    m.blob('orb', (0, 1.50, 0), (0.15, 0.18, 0.15), 'shade', seed=2, sides=6, jitter=0.02, wear=0)

    m.at('TaskBoard')
    m.block('tb', (0, 1.12, 0.02), (1.30, 0.92, 0.08), wood, decor=dict(z=both(planks(4), rect(0.08, 0.50, 0.30, 0.86, 'cream', (0, 1)), rect(0.36, 0.56, 0.56, 0.90, 'canvas', (0, 1)), rect(0.62, 0.46, 0.90, 0.80, 'cream', (0, 1)), rect(0.14, 0.12, 0.42, 0.42, 'canvas', (0, 1)), rect(0.52, 0.10, 0.84, 0.38, 'cream', (0, 1)),
                                                                          *[line([(a, b), (a + 0.14, b)]) for a, b in ((0.11, 0.76), (0.11, 0.68), (0.11, 0.60), (0.39, 0.80), (0.39, 0.72), (0.66, 0.70), (0.66, 0.62), (0.18, 0.32), (0.18, 0.24), (0.57, 0.28), (0.57, 0.20))], shape([(0.76, 0.12), (0.82, 0.12), (0.79, 0.20)], 'scarlet', (1,)), rivets(0.85, 1, 'brass', 0.19, 0.19))))
    for s in (-1, 1):
        m.block('tbpost', (s * 0.62, 0.80, 0.07), (0.12, 1.66, 0.10), wood, turn=(0, 0, s * 2), decor=hatch(0, 0, 1, 0.3))
        m.block('tbroof', (s * 0.40, 1.72, 0.0), (0.88, 0.06, 0.40), 'rust', turn=(0, 0, s * -18), decor=dict(top=corrugate(6), x=None))
    m.at('QuestCrate')
    crate(m, 'qcrate', (0, 0, 0), 0.60, wood, 'brass', mark=both(rect(0.42, 0.24, 0.58, 0.76, 'lattice', (0, 1)), rect(0.24, 0.42, 0.76, 0.58, 'lattice', (0, 1))))

    m.at('SwordStand')
    m.block('ssfoot', (0, 0.05, 0), (0.56, 0.10, 0.40), wood, decor=dict(z=rivets(0.5, 3, 'brass'), top=planks(3)), top=(0.9, 0.86))
    for s in (-1, 1):
        m.block('sspost', (s * 0.17, 0.33, 0), (0.06, 0.50, 0.08), iron, turn=(0, 0, s * 3), decor=rivets(0.5, 1, 'brass'))
        m.plate('ssclaw', [(-0.04, 0), (0.04, 0), (0.05, 0.08), (0.02, 0.05), (-0.02, 0.05), (-0.05, 0.08)], 0.05, brass, centre=(s * 0.18, 0.56, 0), turn=(0, 90, 0))
    m.block('sscradle', (0, 0.55, 0), (0.38, 0.05, 0.07), iron, decor=rivets(0.5, 3, 'brass'))

    m.at('Pad')
    m.arc('pring', 0, 360, 0.72, 0.045, 0.92, 0.0, 12, 'bronze', rivets(0.5, 1, 'brass'), repeat=12, tone='flat')
    m.arc('plit', 0, 360, 0.44, 0.045, 0.72, 0.045, 12, 'lattice', line([(0.0, 0.5), (1, 0.5)], 'lattice', k=0), repeat=12, wear=0)
    m.arc('pmid', 0, 360, 0.30, 0.045, 0.44, 0.045, 12, 'limestone', None, repeat=12, tone='flat')
    m.arc('plit2', 0, 360, 0.0, 0.05, 0.30, 0.045, 12, 'lattice', None, repeat=12, wear=0, tone='light')

    m.at('Gem')
    m.blob('gem', (0, 0, 0), (0.15, 0.24, 0.15), 'alarm', seed=1, sides=6, jitter=0.0, levels=((-1, 0.05), (0.15, 1.0), (0.55, 0.75), (1, 0.05)), wear=0)
    m.at('Column')
    m.loft('column', [(-1.0, 0.62), (-0.2, 0.5), (1.0, 0.02)], 7, 'pearl', axis='y', wear=0, tone='light')
    m.at('Body')
    return m


def door():
    """The panel in every doorway: a lattice weave round a way through. The game tints it, blue for open and red for sealed."""
    m = kit('Door')
    weave = both(*[line([(0.04, 0.06 + 0.14 * k), (0.5, 0.16 + 0.14 * k), (0.96, 0.06 + 0.14 * k)], 'pearl', 1, 1) for k in range(6)],
                 shape([(0.34, 0.10), (0.66, 0.10), (0.66, 0.62), (0.58, 0.76), (0.42, 0.76), (0.34, 0.62)], 'pearl', (1, 0, 0), False), line([(0.34, 0.10), (0.34, 0.62), (0.42, 0.76), (0.58, 0.76), (0.66, 0.62), (0.66, 0.10)], 'pearl', 2, 3), rect(0, 0, 1, 0.03, 'pearl', (3,), False), rect(0, 0.97, 1, 1, 'pearl', (3,), False), line([(0.02, 0), (0.02, 1)], 'pearl', 2, 3), line([(0.97, 0), (0.97, 1)], 'pearl', 2, 3))
    m.at('Panel')
    m.block('panel', (0, 0, 0), (5.0, 4.4, 0.12), 'pearl', decor=weave, tone='dark', wear=0)
    m.at('Body')
    return m


def shapes():
    """Small effects that were spheres: steam, smoke, a gun's flash, a shell, a burst."""
    m = kit('Shapes', 6.0)
    m.at('Puff')
    m.blob('puff', (0, 0, 0), (0.5, 0.46, 0.5), 'white', seed=6, sides=7, decor=hatch(0, 0, 0.6, 0.6), jitter=0.16)
    m.at('Smoke')
    m.blob('smoke', (0, 0, 0), (0.5, 0.46, 0.5), 'ash', seed=11, sides=7, decor=both(hatch(0, 0, 1, 0.7), line([(0.2, 0.7), (0.5, 0.8)], 'ash', k=0)), jitter=0.18)
    for name, glow in (('Burst', 'lamp'),):
        m.at(name)
        for k in range(4):
            with m.frame(turn=(k * 47, k * 61, k * 90 + 20)):
                m.loft('spike', [(-0.58, 0.0), (0.0, 0.20), (0.58, 0.0)], 4, glow, axis='y', tone='light', wear=0)
        m.blob('flare', (0, 0, 0), (0.30, 0.30, 0.30), glow, seed=2, sides=6, tone='light', wear=0)
    for name, glow, case in (('ShellOutlaw', 'arc', 'indigo'), ('ShellAshcloak', 'ember', 'iron')):
        m.at(name)
        m.loft('%s_slug' % name, [(-1.7, 0.0), (-1.0, 0.40), (-0.6, 0.34), (0.5, 0.42), (1.2, 0.30), (1.8, 0.0)], 7, case, axis='z', mats=[glow, glow, case, 'brass', case], decors=[None, None, both(rivets(0.5, 1), bands(glow, (0.3, 0.42), upright=True)), None, None])
        for k in range(3):
            with m.frame(turn=(0, 0, 120 * k)):
                m.prism('%s_fin' % name, [(-1.2, 0.2), (-0.4, 0.3), (-0.8, 0.8), (-1.5, 0.86)], 0.05, case, decor=hatch(0, 0, 1, 0.5))
    m.at('Body')
    return m


SIZES = {'BayYard': 512, 'Bay': 512, 'Landing': 256, 'Door': 128, 'Shapes': 128}

if __name__ == '__main__':
    forge.run([yard, bay, landing, door, shapes], 'Bay', 'EwKit_', 'EwBay.blend', SIZES, columns=8, inked=False)
