"""Cutscene 01, The Last Garden: blockout sets and the shot list.

Every spoken line is the owner's screenplay, first draft, word for word. The
sets are simple shapes that stand in for art that does not exist yet. Change a
number here, run render.py to look at it, then run bake.py to carry it to Unity.

The animated prologue that opens the timeline lives in prologue.py. The cuts,
which say which parts of the timeline a version of the cinematic plays, are
listed in build() at the end of this file.
"""
import math
import random

from cinelib import Scene, still, push, pan, dolly, track, lerp3
import prologue as prologue01
import prologue_fx
import battle
from prologue import NARRATOR, set_pages, prologue

L_GROUND, L_OVER, L_DECAL, L_TERRAIN, L_TDECAL, L_OBJ = 1, 1.5, 2, 2.5, 2.7, 3

SPACE = (4, 5, 10)
SKY_HIGH = (96, 150, 224)
SKY_DAY = (140, 192, 236)
SKY_CAMP = (150, 200, 238)
SKY_BASTION = (206, 184, 166)
SKY_BATTLE = (182, 184, 190)
FLASH = (206, 210, 214)
WHITE = (255, 255, 255)
BLACK = (0, 0, 0)

OUTLAW, ASH, MACHINE, ARCHIVE = (160, 172, 255), (255, 128, 128), (255, 176, 84), (190, 202, 208)


def speaker_colour(name):
    if name.startswith('ARCHIVAL'):
        return ARCHIVE
    if name.startswith('NARRATOR'):
        return NARRATOR
    if name.startswith('WARDEN') or name.startswith('UNKNOWN SYSTEM'):
        return MACHINE
    if 'ROOK' in name or name.startswith('OUTLAW'):
        return OUTLAW
    return ASH


def materials(S):
    m = S.mat
    m('black', (8, 8, 10), True)
    m('white', (255, 255, 255), True)
    m('light', (255, 232, 178), True)
    m('star', (220, 225, 255), True)
    m('ocean', (38, 92, 150))
    m('land', (74, 142, 82))
    m('landdry', (128, 150, 92))
    m('cloud', (236, 240, 246))
    m('grass', (92, 152, 84))
    m('grass2', (68, 128, 74))
    m('forest', (40, 96, 62))
    m('wood', (130, 96, 62))
    m('water', (66, 150, 172))
    m('delta', (52, 160, 130))
    m('stone', (152, 150, 138))
    m('stone2', (120, 118, 110))
    m('glass', (168, 222, 232))
    m('ice', (222, 236, 242))
    m('petal', (232, 120, 172))
    m('hedge', (52, 112, 62))
    m('warden', (196, 190, 168))
    m('warden2', (120, 116, 104))
    m('eye', (255, 150, 40), True)
    m('hullo', (124, 104, 86))
    m('patch', (166, 134, 92))
    m('canvas', (200, 186, 150))
    m('indigo', (62, 64, 168))
    m('indigo2', (98, 110, 236), True)
    m('hulla', (58, 60, 66))
    m('plate', (98, 100, 106))
    m('crimson', (170, 34, 44))
    m('crimson2', (226, 44, 54), True)
    m('ashcloth', (150, 148, 142))
    m('slate', (98, 112, 128))
    m('slate2', (70, 84, 100))
    m('rust', (124, 74, 58))
    m('rust2', (96, 58, 48))
    m('dirt', (112, 102, 88))
    m('pit', (44, 40, 40))
    m('relic', (126, 132, 128))
    m('reliclight', (140, 255, 222), True)
    m('tele', (255, 140, 30), True)
    m('boom', (255, 206, 96), True)
    m('heal', (120, 255, 160), True)
    m('weave', (196, 146, 255), True)
    m('beam', (255, 80, 80), True)
    m('shade', (34, 28, 44))
    m('skin', (214, 176, 146))
    m('neutral', (160, 160, 158))
    m('holo', (120, 204, 255), True)
    m('shadow', (20, 20, 24), True)
    m('smoke', (62, 62, 66), True)
    m('steel', (176, 180, 188))
    prologue01.materials(S)          # flat colours for the hand-drawn prologue


# ---- building blocks ----------------------------------------------------------
def figure(S, name, pos, mat, yaw=0.0, hero=False, h=1.8):
    """A person. Heroes get a rounded body so they stand out from the crowd."""
    with S.group(name, pos, (0, yaw, 0)) as g:
        if hero:
            S.cap('body', (0, h * 0.46, 0), 0.56, h * 0.92, mat)
            S.sph('head', (0, h * 0.99, 0), 0.36, 'skin')
        else:
            S.box('body', (0, h * 0.43, 0), (0.5, h * 0.86, 0.32), mat)
            S.box('head', (0, h * 0.94, 0), (0.3, 0.3, 0.3), 'skin')
    return g


def warden(S, name, pos, yaw=0.0, scale=1.0, body='warden', dark='warden2', eye='eye', blade=False):
    d = {}
    with S.group(name, pos, (0, yaw, 0), scale) as g:
        d['g'] = g
        S.box('legs', (0, 0.65, 0), (0.9, 1.3, 0.7), dark)
        S.box('body', (0, 2.0, 0), (1.5, 1.5, 1.0), body)
        with S.group('head', (0, 3.05, 0)) as hd:
            d['head'] = hd
            S.box('skull', (0, 0, 0.05), (0.8, 0.6, 0.8), body)
            d['eye'] = S.box('eye', (0, 0.02, 0.46), (0.5, 0.14, 0.06), eye)
        with S.group('armL', (-0.95, 2.6, 0)) as al:
            d['armL'] = al
            S.box('arm', (0, -0.8, 0), (0.28, 1.6, 0.28), dark)
        with S.group('armR', (0.95, 2.6, 0)) as ar:
            d['armR'] = ar
            S.box('arm', (0, -0.8, 0), (0.28, 1.6, 0.28), dark)
            if blade:
                S.box('blade', (0, -2.3, 0.1), (0.12, 1.9, 0.7), 'steel')
    return d


