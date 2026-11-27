"""The kits of the Mender, the Weaver, the Shade and the Tinkerer, in one place, written into the game's
tables. Run it after changing a kit, then run bake.py and make_ability_page.py:

    python3 Tools/data/class_kits.py
    python3 Tools/data/bake.py
    python3 Tools/ui/make_ability_page.py
    python3 Tools/ui/make_class_icons.py
    python3 Tools/ui/make_ui_art.py

It rewrites these four classes' rows in Data/abilities.csv (keeping every other row and every id) and their
rows in Tools/ui/ability_page.json. The design document's class table sets each class's weapon, VR verb,
resource and roles; the rest follows WildStar's Medic, Esper, Stalker and Engineer, with WoW and Final
Fantasy XIV where WildStar is silent. A row marked built=False is designed but waits for a system the game
does not have yet (shields), so it goes on the tablet's page and not into the ability table.

Power is in Gunslinger shots. A finisher's power is per point of resource spent.
"""
import csv
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
CSV = os.path.join(ROOT, 'Data', 'abilities.csv')
PAGE = os.path.join(ROOT, 'Tools', 'ui', 'ability_page.json')

RESOURCE = {'mender': 'CELLS', 'weaver': 'FOCUS', 'shade': 'EDGE', 'tinkerer': 'HEAT'}

# weapon, mobility and signature rows: key, name, slot, shape, a, b, repeat, cooldown, gain, power, hits, flags, note
CORE = {
    'mender': [
        ('emitter_pulse', 'Emitter Pulse', 'weapon', 'cone', 10, 60, 0.3, 0, 0.05, 0.4, 'all', '',
         'A constant emission: while a trigger is held its emitter holds a cone in front of the Mender that hits every foe in it every 0.3 s, as WildStar\'s Medic channelled Discharge. Aim both at the same foe and the overlap hits 30% harder. A twentieth of a Cell a hit'),
        ('phase_step', 'Phase Step', 'mobility', 'none', 0, 0, 0, 2, 0, 0, 'none', 'dash', 'The Mender\'s dash, with a dash charge'),
        ('full_charge', 'Full Charge', 'signature', 'none', 0, 0, 0, 50, 0, 0, 'none', '',
         'All four Cells at once and 10 s of 20% more healing and damage. The cooldown starts when it ends'),
    ],
    'weaver': [
        ('thread_bolt', 'Thread Bolt', 'weapon', 'rect', 30, 1.2, 0.9, 0, 0, 2.2, 'first', '',
         'A bolt from the focus: its 30 m line fills for 0.45 s, following the aim, then hits the first foe on it. Free: Focus is only for abilities'),
        ('unravel', 'Unravel', 'mobility', 'none', 0, 0, 0, 2, 0, 0, 'none', 'dash', 'The Weaver\'s dash, with a dash charge'),
        ('tapestry', 'Tapestry', 'signature', 'none', 0, 0, 0, 50, 0, 0, 'none', '',
         '10 s in which abilities cost no Focus, every line is amplified and everything deals 20% more. The cooldown starts when it ends'),
    ],
    'shade': [
        ('claw_strike', 'Claw Strike', 'weapon', 'rect', 3, 1.5, 0.7, 0, 0.2, 0.8, 'first', '',
         'Alternating strikes, one claw a trigger, every 0.7 s: half as fast as first built, by the owner. From behind a foe every Shade hit deals 20% more. A fifth of an Edge a hit'),
        ('rending_flurry', 'Rending Flurry', 'none', 'cone', 4, 100, 0, 0, 1, 2.4, 'all', '',
         'Desktop: the fifth hit of the claw combo. A flurry in a 100-degree cone of 4 m: 2.4 shots to every foe in it, and a whole Edge'),
        ('shadowstep', 'Shadowstep', 'mobility', 'none', 0, 0, 0, 2, 0, 0, 'none', 'dash', 'The Shade\'s dash, with a dash charge'),
        ('night_hunt', 'Night Hunt', 'signature', 'none', 0, 0, 0, 50, 0, 0, 'none', '',
         '10 s of Edge built twice as fast and 20% more damage. The cooldown starts when it ends'),
    ],
    'tinkerer': [
        ('rifle_shot', 'Rifle Shot', 'weapon', 'rect', 30, 0.6, 0.5, 0, 3, 1.2, 'first', '',
         'The rifle, on the main trigger. Without the off hand on it, shots stray up to 5 degrees and the reticle widens. 3 Heat a hit'),
        ('marking_dart', 'Marking Dart', 'weapon', 'rect', 25, 0.4, 0.8, 0, 0, 0.3, 'first', '',
         'The off hand: a dart that marks the first foe for 15 s. Bots and placed commands go to the mark and follow it'),
        ('rocket_hop', 'Rocket Hop', 'mobility', 'none', 0, 0, 0, 2, 0, 0, 'none', 'dash', 'The Tinkerer\'s dash, with a dash charge'),
        ('exo_surge', 'Exo Surge', 'signature', 'none', 0, 0, 0, 50, 0, 0, 'none', '',
         '10 s with Heat held in the middle band and 20% more damage. The cooldown starts when it ends'),
    ],
}

# a stream's longest hold and the seconds between its landings
CHANNEL = {'mending_emission': (3, 0.3)}

# the second number some flags need, and how long it lasts (bake.py: extra, extra_seconds)
EXTRA = {
    'barrier_field': (0.10, 12), 'protection_probes': (0.08, 12), 'woven_shield': (0.20, 16),
    'decoy_field': (0.20, 20), 'shield_wall_bot': (0.20, 20),
}

