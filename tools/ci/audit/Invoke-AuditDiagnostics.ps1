<# M-043: observe the existing driver; never substitute a Hub, alter setup, or swallow its exit code.
   The worker runs out-of-process because Capture-AuditScreens.ps1 calls exit itself. #>
param(
    [switch]$Worker,
    [switch]$CollectChildStderr,
    [string]$DriverPath = 'scripts/Capture-AuditScreens.ps1',
    [string]$RawDirectory = 'artifacts/audit-raw'
)
$ErrorActionPreference = 'Stop'
# Preserve the driver's nonzero native exit status without aborting diagnostic collection.
$PSNativeCommandUseErrorActionPreference = $false
$diagnostics = Join-Path $RawDirectory 'diagnostics'
New-Item -ItemType Directory -Force -Path $diagnostics | Out-Null
$diagnostics = (Resolve-Path -LiteralPath $diagnostics).Path

if ($Worker) {
    # Only capture streams at existing launch sites. Cmdlet, arguments, working directory and
    # inherited environment remain unchanged. The app's non-redirecting Hub child may inherit
    # these handles; app stderr is NOT claimed to be independently attributable Hub stderr.
    function Start-Process {
        param([string]$FilePath, [string]$WorkingDirectory, [string[]]$ArgumentList, [switch]$PassThru)
        $arguments = @{} + $PSBoundParameters
        $stem = '{0}-{1}' -f ([IO.Path]::GetFileNameWithoutExtension($FilePath)), ([guid]::NewGuid().ToString('N'))
        $arguments['RedirectStandardOutput'] = Join-Path $diagnostics "$stem.stdout.txt"
        $arguments['RedirectStandardError'] = Join-Path $diagnostics "$stem.stderr.txt"
        Microsoft.PowerShell.Management\Start-Process @arguments
    }
    & $DriverPath -AppDirectory artifacts/Kandoo.App-win-x64 `
        -HubDirectory artifacts/Kandoo.App-win-x64/hub -RawDirectory $RawDirectory -Theme both
    exit $LASTEXITCODE
}

function Protect-AuditText {
    param([string]$Text)
    # Do not publish credentials if a raw runtime exception includes configuration/headers.
    $Text = $Text -replace '(?i)(Bearer\s+)[A-Za-z0-9._~+/=-]+', '$1[REDACTED]'
    $Text = $Text -replace '(?i)((?:OwnerBootstrapProof|bootstrapProof|access_token|refresh_token|password|Authorization)\s*[=:]\s*)[^\s,;]+', '$1[REDACTED]'
    return $Text
}
function Write-AuditText {
    param([string]$Path, [string]$Text)
    Protect-AuditText $Text | Set-Content -LiteralPath $Path -Encoding utf8
}
$roots = @(
    (Join-Path $env:LOCALAPPDATA 'Kandoo/logs'),
    (Join-Path $env:LOCALAPPDATA 'Kandoo/hub/logs'),
    'artifacts/Kandoo.App-win-x64/hub/logs'
)
$script:snapshot = 0
function Save-AuditDiagnosticSnapshot {
    param([string]$Reason)
    $script:snapshot++
    $destination = Join-Path $diagnostics ('snapshot-{0:d3}' -f $script:snapshot)
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    Write-AuditText (Join-Path $destination 'context.txt') "UTC=$([DateTime]::UtcNow.ToString('O'))`n$Reason"
    $lastErrors = @()
    $crashes = @()
    $hubLogs = 0
    for ($i = 0; $i -lt $roots.Count; $i++) {
        $root = $roots[$i]
        if (-not (Test-Path -LiteralPath $root -PathType Container)) { continue }
        foreach ($file in Get-ChildItem -LiteralPath $root -File) {
            if ($file.Name -like 'hub-*.log') {
                $hubLogs++
                Write-AuditText (Join-Path $destination "root-$i-$($file.Name)") ((Get-Content -LiteralPath $file.FullName -Tail 200) -join "`n")
            } elseif ($file.Name -like 'kandoo-*.log') {
                Write-AuditText (Join-Path $destination "root-$i-$($file.Name)") ((Get-Content -LiteralPath $file.FullName -Tail 200) -join "`n")
                $lastErrors += @(Select-String -LiteralPath $file.FullName -Pattern 'Hub startup failed:' | ForEach-Object { $_.Line })
            } elseif ($file.Name -eq 'last-crash-detail.txt') {
                $crashes += "SOURCE=$($file.FullName)`n$(Get-Content -LiteralPath $file.FullName -Raw)"
            }
        }
    }
    if ($hubLogs -eq 0) { Write-AuditText (Join-Path $destination 'hub-logs-MISSING.txt') 'No hub-*.log found in the three runtime log roots.' }
    if ($crashes.Count -eq 0) { $crashes = @('MISSING: last-crash-detail.txt was not written in any runtime log root; this is not proof of no crash.') }
    Write-AuditText (Join-Path $destination 'last-crash-detail.txt') ($crashes -join "`n")
    if ($lastErrors.Count -eq 0) {
        $lastErrors = @('MISSING: no Hub startup failed: line in kandoo-*.log. Exposure site: src/Kandoo.App/SetupWizardPage.xaml.cs:492; sink: AppCrashReports.cs:63-73. An empty/missing log is not a null LastError.')
    }
    Write-AuditText (Join-Path $destination 'hub-supervisor-last-error.txt') ($lastErrors -join "`n")
}

