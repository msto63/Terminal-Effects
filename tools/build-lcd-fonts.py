#!/usr/bin/env python3
"""Builds the LCD fonts. Their dots are separate rectangles, like on the LCDs of
the 1980s. "WT LCD 5x7" is the font of the pocket computers, for the others see
FONTS below.

Proportions of 5x7 were measured on a photo of a Sharp PC-1403H display: the dot pitch
is about 1 : 1.6 (tall dots) with gaps of roughly 20 % horizontally and 13 %
vertically. As on those displays, there are no descenders: g, j, p, q and y are
squeezed into the seven rows. S, h, a, r, p, P, C, H, 0, 1, 3 and 4 follow the
characters visible on that photo; the others are drawn to match.

    pip install fonttools
    python tools/build-lcd-fonts.py [folder]    # writes fonts/*.ttf and fonts/*.txt

The text files contain the dots of each character; the program draws its header
with them. With the folder of the pixel outline fonts (Px437_*, PxPlus_*) of the
font pack by VileR, 8x8 and 8x16 are imported again, otherwise they are built
from the text files.

Terminal Effects, https://github.com/msto63/Terminal-Effects
License: MIT, see LICENSE
"""
import re
import sys
import unicodedata
from pathlib import Path

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.recordingPen import RecordingPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables.O_S_2f_2 import Panose

FAMILY = "WT LCD 5x7"

# Geometry in "units"; one unit is one device pixel at 64 px/em (19.2 pt at 250 %).
U = 16                       # font units per unit
PITCH_X, PITCH_Y = 5, 8      # dot pitch
CELL_X, CELL_Y = 30, 64      # character cell: 6 x 8 dots
LEFT = 3                     # left margin, centers the 24 units of ink
DESCENT = 4                  # below the last dot row (4 above the first one)

