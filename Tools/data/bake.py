"""Bakes the data tables in Data/ into C# that UdonSharp can read.

    python3 Tools/data/bake.py

Data/abilities.csv  ->  Assets/Edenward/Scripts/Data/EwAbilityTable.cs
Data/tuning.csv     ->  Assets/Edenward/Scripts/Data/EwTuning.cs

Edit the CSV files in a spreadsheet, run this, and Unity picks up the new numbers. The script stops
with a message when a row breaks a rule, so a typing mistake never reaches the game.

Columns of abilities.csv:
  id           the row's number, counting from 0 with no gaps. Saved action sets hold these, so never renumber
  key          a short name in lower case, used for the constant in code: quick_draw becomes QUICK_DRAW
  name         what players see
  class        none, gunslinger, vanguard, mender, weaver, shade, tinkerer or enemy
  slot         none, weapon (what an arm does with nothing picked), wheel (one of the abilities a player picks
               from for the two wheels), mobility, signature or enemy
  group        for a wheel ability: assault (damage), support (the class's second role: healing or tanking) or utility
  level        the level that unlocks it
  shape, a, b  the telegraph: none, circle (a radius), cone (a radius, b full angle in degrees),
               rect (a length, b width) or ring (a inner radius, b outer radius). Metres
  range        0 for a shape at the caster; otherwise how far away it can be placed, in metres
  cast         seconds the telegraph fills before it lands
  hold         for a held ability: seconds to a full hold
  repeat       the shortest time between two shots, in seconds. An ability with no hold keeps firing at this
               rate while its input is held. An ability with a hold cannot fire sooner than this after its last shot
  cooldown     seconds. Every wheel, mobility and signature ability needs one.
               The cooldown of an ability with a hold starts when its shot fires
  cost         class resource spent
  gain         class resource gained by a hit; gain_full is the gain at a full hold
  power        the size of the hit in shots; power_full is the size at a full hold
  pulses       how many times it lands; pulse_gap is the seconds between
  linger       seconds the telegraph stays after it first lands
  hits         none, first (the nearest target in the shape) or all
  flags        any of: mend (heals while Mending Rounds is on), heal, interrupt, toggle, dash, slow, taunt, sword (the Vanguard's
               main-arm wheel only), cannon (the Vanguard's off-arm wheel only), finisher (spends all; power per point),
               stance, guard (a is the share cut, b the seconds, with no shape), haste, stealth, channel (a stream:
               while its input is held it lands every repeat seconds, for up to hold seconds), echo (lands again 0.5 s
               later), amplify (the next three lines are 50% longer and twice as wide), move (carries the player
               range metres the way they aim), back (a move goes backwards), seek (a move goes to the nearest foe
               within range), summon (a bot that flies with the player for its pulses and lands them at the mark
               or the nearest foe within range). Separate with spaces
  tier         for a wheel ability, the number its tiers 1 and 3 each raise by 10%: damage, healing, shield (the size
               of a shield), guard (the share of damage a guard or stance cuts), duration (how long its effect lasts)
               or cooldown (10% shorter). An attack raises damage, a heal healing, a utility ability its cooldown.
               none for everything that is not on a wheel
"""
import csv
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
DATA = os.path.join(ROOT, 'Data')
OUT = os.path.join(ROOT, 'Assets', 'Edenward', 'Scripts', 'Data')

CLASSES = ['gunslinger', 'vanguard', 'mender', 'weaver', 'shade', 'tinkerer']     # the save's class ids, 0 to 5
SLOTS = ['none', 'weapon', 'wheel', 'mobility', 'signature', 'enemy']
GROUPS = ['none', 'assault', 'support', 'utility']
SHAPES = ['circle', 'cone', 'rect', 'ring']                                       # EwGeo's shape numbers
HITS = ['none', 'first', 'all']
FLAGS = ['mend', 'heal', 'interrupt', 'toggle', 'dash', 'slow', 'taunt', 'sword', 'cannon', 'finisher', 'stance', 'guard', 'haste', 'stealth', 'channel', 'echo', 'amplify', 'move', 'back', 'seek', 'summon']
TIERS = ['none', 'damage', 'healing', 'shield', 'guard', 'duration', 'cooldown']
NUMBERS = ['a', 'b', 'range', 'cast', 'hold', 'repeat', 'cooldown', 'cost', 'gain', 'gain_full', 'power', 'power_full',
           'pulse_gap', 'linger']


