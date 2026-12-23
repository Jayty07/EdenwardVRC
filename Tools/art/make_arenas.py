"""Edenward - the raid arenas and halls, modelled in Blender in the Inkbound Retro style (code drop 50).

    python3 Tools/art/make_arenas.py [--sheet FILE] [--only Name,Name] [--draft]

The owner's rule for a raid boss's arena: it is built around its boss, 128 m across, and every attack gets a piece
of the room. Each arena is a kit: a wall that is one sixteenth of the round (22.5 degrees, built about the room's own
middle, so sixteen of them turned in place close it), a roof the same way, and the props that stand at the wall.
Props face the middle: their inner side is -z, as EwEnemyBuilder's Prop() turns them. Floors are painted tiles
(make_tiles.py), because telegraphs are drawn on them and nothing may stand there. No mark on a floor is red, orange
or amber: section 6 of the design document keeps those for an enemy's telegraph.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import forge  # noqa: E402
from inkbound import Model  # noqa: E402
from marks import (bands, blocks, both, circuit, corrugate, cracks, drip, eye, folds, grille, hatch, line, panel, patch, planks, rect, rivets,  # noqa: E402
                   shape, spiral, stripes)

R = 64.0


def kit(name, unit=40.0):
    m = Model(name)
    m.unit = unit
    return m


def shell(m, r, high, wall, art, foot, crown, trim, trim_art, roof=None, roof_art=None, glow=None, base=2.0, top=2.0, wide=1.5, deep=1.1, scale=1.0, eye_at=0.12, rise=0.4, pilaster=True):
    """A sixteenth of a round room: a foot with a lit line, a wall in two panels, a pilaster on the seam, a crown, a roof."""
    m.at('Wall')
    a = 11.25
    m.arc('foot', -a, a, r - 0.5, 0, r - 0.5, base, 2, foot, both(rivets(0.8, 4, 'brass'), hatch(0, 0, 1, 0.3), line([(0, 0.12), (1, 0.12)], glow) if glow else None), repeat=2, scale=scale)
    m.arc('ledge', -a, a, r - 0.5, base, r, base + 0.02, 2, foot, None, repeat=2, scale=0.3, tone='light')
    m.arc('wall', -a, a, r, base, r, high, 2, wall, art, repeat=2, scale=scale)
    m.arc('crown', -a, a, r - 0.3, high, r - 0.3, high + top, 2, crown, both(rivets(0.2, 5, 'brass'), blocks(1, 3)), repeat=2, scale=scale)
    m.arc('crownlip', -a, a, r - 0.3, high, r, high, 2, crown, None, repeat=2, scale=0.3, tone='dark')
    if pilaster:
        with m.frame(turn=(0, 0, 0)):
            m.block('pil', (0, (high + base) / 2 + 0.2, r - deep * 0.45), (wide, high - base + 0.4, deep), trim, decor=dict(back=trim_art, x=hatch(0, 0, 1, 0.3)), skip=('front', 'top', 'bottom'), top=(0.8, 0.8), scale=scale)
            m.block('pilfoot', (0, base * 0.55, r - deep * 0.7), (wide * 1.5, base * 1.1, deep * 1.3), foot, decor=dict(back=both(panel(0.14, 'brass')), x=None), skip=('front', 'bottom'), top=(0.86, 0.8))
            m.block('pilcap', (0, high + 0.5, r - deep * 0.7), (wide * 1.6, 1.4, deep * 1.3), crown, decor=dict(back=both(spiral(glow, 1.2, 0.36) if glow else panel(0.14, 'brass')), x=None), skip=('front',), wide=(0.8, 0.8))
    if roof:
        m.at('Roof')
        r1, y1 = r * eye_at, high + top + r * rise
        m.arc('roof', -a, a, r, high + top, r1, y1, 2, roof, roof_art, repeat=1, scale=scale * 0.34)
        m.tube('rafter', [(0, high + top + 0.2, r - 0.4), (0, y1 - 0.3, r1 + 0.4)], [0.7, 0.4], trim, 4, caps=False, scale=scale * 0.6, decor=rivets(0.5, 6, 'brass'))


def tracks(m, glow, *spans, name='Tracks'):
    """Rings of light on the floor, the paths the telegraphs of the room follow."""
    m.at(name)
    for i, (r0, r1) in enumerate(spans):
        n = 48 if r0 > 14 else 32
        m.arc('track_%s' % glow, 0, 360, r0, 0.02, r1, 0.02, n, glow, line([(0, 0.5), (1, 0.5)], glow, k=0), repeat=n, wear=0, scale=0.7)


def hall_wall(m, wall, art, foot, glow, crown):
    """Eight metres of a trash hall's wall, inner face at z = 0, with the line of light that runs along its foot."""
    m.at('HallWall')
    m.block('hw', (0, 5.0, 0.5), (8.0, 10.0, 1.0), wall, decor=dict(back=art), skip=('front', 'x', 'bottom', 'top'))
    m.block('hwfoot', (0, 0.7, 0.24), (8.0, 1.4, 0.7), foot, decor=dict(back=both(rivets(0.8, 6, 'brass'), hatch(0, 0, 1, 0.4))), skip=('front', 'x', 'bottom'), top=(1, 0.6), lean=(0, 0.14))
    m.block('hwtop', (0, 10.2, 0.4), (8.0, 0.7, 1.4), crown, decor=dict(back=rivets(0.5, 6, 'brass')), skip=('x',))
    m.block('hwpost', (0, 5.3, 0.1), (0.9, 9.4, 0.8), foot, decor=dict(back=both(line([(0.5, 0.04), (0.5, 0.94)], glow), rivets(0.96, 1, 'brass')), x=None), skip=('front', 'top', 'bottom'), top=(0.8, 1))
    m.block('hwlight', (0, 0.03, -0.4), (8.0, 0.06, 0.28), glow, skip=('bottom', 'x'), wear=0, scale=0.5)


# =====================================================================================
# the Granary: the Harvester's silo
# =====================================================================================

