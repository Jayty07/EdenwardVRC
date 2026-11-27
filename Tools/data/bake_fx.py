#!/usr/bin/env python3
"""Bakes the ability effects into C# (design document, sections 18 and 20).

    python3 Tools/data/bake_fx.py        (bake.py runs it too)

Tools/data/fx_looks.py   the library of particle looks
Tools/data/fx_lines.py   which looks and sounds each ability uses
        ->  Assets/Edenward/Scripts/Data/EwFxTable.cs       what EwFx reads in the game
        ->  Assets/Edenward/Editor/EwFxLookTable.cs         what Edenward > Build proving ground builds the looks from
        ->  Data/ability_fx.csv and Data/ability_sounds.csv  the same, to read in a spreadsheet

It stops if an ability breaks section 18's particle budget: 150 for the player's own, 60 for a
party member's, 20 for anyone else's.
"""
import csv
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import fx_looks                      # noqa: E402
import fx_lines                      # noqa: E402
from fx_looks import LOOKS, SHEETS   # noqa: E402

HERE = os.path.dirname(__file__)
ROOT = os.path.join(HERE, '..', '..')
OUT_RUNTIME = os.path.join(ROOT, 'Assets', 'Edenward', 'Scripts', 'Data', 'EwFxTable.cs')
OUT_EDITOR = os.path.join(ROOT, 'Assets', 'Edenward', 'Editor', 'EwFxLookTable.cs')
DATA = os.path.join(ROOT, 'Data')
CLASSES = ('gunslinger', 'vanguard', 'mender', 'weaver', 'shade', 'tinkerer')
SHAPES = ('circle', 'cone', 'rect', 'ring')          # EwGeo's numbers


def fail(message):
    print('bake_fx: ' + message)
    sys.exit(1)


def f(x):
    text = ('%.4f' % float(x)).rstrip('0').rstrip('.')
    if text in ('', '-0'):
        text = '0'
    return text + 'f'


def array(kind, name, values, comment, per_line=16):
    lines = ['    // ' + comment, '    public static %s[] %s()' % (kind, name), '    {', '        return new %s[]' % kind, '        {']
    values = list(values)
    for i in range(0, len(values), per_line):
        lines.append('            ' + ', '.join(values[i:i + per_line]) + (',' if i + per_line < len(values) else ''))
    lines += ['        };', '    }', '']
    return lines


