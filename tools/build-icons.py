#!/usr/bin/env python3
"""Draws the program icon: a ">_" prompt, half on a green CRT and half on an LCD.

    pip install pillow
    python tools/build-icons.py    # writes src/app.ico

Terminal Effects, https://github.com/msto63/Terminal-Effects
License: MIT, see LICENSE
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

# Sizes in the icon file, and the dots of the prompt
SIZES = [16, 20, 24, 32, 48, 64, 128, 256]
PROMPT = ["#......", ".#.....", "..#....", ".#.....", "#......", "...####"]     # ">_"


def prompt(size, box, color, gap):
    """The ">_" made of dots on a transparent picture. gap is the part of a dot that stays empty."""
    layer = Image.new("RGBA", (size, size))
    d = ImageDraw.Draw(layer)
    x0, y0, x1, y1 = box
    px, py = (x1 - x0) / 7, (y1 - y0) / 6
    for r, row in enumerate(PROMPT):
        for c, dot in enumerate(row):
            if dot == "#":
                d.rectangle((x0 + c * px, y0 + r * py, x0 + (c + 1 - gap) * px - 1, y0 + (r + 1 - gap) * py - 1), fill=color)
    return layer


def icon(lcd):
    """The whole icon with one of the two effects."""
    n = 1024
    im = Image.new("RGBA", (n, n))
    d = ImageDraw.Draw(im)
    if lcd:
        d.rounded_rectangle((32, 96, 992, 928), 170, fill="#2B2A2C")
        d.rounded_rectangle((104, 168, 920, 856), 130, fill="#A3AA99")
        box = (240, 290, 790, 734)
        shadow = prompt(n, tuple(v + 18 for v in box), (40, 44, 40, 110), 0.14).filter(ImageFilter.GaussianBlur(10))
        im.alpha_composite(shadow)
        im.alpha_composite(prompt(n, box, "#26283C", 0.14))
    else:
        d.rounded_rectangle((32, 96, 992, 928), 170, fill="#2A302D")
        d.rounded_rectangle((104, 168, 920, 856), 130, fill="#07130C")
        glow = prompt(n, (240, 290, 790, 734), "#3DFF9A", 0)
        im.alpha_composite(glow.filter(ImageFilter.GaussianBlur(40)))
        im.alpha_composite(glow)
        lines = Image.new("RGBA", (n, n))
        ld = ImageDraw.Draw(lines)
        for y in range(168, 856, 48):
            ld.rectangle((104, y, 920, y + 15), fill=(0, 0, 0, 120))
        mask = Image.new("L", (n, n))
        ImageDraw.Draw(mask).rounded_rectangle((104, 168, 920, 856), 130, fill=255)
        im.paste(Image.alpha_composite(im, lines), mask=mask)
    return im


if __name__ == "__main__":
    # Left half CRT, right half LCD
    big = icon(False)
    big.paste(icon(True).crop((512, 0, 1024, 1024)), (512, 0))
    frames = [big.resize((s, s), Image.LANCZOS) for s in SIZES]
    out = Path(__file__).resolve().parent.parent / "src" / "app.ico"
    frames[-1].save(out, sizes=[(s, s) for s in SIZES], append_images=frames[:-1])
