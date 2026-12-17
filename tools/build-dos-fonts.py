#!/usr/bin/env python3
"""Builds the DOS fonts for the CRT from the "Ultimate Oldschool PC Font Pack" by
VileR (https://int10h.org/oldschool-pc-fonts/), licensed under CC BY-SA 4.0.

The characters are not changed. The fonts only get names of their own, so that they
never replace the original ones if somebody has installed those. Author, license and
the change are recorded in each font file; see also fonts/README.md.

    pip install fonttools
    python tools/build-dos-fonts.py <folder with PxPlus_*.ttf>    # writes fonts/WTDOS*.ttf and fonts/dos-*.txt

The text files contain the dots of the Latin characters for the header of the program.

Terminal Effects, https://github.com/msto63/Terminal-Effects
License: MIT, see LICENSE
"""
import importlib.util
import sys
from pathlib import Path

from fontTools.ttLib import TTFont

# The other script has functions for pixel fonts, but its name cannot be imported in the normal way
HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("lcd", HERE / "build-lcd-fonts.py")
lcd = importlib.util.module_from_spec(spec)
spec.loader.exec_module(lcd)

# No "Thin", "Light", "Bold" and the like in a family: Windows takes such words for the weight and
# lists the font under another name.
# (text file, family, font of the pack, font with the same dots not doubled in height, columns, rows)
FONTS = [
    ("dos-mda", "WT DOS MDA 9x14", "PxPlus_IBM_MDA", "PxPlus_IBM_MDA", 9, 14),
    ("dos-cga", "WT DOS CGA 8x8", "PxPlus_IBM_CGA-2y", "PxPlus_IBM_CGA", 8, 8),
    ("dos-cga-thin", "WT DOS CGA Alt 8x8", "PxPlus_IBM_CGAthin-2y", "PxPlus_IBM_CGAthin", 8, 8),
    ("dos-ega", "WT DOS EGA 8x14", "PxPlus_IBM_EGA_8x14", "PxPlus_IBM_EGA_8x14", 8, 14),
    ("dos-vga8", "WT DOS VGA 8x16", "PxPlus_IBM_VGA_8x16", "PxPlus_IBM_VGA_8x16", 8, 16),
    ("dos-vga9", "WT DOS VGA 9x16", "PxPlus_IBM_VGA_9x16", "PxPlus_IBM_VGA_9x16", 9, 16),
]


def rename(source, target, family):
    """Saves a font of the pack under another name and records author, license and change in it."""
    font = TTFont(source)
    names = font["name"]
    author = names.getDebugName(0)                      # "Outline (vector) version by VileR, 2020"
    assert "VileR" in author and "ShareAlike 4.0" in names.getDebugName(13), source
    new = {
        0: f"{author}. Adapted from {source.stem} of the {lcd.PACK}. (c) 2016-2020 VileR. Change: renamed",
        1: family, 2: "Regular", 3: f"{family} 1.0", 4: family, 6: family.replace(" ", "") + "-Regular",
        13: "Creative Commons Attribution-ShareAlike 4.0 International",
        14: "https://creativecommons.org/licenses/by-sa/4.0/",
    }
    names.names = [n for n in names.names if n.nameID not in (16, 17, 18, 21, 22)]
    for number, text in new.items():
        names.removeNames(nameID=number)
        names.setName(text, number, 3, 1, 0x409)
    font.save(target)
    print(f"{target.name}: {len(font.getGlyphOrder())} glyphs, {target.stat().st_size // 1024} KB")


if __name__ == "__main__":
    out, pack = HERE.parent / "fonts", Path(sys.argv[1])
    for file, family, source, dots, cols, rows in FONTS:
        rename(pack / f"{source}.ttf", out / f"{family.replace(' ', '')}.ttf", family)
        glyphs = lcd.import_glyphs(pack / f"{dots}.ttf", cols, rows)
        lcd.write_glyphs(out / f"{file}.txt", {c: g for c, g in sorted(glyphs.items()) if ord(c) < 0x180})
