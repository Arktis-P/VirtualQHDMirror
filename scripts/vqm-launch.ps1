param(
    [Parameter(Mandatory=$true)][ValidateSet('build','run','legacy')][string]$Action,
    [ValidateSet('qa','release')][string]$Mode = 'qa'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'versions.json') -Raw | ConvertFrom-Json
$version = [string]$config.developmentVersion
$legacy = [string]$config.legacyVersion
$runtime = [string]$config.runtime
if ($version -notmatch '^\d+\.\d+\.\d+$' -or $legacy -notmatch '^\d+\.\d+(\.\d+)?$' -or $runtime -notin @('win-x64','win-arm64')) { throw 'Invalid version configuration.' }

if ($Action -eq 'build') {
    if (Get-Process -Name VirtualQHDMirror,VirtualQHDMirror.Session -ErrorAction SilentlyContinue) { throw 'Stop the existing VQM setup and mirror session before building.' }
    if ($Mode -eq 'release') {
        $releaseScript = Join-Path $PSScriptRoot 'build-release.ps1'
        $tokens = $null
        $parseErrors = $null
        [void][System.Management.Automation.Language.Parser]::ParseFile($releaseScript, [ref]$tokens, [ref]$parseErrors)
        if ($parseErrors.Count -gt 0) {
            throw ("Release script syntax check failed before build: " + (($parseErrors | ForEach-Object { "line $($_.Extent.StartLineNumber): $($_.Message)" }) -join '; '))
        }
        & $releaseScript -Version $version -Runtime $runtime
    } else {
        $stamp = Join-Path $root 'artifacts\qa-build-version.txt'
        if (Test-Path -LiteralPath $stamp) { Remove-Item -LiteralPath $stamp -Force }
        & dotnet build (Join-Path $root 'VirtualQHDMirror.sln') -c Debug "-p:Version=$version" --nologo
        if ($LASTEXITCODE -ne 0) { throw "Debug build failed: $LASTEXITCODE" }
        New-Item -ItemType Directory -Path (Split-Path -Parent $stamp) -Force | Out-Null
        Set-Content -LiteralPath $stamp -Value $version -Encoding Ascii
    }
    Write-Host "[READY] v$version $Mode build. Use run.cmd with the same mode."
    exit 0
}

if (Get-Process -Name VirtualQHDMirror,VirtualQHDMirror.Session -ErrorAction SilentlyContinue) { throw 'Stop the existing VQM setup and mirror session before switching builds.' }
if ($Action -eq 'legacy' -or $Mode -eq 'release') {
    $selectedVersion = if ($Action -eq 'legacy') { $legacy } else { $version }
    $dir = Join-Path $root ("artifacts\release\v$selectedVersion\$runtime")
    $app = Join-Path $dir 'VirtualQHDMirror.exe'
    $session = Join-Path $dir 'VirtualQHDMirror.Session.exe'
    $helper = Join-Path $dir 'VirtualQHDMirror.ElevatedHelper.exe'
    # Prevent the setup process from preferring current Debug sidecars.
    Remove-Item Env:VQM_REPO_ROOT,Env:VQM_BUILD_CONFIGURATION -ErrorAction SilentlyContinue
    if ($Action -eq 'legacy' -and (-not ((Test-Path $app) -and (Test-Path $session) -and (Test-Path $helper)))) {
        throw "Legacy package absent: $dir. Extract the matching published ZIP from https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/$($config.legacyReleaseTag) into that folder. Never rebuild legacy from current sources."
    }
} else {
    $stamp = Join-Path $root 'artifacts\qa-build-version.txt'
    if (-not (Test-Path -LiteralPath $stamp) -or (Get-Content -LiteralPath $stamp -Raw).Trim() -ne $version) {
        throw "No explicit QA build recorded for v$version. Run build.cmd once when ready."
    }
    $env:VQM_REPO_ROOT = $root
    $env:VQM_BUILD_CONFIGURATION = 'Debug'
    $app = Join-Path $root 'src\VirtualQHDMirror.App\bin\Debug\net8.0-windows\VirtualQHDMirror.exe'
    $session = Join-Path $root 'src\VirtualQHDMirror.Session\bin\Debug\net8.0-windows\VirtualQHDMirror.Session.exe'
    $helper = Join-Path $root 'src\VirtualQHDMirror.ElevatedHelper\bin\Debug\net8.0-windows\VirtualQHDMirror.ElevatedHelper.exe'
}
foreach ($file in @($app,$session,$helper)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Matching executable missing: $file. No automatic build started." }
}
Start-Process -FilePath $app -WorkingDirectory (Split-Path -Parent $app)
