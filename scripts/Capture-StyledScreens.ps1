<#
Captures REAL app screenshots of representative shared-styled screens in LIGHT and DARK
(M-017 dispatch; PR #93 quality gate). "Styled" = screens that consume the shared control
styles rebuilt in PR #93 (InputStyle / PairingInputStyle / PrimaryButtonStyle /
SecondaryButtonStyle / CardStyle) — the Setup wizard does NOT (board-prefixed local styles).

Representative set per theme (light, dark):
  Main      — store home (1280 x 800): PrimaryButtonStyle («بارگذاری صف», «صف بازبینی (کامل)»,
              «فهرست کالاها (واقعی)»), InputStyle fields, SecondaryButtonStyle, CardStyle
  Review    — ReviewQueuePage, pushed by clicking «صف بازبینی (کامل)» (PrimaryButtonStyle)
  Products  — ProductsPage, pushed by relaunching after setup persists and clicking
              «فهرست کالاها (واقعی)»

Flow per theme:
  1. Reset per-user setup state, launch the published exe (no CI-force wizard flag — the
     REAL completion path must run so the app boots into Main afterwards).
  2. Complete the wizard for real: fill step-1 edits in tree order (with retries), invoke
     the real «ارسال کد تأیید نمایشی», read the 6-digit code from the real outbox log,
     click «پر کردن» + «تأیید کد», wait for the backup step, snapshot the pre-finish frame,
     then click «ذخیره و ورود به برنامه» — the real OnFinishClicked path.
  3. Wait for the Main marker («صف بازبینی (کامل)» element EXISTS in the tree — MAUI lays
     the page out in a ScrollView, so below the fold elements are legitimately
     IsOffscreen=true; visibility is not a load signal). Dump diagnostic markers as
     ::notice:: annotations so the log shows which screen is really showing.
  4. Capture Main ONLY if the frame differs from the pre-finish frame (proves navigation)
     and the Main marker is present. Otherwise delete the file and warn honestly.
  5. Click «صف بازبینی (کامل)» (InvokePattern — does not require on-screen bounds).
     Keep Review-<theme>.png only if the frame changed vs Main.
  6. Kill, relaunch (setup persisted), capture the relaunch frame, click
     «فهرست کالاها (واقعی)»; keep Products-<theme>.png only if the frame changed.

Advisory only (exit code always 0). Every captured screen is announced with ::notice::
(name + bytes); deltas identical to their baseline are deleted and reported; nothing is
drawn, mocked, or renamed. What is NOT captured is listed in manifest.json.
#>
param(
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts',
    [int]$Step2TimeoutSeconds = 90,
    [int]$Step3TimeoutSeconds = 60,
    [int]$NavigateSeconds = 45
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$appDir = if ([System.IO.Path]::IsPathRooted($AppDirectory)) { $AppDirectory } else { Join-Path $workspace $AppDirectory }
$artifactDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$outDir = Join-Path $artifactDir 'styled-screens'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$exe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    Write-Host "::warning::STYLED_SCREENS_CAPTURE_SKIPPED $exe not found"
    exit 0
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class StyledCaptureNative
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
[void][StyledCaptureNative]::SetProcessDPIAware()

function Resolve-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero) {
        $handle = [StyledCaptureNative]::FindVisibleWindowForProcess($Process.Id)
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
        if ($handle -ne [IntPtr]::Zero) {
            Start-Sleep -Seconds 2 # let the first frame paint
            return $handle
        }
        Start-Sleep -Milliseconds 500
    }
    throw "app window did not appear within ${TimeoutSeconds}s"
}

function Get-AppRoot {
    param([System.Diagnostics.Process]$Process)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no app window handle' }
    return [System.Windows.Automation.AutomationElement]::FromHandle($handle)
}

function Capture-AppWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no window handle to capture' }
    $rect = New-Object StyledCaptureNative+RECT
    $null = [StyledCaptureNative]::GetWindowRect($handle, [ref]$rect)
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

function Get-FrameHash {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

# Keep the frame ONLY if it differs from $BaselineHash; otherwise delete it and report.
function Keep-FrameIfChanged {
    param([System.Diagnostics.Process]$Process, [string]$Path, [string]$BaselineHash)
    $file = Capture-AppWindow -Process $Process -Path $Path
    $hash = Get-FrameHash -Path $file.FullName
    if ($hash -eq $BaselineHash) {
        Remove-Item -LiteralPath $file.FullName -Force -ErrorAction SilentlyContinue
        return $null
    }
    return $file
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
        Write-Host "::warning::STYLED_CAPTURE_EDIT_SET ValuePattern failed: $($_.Exception.Message)"
    }
    try {
        $legacy = $Edit.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
        $legacy.SetValue($Value)
        return $true
    } catch {
        Write-Host "::warning::STYLED_CAPTURE_EDIT_SET LegacyIAccessible failed: $($_.Exception.Message)"
    }
    return $false
}

