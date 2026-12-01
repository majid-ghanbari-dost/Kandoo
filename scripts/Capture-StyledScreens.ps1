<#
Captures REAL app screenshots of representative shared-styled screens in LIGHT and DARK
(M-017 dispatch; PR #93 quality gate). "Styled" = screens that consume the shared control
styles rebuilt in PR #93 (InputStyle / PairingInputStyle / PrimaryButtonStyle /
SecondaryButtonStyle / CardStyle) — the Setup wizard does NOT (board-prefixed local styles).

Representative set per theme (light, dark):
  Main      — store home: InputStyle fields, PrimaryButtonStyle («بارگذاری صف», «صف بازبینی (کامل)», «فهرست کالاها (واقعی)»),
              SecondaryButtonStyle, CardStyle (devices list once loaded)
  Review    — ReviewQueuePage, reached by clicking «صف بازبینی (کامل)» on Main
  Products  — ProductsPage, reached by relaunching the app (setup now persisted) and
              clicking «فهرست کالاها (واقعی)»

Flow per theme:
  1. Reset per-user setup state (fresh wizard), launch the published exe.
  2. Complete the wizard for real: fill step-1 edits in tree order, click the real
     «ارسال کد تأیید نمایشی», read the code from the real %LOCALAPPDATA%\outbox\demo-sms.log,
     click «پر کردن» + «تأیید کد», wait for the backup step, then click
     «ذخیره و ورود به برنامه» — this is the real completion path (OnFinishClicked).
  3. App navigates to MainPage (1280 x 800). Capture Main.
  4. Click «صف بازبینی (کامل)»; wait for a frame change; capture Review.
  5. Kill the app and relaunch (setup is persisted; app boots straight to Main);
     click «فهرست کالاها (واقعی)»; wait for a frame change; capture Products.
  6. A frame identical to the baseline (Main, or the relaunch frame) is deleted and
     reported — never kept as "evidence" of a screen that was never navigated to.

Advisory only (exit code is always 0): missing captures are reported honestly in
manifest.json and via ::warning:: annotations instead of failing the lane.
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
using System.Collections.Generic;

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
    if ($handle -eq [IntPtr]::Zero) { throw "no window handle to capture" }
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
    return Get-Item -LiteralPath $Path
}