def banner(S, name, pos, mat, h=7.0, yaw=0.0):
    with S.group(name, pos, (0, yaw, 0)) as g:
        S.cyl('pole', (0, h * 0.5, 0), 0.22, h, 'plate' if mat.startswith('crimson') else 'wood')
        S.box('flag', (0, h - 1.6, 1.25), (0.08, 2.6, 2.3), mat)
    return g


def beam(S, name, a, b, thick, mat, layer=L_OBJ):
    """A thin box from point a to point b."""
    dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
    ln = math.sqrt(dx * dx + dy * dy + dz * dz)
    yaw = math.degrees(math.atan2(-dz, dx))
    roll = math.degrees(math.asin(dy / ln))
    mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2)
    return S.box(name, mid, (ln, thick, thick), mat, rot=(0, yaw, roll), layer=layer)


def ring(S, name, radius, count, seg, mat, skip=()):
    """Box segments on a flat circle around the current group's origin."""
    for i in range(count):
        if i in skip:
            continue
        a = 2 * math.pi * i / count
        S.box(name, (radius * math.cos(a), 0, radius * math.sin(a)), seg, mat, rot=(0, -math.degrees(a) + 90, 0))


def outlaw_ship(S, name, pos, rng, yaw=180.0):
    ln, wd, hh = rng.uniform(14, 26), rng.uniform(6, 9), rng.uniform(5, 7)
    with S.group(name, pos, (0, yaw + rng.uniform(-8, 8), rng.uniform(-4, 4))) as g:
        S.box('hull', (0, 0, 0), (wd, hh, ln), 'hullo')
        S.box('patch', (wd * 0.5, rng.uniform(-1, 1), rng.uniform(-4, 4)), (0.4, hh * 0.6, ln * 0.4), 'patch')
        S.box('canvas', (0, hh * 0.5 + 0.6, -ln * 0.1), (wd * 0.8, 1.2, ln * 0.5), 'canvas')
        S.box('pod', (-wd * 0.5 - 1.2, -1, ln * 0.2), (2.4, 2.4, 5), 'patch')
        S.cyl('mast', (0, hh * 0.5 + 3.5, -ln * 0.4), 0.3, 6, 'wood')
        S.box('pennant', (0, hh * 0.5 + 5.6, -ln * 0.4 - 2.4), (0.15, 1.6, 4.6), 'indigo2')
    return g


def ash_ship(S, name, pos, yaw=180.0):
    with S.group(name, pos, (0, yaw, 0)) as g:
        S.box('hull', (0, 0, 0), (9, 6, 26), 'hulla')
        S.box('prow', (0, -0.5, 14.5), (6, 4, 6), 'plate', rot=(0, 45, 0))
        S.box('plateL', (-4.8, 0, 0), (0.6, 4.4, 20), 'plate')
        S.box('plateR', (4.8, 0, 0), (0.6, 4.4, 20), 'plate')
        S.box('emblemL', (-5.15, 0.6, 4), (0.1, 2.0, 2.0), 'crimson2')
        S.box('emblemR', (5.15, 0.6, 4), (0.1, 2.0, 2.0), 'crimson2')
        S.box('fin', (0, 4.2, -9), (0.6, 2.6, 6), 'hulla')
    return g


# ---- the sets -----------------------------------------------------------------
def set_void(S, R):
    with S.in_set('void'):
        R['lights'] = []
        for i in range(6):
            n = S.sph('light', (-5 + 2 * i, 0, 0), 0.5, 'light')
            S.hide(n)
            R['lights'].append(n)


def on_sphere(rng, radius):
    """A random point on a sphere, with the rotation that lays a flat shape on it."""
    while True:
        x, y, z = rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)
        ln = math.sqrt(x * x + y * y + z * z)
        if 0.2 < ln <= 1.0:
            break
    x, y, z = x / ln, y / ln, z / ln
    rot = (math.degrees(math.acos(max(-1.0, min(1.0, y)))), math.degrees(math.atan2(x, z)), 0)
    return (x * radius, y * radius, z * radius), rot


def set_orbit(S, R):
    rng = random.Random(6)
    with S.in_set('orbit'):
        S.sph('planet', (0, 0, 0), 100, 'ocean', detail=1)
        for i in range(34):
            p, rot = on_sphere(rng, 49.5)
            w = rng.uniform(12, 26)
            S.sph('land', p, (w, 2.2, w * rng.uniform(0.6, 1.3)), 'land' if i % 4 else 'landdry', rot=rot)
        for i in range(16):
            p, rot = on_sphere(rng, 51.6)
            w = rng.uniform(10, 22)
            S.sph('cloud', p, (w, 0.9, w * rng.uniform(0.4, 0.9)), 'cloud', rot=rot)
        for i in range(70):
            p, _ = on_sphere(rng, 900)
            if p[2] > -100:
                S.box('star', p, 2.6, 'star', layer=L_GROUND)


