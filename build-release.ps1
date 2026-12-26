<#
.SYNOPSIS
Builds the downloads of a release in dist: the installer, the portable zip, and SHA256SUMS.txt.

.DESCRIPTION
Both include .NET. The installer needs Inno Setup 6, for example from
winget install JRSoftware.InnoSetup

.PARAMETER Only
Builds just one of the two.
#>
param([ValidateSet('Installer', 'Portable')][string]$Only)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src\PaneKeys\PaneKeys.csproj'
$dist = Join-Path $PSScriptRoot 'dist'

function Get-ProjectProperty([string]$Name) {
    $value = (dotnet msbuild $project -p:Standalone=true "-getProperty:$Name" | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $value) { throw "Could not read $Name from the project." }
    $value
}

function Find-InnoSetup {
    $onPath = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    foreach ($root in "$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles) {
        $path = Join-Path $root 'Inno Setup 6\ISCC.exe'
        if (Test-Path $path) { return $path }
    }
    throw 'Inno Setup 6 was not found. Install it with: winget install JRSoftware.InnoSetup'
}

# The program with .NET inside and the license files. $Edition is an MSBuild property: Standalone or Portable.
function Publish-App([string]$Edition, [string]$Folder) {
    if (Test-Path $Folder) { Remove-Item $Folder -Recurse -Force }
    # Without the commit ID in the version, the tested files can be released after the final commit.
    dotnet publish $project -c Release "-p:$Edition=true" -p:DebugType=none -p:IncludeSourceRevisionInInformationalVersion=false -o $Folder | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

    Copy-Item (Join-Path $PSScriptRoot 'LICENSE') (Join-Path $Folder 'LICENSE.txt')

    # .NET is inside the exe, so its own license and notices have to come along.
    $licenses = Join-Path $Folder 'licenses'
    New-Item -ItemType Directory -Force $licenses | Out-Null
    foreach ($pack in 'Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App') {
        $root = Join-Path $packages "$($pack.ToLowerInvariant()).runtime.win-x64"
        $used = Get-ChildItem $root -Directory -ErrorAction SilentlyContinue |
            Where-Object Name -like '10.*' | Sort-Object { [version]($_.Name -replace '-.*') } | Select-Object -Last 1
        $files = @(if ($used) { Get-ChildItem $used.FullName -File | Where-Object Name -match '^(LICENSE|THIRD-PARTY-NOTICES)' })
        if (-not $files) { throw "Could not find the license files of $pack in $root." }
        foreach ($file in $files) {
            Copy-Item $file.FullName (Join-Path $licenses "$pack.$($file.BaseName).txt")
        }
    }
}

function Build-Portable {
    $folder = Join-Path $dist 'portable\PaneKeys'
    # A copy that was run from here keeps its settings here, and publishing empties the folder.
    $data = Join-Path $folder 'data'
    if (Test-Path $data) { throw "$data holds the settings of a portable copy. Move or delete it, then build again." }
    Publish-App Portable $folder
    @"
PaneKeys $version (portable)
Control your windows from the keyboard.

Start:   Run PaneKeys.exe. Close hides it in the tray. To quit, right-click the tray icon and choose Exit.
Move:    Settings are in the data folder here. Move or copy the whole PaneKeys folder to take them along.
Update:  Exit PaneKeys, then copy the new version's files over these. The data folder is not touched.
Remove:  Untick "Start with Windows" under Details, exit PaneKeys, and delete this folder.

Starting as administrator when you sign in needs the installed version.

https://github.com/BernEugen/PaneKeys
"@ | Set-Content (Join-Path $folder 'README.txt') -Encoding utf8

    $zip = Join-Path $dist "PaneKeys-Portable-$version.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path $folder -DestinationPath $zip
}

function Build-Installer {
    $inno = Find-InnoSetup
    $folder = Join-Path $dist 'installed'
    Publish-App Standalone $folder
    & $inno /Qp "/DAppVersion=$version" "/DSource=$folder" "/O$dist" (Join-Path $PSScriptRoot 'installer\PaneKeys.iss') | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup could not build the installer.' }
}

$version = Get-ProjectProperty Version
$packages = Get-ProjectProperty NuGetPackageRoot
if ($Only -ne 'Installer') { Build-Portable }
if ($Only -ne 'Portable') { Build-Installer }

$sums = foreach ($name in "PaneKeys-Setup-$version.exe", "PaneKeys-Portable-$version.zip") {
    $file = Join-Path $dist $name
    if (Test-Path $file) {
        Write-Host "$file  $([math]::Round((Get-Item $file).Length / 1MB, 1)) MB"
        "$((Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant())  $name"
    }
}
$sums | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
$sums | Write-Host