def granary():
    m = kit('Granary')
    metal, rust, stone = 'bronze', 'rust', 'limestone'
    eye_r, eye_y = R * 0.28, 25 + R * 0.375
    drum = both(corrugate(10), line([(0, 0.25), (1, 0.25)]), line([(0, 0.62), (1, 0.62)]), rivets(0.27, 6, 'brass'), rivets(0.64, 6, 'brass'), rect(0.0, 0.44, 1.0, 0.52, rust, (0, 1, 2)), patch(0.16, 0.68, 0.40, 0.84, 'faded', 'steel'), drip(rust, 0.14, 0.02), cracks(2, 0.3))
    m.at('Wall')
    a = 11.25
    m.arc('foot', -a, a, R - 0.5, 0, R - 0.5, 4, 2, stone, both(blocks(3, 4), cracks(2), drip('straw', 0.0, 0.0), spiral(None, 1.3, 0.2)), repeat=2)
    m.arc('ledge', -a, a, R - 0.5, 4, R, 4.02, 2, stone, None, repeat=2, scale=0.3, tone='light')
    m.arc('drum', -a, a, R, 4, R, 22, 2, metal, drum, repeat=2, scale=0.9)
    m.arc('crown', -a, a, R - 0.2, 22, R - 0.2, 25, 2, stone, both(blocks(2, 4), cracks(1)), repeat=2, scale=0.8)
    # a rib every 22.5 degrees, and the great bolt-plate where it meets the crown
    m.block('rib', (0, 13.0, R - 0.55), (1.0, 18.4, 1.1), 'gunmetal', decor=dict(back=both(rivets(0.1, 2), rivets(0.4, 2), rivets(0.7, 2), line([(0.5, 0), (0.5, 1)])), x=hatch(0, 0, 1, 0.3)), skip=('front', 'top', 'bottom'))
    m.block('ribplate', (0, 22.4, R - 0.7), (2.2, 1.8, 1.4), rust, decor=dict(back=both(panel(0.16, 'steel'), eye('brass', 0.5, 0.5, 0.2, 'gunmetal')), x=None), skip=('front',), top=(0.8, 0.8))
    m.block('ribfoot', (0, 2.2, R - 1.0), (2.0, 4.4, 1.3), stone, decor=dict(back=both(blocks(3, 1), cracks(1)), x=blocks(3, 1)), skip=('front', 'bottom'), top=(0.7, 0.7))
    m.at('Roof')
    m.arc('roof', -a, a, R, 25, eye_r, eye_y, 2, rust, both(corrugate(8), line([(0, 0.33), (1, 0.33)]), line([(0, 0.66), (1, 0.66)]), patch(0.55, 0.42, 0.72, 0.58, 'faded', 'steel'), rect(0.2, 0.7, 0.34, 0.8, 'pearl', (0, 1)), cracks(2, 0.3)), scale=0.36)
    m.tube('truss', [(0, 25.0, R - 0.6), (0, eye_y - 0.4, eye_r + 0.4)], [0.8, 0.5], 'gunmetal', 4, caps=False, scale=0.5, decor=rivets(0.5, 6))
    m.arc('eyerim', -a, a, eye_r, eye_y - 0.4, eye_r, eye_y + 2, 1, 'gunmetal', rivets(0.5, 5, 'brass'), scale=0.6)
    m.arc('eyelight', -a, a, eye_r + 0.4, eye_y - 0.5, eye_r - 1.2, eye_y - 0.5, 1, 'pearl', None, scale=0.3, wear=0)
    m.at('Outside')
    m.loft('silo', [(0, R + 1.6), (24, R + 1.6), (eye_y + 1, eye_r + 3), (eye_y + 3, eye_r + 2)], 32, metal, axis='y', decors=[both(corrugate(9), rivets(0.98, 3, 'brass'), rect(0.6, 0, 0.64, 1, rust)), corrugate(7), None], mats=[metal, rust, 'gunmetal'], caps=(None, 'bore'), scale=0.18)

    # ---- the floor's marks: the hub it stands on and the line a few steps from the wall ----
    m.at('Hub')
    m.arc('hub', 0, 360, 0.0, 0.03, 4.5, 0.03, 16, stone, both(blocks(3, 1), spiral(None, 1.4, 0.3)), repeat=8, tone='flat')
    m.arc('hubrim', 0, 360, 4.5, 0.03, 4.95, 0.03, 16, 'lattice', None, repeat=16, wear=0, scale=0.6)
    m.at('Edge')
    m.arc('edge', 0, 360, R - 2.5, 0.02, R - 2.0, 0.02, 48, 'straw', stripes(4, 'bore', 0.4, 0.3), repeat=48, wear=0, tone='flat', scale=0.6)

    # ---- Deploy: a machine bay ----
    m.at('Bay')
    r = 0.0       # props are placed by their own radius: z = 0 is where Prop() puts them
    m.block('dark', (0, 2.4, 0.2), (5.4, 4.8, 0.3), 'bore', decor=dict(back=both(grille(6, 0.1, 0.9, 'gunmetal'), rect(0.2, 0.7, 0.3, 0.78, 'lattice', (0, 1), False), rect(0.7, 0.7, 0.8, 0.78, 'lattice', (0, 1), False))), skip=('front', 'x', 'top', 'bottom'))
    for s in (-1, 1):
        m.block('jamb', (s * 3.07, 2.7, 0), (1.0, 5.4, 1.5), stone, decor=both(blocks(4, 1), cracks(1), stripes(2, 'hazard', 0.6, 0.5, 0, 1, 0.0, 0.12)), top=(0.9, 0.9))
        m.block('ram', (s * 2.3, 4.2, -0.3), (0.30, 1.8, 0.30), 'steel', turn=(0, 0, s * -20), decor=rivets(0.8, 1, 'brass'))
    m.block('lintel', (0, 5.7, 0), (7.6, 1.0, 1.6), stone, decor=both(blocks(1, 4), cracks(2), drip('straw', 0.3, 0.1)), top=(0.94, 0.9))
    m.block('sign', (0, 5.7, -0.86), (2.8, 0.5, 0.24), metal, decor=dict(back=both(rect(0.06, 0.2, 0.94, 0.8, 'lattice', (0, 1, 2)), line([(0.3, 0.2), (0.3, 0.8)], None), line([(0.7, 0.2), (0.7, 0.8)], None))))
    m.block('shutter', (0, 4.86, -0.2), (5.0, 0.7, 0.5), rust, decor=dict(back=both(corrugate(3, False), stripes(6, 'hazard', 0.5, 0.5, 0, 1, 0, 0.3))))
    m.at('Ramp')
    m.block('ramp', (0, 0.05, 0), (4.8, 0.10, 4.4), 'gunmetal', decor=dict(top=both(corrugate(8, False), stripes(6, 'hazard', 0.4, 0.5, 0, 1, 0, 0.12))), top=(0.92, 0.94), skip=('bottom',))

    # ---- Exhaust Vent: a stack with a lit grille ----
    m.at('Vent')
    m.loft('vent', [(0.0, 1.5), (0.7, 1.2), (4.0, 1.05), (8.6, 1.05), (9.0, 1.45), (9.5, 1.45)], 9, 'gunmetal', axis='y', mats=['gunmetal', 'gunmetal', 'gunmetal', rust, rust],
           decors=[None, both(grille(4, 0.25, 0.75, 'lattice', True), rivets(0.9, 1)), both(rivets(0.05, 1), rivets(0.5, 1), rivets(0.95, 1), hatch(0, 0, 1, 0.3), drip(rust, 0, 0)), None, rivets(0.5, 1, 'brass')], caps=(None, 'lattice'), capdecor=(None, both(*[line([(0.1 + 0.16 * k, 0.1), (0.1 + 0.16 * k, 0.9)], None, 2) for k in range(6)])))
    m.tube('ventpipe', [(0.9, 3.0, 0.4), (1.6, 3.4, 0.9), (1.6, 6.4, 1.2)], 0.26, rust, 6, decor=rivets(0.5, 1, 'brass'))

    # ---- Bale: five drums of straw, three under two ----
    m.at('Bales')
    face = both(spiral('timber', 2.6, 0.42), line([(0.5, 0.0), (0.5, 0.1)], None))
    for x, y, tw in ((-2.3, 1.05, 6), (0, 1.05, -4), (2.3, 1.05, 9), (-1.15, 2.95, 3), (1.15, 2.95, -7)):
        with m.frame(at=(x, y, 0), turn=(0, tw, 0)):
            m.loft('bale', [(-1.0, 1.0), (-0.9, 1.08), (0.9, 1.08), (1.0, 1.0)], 9, 'straw', axis='z', decors=[None, both(line([(0.3, 0), (0.3, 1)], 'timber', 1, 2), line([(0.7, 0), (0.7, 1)], 'timber', 1, 2), hatch(0, 0, 1, 1, 5)), None], caps=('straw', None), capdecor=(face, None))
    m.plate('fork', [(-0.04, 0), (0.04, 0), (0.04, 2.0), (0.22, 2.2), (0.22, 2.8), (0.14, 2.8), (0.12, 2.3), (0.03, 2.3), (0.03, 2.8), (-0.03, 2.8), (-0.03, 2.3), (-0.12, 2.3), (-0.14, 2.8), (-0.22, 2.8), (-0.22, 2.2), (-0.04, 2.0)], 0.03, 'timber', centre=(3.5, 0.0, -0.8), turn=(12, 0, -10))

    # ---- Scatter Seed: a hopper, its chute, and the heap under it. Its own place is on the floor under the hopper ----
    m.at('Hopper')
    m.block('hop', (0, 16.2, 0.2), (7.4, 5.0, 4.4), rust, decor=dict(z=both(panel(0.06, 'steel'), corrugate(8), rect(0.30, 0.16, 0.70, 0.62, 'straw', (0, 1, 2)), line([(0.43, 0.16), (0.43, 0.62)]), line([(0.57, 0.16), (0.57, 0.62)])), x=both(panel(0.08, 'steel'), corrugate(5))), wide=(0.46, 0.5))
    m.block('hopband', (0, 18.9, 0.2), (7.9, 0.7, 4.8), 'gunmetal', decor=rivets(0.5, 8, 'brass'))
    m.blob('hopgrain', (0, 19.2, 0.2), (3.3, 1.0, 1.9), 'straw', seed=3, sides=8, levels=((-1, 1.0), (0.2, 0.8), (1, 0.3)), decor=hatch(0, 0, 1, 1, 4))
    for s in (-1, 1):
        # it hangs off the drum on two brackets
        m.prism('hopbracket', [(1.9, 13.2), (2.1, 18.4), (-0.6, 18.4), (-0.6, 17.6), (1.3, 17.4)], 0.22, 'gunmetal', x=s * 3.4, decor=rivets(0.6, 3, 'brass'))
    m.tube('chute', [(0, 14.0, 0.2), (0, 12.2, -0.4), (0, 4.6, -4.2)], [1.5, 1.15, 0.9], 'gunmetal', 7, decor=both(rivets(0.08, 1, 'brass'), rivets(0.92, 1, 'brass'), bands(rust, (0.4, 0.5), upright=True), hatch(0, 0, 1, 0.3)), caps=False)
    m.tube('spill', [(0, 4.8, -4.1), (0, 1.0, -4.5)], [0.55, 1.0], 'straw', 6, decor=hatch(0, 0, 1, 1, 4), caps=False)
    m.at('Heap')
    m.blob('heap', (0, 0.1, 0), (2.9, 1.2, 2.9), 'straw', seed=8, sides=10, levels=((-0.2, 1.0), (0.25, 0.72), (0.7, 0.35), (1.0, 0.08)), jitter=0.07, decor=hatch(0, 0, 1, 0.6, 4))

    # ---- Rebuild: the repair gantry on the south wall ----
    m.at('Gantry')
    for s in (-1, 1):
        m.block('gpost', (s * 4.3, 7.0, 0), (1.0, 14.0, 1.0), 'gunmetal', decor=both(*[line([(0.0, 0.02 + 0.12 * k), (1.0, 0.14 + 0.12 * k)] if k % 2 else [(1.0, 0.02 + 0.12 * k), (0.0, 0.14 + 0.12 * k)], None) for k in range(8)], rivets(0.98, 2, 'brass')))
        m.block('gfoot', (s * 4.3, 0.5, 0), (1.9, 1.0, 1.9), stone, decor=both(blocks(1, 1), cracks(1)), top=(0.7, 0.7))
    m.block('gbeam', (0, 14.3, 0), (10.6, 1.1, 1.4), 'gunmetal', decor=both(rivets(0.5, 9, 'brass'), stripes(12, 'hazard', 0.5, 0.5, 0, 1, 0, 0.25)))
    m.block('garm', (0, 14.3, -5.3), (1.0, 0.9, 11.4), rust, decor=dict(x=both(rivets(0.5, 9, 'steel'), cracks(1)), z=None), top=(0.8, 0.96))
    m.tube('gcable', [(0, 14.0, -10.4), (0, 13.4, -10.4)], 0.18, 'bore', 5)
    m.loft('gclawhub', [(12.6, 0.5), (13.0, 0.9), (13.6, 0.6)], 7, 'gunmetal', centre=(0, 0, -10.4), axis='y', caps=('lattice', 'gunmetal'), decors=[None, rivets(0.5, 1, 'brass')])
    for k in range(3):
        with m.frame(at=(0, 13.0, -10.4), turn=(0, k * 120, 0)):
            m.prism('gclaw', [(0.6, 0.3), (1.5, -0.2), (1.7, -1.3), (0.9, -2.2), (1.2, -1.2), (0.9, -0.4), (0.4, -0.2)], 0.22, 'steel', decor=hatch(0, 0, 1, 0.5))

    # ---- the great reel under the roof ----
    m.at('Reel')
    blade = both(rivets(0.5, 6, 'steel'), cracks(1), stripes(3, 'hazard', 0.3, 0.3, 0.8, 1.0))
    m.arc('reelin', 0, 360, 13.0, -0.6, 13.0, 0.6, 24, 'gunmetal', rivets(0.5, 3, 'brass'), repeat=24, scale=0.7)
    m.arc('reelin', 0, 360, 13.4, -0.6, 13.4, 0.6, 24, 'gunmetal', rivets(0.5, 3, 'brass'), repeat=24, out=True, scale=0.7)
    for k in range(12):
        with m.frame(turn=(0, k * 30, 0)):
            m.block('reelblade', (0, -1.2, 16.5), (0.5, 3.4, 7.6), rust, turn=(0, 0, 24), decor=dict(x=blade, z=None), top=(1, 0.8))
    for k in range(6):
        with m.frame(turn=(0, k * 60, 0)):
            m.block('spoke', (0, 0, 7.4), (0.7, 0.7, 11.6), 'gunmetal', decor=dict(x=rivets(0.5, 6, 'brass')), skip=('z',))
    m.loft('axle', [(-1.6, 0.5), (-0.8, 1.5), (0.8, 1.5), (1.4, 0.8), (10.6, 0.8)], 8, metal, axis='y', decors=[None, rivets(0.5, 2, 'brass'), None, corrugate(3, False)], caps=('lattice', None))

    # ---- wheat along the foot of the wall ----
    for name, seed, tall in (('WheatA', 1, 1.0), ('WheatB', 2, 1.12)):
        m.at(name)
        stalk = both(corrugate(9), rect(0.0, 0.42, 1.0, 0.50, 'timber', (1, 2)))
        m.plate('sheaf', [(-0.42, 0.0), (0.42, 0.0), (0.24, 0.9), (0.80, 1.75), (0.52, 2.0), (0.2, 1.82), (-0.06, 2.1), (-0.34, 1.86), (-0.62, 2.02), (-0.82, 1.7), (-0.24, 0.9)], 0.13, 'straw', centre=(0, 0, 0), turn=(-6, 12 * (1 if seed == 1 else -1), 0), decor=stalk)
        m.plate('sheaf', [(-0.42, 0.0), (0.42, 0.0), (0.24, 0.9), (0.80, 1.75), (0.52, 2.0), (0.2, 1.82), (-0.06, 2.1), (-0.34, 1.86), (-0.62, 2.02), (-0.82, 1.7), (-0.24, 0.9)], 0.13, 'straw', centre=(0.1, 0, 0), turn=(5, 78, 0), decor=stalk)
        if tall != 1.0:
            m.objects[name]['verts'] = [(x, y * tall, z) for x, y, z in m.objects[name]['verts']]

    # ---- the way in, and the gate at the end of the yard ----
    def arch(back):
        for s in (-1, 1):
            m.block('apost', (s * 3.8, 3.5, 0), (1.5, 7.0, 1.7), stone, decor=both(blocks(5, 1), cracks(2), line([(0.5, 0.1), (0.5, 0.9)], 'lattice')), top=(0.88, 0.88))
            m.block('afoot', (s * 3.8, 0.4, 0), (2.0, 0.8, 2.2), stone, decor=blocks(1, 1), top=(0.8, 0.8))
            m.plate('sheafcrest', [(-0.3, 0.0), (0.3, 0.0), (0.18, 0.7), (0.66, 1.5), (0.0, 1.9), (-0.66, 1.5), (-0.18, 0.7)], 0.2, 'straw', centre=(s * 3.8, 7.9, 0), decor=corrugate(6))
        m.block('abeam', (0, 7.4, 0), (9.6, 1.3, 1.9), stone, decor=both(blocks(1, 5), cracks(2), drip('straw', 0.3, 0.1)), top=(0.96, 0.9))
    m.at('Arch')
    arch(False)
    m.at('Landing')
    m.block('landing', (0, 0.05, 0), (12.0, 0.10, 6.0), stone, decor=dict(top=both(blocks(3, 6), cracks(3))), top=(0.98, 0.96), skip=('bottom',))
    m.at('Gate')
    for s in (-1, 1):
        m.block('gpillar', (s * 3.6, 3.2, 0), (1.9, 6.4, 1.9), stone, decor=both(blocks(5, 1), cracks(2), line([(0.5, 0.08), (0.5, 0.86)], 'lattice')), top=(0.88, 0.88))
        m.block('afoot', (s * 3.6, 0.4, 0), (2.5, 0.8, 2.5), stone, decor=blocks(1, 1), top=(0.8, 0.8))
        m.block('glampbox', (s * 3.6, 6.75, 0), (1.1, 0.7, 1.1), metal, decor=rect(0.15, 0.2, 0.85, 0.8, 'lattice', (0, 1, 2)), top=(0.8, 0.8))
        m.block('glamphat', (s * 3.6, 7.3, 0), (1.5, 0.5, 1.5), rust, top=(0.2, 0.2))
        for dx, tw in ((5.3, 10), (5.8, -30)):
            m.plate('sheaf', [(-0.42, 0.0), (0.42, 0.0), (0.24, 0.9), (0.80, 1.75), (0.52, 2.0), (0.2, 1.82), (-0.06, 2.1), (-0.34, 1.86), (-0.62, 2.02), (-0.82, 1.7), (-0.24, 0.9)], 0.16, 'straw', centre=(s * dx, 0.0, 0.3), turn=(0, tw, 0))
    m.block('gbeamstone', (0, 5.6, 0), (9.2, 1.5, 1.6), stone, decor=dict(z=both(rect(0.04, 0.08, 0.96, 0.92, 'bark', (1, 1, 2))), x=blocks(2, 1)), top=(0.98, 0.94))
    m.block('gback', (0, 2.5, -0.6), (5.6, 5.0, 0.3), metal, decor=both(corrugate(10), rivets(0.9, 6, 'brass')), skip=('x', 'top', 'bottom'))
    m.at('Body')
    return m


