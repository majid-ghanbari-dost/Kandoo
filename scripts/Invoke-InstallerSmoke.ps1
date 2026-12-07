<#
Kandoo installer smoke test (CI, windows-latest). Layout v2 (C-95): NO separate launcher.

Installs the freshly built setup.exe silently and checks the result. It runs ALL checks even if one
fails, writes a per-check outcome file, emits ::error:: / ::warning:: annotations, and exits 1 at the end
if any HARD check failed.

Checks:
  install            silent install, exit code 0
  layout             hub\Kandoo.Hub.exe and app\Kandoo.App.exe exist, each folder has its own hostfxr.dll + coreclr.dll,
                     no exe in the install root, no leftover Kandoo.SetupLauncher.exe
  shortcuts          Start Menu shortcut "Kandoo" exists and its target file exists
  icon               M-015 §3 brand wiring: app\kandoo.ico is installed as a real .ico, the Start Menu
                     shortcut carries that icon (not the exe's default), and setup.exe itself embeds it
  arp-icon           DEF-07: the Add/Remove Programs entry exists and both DisplayIcon and
                     UninstallDisplayIcon point at an existing kandoo.ico (Control Panel / Settings -> Apps)
  app-selfcontained  app\Kandoo.App.runtimeconfig.json declares includedFrameworks (no machine .NET needed)
  first-run-selfcheck  app\Kandoo.App.exe --self-check <file>: the INSTALLED app resolves the installed Hub, starts it,
                     creates the owner session and writes KANDOO_SETUP_OK (catches path/layout/bootstrap bugs)
  hub-health         installed hub\Kandoo.Hub.exe answers GET /health with 200
  maui-app           (SOFT) installed app\Kandoo.App.exe stays alive for 15 s
  app-hub-lifecycle  M-025 item 3: the INSTALLED APP starts the Hub itself on ONE fixed port, the
                     saved URL is re-read, and the Hub answers /health again within 15 s after the
                     app is closed and reopened (the exact owner defect: dead/wrong port after a
                     restart). Prints the base URL of the run.
#>
param(
    [string]$SetupPath = 'packaging/HubPilot/Output/Kandoo-Setup-x64.exe',
    [string]$InstallDir = 'C:\KandooInstallTest',
    [string]$ArtifactDir = 'artifacts'
)

$ErrorActionPreference = 'Stop'

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$setup = if ([System.IO.Path]::IsPathRooted($SetupPath)) { $SetupPath } else { Join-Path $workspace $SetupPath }
$artifactDirFull = if ([System.IO.Path]::IsPathRooted($ArtifactDir)) { $ArtifactDir } else { Join-Path $workspace $ArtifactDir }
New-Item -ItemType Directory -Force -Path $artifactDirFull | Out-Null

# NOTE: a plain @() array is fixed-size and .Add() throws "Collection was of a fixed size".
$outcomes = [System.Collections.Generic.List[string]]::new()
$script:hardFailures = 0
$script:installed = $false

function Write-Outcome {
    param([string]$Name, [string]$Status, [string]$Detail)
    $line = "$Status $Name :: $Detail"
    $outcomes.Add($line)
    Write-Host "SMOKE_$Status $Name :: $Detail"
}

function Invoke-Check {
    param([string]$Name, [scriptblock]$Body, [switch]$Soft)
    try {
        $detail = & $Body
        Write-Outcome -Name $Name -Status 'PASS' -Detail ([string]$detail)
    }
    catch {
        $msg = ($_.Exception.Message -replace '[\r\n]+', ' ')
        if ($Soft) {
            Write-Host "::warning::SMOKE $Name (soft) $msg"
            Write-Outcome -Name $Name -Status 'WARN' -Detail $msg
        }
        else {
            Write-Host "::error::SMOKE $Name FAILED: $msg"
            Write-Outcome -Name $Name -Status 'FAIL' -Detail $msg
            $script:hardFailures++
        }
    }
}

function Start-Proc {
    # ProcessStartInfo is used instead of Start-Process so environment variables can be set per process.
    param(
        [string]$File,
        [string[]]$Arguments = @(),
        [string]$WorkDir = '',
        [hashtable]$EnvVars = @{}
    )
    $psi = [System.Diagnostics.ProcessStartInfo]::new($File)
    foreach ($a in $Arguments) { $psi.ArgumentList.Add($a) }
    if ($WorkDir) { $psi.WorkingDirectory = $WorkDir }
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    foreach ($k in $EnvVars.Keys) { $psi.Environment[[string]$k] = [string]$EnvVars[$k] }
    return [System.Diagnostics.Process]::Start($psi)
}

function Assert-Installed {
    if (-not $script:installed) { throw 'skipped because the install check failed' }
}

# 1. Silent install ------------------------------------------------------------------------------
Invoke-Check 'install' {
    if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw "setup.exe not found at $setup" }
    Remove-Item -Recurse -Force $InstallDir -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    $setupLog = Join-Path $InstallDir 'setup.log'
    $p = Start-Process -FilePath $setup -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/DIR=$InstallDir", "/LOG=$setupLog") -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "installer exit code $($p.ExitCode)" }
    $script:installed = $true
    'installer exit code 0'
}

