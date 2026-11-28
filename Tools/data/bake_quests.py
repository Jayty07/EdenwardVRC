"""Bakes Data/places.csv and Data/quests.csv into Assets/Edenward/Scripts/Data/EwQuestTable.cs.

Design document, section 13: quests are data, with no new code per quest. A quest is a list of steps,
and each step has an objective type, a target and a count. Text is 40 words a page and three pages at
most, with pages split by |. Story steps hand in at their giver; tasks complete remotely; a challenge is
offered on entering its place and runs against a clock.
"""
import csv
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', '..', 'Data')
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Edenward', 'Scripts', 'Data')

TYPES = ['story', 'task', 'challenge']
OBJECTIVES = ['defeat', 'collect', 'interact', 'reach', 'defend', 'survive', 'use']
KINDS = ['station', 'giver', 'board', 'crate', 'place', 'gate']
SUPPLIES = ['', 'tonic', 'spark', 'ration']                 # EwSupplies' kinds: 0 is none
ONS = ['', 'foe', 'ally']


def fail(message):
    raise SystemExit('bake_quests.py: ' + message)


def f(x):
    s = repr(round(float(x), 6))
    return (s[:-2] if s.endswith('.0') else s) + 'f'


def q(text):
    return '"' + text.replace('\\', '\\\\').replace('"', '\\"') + '"'


def array(kind, name, values, comment, per_line=10):
    lines = ['    // ' + comment, '    public static %s[] %s()' % (kind, name), '    {', '        return new %s[]' % kind, '        {']
    for i in range(0, len(values), per_line):
        lines.append('            ' + ', '.join(values[i:i + per_line]) + ('' if i + per_line >= len(values) else ','))
    lines += ['        };', '    }', '']
    return lines


