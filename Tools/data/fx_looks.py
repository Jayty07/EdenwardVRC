#!/usr/bin/env python3
"""Edenward - the library of particle looks (design document, section 18; art style guide, section 9).

A look is a small group of particle systems that plays as one: a muzzle flash, a slash, a burst over a
circle, a field that stays. Tools/data/fx_lines.py picks looks for each stage of each ability and
gives them colours and a size, and Edenward > Build proving ground builds every look as real Unity
particle systems from the table this file bakes (Assets/Edenward/Editor/EwFxLookTable.cs), so the
owner can open any of them in the Inspector afterwards.

How a look is fitted to an ability (its "fit"):

    point    played at a point, its size is the layer's own scale        (flashes, hits, auras)
    radius   drawn for a circle 1 m in radius and scaled to the ability's radius
    lane     drawn 1 m wide and 1 m long, forward from its start, and scaled to the rectangle
    cone     drawn as a wedge 1 m long that is 1 m to each side at its far end, and scaled to the cone
    ring     drawn for a band whose outer edge is at 1 m, and scaled to the outer radius
    beam     drawn 1 m long and 1 m thick along its own forward, from the hand to where it lands

A part is one particle system. tier 0 parts are the few that everyone sees (the "lite" tier of
section 18's budget); tier 1 parts are shown for the player's own abilities.
"""
from collections import OrderedDict

# the textures and their frames, from Tools/fx/make_textures.py
import os
import sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'fx'))
from make_textures import SHEETS          # noqa: E402

DEFAULT = dict(
    tex='mote', blend='add', tint='a', tier=0, space='local', scale='all', render='bill', ground=0,
    loop=0, dur=1.0, n=(0, 0), at=0.0, n2=(0, 0), at2=0.0, rate=0.0,
    life=(0.3, 0.3), speed=(0.0, 0.0), size=(0.1, 0.1), rot=(0.0, 0.0), spin=(0.0, 0.0), grav=0.0,
    shape='point', r=0.0, ang=0.0, thick=1.0, length=0.0, box=(1.0, 1.0, 1.0), spos=(0.0, 0.0, 0.0),
    srot=(0.0, 0.0, 0.0), sscale=(1.0, 1.0, 1.0), wild=0.0, sph=0.0,
    vel=(0.0, 0.0, 0.0), orbit=0.0, radial=0.0, drag=0.0,
    szo='flat', szaxes='xyz', alo='fade', heat=(1.0, 0.0), anim='pick', stretch=(0.0, 0.0),
    pivot=(0.0, 0.0, 0.0), gain=1.0, wide=1.0,
)
BLENDS = ('add', 'cut')
TINTS = ('a', 'b', 'w')
SPACES = ('local', 'world')
SCALES = ('all', 'shape')
RENDERS = ('bill', 'stretch', 'up', 'flat', 'lane', 'fan', 'cross')
SHAPES = ('point', 'sphere', 'hemi', 'cone', 'disc', 'edge', 'box')
SIZE_CURVES = ('flat', 'grow', 'shrink', 'pop', 'swell', 'pulse')
ALPHA_CURVES = ('fade', 'flash', 'inout', 'hold', 'blink')
ANIMS = ('pick', 'play', 'first')
FITS = ('point', 'radius', 'lane', 'cone', 'ring', 'beam')


def pair(v):
    return (float(v), float(v)) if not isinstance(v, (tuple, list)) else (float(v[0]), float(v[1]))


def P(tex, n=0, **kw):
    """One particle system. n is how many it throws at once; rate is how many a second."""
    part = dict(DEFAULT)
    part['tex'] = tex
    part.update(kw)
    part['n'] = tuple(int(x) for x in pair(n))
    part['n2'] = tuple(int(x) for x in pair(part['n2']))
    for k in ('life', 'speed', 'size', 'rot', 'spin'):
        part[k] = pair(part[k])
    if part['render'] in ('flat', 'lane', 'fan'):
        part['ground'] = 1
    if part['shape'] in ('disc', 'edge') and part['srot'] == (0.0, 0.0, 0.0):
        part['srot'] = (-90.0, 0.0, 0.0)          # a circle lies flat on the ground
    return part


# ---- the parts used again and again ---------------------------------------------------------

def sprite(tex, size, life, **kw):
    """One picture that faces the viewer and follows whatever it is fixed to."""
    return P(tex, 1, size=size, life=life, **kw)


def flat(tex, size, life, **kw):
    """One picture lying on the ground. A size of 2 covers a circle 1 m in radius."""
    kw.setdefault('pivot', (0.0, 0.0, 0.0))
    return P(tex, 1, size=size, life=life, render='flat', **kw)


def sparks(n, speed, life, **kw):
    """Chunky pixel sparks that streak the way they fly and stay in the world."""
    base = dict(space='world', render='stretch', stretch=(1.0, 0.05), size=(0.03, 0.06), grav=1.2,
                speed=speed, life=life, heat=(1.0, 0.2), tier=1)
    base.update(kw)
    return P('spark', n, **base)


def motes(n, life, **kw):
    base = dict(space='world', size=(0.04, 0.08), life=life, heat=(0.8, 0.0), alo='inout', tier=1)
    base.update(kw)
    return P('mote', n, **base)


def puffs(n, size, life, **kw):
    """Cel-shaded smoke with an ink line, dithered so it never needs sorting."""
    base = dict(blend='cut', tint='b', space='world', size=size, life=life, rot=(0, 360), spin=(-40, 40),
                szo='grow', alo='hold', heat=(0.6, 0.0), vel=(0.0, 0.5, 0.0), drag=1.5, tier=1)
    base.update(kw)
    return P('smoke', n, **base)


