<#
.SYNOPSIS
    Tests the program against an isolated user profile. Started by ci.ps1.

.DESCRIPTION
    Loads the finished program and calls its classes, then opens its window and
    clicks through it. WTE_TEST_ROOT has to be set, so that your own settings are
    not touched. The exit code is the number of failed checks.

.PARAMETER Root
    The folder that stands in for the user profile, the same as WTE_TEST_ROOT.

.PARAMETER Shots
    Folder for screenshots of the windows (optional).

.NOTES
    Terminal Effects, https://github.com/msto63/Terminal-Effects
    License: MIT, see LICENSE
#>
param([string]$Root, [string]$Shots)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml
$script:failed = 0
# Prints the result of one check and counts the failed ones
function Check([string]$what, $ok, $detail) {
    if ($ok) { Write-Host "  ok    $what" } else { $script:failed++; Write-Host "  FAIL  $what  $detail" -ForegroundColor Red }
}

$asm = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\dist\Terminal Effects.exe")
# A class of the program
function T([string]$name) { $asm.GetType("TerminalEffects.$name", $true) }
$crt = [Activator]::CreateInstance((T 'CrtEffect')); $lcd = [Activator]::CreateInstance((T 'LcdEffect'))
$json = T 'JsonText'; $settings = T 'TerminalSettings'; $profiles = T 'Profiles'
$utf8 = New-Object Text.UTF8Encoding($false)
$file = "$Root\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json"
$fragment = "$Root\Microsoft\Windows Terminal\Fragments\wt-crt-effect\lcd.json"
$originals = "$Root\Terminal Effects\originals.json"
New-Item -ItemType Directory -Path (Split-Path $file), (Split-Path $fragment) -Force | Out-Null
# Text of settings.json, and how to replace it
function Text { [IO.File]::ReadAllText($file) }
function Put([string]$text) { [IO.File]::WriteAllText($file, $text, $utf8) }
# Its parsed content, and one profile in it
function Root { $json::Parse((Text)) }
function Entry([string]$name) { (Root).Get('profiles').Get('list').Items | Where-Object { $_.GetString('name') -eq $name } }
# A profile as the program sees it, and the effects of all profiles as one text
function Find([string]$name) { $profiles::Load() | Where-Object { $_.Name -eq $name } }
function Looks { ($profiles::Load() | Where-Object { -not $_.Missing } | ForEach-Object { "$($_.Name)=$($_.Look)" }) -join ',' }
$key = 'experimental.pixelShaderPath'

# --- Shader files and themes
foreach ($effect in $crt, $lcd) {
    Write-Host "  -- $($effect.Name)"
    $effect.Deploy()
    $template = (T 'Paths')::ResourceText("$($effect.Id).hlsl")
    Check 'shader is deployed unchanged' ([IO.File]::ReadAllText($effect.ShaderPath) -ceq $template)
    $start = $effect.Read()
    Check 'shader has all parameters' ($start.Count -eq $effect.Params.Count + $effect.Colors.Count + [int]($null -ne $effect.FontParam)) $start.Count
    Check 'writing the same values changes nothing' (-not $effect.Write($start))
    foreach ($t in $effect.Builtin) {
        [void]$effect.Write($t.Values); $r = $effect.Read()
        $bad = @($t.Values.Keys | Where-Object { "$($r[$_])" -ne "$($t.Values[$_])" })
        Check "theme round trip: $($t.Name)" ($bad.Count -eq 0) ($bad -join ', ')
    }
    [void]$effect.SaveTheme('Tést: ä/ö', $effect.Read())
    $saved = $effect.LoadThemes() | Where-Object { $_.Name -eq 'Tést: ä/ö' }
    Check 'own theme is saved and loaded' ($saved -and $saved.Values.Count -eq @($effect.Params | Where-Object { -not $_.NoTheme -or $_.InOwnThemes }).Count + $effect.Colors.Count + [int]($null -ne $effect.FontParam))
    Remove-Item -LiteralPath $saved.File
    [IO.File]::WriteAllText("$Root\Terminal Effects\$($effect.Id).version", 'old')
    $before = $effect.Read(); $effect.Deploy(); $after = $effect.Read()
    Check 'update keeps the values' (-not ($before.Keys | Where-Object { "$($before[$_])" -ne "$($after[$_])" }))
    [void]$effect.Write($start)
    Check 'undo restores the shader' ([IO.File]::ReadAllText($effect.ShaderPath) -ceq $template)
}
foreach ($effect in $crt, $lcd) {
    $v = if ($effect -eq $crt) { $crt.Defaults.With('CRT_FONT', 'JetBrainsMono Nerd Font Mono', 'CRT_FONT_SIZE', 23.9) } else { $lcd.Defaults.With('LCD_DISPLAY', 4.0, 'LCD_FONT_SIZE', 14.4) }
    [void]$effect.SaveTheme('Font', $v); $t = $effect.LoadThemes() | Where-Object { $_.Name -eq 'Font' }
    $keys = if ($effect -eq $crt) { 'CRT_FONT', 'CRT_FONT_SIZE' } else { 'LCD_DISPLAY', 'LCD_FONT_SIZE' }
    Check "$($effect.Name): own themes contain the font" (-not ($keys | Where-Object { "$($t.Values[$_])" -ne "$($v[$_])" }) -and -not ($t.Values.Keys -match 'MARGIN|INVERT')) ($t.Values.Keys -join ', ')
    Check "$($effect.Name): built-in themes do not" (-not ($effect.Builtin | Where-Object { $_.Values.Keys -match 'FONT|DISPLAY' }))
    if ($effect -eq $crt) {
        [IO.File]::WriteAllText($t.File, [IO.File]::ReadAllText($t.File).Replace('JetBrainsMono Nerd Font Mono', 'x\n#error'))
        Check 'a damaged font name is ignored' (-not ($crt.LoadThemes() | Where-Object { $_.Name -eq 'Font' }).Values.ContainsKey('CRT_FONT'))
    }
    Remove-Item -LiteralPath $t.File
}
# Aligned scanlines: the shader gets the line height of the font
function Height { [regex]::Match([IO.File]::ReadAllText($crt.ShaderPath), 'LINE_HEIGHT\s*=\s*([\d.]+)').Groups[1].Value }
$before = $crt.Read(); $heights = foreach ($f in 'WT DOS EGA 8x14', 'WT DOS CGA Alt 8x8', 'Consolas', 'No Such Font', '') { [void]$crt.Write($before.With('CRT_FONT', $f)); Height }
Check 'line height of the fonts' (($heights -join ' ') -eq '0.8750 1.0000 1.1709 0.0000 0.0000') ($heights -join ' ')
[void]$crt.Write($before.With('CRT_FONT', 'Consolas', 'CRT_FONT_SIZE', 12.0, 'SCANLINE_ALIGN', 1.0)); Remove-Item "$($crt.ShaderPath -replace '\.hlsl$').version"; $crt.Deploy()
Check 'an update keeps the line height' ((Height) -eq '1.1709' -and $crt.Read()['SCANLINE_ALIGN'] -eq 1)
Check 'hint if the scanlines cannot be aligned' ($null -eq $crt.Hint($crt.Read()) -and $crt.Hint($crt.Read().With('CRT_FONT_SIZE', 0.0)) -and $crt.Hint($crt.Read().With('CRT_FONT', '')) -and $null -eq $crt.Hint($crt.Defaults))
$v = $crt.Read(); $lines = [string[]]('CRT Effect', 'Test'); function Sum($v) { $h = 17L; foreach ($p in $crt.RenderHeader($v, $lines, 300, 102, 1.0)) { $h = ($h * 31 + $p) % 1000000007 }; $h }
$a = Sum $v; Check 'the header shows fade and alignment' ($a -ne (Sum $v.With('SCANLINE_FADE', 1.0)) -and $a -ne (Sum $v.With('SCANLINE_ALIGN', 0.0)))
[void]$crt.Write($before)
Check 'the built-in themes are the same as before' ($crt.Builtin[2].Values['SATURATION'] -eq 1.9 -and $crt.Builtin[2].Values['GRAIN_AMOUNT'] -eq 0.12 -and $crt.Builtin[2].Values['SCANLINE_FADE'] -eq 0)
Check 'a new installation has no own themes' ($crt.LoadThemes().Count -eq 0 -and $lcd.LoadThemes().Count -eq 0)
$oldTheme = Join-Path $crt.ThemeDir 'Old.json'; [IO.File]::WriteAllText($oldTheme, '{ "name": "Old", "values": { "GRAIN_AMOUNT": 0.05 } }')
$old = $crt.LoadThemes()[0].Values; Remove-Item -LiteralPath $oldTheme
Check 'themes of older versions have no interference' ($old['GLOW_LINE'] -eq 0 -and $old['JITTER'] -eq 0 -and $old['SYNC_LOSS'] -eq 0 -and $old['GRAIN_AMOUNT'] -eq 0.05)

