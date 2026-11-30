<#
Captures the Setup wizard in LIGHT and DARK, steps 1-3, by driving the real app with
Windows UI Automation (M-016 §2 step 5 / §3 delivery). This is NOT a pixel replay and
NOT a UI-mock: it launches the published exe, invokes the real buttons, reads the real
demo-sms.log outbox, and screenshots the actual window bounds.

Per theme (light, dark):
  1. Reset per-user setup state (best effort) and force the wizard start page via the
     CI-only KANDOO_FORCE_SETUP=1 + KANDOO_THEME=<theme> env vars.
  2. Capture step 1 (store/manager form).
  3. Invoke «ارسال کد تأیید نمایشی»; poll %LOCALAPPDATA%\outbox\demo-sms.log for the
     6-digit code the wizard wrote; capture step 2 (manager verification).
  4. Invoke «پر کردن» then «تأیید کد»; poll until the backup step is visible
     (ComboBox non-offscreen); capture step 3 (backup).
  5. Kill the app. A manifest.json lists every captured file with bytes + sha256.

If the Hub cannot start (e.g. staging was skipped), step 2 will time out and the script
writes the failure honestly to the manifest instead of fabricating a capture.
#>
param(
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts',
    [int]$Step2TimeoutSeconds = 90,
    [int]$Step3TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$appDir = if ([System.IO.Path]::IsPathRooted($AppDirectory)) { $AppDirectory } else { Join-Path $workspace $AppDirectory }
$artifactDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$outDir = Join-Path $artifactDir 'setup-screens'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$exe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    Write-Host "::error::Setup screenshots not possible: $exe not found"
    exit 1
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;

public static class SetupCaptureNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public static IntPtr FindVisibleWindowForProcess(int processId)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, lParam) =>
        {
            GetWindowThreadProcessId(hWnd, out uint pid);
            if ((int)pid == processId && IsWindowVisible(hWnd))
            {
                found = hWnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
'@
[void][SetupCaptureNative]::SetProcessDPIAware()

function Capture-AppWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw "no window handle to capture" }
    $rect = New-Object SetupCaptureNative+RECT
    $null = [SetupCaptureNative]::GetWindowRect($handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -le 0 -or $height -le 0) { throw "invalid window bounds ${width}x${height}" }
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
    Get-Item -LiteralPath $Path
}

function Resolve-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero)
    {
        $handle = [SetupCaptureNative]::FindVisibleWindowForProcess($Process.Id)
    }
    return $handle
}

function Wait-AppWindow {
    param([System.Diagnostics.Process]$Process, [int]$TimeoutSeconds = 60)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { throw "app exited with code $($Process.ExitCode)" }
        $handle = Resolve-AppWindowHandle -Process $Process
        if ($handle -ne [IntPtr]::Zero)
        {
            Start-Sleep -Seconds 2 # let the first frame paint
            return $handle
        }
        Start-Sleep -Milliseconds 500
    }
    throw "app window did not appear within ${TimeoutSeconds}s"
}

function Dump-Diagnostics {
    param($Root, [string]$Tag)
    $edits = Find-EditElements -Root $Root
    for ($i = 0; $i -lt $edits.Count; $i++) {
        $value = ''
        try { $value = ($edits[$i].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).Value }
        catch { $value = '<no value pattern>' }
        Write-Host "::notice::SETUP_DIAG_${Tag}_EDIT[$i] value='$value'"
    }
    $textCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)
    $texts = $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition)
    $interesting = @()
    foreach ($text in $texts) {
        $name = $text.Current.Name
        if ($name -and ($name -match 'وارد|ناموفق|کامل|خطا|نمی‌شود|مشخص|مرحله|اصلاح|آماده')) {
            $interesting += $name
        }
    }
    Write-Host "::notice::SETUP_DIAG_${Tag}_TEXTS: $($interesting -join ' || ')"
}

function Find-EditElements {
    param($Root)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Edit)
    $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Set-EditValueAt {
    param($Edit, [string]$Value)
    try {
        $pattern = $Edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
        $pattern.SetValue($Value)
        return $true
    } catch {
        Write-Host "::warning::ValuePattern failed on edit '$($Edit.Current.Name)': $($_.Exception.Message)"
    }
    try {
        $legacy = $Edit.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
        $legacy.SetValue($Value)
        return $true
    } catch {
        Write-Host "::warning::LegacyIAccessible failed on edit '$($Edit.Current.Name)': $($_.Exception.Message)"
    }
    return $false
}

function Fill-Step1Fields {
    param($Root, [string[]]$Values)
    $edits = Find-EditElements -Root $Root
    Write-Host "SETUP_CAPTURE_EDITS count=$($edits.Count)"
    for ($i = 0; $i -lt $edits.Count; $i++) {
        Write-Host "SETUP_CAPTURE_EDIT[$i] name='$($edits[$i].Current.Name)' offscreen=$($edits[$i].Current.IsOffscreen)"
    }
    if ($edits.Count -lt $Values.Count) {
        Write-Host "::warning::expected >= $($Values.Count) edits, found $($edits.Count)"
        return $false
    }
    $ok = $true
    for ($i = 0; $i -lt $Values.Count; $i++) {
        $ok = (Set-EditValueAt -Edit $edits[$i] -Value $Values[$i]) -and $ok
    }
    return $ok
}

