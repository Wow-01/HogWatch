param(
    [Parameter(Mandatory)]
    [ValidatePattern('^(dev|v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z]+([.-][0-9A-Za-z]+)*)?)$')]
    [string]$Tag,
    [string]$OutDir = ".\dist"
)

$ErrorActionPreference = "Stop"
$resolvedOut = if ([System.IO.Path]::IsPathRooted($OutDir)) {
    $OutDir
} else {
    [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot $OutDir))
}
$exe = Get-Item -LiteralPath (Join-Path $resolvedOut "HogWatch.exe")
if ($Tag -ne 'dev') {
    $tagVersion = $Tag.Substring(1).Split('-')[0]
    $fileVersion = $exe.VersionInfo.FileVersion
    $expectedVersion = "$tagVersion.0"
    if ($fileVersion -ne $expectedVersion) {
        throw "Release tag $Tag does not match executable version $fileVersion"
    }
}

$zipName = "HogWatch-$Tag-win-x64.zip"
$zipPath = Join-Path $resolvedOut $zipName
$zipTemp = Join-Path $resolvedOut ("HogWatch-package-" + [Guid]::NewGuid().ToString("N") + ".tmp")
$docs = @(
    "LICENSE",
    "README.md",
    "README.en.md",
    "SECURITY.md",
    "CHANGELOG.md",
    "docs/images/skin-bento.png",
    "docs/images/skin-fluent2.png",
    "docs/images/skin-swiss.png"
)

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
    $zip = [System.IO.Compression.ZipFile]::Open($zipTemp, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $exe.FullName, "HogWatch.exe") | Out-Null
        foreach ($file in $docs) {
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, (Join-Path $PSScriptRoot $file), $file
            ) | Out-Null
        }
    } finally {
        $zip.Dispose()
    }
    Move-Item -LiteralPath $zipTemp -Destination $zipPath -Force
} finally {
    if (Test-Path -LiteralPath $zipTemp) { Remove-Item -LiteralPath $zipTemp -Force }
}

$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$exeHash = (Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
# Use LF so the manifest is directly consumable by sha256sum on the publish runner.
$sums = "$zipHash  $zipName`n$exeHash  HogWatch.exe`n"
[System.IO.File]::WriteAllText((Join-Path $resolvedOut "SHA256SUMS.txt"), $sums, [System.Text.Encoding]::ASCII)
Write-Output "Packaged $zipName"
