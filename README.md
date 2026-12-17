<div align="center">

<img src="docs/hero.png" alt="Terminal Effects" width="800">

### Your shell on a 1980s display

Turn [Windows Terminal](https://github.com/microsoft/terminal) into a glowing CRT or the LCD of an early laptop.<br>
You choose the effect for each profile and see every change right away.

![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square)
![Windows Terminal 1.21+](https://img.shields.io/badge/Windows%20Terminal-1.21%2B-4D4D4D?style=flat-square)
![HLSL and C#](https://img.shields.io/badge/HLSL-C%23-2EA36B?style=flat-square)
[![MIT License](https://img.shields.io/badge/License-MIT-A3AA99?style=flat-square)](LICENSE)

[**Download**](https://github.com/msto63/Terminal-Effects/releases/latest) ·
[Displays](#-displays) ·
[Usage](#-usage) ·
[Manual](https://github.com/msto63/Terminal-Effects/releases/latest/download/Manual.html) ·
[Development](#-development)

</div>

---

## ✨ Features

| | |
| --- | --- |
| 📺 **CRT** | Scanlines, glow, curvature, RGB mask, monochrome phosphor and the interference of a bad signal |
| 📟 **LCD** | Five displays from the pocket computer to the late laptop, each with its own dot-matrix font |
| 🔤 **Fonts** | Original DOS fonts from MDA to VGA for the CRT, or any installed monospaced font including Nerd Fonts |
| 🗂️ **Per profile** | Off, CRT or LCD for each Terminal profile, also for terminals that are already open |
| 🎨 **Themes** | Ready-made looks, and you can save your own |
| ⚡ **Live** | The header of the window previews the settings, Terminal follows immediately |
| ↩️ **Reversible** | Fonts and colors that an effect replaces are remembered and restored |
| 🌗 **Dark or light** | The window of the program is dark, light or follows Windows |

<p align="center">
<img src="docs/terminal-lcd.png" alt="Command Prompt on an LCD" width="412">
<img src="docs/terminal-crt.png" alt="Command Prompt on a green CRT" width="412">
</p>
<p align="center"><img src="docs/themes.png" alt="Some of the themes" width="832"></p>

## 🚀 Installation

> [!IMPORTANT]
> The effects rely on the custom pixel shaders of Windows Terminal. Microsoft calls them
> [an experimental feature whose continued existence is not guaranteed](https://learn.microsoft.com/windows/terminal/customize-settings/profile-appearance#pixel-shader-effects).
> If a future version of Windows Terminal changes or removes them, the effects of this program may stop working, and there
> may be no way to fix that here. Your shells would still run, and uninstalling brings back your previous font and colors.

1. Download `Terminal-Effects-Setup.exe` from the
   [latest release](https://github.com/msto63/Terminal-Effects/releases/latest) and run it.
2. Start **Terminal Effects** from the Start menu and choose an effect for a profile.

It installs for the current user only, without administrator rights. The program is not code-signed, so Windows
SmartScreen may warn about it. To remove it, use *Settings > Apps > Installed apps*; your profiles then get their
previous font and colors back.

## 📟 Displays

The LCD imitates different devices. *Small*, *Medium* and *Large* set font and dot grid together, so that each dot covers
whole pixels of your screen.

| | |
| :---: | :---: |
| ![Pocket](docs/display-pocket.png)<br>**Pocket** · 5x7<br>Pocket computers such as the Sharp PC-1401 | ![Portable](docs/display-portable.png)<br>**Portable** · 6x8<br>TRS-80 Model 100, Cambridge Z88 |
| ![DOS Thin](docs/display-dos-thin.png)<br>**DOS Thin** · 8x8<br>Laptops with 640x200 dots such as the Toshiba T1000 | ![DOS Bold](docs/display-dos-bold.png)<br>**DOS Bold** · 8x8<br>The same with bold strokes |
| ![Late Laptop](docs/display-late-laptop.png)<br>**Late Laptop** · 8x16<br>Laptops with 640x400 dots, the easiest to read | ![Inverted](docs/display-inverted.png)<br>**Inverted**<br>Light on dark, for every display and theme |

## 🎮 Usage

| Profiles | CRT Effect | LCD Effect |
| :---: | :---: | :---: |
| ![Profiles](docs/profiles.png) | ![CRT Effect](docs/crt-effect.png) | ![LCD Effect](docs/lcd-effect.png) |
| Choose the effect of each profile and open it | Font, themes and settings of the CRT | Display, size, themes and settings of the LCD |

Changes appear right away, also in terminals that are already open. On the page *Settings*, the window can be dark,
light or follow the app mode of Windows. The
[**manual**](https://github.com/msto63/Terminal-Effects/releases/latest/download/Manual.html) explains every
setting with pictures, has recipes such as a DOS prompt of 1987, and helps with problems. <kbd>F1</kbd> opens it in the
program.

If a DOS font or the dots of the LCD do not appear, close all windows of Windows Terminal once. It only knows fonts that
were installed before it was started.

**What is changed on your computer:** the `settings.json` of Windows Terminal, after a backup in the same folder, and the
fonts of your user account. Everything else is kept in `%LOCALAPPDATA%\Terminal Effects`. Switching an effect off
puts back what it replaced.

## 🔧 Development

Nothing has to be installed: `build.ps1` uses the C# compiler that comes with Windows.

```powershell
./build.ps1                  # builds the program, its manual and its setup into dist/
./ci.ps1                     # local CI: build, documentation, shader compilation and tests in an isolated folder
./release.ps1 -Notes "..."   # runs the CI and publishes the setup as a GitHub release
```

| Folder | Content |
| --- | --- |
| `shaders/` | The two pixel shaders; all parameters are explained there |
| `src/` | The program and its setup |
| `manual/` | Template, pictures and generator of the manual. Settings, displays and themes are taken from the program |
| `fonts/` | The [LCD and DOS fonts](fonts/README.md), their dots as text and their licenses |
| `tools/` | Python scripts that generate fonts and icon |
| `tests/` | Tests, started by `ci.ps1`. There is no CI on GitHub |
| `docs/` | Pictures of this page |

Every source file begins with a header that says what it is for, and every type and member has a `///` comment. `ci.ps1`
checks both. [CHANGELOG.md](CHANGELOG.md) lists what is new in each version.

Windows Terminal does not watch shader files, so after each change the program switches the path between `.hlsl` and
`.HLSL` (the same file on Windows), which makes it recompile the shader.

## ⚠️ Disclaimer

Terminal Effects is free software, provided "as is" and without warranty of any kind. You use it at your own
risk. To the extent permitted by law, the authors are not liable for any damage that results from using it, such as lost
settings or data. The program changes the settings of Windows Terminal and creates backups first, but please keep your
own copy of important settings. The full wording is in the [license](LICENSE).

**Photosensitivity:** flicker, jitter and moving lines can be unpleasant and may trigger seizures in people with
photosensitive epilepsy. Set everything under *Interference* and the *Drift* of the scanlines to 0 if that concerns you.

## 💬 Feedback

Ideas, suggestions and bug reports are very welcome as an
[issue](https://github.com/msto63/Terminal-Effects/issues). This is a hobby project that I work on in my spare
time, so please understand that I cannot promise an answer or that a suggestion will be implemented. Pull requests may
be declined or remain unanswered. If you need something different, feel free to fork the project; the license allows it.

## 🙏 Thank you

### hanachiru, for wt-crt-effect

This project would not exist without [**wt-crt-effect**](https://github.com/hanachiru/wt-crt-effect) by
[hanachiru](https://github.com/hanachiru). The idea of turning Windows Terminal into a CRT with a single pixel shader, and
the shader that does it so convincingly, are their work: the curvature, the scanlines with their drifting moiré, the RGB
mask, the vignette, the flicker and the noise. On top of that, the code is so clearly written and commented that it was a
pleasure to build on. Thank you for creating it and for sharing it under a free license!

If you like the CRT, please visit the original project and leave a star there.

### Filippo Scognamiglio (Swordfish90), for cool-retro-term

[**cool-retro-term**](https://github.com/Swordfish90/cool-retro-term) by
[Filippo Scognamiglio](https://github.com/Swordfish90) is what started it all. This beautiful terminal for Linux and macOS
shows how much warmth and character an old screen can give to a command line. There is no official version for Windows,
and the wish to have something like it here as well led to this project. It also inspired the interference and the
scanlines that depend on the brightness. Heartfelt thanks for this wonderful inspiration!

If you use Linux or macOS, give it a try, and leave a star there too.

### Claude Code with Opus 5.5

I developed this project together with [Claude Code](https://claude.com/claude-code) and the model Claude Opus 5.5 by
Anthropic. It wrote much of the code, the tests and the documentation from my ideas and feedback. Thank you for the great
support!

## 📄 Licenses

- The program and its shaders are available under the [MIT License](LICENSE). The CRT shader is based on wt-crt-effect,
  also under the MIT License. Bloom and the monochrome mode were added here.
- The DOS fonts and the LCD fonts 8x8 and 8x16 are adapted from the
  [Ultimate Oldschool PC Font Pack](https://int10h.org/oldschool-pc-fonts/) by VileR, (c) 2016-2020, and licensed under
  [CC BY-SA 4.0](fonts/LICENSE-CC-BY-SA-4.0.txt). [fonts/NOTICE.txt](fonts/NOTICE.txt) lists the source of each font and
  what was changed. Many thanks to VileR for this great collection!
- The LCD fonts 5x7 and 6x8 were drawn for this project, MIT License.
- All license texts come with the program: click *License Texts* on the page *Settings*, or the version number at the
  bottom of the window.

cool-retro-term is licensed under the GPL. It was an inspiration only: nothing was copied from it, the effects here are
implementations of their own.

Terminal Effects is an independent project and is not affiliated with or endorsed by Microsoft. Windows and Windows
Terminal are products of Microsoft. Names of other companies and devices only tell what a look is modeled on; their owners
have no connection to this project either.
