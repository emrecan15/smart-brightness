# Run with PowerShell 7 from a Windows x64 build machine.
param([string]$Compiler, [string]$ExpectedTag)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'SmartBrightness/SmartBrightness.csproj'
$version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
if ($ExpectedTag -and $ExpectedTag -ne "v$version") { throw "Expected tag v$version" }
if (!$Compiler) {
    $Compiler = @(
        "$root\artifacts\Inno\ISCC.exe"
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
}
if (!$Compiler) { throw 'Install Inno Setup 6 or pass -Compiler path-to-ISCC.exe' }

$stage = Join-Path $root "artifacts/build-$([guid]::NewGuid())/SmartBrightness"
$out = Join-Path $root "artifacts/release/$version"
[void][IO.Directory]::CreateDirectory($out)
dotnet publish $project -c Release -r win-x64 --self-contained true -o $stage `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false `
    -p:DebugType=None -p:DebugSymbols=false -p:UseSharedCompilation=false -warnaserror
if ($LASTEXITCODE) { throw 'Publish failed' }
if (@(Get-ChildItem $stage -Force).Count -ne 1 -or !(Test-Path "$stage/SmartBrightness.exe")) {
    throw 'Unexpected files in self-contained output'
}
if ((Get-Item "$stage/SmartBrightness.exe").VersionInfo.ProductVersion -ne $version) {
    throw 'Executable and release versions differ'
}
Copy-Item -LiteralPath "$root/LICENSE" -Destination "$stage/LICENSE.txt"
$zip = Join-Path $out "SmartBrightness-Portable-$version-x64.zip"
$setup = Join-Path $out "SmartBrightness-Setup-$version-x64.exe"
Compress-Archive -LiteralPath $stage -DestinationPath $zip -Force
& $Compiler /Qp "/DPayloadDir=$stage" "/DReleaseVersion=$version" "/O$out" "$root/installer/SmartBrightness.iss"
if ($LASTEXITCODE -or !(Test-Path -LiteralPath $setup)) { throw 'Installer build failed' }
Get-FileHash -LiteralPath $setup,$zip -Algorithm SHA256 | ForEach-Object {
    "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))"
} | Set-Content -Encoding ascii "$out/SHA256SUMS.txt"
Get-ChildItem -LiteralPath $out | Select-Object Name, Length