# 2. Layout --------------------------------------------------------------------------------------
Invoke-Check 'layout' {
    Assert-Installed
    foreach ($f in @('hub\Kandoo.Hub.exe', 'hub\hostfxr.dll', 'hub\coreclr.dll', 'app\Kandoo.App.exe', 'app\hostfxr.dll', 'app\coreclr.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $InstallDir $f) -PathType Leaf)) { throw "MISSING $f" }
    }
    foreach ($f in @('Kandoo.Hub.exe', 'Kandoo.App.exe', 'Kandoo.SetupLauncher.exe')) {
        if (Test-Path -LiteralPath (Join-Path $InstallDir $f) -PathType Leaf) { throw "UNEXPECTED $f in the install root" }
    }
    $hubCoreclr = (Get-Item -LiteralPath (Join-Path $InstallDir 'hub\coreclr.dll')).VersionInfo.FileVersion
    $appCoreclr = (Get-Item -LiteralPath (Join-Path $InstallDir 'app\coreclr.dll')).VersionInfo.FileVersion
    "hub coreclr=$hubCoreclr, app coreclr=$appCoreclr, two separate runtimes"
}

# 3. Shortcuts must point at files that exist -------------------------------------------------------
Invoke-Check 'shortcuts' {
    Assert-Installed
    $lnk = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Kandoo\Kandoo.lnk'
    if (-not (Test-Path -LiteralPath $lnk -PathType Leaf)) { throw "Start Menu shortcut not found: $lnk" }
    $shell = New-Object -ComObject WScript.Shell
    $target = $shell.CreateShortcut($lnk).TargetPath
    if (-not $target) { throw 'shortcut has an empty target' }
    if (-not (Test-Path -LiteralPath $target -PathType Leaf)) { throw "shortcut target does not exist: $target" }
    "shortcut target = $target"
}

# 4. M-015 §3: the owner's brand icon must reach the installed shortcuts and the setup.exe ----------
# This is the check that would have caught the wiring being absent: before it, the installer compiled
# and installed fine while every shortcut (and setup.exe) showed Inno Setup's default icon.
Invoke-Check 'icon' {
    Assert-Installed

    # (a) The icon ships with the app. It is a real .ico (type 1 in the header), not an empty placeholder.
    $iconPath = Join-Path $InstallDir 'app\kandoo.ico'
    if (-not (Test-Path -LiteralPath $iconPath -PathType Leaf)) { throw "MISSING app\kandoo.ico (installer never staged the brand icon)" }
    $bytes = [System.IO.File]::ReadAllBytes($iconPath)
    if ($bytes.Length -lt 6 -or $bytes[0] -ne 0 -or $bytes[1] -ne 0 -or $bytes[2] -ne 1 -or $bytes[3] -ne 0) {
        throw "app\kandoo.ico is not an ICO file ($($bytes.Length) bytes)"
    }
    $imageCount = [int]$bytes[4] + ([int]$bytes[5] -shl 8)
    if ($imageCount -lt 1) { throw 'app\kandoo.ico contains no images' }

    # (b) The shortcut we just installed actually points at it. An empty IconLocation means Windows
    # falls back to the target exe/default icon, which is exactly the state this check exists to stop.
    $lnk = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Kandoo\Kandoo.lnk'
    if (-not (Test-Path -LiteralPath $lnk -PathType Leaf)) { throw "Start Menu shortcut not found: $lnk" }
    $shell = New-Object -ComObject WScript.Shell
    $iconLocation = $shell.CreateShortcut($lnk).IconLocation
    if ([string]::IsNullOrWhiteSpace($iconLocation)) { throw 'shortcut has no IconLocation (brand icon not wired into [Icons])' }
    $iconFile = ($iconLocation -replace ',\s*-?\d+\s*$', '').Trim('"')
    if ([System.IO.Path]::GetFileName($iconFile) -ne 'kandoo.ico') { throw "shortcut icon is '$iconFile', not the brand kandoo.ico" }
    if (-not (Test-Path -LiteralPath $iconFile -PathType Leaf)) { throw "shortcut icon file does not exist: $iconFile" }

    # (c) The compiled setup.exe itself carries the brand (SetupIconFile), so Explorer shows it too.
    # Advisory on purpose: iscc already fails the build when the .ico is missing or invalid, and a
    # System.Drawing quirk on a future runner must not turn a green main red over an icon read.
    $setupIconSummary = 'not read'
    try {
        Add-Type -AssemblyName System.Drawing
        $setupIcon = [System.Drawing.Icon]::ExtractAssociatedIcon($setup)
        if ($null -eq $setupIcon) {
            Write-Host "::warning::SMOKE icon (advisory) setup.exe has no icon resource; SetupIconFile may be missing"
            $setupIconSummary = 'absent'
        }
        else {
            $setupIconSummary = "$($setupIcon.Width)x$($setupIcon.Height)"
            $setupIcon.Dispose()
        }
    }
    catch {
        Write-Host "::warning::SMOKE icon (advisory) could not read setup.exe's icon: $(($_.Exception.Message -replace '[\r\n]+', ' '))"
    }

    "app icon $imageCount images ($($bytes.Length) bytes), shortcut icon = $iconFile, setup.exe icon $setupIconSummary"
}

# 5. DEF-07: the Control Panel / Settings -> Apps entry must show the Kandoo icon -----------------
# The uninstall entry ("اینستال" to the owner) had no icon at all, because no DisplayIcon value
# was ever written. This check reads the Add/Remove Programs key the installer just created and
# requires both values to exist and to point at a file that is really on disk: a stale path shows
# a blank icon in Control Panel, which is the exact symptom being fixed.
Invoke-Check 'arp-icon' {
    Assert-Installed

    # Inno Setup writes under HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\<AppId>.
    # A 32-bit installer on a 64-bit OS lands in the WOW6432Node view, and installing with /DIR
    # into a non-per-machine-user folder can leave the key in the 64-bit view, so all three
    # views are probed rather than assuming one. REGEDIT32/64 views are read through .NET's
    # RegistryKey.OpenBaseKey because PowerShell's Registry:: provider follows the process bitness.
    $appId = '{4F1C2A3E-8B6D-4E1F-9C2D-7A3B5E1D9F40}'
    $uninstallRoot = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall'
    $views = @(
        @{ Name = 'Default';    View = [Microsoft.Win32.RegistryView]::Default },
        @{ Name = 'Registry32'; View = [Microsoft.Win32.RegistryView]::Registry32 },
        @{ Name = 'Registry64'; View = [Microsoft.Win32.RegistryView]::Registry64 }
    )

    $found = $null
    $searched = [System.Collections.Generic.List[string]]::new()
    foreach ($view in $views) {
        $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine, $view.View)
        try {
            # Inno can write the key as <AppId> or, after an administrative/per-user install of
            # the same AppId, as <AppId>_is1. Accept the exact name first, then any _isN variant,
            # so the check asserts the icon rather than a particular Inno key-naming quirk.
            $keyName = $null
            $parentKey = $base.OpenSubKey($uninstallRoot)
            if ($null -ne $parentKey) {
                $candidates = @($parentKey.GetSubKeyNames() | Where-Object { $_ -eq $appId -or $_ -match "^$([regex]::Escape($appId))_is\d+$" })
                if ($candidates -contains $appId) { $keyName = $appId }
                elseif ($candidates.Count -gt 0) { $keyName = $candidates[0] }
                $parentKey.Close()
            }
            $key = if ($null -ne $keyName) { $base.OpenSubKey("$uninstallRoot\$keyName") } else { $null }
            if ($null -eq $key) {
                # Also list the AppName entries, so a failure says what IS installed instead of
                # only that the exact AppId was missing (AppId/AppName mismatch is a real defect).
                $names = @()
                $parent = $base.OpenSubKey($uninstallRoot)
                if ($null -ne $parent) {
                    foreach ($sub in @($parent.GetSubKeyNames())) {
                        if ($sub -match 'Kandoo') {
                            $appName = $parent.OpenSubKey($sub)
                            if ($null -ne $appName) { $names += "$sub=$($appName.GetValue('DisplayName'))" }
                        }
                    }
                    $parent.Close()
                }
                $searched.Add("$($view.Name): no key" + $(if ($names.Count) { " (Kandoo-ish keys: $($names -join ', '))" } else { '' }))
                continue
            }

            $displayIcon = [string]$key.GetValue('DisplayIcon')
            $uninstallIcon = [string]$key.GetValue('UninstallDisplayIcon')
            $displayName = [string]$key.GetValue('DisplayName')
            $key.Close()
            $searched.Add("$($view.Name): DisplayIcon='$displayIcon' UninstallDisplayIcon='$uninstallIcon'")
            $found = [pscustomobject]@{
                View             = $view.Name
                DisplayName      = $displayName
                DisplayIcon      = $displayIcon
                UninstallDisplayIcon = $uninstallIcon
            }
            break
        }
        finally {
            $base.Close()
        }
    }

    if ($null -eq $found) {
        throw "no Add/Remove Programs key for $appId | " + ($searched -join ' | ')
    }

    # Both values must be present: Inno writes DisplayIcon and UninstallDisplayIcon, and a
    # regression that sets only one would still leave an entry somewhere without the brand mark.
    foreach ($value in @(@{ Name = 'DisplayIcon'; Value = $found.DisplayIcon },
                         @{ Name = 'UninstallDisplayIcon'; Value = $found.UninstallDisplayIcon })) {
        if ([string]::IsNullOrWhiteSpace($value.Value)) {
            throw "$($value.Name) is missing in the ARP entry ($($found.View) view, DisplayName='$($found.DisplayName)') | " + ($searched -join ' | ')
        }

        # Strip an optional ",<index>" suffix and the quotes Inno may add around a spaced path.
        $path = ($value.Value -replace ',\s*-?\d+\s*$', '').Trim().Trim('"')
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "$($value.Name) points at a file that does not exist: '$path'"
        }
        if ([System.IO.Path]::GetFileName($path) -ne 'kandoo.ico') {
            throw "$($value.Name) points at '$path', not the brand kandoo.ico"
        }
    }

    $finalPath = ($found.DisplayIcon -replace ',\s*-?\d+\s*$', '').Trim().Trim('"')
    "ARP entry '$($found.DisplayName)' ($($found.View) view): DisplayIcon and UninstallDisplayIcon -> $finalPath"
}

