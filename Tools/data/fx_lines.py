#!/usr/bin/env python3
"""Edenward - what every ability looks and sounds like (design document, sections 18 and 20).

Each ability has up to six stages, and each stage is a few layers (a look from fx_looks.py, where
it plays, two colours and a size) and a few sound cues:

    wind    while a cast fills or a hold charges: at the hand, looping, with a rising sound
    fire    the moment it is let go: the flash at the hand, the launch sound
    land    where it lands: the shot's path, the burst over its shape
    pulse   each later pulse of an ability that lands more than once (the same as land if not given)
    hit     on each target it strikes: the hit confirm, which only its caster sees and hears
    hold    what stays: a field over the shape, an aura on the caster, a stream from the hand

Rules these follow, from the design document:
  - Colour says what an ability does, as its icon does: damage in the class's own colour or rose,
    healing green, protection ice blue, control violet, the resource gold, movement cream.
  - Nothing an ability leaves on the ground is red or orange: those are the enemy's (sections 6, 18).
  - The weapon attack never flashes: it fires too often (section 10's flash cap).
  - Section 18's budget: 150 particles for the player's own ability, 60 for a party member's,
    20 for anyone else's. bake_fx.py checks every ability against it.

Run:  python3 Tools/data/fx_lines.py     lists every ability's layers and particle counts
"""
import csv
import os
from collections import OrderedDict

from fx_looks import LOOKS, particle_counts

HERE = os.path.dirname(__file__)
DATA = os.path.join(HERE, '..', '..', 'Data')

PALETTE = [
    ('white', (1.0, 1.0, 1.0)), ('gold', (1.0, 0.77, 0.18)), ('amber', (1.0, 0.84, 0.42)), ('steel', (0.8, 0.9, 1.0)),
    ('rose', (1.0, 0.42, 0.6)), ('aqua', (0.38, 0.92, 0.86)), ('green', (0.42, 0.95, 0.48)), ('violet', (0.72, 0.52, 1.0)),
    ('indigo', (0.3, 0.24, 0.62)), ('ice', (0.6, 0.86, 1.0)), ('cream', (0.96, 0.9, 0.76)), ('volt', (1.0, 0.93, 0.36)),
    ('sky', (0.4, 0.76, 1.0)), ('grey', (0.6, 0.6, 0.66)), ('red', (1.0, 0.25, 0.15)), ('orange', (1.0, 0.5, 0.1)),
    ('mint', (0.66, 1.0, 0.82)), ('ink', (0.12, 0.1, 0.16)),
]
for _i, (_name, _rgb) in enumerate(PALETTE):
    globals()[_name.upper()] = _i

STAGES = ('wind', 'fire', 'land', 'pulse', 'hit', 'hold')
# where a layer or a sound plays
ANCHORS = ('hand', 'self', 'chest', 'shape', 'beam', 'target', 'end', 'from', 'path')
H, S, C, G, B, T, E, F, PA = ANCHORS


def L(look, anchor, a, b=WHITE, s=1.0, d=0.0):
    """A layer: a look, where it plays, its two colours, its size and how long after the stage starts."""
    assert look in LOOKS, look
    assert anchor in ANCHORS, anchor
    fit = LOOKS[look]['fit']
    if fit == 'beam':
        assert anchor in (B, PA), look + ' runs from the hand to where it lands'
    elif fit in ('radius', 'lane', 'cone', 'ring'):
        assert anchor in (G, S, E, F), look + ' is fitted to a shape on the ground'
    else:
        assert anchor not in (B, PA), look + ' plays at a point'
    return dict(look=look, anchor=anchor, a=a, b=b, scale=float(s), delay=float(d))


def Q(spec, anchor=H, vol=0.8, jitter=0.04, delay=0.0, loop=0, name=None):
    """A sound cue: what to synthesise (or the name of a shared clip), where it plays and how loud."""
    assert anchor in (H, S, G, T, E, F, C), anchor
    return dict(spec=spec, anchor=anchor, vol=float(vol), jitter=float(jitter), delay=float(delay), loop=int(loop), name=name)


def X(*layers):
    """A sound as layers of generators from Tools/fx/make_sounds.py: (name, settings, gain, delay)."""
    out = []
    for layer in layers:
        name, settings = layer[0], layer[1]
        gain = layer[2] if len(layer) > 2 else 1.0
        delay = layer[3] if len(layer) > 3 else 0.0
        out.append((name, dict(settings), float(gain), float(delay)))
    return out


# clips more than one ability plays: the hit confirms, one a class, and a few common cues
SHARED = OrderedDict()
SHARED['hit_gunslinger'] = X(('thud', dict(weight=0.45, f=170)), ('shot', dict(weight=0.1, crack=0.5, zing=2600, tail=0.05), 0.5))
SHARED['hit_vanguard'] = X(('thud', dict(weight=0.8, f=110)), ('blade', dict(weight=0.3, dur=0.09, ring=0.7, rev=0.0), 0.6))
SHARED['hit_mender'] = X(('pulse', dict(f=990, dur=0.07, chirp=0.8, air=0.2)), ('thud', dict(weight=0.3, f=220), 0.6))
SHARED['hit_weaver'] = X(('snap', dict(f=1320)), ('thud', dict(weight=0.3, f=200), 0.5))
SHARED['hit_shade'] = X(('swish', dict(dur=0.05, f=6500, n=1, gap=0.0)), ('thud', dict(weight=0.6, f=140), 0.8))
SHARED['hit_tinkerer'] = X(('zap', dict(dur=0.06, f=320, harsh=0.6)), ('thud', dict(weight=0.4, f=180), 0.7))
SHARED['hit_heal'] = X(('chime', dict(root=1047, notes=(0, 7), step=0.03, dur=0.3, bright=0.3)))
SHARED['interrupt'] = X(('snap', dict(f=660)), ('zap', dict(dur=0.12, f=140, harsh=0.8), 0.7), ('thud', dict(weight=0.7, f=90), 0.8))
SHARED['taunt'] = X(('stinger', dict(root=196, kind='power', dur=0.45, weight=0.8)), ('whoosh', dict(dur=0.2, f0=600, f1=2400, q=3, body=0.0), 0.5))
SHARED['enemy_land'] = X(('boom', dict(weight=0.8, dur=0.5, crunch=0.6)), ('dark', dict(dur=0.4, f=55), 0.5))
SHARED['enemy_land_big'] = X(('boom', dict(weight=1.0, dur=0.9, crunch=0.8)), ('dark', dict(dur=0.8, f=44), 0.7),
                             ('stinger', dict(root=65, kind='minor', dur=0.8, weight=1.0), 0.4))
# a short cast with no rising sound of its own takes its class's
SHARED['wind_gunslinger'] = X(('riser', dict(dur=0.6, f0=260, f1=780, air=0.4, trem=8, wave='saw', grit=0.15)))
SHARED['wind_vanguard'] = X(('rev', dict(dur=0.6, rpm0=45, rpm1=110)))
SHARED['wind_mender'] = X(('riser', dict(dur=0.6, f0=294, f1=880, air=0.2, trem=18, wave='sin', grit=0.0)))
SHARED['wind_weaver'] = X(('riser', dict(dur=0.6, f0=196, f1=392, air=0.5, trem=0, wave='sin', grit=0.0)), ('pluck', dict(root=196, notes=(0, 7, 12), step=0.18, dur=0.6, damp=0.6), 0.5))
SHARED['wind_shade'] = X(('dark', dict(dur=0.6, f=65)), ('riser', dict(dur=0.6, f0=1800, f1=4200, air=0.9, trem=0, wave='sin', grit=0.0), 0.25))
SHARED['wind_tinkerer'] = X(('servo', dict(dur=0.6, f0=250, f1=900, steps=9)))
WIND_CUE = {
    'gunslinger': 'wind_gunslinger', 'vanguard': 'wind_vanguard', 'mender': 'wind_mender', 'weaver': 'wind_weaver',
    'shade': 'wind_shade', 'tinkerer': 'wind_tinkerer',
}
HIT_CUE = {
    'gunslinger': 'hit_gunslinger', 'vanguard': 'hit_vanguard', 'mender': 'hit_mender', 'weaver': 'hit_weaver',
    'shade': 'hit_shade', 'tinkerer': 'hit_tinkerer', 'enemy': None,
}

FX = OrderedDict()


def A(key, wind=None, fire=None, land=None, pulse=None, hit=None, hold=None, snd=None):
    assert key not in FX, key
    stages = dict(wind=wind or [], fire=fire or [], land=land or [], hit=hit or [], hold=hold or [])
    stages['pulse'] = None if pulse is None else pulse        # None: the same as land
    cues = {}
    for stage, value in (snd or {}).items():
        assert stage in STAGES, (key, stage)
        cues[stage] = value if isinstance(value, list) and value and isinstance(value[0], dict) else [value]
    FX[key] = dict(stages=stages, cues=cues)


# =============================================================================================
# GUNSLINGER - twin spell pistols: gold and white, a crack and a ring of metal
# =============================================================================================

A('quick_draw',
  fire=[L('muzzle_small', H, GOLD)],
  land=[L('tracer', B, GOLD, AMBER, 0.05)],
  hit=[L('hit_spark', T, GOLD, AMBER, 0.7)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.35, crack=0.6, zing=1900, tail=0.08))), H, 0.5, 0.07)))
A('line_shot',
  wind=[L('wind_orb', H, GOLD, AMBER)],
  fire=[L('muzzle_heavy', H, GOLD, AMBER)],
  land=[L('beam', B, GOLD, WHITE, 0.14)],
  hit=[L('hit_heavy', T, GOLD, AMBER)],
  snd=dict(wind=Q(X(('riser', dict(dur=3.0, f0=180, f1=720, air=0.4, trem=9, wave='saw', grit=0.2))), H, 0.35, 0.0),
           fire=Q(X(('shot', dict(weight=0.9, crack=0.8, zing=1250, tail=0.35)), ('boom', dict(weight=0.4, dur=0.3, crunch=0.2), 0.5)), H, 0.9)))
A('quickstep',
  fire=[L('blink_pop', F, CREAM, GOLD, 0.8), L('dash_trail', PA, CREAM, GOLD, 0.5), L('blink_pop', E, GOLD, CREAM, 0.7, 0.04)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.22, up=True)), ('shot', dict(weight=0.1, crack=0.2, zing=2400, tail=0.1), 0.3)), S, 0.6)))
A('scatter_shot',
  wind=[L('wind_orb', H, GOLD, AMBER, 0.8)],
  fire=[L('muzzle_scatter', H, GOLD, AMBER)],
  land=[L('burst_cone', G, GOLD, AMBER)],
  hit=[L('hit_spark', T, AMBER, GOLD)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.4, f0=300, f1=900, air=0.5, trem=0, wave='saw', grit=0.1))), H, 0.3),
           fire=Q(X(('volley', dict(n=4, gap=0.012, weight=0.6, crack=0.9, zing=0, tail=0.25)), ('boom', dict(weight=0.5, dur=0.25, crunch=0.5), 0.6)), H, 0.85)))
A('mending_rounds',
  fire=[L('gather', H, GREEN, MINT)],
  hold=[L('hand_glow', H, GREEN, MINT)],
  snd=dict(fire=Q(X(('chime', dict(root=784, notes=(0, 4, 7), step=0.05, dur=0.5, bright=0.4)), ('servo', dict(dur=0.12, f0=500, f1=900, steps=3), 0.4)), H, 0.6)))
A('jolt_round',
  fire=[L('muzzle_flash', H, VIOLET, WHITE)],
  land=[L('bolt_line', B, VIOLET, VOLT, 0.22)],
  hit=[L('shatter', T, VIOLET, WHITE)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.5, crack=0.7, zing=900, tail=0.15)), ('zap', dict(dur=0.18, f=260, harsh=0.7), 0.7, 0.01)), H, 0.8),
           hit=Q('interrupt', T, 0.7)))
A('overdrive',
  fire=[L('nova', S, GOLD, AMBER, 1.6), L('gather', H, GOLD, WHITE)],
  hold=[L('aura_power', S, GOLD, AMBER), L('hand_glow', H, GOLD, WHITE)],
  snd=dict(fire=Q(X(('stinger', dict(root=147, kind='power', dur=0.9, weight=0.9)), ('riser', dict(dur=0.35, f0=400, f1=1600, air=0.6, trem=14, wave='saw', grit=0.3), 0.6),
                    ('shot', dict(weight=0.7, crack=0.6, zing=1470, tail=0.4), 0.7, 0.33)), S, 0.95)))
A('barrage',
  wind=[L('wind_orb', H, GOLD, AMBER)],
  fire=[L('muzzle_heavy', H, GOLD, AMBER)],
  land=[L('strike_down', G, GOLD, WHITE), L('explosion', G, GOLD, AMBER, 1.0, 0.06)],
  pulse=[L('muzzle_flash', H, GOLD, AMBER, 0.8), L('strike_down', G, AMBER, WHITE), L('explosion', G, AMBER, GOLD, 0.8, 0.06)],
  hit=[L('hit_spark', T, GOLD, AMBER)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.0, f0=220, f1=880, air=0.5, trem=7, wave='saw', grit=0.2))), H, 0.35),
           fire=Q(X(('volley', dict(n=3, gap=0.05, weight=0.6, crack=0.7, zing=1100, tail=0.2))), H, 0.8),
           land=Q(X(('boom', dict(weight=0.7, dur=0.5, crunch=0.6)), ('whoosh', dict(dur=0.1, f0=3000, f1=500, q=2, body=0.0), 0.5)), G, 0.85, 0.05, 0.05),
           pulse=Q(X(('boom', dict(weight=0.55, dur=0.4, crunch=0.6)), ('shot', dict(weight=0.4, crack=0.6, zing=1300, tail=0.1), 0.5)), G, 0.7, 0.06, 0.05)))
A('field_dressing',
  wind=[L('wind_orb', H, GREEN, MINT)],
  fire=[L('muzzle_energy', H, GREEN, MINT)],
  land=[L('burst_heal', G, GREEN, MINT)],
  pulse=[L('pulse_soft', G, GREEN, MINT)],
  hold=[L('field_heal', G, GREEN, MINT)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.3, crack=0.3, zing=1568, tail=0.2)), ('chime', dict(root=523, notes=(0, 4, 7, 12), step=0.06, dur=0.8, bright=0.4), 0.8, 0.03)), H, 0.7),
           pulse=Q(X(('chime', dict(root=784, notes=(0, 7), step=0.04, dur=0.35, bright=0.2))), G, 0.3, 0.05),
           hold=Q(X(('hum', dict(dur=2.0, f=196, kind='warm'))), G, 0.22, 0.0, 0.0, 1)))
A('perimeter',
  wind=[L('wind_orb', H, VIOLET, ICE)],
  fire=[L('muzzle_energy', H, VIOLET, ICE)],
  land=[L('burst_ring', G, VIOLET, ICE)],
  hold=[L('field_ring', G, VIOLET, ICE)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.4, crack=0.4, zing=740, tail=0.3)), ('shield', dict(dur=0.5, root=370), 0.6)), H, 0.75),
           hold=Q(X(('hum', dict(dur=2.0, f=92, kind='cold'))), G, 0.2, 0.0, 0.0, 1)))
