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
BRIDGE = ('F1a', 'F1b', 'F1c')           # shots that exist only to carry the prologue into the battle


def speaker_colour(name):
    if name.startswith('ARCHIVAL'):
        return ARCHIVE
    if name.startswith('NARRATOR'):
        return NARRATOR
    if name.startswith('WARDEN'):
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


def set_battle(S, R):
    rng = random.Random(53)
    with S.in_set('battle'):
        S.box('ground', (0, -0.5, 0), (1800, 1, 1800), 'dirt', layer=L_GROUND)
        S.box('west', (-131, -0.02, 0), (250, 0.1, 620), 'slate', layer=L_OVER)
        S.box('east', (131, -0.02, 0), (250, 0.1, 620), 'rust', layer=L_OVER)
        S.cyl('crater', (0, 0.03, 0), 58, 0.1, 'pit', layer=L_DECAL)
        for i in range(16):
            a = 2 * math.pi * i / 16
            hgt = rng.uniform(1.5, 4.2)
            S.box('rim', (30 * math.cos(a), hgt * 0.5, 30 * math.sin(a)), (9.5, hgt, 5), 'dirt', rot=(0, -math.degrees(a) + 90, 0))
        # the slate ridge the Outlaws hold
        S.box('ridge', (-84, 5, 0), (48, 10, 320), 'slate2', layer=L_TERRAIN)
        S.box('ridgeback', (-130, 9, 0), (44, 18, 340), 'slate', layer=L_TERRAIN)
        S.box('step', (-54, 2.5, 0), (12, 5, 300), 'slate', layer=L_TERRAIN)
        for i in range(18):
            s = rng.uniform(3, 7)
            x = rng.uniform(-112, -62)
            z = rng.uniform(-150, 150)
            if rng.random() < 0.6:
                if -62 < z < -22:
                    z -= 60                      # leave the command position clear
                S.box('rock', (x, 10 - s * 0.2, z), (s, s, s), 'slate2' if i % 2 else 'slate',
                      rot=(rng.uniform(10, 40), rng.uniform(0, 90), rng.uniform(10, 40)))
            else:
                if -48 < z < 58:
                    z = z - 110 if z < 5 else z + 100     # leave the showcase ground clear
                S.box('rock', (rng.uniform(-47, -44), s * 0.3, z), (s, s, s), 'slate2' if i % 2 else 'slate',
                      rot=(rng.uniform(10, 40), rng.uniform(0, 90), rng.uniform(10, 40)))
        # the crimson badlands the Ashcloak cross
        for i in range(9):
            hgt = rng.uniform(14, 36)
            S.box('mesa', (rng.uniform(84, 230), hgt * 0.5, rng.uniform(-200, 200)), (rng.uniform(30, 64), hgt, rng.uniform(30, 70)),
                  'rust2', rot=(0, rng.uniform(0, 40), 0), layer=L_TERRAIN)
        for i in range(12):
            s = rng.uniform(2, 5)
            x, z = rng.uniform(40, 76), rng.uniform(-110, 110)
            if -52 < z < 30:
                z = z - 70 if z < -10 else z + 50          # leave the front line and the Tinkerer clear
            S.box('rustrock', (x, s * 0.3, z), (s, s, s), 'rust2',
                  rot=(rng.uniform(10, 40), rng.uniform(0, 90), rng.uniform(10, 40)))
        # old ruins in the middle ground
        for i, (x, z) in enumerate(((-27, -47), (16, -47), (-22, 58), (20, 54), (33, -8), (-36, 52), (8, 66), (-9, -64), (34, 34), (-33, -56))):
            if i % 2:
                hgt = rng.uniform(5, 9)
                S.cyl('column', (x, hgt * 0.5, z), 2.2, hgt, 'stone')
            else:
                S.box('wall', (x, 2, z), (6.5, 4, 1.3), 'stone2', rot=(0, rng.uniform(0, 180), 0))
        # the Old-Eden Relic, half buried, with bands of light around it
        S.box('relic', (0, 7, 0), (12, 30, 12), 'relic', rot=(0, 20, 16))
        S.box('relictop', (-5.6, 20, 0.6), (7, 8, 7), 'relic', rot=(10, 50, 28))
        R['lift'], R['spin'] = [], []
        for k, (rad, y) in enumerate(((13, 9), (16.5, 13), (20, 17))):
            with S.group('lift', (0, y, 0), (0, 0, (10, -7, 5)[k])) as lf:
                R['lift'].append(lf)
                with S.group('spin', (0, 0, 0)) as sp:
                    R['spin'].append(sp)
                    ring(S, 'band', rad, 18, (rad * 0.2, 0.5, 0.5), 'reliclight')
        R['core'] = S.sph('core', (0, 16, 0), 5, 'reliclight')
        R['glow'] = S.sph('glow', (0, 22, 0), 34, 'white')
        S.hide(R['core'])
        S.hide(R['glow'])
        R['columns'] = [S.box('lightcolumn', (rad * 0.7 * math.cos(a), 22, rad * 0.7 * math.sin(a)), (0.5, 26, 0.5), 'reliclight')
                        for rad, a in ((13, 0.4), (16.5, 2.5), (20, 4.6))]
        for n in R['columns']:
            S.hide(n)
        # the Outlaw line on the step
        R['barricades'] = []
        for i in range(11):
            z = -100 + i * 20
            R['barricades'].append(S.box('barricade', (-49.6, 5.8, z), (1.2, 1.6, 6.2), 'wood'))
            S.box('crate', (-50.4, 5.7, z + 3.6), (1.4, 1.4, 1.4), 'patch', rot=(0, rng.uniform(0, 45), 0))
        for z in (-90, -50, -10, 30, 70):
            banner(S, 'obanner', (-56, 5, z), 'indigo', 7.5, 90)
        for i in range(20):
            figure(S, 'defender', (-53 + rng.uniform(-1.4, 1.4), 5, rng.uniform(-96, 96)), 'indigo' if i % 3 else 'patch', 90 + rng.uniform(-20, 20))
        for i in range(10):
            figure(S, 'skirmisher', (rng.uniform(-44, -31), 0, rng.uniform(-64, 64)), 'indigo' if i % 2 else 'hullo', 90 + rng.uniform(-30, 30))
        # the Ashcloak line
        for z in (-80, -40, 0, 40, 80):
            banner(S, 'astandard', (46, 0, z), 'crimson', 8.5, -90)
        R['blocks'] = []
        for z0 in (-52, 2, 52):
            with S.group('block', (60, 0, z0)) as g:
                R['blocks'].append(g)
                for row in range(3):
                    for col in range(4):
                        figure(S, 'legion', (row * 1.7, 0, -2.6 + col * 1.7), 'crimson' if (row + col) % 4 == 0 else 'hulla', -90)
        # class showcase 1: Vanguard against Gunslinger
        R['planks'] = [S.box('plank', (-36, 0.8, -34.1 + i * 1.4), (0.5, 1.6, 1.3), 'wood') for i in range(4)]
        R['vanguard'] = figure(S, 'vanguard', (-22, 0, -32), 'hulla', -90, hero=True, h=2.0)
        with S.under(R['vanguard']):
            S.box('pauldron', (0, 1.66, 0), (1.0, 0.2, 0.56), 'crimson')
            with S.group('swordarm', (0.4, 1.3, 0.2), (0, -80, 0)) as g:
                R['swordarm'] = g
                S.box('greatsword', (0, 0, 1.7), (0.16, 0.42, 3.0), 'steel')
        R['gunslinger'] = figure(S, 'gunslinger', (-37.6, 0, -32), 'indigo', 90, hero=True)
        with S.under(R['gunslinger']):
            S.box('pistolL', (-0.34, 1.2, 0.5), (0.1, 0.16, 0.46), 'steel')
            S.box('pistolR', (0.34, 1.2, 0.5), (0.1, 0.16, 0.46), 'steel')
            S.box('hat', (0, 2.0, 0), (0.7, 0.08, 0.7), 'patch')
        R['bolts'] = [S.sph('bolt', (-37.2, 1.2, -32), 0.26, 'indigo2') for i in range(4)]
        R['sparks'] = [S.sph('spark', (-34.2, 1.4, -32), 1.0, 'boom') for i in range(4)]
        for n in R['bolts'] + R['sparks']:
            S.hide(n)
        S.box('cover', (-43.2, 0.9, -29.2), (2.2, 1.8, 1.4), 'slate2', rot=(0, 30, 8))
        # class showcase 2: Mender
        R['mender'] = figure(S, 'mender', (-45, 0, -8), 'indigo', 90, hero=True)
        with S.under(R['mender']):
            S.box('emitterL', (-0.5, 1.15, 0.42), (0.16, 0.16, 0.4), 'heal')
            S.box('emitterR', (0.5, 1.15, 0.42), (0.16, 0.16, 0.4), 'heal')
            S.box('pack', (0, 1.2, -0.34), (0.5, 0.6, 0.2), 'patch')
        R['wounded'] = figure(S, 'wounded', (-39.4, 0.26, -8), 'patch', 0)
        S.nodes[R['wounded']].rot = (0.0, 0.0, 90.0)
        R['cones'] = [S.box('healcone', (-40.3, 0.07, -8.0), (5.2, 0.05, 2.3), 'heal', rot=(0, a, 0), layer=L_DECAL) for a in (16, -16)]
        for n in R['cones']:
            S.hide(n)
        # class showcase 3: Tinkerer and bot
        S.cyl('ruincolumn', (40, 0.95, 16), 2.0, 1.9, 'stone')
        S.box('ruinblock', (40.6, 0.5, 18.2), (1.6, 1.0, 1.2), 'stone2', rot=(0, 30, 0))
        R['tinkerer'] = figure(S, 'tinkerer', (41.6, 0, 16.2), 'hulla', -90, hero=True)
        with S.under(R['tinkerer']):
            S.box('rifle', (0.2, 1.42, 1.25), (0.14, 0.16, 2.4), 'plate')
            S.box('goggles', (0, 1.8, 0.16), (0.36, 0.1, 0.1), 'crimson2')
        with S.group('bot', (39, 0, 13.6), (0, -90, 0)) as g:
            R['bot'] = g
            S.box('shell', (0, 0.34, 0), (0.7, 0.4, 0.9), 'plate')
            S.box('eye', (0, 0.4, 0.46), (0.3, 0.12, 0.05), 'crimson2')
        R['aim'] = beam(S, 'aim', (33.5, 0.5, 13.0), (-33, 1.4, 72), 0.16, 'beam')
        R['muzzle'] = S.sph('muzzle', (39.0, 1.42, 16.4), 1.6, 'boom')
        R['burst'] = S.sph('burst', (-33, 2.0, 72), 11, 'boom')
        R['debris'] = [S.box('debris', (-33, 1.5, 72), (0.8, 0.5, 0.6), 'wood') for i in range(6)]
        for n in [R['aim'], R['muzzle'], R['burst']] + R['debris']:
            S.hide(n)
        S.box('burstcover', (-33.5, 0.8, 72), (1.2, 1.6, 4.5), 'wood')
        # class showcase 4: Weaver and Shade
        R['weaver'] = figure(S, 'weaver', (-24, 0, 40), 'indigo', 80, hero=True)
        with S.under(R['weaver']):
            S.box('robe', (0, 0.5, 0), (0.8, 1.0, 0.8), 'indigo')
            R['hands'] = [S.sph('hand', (dx, 2.05, 0.3), 0.3, 'weave') for dx in (-0.55, 0.55)]
        for n in R['hands']:
            S.hide(n)
        c = (-10.0, 42.0)
        pts = [(c[0] + 6.5 * math.cos(2 * math.pi * i / 6 + 0.5), 0.09, c[1] + 6.5 * math.sin(2 * math.pi * i / 6 + 0.5)) for i in range(6)]
        R['glyph'] = [beam(S, 'glyph', pts[i], pts[(i + 2) % 6], 0.22, 'weave', layer=L_DECAL) for i in range(6)]
        R['formation'] = S.cyl('formation', (c[0], 0.06, c[1]), 13.5, 0.05, 'weave', layer=L_DECAL)
        R['eruption'] = S.sph('eruption', (c[0], 1.5, c[1]), 12, 'weave')
        for n in R['glyph'] + [R['formation'], R['eruption']]:
            S.hide(n)
        R['squad'] = [figure(S, 'squaddie', (6 + (i % 2) * 1.6, 0, 40.4 + i * 0.8), 'hulla', -90) for i in range(5)]
        R['shade'] = figure(S, 'shade', (-27.4, 0, 39.2), 'shade', 70, hero=True, h=1.9)
        with S.under(R['shade']):
            S.box('clawL', (-0.4, 1.0, 0.5), (0.06, 0.06, 0.7), 'steel')
            S.box('clawR', (0.4, 1.0, 0.5), (0.06, 0.06, 0.7), 'steel')
        S.hide(R['shade'])
        # the two command positions
        R['rook2'] = figure(S, 'rook', (-62, 10, -40), 'indigo', 90, hero=True)
        with S.under(R['rook2']):
            S.box('pauldron', (0.36, 1.5, 0), (0.34, 0.2, 0.5), 'steel')
            S.box('coat', (0, 0.7, -0.26), (0.62, 1.0, 0.1), 'indigo')
            R['optics'] = S.box('optics', (0, 1.74, 0.34), (0.3, 0.14, 0.4), 'plate')
        R['engineer'] = figure(S, 'engineer', (-63.3, 10, -38.4), 'patch', 110)
        with S.under(R['engineer']):
            S.box('scanner', (0, 1.1, 0.4), (0.34, 0.24, 0.1), 'holo')
        for i in range(4):
            S.box('crate', (-66 + i * 1.6, 10.5, -43 + (i % 2) * 6.5), (1, 1, 1), 'patch', rot=(0, i * 20, 0))
        banner(S, 'obanner', (-66, 10, -36), 'indigo', 7.5, 90)
        R['line'] = S.box('lightline', (-60.6, 10.06, -40), (0.5, 0.1, 0.4), 'reliclight', layer=L_TDECAL)
        R['branches'] = [S.box('branch', (-66.6, 10.06, -40 + dz), (12, 0.1, 0.3), 'reliclight', rot=(0, rng.uniform(-25, 25), 0), layer=L_TDECAL)
                         for dz in (-58, -44, -31, -19, -8, 9, 22, 36, 51, 66)]
        for n in [R['line']] + R['branches']:
            S.hide(n)
        R['voss2'] = figure(S, 'voss', (48, 0, -30), 'hulla', -90, hero=True, h=1.9)
        with S.under(R['voss2']):
            S.box('cloak', (0, 0.9, -0.3), (0.86, 1.5, 0.12), 'ashcloth')
            S.box('lining', (0, 0.9, -0.23), (0.7, 1.4, 0.04), 'crimson')
            S.box('pauldron', (0, 1.56, 0), (0.9, 0.16, 0.5), 'plate')
        R['officer2'] = figure(S, 'officer', (53, 0, -27), 'plate', -110)
        with S.under(R['officer2']):
            S.box('instrument', (0, 1.1, 0.4), (0.3, 0.3, 0.1), 'crimson2')
        for i in range(8):
            figure(S, 'guard', (50 + rng.uniform(0, 6), 0, -30 + rng.uniform(-8, 8) + (4 if i % 2 else -4)), 'hulla', -90 + rng.uniform(-15, 15))
        R['crack'] = S.box('crack', (43.4, 0.06, -29), (1.6, 0.06, 1.0), 'pit', rot=(0, 8, 0), layer=L_DECAL)
        S.hide(R['crack'])
        R['slabs'] = [S.box('slab', (43.4 + dx, 0.2, -29), (4, 0.5, 26), 'rust2', rot=(0, 8, 0)) for dx in (-2.9, 2.9)]
        for n in R['slabs']:
            S.hide(n)
        # the Wardens, waiting under the soil
        R['wardens'] = []
        spots = [(-10, -40, -90), (-37.6, 14, -90), (-20, -38, 150), (-18, 30, 80), (-22, 56, 100), (-9, -72, 30),
                 (12, -52, 170), (24, 42, -100), (9, 68, -150), (30, -40, 200), (-34, -58, 60), (36, 8, -80),
                 (-6, 44, 170), (8, -40, 190), (-38, 30, 90), (28, -70, -40)]
        for i, (x, z, yaw) in enumerate(spots):
            w = warden(S, 'warden', (x, 0, z), yaw, blade=(i == 1))
            S.hide(w['g'])
            R['wardens'].append(w)
        R['gardeners'] = [warden(S, 'gardener', (x, 0, z), 180) for x, z in ((-5, 190), (4, 204), (13, 192))]
        R['injured'] = figure(S, 'injured', (-12.6, 0.26, -40), 'patch', 0)
        R['trapped'] = figure(S, 'trapped', (-40.2, 0.26, 14), 'patch', 0)
        S.nodes[R['injured']].rot = (0.0, 0.0, 90.0)
        S.nodes[R['trapped']].rot = (0.0, 0.0, 90.0)
        S.box('rubble', (-40.6, 0.5, 14.9), (1.4, 0.5, 0.6), 'wood', rot=(0, 20, 12))
        R['vanguard2'] = figure(S, 'vanguard', (-41, 0, 24), 'hulla', 180, hero=True, h=2.0)
        with S.under(R['vanguard2']):
            S.box('pauldron', (0, 1.66, 0), (1.0, 0.2, 0.56), 'crimson')
            with S.group('guard', (0, 1.5, 0.5), (0, 90, 0)) as g:
                R['guardarm'] = g
                S.box('greatsword', (0, 0, 0), (0.16, 0.42, 3.0), 'steel')
        R['clash'] = S.sph('clash', (-38.9, 2.5, 14.2), 1.6, 'boom')
        S.hide(R['clash'])
        # warning shapes, blasts and smoke
        R['discs'] = []
        while len(R['discs']) < 40:
            x, z = rng.uniform(-58, 58), rng.uniform(-92, 92)
            if x * x + z * z < 24 * 24 or -48 < x < -46:
                continue
            y = 5.07 if x < -48 else 0.07
            n = S.cyl('telegraph', (x, y, z), rng.uniform(5, 10), 0.05, 'tele', layer=L_DECAL if y < 1 else L_TDECAL)
            S.hide(n)
            R['discs'].append(n)
        R['bars'] = []
        for i in range(8):
            n = S.box('telegraphbar', (rng.uniform(-44, 44), 0.07, rng.uniform(-80, 80)), (2.6, 0.05, 15), 'tele',
                      rot=(0, rng.uniform(0, 180), 0), layer=L_DECAL)
            S.hide(n)
            R['bars'].append(n)
        R['blasts'] = []
        for i in range(12):
            if i % 2 == 0:
                p = (-50.5 + rng.uniform(-2, 2), 7, -70 + i * 12 + rng.uniform(-4, 4))
            else:
                p = (47 + rng.uniform(-4, 4), 2.5, -70 + i * 12 + rng.uniform(-4, 4))
            n = S.sph('blast', p, rng.uniform(9, 15), 'boom')
            S.hide(n)
            R['blasts'].append(n)
        R['opener'] = S.sph('opener', (-20, 3, -8), 18, 'boom')
        S.hide(R['opener'])
        R['smoke'] = []
        for x, y, z in ((-46, 10, 24), (-40, 9, -64), (38, 8, 52), (44, 9, -60), (-10, 10, 80), (14, 9, -88),
                        (58, 10, 12), (-54, 12, 58), (0, 12, 98), (-62, 13, -86), (-2, 9, 30), (4, 10, 50)):
            n = S.sph('smoke', (x, y, z), (rng.uniform(14, 19), rng.uniform(7, 10), rng.uniform(14, 19)), 'smoke')
            S.hide(n)
            R['smoke'].append(n)
        # for the three bridge shots that follow the prologue: all of it is hidden outside them,
        # so the original cuts look as they did before
        R['guns'] = []
        for z in (-34, -6, 22):
            with S.group('artillery', (72, 0, z), (0, -90, 0)) as g:
                S.box('carriage', (0, 0.8, 0), (2.2, 1.2, 3.2), 'plate')
                S.box('barrel', (0, 2.2, 2.4), (0.7, 0.7, 5.0), 'hulla', rot=(-24, 0, 0))
                S.box('shield', (0, 1.9, 1.0), (2.6, 1.8, 0.2), 'crimson')
                figure(S, 'gunner', (1.9, 0, -0.6), 'hulla', 0)
                figure(S, 'gunner', (-1.9, 0, -1.2), 'hulla', 0)
            S.hide(g)
            fl = S.sph('gunflash', (66.6, 3.5, z), 3.6, 'boom')
            S.hide(fl)
            R['guns'].append((g, fl))
        R['runners'] = []
        for i in range(6):
            n = figure(S, 'runner', (-31.5 - 0.9 * (i % 3), 0, 74.5 + 2.4 * i), 'indigo' if i % 2 else 'hullo', -90)
            S.hide(n)
            R['runners'].append(n)
        R['bridgeblast'] = S.sph('bridgeblast', (-26.5, 1.6, 81), 8, 'boom')
        S.hide(R['bridgeblast'])