function Get-FrameHash {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Capture-IfDifferent {
    param([System.Diagnostics.Process]$Process, [string]$Path, [string]$BaselineHash)
    $file = Capture-AppWindow -Process $Process -Path $Path
    $hash = Get-FrameHash -Path $file.FullName
    if ($hash -eq $BaselineHash) {
        Remove-Item -LiteralPath $file.FullName -Force -ErrorAction SilentlyContinue
        return $null
    }
    return ,@($file.FullName, $hash)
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

function Fill-Step1Fields {
    param($Root, [string[]]$Values)
    $edits = Find-EditElements -Root $Root
    Write-Host "STYLED_CAPTURE_EDITS count=$($edits.Count)"
    if ($edits.Count -lt $Values.Count) {
        Write-Host "::warning::STYLED_CAPTURE expected >= $($Values.Count) edits, found $($edits.Count)"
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

function Wait-ForButton {
    param($Process, [string]$Name, [int]$TimeoutSeconds)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $process.Refresh()
        if ($process.HasExited) { throw 'app exited while waiting for a screen' }
        $root = Get-AppRoot -Process $Process
        $button = Find-Button -Root $root -Name $Name
        if ($null -ne $button -and -not $button.Current.IsOffscreen) { return }
        Start-Sleep -Seconds 1
    }
    throw "button '$Name' did not become visible within ${TimeoutSeconds}s"
}

$captured = @()
foreach ($theme in @('light', 'dark')) {
    $record = [ordered]@{ theme = $theme; screens = @(); warnings = @() }

    Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Reset-LocalSetupState

    $env:KANDOO_THEME = $theme
    $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    try {
        [void](Wait-AppWindow -Process $process -TimeoutSeconds 60)
        $root = Get-AppRoot -Process $process

        $filled = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
        if (-not $filled) { $record.warnings += 'step-1 fields could not be filled; Main/Review/Products will be missing' }

        if (Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30) {
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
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
                if (-not $step3) {
                    $record.warnings += 'step 3 (backup) did not become visible'
                }
            }
        } else {
            $record.warnings += 'SEND button not found/invoked'
        }

        # Finish: real completion path (saves config + profile, switches to Main chrome 1280x800).
        $root = Get-AppRoot -Process $process
        if (Invoke-Button -Root $root -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 30) {
            try {
                Wait-ForButton -Process $process -Name 'صف بازبینی (کامل)' -TimeoutSeconds 45
            } catch {
                $record.warnings += "Main did not become visible within 45s: $($_.Exception.Message)"
            }
            Start-Sleep -Seconds 2

            # Main
            $mainFile = Capture-AppWindow -Process $process -Path (Join-Path $outDir "Main-$theme.png")
            $mainHash = Get-FrameHash -Path $mainFile.FullName
            $captured += $mainFile
            $record.screens += 'Main'
            Write-Host "STYLED_SCREEN_CAPTURED Main/$theme bytes=$($mainFile.Length)"

            # Review (pushed page)
            $root = Get-AppRoot -Process $process
            if (Invoke-Button -Root $root -Name 'صف بازبینی (کامل)' -TimeoutSeconds 20) {
                try {
                    $baseline = $mainHash
                    $review = $null
                    $retries = 0
                    while ($null -eq $review -and $retries -lt 3) {
                        Start-Sleep -Seconds 4
                        $review = Capture-IfDifferent -Process $process -Path (Join-Path $outDir "Review-$theme.png") -BaselineHash $baseline
                        $retries++
                    }
                    if ($review) {
                        $captured += (Get-Item -LiteralPath $review[0])
                        $record.screens += 'Review'
                        Write-Host "STYLED_SCREEN_CAPTURED Review/$theme bytes=$((Get-Item -LiteralPath $review[0]).Length)"
                    } else {
                        $record.warnings += 'Review frame identical to Main after navigation; not captured'
                    }
                } catch {
                    $record.warnings += "Review capture failed: $($_.Exception.Message)"
                }
            } else {
                $record.warnings += 'Review button not found/invoked'
            }
        } else {
            $record.warnings += 'Finish button («ذخیره و ورود به برنامه») not found/invoked'
        }
    }
    catch {
        $record.warnings += "capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
    }

    # Relaunch: setup is persisted now; the app boots straight to Main.
    Start-Sleep -Seconds 1
    $process2 = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    try {
        [void](Wait-AppWindow -Process $process2 -TimeoutSeconds 60)
        Start-Sleep -Seconds 3
        $baselineFile = Capture-AppWindow -Process $process2 -Path (Join-Path $outDir "launch-$theme.tmp.png")
        $baselineHash = Get-FrameHash -Path $baselineFile.FullName
        Remove-Item -LiteralPath $baselineFile.FullName -Force -ErrorAction SilentlyContinue

        $root = Get-AppRoot -Process $process2
        if (Invoke-Button -Root $root -Name 'فهرست کالاها (واقعی)' -TimeoutSeconds 20) {
            try {
                $products = $null
                $retries = 0
                while ($null -eq $products -and $retries -lt 4) {
                    Start-Sleep -Seconds 4
                    $products = Capture-IfDifferent -Process $process2 -Path (Join-Path $outDir "Products-$theme.png") -BaselineHash $baselineHash
                    $retries++
                }
                if ($products) {
                    $captured += (Get-Item -LiteralPath $products[0])
                    $record.screens += 'Products'
                    Write-Host "STYLED_SCREEN_CAPTURED Products/$theme bytes=$((Get-Item -LiteralPath $products[0]).Length)"
                } else {
                    $record.warnings += 'Products frame identical to the relaunch frame after navigation; not captured'
                }
            } catch {
                $record.warnings += "Products capture failed: $($_.Exception.Message)"
            }
        } else {
            $record.warnings += 'Products button not found/invoked'
        }
    }
    catch {
        $record.warnings += "relaunch capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process2.HasExited) { try { $process2.Kill($true) } catch { } }
    }

    Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
    $recordFile = Join-Path $outDir "manifest-$theme.json"
    $record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $recordFile -Encoding utf8
    if ($record.warnings.Count -gt 0) { Write-Host "::warning::styled-$theme capture warnings: $($record.warnings -join ' | ')" }
}

$summary = [pscustomobject]@{
    captured = $captured | ForEach-Object { $_.FullName }
    count    = $captured.Count
    themes   = @('light', 'dark')
    note     = 'Real published app driven through the REAL completion path (fresh wizard -> demo code from the real outbox -> finish -> Main). Screens kept only when the frame differs from the baseline; identical frames were deleted and reported. No image was drawn or mocked.'
}
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outDir 'manifest.json') -Encoding utf8
Write-Host "::notice::STYLED_SCREENS_CAPTURED=$($captured.Count)/6"
exit 0