# M-045: run from the always() collector, independently of the capture outcome.
if ($CollectChildStderr) {
    $found = 0
    for ($i = 0; $i -lt $roots.Count; $i++) {
        if (-not (Test-Path -LiteralPath $roots[$i] -PathType Container)) { continue }
        foreach ($file in Get-ChildItem -LiteralPath $roots[$i] -Filter 'hub-child-stderr-*.log' -File) {
            Write-AuditText (Join-Path $diagnostics "root-$i-$($file.Name)") ((Get-Content -LiteralPath $file.FullName -Tail 200) -join "`n")
            $found++
        }
    }
    if ($found -eq 0) {
        Write-AuditText (Join-Path $diagnostics 'hub-child-stderr-MISSING.txt') 'MISSING: no hub-child-stderr-*.log in any of the three runtime log roots; this build may not contain the child stderr drain. No exception text was captured or fabricated.'
    }
    Write-AuditText (Join-Path $diagnostics 'hub-child-stderr-collection.txt') "matching_files=$found`nsource_sha=$env:GITHUB_SHA`nrun=$env:GITHUB_RUN_ID`nmax_lines_per_file=200"
    exit 0
}

$source = "audit-hub-stops-$PID"
$subscription = $null
$code = 1
try {
    try {
        Register-CimIndicationEvent -Query "SELECT * FROM Win32_ProcessStopTrace WHERE ProcessName = 'Kandoo.Hub.exe'" -SourceIdentifier $source
        $subscription = Get-EventSubscriber -SourceIdentifier $source
    } catch {
        Write-AuditText (Join-Path $diagnostics 'hub-process-events-MISSING.txt') "Process exit trace unavailable: $($_.Exception.Message)"
    }
    Write-AuditText (Join-Path $diagnostics 'context.txt') "source_sha=$env:GITHUB_SHA`nrun=$env:GITHUB_RUN_ID`nUTC=$([DateTime]::UtcNow.ToString('O'))`nHub exits below include normal driver/supervisor cleanup; correlate timestamps, do not infer a startup crash from a forced kill."
    Write-AuditText (Join-Path $diagnostics 'hub-stderr.txt') 'Kandoo.Hub stderr is not separately redirected by SystemHubProcessLauncher (src/Kandoo.App/Logic/HubSupervisor.cs:525-533). Worker redirects existing app launches to Kandoo.App-*.stderr.txt; inherited child output, if any, is captured there but cannot be attributed unambiguously. Empty app stderr does NOT prove empty Hub stderr. No replacement Hub was launched.'
    $pwsh = (Get-Process -Id $PID).Path
    $scriptPath = $PSCommandPath
    # Stream the exact marker with its UIA names BEFORE the driver cleans up or starts another theme.
    & $pwsh -NoProfile -File $scriptPath -Worker -DriverPath $DriverPath -RawDirectory $RawDirectory 2>&1 | ForEach-Object {
        $line = [string]$_
        $safe = Protect-AuditText $line
        $safe | Add-Content -LiteralPath (Join-Path $diagnostics 'capture-output.txt') -Encoding utf8
        Write-Host $line
        if ($line -match 'AUDIT_SETUP_NO_FINISH|AUDIT_SETUP_NOT_SHOWN|AUDIT_THEME_EXCEPTION') {
            $safe | Add-Content -LiteralPath (Join-Path $diagnostics 'setup-visible-uia-names.txt') -Encoding utf8
            try { Save-AuditDiagnosticSnapshot $line } catch {
                Write-AuditText (Join-Path $diagnostics 'snapshot-error.txt') $_.Exception.Message
            }
        }
    }
    $code = $LASTEXITCODE
} finally {
    try { Save-AuditDiagnosticSnapshot "driver_exit_code=$code" } catch {
        Write-AuditText (Join-Path $diagnostics 'final-snapshot-error.txt') $_.Exception.Message
    }
    if ($null -ne $subscription) {
        $events = @(Get-Event -SourceIdentifier $source -ErrorAction SilentlyContinue)
        $records = @($events | ForEach-Object {
            $eventData = $_.SourceEventArgs.NewEvent
            "UTC=$($_.TimeGenerated.ToUniversalTime().ToString('O')) pid=$($eventData.ProcessID) exit_code=$($eventData.ExitStatus) process=$($eventData.ProcessName)"
        })
        if ($records.Count -eq 0) { $records = @('MISSING: no Hub process stop event observed during capture; not evidence of exit code 0.') }
        Write-AuditText (Join-Path $diagnostics 'hub-process-exit-codes.txt') ($records -join "`n")
        Unregister-Event -SourceIdentifier $source
        Remove-Event -SourceIdentifier $source -ErrorAction SilentlyContinue
    }
    # Bound stream files and redact before upload/commit. Never include database or demo outbox.
    foreach ($file in Get-ChildItem -LiteralPath $diagnostics -File -Filter '*.txt') {
        Write-AuditText $file.FullName ((Get-Content -LiteralPath $file.FullName -Tail 200) -join "`n")
    }
    if (-not (Test-Path -LiteralPath (Join-Path $diagnostics 'setup-visible-uia-names.txt'))) {
        Write-AuditText (Join-Path $diagnostics 'setup-visible-uia-names.txt') 'MISSING: driver emitted no setup failure marker with visible UIA names.'
    }
    Write-AuditText (Join-Path $diagnostics 'driver-exit-code.txt') "driver_exit_code=$code"
}
exit $code
# PM 2026-12-19: comment-only line, no behaviour change; pushed so a push-event run commits the diagnostics (M-046).
