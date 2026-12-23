"""Edenward - the starting battlefield, modelled in Blender in the Inkbound Retro style (code drop 50).

    python3 Tools/art/make_battlefield.py [--sheet FILE] [--only Name,Name] [--draft]

Two camps with the same list of pieces, so the builder asks for a Tent and gets the side's own. Outlaws are scrappy
space-western settlers: canvas, weathered wood, rust, indigo paint, nothing straight. The Ashcloak are standard
issue: black iron, ash cloth, crimson, everything symmetrical and sharp. OldEden holds what stood here before either:
ruins, the relic, the trees. A kit is one FBX and one texture, so a whole side draws in a few batches.
Every piece stands on y = 0 at its own origin.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import forge  # noqa: E402
from inkbound import Model  # noqa: E402
from marks import (bands, blocks, both, circuit, corrugate, cracks, drip, eye, folds, grille, hatch, line, panel, patch, planks, rect, rivets,  # noqa: E402
                   shape, spiral, stripes)


def kit(name, unit=14.0):
    m = Model(name)
    m.unit = unit
    return m


def crate(m, key, at, size, mat, band, turn=(0, 0, 0), mark=None):
    m.block(key, (at[0], at[1] + size / 2, at[2]), (size, size, size), mat, turn=turn, decor=dict(z=both(planks(4), bands(band, (0.0, 0.14), (0.86, 1.0)), bands(band, (0.0, 0.12), (0.88, 1.0), upright=True), mark), x=both(planks(4), bands(band, (0.0, 0.14), (0.86, 1.0)), line([(0.12, 0.14), (0.88, 0.86)], None, 2)), top=planks(4)))


# =====================================================================================
# the Outlaws
# =====================================================================================

def outlaw():
    m = kit('Outlaw')
    wood, rust, cloth, blue = 'timber', 'rust', 'canvas', 'indigo'
    skull = both(shape([(0.30, 0.44), (0.70, 0.44), (0.76, 0.60), (0.62, 0.74), (0.38, 0.74), (0.24, 0.60)], 'cream', (0, 1)), rect(0.36, 0.54, 0.46, 0.64, 'bore', ink=False), rect(0.54, 0.54, 0.64, 0.64, 'bore', ink=False), line([(0.42, 0.40), (0.42, 0.46)], None), line([(0.58, 0.40), (0.58, 0.46)], None))

    def tent(name, main, second):
        m.at(name)
        # two sagging sheets over a crooked ridge, with a flap turned back at the front
        for s in (-1, 1):
            rows = []
            for i, (x, y) in enumerate(((1.34, 0.02), (0.86, 0.66), (0.42, 1.18), (0.0, 1.66))):
                rows.append([(s * (x + 0.04 * (j % 2)), y - 0.10 * math.sin(math.pi * j / 4) * (i > 0) + (0.05 if j == 0 and i == 3 else 0), (-1.62 + 0.81 * j) * (-s if True else 1)) for j in range(5)])
            m.sheet('%s_sheet%d' % (main, s), rows, (3.3, 2.1), main, both(folds(4), patch(0.14, 0.30, 0.34, 0.62, second), patch(0.62, 0.12, 0.74, 0.30, 'faded'), drip(second, 0.0, 0.12) if s > 0 else None, cracks(1, 0.3)))
        m.plate('%s_back' % main, [(-1.18, 0.02), (1.18, 0.02), (0.02, 1.58)], 0.02, main, centre=(0, 0, -1.50), decor=both(folds(3), patch(0.42, 0.2, 0.62, 0.42, second)))
        for s in (-1, 1):
            m.plate('%s_flap' % main, [(-1.20, 0.02), (-0.62, 0.02), (-0.30, 0.86), (-0.08, 1.50), (-0.26, 1.32)], 0.02, main, centre=(0, 0, 1.52), turn=(0, 0 if s < 0 else 180, 0), decor=folds(2))
        m.tube('poleA', [(0.05, 0.0, 1.60), (-0.05, 1.96, 1.66)], 0.06, wood, 5, decor=bands(blue, (0.72, 0.80), upright=True))
        m.tube('poleA', [(-0.08, 0.0, -1.60), (0.06, 1.90, -1.70)], 0.06, wood, 5, decor=bands(blue, (0.72, 0.80), upright=True))
        m.tube('ridge', [(0, 1.64, 1.80), (0.02, 1.56, 0), (0, 1.68, -1.84)], 0.05, wood, 5)
        for s, z in ((-1, 1.2), (1, 1.3), (-1, -1.3), (1, -1.1)):
            m.tube('guy', [(s * 0.80, 0.76, z), (s * 1.80, 0.02, z * 1.16)], 0.018, 'canvas', 3, caps=False)
            m.block('peg', (s * 1.82, 0.08, z * 1.17), (0.08, 0.24, 0.08), wood, turn=(0, 0, s * 20), top=(0.7, 0.7))
        # somebody's bedroll and a bucket, and a stovepipe through the roof
        m.tube('roll', [(-0.6, 0.18, 0.4), (-0.6, 0.18, -0.8)], 0.18, 'faded', 6, decor=stripes(3, 'cream', 0, 0.3))
        m.tube('pipe', [(0.52, 0.5, -0.8), (0.52, 1.60, -0.8), (0.62, 2.10, -0.86)], 0.09, rust, 6, decor=rivets(0.5, 2))
        m.loft('hat', [(2.10, 0.18), (2.20, 0.03)], 6, rust, centre=(0.63, 0, -0.87), axis='y', caps=(rust, None))
    tent('Tent', cloth, blue)
    tent('TentB', blue, cloth)

    m.at('Banner')
    m.tube('mast', [(0, 0, 0), (0.05, 3.2, 0.03), (-0.04, 6.0, 0)], [0.10, 0.08, 0.06], wood, 6, decor=both(hatch(0, 0, 1, 0.3), bands(blue, (0.86, 0.92), upright=True)))
    m.tube('yard', [(-0.24, 5.74, 0), (1.36, 5.86, 0)], 0.055, wood, 5)
    flag = both(folds(4), skull, line([(0.08, 0.93), (0.92, 0.93)], 'cream'), patch(0.62, 0.16, 0.86, 0.32, cloth), cracks(2, 0.3))
    m.sheet('flag', [[(0.10 + 0.55 * j, y + (0.18 * (j % 2) if i == 0 else 0), 0.10 * math.sin(j * 2.1 + i * 1.3)) for j in range(3)] for i, y in enumerate((3.0, 3.9, 4.8, 5.80))], (1.1, 2.8), blue, flag, tone='flat')
    m.loft('cap', [(5.98, 0.10), (6.10, 0.16), (6.34, 0.0)], 6, 'brass', centre=(-0.04, 0, 0), axis='y', caps=('brass', None))
    m.blob('cairn', (0.02, 0.12, 0), (0.42, 0.20, 0.38), 'slate', seed=3, sides=6)
    m.tube('stay', [(0, 2.4, 0), (-0.95, 0, 0.5)], 0.016, cloth, 3, caps=False)

    m.at('Barricade')
    board = both(planks(1), hatch(0, 0, 1, 0.3), cracks(1, 0.3))
    m.block('plankA', (0.0, 0.95, 0.0), (3.40, 0.34, 0.09), wood, turn=(0, 0, 3), decor=both(board, rivets(0.5, 2, 'gunmetal', 0.12, 0.90)))
    m.block('plankB', (0.2, 0.50, 0.03), (3.00, 0.32, 0.09), wood, turn=(0, 0, -4), decor=both(board, rect(0.62, 0.0, 0.80, 1.0, blue, (0, 1))))
    m.block('hull', (-0.62, 1.28, -0.05), (1.70, 0.62, 0.07), 'faded', turn=(2, 0, 7), decor=both(panel(0.12), cracks(2, 0.4), rect(0.1, 0.3, 0.5, 0.5, 'cream', (0,), False)), top=(0.82, 1))
    m.block('sheet', (1.02, 1.24, 0.05), (0.90, 0.70, 0.06), rust, turn=(-3, 0, -12), decor=both(corrugate(6), rivets(0.9, 3)))
    for x, h, l in ((-1.5, 1.62, 3), (0.1, 1.78, -2), (1.5, 1.52, 4)):
        m.block('post', (x, h / 2 - 0.05, 0.12), (0.19, h, 0.17), wood, turn=(4, 0, l), decor=hatch(0, 0, 1, 0.3), top=(0.5, 0.5))
    m.tube('strut', [(-1.2, 1.0, 0.1), (-1.3, 0.0, 0.95)], 0.07, wood, 5)
    m.tube('strut', [(1.3, 0.9, 0.1), (1.4, 0.0, 0.90)], 0.07, wood, 5)
    m.loft('tyre', [(-0.13, 0.30), (-0.10, 0.42), (0.10, 0.42), (0.13, 0.30)], 9, 'gunmetal', centre=(0.60, 0.40, 0.26), axis='z', caps=('bore', 'bore'), capdecor=(rivets(0.5, 2),) * 2)

    m.at('Crates')
    crate(m, 'crateA', (0, 0, 0), 0.92, wood, rust, (0, 8, 0), skull)
    crate(m, 'crateB', (1.02, 0, 0.2), 0.70, wood, blue, (0, -14, 0))
    crate(m, 'crateC', (0.28, 0.92, 0.05), 0.58, wood, rust, (0, 31, 4))
    m.loft('keg', [(0.0, 0.26), (0.35, 0.33), (0.70, 0.26)], 8, wood, centre=(-0.72, 0, 0.34), axis='y', decors=[both(planks(2, False, False), bands('gunmetal', (0.6, 0.8), upright=True))] * 2, caps=(None, wood))
    m.block('tarp', (0.62, 0.98, -0.30), (0.9, 0.06, 0.6), 'faded', turn=(20, 10, -24), decor=folds(3))

    m.at('Table')
    m.block('top', (0, 0.82, 0), (2.44, 0.11, 1.24), wood, turn=(0, 0, 2), decor=dict(top=planks(4), x=None))
    for s in (-1, 1):
        m.block('trestle', (s * 0.9, 0.40, 0), (0.12, 0.80, 1.0), wood, decor=dict(x=both(rect(0.2, 0.0, 0.8, 0.62, 'bore', (2, 3)), hatch(0, 0.7, 1, 1))))
    m.block('map', (-0.1, 0.895, 0), (1.5, 0.02, 0.92), 'paper', turn=(0, 7, 2), decor=dict(top=both(line([(0.1, 0.3), (0.3, 0.6), (0.5, 0.45), (0.7, 0.8), (0.9, 0.7)], None), shape([(0.62, 0.2), (0.74, 0.2), (0.68, 0.36)], 'scarlet', (1,)), shape([(0.2, 0.66), (0.32, 0.66), (0.26, 0.82)], blue, (1,)), line([(0.5, 0.05), (0.52, 0.4), (0.48, 0.95)], 'teal'))))
    m.loft('lamp', [(0.90, 0.12), (0.96, 0.12), (1.00, 0.08), (1.22, 0.11), (1.26, 0.10), (1.36, 0.03)], 6, 'brass', centre=(0.86, 0, 0.2), axis='y', mats=['brass', 'brass', 'lamp', 'brass', 'brass'], caps=('brass', 'brass'))
    m.block('mug', (-0.96, 0.92, 0.36), (0.12, 0.14, 0.12), rust, top=(1.1, 1.1))
    m.block('stool', (0.5, 0.25, -1.1), (0.46, 0.50, 0.46), wood, turn=(0, 24, 0), decor=both(rect(0.2, 0, 0.8, 0.7, 'bore', (2, 3))), top=(0.8, 0.8))

    m.at('Watch')
    for x, z, lx, lz in ((-0.9, -0.9, -4, 4), (0.9, -0.9, 5, 4), (-0.9, 0.9, -4, -5), (0.9, 0.9, 4, -4)):
        m.block('leg', (x, 2.2, z), (0.22, 4.6, 0.22), wood, turn=(lz, 0, lx), decor=both(hatch(0, 0, 1, 0.2), rivets(0.9, 1), rivets(0.2, 1)))
    for z, t in ((-1.0, 38), (1.0, -36)):
        m.block('brace', (0, 1.9, z), (0.12, 3.0, 0.10), wood, turn=(0, 0, t))
    m.block('deck', (0, 4.44, 0), (2.70, 0.16, 2.70), wood, turn=(0, 6, 1.5), decor=dict(top=planks(6), bottom=planks(6)))
    for a, h in ((0, 0.9), (90, 1.0), (180, 0.86)):
        with m.frame(turn=(0, a + 6, 0)):
            m.block('rail', (0, 4.52 + h / 2, -1.26), (2.5, h, 0.08), wood if a else 'faded', turn=(0, 0, 2), decor=both(planks(3), cracks(1)))
    for x, z in ((-1.2, -1.2), (1.2, -1.2), (-1.2, 1.2), (1.2, 1.2)):
        m.tube('prop', [(x, 4.5, z), (x * 0.98, 6.44, z)], 0.055, wood, 4)
    m.sheet('awning', [[(-1.62 + 1.08 * j, 6.42 + 0.34 * (1 - abs(i - 1)) - 0.12 * (j % 3 > 0) + 0.05 * j, -1.6 + 1.6 * i) for j in range(4)] for i in range(3)], (3.3, 3.4), cloth, both(folds(4), stripes(4, blue, 0, 0.4), patch(0.6, 0.2, 0.8, 0.4, 'faded')))
    m.block('ladder', (0.2, 2.2, -1.42), (0.62, 4.6, 0.10), wood, turn=(7, 0, 0), decor=dict(z=both(rect(0.2, 0, 0.8, 1, 'bore', (2,), False), *[rect(0.0, 0.06 + 0.12 * k, 1.0, 0.10 + 0.12 * k, wood, (0, 1)) for k in range(8)])))
    m.sheet('pennant', [[(1.22, 5.1 + 0.6 * i, 1.35), (1.75, 5.2 + 0.5 * i, 1.45), (2.3 - 0.2 * i, 5.45 + 0.2 * i, 1.32)] for i in range(3)], (1.1, 1.2), blue, both(folds(2), line([(0.1, 0.5), (0.8, 0.5)], 'cream', 2)))
    m.loft('bell', [(5.74, 0.20), (5.90, 0.15), (6.06, 0.05)], 6, 'brass', centre=(-0.7, 0, -1.2), axis='y', caps=('bore', 'brass'))

    m.at('Rack')
    for x, l in ((-1.2, 5), (1.2, -4)):
        m.block('end', (x, 0.60, 0), (0.12, 1.24, 0.5), wood, turn=(0, 0, l), decor=dict(x=both(rect(0.25, 0.0, 0.75, 0.5, 'bore', (2, 3)))), top=(1, 0.5))
    m.block('bar', (0, 1.12, 0), (2.62, 0.11, 0.12), wood, turn=(0, 0, 2), decor=rivets(0.5, 5))
    m.block('shelf', (0, 0.22, 0.04), (2.4, 0.08, 0.34), wood, decor=hatch(0, 0, 1, 0.4))
    for x, lean, mt in ((-0.8, 6, 'steel'), (-0.3, -4, 'gunmetal'), (0.25, 5, 'rust'), (0.8, -3, 'steel')):
        m.plate('gun', [(-0.05, 0.0), (0.10, 0.02), (0.09, 0.34), (0.05, 0.44), (0.05, 1.16), (-0.03, 1.16), (-0.04, 0.44), (-0.12, 0.30)], 0.035, mt, centre=(x, 0.26, 0.10), turn=(-8, 0, lean), decor=both(rect(0.0, 0.0, 1.0, 0.34, wood), bands('brass', (0.44, 0.50))))

    m.at('WreckHull')
    hull = both(panel(0.10), cracks(3, 0.4), bands(blue, (0.30, 0.44)), rect(0.62, 0.5, 0.84, 0.8, 'bore', (2, 3)), drip(rust, 0.2, 0.06), rivets(0.9, 6))
    with m.frame(at=(0, 0.70, 0), turn=(10, 0, -16)):
        m.prism('fuselage', [(-1.3, -0.6), (-1.1, 0.7), (-0.3, 1.1), (0.9, 0.9), (1.4, 0.1), (1.0, -0.7), (0.0, -0.9)], 1.7, 'faded', decor=both(grille(4, 0.2, 0.8), circuit('ember', 2)), rims={1: ('faded', hull), 2: ('faded', hull), 3: ('faded', both(hull)), 0: ('faded', panel(0.1))}, taper=lambda z, y: 0.86 if y > 0.8 else 1.0)
        m.plate('wing', [(0, 0), (1.9, -0.2), (2.3, 0.3), (1.3, 0.5), (1.0, 0.9), (0, 1.0)], 0.10, 'faded', centre=(1.5, 0.0, 0.5), turn=(70, 16, 10), decor=both(panel(0.1), cracks(2), bands(blue, (0.7, 0.86), upright=True)))
        m.loft('engine', [(-1.0, 0.34), (-0.7, 0.52), (0.4, 0.46), (0.7, 0.30)], 8, rust, centre=(-1.6, 0.4, -0.2), axis='z', caps=('bore', 'bore'), decors=[None, both(rivets(0.5, 3), cracks(1)), None], capdecor=(eye('ember', 0.5, 0.5, 0.26, 'gunmetal'), None))
    m.blob('soil', (0.2, 0.05, 0.5), (2.3, 0.45, 1.5), 'slate', seed=12, sides=8, levels=((-1, 1.0), (0.2, 0.8), (1, 0.4)))
    m.at('WreckDoor')
    m.block('hatch', (0, 0.24, 0), (2.2, 0.14, 1.5), 'faded', turn=(8, 0, 12), decor=dict(top=both(panel(0.12), rect(0.3, 0.35, 0.7, 0.75, 'bore', (2, 3)), cracks(2), bands(blue, (0.0, 0.16)))))
    m.at('WreckStrut')
    m.tube('strutA', [(0, 0.0, -1.5), (0.1, 0.9, 0.1), (0.0, 1.7, 1.3)], [0.22, 0.17, 0.12], rust, 6, decor=both(rivets(0.5, 3), cracks(1)))
    m.loft('footpad', [(-0.12, 0.6), (0.12, 0.5)], 7, 'gunmetal', centre=(0.0, 0.34, -1.6), axis='z', caps=('gunmetal', 'gunmetal'), capdecor=(panel(0.2), None))

    m.at('FallenTower')
    m.block('beamA', (-1.4, 0.95, -1.8), (0.42, 7.0, 0.42), wood, turn=(80, 10, 0), decor=both(hatch(0, 0, 1, 0.4), cracks(2), rivets(0.9, 1)))
    m.block('beamA', (0.4, 0.55, -0.4), (0.42, 6.2, 0.42), wood, turn=(85, 34, 0), decor=both(hatch(0, 0, 1, 0.4), cracks(2)))
    m.block('deckF', (2.0, 0.65, 2.8), (2.7, 0.16, 2.7), wood, turn=(24, 0, 12), decor=dict(top=both(planks(6), rect(0.5, 0.3, 0.8, 0.7, 'bore', (3,))), bottom=planks(6)))
    m.block('stump', (-1.9, 0.5, 2.0), (0.42, 1.2, 0.42), wood, turn=(6, 10, -8), decor=cracks(2), top=(0.5, 0.3))
    m.sheet('rag', [[(0.6 + j * 0.8, 1.30 - 0.30 * i + 0.1 * (j % 2), 1.4 + 0.7 * i) for j in range(3)] for i in range(2, -1, -1)], (1.7, 1.6), blue, both(folds(3), cracks(2)))

    m.at('TornTent')
    m.sheet('canvasA', [[(-1.4 + 0.9 * j, (0.10, 0.62, 0.95 - 0.2 * j)[i] + 0.12 * (j % 2), 1.6 - 1.4 * i) for j in range(4)] for i in range(3)], (2.9, 3.2), cloth, both(folds(4), patch(0.2, 0.3, 0.42, 0.55, blue), cracks(3, 0.5), rect(0.62, 0.5, 0.9, 0.8, 'bore', (3,), False)))
    m.tube('poleT', [(-1.0, 0.0, -1.3), (0.6, 1.25, -0.9)], 0.06, wood, 5)
    m.tube('poleT', [(1.2, 0.1, -1.6), (-0.8, 0.14, 1.6)], 0.06, wood, 5)

    m.at('Target')
    target_piece(m, wood, 'rust', 'cream')

    m.at('Gate')
    stone = both(blocks(6, 1), cracks(2), drip('moss', 0.2, 0.05))
    for s, l, h in ((-1, 1.5, 5.4), (1, -1, 5.2)):
        m.block('pier', (s * 2.4, h / 2 - 0.05, 0), (1.05, h, 1.25), 'limestone', turn=(0, 0, l), decor=both(stone, line([(0.5, 0.1), (0.5, 0.9)], 'arc') if s < 0 else None), top=(0.9, 0.9))
        m.block('plinth', (s * 2.4, 0.3, 0), (1.5, 0.6, 1.7), 'limestone', decor=both(blocks(1, 2), drip('moss', 0.4, 0.2)), top=(0.86, 0.86))
        m.block('capital', (s * 2.4, 6.3, 0), (1.35, 0.72, 1.45), 'limestone', decor=spiral(None, 1.2, 0.34), top=(0.7, 0.7))
        m.tube('post', [(s * 3.2, 0, 0.5), (s * 3.05, 5.0, 0.5)], 0.10, wood, 5)
    m.block('lintel', (0, 5.5, 0), (6.4, 0.95, 1.35), 'limestone', turn=(0, 0, 0.8), decor=both(blocks(1, 5), cracks(3), drip('moss', 0.3, 0.12), circuit('arc', 3)))
    m.plate('crest', [(-0.6, 0), (0, -0.7), (0.6, 0), (0.5, 0.6), (-0.5, 0.6)], 0.14, blue, centre=(0, 6.7, -0.1), decor=both(skull))
    field_piece(m, 'arc')
    m.sheet('drape', [[(-1.8 + 0.9 * j, y - 0.15 * (j % 2), -0.72) for j in range(5)] for y in (4.2, 5.2)], (3.6, 1.0), blue, both(folds(6), line([(0.02, 0.2), (0.98, 0.2)], 'cream')))

    m.at('Gun')
    m.block('bed', (0, 0.55, -0.2), (3.0, 0.44, 4.8), wood, turn=(0, 6, 2), decor=both(planks(2), rivets(0.5, 6, 'gunmetal')))
    cheek = [(-1.6, 0.6), (-1.0, 2.2), (0.3, 3.1), (1.0, 2.9), (1.5, 0.7)]
    m.prism('cheekA', cheek, 0.17, wood, x=-1.0, decor=both(planks(4), rivets(0.8, 3, 'gunmetal'), rect(0.3, 0.2, 0.6, 0.5, rust)))
    m.prism('cheekB', cheek, 0.17, rust, x=1.0, decor=both(corrugate(9), panel(0.08), cracks(2)))
    # the barrel is three different pipes: 38 degrees from the vertical, as the shells leave it
    with m.frame(at=(0, 2.1, 0.55), turn=(38, 0, 0)):
        m.loft('barrel', [(-1.5, 0.45), (-1.2, 0.86), (0.6, 0.80), (0.7, 0.68), (3.0, 0.62), (3.1, 0.78), (4.9, 0.72), (5.15, 0.98)], 9, rust, axis='y', mats=[rust, rust, blue, 'gunmetal', blue, rust, wood],
               decors=[None, both(rivets(0.5, 2), cracks(1), patch(0.2, 0.2, 0.7, 0.8, 'faded', 'steel')), None, both(hatch(0, 0, 1, 0.4), rivets(0.5, 2)), None, both(rivets(0.3, 2), drip(rust, 0, 0)), None], caps=(rust, 'bore'), alt=2)
        m.tube('strap', [(-0.9, 1.0, 0), (-0.98, 2.6, 0.1), (-0.7, 4.0, 0)], 0.10, 'brass', 5)
    for s, r in ((-1, 1.15), (1, 1.0)):
        m.loft('wheel%d' % s, [(-0.16, r * 0.92), (-0.10, r), (0.10, r), (0.16, r * 0.92)], 10, wood, centre=(s * 1.75, r, -0.5), axis='x', caps=(wood, wood), capdecor=(both(*[line([(0.5 + 0.42 * math.cos(a * math.pi / 5), 0.5 + 0.42 * math.sin(a * math.pi / 5)), (0.5, 0.5)], None, 2) for a in range(10)], eye('brass', 0.5, 0.5, 0.12, 'gunmetal')),) * 2)
    m.block('sandbag', (-0.9, 0.2, -2.7), (1.0, 0.4, 0.6), cloth, turn=(0, 10, 0), decor=folds(2), top=(0.8, 0.7))
    m.block('sandbag', (0.3, 0.2, -2.8), (1.0, 0.4, 0.6), cloth, turn=(0, -8, 0), decor=folds(2), top=(0.8, 0.7))
    m.block('sandbag', (-0.3, 0.58, -2.75), (1.0, 0.4, 0.6), cloth, turn=(0, 4, 3), decor=folds(2), top=(0.8, 0.7))
    m.at('Body')
    return m


def target_piece(m, post, rim, face):
    """A training target: a plate of Warden stone on a post, rings painted on by hand. It is shot at from -z."""
    m.block('tpost', (0, 0.70, 0.08), (0.17, 1.44, 0.15), post, turn=(0, 0, 3), decor=hatch(0, 0, 1, 0.3))
    rings = lambda c: [c.poly([(math.cos(a * math.pi / 8) * r, math.sin(a * math.pi / 8) * r) for a in range(16)], mt, (0, 1, 1), True) for r, mt in ((0.47, face), (0.34, rim), (0.21, face), (0.10, rim))]
    m.loft('tplate', [(-0.05, 0.55), (0.05, 0.50)], 12, 'limestone', centre=(0, 1.45, -0.05), axis='z', caps=('limestone', 'limestone'), capdecor=(both(rings, cracks(3, 0.5)), cracks(2)))
    m.block('tfoot', (0, 0.06, 0.06), (0.95, 0.12, 0.30), post, turn=(0, 20, 0), decor=hatch(0, 0, 1, 0.5))
    m.block('tfoot', (0, 0.06, 0.06), (0.95, 0.12, 0.30), post, turn=(0, 110, 0), decor=hatch(0, 0, 1, 0.5))


def field_piece(m, glow):
    """A gate's lit field: a lattice of light with a way through drawn on it."""
    weave = both(*[line([(0.0, 0.06 + 0.13 * k), (0.5, 0.16 + 0.13 * k), (1.0, 0.06 + 0.13 * k)], glow, 1, 0) for k in range(7)], line([(0.5, 0.02), (0.5, 0.98)], glow, 1, 0), *[line([(0.2 + 0.6 * s, 0.0), (0.2 + 0.6 * s, 1.0)], glow, 1, 2) for s in (0, 1)])
    m.plate('field', [(-1.92, 0.02), (1.92, 0.02), (1.92, 5.05), (-1.92, 5.05)], 0.04, glow, decor=weave, scale=0.6)


