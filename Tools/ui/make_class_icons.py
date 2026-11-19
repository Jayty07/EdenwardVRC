"""Adds a placeholder icon to Tools/ui/icons.json for every ability that has none yet, so the later classes'
abilities show on the action bar and the tablet. Each is put together from the ability's telegraph (a line, a
cone, a circle or a ring) and a mark for what it does (a cross for damage, a plus for healing, a shield, a
bolt for control, a drop for the resource), with one to three dots so two abilities of the same kind differ.
They are stand-ins for the artist: replace any entry in icons.json with a drawn path and it is kept.

    python3 Tools/ui/make_class_icons.py
    python3 Tools/ui/make_ui_art.py
"""
import csv
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
ICONS = os.path.join(HERE, 'icons.json')
PAGE = os.path.join(HERE, 'ability_page.json')
TABLE = os.path.join(ROOT, 'Data', 'abilities.csv')

FRAME = {
    'rect': 'M7.5 2.5h9v19h-9z',
    'cone': 'M12 21.5L4.6 6.2A16 16 0 0 1 19.4 6.2z',
    'circle': 'M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0',
    'ring': 'M2.5 12a9.5 9.5 0 1 0 19 0a9.5 9.5 0 1 0 -19 0M7 12a5 5 0 1 0 10 0a5 5 0 1 0 -10 0',
}
MARK = {
    'DAMAGE': 'M10 10l4 4M14 10l-4 4',
    'HEALING': 'M12 9v6M9 12h6',
    'PROTECTION': 'M12 8.5l3 1.2v2.3c0 2-1.5 3.1-3 3.5-1.5-.4-3-1.5-3-3.5V9.7z',
    'CONTROL': 'M12.8 8.2l-2.6 4h2.2l-.8 3.6 2.6-4h-2.2z',
    'CHARGE': 'M12 8.5c-1.4 2-2.2 3-2.2 4.2a2.2 2.2 0 0 0 4.4 0c0-1.2-.8-2.2-2.2-4.2z',
    'MOVEMENT': 'M8 12h8M13 9l3 3-3 3',
}
# the same marks drawn large, for an ability with no telegraph
BIG = {
    'DAMAGE': 'M6 6l12 12M18 6L6 18',
    'HEALING': 'M12 4v16M4 12h16',
    'PROTECTION': 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z',
    'CONTROL': 'M14 2L5 14h6l-1 8 9-12h-6z',
    'CHARGE': 'M12 3c-4 5.5-6 8.5-6 11.5a6 6 0 0 0 12 0C18 11.5 16 8.5 12 3z',
    'MOVEMENT': 'M4 12h14M13 6l6 6-6 6',
}
DOTS = ['M4 21h.01', 'M4 21h.01M7 21h.01', 'M4 21h.01M7 21h.01M10 21h.01']
COLOUR = {'DAMAGE': '#ff7aa8', 'HEALING': '#7be48a', 'PROTECTION': '#8fd0ff', 'CONTROL': '#c3a0ff', 'CHARGE': '#ffc42e', 'MOVEMENT': '#f3ead8'}

# weapons, dashes and signatures of the later classes, drawn by hand
CORE = {
    'emitter_pulse': ('M3 15L12 9l9 6M6 18l6-4 6 4M12 9V3', 'DAMAGE'),
    'thread_bolt': ('M4 20C8 14 10 18 13 12C15 8 18 6 20 4M17 4h3v3', 'DAMAGE'),
    'claw_strike': ('M6 4l3 16M11 3l3 17M16 4l3 16', 'DAMAGE'),
    'marking_dart': ('M3 21l12-12M15 9l2-6 1 4 4 1-6 2zM5 15l2 2', 'CONTROL'),
    'rifle_shot': ('M2 13h14l3-2h3v4h-6l-1 4h-3l1-4H2zM6 13v-2h6v2', 'DAMAGE'),
    'phase_step': ('M8 12h12M16 8l4 4-4 4M3 9h3M3 15h3', 'MOVEMENT'),
    'unravel': ('M8 12h12M16 8l4 4-4 4M2 12c1.5-3 3-3 4 0', 'MOVEMENT'),
    'shadowstep': ('M8 12h12M16 8l4 4-4 4M3 8l3 8', 'MOVEMENT'),
    'rocket_hop': ('M12 3v12M8 7l4-4 4 4M9 21l3-4 3 4', 'MOVEMENT'),
    'full_charge': ('M7 4h10v17H7zM10 2h4M12 8l-2 4h4l-2 4', 'CHARGE'),
    'tapestry': ('M4 4h16v16H4zM4 9h16M4 15h16M9 4v16M15 4v16', 'CHARGE'),
    'night_hunt': ('M15 3a9 9 0 1 0 6 13A7 7 0 0 1 15 3zM7 10l2 2M11 8l1 3', 'DAMAGE'),
    'exo_surge': ('M12 2l2.5 6.5L21 9l-5 4.5 1.5 7L12 17l-5.5 3.5 1.5-7L3 9l6.5-.5z', 'CHARGE'),
}

if __name__ == '__main__':
    icons = json.load(open(ICONS))
    added = 0
    for key, (d, does) in CORE.items():
        if key not in icons:
            icons[key] = {'d': d, 'colour': COLOUR[does]}
            added += 1
    shapes = {r['key']: r['shape'] for r in csv.DictReader(open(TABLE, newline=''))}
    seen = {}
    for row in json.load(open(PAGE)):
        key = row['id']
        does = row['does'] if row['does'] in MARK else 'DAMAGE'
        shape = row['shape']
        tag = (row['class'], shape, does)
        n = seen.get(tag, 0)
        seen[tag] = n + 1
        if key in icons:
            continue
        if shape in FRAME:
            d = FRAME[shape] + MARK[does]
        else:
            d = BIG[does]
        if n > 0:
            d += DOTS[(n - 1) % 3]
        icons[key] = {'d': d, 'colour': COLOUR[does]}
        added += 1
    json.dump(icons, open(ICONS, 'w'), indent=1)
    print('added', added, 'placeholder icons;', len(icons), 'in all')
