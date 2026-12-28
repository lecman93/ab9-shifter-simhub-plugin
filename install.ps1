<#
.SYNOPSIS
    Builds AB9 Active Shifter, optionally builds/installs AB9 Overlay, and installs
    the selected DLL(s) into SimHub.

.DESCRIPTION
    SimHub locks plugin DLLs while it is running and its install folder may require
    administrator rights. This script optionally builds the overlay project found
    in the repository's "AB9 Overlay" folder, stops SimHub, copies the main plugin
    and (if selected) the overlay DLL into the SimHub installation folder, then
    optionally restarts SimHub.

    The overlay project is built only when the user chooses to install it.
    If no overlay project is found, the script looks for an already-built DLL.

.EXAMPLE
    .\install.ps1
    .\install.ps1 -SkipBuild -NoRestart
    .\install.ps1 -SimHubDir 'D:\SimHub\'
#>
[CmdletBinding()]
param(
    [string]$SimHubDir = 'C:\Program Files (x86)\SimHub\',
    [string]$Configuration = 'Release',
    [switch]$SkipBuild,
    [switch]$NoRestart
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Definition
$project = Join-Path $root 'src\AB9ActiveShifter\AB9ActiveShifter.csproj'
$outputDir = Join-Path $root "src\AB9ActiveShifter\bin\$Configuration"
$dllName = 'AB9ActiveShifter.dll'
$pdbName = 'AB9ActiveShifter.pdb'
$overlayDir = Join-Path $root 'AB9 Overlay'

function Get-OverlayDll {
    param(
        [Parameter(Mandatory = $true)][string]$OverlayRoot,
        [Parameter(Mandatory = $true)][string]$BuildConfiguration
    )

    if (-not (Test-Path -LiteralPath $OverlayRoot -PathType Container)) {
        throw "Overlay folder not found: $OverlayRoot"
    }

    # Prefer building the overlay from its project, if one is present.
    $projects = @(Get-ChildItem -LiteralPath $OverlayRoot -Filter '*.csproj' -File -Recurse |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })

    if ($projects.Count -gt 1) {
        $projectList = ($projects | ForEach-Object { " - $($_.FullName)" }) -join "`n"
        throw "More than one overlay project was found. Please keep only one project in '$OverlayRoot' or adapt the installer:`n$projectList"
    }

    if ($projects.Count -eq 1) {
        $overlayProject = $projects[0]
        Write-Host "Building overlay project: $($overlayProject.Name)" -ForegroundColor Cyan
        & dotnet build $overlayProject.FullName -c $BuildConfiguration -v minimal
        if ($LASTEXITCODE -ne 0) {
            throw "Overlay build failed with exit code $LASTEXITCODE."
        }

        # Read AssemblyName when explicitly set; otherwise use the project filename.
        $assemblyName = [IO.Path]::GetFileNameWithoutExtension($overlayProject.Name)
        try {
            [xml]$projectXml = Get-Content -LiteralPath $overlayProject.FullName -Raw
            $assemblyNode = $projectXml.SelectSingleNode("//*[local-name()='AssemblyName']")
            if ($null -ne $assemblyNode -and -not [string]::IsNullOrWhiteSpace($assemblyNode.InnerText)) {
                $assemblyName = $assemblyNode.InnerText.Trim()
            }
        }
        catch {
            Write-Warning "Could not read AssemblyName from overlay project; using '$assemblyName'."
        }

        $expectedDll = "$assemblyName.dll"
        $builtDlls = @(Get-ChildItem -LiteralPath $OverlayRoot -Filter $expectedDll -File -Recurse |
            Where-Object { $_.FullName -match "[\\/]bin[\\/]$([regex]::Escape($BuildConfiguration))[\\/]" -and $_.FullName -notmatch '[\\/]ref[\\/]' })

        if ($builtDlls.Count -eq 0) {
            throw "Overlay build completed, but '$expectedDll' was not found under a bin\$BuildConfiguration folder in '$OverlayRoot'."
        }

        # If multi-targeting produced more than one output, choose the most recently built.
        return ($builtDlls | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1).FullName
    }

    # No project file: accept an already-built overlay DLL, excluding dependency and reference folders.
    $candidates = @(Get-ChildItem -LiteralPath $OverlayRoot -Filter '*.dll' -File -Recurse |
        Where-Object {
            $_.FullName -notmatch '[\\/](obj|ref|refint|runtimes|packages)[\\/]' -and
            $_.Name -notmatch '^(SimHub|Newtonsoft\.Json|System\.|Microsoft\.)'
        })

    if ($candidates.Count -eq 0) {
        throw "No overlay project (.csproj) or built DLL was found in '$OverlayRoot'."
    }
    if ($candidates.Count -gt 1) {
        $candidateList = ($candidates | ForEach-Object { " - $($_.FullName)" }) -join "`n"
        throw "Several DLLs were found in '$OverlayRoot' and no project file identifies the main assembly. Keep only the overlay DLL or add its project file:`n$candidateList"
    }

    return $candidates[0].FullName
}

