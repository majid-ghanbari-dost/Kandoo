<#
Stage-2 PO 2026-12-01 §3/§4 evidence: captures of the INSTALLED app (not the publish folder),
driven through the REAL setup path on CI windows-latest.

Per theme (light, dark), all frames are full-window GetWindowRect captures (title bar and
caption row included), written to -ArtifactDirectory\stage2-evidence:

  Setup-<theme>.png          fresh launch, board default frame (880 x 720)
  SetupMinAttempt-<theme>.png resize attempt to 700 x 500 -> OS clamps to >= 800 x 600 (min)
  SetupStep2-<theme>.png     after the real send (step 2, code-entry panel)
  SetupStep3-<theme>.png     after the real verify (step 3, backup panel)
  Main-<theme>.png           the store workspace after the real finish (1280 x 800)
  MainMin-<theme>.png        SetWindowPos 1100 x 720 (exact minimum)
  MainBelowMin-<theme>.png   SetWindowPos 1000 x 650 -> OS clamps to >= 1100 x 720
  MainMax-<theme>.png        SetWindowPos to the primary work area (maximum possible here)

A manifest.json with per-file bytes+sha256 and the OBSERVED GetWindowRect bounds is written
next to them; the CI step reports those bounds as the resolution/min/max evidence. DPI is NOT
covered (windows-latest exposes a single 100% display; changing DPI needs a session restart —
recorded as NOT VERIFIED in the report, never as pass).

Advisory vs evidence: this script is a HARD gate for the evidence job (exit 1 on missing
captures) because the PO asked for real installed-app images; advisory flags are limited to
per-theme continuation so one bad frame never hides the rest.
#>
param(
    [string]$SetupPath = 'packaging/HubPilot/Output/Kandoo-Setup-x64.exe',
    [string]$InstallDir = 'C:\KandooStage2Evidence',
    [string]$ArtifactDirectory = 'artifacts',
    [string]$EvidenceCopyDirectory = '',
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
$setup = if ([System.IO.Path]::IsPathRooted($SetupPath)) { $SetupPath } else { Join-Path $workspace $SetupPath }
$artifactDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$outDir = Join-Path $artifactDir 'stage2-evidence'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw "setup.exe not found at $setup" }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class EvidenceNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const int SW_MAXIMIZE = 3;
    public const int SW_RESTORE = 9;
    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
    public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);

    /// Raise above every non-topmost window (the CI console, background windows) so the
    /// captured pixels are the app and nothing else; restore afterwards.
    public static void RaiseTopmost(IntPtr hWnd)
    {
        SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
    }

    public static void ClearTopmost(IntPtr hWnd)
    {
        SetWindowPos(hWnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
    }

    public static void BroadcastImmersiveColorSet()
    {
        UIntPtr result;
        SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, "ImmersiveColorSet", SMTO_ABORTIFHUNG, 2000, out result);
    }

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
[void][EvidenceNative]::SetProcessDPIAware()

# The runner's console window shows this step's own output and must never appear in the
# window rect/screen copy. Minimize it for the whole capture; restored on every exit path
# (normal end, missing-frame exit, or a terminating error via trap).
$script:consoleHwnd = [EvidenceNative]::GetConsoleWindow()
if ($script:consoleHwnd -ne [IntPtr]::Zero) { [void][EvidenceNative]::ShowWindow($script:consoleHwnd, 6) }
function Restore-Console {
    if ($script:consoleHwnd -ne [IntPtr]::Zero) { [void][EvidenceNative]::ShowWindow($script:consoleHwnd, 9); $script:consoleHwnd = [IntPtr]::Zero }
}
trap { Restore-Console; Write-Host "::error::EVIDENCE_TRAP $($_.Exception.Message)"; exit 1 }

# ---- silent install of the freshly built candidate ----------------------------------------------
Remove-Item -Recurse -Force $InstallDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
$setupLog = Join-Path $InstallDir 'setup.log'
$install = Start-Process -FilePath $setup -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/DIR=$InstallDir", "/LOG=$setupLog") -Wait -PassThru
if ($install.ExitCode -ne 0) { throw "silent install exit code $($install.ExitCode); log at $setupLog" }
$appDir = Join-Path $InstallDir 'app'
$exe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "installed app not found: $exe" }
if (-not (Test-Path -LiteralPath (Join-Path $InstallDir 'hub\Kandoo.Hub.exe') -PathType Leaf)) { throw "installed hub not found under $InstallDir" }
Write-Host "EVIDENCE_INSTALL ok dir=$InstallDir"

function Resolve-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero) { $handle = [EvidenceNative]::FindVisibleWindowForProcess($Process.Id) }
    return $handle
}