# which wheel an ability may go on, where it is not either: the Tinkerer's rifle abilities on the main arm,
# its bot commands on the off arm, the hand that marks
# Balance pass (code drop 44): powers fitted with Tools/data/sim_classes.py so every class is near the same damage,
# melee (Vanguard, Shade) about 7% above ranged, for one target and for a pack of five. Written over the
# kit rows below; delete an entry to go back to the kit value.
BALANCE = {
    # movement abilities with a hit, which this script also writes
    'backstep': 5.34, 'skyfall_leap': 1.49, 'bull_rush': 0.996,
    # mender
    'annihilation': 45.9, 'arc_discharge': 2.87, 'atomize': 4.59, 'collider': 30.3, 'field_burst': 14.9,
    'nullifier': 3.03, 'overload_field': 3.44, 'paralyze_pulse': 3.03, 'repulsor_ring': 3.44, 'restraint_grid': 0.574,
    'static_lance': 10.3,
    # weaver
    'binding_thread': 1.82, 'grand_warp': 41, 'loom_barrage': 10.9, 'mind_burst': 20, 'phantom_blades': 2.73,
    'snap': 2.65, 'sundering_line': 14.6, 'thread_bolt': 2.91, 'twin_weave': 5.46, 'unravelling_lane': 2.28,
    'warp_lance': 6.37,
    # shade
    'eviscerate': 2.65, 'hamstring': 1.33, 'impale': 5.3, 'lunge': 2.98, 'menacing_swipe': 5.97,
    'neutralize': 11.9, 'phantom_cut': 79.5, 'ruin': 13.3, 'rupture': 0.796, 'shred': 3.98,
    'stagger': 3.98, 'whirling_claws': 19.9,
    # tinkerer
    'artillery_bot': 2.53, 'bolt_caster': 10.1, 'bruiser_bot': 1.69, 'electrocute': 3.51, 'flak_bot': 2.11,
    'mortar_strike': 11.8, 'obliterator': 33.8, 'pulse_shot': 5.27, 'shock_pulse': 8.45, 'tether_mine': 1.69,
    'zap': 1.76,
}

ARM = {
    'pulse_shot': 'main', 'bolt_caster': 'main', 'shock_pulse': 'main', 'electrocute': 'main', 'mortar_strike': 'main',
    'obliterator': 'main', 'zap': 'main',
    'artillery_bot': 'off', 'flak_bot': 'off', 'bruiser_bot': 'off', 'repair_bot': 'off', 'tether_mine': 'off',
    'code_red': 'off', 'shield_wall_bot': 'off',
}