def fx():
    rows = fx_lines.abilities()
    count = len(rows)
    look_names = list(LOOKS.keys())
    look_index = {name: i for i, name in enumerate(look_names)}
    stages = fx_lines.STAGES
    anchors = fx_lines.ANCHORS
    palette = fx_lines.PALETTE

    moves = list(fx_lines.MOVES.keys())
    rows_all = count + len(moves)          # the moves follow the abilities, one row each

    # ---- the budget ----
    for row in rows[1:]:
        own, party, others = fx_lines.budget(row['key'])
        if own > 150 or party > 60 or others > 20:
            fail('%s is over the particle budget: own %d of 150, party %d of 60, others %d of 20' % (row['key'], own, party, others))
    for key in moves:
        own, others = fx_lines.move_budget(key)
        if own > 150 or others > 20:
            fail('move %s is over the particle budget: own %d of 150, others %d of 20' % (key, own, others))

    # ---- layers ----
    layer = dict(look=[], anchor=[], a=[], b=[], scale=[], delay=[])
    stage_first = [0] * (rows_all * len(stages))
    stage_count = [0] * (rows_all * len(stages))
    table_rows = []

    def add_layers(layers, owner, stage):
        first = len(layer['look'])
        for one in layers:
            layer['look'].append(look_index[one['look']])
            layer['anchor'].append(anchors.index(one['anchor']))
            layer['a'].append(one['a'])
            layer['b'].append(one['b'])
            layer['scale'].append(one['scale'])
            layer['delay'].append(one['delay'])
            table_rows.append([owner, stage, one['look'], one['anchor'], palette[one['a']][0], palette[one['b']][0], one['scale'], one['delay']])
        return first, len(layers)

    for i, row in enumerate(rows):
        if i == 0:
            continue
        st = fx_lines.FX[row['key']]['stages']
        for s, stage in enumerate(stages):
            if stage == 'pulse' and st['pulse'] is None:
                continue
            first, n = add_layers(st[stage], row['key'], stage)
            stage_first[i * len(stages) + s] = first
            stage_count[i * len(stages) + s] = n
        if st['pulse'] is None:
            land = i * len(stages) + stages.index('land')
            pulse = i * len(stages) + stages.index('pulse')
            stage_first[pulse] = stage_first[land]
            stage_count[pulse] = stage_count[land]
    for m, key in enumerate(moves):
        i = count + m
        for stage in ('fire', 'hold'):
            s = stages.index(stage)
            first, n = add_layers(fx_lines.MOVES[key]['stages'][stage], 'move ' + key, stage)
            stage_first[i * len(stages) + s] = first
            stage_count[i * len(stages) + s] = n
    enemy_first = []
    enemy_count = []
    for shape in SHAPES:
        first, n = add_layers(fx_lines.ENEMY[shape]['layers'], 'enemy ' + shape, 'land')
        enemy_first.append(first)
        enemy_count.append(n)

    # ---- sounds ----
    clips = fx_lines.all_clips()
    clip_names = list(clips.keys())
    clip_index = {name: i for i, name in enumerate(clip_names)}
    cue = dict(clip=[], anchor=[], vol=[], jitter=[], delay=[], loop=[])
    cue_first = [0] * (rows_all * len(stages))
    cue_count = [0] * (rows_all * len(stages))
    sound_rows = []
    for i, row in enumerate(rows):
        if i == 0:
            continue
        lists = fx_lines.cue_lists(row)
        given_pulse = fx_lines.FX[row['key']]['stages']['pulse'] is not None
        for s, stage in enumerate(stages):
            cues = lists[stage]
            if stage == 'pulse' and not cues and not given_pulse:
                cues = lists['land']          # a pulse that looks like the landing sounds like it
                if cues:
                    land = i * len(stages) + stages.index('land')
                    cue_first[i * len(stages) + s] = cue_first[land]
                    cue_count[i * len(stages) + s] = cue_count[land]
                continue
            cue_first[i * len(stages) + s] = len(cue['clip'])
            cue_count[i * len(stages) + s] = len(cues)
            for c in cues:
                if c['loop'] and stage != 'hold':
                    fail(row['key'] + ': only a hold can loop a sound')
                cue['clip'].append(clip_index[c['clip']])
                cue['anchor'].append(anchors.index(c['anchor']))
                cue['vol'].append(c['vol'])
                cue['jitter'].append(c['jitter'])
                cue['delay'].append(c['delay'])
                cue['loop'].append(c['loop'])
                sound_rows.append([row['key'], stage, c['clip'], c['anchor'], c['vol'], c['jitter'], c['delay'], c['loop']])

    for m, key in enumerate(moves):
        i = count + m
        lists = fx_lines.move_cue_lists(key)
        for s, stage in enumerate(stages):
            cues = lists[stage]
            cue_first[i * len(stages) + s] = len(cue['clip'])
            cue_count[i * len(stages) + s] = len(cues)
            for c in cues:
                cue['clip'].append(clip_index[c['clip']])
                cue['anchor'].append(anchors.index(c['anchor']))
                cue['vol'].append(c['vol'])
                cue['jitter'].append(c['jitter'])
                cue['delay'].append(c['delay'])
                cue['loop'].append(c['loop'])
                sound_rows.append(['move ' + key, stage, c['clip'], c['anchor'], c['vol'], c['jitter'], c['delay'], c['loop']])

    # ---- auras: the abilities of each class that stay on the caster while they are on ----
    aura_first = []
    aura_count = []
    aura_ability = []
    for cls in CLASSES:
        aura_first.append(len(aura_ability))
        n = 0
        for i, row in enumerate(rows):
            if row['class'] != cls or row['slot'] == 'weapon':
                continue
            hold = fx_lines.FX[row['key']]['stages']['hold']
            if any(one['anchor'] in ('hand', 'self', 'chest') for one in hold):
                aura_ability.append(i)
                n += 1
        if n > 16:
            fail(cls + ' has more than 16 auras: they are sent as 16 bits')
        aura_count.append(n)

    # ---- the looks, as the game needs them ----
    look_first = []
    sys_first = []
    instances = 0
    systems = 0
    look_seconds = []
    look_tints = []
    look_lite = []
    for name in look_names:
        look = LOOKS[name]
        look_first.append(instances)
        sys_first.append(systems)
        instances += look['copies']
        systems += look['copies'] * len(look['parts'])
        longest = 0.0
        tints = 0
        for k, p in enumerate(look['parts']):
            longest = max(longest, max(p['at'], p['at2']) + p['life'][1])
            tints |= fx_looks.TINTS.index(p['tint']) << (2 * k)
        look_seconds.append(0.0 if look['loop'] else longest + 0.05)
        look_tints.append(tints)
        look_lite.append(sum(1 for p in look['parts'] if p['tier'] == 0))

    L = []
    L += ['// Edenward - what every ability looks and sounds like (design document, sections 18 and 20).',
          '//',
          '// GENERATED by Tools/data/bake_fx.py from Tools/data/fx_looks.py and Tools/data/fx_lines.py.',
          '// Do not edit by hand: change those files and bake again.',
          '//',
          '// A stage of an ability is a run of layers and a run of sound cues. A layer is a look (a small group of',
          '// particle systems that Edenward > Build proving ground built), where it plays, two colours and a size.',
          '',
          'public static class EwFxTable',
          '{',
          '    public const int STAGES = %d;' % len(stages)]
    for s, stage in enumerate(stages):
        L.append('    public const int %s = %d;' % (stage.upper(), s))
    L.append('')
    for a, anchor in enumerate(anchors):
        L.append('    public const int ANCHOR_%s = %d;' % (anchor.upper(), a))
    L.append('')
    for k, fit in enumerate(fx_looks.FITS):
        L.append('    public const int FIT_%s = %d;' % (fit.upper(), k))
    L += ['',
          '    public const int ABILITIES = %d;' % count,
          '    // the moves of EwMotion: class jumps, the slide and landings. Their stages are the rows after',
          '    // the abilities\' (ABILITIES + move); each has a fire stage and a hold stage.',
          '    public const int MOVES = %d;' % len(moves)] + [
          '    public const int MOVE_%s = %d;' % (key.upper(), m) for m, key in enumerate(moves)] + [
          '',
          '    public const int LOOKS = %d;' % len(look_names),
          '    public const int INSTANCES = %d;      // every copy of every look' % instances,
          '    public const int SYSTEMS = %d;        // every particle system of every copy' % systems,
          '    public const int COLOURS = %d;' % len(palette),
          '    public const int CLIPS = %d;' % len(clip_names),
          '    public const int MAX_PARTS = 6;',
          '',
          '    // a heal on a target shows and sounds the same for every healer',
          '    public const int HEAL_LOOK = %d;' % look_index['hit_heal'],
          '    public const int HEAL_CLIP = %d;' % clip_index['hit_heal'],
          '    public const int HEAL_A = %d;' % fx_lines.GREEN,
          '    public const int HEAL_B = %d;' % fx_lines.MINT,
          '    // an enemy attack lands',
          '    public const int ENEMY_CLIP = %d;' % clip_index['enemy_land'],
          '    public const int ENEMY_CLIP_BIG = %d;' % clip_index['enemy_land_big'],
          '']
    for i, (name, rgb) in enumerate(palette):
        L.append('    public const int C_%s = %d;' % (name.upper(), i))
    L.append('')
    flat = []
    for name, rgb in palette:
        flat += [f(rgb[0]), f(rgb[1]), f(rgb[2])]
    L += array('float', 'Colour', flat, 'The palette: red, green and blue in turn. ' + ', '.join(n for n, _ in palette), 12)
    L += array('int', 'LookFit', [str(fx_looks.FITS.index(LOOKS[n]['fit'])) for n in look_names], 'How each look is fitted to a shape: one of the FIT_ constants.', 30)
    L += array('int', 'LookLoop', [str(LOOKS[n]['loop']) for n in look_names], 'Whether a look goes on until it is stopped.', 30)
    L += array('int', 'LookFront', [str(LOOKS[n]['front']) for n in look_names], 'Whether a look sits over the middle of a cone or a rectangle, ahead of the caster.', 30)
    L += array('int', 'LookCopies', [str(LOOKS[n]['copies']) for n in look_names], 'How many copies of a look were built: that many can play at once.', 30)
    L += array('int', 'LookFirst', [str(x) for x in look_first], 'A look\'s first copy among all the copies.', 20)
    L += array('int', 'LookSystem', [str(x) for x in sys_first], 'A look\'s first particle system among all of them. Copy c, part k is at this + c x parts + k.', 20)
    L += array('int', 'LookParts', [str(len(LOOKS[n]['parts'])) for n in look_names], 'How many particle systems a look has.', 30)
    L += array('int', 'LookLite', [str(x) for x in look_lite], 'How many of them, the first ones, everyone sees. The rest are for the caster.', 30)
    L += array('float', 'LookSeconds', [f(x) for x in look_seconds], 'How long a look that does not loop takes.', 14)
    L += array('int', 'LookTints', [str(x) for x in look_tints], 'Which colour each part takes, two bits a part: 0 the first, 1 the second, 2 white.', 20)
    L += array('int', 'StageFirst', [str(x) for x in stage_first], 'The first layer of each stage of each ability: ability x STAGES + stage. The moves follow.', 24)
    L += array('int', 'StageCount', [str(x) for x in stage_count], 'How many layers it has.', 36)
    L += array('int', 'LayerLook', [str(x) for x in layer['look']], 'Each layer\'s look.', 30)
    L += array('int', 'LayerAnchor', [str(x) for x in layer['anchor']], 'Where it plays: one of the ANCHOR_ constants.', 40)
    L += array('int', 'LayerA', [str(x) for x in layer['a']], 'Its first colour, from the palette.', 40)
    L += array('int', 'LayerB', [str(x) for x in layer['b']], 'Its second colour.', 40)
    L += array('float', 'LayerScale', [f(x) for x in layer['scale']], 'Its size: a multiple of the shape for a fitted look, metres across for a beam, a plain scale otherwise.', 20)
    L += array('float', 'LayerDelay', [f(x) for x in layer['delay']], 'Seconds after the stage starts.', 24)
    L += array('int', 'EnemyFirst', [str(x) for x in enemy_first], 'What an enemy attack lands with, by EwGeo\'s shape: the first layer.', 8)
    L += array('int', 'EnemyCount', [str(x) for x in enemy_count], 'And how many.', 8)
    L += array('int', 'CueFirst', [str(x) for x in cue_first], 'The first sound cue of each stage of each ability.', 24)
    L += array('int', 'CueCount', [str(x) for x in cue_count], 'How many cues it has.', 36)
    L += array('int', 'CueClip', [str(x) for x in cue['clip']], 'Each cue\'s clip.', 30)
    L += array('int', 'CueAnchor', [str(x) for x in cue['anchor']], 'Where it is heard from.', 40)
    L += array('float', 'CueVolume', [f(x) for x in cue['vol']], 'How loud, 0 to 1.', 24)
    L += array('float', 'CueJitter', [f(x) for x in cue['jitter']], 'How far its pitch may stray each play, as a share.', 24)
    L += array('float', 'CueDelay', [f(x) for x in cue['delay']], 'Seconds after the stage starts.', 24)
    L += array('int', 'CueLoop', [str(x) for x in cue['loop']], 'Whether it loops until its hold ends.', 40)
    L += array('string', 'ClipName', ['"%s"' % n for n in clip_names], 'The clips, in order: Assets/Edenward/Audio/Fx/EwSfx_<name>.ogg.', 6)
    L += array('int', 'AuraFirst', [str(x) for x in aura_first], 'Each class\'s abilities that stay on the caster while they are on: the first.', 8)
    L += array('int', 'AuraCount', [str(x) for x in aura_count], 'How many. A player sends which are on as one bit each.', 8)
    L += array('int', 'AuraAbility', [str(x) for x in aura_ability], 'The abilities.', 20)
    while L[-1] == '':
        L.pop()
    L.append('}')
    open(OUT_RUNTIME, 'w', encoding='utf-8').write('\n'.join(L) + '\n')

    # ---- the looks, as the builder needs them ----
    E = ['// Edenward - the particle looks, part by part, for Edenward > Build proving ground (EwFxBuilder.cs).',
         '//',
         '// GENERATED by Tools/data/bake_fx.py from Tools/data/fx_looks.py. Do not edit by hand.',
         '',
         'public static class EwFxLookTable',
         '{',
         '    public struct Part',
         '    {',
         '        public string tex;',
         '        public int tilesX, tilesY, blend, tint, tier, space, scale, render, ground, loop, shape, sizeCurve, sizeAxes, alphaCurve, anim;',
         '        public float duration, burstMin, burstMax, burstAt, burst2Min, burst2Max, burst2At, rate;',
         '        public float lifeMin, lifeMax, speedMin, speedMax, sizeMin, sizeMax, wide, rotMin, rotMax, spinMin, spinMax, gravity;',
         '        public float radius, angle, thick, length, boxX, boxY, boxZ, posX, posY, posZ, rotX, rotY, rotZ, scaleX, scaleY, scaleZ, wild, spherize;',
         '        public float velX, velY, velZ, orbit, radial, drag, heat0, heat1, stretchLength, stretchSpeed, pivotX, pivotY, pivotZ, gain;',
         '    }',
         '',
         '    public static readonly string[] Textures = { %s };' % ', '.join('"%s"' % k for k in SHEETS),
         '    public static readonly string[] LookNames = { %s };' % ', '.join('"%s"' % n for n in look_names),
         '    public static readonly int[] LookParts = { %s };' % ', '.join(str(len(LOOKS[n]['parts'])) for n in look_names),
         '    public static readonly int[] LookCopies = { %s };' % ', '.join(str(LOOKS[n]['copies']) for n in look_names),
         '',
         '    public static readonly Part[] Parts =',
         '    {']
    for name in look_names:
        E.append('        // ' + name)
        for p in LOOKS[name]['parts']:
            size, across, down = SHEETS[p['tex']]
            fields = [
                ('tex', '"%s"' % p['tex']), ('tilesX', across), ('tilesY', down),
                ('blend', fx_looks.BLENDS.index(p['blend'])), ('tint', fx_looks.TINTS.index(p['tint'])), ('tier', p['tier']),
                ('space', fx_looks.SPACES.index(p['space'])), ('scale', fx_looks.SCALES.index(p['scale'])),
                ('render', fx_looks.RENDERS.index(p['render'])), ('ground', p['ground']), ('loop', p['loop']),
                ('shape', fx_looks.SHAPES.index(p['shape'])), ('sizeCurve', fx_looks.SIZE_CURVES.index(p['szo'])),
                ('sizeAxes', 0 if p['szaxes'] == 'xyz' else 1), ('alphaCurve', fx_looks.ALPHA_CURVES.index(p['alo'])),
                ('anim', fx_looks.ANIMS.index(p['anim'])),
                ('duration', f(p['dur'])), ('burstMin', f(p['n'][0])), ('burstMax', f(p['n'][1])), ('burstAt', f(p['at'])),
                ('burst2Min', f(p['n2'][0])), ('burst2Max', f(p['n2'][1])), ('burst2At', f(p['at2'])), ('rate', f(p['rate'])),
                ('lifeMin', f(p['life'][0])), ('lifeMax', f(p['life'][1])), ('speedMin', f(p['speed'][0])), ('speedMax', f(p['speed'][1])),
                ('sizeMin', f(p['size'][0])), ('sizeMax', f(p['size'][1])), ('wide', f(p['wide'])),
                ('rotMin', f(p['rot'][0])), ('rotMax', f(p['rot'][1])), ('spinMin', f(p['spin'][0])), ('spinMax', f(p['spin'][1])),
                ('gravity', f(p['grav'])), ('radius', f(p['r'])), ('angle', f(p['ang'])), ('thick', f(p['thick'])), ('length', f(p['length'])),
                ('boxX', f(p['box'][0])), ('boxY', f(p['box'][1])), ('boxZ', f(p['box'][2])),
                ('posX', f(p['spos'][0])), ('posY', f(p['spos'][1])), ('posZ', f(p['spos'][2])),
                ('rotX', f(p['srot'][0])), ('rotY', f(p['srot'][1])), ('rotZ', f(p['srot'][2])),
                ('scaleX', f(p['sscale'][0])), ('scaleY', f(p['sscale'][1])), ('scaleZ', f(p['sscale'][2])),
                ('wild', f(p['wild'])), ('spherize', f(p['sph'])),
                ('velX', f(p['vel'][0])), ('velY', f(p['vel'][1])), ('velZ', f(p['vel'][2])), ('orbit', f(p['orbit'])),
                ('radial', f(p['radial'])), ('drag', f(p['drag'])), ('heat0', f(p['heat'][0])), ('heat1', f(p['heat'][1])),
                ('stretchLength', f(p['stretch'][0])), ('stretchSpeed', f(p['stretch'][1])),
                ('pivotX', f(p['pivot'][0])), ('pivotY', f(p['pivot'][1])), ('pivotZ', f(p['pivot'][2])), ('gain', f(p['gain'])),
            ]
            # only what differs from zero is written, so a row stays readable
            kept = [(k, v) for k, v in fields if str(v) not in ('0', '0f')]
            E.append('        new Part { ' + ', '.join('%s = %s' % (k, v) for k, v in kept) + ' },')
    E += ['    };', '}']
    open(OUT_EDITOR, 'w', encoding='utf-8').write('\n'.join(E) + '\n')

    # ---- the same, to read ----
    with open(os.path.join(DATA, 'ability_fx.csv'), 'w', newline='', encoding='utf-8') as out:
        w = csv.writer(out, lineterminator='\n')
        w.writerow(['ability', 'stage', 'look', 'plays_at', 'colour', 'second_colour', 'size', 'delay'])
        w.writerows(table_rows)
    with open(os.path.join(DATA, 'ability_sounds.csv'), 'w', newline='', encoding='utf-8') as out:
        w = csv.writer(out, lineterminator='\n')
        w.writerow(['ability', 'stage', 'clip', 'heard_from', 'volume', 'pitch_stray', 'delay', 'loops'])
        w.writerows(sound_rows)
    return count - 1, len(look_names), systems, len(layer['look']), len(clip_names), len(cue['clip'])


if __name__ == '__main__':
    print('effects: %d abilities, %d looks (%d particle systems), %d layers, %d clips, %d cues -> EwFxTable.cs, EwFxLookTable.cs' % fx())
