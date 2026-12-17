# Fonts

Every font in this folder is listed here and in [NOTICE.txt](NOTICE.txt), which is part of the installed program together
with the [license text](LICENSE-CC-BY-SA-4.0.txt). `ci.ps1` checks that.

## LCD

The dots of each character are separate rectangles. `tools/build-lcd-fonts.py` builds the fonts; the text files contain
the dots of all characters.

| Font | Device | Origin and license |
| --- | --- | --- |
| WT LCD 5x7 | Pocket computer | Drawn for this project, [MIT](../LICENSE) |
| WT LCD 6x8 | Early portables | Drawn for this project, [MIT](../LICENSE) |
| WT LCD 8x8 Single, WT LCD 8x8 Double | DOS laptops | Adapted from ToshibaTxL2 8x8 and ToshibaTxL1 8x8, CC BY-SA 4.0 |
| WT LCD 8x16 | Late laptops | Adapted from ToshibaTxL1 8x16, CC BY-SA 4.0 |

## DOS

| Font | Display | Origin and license |
| --- | --- | --- |
| WT DOS MDA 9x14 | Monochrome text display, 1981 | PxPlus IBM MDA, CC BY-SA 4.0 |
| WT DOS CGA 8x8, WT DOS CGA Alt 8x8 | Color display, 1981 | PxPlus IBM CGA-2y and CGAthin-2y, CC BY-SA 4.0 |
| WT DOS EGA 8x14 | Color display, 1984 | PxPlus IBM EGA 8x14, CC BY-SA 4.0 |
| WT DOS VGA 8x16, WT DOS VGA 9x16 | VGA, 1987 | PxPlus IBM VGA 8x16 and 9x16, CC BY-SA 4.0 |

`tools/build-dos-fonts.py` gives them names of their own, so that they never replace the original fonts if those are
installed. The characters are unchanged.

## Source and license

The Toshiba and IBM fonts are part of the [Ultimate Oldschool PC Font Pack](https://int10h.org/oldschool-pc-fonts/) by VileR,
licensed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Changes in the LCD fonts: the pixels were
turned into separate dots, and characters missing in the original were added. The adapted fonts and their text files
(`WTDOS*`, `dos-*.txt`, `WTLCD8x8*`, `WTLCD8x16*`, `8x8-*.txt`, `8x16.txt`) are available under the same license.