# wheel rows: key, name, group, level, shape, a, b, range, cast, cooldown, cost, gain, power, pulses, gap, linger,
#             hits, flags, tier, role words, does, built, description, tier 2, tier 4
K = {}
K['mender'] = [
    ('arc_discharge', 'Arc Discharge', 'assault', 1, 'cone', 12, 50, 0, 0.2, 6, 0, 1, 2.5, 3, 0.3, 0, 'all', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'Three pulses down a cone, 2.5 shots each, and a Cell back.', 'Each pulse after the first hits 10% harder', 'A fourth pulse'),
    ('static_lance', 'Static Lance', 'assault', 3, 'rect', 20, 1, 0, 0.2, 8, 1, 0, 9, 0, 0, 0, 'all', '', 'damage', 'SPENDER', 'DAMAGE', True,
     'A lance of charge through every foe on the line: 9 shots.', 'Slows foes hit by 20% for 2 s', 'Refunds the Cell if it hits three foes'),
    ('field_burst', 'Field Burst', 'assault', 6, 'circle', 5, 0, 15, 0.6, 15, 2, 0, 13, 0, 0, 0, 'all', '', 'damage', 'SPENDER', 'DAMAGE', True,
     'A placed burst: 13 shots to every foe inside.', 'The circle is 7 m', 'Leaves a field that pulses once more 1 s later'),
    ('overload_field', 'Overload Field', 'assault', 8, 'circle', 6, 0, 0, 0.2, 18, 1, 0, 3, 4, 1, 4, 'all', '', 'damage', 'LASTING', 'DAMAGE', True,
     'A field round the Mender that pulses 4 times for 3 shots.', 'Six pulses', 'Each pulse that hits gives a tenth of a Cell'),
    ('collider', 'Collider', 'assault', 10, 'rect', 15, 1.5, 0, 0.3, 12, 2, 0, 20, 0, 0, 0, 'first', '', 'damage', 'FINISHER', 'DAMAGE', True,
     'Two emitters driven into one beam: 20 shots to the first foe.', 'Double against an Exposed foe', 'Passes through to a second foe'),
    ('atomize', 'Atomize', 'assault', 14, 'cone', 8, 70, 0, 0.2, 10, 0, 1, 4, 2, 0.3, 0, 'all', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'Two wide bursts of 4 shots, and a Cell back.', 'A Cell more when it hits three foes', 'The second burst is 12 m'),
    ('nullifier', 'Nullifier', 'assault', 18, 'rect', 20, 1, 0, 0.2, 16, 1, 0, 2, 6, 1, 6, 'first', '', 'damage', 'LASTING', 'DAMAGE', True,
     'A charge on the first foe that pulses 6 times for 2 shots.', 'Spreads to one nearby foe', 'A foe it is on takes 10% more from the Mender'),
    ('annihilation', 'Annihilation', 'assault', 26, 'circle', 8, 0, 20, 1.0, 90, 0, 0, 40, 0, 0, 0, 'all', '', 'damage', 'BIG STRIKE', 'DAMAGE', True,
     'After a second, 40 shots to every foe in a placed circle.', 'The wind-up is 0.6 s', 'Leaves a field: 10 shots over 5 s'),
    ('mending_emission', 'Mending Emission', 'support', 2, 'cone', 12, 60, 0, 0, 0, 0, 0.1, 0.64, 0, 0, 0, 'all', 'heal channel', 'healing', 'CHANNEL', 'HEALING', True,
     'Hold it for a constant stream of healing: a cone in front of the Mender heals every ally in it for 0.64 shots every 0.3 s, for up to 3 s, and builds Cells. No cooldown: hold it again at once.', 'Streams for 4 s', 'Allies in the stream take 10% less damage'),
    ('restorative_field', 'Restorative Field', 'support', 5, 'circle', 6, 0, 15, 0.3, 20, 1, 0, 2, 5, 1, 5, 'all', 'heal', 'healing', 'PLACED AREA', 'HEALING', True,
     'A placed field that heals 5 times for 2 shots.', 'Lasts 2 s longer', 'Allies inside take 10% less damage'),
    ('triage_beam', 'Triage Beam', 'support', 7, 'rect', 25, 1, 0, 0.2, 8, 1, 0, 10, 0, 0, 0, 'first', 'heal', 'healing', 'DIRECT HEAL', 'HEALING', True,
     'A beam that heals the first ally for 10 shots.', 'Heals 30% more below 40% health', 'Also heals a second ally on the line'),
    ('surge_heal', 'Surge Heal', 'support', 12, 'cone', 10, 40, 0, 0.3, 12, 2, 0, 18, 0, 0, 0, 'all', 'heal', 'healing', 'BIG HEAL', 'HEALING', True,
     'A narrow cone that heals every ally in it for 18 shots.', 'The cone is 60 degrees', 'Refunds a Cell for each ally below 30% health'),
    ('barrier_field', 'Barrier Field', 'support', 16, 'circle', 6, 0, 15, 0.3, 30, 2, 0, 0, 0, 0, 0, 'none', 'barrier', 'shield', 'SHIELD', 'PROTECTION', True,
     'A placed field that shields allies inside for 10% of their health for 12 s.', 'The shield is 15%', 'Lasts 8 s longer'),
    ('rejuvenator', 'Rejuvenator', 'support', 28, 'circle', 12, 0, 0, 0.2, 120, 0, 0, 6, 5, 1, 5, 'all', 'heal', 'healing', 'BIG HEAL', 'HEALING', True,
     'Heals every ally within 12 m 5 times for 6 shots.', 'The circle is 16 m', 'Each pulse also gives a tenth of a Cell'),
    ('full_recovery', 'Full Recovery', 'support', 30, 'circle', 14, 0, 0, 0.5, 150, 0, 0, 40, 0, 0, 0, 'all', 'heal', 'healing', 'BIG HEAL', 'HEALING', True,
     'After half a second, heals every ally within 14 m for 40 shots.', 'Also refills every Cell', 'Allies it heals take 20% less damage for 6 s'),
    ('paralyze_pulse', 'Paralyze Pulse', 'utility', 4, 'rect', 15, 1, 0, 0.2, 16, 0, 0, 2, 0, 0, 0, 'first', 'interrupt', 'cooldown', 'INTERRUPT', 'CONTROL', True,
     'Two shots and an interrupt on the first foe on the line.', 'Breaking a cast gives back a Cell', 'Breaking a cast resets the cooldown'),
    ('repulsor_ring', 'Repulsor Ring', 'utility', 13, 'ring', 4, 8, 0, 0.2, 18, 1, 0, 3, 0, 0, 0, 'all', 'slow', 'cooldown', 'SLOW', 'CONTROL', True,
     'A ring from 4 to 8 m: 3 shots, and foes in it are slowed.', 'Roots for 1 s first', 'Pushes foes 3 m out'),
    ('cell_shunt', 'Cell Shunt', 'utility', 20, 'none', 0, 0, 0, 0, 45, 0, 2, 0, 0, 0, 0, 'none', '', 'cooldown', 'RESOURCE', 'CHARGE', True,
     'Two Cells at once.', 'Three Cells', 'The next spender costs nothing'),
    ('phase_shift', 'Phase Shift', 'utility', 22, 'none', 0.4, 8, 0, 0, 30, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'cooldown', 'SELF-DEFENCE', 'PROTECTION', True,
     '8 s with 40% less damage from everything.', 'Lasts 12 s', 'Also a 3 m dash'),
    ('stasis_shell', 'Stasis Shell', 'utility', 26, 'none', 0.5, 8, 0, 0, 120, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'guard', 'BIG DEFENSIVE', 'PROTECTION', True,
     'The big defensive: the actuators lock into a shell, and for 8 s the Mender takes 50% less damage from everything.', 'Lasts 10 s', 'Ends with every Cell refilled'),
    ('protection_probes', 'Protection Probes', 'utility', 24, 'circle', 10, 0, 0, 0.2, 60, 1, 0, 0, 0, 0, 0, 'none', 'barrier', 'cooldown', 'PARTY SHIELD', 'PROTECTION', True,
     'Probes that shield every ally within 10 m for 8% of their health for 12 s.', 'Probes follow each ally for 16 s', 'The shield is 12%'),
]
K['weaver'] = [
    # after WildStar's Esper: long, wide lines with a cast, a few that make lines bigger, and phantasms
    ('warp_lance', 'Warp Lance', 'assault', 1, 'rect', 30, 2, 0, 0.6, 6, 0.15, 0, 7, 0, 0, 0, 'all', '', 'damage', 'LINE', 'DAMAGE', True,
     'After 0.6 s, a 30 m lance of warped thread: 7 shots to every foe on it.', 'The line is 3 m wide', 'A second lance 0.5 s later for half'),
    ('twin_weave', 'Twin Weave', 'assault', 3, 'rect', 25, 1.5, 0, 0.5, 10, 0.15, 0, 6, 0, 0, 0, 'all', 'echo', 'damage', 'LINE', 'DAMAGE', True,
     'A line of 6 shots to every foe on it, and the same line again 0.5 s after it lands.', 'The second line is 50% wider', 'A third line'),
    ('phantom_blades', 'Phantom Blades', 'assault', 6, 'rect', 20, 4, 0, 0.8, 12, 0.3, 0, 3, 4, 0.4, 2, 'all', '', 'damage', 'LINE', 'DAMAGE', True,
     'After 0.8 s, phantom blades rake a wide 20 m lane 4 times for 3 shots.', 'Six rakes', 'Foes hit take 10% more from lines for 6 s'),
    ('sundering_line', 'Sundering Line', 'assault', 8, 'rect', 35, 3, 0, 1.0, 14, 0.3, 0, 16, 0, 0, 0, 'all', '', 'damage', 'BIG LINE', 'DAMAGE', True,
     'After a second, 16 shots along a 35 m line 3 m wide.', 'Double against an Exposed foe', 'Removes an armor pip from every foe hit'),
    ('mind_burst', 'Mind Burst', 'assault', 10, 'rect', 30, 2.5, 0, 1.2, 18, 0.3, 0, 22, 0, 0, 0, 'all', '', 'damage', 'BIG LINE', 'DAMAGE', True,
     'After 1.2 s, a burst along a 30 m line: 22 shots to every foe on it.', 'The wind-up is 0.9 s', 'Resets Warp Lance'),
    ('loom_barrage', 'Loom Barrage', 'assault', 14, 'circle', 8, 0, 25, 0.8, 14, 0.3, 0, 12, 0, 0, 0, 'all', '', 'damage', 'PLACED AREA', 'DAMAGE', True,
     'A swarm of spectral threads on a placed circle of 8 m: 12 shots to every foe in it.', 'The circle is 10 m', 'A second swarm 1 s later for half'),
    ('unravelling_lane', 'Unravelling Lane', 'assault', 18, 'rect', 30, 3, 0, 0.4, 16, 0.3, 0, 2.5, 6, 1, 6, 'all', '', 'damage', 'LASTING', 'DAMAGE', True,
     'A 30 m lane that stays and hurts every foe in it 6 times for 2.5 shots.', 'Eight pulses', 'Foes in it are slowed by 20%'),
    ('grand_warp', 'Grand Warp', 'assault', 26, 'rect', 40, 6, 0, 1.5, 90, 0, 0, 45, 0, 0, 0, 'all', '', 'damage', 'BIG STRIKE', 'DAMAGE', True,
     'After 1.5 s, the world bends along a 40 m line 6 m wide: 45 shots to every foe on it.', 'The wind-up is 1 s', 'Leaves an Unravelling Lane'),
    ('mending_line', 'Mending Line', 'support', 2, 'rect', 30, 2, 0, 0.5, 6, 0.15, 0, 6, 0, 0, 0, 'all', 'heal', 'healing', 'LINE HEAL', 'HEALING', True,
     'After 0.5 s, heals every ally on a 30 m line for 6 shots.', 'The line is 3 m wide', 'Heals 20% more below 40% health'),
    ('warding_weave', 'Warding Weave', 'support', 5, 'circle', 6, 0, 20, 0.3, 20, 0.3, 0, 2, 5, 1, 5, 'all', 'heal', 'healing', 'PLACED AREA', 'HEALING', True,
     'A placed weave that heals 5 times for 2 shots.', 'Lasts 2 s longer', 'Allies inside take 10% less damage'),
    ('soothing_lane', 'Soothing Lane', 'support', 7, 'rect', 25, 3, 0, 0.3, 12, 0.15, 0, 2, 5, 1, 5, 'all', 'heal', 'healing', 'HEAL OVER TIME', 'HEALING', True,
     'A 25 m lane that stays and heals every ally in it 5 times for 2 shots.', 'Seven pulses', 'The lane is 4 m wide'),
    ('life_weave', 'Life Weave', 'support', 12, 'rect', 30, 2.5, 0, 1.0, 12, 0.3, 0, 18, 0, 0, 0, 'all', 'heal', 'healing', 'BIG HEAL', 'HEALING', True,
     'After a second, heals every ally on a 30 m line 2.5 m wide for 18 shots.', 'Heals 30% more below 30% health', 'The wind-up is 0.7 s'),
    ('mirage_mender', 'Mirage Mender', 'support', 16, 'circle', 5, 0, 15, 0.3, 24, 0.3, 0, 2, 6, 1, 6, 'all', 'heal', 'healing', 'PHANTASM', 'HEALING', True,
     'A placed phantasm of the Weaver that heals everyone within 5 m of it 6 times for 2 shots, the Weaver too.', 'Eight pulses', 'It follows the Weaver'),
    ('great_mending', 'Great Mending', 'support', 28, 'circle', 14, 0, 0, 0.5, 120, 0, 0, 35, 0, 0, 0, 'all', 'heal', 'healing', 'BIG HEAL', 'HEALING', True,
     'After half a second, heals every ally within 14 m for 35 shots.', 'Restores 20 Focus', 'Heals 30% more on allies below 30% health'),
    ('woven_shield', 'Woven Shield', 'support', 30, 'circle', 14, 0, 0, 0.2, 150, 0, 0, 0, 0, 0, 0, 'none', 'barrier', 'shield', 'SHIELD', 'PROTECTION', True,
     'Shields every ally within 14 m for 20% of their health for 16 s.', 'Lasts 24 s', 'The shield is 30%'),
    ('snap', 'Snap', 'utility', 4, 'rect', 20, 1.5, 0, 0.2, 16, 0, 0, 2, 0, 0, 0, 'first', 'interrupt', 'cooldown', 'INTERRUPT', 'CONTROL', True,
     'Two shots and an interrupt on the first foe on a 20 m line.', 'Breaking a cast restores 5 Focus', 'Breaking a cast resets the cooldown'),
    ('binding_thread', 'Binding Thread', 'utility', 13, 'rect', 25, 2, 0, 0.3, 14, 0, 0, 2, 0, 0, 0, 'all', 'slow', 'cooldown', 'SLOW', 'CONTROL', True,
     'Two shots, and every foe on a 25 m line is slowed.', 'Roots for 1.5 s first', 'The line is 3 m wide'),
    ('quickweave', 'Quickweave', 'utility', 20, 'none', 0, 0, 0, 0, 300, 0, 0, 0, 0, 0, 0, 'none', 'haste', 'cooldown', 'PARTY HASTE', 'CONTROL', True,
     '30% haste for 40 s, then Burned Out for 10 minutes. Reaches only the Weaver until parties are synced.', '', ''),
    ('veil', 'Veil', 'utility', 22, 'none', 0.4, 8, 0, 0, 30, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'cooldown', 'SELF-DEFENCE', 'PROTECTION', True,
     '8 s with 40% less damage from everything.', 'Lasts 12 s', 'Also clears slows'),
    ('phantom_refuge', 'Phantom Refuge', 'utility', 26, 'none', 0.5, 8, 0, 0, 120, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'guard', 'BIG DEFENSIVE', 'PROTECTION', True,
     'The big defensive: phantasms crowd round the Weaver and take the blows, and for 8 s it takes 50% less damage from everything.', 'Lasts 10 s', 'Restores 20 Focus'),
    ('amplify', 'Amplify', 'utility', 24, 'none', 0, 0, 0, 0, 30, 0.15, 0, 0, 0, 0, 0, 'none', 'amplify', 'cooldown', 'LINE SUPPORT', 'CONTROL', True,
     'The next three lines within 15 s reach 50% further and are twice as wide.', 'Four lines', 'Amplified lines deal 10% more'),
]
# rows that took over an earlier ability's id, so saved action sets keep pointing at a Weaver ability
RENAMED = {
    'warp_lance': 'lash', 'twin_weave': 'needlestorm', 'phantom_blades': 'unspool', 'sundering_line': 'threadspike', 'mind_burst': 'shear',
    'loom_barrage': 'weft_barrage', 'unravelling_lane': 'fray', 'grand_warp': 'cataclysm', 'mending_line': 'mend_thread',
    'soothing_lane': 'soothing_spiral', 'life_weave': 'life_knot', 'mirage_mender': 'sanctuary_ring', 'amplify': 'gather_threads',
}
K['shade'] = [
    ('shred', 'Shred', 'assault', 1, 'cone', 4, 100, 0, 0.1, 6, 0, 1, 2, 3, 0.25, 0, 'all', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'Three quick rakes, 2 shots each to every foe in front, and an Edge.', 'Two Edge from behind', 'A fourth rake'),
    ('impale', 'Impale', 'assault', 3, 'rect', 4, 1, 0, 0.1, 8, 0, 1, 8, 0, 0, 0, 'first', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'One deep strike: 8 shots to the first foe and an Edge.', 'Two Edge from behind', 'Double from stealth'),
    ('eviscerate', 'Eviscerate', 'assault', 6, 'rect', 4, 1, 0, 0.1, 6, 1, 0, 4, 0, 0, 0, 'first', 'finisher', 'damage', 'FINISHER', 'DAMAGE', True,
     'Spends every Edge: 4 shots an Edge to the first foe.', 'Double against an Exposed foe', 'Refunds an Edge if it lands from behind'),
    ('whirling_claws', 'Whirling Claws', 'assault', 8, 'circle', 4, 0, 0, 0.2, 10, 2, 0, 10, 0, 0, 0, 'all', '', 'damage', 'SPENDER', 'DAMAGE', True,
     'A spin: 10 shots to every foe within 4 m.', 'The circle is 5 m', 'Slows foes hit by 20%'),
    ('rupture', 'Rupture', 'assault', 10, 'rect', 4, 1, 0, 0.1, 14, 1, 0, 1.2, 5, 1, 5, 'first', 'finisher', 'damage', 'LASTING', 'DAMAGE', True,
     'Spends every Edge on a wound: 5 pulses of 1.2 shots an Edge.', 'Seven pulses', 'A foe it is on takes 10% more from claws'),
    ('neutralize', 'Neutralize', 'assault', 14, 'cone', 5, 120, 0, 0.2, 12, 0, 1, 6, 0, 0, 0, 'all', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'A wide swipe: 6 shots to every foe in front, and an Edge.', 'Two Edge if it hits three foes', 'The cone is 7 m'),
    ('ruin', 'Ruin', 'assault', 18, 'rect', 5, 1, 0, 0.2, 15, 3, 0, 20, 0, 0, 0, 'first', '', 'damage', 'SPENDER', 'DAMAGE', True,
     'A heavy strike: 20 shots to the first foe.', 'Double against an Exposed foe', 'Refunds two Edge from behind'),
    ('phantom_cut', 'Phantom Cut', 'assault', 26, 'rect', 10, 2, 0, 0.5, 60, 0, 0, 40, 0, 0, 0, 'all', '', 'damage', 'BIG STRIKE', 'DAMAGE', True,
     'After half a second, 40 shots along a line of 10 m.', 'Gives five Edge', 'Puts the Shade in stealth after it lands'),
    ('feral_stance', 'Feral Stance', 'support', 2, 'none', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 'none', 'toggle stance', 'guard', 'TOGGLE', 'PROTECTION', True,
     'The dodge stance: a 20% chance to dodge a hit outright, 10% more after each hit taken until one is dodged, and 10% less dealt while on. Triple threat.', 'Claw hits build 20% more Edge while on', 'A hit taken has a 20% chance to give an Edge'),
    ('provoking_strike', 'Provoking Strike', 'support', 5, 'rect', 15, 1, 0, 0.1, 12, 0, 0, 0, 0, 0, 0, 'first', 'taunt', 'duration', 'TAUNT', 'CONTROL', True,
     'The first foe on the line attacks the Shade for 4 s.', 'Taunts every foe on the line', 'Taunted foes deal 10% less for 6 s'),
    ('nano_skin', 'Nano Skin', 'support', 7, 'none', 0.4, 12, 0, 0, 20, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'guard', 'GUARD', 'PROTECTION', True,
     '12 s with 40% less damage from everything.', 'Lasts 16 s', 'Each hit taken gives a fifth of an Edge'),
    ('menacing_swipe', 'Menacing Swipe', 'support', 12, 'circle', 6, 0, 0, 0.2, 10, 0, 1, 3, 0, 0, 0, 'all', '', 'damage', 'THREAT', 'DAMAGE', True,
     '3 shots to every foe within 6 m, and an Edge. Its extra threat waits for threat.', 'Also taunts the strongest foe hit', 'The circle is 8 m'),
    ('evasion', 'Evasion', 'support', 16, 'none', 0.6, 6, 0, 0, 30, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'guard', 'MITIGATION', 'PROTECTION', True,
     '6 s with a 60% chance to dodge every hit, timed to a big one.', 'Lasts 8 s', 'Ends with two Edge'),
    ('decoy_field', 'Decoy Field', 'support', 28, 'circle', 6, 0, 0, 0.2, 90, 0, 0, 0, 0, 0, 20, 'none', 'cover', 'guard', 'PLACED AREA', 'PROTECTION', True,
     'A field of decoys: allies inside take 20% less damage for 20 s.', 'Lasts 24 s', 'Foes inside deal 10% less'),
    ('last_breath', 'Last Breath', 'support', 30, 'none', 0.4, 16, 0, 0, 120, 0, 0, 0, 0, 0, 0, 'none', 'guard laststand', 'guard', 'LAST STAND', 'PROTECTION', True,
     '16 s with 40% less damage, and health cannot fall below 1.', 'Heals 20% of health over its time', 'Taunts every foe within 8 m'),
    ('stagger', 'Stagger', 'utility', 4, 'cone', 4, 90, 0, 0.1, 16, 0, 0, 2, 0, 0, 0, 'all', 'interrupt', 'cooldown', 'INTERRUPT', 'CONTROL', True,
     'Two shots and an interrupt on every foe in front.', 'Breaking a cast gives an Edge', 'Breaking a cast resets the cooldown'),
    ('hamstring', 'Hamstring', 'utility', 13, 'rect', 6, 1.5, 0, 0.1, 14, 0, 0, 2, 0, 0, 0, 'first', 'slow', 'cooldown', 'SLOW', 'CONTROL', True,
     'Two shots, and the first foe is slowed.', 'Roots for 1.5 s first', 'From behind it also gives an Edge'),
    ('hunting_frenzy', 'Hunting Frenzy', 'utility', 20, 'none', 0, 0, 0, 0, 300, 0, 0, 0, 0, 0, 0, 'none', 'haste', 'cooldown', 'PARTY HASTE', 'CONTROL', True,
     '30% haste for 40 s, then Burned Out for 10 minutes. Reaches only the Shade until parties are synced.', '', ''),
    ('smoke_veil', 'Smoke Veil', 'utility', 22, 'none', 0, 0, 0, 0, 40, 0, 0, 0, 0, 0, 0, 'none', 'stealth', 'cooldown', 'SELF-DEFENCE', 'PROTECTION', True,
     'Vanish even in combat: stealth until the next attack.', 'Also clears slows', 'The first hit out of it gives two Edge'),
    ('adrenaline', 'Adrenaline', 'utility', 24, 'none', 0, 0, 0, 0, 45, 0, 3, 0, 0, 0, 0, 'none', '', 'cooldown', 'RESOURCE', 'CHARGE', True,
     'Three Edge at once.', 'Four Edge', 'The next finisher is 20% stronger'),
]
K['tinkerer'] = [
    ('pulse_shot', 'Pulse Shot', 'assault', 1, 'rect', 30, 1, 0, 0.2, 6, 0, 15, 6, 0, 0, 0, 'first', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'A charged round: 6 shots to the first foe, and 15 Heat.', '20 Heat', 'Pierces every foe on the line'),
    ('bolt_caster', 'Bolt Caster', 'assault', 3, 'rect', 25, 1, 0, 0.2, 8, 25, 0, 12, 0, 0, 0, 'all', '', 'damage', 'SPENDER', 'DAMAGE', True,
     'Vents 25 Heat as a bolt through every foe on the line: 12 shots.', 'Slows foes hit by 20%', 'Costs 15 Heat in the middle band'),
    ('artillery_bot', 'Artillery Bot', 'assault', 6, 'circle', 5, 0, 25, 0.3, 20, 0, 10, 3, 8, 1.5, 12, 'all', 'summon', 'damage', 'SUMMON', 'DAMAGE', True,
     'Summons an artillery bot for 12 s. It flies with you and shells a 5 m circle on the mark, or on the nearest foe within 25 m, 8 times for 3 shots. 10 Heat.', 'Ten shells', 'The circle is 7 m'),
    ('shock_pulse', 'Shock Pulse', 'assault', 8, 'cone', 10, 70, 0, 0.2, 10, 20, 0, 10, 0, 0, 0, 'all', '', 'damage', 'SPENDER', 'DAMAGE', True,
     'Vents 20 Heat in a cone: 10 shots to every foe in it.', 'The cone is 14 m', 'Interrupts every foe hit'),
    ('electrocute', 'Electrocute', 'assault', 10, 'rect', 20, 1, 0, 0.2, 14, 30, 0, 4, 4, 0.5, 2, 'first', '', 'damage', 'LASTING', 'DAMAGE', True,
     'Vents 30 Heat into the first foe: 4 shocks of 4 shots.', 'Six shocks', 'Double against an Exposed foe'),
    ('mortar_strike', 'Mortar Strike', 'assault', 14, 'circle', 6, 0, 25, 1.0, 12, 0, 20, 14, 0, 0, 0, 'all', '', 'damage', 'BUILDER', 'DAMAGE', True,
     'A shell on a placed circle after a second: 14 shots, and 20 Heat.', 'The wind-up is 0.6 s', 'A second shell 1 s later for half'),
    ('flak_bot', 'Flak Bot', 'assault', 18, 'circle', 4, 0, 15, 0.3, 18, 15, 0, 2.5, 10, 1, 10, 'all', 'summon', 'damage', 'SUMMON', 'DAMAGE', True,
     'Summons a flak bot for 10 s that hits a 4 m circle on the mark, or on the nearest foe within 15 m, 10 times for 2.5 shots. Vents 15 Heat.', 'Twelve pulses', 'Foes in it are slowed'),
    ('obliterator', 'Obliterator', 'assault', 26, 'rect', 30, 2, 0, 1.0, 90, 0, 0, 40, 0, 0, 0, 'all', '', 'damage', 'BIG STRIKE', 'DAMAGE', True,
     'After a second, 40 shots along a 30 m line.', 'The wind-up is 0.6 s', 'Sets Heat to the middle of the band'),
    ('bulwark_mode', 'Bulwark Mode', 'support', 2, 'none', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 'none', 'toggle stance', 'guard', 'TOGGLE', 'PROTECTION', True,
     'The tank stance: 15% less damage taken and 10% less dealt while on. Triple threat waits for threat.', 'Rifle hits build 20% less Heat while on', 'A hit taken vents 2 Heat'),
    ('code_red', 'Code Red', 'support', 5, 'rect', 25, 1.5, 0, 0.1, 12, 0, 0, 0, 0, 0, 0, 'first', 'taunt', 'duration', 'TAUNT', 'CONTROL', True,
     'The first foe on the line attacks the Tinkerer for 4 s.', 'Taunts every foe on the line', 'Taunted foes deal 10% less for 6 s'),
    ('plating', 'Plating', 'support', 7, 'none', 0.4, 12, 0, 0, 20, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'guard', 'GUARD', 'PROTECTION', True,
     '12 s with 40% less damage from everything.', 'Lasts 16 s', 'Each hit taken vents 3 Heat'),
    ('bruiser_bot', 'Bruiser Bot', 'support', 12, 'circle', 5, 0, 12, 0.3, 20, 0, 10, 2, 8, 1, 8, 'all', 'summon', 'damage', 'THREAT', 'DAMAGE', True,
     'Summons a bruiser bot for 8 s that brawls with the mark, or the nearest foe within 12 m: 2 shots to every foe within 5 m of it, 8 times. 10 Heat. Its threat waits for threat.', 'Ten pulses', 'Taunts the first foe it hits'),
    ('repair_bot', 'Repair Bot', 'support', 16, 'circle', 6, 0, 0, 0.3, 30, 0, 0, 2.5, 8, 1, 8, 'all', 'heal summon', 'healing', 'HEAL OVER TIME', 'HEALING', True,
     'Summons a repair bot for 8 s that follows you and heals everyone within 6 m of you 8 times for 2.5 shots, you too.', 'Ten pulses', 'The circle is 8 m'),
    ('shield_wall_bot', 'Shield Wall Bot', 'support', 28, 'circle', 6, 0, 10, 0.3, 90, 0, 0, 0, 0, 0, 20, 'none', 'cover', 'guard', 'PLACED AREA', 'PROTECTION', True,
     'Summons a bot whose field cuts allies\' damage taken by 20% for 20 s.', 'Lasts 24 s', 'Also shields allies inside'),
    ('hardlight_bastion', 'Hardlight Bastion', 'support', 30, 'none', 0.4, 16, 0, 0, 120, 0, 0, 0, 0, 0, 0, 'none', 'guard laststand', 'guard', 'LAST STAND', 'PROTECTION', True,
     '16 s with 40% less damage, and health cannot fall below 1.', 'Heals 20% of health over its time', 'Taunts every foe within 8 m'),
    ('zap', 'Zap', 'utility', 4, 'rect', 20, 1, 0, 0.2, 16, 0, 0, 2, 0, 0, 0, 'first', 'interrupt', 'cooldown', 'INTERRUPT', 'CONTROL', True,
     'Two shots and an interrupt on the first foe on the line.', 'Breaking a cast vents 20 Heat', 'Breaking a cast resets the cooldown'),
    ('tether_mine', 'Tether Mine', 'utility', 13, 'circle', 5, 0, 15, 0.3, 18, 0, 0, 2, 3, 1, 3, 'all', 'slow', 'cooldown', 'SLOW', 'CONTROL', True,
     'A placed mine that hits a 5 m circle 3 times for 2 shots and slows.', 'Roots for 1 s first', 'Pulls foes to its middle'),
    ('overclock_pulse', 'Overclock Pulse', 'utility', 20, 'none', 0, 0, 0, 0, 300, 0, 0, 0, 0, 0, 0, 'none', 'haste', 'cooldown', 'PARTY HASTE', 'CONTROL', True,
     '30% haste for 40 s, then Burned Out for 10 minutes. Reaches only the Tinkerer until parties are synced.', '', ''),
    ('personal_defense_unit', 'Personal Defense Unit', 'utility', 22, 'none', 0.4, 8, 0, 0, 40, 0, 0, 0, 0, 0, 0, 'none', 'guard', 'cooldown', 'SELF-DEFENCE', 'PROTECTION', True,
     '8 s with 40% less damage from everything.', 'Two charges', 'Also clears slows'),
    ('coolant_flush', 'Coolant Flush', 'utility', 24, 'none', 0, 0, 0, 0, 45, 40, 0, 0, 0, 0, 0, 'none', '', 'cooldown', 'RESOURCE', 'CHARGE', True,
     'Vents 40 Heat at once.', 'Vents 60 Heat', 'The next spender costs nothing'),
]

