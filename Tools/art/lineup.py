"""Edenward - one picture of every weapon with its texture beside it, from the previews make_weapons.py --sheet makes.

Run:  python3 Tools/art/lineup.py SHEET_DIR OUT.png"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Edenward')
ITEMS = [('Revolver', 'SPELL REVOLVER', 'Gunslinger, one in each hand', 374), ('Greatsword', 'CHAIN-GREATSWORD', 'Vanguard', 430), ('ArmCannon', 'ARM CANNON', 'Vanguard, off forearm', 260),
         ('Emitter', 'EMITTER', 'Mender, one in each hand', 206), ('Focus', 'FOCUS', 'Weaver, one on each hand', 206), ('Claw', 'CLAW', 'Shade, one on each hand', 156),
         ('Rifle', 'RIFLE', 'Tinkerer', 246), ('Bot', 'BOT', 'Tinkerer, drones and summons', 290)]


def main(folder, out):
    w, h = 1000, 560
    page = Image.new('RGB', (w * 2, h * 4), (159, 172, 180))
    d = ImageDraw.Draw(page)
    big = ImageFont.truetype(os.path.join(ROOT, 'Art', 'Fonts', 'EdenwardDisplay-Regular.ttf') if os.path.exists(os.path.join(ROOT, 'Art', 'Fonts', 'EdenwardDisplay-Regular.ttf'))
                             else [os.path.join(ROOT, 'Art', 'Fonts', f) for f in sorted(os.listdir(os.path.join(ROOT, 'Art', 'Fonts'))) if f.endswith('.ttf')][0], 44)
    small = ImageFont.truetype(os.path.join(ROOT, 'Art', 'Fonts', 'EdenwardText-Regular.ttf'), 24)
    for i, (key, name, who, tris) in enumerate(ITEMS):
        x, y = (i % 2) * w, (i // 2) * h
        shot = Image.open(os.path.join(folder, key + '_threequarter.png')).convert('RGB').resize((730, 465), Image.LANCZOS)
        page.paste(shot, (x + 20, y + 85))
        tex = Image.open(os.path.join(ROOT, 'Art', 'Weapons', 'EwWeapon_%s.png' % key)).convert('RGB').resize((224, 224), Image.NEAREST)
        page.paste(tex, (x + w - 244, y + 200))
        d.rectangle([x + w - 246, y + 198, x + w - 19, y + 425], outline=(26, 18, 32), width=3)
        d.text((x + 28, y + 18), name, font=big, fill=(26, 18, 32))
        d.text((x + 28, y + 64), '%s.  %d triangles' % (who, tris), font=small, fill=(60, 54, 74))
    page.save(out)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
