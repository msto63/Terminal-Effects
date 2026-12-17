<#
.SYNOPSIS
    Creates the manual from manual.html. Started by build.ps1.

.DESCRIPTION
    Replaces the {{placeholders}} of the template. Settings, displays, fonts and
    themes come from the finished program, so that the manual always describes
    what the program really offers. Thanks, licenses and disclaimer come from the
    README, so that both say the same. Images and fonts are embedded: the result is
    a single file that works without an internet connection.

    Runs in Windows PowerShell, because the program needs the .NET Framework.

.PARAMETER Program
    The finished program. It is not started, only its classes are used.

.PARAMETER Version
    Version that the manual shows.

.PARAMETER Out
    The file to create.

.NOTES
    Terminal Effects, https://github.com/msto63/Terminal-Effects
    License: MIT, see LICENSE
#>
param([Parameter(Mandatory)][string]$Program, [Parameter(Mandatory)][string]$Version, [Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml

# Loaded from memory, so that the file is not locked
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Program))
function Get-ProgramType([string]$name) { $assembly.GetType("TerminalEffects.$name", $true) }
$effects = @{ crt = [Activator]::CreateInstance((Get-ProgramType 'CrtEffect')); lcd = [Activator]::CreateInstance((Get-ProgramType 'LcdEffect')) }

# Text for HTML
function ConvertTo-Html([string]$text) { [Net.WebUtility]::HtmlEncode($text) }

# A file as part of the page
function Get-DataUri([string]$file, [string]$type) {
    if (-not (Test-Path -LiteralPath $file)) { throw "The manual needs $file." }
    "data:$type;base64," + [Convert]::ToBase64String([IO.File]::ReadAllBytes($file))
}
function Get-Image([string]$name) { Get-DataUri "$PSScriptRoot\images\$name.webp" 'image/webp' }

# An example picture with a title and a line of text
function New-Figure([string]$image, [string]$title, [string]$text) {
    '<figure><img src="{0}" alt="{1}" loading="lazy"><figcaption><b>{1}</b> {2}</figcaption></figure>' -f (Get-Image $image), (ConvertTo-Html $title), (ConvertTo-Html $text)
}

# A row in a table of settings
function New-Row([string]$label, [string]$name, [string]$range, [string]$default, [string]$help) {
    "<tr><th scope=`"row`">$(ConvertTo-Html $label)<code>$name</code></th><td data-l=`"Range`">$range</td><td data-l=`"Default`">$default</td><td data-l=`"Effect`">$(ConvertTo-Html $help)</td></tr>"
}

# All settings of an effect, one table per card of the window
function Get-Settings($effect) {
    $html = foreach ($group in $effect.Params | Group-Object Group) {
        "<h4>$(ConvertTo-Html $group.Name)</h4><div class=`"scroll`"><table><thead><tr><th>Setting</th><th>Range</th><th>Default</th><th>Effect</th></tr></thead><tbody>"
        foreach ($p in $group.Group) {
            if ($p.Name -eq $effect.SizeParam -and $effect.FontParam) {
                New-Row 'Font' $effect.FontParam 'DOS fonts and installed monospaced fonts' 'As set in each profile' 'Font of all profiles with this effect'
            }
            $range = if ($p.Choices) { ($p.Choices | ForEach-Object { ConvertTo-Html $_ }) -join ', ' }
                     elseif ($p.Zero) { "$($p.Zero), or $($p.Format($p.Least)) to $($p.Format($p.Max))" }
                     else { "$($p.Format($p.Min)) to $($p.Format($p.Max))" }
            $default = if ($p.Choices) { $p.Choices[[int]$p.Default] } else { $p.Show($p.Default) }
            New-Row $p.Label $p.Name $range (ConvertTo-Html $default) $p.Help
            foreach ($c in $effect.Colors | Where-Object After -eq $p.Name) {
                $colors = for ($i = 0; $i -lt $c.Swatches.GetLength(0); $i++) { "<span class=`"dot`" style=`"--c:$($c.Swatches[$i, 0])`"></span>$(ConvertTo-Html $c.Swatches[$i, 1])" }
                New-Row $c.Label $c.Name (($colors -join '<br>') + '<br>or any other color') $c.Default $c.Help
            }
        }
        '</tbody></table></div>'
    }
    $html -join "`n"
}