# 6. The MAUI app must not need a machine-wide .NET -------------------------------------------------
Invoke-Check 'app-selfcontained' {
    Assert-Installed
    $rc = Join-Path $InstallDir 'app\Kandoo.App.runtimeconfig.json'
    if (-not (Test-Path -LiteralPath $rc -PathType Leaf)) { throw 'MISSING app\Kandoo.App.runtimeconfig.json' }
    if ((Get-Content -LiteralPath $rc -Raw) -notmatch 'includedFrameworks') { throw 'app runtimeconfig has no includedFrameworks (not self-contained)' }
    'app runtimeconfig declares includedFrameworks'
}

# 7. First-run flow of the INSTALLED app (headless self-check) ---------------------------------------
Invoke-Check 'first-run-selfcheck' {
    Assert-Installed
    $appDir = Join-Path $InstallDir 'app'
    $resultFile = Join-Path $InstallDir 'selfcheck.txt'
    Remove-Item -LiteralPath $resultFile -ErrorAction SilentlyContinue
    $p = Start-Proc -File (Join-Path $appDir 'Kandoo.App.exe') -Arguments @('--self-check', $resultFile) -WorkDir $appDir
    try {
        if (-not $p.WaitForExit(120000)) {
            try { $p.Kill($true) } catch { }
            throw 'app --self-check did not exit within 120 s'
        }
        $code = $p.ExitCode
        $line = if (Test-Path -LiteralPath $resultFile -PathType Leaf) { (Get-Content -LiteralPath $resultFile -TotalCount 1) } else { '(no result file written)' }
        Copy-Item -LiteralPath $resultFile -Destination (Join-Path $artifactDirFull 'selfcheck.txt') -Force -ErrorAction SilentlyContinue
        if ($code -ne 0) { throw "app --self-check exit code $code; result: $line" }
        if ($line -notmatch '^KANDOO_SETUP_OK') { throw "unexpected self-check output: $line" }
        $line
    }
    finally {
        # The self-check must stop the Hub it started; make sure nothing is left behind for the next check.
        Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill($true) } catch { } }
    }
}

