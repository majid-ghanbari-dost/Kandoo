<#
Captures the WINDOW CHROME of the real app (round-8 DEF-01/DEF-02/DEF-03 evidence).
Per theme (light, dark):
  Setup-<theme>.png — Setup wizard step 1 with the OS-standard caption row (the frame is
    captured with GetWindowRect + CopyFromScreen, so the title bar and caption buttons are
    included in the image).
  Main-<theme>.png  — the dashboard after the REAL completion path (fresh forced-wizard
    start -> real demo code from the outbox -> real finish -> 1280 x 800 chrome).

Advisory only: exit code is always 0; missing captures are reported honestly. Diagnostics
go to the plain log; ::notice:: is reserved for two STYLED line per theme + the summary so
annotations survive the per-step cap.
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
$outDir = Join-Path $artifactDir 'window-chrome'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$exe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    Write-Host "::warning::CHROME_CAPTURE_SKIPPED $exe not found"
    exit 0
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class ChromeCaptureNative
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
[void][ChromeCaptureNative]::SetProcessDPIAware()

function Resolve-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero) {
        $handle = [ChromeCaptureNative]::FindVisibleWindowForProcess($Process.Id)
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
            Start-Sleep -Seconds 2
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
    $rect = New-Object ChromeCaptureNative+RECT
    $null = [ChromeCaptureNative]::GetWindowRect($handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    Write-Host "CHROME_CAPTURE bounds=($($rect.Left),$($rect.Top),$width,$height)"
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
        Write-Host "CHROME_EDIT_SET ValuePattern failed for one edit: $($_.Exception.Message)"
    }
    try {
        $legacy = $Edit.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
        $legacy.SetValue($Value)
        return $true
    } catch {
        Write-Host "CHROME_EDIT_SET LegacyIAccessible failed for one edit: $($_.Exception.Message)"
    }
    return $false
}

# The UIA arbiter for "the fields landed" is the SEND click advancing to step 2, not
# ValuePattern read-back (MAUI Entry never round-trips it).
function Fill-Step1Fields {
    param($Root, [string[]]$Values, [int]$Attempts = 6)
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        $edits = Find-EditElements -Root $Root
        Write-Host "CHROME_EDITS attempt=$attempt count=$($edits.Count)"
        if ($edits.Count -ge $Values.Count) {
            for ($i = 0; $i -lt $Values.Count; $i++) { [void](Set-EditValueAt -Edit $edits[$i] -Value $Values[$i]) }
            return $true
        }
        Start-Sleep -Seconds 2
        $Root = Get-AppRoot -Process $script:CurrentProcess
    }
    return $false
}

function Find-Button {
    param($Root, [string]$Name)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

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
                Write-Host "CHROME_INVOKE failed for '$Name': $($_.Exception.Message)"
                return $false
            }
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Reset-LocalSetupState {
    $localAppData = [Environment]::GetFolderPath('LocalApplicationData')
    foreach ($file in 'kandoo.setup.v1.json', 'kandoo.device-token.v1.json', 'kandoo.hub-url.v1.txt', 'kandoo.local-profile.role.v1', 'kandoo.local-profile.role.v1.json') {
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
            }
        } catch { }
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

    Write-Host "CHROME_THEME $theme start"
    $env:KANDOO_THEME = $theme
    $env:KANDOO_FORCE_SETUP = '1' # force the wizard START so the completing launch is deterministic
    $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $process
    try {
        [void](Wait-AppWindow -Process $process -TimeoutSeconds 60)
        $root = Get-AppRoot -Process $process

        # 1) Setup capture: frame includes the title bar + caption row.
        $setupFile = Capture-AppWindow -Process $process -Path (Join-Path $outDir "Setup-$theme.png")
        $captured += $setupFile
        $record.screens += 'Setup'
        Write-Host "CHROME_CAPTURED Setup/$theme bytes=$($setupFile.Length)"

        $filled = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
        if (-not $filled) { $record.warnings += 'step-1 fields not found; Main capture will be missing' }

        # 2) Advance through the real pairing flow.
        $sendOk = Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30
        if ($sendOk) {
            for ($retry = 0; $retry -lt 3; $retry++) {
                $advanced = $false
                for ($wait = 0; $wait -lt 5; $wait++) {
                    Start-Sleep -Seconds 3
                    $rootCheck = Get-AppRoot -Process $process
                    if (Test-ElementExists -Root $rootCheck -Name 'پر کردن') { $advanced = $true; break }
                }
                if ($advanced) { break }
                Write-Host "CHROME_SEND_LOST-$theme step 1 still visible; re-invoking SEND (retry $retry)"
                [void](Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 10)
            }
        } else {
            $record.warnings += 'SEND button not found/invoked'
        }

        if ($sendOk) {
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) {
                $record.warnings += "demo code did not appear in the outbox within ${Step2TimeoutSeconds}s"
                if (Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'ارسال دوباره کد نمایشی' -TimeoutSeconds 10) {
                    Start-Sleep -Seconds 2
                    $code = Wait-DemoCodeInOutbox -TimeoutSeconds 30
                }
            }
            if ($null -eq $code) {
                $record.warnings += 'STEP-2_UNREACHABLE'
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
        }

        # 3) Finish through the real path; the app swaps to the main 1280 x 800 chrome.
        $root = Get-AppRoot -Process $process
        if (Invoke-Button -Root $root -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 30) {
            $deadline = (Get-Date).AddSeconds($NavigateSeconds)
            $mainMarker = $false
            while ((Get-Date) -lt $deadline) {
                $process.Refresh()
                if ($process.HasExited) { break }
                try {
                    $root = Get-AppRoot -Process $process
                    if ((Test-ElementExists -Root $root -Name 'صف بازبینی (کامل)') -or
                        (Test-ElementExists -Root $root -Name 'صفحهٔ کامل صف بازبینی با اصلاح و صدور')) { $mainMarker = $true; break }
                } catch { }
                Start-Sleep -Seconds 1
            }
            if ($mainMarker) {
                Start-Sleep -Seconds 2
                $mainFile = Capture-AppWindow -Process $process -Path (Join-Path $outDir "Main-$theme.png")
                $captured += $mainFile
                $record.screens += 'Main'
                Write-Host "CHROME_CAPTURED Main/$theme bytes=$($mainFile.Length)"
            } else {
                $record.warnings += 'Main did not load within the navigation window'
            }
        } else {
            $record.warnings += 'Finish button not found/invoked'
        }
    }
    catch {
        $record.warnings += "capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    }

    $files = (Get-ChildItem -LiteralPath $outDir -Filter "*-$theme.png" | ForEach-Object { "$($_.Name)($($_.Length))" }) -join ','
    if ($record.warnings.Count -gt 0) { Write-Host "::warning::chrome-$theme capture warnings: $($record.warnings -join ' | ')" }
    Write-Host "::notice::CHROME_RESULT-$theme screens=$($record.screens -join '+') files=$files warnings=$($record.warnings.Count)"
}

$summary = [pscustomobject]@{
    captured = @($captured | ForEach-Object { $_.Name })
    count    = $captured.Count
    note     = 'Full-window frames (GetWindowRect) of the real published app in light and dark: Setup step 1, then the dashboard after the real completion path. Title bar and caption row are part of the image. No mock, no crop.'
}
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outDir 'manifest.json') -Encoding utf8
Write-Host "::notice::CHROME_SCREENS_CAPTURED=$($captured.Count)/4"
exit 0