def quests():
    places = list(csv.DictReader(open(os.path.join(DATA, 'places.csv'), newline='', encoding='utf-8')))
    place_index = {}
    for n, p in enumerate(places):
        if p['kind'] not in KINDS:
            fail('places.csv row %d: kind must be one of %s' % (n + 2, ', '.join(KINDS)))
        if p['key'] in place_index:
            fail('places.csv row %d: key %s twice' % (n + 2, p['key']))
        place_index[p['key']] = n
    abilities = [r['key'] for r in csv.DictReader(open(os.path.join(DATA, 'abilities.csv'), newline='', encoding='utf-8'))]
    enemies = [r['key'] for r in csv.DictReader(open(os.path.join(DATA, 'enemies.csv'), newline='', encoding='utf-8'))]
    rows = list(csv.DictReader(open(os.path.join(DATA, 'quests.csv'), newline='', encoding='utf-8')))

    quests_out = []           # dicts: key, name, type, giver, offered, shards, supply, count, first, steps
    steps = []                # dicts: objective, target, on, count, seconds, text
    for n, r in enumerate(rows):
        where = 'quests.csv row %d' % (n + 2)
        step = int(r['step'])
        if step == 0:
            if r['type'] not in TYPES:
                fail('%s: type must be story, task or challenge' % where)
            if any(x['key'] == r['quest'] for x in quests_out):
                fail('%s: quest %s starts twice' % (where, r['quest']))
            giver = place_index.get(r['giver'], -1) if r['giver'] else -1
            if r['giver'] and giver < 0:
                fail('%s: giver %s is not in places.csv' % (where, r['giver']))
            offered = place_index.get(r['offered_at'], -1) if r['offered_at'] else -1
            if r['type'] == 'challenge' and offered < 0:
                fail('%s: a challenge needs offered_at, the place where it is offered' % where)
            if r['reward_supply'] not in SUPPLIES:
                fail('%s: reward_supply must be blank, tonic, spark or ration' % where)
            quests_out.append(dict(key=r['quest'], name=r['name'], type=TYPES.index(r['type']), giver=giver, offered=offered,
                                   shards=int(r['reward_shards'] or 0), supply=SUPPLIES.index(r['reward_supply']),
                                   count=int(r['reward_count'] or 0), first=len(steps), steps=0))
        else:
            if not quests_out or quests_out[-1]['key'] != r['quest'] or quests_out[-1]['steps'] != step:
                fail('%s: steps must follow in order under their quest' % where)
        obj = r['objective']
        if obj not in OBJECTIVES:
            fail('%s: objective must be one of %s' % (where, ', '.join(OBJECTIVES)))
        target = r['target']
        if obj == 'defeat':
            t = -1 if target == 'any' else (enemies.index(target) if target in enemies else -2)
        elif obj == 'use':
            t = -1 if target == 'any' else (abilities.index(target) if target in abilities else -2)
        elif obj == 'collect':
            if target not in [p['kind'] for p in places]:
                fail('%s: collect takes a kind of pickup from places.csv, such as crate' % where)
            t = KINDS.index(target)
        else:
            t = place_index.get(target, -2)
        if t == -2:
            fail('%s: target %s is not known for %s' % (where, target, obj))
        if r['on'] not in ONS:
            fail('%s: on must be blank, foe or ally' % where)
        pages = [p.strip() for p in r['text'].split('|')]
        if len(pages) > 3:
            fail('%s: three pages at most' % where)
        for p in pages:
            if len(p.split()) > 40:
                fail('%s: a page has %d words; the design allows 40' % (where, len(p.split())))
        if len(steps) > 0 and quests_out[-1]['steps'] > 0 and steps[-1]['objective'] == OBJECTIVES.index(obj):
            fail('%s: no chain uses the same objective type twice in a row (design section 13)' % where)
        steps.append(dict(objective=OBJECTIVES.index(obj), target=t, on=ONS.index(r['on']), count=max(1, int(r['count'] or 1)),
                          seconds=float(r['seconds'] or 0), text='|'.join(pages)))
        quests_out[-1]['steps'] += 1
    if len(quests_out) > 255:
        fail('more than 255 quests: the save keeps a quest number in one byte')

    L = ['// Edenward - quests and the places they use (design document, section 13).',
         '//',
         '// GENERATED by Tools/data/bake_quests.py from Data/places.csv and Data/quests.csv. Do not edit by hand.',
         '',
         'public static class EwQuestTable',
         '{',
         '    public const int COUNT = %d;' % len(quests_out),
         '    public const int STEPS = %d;' % len(steps),
         '    public const int PLACES = %d;' % len(places),
         '    public const int STORY = 0;',
         '    public const int TASK = 1;',
         '    public const int CHALLENGE = 2;']
    for i, o in enumerate(OBJECTIVES):
        L.append('    public const int OB_%s = %d;' % (o.upper(), i))
    for i, k in enumerate(KINDS):
        L.append('    public const int PK_%s = %d;' % (k.upper(), i))
    L.append('    public const int ON_ANY = 0;')
    L.append('    public const int ON_FOE = 1;')
    L.append('    public const int ON_ALLY = 2;')
    for i, p in enumerate(places):
        L.append('    public const int P_%s = %d;' % (p['key'].upper(), i))
    L.append('')
    L += array('string', 'Key', [q(x['key']) for x in quests_out], 'each quest\'s key')
    L += array('string', 'Name', [q(x['name']) for x in quests_out], 'its name')
    L += array('int', 'Type', [str(x['type']) for x in quests_out], 'STORY, TASK or CHALLENGE')
    L += array('int', 'Giver', [str(x['giver']) for x in quests_out], 'the place it is taken from, and a story quest handed in at, or -1')
    L += array('int', 'Offered', [str(x['offered']) for x in quests_out], 'a challenge: the place where it is offered, or -1')
    L += array('int', 'RewardShards', [str(x['shards']) for x in quests_out], 'Shards on completion')
    L += array('int', 'RewardSupply', [str(x['supply']) for x in quests_out], 'a consumable on completion: EwSupplies kind, 0 none')
    L += array('int', 'RewardCount', [str(x['count']) for x in quests_out], 'how many of it')
    L += array('int', 'First', [str(x['first']) for x in quests_out], 'its first step in the step arrays')
    L += array('int', 'Steps', [str(x['steps']) for x in quests_out], 'how many steps it has')
    L += array('int', 'Objective', [str(s['objective']) for s in steps], 'each step: OB_ constant')
    L += array('int', 'Target', [str(s['target']) for s in steps], 'an enemy kind (defeat), an ability id (use), a place (interact, reach, defend, survive) or a place kind (collect); -1 any')
    L += array('int', 'On', [str(s['on']) for s in steps], 'use: ON_FOE or ON_ALLY')
    L += array('int', 'Count', [str(s['count']) for s in steps], 'how many, or seconds for defend and survive')
    L += array('float', 'Seconds', [f(s['seconds']) for s in steps], 'a time limit in seconds, 0 none')
    L += array('string', 'Text', [q(s['text']) for s in steps], 'its text, pages split by |', per_line=1)
    L += array('string', 'PlaceKey', [q(p['key']) for p in places], 'each place\'s key')
    L += array('string', 'PlaceName', [q(p['name']) for p in places], 'its name')
    L += array('int', 'PlaceKind', [str(KINDS.index(p['kind'])) for p in places], 'PK_ constant')
    L += array('float', 'PlaceX', [f(p['x']) for p in places], 'where it is in the proving ground: x')
    L += array('float', 'PlaceZ', [f(p['z']) for p in places], 'and z')
    L += array('float', 'PlaceRadius', [f(p['radius']) for p in places], 'metres from its middle that count as there')
    L += array('bool', 'PlaceDiscovery', [('true' if p['discovery'] == '1' else 'false') for p in places], 'whether finding it is a discovery')
    L.append('}')
    open(os.path.join(OUT, 'EwQuestTable.cs'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    return len(quests_out), len(steps), len(places)