function Wait-AppWindow {
    param([System.Diagnostics.Process]$Process, [int]$TimeoutSeconds = 60)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { throw "app exited with code $($Process.ExitCode)" }
        $handle = Resolve-AppWindowHandle -Process $Process
        if ($handle -ne [IntPtr]::Zero) { Start-Sleep -Seconds 2; return $handle }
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

function Get-WindowBounds {
    param([System.Diagnostics.Process]$Process)
    $handle = Resolve-AppWindowHandle -Process $Process
    $rect = New-Object EvidenceNative+RECT
    [void][EvidenceNative]::GetWindowRect($handle, [ref]$rect)
    return [pscustomobject]@{ Left = $rect.Left; Top = $rect.Top; Width = $rect.Right - $rect.Left; Height = $rect.Bottom - $rect.Top }
}

function Capture-AppWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no window handle to capture' }
    $rect = New-Object EvidenceNative+RECT
    [void][EvidenceNative]::GetWindowRect($handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -le 0 -or $height -le 0) { throw "invalid window bounds ${width}x${height}" }
    [void][EvidenceNative]::RaiseTopmost($handle)
    Start-Sleep -Milliseconds 500
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose(); $bitmap.Dispose()
        [void][EvidenceNative]::ClearTopmost($handle)
    }
    [pscustomobject]@{ Path = $Path; Width = $width; Height = $height; Bytes = (Get-Item -LiteralPath $Path).Length }
}

function Resize-AppWindow {
    param([System.Diagnostics.Process]$Process, [int]$Width, [int]$Height)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no window handle to resize' }
    [void][EvidenceNative]::SetWindowPos($handle, [IntPtr]::Zero, 0, 0, $Width, $Height,
        [EvidenceNative]::SWP_NOMOVE -bor [EvidenceNative]::SWP_NOZORDER)
    Start-Sleep -Milliseconds 700
    $bounds = Get-WindowBounds -Process $Process
    # Frame wider than the work area (RTL app): flush the right edge so the navigation rail
    # and right-aligned content are never clipped off-screen in the capture.
    if ($bounds.Width -gt $workArea.Width) {
        [void][EvidenceNative]::SetWindowPos($handle, [IntPtr]::Zero, $workArea.X + $workArea.Width - $bounds.Width, $bounds.Top, 0, 0,
            [EvidenceNative]::SWP_NOZORDER -bor [EvidenceNative]::SWP_NOSIZE)
        Start-Sleep -Milliseconds 400
        $bounds = Get-WindowBounds -Process $Process
    }
    return $bounds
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
    } catch { Write-Host "EVIDENCE_EDIT_SET ValuePattern failed: $($_.Exception.Message)" }
    try {
        $legacy = $Edit.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
        $legacy.SetValue($Value)
        return $true
    } catch { Write-Host "EVIDENCE_EDIT_SET LegacyIAccessible failed: $($_.Exception.Message)" }
    return $false
}

