<#
.SYNOPSIS
    Builds the program, its manual and its setup into dist\.

.DESCRIPTION
    Uses the C# compiler that ships with the .NET Framework 4.8, i.e. with
    Windows 10 and 11. Nothing has to be installed.

.EXAMPLE
    ./build.ps1

.NOTES
    Terminal Effects, https://github.com/msto63/Terminal-Effects
    License: MIT, see LICENSE
#>
$ErrorActionPreference = 'Stop'

$version = '0.9.1'
$fx  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
$src = Join-Path $PSScriptRoot 'src'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
Remove-Item "$dist\*.exe", "$dist\*.html"

$references = @('WPF\PresentationFramework.dll', 'WPF\PresentationCore.dll', 'WPF\WindowsBase.dll', 'System.Xaml.dll',
                'System.Web.Extensions.dll', 'System.Drawing.dll', 'System.Core.dll', 'System.dll') |
    ForEach-Object { '/reference:' + (Join-Path $fx $_) }

# Compiles one program. The compiler also checks the documentation: a public member without a comment is an error
function Invoke-Compiler([string]$out, [string]$icon, [string[]]$sources, [string[]]$resources) {
    $arguments = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001', '/warn:4',
                   "/doc:$dist\documentation.xml", '/warnaserror+:1570,1571,1572,1573,1574,1587,1591',
                   "/out:$out", "/win32icon:$icon", "/win32manifest:$src\app.manifest") + $references + $resources + $sources
    & $csc $arguments
    if ($LASTEXITCODE -ne 0) { throw "Compiling $out failed." }
}

# The program, with everything it needs as embedded resources
$exe = Join-Path $dist 'Terminal Effects.exe'
$files = Get-ChildItem "$src\Program\*.xaml", "$PSScriptRoot\shaders\*.hlsl", "$PSScriptRoot\fonts\*.ttf", "$PSScriptRoot\fonts\*.txt"
$resources = @($files | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
# The licenses accompany every copy of the program, because it contains the fonts and the shader
$licenses = Join-Path $dist 'licenses.txt'
$text = ('LICENSE', 'fonts\NOTICE.txt', 'fonts\LICENSE-CC-BY-SA-4.0.txt' |
    ForEach-Object { [IO.File]::ReadAllText("$PSScriptRoot\$_").Trim() }) -join "`n`n`n$('=' * 80)`n`n`n"
[IO.File]::WriteAllText($licenses, $text.Replace("`r", '').Replace("`n", "`r`n"), (New-Object Text.UTF8Encoding($true)))
$resources += "/resource:$licenses,licenses.txt"
Invoke-Compiler $exe "$src\app.ico" (Get-ChildItem "$src\Program\*.cs" | ForEach-Object FullName) $resources

# The manual asks the finished program for its settings, displays and themes, so it is always up to date
$manual = Join-Path $dist 'Manual.html'
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "$PSScriptRoot\manual\build-manual.ps1" -Program $exe -Version $version -Out $manual
if ($LASTEXITCODE -ne 0) { throw 'Building the manual failed.' }

# The setup, which contains the finished program
$info = Join-Path $dist 'version.txt'
[IO.File]::WriteAllText($info, $version)
Invoke-Compiler (Join-Path $dist 'Terminal-Effects-Setup.exe') "$src\app.ico" `
    @("$src\Setup\Setup.cs", "$src\Program\Installer.cs", "$src\Program\Terminal.cs", "$src\Program\JsonText.cs") `
    @("/resource:$exe,program.exe", "/resource:$info,version.txt", "/resource:$licenses,licenses.txt", "/resource:$manual,manual.html")
Remove-Item -LiteralPath $info, $licenses, "$dist\documentation.xml"
Get-ChildItem $dist -File | Select-Object Name, @{ n = 'KB'; e = { [math]::Round($_.Length / 1KB) } }
