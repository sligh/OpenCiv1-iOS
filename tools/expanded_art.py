"""Draws all pictures of Civilization Expanded and packs them into src/Resources/ExpandedArt.bin.

    python3 tools/expanded_art.py [preview folder]

Every picture is drawn by the scripts in this folder. Nothing comes from the original game or from another project.

The file is compressed (zlib). Inside: the number of pictures (1 byte), then for each its name (length, letters),
width, height, the number of colours, three bytes for each colour, and one byte for each point.
Point 0 is transparent, others are the number of the colour + 1. A picture without colours has the numbers
of the palette of the map."""
import os, sys, zlib
from raster import sheet, hexa
from expanded_units import UNITS
from expanded_advances import ADVANCES
from expanded_buildings import BUILDINGS, WONDERS, icon
from expanded_icons import units, LISTS, rows

def reduce(px):
    for step in (4, 6, 8, 12, 16):
        q = [None if c is None else tuple(min(255, int(v / step + .5) * step) for v in c) for c in px]
        colours = sorted({c for c in q if c})
        if len(colours) < 255:
            return colours, bytes(0 if c is None else colours.index(c) + 1 for c in q)

def main():
    items, seen = [], []
    def add(name, w, h, px):
        colours, points = reduce(px)
        items.append((name, w, h, b''.join(bytes(c) for c in colours), points)); seen.append((name, w, h, px))
    for f in UNITS: add('unit ' + f.__name__, 158, 61, f().small())
    for f in ADVANCES: add('advance ' + f.__name__, 110, 68, f().small())
    ega = {'6': 'a06030', '4': '7a3a20', 'e': 'f6e060', 'c': 'e85040', '3': '2a9a88', 'b': '7adcc8', '7': 'a8a49a'}
    for f in BUILDINGS + WONDERS:
        c = f(); add('building ' + f.__name__, c.w, c.h, c.small())
        if f.__name__ in LISTS:
            small = [(85, 255, 255) if q == '.' else hexa(ega[q]) for r in rows(LISTS[f.__name__], 18) for q in r]
        else:
            small = icon(c)
        add('list ' + f.__name__, 18, 10, small)
    out = bytearray()
    for name, points in units():
        items.append(('map ' + name, 15, 15, b'', bytes(points)))
    out.append(len(items))
    for name, w, h, colours, points in items:
        out += bytes([len(name)]) + name.encode() + bytes([w, h, len(colours) // 3]) + colours + points
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'Resources', 'ExpandedArt.bin')
    data = zlib.compress(bytes(out), 9)
    open(path, 'wb').write(data)
    print(len(items), 'pictures,', len(data), 'bytes')
    if len(sys.argv) > 1:
        egapal = ['000000', '304cb2', '2c7900', '00aaaa', '812014', '000000', '8d5928', '89898d', '4c4c4c', '798dff', '61e265', '0ce2ea', 'f65555', 'ff55ff', 'ffff95', 'eaeaea']
        sheet(os.path.join(sys.argv[1], 'map.png'), [(15, 15, [hexa(egapal[v]) for v in p]) for _, p in units()], 8, 6, (109, 153, 60))
        sheet(os.path.join(sys.argv[1], 'list.png'), [s[1:] for s in seen if s[0].startswith('list')], 7, 4, (170, 170, 170))

main()