# 8. Hub from the INSTALLED folder -----------------------------------------------------------------
Invoke-Check 'hub-health' {
    Assert-Installed
    $hubDir = Join-Path $InstallDir 'hub'
    $guid = [guid]::NewGuid().ToString()
    $p = Start-Proc -File (Join-Path $hubDir 'Kandoo.Hub.exe') -WorkDir $hubDir -EnvVars @{ 'ASPNETCORE_URLS' = 'http://localhost:5000'; 'Hub__OwnerBootstrapProof' = $guid }
    try {
        $ok = $false
        $last = ''
        $i = 0
        for ($i = 1; $i -le 40; $i++) {
            Start-Sleep -Seconds 1
            if ($p.HasExited) { throw "hub exited early with code $($p.ExitCode)" }
            try {
                $r = Invoke-WebRequest -Uri 'http://localhost:5000/health' -UseBasicParsing -TimeoutSec 2
                if ($r.StatusCode -eq 200) { $ok = $true; break }
            }
            catch { $last = $_.Exception.Message }
        }
        if (-not $ok) { throw "hub /health did not return 200 within 40 s (last error: $last)" }
        "GET /health = 200 after $i s"
    }
    finally {
        if ($p -and -not $p.HasExited) { try { $p.Kill($true); [void]$p.WaitForExit(5000) } catch { } }
    }
}