A('fan_fire',
  fire=[L('muzzle_scatter', H, GOLD, AMBER, 0.8)],
  land=[L('burst_cone', G, GOLD, WHITE)],
  pulse=[L('muzzle_flash', H, AMBER, GOLD, 0.8), L('burst_cone', G, AMBER, GOLD)],
  hit=[L('hit_spark', T, GOLD, WHITE, 0.8)],
  snd=dict(fire=Q(X(('volley', dict(n=2, gap=0.03, weight=0.45, crack=0.8, zing=1700, tail=0.1))), H, 0.7, 0.05),
           pulse=Q(X(('volley', dict(n=2, gap=0.03, weight=0.45, crack=0.8, zing=1900, tail=0.12))), H, 0.7, 0.05)))
A('deadeye',
  wind=[L('wind_orb', H, ROSE, WHITE, 1.3), L('mark_tag', E, ROSE, WHITE, 1.2)],
  fire=[L('muzzle_heavy', H, ROSE, GOLD, 1.3)],
  land=[L('beam', B, ROSE, WHITE, 0.22), L('tracer', B, WHITE, GOLD, 0.1)],
  hit=[L('hit_heavy', T, ROSE, GOLD, 1.3)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.0, f0=440, f1=1760, air=0.2, trem=0, wave='sin', grit=0.0)), ('servo', dict(dur=0.3, f0=300, f1=420, steps=4), 0.4)), H, 0.4),
           fire=Q(X(('shot', dict(weight=1.0, crack=1.0, zing=880, tail=0.6)), ('boom', dict(weight=0.7, dur=0.45, crunch=0.3), 0.7),
                    ('whoosh', dict(dur=0.35, f0=4000, f1=600, q=4, body=0.0), 0.4, 0.02)), H, 1.0)))
A('bullet_storm',
  wind=[L('wind_orb', H, GOLD, AMBER, 1.4), L('aura_power', S, GOLD, AMBER)],
  fire=[L('muzzle_heavy', H, GOLD, AMBER)],
  land=[L('nova', G, GOLD, AMBER)],
  pulse=[L('muzzle_flash', H, GOLD, AMBER), L('burst_circle', G, GOLD, AMBER, 0.9)],
  hit=[L('hit_spark', T, GOLD, AMBER)],
  hold=[L('field_storm', G, GOLD, AMBER)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.5, f0=260, f1=1040, air=0.6, trem=12, wave='saw', grit=0.3))), H, 0.4),
           fire=Q(X(('stinger', dict(root=110, kind='power', dur=0.8, weight=1.0)), ('volley', dict(n=6, gap=0.035, weight=0.7, crack=0.9, zing=1300, tail=0.3), 0.9)), S, 1.0),
           pulse=Q(X(('volley', dict(n=5, gap=0.04, weight=0.55, crack=0.8, zing=1500, tail=0.2)), ('boom', dict(weight=0.4, dur=0.3, crunch=0.5), 0.5)), S, 0.8, 0.05)))
A('suture_spray',
  wind=[L('wind_orb', H, GREEN, MINT, 0.8)],
  fire=[L('muzzle_scatter', H, GREEN, MINT)],
  land=[L('burst_cone', G, GREEN, MINT)],
  snd=dict(fire=Q(X(('volley', dict(n=3, gap=0.015, weight=0.35, crack=0.4, zing=2093, tail=0.15)), ('chime', dict(root=659, notes=(0, 5, 9), step=0.03, dur=0.5, bright=0.5), 0.8, 0.02)), H, 0.75)))
A('adrenal_round',
  fire=[L('muzzle_flash', H, GREEN, MINT)],
  land=[L('beam', B, GREEN, MINT, 0.2), L('burst_lane', G, MINT, GREEN, 0.6, 0.02)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.55, crack=0.4, zing=1397, tail=0.3)), ('chime', dict(root=698, notes=(0, 7, 12), step=0.04, dur=0.6, bright=0.5), 0.8, 0.03)), H, 0.8)))
A('second_wind',
  wind=[L('wind_orb', H, GREEN, MINT, 1.4), L('aura_power', S, GREEN, MINT)],
  fire=[L('muzzle_heavy', H, GREEN, MINT)],
  land=[L('nova', G, GREEN, MINT), L('burst_heal', G, MINT, GREEN, 1.0, 0.1)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.0, f0=262, f1=523, air=0.3, trem=0, wave='sin', grit=0.0)), ('pad', dict(root=262, notes=(0, 7), dur=1.0), 0.6)), S, 0.4),
           fire=Q(X(('stinger', dict(root=131, kind='major', dur=1.2, weight=0.8)), ('chime', dict(root=523, notes=(0, 4, 7, 12, 16), step=0.07, dur=1.2, bright=0.6), 0.9, 0.02),
                    ('shot', dict(weight=0.5, crack=0.3, zing=1047, tail=0.5), 0.5)), S, 1.0)))
A('backstep',
  fire=[L('blink_pop', F, CREAM, GOLD, 0.8), L('dash_trail', PA, CREAM, GOLD, 0.5)],
  land=[L('muzzle_scatter', H, GOLD, AMBER), L('burst_cone', G, GOLD, AMBER)],
  hit=[L('hit_spark', T, AMBER, GOLD)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.2, up=False)), ('volley', dict(n=3, gap=0.012, weight=0.5, crack=0.8, zing=0, tail=0.2), 0.9, 0.04)), F, 0.8)))
A('slipgate',
  fire=[L('blink_pop', F, CREAM, GOLD, 1.2), L('dash_trail', PA, GOLD, CREAM, 0.7), L('blink_pop', E, GOLD, WHITE, 1.2, 0.05)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.4, up=True)), ('chime', dict(root=1175, notes=(0, 7), step=0.05, dur=0.4, bright=0.6), 0.5, 0.1),
                    ('whoosh', dict(dur=0.3, f0=500, f1=5000, q=3, body=0.2), 0.6)), S, 0.75)))

# =============================================================================================
# VANGUARD - chain-greatsword and arm cannon: steel arcs, gold sparks, rose plasma
# =============================================================================================

A('chain_swing',
  land=[L('slash_arc', G, STEEL, AMBER)],
  hit=[L('hit_slash', T, AMBER, STEEL)],
  snd=dict(land=Q(X(('blade', dict(weight=0.5, dur=0.2, ring=0.25, rev=0.5))), S, 0.55, 0.07)))
A('arc_shot',
  fire=[L('muzzle_small', H, ROSE)],
  land=[L('tracer', B, ROSE, WHITE, 0.07)],
  hit=[L('hit_energy', T, ROSE, WHITE, 0.7)],
  snd=dict(fire=Q(X(('plasma', dict(weight=0.35, f0=1100, f1=300, dur=0.14))), H, 0.5, 0.06)))
A('ripcord',
  fire=[L('blink_pop', F, STEEL, AMBER, 0.8), L('dash_trail', PA, AMBER, STEEL, 0.6)],
  snd=dict(fire=Q(X(('rev', dict(dur=0.3, rpm0=50, rpm1=110)), ('whoosh', dict(dur=0.25, f0=300, f1=2200, q=2, body=0.4), 0.8)), S, 0.7)))
A('redline',
  fire=[L('nova', S, AMBER, STEEL, 1.6)],
  hold=[L('aura_power', S, AMBER, STEEL)],
  snd=dict(fire=Q(X(('rev', dict(dur=0.9, rpm0=40, rpm1=140)), ('stinger', dict(root=98, kind='power', dur=0.9, weight=1.0), 0.8, 0.25)), S, 0.95)))
A('teeth_in',
  wind=[L('wind_grind', H, AMBER, WHITE)],
  land=[L('slash_arc', G, STEEL, AMBER), L('slash_arc', G, AMBER, WHITE, 0.8, 0.07)],
  hit=[L('hit_slash', T, AMBER, STEEL)],
  snd=dict(land=Q(X(('blade', dict(weight=0.6, dur=0.22, ring=0.3, rev=0.8)), ('blade', dict(weight=0.5, dur=0.18, ring=0.4, rev=0.6), 0.8, 0.07)), S, 0.75)))
A('sawtooth_arc',
  wind=[L('wind_grind', H, AMBER, WHITE)],
  land=[L('slash_spin', G, STEEL, AMBER)],
  hit=[L('hit_slash', T, AMBER, STEEL, 1.1)],
  snd=dict(wind=Q(X(('rev', dict(dur=0.3, rpm0=60, rpm1=100))), H, 0.4),
           land=Q(X(('blade', dict(weight=0.8, dur=0.35, ring=0.5, rev=1.0)), ('whoosh', dict(dur=0.3, f0=400, f1=1800, q=2, body=0.5), 0.6)), S, 0.85)))
A('overhead_rip',
  wind=[L('wind_grind', H, AMBER, WHITE)],
  land=[L('slash_line', G, STEEL, AMBER), L('ground_crack', G, STEEL, GREY, 1.0, 0.04)],
  hit=[L('hit_heavy', T, AMBER, STEEL, 0.8)],
  snd=dict(wind=Q(X(('rev', dict(dur=0.4, rpm0=50, rpm1=120))), H, 0.4),
           land=Q(X(('blade', dict(weight=0.9, dur=0.25, ring=0.6, rev=0.7)), ('boom', dict(weight=0.6, dur=0.35, crunch=0.8), 0.8, 0.03)), S, 0.9)))
A('plasma_lance',
  wind=[L('wind_orb', H, ROSE, WHITE, 0.9)],
  fire=[L('muzzle_cannon', H, ROSE, WHITE)],
  land=[L('beam', B, ROSE, WHITE, 0.3)],
  hit=[L('hit_energy', T, ROSE, WHITE)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.3, f0=150, f1=600, air=0.3, trem=20, wave='sqr', grit=0.4))), H, 0.35),
           fire=Q(X(('plasma', dict(weight=0.8, f0=900, f1=110, dur=0.4)), ('boom', dict(weight=0.5, dur=0.3, crunch=0.3), 0.6)), H, 0.9)))
A('bury_the_blade',
  wind=[L('wind_grind', H, AMBER, WHITE, 1.3)],
  land=[L('slash_line', G, WHITE, AMBER), L('ground_crack', G, STEEL, GREY), L('explosion', E, AMBER, STEEL, 1.6, 0.03)],
  hit=[L('hit_heavy', T, AMBER, WHITE, 1.4)],
  snd=dict(wind=Q(X(('rev', dict(dur=0.5, rpm0=40, rpm1=150))), H, 0.45),
           land=Q(X(('blade', dict(weight=1.0, dur=0.3, ring=0.8, rev=0.9)), ('boom', dict(weight=0.9, dur=0.6, crunch=0.9), 0.9, 0.04),
                    ('stinger', dict(root=73, kind='power', dur=0.6, weight=0.8), 0.5, 0.04)), S, 1.0)))
A('faultline',
  wind=[L('wind_grind', H, AMBER, WHITE, 1.4), L('aura_power', S, AMBER, STEEL)],
  land=[L('ground_crack', G, STEEL, GREY), L('burst_lane', G, AMBER, STEEL, 1.0, 0.03), L('slash_line', G, WHITE, AMBER, 0.5)],
  hit=[L('hit_heavy', T, AMBER, STEEL, 1.2)],
  snd=dict(wind=Q(X(('rev', dict(dur=0.8, rpm0=35, rpm1=160)), ('dark', dict(dur=0.8, f=50), 0.6)), H, 0.5),
           land=Q(X(('boom', dict(weight=1.0, dur=1.0, crunch=1.0)), ('blade', dict(weight=1.0, dur=0.3, ring=0.6, rev=0.5), 0.8),
                    ('boom', dict(weight=0.7, dur=0.5, crunch=0.9), 0.6, 0.15)), S, 1.0)))
A('hold_the_line',
  fire=[L('blink_pop', S, ICE, STEEL, 0.9)],
  hold=[L('aura_stance', S, ICE, STEEL)],
  snd=dict(fire=Q(X(('blade', dict(weight=0.6, dur=0.15, ring=1.0, rev=0.0)), ('shield', dict(dur=0.4, root=294), 0.7, 0.03)), S, 0.7)))
A('challenge_flare',
  fire=[L('muzzle_cannon', H, GOLD, WHITE)],
  land=[L('tracer', B, GOLD, WHITE, 0.1)],
  hit=[L('flare', T, GOLD, ROSE)],
  snd=dict(fire=Q(X(('plasma', dict(weight=0.5, f0=600, f1=1400, dur=0.25)), ('whoosh', dict(dur=0.25, f0=800, f1=4000, q=3, body=0.0), 0.6)), H, 0.8),
           hit=Q('taunt', T, 0.8)))
A('brace',
  fire=[L('blink_pop', S, ICE, WHITE, 1.0)],
  hold=[L('aura_guard', S, ICE, STEEL)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.6, root=220)), ('blade', dict(weight=0.7, dur=0.12, ring=0.9, rev=0.0), 0.7), ('thud', dict(weight=0.8, f=80), 0.7)), S, 0.8)))
A('snarl',
  wind=[L('wind_grind', H, AMBER, WHITE)],
  land=[L('slash_spin', G, AMBER, STEEL), L('burst_circle', G, STEEL, GREY, 1.0, 0.04)],
  hit=[L('hit_slash', T, AMBER, STEEL)],
  snd=dict(land=Q(X(('rev', dict(dur=0.5, rpm0=120, rpm1=60)), ('blade', dict(weight=0.7, dur=0.3, ring=0.4, rev=1.0), 0.9),
                    ('dark', dict(dur=0.4, f=80), 0.6)), S, 0.85)))
A('concussion_round',
  fire=[L('muzzle_cannon', H, VIOLET, WHITE)],
  land=[L('tracer', B, VIOLET, WHITE, 0.12)],
  hit=[L('shatter', T, VIOLET, WHITE)],
  snd=dict(fire=Q(X(('plasma', dict(weight=0.6, f0=500, f1=90, dur=0.2)), ('boom', dict(weight=0.6, dur=0.25, crunch=0.4), 0.8)), H, 0.85),
           hit=Q('interrupt', T, 0.7)))
A('skyfall_leap',
  fire=[L('blink_pop', F, STEEL, AMBER, 1.0), L('dash_trail', PA, STEEL, AMBER, 0.8)],
  land=[L('burst_circle', G, STEEL, AMBER), L('explosion', G, AMBER, STEEL, 0.7, 0.03)],
  hit=[L('hit_heavy', T, AMBER, STEEL, 0.8)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.45, f0=300, f1=1500, q=2, body=0.6)), ('rev', dict(dur=0.3, rpm0=60, rpm1=130), 0.6)), F, 0.75),
           land=Q(X(('boom', dict(weight=0.9, dur=0.6, crunch=0.9)), ('blade', dict(weight=0.6, dur=0.15, ring=0.5, rev=0.0), 0.5)), G, 0.95)))