# =====================================================================================
# the Ashcloak
# =====================================================================================

def ashcloak():
    m = kit('Ashcloak')
    iron, steel, cloth, red = 'iron', 'ashsteel', 'ash', 'crimson'
    # their mark: a shroud of three blades, always square to the ground
    crest = both(shape([(0.50, 0.86), (0.60, 0.50), (0.50, 0.22), (0.40, 0.50)], cloth, (0, 1)), shape([(0.28, 0.72), (0.36, 0.48), (0.32, 0.30), (0.20, 0.52)], cloth, (0, 1)), shape([(0.72, 0.72), (0.64, 0.48), (0.68, 0.30), (0.80, 0.52)], cloth, (0, 1)))
    plate = both(panel(0.08, 'ashsteel'), hatch(0, 0, 1, 0.2))

    def tent(name, main, second):
        m.at(name)
        # a field shelter off a drawing board: a pressed frame, taut cloth, a stripe at regulation height
        side = both(folds(4), bands(second, (0.10, 0.20)), rivets(0.96, 6))
        for s in (-1, 1):
            m.sheet('%s_roof' % main, [[(s * 1.24, 0.90, -s * (-1.62 + 1.08 * j)) for j in range(4)], [(0, 1.72, -s * (-1.62 + 1.08 * j)) for j in range(4)]], (3.24, 1.5), main, both(folds(3), rivets(0.05, 6), bands(second, (0.86, 1.0))))
            m.sheet('%s_wall' % main, [[(s * 1.36, 0.0, -s * (-1.62 + 1.08 * j)) for j in range(4)], [(s * 1.24, 0.90, -s * (-1.62 + 1.08 * j)) for j in range(4)]], (3.24, 0.9), main, side)
            m.plate('%s_door' % main, [(-1.32, 0.0), (-0.46, 0.0), (-0.40, 1.42), (-1.22, 0.90)], 0.02, main, centre=(0, 0, 1.58), turn=(0, 0 if s < 0 else 180, 0), decor=both(folds(2), bands(second, (0.10, 0.18))))
        m.plate('%s_back' % main, [(-1.34, 0.0), (1.34, 0.0), (1.22, 0.90), (0, 1.70), (-1.22, 0.90)], 0.02, main, centre=(0, 0, -1.58), decor=both(folds(4), bands(second, (0.06, 0.12)), crest))
        for z in (-1.66, 1.66):
            for s in (-1, 1):
                m.tube('frame', [(s * 1.40, 0, z), (s * 1.27, 0.94, z), (0, 1.78, z)], 0.055, iron, 4, decor=rivets(0.5, 2, 'ashsteel'))
        m.block('spine', (0, 1.76, 0), (0.12, 0.10, 3.5), iron, decor=rivets(0.5, 6, 'ashsteel'))
        m.block('finial', (0, 2.0, 1.68), (0.14, 0.50, 0.14), iron, top=(0.1, 0.1))
        m.block('finial', (0, 2.0, -1.68), (0.14, 0.50, 0.14), iron, top=(0.1, 0.1))
    tent('Tent', cloth, red)
    tent('TentB', red, iron)

    m.at('Banner')
    m.block('mast', (0, 3.0, 0), (0.14, 6.0, 0.14), iron, decor=rivets(0.5, 1, 'ashsteel'), top=(0.7, 0.7))
    m.block('yard', (0.56, 5.80, 0), (1.44, 0.12, 0.12), iron, decor=rivets(0.5, 4, 'ashsteel'))
    m.plate('flag', [(0.10, 3.10), (0.36, 3.34), (0.62, 2.76), (0.88, 3.34), (1.14, 3.10), (1.14, 5.76), (0.10, 5.76)], 0.02, red, decor=both(folds(4), crest, line([(0.04, 0.95), (0.96, 0.95)], cloth), line([(0.06, 0.2), (0.06, 0.9)], iron), line([(0.94, 0.2), (0.94, 0.9)], iron)))
    m.block('spike', (0, 6.24, 0), (0.24, 0.56, 0.10), steel, top=(0.05, 0.4))
    m.block('base', (0, 0.14, 0), (0.80, 0.28, 0.80), iron, decor=plate, top=(0.6, 0.6))

    m.at('Barricade')
    m.prism('wedge', [(-0.10, 0.0), (0.10, 1.10), (0.26, 1.46), (0.34, 1.46), (0.36, 0.0)], 1.66, iron, decor=rivets(0.5, 2, 'ashsteel'), rims={0: (iron, both(plate, *[rect(0.10, 0.06 + 0.32 * k, 0.86, 0.22 + 0.32 * k, 'bore', (2, 3)) for k in range(0)], bands(red, (0.44, 0.56), upright=False), cracks(1))), 1: (steel, stripes(8, 'bore', 0.6, 0.5))})
    for s in (-1, 1):
        m.block('buttress', (s * 1.30, 0.42, 0.62), (0.18, 0.84, 0.66), steel, decor=rivets(0.5, 2, 'ashsteel'), top=(1, 0.12), lean=(0, -0.28))
        m.block('spur', (s * 1.10, 1.56, 0.12), (0.16, 0.44, 0.16), iron, turn=(-30, 0, 0), top=(0.1, 0.1))
    m.block('spur', (0, 1.56, 0.12), (0.16, 0.44, 0.16), iron, turn=(-30, 0, 0), top=(0.1, 0.1))
    m.block('slit', (0, 1.16, 0.10), (0.90, 0.14, 0.30), 'bore', decor=line([(0.1, 0.5), (0.9, 0.5)], 'alarm'))

    m.at('Crates')
    box = dict(z=both(panel(0.12, 'ashsteel'), crest), x=both(panel(0.12, 'ashsteel'), bands(red, (0.42, 0.56))), top=both(panel(0.12, 'ashsteel'), rect(0.36, 0.36, 0.64, 0.64, 'bore', (2, 3))))
    for at, s, t in (((0, 0, 0), 0.92, 0), ((1.04, 0, 0.0), 0.92, 0), ((0.0, 0.92, 0.0), 0.92, 0)):
        m.block('case', (at[0], at[1] + s / 2, at[2]), (s, s * 0.96, s), steel if at[1] == 0 else iron, decor=box, top=(0.94, 0.94))
    m.block('ammo', (1.04, 1.06, 0.0), (0.74, 0.30, 0.50), iron, turn=(0, 12, 0), decor=both(rivets(0.5, 4, 'brass'), hatch(0, 0, 1, 0.4)), top=(0.92, 0.9))

    m.at('Table')
    m.block('top', (0, 0.82, 0), (2.44, 0.10, 1.24), steel, decor=dict(top=panel(0.06, 'ashsteel'), x=None))
    for s in (-1, 1):
        m.block('leg', (s * 0.92, 0.39, 0), (0.12, 0.78, 1.0), iron, decor=dict(x=both(rect(0.24, 0.0, 0.76, 0.80, 'bore', (2, 3)))))
    m.block('map', (0, 0.88, 0), (1.6, 0.02, 0.92), 'paper', decor=dict(top=both(*[line([(0.1 * k, 0.0), (0.1 * k, 1.0)], 'paper', k=2) for k in range(1, 10)], line([(0.1, 0.3), (0.4, 0.6), (0.7, 0.5), (0.9, 0.8)], None), shape([(0.62, 0.2), (0.74, 0.2), (0.68, 0.36)], red, (1,)), rect(0.2, 0.6, 0.3, 0.76, 'indigo'))))
    m.block('lampbase', (0.92, 0.96, 0.24), (0.24, 0.18, 0.24), iron, top=(0.6, 0.6))
    m.block('lamp', (0.92, 1.18, 0.24), (0.16, 0.26, 0.16), 'lamp', decor=both(line([(0.5, 0), (0.5, 1)], None), line([(0, 0.5), (1, 0.5)], None)))
    m.block('lamphat', (0.92, 1.36, 0.24), (0.30, 0.10, 0.30), iron, top=(0.2, 0.2))
    m.block('bench', (0, 0.24, -1.1), (1.8, 0.48, 0.40), iron, decor=both(rect(0.14, 0, 0.86, 0.7, 'bore', (2, 3))))

    m.at('Watch')
    m.block('shaft', (0, 2.2, 0), (1.9, 4.4, 1.9), iron, decor=both(plate, line([(0.1, 0.05), (0.9, 0.95)], steel, 2), line([(0.9, 0.05), (0.1, 0.95)], steel, 2), rect(0.40, 0.70, 0.60, 0.78, 'alarm', (1, 2))), top=(0.72, 0.72))
    m.block('deck', (0, 4.50, 0), (2.7, 0.24, 2.7), steel, decor=both(rivets(0.5, 6, 'ashsteel')), wide=(0.8, 0.8))
    for a in range(4):
        with m.frame(turn=(0, a * 90, 0)):
            m.block('parapet', (0, 5.02, -1.26), (2.6, 0.80, 0.14), iron, decor=both(panel(0.12, 'ashsteel'), bands(red, (0.0, 0.12))), top=(1.06, 1), lean=(0, -0.08))
            m.block('corner', (1.22, 5.55, -1.22), (0.22, 1.9, 0.22), iron, decor=rivets(0.5, 1, 'ashsteel'))
    m.block('roof', (0, 6.78, 0), (3.2, 0.62, 3.2), iron, decor=both(rivets(0.2, 6, 'ashsteel'), hatch(0, 0, 1, 0.4)), top=(0.2, 0.2))
    m.block('spire', (0, 7.4, 0), (0.18, 0.9, 0.18), steel, top=(0.1, 0.1))
    m.block('searchlight', (0, 5.72, -1.1), (0.56, 0.50, 0.46), steel, turn=(12, 0, 0), decor=dict(back=eye('lamp', 0.5, 0.5, 0.36, 'iron')))
    m.plate('drop', [(-0.36, 0.0), (0, -0.5), (0.36, 0.0), (0.36, 1.9), (-0.36, 1.9)], 0.02, red, centre=(0, 2.4, -0.98), turn=(-3, 0, 0), decor=both(folds(2), crest))

    m.at('Rack')
    for s in (-1, 1):
        m.block('end', (s * 1.2, 0.62, 0), (0.12, 1.24, 0.5), iron, decor=dict(x=rect(0.25, 0.0, 0.75, 0.6, 'bore', (2, 3))), top=(1, 0.6))
    m.block('bar', (0, 1.14, 0), (2.5, 0.12, 0.16), steel, decor=rivets(0.5, 6, 'brass'))
    m.block('shelf', (0, 0.22, 0.04), (2.4, 0.10, 0.36), iron, decor=line([(0, 0.5), (1, 0.5)], red))
    for k in range(5):
        m.plate('gun', [(-0.05, 0.0), (0.08, 0.0), (0.09, 0.36), (0.05, 0.42), (0.04, 1.22), (-0.04, 1.22), (-0.05, 0.42), (-0.10, 0.34)], 0.035, iron, centre=(-0.88 + 0.44 * k, 0.26, 0.10), turn=(-8, 0, 0), decor=both(rect(0.0, 0.0, 1.0, 0.32, steel), bands(red, (0.40, 0.46))))

    m.at('WreckHull')
    hull = both(panel(0.10, 'ashsteel'), cracks(3, 0.4), bands(red, (0.30, 0.42)), rect(0.62, 0.5, 0.84, 0.8, 'bore', (2, 3)))
    with m.frame(at=(0, 0.72, 0), turn=(12, 0, 15)):
        m.block('pod', (0, 0.1, 0), (3.5, 1.7, 2.1), iron, decor=dict(z=hull, x=both(panel(0.14, 'ashsteel'), grille(4, 0.2, 0.7)), top=both(panel(0.1, 'ashsteel'), crest)), top=(0.82, 0.76))
        for s in (-1, 1):
            m.prism('strake', [(-1.3, -0.3), (-0.9, 0.5), (0.2, 0.9), (-0.5, 1.5), (-1.5, 1.1)], 0.10, steel, x=s * 1.55, decor=rivets(0.5, 3, 'ashsteel'))
        m.loft('engine', [(-0.6, 0.62), (0.2, 0.44)], 6, steel, centre=(0, 0.1, -1.2), axis='z', caps=('bore', None), capdecor=(eye('ember', 0.5, 0.5, 0.3, 'iron'), None))
    m.blob('soil', (0.2, 0.05, 0.4), (2.4, 0.45, 1.6), 'loam', seed=12, sides=8, levels=((-1, 1.0), (0.2, 0.8), (1, 0.4)))
    m.at('WreckDoor')
    m.block('hatch', (0, 0.22, 0), (2.2, 0.16, 1.5), iron, turn=(6, 0, 10), decor=dict(top=both(panel(0.12, 'ashsteel'), crest, cracks(2))), top=(0.92, 0.92))
    m.at('WreckStrut')
    m.block('strutA', (0, 0.9, 0), (0.34, 3.2, 0.34), steel, turn=(56, 0, 0), decor=both(rivets(0.5, 2, 'ashsteel'), cracks(1)), top=(0.6, 0.6))
    m.block('footpad', (0, 0.3, -1.4), (1.0, 0.22, 1.0), iron, turn=(60, 0, 0), decor=dict(top=panel(0.2, 'ashsteel'), bottom=panel(0.2, 'ashsteel')), top=(0.8, 0.8))

    m.at('FallenTower')
    m.block('shaftF', (-0.6, 0.86, -0.8), (1.5, 6.4, 1.5), iron, turn=(82, 14, 0), decor=both(plate, line([(0.1, 0.05), (0.9, 0.95)], steel, 2), cracks(3, 0.5)), top=(0.8, 0.8))
    m.block('deckF', (1.4, 0.60, 3.1), (2.7, 0.24, 2.7), steel, turn=(26, 0, 12), decor=dict(top=both(panel(0.08, 'ashsteel'), cracks(3)), bottom=panel(0.08, 'ashsteel')))
    m.block('parapetF', (-1.9, 0.34, 2.4), (2.2, 0.76, 0.14), iron, turn=(-62, 30, 0), decor=both(panel(0.12, 'ashsteel'), bands(red, (0.0, 0.12))))
    m.block('stump', (-2.4, 0.5, -3.4), (1.5, 1.1, 1.5), iron, turn=(0, 14, 4), decor=both(plate, cracks(2)), mats=dict(top='bore'), top=(0.94, 0.8))

    m.at('TornTent')
    m.sheet('canvasA', [[(-1.4 + 0.9 * j, (0.08, 0.66, 0.92 - 0.24 * j)[i] + 0.10 * (j % 2), 1.6 - 1.4 * i) for j in range(4)] for i in range(3)], (2.9, 3.2), cloth, both(folds(4), bands(red, (0.10, 0.20)), cracks(3, 0.5), rect(0.62, 0.5, 0.9, 0.8, 'bore', (3,), False)))
    m.tube('frameT', [(-1.4, 0.0, -1.2), (-1.1, 0.9, -1.1), (0.2, 1.3, -0.8)], 0.055, iron, 4)
    m.tube('frameT', [(1.4, 0.05, -1.4), (0.8, 0.12, 0.2), (-0.8, 0.10, 1.5)], 0.055, iron, 4)

    m.at('Target')
    target_piece(m, iron, red, cloth)

    m.at('Gate')
    for s in (-1, 1):
        m.block('pier', (s * 2.4, 2.7, 0), (1.10, 5.4, 1.4), iron, decor=both(plate, rect(0.36, 0.10, 0.64, 0.86, red), line([(0.5, 0.14), (0.5, 0.82)], 'alarm')), top=(0.84, 0.84))
        m.block('capital', (s * 2.4, 5.9, 0), (1.3, 1.3, 1.5), steel, decor=both(panel(0.16, 'ashsteel')), top=(0.2, 0.5))
        m.block('wall', (s * 7.0, 2.2, 0.2), (8.2, 4.4, 1.1), iron, decor=dict(z=both(*[both(rect(0.02 + 0.25 * k, 0.08, 0.23 + 0.25 * k, 0.84, iron, (0, 1, 2)), rivets(0.76, 2, 'ashsteel', 0.05 + 0.25 * k, 0.20 + 0.25 * k)) for k in range(4)], bands(red, (0.90, 1.0)))), top=(1, 0.8))
        for k in range(4):
            m.block('merlon', (s * (3.9 + 1.9 * k), 4.72, 0.2), (1.0, 0.72, 0.9), iron, decor=rivets(0.4, 2, 'ashsteel'), top=(0.9, 0.5))
        m.block('tower', (s * 11.5, 4.1, 0.2), (2.6, 8.2, 2.6), iron, decor=both(blocks(6, 1, 0), panel(0.05, 'ashsteel'), rect(0.38, 0.70, 0.62, 0.80, 'alarm', (1, 2))), top=(0.86, 0.86))
        m.block('towertop', (s * 11.5, 8.6, 0.2), (2.9, 0.9, 2.9), steel, decor=both(rivets(0.5, 5, 'ashsteel')), wide=(0.8, 0.8))
        m.block('towercap', (s * 11.5, 9.9, 0.2), (2.4, 1.8, 2.4), iron, decor=hatch(0, 0, 1, 0.5), top=(0.05, 0.05))
        m.plate('drop', [(-0.6, 0.0), (0, -0.7), (0.6, 0.0), (0.6, 3.6), (-0.6, 3.6)], 0.03, red, centre=(s * 11.5, 3.6, -1.24), decor=both(folds(3), crest))
    m.block('lintel', (0, 5.55, 0), (6.6, 1.0, 1.4), iron, decor=both(rivets(0.86, 9, 'ashsteel'), rivets(0.14, 9, 'ashsteel'), bands(red, (0.40, 0.60))), top=(0.94, 0.9))
    m.plate('crest', [(0, -0.6), (0.9, 0.1), (0.7, 1.0), (0, 1.6), (-0.7, 1.0), (-0.9, 0.1)], 0.16, red, centre=(0, 6.4, -0.1), decor=crest)
    field_piece(m, 'alarm')

    m.at('Works')
    m.block('wall', (0, 1.95, 0), (1.1, 4.1, 16.0), iron, decor=dict(x=both(*[both(rect(0.01 + 0.125 * k, 0.06, 0.115 + 0.125 * k, 0.84, iron, (0, 1, 2)), rivets(0.74, 2, 'ashsteel', 0.03 + 0.125 * k, 0.09 + 0.125 * k)) for k in range(8)], bands(red, (0.90, 1.0)))), top=(0.8, 1), scale=0.7)
    for k in range(6):
        m.block('merlon', (0, 4.36, -6.6 + 2.5 * k), (0.9, 0.72, 1.3), iron, decor=rivets(0.4, 2, 'ashsteel'), top=(0.5, 0.9))
    m.block('tower', (0, 3.5, 9.2), (2.8, 7.2, 2.8), iron, decor=both(blocks(6, 1, 0), panel(0.05, 'ashsteel'), rect(0.38, 0.70, 0.62, 0.80, 'alarm', (1, 2))), top=(0.86, 0.86))
    m.block('towertop', (0, 7.5, 9.2), (3.0, 0.8, 3.0), steel, decor=rivets(0.5, 5, 'ashsteel'), wide=(0.8, 0.8))
    m.block('towercap', (0, 8.6, 9.2), (2.4, 1.5, 2.4), iron, decor=hatch(0, 0, 1, 0.5), top=(0.05, 0.05))
    for s in (-1, 1):
        m.plate('drop', [(-0.6, 0.0), (0, -0.7), (0.6, 0.0), (0.6, 3.6), (-0.6, 3.6)], 0.03, red, centre=(s * 1.40, 3.1, 9.2), turn=(0, 90, 0), decor=both(folds(3), crest))

    m.at('Gun')
    m.block('bed', (0, 0.42, 0), (4.0, 0.84, 4.6), steel, decor=both(panel(0.14, 'ashsteel'), rivets(0.8, 8, 'ashsteel')), top=(0.9, 0.9))
    for s in (-1, 1):
        m.prism('yoke', [(-1.2, 0.8), (-0.7, 2.6), (0.4, 3.2), (1.1, 2.7), (1.6, 0.8)], 0.26, iron, x=s * 1.16, decor=both(panel(0.12, 'ashsteel'), eye('alarm', 0.5, 0.55, 0.12, 'ashsteel')))
        m.block('foot', (s * 2.1, 0.2, 1.6), (0.8, 0.4, 1.0), iron, decor=rivets(0.5, 2, 'ashsteel'), top=(0.7, 0.7))
        m.block('foot', (s * 2.1, 0.2, -1.6), (0.8, 0.4, 1.0), iron, decor=rivets(0.5, 2, 'ashsteel'), top=(0.7, 0.7))
    with m.frame(at=(0, 2.1, 0.55), turn=(38, 0, 0)):
        m.loft('barrel', [(-1.6, 0.70), (-1.3, 1.0), (0.9, 0.96), (1.0, 0.84), (3.6, 0.78), (3.7, 0.96), (4.3, 0.96), (4.4, 0.80), (4.9, 0.80), (5.1, 1.0)], 8, iron, axis='y', mats=[iron, iron, steel, iron, red, red, red, iron, steel], decors=[None, both(rivets(0.5, 2, 'ashsteel')), None, both(rivets(0.3, 2, 'ashsteel'), hatch(0, 0, 1, 0.4)), None, None, None, None, None], caps=(steel, 'bore'))
    m.block('shield', (0, 2.3, 2.5), (4.3, 2.7, 0.22), iron, turn=(-14, 0, 0), decor=dict(z=both(panel(0.08, 'ashsteel'), rect(0.36, 0.0, 0.64, 1.0, 'bore', (2, 3)), shape([(0.06, 0.2), (0.30, 0.2), (0.30, 0.5), (0.18, 0.7), (0.06, 0.5)], red, (0, 1, 2)), shape([(0.94, 0.2), (0.70, 0.2), (0.70, 0.5), (0.82, 0.7), (0.94, 0.5)], red, (0, 1, 2)))), top=(0.8, 1))
    for k in range(3):
        m.loft('round', [(0.0, 0.24), (0.9, 0.24), (1.3, 0.04)], 6, steel, centre=(-1.5 + 0.55 * k, 0.84, -1.9), axis='y', mats=[steel, red], caps=(None, red))
    m.at('Body')
    return m