# 9. MAUI app (SOFT: reported as a warning, does not fail the job) ----------------------------------
Invoke-Check 'maui-app' -Soft {
    Assert-Installed
    $appDir = Join-Path $InstallDir 'app'
    $p = Start-Proc -File (Join-Path $appDir 'Kandoo.App.exe') -WorkDir $appDir
    try {
        Start-Sleep -Seconds 15
        if ($p.HasExited) { throw "app exited within 15 s with code $($p.ExitCode)" }
        'app still running after 15 s'
    }
    finally {
        if ($p -and -not $p.HasExited) { try { $p.Kill($true); [void]$p.WaitForExit(5000) } catch { } }
    }
}

# 10. M-025 item 3: the app owns the Hub lifecycle -------------------------------------------------
# Before M-025 only the setup wizard and --self-check ever started a Hub, so after a close/reopen
# the saved URL pointed at a stopped process ("actively refused it (localhost:49545)"). This check
# is the regression gate: the app must start the Hub by itself, on one fixed port, and the Hub must
# answer again after the app is closed and reopened.
Invoke-Check 'app-hub-lifecycle' {
    Assert-Installed
    $appDir = Join-Path $InstallDir 'app'
    $appExe = Join-Path $appDir 'Kandoo.App.exe'
    $localAppData = if ($env:LOCALAPPDATA) { $env:LOCALAPPDATA } else { Join-Path $env:USERPROFILE 'AppData\Local' }
    $urlFile = Join-Path $localAppData 'kandoo.hub-url.v1.txt'

    function Get-SavedHubUrl {
        if (-not (Test-Path -LiteralPath $urlFile -PathType Leaf)) { return '' }
        return ([string](Get-Content -LiteralPath $urlFile -Raw)).Trim()
    }

    function Test-HubHealth([string]$BaseUrl) {
        if ([string]::IsNullOrWhiteSpace($BaseUrl)) { return $false }
        try {
            $r = Invoke-WebRequest -Uri ($BaseUrl.TrimEnd('/') + '/health') -UseBasicParsing -TimeoutSec 2
            return ($r.StatusCode -eq 200)
        }
        catch { return $false }
    }

    # Wait until a Hub answers. Returns $true when it does inside the budget.
    function Wait-HubHealthByUrlFile([int]$Seconds) {
        $deadline = (Get-Date).AddSeconds($Seconds)
        while ((Get-Date) -lt $deadline) {
            $url = Get-SavedHubUrl
            if (Test-HubHealth $url) { return $url }
            Start-Sleep -Milliseconds 500
        }
        return $null
    }

    function Stop-AppAndHub {
        param($AppProcess)
        if ($AppProcess -and -not $AppProcess.HasExited) {
            try { $AppProcess.Kill($true); [void]$AppProcess.WaitForExit(15000) } catch { }
        }
        # The app stops the Hub on close (window.Destroying -> HubRuntime.Stop); kill any survivor so
        # the reopen really proves the app started it again.
        Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill($true) } catch { } }
        Start-Sleep -Seconds 1
    }

    # Start from a clean slate so the proof is "the app started it", not "it was already running".
    Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill($true) } catch { } }
    Start-Sleep -Seconds 1
    Remove-Item -LiteralPath $urlFile -ErrorAction SilentlyContinue

    $first = $null
    $second = $null
    $appOne = $null
    $appTwo = $null
    try {
        # --- Launch 1: the app must start the Hub on its own, inside 15 s -------------------------
        $appOne = Start-Proc -File $appExe -WorkDir $appDir
        $first = Wait-HubHealthByUrlFile -Seconds 15
        if (-not $first) {
            $saved = Get-SavedHubUrl
            $hubs = (Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | Measure-Object).Count
            $logDir = Join-Path (Join-Path $localAppData 'Kandoo') 'logs'
            $tail = ''
            if (Test-Path -LiteralPath $logDir) {
                $latest = Get-ChildItem -LiteralPath $logDir -Filter 'hub-*.log' -ErrorAction SilentlyContinue |
                    Sort-Object LastWriteTime -Descending | Select-Object -First 1
                if ($latest) { $tail = ' | hub log tail: ' + ((Get-Content -LiteralPath $latest.FullName -Tail 5 -ErrorAction SilentlyContinue) -join ' / ') }
            }
            throw "the app did not start a Hub answering /health within 15 s (savedUrl='$saved', HubProcesses=$hubs)$tail"
        }

        $firstPort = ([uri]$first).Port
        if ($firstPort -le 0) { throw "saved Hub URL has no explicit port: $first" }

        # --- Close the app: the Hub must go away, or the reopen proves nothing --------------------
        Stop-AppAndHub -AppProcess $appOne
        $stillUp = Test-HubHealth $first

        # --- Launch 2: the SAME fixed port must answer again, inside 15 s ------------------------
        $appTwo = Start-Proc -File $appExe -WorkDir $appDir
        $second = Wait-HubHealthByUrlFile -Seconds 15
        if (-not $second) {
            throw "the Hub did not answer /health within 15 s after reopening the app (firstUrl='$first', savedUrl='$(Get-SavedHubUrl)')"
        }

        $secondPort = ([uri]$second).Port
        if ($secondPort -ne $firstPort) {
            throw "the Hub port changed between launches: first=$firstPort second=$secondPort (M-025 requires ONE fixed port)"
        }

        "launch1=$first health=200 after<=15s closedAppHubStillUp=$stillUp launch2=$second health=200 samePort=$firstPort"
    }
    finally {
        Stop-AppAndHub -AppProcess $appOne
        Stop-AppAndHub -AppProcess $appTwo
        Copy-Item -LiteralPath $urlFile -Destination (Join-Path $artifactDirFull 'saved-hub-url.txt') -Force -ErrorAction SilentlyContinue
    }
}

# Outputs ----------------------------------------------------------------------------------------
$outcomeFile = Join-Path $artifactDirFull 'smoke-outcome.txt'
$outcomes | Out-File -FilePath $outcomeFile -Encoding utf8
Copy-Item -LiteralPath (Join-Path $InstallDir 'setup.log') -Destination (Join-Path $artifactDirFull 'setup.log') -Force -ErrorAction SilentlyContinue

if ($env:GITHUB_STEP_SUMMARY) {
    $summary = [System.Collections.Generic.List[string]]::new()
    $summary.Add('## Installer smoke test')
    $summary.Add('')
    $summary.Add('```text')
    foreach ($o in $outcomes) { $summary.Add($o) }
    $summary.Add('```')
    $summary | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY
}

if ($script:hardFailures -gt 0) {
    Write-Host "::error::SMOKE total hard failures: $($script:hardFailures)"
    exit 1
}
Write-Host 'SMOKE_ALL_HARD_CHECKS_PASSED'
exit 0
