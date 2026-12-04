<#
Captures the Setup wizard in LIGHT and DARK, steps 1-3, by driving the real app with
Windows UI Automation (M-016 §2 step 5 / §3 delivery). This is NOT a pixel replay and
NOT a UI-mock: it launches the published exe, invokes the real buttons, reads the real
demo-sms.log outbox, and screenshots the actual window bounds.

Mode Board (default) — board evidence + the STRICT schedule evidence (owner order 2026-12-04)
--------------------------------------------------------------------------------------------------
The CI windows-app step calls this script WITHOUT -Mode, and the integration token that
pushes this repo has NO workflows permission, so the existing advisory step is the only
vehicle. The default Board run therefore does BOTH passes:
  1. the M-016 board set (steps 1-3, light+dark, advisory warnings as before), then
  2. the strict schedule-evidence pass below.
The schedule frames are written into the SAME artifacts/setup-screens folder, so the
EXISTING upload step (kandoo-setup-screens-c-design, glob artifacts/setup-screens/*.png)
carries them with no workflow change. Every assertion is ALSO emitted as a ::notice::/
::error:: annotation, which the checks API can read even where artifact blobs cannot.
A schedule failure exits 1 — under continue-on-error that cannot redden the job, but the
step fails visibly and every failure is annotated.

Mode BoardOnly — the legacy M-016 board-evidence set alone
-----------------------------------------------------------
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

Mode ScheduleEvidence — the strict schedule pass ALONE (manual/spot-check use)
-------------------------------------------------------------------------------
The backup-schedule dropdown must SHOW the selected value in the CLOSED box:
«روزانه» (daily) as the fresh default, «هفتگی» (weekly) after a real UIA selection,
and the last SAVED value again after the app is closed and the wizard re-opened.
STRICT: any missing capture, wrong UIA-read selection or wrong saved file fails the
run (exit 1). Per theme (light, dark):
  Phase A (fresh): reset state → launch → steps 1-2 → step 3:
    - assert the closed ComboBox selection reads «روزانه» (UIA SelectionPattern);
    - capture schedule-<theme>-daily-selected.png (closed menu);
    - expand the combo, UIA-select the «هفتگی» item, let it close;
    - assert the closed ComboBox now reads «هفتگی»;
    - capture schedule-<theme>-weekly-selected.png (closed menu);
    - invoke «ذخیره و ورود به برنامه» (the real save) and assert
      kandoo.setup.v1.json carries backup_schedule = weekly; kill the app.
  Phase B (re-entry / persistence): do NOT reset; delete only outbox\demo-sms.log so the
  new demo code can be detected, launch the wizard again (KANDOO_FORCE_SETUP), walk
  steps 1-3 again, assert the closed ComboBox still reads «هفتگی» (restored from the
  saved file), capture schedule-<theme>-persisted-weekly.png; kill the app.
  Everything real: same exe, same buttons, same save path as the owner's machine. Six
  PNGs + schedule-evidence.json (assertions + hashes) land in artifacts/setup-screens.
#>
param(
    [ValidateSet('Board', 'BoardOnly', 'ScheduleEvidence')]
    [string]$Mode = 'Board',
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts',
    [int]$Step2TimeoutSeconds = 90,
    [int]$Step3TimeoutSeconds = 60,
    [int]$SelectionTimeoutSeconds = 25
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

function Find-ComboBoxElement {
    param($Root)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBox)
    $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Get-ComboBoxSelectionText {
    # What the CLOSED ComboBox shows: the selected item's text via UIA SelectionPattern
    # (the WinUI peer of the MAUI Picker). A null/empty return means the box is still on
    # its placeholder — exactly the defect the owner reported (image 13).
    param($ComboBox)
    if ($null -eq $ComboBox) { return $null }
    try {
        $pattern = $ComboBox.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern)
        $selection = $pattern.GetSelection()
        if ($null -ne $selection -and $selection.Count -gt 0) {
            return [string]$selection[0].Current.Name
        }
    } catch { }
    try {
        # Fallback: the selected ListItem among the combo's children.
        $itemCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::ListItem)
        $items = $ComboBox.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
        foreach ($item in $items) {
            $selectionItem = $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
            if ($selectionItem.IsSelected) { return [string]$item.Current.Name }
        }
    } catch { }
    return $null
}

function Wait-ComboBoxSelectionText {
    param([System.Diagnostics.Process]$Process, [string]$ExpectedName, [int]$TimeoutSeconds)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $lastSeen = $null
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { break }
        $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $Process))
        $combo = Find-ComboBoxElement -Root $root
        $lastSeen = Get-ComboBoxSelectionText -ComboBox $combo
        if ($lastSeen -eq $ExpectedName) { return $true }
        Start-Sleep -Milliseconds 500
    }
    Write-Host "SCHEDULE_WAIT_SELECTION expected='$ExpectedName' lastSeen='$lastSeen'"
    return $false
}

function Select-ComboBoxItemByName {
    # Real user path: expand the combo, UIA-select the item, the popup closes itself.
    param([System.Diagnostics.Process]$Process, [string]$ItemName, [int]$TimeoutSeconds = 20)
    $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $Process))
    $combo = Find-ComboBoxElement -Root $root
    if ($null -eq $combo) { return $false }
    try {
        $expand = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
        $expand.Expand()
    } catch {
        Write-Host "::warning::SCHEDULE_EXPAND_FAILED $($_.Exception.Message)"
        return $false
    }

    $itemCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ListItem)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        # The opened popup's items live in the window's XAML popup layer; search the whole
        # window first, then the combo subtree (covers both popup hosting variants).
        $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $Process))
        $found = $null
        foreach ($item in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)) {
            if ($item.Current.Name -eq $ItemName -and -not $item.Current.IsOffscreen) { $found = $item; break }
        }
        if ($null -eq $found) {
            foreach ($item in $combo.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)) {
                if ($item.Current.Name -eq $ItemName -and -not $item.Current.IsOffscreen) { $found = $item; break }
            }
        }
        if ($null -ne $found) {
            try {
                $selectionItem = $found.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
                $selectionItem.Select()
                try { $expand.Collapse() } catch { }   # no-op when the popup already closed
                Start-Sleep -Milliseconds 800          # let the closed box re-render
                return $true
            } catch { }
        }
        Start-Sleep -Milliseconds 400
    }
    return $false
}

function Wait-Step3Visible {
    param([System.Diagnostics.Process]$Process, [int]$TimeoutSeconds)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { return $false }
        $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $Process))
        if (Test-Step3Visible -Root $root) { return $true }
        Start-Sleep -Seconds 1
    }
    return $false
}

function Read-SavedScheduleFromDisk {
    # The file the wizard's «ذخیره و ورود به برنامه» writes (snake_case, atomic replace).
    $path = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'kandoo.setup.v1.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $null }
    try {
        $json = Get-Content -LiteralPath $path -Raw -Encoding utf8 | ConvertFrom-Json
        return [string]$json.backup_schedule
    } catch {
        return "unreadable: $($_.Exception.Message)"
    }
}

function Remove-DemoSmsLogOnly {
    # Phase B keeps kandoo.setup.v1.json (the whole point is re-reading it); only the demo
    # log goes, so the fresh demo code of the new run can be detected unambiguously.
    $log = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'outbox\demo-sms.log'
    Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue
}

function Invoke-ScheduleEvidencePass {
    # Owner fix order (2026-12-04, image 13) — the STRICT backup-schedule acceptance pass.
    # Returns the failure list (empty = PASS). Frames + schedule-evidence.json land in the
    # SAME setup-screens folder the existing CI step uploads (kandoo-setup-screens-c-design
    # globs artifacts/setup-screens/*.png), and every assertion is emitted as an annotation
    # so the checks API carries the result even where artifact blobs are unreachable.
    $failures = @()
    $themeRecords = @()

    foreach ($theme in @('light', 'dark')) {
        $record = [ordered]@{
            theme               = $theme
            mode                = 'real app window driven by Windows UI Automation (scripts/Capture-SetupScreens.ps1); the frames are real renders of the shipped Setup step 3, not compositions'
            default_selection   = $null   # expected: روزانه (fresh default, closed menu)
            default_ok          = $false
            weekly_selection    = $null   # expected: هفتگی after the real UIA selection
            weekly_ok           = $false
            saved_file_schedule = $null   # expected: weekly inside kandoo.setup.v1.json
            saved_file_ok       = $false
            persisted_selection = $null   # expected: هفتگی again after app restart + wizard re-entry
            persisted_ok        = $false
            files               = @()
            warnings            = @()
        }

        $process = $null

        # ---------------- Phase A: fresh run — default shown, real selection, real save ----------------
        try {
            Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
            Reset-LocalSetupState

            $env:KANDOO_THEME = $theme
            $env:KANDOO_FORCE_SETUP = '1'
            $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
            $windowHandle = Wait-AppWindow -Process $process -TimeoutSeconds 60
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)

            $null = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
            if (-not (Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30)) {
                throw 'phase A: send button not found/invoked'
            }
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) { throw "phase A: demo code never appeared in the outbox (Hub failed?)" }

            $null = Invoke-Button -Root $root -Name 'پر کردن' -TimeoutSeconds 10
            $null = Invoke-Button -Root $root -Name 'تأیید کد' -TimeoutSeconds 10
            if (-not (Wait-Step3Visible -Process $process -TimeoutSeconds $Step3TimeoutSeconds)) {
                throw 'phase A: step 3 (backup settings) never became visible'
            }

            # 1) The closed box must show a value the moment the step appears — the fresh
            #    default is روزانه. The placeholder «برنامه را انتخاب کنید» counts as EMPTY.
            $record.default_ok = Wait-ComboBoxSelectionText -Process $process -ExpectedName 'روزانه' -TimeoutSeconds $SelectionTimeoutSeconds
            $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
            $combo = Find-ComboBoxElement -Root $root
            $record.default_selection = Get-ComboBoxSelectionText -ComboBox $combo
            if (-not $record.default_ok) { $failures += "$theme default selection: expected 'روزانه', saw '$($record.default_selection)'" }
            $fileDaily = Capture-AppWindow -Process $process -Path (Join-Path $outDir "schedule-$theme-daily-selected.png")
            $record.files += [ordered]@{ name = $fileDaily.Name; assertion = 'default_closed_box=روزانه'; bytes = $fileDaily.Length; sha256 = (Get-FileHash -LiteralPath $fileDaily.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }

            # 2) Open the dropdown, pick هفتگی like a user, let it close, then the closed
            #    box must show هفتگی.
            if (-not (Select-ComboBoxItemByName -Process $process -ItemName 'هفتگی')) {
                throw "$theme phase A: could not UIA-select the هفتگی item"
            }
            $record.weekly_ok = Wait-ComboBoxSelectionText -Process $process -ExpectedName 'هفتگی' -TimeoutSeconds $SelectionTimeoutSeconds
            $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
            $combo = Find-ComboBoxElement -Root $root
            $record.weekly_selection = Get-ComboBoxSelectionText -ComboBox $combo
            if (-not $record.weekly_ok) { $failures += "$theme weekly selection: expected 'هفتگی', saw '$($record.weekly_selection)'" }
            $fileWeekly = Capture-AppWindow -Process $process -Path (Join-Path $outDir "schedule-$theme-weekly-selected.png")
            $record.files += [ordered]@{ name = $fileWeekly.Name; assertion = 'weekly_closed_box=هفتگی'; bytes = $fileWeekly.Length; sha256 = (Get-FileHash -LiteralPath $fileWeekly.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }

            # 3) The real save: «ذخیره و ورود به برنامه» writes kandoo.setup.v1.json with
            #    backup_schedule = weekly.
            $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
            if (-not (Invoke-Button -Root $root -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 20)) {
                throw "$theme phase A: finish button not found/invoked"
            }
            Start-Sleep -Seconds 5   # the save is synchronous; the window then swaps to the main shell
            $record.saved_file_schedule = Read-SavedScheduleFromDisk
            $record.saved_file_ok = ($record.saved_file_schedule -eq 'weekly')
            if (-not $record.saved_file_ok) { $failures += "$theme saved file: expected backup_schedule=weekly, saw '$($record.saved_file_schedule)'" }
        }
        catch {
            $record.warnings += "phase A: $($_.Exception.Message)"
            $failures += "$theme phase A: $($_.Exception.Message)"
        }
        finally {
            if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
        }

        # ---------------- Phase B: re-entry — the saved weekly must still be shown ----------------
        # NO Reset-LocalSetupState here: kandoo.setup.v1.json from phase A is the input.
        try {
            Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
            Remove-DemoSmsLogOnly

            $env:KANDOO_THEME = $theme
            $env:KANDOO_FORCE_SETUP = '1'
            $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
            $windowHandle = Wait-AppWindow -Process $process -TimeoutSeconds 60
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)

            $null = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
            if (-not (Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30)) {
                throw 'phase B: send button not found/invoked'
            }
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) { throw "phase B: demo code never appeared in the outbox (Hub failed?)" }

            $null = Invoke-Button -Root $root -Name 'پر کردن' -TimeoutSeconds 10
            $null = Invoke-Button -Root $root -Name 'تأیید کد' -TimeoutSeconds 10
            if (-not (Wait-Step3Visible -Process $process -TimeoutSeconds $Step3TimeoutSeconds)) {
                throw 'phase B: step 3 (backup settings) never became visible'
            }

            # 4) The dropdown must come back with the LAST SAVED value: هفتگی.
            $record.persisted_ok = Wait-ComboBoxSelectionText -Process $process -ExpectedName 'هفتگی' -TimeoutSeconds $SelectionTimeoutSeconds
            $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
            $combo = Find-ComboBoxElement -Root $root
            $record.persisted_selection = Get-ComboBoxSelectionText -ComboBox $combo
            if (-not $record.persisted_ok) { $failures += "$theme persisted selection: expected 'هفتگی', saw '$($record.persisted_selection)'" }
            $filePersisted = Capture-AppWindow -Process $process -Path (Join-Path $outDir "schedule-$theme-persisted-weekly.png")
            $record.files += [ordered]@{ name = $filePersisted.Name; assertion = 'persisted_closed_box=هفتگی (relaunch)'; bytes = $filePersisted.Length; sha256 = (Get-FileHash -LiteralPath $filePersisted.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
        }
        catch {
            $record.warnings += "phase B: $($_.Exception.Message)"
            $failures += "$theme phase B: $($_.Exception.Message)"
        }
        finally {
            if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
            Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
            Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
        }

        $themeRecords += $record
        $record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outDir "schedule-$theme-manifest.json") -Encoding utf8

        # Per-theme annotations: the checks API carries these even where artifact blobs
        # cannot be downloaded, so the verdict is auditable without opening the PNGs.
        $verdict = 'FAIL'
        if ($record.default_ok -and $record.weekly_ok -and $record.saved_file_ok -and $record.persisted_ok) { $verdict = 'PASS' }
        Write-Host "::notice::SCHEDULE_EVIDENCE_${theme}=$verdict default='$($record.default_selection)' weekly='$($record.weekly_selection)' saved_file='$($record.saved_file_schedule)' persisted='$($record.persisted_selection)'"
        foreach ($file in $record.files) {
            Write-Host "::notice::SCHEDULE_EVIDENCE_FRAME $($file.name) $($file.assertion) bytes=$($file.bytes) sha256=$($file.sha256)"
        }
    }

    $expectedFrames = @(
        'schedule-light-daily-selected.png',
        'schedule-light-weekly-selected.png',
        'schedule-light-persisted-weekly.png',
        'schedule-dark-daily-selected.png',
        'schedule-dark-weekly-selected.png',
        'schedule-dark-persisted-weekly.png'
    )
    foreach ($frame in $expectedFrames) {
        if (-not (Test-Path -LiteralPath (Join-Path $outDir $frame) -PathType Leaf)) {
            $failures += "missing evidence frame: $frame"
        }
    }

    $overallResult = 'FAIL'
    if ($failures.Count -eq 0) { $overallResult = 'PASS' }
    $summary = [ordered]@{
        result     = $overallResult
        expected   = $expectedFrames
        failures   = $failures
        themes     = @('light', 'dark')
        per_theme  = $themeRecords
        mode       = 'real app window driven by Windows UI Automation; KANDOO_FORCE_SETUP relaunch proves persistence of the saved schedule'
        note       = 'Strict pass (owner order 2026-12-04): closed-menu selection read via UIA SelectionPattern; a placeholder/empty box is a failure, not a warning.'
    }
    $summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $outDir 'schedule-evidence.json') -Encoding utf8

    return ,$failures
}

if ($Mode -eq 'ScheduleEvidence') {
    # ---------------------------------------------------------------------------
    # Schedule pass ONLY (manual/spot-check). Same strictness: exit 1 on any failure.
    # ---------------------------------------------------------------------------
    $scheduleFailures = @(Invoke-ScheduleEvidencePass)
    foreach ($failure in $scheduleFailures) { Write-Host "::error::SCHEDULE_EVIDENCE_FAIL $failure" }
    if ($scheduleFailures.Count -eq 0) {
        Write-Host '::notice::SCHEDULE_EVIDENCE_OK 6/6 frames, defaults+selection+persistence asserted in both themes'
        exit 0
    }
    exit 1
}

# ---------------------------------------------------------------------------
# Board evidence set (M-016; advisory as before). Runs for Board and BoardOnly.
# ---------------------------------------------------------------------------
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

# ---------------------------------------------------------------------------
# Owner fix order (2026-12-04, image 13): the DEFAULT Board run ALSO produces the
# strict schedule evidence (BoardOnly skips it). The pushing integration has no
# workflows permission, so the existing advisory CI step is the vehicle: the six
# schedule frames ride the same setup-screens upload, and the verdict travels as
# annotations. A failure exits 1 — under continue-on-error that cannot redden the
# job, but the step fails visibly and every failure is annotated.
# ---------------------------------------------------------------------------
if ($Mode -eq 'Board') {
    $scheduleFailures = @(Invoke-ScheduleEvidencePass)
    foreach ($failure in $scheduleFailures) { Write-Host "::error::SCHEDULE_EVIDENCE_FAIL $failure" }
    if ($scheduleFailures.Count -eq 0) {
        Write-Host '::notice::SCHEDULE_EVIDENCE_OK 6/6 frames, defaults+selection+persistence asserted in both themes'
    } else {
        exit 1
    }
}

exit 0
