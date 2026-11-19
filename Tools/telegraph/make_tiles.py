"""Writes the telegraph tiles to Assets/Edenward/Art/Telegraphs and a magnified sheet of all twelve.

    python3 make_tiles.py [sheet.png]

The tiles are plain PNG files. Repaint any of them in a pixel editor and Unity picks the change up:
keep them 32 by 32, keep texels either fully there or fully clear, and keep the pattern tiling.
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw
import tele

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Edenward', 'Art', 'Telegraphs')


def main():
    os.makedirs(OUT, exist_ok=True)
    ts = tele.tiles()
    for src in tele.SOURCES:
        for name in ('edge', 'ground', 'fill'):
            path = os.path.join(OUT, 'EwTele_%s_%s.png' % (src, name))
            Image.fromarray(ts[src][name], 'RGBA').save(path)
    print('wrote 12 tiles to', os.path.normpath(OUT))
    # the colour-blind sets of the Settings page, as tinted copies; your own telegraphs stay white
    written = 0
    for suffix, targets in tele.PALETTES.items():
        for src, target in targets.items():
            for name in ('edge', 'ground', 'fill'):
                t = tele.recolour(ts[src][name], ts[src]['fill'], target)
                Image.fromarray(t, 'RGBA').save(os.path.join(OUT, 'EwTele_%s_%s_%s.png' % (src, name, suffix)))
                written += 1
    print('wrote', written, 'colour-blind tiles')
    if len(sys.argv) > 1:
        z, pad, top = 6, 16, 28
        w = pad + 3 * (tele.TILE * z + pad) + 90
        h = top + 4 * (tele.TILE * z + pad)
        sheet = Image.new('RGB', (w, h), (58, 66, 54))
        dr = ImageDraw.Draw(sheet)
        for j, name in enumerate(('edge', 'ground', 'fill')):
            dr.text((90 + pad + j * (tele.TILE * z + pad), 8), name, fill=(235, 235, 235))
        for i, src in enumerate(tele.SOURCES):
            y = top + i * (tele.TILE * z + pad)
            dr.text((12, y + tele.TILE * z // 2 - 6), src, fill=(235, 235, 235))
            for j, name in enumerate(('edge', 'ground', 'fill')):
                t = Image.fromarray(ts[src][name], 'RGBA').resize((tele.TILE * z, tele.TILE * z), Image.NEAREST)
                x = 90 + pad + j * (tele.TILE * z + pad)
                sheet.paste(t, (x, y), t)
                dr.rectangle((x - 1, y - 1, x + tele.TILE * z, y + tele.TILE * z), outline=(20, 24, 20))
        sheet.save(sys.argv[1])
        print('wrote', sys.argv[1])


if __name__ == '__main__':
    main()