# =====================================================================================
# what stood here before: Old-Eden stone, the relic, the trees
# =====================================================================================

def oldeden():
    m = kit('OldEden')
    stone, metal, glow = 'limestone', 'bronze', 'lattice'
    course = both(blocks(5, 1), cracks(3, 0.4), drip('moss', 0.25, 0.05))

    def pillar(x, top=4.6, lean=1.5, broken=False):
        m.block('pillar', (x, top / 2 - 0.05, 0), (1.0, top, 1.0), stone, turn=(0, 0, lean), decor=dict(z=both(course, line([(0.5, 0.05), (0.5, 0.42), (0.7, 0.5), (0.7, 0.9)], glow)), x=course), top=(0.88, 0.88), mats=dict(top='moss') if broken else None)
        m.block('foot', (x, 0.28, 0), (1.5, 0.62, 1.5), stone, decor=both(blocks(1, 2), drip('moss', 0.4, 0.2)), top=(0.8, 0.8))
        m.block('collar', (x + math.radians(-lean) * 3.4, 3.7, 0), (1.12, 0.24, 1.12), metal, turn=(0, 0, lean), decor=rivets(0.5, 3, 'brass'))
    beam = both(blocks(1, 4), cracks(3), drip('moss', 0.35, 0.16), spiral(None, 1.4, 0.36))
    m.at('Ruin0')
    pillar(-2.0)
    pillar(2.0, 4.6, -1)
    m.block('lintel', (0, 4.86, 0), (5.7, 0.95, 1.15), stone, turn=(0, 0, 0.8), decor=beam, top=(0.94, 0.9), mats=dict(top='moss'))
    m.blob('bush', (1.5, 5.4, 0.1), (0.7, 0.35, 0.5), 'leaf', seed=4, sides=6)
    m.tube('vine', [(1.9, 5.3, -0.6), (2.0, 4.0, -0.66), (1.85, 2.9, -0.60)], [0.08, 0.06, 0.02], 'leaf', 4)
    m.block('rubble', (0.9, 0.2, -0.9), (0.7, 0.44, 0.6), stone, turn=(6, 30, 8), decor=cracks(1), top=(0.8, 0.8))
    m.at('Ruin1')
    pillar(-2.0)
    m.block('halflintel', (-0.9, 4.75, 0), (2.9, 0.95, 1.15), stone, turn=(0, 0, -6), decor=beam, top=(0.90, 0.9))
    m.block('pillar', (2.4, 0.52, 0.8), (1.0, 4.2, 1.0), stone, turn=(84, 25, 10), decor=course, top=(0.88, 0.88))
    m.block('rubbleB', (1.1, 0.40, -1.4), (1.3, 0.80, 1.0), stone, turn=(8, 40, 12), decor=both(cracks(2), spiral(None, 1.2, 0.3)), top=(0.86, 0.8))
    m.block('rubble', (3.6, 0.2, -0.9), (0.7, 0.44, 0.6), stone, turn=(6, 70, 8), decor=cracks(1), top=(0.8, 0.8))
    m.blob('bush', (2.6, 1.0, 1.0), (0.8, 0.32, 0.9), 'leaf', seed=4, sides=6)
    m.at('Ruin2')
    pillar(-2.0, 4.6, 1.5, True)
    m.block('cap', (-2.1, 4.80, 0), (1.5, 0.52, 1.5), stone, turn=(0, 12, 3), decor=both(cracks(1), drip('moss', 0.4, 0.3)), top=(0.8, 0.8), mats=dict(top='moss'))
    m.loft('head', [(0.0, 0.62), (0.4, 0.70), (1.0, 0.56), (1.3, 0.22)], 7, stone, centre=(0.9, -0.08, 0.5), axis='y', decors=[cracks(1), both(eye(glow, 0.5, 0.5, 0.24, metal), cracks(1)), drip('moss', 0.5, 0.2)], caps=(None, 'moss'), alt=3)
    m.block('rubble', (-0.6, 0.2, -1.1), (0.7, 0.44, 0.6), stone, turn=(6, 10, 8), decor=cracks(1), top=(0.8, 0.8))

    # the relic: ringed stone 44 m across, each ring a little higher toward the middle
    m.at('RelicBase')
    rim = both(blocks(1, 3), cracks(2), drip('moss', 0.3, 0.1), line([(0.0, 0.2), (0.3, 0.2), (0.3, 0.7), (0.7, 0.7), (0.7, 0.2), (1.0, 0.2)], glow))
    m.arc('r_side', 0, 360, 22.2, -0.6, 22.0, 0.60, 32, stone, both(blocks(2, 2), cracks(1)), out=True, repeat=16)
    m.arc('r_outer', 0, 360, 18.0, 0.60, 22.0, 0.60, 32, stone, rim, repeat=16, tone='flat')
    m.arc('r_glow', 0, 360, 17.0, 0.62, 18.0, 0.62, 32, glow, line([(0, 0.5), (1, 0.5)], glow, k=0), repeat=32, wear=0)
    m.arc('r_step', 0, 360, 17.0, 0.60, 17.0, 1.05, 32, metal, rivets(0.5, 4, 'brass'), out=True, repeat=16)
    m.arc('r_mid', 0, 360, 12.0, 1.05, 17.0, 1.05, 32, metal, both(panel(0.10, 'brass'), circuit(glow, 2), cracks(2)), repeat=16, tone='flat')
    m.arc('r_glow', 0, 360, 11.0, 1.07, 12.0, 1.07, 32, glow, None, repeat=32, wear=0)
    m.arc('r_step2', 0, 360, 11.0, 1.05, 11.0, 1.60, 24, stone, blocks(1, 2), out=True, repeat=12)
    m.arc('r_inner', 0, 360, 5.5, 1.60, 11.0, 1.60, 24, stone, both(blocks(2, 1), spiral(None, 1.5, 0.3), cracks(2), drip('moss', 0.2, 0.05)), repeat=12, tone='flat')
    m.arc('r_rim', 0, 360, 4.5, 1.72, 5.5, 1.60, 16, 'bore', rivets(0.5, 2, 'brass'), repeat=16)
    m.arc('r_heart', 0, 360, 0.0, 1.70, 4.5, 1.72, 16, glow, None, repeat=16, wear=0, tone='light')
    for k in range(8):
        with m.frame(turn=(0, 45 * k + 22.5, 0)):
            m.prism('claw', [(5.0, 1.6), (5.4, 3.2), (4.2, 4.6), (2.2, 5.2), (2.0, 4.8), (3.6, 4.0), (4.2, 3.0), (4.0, 1.6)], 0.40, stone if k % 2 else metal, decor=both(cracks(2), rivets(0.6, 3, 'brass'), line([(0.7, 0.05), (0.8, 0.5), (0.3, 0.85)], glow)), taper=lambda z, y: 0.4 if z < 2.4 else 1.0)
    m.at('RelicCore')
    m.blob('core', (0, 2.9, 0), (1.3, 1.7, 1.3), glow, seed=2, sides=7, levels=((-1, 0.2), (-0.2, 1.0), (0.4, 0.8), (1, 0.1)), decor=line([(0.5, 0.0), (0.5, 1.0)], glow, k=0), jitter=0.06)
    m.at('Beam')
    m.loft('beam', [(2.0, 0.42), (60.0, 0.34), (182.0, 0.10)], 6, glow, axis='y', tone='light', scale=0.05, wear=0)
    wall = both(blocks(5, 2), cracks(3), drip('moss', 0.2, 0.06))
    m.at('RelicWall')
    m.block('shardA', (0, 5.0, 0), (5.3, 10.6, 1.4), stone, decor=dict(z=both(wall, rect(0.06, 0.66, 0.94, 0.70, glow), spiral(None, 1.6, 0.24)), x=blocks(6, 1)), top=(0.62, 0.7), lean=(0.8, 0), scale=0.8)
    m.block('shardband', (0, 2.6, 0), (5.2, 0.5, 1.6), metal, decor=rivets(0.5, 7, 'brass'))
    m.at('RelicFallen')
    m.block('shardB', (0, 0.9, 0.6), (5.3, 3.4, 1.4), stone, turn=(68, 8, 0), decor=dict(z=both(wall, rect(0.0, 0.40, 0.7, 0.46, glow)), x=blocks(3, 1)), top=(0.8, 0.8))
    m.block('rubbleB', (2.2, 0.36, -1.5), (1.3, 0.80, 1.0), stone, turn=(8, 40, 12), decor=both(cracks(2), spiral(None, 1.2, 0.3)), top=(0.86, 0.8))
    m.at('Line')
    m.block('line', (0, 0.03, 0), (0.42, 0.08, 1.0), glow, top=(0.6, 1), wear=0)

    # the trees of the slate ridge: a garden world's, so even the wild ones grow in tiers
    m.at('Tree0')
    m.tube('trunkA', [(0, -0.1, 0), (0.16, 1.7, 0.08), (0.0, 3.4, 0)], [0.34, 0.22, 0.16], 'bark', 6, decor=both(hatch(0, 0, 1, 0.4), cracks(1)))
    for y, r, h in ((2.6, 1.7, 0.75), (3.8, 1.35, 0.7), (4.9, 0.85, 0.7)):
        m.loft('tier', [(y - 0.25, r * 0.55), (y, r), (y + h * 0.5, r * 0.85), (y + h, r * 0.3)], 7, 'leaf', axis='y', phase=y, decors=[None, both(hatch(0, 0, 0.5, 1)), both(hatch(0, 0, 0.3, 1), line([(0.4, 0.2), (0.7, 0.5)], 'leaf', k=0))], caps=('leaf', 'leaf'), tone='fall', spokes=[1.0, 0.86, 1.08])
    m.at('Tree1')
    m.tube('trunkB', [(0, -0.1, 0), (-0.3, 1.2, 0.1), (0.35, 2.6, 0.0), (0.15, 3.6, 0.1)], [0.40, 0.26, 0.20, 0.12], 'bark', 6, decor=both(hatch(0, 0, 1, 0.4), cracks(1)))
    m.tube('bough', [(0.2, 2.2, 0), (1.1, 2.9, 0.4)], [0.14, 0.06], 'bark', 5)
    m.blob('crownA', (-0.1, 4.0, 0), (1.55, 1.05, 1.45), 'leaf', seed=21, sides=8, decor=both(hatch(0, 0, 0.5, 1), line([(0.3, 0.6), (0.6, 0.75)], 'leaf', k=0)))
    m.blob('crownB', (1.2, 3.3, 0.45), (0.85, 0.6, 0.8), 'leaf', seed=5, sides=7, decor=hatch(0, 0, 0.5, 1))
    m.blob('crownB', (-0.5, 5.0, 0.2), (0.80, 0.6, 0.8), 'leaf', seed=9, sides=7, decor=hatch(0, 0, 0.5, 1))
    m.at('Tree2')
    m.tube('trunkA', [(0, -0.1, 0), (0.05, 1.5, 0), (0.1, 2.6, 0)], [0.30, 0.20, 0.16], 'bark', 6, decor=both(hatch(0, 0, 1, 0.4), cracks(1)))
    # a trimmed one: whatever clipped it did so centuries ago and it kept the shape
    m.block('topiary', (0.05, 3.2, 0), (2.2, 1.5, 2.2), 'leaf', turn=(0, 20, 2), decor=both(hatch(0, 0, 0.4, 1), hatch(0.5, 0, 1, 0.3), line([(0.2, 0.8), (0.4, 0.86)], 'leaf', k=0)), top=(0.8, 0.8))
    m.blob('crownB', (0.1, 4.6, 0), (0.95, 0.75, 0.95), 'leaf', seed=14, sides=7, decor=hatch(0, 0, 0.5, 1))
    for name, seed, r in (('Rock0', 31, (1.0, 0.7, 0.8)), ('Rock1', 44, (0.6, 0.9, 0.6))):
        m.at(name)
        m.blob('rock%s' % name[-1], (0, r[1] * 0.6, 0), r, 'slate', seed=seed, sides=6, jitter=0.2, decor=both(cracks(1), hatch(0, 0, 0.5, 0.5)))
    m.at('Scorch')
    m.arc('scorch', 0, 360, 0.0, 0.02, 7.5, 0.0, 18, 'basalt', both(cracks(2, 0.5), hatch(0.0, 0.0, 1.0, 0.7, 4)), repeat=6, tone='dark')
    m.at('Body')
    return m


