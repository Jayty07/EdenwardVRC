"""Writes Assets/Edenward/Scripts/Data/EwAbilityPage.cs: each class's twenty abilities as the tablet's
Abilities page lists them, with the words of the hover card. The page shows the class in play.

    python3 Tools/ui/make_ability_page.py

The rows come from Tools/ui/ability_page.json, which is the design canvas's ability list. Change the
words there and on the canvas together, then run this again.
"""
import csv
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'Edenward', 'Scripts', 'Data', 'EwAbilityPage.cs'))
GROUPS = ('assault', 'support', 'utility')
CLASSES = ('gunslinger', 'vanguard', 'mender', 'weaver', 'shade', 'tinkerer')   # as the save numbers them
ARMS = ('either', 'main', 'off')
TIERS = ('none', 'damage', 'healing', 'shield', 'guard', 'duration', 'cooldown')   # as bake.py numbers them


def variant(shape, where):
    """Which placeholder clip the hover card plays: 0 line, 1 cone, 2 circle round the player, 3 placed circle, 4 ring, 5 no shape."""
    if shape == 'rect':
        return 0
    if shape == 'cone':
        return 1
    if shape == 'circle':
        return 3 if where == 'placed' else 2
    if shape == 'ring':
        return 4
    return 5


def strings(xs):
    return ',\n            '.join('"%s"' % x.replace('\\', '\\\\').replace('"', '\\"') for x in xs)


def numbers(xs):
    return ', '.join(str(x) for x in xs)


def method(kind, name, summary, body):
    return ('    /// <summary>%s</summary>\n    public static %s[] %s()\n    {\n        return new %s[]\n        {\n            %s\n        };\n    }\n'
            % (summary, kind, name, kind, body))


if __name__ == '__main__':
    rows = json.load(open(os.path.join(HERE, 'ability_page.json')))
    # what tiers 1 and 3 raise must agree with the game's table for every ability that is in it
    table = os.path.normpath(os.path.join(HERE, '..', '..', 'Data', 'abilities.csv'))
    for t in csv.DictReader(open(table, newline='')):
        for r in rows:
            if t['slot'] == 'wheel' and t['name'].upper() == r['name'] and t['tier'] != r['tierKind']:
                sys.exit('make_ability_page.py: %s raises %s on the page but %s in Data/abilities.csv.' % (r['name'], r['tierKind'], t['tier']))
    rows.sort(key=lambda r: (CLASSES.index(r['class']), GROUPS.index(r['group'])))   # a stable sort: the canvas's order inside each group
    parts = [
        method('string', 'Key', "The ability's key, as in its icon's file name.", strings(r['id'] for r in rows)),
        method('string', 'Name', 'Its name as the page shows it.', strings(r['name'] for r in rows)),
        method('int', 'ClassOf', 'Its class: 0 Gunslinger, 1 Vanguard, 2 Mender, 3 Weaver, 4 Shade, 5 Tinkerer.', numbers(CLASSES.index(r['class']) for r in rows)),
        method('int', 'Group', 'Its column: 0 assault, 1 support, 2 utility.', numbers(GROUPS.index(r['group']) for r in rows)),
        method('int', 'Arm', "Which wheel it may go on: 0 either, 1 the main arm only (the Vanguard's sword, the Tinkerer's rifle), 2 the off arm only (the arm cannon, the Tinkerer's bot commands).",
               numbers(ARMS.index(r['arm']) for r in rows)),
        method('string', 'Does', 'What it does, which also picks its colour.', strings(r['does'] for r in rows)),
        method('string', 'Role', 'Its part in the action set.', strings(r['kind'] for r in rows)),
        method('int', 'Level', 'The level it unlocks at.', numbers(r['level'] for r in rows)),
        method('string', 'Describe', 'One or two sentences on what it does.', strings(r['desc'] for r in rows)),
        method('string', 'Cooldown', 'Its cooldown, in words.', strings(r['cd'] for r in rows)),
        method('string', 'Charge', 'What it costs or builds, in words.', strings(r['charge'] for r in rows)),
        method('string', 'Shape', 'Its telegraph, in words.', strings(r['shapeWords'] for r in rows)),
        method('string', 'Tier2', 'What tier 2 does, from the design document; empty when it is not designed yet.', strings(r['tier2'] for r in rows)),
        method('string', 'Tier4', 'What tier 4 does, from the design document; empty when it is not designed yet.', strings(r['tier4'] for r in rows)),
        method('int', 'TierBuilt', 'Which of tiers 2 and 4 the game does now: 1 for tier 2, 2 for tier 4, 3 for both.',
               numbers((1 if r['tier2Built'] else 0) + (2 if r['tier4Built'] else 0) for r in rows)),
        method('int', 'TierKind', "What tiers 1 and 3 each raise by 10%, as EwAbilityTable's TIER_ constants: 1 damage, 2 healing, 3 shield, 4 guard, 5 duration, 6 cooldown.",
               numbers(TIERS.index(r['tierKind']) for r in rows)),
        method('int', 'Clip', "The hover card's placeholder clip: 0 line, 1 cone, 2 circle round the player, 3 placed circle, 4 ring, 5 no shape.",
               numbers(variant(r['shape'], r['where']) for r in rows)),
    ]
    src = ('// Edenward - the Abilities page of the tablet: each class\'s twenty abilities in the order the page lists them.\n'
           '//\n'
           '// GENERATED by Tools/ui/make_ability_page.py from Tools/ui/ability_page.json. Do not edit by hand.\n'
           '// A row here is a row of the page, not an id of EwAbilityTable: the tablet matches the two by name,\n'
           '// and a row whose ability is not in the table yet is shown as not in the game.\n\n'
           'public static class EwAbilityPage\n{\n    public const int COUNT = %d;\n\n%s}\n' % (len(rows), '\n'.join(parts)))
    with open(OUT, 'w') as f:
        f.write(src)
    print('wrote', len(rows), 'rows to', OUT)