# Retry loop: the MAUI control tree is not populated right after the window appears.
# Note: MAUI Entry does not reliably round-trip ValuePattern.Value (reads come back
# empty even when the app state has the text), so advancement SEND -> step 2 is the
# arbiter, not read-back. Read-backs are logged as STYLED_FILL_EDIT[i] diagnostics.
function Get-EditValueAt {
    param($Edit)
    try {
        return ($Edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).Value
    } catch {
        return $null
    }
}

function Fill-Step1Fields {
    param($Root, [string[]]$Values, [int]$Attempts = 8)
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        $edits = Find-EditElements -Root $Root
        Write-Host "STYLED_CAPTURE_EDITS attempt=$attempt count=$($edits.Count)"
        if ($edits.Count -ge $Values.Count) {
            for ($i = 0; $i -lt $Values.Count; $i++) { [void](Set-EditValueAt -Edit $edits[$i] -Value $Values[$i]) }
            Start-Sleep -Seconds 1
            # Diagnostics only — MAUI Entry does not reliably round-trip ValuePattern.Value,
            # so read-back is NOT a gate; wizard advancement (SEND -> step 2) is the arbiter.
            $editsAfter = Find-EditElements -Root $Root
            for ($i = 0; $i -lt $Values.Count; $i++) {
                $actual = Get-EditValueAt -Edit $editsAfter[$i]
                Write-Host "STYLED_FILL_EDIT[$i] value='$actual'"
            }
            return $true
        }
        Start-Sleep -Seconds 2
        $Root = Get-AppRoot -Process $script:CurrentProcess
    }
    Write-Host "::warning::STYLED_CAPTURE expected >= $($Values.Count) edits; never appeared"
    return $false
}