# One string per glyph: seven rows of five dots, separated by blanks.
G = {
    " ": "..... ..... ..... ..... ..... ..... .....",
    "!": "..#.. ..#.. ..#.. ..#.. ..#.. ..... ..#..",
    '"': ".#.#. .#.#. .#.#. ..... ..... ..... .....",
    "#": ".#.#. .#.#. ##### .#.#. ##### .#.#. .#.#.",
    "$": "..#.. .#### #.#.. .###. ..#.# ####. ..#..",
    "%": "##... ##..# ...#. ..#.. .#... #..## ...##",
    "&": ".##.. #..#. #.#.. .#... #.#.# #..#. .##.#",
    "'": ".##.. ..#.. .#... ..... ..... ..... .....",
    "(": "...#. ..#.. .#... .#... .#... ..#.. ...#.",
    ")": ".#... ..#.. ...#. ...#. ...#. ..#.. .#...",
    "*": "..... ..#.. #.#.# .###. #.#.# ..#.. .....",
    "+": "..... ..#.. ..#.. ##### ..#.. ..#.. .....",
    ",": "..... ..... ..... ..... .##.. ..#.. .#...",
    "-": "..... ..... ..... ##### ..... ..... .....",
    ".": "..... ..... ..... ..... ..... .##.. .##..",
    "/": "..... ....# ...#. ..#.. .#... #.... .....",
    "0": ".###. #...# #..## #.#.# ##..# #...# .###.",
    "1": "..#.. .##.. ..#.. ..#.. ..#.. ..#.. .###.",
    "2": ".###. #...# ....# ...#. ..#.. .#... #####",
    "3": "##### ...#. ..#.. .###. ....# ....# ####.",
    "4": "...#. ..##. .#.#. #..#. ##### ...#. ...#.",
    "5": "##### #.... ####. ....# ....# #...# .###.",
    "6": "..##. .#... #.... ####. #...# #...# .###.",
    "7": "##### ....# ...#. ..#.. .#... .#... .#...",
    "8": ".###. #...# #...# .###. #...# #...# .###.",
    "9": ".###. #...# #...# .#### ....# ...#. .##..",
    ":": "..... .##.. .##.. ..... .##.. .##.. .....",
    ";": "..... .##.. .##.. ..... .##.. ..#.. .#...",
    "<": "...#. ..#.. .#... #.... .#... ..#.. ...#.",
    "=": "..... ..... ##### ..... ##### ..... .....",
    ">": ".#... ..#.. ...#. ....# ...#. ..#.. .#...",
    "?": ".###. #...# ....# ...#. ..#.. ..... ..#..",
    "@": ".###. #...# ....# .##.# #.#.# #.#.# .###.",
    "A": ".###. #...# #...# #...# ##### #...# #...#",
    "B": "####. #...# #...# ####. #...# #...# ####.",
    "C": ".###. #...# #.... #.... #.... #...# .###.",
    "D": "###.. #..#. #...# #...# #...# #..#. ###..",
    "E": "##### #.... #.... ####. #.... #.... #####",
    "F": "##### #.... #.... ####. #.... #.... #....",
    "G": ".###. #...# #.... #.### #...# #...# .####",
    "H": "#...# #...# #...# ##### #...# #...# #...#",
    "I": ".###. ..#.. ..#.. ..#.. ..#.. ..#.. .###.",
    "J": "..### ...#. ...#. ...#. ...#. #..#. .##..",
    "K": "#...# #..#. #.#.. ##... #.#.. #..#. #...#",
    "L": "#.... #.... #.... #.... #.... #.... #####",
    "M": "#...# ##.## #.#.# #.#.# #...# #...# #...#",
    "N": "#...# #...# ##..# #.#.# #..## #...# #...#",
    "O": ".###. #...# #...# #...# #...# #...# .###.",
    "P": "####. #...# #...# ####. #.... #.... #....",
    "Q": ".###. #...# #...# #...# #.#.# #..#. .##.#",
    "R": "####. #...# #...# ####. #.#.. #..#. #...#",
    "S": ".###. #...# #.... .###. ....# #...# .###.",
    "T": "##### ..#.. ..#.. ..#.. ..#.. ..#.. ..#..",
    "U": "#...# #...# #...# #...# #...# #...# .###.",
    "V": "#...# #...# #...# #...# #...# .#.#. ..#..",
    "W": "#...# #...# #...# #.#.# #.#.# #.#.# .#.#.",
    "X": "#...# #...# .#.#. ..#.. .#.#. #...# #...#",
    "Y": "#...# #...# #...# .#.#. ..#.. ..#.. ..#..",
    "Z": "##### ....# ...#. ..#.. .#... #.... #####",
    "[": ".###. .#... .#... .#... .#... .#... .###.",
    "\\": "..... #.... .#... ..#.. ...#. ....# .....",
    "]": ".###. ...#. ...#. ...#. ...#. ...#. .###.",
    "^": "..#.. .#.#. #...# ..... ..... ..... .....",
    "_": "..... ..... ..... ..... ..... ..... #####",
    "`": ".#... ..#.. ...#. ..... ..... ..... .....",
    "a": "..... ..... .###. #..#. #..#. #..#. .##.#",
    "b": "#.... #.... #.##. ##..# #...# #...# ####.",
    "c": "..... ..... .###. #.... #.... #...# .###.",
    "d": "....# ....# .##.# #..## #...# #...# .####",
    "e": "..... ..... .###. #...# ##### #.... .###.",
    "f": "..##. .#..# .#... ###.. .#... .#... .#...",
    "g": "..... ..... .#### #...# .#### ....# .###.",
    "h": "#.... #.... ###.. #..#. #..#. #..#. #..#.",
    "i": "..#.. ..... .##.. ..#.. ..#.. ..#.. .###.",
    "j": "...#. ..... ..##. ...#. ...#. #..#. .##..",
    "k": "#.... #.... #..#. #.#.. ##... #.#.. #..#.",
    "l": ".##.. ..#.. ..#.. ..#.. ..#.. ..#.. .###.",
    "m": "..... ..... ##.#. #.#.# #.#.# #...# #...#",
    "n": "..... ..... ###.. #..#. #..#. #..#. #..#.",
    "o": "..... ..... .###. #...# #...# #...# .###.",
    "p": "..... ..... ####. #...# ####. #.... #....",
    "q": "..... ..... .##.# #..## .#### ....# ....#",
    "r": "..... ..... #.##. ##... #.... #.... #....",
    "s": "..... ..... .###. #.... .###. ....# ####.",
    "t": ".#... .#... ###.. .#... .#... .#..# ..##.",
    "u": "..... ..... #..#. #..#. #..#. #..#. .##.#",
    "v": "..... ..... #...# #...# #...# .#.#. ..#..",
    "w": "..... ..... #...# #...# #.#.# #.#.# .#.#.",
    "x": "..... ..... #...# .#.#. ..#.. .#.#. #...#",
    "y": "..... ..... #...# #...# .#### ....# .###.",
    "z": "..... ..... ##### ...#. ..#.. .#... #####",
    "{": "...#. ..#.. ..#.. .#... ..#.. ..#.. ...#.",
    "|": "..#.. ..#.. ..#.. ..#.. ..#.. ..#.. ..#..",
    "}": ".#... ..#.. ..#.. ...#. ..#.. ..#.. .#...",
    "~": "..... ..... .#... #.#.# ...#. ..... .....",
    # German
    "Ä": "#...# ..... .###. #...# ##### #...# #...#",
    "Ö": "#...# ..... .###. #...# #...# #...# .###.",
    "Ü": "#...# ..... #...# #...# #...# #...# .###.",
    "ä": "#..#. ..... .###. #..#. #..#. #..#. .##.#",
    "ö": ".#.#. ..... .###. #...# #...# #...# .###.",
    "ü": "#..#. ..... #..#. #..#. #..#. #..#. .##.#",
    "ß": ".##.. #..#. #..#. #.#.. #..#. #...# #.##.",
    # Other Latin letters
    "À": ".#... ..#.. .###. #...# ##### #...# #...#",
    "Á": "...#. ..#.. .###. #...# ##### #...# #...#",
    "Â": "..#.. .#.#. .###. #...# ##### #...# #...#",
    "Ç": ".###. #...# #.... #...# .###. ..#.. .##..",
    "È": ".#... ..#.. ##### #.... ####. #.... #####",
    "É": "...#. ..#.. ##### #.... ####. #.... #####",
    "Ê": "..#.. .#.#. ##### #.... ####. #.... #####",
    "Ñ": ".#.#. #.#.. #...# ##..# #.#.# #..## #...#",
    "à": ".#... ..#.. .###. #..#. #..#. #..#. .##.#",
    "á": "...#. ..#.. .###. #..#. #..#. #..#. .##.#",
    "â": "..#.. .#.#. .###. #..#. #..#. #..#. .##.#",
    "å": "..#.. ..... .###. #..#. #..#. #..#. .##.#",
    "ç": "..... .###. #.... #...# .###. ..#.. .##..",
    "è": ".#... ..#.. .###. #...# ##### #.... .###.",
    "é": "...#. ..#.. .###. #...# ##### #.... .###.",
    "ê": "..#.. .#.#. .###. #...# ##### #.... .###.",
    "ë": ".#.#. ..... .###. #...# ##### #.... .###.",
    "ì": ".#... ..#.. ..... .##.. ..#.. ..#.. .###.",
    "í": "...#. ..#.. ..... .##.. ..#.. ..#.. .###.",
    "î": "..#.. .#.#. ..... .##.. ..#.. ..#.. .###.",
    "ï": ".#.#. ..... .##.. ..#.. ..#.. ..#.. .###.",
    "ñ": ".#.#. #.#.. ###.. #..#. #..#. #..#. #..#.",
    "ò": ".#... ..#.. .###. #...# #...# #...# .###.",
    "ó": "...#. ..#.. .###. #...# #...# #...# .###.",
    "ô": "..#.. .#.#. .###. #...# #...# #...# .###.",
    "ø": "..... ..... .###. #..## #.#.# ##..# .###.",
    "ù": ".#... ..#.. #..#. #..#. #..#. #..#. .##.#",
    "ú": "...#. ..#.. #..#. #..#. #..#. #..#. .##.#",
    "û": "..#.. .#.#. ..... #..#. #..#. #..#. .##.#",
    # Punctuation and symbols
    "¡": "..#.. ..... ..#.. ..#.. ..#.. ..#.. ..#..",
    "¿": "..#.. ..... ..#.. .#... #.... #...# .###.",
    "£": "..##. .#..# .#... ###.. .#... .#... #####",
    "¥": "#...# .#.#. ##### ..#.. ##### ..#.. ..#..",
    "€": "..##. .#..# ###.. .#... ###.. .#..# ..##.",
    "§": ".###. #.... .##.. #..#. .##.. ...#. ###..",
    "©": ".###. #...# #.### ##..# #.### #...# .###.",
    "°": ".##.. #..#. .##.. ..... ..... ..... .....",
    "±": "..#.. ..#.. ##### ..#.. ..#.. ..... #####",
    "²": "##... ..#.. .#... ###.. ..... ..... .....",
    "³": "##... .##.. ..#.. ##... ..... ..... .....",
    "µ": "..... ..... #...# #...# ##.## #.#.. #....",
    "·": "..... ..... ..... ..#.. ..... ..... .....",
    "×": "..... #...# .#.#. ..#.. .#.#. #...# .....",
    "÷": "..... ..#.. ..... ##### ..... ..#.. .....",
    "«": "..... ..#.# .#.#. #.#.. .#.#. ..#.# .....",
    "»": "..... #.#.. .#.#. ..#.# .#.#. #.#.. .....",
    "–": "..... ..... ..... .###. ..... ..... .....",
    "—": "..... ..... ..... ##### ..... ..... .....",
    "‘": "..#.. .#... .##.. ..... ..... ..... .....",
    "’": ".##.. ..#.. .#... ..... ..... ..... .....",
    "‚": "..... ..... ..... ..... .##.. ..#.. .#...",
    "“": ".#..# #..#. ##.## ..... ..... ..... .....",
    "”": "##.## .#..# #..#. ..... ..... ..... .....",
    "„": "..... ..... ..... ..... ##.## .#..# #..#.",
    "•": "..... ..... .###. .###. .###. ..... .....",
    "…": "..... ..... ..... ..... ..... ..... #.#.#",
    "‹": "..... ...#. ..#.. .#... ..#.. ...#. .....",
    "›": "..... .#... ..#.. ...#. ..#.. .#... .....",
    "❯": ".#... ..#.. ...#. ....# ...#. ..#.. .#...",
    "❮": "...#. ..#.. .#... #.... .#... ..#.. ...#.",
    "←": "..... ..#.. .#... ##### .#... ..#.. .....",
    "→": "..... ..#.. ...#. ##### ...#. ..#.. .....",
    "↑": "..#.. .###. #.#.# ..#.. ..#.. ..#.. .....",
    "↓": "..... ..#.. ..#.. ..#.. #.#.# .###. ..#..",
    "√": "..### ..#.. ..#.. ..#.. #.#.. .#.#. ..#..",
    "∞": "..... ..... .#.#. #.#.# .#.#. ..... .....",
    "≈": "..... .#..# #.##. ..... .#..# #.##. .....",
    "≠": "..... ...#. ##### ..#.. ##### .#... .....",
    "≤": "...#. ..#.. .#... ..#.. ...#. ..... .###.",
    "≥": ".#... ..#.. ...#. ..#.. .#... ..... .###.",
    "π": "..... ..... ##### .#.#. .#.#. .#.#. #..##",
    "■": "..... ##### ##### ##### ##### ##### .....",
    "□": "..... ##### #...# #...# #...# ##### .....",
    "▲": "..... ..#.. ..#.. .###. .###. ##### .....",
    "▼": "..... ##### .###. .###. ..#.. ..#.. .....",
    "▶": "#.... ##... ###.. ####. ###.. ##... #....",
    "◀": "....# ...## ..### .#### ..### ...## ....#",
    "●": "..... .###. ##### ##### ##### .###. .....",
    "○": "..... .###. #...# #...# #...# .###. .....",
    "◆": "..... ..#.. .###. ##### .###. ..#.. .....",
    "✓": "..... ....# ...#. #..#. #.#.. .#... .....",
    "✗": "..... #...# .#.#. ..#.. .#.#. #...# .....",
}
# Characters that look the same
ALIASES = {
    "\u00a0": " ", "\u00ad": "-", "\u2010": "-", "\u2011": "-", "\u2212": "-",
    "\u03bc": "µ", "\u2714": "✓", "\u2715": "✗", "\u2716": "✗", "\u2718": "✗",
    "\u23fa": "●", "\u25e6": "○", "\u276d": "❯", "\u2217": "*", "\u2219": "·",
    "\u22c5": "·",
}