# --- Effects per profile. Settings with comments, trailing comma, umlauts and an own shader
Write-Host '  -- Profiles'
$original = @'
{
    // Comment with "quotes", ä and {
    "defaultProfile": "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}",
    "profiles":
    {
        "defaults": {},
        "list":
        [
            {
                "colorScheme": "IBM 5153",
                "commandline": "%SystemRoot%\\System32\\cmd.exe",
                "font":
                {
                    "face": "JetBrainsMono Nerd Font", /* ä */
                    "size": 16
                },
                "guid": "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}",
                "hidden": false,
                "name": "Größe }"
            },
            {
                "experimental.pixelShaderPath": "C:\\other\\x.hlsl",
                "guid": "{11111111-35be-5f56-a8ff-afceeeaa6101}",
                "name": "Custom",
            },
            { "guid": "{22222222-35be-5f56-a8ff-afceeeaa6101}", "name": "Hidden", "hidden": true },
            { "guid": "{33333333-35be-5f56-a8ff-afceeeaa6101}", "name": "Plain", "opacity": 80 }
        ]
    },
    "schemes": []
}
'@
Put $original
$g = (Find 'Größe }').Id; $plain = (Find 'Plain').Id; $custom = (Find 'Custom').Id
Check 'reads profiles and effects' ((Looks) -eq 'Größe }=Off,Custom=Custom,Plain=Off') (Looks)
Check 'offers shells without a profile' ((Find 'Windows PowerShell').Missing -and -not (Find 'Command Prompt')) (($profiles::Load()).Name -join ',')
$profiles::Set($g, 'Crt')
Check 'CRT only for the chosen profile' ((Looks) -eq 'Größe }=Crt,Custom=Custom,Plain=Off') (Looks)
Check 'CRT changes nothing but the shader' ((Entry 'Größe }').GetString('colorScheme') -eq 'IBM 5153')
$profiles::Set($g, 'Lcd')
$e = Entry 'Größe }'
Check 'LCD brings its font and colors' ((Looks) -eq 'Größe }=Lcd,Custom=Custom,Plain=Off' -and $e.Get('font').GetString('face') -like 'WT LCD 5x7*' -and $e.Get('font').Get('size').Text -eq '19.2' -and $e.GetString('colorScheme') -eq 'Campbell') (Looks)
Check 'fonts are installed' (@(Get-ChildItem "$Root\Microsoft\Windows\Fonts\WTLCD*.ttf").Count -eq 10)
Add-Type -AssemblyName System.Drawing
$displays = (T 'LcdDisplay')::All
foreach ($d in $displays) {
    $c = New-Object Drawing.Text.PrivateFontCollection
    $c.AddFontFile("$Root\Microsoft\Windows\Fonts\$($d.Font.Replace(' ', ''))-Regular.ttf")
    Check "font file contains $($d.Font)" ($c.Families.Count -eq 1 -and $c.Families[0].Name -eq $d.Font) $c.Families[0].Name
    foreach ($scale in 1, 1.25, 1.5, 1.75, 2, 2.5, 3) {
        $sizes = $d.Sizes($scale)
        $bad = @($sizes | Where-Object { $p = $_ * 4 / 3 * $scale / $d.Rows / $d.Aspect; [Math]::Abs($p - [Math]::Round($p)) -gt 0.01 -or $p -lt 0.9 })
        if ($bad -or $sizes[0] -ge $sizes[1] -or $sizes[1] -ge $sizes[2]) { Check "sizes of $($d.Name) at scale $scale" $false ($sizes -join ', ') }
    }
}
$resources = $asm.GetManifestResourceNames()
$notice = (T 'Paths')::ResourceText('licenses.txt')
foreach ($r in $resources | Where-Object { $_ -like '*.ttf' }) {
    $type = New-Object Windows.Media.GlyphTypeface (New-Object Uri "$PSScriptRoot\..\fonts\$r")
    $name = @($type.FamilyNames.Values)[0]; $license = @($type.LicenseDescriptions.Values)[0]
    $ok = if ($license -match 'Attribution-ShareAlike 4.0') { @($type.Copyrights.Values)[0] -match 'VileR.*int10h.org' -and $notice -match "$([regex]::Escape($name)) +from Px" } else { $license -eq 'MIT License' -and $notice.Contains("`"$name`"") }
    if (-not $ok) { Check "license of $r is documented" $false "$name, $license" }
}
# The manual describes every setting, display, font and theme, and needs nothing from the internet
$manual = [IO.File]::ReadAllText("$PSScriptRoot\..\dist\Manual.html"); $described = [Net.WebUtility]::HtmlDecode($manual)
$bad = foreach ($e in $crt, $lcd) {
    foreach ($p in @($e.Params) + @($e.Colors)) { if (-not ($described.Contains("$($p.Label)<code>$($p.Name)</code>") -and $described.Contains($p.Help))) { $p.Name } }
    foreach ($t in $e.Builtin) { if (-not $described.Contains("<b>$($t.Name)</b>")) { $t.Name } }
}
$bad = @($bad) + @((T 'LcdDisplay')::All + (T 'DosFont')::All | Where-Object { -not $described.Contains("<b>$($_.Name)</b> $($_.Help)") } | ForEach-Object Name)
Check 'the manual is complete' ($bad.Count -eq 0 -and $manual -notmatch '\{\{') ($bad -join ', ')
Check 'the manual works offline' ($manual -notmatch '(src|url\()="?https?:|<link|@import')
Check 'the manual has thanks, licenses and disclaimer of the README' ($manual.Contains('<section id="about">') -and $described.Contains('<h4>hanachiru, for wt-crt-effect</h4>') -and
    $described.Contains('provided "as is" and without warranty of any kind. You use it at your own risk.') -and $described.Contains('by VileR, (c) 2016-2020'))
Check 'license texts are included' ($notice.Contains('Permission is hereby granted') -and $notice.Contains('VileR') -and $notice.Contains('Section 5 -- Disclaimer') -and $notice.Contains('hanachiru'))
$profiles::Set($plain, 'Lcd')
# Margin: padding of the profile, and a picture that gives it the color of the screen
function Padding([string]$name) { (Entry $name).GetString('padding') }
function Picture([string]$name) {
    $s = [IO.File]::OpenRead((Entry $name).GetString('backgroundImage')); $b = New-Object Drawing.Bitmap $s; $s.Close(); $b
}
Check 'LCD has a margin of 4 mm' ((Padding 'Plain') -eq '15.12' -and -not (Padding 'Custom') -and -not (Entry 'Custom').Get('backgroundImage')) (Padding 'Plain')
$b = Picture 'Plain'
Check 'margin has the color of the glass' ($b.Width -ge 2560 -and $b.GetPixel(1500, 900).Name -eq 'ffa3aa99' -and $b.GetPixel(1500, 0).R -lt 130) $b.GetPixel(1500, 900).Name
$v = $lcd.Defaults; $v['LCD_MARGIN'] = 10.0; $v['LCD_INVERT'] = 1.0; [void]$lcd.Write($v); $profiles::Update($false)
Check 'margin and color follow the settings' ((Padding 'Plain') -eq '37.8' -and (Picture 'Plain').GetPixel(1500, 900).Name -eq 'ff26283c') (Padding 'Plain')
Check 'only the current pictures are kept' (@(Get-ChildItem "$Root\Terminal Effects\frame-lcd-*").Count -eq 1)
Put ((Text) -replace '"padding": "37.8"', '"padding": "3"'); $profiles::Update($false)
Check 'a margin set in Terminal is kept' ((Padding 'Plain') -eq '3')
[void]$lcd.Write($lcd.Defaults); $profiles::Update($false); $profiles::Set($g, 'Crt')
Check 'CRT keeps the padding by default' (-not (Padding 'Größe }') -and (Entry 'Größe }').Get('backgroundImage'))
$start = $crt.Read(); $v = $crt.Defaults; foreach ($k in 'FISHEYE_STRENGTH', 'CRT_MARGIN') { $v[$k] = 0.0 }; [void]$crt.Write($v); $profiles::Update($false)
$c = (Picture 'Größe }').GetPixel(5, 5)
Check 'CRT margin has the color of the screen' ((Padding 'Größe }') -eq '0' -and $c.R -gt 5 -and $c.R -lt 90) $c.Name
[void]$crt.Write($crt.Defaults); $profiles::Update($false)
Check 'black with curvature' ((Picture 'Größe }').GetPixel(5, 5).Name -eq 'ff000000' -and -not (Padding 'Größe }'))
[void]$crt.Write($start); $profiles::Set($g, 'Lcd')
# Another display changes the font of all LCD profiles, but not a font chosen by the user
$text = Text
[void]$lcd.Write($lcd.Defaults.With('LCD_DISPLAY', 4.0, 'LCD_FONT_SIZE', 14.4)); $profiles::Update($true)
$f = (Entry 'Größe }').Get('font'); $f2 = (Entry 'Plain').Get('font')
Check 'display sets font and size' ($f.GetString('face') -like 'WT LCD 8x16, *' -and $f.Get('size').Text -eq '14.4' -and $f.Get('builtinGlyphs').Text -eq 'false' -and $f2.GetString('face') -eq $f.GetString('face'))
Put ((Text) -replace '(?s)(.*)"face": "WT LCD 8x16[^"]*"', '$1"face": "Consolas"')
[void]$lcd.Write($lcd.Defaults); $profiles::Update($true)
Check 'a font of the user is kept' (@([regex]::Matches((Text), '"Consolas"')).Count -eq 1 -and @([regex]::Matches((Text), 'WT LCD 5x7')).Count -eq 1) (Text)
Put ($text -replace 'WT LCD 5x7, ', 'WT LCD 8x16, '); $profiles::Update($true)
Check 'and back to the pocket computer' ((Text) -ceq $text) (Text)
$text = Text; $profiles::Set($g, 'Lcd'); Check 'choosing the same effect changes nothing' ((Text) -ceq $text)
$profiles::Set($g, 'Crt')
Check 'CRT after LCD has the original font again' ((Entry 'Größe }').Get('font').GetString('face') -eq 'JetBrainsMono Nerd Font' -and (Looks) -eq 'Größe }=Crt,Custom=Custom,Plain=Lcd') (Looks)
$profiles::Set($g, 'Off'); $profiles::Set($plain, 'Off')
Check 'switching off restores settings.json exactly' ((Text) -ceq $original) (Text)
Check 'comments survive' ((Text).Contains('// Comment with "quotes", ä and {'))
Check 'backup exists' (Test-Path "$file.terminal-effects.bak")
function Firsts { @(Get-ChildItem "$file.terminal-effects-first-*.bak") }
Check 'the first backup has the original settings' ((Firsts).Count -eq 1 -and [IO.File]::ReadAllText((Firsts)[0].FullName) -ceq $original)

# Font of the CRT
Put $original; $profiles::Set($g, 'Crt'); $profiles::Set($plain, 'Crt')
$defaults = $crt.Defaults; $start = $crt.Read()
[void]$crt.Write($defaults.With('CRT_FONT', 'JetBrainsMono Nerd Font Mono', 'CRT_FONT_SIZE', 0.0)); $profiles::Update($false)
$f = (Entry 'Größe }').Get('font'); $f2 = (Entry 'Plain').Get('font')
Check 'CRT sets the font and keeps the size' ($f.GetString('face') -eq 'JetBrainsMono Nerd Font Mono' -and $f.Get('size').Text -eq '16' -and $f2.GetString('face') -eq 'JetBrainsMono Nerd Font Mono' -and $f2.Members.Count -eq 1) (Text)
Check 'other profiles keep their font' (-not (Entry 'Custom').Get('font') -and -not (Test-Path "$Root\Microsoft\Windows\Fonts\WTDOS*"))
[void]$crt.Write($defaults.With('CRT_FONT', 'WT DOS VGA 9x16', 'CRT_FONT_SIZE', 14.4)); $profiles::Update($false)
$f = (Entry 'Größe }').Get('font')
Check 'DOS font is set and installed' ($f.GetString('face') -like 'WT DOS VGA 9x16, *' -and $f.Get('size').Text -eq '14.4' -and $f.Get('builtinGlyphs').Text -eq 'false' -and @(Get-ChildItem "$Root\Microsoft\Windows\Fonts\WTDOS*.ttf").Count -eq 6) (Text)
$listed = @([Windows.Media.Fonts]::GetFontFamilies("$Root\Microsoft\Windows\Fonts\") | ForEach-Object { $_.Source -replace '.*#' })
$missing = @(@($displays.Font) + @((T 'DosFont')::All.Font) | Where-Object { $listed -notcontains $_ })
Check 'notices that a program is older than a font' ((T 'Fonts')::IsNewerThan($crt.FontFile($crt.Read()), 'powershell') -and (T 'Fonts')::IsNewerThan($lcd.FontFile($lcd.Read()), 'powershell') -and -not (T 'Fonts')::IsNewerThan($crt.FontFile($crt.Read()), 'no-such-program'))
Check 'Windows lists all fonts under their names' ($missing.Count -eq 0) ($missing -join ', ')
# Version 2.4.0 had a font whose name Windows did not know
$now = Text; $old = [IO.File]::ReadAllText($crt.ShaderPath)
[IO.File]::WriteAllText($crt.ShaderPath, $old.Replace('CRT_FONT = "WT DOS VGA 9x16"', 'CRT_FONT = "WT DOS CGA Thin 8x8"')); Put $now.Replace('WT DOS VGA 9x16,', 'WT DOS CGA Thin 8x8,')
[IO.File]::WriteAllText($originals, [IO.File]::ReadAllText($originals).Replace('WT DOS VGA 9x16,', 'WT DOS CGA Thin 8x8,')); 'x' | Set-Content "$Root\Microsoft\Windows\Fonts\WTDOSCGAThin8x8.ttf"
$profiles::Migrate()
Check 'the renamed font is replaced' ((Text) -ceq $now.Replace('WT DOS VGA 9x16,', 'WT DOS CGA Alt 8x8,') -and $crt.Read()['CRT_FONT'] -eq 'WT DOS CGA Alt 8x8' -and -not (Test-Path "$Root\Microsoft\Windows\Fonts\WTDOSCGAThin*")) (Text)
[IO.File]::WriteAllText($crt.ShaderPath, $old); $profiles::Update($false)
$text = Text; $profiles::Update($false); Check 'the next start changes nothing' ((Text) -ceq $text)
$profiles::Set($g, 'Lcd'); $profiles::Set($g, 'Crt')
Check 'CRT font returns after the LCD' ((Entry 'Größe }').Get('font').GetString('face') -like 'WT DOS VGA 9x16, *')
$profiles::Set($g, 'Off')
Check 'without the CRT the original font is back' ((Entry 'Größe }').Get('font').GetString('face') -eq 'JetBrainsMono Nerd Font' -and (Entry 'Größe }').Get('font').Members.Count -eq 2) (Text)
$profiles::Set($g, 'Crt')
Put ((Text) -replace '"size": 14.4', '"size": 14.399999618530273'); [void]$crt.Write($defaults); $profiles::Update($false)
$profiles::Set($g, 'Off'); $profiles::Set($plain, 'Off')
Check 'default restores the fonts exactly' ((Text) -ceq $original) (Text)
$profiles::Set($g, 'Crt'); $profiles::Set($plain, 'Crt')
[void]$crt.Write($defaults.With('CRT_FONT', 'Consolas', 'CRT_FONT_SIZE', 20.0)); $profiles::Update($false)
Put ((Text) -replace '"face": "Consolas"', '"face": "Courier New"'); [void]$crt.Write($defaults); $profiles::Update($false)
Check 'a font chosen in Terminal is kept' ((Entry 'Größe }').Get('font').GetString('face') -eq 'Courier New' -and (Entry 'Größe }').Get('font').Get('size').Text -eq '16') (Text)
[void]$crt.Write($start); $profiles::Set($g, 'Off'); $profiles::Set($plain, 'Off'); Put $original
$dos = T 'DosFont'
foreach ($scale in 1, 1.25, 1.5, 1.75, 2, 2.5, 3) {
    $sizes = $dos::Sizes($scale)
    if (@($sizes | Where-Object { $p = $_ * $scale / 12; [Math]::Abs($p - [Math]::Round($p)) -gt 0.01 }) -or $sizes[0] -lt 7.9 -or $sizes[0] -gt 16) { Check "sizes of the DOS fonts at scale $scale" $false ($sizes -join ', ') }
}

$profiles::Set($g, 'Lcd'); Put ((Text) -replace '"opacity": 100', '"opacity": 55'); $profiles::Set($g, 'Off')
Check 'values changed in the meantime are kept' ((Entry 'Größe }').Get('opacity').Text -eq '55' -and (Entry 'Größe }').GetString('colorScheme') -eq 'IBM 5153')
Put $original

# The rest (profiles.defaults) and the listed profiles are independent of each other
$profiles::Set('', 'Crt')
Check 'the rest does not change listed profiles' ("$($profiles::RestLook())" -eq 'Crt' -and (Looks) -eq 'Größe }=Off,Custom=Custom,Plain=Off') (Looks)
$profiles::Set($plain, 'Crt'); $profiles::Set($g, 'Crt'); $profiles::Set($g, 'Off')
Check 'a profile can be off while the rest is on' ((Entry 'Größe }').GetString($key) -eq '' -and (Looks) -eq 'Größe }=Off,Custom=Custom,Plain=Crt') (Looks)
$profiles::Set('', 'Off')
Check 'switching off the rest keeps the profiles' ((Looks) -eq 'Größe }=Off,Custom=Custom,Plain=Crt') (Looks)
$profiles::Set($plain, 'Off')
Check 'nothing is left over' ((Text) -ceq $original) (Text)

$profiles::SetAll('Lcd'); Check 'all LCD' ((Looks) -eq 'Größe }=Lcd,Custom=Lcd,Plain=Lcd' -and "$($profiles::RestLook())" -eq 'Off') (Looks)
$profiles::SetAll('Crt'); Check 'all CRT' ((Looks) -eq 'Größe }=Crt,Custom=Crt,Plain=Crt' -and "$($profiles::RestLook())" -eq 'Crt') (Looks)
$settings::Reload($crt.ShaderPath); Check 'reload switches the extension' ((Text) -cmatch 'crt\.HLSL' -and (Looks) -eq 'Größe }=Crt,Custom=Crt,Plain=Crt')
$settings::Normalize($crt.ShaderPath); Check 'path is normal again' ((Text) -cnotmatch '\.HLSL')
$profiles::SetAll('Off'); Check 'all off' ((Looks) -eq 'Größe }=Off,Custom=Off,Plain=Off' -and "$($profiles::RestLook())" -eq 'Off') (Looks)
$profiles::SetAll('Lcd'); $profiles::SetAll('Crt')

# Adding, deleting and uninstalling
$cmd = (T 'InstalledShell')::All() | Where-Object { $_.Name -eq 'Command Prompt' }
$id = $profiles::Add($cmd, 'Lcd'); $id2 = $profiles::Add($cmd, 'Lcd')
Check 'adds profiles' ((Find 'Command Prompt (LCD)').Id -eq $id -and (Find 'Command Prompt (LCD 2)').Id -eq $id2 -and "$((Find 'Command Prompt (LCD)').Look)" -eq 'Lcd' -and (Entry 'Command Prompt (LCD)').GetString('commandline') -eq 'cmd.exe') (Looks)
$profiles::Remove($id2); $profiles::Remove($g)
Check 'deletes only own profiles' (-not (Find 'Command Prompt (LCD 2)') -and (Find 'Größe }'))
$missing = Find 'Windows PowerShell'
$created = $profiles::Create($missing.Missing, $missing.Name, 'Off')
Check 'adds a missing profile, off although the rest is on' ($created -eq $missing.Id -and -not (Find 'Windows PowerShell').Missing -and "$((Find 'Windows PowerShell').Look)" -eq 'Off')
Put ((Text) -replace '("defaultProfile": )"[^"]*"', "`$1`"$id`"")
$profiles::Uninstall()
Check 'uninstall repairs the default profile' ((Root).GetString('defaultProfile') -eq $g)
Check 'uninstall restores settings.json exactly' ((Text) -ceq $original) (Text)
Check 'the first backup was never overwritten and stays' ((Firsts).Count -eq 1 -and [IO.File]::ReadAllText((Firsts)[0].FullName) -ceq $original)
# Used again after uninstalling, at another day and with other settings
Rename-Item (Firsts)[0].FullName 'settings.json.terminal-effects-first-2020-01-02.bak'
Put ($original + "`n// later"); $profiles::Set($g, 'Crt'); $profiles::Set($g, 'Lcd'); $profiles::Set($g, 'Off')
Check 'a new first backup after uninstalling, the old one stays' ((Firsts).Count -eq 2 -and [IO.File]::ReadAllText((Firsts)[0].FullName) -ceq $original -and [IO.File]::ReadAllText((Firsts)[1].FullName) -ceq ($original + "`n// later"))
$profiles::Uninstall(); Put $original
Check 'uninstall removes fonts and memory' (-not (Test-Path $originals) -and -not (Get-ChildItem "$Root\Microsoft\Windows\Fonts"))

# Damaged and unusual settings
foreach ($t in '{"profiles":{}}', '{"profiles":{"list":[]}}', '{ "profiles": { "defaults": { }, "list": [ ] } }') {
    Put $t; $s = Find 'Command Prompt'; $n = $profiles::Create($s.Missing, $s.Name, 'Crt')
    Check "creates profiles in $t" ("$((Find 'Command Prompt').Look)" -eq 'Crt' -and @((Root).Get('profiles').Get('list').Items).Count -eq 1)
    $profiles::SetAll('Crt'); $profiles::Uninstall()
    Check '  and removes them' ((Root).Get('profiles').Get('list').Items.Count -eq 0 -and "$($profiles::RestLook())" -eq 'Off')
}
Put ($original -replace '"hidden": false', '"hidden": true')
Check 'hidden profiles are not listed, their shell is offered' (-not (Find 'Größe }') -and (Find 'Command Prompt').Missing)
$broken = '{ "profiles": '; Put $broken
$e = $null; try { $profiles::Set($g, 'Crt') } catch { $e = $_ }
Check 'unreadable settings are not touched' ($e -and (Text) -ceq $broken)

# --- Version 1: CRT in the defaults, LCD as a fragment profile
Write-Host '  -- Update from version 1'
$crtPath = $crt.ShaderPath.Replace('\', '\\'); $lcdPath = $lcd.ShaderPath.Replace('\', '\\')
$v1 = $original.Replace('"defaults": {}', "`"defaults`": { `"$key`": `"$crtPath`" }").Replace('"opacity": 80 }', @"
"opacity": 80 },
            {
                "$key": "$lcdPath",
                "guid": "{08ce53eb-b2f4-548c-a76b-cafe6ad22146}",
                "hidden": false,
                "name": "Pocket LCD",
                "source": "wt-crt-effect"
            }
"@)
$v1fragment = @"
{ "profiles": [ { "name": "Pocket LCD", "commandline": "powershell.exe -NoLogo", "startingDirectory": "%USERPROFILE%",
  "font": { "face": "WT LCD 5x7, Cascadia Mono", "size": 19.2, "weight": "normal" }, "colorScheme": "Campbell", "$key": "$lcdPath" } ] }
"@
Put $v1; [IO.Directory]::CreateDirectory((Split-Path $fragment)) | Out-Null; [IO.File]::WriteAllText($fragment, $v1fragment, $utf8)
$profiles::Migrate()
$e = Entry 'Pocket LCD'
Check 'effects are the same as before' ((Looks) -eq 'Größe }=Crt,Custom=Custom,Plain=Crt,Pocket LCD=Lcd' -and "$($profiles::RestLook())" -eq 'Crt') (Looks)
Check 'Pocket LCD is a normal profile' (-not $e.GetString('source') -and $e.GetString('commandline') -eq 'powershell.exe -NoLogo' -and $e.Get('font').GetString('face') -like 'WT LCD*' -and (Find 'Pocket LCD').IsOwn -and -not (Test-Path $fragment))
Check 'missing fonts are repaired' (Test-Path "$Root\Microsoft\Windows\Fonts\WTLCD5x7-Regular.ttf")
$text = Text; $profiles::Migrate(); Check 'a second start changes nothing' ((Text) -ceq $text)
$migrated = Text
$profiles::Uninstall()
Check 'uninstall removes everything of version 1' ((((Text) -replace '\s') -ceq ($original -replace '\s'))) (Text)
Put $v1; [IO.Directory]::CreateDirectory((Split-Path $fragment)) | Out-Null; [IO.File]::WriteAllText($fragment, $v1fragment, $utf8)
$profiles::Uninstall()
Check 'uninstall works without a start before' ((((Text) -replace '\s') -ceq ($original -replace '\s')) -and -not (Test-Path $fragment)) (Text)

# --- Window
Write-Host '  -- Window'
Put $migrated
# Lets the window work for a while
function Pump([int]$ms) {
    $frame = New-Object Windows.Threading.DispatcherFrame
    $timer = New-Object Windows.Threading.DispatcherTimer
    $timer.Interval = [TimeSpan]::FromMilliseconds($ms)
    $timer.add_Tick({ $timer.Stop(); $frame.Continue = $false }.GetNewClosure()); $timer.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
}
# Clicks a button
function Click($button) { $button.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
# Saves a screenshot
function Shot([string]$name) {
    if (-not $Shots) { return }
    $c = $w.Content; $cw = [int]$c.ActualWidth; $ch = [int]$c.ActualHeight
    $v = New-Object Windows.Media.DrawingVisual; $d = $v.RenderOpen(); $r = New-Object Windows.Rect 0, 0, $cw, $ch
    $d.DrawRectangle($w.Background, $null, $r); $d.DrawRectangle((New-Object Windows.Media.VisualBrush $c), $null, $r); $d.Close()
    $b = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($cw * 2.5)), ([int]($ch * 2.5)), 240, 240, ([Windows.Media.PixelFormats]::Pbgra32)
    $b.Render($v)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
    $s = [IO.File]::Create("$Shots\$name.png"); $enc.Save($s); $s.Close()
}
function Controls($root) {     # all visible controls of a page
    for ($i = 0; $i -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($root); $i++) {
        $c = [Windows.Media.VisualTreeHelper]::GetChild($root, $i)
        if ($c -is [Windows.UIElement] -and $c.Visibility -eq 'Visible') { $c; Controls $c }
    }
}
$main = [Activator]::CreateInstance((T 'MainWindow'), @($crt, $lcd)); $w = $main.Window
$w.ShowInTaskbar = $false; $w.ShowActivated = $false; $w.WindowStartupLocation = 'Manual'; $w.Left = -6000; $w.Show(); Pump 900
# A control of the current page by its name
function El([string]$name) { $w.Content.FindName($name) }
# The row of a profile in the list
function ProfileRow([string]$name) {
    (El 'ProfileList').Children | Where-Object { $_ -is [Windows.Controls.Grid] -and $_.Children[0].Children[0].Text -eq $name }
}
# Chooses Off, CRT or LCD for a profile
function Choose([string]$name, [int]$index) { Click (ProfileRow $name).Children[1].Children[$index]; Pump 60 }
Check 'window opens with the profiles' ($w.Title -eq 'Terminal Effects' -and (ProfileRow 'Pocket LCD') -and (ProfileRow 'Everything else')) (El 'StatusText').Text
Check 'opening changes nothing' ((Text) -ceq $migrated)
Check 'the switches show the effects' ((ProfileRow 'Plain').Children[1].Children[1].IsChecked -and (ProfileRow 'Pocket LCD').Children[1].Children[2].IsChecked)
Check 'no LCD for everything else' (-not (ProfileRow 'Everything else').Children[1].Children[2].IsEnabled)
Check 'header is drawn' ($null -ne (El 'HeaderImage').Source)
Choose 'Plain' 2; Check 'switch sets the effect' ("$((Find 'Plain').Look)" -eq 'Lcd' -and (El 'StatusText').Text -eq 'Plain: LCD') (El 'StatusText').Text
Choose 'Plain' 1
Choose 'Größe }' 0; Check 'switch turns the effect off' ("$((Find 'Größe }').Look)" -eq 'Off')
Pump 1700
Click (ProfileRow 'Plain').Children[2].Children[0]
Check 'opens a tab' ([IO.File]::ReadAllText("$Root\wt.txt") -ceq "-w 0 new-tab -p `"$plain`"") ([IO.File]::ReadAllText("$Root\wt.txt"))
Remove-Item "$Root\wt.txt"
Put ((Text) -replace '"name": "Pocket LCD"', '"name": "Pocket LCD", "hidden": true' -replace '"hidden": false,(\s*"name": "Pocket)', '$1'); Click (El 'LcdTab'); Pump 100
Check 'changes made in Terminal are noticed' ((El 'UnusedPanel').Visibility -eq 'Visible')
Put $migrated; Click (El 'ProfilesTab'); Pump 300
$shell = ($profiles::Load() | Where-Object Missing)[0]
if ($shell) {
    Click (ProfileRow $shell.Name).Children[2].Children[1]
    Check 'waits until Terminal has read the settings' (-not (Test-Path "$Root\wt.txt")); Pump 1800
    Check 'opens a missing profile in a new window' ([IO.File]::ReadAllText("$Root\wt.txt") -ceq "-w new new-tab -p `"$($shell.Id)`"" -and (Entry $shell.Name))
}
(El 'ShellBox').SelectedItem = 'Command Prompt'; Click (El 'AddLcdBtn'); Pump 100
Check 'button adds a profile' ("$((Find 'Command Prompt (LCD)').Look)" -eq 'Lcd' -and (ProfileRow 'Command Prompt (LCD)'))
Choose 'All profiles' 0; Check 'all off' (-not ((Looks) -match '=(Crt|Lcd)')) (Looks)

$german = 'Effekt|Farbe|Ordner|Grundwert|Fenster|öffnen|Werte|Profile? (wird|nicht)|[äöüÄÖÜß„]'
$demo = $migrated.Replace('Größe }', 'Command Prompt').Replace('Custom', 'Windows PowerShell').Replace('C:\\other\\x.hlsl', '').Replace('Plain', 'Developer PowerShell')
foreach ($tab in 'CrtTab', 'LcdTab', 'ProfilesTab', 'SettingsTab') {
    Put $demo; Click (El $tab); Pump 900
    # The screenshot of the CRT shows a built-in theme
    if ($tab -eq 'CrtTab') { Click (El 'BuiltinPanel').Children[1]; Pump 900 }
    $texts = @(Controls $w.Content | ForEach-Object { if ($_ -is [Windows.Controls.TextBlock]) { $_.Text }; if ($_.ToolTip -is [string]) { $_.ToolTip } } | Where-Object { $_ -notmatch '^Größe }' })
    Check "English only: $tab" ($texts.Count -gt 20 -and -not ($texts -match $german)) (($texts -match $german) -join ' | ')
    Shot ($tab -replace 'Tab')
}

# --- Settings: dark, light or like Windows
Write-Host '  -- Page Settings'
$appearance = T 'Appearance'; $modeFile = "$Root\Terminal Effects\appearance.txt"
# Background of the window, and the button of a mode
function Background { $w.Background.Color.ToString() }
function Mode([string]$name) { Click (El "$($name)Btn"); Pump 300 }
Check 'dark by default' (-not (Test-Path $modeFile) -and "$($appearance::Mode)" -eq 'Dark' -and (Background) -eq '#FF0B0E0D' -and (El 'DarkBtn').IsChecked)
$colors = @('Page.xaml', 'EffectPage.xaml', 'ProfilesPage.xaml', 'SettingsPage.xaml' | ForEach-Object { [regex]::Matches((T 'Paths')::ResourceText($_), '#[0-9A-Fa-f]{6}\b') | ForEach-Object Value }) +
    @($lcd.Accents.Values) | Sort-Object -Unique
$crtStart = $main.Crt.StartValues; $main.Show($main.Crt); Click (El 'BuiltinPanel').Children[2]; Pump 300; $main.Show($main.Settings); Pump 300
Mode 'Light'
$dark = @($colors | Where-Object { $appearance::Color($_) -eq $_ })
Check 'every color has a light partner' ($dark.Count -eq 0) ($dark -join ', ')
Check 'light colors' ([IO.File]::ReadAllText($modeFile) -eq 'Light' -and $appearance::IsLight -and (Background) -eq '#FFF2F4F3' -and (El 'LightBtn').IsChecked -and -not (El 'DarkBtn').IsChecked) (Background)
Check 'stays on the page Settings' ($w.Content -eq $main.Settings.Root -and (El 'StatusText').Text -eq 'Colors: light') (El 'StatusText').Text
Check 'Revert still knows the values from the start' ([object]::ReferenceEquals($main.Crt.StartValues, $crtStart) -and $main.Crt.Current['FISHEYE_STRENGTH'] -eq $crt.Read()['FISHEYE_STRENGTH'])
Shot 'Settings-light'
$main.Show($main.Lcd); Pump 600; Shot 'Lcd-light'; $main.Show($main.Settings); Pump 300
Mode 'System'
Check 'like Windows' ("$($appearance::Mode)" -eq 'System' -and $appearance::IsLight -eq $appearance::WindowsIsLight() -and (El 'SystemBtn').IsChecked) "$($appearance::IsLight)"
Mode 'Dark'
Check 'back to dark' ([IO.File]::ReadAllText($modeFile) -eq 'Dark' -and (Background) -eq '#FF0B0E0D' -and (El 'DarkBtn').IsChecked -and -not (El 'SystemBtn').IsChecked)
[IO.File]::WriteAllText($modeFile, 'nonsense'); $appearance::Load()
Check 'an unknown setting means dark' ("$($appearance::Mode)" -eq 'Dark' -and -not $appearance::IsLight)
Remove-Item $modeFile
Click (El 'AboutBtn'); Pump 100
Check 'opens the chapter About of the manual' ([IO.File]::ReadAllText("$Root\manual.txt") -like 'file:///*/Manual.html#about') ([IO.File]::ReadAllText("$Root\manual.txt"))
Click (El 'LicenseBtn'); Pump 100
Check 'opens the licenses' ([IO.Path]::GetFileName([IO.File]::ReadAllText("$Root\open.txt")) -eq 'Licenses.txt') ([IO.File]::ReadAllText("$Root\open.txt"))
Click (El 'RepoBtn'); Pump 100
Check 'opens the project' ([IO.File]::ReadAllText("$Root\open.txt") -eq 'https://github.com/msto63/Terminal-Effects') ([IO.File]::ReadAllText("$Root\open.txt"))
Remove-Item "$Root\open.txt"
[void]$crt.Write($crtStart)

[IO.File]::WriteAllText($crt.ShaderPath, (T 'Paths')::ResourceText('crt.hlsl'))
foreach ($page in $main.Crt, $main.Lcd) {
    $effect = $page.Effect; $template = (T 'Paths')::ResourceText("$($effect.Id).hlsl")
    Put $migrated; $main.Show($page); Pump 700
    Write-Host "  -- Page $($effect.Name)"
    Check 'opening does not change the shader' ([IO.File]::ReadAllText($effect.ShaderPath) -ceq $template)
    Check 'lists the profiles with the effect' ((El 'UsedBox').ItemsSource -contains $(if ($effect -eq $crt) { 'Plain' } else { 'Pocket LCD' })) ((El 'UsedBox').ItemsSource -join ',')
    foreach ($b in @((El 'BuiltinPanel').Children)) {
        Click $b; Pump 700
        $want = ($effect.Builtin | Where-Object { $_.Name -eq $b.Content }).Values; $r = $effect.Read()
        Check "click on theme: $($b.Content)" (-not ($want.Keys | Where-Object { "$($r[$_])" -ne "$($want[$_])" }))
        Shot "$($effect.Id)-$([array]::IndexOf(@($effect.Builtin.Name), $b.Content))"
    }
    if ($effect -eq $crt) {
        $version = (T 'App')::Version -replace '\.0$'
        Check 'shows the version' ((El 'VersionText').Text -eq "v$version") (El 'VersionText').Text
        $key1 = New-Object Windows.Input.KeyEventArgs ([Windows.Input.Keyboard]::PrimaryDevice, [Windows.PresentationSource]::FromVisual($w), 0, [Windows.Input.Key]::F1)
        $key1.RoutedEvent = [Windows.UIElement]::PreviewKeyDownEvent; $w.RaiseEvent($key1)
        Check 'F1 opens the manual' ((Test-Path "$Root\manual.txt") -and [IO.Path]::GetFileName([IO.File]::ReadAllText("$Root\manual.txt")) -eq 'Manual.html')
        while (-not (T 'CrtFont')::Installed.IsCompleted) { Pump 200 }; Pump 200
        $group = [Windows.Media.VisualTreeHelper]::GetChild((El 'ParamPanel').Children[0], 0)
        $box = $group.Children[1].Children[1]; $reset = $group.Children[1].Children[2]; $sizeRow = $group.Children[2]; $sizes = $sizeRow.Children[1].Children
        function Pick([string]$font) { $box.SelectedItem = $box.Items | Where-Object { $_.Tag -eq $font }; Pump 700 }
        Check 'lists DOS and installed fonts' (@($box.Items | Where-Object { $_.Tag -like 'WT DOS*' }).Count -eq 6 -and ($box.Items.Tag -contains 'Consolas') -and -not ($box.Items.Tag -contains 'Arial') -and $box.SelectedItem.Tag -eq '' -and $sizeRow.Visibility -eq 'Collapsed') ($box.Items.Tag -join ', ')
        Pick 'WT DOS VGA 9x16'; Shot 'crt-font-dos'
        $r = $effect.Read(); $f = (Entry 'Plain').Get('font')
        Check 'choosing a DOS font' ($r['CRT_FONT'] -eq 'WT DOS VGA 9x16' -and $r['CRT_FONT_SIZE'] -gt 8 -and $f.GetString('face') -like 'WT DOS VGA 9x16, *' -and $sizeRow.Visibility -eq 'Visible' -and @($sizes | Where-Object IsChecked).Count -eq 1) $f
        Click $sizes[2]; Pump 400; $large = $effect.Read()['CRT_FONT_SIZE']; Pick 'WT DOS CGA 8x8'; Shot 'crt-font-cga'
        Check 'another DOS font keeps the size' ($effect.Read()['CRT_FONT_SIZE'] -eq $large -and $sizes[2].IsChecked)
        Pick 'Consolas'; Shot 'crt-font-installed'
        Check 'choosing an installed font' ((Entry 'Plain').Get('font').GetString('face') -eq 'Consolas' -and $effect.Read()['CRT_FONT_SIZE'] -eq 0 -and $sizeRow.Visibility -eq 'Collapsed')
        $slider = $group.Children[3].Children[1]; $slider.Value = 4; Pump 400
        Check 'sizes too small to read are skipped' ($effect.Read()['CRT_FONT_SIZE'] -eq 6 -and (Entry 'Plain').Get('font').Get('size').Text -eq '6')
        # Themes with a font
        Pick 'WT DOS EGA 8x14'; $size = $effect.Read()['CRT_FONT_SIZE']
        (El 'ThemeName').Text = 'With font'; Click (El 'SaveThemeBtn')
        Pick 'Consolas'; Click (El 'BuiltinPanel').Children[0]; Pump 700
        Check 'a built-in theme keeps the font' ($effect.Read()['CRT_FONT'] -eq 'Consolas')
        $chip = (El 'UserPanel').Children | Where-Object { $_.Children[0].Content -eq 'With font' }
        Click $chip.Children[0]; Pump 700
        Check 'an own theme brings its font' ($effect.Read()['CRT_FONT'] -eq 'WT DOS EGA 8x14' -and $effect.Read()['CRT_FONT_SIZE'] -eq $size -and $box.SelectedItem.Tag -eq 'WT DOS EGA 8x14' -and (Entry 'Plain').Get('font').GetString('face') -like 'WT DOS EGA 8x14, *')
        Remove-Item -LiteralPath ($effect.LoadThemes() | Where-Object { $_.Name -eq 'With font' }).File
        # Aligned scanlines
        $align = [Windows.Media.VisualTreeHelper]::GetChild((El 'ParamPanel').Children[2], 0).Children[6].Children[1].Children
        $slider.Value = 15.5; Pump 400; Click $align[1]; Pump 400; Shot 'crt-align'
        Check 'aligns the scanlines and keeps the font size' ($effect.Read()['SCANLINE_ALIGN'] -eq 1 -and $effect.Read()['CRT_FONT_SIZE'] -eq 15.5 -and (Height) -eq '0.8750' -and (El 'StatusText').Text -like 'Saved*') (El 'StatusText').Text
        Click $reset; Pump 400
        Check 'says that a font is missing' ((El 'StatusText').Text -like 'To align the scanlines*') (El 'StatusText').Text
        Click $align[0]; Pump 400
        Check 'reset gives each profile its own font' (-not (Entry 'Plain').Get('font') -and $group.Children[3].Children[2].Text -eq 'Profile' -and $box.SelectedItem.Tag -eq '')
    }
    if ($effect -eq $lcd) {
        $row = [Windows.Media.VisualTreeHelper]::GetChild((El 'ParamPanel').Children[1], 0).Children[1]
        $off, $on = $row.Children[1].Children
        $sizeSlider = [Windows.Media.VisualTreeHelper]::GetChild((El 'ParamPanel').Children[0], 0).Children[3].Children[1]
        $size = $sizeSlider.Value; $sizeSlider.Value = 21.7; Click $on; Pump 400
        Check 'inverting keeps the font size' ($effect.Read()['LCD_FONT_SIZE'] -eq 21.7)
        $sizeSlider.Value = $size; Pump 700
        Check 'inverts the display' ($effect.Read()['LCD_INVERT'] -eq 1 -and $on.IsChecked -and -not $off.IsChecked)
        foreach ($i in 0, 2) { Click (El 'BuiltinPanel').Children[$i]; Pump 700; Shot "lcd-inverted-$i" }
        Check 'stays inverted when a theme is chosen' ($effect.Read()['LCD_INVERT'] -eq 1)
        Click $on; Check 'second click keeps it on' $on.IsChecked
        Click $off; Pump 300
        $device = [Windows.Media.VisualTreeHelper]::GetChild((El 'ParamPanel').Children[0], 0)
        $types = $device.Children[1].Children[1].Children; $sizes = $device.Children[2].Children[1].Children
        Check 'display and size are shown' ($types.Count -eq 5 -and $types[0].IsChecked -and @($sizes | Where-Object IsChecked).Count -eq 1)
        Click $sizes[1]
        foreach ($i in 1, 2, 3, 4) {
            Click $types[$i]; Pump 700; Shot "display-$i"
            $f = (Entry 'Pocket LCD').Get('font'); $r = $effect.Read()
            Check "click on display: $($types[$i].Content)" ($r['LCD_DISPLAY'] -eq $i -and $types[$i].IsChecked -and -not $types[0].IsChecked -and $sizes[1].IsChecked -and
                $f.GetString('face').StartsWith($displays[$i].Font + ',') -and [double]$f.Get('size').Text -eq $r['LCD_FONT_SIZE']) $f.GetString('face')
        }
        $medium = $effect.Read()['LCD_FONT_SIZE']; Click $sizes[2]; Pump 400
        Check 'click on a size' ($effect.Read()['LCD_FONT_SIZE'] -gt $medium -and [double](Entry 'Pocket LCD').Get('font').Get('size').Text -eq $effect.Read()['LCD_FONT_SIZE'])
        Check 'and back' ($effect.Read()['LCD_INVERT'] -eq 0 -and $off.IsChecked)
    }
    Check 'Terminal was told to reload' ((Text) -cmatch "$($effect.Id)\.HLSL" -or (El 'StatusText').Text -like 'Saved*')
    Click (El 'UndoBtn'); $main.Show($main.Profiles)
    Check 'values are saved when leaving the page' ([IO.File]::ReadAllText($effect.ShaderPath) -ceq $template)
    Pump 1700; $main.Show($page); Click (El 'WindowBtn'); Pump 1800
    Check 'opens a window' ([IO.File]::ReadAllText("$Root\wt.txt") -like '-w new new-tab -p "{*}"')
}
$w.Close()
Check 'closing normalizes the paths' ((Text) -cnotmatch '\.HLSL')

# --- Header drawing time (runs in the background while a slider moves)
foreach ($effect in $crt, $lcd) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    for ($i = 0; $i -lt 5; $i++) { [void]$effect.RenderHeader($effect.Defaults, @($effect.Name, 'Test'), 1415, 315, 2.5) }
    Write-Host "  info  $($effect.Name) header takes $([int]($sw.ElapsedMilliseconds / 5)) ms"
}

# Leave the state of version 1 for the test of the setup
Put $v1; [IO.Directory]::CreateDirectory((Split-Path $fragment)) | Out-Null; [IO.File]::WriteAllText($fragment, $v1fragment, $utf8)
[IO.File]::WriteAllText("$Root\original.json", $original, $utf8)
exit $script:failed