# movement abilities after WildStar's classes (drop 28). The range column is how far the ability carries the player;
# 'back' goes the other way from the aim, 'seek' goes to the nearest foe. A rect shape covers the path from where the
# player stood; any other shape lands where the player lands, or where they stood when they go back.
MOVES = {
    'gunslinger': [
        ('backstep', 'Backstep', 'utility', 19, 'cone', 8, 60, 8, 0, 10, 0, 0, 2.5, 0, 0, 0, 'all', 'move back', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'An 8 m blink backwards that leaves a Scatter Shot where you stood: 2.5 shots to every foe in a 60-degree cone of 8 m.', 'Foes in the cone are slowed by 30% for 2 s', 'Gives back a dash charge'),
        ('slipgate', 'Slipgate', 'utility', 12, 'none', 0, 0, 15, 0, 14, 0, 0, 0, 0, 0, 0, 'none', 'move', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Opens a gate and steps through it: 15 m the way you aim, in an instant.', 'Reaches 20 m', 'The next Quick Draw shot within 2 s hits twice'),
    ],
    'vanguard': [
        ('skyfall_leap', 'Skyfall Leap', 'utility', 9, 'circle', 5, 0, 20, 0, 15, 0, 10, 3, 0, 0, 0, 'all', 'move', 'cooldown', 'LEAP', 'MOVEMENT', True,
         'Leaps 20 m the way you aim and lands in a 5 m circle: 3 hits to every foe in it. 10 Momentum.', 'Foes hit are slowed by 30% for 3 s', 'The next swing counts as full'),
        ('bull_rush', 'Bull Rush', 'utility', 15, 'rect', 12, 3, 12, 0, 12, 0, 5, 2, 0, 0, 0, 'all', 'move', 'cooldown', 'CHARGE', 'MOVEMENT', True,
         'Charges 12 m the way you aim: 2 hits to every foe in the path. 5 Momentum.', 'Interrupts the first foe in the path', 'Knocks foes aside'),
    ],
    'mender': [
        ('urgent_surge', 'Urgent Surge', 'utility', 9, 'rect', 12, 3, 12, 0, 14, 0, 0, 3, 0, 0, 0, 'all', 'move heal', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Surges 12 m the way you aim and heals every ally in the path for 3 shots.', 'Reaches 16 m', 'Allies in the path take 10% less damage for 8 s'),
        ('restraint_grid', 'Restraint Grid', 'utility', 15, 'circle', 6, 0, 10, 0, 16, 0, 0, 0.5, 4, 1, 4, 'all', 'move back slow', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Springs 10 m backwards and leaves a 6 m grid where you stood: foes in it are slowed and take 0.5 shots 4 times.', 'Six pulses', 'Roots for 1 s first'),
    ],
    'weaver': [
        ('fade_step', 'Fade Step', 'utility', 9, 'none', 0.25, 8, 12, 0, 20, 0.15, 0, 0, 0, 0, 0, 'none', 'move back guard', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Leaps 12 m backwards and fades: for 8 s you take 25% less damage.', 'Reaches 16 m', 'Also clears slows'),
    ],
    'shade': [
        ('lunge', 'Lunge', 'utility', 9, 'circle', 5, 0, 15, 0, 12, 0, 0, 1.5, 0, 0, 0, 'all', 'move seek slow', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Leaps onto the nearest foe within 15 m: 1.5 shots to every foe within 5 m of where you land, and they are slowed.', 'Reaches 20 m', 'Lands behind the foe'),
        ('vanishing_flip', 'Vanishing Flip', 'utility', 15, 'none', 0, 0, 6, 0, 20, 0, 0, 0, 0, 0, 0, 'none', 'move back stealth', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Flips 6 m backwards into stealth, until your next attack.', 'The first hit out of it gives an Edge', 'Clears slows'),
    ],
    'tinkerer': [
        ('recoil_jets', 'Recoil Jets', 'utility', 9, 'none', 0, 0, 8, 0, 8, 0, 0, 0, 0, 0, 0, 'none', 'move back', 'cooldown', 'MOVEMENT', 'MOVEMENT', True,
         'Fires the jets and throws you 8 m backwards. Builds no Heat.', 'Two uses before the cooldown', 'Clears slows'),
    ],
}
RESOURCE_ALL = {'gunslinger': 'CHARGE', 'vanguard': 'MOMENTUM'}


def num(v):
    s = ('%g' % v)
    return s


def shape_words(shape, a, b):
    if shape == 'rect':
        return 'LINE, %s M' % num(a)
    if shape == 'cone':
        return 'CONE, %s M' % num(a)
    if shape == 'circle':
        return 'CIRCLE, %s M' % num(a)
    if shape == 'ring':
        return 'RING, %s TO %s M' % (num(a), num(b))
    return 'NONE'


def charge_words(cls, cost, gain, flags):
    res = RESOURCE[cls] if cls in RESOURCE else RESOURCE_ALL[cls]
    if 'finisher' in flags.split():
        return 'ALL, AT LEAST %s' % num(cost)
    if cost > 0:
        return 'COSTS %s' % num(cost)
    if gain > 0:
        return '+%s' % num(gain)
    return 'NONE'


if __name__ == '__main__':
    rows = list(csv.DictReader(open(CSV, newline='')))
    fields = list(rows[0].keys())
    by_key = {r['key']: r for r in rows}
    next_id = max(int(r['id']) for r in rows) + 1
    wanted = []
    for cls in ('mender', 'weaver', 'shade', 'tinkerer'):
        for (key, name, slot, shape, a, b, rep, cd, gain, power, hits, flags, note) in CORE[cls]:
            wanted.append(dict(key=key, name=name, cls=cls, slot=slot, group='none', level=1, shape=shape, a=a, b=b, range=0, cast=0,
                               repeat=rep, cooldown=cd, cost=0, gain=gain, power=power, pulses=0, gap=0, linger=0, hits=hits,
                               flags=flags, tier='none', note=note))
        for e in K[cls]:
            (key, name, group, level, shape, a, b, rng, cast, cd, cost, gain, power, pulses, gap, linger, hits, flags, tier,
             role, does, built, desc, t2, t4) = e
            if not built:
                continue
            wanted.append(dict(key=key, name=name, cls=cls, slot='wheel', group=group, level=level, shape=shape, a=a, b=b, range=rng,
                               cast=cast, repeat=0, cooldown=cd, cost=cost, gain=gain, power=power, pulses=pulses, gap=gap, linger=linger,
                               hits=hits, flags=flags, tier=tier, note=desc))
    for cls in MOVES:
        for e in MOVES[cls]:
            (key, name, group, level, shape, a, b, rng, cast, cd, cost, gain, power, pulses, gap, linger, hits, flags, tier,
             role, does, built, desc, t2, t4) = e
            wanted.append(dict(key=key, name=name, cls=cls, slot='wheel', group=group, level=level, shape=shape, a=a, b=b, range=rng,
                               cast=cast, repeat=0, cooldown=cd, cost=cost, gain=gain, power=power, pulses=pulses, gap=gap, linger=linger,
                               hits=hits, flags=flags, tier=tier, note=desc))
    for w in wanted:
        r = by_key.get(w['key'])
        if r is None and w['key'] in RENAMED:
            r = by_key.pop(RENAMED[w['key']], None)
            if r is not None:
                by_key[w['key']] = r
        if r is None:
            r = {f: '' for f in fields}
            r['id'] = str(next_id)
            next_id += 1
            rows.append(r)
            by_key[w['key']] = r
        r.update({'key': w['key'], 'name': w['name'], 'class': w['cls'], 'slot': w['slot'], 'group': w['group'], 'level': str(w['level']),
                  'shape': w['shape'], 'a': num(w['a']), 'b': num(w['b']), 'range': num(w['range']), 'cast': num(w['cast']),
                  'hold': num(CHANNEL[w['key']][0]) if w['key'] in CHANNEL else '0',
                  'repeat': num(CHANNEL[w['key']][1]) if w['key'] in CHANNEL else num(w['repeat']), 'cooldown': num(w['cooldown']), 'cost': num(w['cost']), 'gain': num(w['gain']),
                  'gain_full': num(w['gain']), 'power': num(BALANCE.get(w['key'], w['power'])), 'power_full': num(BALANCE.get(w['key'], w['power'])), 'pulses': str(w['pulses']),
                  'pulse_gap': num(w['gap']), 'linger': num(w['linger']), 'hits': w['hits'], 'flags': w['flags'], 'tier': w['tier'],
                  'extra': num(EXTRA.get(w['key'], (0, 0))[0]), 'extra_seconds': num(EXTRA.get(w['key'], (0, 0))[1]),
                  'note': w['note']})
    rows.sort(key=lambda r: int(r['id']))
    with open(CSV, 'w', newline='') as f:
        wr = csv.DictWriter(f, fieldnames=fields, lineterminator='\n')
        wr.writeheader()
        wr.writerows(rows)

    page = json.load(open(PAGE))
    page = [p for p in page if p['class'] not in K]
    for cls in ('mender', 'weaver', 'shade', 'tinkerer'):
        for e in K[cls]:
            (key, name, group, level, shape, a, b, rng, cast, cd, cost, gain, power, pulses, gap, linger, hits, flags, tier,
             role, does, built, desc, t2, t4) = e
            where = 'placed' if rng > 0 else ('self' if shape in ('circle', 'ring', 'none') else 'aim')
            page.append({'id': key, 'class': cls, 'group': group, 'kind': role, 'level': level, 'shape': shape, 'where': where,
                         'cd': ('%s S' % num(cd)) if cd > 0 else 'NONE', 'charge': charge_words(cls, cost, gain, flags), 'shapeWords': shape_words(shape, a, b),
                         'desc': desc, 'name': name.upper(), 'does': does, 'arm': ARM.get(key, 'either'), 'tier2': t2, 'tier4': t4,
                         'tier2Built': False, 'tier4Built': False, 'tierKind': tier})
    move_keys = set(e[0] for v in MOVES.values() for e in v)
    page = [p for p in page if p['id'] not in move_keys]
    for cls in MOVES:
        for e in MOVES[cls]:
            (key, name, group, level, shape, a, b, rng, cast, cd, cost, gain, power, pulses, gap, linger, hits, flags, tier,
             role, does, built, desc, t2, t4) = e
            page.append({'id': key, 'class': cls, 'group': group, 'kind': role, 'level': level, 'shape': shape, 'where': 'self',
                         'cd': ('%s S' % num(cd)) if cd > 0 else 'NONE', 'charge': charge_words(cls, cost, gain, flags), 'shapeWords': shape_words(shape, a, b),
                         'desc': desc, 'name': name.upper(), 'does': does, 'arm': 'either', 'tier2': t2, 'tier4': t4,
                         'tier2Built': False, 'tier4Built': False, 'tierKind': tier})
    json.dump(page, open(PAGE, 'w'), indent=1)
    print('kits written:', len(wanted), 'table rows,', sum(len(v) for v in K.values()), 'page rows')