# --- The other displays -----------------------------------------------------
# Their dots form one grid without gaps between the characters, and they contain
# box-drawing and block characters. 8x8 and 8x16 come from the font pack by VileR.
# (file, family, source in the font pack, columns, rows, dot pitch x/y, rows below the baseline)
FONTS = [
    ("6x8", "WT LCD 6x8", None, 6, 8, 5, 5, 1),
    ("8x8-single", "WT LCD 8x8 Single", "Px437_ToshibaTxL2_8x8", 8, 8, 5, 10, 1),
    ("8x8-double", "WT LCD 8x8 Double", "Px437_ToshibaTxL1_8x8", 8, 8, 5, 10, 1),
    ("8x16", "WT LCD 8x16", "PxPlus_ToshibaTxL1_8x16", 8, 16, 5, 5, 4),
]
PACK = "Ultimate Oldschool PC Font Pack by VileR, https://int10h.org/oldschool-pc-fonts/"
# One row for descenders, as on the portables
DESCENDERS = {
    "g": "..... ..... .#### #...# #...# .#### ....# .###.",
    "j": "...#. ..... ..##. ...#. ...#. ...#. #..#. .##..",
    "p": "..... ..... ####. #...# #...# ####. #.... #....",
    "q": "..... ..... .#### #...# #...# .#### ....# ....#",
    "y": "..... ..... #...# #...# #...# .#### ....# .###.",
}


