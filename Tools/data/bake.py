"""Bakes the data tables in Data/ into C# that UdonSharp can read.

    python3 Tools/data/bake.py

Data/abilities.csv  ->  Assets/Edenward/Scripts/Data/EwAbilityTable.cs
Data/tuning.csv     ->  Assets/Edenward/Scripts/Data/EwTuning.cs
Data/enemies.csv and Data/enemy_attacks.csv  ->  Assets/Edenward/Scripts/Data/EwEnemyTable.cs
Data/manufacturers.csv, items.csv, augments.csv and loot.csv  ->  EwItemTable.cs (by Tools/data/bake_items.py)
Tools/data/fx_looks.py and fx_lines.py  ->  EwFxTable.cs and Editor/EwFxLookTable.cs (by Tools/data/bake_fx.py)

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
               or the nearest foe within range), barrier (a shield of extra x full health for extra_seconds: the
               caster's with no shape, else every ally inside), cover (a field: allies inside take extra less for
               extra_seconds), own (a cover field for the caster alone), laststand (with guard: health cannot fall
               below 1), dot (the foe hit takes extra shots over extra_seconds), hot (each ally hit regains extra
               shots over extra_seconds), mark (the foe hit takes extra more damage from the whole party for
               extra_seconds), ricochet (extra shots to two more foes within 8 m of the first). Separate with spaces
  extra, extra_seconds   the second number some flags need, and how long it lasts
  tier         for a wheel ability, the number its tiers 1 and 3 each raise by 10%: damage, healing, shield (the size
               of a shield), guard (the share of damage a guard or stance cuts), duration (how long its effect lasts)
               or cooldown (10% shorter). An attack raises damage, a heal healing, a utility ability its cooldown.
               none for everything that is not on a wheel

Columns of enemies.csv (design document, section 15):
  id           the row's number, counting from 0 with no gaps
  key, name    as for abilities
  family       warden, bloom, spark or echo
  rank         minion, standard, elite, champion or boss. The rank sets its health: 0.3, 1, 4, 12 and
               BOSS_HEALTH_RANK times ENEMY_HEALTH_PER_LEVEL x its level
  party        the number of players it is built for. 1 for everything in the open world that is not made
               for a group: it never changes with the players who are there. More than 1 (a rare creature, a
               world boss, a raid boss): each player beyond the first adds BOSS_HEALTH_PER_PLAYER of its
               health and one armor pip, up to its own pips
  loot         empty, or a manufacturer's key: the kind's first drop is then an Epic item from that manufacturer,
               which is how a raid boss gives its raid's own set
  least        empty for 1, or the fewest players it is ever sized for: a raid boss with 12 here has, against
               fewer than twelve, the health and armor pips it has against twelve
  health       empty for the rank's health, or the row's own multiple of a standard enemy's
  enrage       empty for ENRAGE_AFTER, or the seconds into a boss's fight before its soft enrage starts
  level        its level, which sets how hard its attacks hit
  armor        its Armor
  speed        metres a second. 0 for one that stands still
  radius       metres from its centre that count as its body in a hit test
  notice       metres within which it attacks a player
  reach        how close it comes to its target before it stops, in metres
  pips         interrupt armor. 0 for anything built for one player. For a group: 1 for an elite, 2 for a
               champion, 2 or 3 for a boss
  phases       parts its health bar is marked in
  attacks      keys of enemy_attacks.csv, separated by spaces, in the order its casts are numbered. At most 15

Columns of enemy_attacks.csv:
  key, name    as for abilities
  shape, a, b  the telegraph, as for abilities. none for a cast with nothing to dodge
  place        self (the shape starts at the enemy and points at its target), target (it is placed under its
               target), players (spread: a circle follows every player in range, and each is hit once for every
               circle they stand in) or mark (stack: a circle follows one marked player, and the hit, which is
               power for each player of the group, is shared by those inside)
  range        its target must be within this many metres for it to start. 0 for an attack that only follows another
  cast         seconds the telegraph fills before it lands
  recover      seconds it waits after the cast before it does anything else
  cooldown     seconds before it can use this attack again
  power        the size of the hit in shots at the enemy's own level
  weight       how often it picks this attack against its others. 0 for an attack that only follows another
  phase        0 for any phase; a number for that one phase of its health bar; a number and + (2+) for that
               phase and every later one
  count        how many shapes the cast draws
  gap          seconds between one shape landing and the next
  spread       for lanes (rect): metres between the middles of two lanes. For circles: metres the others lie from the first
  flags        any of: charge (as the shape lands the enemy drives its length), repair (as the cast ends its fallen
               pack-mates stand up at half health and it heals itself), centred (the shapes are centred on the enemy
               instead of starting at it), offset (lanes are shifted by half the spread), reverse (the shapes land
               in the opposite order across the ground), everyone (no shape: everyone within range is hit, so it
               is healed through), sunder (whoever it hits takes SUNDER_STEP more from the next for
               SUNDER_SECONDS: the tank swap), summon (as the cast ends the pack's reserves join the fight),
               erase (if the cast ends the fight's meter rises by ERASURE_STEP, and a player who breaks it gains
               Feedback), banish (as the cast ends its target is sent to the banish point), forget (as the cast
               ends it forgets its grudges), uneven (only while it has more of its health left than its twin by
               RECONCILE_GAP), near (only while its twin is within COLLISION_RANGE), copy (a mark that is not
               shared: whoever it hits besides the marked player is marked next), still (a raid boss stands
               still for this cast. A raid boss otherwise keeps following the player with the most threat
               while it casts; every other enemy stands still for every cast)
  then         the key of an attack it casts straight after this one, toward wherever its target then stands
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
FLAGS = ['mend', 'heal', 'interrupt', 'toggle', 'dash', 'slow', 'taunt', 'sword', 'cannon', 'finisher', 'stance', 'guard', 'haste', 'stealth', 'channel', 'echo', 'amplify', 'move', 'back', 'seek', 'summon',
         'barrier', 'cover', 'own', 'laststand', 'dot', 'hot', 'mark', 'ricochet']
TIERS = ['none', 'damage', 'healing', 'shield', 'guard', 'duration', 'cooldown']
NUMBERS = ['a', 'b', 'range', 'cast', 'hold', 'repeat', 'cooldown', 'cost', 'gain', 'gain_full', 'power', 'power_full',
           'pulse_gap', 'linger', 'extra', 'extra_seconds']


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
        for col in ('extra', 'extra_seconds'):
            if not (r.get(col) or '').strip():
                r[col] = '0'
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
        free = 'stance' in r['flags'].split() or 'channel' in r['flags'].split()
        if r['slot'] in ('wheel', 'mobility', 'signature') and float(r['cooldown']) <= 0 and not free:
            fail('%s: every ability has a cooldown. Only the weapon attack, a tank stance and a stream have none.' % where)
        for flag, need in (('barrier', 'extra (a share of full health) and extra_seconds'), ('cover', 'extra (the share cut) and extra_seconds'),
                           ('dot', 'extra (shots over the time) and extra_seconds'), ('hot', 'extra (shots over the time) and extra_seconds'),
                           ('mark', 'extra (the share more) and extra_seconds'), ('ricochet', 'extra (shots to each of two more foes)')):
            if flag in r['flags'].split() and (float(r['extra']) <= 0 or (flag != 'ricochet' and float(r['extra_seconds']) <= 0)):
                fail('%s: the %s flag needs %s.' % (where, flag, need))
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
             'seek': 'a move goes to the nearest foe within range', 'summon': 'a bot that flies with the player and pulses at the mark or the nearest foe',
             'barrier': 'a shield of extra x full health for extra_seconds', 'cover': 'a field: allies inside take extra less',
             'own': 'a cover field for the caster alone', 'laststand': 'with guard: health cannot fall below 1',
             'dot': 'the foe hit takes extra shots over extra_seconds', 'hot': 'each ally hit regains extra shots over extra_seconds',
             'mark': 'the foe hit takes extra more from the party', 'ricochet': 'extra shots to two more foes within 8 m'}
    for n, fl in enumerate(FLAGS):
        L.append('    public const int FLAG_%s = %d;%s// %s' % (fl.upper(), 1 << n, ' ' * max(1, 12 - len(fl) - len(str(1 << n))), notes[fl]))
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
    L += array('float', 'Extra', [f(r['extra']) for r in rows], 'A second number: a shield or cover share, damage or healing over time in shots, a mark\'s share, a ricochet\'s shots.')
    L += array('float', 'ExtraSeconds', [f(r['extra_seconds']) for r in rows], 'How long the second number lasts, in seconds.')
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


RANKS = ['minion', 'standard', 'elite', 'champion', 'boss']          # EwDummy's rank numbers, 0 to 4
RANK_HEALTH = [0.3, 1.0, 4.0, 12.0, 8.0]                             # times one standard enemy, from the rank table in section 15;
                                                                     # a boss's is BOSS_HEALTH_RANK in tuning.csv when that is there
RANK_TELEGRAPHS = [1, 2, 3, 4, 0]                                    # how many telegraphs a rank has; a boss has patterns
FAMILIES = ['warden', 'bloom', 'spark', 'echo']
ENEMY_FLAGS = ['charge', 'repair', 'centred', 'offset', 'reverse', 'everyone', 'sunder', 'summon', 'erase', 'banish', 'forget', 'uneven', 'near', 'copy', 'still']
PLACES = ['self', 'target', 'players', 'mark']
ATTACK_NUMBERS = ['a', 'b', 'range', 'cast', 'recover', 'cooldown', 'power', 'gap', 'spread']
MAX_ATTACKS = 15                                                     # a cast is synced as a number from 1 to 15
MAX_SHAPES = 6                                                       # shapes one cast may draw


def enemies():
    tuning_rows = {r['key']: float(r['value']) for r in csv.DictReader(open(os.path.join(DATA, 'tuning.csv'), newline='', encoding='utf-8'))}
    per_level = tuning_rows['ENEMY_HEALTH_PER_LEVEL']
    if 'BOSS_HEALTH_RANK' in tuning_rows:
        RANK_HEALTH[RANKS.index('boss')] = float(tuning_rows['BOSS_HEALTH_RANK'])
    attacks = list(csv.DictReader(open(os.path.join(DATA, 'enemy_attacks.csv'), newline='', encoding='utf-8')))
    rows = list(csv.DictReader(open(os.path.join(DATA, 'enemies.csv'), newline='', encoding='utf-8')))
    by_key = {}
    for n, r in enumerate(attacks):
        where = 'enemy_attacks.csv row %d (%s)' % (n + 2, r.get('key', '?'))
        key = r['key'].strip()
        if not key or key != key.lower() or not key.replace('_', '').isalnum() or key in by_key:
            fail('%s: key must be unique, lower case, letters, digits and underscores.' % where)
        by_key[key] = r
        if r['shape'] not in SHAPES + ['none']:
            fail('%s: unknown shape %s.' % (where, r['shape']))
        if r['place'] not in PLACES:
            fail('%s: place must be one of %s.' % (where, ', '.join(PLACES)))
        if r['place'] in ('players', 'mark') and (r['shape'] != 'circle' or r['count'].strip() != '1'):
            fail('%s: a mark on players is one circle.' % where)
        for flag in r['flags'].split():
            if flag not in ENEMY_FLAGS:
                fail('%s: unknown flag %s.' % (where, flag))
        for col in ATTACK_NUMBERS:
            try:
                v = float(r[col])
            except ValueError:
                fail('%s: %s is not a number.' % (where, col))
            if v < 0:
                fail('%s: %s is below zero.' % (where, col))
        for col in ('weight', 'count'):
            if not r[col].strip().isdigit():
                fail('%s: %s must be a whole number.' % (where, col))
        if not r['phase'].strip().rstrip('+').isdigit() or r['phase'].strip() == '0+':
            fail('%s: phase is 0 for any, a number for that phase only, or a number and + for that phase and every later one.' % where)
        a, b, count = float(r['a']), float(r['b']), int(r['count'])
        if not 1 <= count <= MAX_SHAPES:
            fail('%s: count must be from 1 to %d.' % (where, MAX_SHAPES))
        if float(r['cast']) <= 0:
            fail('%s: every attack needs a cast time, so that it can be seen coming.' % where)
        if r['shape'] != 'none' and a <= 0:
            fail('%s: a shape needs a size in column a.' % where)
        if r['shape'] == 'cone' and not 0 < b <= 360:
            fail('%s: a cone needs an angle from 1 to 360 in column b.' % where)
        if r['shape'] == 'rect' and b <= 0:
            fail('%s: a rectangle needs a width in column b.' % where)
        if r['shape'] == 'ring' and b <= a:
            fail('%s: a ring needs an outer radius in column b larger than its inner radius in column a.' % where)
        if r['shape'] == 'none' and float(r['power']) > 0 and 'everyone' not in r['flags'].split():
            fail('%s: an attack that hits needs a shape, unless it hits everyone.' % where)
        if 'copy' in r['flags'].split() and r['place'] != 'mark':
            fail('%s: copy belongs to a mark.' % where)
        if 'everyone' in r['flags'].split() and r['shape'] != 'none':
            fail('%s: an attack that hits everyone has no shape: there is nowhere to stand.' % where)
        if 'charge' in r['flags'].split() and (r['shape'] != 'rect' or r['place'] != 'self' or count != 1):
            fail('%s: a charge is one rectangle that starts at the enemy.' % where)
        if count > 1 and r['shape'] == 'rect' and float(r['spread']) <= b:
            fail('%s: lanes need a spread wider than one lane, or there is no safe ground between them.' % where)
        if int(r['weight']) > 0 and float(r['range']) <= 0:
            fail('%s: an attack it can pick needs a range.' % where)
    for n, r in enumerate(attacks):
        then = r['then'].strip()
        if then and then not in by_key:
            fail('enemy_attacks.csv row %d (%s): then names %s, which is not an attack.' % (n + 2, r['key'], then))
        if then and by_key[then]['then'].strip():
            fail('enemy_attacks.csv row %d (%s): an attack that follows another cannot be followed in turn.' % (n + 2, r['key']))

    # every enemy's attacks become one stretch of the attack lists, in the order the enemy names them
    order = []            # (enemy row, attack row)
    starts, counts = [], []
    keys = set()
    for n, r in enumerate(rows):
        where = 'enemies.csv row %d (%s)' % (n + 2, r.get('key', '?'))
        if r['id'].strip() != str(n):
            fail('%s: id is %s but the row is number %d. Ids count from 0 with no gaps.' % (where, r['id'], n))
        key = r['key'].strip()
        if not key or key != key.lower() or not key.replace('_', '').isalnum() or key in keys:
            fail('%s: key must be unique, lower case, letters, digits and underscores.' % where)
        keys.add(key)
        if r['family'] not in FAMILIES:
            fail('%s: unknown family %s.' % (where, r['family']))
        if r['rank'] not in RANKS:
            fail('%s: unknown rank %s.' % (where, r['rank']))
        for col in ('armor', 'speed', 'radius', 'notice', 'reach'):
            try:
                if float(r[col]) < 0:
                    fail('%s: %s is below zero.' % (where, col))
            except ValueError:
                fail('%s: %s is not a number.' % (where, col))
        for col in ('level', 'pips', 'phases'):
            if not r[col].strip().isdigit():
                fail('%s: %s must be a whole number.' % (where, col))
        rank = RANKS.index(r['rank'])
        pips = int(r['pips'])
        if not r['party'].strip().isdigit() or not 1 <= int(r['party']) <= 40:
            fail('%s: party is the number of players it is built for, from 1 to 40.' % where)
        if r['least'].strip() and (not r['least'].strip().isdigit() or not 1 <= int(r['least']) <= int(r['party'])):
            fail('%s: least is the fewest players it is ever sized for, from 1 to its party, or empty for 1.' % where)
        for col in ('health', 'enrage'):
            if r[col].strip():
                try:
                    if float(r[col]) <= 0:
                        fail('%s: %s must be above zero, or empty.' % (where, col))
                except ValueError:
                    fail('%s: %s is not a number.' % (where, col))
        # Interrupt armor is a check on a group. An enemy built for one player has none, whatever its rank
        allowed = (0,) if int(r['party']) == 1 else {0: (0,), 1: (0,), 2: (1,), 3: (2,), 4: (0, 2, 3)}[rank]       # a boss whose casts one player must break has none
        if pips not in allowed:
            fail('%s: a %s built for %s carries %s armor pips.' % (where, r['rank'], r['party'], ' or '.join(str(x) for x in allowed)))
        if int(r['phases']) < 1 or (rank < 4 and int(r['phases']) != 1):
            fail('%s: only a boss fights in phases.' % where)
        mine = r['attacks'].split()
        if not mine or len(mine) > MAX_ATTACKS:
            fail('%s: an enemy needs from 1 to %d attacks.' % (where, MAX_ATTACKS))
        for a in mine:
            if a not in by_key:
                fail('%s: attack %s is not in enemy_attacks.csv.' % (where, a))
            then = by_key[a]['then'].strip()
            if then and then not in mine:
                fail('%s: %s is followed by %s, so the enemy needs that attack too.' % (where, a, then))
            if int(by_key[a]['phase'].strip().rstrip('+')) > int(r['phases']):
                fail('%s: %s is for phase %s but the enemy has %s.' % (where, a, by_key[a]['phase'], r['phases']))
        if not any(int(by_key[a]['weight']) > 0 for a in mine):
            fail('%s: it has no attack it can pick.' % where)
        shapes = sum(1 for a in mine if by_key[a]['shape'] != 'none')
        if rank < 4 and shapes != RANK_TELEGRAPHS[rank]:
            print('  note: %s is a %s with %d telegraphs; the rank table gives a %s %d.' % (r['name'], r['rank'], shapes, r['rank'], RANK_TELEGRAPHS[rank]))
        starts.append(len(order))
        counts.append(len(mine))
        for a in mine:
            order.append((n, by_key[a], mine))

    def then_of(entry):
        n, a, mine = entry
        return str(mine.index(a['then'].strip())) if a['then'].strip() else '-1'

    def phase_of(a):
        p = a['phase'].strip()
        return '-' + p[:-1] if p.endswith('+') else p

    def health_of(r):
        times = float(r['health']) if r['health'].strip() else RANK_HEALTH[RANKS.index(r['rank'])]
        return f(times * per_level * int(r['level']))

    def eflags(a):
        return str(sum(1 << ENEMY_FLAGS.index(x) for x in a['flags'].split()))

    L = ['// Edenward - the enemy table (design document, section 15).',
         '//',
         '// GENERATED by Tools/data/bake.py from Data/enemies.csv and Data/enemy_attacks.csv. Do not edit by hand:',
         '// change the CSV files and bake again.',
         '//',
         '// The first lists have one entry for each kind of enemy. The Attack lists have one entry for each attack of',
         "// each kind, kind after kind: a kind's attacks start at AttackStart() and there are AttackCount() of them.",
         "// A cast is synced as an attack's place among its own kind's attacks, so the order in enemies.csv matters.",
         '',
         'public static class EwEnemyTable',
         '{',
         '    public const int KINDS = %d;' % len(rows),
         '    public const int ATTACKS = %d;' % len(order),
         '    public const int MAX_SHAPES = %d;      // shapes one cast may draw' % MAX_SHAPES,
         '']
    for n, r in enumerate(rows):
        L.append('    public const int %s = %d;' % (r['key'].upper(), n))
    L += ['', '    // Ranks, as EwDummy numbers them.']
    for n, x in enumerate(RANKS):
        L.append('    public const int RANK_%s = %d;' % (x.upper(), n))
    L += ['', '    // Attack flags, added together in AttackFlags().']
    notes = {'charge': 'as the shape lands the enemy drives its length', 'repair': 'as the cast ends its fallen pack-mates stand up and it heals itself',
             'centred': 'the shapes are centred on the enemy instead of starting at it', 'offset': 'lanes are shifted by half the spread',
             'reverse': 'the shapes land in the opposite order across the ground', 'everyone': 'it has no shape: everyone within its range is hit',
             'sunder': 'whoever it hits takes more from the next one: the tank swap', 'summon': "as the cast ends the pack's reserves join the fight",
             'erase': "if the cast ends the fight's meter rises, and whoever breaks it gains Feedback", 'banish': 'as the cast ends its target is sent to the banish point',
             'forget': 'as the cast ends it forgets who it was angry with', 'uneven': 'only while it has a larger share of its health left than its twin',
             'near': 'only while its twin is within COLLISION_RANGE', 'copy': 'a mark that is not shared: whoever it hits besides the marked player is marked next',
             'still': 'a raid boss stands still for this cast. Without it a raid boss keeps after its target while it casts'}
    for n, fl in enumerate(ENEMY_FLAGS):
        L.append('    public const int FLAG_%s = %d;     // %s' % (fl.upper(), 1 << n, notes[fl]))
    L += ['', '    // Where an attack is placed, in AttackPlace().',
          '    public const int PLACE_SELF = 0;       // it starts at the enemy and points at its target',
          '    public const int PLACE_TARGET = 1;     // it is placed under its target as the cast starts',
          '    public const int PLACE_PLAYERS = 2;    // spread: a circle follows every player in range until it lands',
          '    public const int PLACE_MARK = 3;       // stack: a circle follows one marked player, and those inside share the hit']
    L.append('')
    L += array('string', 'Name', [q(r['name']) for r in rows], 'What players see.', 6)
    L += array('int', 'Rank', [str(RANKS.index(r['rank'])) for r in rows], 'One of the RANK_ constants.')
    L += array('int', 'Level', [r['level'].strip() for r in rows], 'Its level, which sets how hard its attacks hit.')
    L += array('float', 'Health', [health_of(r) for r in rows],
               "Full health against one player: the rank's multiple of ENEMY_HEALTH_PER_LEVEL times its level, or the row's own multiple.")
    L += array('int', 'Party', [r['party'].strip() for r in rows],
               'The players it is built for. 1: it never changes with the group. More: its health and armor pips follow the players who are there.')
    L += array('int', 'Least', [r['least'].strip() or '1' for r in rows],
               'The fewest players it is ever sized for. A raid boss with 12 here meets one player with the health and armor pips it has for twelve.')
    L += array('float', 'Enrage', [f(r['enrage']) if r['enrage'].strip() else '0f' for r in rows],
               "Seconds into a boss's fight before its soft enrage starts. 0 for ENRAGE_AFTER.")
    makers = [m['key'] for m in csv.DictReader(open(os.path.join(DATA, 'manufacturers.csv'), newline='', encoding='utf-8'))]
    for r in rows:
        if r.get('loot', '').strip() and r['loot'].strip() not in makers:
            fail('enemies.csv (%s): loot must be empty or a manufacturer\'s key from manufacturers.csv.' % r['key'])
    L += array('int', 'LootSet', [str(makers.index(r['loot'].strip())) if r.get('loot', '').strip() else '-1' for r in rows],
               "The manufacturer whose Epic item is its first drop: a raid's own set. -1 for the ordinary loot table.")
    L += array('float', 'Armor', [f(r['armor']) for r in rows], 'Its Armor.')
    L += array('float', 'Speed', [f(r['speed']) for r in rows], 'Metres a second. 0 for one that stands still.')
    L += array('float', 'Radius', [f(r['radius']) for r in rows], 'Metres from its centre that count as its body in a hit test.')
    L += array('float', 'Notice', [f(r['notice']) for r in rows], 'Metres within which it attacks a player.')
    L += array('float', 'Reach', [f(r['reach']) for r in rows], 'How close it comes to its target before it stops, in metres.')
    L += array('int', 'Pips', [r['pips'].strip() for r in rows], 'Interrupt armor pips.')
    L += array('int', 'Phases', [r['phases'].strip() for r in rows], 'Parts its health bar is marked in.')
    L += array('int', 'AttackStart', [str(x) for x in starts], "Where the kind's attacks start in the Attack lists.")
    L += array('int', 'AttackCount', [str(x) for x in counts], 'How many attacks the kind has.')
    A = [e[1] for e in order]
    L += array('string', 'AttackName', [q(a['name']) for a in A], 'What players see on the cast bar.', 6)
    L += array('int', 'AttackShape', [str(SHAPES.index(a['shape'])) if a['shape'] in SHAPES else '-1' for a in A],
               "The telegraph's shape, as EwGeo numbers them. -1 for a cast with nothing to dodge.")
    L += array('float', 'AttackA', [f(a['a']) for a in A], "The shape's first size in metres.")
    L += array('float', 'AttackB', [f(a['b']) for a in A], "The shape's second size.")
    L += array('int', 'AttackPlace', [str(PLACES.index(a['place'])) for a in A], 'One of the PLACE_ constants.')
    L += array('float', 'AttackRange', [f(a['range']) for a in A], 'Its target must be within this many metres for it to start.')
    L += array('float', 'AttackCast', [f(a['cast']) for a in A], 'Seconds the telegraph fills before it lands.')
    L += array('float', 'AttackRecover', [f(a['recover']) for a in A], 'Seconds it waits after the cast.')
    L += array('float', 'AttackCooldown', [f(a['cooldown']) for a in A], 'Seconds before it can use the attack again.')
    L += array('float', 'AttackPower', [f(a['power']) for a in A], "The size of the hit in shots at the enemy's own level.")
    L += array('int', 'AttackWeight', [a['weight'].strip() for a in A], 'How often it picks the attack against its others. 0: it only follows another.')
    L += array('int', 'AttackPhase', [phase_of(a) for a in A], '0 for any phase. Above zero: that phase only. Below zero: from that phase on, so -2 is phase 2 and every later one.')
    L += array('int', 'AttackShapes', [a['count'].strip() for a in A], 'How many shapes the cast draws.')
    L += array('float', 'AttackGap', [f(a['gap']) for a in A], 'Seconds between one shape landing and the next.')
    L += array('float', 'AttackSpread', [f(a['spread']) for a in A], 'Metres between lanes, or metres the other circles lie from the first.')
    L += array('int', 'AttackFlags', [eflags(a) for a in A], 'The FLAG_ constants that apply, added together.')
    L += array('int', 'AttackThen', [then_of(e) for e in order], "The attack it casts straight after this one, as its place among the kind's attacks. -1 for none.")
    while L[-1] == '':
        L.pop()
    L.append('}')
    open(os.path.join(OUT, 'EwEnemyTable.cs'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    return len(rows), len(order)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    print('abilities: %d rows -> EwAbilityTable.cs' % abilities())
    print('tuning: %d numbers -> EwTuning.cs' % tuning())
    print('enemies: %d kinds with %d attacks -> EwEnemyTable.cs' % enemies())
    import bake_items
    print('items: %d manufacturers and %d base items -> EwItemTable.cs' % bake_items.items())
    import bake_quests
    print('quests: %d quests with %d steps, %d places -> EwQuestTable.cs' % bake_quests.quests())
    import bake_fx
    print('effects: %d abilities, %d looks (%d particle systems), %d layers, %d clips, %d cues -> EwFxTable.cs, EwFxLookTable.cs' % bake_fx.fx())