A('bull_rush',
  fire=[L('dash_trail', PA, AMBER, STEEL, 1.6)],
  land=[L('burst_lane', G, AMBER, STEEL)],
  hit=[L('hit_heavy', T, AMBER, STEEL, 0.7)],
  snd=dict(fire=Q(X(('rev', dict(dur=0.45, rpm0=70, rpm1=150)), ('whoosh', dict(dur=0.4, f0=200, f1=1200, q=1.5, body=0.8), 0.9), ('boom', dict(weight=0.6, dur=0.3, crunch=0.7), 0.7, 0.3)), F, 0.85)))

# =============================================================================================
# MENDER - twin emitters: aqua tones and arcs, glass chimes for heals
# =============================================================================================

A('emitter_pulse',
  hit=[L('hit_energy', T, AQUA, WHITE, 0.6)],
  hold=[L('stream_cone', H, AQUA, WHITE)],
  snd=dict(land=Q(X(('pulse', dict(f=587, dur=0.12, chirp=1.25, air=0.3))), H, 0.4, 0.05),
           hold=Q(X(('hum', dict(dur=1.5, f=147, kind='emitter'))), H, 0.22, 0.0, 0.0, 1)))
A('phase_step',
  fire=[L('blink_pop', F, AQUA, WHITE, 0.8), L('dash_trail', PA, AQUA, ICE, 0.5), L('blink_pop', E, AQUA, WHITE, 0.7, 0.04)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.25, up=True)), ('pulse', dict(f=880, dur=0.18, chirp=2.0, air=0.4), 0.7)), S, 0.6)))
A('full_charge',
  fire=[L('nova', S, AQUA, WHITE, 1.6), L('gather', H, AQUA, WHITE)],
  hold=[L('aura_power', S, AQUA, WHITE)],
  snd=dict(fire=Q(X(('riser', dict(dur=0.4, f0=220, f1=1760, air=0.3, trem=0, wave='sin', grit=0.0)), ('stinger', dict(root=110, kind='sus', dur=1.0, weight=0.8), 0.9, 0.38),
                    ('chime', dict(root=880, notes=(0, 5, 7, 12), step=0.04, dur=0.8, bright=0.8), 0.7, 0.38)), S, 0.95)))
A('arc_discharge',
  wind=[L('wind_arc', H, AQUA, VOLT)],
  fire=[L('muzzle_energy', H, AQUA, WHITE)],
  land=[L('burst_cone', G, AQUA, VOLT)],
  pulse=[L('muzzle_energy', H, AQUA, WHITE, 0.8), L('burst_cone', G, WHITE, AQUA)],
  hit=[L('hit_shock', T, AQUA, VOLT)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.2, f=220, harsh=0.5)), ('pulse', dict(f=440, dur=0.15, chirp=1.5, air=0.4), 0.7)), H, 0.7, 0.05),
           pulse=Q(X(('zap', dict(dur=0.16, f=260, harsh=0.5)), ('pulse', dict(f=523, dur=0.12, chirp=1.5, air=0.4), 0.7)), H, 0.65, 0.05)))
A('static_lance',
  wind=[L('wind_arc', H, AQUA, VOLT)],
  fire=[L('muzzle_energy', H, AQUA, WHITE)],
  land=[L('bolt_line', B, AQUA, WHITE, 0.3)],
  hit=[L('hit_shock', T, AQUA, VOLT)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.3, f=165, harsh=0.7)), ('pulse', dict(f=330, dur=0.25, chirp=0.5, air=0.3), 0.8), ('thud', dict(weight=0.5, f=100), 0.6)), H, 0.85)))
A('field_burst',
  wind=[L('wind_arc', H, AQUA, VOLT)],
  fire=[L('muzzle_energy', H, AQUA, WHITE)],
  land=[L('burst_energy', G, AQUA, WHITE)],
  hit=[L('hit_energy', T, AQUA, WHITE)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.6, f0=330, f1=990, air=0.2, trem=16, wave='sin', grit=0.0))), H, 0.35),
           fire=Q(X(('pulse', dict(f=392, dur=0.2, chirp=0.7, air=0.4))), H, 0.6),
           land=Q(X(('boom', dict(weight=0.6, dur=0.45, crunch=0.2)), ('zap', dict(dur=0.3, f=200, harsh=0.5), 0.7), ('pulse', dict(f=196, dur=0.3, chirp=0.5, air=0.2), 0.8)), G, 0.9)))
A('overload_field',
  fire=[L('muzzle_energy', H, AQUA, VOLT)],
  land=[L('burst_energy', G, AQUA, VOLT)],
  pulse=[L('burst_energy', G, VOLT, AQUA, 0.9)],
  hit=[L('hit_shock', T, AQUA, VOLT)],
  hold=[L('field_harm', G, AQUA, VOLT)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.35, f=130, harsh=0.6)), ('riser', dict(dur=0.2, f0=200, f1=800, air=0.3, trem=30, wave='sqr', grit=0.3), 0.5)), S, 0.8),
           pulse=Q(X(('zap', dict(dur=0.22, f=150, harsh=0.6)), ('thud', dict(weight=0.4, f=120), 0.6)), G, 0.6, 0.05),
           hold=Q(X(('hum', dict(dur=1.5, f=110, kind='buzz'))), G, 0.2, 0.0, 0.0, 1)))
A('collider',
  wind=[L('wind_arc', H, AQUA, WHITE, 1.2)],
  fire=[L('muzzle_heavy', H, AQUA, WHITE)],
  land=[L('beam', B, AQUA, WHITE, 0.35), L('bolt_line', B, WHITE, AQUA, 0.2, 0.03)],
  hit=[L('hit_heavy', T, AQUA, WHITE)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.3, f0=110, f1=880, air=0.3, trem=25, wave='sqr', grit=0.3))), H, 0.4),
           fire=Q(X(('pulse', dict(f=220, dur=0.45, chirp=0.4, air=0.3)), ('pulse', dict(f=329, dur=0.45, chirp=0.4, air=0.3), 0.9), ('zap', dict(dur=0.35, f=110, harsh=0.8), 0.7),
                    ('boom', dict(weight=0.7, dur=0.4, crunch=0.3), 0.7)), H, 1.0)))
A('atomize',
  fire=[L('muzzle_scatter', H, AQUA, WHITE)],
  land=[L('burst_cone', G, AQUA, WHITE)],
  pulse=[L('muzzle_scatter', H, WHITE, AQUA, 0.8), L('burst_cone', G, WHITE, AQUA)],
  hit=[L('hit_energy', T, AQUA, WHITE)],
  snd=dict(fire=Q(X(('pulse', dict(f=740, dur=0.14, chirp=0.5, air=0.8)), ('whoosh', dict(dur=0.18, f0=5000, f1=900, q=1.5, body=0.0), 0.8)), H, 0.75, 0.05),
           pulse=Q(X(('pulse', dict(f=880, dur=0.14, chirp=0.5, air=0.8)), ('whoosh', dict(dur=0.18, f0=6000, f1=1000, q=1.5, body=0.0), 0.8)), H, 0.7, 0.05)))
A('nullifier',
  fire=[L('muzzle_energy', H, VIOLET, AQUA)],
  land=[L('tracer', B, VIOLET, AQUA, 0.1)],
  pulse=[],
  hit=[L('mark_tag', T, VIOLET, AQUA, 0.8), L('hit_shock', T, VIOLET, AQUA, 0.8)],
  snd=dict(fire=Q(X(('pulse', dict(f=311, dur=0.3, chirp=0.6, air=0.2)), ('zap', dict(dur=0.25, f=90, harsh=0.4), 0.6), ('beep', dict(f=1244, n=2, gap=0.06, dur=0.04), 0.4, 0.1)), H, 0.75)))
A('annihilation',
  wind=[L('wind_arc', H, AQUA, WHITE, 1.5), L('aura_power', S, AQUA, WHITE)],
  fire=[L('muzzle_heavy', H, AQUA, WHITE)],
  land=[L('strike_down', G, AQUA, WHITE), L('nova', G, AQUA, WHITE, 1.0, 0.08), L('burst_energy', G, WHITE, AQUA, 1.0, 0.12)],
  hit=[L('hit_heavy', T, AQUA, WHITE)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.0, f0=110, f1=1320, air=0.4, trem=18, wave='sqr', grit=0.3)), ('dark', dict(dur=1.0, f=55), 0.5)), H, 0.45),
           fire=Q(X(('pulse', dict(f=165, dur=0.3, chirp=0.5, air=0.3))), H, 0.6),
           land=Q(X(('boom', dict(weight=1.0, dur=1.1, crunch=0.5)), ('zap', dict(dur=0.6, f=82, harsh=0.9), 0.8), ('stinger', dict(root=82, kind='sus', dur=1.0, weight=1.0), 0.7),
                    ('whoosh', dict(dur=0.12, f0=6000, f1=300, q=2, body=0.0), 0.6)), G, 1.0, 0.03, 0.06)))
A('mending_emission',
  land=[],
  pulse=[],
  hold=[L('stream_cone', H, GREEN, MINT)],
  snd=dict(hold=Q(X(('hum', dict(dur=1.5, f=196, kind='heal'))), H, 0.3, 0.0, 0.0, 1)))
A('restorative_field',
  wind=[L('wind_orb', H, GREEN, AQUA)],
  fire=[L('muzzle_energy', H, GREEN, AQUA)],
  land=[L('burst_heal', G, GREEN, AQUA)],
  pulse=[L('pulse_soft', G, GREEN, AQUA)],
  hold=[L('field_heal', G, GREEN, AQUA)],
  snd=dict(fire=Q(X(('pulse', dict(f=523, dur=0.2, chirp=1.2, air=0.3)), ('chime', dict(root=523, notes=(0, 7, 12), step=0.07, dur=0.9, bright=0.3), 0.8, 0.04)), H, 0.7),
           pulse=Q(X(('chime', dict(root=1047, notes=(0, 4), step=0.05, dur=0.4, bright=0.2))), G, 0.3, 0.05),
           hold=Q(X(('hum', dict(dur=2.0, f=262, kind='heal'))), G, 0.2, 0.0, 0.0, 1)))
A('triage_beam',
  fire=[L('muzzle_energy', H, GREEN, MINT)],
  land=[L('beam', B, GREEN, MINT, 0.18)],
  snd=dict(fire=Q(X(('pulse', dict(f=659, dur=0.3, chirp=1.5, air=0.2)), ('chime', dict(root=1319, notes=(0, 5), step=0.05, dur=0.5, bright=0.5), 0.7, 0.05)), H, 0.75)))
A('surge_heal',
  wind=[L('wind_orb', H, GREEN, AQUA)],
  fire=[L('muzzle_heavy', H, GREEN, AQUA)],
  land=[L('burst_cone', G, GREEN, AQUA)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.3, f0=392, f1=784, air=0.2, trem=0, wave='sin', grit=0.0))), H, 0.35),
           fire=Q(X(('pulse', dict(f=392, dur=0.4, chirp=2.0, air=0.4)), ('chime', dict(root=784, notes=(0, 4, 7, 11), step=0.035, dur=0.8, bright=0.6), 0.9, 0.03),
                    ('whoosh', dict(dur=0.3, f0=800, f1=3000, q=2, body=0.2), 0.5)), H, 0.9)))
A('rejuvenator',
  fire=[L('muzzle_energy', H, GREEN, AQUA)],
  land=[L('burst_heal', G, GREEN, AQUA)],
  pulse=[L('pulse_soft', G, GREEN, AQUA)],
  hold=[L('field_heal', G, GREEN, AQUA)],
  snd=dict(fire=Q(X(('pad', dict(root=196, notes=(0, 7, 16), dur=1.2)), ('chime', dict(root=784, notes=(0, 4, 7), step=0.09, dur=1.0, bright=0.4), 0.8)), S, 0.8),
           pulse=Q(X(('chime', dict(root=659, notes=(0, 7), step=0.06, dur=0.5, bright=0.2))), S, 0.35, 0.05)))
A('full_recovery',
  wind=[L('wind_orb', H, GREEN, AQUA, 1.4), L('aura_power', S, GREEN, AQUA)],
  fire=[L('muzzle_heavy', H, GREEN, WHITE)],
  land=[L('nova', G, GREEN, AQUA), L('burst_heal', G, MINT, GREEN, 1.0, 0.1)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.5, f0=262, f1=1047, air=0.3, trem=0, wave='sin', grit=0.0))), S, 0.4),
           fire=Q(X(('stinger', dict(root=131, kind='major', dur=1.4, weight=0.9)), ('chime', dict(root=1047, notes=(0, 4, 7, 12, 16, 19), step=0.06, dur=1.4, bright=0.7), 0.9, 0.02),
                    ('pad', dict(root=262, notes=(0, 4, 7), dur=1.4), 0.7)), S, 1.0)))
A('paralyze_pulse',
  fire=[L('muzzle_energy', H, VIOLET, AQUA)],
  land=[L('bolt_line', B, VIOLET, AQUA, 0.2)],
  hit=[L('shatter', T, VIOLET, AQUA)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.15, f=440, harsh=0.9)), ('pulse', dict(f=880, dur=0.1, chirp=0.3, air=0.2), 0.7)), H, 0.8),
           hit=Q('interrupt', T, 0.7)))
A('repulsor_ring',
  fire=[L('muzzle_energy', H, VIOLET, AQUA)],
  land=[L('burst_ring', G, AQUA, VIOLET)],
  hit=[L('hit_energy', T, VIOLET, AQUA)],
  snd=dict(fire=Q(X(('pulse', dict(f=233, dur=0.35, chirp=0.4, air=0.3)), ('whoosh', dict(dur=0.35, f0=300, f1=2500, q=2, body=0.5), 0.8), ('shield', dict(dur=0.4, root=466), 0.4)), S, 0.85)))
A('cell_shunt',
  fire=[L('gather', H, AQUA, WHITE)],
  snd=dict(fire=Q(X(('beep', dict(f=1047, n=2, gap=0.07, dur=0.05)), ('pulse', dict(f=523, dur=0.2, chirp=2.0, air=0.2), 0.7)), H, 0.6)))
A('phase_shift',
  fire=[L('blink_pop', S, ICE, AQUA, 1.0)],
  hold=[L('aura_guard', S, ICE, AQUA)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.7, root=523)), ('pulse', dict(f=262, dur=0.3, chirp=1.5, air=0.3), 0.6)), S, 0.75)))
A('urgent_surge',
  fire=[L('dash_trail', PA, GREEN, AQUA, 1.4)],
  land=[L('burst_lane', G, GREEN, AQUA)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.3, up=True)), ('chime', dict(root=698, notes=(0, 4, 7), step=0.04, dur=0.6, bright=0.5), 0.8, 0.05), ('whoosh', dict(dur=0.3, f0=400, f1=2800, q=2, body=0.3), 0.6)), F, 0.8)))
