param(
    [string]$OutDir = ".\out"
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $scriptDir "src"
$resolvedOut = if ([System.IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { [System.IO.Path]::GetFullPath((Join-Path $scriptDir $OutDir)) }

New-Item -ItemType Directory -Force -Path $resolvedOut | Out-Null

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$outExe = Join-Path $resolvedOut "HogWatch.exe"
$manifest = Join-Path $srcDir "app.manifest"
$iconPath = Join-Path $srcDir "HogWatch.ico"
$sources = @(
    (Join-Path $srcDir "AssemblyInfo.cs"),
    (Join-Path $srcDir "NativeMethods.cs"),
    (Join-Path $srcDir "Strings.cs"),
    (Join-Path $srcDir "Typography.cs"),
    (Join-Path $srcDir "Config.cs"),
    (Join-Path $srcDir "SystemMetrics.cs"),
    (Join-Path $srcDir "ThemePalette.cs"),
    (Join-Path $srcDir "TaskbarWidgetForm.cs"),
    (Join-Path $srcDir "DetailFlyoutForm.cs"),
    (Join-Path $srcDir "SettingsForm.cs"),
    (Join-Path $srcDir "AlertForm.cs"),
    (Join-Path $srcDir "SelfTest.cs"),
    (Join-Path $srcDir "Program.cs")
)

$argsList = @(
    "/nologo",
    "/utf8output",
    "/codepage:65001",
    "/optimize+",
    "/platform:x64",
    "/target:winexe",
    "/win32manifest:$manifest",
    "/win32icon:$iconPath",
    "/out:$outExe",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll"
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$item = Get-Item $outExe
Write-Output "Built successfully: $($item.Name) ($([math]::Round($item.Length / 1KB, 1)) KB)"