# =====================================================================================
# the Pattern Store and its Print Floor
# =====================================================================================

def store():
    m = kit('Store')
    dark, rack, steel, stone = 'bore', 'inkwell', 'steel', 'limestone'
    lights = {'lattice': 'lattice', 'ledger': 'ledger', 'alarm': 'alarm'}

    def racks(seed):
        """Shelves of stored Arrivals: a light for each. Most are the Lattice's own colour, a few Ledger keeps, a few Lapse has marked."""
        def d(c):
            for i in range(7):
                g = 0.05 + i * 0.135
                rect(0.03, g - 0.012, 0.97, g + 0.004, 'steel', (1, 2), False)(c)
                for j in range(6):
                    f = 0.05 + j * 0.155
                    pick = (i * 7 + j * 13 + seed * 5) % 23
                    glow = 'alarm' if pick in (3, 11) else 'ledger' if pick in (5, 9, 17, 20) else None if pick in (1, 14) else 'lattice'
                    rect(f, g + 0.012, f + 0.12, g + 0.095, 'gunmetal', (1, 2, 2))(c)
                    if glow:
                        rect(f + 0.03, g + 0.050, f + 0.09, g + 0.068, glow, (0, 1), False)(c)
        return d
    m.at('Wall')
    a = 11.25
    m.arc('foot', -a, a, R - 0.5, 0, R - 0.5, 2, 2, steel, both(rivets(0.8, 6, 'brass'), hatch(0, 0, 1, 0.3), line([(0, 0.14), (1, 0.14)], 'lattice')), repeat=2)
    m.arc('ledge', -a, a, R - 0.5, 2, R, 2.02, 2, steel, None, repeat=2, scale=0.3, tone='light')
    m.arc('racks0', -a, 0, R, 2, R, 26, 1, rack, racks(1), scale=1.2, wear=0)
    m.arc('racks1', 0, a, R, 2, R, 26, 1, rack, racks(4), scale=1.2, wear=0)
    m.arc('crown', -a, a, R - 0.3, 26, R - 0.3, 28, 2, stone, both(blocks(1, 4), cracks(1)), repeat=2, scale=0.8)
    m.arc('crownlip', -a, a, R - 0.3, 26, R, 26, 2, stone, None, repeat=2, scale=0.3, tone='dark')
    for t in (-5.625, 5.625):
        with m.frame(turn=(0, t, 0)):
            m.block('divider', (0, 14, R - 0.45), (0.7, 24.2, 0.9), dark, decor=dict(back=both(rivets(0.98, 1), line([(0.5, 0.02), (0.5, 0.98)], 'lattice', k=2))), skip=('front', 'top', 'bottom'))
    m.block('divbig', (0, 14, R - 0.7), (1.5, 24.4, 1.4), 'gunmetal', decor=dict(back=both(panel(0.1, 'steel'), line([(0.5, 0.05), (0.5, 0.95)], 'lattice'), rivets(0.5, 2)), x=hatch(0, 0, 1, 0.3)), skip=('front', 'bottom'), top=(0.8, 0.8))
    m.at('Roof')
    m.arc('roof', -a, a, R, 28, 10, 56, 2, 'gunmetal', both(line([(0.5, 0), (0.5, 1)], 'lattice', k=2), *[line([(0, 0.2 * k), (1, 0.2 * k)]) for k in range(1, 5)], circuit('lattice', 3, 2)), scale=0.4)
    m.tube('rafter', [(0, 28.2, R - 0.5), (0, 55.6, 10.4)], [0.9, 0.4], 'inkwell', 4, caps=False, scale=0.5, decor=rivets(0.5, 6))
    m.at('Spire')
    m.loft('spire', [(56, 10), (80, 5.4), (110, 0.6)], 8, 'arc', axis='y', decors=[line([(0, 0.5), (1, 0.5)], 'arc', k=0), None], scale=0.2, wear=0)
    m.at('Outside')
    m.loft('drum', [(0, R + 1.6), (28, R + 1.6), (56.4, 10.6)], 32, rack, axis='y', decors=[both(line([(0, 0.5), (1, 0.5)], 'lattice', k=2), panel(0.05, 'steel')), None], scale=0.16)
    tracks(m, 'lattice', (R * 0.3, R * 0.3 + 0.4), (R * 0.7, R * 0.7 + 0.4), (R - 2.3, R - 1.9))
    m.at('Well')
    m.arc('well', 0, 360, 0.0, 0.02, 8.0, 0.02, 16, 'bore', both(line([(0, 0.5), (1, 0.5)], 'inkwell', 1, 0), line([(0, 0.75), (1, 0.75)], 'inkwell', 1, 0), line([(0.5, 0.2), (0.5, 1)], 'arc', 1, 3)), repeat=16, wear=0)
    m.arc('wellrim', 0, 360, 8.0, 0.02, 8.6, 0.02, 16, 'arc', line([(0, 0.5), (1, 0.5)], 'arc', k=0), repeat=16, wear=0)
    for name, glow, art in (('DaisLedger', 'lattice', shape([(0.42, 0.55), (0.58, 0.55), (0.62, 0.8), (0.38, 0.8)], 'cream', (0, 1))), ('DaisLapse', 'pearl', both(shape([(0.42, 0.55), (0.58, 0.55), (0.62, 0.8), (0.38, 0.8)], 'cream', (0, 1)), line([(0.36, 0.52), (0.64, 0.84)], None, 3)))):
        m.at(name)
        m.arc(name, 0, 360, 0.0, 0.02, 6.0, 0.02, 8, stone, both(blocks(4, 1), cracks(1), art), repeat=8, tone='flat')
        m.arc(name + 'rim', 0, 360, 6.0, 0.02, 6.6, 0.02, 8, glow, line([(0, 0.5), (1, 0.5)], glow, k=0), repeat=8, wear=0)
    for name, glow in (('SocketLedger', 'lattice'), ('SocketLapse', 'pearl')):
        m.at(name)
        m.arc('sockring', 0, 360, 0.7, 0.10, 1.6, 0.02, 10, steel, both(rivets(0.5, 1, 'brass'), hatch(0, 0, 1, 0.3)), repeat=10, tone='flat')
        m.arc(name, 0, 360, 0.0, 0.08, 0.7, 0.10, 10, glow, None, repeat=10, wear=0)

    # ---- the core, the light that comes down to it, and its halos ----
    m.at('Core')
    m.loft('shaft', [(17.4, 0.3), (24, 1.1), (56, 1.4)], 7, 'arc', axis='y', decors=[None, line([(0, 0.5), (1, 0.5)], 'arc', k=0)], scale=0.3, wear=0, tone='light')
    m.blob('tip', (0, 15.0, 0), (2.0, 3.0, 2.0), 'arc', seed=1, sides=6, levels=((-1, 0.04), (0.1, 1.0), (0.5, 0.7), (1, 0.05)), jitter=0.0, wear=0, decor=line([(0.5, 0), (0.5, 1)], 'arc', k=0))
    for k in range(3):
        r, y, glow = 6 + k * 2.4, 20 + k * 6, 'ledger' if k == 1 else 'lattice'
        with m.frame(turn=((6, 0, 3), (-5, 0, 4), (3, 0, -6))[k]):
            m.arc('halo_%s' % glow, 0, 360, r, y, r, y + 0.7, 16, steel, both(rect(0.05, 0.3, 0.95, 0.7, glow, (0, 1), False)), repeat=16, scale=0.7)
            m.arc('halo_%s' % glow, 0, 360, r + 0.3, y, r + 0.3, y + 0.7, 16, steel, both(rect(0.05, 0.3, 0.95, 0.7, glow, (0, 1), False)), repeat=16, out=True, scale=0.7)

    # ---- the Erasure gauge ----
    m.at('Gauge')
    m.block('gaugeback', (0, 17, 0.1), (5.4, 14.6, 0.3), dark, decor=dict(back=both(*[line([(0.0, 0.1 * k), (0.12 if k % 5 else 0.2, 0.1 * k)], 'alarm', 1) for k in range(1, 10)])), skip=('front', 'x'))
    for s in (-1, 1):
        m.block('gaugeside', (s * 2.9, 17, -0.1), (0.6, 15.0, 0.8), steel, decor=both(rivets(0.02, 1, 'brass'), rivets(0.5, 1, 'brass'), rivets(0.98, 1, 'brass')))
    for y, up in ((9.4, 1), (24.6, -1)):
        m.block('gaugecap', (0, y, -0.1), (7.0, 0.9, 1.1), steel, decor=both(rivets(0.5, 6, 'brass'), hatch(0, 0, 1, 0.3)), top=(0.9, 0.9) if up < 0 else (1, 1), wide=(0.9, 0.9) if up > 0 else (1, 1))
    m.at('GaugeBar')
    m.block('gaugebar', (0, 7, 0), (4.4, 14, 0.15), 'alarm', decor=dict(back=both(*[line([(0, 0.05 * k), (1, 0.05 * k)], 'alarm', 1, 2) for k in range(20)])), skip=('front',), wear=0, scale=0.7)

    # ---- the way in, the lifts, the landing, the gate ----
    m.at('Arch')
    for s in (-1, 1):
        m.block('apost', (s * 3.8, 3.5, 0), (1.4, 7.0, 1.7), steel, decor=both(panel(0.12, 'brass'), line([(0.5, 0.1), (0.5, 0.9)], 'lattice')), top=(0.84, 0.84))
    m.block('abeam', (0, 7.3, 0), (9.6, 0.9, 1.9), 'gunmetal', decor=dict(z=rect(0.04, 0.26, 0.96, 0.74, 'lattice', (0, 1, 2)), x=None), top=(0.94, 0.9))
    m.at('Lift')
    for s in (-1, 1):
        m.block('lpost', (s * 3.0, 3.0, 0), (0.9, 6.0, 1.5), steel, decor=both(panel(0.12, 'brass'), *[line([(0.2, 0.1 * k), (0.8, 0.1 * k + 0.05)], 'ledger') for k in range(2, 9)]))
    m.block('lbeam', (0, 6.3, 0), (7.4, 0.8, 1.6), 'gunmetal', decor=dict(z=both(rect(0.05, 0.25, 0.95, 0.75, 'ledger', (0, 1, 2)), shape([(0.45, 0.62), (0.55, 0.62), (0.5, 0.36)], None or 'bore', (2,))), x=None), top=(0.94, 0.9))
    m.block('lwheel', (0, 7.1, 0.1), (1.6, 0.9, 0.9), steel, decor=eye('brass', 0.5, 0.5, 0.32, 'gunmetal'), top=(0.7, 0.8))
    m.at('Landing')
    m.block('landing', (0, 0.05, 0), (12.0, 0.10, 6.0), stone, decor=dict(top=both(blocks(3, 6), cracks(3), circuit('lattice', 4))), top=(0.98, 0.96), skip=('bottom',))
    m.at('Gate')
    gate(m, rack, 'gunmetal', 'lattice', racks(2))

    # ---- the Print Floor: walls eight metres at a time, a ceiling, cradles, and the Reclaimer ----
    hall_wall(m, rack, both(grille(6, 0.52, 0.92, 'gunmetal'), rect(0.06, 0.18, 0.44, 0.46, 'glass', (1, 2, 3)), shape([(0.18, 0.18), (0.32, 0.18), (0.30, 0.34), (0.25, 0.44), (0.20, 0.34)], 'bore', (2, 3), False), circuit('lattice', 3)), steel, 'lattice', 'gunmetal')
    m.at('Ceiling')
    m.block('ceil', (0, 10.3, 0), (26, 0.5, 8), 'gunmetal', decor=dict(bottom=both(*[line([(0.1 * k, 0), (0.1 * k, 1)]) for k in range(1, 10)], rect(0.44, 0.1, 0.56, 0.9, 'lattice', (1, 2)))), skip=('top', 'x', 'z'), scale=0.5)
    m.block('ceilrib', (0, 9.8, 0), (26, 0.7, 0.6), steel, decor=dict(z=rivets(0.5, 14, 'brass')), skip=('top', 'x'), scale=0.6)
    m.at('Cradle')
    m.arc('cradpad', 0, 360, 0.0, 0.05, 0.85, 0.05, 10, 'lattice', None, repeat=10, wear=0)
    m.arc('cradrim', 0, 360, 0.85, 0.05, 1.25, 0.0, 10, steel, rivets(0.5, 1, 'brass'), repeat=10, tone='flat')
    for s in (-1, 1):
        m.prism('cradpost', [(1.3, 0.0), (1.8, 0.0), (1.9, 3.0), (0.6, 4.4), (0.4, 4.0), (1.4, 2.8)], 0.20, steel, decor=both(rivets(0.3, 2, 'brass'), hatch(0, 0, 1, 0.3), line([(0.8, 0.1), (0.85, 0.6)], 'lattice'))) if s > 0 else m.prism('cradpost', [(-1.3, 0.0), (-1.8, 0.0), (-1.9, 3.0), (-0.6, 4.4), (-0.4, 4.0), (-1.4, 2.8)], 0.20, steel)
    m.loft('cradhead', [(3.4, 0.16), (3.7, 0.46), (4.3, 0.40), (4.6, 0.2)], 7, 'gunmetal', axis='y', caps=('arc', 'gunmetal'), decors=[None, rivets(0.5, 1, 'brass'), None])
    m.at('Reclaimer')
    m.block('mouth', (0, 3.5, 0.3), (10.0, 7.0, 0.4), dark, decor=dict(front=both(grille(5, 0.1, 0.9, 'alarm'), eye('alarm', 0.5, 0.62, 0.16, 'gunmetal'))), skip=('back',))
    tooth = both(hatch(0, 0, 1, 0.5), rivets(0.9, 1, 'brass'))
    for k in range(6):
        m.block('toothup', (-4.1 + 1.64 * k, 6.3, 0.8), (1.3, 1.8, 0.5), 'steel', decor=tooth, wide=(0.1, 0.4))
        m.block('toothlow', (-4.1 + 1.64 * k, 0.8, 0.8), (1.3, 1.6, 0.5), 'steel', decor=tooth, top=(0.1, 0.4))
    for s in (-1, 1):
        m.block('jaw', (s * 5.5, 3.8, 0.6), (1.4, 7.8, 1.2), 'gunmetal', decor=both(panel(0.1, 'steel'), stripes(1, 'hazard', 0, 1, 0, 1, 0.0, 0.12), line([(0.5, 0.15), (0.5, 0.9)], 'alarm')), top=(0.9, 0.9))
    m.block('lip', (0, 7.7, 0.6), (12.6, 1.2, 1.3), 'gunmetal', decor=both(rivets(0.8, 9, 'brass'), stripes(12, 'alarm', 0.6, 0.5, 0, 1, 0.1, 0.5)), top=(0.94, 0.9))
    m.at('Body')
    return m