A('restraint_grid',
  fire=[L('blink_pop', F, AQUA, VIOLET, 0.8), L('dash_trail', PA, AQUA, VIOLET, 0.5)],
  land=[L('burst_energy', G, VIOLET, AQUA)],
  pulse=[L('pulse_soft', G, VIOLET, AQUA)],
  hit=[L('hit_shock', T, VIOLET, AQUA, 0.7)],
  hold=[L('field_harm', G, VIOLET, AQUA)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.2, up=False)), ('zap', dict(dur=0.3, f=175, harsh=0.5), 0.7, 0.05), ('servo', dict(dur=0.2, f0=600, f1=300, steps=4), 0.4, 0.05)), F, 0.8),
           hold=Q(X(('hum', dict(dur=1.5, f=87, kind='buzz'))), G, 0.18, 0.0, 0.0, 1)))

# =============================================================================================
# WEAVER - a focus worn on the hands: violet thread, plucked strings
# =============================================================================================

A('thread_bolt',
  wind=[L('wind_thread', H, VIOLET, CREAM, 0.8)],
  fire=[L('muzzle_small', H, VIOLET)],
  land=[L('thread_line', B, VIOLET, CREAM, 0.12)],
  hit=[L('hit_thread', T, VIOLET, CREAM, 0.8)],
  snd=dict(fire=Q(X(('pluck', dict(root=294, notes=(0, 7), step=0.02, dur=0.3, damp=0.5)), ('whoosh', dict(dur=0.12, f0=1500, f1=4000, q=3, body=0.0), 0.4)), H, 0.5, 0.06)))
A('unravel',
  fire=[L('blink_pop', F, VIOLET, CREAM, 0.8), L('dash_trail', PA, VIOLET, CREAM, 0.5), L('blink_pop', E, CREAM, VIOLET, 0.7, 0.04)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.25, up=True)), ('pluck', dict(root=587, notes=(0, -5, -12), step=0.03, dur=0.3, damp=0.7), 0.7)), S, 0.6)))
A('tapestry',
  fire=[L('nova', S, VIOLET, CREAM, 1.6), L('gather', H, VIOLET, WHITE)],
  hold=[L('aura_power', S, VIOLET, CREAM)],
  snd=dict(fire=Q(X(('pluck', dict(root=147, notes=(0, 7, 12, 15, 19, 24), step=0.05, dur=1.2, damp=0.3)), ('stinger', dict(root=73, kind='minor', dur=1.1, weight=0.8), 0.8, 0.1),
                    ('pad', dict(root=294, notes=(0, 3, 7), dur=1.2), 0.5)), S, 0.95)))
A('warp_lance',
  wind=[L('wind_thread', H, VIOLET, CREAM)],
  fire=[L('muzzle_energy', H, VIOLET, WHITE)],
  land=[L('thread_line', B, VIOLET, WHITE, 0.3), L('beam', B, VIOLET, CREAM, 0.12)],
  hit=[L('hit_thread', T, VIOLET, WHITE)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.6, f0=196, f1=392, air=0.5, trem=0, wave='sin', grit=0.0)), ('pluck', dict(root=196, notes=(0, 3, 7, 10), step=0.14, dur=0.6, damp=0.6), 0.5)), H, 0.35),
           fire=Q(X(('pluck', dict(root=196, notes=(0, 7, 12), step=0.01, dur=0.5, damp=0.3)), ('whoosh', dict(dur=0.3, f0=600, f1=5000, q=3, body=0.3), 0.7), ('thud', dict(weight=0.5, f=98), 0.6)), H, 0.85)))
A('twin_weave',
  wind=[L('wind_thread', H, VIOLET, ROSE)],
  fire=[L('muzzle_energy', H, VIOLET, ROSE)],
  land=[L('thread_line', B, VIOLET, ROSE, 0.26), L('thread_line', B, ROSE, VIOLET, 0.18, 0.05)],
  hit=[L('hit_thread', T, VIOLET, ROSE)],
  snd=dict(fire=Q(X(('pluck', dict(root=262, notes=(0, 7), step=0.0, dur=0.4, damp=0.4)), ('pluck', dict(root=392, notes=(0, 7), step=0.0, dur=0.4, damp=0.4), 0.8, 0.06),
                    ('whoosh', dict(dur=0.2, f0=1000, f1=4500, q=3, body=0.1), 0.5)), H, 0.8)))
A('phantom_blades',
  wind=[L('wind_thread', H, VIOLET, STEEL)],
  fire=[L('muzzle_energy', H, VIOLET, STEEL)],
  land=[L('slash_line', G, STEEL, VIOLET), L('burst_lane', G, VIOLET, STEEL, 1.0, 0.03)],
  pulse=[L('slash_line', G, STEEL, VIOLET)],
  hit=[L('hit_slash', T, VIOLET, STEEL)],
  hold=[L('field_lane', G, VIOLET, STEEL)],
  snd=dict(wind=Q(X(('riser', dict(dur=0.8, f0=330, f1=660, air=0.6, trem=0, wave='sin', grit=0.0))), H, 0.35),
           fire=Q(X(('blade', dict(weight=0.4, dur=0.2, ring=0.9, rev=0.0)), ('pluck', dict(root=330, notes=(0, 6), step=0.02, dur=0.4, damp=0.4), 0.7), ('whoosh', dict(dur=0.25, f0=2000, f1=6000, q=4, body=0.0), 0.6)), G, 0.8),
           pulse=Q(X(('blade', dict(weight=0.35, dur=0.16, ring=0.9, rev=0.0)), ('whoosh', dict(dur=0.15, f0=3000, f1=6500, q=4, body=0.0), 0.6)), G, 0.6, 0.06)))
A('sundering_line',
  wind=[L('wind_thread', H, VIOLET, WHITE, 1.2)],
  fire=[L('muzzle_heavy', H, VIOLET, WHITE)],
  land=[L('beam', B, VIOLET, WHITE, 0.4), L('burst_lane', G, VIOLET, CREAM, 1.0, 0.03)],
  hit=[L('hit_heavy', T, VIOLET, CREAM, 0.9)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.0, f0=147, f1=587, air=0.5, trem=6, wave='saw', grit=0.1)), ('pluck', dict(root=147, notes=(0, 7, 12, 19), step=0.22, dur=1.0, damp=0.5), 0.5)), H, 0.4),
           fire=Q(X(('pluck', dict(root=73, notes=(0, 12, 19), step=0.0, dur=0.8, damp=0.2)), ('boom', dict(weight=0.7, dur=0.6, crunch=0.3), 0.8), ('snap', dict(f=440), 0.7),
                    ('whoosh', dict(dur=0.4, f0=5000, f1=400, q=3, body=0.2), 0.6)), H, 0.95)))
A('mind_burst',
  wind=[L('wind_thread', H, VIOLET, ROSE, 1.3), L('wind_orb', H, ROSE, WHITE, 0.8)],
  fire=[L('muzzle_heavy', H, ROSE, VIOLET)],
  land=[L('bolt_line', B, ROSE, VIOLET, 0.4), L('burst_lane', G, ROSE, VIOLET, 1.0, 0.04)],
  hit=[L('hit_heavy', T, ROSE, VIOLET)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.2, f0=233, f1=932, air=0.3, trem=10, wave='sin', grit=0.0)), ('dark', dict(dur=1.2, f=58), 0.5)), H, 0.4),
           fire=Q(X(('stinger', dict(root=117, kind='minor', dur=0.8, weight=0.9)), ('zap', dict(dur=0.3, f=233, harsh=0.4), 0.6), ('pluck', dict(root=233, notes=(0, 6, 12), step=0.0, dur=0.6, damp=0.3), 0.8),
                    ('boom', dict(weight=0.6, dur=0.5, crunch=0.2), 0.7)), H, 0.95)))
A('loom_barrage',
  wind=[L('wind_thread', H, VIOLET, CREAM, 1.1)],
  fire=[L('muzzle_energy', H, VIOLET, CREAM)],
  land=[L('strike_down', G, VIOLET, WHITE), L('burst_energy', G, VIOLET, CREAM, 1.0, 0.05), L('field_storm', G, VIOLET, CREAM)],
  hit=[L('hit_thread', T, VIOLET, CREAM)],
  snd=dict(wind=Q(X(('pluck', dict(root=220, notes=(0, 3, 7, 10, 12), step=0.15, dur=0.8, damp=0.5))), H, 0.35),
           fire=Q(X(('pluck', dict(root=440, notes=(0, 3, 7), step=0.01, dur=0.3, damp=0.5))), H, 0.6),
           land=Q(X(('pluck', dict(root=880, notes=(0, -2, -5, -7, -9, -12, -14, -17), step=0.035, dur=0.7, damp=0.6)), ('boom', dict(weight=0.6, dur=0.5, crunch=0.3), 0.7),
                    ('whoosh', dict(dur=0.4, f0=6000, f1=800, q=2, body=0.0), 0.5)), G, 0.9)))
A('unravelling_lane',
  wind=[L('wind_thread', H, VIOLET, ROSE)],
  fire=[L('muzzle_energy', H, VIOLET, ROSE)],
  land=[L('thread_line', B, VIOLET, ROSE, 0.3), L('burst_lane', G, VIOLET, ROSE, 0.7, 0.03)],
  pulse=[L('pulse_soft', E, VIOLET, ROSE, 1.0)],
  hit=[L('hit_thread', T, VIOLET, ROSE, 0.8)],
  hold=[L('field_lane', G, VIOLET, ROSE)],
  snd=dict(fire=Q(X(('pluck', dict(root=311, notes=(0, -1, -3, -6), step=0.05, dur=0.6, damp=0.5)), ('whoosh', dict(dur=0.3, f0=3000, f1=500, q=2, body=0.2), 0.6)), H, 0.8),
           hold=Q(X(('hum', dict(dur=2.0, f=78, kind='thread'))), G, 0.2, 0.0, 0.0, 1)))
A('grand_warp',
  wind=[L('wind_thread', H, VIOLET, WHITE, 1.5), L('aura_power', S, VIOLET, CREAM)],
  fire=[L('muzzle_heavy', H, VIOLET, WHITE, 1.3)],
  land=[L('beam', B, WHITE, VIOLET, 0.7), L('burst_lane', G, VIOLET, WHITE), L('ground_crack', G, INDIGO, VIOLET, 1.0, 0.05), L('thread_line', B, VIOLET, CREAM, 0.5, 0.06)],
  hit=[L('hit_heavy', T, VIOLET, WHITE, 1.3)],
  snd=dict(wind=Q(X(('riser', dict(dur=1.5, f0=73, f1=587, air=0.6, trem=5, wave='saw', grit=0.2)), ('dark', dict(dur=1.5, f=37), 0.7),
                    ('pluck', dict(root=147, notes=(0, 3, 7, 12, 15, 19), step=0.22, dur=1.5, damp=0.4), 0.5)), H, 0.5),
           fire=Q(X(('stinger', dict(root=73, kind='minor', dur=1.4, weight=1.0)), ('boom', dict(weight=1.0, dur=1.2, crunch=0.4), 0.9), ('pluck', dict(root=73, notes=(0, 7, 12, 19, 24), step=0.0, dur=1.2, damp=0.15), 0.8),
                    ('whoosh', dict(dur=0.8, f0=200, f1=6000, q=2, body=0.4), 0.6)), H, 1.0)))
A('mending_line',
  wind=[L('wind_thread', H, GREEN, VIOLET)],
  fire=[L('muzzle_energy', H, GREEN, CREAM)],
  land=[L('thread_line', B, GREEN, CREAM, 0.3), L('burst_lane', G, GREEN, MINT, 0.5, 0.03)],
  snd=dict(fire=Q(X(('pluck', dict(root=392, notes=(0, 4, 7), step=0.05, dur=0.6, damp=0.4)), ('chime', dict(root=784, notes=(0, 7), step=0.05, dur=0.5, bright=0.3), 0.5, 0.05)), H, 0.75)))
A('warding_weave',
  wind=[L('wind_thread', H, GREEN, VIOLET)],
  fire=[L('muzzle_energy', H, GREEN, CREAM)],
  land=[L('burst_heal', G, GREEN, VIOLET)],
  pulse=[L('pulse_soft', G, GREEN, VIOLET)],
  hold=[L('field_heal', G, GREEN, VIOLET)],
  snd=dict(fire=Q(X(('pluck', dict(root=330, notes=(0, 4, 7, 11), step=0.07, dur=0.9, damp=0.3))), H, 0.7),
           pulse=Q(X(('pluck', dict(root=659, notes=(0, 4), step=0.05, dur=0.4, damp=0.5))), G, 0.3, 0.05),
           hold=Q(X(('hum', dict(dur=2.0, f=165, kind='warm'))), G, 0.2, 0.0, 0.0, 1)))
A('soothing_lane',
  wind=[L('wind_thread', H, GREEN, VIOLET)],
  fire=[L('muzzle_energy', H, GREEN, CREAM)],
  land=[L('thread_line', B, GREEN, MINT, 0.3), L('burst_lane', G, GREEN, MINT, 0.6, 0.03)],
  pulse=[L('pulse_soft', E, GREEN, MINT, 1.0)],
  hold=[L('field_lane', G, GREEN, MINT)],
  snd=dict(fire=Q(X(('pluck', dict(root=349, notes=(0, 4, 9, 12), step=0.06, dur=0.8, damp=0.3)), ('whoosh', dict(dur=0.3, f0=500, f1=2500, q=2, body=0.2), 0.4)), H, 0.7),
           hold=Q(X(('hum', dict(dur=2.0, f=175, kind='warm'))), G, 0.2, 0.0, 0.0, 1)))
A('life_weave',
  wind=[L('wind_thread', H, GREEN, CREAM, 1.2)],
  fire=[L('muzzle_heavy', H, GREEN, CREAM)],
  land=[L('beam', B, GREEN, MINT, 0.35), L('thread_line', B, CREAM, GREEN, 0.3, 0.04), L('burst_lane', G, GREEN, MINT, 1.0, 0.04)],
  snd=dict(wind=Q(X(('pluck', dict(root=262, notes=(0, 4, 7, 12, 16), step=0.19, dur=1.0, damp=0.4)), ('pad', dict(root=262, notes=(0, 7), dur=1.0), 0.5)), H, 0.4),
           fire=Q(X(('pluck', dict(root=262, notes=(0, 4, 7, 12, 16, 19), step=0.025, dur=1.0, damp=0.25)), ('chime', dict(root=1047, notes=(0, 4, 7), step=0.05, dur=0.9, bright=0.5), 0.6, 0.1),
                    ('stinger', dict(root=131, kind='major', dur=0.9, weight=0.6), 0.6)), H, 0.9)))