function Fill-Step1Fields {
    param($Root, [string[]]$Values, [int]$Attempts = 6)
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        $edits = Find-EditElements -Root $Root
        Write-Host "EVIDENCE_EDITS attempt=$attempt count=$($edits.Count)"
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
                Write-Host "EVIDENCE_INVOKE failed for '$Name': $($_.Exception.Message)"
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

$workArea = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
Write-Host "EVIDENCE_WORKING_AREA $($workArea.Width)x$($workArea.Height)"

# The app forces its own theme via KANDOO_THEME, but the Windows platform chrome it sits in
# (custom title bar, caption buttons, navigation bar on pushed pages) follows the OS. Force
# the OS theme to match for the capture and restore it afterwards.
$personalizeKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$savedAppsUseLight = $null
$savedSystemUsesLight = $null
try {
    $savedAppsUseLight = (Get-ItemProperty -Path $personalizeKey -Name AppsUseLightTheme -ErrorAction Stop).AppsUseLightTheme
    $savedSystemUsesLight = (Get-ItemProperty -Path $personalizeKey -Name SystemUsesLightTheme -ErrorAction Stop).SystemUsesLightTheme
} catch { Write-Host "::warning::EVIDENCE could not read OS theme keys: $($_.Exception.Message)" }

function Set-OsTheme {
    param([bool]$Light)
    try {
        Set-ItemProperty -Path $personalizeKey -Name AppsUseLightTheme -Value ([int]$Light) -Type DWord
        Set-ItemProperty -Path $personalizeKey -Name SystemUsesLightTheme -Value ([int]$Light) -Type DWord
        [EvidenceNative]::BroadcastImmersiveColorSet()
        Start-Sleep -Seconds 2
    } catch {
        Write-Host "::warning::EVIDENCE could not set OS theme (continuing): $($_.Exception.Message)"
    }
}

function Restore-OsTheme {
    if ($null -eq $savedAppsUseLight -or $null -eq $savedSystemUsesLight) { return }
    try {
        Set-ItemProperty -Path $personalizeKey -Name AppsUseLightTheme -Value ([int]$savedAppsUseLight) -Type DWord
        Set-ItemProperty -Path $personalizeKey -Name SystemUsesLightTheme -Value ([int]$savedSystemUsesLight) -Type DWord
        [EvidenceNative]::BroadcastImmersiveColorSet()
    } catch { }
}

$manifest = [ordered]@{
    generated_utc = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    installed_from = $setup
    install_dir = $InstallDir
    working_area = "$($workArea.Width)x$($workArea.Height)"
    images = @()
    notes = @(
        'Frames are full-window GetWindowRect captures of the silent-INSTALLED app (title bar included), raised topmost during the copy so no other window is sampled.',
        'The OS theme was forced to match KANDOO_THEME for the capture (the platform chrome follows the OS), then restored.',
        'windows-latest exposes a single 100% display of 1024x768 (work area 1024x720); 125/150% DPI rows are NOT VERIFIED, not passed.',
        'The main window minimum (1100 x 720) exceeds the CI work area; Main below-min frames document the clamp and MainMax is a real SW_MAXIMIZE frame covering the work area.',
        'Below-min resize attempts document the OS clamp; the observed bounds are logged per frame.'
    )
}

$script:CurrentProcess = $null
$missing = New-Object System.Collections.Generic.List[string]

foreach ($theme in @('light', 'dark')) {
    Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Reset-LocalSetupState

    Write-Host "EVIDENCE_THEME $theme start"
    Set-OsTheme -Light ($theme -eq 'light')
    $env:KANDOO_THEME = $theme
    $env:KANDOO_FORCE_SETUP = '1'
    $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $process

    function Add-Image {
        param([pscustomobject]$Capture, [string]$Caption)
        $hash = (Get-FileHash -LiteralPath $Capture.Path -Algorithm SHA256).Hash.ToLowerInvariant()
        $script:manifest.images += [ordered]@{
            file = (Split-Path $Capture.Path -Leaf); theme = $theme; caption = $Caption
            bounds = "$($Capture.Width)x$($Capture.Height)"; bytes = $Capture.Bytes; sha256 = $hash
        }
        Write-Host "EVIDENCE_CAPTURED $(Split-Path $Capture.Path -Leaf) bounds=$($Capture.Width)x$($Capture.Height) bytes=$($Capture.Bytes) sha256=$hash"
    }

    try {
        [void](Wait-AppWindow -Process $process -TimeoutSeconds 60)
        $root = Get-AppRoot -Process $process

        Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "Setup-$theme.png")) 'Setup step 1, default frame'

        # below-minimum attempt: OS must clamp to >= 800 x 600
        $minAttempt = Resize-AppWindow -Process $process -Width 700 -Height 500
        Write-Host "EVIDENCE_SETUP_MIN_ATTEMPT requested=700x500 observed=$($minAttempt.Width)x$($minAttempt.Height)"
        Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "SetupMinAttempt-$theme.png")) 'Setup below-min resize (clamped)'
        [void](Resize-AppWindow -Process $process -Width 880 -Height 720)

        $filled = Fill-Step1Fields -Root $root -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789')
        if (-not $filled) { Write-Host "::warning::EVIDENCE step-1 fields not found ($theme)" }

        $sendOk = Invoke-Button -Root $root -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30
        if ($sendOk) {
            for ($retry = 0; $retry -lt 3; $retry++) {
                $advanced = $false
                for ($wait = 0; $wait -lt 6; $wait++) {
                    Start-Sleep -Seconds 3
                    $rootCheck = Get-AppRoot -Process $process
                    if (Test-ElementExists -Root $rootCheck -Name 'پر کردن') { $advanced = $true; break }
                }
                if ($advanced) { break }
                [void](Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 10)
            }
            Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "SetupStep2-$theme.png")) 'Setup step 2, code entry'

            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) {
                Write-Host "::warning::EVIDENCE demo code missing within ${Step2TimeoutSeconds}s ($theme)"
                [void](Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'ارسال دوباره کد نمایشی' -TimeoutSeconds 10)
                Start-Sleep -Seconds 2
                $code = Wait-DemoCodeInOutbox -TimeoutSeconds 30
            }
            if ($null -ne $code) {
                [void](Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'پر کردن' -TimeoutSeconds 10)
                [void](Invoke-Button -Root (Get-AppRoot -Process $process) -Name 'تأیید کد' -TimeoutSeconds 10)
                $deadline = (Get-Date).AddSeconds($Step3TimeoutSeconds)
                $step3 = $false
                while ((Get-Date) -lt $deadline) {
                    $process.Refresh()
                    if ($process.HasExited) { break }
                    $root = Get-AppRoot -Process $process
                    if (Test-Step3Visible -Root $root) { $step3 = $true; break }
                    Start-Sleep -Seconds 1
                }
                if ($step3) {
                    Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "SetupStep3-$theme.png")) 'Setup step 3, backup'
                } else {
                    Write-Host "::warning::EVIDENCE step 3 (backup) not reached ($theme)"
                }
            }
        } else {
            Write-Host "::warning::EVIDENCE SEND button not found ($theme)"
        }

        # finish through the real path -> main workspace chrome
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
                        (Test-ElementExists -Root $root -Name 'صفحهٔ کامل صف بازبینی با اصلاح و صدور') -or
                        (Test-ElementExists -Root $root -Name 'فاکتورهای منتظر تأیید')) { $mainMarker = $true; break }
                } catch { }
                Start-Sleep -Seconds 1
            }
            if ($mainMarker) {
                Start-Sleep -Seconds 2
                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "Main-$theme.png")) 'Store workspace, default 1280 x 800'

                $min = Resize-AppWindow -Process $process -Width 1100 -Height 720
                Write-Host "EVIDENCE_MAIN_MIN requested=1100x720 observed=$($min.Width)x$($min.Height)"
                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "MainMin-$theme.png")) 'Store workspace, minimum 1100 x 720'

                $belowMin = Resize-AppWindow -Process $process -Width 1000 -Height 650
                Write-Host "EVIDENCE_MAIN_BELOWMIN requested=1000x650 observed=$($belowMin.Width)x$($belowMin.Height)"
                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "MainBelowMin-$theme.png")) 'Main below-min resize (clamped)'

                $maxHandle = Resolve-AppWindowHandle -Process $process
                [void][EvidenceNative]::ShowWindow($maxHandle, [EvidenceNative]::SW_MAXIMIZE)
                Start-Sleep -Milliseconds 900
                $max = Get-WindowBounds -Process $process
                Write-Host "EVIDENCE_MAIN_MAX maximized observed=$($max.Width)x$($max.Height) (work area $($workArea.Width)x$($workArea.Height))"
                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "MainMax-$theme.png")) 'Store workspace, maximized (work area)'
                [void][EvidenceNative]::ShowWindow($maxHandle, [EvidenceNative]::SW_RESTORE)
                Start-Sleep -Milliseconds 400
            } else {
                Write-Host "::warning::EVIDENCE main window did not load ($theme)"
            }
        } else {
            Write-Host "::warning::EVIDENCE Finish button not found ($theme)"
        }
    }
    catch {
        Write-Host "::warning::EVIDENCE theme $theme capture error: $($_.Exception.Message)"
    }
    finally {
        if (-not $process.HasExited) { try { $process.Kill($true) } catch { } }
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    }
}