def set_valley(S, R):
    rng = random.Random(11)
    with S.in_set('valley'):
        S.box('ground', (0, -0.5, 300), (2400, 1, 2400), 'grass', layer=L_GROUND)
        for i in range(18):
            x = rng.choice((-1, 1)) * rng.uniform(140, 620)
            z = rng.uniform(-300, 900)
            w = rng.uniform(90, 220)
            S.sph('hill', (x, 0, z), (w, rng.uniform(26, 70), w * rng.uniform(0.7, 1.2)), 'grass2')
        for i in range(12):
            S.sph('cloud', (rng.uniform(-260, 260), rng.uniform(200, 380), rng.uniform(-420, -120)),
                  (rng.uniform(70, 150), rng.uniform(14, 26), rng.uniform(50, 110)), 'cloud')
        for cx, cz in ((-70, -130), (80, -60), (-110, 20), (60, 80), (150, -170), (-170, 150)):
            for i in range(11):
                hgt = rng.uniform(8, 15)
                S.box('tree', (cx + rng.uniform(-26, 26), hgt * 0.5, cz + rng.uniform(-26, 26)),
                      (rng.uniform(5, 8), hgt, rng.uniform(5, 8)), 'forest', rot=(0, rng.uniform(0, 90), 0))
        for x, z, d in ((-40, -90, 70), (46, -150, 54), (70, 10, 90)):
            S.cyl('lake', (x, 0.1, z), d, 0.2, 'water', layer=L_DECAL)
        for x, z in ((-16, -170), (20, -150), (-24, -120), (14, -100), (-12, -76), (26, -60), (-30, -44), (18, -30)):
            hgt = rng.uniform(10, 16)
            S.cyl('stem', (x, hgt * 0.5, z), 1.1, hgt, 'hedge')
            S.sph('bloom', (x, hgt, z), (9, 3.2, 9), 'petal')
            S.sph('heart', (x, hgt + 1.0, z), 2.6, 'light')
        # the broken ring tower above orderly gardens
        with S.group('ringtower', (-90, 0, 150)):
            S.cyl('tower', (0, 23, 0), 14, 46, 'stone')
            S.cyl('cap', (0, 47, 0), 18, 2, 'stone2')
            with S.group('ring', (0, 60, 0), (90, 30, 0)):
                ring(S, 'seg', 26, 20, (8.6, 4, 4), 'stone', skip=(3, 4, 5, 12))
            for gx in range(-2, 3):
                for gz in range(4):
                    S.box('bed', (gx * 11, 0.8, -16 - gz * 11), (7, 1.6, 7), 'hedge')
        # the aqueduct, half sunk in an emerald delta
        S.cyl('delta', (130, 0.12, 190), 230, 0.2, 'delta', layer=L_DECAL)
        with S.group('aqueduct', (130, -3, 190), (0, 0, -6)):
            for i in range(9):
                S.box('pillar', (-70 + i * 17.5, 12, 0), (5, 30, 6), 'stone')
            S.box('channel', (0, 28.5, 0), (156, 4, 8), 'stone2')
        # glass spires on a frozen plateau
        S.box('plateau', (10, 10, 380), (190, 20, 120), 'ice', layer=L_TERRAIN)
        for i in range(10):
            hgt = rng.uniform(40, 92)
            S.box('spire', (10 + rng.uniform(-70, 70), 20 + hgt * 0.5, 380 + rng.uniform(-40, 40)),
                  (5.5, hgt, 5.5), 'glass', rot=(0, 45, 0))
        # the meadow: a Warden trims a hedge, and a flower opens
        R['gardener'] = warden(S, 'gardener', (0, 0, 0), 180)
        S.box('hedgecut', (-0.2, 1.1, -2.3), (2.4, 2.2, 1.5), 'hedge')
        S.sph('hedgewild', (2.4, 1.2, -2.4), (2.6, 2.6, 2.0), 'hedge')
        S.cyl('flowerstem', (-2.6, 0.5, -3.6), 0.1, 1.0, 'hedge')
        R['flower'] = S.sph('flower', (-2.6, 1.1, -3.6), 0.9, 'petal')
        S.hide(R['flower'])


def set_sky(S, R):
    rng = random.Random(23)
    with S.in_set('sky'):
        S.box('ground', (0, -700, 300), (6000, 2, 6000), 'grass2', layer=L_GROUND)
        for i in range(36):
            S.sph('cloud', (rng.uniform(-460, 460), rng.uniform(-60, 40), rng.uniform(-60, 620)),
                  (rng.uniform(70, 170), rng.uniform(12, 28), rng.uniform(60, 130)), 'cloud')
        with S.group('fleetO', (-95, 150, 300)) as g:
            R['fleetO'] = g
            for x, y, z in ((0, 0, 0), (-34, 12, 30), (28, -8, 44), (-18, -14, 70), (40, 10, 96), (-48, 4, 110), (6, 18, 140)):
                outlaw_ship(S, 'oship', (x, y, z), rng)
        with S.group('fleetA', (95, 150, 300)) as g:
            R['fleetA'] = g
            for x, y, z in ((0, 0, 0), (-22, 4, 34), (22, 4, 34), (-44, 8, 68), (44, 8, 68), (-66, 12, 102), (66, 12, 102)):
                ash_ship(S, 'aship', (x, y, z))
        with S.group('transport', (-30, 40, 0), (0, 0, 0)) as g:
            R['transport'] = g
            S.box('hull', (0, 0, 0), (5, 3.6, 10), 'hullo')
            S.box('patch', (2.6, 0.2, 1), (0.3, 2.2, 4), 'patch')
            S.box('canvas', (0, 2.1, -1), (4, 0.8, 5), 'canvas')
            S.box('engineL', (-3.2, -0.6, -2), (1.6, 1.6, 3.4), 'patch')
            S.box('engineR', (3.2, -0.6, -2), (1.6, 1.6, 3.4), 'patch')
            S.cyl('mast', (0, 3.6, -3.6), 0.2, 3.6, 'wood')
            S.box('pennant', (0, 4.8, -5.2), (0.1, 1.0, 3.0), 'indigo2')