def chips(n, speed, **kw):
    """Debris thrown up and pulled back down."""
    base = dict(blend='cut', tint='b', space='world', size=(0.08, 0.18), life=(0.5, 0.9), speed=speed,
                rot=(0, 360), spin=(-360, 360), grav=2.6, alo='hold', heat=(0.5, 0.2), tier=1)
    base.update(kw)
    return P('shard', n, **base)


LOOKS = OrderedDict()


def LOOK(name, fit, copies, parts, loop=0, front=0):
    """front: on a cone or a rectangle the look sits over the middle of the shape, ahead of the caster,
    and not round the caster's feet."""
    assert name not in LOOKS, name
    assert fit in FITS, fit
    for p in parts:
        p['loop'] = 1 if (loop and p['rate'] > 0) else p['loop']
    LOOKS[name] = dict(fit=fit, copies=copies, parts=parts, loop=loop, front=front)


# =============================================================================================
# at the hand: forward is the way the hand aims
# =============================================================================================

# A weapon attack fires up to six times a second, so it never flashes (section 10's flash cap):
# a spit of sparks and a wisp, nothing bright.
LOOK('muzzle_small', 'point', 4, [
    sparks((3, 4), (6, 11), (0.1, 0.18), shape='cone', ang=10, grav=0.3, tier=0),
    puffs(1, (0.08, 0.14), (0.3, 0.45), speed=(0.3, 0.6), tint='w'),
])
# An ability's shot: the exaggerated comic flash the style guide asks for.
LOOK('muzzle_flash', 'point', 3, [
    sprite('star', (0.42, 0.5), 0.09, rot=(0, 360), szo='pop', alo='flash', anim='pick'),
    sprite('disc', 0.3, 0.07, alo='flash', tint='w'),
    sparks((7, 9), (8, 14), (0.15, 0.3), shape='cone', ang=18, grav=0.6),
    puffs(2, (0.14, 0.24), (0.4, 0.6), speed=(0.5, 1.0), tint='w'),
])
LOOK('muzzle_heavy', 'point', 2, [
    sprite('star', (0.8, 0.95), 0.12, rot=(0, 360), szo='pop', alo='flash'),
    sprite('ring', 0.9, 0.18, szo='swell', alo='flash', tint='b'),
    sprite('lines', 1.1, 0.11, blend='cut', tint='w', rot=(0, 360), szo='swell', alo='hold', tier=1),
    sparks((13, 16), (10, 18), (0.18, 0.36), shape='cone', ang=22, grav=0.8),
    puffs(3, (0.2, 0.34), (0.5, 0.8), speed=(0.6, 1.4), tint='w'),
])
LOOK('muzzle_scatter', 'point', 2, [
    sprite('star', (0.55, 0.7), 0.1, rot=(0, 360), szo='pop', alo='flash'),
    sparks((16, 20), (9, 16), (0.14, 0.28), shape='cone', ang=34, grav=0.5, sscale=(1.0, 0.45, 1.0)),
    puffs(2, (0.16, 0.26), (0.4, 0.6), speed=(0.5, 1.0), tint='w'),
])
LOOK('muzzle_energy', 'point', 3, [
    sprite('disc', 0.36, 0.1, alo='flash'),
    sprite('ring', 0.6, 0.16, szo='swell', alo='flash', tint='b', tier=1),
    motes((6, 8), (0.2, 0.36), shape='sphere', r=0.05, speed=(1.5, 3.5), drag=3.0, alo='fade'),
])
LOOK('muzzle_cannon', 'point', 2, [
    sprite('star', (0.9, 1.05), 0.12, rot=(0, 360), szo='pop', alo='flash'),
    sprite('ringb', 1.0, 0.2, szo='swell', alo='flash', tint='b'),
    sparks((11, 14), (9, 16), (0.2, 0.4), shape='cone', ang=26, grav=0.9),
    puffs(4, (0.28, 0.45), (0.6, 1.0), speed=(0.6, 1.5), tint='w'),
])

# ---- wind-ups: they loop at the hand while a cast fills --------------------------------------
LOOK('wind_orb', 'point', 2, [
    P('disc', rate=9, size=(0.12, 0.2), life=0.24, szo='pulse', alo='inout', heat=(1.0, 0.6)),
    motes(0, (0.22, 0.3), rate=16, space='local', shape='sphere', r=0.34, thick=0.1, radial=-1.3, size=(0.025, 0.045)),
], loop=1)
LOOK('wind_arc', 'point', 2, [
    P('disc', rate=7, size=(0.1, 0.16), life=0.2, szo='pulse', alo='inout', heat=(1.0, 0.6)),
    P('bolt', rate=11, size=(0.22, 0.38), life=(0.06, 0.1), rot=(0, 360), shape='sphere', r=0.1, alo='hold', tier=1, tint='b'),
], loop=1)
LOOK('wind_thread', 'point', 2, [
    P('disc', rate=6, size=(0.08, 0.13), life=0.24, szo='pulse', alo='inout'),
    P('thread', rate=9, size=(0.26, 0.4), life=(0.35, 0.5), rot=(0, 360), spin=(200, 420), shape='sphere', r=0.08,
      alo='inout', anim='play', tier=1, tint='b'),
], loop=1)
LOOK('wind_dark', 'point', 2, [
    P('wisp', rate=7, blend='cut', size=(0.12, 0.2), life=(0.3, 0.42), rot=(0, 360), spin=(-200, 200), shape='sphere', r=0.34,
      thick=0.1, radial=-1.0, szo='shrink', alo='hold'),
    motes(0, (0.25, 0.35), rate=9, space='local', shape='sphere', r=0.3, thick=0.1, radial=-1.0, tint='b'),
], loop=1)
LOOK('wind_grind', 'point', 2, [
    sparks(0, (3, 7), (0.2, 0.38), rate=20, shape='cone', ang=38, grav=1.4, tier=0),
    puffs(0, (0.1, 0.18), (0.35, 0.5), rate=3, speed=(0.2, 0.5), tint='w'),
], loop=1)
LOOK('wind_heat', 'point', 2, [
    P('disc', rate=7, size=(0.09, 0.15), life=0.2, szo='pulse', alo='inout'),
    sparks(0, (1, 2.5), (0.15, 0.3), rate=11, shape='sphere', r=0.06, grav=-0.4, tint='b'),
], loop=1)
# a small glow that stays on a weapon while a toggle is on
LOOK('hand_glow', 'point', 3, [
    P('disc', rate=5, size=(0.07, 0.11), life=0.3, szo='pulse', alo='inout', heat=(0.8, 0.4)),
    motes(0, (0.4, 0.6), rate=5, shape='sphere', r=0.06, speed=(0.1, 0.3), vel=(0.0, 0.4, 0.0), size=(0.02, 0.04), tint='b'),
], loop=1)
# the Mender's emitters, and a held stream: motes and rings pour down a cone 10 m long
LOOK('stream_cone', 'point', 3, [
    motes(0, (0.4, 0.55), rate=22, shape='cone', ang=24, r=0.03, speed=(14, 18), size=(0.05, 0.09), alo='fade', tier=0),
    P('ring', rate=4, space='world', size=(0.25, 0.3), life=0.55, speed=(13, 14), szo='grow', alo='fade', tint='b',
      shape='cone', ang=2, tier=1),
    P('disc', rate=8, size=(0.1, 0.16), life=0.16, szo='pulse', alo='inout', tier=1),
], loop=1)

