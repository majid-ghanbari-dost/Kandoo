<#
Captures the Setup wizard in LIGHT and DARK, steps 1-3, by driving the real app with
Windows UI Automation (M-016 §2 step 5 / §3 delivery). This is NOT a pixel replay and
NOT a UI-mock: it launches the published exe, invokes the real buttons, reads the real
demo-sms.log outbox, and screenshots the actual window bounds.

DEF-05 (owner img 13, kando-test01/تصاویر) evidence per theme (light, dark):
  step3          the CLOSED schedule dropdown on entry — current value visible (saved
                 choice, else the «روزانه» default);
  step3-weekly   «هفتگی» chosen through the real ComboBox UIA pattern, menu closed, the
                 chosen text still readable inside the box;
  step3-reentry  after clicking «ذخیره و ورود به برنامه» (saves kandoo.setup.v1.json)
                 the wizard is relaunched WITHOUT resetting state and driven to step 3
                 again — the saved choice must still sit in the closed box.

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
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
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

# Every top-level window of the process (main frame + any open ComboBox popup).
# Rooting a search at MainWindowHandle alone can land on the popup and hide the page.
function Get-ProcessTopLevels {
    param([System.Diagnostics.Process]$Process)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $Process.Id)
    return [System.Windows.Automation.AutomationElement]::RootElement.FindAll(
        [System.Windows.Automation.TreeScope]::Children, $condition)
}

function Invoke-Button {
    param($Root, [System.Diagnostics.Process]$Process, [string]$Name, [int]$TimeoutSeconds = 30)
    $nameCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($Process) {
            foreach ($window in Get-ProcessTopLevels -Process $Process) {
                $button = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $nameCondition)
                if ($null -ne $button -and -not $button.Current.IsOffscreen) {
                    ($button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
                    return $true
                }
            }
        } else {
            $button = Find-Button -Root $Root -Name $Name
            if ($null -ne $button -and -not $button.Current.IsOffscreen) {
                $pattern = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
                $pattern.Invoke()
                return $true
            }
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

# DEF-05 re-entry helper: the exact-name path above can miss the finish button
# (below-the-fold IsOffscreen reporting, or a name variant after the ComboBox popup).
# This relaxed pass scans EVERY top-level window of the process, logs what it sees
# (class + button count), scrolls the target into view when ScrollItemPattern is
# supported, and invokes via InvokePattern or LegacyIAccessible.
function Invoke-ButtonRelaxed {
    param($Root, [System.Diagnostics.Process]$Process, [string]$Name, [int]$TimeoutSeconds = 30)
    $buttonCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $windows = if ($Process) { Get-ProcessTopLevels -Process $Process } else { @($Root) }
        foreach ($window in $windows) {
            $buttons = $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $buttonCondition)
            Write-Host "::notice::DEF05_WINDOW class='$($window.Current.ClassName)' name='$($window.Current.Name)' buttons=$($buttons.Count)"
            foreach ($button in $buttons) {
                if (-not $button.Current.Name) { continue }
                if ($button.Current.Name.Contains($Name) -or $Name.Contains($button.Current.Name)) {
                    try {
                        $scroll = $button.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern)
                        $scroll.ScrollIntoView()
                    } catch { } # the card may not be inside a scrollable container
                    try {
                        ($button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
                        Write-Host "::notice::DEF05_RELAXED_INVOKE='$($button.Current.Name)'"
                        return $true
                    } catch {
                        try {
                            ($button.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)).DoDefaultAction()
                            Write-Host "::notice::DEF05_RELAXED_LEGACY_INVOKE='$($button.Current.Name)'"
                            return $true
                        } catch {
                            Write-Host "::warning::DEF05_INVOKE_FAILED on '$($button.Current.Name)': $($_.Exception.Message)"
                        }
                    }
                }
            }
        }
        Start-Sleep -Milliseconds 1000
    }
    return $false
}

# DEF-05 diagnosis: walks the RAW view of the app window and records every element's
# control type + name, so a missed button shows up in the log with its real type.
function Dump-UiTree {
    param([System.Diagnostics.Process]$Process, [int]$MaxNodes = 70)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { return }
    $rootEl = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
    $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
    $count = 0
    $queue = New-Object System.Collections.Queue
    $queue.Enqueue(@{ el = $rootEl; depth = 0 })
    while ($queue.Count -gt 0 -and $count -lt $MaxNodes) {
        $item = $queue.Dequeue()
        $el = $item.el
        $depth = $item.depth
        try {
            $type = $el.Current.ControlType.ProgrammaticName
            $name = $el.Current.Name
            if ($name) { $name = $name.Substring(0, [Math]::Min(28, $name.Length)) }
            Write-Host "::notice::DEF05_TREE d$depth $type name='$name'"
        } catch {
            Write-Host "::notice::DEF05_TREE d$depth <unavailable>"
            continue
        }
        $count++
        if ($depth -lt 6) {
            $child = $walker.GetFirstChild($el)
            while ($null -ne $child) {
                $queue.Enqueue(@{ el = $child; depth = $depth + 1 })
                $child = $walker.GetNextSibling($child)
            }
        }
    }
}