def import_glyphs(path, cols, rows):
    """Reads the bitmaps back from the outlines of a pixel font."""
    font = TTFont(path)
    shapes, cmap = font.getGlyphSet(), font.getBestCmap()
    ascent, pixel = font["hhea"].ascent, font["hmtx"]["A"][0] / cols
    result = {}
    for code, name in cmap.items():
        if code < 32 or font["hmtx"][name][0] != cols * pixel:
            continue
        pen = RecordingPen()
        shapes[name].draw(pen)
        edges, start, last = [], None, None
        for op, args in pen.value:
            if op == "moveTo":
                start = last = args[0]
            elif op == "lineTo":
                edges.append((last, args[0])); last = args[0]
            elif op == "closePath":
                edges.append((last, start))
            else:
                raise ValueError(f"{path}: {op} in {name}")

        def inside(x, y):       # winding number, only vertical edges count
            return sum((1 if b[1] > a[1] else -1) for a, b in edges
                       if a[0] == b[0] and a[0] > x and min(a[1], b[1]) < y < max(a[1], b[1])) != 0
        result[chr(code)] = ["".join("#" if inside((c + .5) * pixel, ascent - (r + .5) * pixel) else "." for c in range(cols)) for r in range(rows)]
    return result


def box(ch, cols, rows, cx, cy, bold):
    """Box-drawing characters. Heavy and dashed lines are drawn as normal ones."""
    words = unicodedata.name(ch).replace("HEAVY", "LIGHT").replace("SINGLE", "LIGHT").split()
    if "DIAGONAL" in words:
        return None
    arms, style, names = {}, "LIGHT", []
    flush = lambda: [arms.__setitem__(d, style) for n in names for d in {"HORIZONTAL": "LR", "VERTICAL": "UD"}.get(n, n[0])]
    after = "VERTICAL SINGLE" in unicodedata.name(ch) or "VERTICAL DOUBLE" in unicodedata.name(ch) or \
        re.search(r"(UP|DOWN) (SINGLE|DOUBLE|LIGHT|HEAVY) AND", unicodedata.name(ch))
    for w in words[2:]:
        if w in ("LIGHT", "DOUBLE"):
            if after:           # "VERTICAL SINGLE AND HORIZONTAL DOUBLE": the style follows
                style = w; flush(); names = []
            else:               # "DOUBLE DOWN AND RIGHT": the style comes first
                flush(); names = []; style = w
        elif w in ("UP", "DOWN", "LEFT", "RIGHT", "HORIZONTAL", "VERTICAL"):
            names.append(w)
    flush()
    if not arms:
        return None
    dots = set()
    for d, s in arms.items():
        horizontal = d in "LR"
        c, o, size = (cx, cy, cols) if horizontal else (cy, cx, rows)
        sign = 1 if d in "RD" else -1
        sides = "UD" if horizontal else "LR"
        double_cross = any(arms.get(x) == "DOUBLE" for x in sides)
        for line in ((-1, 1) if s == "DOUBLE" else (0,)):
            start = c
            if double_cross:
                near = sides[0] if line < 0 else sides[1]
                blocked = all(x in arms for x in sides) if line == 0 else near in arms
                start = c + sign if blocked else c - sign
            p = start
            while 0 <= p < size:
                dots.add((p, o + line) if horizontal else (o + line, p))
                p += sign
    if bold:
        dots |= {(x + 1, y) for x, y in dots if x + 1 < cols}
    if "ARC" in words:
        dots -= {(cx, cy)}
        if bold:
            dots -= {(cx + 1, cy)} if "LEFT" in words else set()
    return ["".join("#" if (x, y) in dots else "." for x in range(cols)) for y in range(rows)]