# =============================================================================================
# from the hand to where it lands: forward runs along the shot, 1 m long
# =============================================================================================

LOOK('tracer', 'beam', 4, [
    P('streak', 1, render='cross', size=1.0, life=0.07, alo='flash'),
    sparks((3, 4), (0.5, 2.0), (0.12, 0.22), space='world', scale='shape', shape='box', box=(0.4, 0.4, 0.8),
           spos=(0.0, 0.0, 0.55), wild=1.0, grav=0.4, tint='b'),
])
LOOK('beam', 'beam', 3, [
    P('beam', 1, render='cross', size=1.0, life=0.22, szo='shrink', szaxes='xy', alo='flash'),
    P('beam', 1, render='cross', size=1.0, wide=2.2, life=0.3, szo='shrink', szaxes='xy', alo='fade', tint='b', heat=(0.3, 0.0), tier=1, gain=0.5),
    motes((10, 12), (0.3, 0.5), scale='shape', shape='box', box=(0.6, 0.6, 0.94), spos=(0.0, 0.0, 0.5), speed=(0.2, 0.8),
          wild=1.0, tint='b'),
])
LOOK('bolt_line', 'beam', 3, [
    P('bolt', 1, render='cross', size=1.0, life=0.18, alo='blink', anim='play'),
    P('bolt', 1, render='cross', size=1.0, wide=1.9, life=0.1, at=0.05, alo='hold', anim='pick', tint='b', tier=1, gain=0.7),
    sparks((7, 9), (1, 4), (0.15, 0.3), scale='shape', shape='box', box=(0.5, 0.5, 0.94), spos=(0.0, 0.0, 0.5), wild=1.0,
           grav=0.6, tint='b'),
])
LOOK('thread_line', 'beam', 3, [
    P('thread', 1, render='cross', size=1.0, life=0.3, alo='flash', anim='play'),
    P('thread', 1, render='cross', size=1.0, wide=1.8, life=0.45, alo='fade', anim='play', tint='b', heat=(0.4, 0.0), tier=1, gain=0.6),
    motes((8, 10), (0.4, 0.7), scale='shape', shape='box', box=(0.5, 0.5, 0.94), spos=(0.0, 0.0, 0.5), speed=(0.1, 0.5),
          wild=1.0, tint='b'),
])
# a dash or a blink leaves its path behind for a moment
LOOK('dash_trail', 'beam', 3, [
    P('beam', 1, render='cross', size=1.0, life=0.26, szo='shrink', szaxes='xy', alo='fade', heat=(0.5, 0.0), gain=0.7),
    P('chev', (5, 6), scale='shape', space='world', size=(0.16, 0.24), life=(0.25, 0.4), shape='box', box=(0.3, 0.3, 0.9),
      spos=(0.0, 0.0, 0.5), alo='fade', tint='b', tier=1),
    motes((9, 11), (0.3, 0.5), scale='shape', shape='box', box=(0.8, 0.8, 0.94), spos=(0.0, 0.0, 0.5), tint='b'),
])

# =============================================================================================
# melee
# =============================================================================================

