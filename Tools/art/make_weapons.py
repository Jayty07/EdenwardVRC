"""Edenward - builds the six classes' weapons in Blender, in the Inkbound Retro style.

Run:  pip install bpy numpy pillow      (or run it with Blender's own Python)
      python3 Tools/art/make_weapons.py                 models, textures, FBX files and the .blend
      python3 Tools/art/make_weapons.py --sheet DIR     and preview pictures of each, rendered in Cycles

Writes  Assets/Edenward/Art/Weapons/EwWeapon_<name>.fbx and .png    what Unity uses
        ArtSource/Weapons/EwWeapons.blend                           everything, to work on by hand

The rules are the art style guide's: 150 to 500 triangles a weapon, one 128 x 128 texture, big angular
shapes, one asymmetry each, bolts and seams painted, a strong silhouette outline (which the Edenward/Inked
shader draws; it is not in the model).

The numbers the game depends on are kept: the grip at the origin and the business end along +Z, the
greatsword's chain path (0.16 to 1.16 m, 0.088 m each side) and tip, the cannon's muzzle at 0.27 m, the
rifle's barrel at 0.05 m up. Each model also carries markers, empties that EwWeaponBuilder reads: the
axes, the muzzle, and where the moving parts turn.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from inkbound import INK, RAMPS, Model, painted_light, to_blender  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Edenward', 'Art', 'Weapons')
SOURCE = os.path.join(ROOT, 'ArtSource', 'Weapons')


# ==========================================================================================
# drawings used more than once
# ==========================================================================================
def grain(c):
    """Wood: long wavering lines along the grip."""
    ch = c.c
    for k in range(3):
        v = ch.v0 + (ch.v1 - ch.v0) * (0.2 + 0.28 * k)
        c.line((ch.u0, v), (ch.u1, v + (ch.v1 - ch.v0) * 0.12), RAMPS['wood'][3])


def rings(mat, at, wide=1):
    """Bands of another material across a turned part, at these shares of its length."""
    def draw(c):
        ch = c.c
        for f in at:
            u = ch.u0 + (ch.u1 - ch.u0) * f
            c.line((u, ch.v0), (u, ch.v1), RAMPS[mat][1], wide)
            x, _ = c.px(u, 0)
            for y in range(c.h):
                c.put(x + wide, y, INK)
                c.put(x - 1, y, INK)
    return draw


def pane(mat, f0=0.2, f1=0.8, g=0.25):
    """A window of light let into a facet."""
    def draw(c):
        ch = c.c
        lu, lv = ch.u1 - ch.u0, ch.v1 - ch.v0
        c.rect(ch.u0 + lu * f0, ch.v0 + lv * g, ch.u0 + lu * f1, ch.v1 - lv * g, mat, (0, 1, 1), ink=True)
    return draw


def wrap(c):
    """Strips of leather wound round a grip, with an ink line between the turns."""
    ch = c.c
    n = max(2, int((ch.u1 - ch.u0) / 0.03))
    for k in range(n + 1):
        u = ch.u0 + (ch.u1 - ch.u0) * k / n
        c.line((u, ch.v0), (u + 0.012, ch.v1), INK)
        c.line((u + 0.006, ch.v0), (u + 0.018, ch.v1), RAMPS['leather'][0])


# ==========================================================================================
# the Gunslinger's spell revolver
# ==========================================================================================
def revolver():
    m = Model('Revolver')

    def frame(c):
        c.poly([(-0.046, 0.022), (-0.012, 0.014), (-0.006, 0.066), (-0.036, 0.07)], 'brass')
        c.bolt(-0.028, 0.055, 'brass')
        c.bolt(-0.024, 0.03, 'brass')
        c.line((0.112, 0.0), (0.112, 0.09), INK)
        c.bolt(0.122, 0.07)
        c.bolt(0.122, 0.024)
        c.rect(0.0, 0.012, 0.1, 0.074, 'bore', (3, 2, 2))           # the window the cylinder sits in
    m.prism('frame', [(-0.052, 0.0), (-0.060, 0.045), (-0.036, 0.084), (0.10, 0.094), (0.134, 0.076), (0.134, 0.012), (0.10, -0.008), (0.0, -0.010)],
            0.019, 'steel', decor=frame, taper=lambda z, y: 0.82 if y > 0.08 else 1.0)

    # the barrel: a heavy octagon that flares at the muzzle, round a bore that glows
    m.loft('barrel', [(0.128, 0.026), (0.262, 0.0245), (0.272, 0.036), (0.318, 0.033), (0.318, 0.018), (0.292, 0.014)], 8, 'steel',
           centre=(0, 0.052, 0), mats=['steel', 'brass', 'brass', 'steel', 'bore'], caps=(None, 'arc'),
           decors=[rings('gunmetal', [0.16, 0.86]), None, rings('steel', [0.5]), None, None])
    # the rib over the barrel, with the spell coil's window along it
    def rib(c):
        for k in range(4):
            u = 0.146 + k * 0.026
            c.rect(u, 0.080, u + 0.018, 0.0935, 'arc', (0, 1), ink=True)
    m.prism('rib', [(0.12, 0.070), (0.262, 0.070), (0.262, 0.088), (0.246, 0.098), (0.128, 0.098)], 0.0085, 'gunmetal', decor=rib, skip=(0,))
    m.prism('sight', [(0.284, 0.080), (0.312, 0.080), (0.306, 0.106), (0.296, 0.106)], 0.004, 'orange', skip=(0,), wear=0)
    # the lug under the barrel
    def lug(c):
        c.line((0.16, 0.008), (0.25, 0.012), INK)
        c.bolt(0.146, 0.018)
        c.bolt(0.236, 0.022)
    m.prism('lug', [(0.13, -0.002), (0.245, 0.006), (0.262, 0.032), (0.13, 0.032)], 0.012, 'gunmetal', decor=lug, skip=(2,))

    # the hammer and the trigger with its guard
    m.prism('hammer', [(-0.052, 0.066), (-0.030, 0.078), (-0.040, 0.112), (-0.078, 0.118), (-0.072, 0.104), (-0.058, 0.100)], 0.006, 'brass', wear=0)
    m.prism('guard', [(0.0, -0.008), (0.012, -0.048), (0.058, -0.048), (0.082, -0.006), (0.070, -0.006), (0.052, -0.038), (0.018, -0.038), (0.010, -0.008)], 0.006, 'brass', wear=0)
    m.prism('trigger', [(0.030, -0.008), (0.042, -0.008), (0.030, -0.032)], 0.003, 'gunmetal', wear=0)

    # the grip: a hooked wooden stock with a brass heel
    def grip(c):
        grain(c)
        c.poly([(-0.118, -0.118), (-0.05, -0.142), (-0.044, -0.116), (-0.108, -0.092)], 'brass')
        c.bolt(-0.045, -0.045, 'brass')
        c.poly([(-0.062, -0.058), (-0.050, -0.052), (-0.052, -0.080), (-0.066, -0.082)], 'arc', (0, 1), ink=True)
    m.prism('grip', [(-0.050, 0.008), (0.006, -0.006), (-0.012, -0.036), (-0.034, -0.082), (-0.042, -0.128), (-0.062, -0.146), (-0.112, -0.124), (-0.108, -0.092), (-0.080, -0.048), (-0.066, -0.014)],
            0.0175, 'wood', decor=grip, taper=lambda z, y: 1.18 if y < -0.1 else 1.0, skip=(0,))

    # the one odd part: a charge bottle strapped to the outer side of the frame
    m.loft('bottle', [(0.142, 0.006), (0.150, 0.0145), (0.214, 0.0145), (0.224, 0.008)], 6, 'arc', centre=(0.036, 0.036, 0), mats=['brass', 'arc', 'brass'],
           caps=('brass', 'brass'), decors=[None, rings('brass', [0.12, 0.88]), None], tone='round')

    # the cylinder, which EwCombat turns a chamber at a time
    m.at('Cylinder')
    m.pivot((0, 0.043, 0.05))
    def back(c):
        for k in range(6):
            a = math.pi * 2 * k / 6 + math.pi / 6
            u, v = math.cos(a) * 0.025, math.sin(a) * 0.025
            c.put(*c.px(u, v), RAMPS['arc'][0], 1.0)
            x, y = c.px(u, v)
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                c.put(x + dx, y + dy, INK, 0)
    def chamber(c):
        ch = c.c
        c.rect(ch.u0 + 0.012, ch.v0 + 0.004, ch.u1 - 0.014, ch.v1 - 0.004, 'arc', (0, 1), ink=True)
    m.loft('drum', [(0.012, 0.040), (0.020, 0.0455), (0.078, 0.0455), (0.090, 0.036)], 12, 'steel', centre=(0, 0.043, 0), phase=0,
           spokes=[1.0, 1.0], caps=('gunmetal', 'gunmetal'), capdecor=(back, None), mats=['steel', 'steel', 'steel'], decors=[None, chamber, None], alt=2)
    m.charts['drum_1_1'].decor = None
    m.marker('Muzzle', (0, 0.052, 0.33))
    return m


# ==========================================================================================
# the Vanguard's chain-greatsword
# ==========================================================================================
def greatsword():
    m = Model('Greatsword')
    m.fine = 1.75                  # the blade is as long as the texture is wide, so everything else can have finer texels
    # the grip, long enough for two hands
    m.loft('grip', [(-0.372, 0.024), (-0.205, 0.021), (-0.190, 0.029), (-0.172, 0.021), (-0.02, 0.025)], 6, 'leather',
           decors=[wrap, None, None, wrap], mats=['leather', 'brass', 'brass', 'leather'])
    # the pommel: a great hex nut, because that is what was in the box
    def nut(c):
        for k in range(6):
            c.line((0, 0), (math.cos(k * math.pi / 3 + 0.52) * 0.06, math.sin(k * math.pi / 3 + 0.52) * 0.06), RAMPS['gunmetal'][3])
        c.rect(-0.014, -0.014, 0.014, 0.014, 'amber', (0, 1))
    m.loft('pommel', [(-0.436, 0.040), (-0.424, 0.053), (-0.384, 0.053), (-0.368, 0.034)], 6, 'gunmetal', caps=('gunmetal', None), capdecor=(nut, None))

    # the guard: one arm swept forward over the exhausts, the other a blunt hook
    def guard(c):
        c.bolt(0.008, 0.17)
        c.bolt(0.008, 0.10)
        c.bolt(0.006, -0.10)
        c.bolt(0.004, -0.17)
        c.line((-0.03, 0.055), (0.05, 0.055), INK)
        c.line((-0.03, -0.055), (0.05, -0.055), INK)
    m.prism('guard', [(-0.030, -0.045), (-0.018, -0.150), (-0.050, -0.205), (-0.006, -0.238), (0.040, -0.180), (0.044, 0.150), (0.090, 0.222), (0.046, 0.262), (-0.008, 0.190), (-0.030, 0.045)],
            0.038, 'gunmetal', decor=guard, taper=lambda z, y: 0.6 if abs(y) > 0.17 else 1.0)

    # the motor housing, in hazard amber
    def housing(c):
        c.poly([(0.028, -0.128), (0.060, -0.128), (0.140, 0.150), (0.105, 0.150)], 'gunmetal', (2, 3, 3))
        c.poly([(0.190, -0.10), (0.232, -0.07), (0.232, 0.085), (0.190, 0.112)], 'gunmetal', (1, 2, 3))
        for k in range(4):
            v = -0.062 + k * 0.038
            c.line((0.198, v), (0.226, v), INK)
        for p in ((0.045, 0.122), (0.176, 0.128), (0.176, -0.108), (0.05, -0.102)):
            c.bolt(*p, 'amber')
        c.hatch(0.13, -0.125, 0.19, -0.06)
    def vents(c):                                                  # the slope the wielder looks down at
        for k in range(3):
            c.line((-0.03 + k * 0.02, -0.03), (-0.03 + k * 0.02, 0.03), INK, 1)
    m.prism('housing', [(0.030, -0.110), (0.060, -0.140), (0.190, -0.128), (0.240, -0.080), (0.240, 0.092), (0.196, 0.132), (0.128, 0.162), (0.050, 0.156), (0.030, 0.120)],
            0.058, 'amber', decor=housing, taper=lambda z, y: 0.72 if z > 0.2 else (0.8 if abs(y) > 0.13 else 1.0),
            rims={8: ('amber', vents)}, skip=(0,))
    # two exhaust stacks that do not match, raked back over the guard
    for k, (z, y, long, r, x) in enumerate([(0.150, 0.150, 0.125, 0.020, 0.018), (0.098, 0.155, 0.090, 0.0165, -0.020)]):
        def lean(v, z=z, y=y, x=x):
            a = math.radians(-38)
            return (v[0] + x, y + v[1] * math.cos(a) - v[2] * math.sin(a), z + v[1] * math.sin(a) + v[2] * math.cos(a))
        before = len(m.objects['Body']['verts'])
        m.loft('stack', [(0.0, r * 0.92), (long * 0.72, r * 0.92), (long * 0.78, r * 1.35), (long, r * 1.2), (long * 0.86, r * 0.8)], 6, 'gunmetal',
               axis='y', mats=['gunmetal', 'steel', 'steel', 'bore'], caps=(None, 'ember'), decors=[rings('ember', [0.62]), None, None, None]) if k == 0 else \
            m.loft('stackb', [(0.0, r * 0.92), (long * 0.72, r), (long, r * 1.3), (long * 0.84, r * 0.8)], 6, 'gunmetal',
                   axis='y', mats=['gunmetal', 'steel', 'bore'], caps=(None, 'ember'))
        v = m.objects['Body']['verts']
        for i in range(before, len(v)):
            v[i] = lean(v[i])
    # the pull cord's handle, hanging under the housing
    m.box('pull', (0.0, -0.158, 0.090), (0.028, 0.030, 0.090), 'orange', turn=(-12, 0, 0), wear=0)

    # the blade: a flat bar the chain runs round
    def blade(c):
        c.poly([(0.26, -0.034), (1.10, -0.026), (1.17, 0.0), (1.10, 0.026), (0.26, 0.034)], 'steel', (2, 3, 2))
        for k in range(4):                                         # slots cut for lightness, with the motor's heat behind them
            z = 0.47 + k * 0.155
            c.poly([(z, -0.013), (z + 0.09, -0.013), (z + 0.11, 0.013), (z + 0.02, 0.013)], 'ember', (1, 2, 3))
        for z in (0.80, 1.06):
            c.hatch(z, -0.068, z + 0.06, -0.036)
        c.line((0.62, 0.075), (0.66, 0.03), INK)                   # an old crack, and the notch that started it
        c.line((0.66, 0.03), (0.65, 0.01), INK)
    tip = [(1.16 + math.sin(a) * 0.074, math.cos(a) * 0.074) for a in (math.radians(d) for d in (30, 62, 90, 118, 150))]
    m.prism('blade', [(0.20, 0.074), (1.16, 0.074)] + tip + [(1.16, -0.074), (0.20, -0.074)], 0.014, 'steel', decor=blade, skip=(8,), scale=1.0, tone='fall')
    # the plate that braces the blade, on the housing side
    def brace(c):
        c.poly([(0.236, -0.04), (0.30, -0.032), (0.392, 0.004), (0.30, 0.036), (0.236, 0.042)], 'amber')
        c.bolt(0.262, 0.018, 'amber')
        c.bolt(0.262, -0.020, 'amber')
        c.bolt(0.336, 0.004, 'amber')
    m.prism('brace', [(0.225, -0.060), (0.330, -0.052), (0.440, 0.006), (0.330, 0.056), (0.225, 0.064)], 0.026, 'gunmetal', decor=brace,
            taper=lambda z, y: 0.62 if z > 0.4 else 1.0, skip=(4,), wear=0.3)

    # the drive wheel, on both faces, turned by EwChainBlade about x
    m.at('Sprocket')
    m.pivot((0, 0, 0.128))
    def wheel(c):
        for k in range(3):
            a = k * math.pi * 2 / 3 + 0.4
            p = (math.cos(a), math.sin(a))
            c.poly([(-p[1] * 0.009, p[0] * 0.009), (p[0] * 0.040 - p[1] * 0.009, p[1] * 0.040 + p[0] * 0.009),
                    (p[0] * 0.040 + p[1] * 0.009, p[1] * 0.040 - p[0] * 0.009), (p[1] * 0.009, -p[0] * 0.009)], 'orange', (0, 1), ink=False)
        c.rect(-0.009, -0.009, 0.009, 0.009, 'bore', (2, 2), ink=False)
    teeth = [1.0, 1.0, 0.78, 0.78] * 4
    for side in (1, -1):
        r = [(side * 0.054, 0.062), (side * 0.074, 0.062)]
        m.loft('wheel', r, 16, 'steel', axis='x', centre=(0, 0, 0.128), spokes=teeth, caps=(None, 'steel'), capdecor=(None, wheel), phase=0.5, wear=0)

    # one tooth of the chain: the builder lays forty of these round the blade. z runs along the chain, y out of it
    for name, mat in (('Tooth', 'blade'), ('ToothMark', 'orange')):
        m.at(name)
        m.pivot((0, 0, 0))
        m.prism('tooth_' + mat, [(-0.027, -0.010), (0.027, -0.010), (0.027, 0.008), (0.030, 0.036), (0.012, 0.030), (-0.027, 0.010)], 0.017, mat,
                taper=lambda z, y: 0.42 if y > 0.02 else 1.0, wear=0, skip=(0,), rimtone='light')
    m.marker('Tip', (0, 0, 1.24))
    m.marker('Muzzle', (0, 0, 1.24))
    return m


# ==========================================================================================
# the Vanguard's arm cannon
# ==========================================================================================
def cannon():
    m = Model('ArmCannon')

    def shell(c):
        c.poly([(-0.150, 0.004), (-0.118, 0.004), (-0.070, 0.072), (-0.104, 0.072)], 'amber', (0, 1, 2))
        c.poly([(-0.090, 0.004), (-0.058, 0.004), (-0.010, 0.072), (-0.044, 0.072)], 'amber', (0, 1, 2))
        c.line((0.032, -0.04), (0.032, 0.09), INK)
        c.bolt(0.046, 0.058)
        c.bolt(0.046, 0.0)
        c.bolt(0.012, -0.012)
        c.bolt(-0.142, -0.012)
        c.hatch(-0.05, -0.028, 0.03, 0.002)
    def back(c):                                                   # the end by the elbow: a hatch, a gauge and two bolts
        c.rect(-0.026, -0.036, 0.020, 0.010, 'bore', (2, 3))
        for k in range(3):
            c.line((-0.018 + k * 0.012, -0.030), (-0.018 + k * 0.012, 0.004), RAMPS['gunmetal'][0])
        c.rect(-0.014, 0.018, 0.014, 0.042, 'ember', (0, 1, 2))
        c.bolt(0.030, 0.044)
        c.bolt(0.030, -0.046)

    def slope(c):                                                  # and the slope above it, striped
        for k in range(4):
            v = -0.044 + k * 0.026
            c.poly([(-0.030, v), (-0.030, v + 0.013), (0.030, v + 0.019), (0.030, v + 0.006)], 'amber', (0, 1), ink=False)
    m.prism('shell', [(-0.165, -0.026), (0.085, -0.030), (0.098, 0.050), (0.062, 0.078), (-0.110, 0.086), (-0.165, 0.052)], 0.056, 'gunmetal', decor=shell,
            taper=lambda z, y: 0.66 if y > 0.06 else 1.0, rims={4: ('gunmetal', slope), 5: ('gunmetal', back)})
    # the barrel, past the wrist, with a flared mouth
    m.loft('barrel', [(0.075, 0.042), (0.160, 0.038), (0.170, 0.050), (0.262, 0.058), (0.262, 0.036), (0.196, 0.026)], 8, 'gunmetal', centre=(0, 0.018, 0),
           mats=['gunmetal', 'amber', 'steel', 'steel', 'bore'], caps=(None, 'ember'), decors=[rings('steel', [0.4]), None, rings('ember', [0.35], 2), None, None])
    # three coils over the top, the middle one taller
    for k, (z, tall) in enumerate([(-0.082, 0.030), (-0.030, 0.042), (0.022, 0.030)]):
        m.loft('coil%d' % (k % 2), [(0.0, 0.019), (tall, 0.019), (tall + 0.010, 0.012)], 6, 'ember', axis='y', centre=(0, 0.076, z),
               mats=['ember', 'brass'], caps=(None, 'brass'), decors=[rings('brass', [0.2]), None], tone='round', wear=0)
    # the straps round the forearm, which runs under the housing
    for z in (-0.125, 0.030):
        m.loft('strap', [(z - 0.017, 0.056), (z + 0.017, 0.056)], 8, 'leather', centre=(0, -0.036, 0), decors=[rings('brass', [0.45])], wear=0)
    # the odd part: a shell drum on the outer side
    def drum(c):
        c.rect(-0.012, -0.012, 0.012, 0.012, 'amber', (0, 1))
        for k in range(8):
            a = k * math.pi / 4
            x, y = c.px(math.cos(a) * 0.029, math.sin(a) * 0.029)
            c.put(x, y, INK)
    m.loft('drum', [(0.050, 0.040), (0.088, 0.040), (0.096, 0.030)], 8, 'amber', axis='x', centre=(0, 0.018, -0.050), caps=(None, 'gunmetal'), capdecor=(None, drum),
           decors=[rings('gunmetal', [0.4]), None])
    m.marker('Muzzle', (0, 0.018, 0.275))
    return m


# ==========================================================================================
# the Mender's emitter
# ==========================================================================================
def emitter():
    m = Model('Emitter')

    def body(c):
        # four cells down the side: the Mender's resource, in the hand
        c.rect(-0.082, 0.026, 0.050, 0.056, 'gunmetal', (3, 3))
        for k in range(4):
            z = -0.076 + k * 0.031
            c.rect(z, 0.031, z + 0.024, 0.052, 'mend', (0, 1, 1))
        c.line((0.060, 0.0), (0.060, 0.09), INK)
        c.bolt(0.068, 0.066, 'white')
        c.bolt(-0.096, 0.040, 'white')
        c.line((-0.09, 0.070), (0.04, 0.070), RAMPS['orange'][1])
    m.prism('body', [(-0.112, 0.020), (-0.070, 0.004), (0.080, 0.004), (0.092, 0.030), (0.080, 0.076), (-0.060, 0.082), (-0.106, 0.062)], 0.034, 'white', decor=body,
            taper=lambda z, y: 0.7 if y > 0.07 or z < -0.1 else 1.0,
            rims={6: ('gunmetal', lambda c: c.rect(-0.012, -0.012, 0.012, 0.012, 'mend', (0, 1, 2)))})
    # the handle through the fist
    m.prism('grip', [(-0.034, 0.008), (0.020, 0.008), (0.008, -0.092), (-0.012, -0.108), (-0.058, -0.100)], 0.016, 'teal', decor=lambda c: [
        c.line((-0.05, v), (0.02, v + 0.006), RAMPS['teal'][3]) for v in (-0.08, -0.06, -0.04, -0.02)], skip=(0,))
    m.prism('trigger', [(0.022, 0.006), (0.040, 0.006), (0.034, -0.024), (0.026, -0.022)], 0.005, 'orange', wear=0, skip=(0,))
    # the dish: a chunky neck, a wide shell and a bowl of light
    m.loft('dish', [(0.076, 0.024), (0.100, 0.022), (0.128, 0.070), (0.146, 0.076), (0.146, 0.064), (0.118, 0.026)], 8, 'white', centre=(0, 0.038, 0),
           mats=['gunmetal', 'white', 'orange', 'white', 'mend'], caps=(None, 'teal'), decors=[None, rings('gunmetal', [0.55]), None, None, None], tone='flat')
    m.loft('prong', [(0.110, 0.009), (0.176, 0.007), (0.184, 0.013), (0.202, 0.0)], 6, 'brass', centre=(0, 0.038, 0), mats=['brass', 'mend', 'mend'], wear=0)
    # a fin on top, and the odd part: one bent aerial on the outer side
    m.prism('fin', [(-0.088, 0.074), (0.030, 0.076), (-0.010, 0.106), (-0.112, 0.118)], 0.007, 'teal', skip=(0,), decor=lambda c: c.line((-0.09, 0.098), (0.0, 0.088), RAMPS['teal'][0]))
    m.prism('aerial', [(-0.070, 0.062), (-0.056, 0.062), (-0.052, 0.120), (-0.030, 0.150), (-0.040, 0.158), (-0.066, 0.124)], 0.004, 'gunmetal', x=0.034, wear=0)
    m.box('bead', (0.034, 0.156, -0.032), (0.018, 0.018, 0.018), 'orange', turn=(45, 0, 0), wear=0)
    m.marker('Muzzle', (0, 0.038, 0.21))
    return m


# ==========================================================================================
# the Weaver's focus, worn on the hand
# ==========================================================================================
def focus():
    m = Model('Focus')
    # the cuff round the wrist, and the plate over the back of the hand
    m.loft('cuff', [(-0.120, 0.050), (-0.108, 0.057), (-0.060, 0.052), (-0.050, 0.045)], 8, 'violet', mats=['brass', 'violet', 'brass'],
           decors=[None, pane('weave', 0.35, 0.65, 0.3), None], alt=2)
    m.charts['cuff_1_1'].decor = rings('brass', [0.5])

    def plate(c):
        c.poly([(-0.050, 0.044), (0.014, 0.046), (0.030, 0.052), (-0.050, 0.060)], 'brass', (0, 1))
    m.prism('plate', [(-0.066, 0.036), (0.030, 0.034), (0.058, 0.044), (0.022, 0.060), (-0.058, 0.066)], 0.036, 'violet', decor=plate,
            taper=lambda z, y: 0.42 if z > 0.04 else (0.72 if y > 0.05 else 1.0))
    m.loft('gem', [(0.058, 0.020), (0.078, 0.015), (0.092, 0.0)], 6, 'weave', axis='y', centre=(0, 0, -0.016), wear=0, tone='fall')
    # two arms that hold the ring out in front of the fist: one from the plate, a longer one from the outer side
    m.prism('arm', [(0.030, 0.040), (0.050, 0.038), (0.098, 0.066), (0.104, 0.080), (0.090, 0.080), (0.040, 0.054)], 0.008, 'brass', wear=0)
    # the ring: a tall loop of brass with light round its inside
    n, big = 10, 0.082
    prof = [(0.013, 0.0), (0.0, 0.011), (-0.010, 0.0), (0.0, -0.011)]      # out from the ring's middle, along z
    verts, faces = [], []
    long = 2 * big * math.sin(math.pi / n)
    m.chart('ringout', [(0, 0), (long, 0), (long, 0.017), (0, 0.017)], 'brass', ink='ends', tone='flat', wear=0, decor=lambda c: c.bolt(long / 2, 0.009, 'brass'))
    m.chart('ringin', [(0, 0), (long, 0), (long, 0.015), (0, 0.015)], 'weave', tone='round', wear=0)
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        for out, z in prof:
            r = big + out
            verts.append((math.cos(a) * r, math.sin(a) * r, 0.100 + z))
    for i in range(n):
        j = (i + 1) % n
        for k in range(4):
            k2 = (k + 1) % 4
            key = 'ringout' if k in (0, 3) else 'ringin'
            c = m.charts[key]
            faces.append(([i * 4 + k, j * 4 + k, j * 4 + k2, i * 4 + k2], key, [(c.u0, c.v0), (c.u1, c.v0), (c.u1, c.v1), (c.u0, c.v1)]))
    m.part(verts, faces)
    # three shards that float inside it: none the same size, none quite in line
    for k, (x, y, z, s) in enumerate([(0.0, 0.004, 0.150, 1.0), (0.044, 0.036, 0.120, 0.55), (-0.040, -0.030, 0.128, 0.68)]):
        m.loft('shard', [(z - 0.030 * s, 0.0), (z - 0.004 * s, 0.017 * s), (z + 0.062 * s, 0.0)], 4, 'weave', centre=(x, y, 0), wear=0, tone='fall')
    m.marker('Muzzle', (0, 0.004, 0.22))
    return m


# ==========================================================================================
# the Shade's claw
# ==========================================================================================
def claw():
    m = Model('Claw')
    m.loft('cuff', [(-0.136, 0.053), (-0.118, 0.058), (-0.052, 0.050)], 8, 'plum', mats=['gunmetal', 'plum'], decors=[None, rings('gunmetal', [0.3, 0.7])])

    def guard(c):
        c.poly([(-0.050, 0.046), (0.030, 0.050), (0.056, 0.030), (0.050, 0.022), (-0.050, 0.030)], 'gunmetal', (1, 2, 3))
        c.bolt(-0.034, 0.038)
        c.bolt(0.010, 0.040)
        c.line((-0.05, 0.056), (0.02, 0.060), RAMPS['shade'][1], 1, 1.0)
    m.prism('guard', [(-0.064, 0.022), (0.050, -0.012), (0.076, 0.004), (0.070, 0.036), (0.030, 0.062), (-0.052, 0.064)], 0.050, 'plum', decor=guard,
            taper=lambda z, y: 0.74 if y > 0.05 else 1.0)
    # a spur off the back of the guard: the odd part, on the outer side
    m.prism('spur', [(-0.040, 0.030), (0.010, 0.040), (-0.036, 0.074), (-0.112, 0.092), (-0.070, 0.062)], 0.007, 'blade', x=0.044, wear=0, taper=lambda z, y: 0.3 if y > 0.08 else 1.0)

    # the bar the fist closes on, across the palm
    m.box('bar', (0.0, -0.004, 0.010), (0.092, 0.020, 0.020), 'leather', wear=0)

    # three hooked blades: a diamond section that runs to a point, the middle one longest and one of them broken off short
    def hook(name, x, yaw, long, broken=False):
        path = [(0.050, 0.018, 0.026), (0.130, 0.032, 0.030), (0.220, 0.032, 0.024), (0.300, 0.012, 0.014), (0.350, -0.018, 0.0)]
        if broken:
            path = [(0.050, 0.018, 0.026), (0.130, 0.032, 0.030), (0.196, 0.034, 0.025), (0.214, 0.050, 0.0)]
        verts, faces, rows = [], [], []
        s, c0 = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
        for z, y, r in path:
            z = 0.050 + (z - 0.050) * long
            t = 0.0072 * (0.35 + 0.65 * r / 0.030)
            ring = [(0, y - r), (t, y + r * 0.35), (0, y + r), (-t, y + r * 0.35)] if r > 0 else [(0, y)]
            rows.append(len(verts))
            for px, py in ring:
                verts.append((x + px * c0 + (z - 0.05) * s, py, 0.05 + (z - 0.05) * c0 - px * s))
        # one drawing a blade side, laid out along the blade: edge below, spine above
        poly = [(p[0], p[1] - p[2]) for p in path] + [(p[0], p[1] + p[2]) for p in path[::-1] if p[2] > 0]
        key = 'blade_' + name

        def draw(c):
            c.line((0.05, 0.030), (path[-1][0] - 0.03, path[-1][1] + 0.012), INK)                      # the ridge
            for a, b in zip(path, path[1:]):
                c.line((a[0], a[1] - a[2] + 0.008), (b[0], b[1] - b[2] + 0.004), RAMPS['blade'][0])
            c.poly([(0.052, 0.004), (0.092, 0.010), (0.084, 0.050), (0.052, 0.040)], 'plum', (1, 2))
            c.line((0.104, 0.022), (path[-2][0] - 0.02, path[-2][1] + 0.004), RAMPS['shade'][1], 1, 1.0)
        m.chart(key, poly, 'blade', decor=draw, wear=0.5)
        for i in range(len(path) - 1):
            a, b = path[i], path[i + 1]
            e0, r0, s0 = (a[0], a[1] - a[2]), (a[0], a[1] + a[2] * 0.35), (a[0], a[1] + a[2])
            if b[2] > 0:
                e1, r1, s1 = (b[0], b[1] - b[2]), (b[0], b[1] + b[2] * 0.35), (b[0], b[1] + b[2])
                p, q = rows[i], rows[i + 1]
                faces += [([p, q, q + 1, p + 1], key, [e0, e1, r1, r0]), ([p + 1, q + 1, q + 2, p + 2], key, [r0, r1, s1, s0]),
                          ([p + 2, q + 2, q + 3, p + 3], key, [s0, s1, r1, r0]), ([p + 3, q + 3, q, p], key, [r0, r1, e1, e0])]
            else:
                tip = (b[0], b[1])
                p, q = rows[i], rows[i + 1]
                faces += [([p, q, p + 1], key, [e0, tip, r0]), ([p + 1, q, p + 2], key, [r0, tip, s0]),
                          ([p + 2, q, p + 3], key, [s0, tip, r0]), ([p + 3, q, p], key, [r0, tip, e0])]
        m.part(verts, faces)
    hook('long', 0.0, 0, 1.0)
    hook('long', 0.031, 5, 0.86)
    hook('short', -0.031, -5, 1.0, broken=True)
    m.marker('Muzzle', (0, 0.0, 0.35))
    return m


# ==========================================================================================
# the Tinkerer's rifle
# ==========================================================================================
def rifle():
    m = Model('Rifle')

    def stock(c):
        c.poly([(-0.31, -0.085), (-0.268, -0.082), (-0.268, 0.062), (-0.31, 0.055)], 'gunmetal', (1, 2, 3))
        grain(c)
        c.poly([(-0.235, -0.040), (-0.13, -0.006), (-0.13, 0.018), (-0.235, 0.014)], 'bore', (2, 1))
        c.bolt(-0.108, 0.030, 'wood')
        c.poly([(-0.165, 0.030), (-0.14, 0.030), (-0.13, 0.075), (-0.155, 0.075)], 'leather', (0, 1))      # a bandage of tape
    m.prism('stock', [(-0.310, -0.090), (-0.240, -0.078), (-0.130, -0.022), (-0.060, -0.012), (-0.060, 0.064), (-0.150, 0.070), (-0.300, 0.064)], 0.021, 'wood', decor=stock, skip=(3,))
    m.prism('grip', [(-0.036, 0.010), (0.020, 0.010), (0.004, -0.080), (-0.012, -0.102), (-0.058, -0.094)], 0.017, 'leather', decor=lambda c: [
        c.line((-0.055, v), (0.02, v + 0.01), INK) for v in (-0.075, -0.05, -0.025)], skip=(0,))

    def receiver(c):
        c.poly([(-0.06, 0.066), (0.06, 0.072), (0.10, 0.098), (-0.04, 0.098)], 'orange', (0, 1, 2))
        c.rect(0.020, 0.018, 0.112, 0.052, 'bore', (3, 2))
        for k in range(5):
            z = 0.026 + k * 0.017
            c.rect(z, 0.022, z + 0.010, 0.048, 'ember', (0, 1, 2), ink=False)                # the heat gauge
        for p in ((-0.044, 0.030), (0.134, 0.030), (0.134, 0.078), (-0.044, 0.056)):
            c.bolt(*p)
        c.line((0.150, 0.0), (0.150, 0.10), INK)
        c.hatch(0.156, 0.006, 0.196, 0.040)
    m.prism('receiver', [(-0.066, 0.004), (0.150, -0.004), (0.200, 0.010), (0.200, 0.082), (0.120, 0.104), (-0.040, 0.100), (-0.066, 0.076)], 0.031, 'gunmetal', decor=receiver,
            taper=lambda z, y: 0.7 if y > 0.09 else 1.0)
    # the barrel, with a vented shroud and a boxy brake at the muzzle
    m.loft('barrel', [(0.195, 0.032), (0.390, 0.030), (0.398, 0.019), (0.560, 0.0175), (0.566, 0.031), (0.650, 0.029), (0.650, 0.013)], 6, 'gunmetal', centre=(0, 0.05, 0),
           mats=['orange', 'steel', 'steel', 'gunmetal', 'gunmetal', 'steel'], caps=(None, 'bore'), phase=0,
           decors=[lambda c: [c.rect(0.02 + k * 0.045, -0.007, 0.045 + k * 0.045, 0.007, 'bore', (3, 2)) for k in range(4)], None, rings('gunmetal', [0.3]), None,
                   lambda c: [c.line((u, -0.02), (u, 0.02), INK, 2) for u in (0.022, 0.052)], None])
    # the foregrip, for the hand that steadies it
    m.prism('foregrip', [(0.272, 0.028), (0.332, 0.028), (0.322, -0.052), (0.300, -0.066), (0.274, -0.058)], 0.015, 'leather', decor=lambda c: [
        c.line((0.27, v), (0.335, v + 0.006), INK) for v in (-0.035, -0.012, 0.01)], skip=(0,))
    # the magazine: a bottle of coolant that never keeps up
    m.loft('flask', [(0.012, 0.020), (-0.004, 0.027), (-0.070, 0.027), (-0.086, 0.016)], 6, 'ember', axis='y', centre=(0, 0, 0.112), mats=['brass', 'ember', 'brass'], caps=(None, 'brass'),
           decors=[None, rings('brass', [0.5]), None], tone='round', wear=0)
    # the odd part: a scope off to one side, with a cracked lens
    m.loft('scope', [(0.000, 0.017), (0.014, 0.021), (0.074, 0.016), (0.104, 0.024)], 6, 'brass', centre=(0.020, 0.128, 0), mats=['brass', 'gunmetal', 'brass'], caps=('teal', 'arc'),
           capdecor=(None, lambda c: [c.line((-0.02, 0.01), (0.002, 0.0), INK), c.line((0.002, 0.0), (0.018, 0.016), INK), c.line((0.002, 0.0), (0.006, -0.02), INK)]))
    m.box('mount', (0.012, 0.106, 0.050), (0.014, 0.022, 0.040), 'steel', wear=0, turn=(0, 0, -20))
    m.marker('Muzzle', (0, 0.05, 0.665))
    return m


# ==========================================================================================
# the Tinkerer's bot, one metre across: the builder scales it to a drone or a summoned bot
# ==========================================================================================
def bot():
    m = Model('Bot')

    def side(c):
        ch = c.c
        c.bolt(ch.u0 + 0.05, 0.10)
        c.bolt(ch.u0 + 0.05, -0.12)
        c.line((ch.u0, 0.0), (ch.u1, 0.02), INK)
    # a kettle of a body: a belly, a belt of light, a cap that does not match
    m.loft('body', [(-0.38, 0.16), (-0.27, 0.36), (-0.04, 0.46), (0.05, 0.46), (0.20, 0.40), (0.34, 0.20)], 8, 'gunmetal', axis='y',
           mats=['gunmetal', 'gunmetal', 'ember', 'steel', 'steel'], caps=('bore', 'orange'), decors=[None, side, None, side, None], alt=1)
    # the eye: a big lens in a brass ring
    m.loft('eye', [(0.36, 0.17), (0.54, 0.21), (0.56, 0.17), (0.50, 0.13)], 8, 'brass', centre=(0, 0.02, 0), mats=['gunmetal', 'brass', 'bore'], caps=(None, 'ember'),
           capdecor=(None, lambda c: c.rect(-0.07, 0.01, -0.01, 0.07, 'white', (0, 0), ink=False)))
    # two thruster pods, one larger
    for x, r in ((0.52, 0.13), (-0.50, 0.10)):
        m.loft('pod%d' % (x > 0), [(0.18, r * 0.7), (0.10, r), (-0.16, r), (-0.24, r * 1.25), (-0.17, r * 0.7)], 6, 'orange', axis='y', centre=(x, -0.02, -0.06),
               mats=['steel', 'orange', 'steel', 'bore'], caps=('steel', 'ember'), decors=[None, rings('gunmetal', [0.45]), None, None])
    # an aerial with a rag of tape, bent
    m.prism('aerial', [(-0.16, 0.26), (-0.10, 0.28), (-0.13, 0.50), (-0.24, 0.66), (-0.29, 0.62), (-0.19, 0.48)], 0.02, 'steel', x=0.12, wear=0)
    m.box('bead', (0.12, 0.68, -0.28), (0.09, 0.09, 0.09), 'ember', turn=(45, 0, 0), wear=0)
    m.marker('Muzzle', (0, 0.02, 0.6))
    return m


ALL = [revolver, greatsword, cannon, emitter, focus, claw, rifle, bot]


# ==========================================================================================
# into Blender
# ==========================================================================================
def build(bpy, model, image_path):
    import bmesh
    from mathutils import Vector
    pixels = model.paint(128)
    os.makedirs(os.path.dirname(image_path), exist_ok=True)
    from PIL import Image
    Image.fromarray(pixels, 'RGBA').save(image_path)

    image = bpy.data.images.load(image_path, check_existing=False)
    image.name = 'EwWeapon_' + model.name
    image.alpha_mode = 'CHANNEL_PACKED'                   # alpha is what glows, not what shows
    mat = bpy.data.materials.new('EwWeapon_' + model.name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    tex = nodes.new('ShaderNodeTexImage')
    tex.image, tex.interpolation = image, 'Closest'
    colour = nodes.new('ShaderNodeVertexColor')
    colour.layer_name = 'Shade'
    mix = nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    lift = nodes.new('ShaderNodeMath')                    # glowing texels ignore the painted shadow
    lift.operation = 'SUBTRACT'
    lift.inputs[0].default_value = 1.0
    emit = nodes.new('ShaderNodeEmission')
    out = nodes.new('ShaderNodeOutputMaterial')
    links.new(tex.outputs['Alpha'], lift.inputs[1])
    links.new(lift.outputs[0], mix.inputs['Factor'])
    links.new(tex.outputs['Color'], mix.inputs['A'])
    links.new(colour.outputs['Color'], mix.inputs['B'])
    links.new(mix.outputs['Result'], emit.inputs['Color'])
    links.new(emit.outputs[0], out.inputs['Surface'])

    collection = bpy.data.collections.new(model.name)
    bpy.context.scene.collection.children.link(collection)
    made = []
    for name in model.order:
        o = model.objects[name]
        if not o['faces']:
            continue
        pivot = o['pivot']
        bm = bmesh.new()
        verts = [bm.verts.new(to_blender([v[i] - pivot[i] for i in range(3)])) for v in o['verts']]
        uv_layer = bm.loops.layers.uv.new('UVMap')
        faces = []
        for f in o['faces']:
            try:
                face = bm.faces.new([verts[i] for i in f['idx']])
            except ValueError:
                raise SystemExit('%s/%s: the same face twice in %s' % (model.name, name, f['key']))
            for loop, p in zip(face.loops, f['uv']):
                loop[uv_layer].uv = model.uv(f['key'], p)
            faces.append(face)
        bm.normal_update()
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=bm.faces, ngon_method='EAR_CLIP')
        bm.normal_update()
        shade = bm.loops.layers.float_color.new('Shade')
        for face in bm.faces:
            n = face.normal
            c = painted_light((-n.x, n.z, -n.y))
            for loop in face.loops:
                loop[shade] = (c[0], c[1], c[2], 1.0)
            face.smooth = False
        mesh = bpy.data.meshes.new('%s_%s' % (model.name, name))
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(mat)
        ob = bpy.data.objects.new('%s_%s' % (model.name, name), mesh)
        ob.location = to_blender(pivot)
        collection.objects.link(ob)
        made.append(ob)
    marks = dict(model.markers)
    marks.update(AxisO=(0, 0, 0), AxisX=(1, 0, 0), AxisY=(0, 1, 0), AxisZ=(0, 0, 1))
    for name, p in marks.items():
        e = bpy.data.objects.new('%s_Mark_%s' % (model.name, name), None)
        e.location = to_blender(p)
        e.empty_display_size = 0.02
        collection.objects.link(e)
        made.append(e)
    return collection, made


def export(bpy, model, made):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in made:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'EwWeapon_%s.fbx' % model.name), use_selection=True, object_types={'MESH', 'EMPTY'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', colors_type='LINEAR',
                             use_mesh_modifiers=False, bake_anim=False, add_leaf_bones=False, path_mode='STRIP')


def main():
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(SOURCE, exist_ok=True)
    built = []
    for make in ALL:
        model = make()
        collection, made = build(bpy, model, os.path.join(OUT, 'EwWeapon_%s.png' % model.name))
        export(bpy, model, made)
        built.append((model, collection))
        parts = ', '.join('%s %d' % (n, model.triangles(n)) for n in model.order if model.objects[n]['faces'])
        print('%-11s %4d triangles (%s), %.0f texels a metre, %.0f%% of the texture used' % (model.name, model.triangles(), parts, model.density, model.fill * 100))
    if '--sheet' in sys.argv:
        import sheet
        sheet.render(bpy, built, sys.argv[sys.argv.index('--sheet') + 1])
    # the working file: each weapon in its own collection, side by side, with its texture packed in
    x = 0.0
    for model, collection in built:
        for ob in collection.objects:
            ob.location.x += x
        x += 1.3 if model.name == 'Bot' else 0.6
    for image in bpy.data.images:
        if image.filepath:
            image.pack()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE, 'EwWeapons.blend'), compress=True)


if __name__ == '__main__':
    main()