def block(code, cols, rows):
    """Block elements U+2580 to U+259F."""
    name = unicodedata.name(chr(code))
    part = {"ONE EIGHTH": 1, "ONE QUARTER": 2, "THREE EIGHTHS": 3, "HALF": 4, "FIVE EIGHTHS": 5, "THREE QUARTERS": 6, "SEVEN EIGHTHS": 7}
    amount = next((v for k, v in part.items() if k in name), 8) / 8
    h, w = max(1, round(rows * amount)), max(1, round(cols * amount))
    if "SHADE" in name:
        on = {"LIGHT": lambda x, y: (x + 2 * (y % 2)) % 4 == 0, "MEDIUM": lambda x, y: (x + y) % 2 == 0,
              "DARK": lambda x, y: (x + 2 * (y % 2)) % 4 != 0}[name.split()[0]]
    elif "QUADRANT" in name:
        q = name.replace("QUADRANT ", "").split(" AND ")
        on = lambda x, y: f"{'UPPER' if y < rows / 2 else 'LOWER'} {'LEFT' if x < cols / 2 else 'RIGHT'}" in q
    elif name.startswith("UPPER"): on = lambda x, y: y < h
    elif name.startswith("LOWER"): on = lambda x, y: y >= rows - h
    elif name.startswith("LEFT"): on = lambda x, y: x < w
    elif name.startswith("RIGHT"): on = lambda x, y: x >= cols - w
    else: on = lambda x, y: True
    return ["".join("#" if on(x, y) else "." for x in range(cols)) for y in range(rows)]