def gate(m, shell_mat, trim, glow, back):
    """The gate to a raid at the end of the yard: its front is +z, and its beam carries the sign."""
    for s in (-1, 1):
        m.block('gpil', (s * 3.6, 3.2, 0), (1.7, 6.4, 1.7), shell_mat, decor=both(panel(0.1, 'steel'), line([(0.5, 0.08), (0.5, 0.9)], glow, 2)), top=(0.84, 0.84))
        m.block('gfoot', (s * 3.6, 0.35, 0), (2.3, 0.7, 2.3), trim, decor=rivets(0.5, 4, 'brass'), top=(0.8, 0.8))
        m.block('gfin', (s * 4.6, 6.9, 0), (0.5, 2.4, 1.2), trim, turn=(0, 0, s * -18), decor=both(line([(0.5, 0.1), (0.5, 0.9)], glow), hatch(0, 0, 1, 0.3)), top=(0.4, 0.5))
    m.block('gbm', (0, 5.6, 0), (9.0, 1.5, 1.6), shell_mat, decor=dict(z=panel(0.06, 'steel'), x=None), top=(0.98, 0.94), wear=0)
    m.block('gback', (0, 2.5, -0.6), (5.6, 5.0, 0.3), trim, decor=both(line([(0.5, 0), (0.5, 1)]), panel(0.06, 'steel'), circuit(glow, 3)), skip=('x', 'top', 'bottom'))


# =====================================================================================
# the Deep Lattice: a kit for each theme
# =====================================================================================