A('mirage_mender',
  wind=[L('wind_thread', H, GREEN, VIOLET)],
  fire=[L('muzzle_energy', H, GREEN, VIOLET)],
  land=[L('summon_pop', G, GREEN, VIOLET, 1.3), L('burst_heal', G, GREEN, VIOLET, 1.0, 0.05)],
  pulse=[L('pulse_soft', G, GREEN, VIOLET)],
  hold=[L('field_heal', G, GREEN, VIOLET), L('aura_stealth', G, VIOLET, GREEN)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.3, up=False)), ('pluck', dict(root=523, notes=(0, 3, 7, 10), step=0.05, dur=0.7, damp=0.4), 0.8, 0.05), ('pad', dict(root=262, notes=(0, 3, 7), dur=0.8), 0.5)), G, 0.75),
           pulse=Q(X(('pluck', dict(root=784, notes=(0, 3), step=0.05, dur=0.4, damp=0.5))), G, 0.3, 0.05)))
A('great_mending',
  wind=[L('wind_thread', H, GREEN, CREAM, 1.4), L('aura_power', S, GREEN, VIOLET)],
  fire=[L('muzzle_heavy', H, GREEN, CREAM)],
  land=[L('nova', G, GREEN, VIOLET), L('burst_heal', G, MINT, GREEN, 1.0, 0.1)],
  snd=dict(wind=Q(X(('pluck', dict(root=196, notes=(0, 4, 7, 12), step=0.11, dur=0.5, damp=0.4))), S, 0.4),
           fire=Q(X(('stinger', dict(root=98, kind='major', dur=1.4, weight=0.9)), ('pluck', dict(root=196, notes=(0, 4, 7, 12, 16, 19, 24), step=0.04, dur=1.4, damp=0.2), 0.9),
                    ('chime', dict(root=784, notes=(0, 4, 7, 12), step=0.08, dur=1.2, bright=0.6), 0.6, 0.15)), S, 1.0)))
A('snap',
  fire=[L('muzzle_energy', H, VIOLET, WHITE, 0.8)],
  land=[L('thread_line', B, VIOLET, WHITE, 0.15)],
  hit=[L('shatter', T, VIOLET, WHITE)],
  snd=dict(fire=Q(X(('snap', dict(f=880)), ('whoosh', dict(dur=0.1, f0=2000, f1=7000, q=4, body=0.0), 0.5)), H, 0.8),
           hit=Q('interrupt', T, 0.7)))
A('binding_thread',
  wind=[L('wind_thread', H, VIOLET, ICE)],
  fire=[L('muzzle_energy', H, VIOLET, ICE)],
  land=[L('thread_line', B, VIOLET, ICE, 0.3), L('burst_lane', G, VIOLET, ICE, 0.5, 0.03)],
  hit=[L('mark_tag', T, VIOLET, ICE, 0.8), L('hit_thread', T, VIOLET, ICE)],
  snd=dict(fire=Q(X(('pluck', dict(root=247, notes=(0, 1, 0, 1), step=0.04, dur=0.5, damp=0.6)), ('servo', dict(dur=0.25, f0=900, f1=300, steps=6), 0.3), ('shield', dict(dur=0.3, root=494), 0.4)), H, 0.8)))
A('quickweave',
  fire=[L('nova', S, GOLD, VIOLET, 1.4), L('gather', H, GOLD, WHITE)],
  hold=[L('aura_haste', S, GOLD, VIOLET)],
  snd=dict(fire=Q(X(('pluck', dict(root=392, notes=(0, 2, 4, 7, 9, 12, 14, 16), step=0.03, dur=0.7, damp=0.5)), ('stinger', dict(root=196, kind='major', dur=0.7, weight=0.6), 0.6),
                    ('whoosh', dict(dur=0.4, f0=500, f1=6000, q=3, body=0.0), 0.5)), S, 0.9)))
A('veil',
  fire=[L('blink_pop', S, ICE, VIOLET, 1.0)],
  hold=[L('aura_guard', S, ICE, VIOLET)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.7, root=440)), ('pluck', dict(root=220, notes=(0, 7, 12), step=0.06, dur=0.6, damp=0.3), 0.6)), S, 0.75)))
A('amplify',
  fire=[L('gather', H, VIOLET, WHITE), L('blink_pop', H, VIOLET, CREAM, 0.5, 0.18)],
  hold=[L('hand_glow', H, VIOLET, CREAM)],
  snd=dict(fire=Q(X(('pluck', dict(root=294, notes=(0, 12, 24), step=0.06, dur=0.6, damp=0.3)), ('riser', dict(dur=0.25, f0=587, f1=2349, air=0.2, trem=0, wave='sin', grit=0.0), 0.4)), H, 0.7)))
A('fade_step',
  fire=[L('blink_pop', F, VIOLET, ICE, 0.9), L('dash_trail', PA, VIOLET, ICE, 0.6), L('smoke_bomb', F, VIOLET, INDIGO, 0.6)],
  hold=[L('aura_guard', S, ICE, VIOLET)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.3, up=False)), ('pluck', dict(root=440, notes=(0, -3, -7), step=0.04, dur=0.5, damp=0.5), 0.7), ('shield', dict(dur=0.4, root=330), 0.4, 0.1)), F, 0.75)))

# =============================================================================================
# SHADE - twin claws: rose cuts out of indigo shadow, fast and quiet
# =============================================================================================

A('claw_strike',
  land=[L('claw_swipe', G, ROSE, INDIGO, 0.75)],
  hit=[L('hit_dark', T, ROSE, INDIGO, 0.8)],
  snd=dict(land=Q(X(('swish', dict(dur=0.09, f=5200, n=1, gap=0.0))), S, 0.5, 0.08)))
A('shadowstep',
  fire=[L('smoke_bomb', F, INDIGO, GREY, 0.6), L('dash_trail', PA, INDIGO, ROSE, 0.5), L('blink_pop', E, ROSE, INDIGO, 0.7, 0.04)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.2, up=False)), ('dark', dict(dur=0.25, f=90), 0.6), ('swish', dict(dur=0.12, f=3000, n=1, gap=0.0), 0.6)), S, 0.6)))
A('night_hunt',
  fire=[L('nova', S, ROSE, INDIGO, 1.6), L('smoke_bomb', S, INDIGO, GREY, 0.8)],
  hold=[L('aura_power', S, ROSE, INDIGO)],
  snd=dict(fire=Q(X(('dark', dict(dur=0.9, f=62)), ('stinger', dict(root=62, kind='minor', dur=1.0, weight=0.9), 0.8, 0.1), ('swish', dict(dur=0.2, f=4000, n=3, gap=0.09), 0.6, 0.05)), S, 0.95)))
A('shred',
  land=[L('claw_swipe', G, ROSE, INDIGO)],
  pulse=[L('claw_swipe', G, WHITE, ROSE, 0.9)],
  hit=[L('hit_dark', T, ROSE, INDIGO)],
  snd=dict(land=Q(X(('swish', dict(dur=0.08, f=5600, n=1, gap=0.0)), ('thud', dict(weight=0.3, f=160), 0.5)), S, 0.65, 0.07),
           pulse=Q(X(('swish', dict(dur=0.08, f=6200, n=1, gap=0.0)), ('thud', dict(weight=0.3, f=180), 0.5)), S, 0.65, 0.07)))
A('impale',
  land=[L('slash_line', G, ROSE, WHITE), L('claw_swipe', G, INDIGO, ROSE, 0.6)],
  hit=[L('hit_heavy', T, ROSE, INDIGO, 0.8)],
  snd=dict(land=Q(X(('stab', dict(weight=0.7)), ('swish', dict(dur=0.07, f=7000, n=1, gap=0.0), 0.6)), S, 0.8)))
A('eviscerate',
  land=[L('claw_swipe', G, WHITE, ROSE), L('claw_swipe', G, ROSE, INDIGO, 1.0, 0.06), L('slash_line', G, ROSE, INDIGO, 1.0, 0.03)],
  hit=[L('hit_heavy', T, ROSE, WHITE, 1.2)],
  snd=dict(land=Q(X(('swish', dict(dur=0.1, f=5000, n=3, gap=0.05)), ('stab', dict(weight=0.9), 1.0, 0.1), ('dark', dict(dur=0.3, f=70), 0.5, 0.1)), S, 0.95)))
A('whirling_claws',
  land=[L('slash_spin', G, ROSE, INDIGO), L('claw_swipe', G, INDIGO, ROSE, 1.0, 0.05)],
  hit=[L('hit_dark', T, ROSE, INDIGO)],
  snd=dict(land=Q(X(('swish', dict(dur=0.14, f=4200, n=4, gap=0.045)), ('whoosh', dict(dur=0.28, f0=600, f1=2800, q=2, body=0.3), 0.7)), S, 0.85)))
A('rupture',
  land=[L('claw_swipe', G, ROSE, INDIGO), L('slash_line', G, INDIGO, ROSE, 1.0, 0.04)],
  pulse=[],
  hit=[L('mark_tag', T, ROSE, INDIGO, 0.7), L('hit_dark', T, ROSE, INDIGO)],
  snd=dict(land=Q(X(('stab', dict(weight=0.6)), ('dark', dict(dur=0.4, f=82), 0.6), ('swish', dict(dur=0.12, f=3600, n=1, gap=0.0), 0.6)), S, 0.8)))
A('neutralize',
  land=[L('slash_arc', G, ROSE, INDIGO, 1.0), L('claw_swipe', G, INDIGO, ROSE, 0.9, 0.04)],
  hit=[L('hit_dark', T, ROSE, INDIGO)],
  snd=dict(land=Q(X(('swish', dict(dur=0.16, f=3800, n=1, gap=0.0)), ('whoosh', dict(dur=0.2, f0=900, f1=3200, q=2, body=0.2), 0.7)), S, 0.75)))
A('ruin',
  land=[L('slash_line', G, WHITE, ROSE), L('explosion', E, ROSE, INDIGO, 1.3, 0.03), L('ground_crack', G, INDIGO, ROSE, 1.0, 0.04)],
  hit=[L('hit_heavy', T, ROSE, INDIGO, 1.2)],
  snd=dict(land=Q(X(('stab', dict(weight=1.0)), ('boom', dict(weight=0.6, dur=0.4, crunch=0.7), 0.7, 0.03), ('swish', dict(dur=0.12, f=4500, n=1, gap=0.0), 0.7)), S, 0.95)))
A('phantom_cut',
  wind=[L('wind_dark', H, INDIGO, ROSE, 1.3)],
  land=[L('dash_trail', B, INDIGO, ROSE, 1.2), L('slash_line', G, WHITE, ROSE), L('burst_lane', G, ROSE, INDIGO, 1.0, 0.06), L('claw_swipe', E, ROSE, INDIGO, 1.5, 0.08)],
  hit=[L('hit_heavy', T, ROSE, WHITE, 1.3)],
  snd=dict(wind=Q(X(('dark', dict(dur=0.5, f=55)), ('riser', dict(dur=0.5, f0=2000, f1=5000, air=0.9, trem=0, wave='sin', grit=0.0), 0.3)), H, 0.4),
           land=Q(X(('swish', dict(dur=0.2, f=2600, n=1, gap=0.0)), ('stab', dict(weight=1.0), 1.0, 0.08), ('stinger', dict(root=62, kind='minor', dur=0.7, weight=0.8), 0.6, 0.08),
                    ('swish', dict(dur=0.08, f=7000, n=5, gap=0.035), 0.6, 0.1)), S, 1.0)))
A('feral_stance',
  fire=[L('smoke_bomb', S, INDIGO, GREY, 0.5), L('blink_pop', S, ROSE, INDIGO, 0.8)],
  hold=[L('aura_stance', S, ROSE, INDIGO)],
  snd=dict(fire=Q(X(('dark', dict(dur=0.5, f=73)), ('swish', dict(dur=0.1, f=4000, n=2, gap=0.08), 0.6)), S, 0.7)))
A('provoking_strike',
  land=[L('dash_trail', B, ROSE, INDIGO, 0.5), L('claw_swipe', E, ROSE, WHITE, 1.2)],
  hit=[L('flare', T, ROSE, GOLD, 0.8)],
  snd=dict(land=Q(X(('swish', dict(dur=0.12, f=4400, n=1, gap=0.0)), ('thud', dict(weight=0.6, f=120), 0.7, 0.02)), S, 0.75),
           hit=Q('taunt', T, 0.8)))
A('nano_skin',
  fire=[L('blink_pop', S, ICE, INDIGO, 1.0)],
  hold=[L('aura_guard', S, ICE, INDIGO)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.6, root=392)), ('servo', dict(dur=0.3, f0=1200, f1=2400, steps=8), 0.3)), S, 0.75)))
A('menacing_swipe',
  land=[L('slash_spin', G, ROSE, INDIGO), L('burst_circle', G, INDIGO, GREY, 1.0, 0.04)],
  hit=[L('hit_dark', T, ROSE, INDIGO)],
  snd=dict(land=Q(X(('swish', dict(dur=0.2, f=3000, n=1, gap=0.0)), ('dark', dict(dur=0.5, f=65), 0.8), ('whoosh', dict(dur=0.3, f0=400, f1=1800, q=2, body=0.5), 0.6)), S, 0.85)))
A('evasion',
  fire=[L('blink_pop', S, CREAM, INDIGO, 0.9), L('smoke_bomb', S, INDIGO, GREY, 0.5)],
  hold=[L('aura_haste', S, CREAM, INDIGO)],
  snd=dict(fire=Q(X(('swish', dict(dur=0.1, f=5000, n=3, gap=0.06)), ('gate', dict(dur=0.25, up=True), 0.6)), S, 0.7)))
A('stagger',
  land=[L('claw_swipe', G, VIOLET, INDIGO), L('burst_cone', G, VIOLET, INDIGO, 1.0, 0.02)],
  hit=[L('shatter', T, VIOLET, ROSE)],
  snd=dict(land=Q(X(('swish', dict(dur=0.08, f=4800, n=1, gap=0.0)), ('thud', dict(weight=0.8, f=100), 0.9, 0.02)), S, 0.8),
           hit=Q('interrupt', T, 0.7)))
A('hamstring',
  land=[L('slash_line', G, VIOLET, ROSE), L('claw_swipe', G, ROSE, INDIGO, 0.7)],
  hit=[L('mark_tag', T, VIOLET, ROSE, 0.7), L('hit_dark', T, VIOLET, ROSE)],
  snd=dict(land=Q(X(('swish', dict(dur=0.1, f=3400, n=1, gap=0.0)), ('stab', dict(weight=0.5), 0.8, 0.02), ('shield', dict(dur=0.25, root=311), 0.3)), S, 0.75)))
A('hunting_frenzy',
  fire=[L('nova', S, GOLD, ROSE, 1.4), L('smoke_bomb', S, INDIGO, GREY, 0.5)],
  hold=[L('aura_haste', S, GOLD, ROSE)],
  snd=dict(fire=Q(X(('dark', dict(dur=0.6, f=98)), ('swish', dict(dur=0.09, f=5000, n=6, gap=0.05), 0.7), ('stinger', dict(root=98, kind='power', dur=0.7, weight=0.7), 0.6, 0.1)), S, 0.9)))