def set_camp(S, R):
    rng = random.Random(31)
    with S.in_set('camp'):
        S.box('ground', (0, -0.5, 0), (1600, 1, 1600), 'grass', layer=L_GROUND)
        for i in range(12):
            S.sph('hill', (rng.uniform(-420, 420), 0, rng.uniform(-520, -180)),
                  (rng.uniform(100, 200), rng.uniform(30, 64), rng.uniform(90, 170)), 'grass2')
        for i in range(14):
            hgt = rng.uniform(8, 14)
            S.box('tree', (rng.uniform(-150, -24) if i % 4 else rng.uniform(96, 150), hgt * 0.5, rng.uniform(-150, -60)),
                  (rng.uniform(5, 8), hgt, rng.uniform(5, 8)), 'forest', rot=(0, rng.uniform(0, 90), 0))
        with S.group('farring', (-150, 0, -330)):
            S.cyl('tower', (0, 23, 0), 14, 46, 'stone')
            with S.group('ring', (0, 60, 0), (90, 20, 0)):
                ring(S, 'seg', 26, 14, (11, 4, 4), 'stone', skip=(2, 3, 9))
        S.sph('wardenhill', (44, 0, -76), (56, 13, 44), 'grass2')
        R['campwarden'] = warden(S, 'campwarden', (44, 6.2, -76), 200)
        R['ships'] = []
        for x, z in ((-14, 14), (9, 24), (-3, 40)):
            with S.group('lander', (x, 0, z)) as g:
                R['ships'].append(g)
                S.box('hull', (0, 3.6, 0), (7, 4.6, 13), 'hullo')
                S.box('patch', (3.6, 3.4, 1), (0.3, 2.6, 5), 'patch')
                S.box('canvas', (0, 6.2, -1), (5.6, 0.8, 7), 'canvas')
                S.box('ramp', (0, 0.75, -9.2), (3.2, 0.3, 6.2), 'patch', rot=(-14, 0, 0))
                for lx, lz in ((-3, -5), (3, -5), (-3, 5), (3, 5)):
                    S.box('leg', (lx, 0.7, lz), (0.6, 1.4, 0.6), 'plate')
                S.cyl('mast', (0, 8.4, 4), 0.25, 4.4, 'wood')
                S.box('pennant', (0, 9.8, 2.2), (0.1, 1.2, 3.4), 'indigo2')
        mats = ('indigo', 'hullo', 'patch', 'neutral', 'indigo', 'canvas')
        R['crowd'] = []
        for i in range(26):
            x, z = rng.uniform(-13, 13), rng.uniform(-1, 16)
            R['crowd'].append(figure(S, 'settler', (x, 0, z), mats[i % len(mats)], 180 + rng.uniform(-25, 25)))
        R['droppers'] = [figure(S, 'dropper', (-14 + dx, 0.55, 3.6), mats[i], 180) for i, dx in enumerate((-0.9, 0.0, 0.9))]
        for i in range(6):
            S.box('crate', (rng.uniform(-16, 16), 0.5, rng.uniform(2, 14)), (1, 1, 1), 'patch', rot=(0, rng.uniform(0, 90), 0))
        R['rook'] = figure(S, 'rook', (0, 0, -6), 'indigo', 180, hero=True)
        with S.under(R['rook']):
            S.box('pauldron', (0.36, 1.5, 0), (0.34, 0.2, 0.5), 'steel')
            S.box('coat', (0, 0.7, -0.26), (0.62, 1.0, 0.1), 'indigo')
        R['scout'] = figure(S, 'scout', (7, 0, -1), 'patch', 250)


def set_bastion(S, R):
    rng = random.Random(41)
    with S.in_set('bastion'):
        S.box('ground', (0, -0.5, 0), (1600, 1, 1600), 'rust2', layer=L_GROUND)
        for i in range(10):
            hgt = rng.uniform(18, 44)
            side = rng.choice((-1, 1))
            S.box('mesa', (side * rng.uniform(70, 300), hgt * 0.5, rng.uniform(-300, 240)),
                  (rng.uniform(40, 90), hgt, rng.uniform(40, 90)), 'rust', rot=(0, rng.uniform(0, 40), 0))
        with S.group('outlawcamp', (170, 0, -170)):
            S.box('rise', (0, 3, 0), (60, 6, 40), 'slate')
            for i in range(5):
                S.box('hut', (-20 + i * 10, 8, rng.uniform(-6, 6)), (6, 4, 7), 'hullo')
            for i in range(3):
                S.box('pennant', (-16 + i * 16, 13, 0), (5, 2.4, 0.3), 'indigo2')
        with S.group('ironbanner', (0, 11, 0)) as g:
            R['ironbanner'] = g
            S.cyl('pole', (0, 4.5, 0), 0.26, 9, 'plate')
            S.box('spike', (0, -0.3, 0), (0.5, 0.9, 0.5), 'plate', rot=(0, 45, 0))
            S.box('flag', (1.4, 6.6, 0), (2.6, 3.6, 0.08), 'crimson')
            S.box('crest', (0, 9.2, 0), (1.2, 0.3, 0.3), 'plate')
        R['dust'] = S.sph('dust', (0, 0.3, 0), (5, 1.2, 5), 'smoke')
        S.hide(R['dust'])
        R['troops'] = []
        for row in range(5):
            for col in range(7):
                if row == 0 and col == 4:
                    continue
                R['troops'].append(figure(S, 'trooper', (-6 + col * 2.0, 0, -6 - row * 2.0), 'crimson' if (row + col) % 5 == 0 else 'hulla', 0))
        for x, z in ((-9, -5), (9, -5), (-9, -15), (9, -15)):
            banner(S, 'standard', (x, 0, z), 'crimson', 8.5, 90)
        with S.group('heavy', (0, 0, 27), (0, 180, 0)):
            S.box('hull', (0, 6, 0), (12, 8, 18), 'hulla')
            S.box('plateL', (-6.2, 6, 0), (0.6, 6, 15), 'plate')
            S.box('plateR', (6.2, 6, 0), (0.6, 6, 15), 'plate')
            S.box('emblem', (0, 8.6, 9.05), (2.4, 2.4, 0.1), 'crimson2')
            S.box('bay', (0, 3.6, 9.02), (4.6, 3.6, 0.1), 'black')
            for lx, lz in ((-5, -7), (5, -7), (-5, 7), (5, 7)):
                S.box('leg', (lx, 1, lz), (1, 2, 1), 'plate')
            with S.group('ramp', (0, 1.9, 9), (-82, 0, 0)) as g:
                R['ramp'] = g
                S.box('deck', (0, 0, 4), (4.6, 0.3, 8), 'plate')
        R['voss'] = figure(S, 'voss', (0, 1.9, 20), 'hulla', 180, hero=True, h=1.9)
        with S.under(R['voss']):
            S.box('cloak', (0, 0.9, -0.3), (0.86, 1.5, 0.12), 'ashcloth')
            S.box('lining', (0, 0.9, -0.23), (0.7, 1.4, 0.04), 'crimson')
            S.box('pauldron', (0, 1.56, 0), (0.9, 0.16, 0.5), 'plate')
        R['officer'] = figure(S, 'officer', (2.3, 0, 6.8), 'plate', -62)
        R['asoldier'] = figure(S, 'asoldier', (2, 0, -6), 'crimson', 0)
        R['holo'] = S.sph('holo', (-1.3, 1.45, 7.9), 0.9, 'holo')
        R['holobase'] = S.cyl('holobase', (-1.3, 0.9, 7.9), 0.7, 0.04, 'holo')
        S.hide(R['holo'])
        S.hide(R['holobase'])