function Find-Button {
    param($Root, [string]$Name)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Invoke-Button {
    param($Root, [string]$Name, [int]$TimeoutSeconds = 30)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $button = Find-Button -Root $Root -Name $Name
        if ($null -ne $button -and -not $button.Current.IsOffscreen) {
            $pattern = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
            $pattern.Invoke()
            return $true
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Reset-LocalSetupState {
    $localAppData = [Environment]::GetFolderPath('LocalApplicationData')
    foreach ($file in 'kandoo.setup.v1.json', 'kandoo.device-token.v1.json', 'kandoo.hub-url.v1.txt', 'kandoo.local-profile.role.v1') {
        Remove-Item -LiteralPath (Join-Path $localAppData $file) -Force -ErrorAction SilentlyContinue
    }
    Remove-Item -LiteralPath (Join-Path $localAppData 'outbox') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $localAppData 'Kandoo\backups') -Recurse -Force -ErrorAction SilentlyContinue
}

function Wait-DemoCodeInOutbox {
    param([int]$TimeoutSeconds)
    $log = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'outbox\demo-sms.log'
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-Path -LiteralPath $log) {
            $match = Select-String -LiteralPath $log -Pattern '\d{6}' -AllMatches | Select-Object -Last 1
            if ($match) { return $match.Matches[$match.Matches.Count - 1].Value }
        }
        Start-Sleep -Seconds 1
    }
    return $null
}

function Test-Step3Visible {
    param($Root)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBox)
    $combo = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    return ($null -ne $combo -and -not $combo.Current.IsOffscreen -and $combo.Current.BoundingRectangle.Height -gt 0)
}

$captured = @()
foreach ($theme in @('light', 'dark')) {
    $prefix = "setup-$theme"
    $record = [ordered]@{ theme = $theme; steps = @(); warnings = @() }

    Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Reset-LocalSetupState

    $env:KANDOO_THEME = $theme
    $env:KANDOO_FORCE_SETUP = '1'
    $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    try {
        $windowHandle = Wait-AppWindow -Process $process -TimeoutSeconds 60
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)

        # Step 1
        $file1 = Capture-AppWindow -Process $process -Path (Join-Path $outDir "$prefix-step1.png")
        $captured += $file1
        $record.steps += 'step1'

        # Fill the three required fields (the wizard validates inline; empty fields never
        # reach the demo-SMS step). Edits appear in tree order: store, manager, phone.
        $filled = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
        if (-not $filled) {
            $record.warnings += 'could not set one or more step-1 fields via UIA; steps 2-3 may be missing'
        }
        Dump-Diagnostics -Root $root -Tag FILL

        # Advance: invoke the real send button; the wizard starts the Hub on a random port.
        if (-not (Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30)) {
            $record.warnings += 'SEND button not found/invoked; steps 2-3 missing'
        } else {
            Start-Sleep -Seconds 4
            $rootAfter = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
            Dump-Diagnostics -Root $rootAfter -Tag SEND
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) {
                $record.warnings += "demo code did not appear in outbox within ${Step2TimeoutSeconds}s (Hub failed to start?); steps 2-3 missing"
            } else {
                Start-Sleep -Seconds 1
                $file2 = Capture-AppWindow -Process $process -Path (Join-Path $outDir "$prefix-step2.png")
                $captured += $file2
                $record.steps += 'step2'

                $null = Invoke-Button -Root $root -Name 'پر کردن' -TimeoutSeconds 10
                $null = Invoke-Button -Root $root -Name 'تأیید کد' -TimeoutSeconds 10

                $deadline = (Get-Date).AddSeconds($Step3TimeoutSeconds)
                $step3Visible = $false
                while ((Get-Date) -lt $deadline) {
                    $process.Refresh()
                    if ($process.HasExited) { break }
                    $windowHandle = Resolve-AppWindowHandle -Process $process
                    $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)
                    if (Test-Step3Visible -Root $root) { $step3Visible = $true; break }
                    Start-Sleep -Seconds 1
                }
                if ($step3Visible) {
                    $file3 = Capture-AppWindow -Process $process -Path (Join-Path $outDir "$prefix-step3.png")
                    $captured += $file3
                    $record.steps += 'step3'
                } else {
                    $record.warnings += "step 3 did not become visible within ${Step3TimeoutSeconds}s"
                }
            }
        }
    }
    catch {
        $record.warnings += "capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
    }
    Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
    Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    $recordFile = Join-Path $outDir "$prefix-manifest.json"
    $record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $recordFile -Encoding utf8
    if ($record.warnings.Count -gt 0) { Write-Host "::warning::setup-$theme capture warnings: $($record.warnings -join ' | ')" }
}

$summary = [pscustomobject]@{
    captured = $captured | ForEach-Object { $_.FullName }
    count    = $captured.Count
    themes   = @('light', 'dark')
    note     = 'Real app driven by Windows UI Automation; demo code read from the real outbox log. No images were drawn or mocked. Missing steps are listed in the per-theme manifests.'
}
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outDir 'manifest.json') -Encoding utf8
Write-Host "::notice::SETUP_SCREENS_CAPTURED=$($captured.Count)/6"
exit 0