A('smoke_veil',
  fire=[L('smoke_bomb', S, INDIGO, GREY, 1.2), L('blink_pop', S, INDIGO, ROSE, 0.7)],
  hold=[L('aura_stealth', S, INDIGO, GREY)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.5, f0=4000, f1=300, q=1.2, body=0.6)), ('dark', dict(dur=0.5, f=60), 0.6), ('gate', dict(dur=0.3, up=False), 0.5)), S, 0.75)))
A('adrenaline',
  fire=[L('gather', H, ROSE, WHITE), L('gather', C, GOLD, ROSE, 1.4)],
  snd=dict(fire=Q(X(('thud', dict(weight=0.6, f=70)), ('thud', dict(weight=0.6, f=75), 0.9, 0.16), ('swish', dict(dur=0.15, f=2500, n=1, gap=0.0), 0.5), ('riser', dict(dur=0.3, f0=300, f1=1200, air=0.3, trem=0, wave='sin', grit=0.0), 0.4)), S, 0.75)))
A('rending_flurry',
  land=[L('claw_swipe', G, WHITE, ROSE), L('claw_swipe', G, ROSE, INDIGO, 1.1, 0.05), L('slash_arc', G, ROSE, INDIGO, 1.0, 0.09)],
  hit=[L('hit_heavy', T, ROSE, INDIGO, 0.9)],
  snd=dict(land=Q(X(('swish', dict(dur=0.08, f=5500, n=5, gap=0.04)), ('stab', dict(weight=0.8), 0.9, 0.18)), S, 0.9)))
A('lunge',
  fire=[L('smoke_bomb', F, INDIGO, GREY, 0.5), L('dash_trail', PA, ROSE, INDIGO, 0.7)],
  land=[L('burst_circle', G, ROSE, INDIGO), L('claw_swipe', G, WHITE, ROSE, 0.6, 0.03)],
  hit=[L('hit_dark', T, ROSE, INDIGO)],
  snd=dict(fire=Q(X(('swish', dict(dur=0.25, f=2400, n=1, gap=0.0)), ('dark', dict(dur=0.3, f=80), 0.6)), F, 0.7),
           land=Q(X(('stab', dict(weight=0.9)), ('boom', dict(weight=0.5, dur=0.3, crunch=0.6), 0.6)), G, 0.85)))
A('vanishing_flip',
  fire=[L('smoke_bomb', F, INDIGO, GREY, 1.0), L('dash_trail', PA, INDIGO, GREY, 0.4)],
  hold=[L('aura_stealth', S, INDIGO, GREY)],
  snd=dict(fire=Q(X(('swish', dict(dur=0.18, f=3200, n=2, gap=0.1)), ('whoosh', dict(dur=0.4, f0=3000, f1=300, q=1.2, body=0.5), 0.7), ('gate', dict(dur=0.25, up=False), 0.5, 0.1)), F, 0.7)))

# =============================================================================================
# TINKERER - rifle and bots: yellow sparks and blue current, servos and beeps
# =============================================================================================

A('rifle_shot',
  fire=[L('muzzle_small', H, VOLT)],
  land=[L('tracer', B, VOLT, SKY, 0.05)],
  hit=[L('hit_spark', T, VOLT, SKY, 0.7)],
  snd=dict(fire=Q(X(('laser', dict(f0=2300, f1=700, dur=0.08, weight=0.4))), H, 0.5, 0.06)))
A('marking_dart',
  fire=[L('muzzle_small', H, VIOLET)],
  land=[L('tracer', B, VIOLET, SKY, 0.04)],
  hit=[L('mark_tag', T, VIOLET, SKY)],
  snd=dict(fire=Q(X(('laser', dict(f0=3200, f1=1800, dur=0.05, weight=0.1)), ('beep', dict(f=1568, n=1, gap=0.0, dur=0.04), 0.5, 0.05)), H, 0.45, 0.04),
           hit=Q(X(('beep', dict(f=1568, n=2, gap=0.07, dur=0.05))), T, 0.5)))
A('rocket_hop',
  fire=[L('jet_burst', F, SKY, WHITE, 1.0), L('dash_trail', PA, SKY, VOLT, 0.5)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.35, f0=200, f1=1500, q=1.2, body=1.0)), ('boom', dict(weight=0.4, dur=0.2, crunch=0.3), 0.6), ('servo', dict(dur=0.15, f0=400, f1=900, steps=3), 0.4)), S, 0.65)))
A('exo_surge',
  fire=[L('nova', S, VOLT, SKY, 1.6), L('summon_pop', S, VOLT, SKY, 1.0)],
  hold=[L('aura_power', S, VOLT, SKY)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.5, f0=150, f1=1200, steps=12)), ('stinger', dict(root=110, kind='power', dur=0.9, weight=0.9), 0.8, 0.3), ('zap', dict(dur=0.5, f=110, harsh=0.6), 0.6, 0.3),
                    ('beep', dict(f=1760, n=3, gap=0.06, dur=0.04), 0.4, 0.1)), S, 0.95)))
A('pulse_shot',
  wind=[L('wind_heat', H, VOLT, SKY)],
  fire=[L('muzzle_flash', H, VOLT, SKY)],
  land=[L('tracer', B, VOLT, WHITE, 0.12), L('beam', B, SKY, VOLT, 0.06)],
  hit=[L('hit_spark', T, VOLT, SKY, 1.1)],
  snd=dict(fire=Q(X(('laser', dict(f0=1800, f1=300, dur=0.16, weight=0.7)), ('boom', dict(weight=0.4, dur=0.2, crunch=0.3), 0.6)), H, 0.8)))
A('bolt_caster',
  wind=[L('wind_heat', H, VOLT, SKY)],
  fire=[L('muzzle_flash', H, SKY, VOLT)],
  land=[L('bolt_line', B, SKY, VOLT, 0.3)],
  hit=[L('hit_shock', T, SKY, VOLT)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.25, f=196, harsh=0.9)), ('laser', dict(f0=1200, f1=200, dur=0.2, weight=0.6), 0.8), ('whoosh', dict(dur=0.2, f0=4000, f1=800, q=2, body=0.0), 0.5)), H, 0.85)))
A('artillery_bot',
  fire=[L('summon_pop', H, VOLT, SKY, 0.8)],
  land=[L('strike_down', G, VOLT, WHITE), L('explosion', G, VOLT, SKY, 0.9, 0.06)],
  hit=[L('hit_spark', T, VOLT, SKY)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.3, f0=300, f1=800, steps=5)), ('beep', dict(f=880, n=3, gap=0.08, dur=0.05), 0.6, 0.1)), H, 0.65),
           land=Q(X(('laser', dict(f0=900, f1=250, dur=0.1, weight=0.5)), ('boom', dict(weight=0.65, dur=0.45, crunch=0.6), 0.9, 0.05)), G, 0.75, 0.06)))
A('shock_pulse',
  wind=[L('wind_heat', H, VOLT, SKY)],
  fire=[L('muzzle_scatter', H, SKY, VOLT)],
  land=[L('burst_cone', G, SKY, VOLT)],
  hit=[L('hit_shock', T, SKY, VOLT)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.3, f=147, harsh=0.8)), ('boom', dict(weight=0.5, dur=0.3, crunch=0.4), 0.7), ('whoosh', dict(dur=0.25, f0=5000, f1=600, q=1.5, body=0.2), 0.7)), H, 0.85)))
A('electrocute',
  wind=[L('wind_heat', H, SKY, VOLT)],
  fire=[L('muzzle_flash', H, SKY, VOLT)],
  land=[L('bolt_line', B, SKY, WHITE, 0.25)],
  pulse=[L('bolt_line', B, VOLT, SKY, 0.18)],
  hit=[L('hit_shock', T, SKY, VOLT)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.3, f=233, harsh=1.0)), ('laser', dict(f0=1500, f1=500, dur=0.12, weight=0.4), 0.6)), H, 0.8),
           pulse=Q(X(('zap', dict(dur=0.2, f=262, harsh=1.0))), H, 0.6, 0.06)))
A('mortar_strike',
  wind=[L('wind_heat', H, VOLT, SKY, 1.2)],
  fire=[L('muzzle_cannon', H, VOLT, SKY)],
  land=[L('strike_down', G, VOLT, WHITE), L('explosion', G, VOLT, SKY, 1.0, 0.06), L('burst_circle', G, SKY, GREY, 1.0, 0.1)],
  hit=[L('hit_heavy', T, VOLT, SKY, 0.9)],
  snd=dict(wind=Q(X(('servo', dict(dur=0.5, f0=200, f1=500, steps=6)), ('riser', dict(dur=1.0, f0=1800, f1=500, air=0.6, trem=0, wave='sin', grit=0.0), 0.5)), H, 0.4),
           fire=Q(X(('boom', dict(weight=0.6, dur=0.25, crunch=0.3)), ('laser', dict(f0=600, f1=150, dur=0.15, weight=0.6), 0.7)), H, 0.75),
           land=Q(X(('boom', dict(weight=1.0, dur=0.8, crunch=0.8)), ('zap', dict(dur=0.2, f=130, harsh=0.5), 0.4)), G, 0.95, 0.04, 0.05)))
A('flak_bot',
  fire=[L('summon_pop', H, VOLT, SKY, 0.8)],
  land=[L('explosion', G, VOLT, SKY, 0.7), L('burst_energy', G, SKY, VOLT, 0.9, 0.03)],
  hit=[L('hit_spark', T, VOLT, SKY, 0.8)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.25, f0=500, f1=1100, steps=4)), ('beep', dict(f=1175, n=2, gap=0.08, dur=0.05), 0.6, 0.1)), H, 0.65),
           land=Q(X(('volley', dict(n=3, gap=0.04, weight=0.4, crack=0.9, zing=0, tail=0.1)), ('boom', dict(weight=0.4, dur=0.3, crunch=0.5), 0.7)), G, 0.65, 0.06)))
A('obliterator',
  wind=[L('wind_heat', H, VOLT, SKY, 1.5), L('wind_arc', H, SKY, VOLT, 1.2), L('aura_power', S, VOLT, SKY)],
  fire=[L('muzzle_heavy', H, VOLT, SKY, 1.3)],
  land=[L('beam', B, WHITE, SKY, 0.6), L('bolt_line', B, VOLT, SKY, 0.5, 0.03), L('burst_lane', G, VOLT, SKY, 1.0, 0.04)],
  hit=[L('hit_heavy', T, VOLT, SKY, 1.3)],
  snd=dict(wind=Q(X(('servo', dict(dur=1.0, f0=120, f1=1400, steps=20)), ('riser', dict(dur=1.0, f0=110, f1=880, air=0.4, trem=24, wave='sqr', grit=0.4), 0.7)), H, 0.5),
           fire=Q(X(('laser', dict(f0=1400, f1=80, dur=0.5, weight=1.0)), ('boom', dict(weight=1.0, dur=1.0, crunch=0.6), 0.9), ('zap', dict(dur=0.6, f=98, harsh=1.0), 0.7),
                    ('stinger', dict(root=98, kind='power', dur=0.9, weight=1.0), 0.5)), H, 1.0)))
A('bulwark_mode',
  fire=[L('summon_pop', S, ICE, VOLT, 1.0)],
  hold=[L('aura_stance', S, ICE, VOLT)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.4, f0=800, f1=200, steps=6)), ('thud', dict(weight=0.9, f=70), 0.9, 0.3), ('shield', dict(dur=0.4, root=262), 0.5, 0.3)), S, 0.75)))
A('code_red',
  fire=[L('muzzle_flash', H, GOLD, VOLT)],
  land=[L('tracer', B, GOLD, VOLT, 0.1)],
  hit=[L('flare', T, GOLD, ROSE, 0.9)],
  snd=dict(fire=Q(X(('beep', dict(f=932, n=3, gap=0.06, dur=0.05)), ('laser', dict(f0=800, f1=1600, dur=0.15, weight=0.3), 0.7)), H, 0.75),
           hit=Q('taunt', T, 0.8)))
A('plating',
  fire=[L('summon_pop', S, ICE, STEEL, 0.9)],
  hold=[L('aura_guard', S, ICE, STEEL)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.35, f0=300, f1=700, steps=7)), ('blade', dict(weight=0.6, dur=0.1, ring=0.8, rev=0.0), 0.6, 0.1), ('blade', dict(weight=0.6, dur=0.1, ring=0.9, rev=0.0), 0.6, 0.22),
                    ('shield', dict(dur=0.4, root=330), 0.5, 0.25)), S, 0.75)))
A('bruiser_bot',
  fire=[L('summon_pop', H, VOLT, SKY, 0.8)],
  land=[L('burst_circle', G, VOLT, GREY), L('slash_spin', G, STEEL, VOLT, 0.8, 0.03)],
  hit=[L('hit_spark', T, VOLT, STEEL)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.35, f0=200, f1=500, steps=5)), ('beep', dict(f=587, n=2, gap=0.1, dur=0.06), 0.6, 0.1)), H, 0.65),
           land=Q(X(('thud', dict(weight=0.9, f=85)), ('blade', dict(weight=0.5, dur=0.12, ring=0.5, rev=0.0), 0.5), ('servo', dict(dur=0.12, f0=600, f1=300, steps=2), 0.3)), G, 0.65, 0.06)))
A('repair_bot',
  fire=[L('summon_pop', H, GREEN, VOLT, 0.8)],
  land=[L('burst_heal', G, GREEN, MINT)],
  pulse=[L('pulse_soft', G, GREEN, MINT)],
  hold=[L('field_heal', G, GREEN, MINT)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.3, f0=600, f1=1200, steps=5)), ('beep', dict(f=1319, n=3, gap=0.07, dur=0.05), 0.6, 0.1), ('chime', dict(root=659, notes=(0, 4, 7), step=0.06, dur=0.6, bright=0.3), 0.6, 0.15)), H, 0.7),
           pulse=Q(X(('beep', dict(f=1319, n=1, gap=0.0, dur=0.05)), ('chime', dict(root=1319, notes=(0, 7), step=0.04, dur=0.3, bright=0.2), 0.7)), S, 0.3, 0.05)))
A('zap',
  fire=[L('muzzle_flash', H, VIOLET, SKY, 0.8)],
  land=[L('bolt_line', B, VIOLET, SKY, 0.18)],
  hit=[L('shatter', T, VIOLET, SKY)],
  snd=dict(fire=Q(X(('zap', dict(dur=0.12, f=523, harsh=1.0)), ('laser', dict(f0=2600, f1=1300, dur=0.06, weight=0.2), 0.6)), H, 0.8),
           hit=Q('interrupt', T, 0.7)))