# the sharp graphic sword trail: a crescent over the swing's reach
LOOK('slash_arc', 'radius', 4, [
    flat('slash', 2.0, 0.16, blend='cut', szo='swell', alo='hold'),
    flat('slash', 2.15, 0.2, at=0.03, szo='swell', alo='fade', tint='b', heat=(0.5, 0.0), tier=1, gain=0.6),
    sparks((9, 12), (3, 7), (0.18, 0.34), scale='shape', shape='cone', ang=50, r=0.1, length=0.0, spos=(0.0, 0.0, 0.7),
           sscale=(1.0, 0.25, 1.0), grav=1.0, tint='b'),
])
LOOK('slash_spin', 'radius', 2, [
    flat('slashring', 2.0, 0.22, blend='cut', szo='swell', alo='hold'),
    flat('ring', 2.1, 0.2, szo='swell', alo='flash', tint='b'),
    sparks((14, 18), (3, 6), (0.2, 0.36), scale='shape', shape='edge', r=0.92, grav=1.0, tint='b'),
])
LOOK('slash_line', 'lane', 3, [
    P('streak', 1, render='lane', blend='cut', size=1.0, life=0.14, alo='hold'),
    P('beam', 1, render='lane', size=1.0, wide=1.5, life=0.2, szo='shrink', szaxes='xy', alo='fade', tint='b', heat=(0.4, 0.0), tier=1, gain=0.5),
    sparks((8, 10), (2, 5), (0.18, 0.32), scale='shape', shape='box', box=(0.8, 0.2, 0.9), spos=(0.0, 0.3, 0.5), wild=1.0,
           grav=1.2, tint='b'),
])
LOOK('claw_swipe', 'radius', 4, [
    flat('claw', 1.9, 0.14, blend='cut', szo='swell', alo='hold'),
    flat('claw', 2.05, 0.18, at=0.04, szo='swell', alo='fade', tint='b', heat=(0.6, 0.0), tier=1, gain=0.7),
    P('wisp', (3, 4), blend='cut', scale='shape', space='world', size=(0.14, 0.24), life=(0.3, 0.5), rot=(0, 360),
      spin=(-200, 200), shape='disc', r=0.7, vel=(0.0, 0.8, 0.0), szo='shrink', alo='hold', tint='b', tier=1),
], front=1)
# a mark on the ground: never red or orange, and it fades (section 18's danger rule)
LOOK('ground_crack', 'lane', 2, [
    P('crack', 1, render='lane', blend='cut', size=1.0, life=1.6, alo='hold', tint='b', heat=(0.3, 0.0)),
    chips((10, 13), (2, 5), scale='shape', shape='box', box=(0.7, 0.1, 0.9), spos=(0.0, 0.1, 0.5), vel=(0.0, 2.0, 0.0)),
    puffs(4, (0.3, 0.5), (0.6, 1.0), scale='shape', shape='box', box=(0.8, 0.1, 0.9), spos=(0.0, 0.2, 0.5), tint='w'),
])

# =============================================================================================
# on the target
# =============================================================================================

LOOK('hit_spark', 'point', 6, [
    sprite('star', (0.42, 0.55), 0.1, blend='cut', rot=(0, 360), szo='pop', alo='hold'),
    sparks((5, 7), (3, 7), (0.2, 0.35), shape='sphere', r=0.05, grav=1.6, tint='b'),
])
LOOK('hit_energy', 'point', 5, [
    sprite('ring', 0.7, 0.18, szo='swell', alo='flash'),
    sprite('disc', 0.3, 0.08, alo='flash', tint='w'),
    P('bolt', 3, size=(0.3, 0.5), life=(0.08, 0.12), rot=(0, 360), shape='sphere', r=0.18, alo='hold', tint='b', tier=1),
])
LOOK('hit_slash', 'point', 5, [
    sprite('slash', (0.6, 0.8), 0.12, blend='cut', rot=(0, 360), szo='swell', alo='hold'),
    sparks((4, 6), (3, 6), (0.18, 0.3), shape='sphere', r=0.05, grav=1.6, tint='b'),
])
LOOK('hit_heavy', 'point', 3, [
    sprite('star', (0.85, 1.0), 0.13, blend='cut', rot=(0, 360), szo='pop', alo='hold'),
    sprite('lines', 1.3, 0.14, blend='cut', tint='w', rot=(0, 360), szo='swell', alo='hold'),
    sprite('ringb', 1.2, 0.22, szo='swell', alo='flash', tint='b', tier=1),
    sparks((11, 13), (4, 9), (0.25, 0.45), shape='sphere', r=0.06, grav=1.8, tint='b'),
    chips(5, (2, 5), shape='sphere', r=0.1, size=(0.06, 0.12)),
])
# a heal reads as a heal: green, rising, plus signs, nothing sharp
LOOK('hit_heal', 'point', 6, [
    P('plus', 3, blend='cut', size=(0.11, 0.17), life=(0.6, 0.9), shape='sphere', r=0.3, vel=(0.0, 0.9, 0.0), alo='hold'),
    sprite('ring', 0.8, 0.3, szo='swell', alo='fade', tint='b', tier=1),
    motes((5, 7), (0.5, 0.8), shape='sphere', r=0.35, vel=(0.0, 0.7, 0.0), tint='b'),
])
LOOK('hit_thread', 'point', 4, [
    P('thread', 2, size=(0.4, 0.6), life=0.16, rot=(0, 360), alo='flash', anim='pick'),
    motes((5, 6), (0.3, 0.5), shape='sphere', r=0.05, speed=(1, 2.5), drag=2.5, tint='b'),
])
LOOK('hit_dark', 'point', 5, [
    sprite('claw', (0.55, 0.7), 0.12, blend='cut', rot=(0, 360), szo='swell', alo='hold'),
    P('wisp', (3, 4), blend='cut', space='world', size=(0.12, 0.2), life=(0.3, 0.5), rot=(0, 360), spin=(-200, 200),
      shape='sphere', r=0.15, speed=(0.5, 1.2), szo='shrink', alo='hold', tint='b', tier=1),
])
LOOK('hit_shock', 'point', 5, [
    P('bolt', 2, size=(0.35, 0.55), life=(0.07, 0.11), rot=(0, 360), shape='sphere', r=0.12, alo='hold'),
    sprite('disc', 0.26, 0.07, alo='flash', tint='w'),
    sparks((5, 6), (2, 5), (0.15, 0.28), shape='sphere', r=0.05, grav=0.8, tint='b'),
])
# an interrupt lands: a violet ring that breaks, as control is violet everywhere else
LOOK('shatter', 'point', 3, [
    sprite('ringb', 1.0, 0.2, szo='swell', alo='flash'),
    chips(6, (2, 5), shape='sphere', r=0.2, size=(0.07, 0.13), tint='a', tier=0),
    sprite('lines', 1.1, 0.12, blend='cut', tint='w', rot=(0, 360), szo='swell', alo='hold', tier=1),
    P('bolt', 3, size=(0.3, 0.5), life=0.1, rot=(0, 360), shape='sphere', r=0.2, alo='hold', tint='b', tier=1),
])
LOOK('mark_tag', 'point', 3, [
    sprite('reticle', 0.9, 0.4, szo='shrink', alo='inout'),
    sprite('ring', 1.2, 0.3, szo='shrink', alo='inout', tint='b', tier=1),
])
LOOK('flare', 'point', 2, [
    sprite('star', (1.0, 1.2), 0.2, rot=(0, 360), szo='pop', alo='flash'),
    sprite('lines', 1.5, 0.16, blend='cut', tint='w', rot=(0, 360), szo='swell', alo='hold'),
    sparks((9, 11), (2, 6), (0.4, 0.7), shape='sphere', r=0.1, grav=-0.5, tint='b'),
    P('disc', 2, size=0.5, life=0.3, at=0.1, szo='pulse', alo='inout', tint='b', tier=1),
])
# resource taken in: motes fall into the hand and it pops
LOOK('gather', 'point', 3, [
    motes((5, 6), 0.2, space='local', shape='sphere', r=0.5, thick=0.05, radial=-2.5, size=(0.03, 0.05), alo='hold', tier=0),
    P('disc', 1, at=0.18, size=0.26, life=0.1, alo='flash', tint='w'),
    sprite('ring', 0.9, 0.2, szo='shrink', alo='inout', tint='b', tier=1),
])