# =====================================================================================
# the people
# =====================================================================================

def person(name, coat, trim, leather, metal, skin, hair, hat, chest='bandolier', cape=None, prop=None, beard=False, glasses=False, bulk=1.0, tall=1.0, female=False):
    """Someone to talk to: big boots, big hands, a face with an opinion. Built facing +z, about 2 m tall."""
    m = Model(name)
    m.unit = 6.0
    b = bulk
    stitch = line([(0.1, 0.06), (0.9, 0.06)], trim)
    with m.frame(size=(1, tall, 1)):
        for s in (-1, 1):
            m.block('boot', (s * 0.17, 0.13, 0.05), (0.20, 0.26, 0.40), leather, decor=both(line([(0.0, 0.18), (1.0, 0.18)], None), rivets(0.7, 2, 'brass')), top=(0.92, 0.62), lean=(0, -0.06))
            m.tube('shin', [(s * 0.17, 0.22, 0.0), (s * 0.16, 0.52, 0.02)], [0.12, 0.13], leather, 6, decor=both(bands(metal, (0.45, 0.62), upright=True)))
            m.tube('thigh', [(s * 0.16, 0.50, 0.02), (s * 0.12, 0.88, 0.0)], [0.12, 0.15], 'plum' if coat != 'plum' else 'gunmetal', 6, decor=folds(2))
        # the coat: a skirt that flares over the legs, a belt, a chest wider than it needs to be
        m.loft('skirt', [(0.62, 0.36 * b), (0.96, 0.24 * b)], 8, coat, axis='y', squash=(1.0, 0.82), decors=[both(folds(2), stitch, cracks(1, 0.3))], caps=('bore', None), alt=2)
        m.loft('belt', [(0.93, 0.255 * b), (1.03, 0.255 * b)], 8, leather, axis='y', squash=(1.0, 0.82), decors=[rivets(0.5, 1, 'brass')])
        m.loft('chest', [(1.02, 0.24 * b), (1.30, 0.34 * b), (1.50, 0.33 * b), (1.60, 0.14)], 8, coat, axis='y', squash=(1.08, 0.74), decors=[both(folds(1)), both(folds(1), line([(0.05, 0.5), (0.95, 0.5)], trim)), None], caps=(None, coat), alt=2)
        m.block('buckle', (0, 0.98, 0.215 * b), (0.14, 0.12, 0.05), 'brass', decor=panel(0.2, None))
        if chest == 'bandolier':
            m.block('bandolier', (0.02, 1.26, 0.04), (0.14, 0.78, 0.50 * b), leather, turn=(0, 0, 32), decor=dict(front=rivets(0.5, 1, 'brass'), z=both(*[rect(0.2, 0.08 + 0.17 * k, 0.8, 0.16 + 0.17 * k, 'brass') for k in range(5)])), skip=('top', 'bottom'))
        elif chest == 'plate':
            m.block('breast', (0, 1.32, 0.13), (0.50 * b, 0.42, 0.30), metal, decor=dict(front=both(panel(0.12, 'brass'), shape([(0.50, 0.86), (0.60, 0.50), (0.50, 0.22), (0.40, 0.50)], trim, (0, 1))), x=rivets(0.5, 1, 'brass')), top=(1.12, 0.8), wide=(0.8, 0.9))
        elif chest == 'apron':
            m.block('apron', (0, 1.14, 0.17 * b), (0.44, 0.66, 0.16), leather, decor=dict(front=both(folds(2), rect(0.2, 0.16, 0.8, 0.42, 'canvas'), cracks(1))), top=(0.7, 1))
        for s in (-1, 1):
            mirror = dict(flip=s < 0)
            pose = (4, 0, 14) if not (prop and s > 0) else (-52, 0, 16)
            with m.frame(at=(s * 0.36 * b, 1.46, 0), turn=(pose[0], 0, s * pose[2]), **mirror):
                m.tube('upper', [(0, 0.02, 0), (0.02, -0.34, 0)], [0.13, 0.115], coat, 6, decor=folds(1))
                with m.frame(at=(0.02, -0.34, 0), turn=(-28 if not (prop and s > 0) else -20, 0, 0)):
                    m.tube('fore', [(0, 0.02, 0), (0, -0.24, 0)], [0.12, 0.13], coat, 6, decor=line([(0.86, 0), (0.86, 1)], trim))
                    m.block('glove', (0, -0.34, 0.01), (0.17, 0.22, 0.20), leather, decor=both(line([(0.33, 0), (0.33, 0.6)], None), line([(0.66, 0), (0.66, 0.6)], None)), top=(1.1, 1.0), wide=(0.8, 0.9))
                    if prop and s > 0:
                        prop(m)
            pad = 0.20 if s < 0 else 0.15
            if chest != 'apron':
                m.loft('pad%d' % (s > 0), [(-0.12, pad * 0.5), (0.0, pad), (0.10, pad * 0.75)] if s > 0 else [(-0.10, pad * 0.75), (0.0, pad), (0.12, pad * 0.5)], 6, metal if s < 0 or chest == 'plate' else leather, centre=(s * 0.40 * b, 1.50, 0), axis='x', caps=(metal, metal), capdecor=(rivets(0.5, 2, 'brass'),) * 2, decors=[None, None])
        # head: a jaw, a nose, eyes under a brow
        brow = 0.60
        face = both(rect(0.20, 0.50, 0.42, 0.64, 'white', (0,), ink=False), rect(0.58, 0.50, 0.80, 0.64, 'white', (0,), ink=False), rect(0.30, 0.48, 0.40, 0.62, 'bore', (3,), ink=False), rect(0.60, 0.48, 0.70, 0.62, 'bore', (3,), ink=False),
                    line([(0.14, brow + 0.10), (0.44, brow + 0.04)], hair, 2, 2), line([(0.56, brow + 0.04), (0.86, brow + 0.10)], hair, 2, 2), line([(0.34, 0.24), (0.52, 0.20), (0.68, 0.26)], None), rect(0.0, 0.0, 1.0, 0.30, hair, (1, 2)) if beard else None,
                    line([(0.38, 0.17), (0.64, 0.17)], None) if beard else None, both(eye('arc', 0.30, 0.57, 0.17, 'brass'), eye('arc', 0.70, 0.57, 0.17, 'brass')) if glasses else None)
        m.tube('neck', [(0, 1.54, 0), (0, 1.68, 0.02)], 0.09, skin, 6)
        m.block('head', (0, 1.80, 0.03), (0.29, 0.34, 0.30), skin, decor=dict(front=face, x=both(rect(0.42, 0.40, 0.62, 0.62, skin, (0, 1)), rect(0.0, 0.62, 0.7, 1.0, hair, (0, 1, 2), False), rect(0.0, 0.0, 0.8, 0.26, hair, (1, 2), False) if beard else None), back=rect(0, 0.3, 1, 1, hair, (0, 1, 2), False)), mats=dict(top=hair), top=(1.06, 1.0), wide=(0.78, 0.86))
        m.block('nose', (0, 1.79, 0.20), (0.06, 0.09, 0.08), skin, top=(0.6, 0.3), lean=(0, -0.02))
        if beard:
            m.block('beard', (0, 1.62, 0.13), (0.24, 0.20, 0.16), hair, decor=folds(2), wide=(0.5, 0.6))
        if hat == 'brim':
            m.loft('hatbrim', [(1.93, 0.36), (1.96, 0.34)], 9, leather, centre=(0, 0, 0.03), axis='y', squash=(1.0, 1.12), caps=(leather, leather))
            m.loft('hat', [(1.95, 0.19), (2.10, 0.17), (2.18, 0.10)], 8, leather, centre=(0, 0, 0.02), axis='y', caps=(None, leather), decors=[bands(trim, (0.0, 0.3), upright=True), cracks(1)])
        elif hat == 'cap':
            m.block('hat', (0, 2.04, 0.0), (0.38, 0.20, 0.38), coat, decor=both(line([(0, 0.1), (1, 0.1)], trim, 2), eye(trim, 0.5, 0.6, 0.2, 'brass')), wide=(0.80, 0.80))
            m.block('peak', (0, 1.94, 0.22), (0.30, 0.03, 0.16), 'bore', turn=(14, 0, 0))
        elif hat == 'helm':
            m.block('hat', (0, 1.99, 0.0), (0.38, 0.22, 0.40), metal, decor=dict(z=both(rivets(0.2, 3, 'brass'), line([(0.5, 0.0), (0.5, 1.0)], trim, 2)), x=rivets(0.2, 3, 'brass')), top=(0.66, 0.66))
            m.block('crest', (0, 2.14, -0.02), (0.05, 0.18, 0.36), trim, top=(1, 0.5), lean=(0, -0.06), decor=corrugate(5))
        elif hat == 'hair':
            m.blob('hat', (0, 2.00, -0.03), (0.20, 0.12, 0.21), hair, seed=3, sides=7, decor=folds(2))
            m.tube('tail', [(0, 1.96, -0.17), (0.04, 1.78, -0.26), (0.0, 1.52, -0.22)], [0.09, 0.08, 0.02], hair, 5, decor=folds(1))
        elif hat == 'goggles':
            m.blob('hat', (0, 1.99, -0.02), (0.19, 0.10, 0.20), hair, seed=8, sides=7, decor=folds(2))
            m.block('goggle', (0, 1.98, 0.17), (0.28, 0.10, 0.06), leather, turn=(-20, 0, 0), decor=dict(front=both(eye('arc', 0.27, 0.5, 0.42, 'brass'), eye('arc', 0.73, 0.5, 0.42, 'brass'))))
        if cape:
            m.plate('cape', [(-0.34, 0.0), (-0.12, 0.08), (0.12, -0.04), (0.36, 0.06), (0.32, 0.9), (0.24, 1.22), (-0.24, 1.22), (-0.32, 0.9)], 0.02, cape, centre=(0, 0.34, -0.30 * b), turn=(7, 0, 0), decor=both(folds(5), line([(0.02, 0.10), (0.98, 0.10)], trim), cracks(1, 0.3)))
            m.block('scarf', (0, 1.58, 0.0), (0.40, 0.14, 0.38), cape, decor=folds(3), top=(0.7, 0.7))
        else:
            m.block('collar', (0, 1.59, -0.02), (0.36, 0.13, 0.32), coat, decor=line([(0, 0.8), (1, 0.8)], trim), top=(0.86, 0.9))
        # a pack or a pouch, so the back is not bare
        m.block('pouch', (-0.24 * b, 0.94, 0.12), (0.14, 0.16, 0.12), leather, turn=(0, -40, 0), decor=both(line([(0, 0.6), (1, 0.6)], None), rivets(0.4, 1, 'brass')))
    return m