A('tether_mine',
  fire=[L('muzzle_flash', H, VIOLET, VOLT, 0.8)],
  land=[L('summon_pop', G, VIOLET, VOLT, 1.0), L('burst_energy', G, VIOLET, VOLT, 1.0, 0.04)],
  pulse=[L('burst_energy', G, VIOLET, SKY, 0.9)],
  hit=[L('hit_shock', T, VIOLET, VOLT, 0.8)],
  hold=[L('field_harm', G, VIOLET, VOLT)],
  snd=dict(fire=Q(X(('laser', dict(f0=700, f1=350, dur=0.1, weight=0.4)), ('servo', dict(dur=0.15, f0=400, f1=600, steps=2), 0.4)), H, 0.65),
           land=Q(X(('beep', dict(f=784, n=2, gap=0.09, dur=0.05)), ('zap', dict(dur=0.3, f=165, harsh=0.7), 0.8, 0.12), ('thud', dict(weight=0.5, f=100), 0.6, 0.12)), G, 0.75),
           pulse=Q(X(('beep', dict(f=784, n=1, gap=0.0, dur=0.04)), ('zap', dict(dur=0.2, f=185, harsh=0.7), 0.8, 0.05)), G, 0.6, 0.05)))
A('overclock_pulse',
  fire=[L('nova', S, GOLD, VOLT, 1.4), L('summon_pop', S, GOLD, SKY, 0.8)],
  hold=[L('aura_haste', S, GOLD, VOLT)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.6, f0=200, f1=2400, steps=16)), ('beep', dict(f=1760, n=5, gap=0.05, dur=0.03), 0.5, 0.1), ('stinger', dict(root=147, kind='major', dur=0.7, weight=0.6), 0.6, 0.3)), S, 0.9)))
A('personal_defense_unit',
  fire=[L('summon_pop', S, ICE, SKY, 1.0)],
  hold=[L('aura_guard', S, ICE, SKY)],
  snd=dict(fire=Q(X(('beep', dict(f=1047, n=2, gap=0.08, dur=0.05)), ('shield', dict(dur=0.6, root=349), 0.9, 0.1), ('zap', dict(dur=0.2, f=87, harsh=0.3), 0.4, 0.1)), S, 0.75)))
A('coolant_flush',
  fire=[L('jet_burst', H, ICE, WHITE, 0.8), L('smoke_bomb', S, ICE, WHITE, 0.6)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.6, f0=7000, f1=1500, q=1.0, body=0.0)), ('servo', dict(dur=0.2, f0=700, f1=300, steps=3), 0.4), ('thud', dict(weight=0.3, f=140), 0.5)), S, 0.7)))
A('recoil_jets',
  fire=[L('jet_burst', F, SKY, WHITE, 1.3), L('dash_trail', PA, SKY, VOLT, 0.6), L('smoke_bomb', F, GREY, WHITE, 0.5)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.45, f0=250, f1=2000, q=1.2, body=1.0)), ('boom', dict(weight=0.6, dur=0.3, crunch=0.4), 0.7), ('laser', dict(f0=400, f1=900, dur=0.2, weight=0.3), 0.4)), F, 0.75)))

# =============================================================================================
# the rest of each kit (code drop 44): the abilities the design document listed and the game did
# not have, and a big defensive for every class. Protection is ice blue, marks violet or the
# class's own colour, healing green.
# =============================================================================================

# ---- Gunslinger ----
A('ricochet_round',
  fire=[L('muzzle_flash', H, GOLD, AMBER)],
  land=[L('tracer', B, GOLD, AMBER, 0.06)],
  hit=[L('hit_spark', T, GOLD, AMBER)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.6, crack=0.7, zing=2200, tail=0.12)), ('pulse', dict(f=1760, dur=0.12, chirp=0.6, air=0.4), 0.4, 0.08),
                    ('pulse', dict(f=1480, dur=0.1, chirp=0.6, air=0.4), 0.3, 0.16)), H, 0.8)))
A('burning_round',
  fire=[L('muzzle_flash', H, AMBER, GOLD)],
  land=[L('tracer', B, AMBER, GOLD, 0.06)],
  hit=[L('hit_spark', T, AMBER, GOLD, 0.8)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.55, crack=0.6, zing=1400, tail=0.15)), ('zap', dict(dur=0.25, f=120, harsh=0.4), 0.4, 0.04)), H, 0.75)))
A('slow_drip',
  fire=[L('muzzle_small', H, GREEN, MINT)],
  land=[L('tracer', B, GREEN, MINT, 0.06)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.25, crack=0.3, zing=2600, tail=0.05)), ('chime', dict(root=659, notes=(0, 7), step=0.12, dur=0.6, bright=0.2), 0.6, 0.03)), H, 0.6)))
A('kevlar_mist',
  fire=[L('muzzle_small', H, ICE, SKY)],
  land=[L('pulse_soft', G, ICE, SKY), L('smoke_bomb', G, ICE, WHITE, 0.8)],
  hold=[L('field_heal', G, ICE, SKY)],
  snd=dict(land=Q(X(('whoosh', dict(dur=0.45, f0=4000, f1=900, q=1.0, body=0.2)), ('shield', dict(dur=0.5, root=440), 0.7, 0.05)), G, 0.7),
           hold=Q(X(('hum', dict(dur=2.0, f=147, kind='cold'))), G, 0.18, 0.0, 0.0, 1)))
A('smoke_shell',
  land=[L('smoke_bomb', G, GREY, ICE)],
  hold=[L('field_heal', G, GREY, ICE, 0.9)],
  snd=dict(land=Q(X(('whoosh', dict(dur=0.5, f0=3000, f1=400, q=0.9, body=0.6)), ('thud', dict(weight=0.4, f=120), 0.5)), G, 0.65),
           hold=Q(X(('rush', dict(dur=1.0, kind='wind'))), G, 0.15, 0.0, 0.0, 1)))
A('bounty_mark',
  fire=[L('muzzle_small', H, VIOLET)],
  land=[L('tracer', B, VIOLET, GOLD, 0.05)],
  hit=[L('mark_tag', T, VIOLET, GOLD)],
  snd=dict(fire=Q(X(('shot', dict(weight=0.3, crack=0.4, zing=2000, tail=0.06)), ('beep', dict(f=1568, n=2, gap=0.07, dur=0.05), 0.6, 0.05)), H, 0.65)))
A('hot_reload',
  fire=[L('gather', H, GOLD, AMBER)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.3, f0=500, f1=1200, steps=6)), ('snap', dict(f=1320), 0.6, 0.3), ('shot', dict(weight=0.2, crack=0.5, zing=0, tail=0.05), 0.4, 0.34)), H, 0.7)))
A('spellward',
  fire=[L('nova', S, ICE, SKY, 0.6), L('gather', H, ICE, WHITE)],
  hold=[L('aura_guard', S, ICE, SKY)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.7, root=392)), ('stinger', dict(root=196, kind='power', dur=0.6, weight=0.6), 0.5)), S, 0.8)))

# ---- Vanguard: everything that lands several times bites with the chain ----
A('revving_slash',
  land=[L('slash_line', G, STEEL, AMBER)],
  pulse=[L('slash_line', G, AMBER, STEEL, 0.9)],
  hit=[L('hit_slash', T, AMBER, STEEL, 0.8)],
  snd=dict(fire=Q(X(('rev', dict(dur=0.5, rpm0=70, rpm1=150))), H, 0.6),
           land=Q(X(('blade', dict(weight=0.5, dur=0.14, ring=0.3, rev=0.6))), G, 0.6, 0.06),
           pulse=Q(X(('blade', dict(weight=0.4, dur=0.1, ring=0.2, rev=0.7))), G, 0.45, 0.08)))
A('serrate',
  land=[L('claw_swipe', G, STEEL, ROSE)],
  hit=[L('hit_slash', T, ROSE, STEEL)],
  snd=dict(land=Q(X(('blade', dict(weight=0.6, dur=0.16, ring=0.4, rev=0.5)), ('rev', dict(dur=0.25, rpm0=90, rpm1=140), 0.4)), G, 0.7, 0.05)))
A('grit',
  fire=[L('nova', S, STEEL, ICE, 0.5)],
  hold=[L('aura_guard', S, STEEL, ICE)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.5, root=330)), ('thud', dict(weight=0.6, f=110), 0.6)), S, 0.7)))
A('steel_curtain',
  land=[L('pulse_soft', G, STEEL, ICE), L('nova', G, STEEL, AMBER, 0.6)],
  hold=[L('field_heal', G, STEEL, ICE)],
  snd=dict(land=Q(X(('boom', dict(weight=0.6, dur=0.4, crunch=0.4)), ('shield', dict(dur=0.6, root=262), 0.7, 0.05)), G, 0.8),
           hold=Q(X(('hum', dict(dur=2.0, f=98, kind='warm'))), G, 0.18, 0.0, 0.0, 1)))
A('unbroken',
  fire=[L('nova', S, STEEL, AMBER, 0.8), L('gather', C, AMBER, STEEL)],
  hold=[L('aura_stance', S, AMBER, STEEL)],
  snd=dict(fire=Q(X(('stinger', dict(root=147, kind='power', dur=0.9, weight=0.9)), ('boom', dict(weight=0.7, dur=0.5, crunch=0.5), 0.6)), S, 0.9)))
A('tether_shot',
  fire=[L('muzzle_cannon', H, STEEL, VIOLET)],
  land=[L('bolt_line', B, VIOLET, STEEL, 0.18)],
  hit=[L('hit_shock', T, VIOLET, STEEL)],
  snd=dict(fire=Q(X(('plasma', dict(weight=0.5, f0=700, f1=180, dur=0.25)), ('zap', dict(dur=0.15, f=200, harsh=0.5), 0.5)), H, 0.7)))
A('prime_the_engine',
  fire=[L('gather', H, AMBER, STEEL)],
  snd=dict(fire=Q(X(('rev', dict(dur=0.7, rpm0=40, rpm1=160)), ('riser', dict(dur=0.5, f0=200, f1=800, air=0.3, trem=12, wave='saw', grit=0.3), 0.4)), H, 0.7)))
A('break_free',
  fire=[L('blink_pop', S, STEEL, WHITE)],
  hold=[L('aura_haste', S, STEEL, AMBER)],
  snd=dict(fire=Q(X(('swish', dict(dur=0.2, f=3000, n=2, gap=0.08)), ('thud', dict(weight=0.6, f=120), 0.6)), S, 0.7)))
A('marking_flare',
  fire=[L('muzzle_cannon', H, AMBER, STEEL)],
  land=[L('tracer', B, AMBER, STEEL, 0.08)],
  hit=[L('mark_tag', T, AMBER, VIOLET)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.35, f0=500, f1=3000, q=2.0, body=0.3)), ('beep', dict(f=1175, n=3, gap=0.06, dur=0.05), 0.5, 0.1)), H, 0.7)))

# ---- Mender ----
A('barrier_field',
  land=[L('burst_heal', G, ICE, AQUA)],
  snd=dict(land=Q(X(('shield', dict(dur=0.6, root=523)), ('pulse', dict(f=1047, dur=0.2, chirp=1.2, air=0.3), 0.5)), G, 0.75)))
A('protection_probes',
  land=[L('pulse_soft', G, ICE, AQUA), L('summon_pop', S, AQUA, ICE, 0.7)],
  snd=dict(land=Q(X(('beep', dict(f=1319, n=3, gap=0.06, dur=0.05)), ('shield', dict(dur=0.5, root=659), 0.7, 0.1)), S, 0.7)))
A('stasis_shell',
  fire=[L('nova', S, AQUA, ICE, 0.6)],
  hold=[L('aura_guard', S, AQUA, ICE)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.25, f0=900, f1=300, steps=4)), ('shield', dict(dur=0.7, root=440), 0.8, 0.1)), S, 0.8)))

# ---- Weaver ----
A('woven_shield',
  land=[L('burst_heal', G, ICE, VIOLET)],
  snd=dict(land=Q(X(('pluck', dict(root=392, notes=(0, 7, 12, 19), step=0.05, dur=0.8, damp=0.4)), ('shield', dict(dur=0.7, root=392), 0.6, 0.1)), G, 0.8)))
A('phantom_refuge',
  fire=[L('smoke_bomb', S, VIOLET, INDIGO, 0.8)],
  hold=[L('aura_stealth', S, VIOLET, ICE)],
  snd=dict(fire=Q(X(('pluck', dict(root=294, notes=(0, -5, -12), step=0.06, dur=0.6, damp=0.5)), ('dark', dict(dur=0.5, f=75), 0.5), ('shield', dict(dur=0.5, root=294), 0.4, 0.1)), S, 0.8)))

# ---- Shade ----
A('decoy_field',
  land=[L('smoke_bomb', G, INDIGO, GREY), L('pulse_soft', G, INDIGO, ICE)],
  hold=[L('field_heal', G, INDIGO, ICE)],
  snd=dict(land=Q(X(('dark', dict(dur=0.5, f=70)), ('swish', dict(dur=0.15, f=3500, n=3, gap=0.07), 0.6)), G, 0.7),
           hold=Q(X(('hum', dict(dur=2.0, f=110, kind='cold'))), G, 0.15, 0.0, 0.0, 1)))
A('last_breath',
  fire=[L('nova', S, ROSE, INDIGO, 0.8)],
  hold=[L('aura_stance', S, ROSE, INDIGO)],
  snd=dict(fire=Q(X(('stinger', dict(root=131, kind='power', dur=0.9, weight=0.8)), ('dark', dict(dur=0.6, f=60), 0.6)), S, 0.85)))

# ---- Tinkerer ----
A('shield_wall_bot',
  land=[L('summon_pop', G, SKY, ICE), L('pulse_soft', G, SKY, ICE)],
  hold=[L('field_heal', G, SKY, ICE)],
  snd=dict(land=Q(X(('servo', dict(dur=0.3, f0=300, f1=900, steps=5)), ('shield', dict(dur=0.6, root=349), 0.7, 0.1)), G, 0.75),
           hold=Q(X(('hum', dict(dur=1.5, f=110, kind='buzz'))), G, 0.15, 0.0, 0.0, 1)))
A('hardlight_bastion',
  fire=[L('nova', S, SKY, VOLT, 0.8)],
  hold=[L('aura_guard', S, SKY, ICE)],
  snd=dict(fire=Q(X(('shield', dict(dur=0.8, root=262)), ('boom', dict(weight=0.6, dur=0.5, crunch=0.4), 0.6), ('servo', dict(dur=0.3, f0=300, f1=1200, steps=6), 0.4)), S, 0.9)))

# =============================================================================================
# enemies: the sparring dummy's two attacks, and what any enemy attack lands with, by shape.
# Red and orange are theirs alone.
# =============================================================================================

A('dummy_sweep', land=[L('burst_cone', G, RED, ORANGE)], snd=dict(land=Q('enemy_land', G, 0.8)))
A('dummy_slam', land=[L('burst_circle', G, RED, ORANGE)], snd=dict(land=Q('enemy_land', G, 0.8)))
ENEMY = OrderedDict()
ENEMY['circle'] = dict(layers=[L('burst_circle', G, RED, ORANGE), L('explosion', G, ORANGE, RED, 0.6, 0.03)])
ENEMY['cone'] = dict(layers=[L('burst_cone', G, RED, ORANGE)])
ENEMY['rect'] = dict(layers=[L('burst_lane', G, RED, ORANGE)])
ENEMY['ring'] = dict(layers=[L('burst_ring', G, RED, ORANGE)])