if (-not (Test-Path -LiteralPath $SimHubDir -PathType Container)) {
    throw "SimHub folder not found: $SimHubDir. Pass -SimHubDir with the correct path."
}

if (-not $SkipBuild) {
    Write-Host "Building AB9 Active Shifter ($Configuration)..." -ForegroundColor Cyan
    & dotnet build $project -c $Configuration -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Main plugin build failed with exit code $LASTEXITCODE." }
}

$dllPath = Join-Path $outputDir $dllName
if (-not (Test-Path -LiteralPath $dllPath -PathType Leaf)) {
    throw "Main plugin build output not found: $dllPath"
}

# Ask whether the companion profile-change overlay should also be installed.
$installOverlay = $false
$overlayDllPath = $null
if (Test-Path -LiteralPath $overlayDir -PathType Container) {
    Write-Host ''
    Write-Host 'Optional component found: AB9 Overlay' -ForegroundColor Cyan
    Write-Host 'This companion DLL displays the gearbox profile change (for example H-pattern / sequential).' -ForegroundColor Gray
    do {
        $answer = Read-Host 'Do you also want to build/install AB9 Overlay? [Y] Yes / [N] No'
    } while ($answer -notmatch '^(?i:y|yes|o|oui|n|no|non)$')

    if ($answer -match '^(?i:y|yes|o|oui)$') {
        $overlayDllPath = Get-OverlayDll -OverlayRoot $overlayDir -BuildConfiguration $Configuration
        $installOverlay = $true
        Write-Host "Overlay DLL selected: $overlayDllPath" -ForegroundColor Green
    }
    else {
        Write-Host 'AB9 Overlay will not be installed. The existing overlay installation, if any, will be left untouched.' -ForegroundColor Yellow
    }
}
else {
    Write-Host "AB9 Overlay folder not found; installing the main plugin only." -ForegroundColor Yellow
}

# Stop SimHub before copying any plugin DLLs.
$simhub = Get-Process -Name 'SimHubWPF' -ErrorAction SilentlyContinue
$wasRunning = $null -ne $simhub
if ($wasRunning) {
    Write-Host 'Stopping SimHub (it locks plugin DLLs)...' -ForegroundColor Yellow
    $simhub | Stop-Process
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Process -Name 'SimHubWPF' -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 250
    }
    if (Get-Process -Name 'SimHubWPF' -ErrorAction SilentlyContinue) {
        throw 'SimHub did not exit; close it manually and re-run.'
    }
}

$files = @($dllPath)
$pdbPath = Join-Path $outputDir $pdbName
if (Test-Path -LiteralPath $pdbPath -PathType Leaf) { $files += $pdbPath }

if ($installOverlay) {
    $files += $overlayDllPath
    $overlayPdbPath = [IO.Path]::ChangeExtension($overlayDllPath, '.pdb')
    if (Test-Path -LiteralPath $overlayPdbPath -PathType Leaf) { $files += $overlayPdbPath }
}

Write-Host "Copying selected DLL(s) to $SimHubDir ..." -ForegroundColor Cyan
try {
    Copy-Item -Path $files -Destination $SimHubDir -Force -ErrorAction Stop
    Write-Host 'Copied without elevation.' -ForegroundColor Green
}
catch [System.UnauthorizedAccessException] {
    Write-Host 'Needs administrator rights; requesting elevation...' -ForegroundColor Yellow
    $quotedFiles = ($files | ForEach-Object { "'$_'" }) -join ','
    $escapedDestination = $SimHubDir.Replace("'", "''")
    $command = "Copy-Item -Path @($quotedFiles) -Destination '$escapedDestination' -Force -ErrorAction Stop"
    $encodedCommand = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $process = Start-Process powershell.exe -Verb RunAs -Wait -PassThru `
        -ArgumentList '-NoProfile', '-NonInteractive', '-EncodedCommand', $encodedCommand
    if ($process.ExitCode -ne 0) { throw "Elevated copy failed with exit code $($process.ExitCode)." }
    Write-Host 'Copied with elevation.' -ForegroundColor Green
}

if ($wasRunning -and -not $NoRestart) {
    $exe = Join-Path $SimHubDir 'SimHubWPF.exe'
    if (Test-Path -LiteralPath $exe -PathType Leaf) {
        Write-Host 'Restarting SimHub...' -ForegroundColor Cyan
        Start-Process $exe
    }
}

Write-Host ''
Write-Host 'Installation complete.' -ForegroundColor Green
Write-Host 'In SimHub: Settings -> Plugins -> enable "AB9 Active Shifter".' -ForegroundColor Green
if ($installOverlay) {
    Write-Host 'AB9 Overlay was installed. Enable/configure it according to its own SimHub settings, if applicable.' -ForegroundColor Green
}
else {
    Write-Host 'AB9 Overlay was skipped; any previously installed overlay DLL was left untouched.' -ForegroundColor Yellow
}
Write-Host 'First run only: SimHub may ask whether to trust the new plugin.' -ForegroundColor Green