# =============================================================================================
# over the ground, fitted to the ability's shape
# =============================================================================================

LOOK('burst_circle', 'radius', 3, [
    flat('ringb', 2.1, 0.3, szo='swell', alo='flash'),
    flat('disc', 1.5, 0.1, alo='flash', tint='w', gain=0.6),
    sparks((14, 18), (2, 5), (0.25, 0.45), scale='shape', shape='disc', r=0.85, grav=1.4, vel=(0.0, 2.5, 0.0), tint='b'),
    chips((7, 9), (2, 4.5), scale='shape', shape='disc', r=0.8, vel=(0.0, 3.0, 0.0)),
    puffs(4, (0.3, 0.5), (0.6, 1.0), scale='shape', shape='edge', r=0.9, tint='w'),
])
LOOK('burst_energy', 'radius', 3, [
    flat('ring', 2.1, 0.28, szo='swell', alo='flash'),
    flat('disc', 1.6, 0.1, alo='flash', tint='w', gain=0.6),
    P('bolt', (7, 9), scale='shape', space='world', size=(0.5, 0.9), life=(0.09, 0.14), rot=(0, 360), shape='disc', r=0.9,
      spos=(0.0, 0.4, 0.0), alo='hold', tint='b', tier=1),
    motes((12, 15), (0.4, 0.7), scale='shape', shape='disc', r=0.9, vel=(0.0, 1.8, 0.0)),
])
LOOK('burst_heal', 'radius', 3, [
    flat('ring', 2.05, 0.45, szo='swell', alo='fade'),
    P('plus', 4, blend='cut', scale='shape', space='world', size=(0.14, 0.2), life=(0.7, 1.0), shape='disc', r=0.8,
      vel=(0.0, 1.0, 0.0), alo='hold'),
    P('petal', (9, 11), blend='cut', scale='shape', space='world', size=(0.1, 0.16), life=(0.8, 1.2), rot=(0, 360),
      spin=(-180, 180), shape='disc', r=0.9, vel=(0.0, 0.9, 0.0), orbit=0.8, alo='hold', tint='b', tier=1),
    motes((11, 13), (0.6, 1.0), scale='shape', shape='disc', r=0.9, vel=(0.0, 1.2, 0.0), tint='b'),
])
# a quiet pulse for a field that ticks: a ring and little else, so six of them a field do not flash
LOOK('pulse_soft', 'radius', 4, [
    flat('ring', 2.05, 0.5, szo='swell', alo='fade', heat=(0.4, 0.0), gain=0.7),
    motes((6, 8), (0.5, 0.8), scale='shape', shape='disc', r=0.9, vel=(0.0, 1.0, 0.0), tint='b'),
])
LOOK('burst_cone', 'cone', 3, [
    P('wedge', 1, render='fan', size=1.0, life=0.18, szo='swell', alo='flash'),
    sparks((16, 20), (2, 6), (0.2, 0.4), scale='shape', shape='cone', ang=44, r=0.02, length=0.9, sscale=(1.0, 0.12, 1.0),
           grav=0.8, tint='b'),
    puffs(3, (0.25, 0.4), (0.5, 0.8), scale='shape', shape='box', box=(0.9, 0.05, 0.3), spos=(0.0, 0.2, 0.75), tint='w'),
])
LOOK('burst_lane', 'lane', 3, [
    P('beam', 1, render='lane', size=1.0, life=0.2, szo='shrink', szaxes='xy', alo='flash'),
    sparks((14, 18), (2, 5), (0.22, 0.4), scale='shape', shape='box', box=(0.9, 0.1, 0.94), spos=(0.0, 0.15, 0.5), wild=1.0,
           grav=1.0, vel=(0.0, 2.0, 0.0), tint='b'),
    chips((5, 7), (2, 4), scale='shape', shape='box', box=(0.8, 0.1, 0.9), spos=(0.0, 0.1, 0.5), vel=(0.0, 2.5, 0.0)),
    puffs(3, (0.3, 0.45), (0.5, 0.9), scale='shape', shape='box', box=(0.9, 0.1, 0.9), spos=(0.0, 0.2, 0.5), tint='w'),
])
LOOK('burst_ring', 'ring', 2, [
    flat('band', 2.0, 0.32, szo='swell', alo='flash'),
    sparks((14, 18), (2, 5), (0.25, 0.4), scale='shape', shape='edge', r=0.75, grav=1.0, vel=(0.0, 2.0, 0.0), tint='b'),
    motes((10, 12), (0.4, 0.7), scale='shape', shape='disc', r=0.95, thick=0.5, vel=(0.0, 1.2, 0.0), tint='b'),
])
LOOK('explosion', 'radius', 3, [
    sprite('star', 2.6, 0.14, scale='shape', rot=(0, 360), szo='pop', alo='flash', pivot=(0.0, 0.25, 0.0)),
    flat('ringb', 2.1, 0.32, szo='swell', alo='flash', tint='b'),
    puffs(6, (0.4, 0.7), (0.7, 1.2), scale='shape', shape='disc', r=0.6, vel=(0.0, 1.4, 0.0), tint='w'),
    chips((9, 11), (3, 6), scale='shape', shape='disc', r=0.5, vel=(0.0, 3.5, 0.0)),
    sparks((12, 15), (3, 8), (0.25, 0.5), scale='shape', shape='disc', r=0.4, vel=(0.0, 3.0, 0.0), grav=1.6, tint='b'),
])
# something falls on the spot: a column of light for an instant, and streaks coming down
LOOK('strike_down', 'radius', 3, [
    P('pillar', 1, render='up', scale='shape', size=5.0, life=0.14, alo='flash', pivot=(0.0, 0.5, 0.0), gain=0.8),
    sparks((3, 4), (38, 50), 0.12, scale='shape', shape='cone', ang=0, r=0.5, spos=(0.0, 5.5, 0.0), srot=(90.0, 0.0, 0.0),
           size=(0.08, 0.12), grav=0.0, stretch=(2.0, 0.08), tint='b'),
])
# the big cooldowns: three rings, a column and a rain of embers
LOOK('nova', 'radius', 2, [
    flat('ringb', 2.1, 0.5, szo='swell', alo='flash'),
    flat('ring', 2.1, 0.5, at=0.12, szo='swell', alo='flash', tint='b'),
    P('pillar', 1, render='up', scale='shape', size=7.0, life=0.4, alo='flash', pivot=(0.0, 0.5, 0.0), gain=0.8),
    flat('ring', 2.1, 0.5, at=0.24, szo='swell', alo='fade', tint='w', tier=1),
    motes((22, 26), (0.6, 1.1), scale='shape', shape='disc', r=0.95, vel=(0.0, 1.6, 0.0)),
    sparks((18, 22), (3, 7), (0.3, 0.5), scale='shape', shape='edge', r=0.6, vel=(0.0, 2.0, 0.0), grav=1.2, tint='b'),
])