# ---- the shot list --------------------------------------------------------------
def P(S, n, t):
    return S.nodes[n].local_at(t)[0]


def off(p, d):
    return (p[0] + d[0], p[1] + d[1], p[2] + d[2])


def timeline(S, R):
    L = R['lights']

    prologue(S, R)

    # ================= A: six lights =================
    t = S.begin('A1', 'void', 'Black. Six small lights come on, one by one.', SPACE)
    S.fade(t, BLACK, 0.0)
    S.note('SOUND: a faint mechanical ticking', 6.0, at=t + 1.2)
    S.wait(2.4)
    for i, n in enumerate(L):
        S.appear(n, S.now + i * 1.0, 0.35)
    S.wait(7.6)
    S.end(push((0, 0.8, -15.5), (0, 0, 0), 0.16), fov=38, ease='lin')

    t = S.begin('A2', 'void', 'A recording counts the lost Edens. A light goes out with each.', SPACE)
    S.note('SOUND: a distorted transmission crackles', 4.0, at=t + 0.2)
    S.wait(0.8)
    for i, word in enumerate(('one', 'two', 'three')):
        S.say('ARCHIVAL RECORDING', 'Eden designation %s. Signal lost.' % word, rate=2.2, gap=0.25)
        S.vanish(L[i], S.now, 0.5)
        S.wait(1.0)
    S.end(track((-8.0, 0.6, -9.0), (-3.4, 0, 0), (-4.4, 0.5, -8.6), (-0.4, 0, 0)), fov=38, ease='lin')

    t = S.begin('A3', 'void', 'Four and five go together. A long pause. One light is left.', SPACE)
    S.say('ARCHIVAL RECORDING', 'Eden designations four and five. Signal lost.', rate=2.2, gap=0.25)
    S.vanish(L[3], S.now, 0.5)
    S.vanish(L[4], S.now + 0.25, 0.5)
    S.wait(4.2)
    S.end(track((0.6, 0.4, -9.5), (3, 0, 0), (4.0, 0.3, -7.0), (5, 0, 0)), fov=38)

    t = S.begin('A4', 'void', 'The sixth answers.', SPACE)
    S.say('ARCHIVAL RECORDING', 'Eden designation six...', rate=2.2, gap=0.2)
    S.note('SOUND: static', 2.0)
    S.wait(2.0)
    S.say('ARCHIVAL RECORDING', '...Signal reacquired.', gap=0.1, dur=1.6)
    S.move(L[5], S.now - 1.7, S.now, scl=1.7, ease='in')
    S.fade(S.now - 0.3, WHITE, 0.0)
    S.fade(S.now, WHITE, 1.0)
    S.end(push((5, 0.2, -7.0), (5, 0, 0), 0.4), fov=38, ease='in')

    # ================= B: Feronia =================
    t = S.begin('B1', 'orbit', 'Smash cut. Feronia fills the screen.', SPACE)
    S.fade(t + 0.8, WHITE, 0.0)
    S.vanish(L[5], t, 0.1)
    S.note('MUSIC: an orchestral score begins softly', 4.5, at=t + 1.0)
    S.wait(6.5)
    S.end(track((22, 36, -205), (0, 0, 0), (6, 14, -98), (0, 0, 0)), fov=40)

    t = S.begin('B2', 'valley', 'The camera descends through the atmosphere over green valleys.', SKY_DAY)
    S.wait(7.0)
    S.end(track((0, 430, -520), (0, 0, 80), (0, 170, -300), (0, 0, 120)), fov=50)

    t = S.begin('B3', 'valley', 'Colossal flowers, shimmering lakes, old forests.', SKY_DAY, core=False)
    S.wait(6.0)
    S.end(track((-34, 30, -232), (0, 10, -110), (4, 20, -86), (6, 8, 20)), fov=50)

    t = S.begin('B4', 'valley', 'A broken ring-shaped tower stands above orderly gardens.', SKY_DAY)
    S.wait(5.0)
    S.end(track((-10, 30, 36), (-90, 46, 150), (-36, 40, 78), (-90, 54, 150)), fov=46)

    t = S.begin('B5', 'valley', 'An immense aqueduct lies half sunk in an emerald delta.', SKY_DAY, core=False)
    S.wait(5.0)
    S.end(track((20, 26, 108), (120, 14, 190), (64, 18, 118), (150, 12, 190)), fov=46)

    t = S.begin('B6', 'valley', 'Glass-like spires pierce a distant frozen plateau.', SKY_DAY, core=False)
    S.wait(5.0)
    S.end(track((-10, 30, 168), (10, 60, 380), (4, 44, 236), (10, 74, 380)), fov=46)

    g = R['gardener']
    t = S.begin('B7', 'valley', 'A Warden trims a hedge into a perfect shape. Nearby, a flower opens.', SKY_DAY)
    S.move(g['armR'], t + 0.2, t + 0.8, rot=(-62, 0, 0))
    for k in range(7):
        S.key(g['armR'], t + 1.2 + k * 0.55, rot=(-62, 0, 16 if k % 2 == 0 else -16))
    S.appear(R['flower'], t + 3.0, 1.8, 'io')
    S.wait(6.4)
    S.end(push((-6.2, 1.9, -4.8), (0.0, 1.7, -1.2), 0.15), fov=40)

    t = S.begin('B8', 'valley', 'The machine pauses. Its head turns to the horizon, then to the sky.', SKY_DAY)
    S.key(g['armR'], t + 0.5, rot=(-62, 0, 0))
    S.move(g['head'], t + 1.0, t + 2.3, rot=(0, 62, 0))
    S.note('SOUND: a faint rumble overhead', 3.0, at=t + 2.8)
    S.move(g['head'], t + 4.0, t + 5.2, rot=(-44, 28, 0))
    S.wait(6.4)
    S.end(track((-2.6, 2.7, -4.2), (0, 3.0, 0), (-2.2, 2.1, -3.6), (0, 4.5, 0.6)), fov=40)

    # ================= C: two fleets =================
    tC = S.now
    S.move(R['fleetO'], tC, tC + 26, pos=(-45, -80, 170), ease='lin')
    S.move(R['fleetA'], tC, tC + 26, pos=(45, -80, 170), ease='lin')
    t = S.begin('C1', 'sky', 'Two fleets descend through the clouds.', SKY_HIGH)
    S.wait(7.0)
    S.end(track((0, 70, 90), (0, 140, 320), (0, 60, 110), (0, 100, 300)), fov=55)

    t = S.begin('C2', 'sky', 'Mismatched vessels patched with scrap and canvas. Indigo pennants.', SKY_HIGH, core=False)
    a, b = P(S, R['fleetO'], t), P(S, R['fleetO'], t + 4.0)
    S.wait(4.0)
    S.end(track(off(a, (64, 12, -100)), off(a, (-6, 4, 60)), off(b, (50, 16, -80)), off(b, (-6, 4, 60))), fov=36)

    t = S.begin('C3', 'sky', 'Heavily armored ships in formation. Crimson emblems on ash-grey plate.', SKY_HIGH, core=False)
    a, b = P(S, R['fleetA'], t), P(S, R['fleetA'], t + 4.0)
    S.wait(4.0)
    S.end(track(off(a, (-64, -10, -100)), off(a, (6, 6, 60)), off(b, (-50, -6, -80)), off(b, (6, 6, 60))), fov=36)

    t = S.begin('C4', 'sky', 'The two expeditions approach the surface from opposite directions.', SKY_HIGH)
    S.wait(0.9)
    S.say('ROOK (V.O.)', 'Funny thing about a place everyone thinks is dead...')
    S.wait(0.4)
    S.end(track((0, 250, -40), (0, 10, 240), (0, 214, -10), (0, -30, 232)), fov=40)

    t = S.begin('C5', 'sky', 'A small Outlaw transport rattles through the clouds.', SKY_HIGH)
    S.wait(0.7)
    S.say('ROOK (V.O.)', 'Nobody bothers looking for the things still growing.')
    S.wait(0.8)
    S.move(R['transport'], t, S.now, pos=(-18, 20, 62), ease='lin')
    a, b = P(S, R['transport'], t), P(S, R['transport'], S.now)
    S.end(track(off(a, (8, 2.4, -13)), off(a, (0, 0.5, 0)), off(b, (7, 2.0, -11)), off(b, (0, 0.5, 0))), fov=45, ease='lin', shake=0.2)

    # ================= D: the Outlaw landing camp =================
    t = S.begin('D1', 'camp', 'Outlaw landing camp. Boots hit the ground.', SKY_CAMP, core=False)
    for i, n in enumerate(R['droppers']):
        x = -14 + (-0.9, 0.0, 0.9)[i]
        S.move(n, t + 0.25 + i * 0.4, t + 0.8 + i * 0.4, pos=(x, 0, 0.6 - i * 0.5), ease='in')
    S.wait(2.8)
    S.end(still((-10.6, 0.35, -2.4), (-14.4, 0.7, 0.9)), fov=40)

    t = S.begin('D2', 'camp', 'Settlers, scavengers, explorers and volunteers scramble out.', SKY_CAMP, core=False)
    for i, n in enumerate(R['crowd'][:10]):
        p = S.nodes[n].pos
        S.move(n, t + 0.2 + i * 0.15, t + 3.6 + i * 0.1, pos=(p[0] * 1.1, 0, p[2] - 3.5))
    S.wait(5.0)
    S.end(track((-22, 9, -22), (-2, 2, 12), (-15, 6, -16), (-2, 2, 11)), fov=44)

    t = S.begin('D3', 'camp', 'Commander Tamsin Rook surveys the wilderness. Her face softens.', SKY_CAMP)
    S.wait(3.4)
    S.say('ROOK', 'There you are.')
    S.wait(0.9)
    S.end(push((1.5, 1.74, -10.6), (0, 1.62, -6), 0.32), fov=36)

    t = S.begin('D4', 'camp', 'An Outlaw scout reports.', SKY_CAMP)
    S.move(R['scout'], t, t + 1.5, pos=(1.9, 0, -5.2), rot=(0, 245, 0))
    S.move(R['rook'], t + 0.9, t + 1.6, rot=(0, 128, 0))
    S.wait(1.3)
    S.say('OUTLAW SCOUT', "Commander! The surveyors confirmed it. Soil's good, water's clean, and the old grid's still running.")
    S.wait(0.2)
    S.end(still((-3.8, 1.8, -10.4), (1.0, 1.45, -5.6)), fov=40)

    t = S.begin('D5a', 'camp', 'Rook asks about the locals.', SKY_CAMP, core=False)
    S.wait(0.3)
    S.say('ROOK', 'And the locals?')
    S.wait(0.2)
    S.end(still((3.0, 1.72, -8.6), (0, 1.62, -6)), fov=34)

    t = S.begin('D5b', 'camp', 'The scout glances toward a distant Warden.', SKY_CAMP, core=False)
    S.wait(0.7)
    e = S.say('OUTLAW SCOUT', "Well... they don't seem particularly pleased to see us.", advance=False)
    S.wait(1.6)
    S.end(still((8, 3.2, -14), (44, 9.4, -76)), fov=13)

    t = S.begin('D5c', 'camp', 'The scout finishes the thought.', SKY_CAMP, core=False)
    S.wait(e + 0.4 - S.now)
    S.end(still((0.9, 1.7, -8.8), (1.9, 1.5, -5.2)), fov=36)

    t = S.begin('D6a', 'camp', 'Rook chuckles.', SKY_CAMP, core=False)
    S.wait(0.8)
    S.say('ROOK', "Then we'll have to make a better first impression.")
    S.wait(0.1)
    S.end(still((3.0, 1.72, -8.6), (0, 1.62, -6)), fov=34)

    t = S.begin('D6b', 'camp', 'She steps toward the valley.', SKY_CAMP)
    S.move(R['rook'], t, t + 0.5, rot=(0, 180, 0))
    S.move(R['rook'], t + 0.5, t + 2.0, pos=(0, 0, -9.6))
    S.wait(1.6)
    S.say('ROOK', 'Welcome to Feronia, everyone.')
    S.wait(0.3)
    S.end(still((0.9, 2.5, -1.2), (0, 1.2, -40)), fov=42)

    t = S.begin('D6c', 'camp', 'She turns back to the gathering settlers.', SKY_CAMP)
    S.move(R['rook'], t, t + 0.9, rot=(0, 360, 0))
    S.wait(1.0)
    S.say('ROOK', "Let's build ourselves a home.")
    S.wait(1.2)
    S.end(push((0.9, 1.75, -5.6), (0, 1.62, -9.6), 0.15), fov=36)

    # ================= E: the Ashcloak bastion =================
    t = S.begin('E1', 'bastion', 'Ashcloak bastion. An iron banner slams into the ground.', SKY_BASTION)
    S.move(R['ironbanner'], t + 0.5, t + 0.72, pos=(0, 0, 0), ease='in')
    S.pop(R['dust'], t + 0.72, 0.15, 0.3, 0.9)
    S.note('SOUND: iron on stone', 2.0, at=t + 0.7)
    S.wait(2.6)
    S.end(still((-5.2, 0.7, -6.6), (0.3, 4.0, 0)), fov=46, shake=0.03)

    t = S.begin('E2', 'bastion', 'Soldiers stand at attention under crimson and ash-grey standards.', SKY_BASTION, core=False)
    S.wait(4.2)
    S.end(track((-11, 3.0, -21), (0, 1.6, -9), (9, 3.6, -20), (0, 2.6, 2)), fov=44)

    t = S.begin('E3', 'bastion', 'A heavy transport lowers its ramp. Marshal Severin Voss emerges.', SKY_BASTION)
    S.move(R['ramp'], t + 0.3, t + 2.3, rot=(14, 0, 0))
    S.move(R['voss'], t + 2.5, t + 3.9, pos=(0, 0.2, 11.2), ease='lin')
    S.key(R['voss'], t + 4.7, pos=(0, 0, 8), ease='out')
    S.wait(5.2)
    S.end(push((3.6, 1.7, 3.2), (0, 2.6, 17), 0.12), fov=40)

    t = S.begin('E4', 'bastion', 'He examines a hologram of Feronia and its ancient designation.', SKY_BASTION)
    S.move(R['voss'], t, t + 0.7, rot=(0, 250, 0))
    S.appear(R['holobase'], t + 0.3, 0.3)
    S.appear(R['holo'], t + 0.5, 0.6)
    S.card('EDEN-6', '', 2.6, at=t + 1.5)
    S.wait(4.4)
    S.end(push((-3.0, 1.6, 4.2), (-0.5, 1.5, 7.9), 0.12), fov=36)

    t = S.begin('E5', 'bastion', 'An officer confirms the seeding records.', SKY_BASTION, core=False)
    S.move(R['voss'], t + 0.2, t + 0.9, rot=(0, 120, 0))
    S.wait(0.5)
    S.say('ASHCLOAK OFFICER', 'Marshal. The original seeding records are authentic. The world is intact.')
    S.say('VOSS', 'Impossible.')
    S.say('ASHCLOAK OFFICER', "We've confirmed it three times, sir.")
    S.end(still((-1.2, 1.75, 3.4), (1.2, 1.5, 7.4)), fov=38)

    t = S.begin('E6', 'bastion', 'Voss studies the projection, then closes the display.', SKY_BASTION)
    S.move(R['voss'], t, t + 0.6, rot=(0, 250, 0))
    S.wait(1.0)
    S.say('VOSS', 'Five worlds. Five failures.', dur=2.6)
    S.vanish(R['holo'], S.now, 0.4)
    S.vanish(R['holobase'], S.now + 0.2, 0.3)
    S.wait(0.9)
    S.say('VOSS', 'And after all these centuries, the sixth is still breathing.')
    S.wait(0.3)
    S.end(push((-3.2, 1.78, 5.6), (-0.4, 1.7, 8), 0.2), fov=34)

    t = S.begin('E7a', 'bastion', 'The officer has more.', SKY_BASTION, core=False)
    S.move(R['voss'], t + 0.4, t + 1.2, rot=(0, 150, 0))
    S.wait(0.3)
    S.say('ASHCLOAK OFFICER', 'The Outlaws have already established a foothold.')
    S.wait(1.2)
    S.end(still((0.6, 1.7, 4.4), (2.3, 1.5, 6.8)), fov=34)

    t = S.begin('E7b', 'bastion', 'A brief silence.', SKY_BASTION, core=False)
    S.wait(0.4)
    S.say('VOSS', 'Of course they have.')
    S.wait(0.4)
    S.end(still((1.6, 1.78, 5.3), (0, 1.74, 8)), fov=30)

    t = S.begin('E8a', 'bastion', 'Voss turns toward his soldiers.', SKY_BASTION)
    S.move(R['voss'], t, t + 0.8, rot=(0, 180, 0))
    S.move(R['voss'], t + 0.8, t + 1.8, pos=(0, 0, 6.2))
    S.wait(1.2)
    S.say('VOSS', 'We did not cross the stars to watch another world burn.')
    S.wait(0.5)
    S.end(still((1.3, 2.4, 12.8), (0, 1.2, -8)), fov=40)

    t = S.begin('E8b', 'bastion', 'The soldiers straighten.', SKY_BASTION)
    S.wait(0.3)
    S.say('VOSS', 'Find the control systems. Secure the ancient machinery. Nothing falls into the hands of those scavengers.')
    S.wait(0.3)
    S.end(push((0.9, 1.7, 2.6), (0, 1.76, 6.2), 0.14), fov=34)

    t = S.begin('E9a', 'bastion', 'A soldier steps forward.', SKY_BASTION, core=False)
    S.move(R['asoldier'], t + 0.1, t + 0.9, pos=(2, 0, -3.6))
    S.wait(1.0)
    S.say('ASHCLOAK SOLDIER', 'And if they resist?')
    S.wait(0.3)
    S.end(still((4.8, 1.7, -0.6), (2, 1.5, -3.8)), fov=36)

    t = S.begin('E9b', 'bastion', 'Voss looks toward the distant Outlaw encampment.', SKY_BASTION, core=False)
    S.move(R['voss'], t, t + 0.8, rot=(0, 134, 0))
    S.wait(1.1)
    S.say('VOSS', 'Then remind them why they were named Outlaws.')
    S.wait(0.5)
    S.end(still((-1.5, 2.25, 8.4), (60, 3, -56)), fov=30)

    # ================= Acts III and IV: the battle, after the owner's fight choreography (battle.py) =================
    t = S.begin('E10', battle.SET, 'Cut to black.', SKY_BATTLE)
    S.fade(t - 0.02, BLACK, 0.0)
    S.fade(t, BLACK, 1.0)
    S.note('SOUND: a single metallic impact', 1.6, at=t + 0.5)
    S.wait(2.2)
    S.end(still((-40, 4, -40), (-20, 4, -8)), fov=45)

    battle.timeline(S, R)