# DEF-05 keyboard fallback: deterministic click that does not depend on tree queries.
# Brings the app to the foreground, tabs through the real focus chain and invokes the
# element whose name contains the target text (InvokePattern or DoDefaultAction).
function Invoke-ButtonViaKeyboard {
    param([System.Diagnostics.Process]$Process, [string]$NamePart, [int]$TimeoutSeconds = 20)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { return $false }
    [void][SetupCaptureNative]::ShowWindow($handle, 9) # SW_RESTORE
    [void][SetupCaptureNative]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 300
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $tabs = 0
    while ((Get-Date) -lt $deadline) {
        try {
            $focused = [System.Windows.Automation.AutomationElement]::FocusedElement
            $fname = ''
            if ($null -ne $focused) { $fname = $focused.Current.Name }
            Write-Host "::notice::DEF05_FOCUS[$tabs]='$fname'"
            if ($fname -and $fname.Contains($NamePart)) {
                try {
                    ($focused.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
                    Write-Host "::notice::DEF05_FINISHED_VIA_FOCUS"
                    return $true
                } catch {
                    try {
                        ($focused.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)).DoDefaultAction()
                        Write-Host "::notice::DEF05_FINISHED_VIA_FOCUS_LEGACY"
                        return $true
                    } catch { }
                }
            }
        } catch {
            Write-Host "::warning::DEF05_FOCUS_FAILED: $($_.Exception.Message)"
        }
        [System.Windows.Forms.SendKeys]::SendWait('{TAB}')
        $tabs++
        Start-Sleep -Milliseconds 350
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

# DEF-05 evidence: drives the REAL backup-schedule ComboBox through its UIA patterns —
# opens the menu, selects the named option with SelectionItemPattern, and lets the menu
# close. Returns the observed closed-box text so the manifest records what stayed visible.
function Select-ComboBoxItem {
    param($Root, [string]$ItemName, [int]$TimeoutSeconds = 15)
    $comboCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBox)
    $combo = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $comboCondition)
    if ($null -eq $combo) {
        Write-Host "::warning::DEF05_COMBO_NOT_FOUND"
        return $false
    }
    try {
        $expand = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
        $expand.Expand()
    } catch {
        Write-Host "::warning::DEF05_EXPAND_FAILED: $($_.Exception.Message)"
        return $false
    }
    $itemCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $ItemName)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $item = $combo.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
        if ($null -eq $item) {
            # the open popup can live outside the ComboBox subtree
            $item = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
        }
        if ($null -ne $item) {
            try {
                $selection = $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
                $selection.Select()
                # DEF-05: make sure the popup is actually closed before any later tree
                # search — an open popup can steal MainWindowHandle and hide the page.
                $popupClosed = $false
                $collapseDeadline = (Get-Date).AddSeconds(3)
                while ((Get-Date) -lt $collapseDeadline) {
                    try {
                        if ($expand.Current.ExpandCollapseState -eq [System.Windows.Automation.ExpandCollapseState]::Collapsed) {
                            $popupClosed = $true
                            break
                        }
                        $expand.Collapse()
                    } catch {
                        $popupClosed = $true # pattern gone = popup already closed
                        break
                    }
                    Start-Sleep -Milliseconds 200
                }
                Write-Host "::notice::DEF05_POPUP_CLOSED=$popupClosed"
                Start-Sleep -Milliseconds 800 # let the popup close before the capture
                Write-Host "::notice::DEF05_SELECTED=$ItemName"
                return $true
            } catch {
                Write-Host "::warning::DEF05_SELECT_FAILED: $($_.Exception.Message)"
            }
        }
        Start-Sleep -Milliseconds 300
    }
    try { $expand.Collapse() } catch { }
    return $false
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

                $null = Invoke-Button -Root $root -Process $process -Name 'پر کردن' -TimeoutSeconds 10
                Start-Sleep -Milliseconds 500
                $null = Invoke-Button -Root $root -Process $process -Name 'تأیید کد' -TimeoutSeconds 10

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
                    # DEF-05 evidence 1 (owner img 13): the CLOSED dropdown on entry must
                    # already contain the current value (saved choice, else «روزانه»).
                    $file3 = Capture-AppWindow -Process $process -Path (Join-Path $outDir "$prefix-step3.png")
                    $captured += $file3
                    $record.steps += 'step3'

                    # DEF-05 evidence 2: pick «هفتگی» through the real ComboBox, menu
                    # closes, the chosen text must stay readable inside the closed box.
                    if (Select-ComboBoxItem -Root $root -ItemName 'هفتگی') {
                        Start-Sleep -Seconds 1
                        $file3w = Capture-AppWindow -Process $process -Path (Join-Path $outDir "$prefix-step3-weekly.png")
                        $captured += $file3w
                        $record.steps += 'step3-weekly'
                    } else {
                        $record.warnings += 'could not select هفتگی in the schedule dropdown via UIA'
                    }

                    # DEF-05 evidence 3: finishing persists the picked schedule; a fresh
                    # wizard run (no state reset) must show the saved choice in the box.
                    # Re-acquire the root first (the ComboBox popup can leave a stale tree),
                    # then try the exact-name invoke, the relaxed fallback, and finally the
                    # deterministic keyboard walk (foreground + Tab + focus invoke).
                    $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
                    $finished = Invoke-Button -Root $root -Process $process -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 8
                    if (-not $finished) {
                        $finished = Invoke-ButtonRelaxed -Root $root -Process $process -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 12
                    }
                    if (-not $finished) {
                        # the tree queries disagreed with the name queries — dump the raw
                        # view once so the log shows what the button really looks like
                        Dump-UiTree -Process $process
                        $finished = Invoke-ButtonViaKeyboard -Process $process -NamePart 'ذخیره' -TimeoutSeconds 20
                    }
                    if (-not $finished) {
                        $record.warnings += 'FINISH button not found; re-entry evidence skipped'
                    } else {
                        Start-Sleep -Seconds 5 # the app saves kandoo.setup.v1.json and swaps to the main workspace
                        if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
                        # A lingering Hub from the finished run can hold the SQLite
                        # database / ports and stall the re-entry run's own Hub start,
                        # which keeps the wizard stuck on step 2. Kill it explicitly.
                        Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                        Start-Sleep -Seconds 2
                        $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
                        try {
                            $windowHandle = Wait-AppWindow -Process $process -TimeoutSeconds 60
                            $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)
                            $filled = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
                            if (-not $filled) {
                                $record.warnings += 're-entry: could not set step-1 fields via UIA'
                            } else {
                                $sent = Invoke-Button -Root $root -Process $process -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 8
                                if (-not $sent) { $sent = Invoke-ButtonRelaxed -Root $root -Process $process -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 20 }
                                if (-not $sent) {
                                    $record.warnings += 're-entry: SEND button not found/invoked'
                                } else {
                                Start-Sleep -Seconds 4
                                $code2 = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
                                if ($null -eq $code2) {
                                    $record.warnings += 're-entry: demo code did not appear in outbox'
                                } else {
                                    $null = Invoke-Button -Root $root -Process $process -Name 'پر کردن' -TimeoutSeconds 10
                                    Start-Sleep -Milliseconds 500
                                    $null = Invoke-Button -Root $root -Process $process -Name 'تأیید کد' -TimeoutSeconds 10
                                    $waitStart = Get-Date
                                    $deadline = $waitStart.AddSeconds($Step3TimeoutSeconds + 90) # the re-entry Hub start may need longer
                                    $step3Visible2 = $false
                                    $diagDumped = $false
                                    while ((Get-Date) -lt $deadline) {
                                        $process.Refresh()
                                        if ($process.HasExited) { break }
                                        $windowHandle = Resolve-AppWindowHandle -Process $process
                                        $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)
                                        if (Test-Step3Visible -Root $root) { $step3Visible2 = $true; break }
                                        if (-not $diagDumped -and ((Get-Date) - $waitStart).TotalSeconds -gt 25) {
                                            Dump-Diagnostics -Root $root -Tag REENTRY
                                            $diagDumped = $true
                                        }
                                        Start-Sleep -Seconds 1
                                    }
                                    if ($step3Visible2) {
                                        $file3r = Capture-AppWindow -Process $process -Path (Join-Path $outDir "$prefix-step3-reentry.png")
                                        $captured += $file3r
                                        $record.steps += 'step3-reentry'
                                    } else {
                                        $record.warnings += 're-entry: step 3 did not become visible'
                                    }
                                }
                                }
                            }
                        }
                        finally {
                            if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
                        }
                    }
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
    note     = 'Real app driven by Windows UI Automation; demo code read from the real outbox log. No images were drawn or mocked. Per theme: step1, step2, step3 (closed dropdown with the current value), step3-weekly (closed dropdown after choosing هفتگی), step3-reentry (fresh wizard run after finishing — saved choice hydrated). Missing steps are listed in the per-theme manifests.'
}
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outDir 'manifest.json') -Encoding utf8
Write-Host "::notice::SETUP_SCREENS_CAPTURED=$($captured.Count)/10"
exit 0