def index():
    """The hub: a round reading room, 52 m across, walled in card catalogue."""
    m = kit('Index')
    drawers = both(*[both(*[both(rect(0.04 + 0.19 * i, 0.03 + 0.12 * j, 0.20 + 0.19 * i, 0.13 + 0.12 * j, 'timber', (0, 1, 2)), rect(0.09 + 0.19 * i, 0.08 + 0.12 * j, 0.15 + 0.19 * i, 0.11 + 0.12 * j, 'cream', (0,), False)) for i in range(5)]) for j in range(8)])
    shell(m, 26.0, 12.0, 'inkwell', both(*[line([(0, 0.14 * k), (1, 0.14 * k)], 'inkwell', 1, 0) for k in range(1, 7)], circuit('arc', 2)), 'steel', 'steel', 'timber', both(line([(0.5, 0.05), (0.5, 0.95)], 'arc'), rivets(0.98, 1, 'brass')),
          'inkwell', both(*[line([(0, 0.2 * k), (1, 0.2 * k)], 'inkwell', 1, 0) for k in range(1, 5)], circuit('arc', 2, 2)), 'arc', wide=0.8, deep=0.7)
    tracks(m, 'arc', (7.8, 8.1), (18.2, 18.5), (23.8, 24.1))
    m.at('Catalogue')
    m.block('cat', (0, 3.2, 0), (4.3, 5.8, 1.3), 'bark', decor=dict(back=drawers, x=planks(5)), skip=('front', 'bottom'), wear=0)
    m.block('catcap', (0, 6.3, -0.05), (4.7, 0.5, 1.6), 'timber', decor=dict(z=rivets(0.5, 5, 'brass')), top=(0.94, 0.9))
    m.block('catopen', (0.62, 2.66, -0.95), (0.70, 0.60, 0.9), 'timber', decor=dict(back=rect(0.3, 0.45, 0.7, 0.75, 'cream'), top=corrugate(6, False)), mats=dict(top='cream'))
    m.block('ladder', (-1.5, 3.0, -0.95), (0.7, 5.8, 0.10), 'brass', turn=(9, 0, 0), decor=dict(z=both(rect(0.18, 0, 0.82, 1, 'bark', (2,), False), *[rect(0.0, 0.06 + 0.12 * k, 1.0, 0.09 + 0.12 * k, 'brass', (0, 1), False) for k in range(8)])))
    m.at('Desk')
    m.arc('desktop', 0, 360, 3.0, 0.02, 4.3, 0.02, 16, 'paper', both(line([(0, 0.2), (1, 0.2)]), line([(0, 0.8), (1, 0.8)]), shape([(0.3, 0.35), (0.7, 0.35), (0.7, 0.65), (0.3, 0.65)], 'inkwell', (1,))), repeat=16, tone='flat')
    m.at('Body')
    return m