# ---- fields: they loop over a shape while it stays -------------------------------------------
LOOK('field_heal', 'radius', 3, [
    P('rune', rate=1.0, render='flat', ground=1, size=2.0, life=1.25, szo='flat', alo='inout', heat=(0.3, 0.1), gain=0.6),
    P('plus', rate=3, blend='cut', scale='shape', space='world', size=(0.12, 0.18), life=(0.8, 1.1), shape='disc', r=0.85,
      vel=(0.0, 0.9, 0.0), alo='hold'),
    motes(0, (0.7, 1.1), rate=8, scale='shape', shape='disc', r=0.9, vel=(0.0, 0.9, 0.0), tint='b'),
    P('petal', rate=3, blend='cut', scale='shape', space='world', size=(0.09, 0.14), life=(0.9, 1.3), rot=(0, 360),
      spin=(-160, 160), shape='disc', r=0.9, vel=(0.0, 0.7, 0.0), orbit=0.6, alo='hold', tint='b', tier=1),
], loop=1)
LOOK('field_harm', 'radius', 3, [
    P('web', rate=1.0, render='flat', ground=1, size=2.0, life=1.25, alo='inout', heat=(0.3, 0.1), gain=0.55),
    P('bolt', rate=4, scale='shape', space='world', size=(0.5, 0.8), life=(0.08, 0.12), rot=(0, 360), shape='disc', r=0.85,
      spos=(0.0, 0.4, 0.0), alo='hold', tint='b'),
    motes(0, (0.5, 0.9), rate=8, scale='shape', shape='disc', r=0.9, vel=(0.0, 1.2, 0.0)),
    sparks(0, (1, 3), (0.2, 0.4), rate=6, scale='shape', shape='disc', r=0.9, vel=(0.0, 1.5, 0.0), grav=0.8, tint='b'),
], loop=1)
LOOK('field_lane', 'lane', 3, [
    P('beam', rate=1.2, render='lane', size=1.0, life=1.0, alo='inout', heat=(0.3, 0.1), gain=0.45),
    motes(0, (0.6, 1.0), rate=9, scale='shape', shape='box', box=(0.9, 0.05, 0.96), spos=(0.0, 0.1, 0.5), vel=(0.0, 1.0, 0.0), tier=0),
    P('thread', rate=3, scale='shape', space='world', size=(0.5, 0.8), life=(0.4, 0.6), shape='box', box=(0.8, 0.05, 0.9),
      spos=(0.0, 0.5, 0.5), alo='inout', anim='play', tint='b', tier=1),
], loop=1)
LOOK('field_ring', 'ring', 2, [
    P('band', rate=1.0, render='flat', ground=1, size=2.0, life=1.25, alo='inout', heat=(0.3, 0.1), gain=0.5),
    motes(0, (0.6, 1.0), rate=10, scale='shape', shape='disc', r=0.97, thick=0.5, vel=(0.0, 0.8, 0.0), tint='b'),
], loop=1)
# shots rain into a circle while a storm lasts
LOOK('field_storm', 'radius', 2, [
    sparks(0, (30, 40), 0.14, rate=22, scale='shape', shape='cone', ang=0, r=0.9, spos=(0.0, 4.5, 0.0), srot=(90.0, 0.0, 0.0),
           size=(0.06, 0.09), grav=0.0, stretch=(2.0, 0.07), tier=0),
    sparks(0, (2, 4), (0.15, 0.3), rate=14, scale='shape', shape='disc', r=0.9, vel=(0.0, 2.0, 0.0), grav=1.5, tint='b'),
], loop=1)