def complete(glyphs, cols, rows):
    """Adds the characters of the 5x7 font, box-drawing and block characters where missing."""
    bold = cols == 8 and glyphs["l"] and "##" in glyphs["│"][0] if "│" in glyphs else False
    line = glyphs.get("│", ["..#..."])[0].index("#")
    bar = next(i for i, r in enumerate(glyphs["─"]) if "#" in r) if "─" in glyphs else 3
    for code in list(range(0x2500, 0x2580)) + list(range(0x2580, 0x25A0)):
        if chr(code) not in glyphs:
            g = box(chr(code), cols, rows, line, bar, bold) if code < 0x2580 else block(code, cols, rows)
            if g:
                glyphs[chr(code)] = g
    for ch, bits in G.items():
        if ch in glyphs:
            continue
        small = ("." + r + "." * (cols - 6) if cols > 6 else r + "." for r in (DESCENDERS.get(ch, bits + " .....") if cols == 6 else bits + " .....").split())
        if bold:
            small = ("".join("#" if "#" in r[max(0, i - 1):i + 1] else "." for i in range(cols)) for r in small)
        top = 4 if rows == 16 else 0
        glyphs[ch] = ["." * cols] * top + list(small) + ["." * cols] * (rows - 8 - top)
    return dict(sorted(glyphs.items()))


def draw(rows, left, pitch_x, pitch_y, bottom):
    """Turns rows of dots into a glyph made of separate rectangles."""
    pen = TTGlyphPen(None)
    for r, row in enumerate(rows):
        for c, dot in enumerate(row):
            if dot != "#":
                continue
            # The gap is one unit wide: right of the dot and below it
            x0 = (left + c * pitch_x) * U
            y0 = ((len(rows) - 1 - r) * pitch_y + bottom) * U
            x1, y1 = x0 + (pitch_x - 1) * U, y0 + (pitch_y - 1) * U
            pen.moveTo((x0, y0))
            pen.lineTo((x0, y1))
            pen.lineTo((x1, y1))
            pen.lineTo((x1, y0))
            pen.closePath()
    return pen.glyph()