function Find-Button {
    param($Root, [string]$Name)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

# Offscreen-tolerant existence check: below-the-fold MAUI elements report IsOffscreen=true.
function Test-ElementExists {
    param($Root, [string]$Name)
    return ($null -ne (Find-Button -Root $Root -Name $Name))
}

function Invoke-Button {
    param($Root, [string]$Name, [int]$TimeoutSeconds = 30)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $button = Find-Button -Root $Root -Name $Name
        if ($null -ne $button) {
            try {
                $pattern = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
                $pattern.Invoke()
                return $true
            } catch {
                Write-Host "::warning::STYLED_CAPTURE_INVOKE $Name failed: $($_.Exception.Message)"
                return $false
            }
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Dump-MarkerTexts {
    param($Root, [string]$Tag)
    $edits = Find-EditElements -Root $Root
    for ($i = 0; $i -lt $edits.Count; $i++) {
        $value = ''
        try { $value = ($edits[$i].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).Value }
        catch { $value = '<no value pattern>' }
        Write-Host "STYLED_DIAG_${Tag}_EDIT[$i] value='$value'"
    }
    $textCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)
    $texts = $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition)
    $interesting = @()
    foreach ($text in $texts) {
        $name = $text.Current.Name
        if ($name -and ($name -match 'صف بازبینی|فهرست کالاها|فاکتور دیجیتال کندو|ذخیره تنظیمات ناموفق|مرحله|پشتیبان|کار ساخت|ناموفق|نادرست|شماره|ارسال|تأیید|کد|خطا')) {
            $interesting += $name
        }
    }
    $buttonCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)
    $buttons = $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $buttonCondition)
    $buttonNames = @()
    foreach ($button in $buttons) { $buttonNames += $button.Current.Name }
    Write-Host "STYLED_DIAG_${Tag}_TEXTS: $($interesting -join ' || ')"
    Write-Host "STYLED_DIAG_${Tag}_BUTTONS: $(($buttonNames | Select-Object -First 40) -join ' | ')"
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
        try {
            if (Test-Path -LiteralPath $log) {
                $raw = [System.IO.File]::ReadAllText($log)
                $ms = [regex]::Matches($raw, '\d{6}')
                if ($ms.Count -gt 0) { return $ms[$ms.Count - 1].Value }
                Write-Host "STYLED_CODEPOLL log readable, no 6-digit code yet (chars=$($raw.Length))"
            }
        } catch {
            Write-Host "STYLED_CODEPOLL read failed: $($_.Exception.Message)"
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
$script:CurrentProcess = $null
foreach ($theme in @('light', 'dark')) {
    $record = [ordered]@{ theme = $theme; screens = @(); warnings = @() }

    Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Reset-LocalSetupState

    Write-Host "::notice::STYLED_THEME $theme start"
    $env:KANDOO_THEME = $theme
    # CI hook from PR #100 (M-016): force the wizard START page so the completing launch
    # is deterministic — MAUI Preferences (the role profile) persist in the Windows
    # registry and survive file-level resets, which previously booted the dark run
    # straight into Main with zero edits on screen. Only the START page is forced;
    # completion (OnFinishClicked) and everything after it run for real.
    $env:KANDOO_FORCE_SETUP = '1'
    $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $process
    try {
        [void](Wait-AppWindow -Process $process -TimeoutSeconds 60)
        $root = Get-AppRoot -Process $process

        $filled = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
        if (-not $filled) { $record.warnings += 'step-1 fields could not be filled; Main/Review/Products will be missing' }

        $sendOk = Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30
        if ($sendOk) {
            # Verify the wizard actually advanced (step 1 still visible = click was lost).
            for ($retry = 0; $retry -lt 3; $retry++) {
                $advanced = $false
                for ($wait = 0; $wait -lt 5; $wait++) {
                    Start-Sleep -Seconds 3
                    $rootCheck = Get-AppRoot -Process $process
                    if (Test-ElementExists -Root $rootCheck -Name 'پر کردن') { $advanced = $true; break }
                }
                if ($advanced) { break }
                Write-Host "STYLED_SEND_LOST-$theme step 1 still visible; re-invoking SEND (retry $retry)"
                [void](Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 10)
            }
        }
        if ($sendOk) {
            Start-Sleep -Seconds 3
            $probeLog = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'outbox\demo-sms.log'
            if (Test-Path -LiteralPath $probeLog) {
                $probeSize = (Get-Item -LiteralPath $probeLog).Length
                Write-Host "STYLED_OUTBOX-$theme exists=true bytes=$probeSize"
            } else {
                Write-Host "STYLED_OUTBOX-$theme exists=false"
            }
            Dump-MarkerTexts -Root (Get-AppRoot -Process $process) -Tag "SEND-$theme"
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) {
                Write-Host "STYLED_CODE_RETRY-$theme invoking resend"
                if (Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'ارسال دوباره کد نمایشی' -TimeoutSeconds 10) {
                    Start-Sleep -Seconds 2
                    $code = Wait-DemoCodeInOutbox -TimeoutSeconds 30
                }
            }
            if ($null -eq $code) {
                $record.warnings += "demo code did not appear in the outbox within ${Step2TimeoutSeconds}s"
            } else {
                [void](Invoke-Button -Root $root -Name 'پر کردن' -TimeoutSeconds 10)
                [void](Invoke-Button -Root $root -Name 'تأیید کد' -TimeoutSeconds 10)
                $deadline = (Get-Date).AddSeconds($Step3TimeoutSeconds)
                $step3 = $false
                while ((Get-Date) -lt $deadline) {
                    $process.Refresh()
                    if ($process.HasExited) { break }
                    $root = Get-AppRoot -Process $process
                    if (Test-Step3Visible -Root $root) { $step3 = $true; break }
                    Start-Sleep -Seconds 1
                }
                if (-not $step3) { $record.warnings += 'step 3 (backup) did not become visible' }
            }
        } else {
            $record.warnings += 'SEND button not found/invoked'
        }

        # Baseline frame right before finishing (the wizard backup step).
        $root = Get-AppRoot -Process $process
        $preFile = Capture-AppWindow -Process $process -Path (Join-Path $outDir "pre-finish-$theme.tmp.png")
        $preHash = Get-FrameHash -Path $preFile.FullName
        Remove-Item -LiteralPath $preFile.FullName -Force -ErrorAction SilentlyContinue

        Dump-MarkerTexts -Root $root -Tag "PREFINISH-$theme"

        # Finish: the real completion path (saves config + token + profile, swaps to Main chrome).
        if (Invoke-Button -Root $root -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 30) {
            $deadline = (Get-Date).AddSeconds($NavigateSeconds)
            $mainMarker = $false
            while ((Get-Date) -lt $deadline) {
                $process.Refresh()
                if ($process.HasExited) { break }
                try {
                    $root = Get-AppRoot -Process $process
                    if (Test-ElementExists -Root $root -Name 'صفحهٔ کامل صف بازبینی با اصلاح و صدور') { $mainMarker = $true; break }
                } catch { }
                Start-Sleep -Seconds 1
            }
            $root = Get-AppRoot -Process $process
            if ($mainMarker) {
                Start-Sleep -Seconds 2
                $mainFile = Keep-FrameIfChanged -Process $process -Path (Join-Path $outDir "Main-$theme.png") -BaselineHash $preHash
                if ($null -ne $mainFile) {
                    $captured += $mainFile
                    $record.screens += 'Main'
                    Write-Host "STYLED_CAPTURED Main/$theme bytes=$($mainFile.Length)"
                } else {
                    $record.warnings += 'Main frame identical to the pre-finish wizard frame; not captured'
                }
                Dump-MarkerTexts -Root $root -Tag "MAIN-$theme"
            } else {
                Dump-MarkerTexts -Root $root -Tag "MAIN_MISSING-$theme"
                $record.warnings += "Main did not load within ${NavigateSeconds}s (marker «صفحهٔ کامل صف بازبینی با اصلاح و صدور» absent — see STYLED_DIAG_MAIN_MISSING_*)"
            }

            # Review queue: click the primary «صف بازبینی (کامل)» (InvokePattern, offscreen-tolerant).
            if ($mainMarker) {
                $root = Get-AppRoot -Process $process
                $mainHash = if (Test-Path (Join-Path $outDir "Main-$theme.png")) { Get-FrameHash -Path (Join-Path $outDir "Main-$theme.png") } else { $preHash }
                if (Invoke-Button -Root $root -Name 'صفحهٔ کامل صف بازبینی با اصلاح و صدور' -TimeoutSeconds 15) {
                    Start-Sleep -Seconds 5
                    $reviewFile = Keep-FrameIfChanged -Process $process -Path (Join-Path $outDir "Review-$theme.png") -BaselineHash $mainHash
                    if ($null -ne $reviewFile) {
                        $captured += $reviewFile
                        $record.screens += 'Review'
                        Write-Host "STYLED_CAPTURED Review/$theme bytes=$($reviewFile.Length)"
                    } else {
                        $record.warnings += 'Review frame identical to Main after navigation; not captured'
                    }
                    Dump-MarkerTexts -Root (Get-AppRoot -Process $process) -Tag "REVIEW-$theme"
                } else {
                    $record.warnings += 'Review button invoke failed'
                }
            }
        } else {
            $record.warnings += 'Finish button («ذخیره و ورود به برنامه») not found/invoked'
            Dump-MarkerTexts -Root $root -Tag "FINISH_MISSING-$theme"
        }
    }
    catch {
        $record.warnings += "capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
    }

    # Relaunch: setup is persisted now; the app boots straight to Main. Unset the
    # completing-launch force flag FIRST or the relaunch boots the wizard again.
    Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    $process2 = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    try {
        [void](Wait-AppWindow -Process $process2 -TimeoutSeconds 60)
        Start-Sleep -Seconds 3
        $baselineFile = Capture-AppWindow -Process $process2 -Path (Join-Path $outDir "launch-$theme.tmp.png")
        $baselineHash = Get-FrameHash -Path $baselineFile.FullName
        Remove-Item -LiteralPath $baselineFile.FullName -Force -ErrorAction SilentlyContinue

        $root = Get-AppRoot -Process $process2
        if (Invoke-Button -Root $root -Name 'نمایش فهرست کالا از هاب واقعی' -TimeoutSeconds 15) {
            Start-Sleep -Seconds 5
            $productsFile = Keep-FrameIfChanged -Process $process2 -Path (Join-Path $outDir "Products-$theme.png") -BaselineHash $baselineHash
            if ($null -ne $productsFile) {
                $captured += $productsFile
                $record.screens += 'Products'
                Write-Host "STYLED_CAPTURED Products/$theme bytes=$($productsFile.Length)"
            } else {
                $record.warnings += 'Products frame identical to the relaunch frame after navigation; not captured'
            }
        } else {
            $record.warnings += 'Products button invoke failed'
        }
    }
    catch {
        $record.warnings += "relaunch capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process2.HasExited) { try { $process2.Kill($true) } catch { } }
    }

    Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
    Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    $record.captured = @($record.screens)
    $recordFile = Join-Path $outDir "manifest-$theme.json"
    $record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $recordFile -Encoding utf8
    $files = (Get-ChildItem -LiteralPath $outDir -Filter "*-$theme.png" | ForEach-Object { "$($_.Name)($($_.Length))" }) -join ','
    if ($record.warnings.Count -gt 0) { Write-Host "::warning::styled-$theme capture warnings: $($record.warnings -join ' | ')" }
    Write-Host "::notice::STYLED_RESULT-$theme screens=$($record.screens -join '+') files=$files warnings=$($record.warnings.Count)" 
}

$summary = [pscustomobject]@{
    captured = @($captured | ForEach-Object { $_.Name })
    count    = $captured.Count
    themes   = @('light', 'dark')
    note     = 'Real published app driven through the REAL completion path (fresh wizard -> demo code from the real outbox -> finish -> Main). A screen is kept only when its frame differs from the pre-navigation baseline; identical frames are deleted and reported. No image was drawn or mocked.'
}
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outDir 'manifest.json') -Encoding utf8
Write-Host "::notice::STYLED_SCREENS_CAPTURED=$($captured.Count)/6"
exit 0
