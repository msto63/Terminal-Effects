<#
.SYNOPSIS
    Local CI: builds everything, checks the documentation, compiles the shaders
    and tests the program and its setup. There is deliberately no CI on GitHub.

.DESCRIPTION
    The tests run in a temporary folder that stands in for the user profile, so
    your own Windows Terminal settings, fonts and programs are not touched.

.PARAMETER Screenshots
    Folder for screenshots of the windows (optional).

.EXAMPLE
    ./ci.ps1

.NOTES
    Terminal Effects, https://github.com/msto63/Terminal-Effects
    License: MIT, see LICENSE
#>
param([string]$Screenshots)
$ErrorActionPreference = 'Stop'
$failed = 0
# Prints the result of one check and counts the failed ones
function Check([string]$what, $ok, $detail) {
    if ($ok) { Write-Host "  ok    $what" } else { $script:failed++; Write-Host "  FAIL  $what  $detail" -ForegroundColor Red }
}

Write-Host '== Build'
& "$PSScriptRoot\build.ps1" | Out-Host
$version = [regex]::Match((Get-Content -Raw "$PSScriptRoot\build.ps1"), "\`$version = '([\d.]+)'").Groups[1].Value
$versions = @(Get-ChildItem "$PSScriptRoot\dist\*.exe" | ForEach-Object { $_.VersionInfo.FileVersion } | Select-Object -Unique)
Check 'same version everywhere' ($versions.Count -eq 1 -and $versions[0] -eq "$version.0") ($versions -join ', ')

Write-Host '== Documentation'
# Every source file begins with a header that names file, project and license
$sources = @(Get-Item "$PSScriptRoot\*.ps1", "$PSScriptRoot\tests\*.ps1", "$PSScriptRoot\tools\*.py", "$PSScriptRoot\manual\*.ps1", "$PSScriptRoot\manual\*.html", "$PSScriptRoot\shaders\*.hlsl", "$PSScriptRoot\src\*.manifest") +
           @(Get-ChildItem "$PSScriptRoot\src" -Recurse -Include *.cs, *.xaml)
$bad = $sources | Where-Object {
    $head = (Get-Content $_.FullName -TotalCount 40 -Encoding UTF8) -join "`n"
    -not ($head.Contains('github.com/msto63/Terminal-Effects') -and $head.Contains('License: MIT') -and ($_.Extension -in '.ps1', '.py' -or $head.Contains($_.Name)))
}
Check 'every source file has a header' (-not $bad) ($bad.Name -join ', ')
# The compiler checks the public members, this also the private ones
$bad = foreach ($f in $sources | Where-Object Extension -eq '.cs') {
    $lines = [IO.File]::ReadAllLines($f.FullName)
    for ($i = 1; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '^( {4}| {8}| {12})(public|private|protected|internal) ') { continue }
        $j = $i - 1
        while ($lines[$j].TrimStart().StartsWith('[')) { $j-- }
        if (-not $lines[$j].TrimStart().StartsWith('///')) { "$($f.Name):$($i + 1)" }
    }
}
Check 'every type and member is documented' (-not $bad) ($bad -join ', ')

Write-Host '== Shaders'
Add-Type -Namespace Ci -Name D3D -MemberDefinition @'
[DllImport("d3dcompiler_47.dll", CharSet = CharSet.Unicode)]
public static extern int D3DCompileFromFile(string file, IntPtr defines, IntPtr include,
    [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);
'@
foreach ($s in Get-ChildItem "$PSScriptRoot\shaders\*.hlsl") {
    foreach ($target in 'ps_4_0', 'ps_5_0') {
        $code = $errors = [IntPtr]::Zero
        $hr = [Ci.D3D]::D3DCompileFromFile($s.FullName, 0, 0, 'main', $target, 0x8000, 0, [ref]$code, [ref]$errors)
        Check "$($s.Name) $target" ($hr -eq 0) ('0x{0:X8}' -f $hr)
    }
}

$shots = if ($Screenshots) { @('-Shots', $Screenshots) } else { @() }
$root = Join-Path ([IO.Path]::GetTempPath()) ('wte-ci-' + [guid]::NewGuid().ToString('N'))
$env:WTE_TEST_ROOT = $root
try {
    Write-Host '== Program'
    New-Item -ItemType Directory $root | Out-Null
    powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "$PSScriptRoot\tests\test-app.ps1" -Root $root $shots | Out-Host
    $failed += $LASTEXITCODE

    Write-Host '== Setup'
    $app = 'Terminal Effects'
    $exe = "$root\Programs\$app\$app.exe"; $link = "$root\Programs\$app.lnk"
    $registry = 'HKCU:\Software\WTE_TEST'
    $file = "$root\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json"
    # Leftovers of the two programs of version 1
    foreach ($old in 'CRT Effect', 'LCD Effect') {
        New-Item -ItemType Directory "$root\Programs\$old" -Force | Out-Null
        'x' | Set-Content "$root\Programs\$old\$old.exe", "$root\Programs\$old.lnk"
        New-Item "$registry\WindowsTerminalEffects.$($old.Substring(0, 3))" -Force | Out-Null
    }
    $before = [IO.File]::ReadAllText($file)
    foreach ($i in 1, 2) {
        $p = Start-Process "$PSScriptRoot\dist\Terminal-Effects-Setup.exe" '/silent' -Wait -PassThru
        Check "install (run $i)" ($p.ExitCode -eq 0 -and (Test-Path $exe)) $p.ExitCode
    }
    Check 'installing does not change Terminal' ([IO.File]::ReadAllText($file) -ceq $before)
    Check 'start menu entry' (Test-Path $link)
    Check 'licenses are installed' ((Get-Content -Raw "$(Split-Path $exe)\Licenses.txt") -match 'VileR')
    Check 'manual is installed' ((Get-Content -Raw "$(Split-Path $exe)\Manual.html") -match "Manual for version $([regex]::Escape($version))\.")
    Check 'listed in installed apps' ((Get-ItemProperty "$registry\TerminalEffects").DisplayVersion -eq $version)
    Check 'replaces the programs of version 1' (-not (Get-ChildItem "$root\Programs" -Recurse | Where-Object Name -match '^(CRT|LCD) Effect') -and @(Get-ChildItem $registry).Count -eq 1)
    $p = Start-Process $exe '/all', 'lcd' -Wait -PassThru
    Check 'installed program works' ($p.ExitCode -eq 0 -and [IO.File]::ReadAllText($file).Contains('lcd.hlsl') -and -not [IO.File]::ReadAllText($file).Contains('crt.hlsl')) $p.ExitCode
    $p = Start-Process $exe '/uninstall', '/silent' -Wait -PassThru
    Check 'uninstall' ($p.ExitCode -eq 0 -and -not (Test-Path (Split-Path $exe)) -and -not (Test-Path $link) -and @(Get-ChildItem $registry).Count -eq 0) $p.ExitCode
    Check 'uninstall restores the settings' (([IO.File]::ReadAllText($file) -replace '\s') -ceq ([IO.File]::ReadAllText("$root\original.json") -replace '\s')) ([IO.File]::ReadAllText($file))
} finally {
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item 'HKCU:\Software\WTE_TEST' -Recurse -Force -ErrorAction SilentlyContinue
    $env:WTE_TEST_ROOT = $null
}

if ($failed) { Write-Host "`n$failed check(s) failed." -ForegroundColor Red; exit 1 }
Write-Host "`nAll checks passed." -ForegroundColor Green