# ---- on the caster: they loop while a buff lasts ---------------------------------------------
LOOK('aura_guard', 'point', 3, [
    P('hex', rate=1.0, size=2.3, life=1.15, alo='inout', heat=(0.2, 0.1), pivot=(0.0, 0.45, 0.0), gain=0.45),
    P('ring', rate=1.0, render='flat', ground=1, size=1.5, life=1.15, alo='inout', heat=(0.3, 0.1), gain=0.6),
    motes(0, (0.8, 1.1), rate=6, space='local', shape='edge', r=0.8, spos=(0.0, 0.3, 0.0), orbit=2.2, vel=(0.0, 0.8, 0.0), tint='b'),
], loop=1)
LOOK('aura_power', 'point', 3, [
    P('ring', rate=1.5, render='flat', ground=1, size=1.9, life=0.7, szo='swell', alo='fade', heat=(0.5, 0.0), gain=0.7),
    sparks(0, (0.02, 0.05), (0.4, 0.55), rate=9, space='local', shape='edge', r=0.5, grav=0.0,
           vel=(0.0, 3.0, 0.0), stretch=(2.0, 0.1), tier=0),
    motes(0, (0.5, 0.8), rate=10, space='local', shape='disc', r=0.6, vel=(0.0, 1.6, 0.0), tint='b'),
], loop=1)
LOOK('aura_stance', 'point', 3, [
    P('ringb', rate=0.8, render='flat', ground=1, size=1.7, life=1.3, alo='inout', heat=(0.3, 0.1), gain=0.6),
    sparks(0, (0.02, 0.05), (0.5, 0.8), rate=5, space='local', shape='edge', r=0.7, spos=(0.0, 0.15, 0.0), orbit=3.0, grav=0.0, tint='b'),
], loop=1)
LOOK('aura_haste', 'point', 3, [
    P('chev', rate=6, space='local', size=(0.14, 0.2), life=(0.4, 0.55), shape='edge', r=0.45, vel=(0.0, 2.2, 0.0), alo='inout'),
    sparks(0, (0.02, 0.05), (0.3, 0.45), rate=8, space='local', shape='edge', r=0.5, grav=0.0, vel=(0.0, 3.5, 0.0),
           stretch=(2.0, 0.1), tint='b'),
], loop=1)
LOOK('aura_stealth', 'point', 3, [
    P('wisp', rate=5, blend='cut', space='world', size=(0.16, 0.26), life=(0.6, 0.9), rot=(0, 360), spin=(-120, 120),
      shape='sphere', r=0.45, spos=(0.0, 0.9, 0.0), vel=(0.0, 0.4, 0.0), szo='shrink', alo='hold'),
    motes(0, (0.6, 0.9), rate=4, shape='sphere', r=0.5, spos=(0.0, 0.9, 0.0), tint='b'),
], loop=1)

# ---- movement and the rest -------------------------------------------------------------------
LOOK('blink_pop', 'point', 4, [
    sprite('ring', 1.4, 0.22, szo='swell', alo='flash', pivot=(0.0, 0.0, 0.0)),
    sprite('disc', 0.6, 0.08, alo='flash', tint='w', gain=0.7),
    motes((11, 13), (0.3, 0.5), shape='sphere', r=0.2, speed=(1.5, 3.5), drag=3.0, tint='b'),
    sprite('lines', 1.3, 0.12, blend='cut', tint='w', rot=(0, 360), szo='swell', alo='hold', tier=1),
])
# jets are blue and white: orange on the ground belongs to enemies
LOOK('jet_burst', 'point', 2, [
    P('flame', 4, size=(0.3, 0.5), life=(0.2, 0.3), rot=(170, 190), shape='cone', ang=12, srot=(90.0, 0.0, 0.0),
      speed=(3, 6), szo='shrink', alo='fade', anim='pick'),
    puffs(4, (0.3, 0.5), (0.6, 0.9), shape='sphere', r=0.3, tint='w'),
    sparks((7, 9), (3, 7), (0.2, 0.4), shape='cone', ang=30, srot=(90.0, 0.0, 0.0), grav=0.5, tint='b'),
])
LOOK('smoke_bomb', 'point', 2, [
    puffs(5, (0.5, 0.9), (0.9, 1.3), shape='sphere', r=0.4, speed=(0.5, 1.2), tint='a', tier=0),
    puffs(6, (0.4, 0.7), (0.8, 1.2), shape='sphere', r=0.6, speed=(0.3, 0.9), tint='b'),
    P('wisp', 6, blend='cut', space='world', size=(0.18, 0.3), life=(0.6, 1.0), rot=(0, 360), spin=(-160, 160),
      shape='sphere', r=0.5, speed=(0.4, 1.0), szo='shrink', alo='hold', tint='b', tier=1),
])
LOOK('summon_pop', 'point', 3, [
    P('pillar', 1, render='up', size=1.8, life=0.25, szo='shrink', szaxes='xy', alo='flash', pivot=(0.0, 0.5, 0.0)),
    sprite('ring', 1.0, 0.2, szo='swell', alo='flash', tint='b'),
    P('cog', (5, 6), blend='cut', space='world', size=(0.08, 0.13), life=(0.5, 0.8), rot=(0, 360), spin=(-400, 400),
      shape='sphere', r=0.1, speed=(2, 4), grav=1.8, alo='hold', tint='b', tier=1),
    sparks((7, 9), (2, 5), (0.2, 0.36), shape='sphere', r=0.1, grav=1.0, tint='b'),
])