# The built-in themes. The pictures are named by their position
function Get-Themes([string]$id, [string[]]$texts) {
    $themes = $effects[$id].Builtin
    if ($themes.Count -ne $texts.Count) { throw "The manual describes $($texts.Count) themes of the $id effect, the program has $($themes.Count)." }
    (0..($themes.Count - 1) | ForEach-Object { New-Figure "theme-$id-$_" $themes[$_].Name $texts[$_] }) -join "`n"
}

# The displays of the LCD with the device they imitate
function Get-Displays {
    ((Get-ProgramType 'LcdDisplay')::All | ForEach-Object { New-Figure "display-$($_.Name.ToLower().Replace(' ', '-'))" $_.Name "$($_.Help)." }) -join "`n"
}

# A section of the README, so that both always say the same. Knows the Markdown that the README uses:
# paragraphs, lists, ### headings, links, **bold**, *italic* and `code`. Links into the project point to GitHub
function Get-Readme([string]$title) {
    $readme = [IO.File]::ReadAllText("$PSScriptRoot\..\README.md").Replace("`r", '')
    $m = [regex]::Match($readme, "(?ms)^## [^\n]*?$([regex]::Escape($title))[ \t]*\n(.*?)(?=^## |\z)")
    if (-not $m.Success) { throw "The manual needs the section $title of the README." }
    $html = foreach ($block in [regex]::Split($m.Groups[1].Value.Trim(), '\n\s*\n')) {
        if ($block -match '^### (.*)') { "<h4>$(Format-Markdown $Matches[1])</h4>" }
        elseif ($block -match '^- ') {
            $items = [regex]::Split($block, '(?m)^- ') | Where-Object { $_.Trim() } | ForEach-Object { "<li>$(Format-Markdown $_)</li>" }
            "<ul>$($items -join '')</ul>"
        }
        else { "<p>$(Format-Markdown $block)</p>" }
    }
    $html -join "`n"
}
function Format-Markdown([string]$text) {
    $text = ConvertTo-Html ([regex]::Replace($text.Trim(), '\s*\n\s*', ' '))
    $text = [regex]::Replace($text, '\[([^\]]+)\]\(([^)]+)\)', [Text.RegularExpressions.MatchEvaluator] {
        param($m)
        $url = $m.Groups[2].Value
        if ($url -notmatch '^https?:') { $url = 'https://github.com/msto63/Terminal-Effects/blob/main/' + $url }
        '<a href="{0}">{1}</a>' -f $url, $m.Groups[1].Value
    })
    $text = [regex]::Replace($text, '\*\*(.+?)\*\*', '<b>$1</b>')
    $text = [regex]::Replace($text, '(?<![\w*])\*(?!\s)(.+?)\*(?!\w)', '<i>$1</i>')
    [regex]::Replace($text, '`([^`]+)`', '<code>$1</code>')
}

# The DOS fonts
function Get-DosFonts {
    ((Get-ProgramType 'DosFont')::All | ForEach-Object { "<li><b>$(ConvertTo-Html $_.Name)</b> $(ConvertTo-Html $_.Help)</li>" }) -join "`n"
}

$crtThemes = 'The look of the original shader: slight curvature, fine lines and a little glow.', 'For everyday work: bright, sharp, and you still notice the tube.',
             'An old, worn television set with a strong bulge.', 'The classic green phosphor (P1).', 'The warm amber phosphor (P3).', 'The antenna has come loose. Shows all kinds of interference.'
$lcdThemes = 'Gray-green glass and blue-black dots, measured on a photo of a Sharp pocket computer.', 'Neutral glass with black dots.', 'The STN displays of many portables.',
             'Lit from behind, like a pager.', 'White dots on blue, like the display of a measuring instrument.'

$html = [IO.File]::ReadAllText("$PSScriptRoot\manual.html")
$html = [regex]::Replace($html, '\{\{(\w+)(?::([^}]+))?\}\}', [Text.RegularExpressions.MatchEvaluator] {
    param($m)
    $value = $m.Groups[2].Value
    switch ($m.Groups[1].Value) {
        'version'  { $Version }
        'image'    { Get-Image $value }
        'font'     { Get-DataUri "$PSScriptRoot\..\fonts\$value" 'font/ttf' }
        'settings' { Get-Settings $effects[$value] }
        'themes'   { Get-Themes $value $(if ($value -eq 'crt') { $crtThemes } else { $lcdThemes }) }
        'displays' { Get-Displays }
        'dosfonts' { Get-DosFonts }
        'readme'   { Get-Readme $value }
        default    { throw "Unknown placeholder $($m.Value) in manual.html." }
    }
})
[IO.File]::WriteAllText($Out, $html, (New-Object Text.UTF8Encoding($false)))