# =============================================================================================
# movement (EwMotion, the movement pivot of 27 November 2026): each class's jump in the air, the
# slide and landings. A move has a fire stage, the moment it starts, and a hold stage, what runs
# on the player while it lasts. A class's move is in that class's movement colours; the slide
# and landings are cream, the colour of movement on the icons.
# =============================================================================================
MOVES = OrderedDict()


def M(key, fire=None, hold=None, snd=None):
    assert key not in MOVES, key
    cues = {}
    for stage, value in (snd or {}).items():
        assert stage in ('fire', 'hold'), (key, stage)
        cues[stage] = value if isinstance(value, list) and value and isinstance(value[0], dict) else [value]
    MOVES[key] = dict(stages=dict(fire=fire or [], hold=hold or []), cues=cues)


# Gunslinger, Triple Jump: a crack of air under the boots
M('triple',
  fire=[L('boot_pop', S, GOLD, CREAM)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.18, f0=500, f1=2600, q=2.5, body=0.2)), ('shot', dict(weight=0.15, crack=0.3, zing=2900, tail=0.05), 0.35)), S, 0.5, 0.06)))
# Vanguard, Catapult Lift: a rocket burst and jets for a moment
M('catapult',
  fire=[L('jet_burst', S, STEEL, AMBER, 1.2), L('boot_pop', S, AMBER, STEEL, 1.3)],
  hold=[L('jet_trail', S, STEEL, AMBER)],
  snd=dict(fire=Q(X(('boom', dict(weight=0.6, dur=0.35, crunch=0.4)), ('whoosh', dict(dur=0.5, f0=180, f1=1600, q=1.0, body=1.0), 0.8),
                    ('rev', dict(dur=0.3, rpm0=60, rpm1=140), 0.4)), S, 0.8),
           hold=Q(X(('rush', dict(dur=1.0, kind='jet'))), S, 0.35, 0.0, 0.0, 1)))
# the Vanguard's slam: the dive, then the ground breaks
M('slam',
  fire=[L('boot_pop', S, AMBER, STEEL, 0.8)],
  hold=[L('jet_trail', S, AMBER, STEEL, 0.8)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.5, f0=2400, f1=200, q=1.2, body=0.8)), ('rev', dict(dur=0.25, rpm0=120, rpm1=60), 0.3)), S, 0.7)))
M('impact',
  fire=[L('slam_wave', S, STEEL, AMBER)],
  snd=dict(fire=Q(X(('boom', dict(weight=1.0, dur=0.7, crunch=0.8)), ('thud', dict(weight=1.0, f=70), 0.9),
                    ('blade', dict(weight=0.3, dur=0.2, ring=0.6, rev=0.0), 0.3, 0.02)), S, 0.95)))
# Mender, Burst Glide: a soft burst and a trail of motes and petals
M('glide',
  fire=[L('boot_pop', S, AQUA, MINT, 1.2)],
  hold=[L('glide_trail', S, AQUA, MINT)],
  snd=dict(fire=Q(X(('whoosh', dict(dur=0.35, f0=300, f1=2400, q=1.5, body=0.3)), ('pulse', dict(f=880, dur=0.2, chirp=1.5, air=0.5), 0.5)), S, 0.6),
           hold=Q(X(('rush', dict(dur=1.0, kind='wind'))), S, 0.3, 0.0, 0.0, 1)))
# Weaver, Thread Pull: the thread snaps taut from the hand to where it caught, and pulls
M('thread',
  fire=[L('thread_line', B, VIOLET, CREAM, 0.12), L('hit_thread', E, VIOLET, CREAM)],
  hold=[L('glide_trail', S, VIOLET, CREAM, 0.8)],
  snd=dict(fire=Q(X(('snap', dict(f=990)), ('pluck', dict(root=294, notes=(0, 7, 12), step=0.02, dur=0.5, damp=0.4), 0.7),
                    ('whoosh', dict(dur=0.3, f0=600, f1=3000, q=2.0, body=0.0), 0.4)), H, 0.7),
           hold=Q(X(('hum', dict(dur=1.0, f=147, kind='thread'))), S, 0.25, 0.0, 0.0, 1)))
# the Weaver's plain hop, when the thread is on cooldown or catches nothing
M('hop',
  fire=[L('boot_pop', S, VIOLET, CREAM, 0.8)],
  snd=dict(fire=Q(X(('pluck', dict(root=392, notes=(0, 7), step=0.03, dur=0.3, damp=0.6)), ('whoosh', dict(dur=0.15, f0=600, f1=2400, q=2.0, body=0.0), 0.4)), S, 0.45)))
# Shade, Shadow Blink: gone in smoke, back a few metres on
M('blink',
  fire=[L('blink_pop', F, INDIGO, ROSE, 0.9), L('dash_trail', PA, INDIGO, ROSE, 0.5), L('blink_pop', E, ROSE, INDIGO, 0.8, 0.03)],
  snd=dict(fire=Q(X(('gate', dict(dur=0.2, up=True)), ('dark', dict(dur=0.25, f=80), 0.5), ('swish', dict(dur=0.1, f=4200, n=1, gap=0.0), 0.6)), S, 0.6)))
# Tinkerer, Hover Jets: twin jets that hold the player up
M('hover',
  fire=[L('jet_burst', S, SKY, VOLT)],
  hold=[L('jet_trail', S, SKY, VOLT)],
  snd=dict(fire=Q(X(('servo', dict(dur=0.2, f0=400, f1=1000, steps=4)), ('whoosh', dict(dur=0.4, f0=200, f1=1400, q=1.2, body=0.8), 0.8)), S, 0.55),
           hold=Q(X(('rush', dict(dur=1.0, kind='jet'))), S, 0.3, 0.0, 0.0, 1)))
# the slide, for every class
M('slide',
  fire=[L('land_dust', S, CREAM, GREY, 0.8)],
  hold=[L('slide_dust', S, CREAM, GREY)],
  snd=dict(fire=Q(X(('swish', dict(dur=0.2, f=2500, n=1, gap=0.0)), ('thud', dict(weight=0.3, f=150), 0.5)), S, 0.5),
           hold=Q(X(('rush', dict(dur=1.0, kind='scrape'))), S, 0.3, 0.0, 0.0, 1)))
# landings: dust for any drop worth seeing, a heavier ring and thud from high up
M('land',
  fire=[L('land_dust', S, CREAM, GREY, 0.8)],
  snd=dict(fire=Q(X(('thud', dict(weight=0.4, f=140)), ('swish', dict(dur=0.08, f=2000, n=1, gap=0.0), 0.3)), S, 0.35, 0.08)))
M('land_hard',
  fire=[L('land_dust', S, CREAM, GREY, 1.4)],
  snd=dict(fire=Q(X(('thud', dict(weight=0.9, f=90)), ('boom', dict(weight=0.4, dur=0.3, crunch=0.5), 0.5)), S, 0.7, 0.06)))


def abilities():
    with open(os.path.join(DATA, 'abilities.csv'), newline='') as f:
        return list(csv.DictReader(f))


def check():
    rows = abilities()
    keys = [r['key'] for r in rows]
    for key in FX:
        assert key in keys, key + ' is not an ability'
    for r in rows[1:]:
        key = r['key']
        assert key in FX, key + ' has no effects'
        fx = FX[key]
        if r['class'] == 'enemy':
            continue
        stages = fx['stages']
        shape = r['shape']
        flags = r['flags'].split()
        cast = float(r['cast'])
        hold = float(r['hold'])
        # a wind-up needs something to wind: a cast, a hold, or the Weaver's weapon, which fills for 0.45 s
        if stages['wind']:
            assert cast > 0 or hold > 0 or key == 'thread_bolt', key + ': a wind-up on an instant ability'
        if cast >= 0.4 and 'channel' not in flags:
            assert stages['wind'], key + ': a cast of 0.4 s or more needs a wind-up'
        if shape != 'none' and 'channel' not in flags and key != 'emitter_pulse':
            assert stages['land'], key + ': it lands and shows nothing'
        if shape == 'none':
            assert stages['fire'], key + ': it does something and shows nothing'
            assert not stages['land'], key + ': nothing to land'
        # a layer fitted to a shape needs a shape of that kind
        for stage in STAGES:
            for layer in (stages[stage] or []):
                fit = LOOKS[layer['look']]['fit']
                if layer['anchor'] == G:
                    if fit == 'cone':
                        assert shape == 'cone', (key, layer['look'])
                    if fit == 'ring':
                        assert shape == 'ring', (key, layer['look'])
                    if fit == 'lane':
                        assert shape == 'rect', (key, layer['look'])
                    assert shape != 'none', (key, layer['look'])
                loop = LOOKS[layer['look']]['loop']
                if stage in ('wind', 'hold'):
                    assert loop or stage == 'wind', (key, stage, layer['look'], 'only a looping look can stay')
                else:
                    assert not loop or layer['look'] == 'field_storm', (key, stage, layer['look'], 'a looping look in a one-off stage')
        heals = 'heal' in flags
        if heals:
            assert not stages['hit'], key + ': a heal shows the shared heal hit'
        elif r['hits'] != 'none':
            assert stages['hit'], key + ': it strikes and shows no hit'
        # sound: everything is heard when it is let go or lands
        cues = fx['cues']
        assert cues, key + ' makes no sound'
        assert ('fire' in cues) or ('land' in cues) or ('hold' in cues), key + ': no sound when it goes off'
        if cast >= 0.8 and 'channel' not in flags:
            assert 'wind' in cues, key + ': a long cast with no rising sound of its own'


check()


def check_moves():
    for key, mv in MOVES.items():
        for layer in mv['stages']['fire']:
            assert not LOOKS[layer['look']]['loop'], (key, layer['look'], 'a looping look in a one-off stage')
        for layer in mv['stages']['hold']:
            assert LOOKS[layer['look']]['loop'], (key, layer['look'], 'only a looping look can stay')
            assert layer['anchor'] in (H, S, C), (key, layer['look'], 'what lasts rides on the player')
        assert 'fire' in mv['cues'], key + ' makes no sound when it starts'
        for c in mv['cues'].get('hold', []):
            assert c['loop'], key + ': what lasts loops its sound'
        for c in mv['cues'].get('fire', []):
            assert not c['loop'], key + ': a one-off sound'


check_moves()


def move_cue_lists(key):
    """Each stage's sound cues for one move, with the name of its clip."""
    out = OrderedDict((stage, []) for stage in STAGES)
    for stage in ('fire', 'hold'):
        for i, cue in enumerate(MOVES[key]['cues'].get(stage, [])):
            c = dict(cue)
            if isinstance(c['spec'], str):
                assert c['spec'] in SHARED, (key, c['spec'])
                c['clip'] = c['spec']
            else:
                c['clip'] = c['name'] or ('move_' + key + '_' + stage + ('' if i == 0 else '_' + str(i + 1)))
            out[stage].append(c)
    return out


def move_budget(key):
    """Particles at the busiest moment of a move: its start, or while it lasts. Own and everyone else's."""
    stages = MOVES[key]['stages']
    out = []
    for tier in (1, 0):
        worst = 0.0
        for name in ('fire', 'hold'):
            total = 0.0
            for layer in stages[name]:
                lite, full = particle_counts(LOOKS[layer['look']])
                total += full if tier == 1 else lite
            worst = max(worst, total)
        out.append(worst)
    return out[0], out[1]


def cue_lists(row):
    """Every stage's sound cues for one ability, each with the name of its clip, and the defaults added:
    the class's hit confirm on anything that deals damage, and the class's rising sound on a short cast."""
    key = row['key']
    cls = row['class']
    flags = row['flags'].split()
    out = OrderedDict((stage, []) for stage in STAGES)
    for stage in STAGES:
        given = FX[key]['cues'].get(stage, [])
        for i, cue in enumerate(given):
            c = dict(cue)
            if isinstance(c['spec'], str):
                assert c['spec'] in SHARED, (key, c['spec'])
                c['clip'] = c['spec']
            else:
                c['clip'] = c['name'] or (key + '_' + stage + ('' if i == 0 else '_' + str(i + 1)))
            out[stage].append(c)
    damages = row['hits'] != 'none' and 'heal' not in flags and float(row['power']) > 0
    if damages and HIT_CUE.get(cls):
        out['hit'].insert(0, dict(Q(HIT_CUE[cls], T, 0.34, 0.09), clip=HIT_CUE[cls]))
    if float(row['cast']) >= 0.3 and not out['wind'] and cls in WIND_CUE and 'channel' not in flags:
        out['wind'].append(dict(Q(WIND_CUE[cls], H, 0.3, 0.03), clip=WIND_CUE[cls]))
    return out


def all_clips():
    """Every clip to synthesise: its name and its layers."""
    clips = OrderedDict()
    for name, spec in SHARED.items():
        clips[name] = dict(spec=spec, loop=0)
    for row in abilities()[1:]:
        for stage, cues in cue_lists(row).items():
            for c in cues:
                if isinstance(c['spec'], str):
                    continue
                assert c['clip'] not in clips, c['clip']
                clips[c['clip']] = dict(spec=c['spec'], loop=c['loop'])
    for key in MOVES:
        for stage, cues in move_cue_lists(key).items():
            for c in cues:
                if isinstance(c['spec'], str):
                    continue
                assert c['clip'] not in clips, c['clip']
                clips[c['clip']] = dict(spec=c['spec'], loop=c['loop'])
    return clips


def budget(key):
    """Particles alive at once, at the busiest moment, for the three tiers of section 18."""
    stages = FX[key]['stages']

    def total(names, tier):
        lite = 0.0
        full = 0.0
        for name in names:
            layers = stages[name]
            if layers is None:
                layers = stages['land']
            for layer in layers:
                a, b = particle_counts(LOOKS[layer['look']])
                lite += a
                full += b
        return full if tier == 0 else lite
    own = max(total(('wind',), 0), total(('fire', 'land', 'hit'), 0), total(('pulse', 'hold', 'hit'), 0))
    # a party member's: the lite parts of everything, and the first landing layer in full
    first = 0.0
    if stages['land']:
        lite, full = particle_counts(LOOKS[stages['land'][0]['look']])
        first = full - lite
    party = max(total(('wind',), 1), total(('fire', 'land'), 1) + first, total(('pulse', 'hold'), 1))
    others = max(total(('fire', 'land'), 1), total(('pulse', 'hold'), 1))
    return own, party, others


if __name__ == '__main__':
    worst = (0, 0, 0)
    for key in FX:
        own, party, others = budget(key)
        worst = (max(worst[0], own), max(worst[1], party), max(worst[2], others))
        layers = sum(len(v or []) for v in FX[key]['stages'].values())
        print('%-22s layers %2d  particles: own %3d, party %3d, others %3d' % (key, layers, own, party, others))
    print(len(FX), 'abilities. The most particles: own %d, party %d, others %d (the budget is 150, 60, 20)' % worst)
    for key in MOVES:
        own, others = move_budget(key)
        print('move %-17s particles: own %3d, others %3d' % (key, own, others))