def set_after(S, R):
    with S.in_set('after'):
        w = warden(S, 'colossus', (0, 0, 60), 180, 11.0, body='shadow', dark='shadow', eye='shadow')
        R['colossus'] = w
        for x, z, s in ((-30, 44, 30), (26, 40, 34), (-6, 30, 26), (48, 56, 30), (-52, 60, 32), (10, 76, 40)):
            S.sph('smoke', (x, 4, z), (s, s * 0.5, s), 'smoke')
        S.box('ground', (0, -0.5, 60), (800, 1, 800), 'smoke', layer=L_GROUND)


# ---- the shot list --------------------------------------------------------------
def P(S, n, t):
    return S.nodes[n].local_at(t)[0]


def off(p, d):
    return (p[0] + d[0], p[1] + d[1], p[2] + d[2])


def timeline(S, R):
    L = R['lights']
    W = R['wardens']
    for arm in (W[2]['armL'], W[2]['armR']):
        S.nodes[arm].rot = (-168.0, 0.0, 0.0)          # this one unfolds on camera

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

    # ================= F: the battlefield =================
    t = S.begin('E10', 'battle', 'Cut to black.', SKY_BATTLE)
    S.fade(t - 0.02, BLACK, 0.0)
    S.fade(t, BLACK, 1.0)
    S.note('SOUND: a single metallic impact', 1.6, at=t + 0.5)
    S.wait(2.2)
    S.end(still((-40, 4, -40), (-20, 4, -8)), fov=45)

    t = S.begin('F1', 'battle', 'BOOM. A massive explosion tears through the battlefield.', SKY_BATTLE)
    S.fade(t - 0.02, BLACK, 1.0)
    S.fade(t, WHITE, 0.95)
    S.fade(t + 0.5, WHITE, 0.0)
    S.pop(R['opener'], t, 0.2, 0.3, 0.9)
    S.note('MUSIC: erupts into a full orchestral battle theme', 1.6, at=t + 0.2)      # carried on over F2, below
    S.wait(1.8)
    S.end(still((-40, 4, -40), (-20, 4, -8)), fov=45, shake=0.35)

    # ---- the bridge: three beats from the prologue's last page. They play only in cuts that hold the prologue.
    t = S.begin('F1a', 'battle', 'Ashcloak artillery thunders across the valley.', SKY_BATTLE)
    for i, (gun, fl) in enumerate(R['guns']):
        S.appear(gun, t - 0.02, 0.02)
        S.pop(fl, t + 0.35 + i * 0.65, 0.08, 0.1, 0.3)
        S.vanish(gun, t + 2.6, 0.02)
    S.note('SOUND: the guns fire one after another', 2.2, at=t + 0.2)
    S.wait(2.6)
    S.end(track((56, 2.6, -53), (71, 3.0, -12), (58, 3.0, -50), (71, 3.0, -8)), fov=44, shake=0.12)

    t = S.begin('F1b', 'battle', 'Outlaw soldiers scramble for cover.', SKY_BATTLE)
    for i, rn in enumerate(R['runners']):
        p = S.nodes[rn].pos
        S.appear(rn, t - 0.02, 0.02)
        S.move(rn, t + 0.15 + 0.1 * (i % 3), t + 1.9 + 0.1 * (i % 3), pos=(-46.4, 0, p[2] + (i % 3 - 1) * 1.2), ease='in')
        S.key(rn, t + 2.2 + 0.1 * (i % 3), scl=(1, 0.62, 1), ease='out')          # they duck at the foot of the ridge
        S.vanish(rn, t + 2.6, 0.02)
    S.pop(R['bridgeblast'], t + 0.5, 0.12, 0.2, 0.6)
    S.wait(2.6)
    S.end(track((-24, 2.8, 94), (-40, 1.4, 80), (-27, 2.4, 92), (-44, 1.4, 79)), fov=46, shake=0.1)

    gd = R['gardeners'][1]
    t = S.begin('F1c', 'battle', 'At the valley\'s edge, a Warden slowly turns its head toward both armies.', SKY_BATTLE)
    S.move(gd['head'], t + 0.3, t + 1.3, rot=(0, 34, 0))
    S.key(gd['head'], t + 2.5, rot=(0, -34, 0))
    S.key(gd['head'], t + 3.3, rot=(0, 0, 0))
    S.wait(3.4)
    S.end(push((0.4, 3.4, 197.6), (4, 3.05, 204), 0.06), fov=38)

    t = S.begin('F2', 'battle', 'The camera sweeps a vast scarred valley, split by jagged ground and ruins.', SKY_BATTLE)
    S.note('MUSIC: erupts into a full orchestral battle theme', 2.4, at=t)
    S.wait(7.5)
    S.end(track((-150, 34, -150), (-20, 0, -20), (40, 46, -170), (10, 0, 0)), fov=50)

    t = S.begin('F3', 'battle', 'Outlaws defend a cold slate ridge with salvage barricades and indigo banners.', SKY_BATTLE, core=False)
    S.wait(4.5)
    S.end(track((-30, 9, -70), (-52, 6, -30), (-34, 8, -40), (-54, 6, 0)), fov=46)

    t = S.begin('F4', 'battle', 'Ashcloak soldiers advance through crimson badlands under iron standards.', SKY_BATTLE, core=False)
    for blk, z0 in zip(R['blocks'], (-52, 2, 52)):
        S.move(blk, t, t + 14, pos=(38, 0, z0), ease='lin')
    S.wait(4.5)
    S.end(track((26, 4, -84), (50, 2, -46), (28, 5, -46), (50, 2, -4)), fov=46)

    t_spin = S.now
    t = S.begin('F5', 'battle', 'At the centre: a fragment of Old-Eden technology. Bands of light circle it.', SKY_BATTLE)
    S.wait(6.0)
    S.end(track((-38, 10, -46), (0, 12, 0), (-10, 14, -58), (0, 14, 0)), fov=46)

    t = S.begin('F6', 'battle', 'Both factions are fighting to reach it.', SKY_BATTLE)
    S.wait(4.0)
    S.end(track((0, 70, -110), (0, 0, -10), (0, 46, -70), (0, 6, 0)), fov=48)

    # ================= G: the class showcase =================
    v, gs = R['vanguard'], R['gunslinger']
    t = S.begin('G1', 'battle', 'An Ashcloak Vanguard charges. A greatsword scatters a wooden barricade.', SKY_BATTLE)
    S.move(v, t + 0.2, t + 2.0, pos=(-34.4, 0, -32), ease='in')
    S.move(R['swordarm'], t + 1.85, t + 2.3, rot=(0, 85, 0), ease='out')
    for i, pl in enumerate(R['planks']):
        z = -34.1 + i * 1.4
        S.move(pl, t + 2.0 + i * 0.03, t + 2.7 + i * 0.05, pos=(-38.6 - i * 0.9, 1.6 + (i % 2) * 0.9, z + (i - 1.5) * 1.6),
               rot=(60 + i * 40, 30 * i, 80), ease='out')
        S.key(pl, t + 3.3 + i * 0.05, pos=(-40.2 - i * 0.9, 0.25, z + (i - 1.5) * 2.2), rot=(90, 30 * i, 90), ease='in')
    S.wait(4.4)
    S.end(track((-26, 1.6, -41), (-27, 1.3, -32), (-31, 1.6, -40), (-34, 1.3, -32)), fov=50, shake=0.03)

    t = S.begin('G2', 'battle', 'An Outlaw Gunslinger leaps back, twin spell pistols blazing.', SKY_BATTLE)
    S.move(gs, t, t + 0.45, pos=(-39.2, 1.1, -31.4), ease='out')
    S.key(gs, t + 0.9, pos=(-40.8, 0, -30.6), ease='in')
    S.move(R['swordarm'], t + 0.1, t + 0.5, rot=(-35, 10, 0))
    for i in range(4):
        ts = t + 0.25 + i * 0.32
        b = R['bolts'][i]
        S.move(b, ts, ts + 0.02, scl=0.26, pos=(-39.6 + i * 0.1, 1.9 - i * 0.2, -31.2))
        S.key(b, ts + 0.2, pos=(-34.6, 1.5 + i * 0.1, -32.0), ease='lin')
        S.key(b, ts + 0.22, scl=0)
        S.pop(R['sparks'][i], ts + 0.2, 0.06, 0.05, 0.25)
    S.wait(4.0)
    S.end(track((-38.6, 1.5, -37.2), (-37, 1.3, -31.6), (-40, 1.5, -36.4), (-38, 1.3, -31)), fov=44)

    t = S.begin('G3', 'battle', 'The Gunslinger slides behind cover.', SKY_BATTLE, core=False)
    S.move(gs, t, t + 0.7, pos=(-44.4, 0, -28.7))
    S.wait(0.9)
    S.say('OUTLAW GUNSLINGER', 'Little help?!')
    S.wait(0.3)
    S.end(still((-47.4, 1.1, -31.2), (-44, 1.0, -28.6)), fov=40)

    m, wd = R['mender'], R['wounded']
    t = S.begin('G4', 'battle', 'An Outlaw Mender spreads both emitters. Two healing cones overlap a wounded soldier.', SKY_BATTLE)
    S.move(m, t + 0.2, t + 1.4, pos=(-42.6, 0, -8))
    S.appear(R['cones'][0], t + 1.6, 0.5)
    S.appear(R['cones'][1], t + 1.9, 0.5)
    S.move(wd, t + 2.8, t + 3.6, pos=(-39.4, 0, -8), rot=(0, 90, 0))
    S.vanish(R['cones'][0], t + 3.8, 0.5)
    S.vanish(R['cones'][1], t + 3.9, 0.5)
    S.wait(5.0)
    S.end(track((-37.6, 2.1, -12.6), (-41, 0.9, -8), (-38.2, 1.8, -12.0), (-41, 1.0, -8)), fov=42)

    t = S.begin('G5', 'battle', 'The soldier scrambles back into the fight.', SKY_BATTLE, core=False)
    S.wait(0.3)
    S.move(wd, t + 0.9, t + 2.4, pos=(-33, 0, -9.5), ease='in')
    S.say('OUTLAW SOLDIER', 'Much obliged!')
    S.say('OUTLAW MENDER', 'Try staying in one piece this time!')
    S.wait(0.2)
    S.end(still((-45.6, 1.7, -10.6), (-41.6, 1.4, -8.2)), fov=42)

    t = S.begin('G6', 'battle', 'An Ashcloak Tinkerer braces a rifle on a ruined column. A small bot scuttles out.', SKY_BATTLE, core=False)
    S.move(R['bot'], t + 0.8, t + 2.6, pos=(33.5, 0, 13.2))
    S.wait(2.4)
    S.say('ASHCLOAK TINKERER', 'Target acquired.')
    S.wait(0.3)
    S.end(still((40.6, 1.5, 10.2), (40.6, 1.3, 16.2)), fov=46)

    t = S.begin('G7a', 'battle', 'The bot projects a targeting beam. The rifle fires.', SKY_BATTLE, core=False)
    S.appear(R['aim'], t + 0.2, 0.25)
    S.pop(R['muzzle'], t + 1.2, 0.06, 0.08, 0.25)
    S.vanish(R['aim'], t + 1.4, 0.2)
    S.wait(2.2)
    S.end(still((41, 3.0, 9.5), (-5, 1, 48)), fov=44)

    t = S.begin('G7b', 'battle', 'A massive burst of energy sends debris flying.', SKY_BATTLE, core=False)
    S.pop(R['burst'], t + 0.05, 0.15, 0.2, 0.7)
    for i, d in enumerate(R['debris']):
        a = i * 1.05
        S.move(d, t + 0.05, t + 0.07, scl=(0.8, 0.5, 0.6))
        S.key(d, t + 0.9, pos=(-33 + 5 * math.cos(a), 3.5 + (i % 3), 72 + 5 * math.sin(a)), rot=(90 * i, 40 * i, 60), ease='out')
        S.key(d, t + 1.7, pos=(-33 + 7 * math.cos(a), 0.3, 72 + 7 * math.sin(a)), rot=(180 * i, 60 * i, 90), ease='in')
    S.wait(2.2)
    S.end(still((-24, 2.6, 64.5), (-33, 1.6, 72)), fov=44, shake=0.3)

    wv = R['weaver']
    t8 = S.begin('G8', 'battle', 'An Outlaw Weaver raises both hands and traces shapes of light.', SKY_BATTLE, core=False)
    for h in R['hands']:
        S.appear(h, t8 + 0.5, 0.4)
    for i, gl in enumerate(R['glyph']):
        S.appear(gl, t8 + 1.2 + i * 0.4, 0.35)
    S.wait(4.6)
    S.end(still((-29.2, 2.0, 36.6), (-14, 0.6, 41.6)), fov=44)

    t = S.begin('G9', 'battle', 'A wide formation appears under an Ashcloak squad. The ground erupts.', SKY_BATTLE, core=False)
    for i, sq in enumerate(R['squad']):
        dest = (-10.5 + (i % 2) * 1.6 + (i // 2) * 0.6, 0, 40.4 + i * 0.8)
        S.move(sq, t8 + 1.0, t + 1.3, pos=dest, ease='lin')
        a = math.atan2(dest[2] - 42, dest[0] + 10) + (i - 2) * 0.5
        S.move(sq, t + 2.2, t + 3.1, pos=(dest[0] + 7 * math.cos(a), 0, dest[2] + 7 * math.sin(a)), ease='out')
    S.appear(R['formation'], t + 0.8, 0.5)
    S.pop(R['eruption'], t + 2.2, 0.2, 0.2, 0.8)
    S.vanish(R['formation'], t + 3.2, 0.5)
    for gl in R['glyph']:
        S.vanish(gl, t + 3.2, 0.5)
    S.wait(4.6)
    S.end(track((-4, 8.5, 28), (-10, 0.5, 42), (-6, 7, 30), (-10, 0.8, 42)), fov=46, shake=0.04)

    sd = R['shade']
    t = S.begin('G10', 'battle', 'Behind the Weaver an Ashcloak Shade appears, claws drawn, and lunges.', SKY_BATTLE, core=False)
    S.appear(sd, t + 0.9, 0.25, scl=1.0)
    S.move(sd, t + 2.1, t + 2.4, pos=(-25.0, 0, 39.8), ease='in')
    S.move(wv, t + 2.15, t + 2.55, pos=(-22.6, 0, 41.4), rot=(0, 250, 0), ease='out')
    for h in R['hands']:
        S.vanish(h, t + 2.2, 0.3)
    S.wait(4.4)
    S.end(still((-19.6, 1.6, 37.0), (-25.4, 1.3, 39.8)), fov=42)

    t = S.begin('G11', 'battle', 'The camera lifts into an aerial shot. The field pulses with combat. The device glows brighter.', SKY_BATTLE)
    for i, d in enumerate(R['discs'][:8]):
        S.appear(d, t + 2.6 + i * 0.2, 0.4)
        S.vanish(d, t + 6.6, 0.5)
    S.appear(R['core'], t + 5.0, 1.6, 'io')
    S.wait(8.0)
    S.end(track((-30, 5, 30), (-24, 1.5, 40), (-64, 96, -104), (0, 4, 0)), fov=48)

    # ================= H: the Outlaw command position =================
    t = S.begin('H1', 'battle', 'Outlaw command position. Rook studies the field through a battered optic.', SKY_BATTLE, core=False)
    S.wait(3.4)
    S.end(still((-57.2, 11.5, -42.6), (-62.4, 11.5, -39.4)), fov=40)

    t = S.begin('H2', 'battle', "An engineer's Lattice scanner spikes.", SKY_BATTLE)
    S.wait(0.4)
    S.say('OUTLAW ENGINEER', "Commander, that machine's waking up!")
    S.say('ROOK', 'The Ashcloak?')
    S.say('OUTLAW ENGINEER', 'No. Something underneath us.')
    S.end(still((-58.4, 11.6, -36.4), (-62.8, 11.4, -39.3)), fov=40)

    t = S.begin('H3', 'battle', 'The ground shakes. A thin line of light races across the ridge and branches.', SKY_BATTLE)
    S.move(R['optics'], t + 0.3, t + 0.8, pos=(0.3, 1.25, 0.34))
    S.appear(R['line'], t + 1.1, 0.1)
    S.key(R['line'], t + 2.8, scl=(0.5, 0.1, 190), ease='in')
    for i, br in enumerate(R['branches']):
        S.appear(br, t + 2.6 + i * 0.12, 0.3)
    S.wait(3.9)
    S.say('ROOK', "That's not good.")
    S.wait(0.4)
    S.end(track((-63.2, 13.6, -50), (-60.6, 10, -38), (-63.2, 14.2, -52), (-60.6, 10, -30)), fov=46, shake=0.05)

    # ================= I: the Ashcloak front line =================
    vs, of2 = R['voss2'], R['officer2']
    t = S.begin('I1', 'battle', 'Ashcloak front line. Voss watches the Old-Eden device among his troops.', SKY_BATTLE, core=False)
    S.wait(3.0)
    S.end(still((53.5, 3.0, -32.2), (0, 2, 0)), fov=40)

    t = S.begin('I2', 'battle', 'An officer runs up.', SKY_BATTLE, core=False)
    S.move(of2, t + 0.1, t + 1.1, pos=(49.3, 0, -28.7), rot=(0, -135, 0))
    S.move(vs, t + 1.2, t + 1.8, rot=(0, 30, 0))
    S.wait(1.0)
    S.say('ASHCLOAK OFFICER', 'Marshal! The artifact is responding to the grid!')
    S.say('VOSS', 'Can you control it?')
    S.say('ASHCLOAK OFFICER', "We're trying, but the system is rejecting every command!")
    S.end(still((45.0, 1.75, -33.0), (48.7, 1.5, -29.3)), fov=40)

    t = S.begin('I3', 'battle', "The officer's instrument shrieks. Voss turns. The ground splits open.", SKY_BATTLE)
    S.note('SOUND: a piercing warning tone', 2.4, at=t + 0.1)
    S.wait(0.9)
    S.say('ASHCLOAK OFFICER', "Sir... something's moving beneath us.", gap=0.2)
    S.move(vs, S.now, S.now + 0.6, rot=(0, -90, 0))
    S.appear(R['crack'], S.now + 0.5, 0.1)
    S.key(R['crack'], S.now + 1.5, scl=(2.8, 0.06, 64), ease='out')
    for j, sl in enumerate(R['slabs']):
        S.move(sl, S.now + 0.7, S.now + 1.6, scl=(4, 0.5, 26), rot=(0, 8, -11 if j == 0 else 11), pos=(43.4 + (-3.4 if j == 0 else 3.4), 0.5, -29))
    S.wait(2.4)
    S.end(track((51.5, 4.2, -40), (45, 0.4, -30), (52, 5, -42), (44, 0, -26)), fov=46, shake=0.08)

    # ================= J: the Wardens rise =================
    t_j1 = S.begin('J1', 'battle', 'Across the whole valley, ancient machines rise out of the soil. Wardens.', SKY_BATTLE)
    for i, w in enumerate(W):
        if i == 2:
            continue
        ti = t_j1 + 0.3 + (i % 8) * 0.33
        S.hold(w['g'], ti)
        S.key(w['g'], ti + 0.05, scl=(1, 0.02, 1), ease='lin')
        S.key(w['g'], ti + 1.75, scl=(1, 1, 1), ease='out')
    S.wait(6.0)
    S.end(track((0, 30, -128), (0, 2, -20), (0, 22, -104), (0, 2, -10)), fov=48, shake=0.05)

    t = S.begin('J2', 'battle', 'Rigid limbs unfold with mechanical precision.', SKY_BATTLE, core=False)
    S.hold(W[2]['g'], t)
    S.key(W[2]['g'], t + 0.05, scl=(1, 0.02, 1), ease='lin')
    S.key(W[2]['g'], t + 1.5, scl=(1, 1, 1), ease='out')
    S.move(W[2]['armL'], t + 1.3, t + 2.5, rot=(0, 0, 0))
    S.move(W[2]['armR'], t + 1.5, t + 2.7, rot=(0, 0, 0))
    S.wait(4.2)
    S.end(still((-17.2, 1.4, -43.2), (-20, 2.3, -38)), fov=42)

    t = S.begin('J3', 'battle', 'Others abandon their gardening and march toward the battle.', SKY_BATTLE, core=False)
    for gd in R['gardeners']:
        p = S.nodes[gd['g']].pos
        S.move(gd['g'], t_j1, t + 5.0, pos=(p[0], 0, p[2] - 68), ease='lin')
    S.wait(4.0)
    S.end(still((4, 2.2, 96), (4, 2.6, 150)), fov=24)

    t = S.begin('J4', 'battle', 'A Warden pauses before an injured soldier. Its optical array flashes.', SKY_BATTLE)
    S.move(W[0]['eye'], t + 1.0, t + 1.15, scl=(1.1, 0.34, 0.06))
    S.key(W[0]['eye'], t + 1.6, scl=(0.5, 0.14, 0.06))
    S.wait(1.3)
    S.say('WARDEN SYSTEM', 'Foreign organisms detected.', rate=2.0)
    S.wait(0.6)
    S.end(still((-15.6, 1.0, -45.4), (-11.2, 1.5, -40)), fov=46)

    t = S.begin('J5', 'battle', 'Another machine swivels its head toward the fighting factions.', SKY_BATTLE, core=False)
    S.move(W[11]['head'], t + 0.4, t + 1.3, rot=(0, -95, 0))
    S.wait(1.2)
    S.say('WARDEN SYSTEM', 'Garden integrity compromised.', rate=2.0)
    S.wait(0.4)
    S.end(still((32.4, 2.6, 3.2), (36, 3.0, 8)), fov=42)

    t = S.begin('J6', 'battle', 'The machines raise their weapons.', SKY_BATTLE)
    for j, ix in enumerate((13, 6, 9, 0)):
        S.move(W[ix]['armR'], t + 0.3 + j * 0.15, t + 1.1 + j * 0.15, rot=(-118, 0, 0))
    S.wait(1.0)
    S.say('WARDEN SYSTEM', 'Commencing removal.', rate=2.0)
    S.wait(0.5)
    S.end(still((9, 2.0, -60), (10, 2.6, -46)), fov=44)

    t = S.begin('J7', 'battle', 'Hundreds of orange warning shapes light up the ground.', SKY_BATTLE)
    S.note('SOUND: a rising mechanical ticking', 4.0, at=t + 0.3)
    for i, d in enumerate(R['discs']):
        S.appear(d, t + 0.3 + i * 0.035, 0.35)
    for i, br in enumerate(R['bars']):
        S.appear(br, t + 1.0 + i * 0.08, 0.35)
    S.wait(5.0)
    S.end(track((0, 92, -78), (0, 0, -4), (0, 80, -62), (0, 0, 0)), fov=50)

    t = S.begin('J8a', 'battle', 'Rook.', SKY_BATTLE)
    S.wait(0.15)
    S.say('ROOK', 'EVERYBODY MOVE!', gap=0.25)
    S.end(still((-58.6, 11.7, -40.9), (-62, 11.6, -40)), fov=34, shake=0.03)

    t = S.begin('J8b', 'battle', 'Voss.', SKY_BATTLE)
    S.wait(0.15)
    S.say('VOSS', 'BREAK FORMATION! NOW!', gap=0.25)
    S.end(still((44.6, 1.9, -30.4), (48, 1.75, -30)), fov=34, shake=0.03)

    t = S.begin('J9', 'battle', 'A wave of energy strikes. The Outlaw ridge erupts. Ashcloak defenses are ripped apart.', SKY_BATTLE)
    for d in R['discs'] + R['bars']:
        S.vanish(d, t + 0.15, 0.25)
    for i, b in enumerate(R['blasts']):
        S.pop(b, t + 0.3 + i * 0.2, 0.18, 0.25, 0.75)
    for j in (2, 4, 5, 7, 9):
        bar = R['barricades'][j]
        p = S.nodes[bar].pos
        ts = t + 0.5 + j * 0.12
        S.move(bar, ts, ts + 0.9, pos=(p[0] + 3 + j % 3, p[1] + 3.2, p[2] + (j % 2) * 4 - 2), rot=(40 + j * 10, 30, 60), ease='out')
        S.key(bar, ts + 1.6, pos=(p[0] + 5 + j % 3, 0.4, p[2] + (j % 2) * 6 - 3), rot=(90, 40, 90), ease='in')
    for i, sm in enumerate(R['smoke']):
        S.appear(sm, t + 1.4 + i * 0.12, 1.4)
    S.wait(5.2)
    S.end(track((-18, 15, -96), (-50, 6, -34), (14, 17, -96), (46, 3, -30)), fov=48, shake=0.35)

    t = S.begin('J10', 'battle', 'Machines advance through the smoke, attacking anything that moves.', SKY_BATTLE, core=False)
    for ix, dx in ((3, -12), (4, -12), (12, -12), (14, -6), (7, 12), (8, 12), (11, 10), (15, 12)):
        p = S.nodes[W[ix]['g']].pos
        S.move(W[ix]['g'], t, t + 0.8, rot=(0, -90 if dx < 0 else 90, 0))
        S.key(W[ix]['g'], t + 6.0, pos=(p[0] + dx, 0, p[2]), ease='lin')
    S.move(W[1]['armR'], t, t + 1.5, rot=(-165, 0, 0))
    S.wait(4.2)
    S.end(track((-36, 2.0, 37), (-20, 2.6, 36), (-38, 2.2, 38), (-22, 2.6, 37)), fov=46, shake=0.04)

    v2, tr = R['vanguard2'], R['trapped']
    t = S.begin('J11', 'battle', 'A Warden raises a cutting blade over a trapped Outlaw. An Ashcloak Vanguard takes the blow.', SKY_BATTLE)
    S.hold(W[1]['armR'], t)
    S.key(W[1]['armR'], t + 0.2, rot=(-165, 0, 0))
    S.move(v2, t + 0.9, t + 1.9, pos=(-39.3, 0, 14.2), rot=(0, 90, 0), ease='out')
    S.move(W[1]['armR'], t + 1.9, t + 2.1, rot=(-66, 0, 0), ease='in')
    S.pop(R['clash'], t + 2.1, 0.06, 0.1, 0.3)
    S.wait(5.0)
    S.end(track((-43.4, 0.9, 10.2), (-39, 2.0, 14.2), (-42.8, 1.0, 10.8), (-39, 2.1, 14.2)), fov=44, shake=0.04)

    t = S.begin('J12', 'battle', 'They turn to face the machines together.', SKY_BATTLE)
    S.wait(0.7)
    S.say('OUTLAW SOLDIER', 'You... just saved me?')
    S.say('ASHCLOAK VANGUARD', "Don't make me regret it.")
    S.move(W[1]['g'], S.now, S.now + 1.2, pos=(-35.2, 0, 14))
    S.move(tr, S.now, S.now + 0.9, pos=(-40.4, 0, 13.0), rot=(0, 90, 0))
    S.wait(1.9)
    S.end(still((-42.6, 1.3, 17.6), (-39.8, 1.2, 14.2)), fov=42)

    # ================= K: the device fires =================
    t_k1 = S.begin('K1', 'battle', 'The ancient structure unfolds. Rings of stone and metal lift. Light races between them.', SKY_BATTLE)
    for k, lf in enumerate(R['lift']):
        S.move(lf, t_k1 + 0.5 + k * 0.4, t_k1 + 4.6 + k * 0.4, pos=(0, 22 + 7 * k, 0))
    for k, col in enumerate(R['columns']):
        S.appear(col, t_k1 + 3.6 + k * 0.4, 0.6)
    S.wait(7.0)
    S.end(track((-34, 9, -46), (0, 14, 0), (-24, 4.5, -34), (0, 27, 0)), fov=46, shake=0.04)

    t = S.begin('K2', 'battle', 'An unnatural harmonic tone. Every Warden freezes and turns toward the device.', SKY_BATTLE)
    S.note('SOUND: an unnatural, harmonic tone cuts through the battle', 3.5, at=t + 0.1)
    for i, w in enumerate(W):
        p, r, _ = S.nodes[w['g']].local_at(t)
        local = ((math.degrees(math.atan2(-p[0], -p[2])) - r[1] + 180) % 360) - 180
        S.move(w['head'], t + 0.7 + (i % 5) * 0.12, t + 1.7 + (i % 5) * 0.12, rot=(-10, local, 0))
    S.wait(2.4)
    S.say('WARDEN SYSTEM', 'Primary directive acknowledged.', rate=2.0)
    S.wait(0.8)
    S.end(still((-12.6, 2.8, -31.6), (-20, 3.0, -38.4)), fov=42, shake=0.08)

    t = S.begin('K3', 'battle', 'Sudden silence. The rings align. A blinding light gathers at the centre.', SKY_BATTLE)
    S.note('SOUND: silence', 2.5, at=t + 0.2)
    for k, lf in enumerate(R['lift']):
        S.move(lf, t + 0.4, t + 2.6, pos=(0, 24, 0), rot=(0, 0, 0))
    S.move(R['core'], t + 1.0, t + 4.0, scl=12, ease='in')
    S.move(R['glow'], t + 2.2, t + 5.8, scl=34, pos=(0, 24, 0), ease='in')
    S.wait(6.0)
    t_k3 = S.now
    S.end(push((0, 26, -84), (0, 23, 0), 0.25), fov=46)
    for k, sp in enumerate(R['spin']):
        d = (1, -1, 1)[k]
        a1 = d * (22 + 8 * k) * (t_k1 - t_spin)
        S.move(sp, t_spin, t_k1, rot=(0, a1, 0), ease='lin')
        S.key(sp, t_k3 + 4.0, rot=(0, a1 + d * 150 * (t_k3 + 4.0 - t_k1), 0), ease='lin')

    t = S.begin('K4a', 'battle', 'Rook.', SKY_BATTLE)
    S.wait(0.1)
    S.say('ROOK', "Oh, you've got to be—", gap=0.1, dur=1.5)
    S.end(still((-58.8, 11.7, -40.6), (-62, 11.6, -40)), fov=30)

    t = S.begin('K4b', 'battle', 'Voss.', SKY_BATTLE)
    S.say('VOSS', 'TAKE COVER!', gap=0.1, dur=1.2)
    S.end(still((44.8, 1.9, -30.3), (48, 1.75, -30)), fov=30)

    t = S.begin('K5', 'battle', 'The screen turns white.', SKY_BATTLE)
    S.fade(t, WHITE, 0.0)
    S.fade(t + 0.3, WHITE, 1.0)
    S.note('SOUND: a deafening, distorted impact. Then silence.', 2.4, at=t + 0.3)
    S.wait(2.8)
    S.end(push((0, 26, -84), (0, 23, 0), 0.3), fov=46, shake=0.5)

    # ================= L: aftermath and title =================
    t = S.begin('L1', 'void', 'The white fades slowly to black. A heartbeat. A second. A third.', SPACE)
    S.fade(t, WHITE, 1.0)
    S.fade(t + 4.5, BLACK, 1.0)
    S.note('SOUND: a faint heartbeat', 3.4, at=t + 3.0)
    S.wait(6.6)
    S.end(still((0, 0, -15), (0, 0, 0)), fov=38)

    t = S.begin('L2', 'void', 'The recording returns, breaking up.', SPACE)
    S.say('ARCHIVAL RECORDING', 'Warning...', gap=0.2, dur=1.5)
    S.note('SOUND: static', 1.2)
    S.wait(1.2)
    S.say('ARCHIVAL RECORDING', 'Garden integrity...', gap=0.2, dur=1.9)
    S.wait(1.0)
    S.say('ARCHIVAL RECORDING', '...Unstable.', gap=0.5, dur=1.5)
    S.end(still((0, 0, -15), (0, 0, 0)), fov=38)

    t = S.begin('L3', 'after', 'A final flash shows the silhouette of an enormous Warden in the smoke.', FLASH)
    S.fade(t - 0.02, BLACK, 1.0)
    S.fade(t, WHITE, 0.9)
    S.fade(t + 0.35, WHITE, 0.0)
    S.wait(2.0)
    S.end(push((0, 3, -8), (0, 24, 60), 0.05), fov=50)

    t = S.begin('L4', 'void', 'Cut to black. Title.', SPACE)
    S.card('EDENWARD', 'THE LAST GARDEN', 5.4, at=t + 0.9)
    S.note('MUSIC: resolves into the main theme', 4.0, at=t + 1.0)
    S.wait(7.4)
    S.end(still((0, 0, -15), (0, 0, 0)), fov=38)


def build():
    S = Scene('Cutscene 01: The Last Garden')
    R = {}
    materials(S)
    for make in (set_pages, set_void, set_orbit, set_valley, set_sky, set_camp, set_bastion, set_battle, set_after):
        make(S, R)
    timeline(S, R)
    S.cuts = [
        ('Prologue, then the battle', lambda sh: sh.sid[0] in 'PFGHIJKL'),
        ('Prologue, then the whole original', lambda sh: True),
        ('The original alone', lambda sh: sh.sid[0] != 'P' and sh.sid not in BRIDGE),
        ("The original's short cut", lambda sh: sh.sid[0] != 'P' and sh.sid not in BRIDGE and sh.core),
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