# ---- movement (EwMotion): the class jumps, the slide and landings -----------------------------
# a kick off the air: a ring under the feet and a spit of sparks downward
LOOK('boot_pop', 'point', 4, [
    flat('ring', 1.1, 0.2, szo='swell', alo='flash'),
    sparks((6, 8), (2, 5), (0.15, 0.3), shape='cone', ang=35, srot=(90.0, 0.0, 0.0), grav=0.6, tint='b'),
    motes((6, 8), (0.25, 0.4), shape='disc', r=0.25, speed=(1.0, 2.0), drag=3.0, tint='b'),
])
# jets under the feet while they burn, thrown into the world so they trail behind
LOOK('jet_trail', 'point', 3, [
    P('flame', rate=14, space='world', size=(0.22, 0.36), life=(0.14, 0.24), rot=(170, 190), shape='cone', ang=10,
      srot=(90.0, 0.0, 0.0), speed=(4, 7), szo='shrink', alo='fade'),
    puffs(0, (0.25, 0.4), (0.5, 0.8), rate=6, shape='sphere', r=0.15, vel=(0.0, -0.4, 0.0), tint='w'),
    sparks(0, (3, 6), (0.2, 0.35), rate=10, shape='cone', ang=25, srot=(90.0, 0.0, 0.0), grav=0.6, tint='b'),
], loop=1)
# a glide or a pull leaves a soft trail of motes and petals
LOOK('glide_trail', 'point', 3, [
    motes(0, (0.6, 0.9), rate=10, tier=0, shape='sphere', r=0.3, spos=(0.0, 0.7, 0.0)),
    P('petal', rate=6, space='world', size=(0.08, 0.14), life=(0.6, 1.0), rot=(0, 360), spin=(-180, 180),
      shape='edge', r=0.5, spos=(0.0, 0.3, 0.0), vel=(0.0, -0.3, 0.0), alo='inout', tint='b', tier=1),
    P('streak', rate=8, space='world', render='stretch', stretch=(1.5, 0.0), size=(0.04, 0.06), life=(0.2, 0.3),
      shape='sphere', r=0.5, spos=(0.0, 0.9, 0.0), vel=(0.0, 0.0, -0.5), alo='fade', tint='w', tier=1, gain=0.5),
], loop=1)
# a slide kicks up dust and grit behind it
LOOK('slide_dust', 'point', 3, [
    puffs(0, (0.25, 0.4), (0.4, 0.6), rate=12, tier=0, shape='disc', r=0.25, vel=(0.0, 0.6, 0.0), tint='a'),
    sparks(0, (1, 3), (0.15, 0.3), rate=14, shape='disc', r=0.2, grav=1.5, vel=(0.0, 1.5, 0.0), tint='b'),
], loop=1)
# dust thrown out round the feet when they land; bigger for a harder landing
LOOK('land_dust', 'point', 4, [
    flat('ring', 1.6, 0.25, szo='swell', alo='fade'),
    puffs(6, (0.25, 0.4), (0.4, 0.7), shape='edge', r=0.35, speed=(1.5, 2.5), drag=3.0),
    chips((3, 4), (2, 3), shape='edge', r=0.3, size=(0.05, 0.1)),
])
# the Vanguard's slam: a shockwave, a cracked floor and debris
LOOK('slam_wave', 'point', 2, [
    flat('ringb', 4.0, 0.35, szo='swell', alo='fade'),
    sprite('disc', 1.4, 0.1, alo='flash', tint='w', gain=0.8),
    flat('crack', 3.0, 0.9, blend='cut', alo='hold', tint='b', tier=1),
    chips(8, (3, 6), shape='edge', r=0.6),
    puffs(8, (0.4, 0.7), (0.6, 1.0), shape='edge', r=0.8, speed=(2, 4), drag=2.5),
    sparks((10, 12), (4, 8), (0.2, 0.4), shape='hemi', r=0.3, grav=1.4, tint='b'),
])


def particle_counts(look):
    """The most particles a look can have alive at once: (lite, full)."""
    lite = 0.0
    full = 0.0
    for p in look['parts']:
        most = p['n'][1] + p['n2'][1] + p['rate'] * p['life'][1]
        if p['tier'] == 0:
            lite += most
        full += most
    return lite, full


def check():
    for name, look in LOOKS.items():
        assert look['copies'] >= 1 and len(look['parts']) <= 6, name
        assert any(p['tier'] == 0 for p in look['parts']), name + ': nothing for the lite tier'
        tiers = [p['tier'] for p in look['parts']]
        assert tiers == sorted(tiers), name + ': tier 0 parts come first'
        for p in look['parts']:
            assert p['tex'] in SHEETS, (name, p['tex'])
            assert p['blend'] in BLENDS and p['tint'] in TINTS and p['space'] in SPACES and p['scale'] in SCALES, name
            assert p['render'] in RENDERS and p['shape'] in SHAPES, name
            assert p['szo'] in SIZE_CURVES and p['alo'] in ALPHA_CURVES and p['anim'] in ANIMS, name
            assert p['n'][1] > 0 or p['rate'] > 0, name + ': a part that never emits'
            assert not (p['rate'] > 0 and not look['loop']), name + ': a rate needs a looping look'
            assert not (look['loop'] and p['rate'] <= 0), name + ': every part of a looping look needs a rate'
            assert p['life'][0] > 0 and p['life'][0] <= p['life'][1], name
            if p['render'] in ('lane', 'fan', 'cross'):
                assert p['space'] == 'local' and p['scale'] == 'all', name + ': a stretched mesh rides the transform'
            if look['fit'] != 'point' and p['render'] in ('bill', 'stretch', 'up'):
                assert p['scale'] == 'shape', name + ': a picture that faces the viewer keeps its own size under an uneven scale'
            if p['wide'] != 1.0:
                assert p['render'] in ('lane', 'cross'), name
        lite, full = particle_counts(look)
        assert lite <= 40 and full <= 80, (name, lite, full)


check()

if __name__ == '__main__':
    systems = 0
    for name, look in LOOKS.items():
        lite, full = particle_counts(look)
        systems += look['copies'] * len(look['parts'])
        print('%-16s %-7s x%d  parts %d  particles %3d lite, %3d full' % (name, look['fit'], look['copies'], len(look['parts']), lite, full))
    print(len(LOOKS), 'looks,', systems, 'particle systems in the pool')