def fail(message):
    sys.exit('bake.py: ' + message)


def f(x):
    """A float as C# writes it."""
    s = repr(round(float(x), 6))
    if s.endswith('.0'):
        s = s[:-2]
    return s + 'f'


def q(text):
    return '"' + text.replace('\\', '\\\\').replace('"', '\\"') + '"'


def array(kind, name, values, comment, per_line=12):
    lines = ['    // ' + comment, '    public static %s[] %s()' % (kind, name), '    {', '        return new %s[]' % kind, '        {']
    for i in range(0, len(values), per_line):
        last = i + per_line >= len(values)
        lines.append('            ' + ', '.join(values[i:i + per_line]) + ('' if last else ','))
    lines += ['        };', '    }', '']
    return lines


def abilities():
    path = os.path.join(DATA, 'abilities.csv')
    rows = list(csv.DictReader(open(path, newline='', encoding='utf-8')))
    keys = set()
    for n, r in enumerate(rows):
        where = 'abilities.csv row %d (%s)' % (n + 2, r.get('key', '?'))
        if r['id'].strip() != str(n):
            fail('%s: id is %s but the row is number %d. Ids count from 0 with no gaps.' % (where, r['id'], n))
        key = r['key'].strip()
        if not key or key != key.lower() or not key.replace('_', '').isalnum() or key in keys:
            fail('%s: key must be unique, lower case, letters, digits and underscores.' % where)
        keys.add(key)
        if r['class'] not in CLASSES + ['none', 'enemy']:
            fail('%s: unknown class %s.' % (where, r['class']))
        if r['slot'] not in SLOTS:
            fail('%s: unknown slot %s.' % (where, r['slot']))
        if r['group'] not in GROUPS:
            fail('%s: unknown group %s.' % (where, r['group']))
        if (r['slot'] == 'wheel') != (r['group'] != 'none'):
            fail('%s: every wheel ability has a group, and nothing else has one.' % where)
        if r['shape'] not in SHAPES + ['none']:
            fail('%s: unknown shape %s.' % (where, r['shape']))
        if r['hits'] not in HITS:
            fail('%s: hits must be none, first or all.' % where)
        for flag in r['flags'].split():
            if flag not in FLAGS:
                fail('%s: unknown flag %s.' % (where, flag))
        if r['tier'] not in TIERS:
            fail('%s: tier must be one of %s.' % (where, ', '.join(TIERS)))
        if (r['slot'] == 'wheel') != (r['tier'] != 'none'):
            fail('%s: every wheel ability says what its tiers raise, and nothing else does.' % where)
        if r['tier'] == 'damage' and float(r['power']) <= 0 and 'finisher' not in r['flags'].split():
            fail('%s: tiers that raise damage need an ability that deals damage.' % where)
        if r['tier'] == 'healing' and 'heal' not in r['flags'].split() and 'mend' not in r['flags'].split() and r['key'] != 'mending_rounds':
            fail('%s: tiers that raise healing need an ability that heals.' % where)
        for col in NUMBERS:
            try:
                v = float(r[col])
            except ValueError:
                fail('%s: %s is not a number.' % (where, col))
            if v < 0:
                fail('%s: %s is below zero.' % (where, col))
        for col in ('level', 'pulses'):
            if not r[col].strip().isdigit():
                fail('%s: %s must be a whole number.' % (where, col))
        a, b = float(r['a']), float(r['b'])
        if r['shape'] != 'none' and a <= 0:
            fail('%s: a shape needs a size in column a.' % where)
        if r['shape'] == 'cone' and not 0 < b <= 360:
            fail('%s: a cone needs an angle from 1 to 360 in column b.' % where)
        if r['shape'] == 'rect' and b <= 0:
            fail('%s: a rectangle needs a width in column b.' % where)
        if r['shape'] == 'ring' and b <= a:
            fail('%s: a ring needs an outer radius in column b larger than its inner radius in column a.' % where)
        if r['hits'] != 'none' and r['shape'] == 'none':
            fail('%s: an ability that hits needs a shape.' % where)
        if r['slot'] == 'weapon' and float(r['repeat']) <= 0:
            fail('%s: a weapon attack has no cooldown, so it needs a repeat: the shortest time between two shots.' % where)
        if int(r['pulses']) > 1 and float(r['pulse_gap']) <= 0:
            fail('%s: several pulses need a pulse_gap.' % where)
        if r['slot'] in ('wheel', 'mobility', 'signature') and float(r['cooldown']) <= 0:
            fail('%s: every ability has a cooldown. Only the weapon attack has none.' % where)
        if float(r['power_full']) < float(r['power']) or float(r['gain_full']) < float(r['gain']):
            fail('%s: the full-hold values must not be smaller than the tap values.' % where)

    def cls(r):
        return str(CLASSES.index(r['class'])) if r['class'] in CLASSES else ('-1' if r['class'] == 'none' else '-2')

    def flags(r):
        return str(sum(1 << FLAGS.index(x) for x in r['flags'].split()))

    L = ['// Edenward - the ability table (design document, sections 9 and 10).',
         '//',
         '// GENERATED by Tools/data/bake.py from Data/abilities.csv. Do not edit by hand: change the CSV and bake again.',
         '// A row\'s number is the ability\'s id. Each list has one entry for every row.',
         '',
         'public static class EwAbilityTable',
         '{',
         '    public const int COUNT = %d;' % len(rows),
         '']
    for n, r in enumerate(rows):
        L.append('    public const int %s = %d;' % (r['key'].upper(), n))
    L += ['',
          '    // Slot kinds.']
    for n, s in enumerate(SLOTS):
        L.append('    public const int SLOT_%s = %d;' % (s.upper(), n))
    L += ['',
          '    // What an ability hits.',
          '    public const int HITS_NONE = 0;',
          '    public const int HITS_FIRST = 1;      // the nearest target inside the shape',
          '    public const int HITS_ALL = 2;        // every target inside the shape',
          '',
          '    // Flags, added together in Flags().']
    notes = {'mend': 'heals while Mending Rounds is on', 'heal': 'always heals', 'interrupt': 'removes an armor pip or breaks a cast',
             'toggle': 'switches on and off', 'dash': 'moves the player and uses a dash charge', 'slow': 'slows enemies',
             'taunt': 'makes the foe attack the user', 'sword': "only on the Vanguard's main-arm wheel",
             'cannon': "only on the Vanguard's off-arm wheel", 'finisher': 'spends all of the resource; power is per point',
             'stance': 'the tank stance, switched on and off', 'guard': 'cuts damage taken by a (a share) for b seconds',
             'haste': 'party haste for 40 s, then Burned Out', 'stealth': 'vanish until the next attack',
             'channel': 'held: lands every repeat seconds for up to hold seconds',
             'echo': 'lands again 0.5 s after it lands', 'amplify': 'makes the next three lines bigger',
             'move': 'carries the player range metres the way they aim', 'back': 'a move goes backwards from the aim',
             'seek': 'a move goes to the nearest foe within range', 'summon': 'a bot that flies with the player and pulses at the mark or the nearest foe'}
    for n, fl in enumerate(FLAGS):
        L.append('    public const int FLAG_%s = %d;%s// %s' % (fl.upper(), 1 << n, ' ' * (12 - len(fl) - len(str(1 << n))), notes[fl]))
    L += ['', '    // What tiers 1 and 3 of a wheel ability each raise by 10%, in TierKind().']
    for n, t in enumerate(TIERS):
        L.append('    public const int TIER_%s = %d;' % (t.upper(), n))
    L.append('')
    L += array('string', 'Name', [q(r['name']) for r in rows], 'What players see.', 6)
    L += array('int', 'ClassId', [cls(r) for r in rows], 'The class, as the save numbers them: 0 Gunslinger to 5 Tinkerer. -1 none, -2 an enemy.')
    L += array('int', 'Slot', [str(SLOTS.index(r['slot'])) for r in rows], 'The slot kind: one of the SLOT_ constants.')
    L += array('int', 'Group', [str(GROUPS.index(r['group'])) for r in rows], 'For a wheel ability: 1 assault, 2 support, 3 utility. 0 for everything else.')
    L += array('int', 'Level', [r['level'].strip() for r in rows], 'The level that unlocks it.')
    L += array('int', 'Shape', [str(SHAPES.index(r['shape'])) if r['shape'] in SHAPES else '-1' for r in rows],
               "The telegraph's shape, as EwGeo numbers them: 0 circle, 1 cone, 2 rectangle, 3 ring. -1 for none.")
    L += array('float', 'A', [f(r['a']) for r in rows], 'The shape\'s first size in metres: radius, radius, length, inner radius.')
    L += array('float', 'B', [f(r['b']) for r in rows], 'The shape\'s second size: nothing, full angle in degrees, width, outer radius.')
    L += array('float', 'Range', [f(r['range']) for r in rows], '0 for a shape at the caster. Otherwise how far away it can be placed, in metres.')
    L += array('float', 'Cast', [f(r['cast']) for r in rows], 'Seconds the telegraph fills before it lands.')
    L += array('float', 'Hold', [f(r['hold']) for r in rows], 'For an ability held to charge: seconds to a full hold.')
    L += array('float', 'Repeat', [f(r['repeat']) for r in rows], 'For an ability held to keep firing: seconds between shots.')
    L += array('float', 'Cooldown', [f(r['cooldown']) for r in rows], 'Seconds.')
    L += array('float', 'Cost', [f(r['cost']) for r in rows], 'Class resource spent.')
    L += array('float', 'Gain', [f(r['gain']) for r in rows], 'Class resource gained by a hit.')
    L += array('float', 'GainFull', [f(r['gain_full']) for r in rows], 'Class resource gained by a hit at a full hold.')
    L += array('float', 'Power', [f(r['power']) for r in rows], 'The size of the hit, in shots.')
    L += array('float', 'PowerFull', [f(r['power_full']) for r in rows], 'The size of the hit at a full hold, in shots.')
    L += array('int', 'Pulses', [r['pulses'].strip() for r in rows], 'How many times it lands. 0 and 1 both mean once.')
    L += array('float', 'PulseGap', [f(r['pulse_gap']) for r in rows], 'Seconds between pulses.')
    L += array('float', 'Linger', [f(r['linger']) for r in rows], 'Seconds the telegraph stays after it first lands.')
    L += array('int', 'Hits', [str(HITS.index(r['hits'])) for r in rows], 'What it hits: one of the HITS_ constants.')
    L += array('int', 'Flags', [flags(r) for r in rows], 'The FLAG_ constants that apply, added together.')
    L += array('int', 'TierKind', [str(TIERS.index(r['tier'])) for r in rows], 'What tiers 1 and 3 raise: one of the TIER_ constants.')
    while L[-1] == '':
        L.pop()
    L.append('}')
    open(os.path.join(OUT, 'EwAbilityTable.cs'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    # each class is to have 20 abilities to choose from for its two wheels
    for c in CLASSES:
        have = [r for r in rows if r['class'] == c and r['slot'] == 'wheel']
        if have:
            by = {g: sum(1 for r in have if r['group'] == g) for g in GROUPS[1:]}
            print('  %s: %d of 20 wheel abilities in the table (assault %d, support %d, utility %d)'
                  % (c, len(have), by['assault'], by['support'], by['utility']))
    return len(rows)


def tuning():
    path = os.path.join(DATA, 'tuning.csv')
    rows = list(csv.DictReader(open(path, newline='', encoding='utf-8')))
    L = ['// Edenward - tuning numbers that are not part of one ability (design document, sections 9, 10 and 12).',
         '//',
         '// GENERATED by Tools/data/bake.py from Data/tuning.csv. Do not edit by hand: change the CSV and bake again.',
         '',
         'public static class EwTuning',
         '{']
    seen = set()
    for n, r in enumerate(rows):
        key = r['key'].strip()
        if not key or key != key.upper() or not key.replace('_', '').isalnum() or key in seen:
            fail('tuning.csv row %d: key must be unique, upper case, letters, digits and underscores.' % (n + 2))
        seen.add(key)
        try:
            float(r['value'])
        except ValueError:
            fail('tuning.csv row %d (%s): value is not a number.' % (n + 2, key))
        L.append('    // ' + r['note'].strip())
        L.append('    public const float %s = %s;' % (key, f(r['value'])))
    L.append('}')
    open(os.path.join(OUT, 'EwTuning.cs'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    return len(rows)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    print('abilities: %d rows -> EwAbilityTable.cs' % abilities())
    print('tuning: %d numbers -> EwTuning.cs' % tuning())
