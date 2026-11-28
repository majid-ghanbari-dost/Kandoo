<#
Kandoo Hub launcher (installer entry point).

The installer no longer guesses where data lives. It records the folder the owner chose in the
Setup wizard under HKLM\SOFTWARE\Kandoo\DataDirectory (written by the [Registry] section of
KandooHub.Installer.iss) and this launcher hands that same folder to the Hub, so the app, the
launcher and the installer cannot disagree about "where is my data".

Resolution order, first hit wins:
  1. -DataDirectory on the command line (support and tests)
  2. HKLM\SOFTWARE\Kandoo\DataDirectory (what the Setup wizard stored)
  3. %LOCALAPPDATA%\Kandoo (per-user default, resolved by Kandoo.Core.KandooDataPaths)

The containment rule (data may never sit inside the install folder, because uninstall removes the
install folder) lives in Kandoo.Core.KandooDataPaths and is NOT re-implemented here; the Hub helper
mode enforces it, so there is one definition instead of two that can drift apart.

First run writes FIRST-RUN.txt into the data folder with the real folders, the port, and the two
things an owner gets wrong: the database is not in Program Files, and backups are not a replacement
for a copy on another disk.
#>
param(
    [string]$DataDirectory = '',
    [string]$InstallDirectory = $PSScriptRoot,
    [switch]$ProvisionOnly
)

$ErrorActionPreference = 'Stop'

$registryKey = 'HKLM:\SOFTWARE\Kandoo'

function Get-StoredDataDirectory {
    try {
        $item = Get-ItemProperty -LiteralPath $registryKey -Name 'DataDirectory' -ErrorAction Stop
        return [string]$item.DataDirectory
    }
    catch {
        return ''
    }
}

$root = $DataDirectory
if ([string]::IsNullOrWhiteSpace($root)) { $root = Get-StoredDataDirectory }
if ([string]::IsNullOrWhiteSpace($root)) { $root = Join-Path $env:LOCALAPPDATA 'Kandoo' }

Write-Host "KANDOO_DATA_ROOT=$root"
Write-Host "KANDOO_INSTALL=$InstallDirectory"

# Provisioning runs through the Hub binary itself (Kandoo.Hub.exe --provision-data). Doing it in
# PowerShell would mean a second copy of the containment and folder rules; the Hub already links
# Kandoo.Core and is the single owner of that behaviour.
# The installer keeps each component in its own folder: the launcher lands in the install root and
# the Hub in <root>\hub. The fallback zip, by contrast, is flat. Both layouts are supported, and the
# order below is what the two shipping packages use.
$hubCandidates = @(
    (Join-Path $InstallDirectory 'hub\Kandoo.Hub.exe'),
    (Join-Path $InstallDirectory 'Kandoo.Hub.exe'),
    (Join-Path $PSScriptRoot 'hub\Kandoo.Hub.exe'),
    (Join-Path $PSScriptRoot 'Kandoo.Hub.exe')
)
$hub = $null
foreach ($candidate in $hubCandidates) {
    if (Test-Path -LiteralPath $candidate -PathType Leaf) { $hub = $candidate; break }
}
if (-not $hub) {
    throw "Kandoo.Hub.exe was not found. Looked in: $($hubCandidates -join '; ')"
}

& $hub --provision-data $root $InstallDirectory
if ($LASTEXITCODE -ne 0) {
    throw "Provisioning the Kandoo data folder failed (exit $LASTEXITCODE)."
}

if ($ProvisionOnly) {
    exit 0
}

$env:ConnectionStrings__HubSqlite = "Data Source=$(Join-Path $root 'hub.db');Pooling=False"
$env:Hub__LogDirectory = Join-Path $root 'logs'
$env:Hub__Backup__DirectoryPath = Join-Path $root 'backups'
$env:Hub__Capture__CaptureDirectory = Join-Path $root 'captures'

& $hub
exit $LASTEXITCODE