def mug(m):
    m.loft('mug', [(-0.06, 0.05), (0.08, 0.06)], 6, 'rust', centre=(0, -0.36, 0.16), axis='y', caps=('rust', 'bore'))


def baton(m):
    m.tube('baton', [(0, -0.36, -0.20), (0, -0.36, 0.56)], [0.03, 0.035], 'bore', 5, decor=bands('brass', (0.0, 0.1), (0.9, 1.0), upright=True))


def slate(m):
    m.block('slateboard', (-0.06, -0.38, 0.22), (0.34, 0.03, 0.44), 'timber', decor=dict(top=both(rect(0.1, 0.06, 0.9, 0.9, 'paper'), *[line([(0.2, 0.2 + 0.14 * k), (0.7, 0.2 + 0.14 * k)]) for k in range(5)])))


def flagger(m):
    m.tube('stick', [(0, -0.36, -0.10), (0, -0.36, 0.60)], 0.02, 'timber', 4)
    m.plate('flaglet', [(0, 0), (0.30, 0.04), (0.28, 0.28), (0, 0.26)], 0.008, 'scarlet', centre=(0, -0.36, 0.34), turn=(0, -90, 0), decor=folds(2))


def keyring(m):
    m.loft('ring', [(-0.01, 0.10), (0.01, 0.10)], 8, 'brass', centre=(0, -0.52, 0.04), axis='x', caps=('brass', 'brass'), capdecor=(eye('bore', 0.5, 0.5, 0.42, 'brass'),) * 2)
    m.plate('key', [(-0.02, 0), (0.02, 0), (0.02, -0.18), (0.07, -0.18), (0.07, -0.24), (-0.02, -0.24)], 0.01, 'steel', centre=(0, -0.60, 0.08))


