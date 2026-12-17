<#
.SYNOPSIS
    Runs the local CI and publishes the setup program and the manual as a GitHub release.

.DESCRIPTION
    The version comes from build.ps1 (and App.Version in src\Program\App.cs).
    Needs the GitHub CLI and a clean, pushed main branch.

.PARAMETER Notes
    Text of the release.

.EXAMPLE
    ./release.ps1 -Notes "What is new"

.NOTES
    Terminal Effects, https://github.com/msto63/Terminal-Effects
    License: MIT, see LICENSE
#>
param([Parameter(Mandatory)][string]$Notes)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

# Only what is on GitHub is published
if ((git branch --show-current) -ne 'main') { throw 'Releases are made from main.' }
if (git status --porcelain) { throw 'There are uncommitted changes.' }
git fetch --quiet origin
if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'main is not in sync with GitHub.' }

# Builds the setup as well
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ci.ps1
if ($LASTEXITCODE -ne 0) { throw 'The local CI failed, nothing was published.' }

# The checksums are added to the notes, so that a download can be checked
$tag = 'v' + [regex]::Match((Get-Content -Raw .\build.ps1), "\`$version = '([\d.]+)'").Groups[1].Value
$files = Get-ChildItem .\dist\*-Setup.exe, .\dist\Manual.html
$sums = $files | ForEach-Object { "$((Get-FileHash $_.FullName).Hash.ToLower())  $($_.Name)" }
$text = Join-Path ([IO.Path]::GetTempPath()) "release-$tag.md"
$body = $Notes + "`n`nSHA-256:`n```````n" + ($sums -join "`n") + "`n```````n"
[IO.File]::WriteAllText($text, $body, (New-Object Text.UTF8Encoding($false)))
gh release create $tag $files.FullName --target (git rev-parse HEAD) --title "Terminal Effects $tag" --notes-file $text
$code = $LASTEXITCODE
Remove-Item $text
if ($code -ne 0) { throw 'Publishing failed.' }
