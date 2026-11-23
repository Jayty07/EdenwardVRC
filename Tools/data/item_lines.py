"""Writes Data/items.csv: every base item, one for each kind of gear from each manufacturer.

    python3 Tools/data/item_lines.py

An item's id is 1 + kind x 7 + manufacturer, so the id alone says what it is and who made it, and 0 is an
empty place. Saves hold these ids, so a kind or a manufacturer is only ever added at the end. The names
are each manufacturer's own: change them here and run this, then bake.

Kinds 0 to 5 are the six classes' weapons in the save's class order, so a weapon's kind is its class.
"""
import csv
import os

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
MAKERS = ['hallowell', 'kestrel', 'stonebrake', 'tidewright', 'initiative', 'magpie', 'freehand']

# kind: key, what the tooltip calls it, slot
KINDS = [
    ('pistols', 'Twin spell pistols', 'weapon'),
    ('greatsword', 'Chain-greatsword', 'weapon'),
    ('emitters', 'Twin emitters', 'weapon'),
    ('focus', 'Focus', 'weapon'),
    ('claws', 'Twin claws', 'weapon'),
    ('rifle', 'Rifle', 'weapon'),
    ('core', 'Core', 'core'),
    ('plating', 'Plating', 'plating'),
    ('module', 'Module', 'module'),
    ('energy', 'Energy shield', 'shield'),
    ('segmented', 'Segmented shield', 'shield'),
]

# each kind's model from each manufacturer, in MAKERS order
MODELS = {
    'pistols':    ['Parlour Pair', 'Swifts', 'Rivet Pair', 'Rapids', 'Pattern 11 Scions', 'Odd Pair', 'Frontier Pair'],
    'greatsword': ['Long Argument', 'Peregrine', 'Girder', 'Spillway', 'Pattern 20 Espalier', 'Mower Blade', 'Homestead Blade'],
    'emitters':   ['House Calls', 'Wrens', 'Tie Rods', 'Wellsprings', 'Pattern 31 Cultivars', 'Sprinkler Heads', 'Field Emitters'],
    'focus':      ['Heirloom', 'Windhover', 'Keystone', 'Tidepool', 'Pattern 44 Perennial', 'Lucky Find', 'Hand-wound Focus'],
    'claws':      ['Sunday Best', 'Merlins', 'Crowbars', 'Undertow', 'Pattern 52 Thorns', 'Pruner Tines', 'Trail Claws'],
    'rifle':      ['Second Opinion', 'Harrier', 'Pile Driver', 'Waterline', 'Pattern 63 Rootstock', 'Long Shot', "Settler's Rifle"],
    'core':       ['Stout Heart', 'Flight Core', 'Boiler', 'Reservoir', 'Pattern 70 Seedbank', 'Second Wind', 'Hearth Core'],
    'plating':    ['Waistcoat', 'Fairing', 'Bulkhead', 'Seawall', 'Pattern 81 Bark', 'Hull Scraps', 'Hide and Plate'],
    'module':     ['Pocket Watch', 'Pace Chip', 'Counterweight', 'Float Valve', 'Pattern 90 Graft', 'Spare Part', 'Keepsake'],
    'energy':     ['Good Manners', 'Featherweight', 'Retaining Wall', 'Headwater', 'Pattern 96 Canopy', 'Borrowed Time', 'Lantern Cell'],
    'segmented':  ['Fire Screen', 'Pinion', 'Portcullis', 'Lock Gates', 'Pattern 99 Trellis', 'Odds and Ends', 'Shingle Shield'],
}


def main():
    rows = []
    for k, (key, words, slot) in enumerate(KINDS):
        for m, maker in enumerate(MAKERS):
            rows.append([1 + k * len(MAKERS) + m, maker + '_' + key, MODELS[key][m], slot, key, words, maker])
    path = os.path.join(ROOT, 'Data', 'items.csv')
    with open(path, 'w', newline='', encoding='utf-8') as out:
        w = csv.writer(out, lineterminator='\n')
        w.writerow(['id', 'key', 'name', 'slot', 'kind', 'kind_words', 'maker'])
        w.writerows(rows)
    print('items: %d base items -> Data/items.csv' % len(rows))


if __name__ == '__main__':
    main()