PEOPLE = {
    # the Outlaws: mismatched on purpose
    'Rook': dict(coat='indigo', trim='brass', leather='leather', metal='rust', skin='skindark', hair='bore', hat='brim', cape='canvas', prop=mug, beard=True, bulk=1.12),
    'OutlawDrill': dict(coat='canvas', trim='indigo', leather='leather', metal='steel', skin='skin', hair='orange', hat='goggles', chest='bandolier', prop=flagger),
    'OutlawWarden': dict(coat='faded', trim='rust', leather='timber', metal='limestone', skin='skin', hair='ash', hat='hair', cape='indigo', prop=keyring, chest='plate', tall=1.04),
    # the Ashcloak: issued
    'MarshalVoss': dict(coat='crimson', trim='brass', leather='bore', metal='iron', skin='skin', hair='ash', hat='cap', cape='iron', chest='plate', prop=baton, bulk=1.08, tall=1.06),
    'AshcloakSergeant': dict(coat='ash', trim='crimson', leather='bore', metal='iron', skin='skindark', hair='bore', hat='helm', chest='plate', prop=baton, bulk=1.14),
    'AshcloakOfficer': dict(coat='ash', trim='crimson', leather='bore', metal='ashsteel', skin='skin', hair='bore', hat='cap', chest='plate', prop=slate, glasses=True, tall=1.03),
    # the Landing's own
    'DrillmasterOro': dict(coat='green', trim='cream', leather='leather', metal='steel', skin='skindark', hair='white', hat='helm', chest='apron', prop=slate, beard=True, bulk=1.2, tall=0.98),
}


def people():
    out = []
    for name, kw in PEOPLE.items():
        out.append(lambda name=name, kw=kw: person(name, **kw))
    return out


SIZES = {'Outlaw': 512, 'Ashcloak': 512, 'OldEden': 512}

if __name__ == '__main__':
    which = sys.argv[sys.argv.index('--set') + 1] if '--set' in sys.argv else 'all'
    if which in ('all', 'kits'):
        forge.run([outlaw, ashcloak, oldeden], 'Battlefield', 'EwKit_', 'EwBattlefield.blend', SIZES, columns=7, inked=False)
    if which in ('all', 'people'):
        forge.run(people(), 'People', 'EwPerson_', 'EwPeople.blend', {n: 256 for n in PEOPLE}, columns=7, apart=False)