def build(path, family, style, source, characters, cell_x, cell_y, below, left, pitch_x, pitch_y, bottom):
    """Creates a font file from the dots of its characters. All sizes are in units, see U."""
    cols, rows = len(characters["A"][0]), len(characters["A"])
    glyphs, cmap, order = {}, {}, [".notdef"]
    frame = ["#" * (cols - 1)] + ["#" + "." * (cols - 3) + "#"] * (rows - 2) + ["#" * (cols - 1)] if cols > 5 else \
        ["#####"] + ["#...#"] * (rows - 2) + ["#####"]
    make = lambda g: draw(g, left, pitch_x, pitch_y, bottom)
    glyphs[".notdef"] = make(frame)
    for ch, g in characters.items():
        assert len(g) == rows and all(len(r) == cols and set(r) <= set("#.") for r in g), ch
        name = f"uni{ord(ch):04X}"
        order.append(name)
        glyphs[name] = make(g)
        cmap[ord(ch)] = name
    for alias, ch in ALIASES.items():
        cmap.setdefault(ord(alias), f"uni{ord(ch):04X}")

    italic = style == "Italic"
    ascent, descent = (cell_y - below) * U, below * U
    fb = FontBuilder(cell_y * U, isTTF=True)
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    glyf = fb.font["glyf"]
    fb.setupHorizontalMetrics({n: (cell_x * U, getattr(glyf[n], "xMin", 0) or 0) for n in order})
    fb.setupHorizontalHeader(ascent=ascent, descent=-descent, lineGap=0)
    license = "Creative Commons Attribution-ShareAlike 4.0 International" if source else "MIT License"
    names = {
        "copyright": f"Adapted from {source} of the {PACK}" if source else "Part of Terminal Effects, MIT License",
        "familyName": family,
        "styleName": style,
        "uniqueFontIdentifier": f"{family} {style} 1.0",
        "fullName": family if style == "Regular" else f"{family} {style}",
        "version": "Version 1.000",
        "psName": f"{family.replace(' ', '')}-{style}",
        "licenseDescription": license,
    }
    if source:
        names["licenseInfoURL"] = "https://creativecommons.org/licenses/by-sa/4.0/"
    fb.setupNameTable(names)
    fb.setupOS2(
        version=4, sTypoAscender=ascent, sTypoDescender=-descent, sTypoLineGap=0,
        usWinAscent=ascent, usWinDescent=descent, xAvgCharWidth=cell_x * U,
        sxHeight=cell_y * 5 // 8 * U, sCapHeight=cell_y * 7 // 8 * U, usWeightClass=400,
        fsSelection=0x01 if italic else 0x40,
        panose=Panose(
            bFamilyType=2, bSerifStyle=0, bWeight=5, bProportion=9, bContrast=0,
            bStrokeVariation=0, bArmStyle=0, bLetterForm=0, bMidline=0, bXHeight=0),
    )
    fb.setupPost(isFixedPitch=1, underlinePosition=-2 * U, underlineThickness=2 * U)
    if italic:
        fb.font["head"].macStyle = 0x02
    fb.save(path)
    print(f"{path.name}: {len(order)} glyphs, {path.stat().st_size // 1024} KB")


def write_glyphs(path, characters):
    """Writes the dots as text: the code of a character, then its rows."""
    path.write_text("".join(f"{ord(ch):04X} {' '.join(g)}\n" for ch, g in characters.items()), encoding="ascii", newline="\n")


def read_glyphs(path):
    """Reads such a text file."""
    return {chr(int(f[0], 16)): f[1:] for f in (line.split() for line in path.read_text(encoding="ascii").splitlines())}


if __name__ == "__main__":
    out = Path(__file__).resolve().parent.parent / "fonts"
    pack = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    pocket = {ch: bits.split() for ch, bits in G.items()}
    write_glyphs(out / "5x7.txt", pocket)
    # Italic has the same upright dots, which keeps the Terminal from slanting them
    for style in "Regular", "Italic":
        build(out / f"WTLCD5x7-{style}.ttf", FAMILY, style, None, pocket, CELL_X, CELL_Y, DESCENT, LEFT, PITCH_X, PITCH_Y, 0)
    for file, family, source, cols, rows, px, py, below in FONTS:
        text = out / f"{file}.txt"
        if not source:
            write_glyphs(text, complete({}, cols, rows))
        elif pack:
            write_glyphs(text, complete(import_glyphs(pack / f"{source}.ttf", cols, rows), cols, rows))
        for style in "Regular", "Italic":
            build(out / f"{family.replace(' ', '')}-{style}.ttf", family, style, source, read_glyphs(text),
                  cols * px, rows * py, below * py, 0, px, py, 1 - below * py)