def build():
    S = Scene('Cutscene 01: The Last Garden')
    R = {}
    materials(S)
    for make in (set_pages, set_void, set_orbit, set_valley, set_sky, set_camp, set_bastion, battle.set_brawl):
        make(S, R)
    timeline(S, R)
    prologue_fx.effects(S, R)          # the high-budget pass: effects that leave the paper
    prologue_fx.direct(S)              # and camera direction
    S.cuts = [
        ('Prologue, then the battle', lambda sh: sh.sid[0] in 'PQR'),
        ('Prologue, then the whole story', lambda sh: True),
        ('The story without the prologue', lambda sh: sh.sid[0] != 'P'),
        ('The short cut', lambda sh: sh.sid[0] != 'P' and sh.core),
    ]
    return S


if __name__ == '__main__':
    S = build()
    print('%s: %d shots, %.1f s (%d:%02d), %d lines, %d nodes, %d moving, %d materials' % (
        S.title, len(S.shots), S.length, int(S.length) // 60, int(S.length) % 60, len(S.lines), len(S.nodes),
        sum(1 for n in S.nodes if n.keys), len(S.mats)))
    for i, (name, keep) in enumerate(S.cuts):
        d = sum(b - a for a, b in S.cut_ranges(keep))
        print('cut %d: %-36s %6.1f s (%d:%02d)' % (i, name, d, int(d) // 60, int(d) % 60))
    for s in S.shots:
        print('%-4s %6.1f %5.1f %s%s' % (s.sid, s.t0, s.dur, '' if s.core else '(extended) ', s.slate))