def ember():
    """Stone and Ember's vortex, and the Cinder Shelves."""
    m = kit('Ember')
    lava = both(cracks(5, 0.6), line([(0.1, 0.0), (0.22, 0.3), (0.14, 0.5), (0.3, 0.8)], 'ember'), line([(0.7, 0.1), (0.62, 0.35), (0.78, 0.6)], 'ember'), hatch(0, 0, 1, 0.4), blocks(5, 2))
    shell(m, R, 26.0, 'basalt', lava, 'gunmetal', 'gunmetal', 'basalt', both(blocks(7, 1), cracks(2), line([(0.5, 0.05), (0.4, 0.5), (0.55, 0.9)], 'ember')), 'basalt', both(cracks(4), blocks(6, 2)), 'ember', wide=2.6, deep=1.8)
    tracks(m, 'mirage', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('Menhir')
    m.block('menhir', (0, 6.0, 0), (3.6, 12.0, 2.6), 'basalt', turn=(3, 0, 2), decor=both(cracks(3), spiral('limestone', 1.6, 0.26), drip('limestone', 0.2, 0.05), hatch(0, 0, 1, 0.3)), top=(0.6, 0.7), lean=(0.3, 0))
    m.block('mfoot', (1.6, 0.5, -1.2), (1.4, 1.1, 1.2), 'basalt', turn=(8, 30, 6), decor=cracks(2), top=(0.7, 0.7))
    m.at('Brazier')
    m.loft('bowl', [(0.0, 1.2), (0.5, 0.7), (1.4, 0.7), (2.2, 1.5), (2.5, 1.4)], 8, 'gunmetal', axis='y', decors=[rivets(0.5, 2, 'brass'), None, both(grille(3, 0.2, 0.8, 'ember')), rivets(0.5, 1, 'brass')], caps=(None, 'ember'))
    for k, (a, h) in enumerate(((0, 2.4), (75, 1.7), (150, 2.1), (225, 1.5), (300, 1.9))):
        m.blob('flame', (math.sin(math.radians(a)) * 0.6, 2.4 + h * 0.45, math.cos(math.radians(a)) * 0.6), (0.5, h * 0.6, 0.5), 'ember', seed=k % 2, sides=5, levels=((-1, 0.6), (-0.3, 1), (1, 0.04)), wear=0)
    m.at('Hearth')
    m.arc('hearth', 0, 360, 0.0, 0.02, 3.0, 0.02, 12, 'bore', both(cracks(2), line([(0.2, 0.95), (0.4, 0.6), (0.35, 0.3)], 'mirage'), line([(0.8, 0.9), (0.62, 0.5)], 'mirage')), repeat=6, wear=0)
    m.at('Cairn')
    m.arc('cairn', 0, 360, 0.0, 0.02, 3.0, 0.02, 6, 'limestone', both(spiral(None, 1.4, 0.3), cracks(1)), repeat=6, tone='flat')
    hall_wall(m, 'basalt', both(*[rect(0.06, 0.18 + 0.2 * k, 0.94, 0.21 + 0.2 * k, 'bark', (1, 2)) for k in range(4)], *[rect(0.08 + 0.11 * ((k * 7) % 8), 0.21 + 0.2 * (k % 4), 0.13 + 0.11 * ((k * 7) % 8), 0.32 + 0.2 * (k % 4) - 0.02 * (k % 3), 'bark' if k % 3 else 'rust', (1, 2)) for k in range(22)], cracks(2)), 'gunmetal', 'ember', 'gunmetal')
    m.at('HallProp')
    shelf = both(*[rect(0.02, 0.04 + 0.24 * k, 0.98, 0.08 + 0.24 * k, 'timber', (1, 2)) for k in range(4)], *[rect(0.04 + 0.06 * ((k * 11) % 15), 0.08 + 0.24 * (k % 4), 0.08 + 0.06 * ((k * 11) % 15), 0.24 + 0.24 * (k % 4) - 0.03 * (k % 3), ('bark', 'crimson', 'basalt')[k % 3], (0, 1, 2)) for k in range(34)], line([(0.3, 0.3), (0.34, 0.5), (0.30, 0.7)], 'ember'), line([(0.72, 0.1), (0.7, 0.4)], 'ember'))
    m.block('cinder', (0, 2.75, 0), (3.0, 5.5, 9.0), 'bore', decor=dict(x=shelf, z=both(planks(5), cracks(3), line([(0.5, 0.2), (0.4, 0.7)], 'ember'))), top=(0.94, 0.98), mats=dict(z='bark', top='bark'), wear=0)
    m.at('Body')
    return m


def tide():
    """Tide and Gale's vortex, and the Frozen Stacks."""
    m = kit('Tide')
    ice = both(cracks(4, 0.6, True), line([(0.1, 0.1), (0.3, 0.4), (0.2, 0.7), (0.45, 0.95)], 'frost'), line([(0.9, 0.2), (0.7, 0.5), (0.8, 0.8)], 'frost'), drip('white', 0.3, 0.06), hatch(0, 0, 1, 0.2, 4))
    shell(m, R, 26.0, 'ice', ice, 'steel', 'white', 'glass', both(line([(0.5, 0.02), (0.5, 0.96)], 'frost'), cracks(2)), None, None, 'frost', wide=2.2, deep=1.6)
    tracks(m, 'frost', (8.0, 8.5), (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('IcePillar')
    m.loft('pillar', [(0.0, 1.9), (1.0, 1.5), (9.0, 1.0), (13.0, 0.1)], 6, 'ice', axis='y', decors=[None, both(cracks(2), line([(0.0, 0.5), (0.5, 0.35), (1.0, 0.5)], 'frost')), line([(0.0, 0.5), (0.9, 0.5)], 'frost')], alt=2)
    m.loft('shard', [(0.0, 0.9), (4.6, 0.5), (6.2, 0.04)], 5, 'ice', centre=(1.6, 0, -0.5), axis='y', decors=[cracks(1), None])
    m.blob('drift', (0, 0.1, 0), (2.6, 0.6, 2.4), 'white', seed=3, sides=8, levels=((-0.4, 1.0), (0.3, 0.7), (1, 0.3)), decor=hatch(0, 0, 1, 0.4, 4))
    m.at('Vane')
    m.tube('pole', [(0, 0, 0), (0, 12.4, 0)], [0.24, 0.12], 'steel', 6, decor=rivets(0.5, 6, 'brass'))
    m.loft('polefoot', [(0, 0.9), (0.6, 0.4)], 7, 'steel', axis='y', decors=[rivets(0.4, 1, 'brass')])
    m.plate('sail', [(-1.9, -0.2), (-1.0, 0.1), (0.4, 0.1), (0.6, 0.8), (2.4, 0.5), (2.0, 0.0), (2.4, -0.6), (0.6, -0.8), (0.4, -0.1), (-1.0, -0.1)], 0.10, 'white', centre=(0, 12.5, 0), turn=(0, 14, 0), decor=both(line([(0.5, 0.1), (0.95, 0.3)]), line([(0.5, 0.9), (0.95, 0.7)]), folds(3)))
    for k in range(3):
        with m.frame(at=(0, 10.4, 0), turn=(0, 120 * k, 0)):
            m.tube('cuparm', [(0, 0, 0), (0, 0, 1.2)], 0.06, 'steel', 4, caps=False)
            m.loft('cup', [(-0.3, 0.1), (0.2, 0.42)], 6, 'faded', centre=(0, 0, 1.4), axis='x', caps=('faded', 'bore'))
    hall_wall(m, 'ice', both(ice, *[rect(0.08, 0.2 + 0.2 * k, 0.92, 0.23 + 0.2 * k, 'glass', (1, 2)) for k in range(4)]), 'steel', 'frost', 'white')
    m.at('HallProp')
    shelf = both(*[rect(0.02, 0.04 + 0.24 * k, 0.98, 0.08 + 0.24 * k, 'steel', (0, 1)) for k in range(4)], *[rect(0.04 + 0.06 * ((k * 11) % 15), 0.08 + 0.24 * (k % 4), 0.08 + 0.06 * ((k * 11) % 15), 0.24 + 0.24 * (k % 4) - 0.03 * (k % 3), ('glass', 'faded', 'paper')[k % 3], (0, 1, 2)) for k in range(26)], drip('white', 0.4, 0.06))
    m.block('stacks', (0, 2.75, 0), (3.0, 5.5, 9.0), 'glass', decor=dict(x=shelf, z=ice), top=(0.94, 0.98), mats=dict(top='white', z='ice'), wear=0)
    for k in range(5):
        m.block('icicle', (-1.44, 4.7 - 0.2 * (k % 2), -3.6 + 1.8 * k), (0.3, 1.5 + 0.4 * (k % 3), 0.3), 'ice', wide=(0.1, 0.1))
    m.at('Body')
    return m


def bloom():
    """Bloom and Reason's vortex, and the Seed Terraces."""
    m = kit('Bloom')
    hedge = both(hatch(0, 0, 0.5, 0.5), hatch(0.5, 0.4, 1, 0.8, 4), *[line([(0.08 + 0.1 * k, 0.1 + 0.08 * ((k * 5) % 9)), (0.14 + 0.1 * k, 0.14 + 0.08 * ((k * 5) % 9))], 'leaf', 1, 0) for k in range(9)], circuit('bloom', 1), drip('leaf', 0.4, 0.10))
    shell(m, R, 26.0, 'turf', hedge, 'steel', 'bark', 'bark', both(hatch(0, 0, 1, 1, 5), cracks(2), line([(0.5, 0.05), (0.4, 0.4), (0.6, 0.7), (0.5, 0.95)], 'bloom')), 'turf', both(hatch(0, 0, 1, 0.3), *[line([(0.0, 0.18 * k), (0.5, 0.18 * k + 0.1), (1.0, 0.18 * k)], 'bark', 2, 1) for k in range(1, 6)]), 'bloom', wide=2.0, deep=1.6)
    tracks(m, 'bloom', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('Tree')
    m.tube('trunk', [(0, 0, 0), (0.4, 3.0, 0.1), (-0.2, 6.6, 0)], [0.95, 0.6, 0.45], 'bark', 7, decor=both(hatch(0, 0, 1, 0.4), cracks(1)))
    m.blob('crown', (0, 8.4, 0), (3.2, 2.0, 3.0), 'leaf', seed=21, sides=9, decor=both(hatch(0, 0, 0.5, 1), line([(0.3, 0.6), (0.6, 0.75)], 'leaf', 1, 0)))
    m.blob('crownB', (1.6, 10.2, 0.4), (1.8, 1.2, 1.7), 'leaf', seed=4, sides=8, decor=hatch(0, 0, 0.5, 1))
    for k in range(5):
        a = math.radians(72 * k)
        m.blob('fruit', (math.cos(a) * 2.5, 7.0 - 0.3 * (k % 2), math.sin(a) * 2.3), (0.34, 0.44, 0.34), 'bloom', seed=1, sides=6, wear=0)
    m.at('Pylon')
    m.block('pyl', (0, 6.0, 0), (1.8, 12.0, 1.8), 'inkwell', decor=dict(back=both(panel(0.1, 'steel'), circuit('arc', 2), line([(0.5, 0.04), (0.5, 0.92)], 'arc', 2)), x=both(panel(0.1, 'steel'), circuit('arc', 1))), top=(0.7, 0.7))
    m.block('pylcap', (0, 12.6, 0), (1.1, 1.1, 1.1), 'paper', turn=(30, 45, 0), decor=both(panel(0.2, None), rect(0.36, 0.36, 0.64, 0.64, 'arc')))
    m.block('pylfoot', (0, 0.4, 0), (2.7, 0.8, 2.7), 'steel', decor=rivets(0.5, 4, 'brass'), top=(0.76, 0.76))
    hall_wall(m, 'turf', both(hedge, *[rect(0.0, 0.24 + 0.24 * k, 1.0, 0.27 + 0.24 * k, 'bark', (0, 1)) for k in range(3)]), 'bark', 'bloom', 'bark')
    m.at('HallProp')
    m.block('bed', (0, 1.1, 0), (3.1, 2.2, 9.0), 'timber', decor=dict(x=both(planks(3), rivets(0.5, 6, 'gunmetal'), drip('leaf', 0.5, 0.1)), z=planks(3)), top=(0.94, 0.98), mats=dict(top='loam'))
    for k in range(4):
        m.blob('shrub', (0.2 * (k % 2), 3.2 + 0.5 * (k % 2), -3.3 + 2.2 * k), (1.3, 1.5, 1.2), 'leaf', seed=30 + k % 2, sides=7, decor=both(hatch(0, 0, 0.5, 1), rect(0.4, 0.4, 0.55, 0.6, 'bloom', (0, 1))))
    m.at('Body')
    return m


def rot():
    """The Rotten Hall: Rootrot's."""
    m = kit('Rot')
    slime = both(hatch(0, 0, 1, 0.3), cracks(3), drip('plum', 0.45, 0.06), line([(0.2, 0.05), (0.3, 0.3), (0.16, 0.5)], 'shade'), blocks(5, 2, 0))
    shell(m, R, 22.0, 'loam', slime, 'steel', 'rot', 'bark', both(hatch(0, 0, 1, 1, 5), line([(0.3, 0.0), (0.7, 0.3), (0.3, 0.6), (0.6, 0.95)], 'shade')), 'rot', both(cracks(4), hatch(0, 0, 1, 0.4), *[line([(0.1 + 0.2 * k, 0.0), (0.16 + 0.16 * k, 1.0)], 'plum', 2, 1) for k in range(5)]), 'shade', wide=2.4, deep=1.8)
    # five rings, for the five times it falls back from the door
    tracks(m, 'bloom', *[(12 + 11 * k, 12.4 + 11 * k) for k in range(5)], name='Rings')
    tracks(m, 'shade', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('SeedCore')
    m.loft('bed', [(0.0, 1.9), (0.4, 1.5)], 8, 'bark', axis='y', decors=[both(planks(1), rivets(0.5, 1))], caps=(None, 'loam'))
    m.blob('core', (0, 1.6, 0), (0.75, 1.2, 0.75), 'bloom', seed=2, sides=7, wear=0, decor=line([(0.5, 0), (0.5, 1)], 'bloom', 1, 0))
    for k in range(4):
        with m.frame(turn=(0, 90 * k + 20, 0)):
            m.prism('sepal', [(0.5, 0.3), (1.2, 0.5), (1.5, 1.4), (1.1, 2.4), (1.1, 1.4), (0.8, 0.8)], 0.34, 'leaf', taper=lambda z, y: 0.3 if y > 2 else 1.0, decor=line([(0.5, 0.1), (0.7, 0.8)], 'bloom'))
    m.at('Growth')
    m.blob('lump', (0, 1.4, 0), (2.3, 2.0, 1.8), 'rot', seed=9, sides=8, decor=both(cracks(2), line([(0.2, 0.2), (0.5, 0.6)], 'shade')))
    m.blob('lumpB', (1.5, 0.9, -0.7), (1.2, 1.1, 1.0), 'plum', seed=4, sides=7, decor=cracks(1))
    for x, y, r in ((-0.9, 3.6, 0.9), (0.5, 4.3, 0.7), (1.7, 2.4, 0.6)):
        m.loft('stalk', [(1.4, r * 0.4), (y, r * 0.28)], 5, 'paper', centre=(x, 0, 0), axis='y')
        m.loft('cap', [(y - 0.1, r * 1.5), (y + r * 0.5, r * 1.2), (y + r, r * 0.4)], 8, 'violet', centre=(x, 0, 0), axis='y', caps=('shade', 'violet'), decors=[rivets(0.5, 1, 'cream'), None])
    m.at('Body')
    return m


def weather():
    """The Weather Office, open to a storm, and the Stormwalk."""
    m = kit('Weather')
    glass = both(line([(0.5, 0), (0.5, 1)], 'steel', 2, 1), line([(0, 0.33), (1, 0.33)], 'steel', 2, 1), line([(0, 0.66), (1, 0.66)], 'steel', 2, 1), line([(0.1, 0.4), (0.4, 0.62)], 'glass', 1, 0), line([(0.6, 0.72), (0.9, 0.94)], 'glass', 1, 0), cracks(1))
    shell(m, R, 14.0, 'glass', glass, 'steel', 'steel', 'steel', both(rivets(0.02, 1, 'brass'), rivets(0.5, 1, 'brass'), rivets(0.98, 1, 'brass'), *[line([(0.1, 0.1 * k), (0.4, 0.1 * k)], 'bolt') for k in range(1, 10)]), None, None, 'bolt', wide=1.6, deep=1.3)
    tracks(m, 'bolt', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('Dial')
    m.arc('dial', 0, 360, 15.5, 0.02, 16.1, 0.02, 32, 'pearl', line([(0.5, 0.0), (0.5, 1.0)], 'pearl', 1, 3), repeat=32, wear=0, scale=0.7)
    m.at('Mast')
    m.tube('pole', [(0, 0, 0), (0, 18.6, 0)], [0.32, 0.14], 'steel', 6, decor=both(rivets(0.5, 9, 'brass'), hatch(0, 0, 1, 0.3)), scale=0.7)
    m.plate('arrow', [(-2.2, -0.15), (-2.2, 0.15), (0.8, 0.15), (0.8, 0.6), (2.2, 0.0), (0.8, -0.6), (0.8, -0.15)], 0.12, 'brass', centre=(0, 18.5, 0), turn=(0, 10, 0), decor=hatch(0, 0, 1, 0.4))
    m.plate('fin', [(-2.6, -0.8), (-1.4, 0.0), (-2.6, 0.8), (-2.1, 0.0)], 0.10, 'faded', centre=(0, 18.5, 0), turn=(0, 10, 0))
    m.loft('globe', [(15.6, 0.2), (16.0, 0.8), (16.7, 0.8), (17.1, 0.2)], 7, 'bolt', axis='y', wear=0, decors=[None, line([(0.5, 0), (0.5, 1)], None), None])
    m.at('Barometer')
    m.block('case', (0, 12, 0), (5.2, 24, 1.3), 'timber', decor=dict(back=both(panel(0.05, 'brass'), rect(0.38, 0.06, 0.62, 0.92, 'white', (0, 1)), *[line([(0.62, 0.08 + 0.042 * k), (0.70 if k % 5 else 0.78, 0.08 + 0.042 * k)], 'cream') for k in range(20)], rect(0.44, 0.08, 0.56, 0.58, 'alarm', (0, 1)))), top=(0.9, 0.9), skip=('front', 'bottom'))
    m.loft('bulbB', [(-0.5, 1.2), (0.0, 1.5), (0.6, 1.0)], 9, 'brass', centre=(0, 1.8, -0.7), axis='z', caps=('alarm', None))
    m.plate('crownB', [(-2.8, 0), (2.8, 0), (2.0, 1.2), (0.8, 1.0), (0, 2.4), (-0.8, 1.0), (-2.0, 1.2)], 0.4, 'brass', centre=(0, 24, 0), decor=both(spiral(None, 1.2, 0.3), hatch(0, 0, 1, 0.3)))
    m.at('Cloud')
    for k, (x, y, z, s) in enumerate(((-8, 0, 0, 1.0), (0, 1.4, 1, 1.35), (8, -0.2, -1, 1.0), (3, 3.2, 0, 0.9), (-4, 2.4, 0, 0.8))):
        m.blob('cloud%d' % (k % 2), (x, y, z), (6.0 * s, 3.2 * s, 5.0 * s), 'white', seed=40 + k, sides=8, levels=((-0.6, 0.8), (-0.2, 1.0), (0.5, 0.8), (1, 0.35)), decor=both(hatch(0, 0, 1, 0.35, 4), line([(0.2, 0.6), (0.5, 0.75)], 'white', 1, 2)), scale=0.35)
    m.plate('boltC', [(0.0, 0.0), (1.4, -2.6), (0.6, -2.6), (2.0, -6.2), (-0.6, -2.0), (0.4, -2.0), (-1.0, 0.2)], 0.2, 'bolt', centre=(1, -2.0, 0), wear=0)
    hall_wall(m, 'glass', glass, 'steel', 'bolt', 'steel')
    m.at('HallProp')
    m.block('plinth', (0, 0.6, 0), (3.0, 1.2, 9.0), 'steel', decor=both(panel(0.1, 'brass'), stripes(8, 'hazard', 0.4, 0.4, 0, 1, 0, 0.2)), top=(0.9, 0.96))
    for k, h in enumerate((4.4, 5.6, 4.0)):
        z = -3.0 + 3.0 * k
        m.tube('coil', [(0, 1.2, z), (0, h, z)], [0.5, 0.3], 'gunmetal', 7, decor=corrugate(7))
        m.blob('spark', (0, h + 0.4, z), (0.55, 0.55, 0.55), 'bolt', seed=k, sides=6, wear=0)
    m.at('Body')
    return m


def unfiling():
    """The Unfiling's room of drawers, and the Card Rows."""
    m = kit('Files')
    drawer = lambda f0, g0, f1, g1: both(rect(f0, g0, f1, g1, 'steel', (0, 1, 1, 2)), rect(f0 + (f1 - f0) * 0.3, g0 + (g1 - g0) * 0.5, f1 - (f1 - f0) * 0.3, g0 + (g1 - g0) * 0.8, 'cream', (0,)), rect(f0 + (f1 - f0) * 0.42, g0 + (g1 - g0) * 0.2, f1 - (f1 - f0) * 0.42, g0 + (g1 - g0) * 0.34, 'brass', (0, 1), False))
    wall = both(*[drawer(0.03 + 0.24 * i, 0.02 + 0.14 * j, 0.24 + 0.24 * i, 0.145 + 0.14 * j) for i in range(4) for j in range(7)], rect(0.27, 0.44, 0.48, 0.565, 'bore', (2, 3)))
    shell(m, R, 24.0, 'inkwell', wall, 'steel', 'steel', 'inkwell', both(line([(0.5, 0.03), (0.5, 0.95)], 'arc', 2), panel(0.12, 'steel')), 'inkwell', both(*[line([(0, 0.2 * k), (1, 0.2 * k)], 'inkwell', 1, 0) for k in range(1, 5)], circuit('arc', 3, 2)), 'arc', wide=1.8, deep=1.4)
    tracks(m, 'arc', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('Well')
    m.arc('well', 0, 360, 0.0, 0.02, 6.0, 0.02, 16, 'bore', both(line([(0, 0.4), (1, 0.4)], 'inkwell', 1, 0), line([(0, 0.7), (1, 0.7)], 'inkwell', 1, 0)), repeat=16, wear=0)
    m.arc('wellrim', 0, 360, 6.0, 0.02, 6.5, 0.02, 16, 'arc', stripes(3, 'bore', 0.5, 0.4), repeat=16, wear=0)
    m.at('Cabinet')
    front = both(*[drawer(0.06, 0.03 + 0.19 * j, 0.94, 0.20 + 0.19 * j) for j in range(5)])
    m.block('cab', (0, 5.0, 0), (6.0, 10.0, 3.0), 'steel', decor=dict(back=front, x=both(panel(0.1), hatch(0, 0, 1, 0.4))), skip=('front', 'bottom'), wear=0)
    m.block('opened', (0, 4.75, -2.3), (5.0, 1.5, 2.0), 'steel', decor=dict(back=drawer(0.05, 0.08, 0.95, 0.92), x=None), mats=dict(top='paper'))
    m.block('sheet', (1.2, 5.8, -2.6), (1.3, 1.5, 0.05), 'paper', turn=(8, 14, 12), decor=both(*[line([(0.15, 0.2 + 0.15 * k), (0.8, 0.2 + 0.15 * k)]) for k in range(5)]))
    m.block('cabtop', (0, 10.2, -0.1), (6.4, 0.5, 3.4), 'inkwell', decor=dict(z=line([(0.03, 0.5), (0.97, 0.5)], 'arc')))
    m.at('Shelter')
    m.block('shel', (0, 3.0, 0), (7.0, 6.0, 1.0), 'steel', decor=dict(z=both(panel(0.06), stripes(6, 'hazard', 0.5, 0.5, 0, 1, 0.0, 0.10), shape([(0.40, 0.30), (0.60, 0.30), (0.60, 0.62), (0.50, 0.74), (0.40, 0.62)], 'arc', (0, 1, 2)))), top=(0.94, 0.7))
    for s in (-1, 1):
        m.block('shelfoot', (s * 2.6, 0.7, 0), (0.9, 1.4, 2.6), 'gunmetal', decor=rivets(0.5, 2, 'brass'), top=(0.9, 0.4))
    hall_wall(m, 'inkwell', wall, 'steel', 'arc', 'steel')
    m.at('HallProp')
    side = both(*[drawer(0.02 + 0.123 * i, 0.03 + 0.19 * j, 0.13 + 0.123 * i, 0.20 + 0.19 * j) for i in range(8) for j in range(5)])
    m.block('cards', (0, 2.75, 0), (3.0, 5.5, 9.0), 'steel', decor=dict(x=side, z=both(panel(0.08), rect(0.3, 0.6, 0.7, 0.8, 'cream'))), top=(0.98, 0.99), mats=dict(top='inkwell'), wear=0)
    m.at('Body')
    return m


def garden():
    """The Dry Garden, the Wellkeeper's, and the Dunes."""
    m = kit('Garden')
    wall = both(blocks(4, 3), cracks(4, 0.5), drip('sand', 0.0, 0.0), rect(0.2, 0.1, 0.42, 0.7, 'loam', (1, 2)), rect(0.58, 0.1, 0.80, 0.7, 'loam', (1, 2)), spiral(None, 1.2, 0.2))
    shell(m, R, 10.0, 'limestone', wall, 'sand', 'limestone', 'limestone', both(blocks(4, 1), cracks(2), drip('sand', 0.3, 0.1)), None, None, 'mirage', wide=2.0, deep=1.5)
    tracks(m, 'mirage', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('Irrigation')
    for r in (22.0, 42.0):
        m.arc('irr', 0, 360, r, 0.02, r + 0.6, 0.02, 48, 'bronze', both(rivets(0.5, 2, 'brass'), hatch(0, 0, 1, 0.5, 4)), repeat=48, tone='flat', scale=0.7)
    m.at('Well')
    m.loft('kerb', [(0.0, 1.7), (1.1, 1.6), (1.3, 1.75)], 10, 'limestone', axis='y', decors=[both(blocks(2, 1), cracks(1)), None], caps=(None, 'bore'), capdecor=(None, both(eye('bore', 0.5, 0.5, 0.42, 'loam'), cracks(2))))
    for s in (-1, 1):
        m.block('wpost', (s * 1.5, 1.9, 0), (0.24, 3.8, 0.24), 'timber', turn=(0, 0, s * 3), decor=hatch(0, 0, 1, 0.3))
    m.tube('waxle', [(-1.6, 3.5, 0), (1.6, 3.5, 0)], 0.14, 'timber', 6)
    m.tube('wrope', [(0.2, 3.5, 0), (0.2, 2.1, 0.1)], 0.05, 'canvas', 4)
    m.loft('wbucket', [(1.6, 0.26), (2.1, 0.36)], 7, 'timber', centre=(0.2, 0, 0.1), axis='y', caps=('timber', 'bore'), decors=[planks(2, True, False)])
    m.at('Mirage')
    m.sheet('mir', [[(-7 + 2.8 * j, 0.1 + 2.0 * i, 0.4 * math.sin(j * 1.7 + i)) for j in range(6)] for i in range(5)], (14, 8), 'mirage', both(*[line([(0.0, 0.08 + 0.1 * k), (0.3, 0.11 + 0.1 * k), (0.6, 0.07 + 0.1 * k), (1.0, 0.1 + 0.1 * k)], 'mirage', 1, 0 if k % 2 else 2) for k in range(9)], shape([(0.2, 0.05), (0.32, 0.05), (0.30, 0.5), (0.22, 0.5)], 'mirage', (2, 2), False), shape([(0.12, 0.42), (0.4, 0.42), (0.26, 0.72)], 'mirage', (2, 2), False)), wear=0, scale=0.7)
    m.at('Dune')
    m.blob('dune', (0, 0.2, 0), (8.6, 4.0, 3.8), 'sand', seed=17, sides=10, levels=((-0.1, 1.0), (0.3, 0.74), (0.7, 0.4), (1.0, 0.1)), jitter=0.09, decor=both(*[line([(0.0, 0.2 + 0.2 * k), (0.5, 0.26 + 0.2 * k), (1.0, 0.2 + 0.2 * k)], 'sand', 1, 2) for k in range(4)]), scale=0.6)
    hall_wall(m, 'limestone', both(wall, drip('sand', 0.2, 0.05)), 'sand', 'mirage', 'limestone')
    m.at('HallProp')
    m.blob('hdune', (0, 0.4, 0), (2.1, 4.6, 5.0), 'sand', seed=6, sides=9, levels=((-0.1, 1.0), (0.3, 0.8), (0.7, 0.5), (1.0, 0.16)), jitter=0.10, decor=both(*[line([(0.0, 0.2 + 0.2 * k), (0.5, 0.26 + 0.2 * k), (1.0, 0.2 + 0.2 * k)], 'sand', 1, 2) for k in range(4)]))
    m.block('buried', (0.2, 2.8, 1.2), (1.2, 5.0, 1.2), 'limestone', turn=(14, 20, 10), decor=both(blocks(4, 1), cracks(2), spiral(None, 1.2, 0.3)), top=(0.8, 0.8))
    m.at('Body')
    return m


def exam():
    """PROCTOR's Examination Hall, the Maze, the Tilted Rooms, the Upper Ring, and the gate to the whole raid."""
    m = kit('Exam')
    wall = both(*[both(rect(0.06 + 0.46 * i, 0.06, 0.46 + 0.46 * i, 0.80, 'inkwell', (0, 1, 1, 2)), line([(0.14 + 0.46 * i, 0.16), (0.38 + 0.46 * i, 0.16)], 'arc'), eye('arc', 0.26 + 0.46 * i, 0.62, 0.05, 'steel')) for i in range(2)], rect(0.0, 0.86, 1.0, 0.93, 'paper', (0, 1)), *[line([(0.04 + 0.1 * k, 0.86), (0.04 + 0.1 * k, 0.93)]) for k in range(10)])
    shell(m, R, 28.0, 'inkwell', wall, 'steel', 'paper', 'paper', both(line([(0.5, 0.04), (0.5, 0.95)], None), blocks(9, 1, 0), line([(0.2, 0.5), (0.8, 0.5)], 'alarm')), 'inkwell', both(*[line([(0, 0.2 * k), (1, 0.2 * k)], 'inkwell', 1, 0) for k in range(1, 5)], line([(0.5, 0), (0.5, 1)], 'arc', 1, 2)), 'arc', wide=1.9, deep=1.4)
    tracks(m, 'arc', (19.2, 19.6), (44.8, 45.2), (61.7, 62.1))
    m.at('RoundDesk')
    a = 11.25
    m.arc('rdtop', -a, a, R - 6.2, 1.36, R - 2.0, 1.36, 3, 'paper', both(line([(0, 0.1), (1, 0.1)]), line([(0, 0.9), (1, 0.9)]), *[both(rect(0.08 + 0.3 * k, 0.3, 0.26 + 0.3 * k, 0.7, 'cream', (0, 1)), line([(0.11 + 0.3 * k, 0.58), (0.22 + 0.3 * k, 0.58)]), line([(0.11 + 0.3 * k, 0.46), (0.20 + 0.3 * k, 0.46)]), line([(0.19 + 0.3 * k, 0.36), (0.24 + 0.3 * k, 0.40)], 'scarlet', 2)) for k in range(3)]), tone='flat', scale=0.6)
    m.arc('rdfront', -a, a, R - 6.0, 0, R - 6.2, 1.36, 3, 'bark', both(planks(6, True, False), line([(0, 0.92), (1, 0.92)], 'brass', 1)), repeat=3)
    m.at('ExamDesk')
    m.block('edtop', (0, 0.98, 0), (2.5, 0.14, 1.5), 'timber', turn=(5, 0, 0), decor=dict(top=both(rect(0.2, 0.15, 0.5, 0.85, 'cream', (0, 1)), *[line([(0.24, 0.3 + 0.12 * k), (0.46, 0.3 + 0.12 * k)]) for k in range(4)], line([(0.62, 0.2), (0.72, 0.7)], 'brass', 2)), x=None))
    for s in (-1, 1):
        m.block('edleg', (s * 1.0, 0.46, 0), (0.18, 0.92, 1.1), 'bark', decor=dict(x=rect(0.2, 0, 0.8, 0.7, 'bore', (2, 3))))
    m.block('edseat', (0, 0.5, 1.4), (1.6, 0.12, 0.6), 'timber', decor=None)
    m.block('edseatleg', (0, 0.22, 1.4), (1.2, 0.44, 0.4), 'bark', decor=rect(0.15, 0, 0.85, 0.7, 'bore', (2, 3)))
    m.at('Lamp')
    m.tube('larm', [(0, 50, 0), (0, 39.4, 0)], 0.3, 'steel', 6, decor=rivets(0.5, 5, 'brass'), scale=0.6)
    m.loft('lshade', [(36.6, 5.6), (37.4, 5.4), (39.4, 1.6), (40.2, 0.7)], 12, 'gunmetal', axis='y', decors=[None, both(rivets(0.1, 2, 'brass'), hatch(0, 0, 1, 0.3)), None], caps=('ledger', 'gunmetal'))
    for name, glow in (('SealGreen', 'bloom'), ('SealBlue', 'arc'), ('SealYellow', 'bolt'), ('SealRed', 'alarm')):
        m.at(name)
        for s in (-1, 1):
            m.block('sjamb', (s * 3.9, 5.0, 0), (1.4, 10.0, 1.4), 'inkwell', decor=both(panel(0.1, 'steel'), rivets(0.5, 2, 'brass')), top=(0.9, 0.9))
        m.block('slint', (0, 9.6, 0), (9.2, 1.2, 1.6), 'steel', decor=both(rivets(0.5, 7, 'brass')), top=(0.94, 0.9))
        m.block(name, (0, 4.5, 0.1), (6.4, 9.0, 0.3), glow, decor=dict(back=both(*[line([(0, 0.1 * k), (1, 0.1 * k)], glow, 1, 2) for k in range(1, 10)], shape([(0.36, 0.40), (0.64, 0.40), (0.64, 0.62), (0.36, 0.62)], 'steel', (0, 1, 2)), eye('bore', 0.5, 0.52, 0.06, 'brass'))), skip=('front', 'x'), wear=0, scale=0.7)
    # the Maze: a small dark room, walls that turn you round
    m.at('MazeWall')
    m.arc('mzwall', -a, a, 20, 0, 20, 12, 1, 'inkwell', both(*[line([(0.1 + 0.2 * k, 0.05), (0.1 + 0.2 * k, 0.95)], 'inkwell', 1, 0) for k in range(5)], eye('alarm', 0.5, 0.6, 0.12, 'steel'), cracks(2)))
    m.arc('mzroof', -a, a, 20, 12, 2.4, 20, 1, 'bore', line([(0.5, 0), (0.5, 1)], 'alarm', 1, 3), scale=0.5)
    m.block('mzpost', (0, 6, 19.8), (0.9, 12, 0.7), 'steel', decor=dict(back=both(rivets(0.1, 1, 'brass'), rivets(0.9, 1, 'brass'), line([(0.5, 0.2), (0.5, 0.8)], 'alarm')), x=None), skip=('front', 'top', 'bottom'))
    tracks(m, 'pearl', (6.0, 6.3), (14.0, 14.3), (17.8, 18.1), name='MazeTracks')
    m.at('Baffle')
    m.block('baf', (0, 2.5, 0), (7.0, 5.0, 0.6), 'inkwell', decor=dict(z=both(panel(0.06, 'steel'), shape([(0.40, 0.44), (0.60, 0.44), (0.60, 0.34), (0.74, 0.5), (0.60, 0.66), (0.60, 0.56), (0.40, 0.56)], 'alarm', (1, 2)))), top=(0.98, 0.8))
    hall_wall(m, 'inkwell', wall, 'steel', 'arc', 'paper')
    m.at('HallTilt')
    frame = both(rect(0.08, 0.10, 0.92, 0.90, 'paper', (0, 1, 2)), rect(0.16, 0.20, 0.84, 0.80, 'inkwell', (1, 2)), line([(0.3, 0.3), (0.7, 0.3), (0.7, 0.7), (0.3, 0.7), (0.3, 0.3)], 'alarm'), line([(0.16, 0.2), (0.3, 0.3)], 'alarm'), line([(0.84, 0.2), (0.7, 0.3)], 'alarm'), line([(0.84, 0.8), (0.7, 0.7)], 'alarm'), line([(0.16, 0.8), (0.3, 0.7)], 'alarm'))
    m.block('tilt', (0, 2.75, 0), (2.4, 5.5, 8.6), 'paper', decor=dict(x=frame, z=panel(0.12, 'steel')), top=(0.9, 0.94), wear=0)
    m.at('HallStack')
    books = both(*[rect(0.01, 0.02 + 0.24 * k, 0.99, 0.05 + 0.24 * k, 'steel', (0, 1)) for k in range(4)], *[rect(0.02 + 0.048 * ((k * 7) % 20), 0.05 + 0.24 * (k % 4), 0.055 + 0.048 * ((k * 7) % 20), 0.22 + 0.24 * (k % 4) - 0.03 * (k % 3), ('paper', 'indigo', 'steel')[k % 3], (0, 1, 2)) for k in range(52)], line([(0.0, 0.985), (1.0, 0.985)], 'arc', 2))
    m.block('stack', (0, 2.75, 0), (3.0, 5.5, 9.0), 'bore', decor=dict(x=books, z=both(panel(0.1, 'steel'), eye('arc', 0.5, 0.6, 0.2, 'steel'))), mats=dict(z='inkwell', top='inkwell'), wear=0)
    m.at('Gate')
    gate(m, 'inkwell', 'paper', 'arc', None)
    # the frame every doorway of the raid stands in: the panel in it is the Door kit's
    m.at('Portal')
    for s in (-1, 1):
        m.block('ppost', (s * 3.0, 2.6, 0.1), (0.9, 5.2, 1.2), 'steel', decor=both(panel(0.14, 'brass'), line([(0.5, 0.1), (0.5, 0.9)], 'arc')), top=(0.86, 0.86))
    m.block('plint', (0, 5.2, 0.1), (7.4, 0.9, 1.4), 'steel', decor=dict(z=both(rect(0.06, 0.25, 0.94, 0.72, 'arc', (0, 1, 2)), *[line([(0.1 * k, 0.25), (0.1 * k, 0.72)]) for k in range(1, 10)]), x=None), top=(0.92, 0.9))
    m.at('Body')
    return m


KITS = [granary, store, index, ember, tide, bloom, rot, weather, unfiling, garden, exam]
SIZES = {n: 512 for n in ('Granary', 'Store', 'Index', 'Ember', 'Tide', 'Bloom', 'Rot', 'Weather', 'Files', 'Garden', 'Exam')}

if __name__ == '__main__':
    forge.run(KITS, 'Arenas', 'EwKit_', 'EwArenas.blend', SIZES, columns=9, inked=False)