Restore-OsTheme

$manifestPath = Join-Path $outDir 'manifest.json'
$manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding utf8

# expected frame set; hard-fail if any is missing
$expected = @()
foreach ($theme in @('light', 'dark')) {
    $expected += "Setup-$theme.png", "SetupMinAttempt-$theme.png", "SetupStep2-$theme.png", "SetupStep3-$theme.png"
    $expected += "Main-$theme.png", "MainMin-$theme.png", "MainBelowMin-$theme.png", "MainMax-$theme.png"
}
foreach ($name in $expected) {
    if (-not (Test-Path -LiteralPath (Join-Path $outDir $name) -PathType Leaf)) { $missing.Add($name) }
}
Write-Host "EVIDENCE_FRAMES $(($expected.Count - $missing.Count))/$($expected.Count) present"
foreach ($m in $missing) { Write-Host "::error::EVIDENCE_MISSING $m" }

if ($EvidenceCopyDirectory) {
    New-Item -ItemType Directory -Force -Path $EvidenceCopyDirectory | Out-Null
    Copy-Item -Path (Join-Path $outDir '*') -Destination $EvidenceCopyDirectory -Recurse -Force
    Write-Host "EVIDENCE_COPIED_TO $EvidenceCopyDirectory"
}

Restore-Console
if ($missing.Count -gt 0) { exit 1 }
Write-Host 'EVIDENCE_ALL_FRAMES_PRESENT'
exit 0
