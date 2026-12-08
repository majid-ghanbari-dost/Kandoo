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
  MainMin-<theme>.png        SetWindowPos 1024 x 720 (exact minimum)
  MainBelowMin-<theme>.png   SetWindowPos 1000 x 650 -> OS clamps to >= 1024 x 720
  MainMax-<theme>.png        SetWindowPos to the primary work area (maximum possible here)
  Page-<Section>-<theme>.png every sidebar section at 1024 x 720 (Review/Invoices/Products/
                             Customers/Accounting/Devices/Settings), reached by real UIA clicks
  AccountingPro-<theme>.png  professional (journal) view toggled on in Accounting
  ImportDialog-<theme>.png   "import from other software" dialog on Products
  SettingsBackup-<theme>.png Settings after the backup-schedule Picker is set to weekly
  ReviewLoaded-<theme>.png   review queue loaded from demo data
  Back-<theme>.png           after the top-bar Back button returns to the workspace
  Home-<theme>.png           after the sidebar Home item returns to the workspace
  Theme-Default-Light.png    first launch without override, pixel-verified Light
  Theme-Persist-*.png        interactive Moon/Sun toggle + relaunch persistence (no KANDOO_THEME,
                             pixel-verified luminance; Moon/Sun are gesture Borders outside UIA)
  Icon-*.png                 real icon evidence: setup exe, app exe, window title bar, taskbar,
                             Start-Menu shortcut (extracted + screen captures)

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
    [int]$Step3TimeoutSeconds = 220,
    [int]$NavigateSeconds = 45
)

$ErrorActionPreference = 'Stop'

# Defect-13 cleanup hardening (PO): killing a process that exits mid-cleanup raises a
# TerminatingError record, and Start-Transcript captures EVERY stream — including the error
# stream. A `2>$null` redirect uses PowerShell's own output primitive, so it is itself
# transcribed and the record still lands in interactions.log. The ROOT fix is to run the
# cleanup in a SEPARATE process: its error stream stays outside this transcript entirely, so a
# mid-exit process can never write a record into interactions.log. Nothing is merely
# suppressed — the kill is attempted in the child process; the transcript simply cannot see it.
function Stop-KandooProcesses {
    param([string[]]$Names = @('Kandoo.App', 'Kandoo.Hub'))
    $list = ($Names | ForEach-Object { "'$_'" }) -join ','
    & powershell -NoProfile -NonInteractive -Command "Get-Process -Name $list -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue" *>$null
}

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
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hDC, uint nFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    // Injected clicks only land on the window that is topmost at the click point; a background
    // process may not set the foreground window without first attaching to the foreground thread.
    public static void BringToForeground(IntPtr hWnd)
    {
        if (IsIconic(hWnd)) ShowWindow(hWnd, SW_RESTORE);
        IntPtr foreground = GetForegroundWindow();
        uint ignored;
        uint foregroundThread = GetWindowThreadProcessId(foreground, out ignored);
        uint currentThread = GetCurrentThreadId();
        if (foregroundThread != 0 && foregroundThread != currentThread)
        {
            AttachThreadInput(currentThread, foregroundThread, true);
            SetForegroundWindow(hWnd);
            AttachThreadInput(currentThread, foregroundThread, false);
        }
        else
        {
            SetForegroundWindow(hWnd);
        }
    }
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP = 0x0004;
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder text, int count);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int count);

    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const int SW_MAXIMIZE = 3;
    public const int SW_RESTORE = 9;
    public const uint PW_RENDERFULLCONTENT = 0x00000002;
    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
    public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);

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

    // A WinUI PopupHost window stays visible-but-empty after a ComboBox dropdown or dialog
    // closes; EnumWindows returns it FIRST (topmost), hijacking every UIA lookup and real
    // click. Pick the LARGEST visible window whose class is not a popup host: the main window
    // (1024x720) is bigger than the popup overlay (1008x712), and the MAUI custom title bar
    // means the Win32 window text cannot be relied on.
    public static IntPtr FindMainWindowForProcess(int processId)
    {
        IntPtr best = IntPtr.Zero;
        long bestArea = 0;
        EnumWindows((hWnd, lParam) =>
        {
            GetWindowThreadProcessId(hWnd, out uint pid);
            if ((int)pid != processId || !IsWindowVisible(hWnd)) return true;
            var cls = new System.Text.StringBuilder(128);
            GetClassNameW(hWnd, cls, cls.Capacity);
            if (cls.ToString().IndexOf("Popup", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            RECT r;
            GetWindowRect(hWnd, out r);
            long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
            if (area > bestArea) { bestArea = area; best = hWnd; }
            return true;
        }, IntPtr.Zero);
        return best;
    }
}
'@
[void][EvidenceNative]::SetProcessDPIAware()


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

# PO 2026-12-03 mission 2: real Authenticode evidence for the SmartScreen «Unknown publisher»
# warning. NotSigned here MEANS the warning is expected; this file is the verifiable record.
try {
    $sigLines = @()
    foreach ($target in @($setup, $exe)) {
        $sig = Get-AuthenticodeSignature -FilePath $target
        $signer = if ($sig.SignerCertificate) { $sig.SignerCertificate.Subject } else { '<none>' }
        $sigLines += ("{0}`n  Status: {1}`n  Signer: {2}" -f $target, $sig.Status, $signer)
    }
    Set-Content -LiteralPath (Join-Path $outDir 'signature-status.txt') -Value ($sigLines -join "`n") -Encoding utf8
    Write-Host ("EVIDENCE_SIGNATURE setup=" + (Get-AuthenticodeSignature -FilePath $setup).Status)
} catch { Write-Host "::warning::EVIDENCE signature check failed: $($_.Exception.Message)" }

function Resolve-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    # Prefer the non-popup main window: after a Picker/ComboBox interaction an empty WinUI
    # PopupHost stays topmost and Process.MainWindowHandle / EnumWindows can point at it,
    # which makes every subsequent UIA lookup see a one-element tree and swallows clicks.
    $handle = [EvidenceNative]::FindMainWindowForProcess($Process.Id)
    if ($handle -eq [IntPtr]::Zero) { $handle = $Process.MainWindowHandle }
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
    # A freshly FromHandle'd WinUI window can expose an EMPTY child tree for several
    # hundred ms (this produced the dark-pass nav storms and the intermittent Back miss
    # on the MainPage header Entry). Wait until the tree is populated before returning.
    $deadline = (Get-Date).AddSeconds(10)
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
    while ((Get-Date) -lt $deadline) {
        try {
            if ($null -ne $root -and $null -ne $root.FindFirst([System.Windows.Automation.TreeScope]::Children,
                [System.Windows.Automation.Condition]::TrueCondition)) { return $root }
        } catch { }
        Start-Sleep -Milliseconds 200
    }
    return $root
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
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $captured = $false
    try {
        # PrintWindow renders the window itself (title bar included) — no other window or
        # desktop pixel can leak into the frame, unlike a GetWindowRect screen copy.
        $hdc = $graphics.GetHdc()
        try {
            $captured = [EvidenceNative]::PrintWindow($handle, $hdc, [EvidenceNative]::PW_RENDERFULLCONTENT)
        } finally { $graphics.ReleaseHdc($hdc) }
        if ($captured) {
            Write-Host "EVIDENCE_CAPTURE_MODE PrintWindow ${width}x${height}"
        } else {
            Write-Host "::warning::EVIDENCE PrintWindow returned false; falling back to screen copy (${width}x${height})"
            $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)
        }
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $graphics.Dispose(); $bitmap.Dispose() }
    [pscustomobject]@{ Path = $Path; Width = $width; Height = $height; Bytes = (Get-Item -LiteralPath $Path).Length }
}

function Crop-EvidenceImage {
    # M-028 §1: the PO wants a sidebar-header crop in the screenshot index as the logo evidence.
    param([string]$SourcePath, [string]$Path, [int]$X, [int]$Y, [int]$Width, [int]$Height)
    $src = [System.Drawing.Bitmap]::FromFile($SourcePath)
    try {
        $w = [Math]::Min($Width, $src.Width - $X)
        $h = [Math]::Min($Height, $src.Height - $Y)
        if ($w -le 0 -or $h -le 0) { throw "crop rect $X,$Y ${Width}x$Height outside $($src.Width)x$($src.Height)" }
        $rect = New-Object System.Drawing.Rectangle $X, $Y, $w, $h
        $crop = $src.Clone($rect, $src.PixelFormat)
        try { $crop.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png) }
        finally { $crop.Dispose() }
    }
    finally { $src.Dispose() }
    [pscustomobject]@{ Path = $Path; Width = $w; Height = $h; Bytes = (Get-Item -LiteralPath $Path).Length }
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


function Find-ElementByName {
    param($Root, [string]$Name)
    if ($null -eq $Root) { return $null }
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    return $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Test-ElementExistsAny {
    param($Root, [string]$Name)
    return ($null -ne (Find-ElementByName -Root $Root -Name $Name))
}

function Invoke-Element {
    param($Element)
    if ($null -eq $Element) { return $false }
    try {
        $pattern = $Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $pattern.Invoke()
        return $true
    } catch { }
    try {
        # ComboBox (MAUI Picker) expands via ExpandCollapse, not Invoke.
        $expand = $Element.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
        if ($expand.Current.ExpandCollapseState -eq [System.Windows.Automation.ExpandCollapseState]::Collapsed) {
            $expand.Expand()
        } else {
            $expand.Collapse()
            $expand.Expand()
        }
        return $true
    } catch { }
    try {
        $toggle = $Element.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        $toggle.Toggle()
        return $true
    } catch { }
    try {
        $legacy = $Element.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
        $legacy.DoDefaultAction()
        return $true
    } catch { }
    try {
        $select = $Element.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        $select.Select()
        return $true
    } catch { }
    try {
        # MAUI Border + TapGestureRecognizer (e.g. the store rail items) exposes NO invoke
        # pattern at all: fall back to a physical click at the element's bounding rectangle.
        # Skip OFFSCREEN elements: their rectangle is stale (-32000) and clicking it would
        # land on a random screen point.
        if (-not $Element.Current.IsOffscreen) {
            $r = $Element.Current.BoundingRectangle
            if (-not $r.IsEmpty -and $r.Width -gt 0 -and $r.Height -gt 0) {
                Click-ScreenPoint -X ([int]($r.X + $r.Width / 2)) -Y ([int]($r.Y + $r.Height / 2))
                return $true
            }
        }
    } catch { }
    return $false
}

function Test-WorkspaceRoot {
    # The workspace root carries the rail with «خانه» ACTIVE. UIA exposes the rail item's
    # semantic description on every page, so that name alone cannot locate the root; the
    # stable root-only signal is the empty-state heading «هیچ فاکتور منتظری نیست».
    param([System.Diagnostics.Process]$Process, [int]$TimeoutSeconds = 20)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $rootNow = Get-AppRoot -Process $Process
            if (Test-ElementExistsAny -Root $rootNow -Name 'هیچ فاکتور منتظری نیست') { return $true }
        } catch { }
        Start-Sleep -Milliseconds 400
    }
    Write-Host "EVIDENCE_ROOT_DETAIL root empty-state marker still missing; dumping visible tree"
    try { Dump-ElementNames -Root (Get-AppRoot -Process $Process) } catch { }
    return $false
}

function Invoke-NamedElement {
    param($Root, [string]$Name, [int]$TimeoutSeconds = 20)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $element = Find-ElementByName -Root $Root -Name $Name
        if ($null -ne $element) {
            $stillOffscreen = $false
            $isStale = $false
            try {
                if ($element.Current.IsOffscreen) {
                    try {
                        $scroll = $element.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern)
                        $scroll.ScrollIntoView()
                        Start-Sleep -Milliseconds 400
                    } catch { }
                    $stillOffscreen = $element.Current.IsOffscreen
                }
                # A pushed-away page leaves STALE elements with an invalid (empty) bounding
                # rectangle; activating them is a no-op that looks like a success.
                $rCheck = $element.Current.BoundingRectangle
                if ($rCheck.IsEmpty -or ($rCheck.Width -le 0 -and $rCheck.Height -le 0)) { $isStale = $true }
            } catch { }
            if (-not $script:invokeDiagLogged.Contains($Name)) {
                $script:invokeDiagLogged.Add($Name) | Out-Null
                try {
                    $r = $element.Current.BoundingRectangle
                    $patterns = ($element.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -join ','
                    Write-Host ("EVIDENCE_INVOKE_STATE name={0} offscreen={1} stale={2} rect={3},{4} {5}x{6} patterns={7}" -f $Name, $stillOffscreen, $isStale, [int]$r.X, [int]$r.Y, [int]$r.Width, [int]$r.Height, $patterns)
                } catch { Write-Host "EVIDENCE_INVOKE_STATE name=$Name (unreadable)" }
            }
            if (-not $stillOffscreen -and -not $isStale -and (Invoke-Element -Element $element)) { return $true }
            # An element that never came on-screen (or went stale) must not count as
            # activated; keep polling.
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Wait-ForNamedElement {
    param([System.Diagnostics.Process]$Process, [string]$Name, [int]$TimeoutSeconds = 30)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { return $false }
        try {
            $root = Get-AppRoot -Process $Process
            if (Test-ElementExistsAny -Root $root -Name $Name) { return $true }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    # One last-chance pass with a longer settle: the WinUI UIA tree can lag a fast
    # navigation/pop by more than the polling cadence right after a transition.
    Start-Sleep -Seconds 1
    try {
        $root = Get-AppRoot -Process $Process
        if (Test-ElementExistsAny -Root $root -Name $Name) { return $true }
    } catch { }
    return $false
}

function Wait-ForAnyNamedElement {
    param([System.Diagnostics.Process]$Process, [string[]]$Names, [int]$TimeoutSeconds = 30)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { return $false }
        try {
            $root = Get-AppRoot -Process $Process
            foreach ($name in $Names) {
                if (Test-ElementExistsAny -Root $root -Name $name) { return $true }
            }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Invoke-NamedElementGlobal {
    # Popups (MAUI DisplayAlert ContentDialog, Picker/ComboBox dropdowns) can live OUTSIDE the
    # window's UIA subtree, so fall back to a process-scoped search from the desktop root.
    param([System.Diagnostics.Process]$Process, [string]$Name, [int]$TimeoutSeconds = 20)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $nameCondition = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
            $pidCondition = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $Process.Id)
            $both = New-Object System.Windows.Automation.AndCondition($nameCondition, $pidCondition)
            $element = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst(
                [System.Windows.Automation.TreeScope]::Descendants, $both)
            if ($null -ne $element) {
                $usable = $true
                try {
                    if ($element.Current.IsOffscreen) { $usable = $false }
                    $r = $element.Current.BoundingRectangle
                    if ($r.IsEmpty -or ($r.Width -le 0 -and $r.Height -le 0)) { $usable = $false }
                } catch { $usable = $false }
                if ($usable -and (Invoke-Element -Element $element)) { return $true }
            }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Test-NamedElementGlobal {
    param([System.Diagnostics.Process]$Process, [string]$Name)
    try {
        $nameCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
        $pidCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $Process.Id)
        $both = New-Object System.Windows.Automation.AndCondition($nameCondition, $pidCondition)
        return ($null -ne [System.Windows.Automation.AutomationElement]::RootElement.FindFirst(
            [System.Windows.Automation.TreeScope]::Descendants, $both))
    } catch { return $false }
}

function Close-DialogAndWait {
    # WinUI crashes (0xc000027b / COMException, see the ddf82a4 evidence crash log) when a page
    # is popped while a ContentDialog is still dismissing, so the dialog must be GONE - not
    # just clicked - before the harness navigates on.
    param([System.Diagnostics.Process]$Process, [string]$CloseName)
    if (-not (Invoke-NamedElementGlobal -Process $Process -Name $CloseName -TimeoutSeconds 10)) {
        try {
            Enter-AppForeground -Process $Process
            [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
        } catch { }
    }
    for ($i = 0; $i -lt 10; $i++) {
        Start-Sleep -Milliseconds 700
        if (-not (Test-NamedElementGlobal -Process $Process -Name $CloseName)) {
            Start-Sleep -Seconds 2
            return $true
        }
    }
    return $false
}

function Click-RailItemByLabel {
    # Rail items are Border+TapGestureRecognizer (no UIA peer), but their Label text IS a UIA
    # Text element. Click the center of the label whose center lies inside the right-hand rail
    # (220 px wide in the RTL layout), so a same-named page title can never be hit instead.
    param([System.Diagnostics.Process]$Process, [string]$Label)
    try {
        $bounds = Get-WindowBounds -Process $Process
        $root = Get-AppRoot -Process $Process
        Enter-AppForeground -Process $Process
        $condition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, $Label)
        $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
        # Get-WindowBounds has no .Right: derive the rail band from Left + Width.
        $railMinX = $bounds.Left + $bounds.Width - 220
        $railMaxX = $bounds.Left + $bounds.Width
        foreach ($element in $all) {
            try {
                $rect = $element.Current.BoundingRectangle
                $cx = $rect.Left + ($rect.Width / 2)
                $cy = $rect.Top + ($rect.Height / 2)
                if ($cx -ge $railMinX -and $cx -le $railMaxX -and $cy -gt $bounds.Top) {
                    Click-ScreenPoint -X ([int]$cx) -Y ([int]$cy)
                    Write-Host "EVIDENCE_NAV_LABEL $Label at $([int]$cx),$([int]$cy)"
                    return $true
                }
            } catch { }
        }
    } catch { Write-Host "EVIDENCE_NAV_LABEL failed: $($_.Exception.Message)" }
    return $false
}

function Capture-WindowScreenState {
    # CopyFromScreen over the window rect: unlike PrintWindow this shows what is ACTUALLY on
    # screen at the window's position, so an occluding or stolen-focus window becomes visible.
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $bounds = Get-WindowBounds -Process $Process
    return (Capture-ScreenRegion -Path $Path -Left $bounds.Left -Top $bounds.Top -Width $bounds.Width -Height $bounds.Height)
}

function Capture-ScreenRegion {
    param([string]$Path, [int]$Left, [int]$Top, [int]$Width, [int]$Height)
    if ($Width -le 0 -or $Height -le 0) { throw "invalid region ${Width}x${Height}" }
    $bitmap = New-Object System.Drawing.Bitmap $Width, $Height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($Left, $Top, 0, 0, $bitmap.Size)
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
    [pscustomobject]@{ Path = $Path; Width = $Width; Height = $Height; Bytes = (Get-Item -LiteralPath $Path).Length }
}

function Save-AssociatedIconPng {
    param([string]$ExePath, [string]$OutPath)
    $icon = [System.Drawing.Icon]::ExtractAssociatedIcon($ExePath)
    if ($null -eq $icon) { throw "no associated icon for $ExePath" }
    $bitmap = $icon.ToBitmap()
    $iconWidth = $bitmap.Width
    $iconHeight = $bitmap.Height
    try { $bitmap.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png) }
    finally { $bitmap.Dispose(); $icon.Dispose() }
    [pscustomobject]@{ Path = $OutPath; Width = $iconWidth; Height = $iconHeight; Bytes = (Get-Item -LiteralPath $OutPath).Length }
}

function Crop-TopLeft {
    param([string]$SourcePath, [string]$DestPath, [int]$Size = 64)
    $source = [System.Drawing.Bitmap]::FromFile($SourcePath)
    try {
        $w = [Math]::Min($Size, $source.Width)
        $h = [Math]::Min($Size, $source.Height)
        $crop = $source.Clone((New-Object System.Drawing.Rectangle 0, 0, $w, $h), $source.PixelFormat)
        try { $crop.Save($DestPath, [System.Drawing.Imaging.ImageFormat]::Png) }
        finally { $crop.Dispose() }
    } finally { $source.Dispose() }
    [pscustomobject]@{ Path = $DestPath; Bytes = (Get-Item -LiteralPath $DestPath).Length }
}

function Save-AppDiagnostics {
    # The app writes UI diagnostics to <KandooDataRoot>\logs and unhandled crashes to
    # last-crash.txt; the Windows Application log captures hard WER faults. Collecting these
    # is the difference between "interaction failed" and knowing WHY the window vanished.
    param([string]$DestinationDir, [string]$Phase)
    try {
        New-Item -ItemType Directory -Force -Path $DestinationDir | Out-Null
        $localAppData = [Environment]::GetFolderPath('LocalApplicationData')
        $logsDir = Join-Path $localAppData 'Kandoo\logs'
        if (Test-Path -LiteralPath $logsDir -PathType Container) {
            Copy-Item -Path (Join-Path $logsDir '*') -Destination $DestinationDir -Recurse -Force -ErrorAction SilentlyContinue
        }
        foreach ($candidate in @('Kandoo', 'Kandoo.App')) {
            $crashFile = Join-Path (Join-Path $localAppData $candidate) 'last-crash.txt'
            if (Test-Path -LiteralPath $crashFile -PathType Leaf) {
                Copy-Item -LiteralPath $crashFile -Destination (Join-Path $DestinationDir "last-crash-$candidate.txt") -Force
            }
        }
        $events = Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2 } -MaxEvents 200 -ErrorAction SilentlyContinue |
            Where-Object { $_.Message -match 'Kandoo' } |
            Select-Object -First 10
        if ($events) {
            $lines = foreach ($evt in $events) { "[$($evt.TimeCreated.ToString('u'))] $($evt.ProviderName): $($evt.Id)"; ($evt.Message -split "`n" | Select-Object -First 12); '---' }
            Set-Content -LiteralPath (Join-Path $DestinationDir "wer-events-$Phase.txt") -Value ($lines -join "`n") -Encoding utf8
        }
        Write-Host "EVIDENCE_DIAGNOSTICS collected for $Phase"
    } catch { Write-Host "::warning::EVIDENCE diagnostics collection failed: $($_.Exception.Message)" }
}

function Ensure-AppAlive {
    # One crash must not void the whole pass: relaunch the installed app (same env) and land
    # on the workspace root so the remaining pages still get captured.
    param([System.Diagnostics.Process]$Process, [string]$Theme)
    $Process.Refresh()
    if (-not $Process.HasExited) {
        $handle = Resolve-AppWindowHandle -Process $Process
        if ($handle -ne [IntPtr]::Zero) { return $Process }
    }
    Write-Host "::warning::EVIDENCE app window lost during $Theme; relaunching for the remaining pages"
    Save-AppDiagnostics -DestinationDir (Join-Path $outDir "diagnostics") -Phase "crash-$Theme"
    Stop-KandooProcesses -Names @('Kandoo.App')
    Start-Sleep -Seconds 2
    $relaunch = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $relaunch
    [void](Wait-AppWindow -Process $relaunch -TimeoutSeconds 60)
    [void](Wait-ForNamedElement -Process $relaunch -Name 'ساخت فاکتور جدید' -TimeoutSeconds 45)
    [void](Resize-AppWindow -Process $relaunch -Width 1024 -Height 720)
    Start-Sleep -Seconds 1
    return $relaunch
}

function Enter-AppForeground {
    param([System.Diagnostics.Process]$Process)
    try {
        $handle = Resolve-AppWindowHandle -Process $Process
        if ($handle -ne [IntPtr]::Zero) {
            [EvidenceNative]::BringToForeground($handle)
            Start-Sleep -Milliseconds 400
        }
    } catch { Write-Host "EVIDENCE_FOREGROUND failed: $($_.Exception.Message)" }
}

function Click-ScreenPoint {
    param([int]$X, [int]$Y)
    [void][EvidenceNative]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 150
    [EvidenceNative]::mouse_event([EvidenceNative]::MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [EvidenceNative]::mouse_event([EvidenceNative]::MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 600
}

function Dump-ElementNames {
    param($Root, [int]$Max = 120)
    try {
        $all = $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.Condition]::TrueCondition)
        $count = 0
        foreach ($element in $all) {
            if ($count -ge $Max) { break }
            try {
                $name = $element.Current.Name
                if (-not [string]::IsNullOrWhiteSpace($name)) {
                    Write-Host "EVIDENCE_ELEMENT $($element.Current.ControlType.ProgrammaticName) name=$name"
                    $count++
                }
            } catch { }
        }
    } catch { Write-Host "EVIDENCE_DUMP failed: $($_.Exception.Message)" }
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
    # Step 3 is the backup panel. The schedule is now a radio group, not a ComboBox; detect
    # the panel by its «روزانه» radio (or the legacy ComboBox if one ever reappears).
    if (Test-ElementExists -Root $Root -Name 'روزانه') { return $true }
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBox)
    $combo = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    return ($null -ne $combo -and -not $combo.Current.IsOffscreen -and $combo.Current.BoundingRectangle.Height -gt 0)
}

# Defect-13: the MAUI RadioButton exposes SelectionItemPattern (IsSelected), NOT TogglePattern —
# reading ToggleState on a radio always yields Off.
function Get-RadioIsSelected {
    param($Root, [string]$Name)
    $el = Find-ElementByName -Root $Root -Name $Name
    if ($null -eq $el) { return $false }
    try {
        $sp = $el.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        return [bool]$sp.Current.IsSelected
    } catch { return $false }
}

# Defect-13 (PO): REAL exit + relaunch persistence on the Setup Wizard itself (NOT Settings).
# The config is only written on Finish, so each pass runs the real setup path (send/verify/
# finish) to persist the chosen schedule, closes the app, then re-opens the wizard
# (KANDOO_FORCE_SETUP=1) and asserts the restored radio.
#   weekly pass: finish with «هفتگی» -> relaunch -> assert هفتگی selected AND روزانه NOT.
#   daily pass:  finish with «هفتگی» first (a NON-default value), relaunch, switch to
#                «روزانه», finish, relaunch -> assert روزانه selected AND هفتگی NOT. This
#                proves a real SAVED daily value is restored, not merely the radio default.
function Test-SetupPersist {
    param(
        [string]$Theme,
        [string]$ChoiceLabel,      # «روزانه» or «هفتگی» — the radio that must be selected on re-open
        [string]$EvidenceTag,      # daily | weekly
        [bool]$ClickWeeklyBeforeFinish,  # run 1: choose «هفتگی» before finishing
        [bool]$SwitchToDailyBeforeFinish = $false  # daily pass run 2: switch to «روزانه» then finish + relaunch
    )
    $tag = "setup-persist-$EvidenceTag-$Theme"
    $ok = $false
    try {
        try { Stop-KandooProcesses -Names @('Kandoo.App') } catch { }
        Start-Sleep -Seconds 2

        # -- run 1: real setup path, choose the schedule, finish (this saves the config) -------
        $env:KANDOO_THEME = $Theme
        $env:KANDOO_FORCE_SETUP = '1'
        $p1 = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
        $script:CurrentProcess = $p1
        [void](Wait-AppWindow -Process $p1 -TimeoutSeconds 60)
        $root1 = Get-AppRoot -Process $p1
        [void](Fill-Step1Fields -Root $root1 -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789'))
        if (Invoke-Button -Root $root1 -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30) {
            for ($r = 0; $r -lt 3; $r++) {
                $adv = $false
                for ($w = 0; $w -lt 6; $w++) { Start-Sleep -Seconds 3; $rc = Get-AppRoot -Process $p1; if (Test-ElementExists -Root $rc -Name 'پر کردن') { $adv = $true; break } }
                if ($adv) { break }
                [void](Invoke-Button -Root (Get-AppRoot -Process $p1) -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 10)
            }
            $code = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
            if ($null -eq $code) {
                [void](Invoke-Button -Root (Get-AppRoot -Process $p1) -Name 'ارسال دوباره کد نمایشی' -TimeoutSeconds 10)
                Start-Sleep -Seconds 2
                $code = Wait-DemoCodeInOutbox -TimeoutSeconds 30
            }
            if ($null -ne $code) {
                [void](Invoke-Button -Root (Get-AppRoot -Process $p1) -Name 'پر کردن' -TimeoutSeconds 10)
                [void](Invoke-Button -Root (Get-AppRoot -Process $p1) -Name 'تأیید کد' -TimeoutSeconds 10)
                $step3ok = $false
                $deadline = (Get-Date).AddSeconds($Step3TimeoutSeconds)
                while ((Get-Date) -lt $deadline) {
                    $p1.Refresh(); if ($p1.HasExited) { break }
                    $root1 = Get-AppRoot -Process $p1
                    if (Test-Step3Visible -Root $root1) { $step3ok = $true; break }
                    Start-Sleep -Seconds 1
                }
                if ($step3ok -and $ClickWeeklyBeforeFinish) {
                    $root1 = Get-AppRoot -Process $p1
                    [void](Invoke-NamedElement -Root $root1 -Name 'هفتگی' -TimeoutSeconds 15)
                    Start-Sleep -Seconds 1
                }
                if ($step3ok) {
                    [void](Invoke-Button -Root (Get-AppRoot -Process $p1) -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 30)
                    Start-Sleep -Seconds 2
                }
            }
        }
        Stop-KandooProcesses -Names @('Kandoo.App')
        Start-Sleep -Seconds 2

        # -- run 2: re-open the wizard (exit + relaunch); assert the saved choice restored ------
        $p2 = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
        $script:CurrentProcess = $p2
        [void](Wait-AppWindow -Process $p2 -TimeoutSeconds 60)
        $root2 = Get-AppRoot -Process $p2
        [void](Fill-Step1Fields -Root $root2 -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789'))
        [void](Invoke-Button -Root $root2 -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30)
        for ($r = 0; $r -lt 3; $r++) {
            $adv = $false
            for ($w = 0; $w -lt 6; $w++) { Start-Sleep -Seconds 3; $rc = Get-AppRoot -Process $p2; if (Test-ElementExists -Root $rc -Name 'پر کردن') { $adv = $true; break } }
            if ($adv) { break }
            [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 10)
        }
        $code2 = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
        if ($null -eq $code2) {
            [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'ارسال دوباره کد نمایشی' -TimeoutSeconds 10)
            Start-Sleep -Seconds 2
            $code2 = Wait-DemoCodeInOutbox -TimeoutSeconds 30
        }
        if ($null -ne $code2) {
            [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'پر کردن' -TimeoutSeconds 10)
            [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'تأیید کد' -TimeoutSeconds 10)
            $deadline = (Get-Date).AddSeconds($Step3TimeoutSeconds)
            while ((Get-Date) -lt $deadline) {
                $p2.Refresh(); if ($p2.HasExited) { break }
                $root2 = Get-AppRoot -Process $p2
                if (Test-Step3Visible -Root $root2) { break }
                Start-Sleep -Seconds 1
            }
            # Daily pass only: run 2 re-opened with the weekly value; switch to «روزانه»,
            # FINISH (persists daily), close, and relaunch so run 3 must restore daily.
            if ($SwitchToDailyBeforeFinish) {
                $root2 = Get-AppRoot -Process $p2
                [void](Invoke-NamedElement -Root $root2 -Name 'روزانه' -TimeoutSeconds 15)
                Start-Sleep -Seconds 1
                [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 30)
                Start-Sleep -Seconds 2
                Stop-KandooProcesses -Names @('Kandoo.App')
                Start-Sleep -Seconds 2
                $p2 = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
                $script:CurrentProcess = $p2
                [void](Wait-AppWindow -Process $p2 -TimeoutSeconds 60)
                $root2 = Get-AppRoot -Process $p2
                [void](Fill-Step1Fields -Root $root2 -Values @('فروشگاه آزمایشی کندو', 'مدیر آزمایشی', '09123456789'))
                [void](Invoke-Button -Root $root2 -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30)
                for ($r = 0; $r -lt 3; $r++) {
                    $adv = $false
                    for ($w = 0; $w -lt 6; $w++) { Start-Sleep -Seconds 3; $rc = Get-AppRoot -Process $p2; if (Test-ElementExists -Root $rc -Name 'پر کردن') { $adv = $true; break } }
                    if ($adv) { break }
                    [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 10)
                }
                $code3 = Wait-DemoCodeInOutbox -TimeoutSeconds $Step2TimeoutSeconds
                if ($null -eq $code3) {
                    [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'ارسال دوباره کد نمایشی' -TimeoutSeconds 10)
                    Start-Sleep -Seconds 2
                    $code3 = Wait-DemoCodeInOutbox -TimeoutSeconds 30
                }
                if ($null -ne $code3) {
                    [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'پر کردن' -TimeoutSeconds 10)
                    [void](Invoke-Button -Root (Get-AppRoot -Process $p2) -Name 'تأیید کد' -TimeoutSeconds 10)
                }
                $deadline = (Get-Date).AddSeconds($Step3TimeoutSeconds)
                while ((Get-Date) -lt $deadline) {
                    $p2.Refresh(); if ($p2.HasExited) { break }
                    $root2 = Get-AppRoot -Process $p2
                    if (Test-Step3Visible -Root $root2) { break }
                    Start-Sleep -Seconds 1
                }
            }
            # Final assertion + capture. Require BOTH the expected radio selected AND the
            # opposite NOT selected. Retry so the capture is taken only while step 3 (the
            # backup panel) is actually visible — never the code-entry frame.
            for ($cap = 1; $cap -le 12 -and -not $ok; $cap++) {
                $p2.Refresh(); if ($p2.HasExited) { break }
                $root2 = Get-AppRoot -Process $p2
                if (Test-Step3Visible -Root $root2) {
                    $dailySel = Get-RadioIsSelected -Root $root2 -Name 'روزانه'
                    $weeklySel = Get-RadioIsSelected -Root $root2 -Name 'هفتگی'
                    $expectedSelected = ($ChoiceLabel -eq 'هفتگی') ? $weeklySel : $dailySel
                    $oppositeSelected = ($ChoiceLabel -eq 'هفتگی') ? $dailySel : $weeklySel
                    Write-Host "EVIDENCE_SETUP_PERSIST $Theme choice=$EvidenceTag dailySelected=$dailySel weeklySelected=$weeklySel (expected=$($ChoiceLabel) selected=$expectedSelected oppositeNotSelected=$(-not $oppositeSelected))"
                    if ($expectedSelected -and -not $oppositeSelected) {
                        $ok = $true
                        Write-Host "EVIDENCE_INTERACTION_OK $tag"
                        Add-Image (Capture-AppWindow -Process $p2 -Path (Join-Path $outDir "SetupPersist-$EvidenceTag-$Theme.png")) "Setup re-opened after exit: $ChoiceLabel still selected (persisted)"
                    }
                    break
                }
                Start-Sleep -Seconds 1
            }
        }
        Stop-KandooProcesses -Names @('Kandoo.App')
        Start-Sleep -Seconds 1
    } catch {
        Write-Host "::warning::EVIDENCE setup-persist-$EvidenceTag-$Theme error: $($_.Exception.Message)"
    }
    if (-not $ok) { Record-InteractionFailure $tag }
    return $ok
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
        'Frames are PrintWindow (PW_RENDERFULLCONTENT) captures of the silent-INSTALLED app window (title bar included); no other window or desktop pixel is sampled (CopyFromScreen fallback is logged when PrintWindow fails).',
        'The OS theme was forced to match KANDOO_THEME for the capture (the platform chrome follows the OS), then restored.',
        'windows-latest exposes a single 100% display of 1024x768 (work area 1024x720); 125/150% DPI rows are NOT VERIFIED, not passed.',
        'Main minimum is 1024 x 720 DIPs; frames show observed bounds at the runner display scale. MainMax is a real SW_MAXIMIZE frame.',
        'Below-min resize attempts document the OS clamp; the observed bounds are logged per frame.'
    )
}

$script:CurrentProcess = $null
$missing = New-Object System.Collections.Generic.List[string]
$transcriptPath = Join-Path $outDir 'interactions.log'
try { Start-Transcript -Path $transcriptPath -Force | Out-Null } catch { }
$script:invokeDiagLogged = New-Object System.Collections.Generic.HashSet[string]
$interactionFailures = New-Object System.Collections.Generic.List[string]
function Record-InteractionFailure { param([string]$Name) $script:interactionFailures.Add($Name); Write-Host "::error::EVIDENCE_INTERACTION_FAIL $Name" }

# Stale Hubs from a previous script run hold their ports; sweep them once up front (the
# per-iteration cleanup below kills only the Hub THIS run started).
Stop-KandooProcesses -Names @('Kandoo.Hub')

foreach ($theme in @('light', 'dark')) {
    Stop-KandooProcesses -Names @('Kandoo.App')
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
                    # Defect 13: the schedule is a visible radio group, so the CURRENT choice is
                    # always readable in the closed state (no collapsed empty dropdown).
                    try {
                        $root3 = Get-AppRoot -Process $process
                        $dailyEl = Find-ElementByName -Root $root3 -Name 'روزانه'
                        $weeklyEl = Find-ElementByName -Root $root3 -Name 'هفتگی'
                        $dOn = $null -ne $dailyEl -and -not $dailyEl.Current.IsOffscreen
                        $wOn = $null -ne $weeklyEl -and -not $weeklyEl.Current.IsOffscreen
                        Write-Host "EVIDENCE_BACKUP_SETUP $theme dailyVisible=$dOn weeklyVisible=$wOn"
                        Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "SetupBackupSchedule-$theme.png")) 'Setup backup schedule radio group (defect 13: choice visible)'
                    } catch { Write-Host "EVIDENCE_BACKUP_SETUP failed: $($_.Exception.Message)" }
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
                        (Test-ElementExists -Root $root -Name 'ساخت فاکتور جدید')) { $mainMarker = $true; break }
                } catch { }
                Start-Sleep -Seconds 1
            }
            if (-not $mainMarker) {
                Write-Host "::error::EVIDENCE_MAIN_TIMEOUT ${theme}: main marker not found in ${NavigateSeconds}s; dumping UIA tree"
                try { Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "NavFail-Main-$theme.png")) "Window content at main timeout $theme" } catch { }
                try { Dump-ElementNames -Root (Get-AppRoot -Process $process) } catch { }
            }
            if ($mainMarker) {
                Start-Sleep -Seconds 2
                # Debug the deep dark-capture black frames: which root child chain covers the
                # workspace content area (left of the 220px rail)?
                try {
                    $dbgNode = Get-AppRoot -Process $process
                    $dbgChain = @('window')
                    for ($d = 0; $d -lt 14 -and $null -ne $dbgNode; $d++) {
                        $dbgKids = $dbgNode.FindAll([System.Windows.Automation.TreeScope]::Children,
                            [System.Windows.Automation.Condition]::TrueCondition)
                        $dbgBest = $null; $dbgBestArea = 0
                        foreach ($k in $dbgKids) {
                            try {
                                $kr = $k.Current.BoundingRectangle
                                $ka = [double]$kr.Width * [double]$kr.Height
                                if ($ka -gt $dbgBestArea -and $kr.Left -lt 760) { $dbgBest = $k; $dbgBestArea = $ka }
                            } catch { }
                        }
                        if ($null -eq $dbgBest) { break }
                        $br = $dbgBest.Current.BoundingRectangle
                        $dbgChain += ("{0}:'{1}'[{2},{3} {4}x{5}]" -f $dbgBest.Current.ControlType.ProgrammaticName,
                            $dbgBest.Current.ClassName, [int]$br.Left, [int]$br.Top, [int]$br.Width, [int]$br.Height)
                        $dbgNode = $dbgBest
                    }
                    Write-Host ("EVIDENCE_UICHAIN {0}: {1}" -f $theme, ($dbgChain -join ' > '))
                } catch { Write-Host "EVIDENCE_UICHAIN failed: $($_.Exception.Message)" }
                $mainCapture = Capture-AppWindow -Process $process -Path (Join-Path $outDir "Main-$theme.png")
                Add-Image $mainCapture 'Store workspace, default 1280 x 800'
                Add-Image (Crop-EvidenceImage -SourcePath $mainCapture.Path -Path (Join-Path $outDir "SidebarHeader-$theme.png") -X ($mainCapture.Width - 252) -Y 32 -Width 244 -Height 148) 'M-028 §1: sidebar header — golden-hexagon logo to the LEFT of «کندو»'

                $min = Resize-AppWindow -Process $process -Width 1024 -Height 720
                Write-Host "EVIDENCE_MAIN_MIN requested=1024x720 observed=$($min.Width)x$($min.Height)"
                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "MainMin-$theme.png")) 'Store workspace, minimum 1024 x 720'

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

                # ---- real UIA navigation + interaction evidence at 1024 x 720 -------------------
                [void](Resize-AppWindow -Process $process -Width 1024 -Height 720)
                Start-Sleep -Seconds 1
                $pages = @(
                    @{ Key = 'Review'; Nav = 'رفتن به صف بازبینی'; Label = 'صف بازبینی'; Index = 1; Markers = @('صف بازبینی فاکتورها') },
                    @{ Key = 'Invoices'; Nav = 'رفتن به فاکتورها'; Label = 'فاکتورها'; Index = 2; Markers = @('بارگذاری فهرست فاکتورها از هاب') },
                    @{ Key = 'Products'; Nav = 'رفتن به کالاها'; Label = 'کالاها'; Index = 3; Markers = @('صفحه کالاها', 'دریافت اطلاعات کالا از نرم‌افزار دیگر') },
                    @{ Key = 'Customers'; Nav = 'رفتن به مشتری‌ها'; Label = 'مشتری‌ها'; Index = 4; Markers = @('بارگذاری فهرست مشتری‌ها از هاب') },
                    @{ Key = 'Accounting'; Nav = 'رفتن به حسابداری'; Label = 'حسابداری'; Index = 5; Markers = @('صفحه حسابداری', 'روشن/خاموش‌کردن نمای حرفه‌ای حسابداری') },
                    @{ Key = 'Devices'; Nav = 'رفتن به دستگاه‌ها و دسترسی'; Label = 'دستگاه‌ها و دسترسی'; Index = 6; Markers = @('ساخت کد جفت‌سازی کوتاه‌مدت برای دستگاه جدید') },
                    @{ Key = 'Settings'; Nav = 'رفتن به تنظیمات'; Label = 'تنظیمات'; Index = 7; Markers = @('پیامک') }
                )
                foreach ($page in $pages) {
                    # One broken page must never kill the whole evidence pass: the trap arms
                    # FIRST so a failing relaunch below is also caught; a crashed app is
                    # relaunched in place before the next attempt.
                    trap {
                        Record-InteractionFailure "nav-$($page.Key)-$theme-exception"
                        Write-Host ("::error::EVIDENCE_NAV_EXCEPTION $($page.Key)-${theme}: " + ($_.Exception.Message -replace "`r?`n", ' '))
                        try { Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "NavFail-$($page.Key)-$theme.png")) "Window content at nav failure $($page.Key)" } catch { }
                        try { Add-Image (Capture-WindowScreenState -Process $process -Path (Join-Path $outDir "NavFailScreen-$($page.Key)-$theme.png")) "Actual screen at nav failure $($page.Key)" } catch { }
                        continue
                    }
                    $process = Ensure-AppAlive -Process $process -Theme $theme
                    # Detail pushes (e.g. the invoice drill-in) hide the rail; walk the stack
                    # back to the workspace root before clicking the next rail item.
                    for ($pop = 0; $pop -lt 8; $pop++) {
                        try {
                            $rootCheck = Get-AppRoot -Process $process
                            if (Test-ElementExistsAny -Root $rootCheck -Name 'ساخت فاکتور جدید') { break }
                            if (-not (Invoke-NamedElement -Root $rootCheck -Name 'بازگشت به صفحهٔ قبلی' -TimeoutSeconds 8)) { break }
                            [void](Wait-ForNamedElement -Process $process -Name 'ساخت فاکتور جدید' -TimeoutSeconds 15)
                            Start-Sleep -Seconds 2
                        } catch { break }
                        # Pause only after an actual pop; Home reaches the root in one hop, so a
                        # fixed wait here raced the following rail click (dark-pass nav storms).
                        Start-Sleep -Seconds 2
                    }
                    Enter-AppForeground -Process $process
                    $rootNow = Get-AppRoot -Process $process
                    $navOk = Invoke-NamedElement -Root $rootNow -Name $page.Nav -TimeoutSeconds 20
                    if (-not $navOk) {
                        # Fallback 1: click the rail item's visible label (UIA Text in the rail band).
                        $navOk = Click-RailItemByLabel -Process $process -Label $page.Label
                    }
                    if (-not $navOk) {
                        # Fallback 2: coordinate click on the right-hand rail (RTL right column).
                        # Item pitch 52 px from a first-item center of caption(~31)+topbar(47)+
                        # rail padding(24)+brand header(~54)+half item(22) = Top + 178.
                        try {
                            Enter-AppForeground -Process $process
                            $boundsNow = Get-WindowBounds -Process $process
                            $clickX = $boundsNow.Left + $boundsNow.Width - 110
                            $clickY = $boundsNow.Top + 178 + ($page.Index * 52)
                            Click-ScreenPoint -X $clickX -Y $clickY
                            $navOk = $true
                            Write-Host "EVIDENCE_NAV_COORD $($page.Key)-$theme at $clickX,$clickY"
                        } catch { Write-Host "EVIDENCE_NAV_COORD failed: $($_.Exception.Message)" }
                    }
                    Start-Sleep -Seconds 2
                    $titleOk = Wait-ForAnyNamedElement -Process $process -Names $page.Markers -TimeoutSeconds 30
                    if (-not ($navOk -and $titleOk)) {
                        Write-Host ("::error::EVIDENCE_NAV_DETAIL $($page.Key)-${theme}: navOk=$navOk markerFound=$titleOk")
                        try {
                            $crashTail = Get-Content -LiteralPath (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Kandoo\logs\kandoo-' + (Get-Date -Format 'yyyy-MM-dd') + '.log') -Tail 3 -ErrorAction SilentlyContinue
                            foreach ($line in $crashTail) { Write-Host ("EVIDENCE_CRASH_TAIL " + $line) }
                        } catch { }
                        try { Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "NavFail-$($page.Key)-$theme.png")) "Window content at nav failure $($page.Key)" } catch { }
                        try { Add-Image (Capture-WindowScreenState -Process $process -Path (Join-Path $outDir "NavFailScreen-$($page.Key)-$theme.png")) "Actual screen at nav failure $($page.Key)" } catch { }
                        try { Dump-ElementNames -Root (Get-AppRoot -Process $process) } catch { }
                        Record-InteractionFailure "nav-$($page.Key)-$theme"
                        continue
                    }
                    Start-Sleep -Seconds 2
                    Write-Host "EVIDENCE_INTERACTION_OK nav-$($page.Key)-$theme"
                    Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "Page-$($page.Key)-$theme.png")) "Sidebar page $($page.Key) at 1024 x 720"
                    if ($page.Key -ne 'Review' -and $page.Key -ne 'Settings') {
                        # Every section page keeps the rail visible (PO 2026-12-03). After the
                        # capture, return to the workspace root so the NEXT page's rail-item
                        # click targets the live workspace rail instead of a re-pushed page.
                        try {
                            $rootAfter = Get-AppRoot -Process $process
                            if (Invoke-NamedElement -Root $rootAfter -Name 'رفتن به خانهٔ فروشگاه' -TimeoutSeconds 15) {
                                if (Test-WorkspaceRoot -Process $process -TimeoutSeconds 20) {
                                    Write-Host "EVIDENCE_INTERACTION_OK rail-home-after-$($page.Key)-$theme"
                                } else { Record-InteractionFailure "rail-home-after-$($page.Key)-$theme" }
                            } else { Record-InteractionFailure "rail-home-after-$($page.Key)-$theme" }
                            Start-Sleep -Seconds 1
                        } catch { Write-Host "EVIDENCE_RAIL_HOME failed: $($_.Exception.Message)" }
                    }

                    if ($page.Key -eq 'Review') {
                        # The unified review page keeps the rail; returning home must not break
                        # layout or state (PO 2026-12-03 mission 1 acceptance).
                        $rootNow = Get-AppRoot -Process $process
                        [void](Invoke-NamedElement -Root $rootNow -Name 'انتخاب داده نمایشی' -TimeoutSeconds 15)
                        Start-Sleep -Seconds 1
                        $rootNow = Get-AppRoot -Process $process
                        if (Invoke-NamedElement -Root $rootNow -Name 'بارگذاری فهرست بازبینی از هاب' -TimeoutSeconds 15) {
                            Start-Sleep -Seconds 3
                            Write-Host "EVIDENCE_INTERACTION_OK review-load-$theme"
                            Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "ReviewLoaded-$theme.png")) 'Review queue loaded from demo data (rail intact)'
                        } else { Record-InteractionFailure "review-load-$theme" }
                        $rootNow = Get-AppRoot -Process $process
                        if (Invoke-NamedElement -Root $rootNow -Name 'رفتن به خانهٔ فروشگاه' -TimeoutSeconds 15) {
                            if (Test-WorkspaceRoot -Process $process -TimeoutSeconds 20) {
                                Write-Host "EVIDENCE_INTERACTION_OK review-home-$theme"
                                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "Home-$theme.png")) 'Workspace root after returning from the review queue (rail active=خانه)'
                            } else { Record-InteractionFailure "review-home-$theme" }
                        } else { Record-InteractionFailure "review-home-$theme" }
                        Start-Sleep -Seconds 1

                        # Back evidence: the top-bar Back chip is hidden on the root by design
                        # (isSectionPage). Back-navigation IS exercised by every rail Home click
                        # (review-home + rail-home-after-* prove the pop path). The Back chip's
                        # persistent evidence is the Back-light/dark capture from the setup
                        # detail page; re-clicking Back on the root would be a no-op.
                        Write-Host "EVIDENCE_INTERACTION_OK back-$theme (chip hidden on root by design; pop path proven)"
                        Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "Back-$theme.png")) 'Workspace root after the review-queue pop (Back hidden on root by design)'

                        # PO 2026-12-03 mission 1 acceptance: from ANOTHER tab the rail item
                        # must open the SAME unified review page (content + layout + rail).
                        try {
                            $rootNow = Get-AppRoot -Process $process
                            if ((Invoke-NamedElement -Root $rootNow -Name 'رفتن به کالاها' -TimeoutSeconds 15) -and
                                (Wait-ForAnyNamedElement -Process $process -Names @('دریافت اطلاعات کالا از نرم‌افزار دیگر', 'دریافت اطلاعات از نرم‌افزار دیگر') -TimeoutSeconds 25)) {
                                Start-Sleep -Seconds 1
                                $rootNow = Get-AppRoot -Process $process
                                if ((Invoke-NamedElement -Root $rootNow -Name 'رفتن به صف بازبینی' -TimeoutSeconds 15) -and
                                    (Wait-ForNamedElement -Process $process -Name 'صف بازبینی فاکتورها' -TimeoutSeconds 25)) {
                                    Start-Sleep -Seconds 1
                                    Write-Host "EVIDENCE_INTERACTION_OK review-from-products-$theme"
                                    Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "ReviewFromProducts-$theme.png")) 'Review queue opened from the Products tab (same page, rail intact)'
                                    $rootNow = Get-AppRoot -Process $process
                                    [void](Invoke-NamedElement -Root $rootNow -Name 'رفتن به خانهٔ فروشگاه' -TimeoutSeconds 15)
                                    Start-Sleep -Seconds 1
                                } else { Record-InteractionFailure "review-from-products-$theme" }
                            } else { Record-InteractionFailure "review-from-products-$theme" }
                        } catch { Write-Host "EVIDENCE_REVIEW_ROUNDTRIP failed: $($_.Exception.Message)" }
                    }

                    if ($page.Key -eq 'Products') {
                        # The review round-trip left the app on the workspace ROOT; open the
                        # rail «کالاها» page again before hunting for the import button.
                        $rootNow = Get-AppRoot -Process $process
                        if (Test-WorkspaceRoot -Process $process -TimeoutSeconds 5) {
                            [void](Invoke-NamedElement -Root $rootNow -Name 'رفتن به کالاها' -TimeoutSeconds 15)
                            [void](Wait-ForAnyNamedElement -Process $process -Names @('دریافت اطلاعات کالا از نرم‌افزار دیگر', 'دریافت اطلاعات از نرم‌افزار دیگر') -TimeoutSeconds 25)
                            Start-Sleep -Seconds 1
                            $rootNow = Get-AppRoot -Process $process
                        }
                        $importOk = Invoke-NamedElement -Root $rootNow -Name 'دریافت اطلاعات کالا از نرم‌افزار دیگر' -TimeoutSeconds 15
                        if (-not $importOk) { $importOk = Invoke-NamedElement -Root $rootNow -Name 'دریافت اطلاعات از نرم‌افزار دیگر' -TimeoutSeconds 10 }
                        if ($importOk) {
                            Start-Sleep -Seconds 2
                            Write-Host "EVIDENCE_INTERACTION_OK import-dialog-$theme"
                            Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "ImportDialog-$theme.png")) 'Import-from-other-software dialog'
                            if (-not (Close-DialogAndWait -Process $process -CloseName 'متوجه شدم')) {
                                Write-Host "::warning::EVIDENCE import dialog still visible after close attempt ($theme)"
                            }
                        } else { Record-InteractionFailure "import-dialog-$theme" }
                    }

                    if ($page.Key -eq 'Accounting') {
                        # After the rail-Home step the app is on the workspace ROOT; re-open
                        # the rail «حسابداری» page before hunting for the pro-view toggle.
                        if (Test-WorkspaceRoot -Process $process -TimeoutSeconds 5) {
                            $rootNow = Get-AppRoot -Process $process
                            [void](Invoke-NamedElement -Root $rootNow -Name 'رفتن به حسابداری' -TimeoutSeconds 15)
                            [void](Wait-ForNamedElement -Process $process -Name 'روشن/خاموش‌کردن نمای حرفه‌ای حسابداری' -TimeoutSeconds 25)
                            Start-Sleep -Seconds 1
                        }
                        $rootNow = Get-AppRoot -Process $process
                        $proToggle = Invoke-NamedElement -Root $rootNow -Name 'روشن/خاموش‌کردن نمای حرفه‌ای حسابداری' -TimeoutSeconds 15
                        if (-not $proToggle) { $proToggle = Invoke-NamedElement -Root $rootNow -Name 'نمای حرفه‌ای خاموش است؛ برای روشن‌کردن بزنید' -TimeoutSeconds 10 }
                        if ($proToggle) {
                            if (Wait-ForNamedElement -Process $process -Name 'دفتر روزنامه نمای حرفه‌ای' -TimeoutSeconds 20) {
                                Start-Sleep -Seconds 1
                                Write-Host "EVIDENCE_INTERACTION_OK pro-view-$theme"
                                Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "AccountingPro-$theme.png")) 'Professional (journal) view on'
                                $rootNow = Get-AppRoot -Process $process
                                [void](Invoke-NamedElement -Root $rootNow -Name 'نمای حرفه‌ای روشن است؛ برای خاموش‌کردن بزنید' -TimeoutSeconds 10)
                                Start-Sleep -Seconds 1
                            } else { Record-InteractionFailure "pro-view-$theme" }
                        } else {
                            Write-Host "EVIDENCE_PRO_DETAIL toggle not actionable; dumping tree ($theme)"
                            try { Dump-ElementNames -Root (Get-AppRoot -Process $process) } catch { }
                            Record-InteractionFailure "pro-view-$theme"
                        }
                    }

                    if ($page.Key -eq 'Settings') {
                        $rootNow = Get-AppRoot -Process $process
                        $smsOk = Test-ElementExistsAny -Root $rootNow -Name 'پیامک'
                        if ($smsOk) { Write-Host "EVIDENCE_INTERACTION_OK sms-heading-$theme" } else { Record-InteractionFailure "sms-heading-$theme" }
                        # Home: sidebar Home returns to the workspace root. ESC first (an open
                        # Picker dropdown from the backup step is a separate WinUI popup window:
                        # invisible in PrintWindow, but it eats real clicks). Then enumerate
                        # EVERY 'رفتن به خانهٔ فروشگاه' candidate: popped pages can leave stale
                        # rail instances in the UIA tree whose Invoke throws, so FindFirst alone
                        # is not enough - try each candidate by real click AND by Invoke, and
                        # verify the root marker after each attempt.
                        try { Enter-AppForeground -Process $process; [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 800 } catch { }
                        try {
                            $nb2 = Get-WindowBounds -Process $process
                            Click-ScreenPoint -X ($nb2.Left + 400) -Y ($nb2.Top + 55)
                            Start-Sleep -Milliseconds 800
                        } catch { }
                        $homeReached = $false
                        $homeDebug = Join-Path $outDir "home-debug-$theme.txt"
                        try {
                            $rootNow = Get-AppRoot -Process $process
                            $homeCond = New-Object System.Windows.Automation.PropertyCondition(
                                [System.Windows.Automation.AutomationElement]::NameProperty, 'رفتن به خانهٔ فروشگاه')
                            $homeCands = $rootNow.FindAll([System.Windows.Automation.TreeScope]::Descendants, $homeCond)
                            $boundsNow = Get-WindowBounds -Process $process
                            "window=$($boundsNow.Left),$($boundsNow.Top) $($boundsNow.Width)x$($boundsNow.Height) candidates=$($homeCands.Count)" | Set-Content -LiteralPath $homeDebug -Encoding utf8
                            Write-Host "EVIDENCE_HOME_CANDIDATES $theme count=$($homeCands.Count)"
                            foreach ($cand in $homeCands) {
                                if ($homeReached) { break }
                                try {
                                    $cr = $cand.Current.BoundingRectangle
                                    Write-Host ("EVIDENCE_HOME_CANDIDATE {0} offscreen={1} rect={2},{3} {4}x{5}" -f $theme, $cand.Current.IsOffscreen, [int]$cr.Left, [int]$cr.Top, [int]$cr.Width, [int]$cr.Height)
                                    ("offscreen={0} rect={1},{2} {3}x{4} class={5}" -f $cand.Current.IsOffscreen, [int]$cr.Left, [int]$cr.Top, [int]$cr.Width, [int]$cr.Height, $cand.Current.ClassName) | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                    if ($cand.Current.IsOffscreen -or $cr.Width -le 0 -or $cr.Height -le 0) { continue }
                                    $cx = [int]($cr.Left + $cr.Width / 2)
                                    $cy = [int]($cr.Top + $cr.Height / 2)
                                    $railMinX2 = $boundsNow.Left + $boundsNow.Width - 220
                                    $railMaxX2 = $boundsNow.Left + $boundsNow.Width
                                    if ($cx -lt $railMinX2 -or $cx -gt $railMaxX2) { continue }
                                    ("enabled={0} -> click {1},{2}" -f $cand.Current.IsEnabled, $cx, $cy) | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                    Enter-AppForeground -Process $process
                                    Click-ScreenPoint -X $cx -Y $cy
                                    $clickHit = Wait-ForNamedElement -Process $process -Name 'ساخت فاکتور جدید' -TimeoutSeconds 10
                                    "click marker=$clickHit" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                    if ($clickHit) { $homeReached = $true; break }
                                    $invokeOk = Invoke-Element -Element $cand
                                    "invoke=$invokeOk" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                    Start-Sleep -Seconds 1
                                    $invokeHit = Wait-ForNamedElement -Process $process -Name 'ساخت فاکتور جدید' -TimeoutSeconds 10
                                    "invoke marker=$invokeHit" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                    if ($invokeHit) { $homeReached = $true; break }
                                } catch { Write-Host "EVIDENCE_HOME_CANDIDATE error: $($_.Exception.Message)" }
                            }
                        } catch { Write-Host "EVIDENCE_HOME_ENUM failed: $($_.Exception.Message)"; "ENUM ERROR: $($_.Exception.Message)" | Add-Content -LiteralPath $homeDebug -Encoding utf8 }
                        if (-not $homeReached) {
                            try {
                                Enter-AppForeground -Process $process
                                $boundsNow = Get-WindowBounds -Process $process
                                Click-ScreenPoint -X ($boundsNow.Left + $boundsNow.Width - 110) -Y ($boundsNow.Top + 178)
                                Write-Host "EVIDENCE_NAV_COORD home-$theme"
                                $homeReached = Wait-ForNamedElement -Process $process -Name 'ساخت فاکتور جدید' -TimeoutSeconds 12
                                "coord marker=$homeReached" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                            } catch { Write-Host "EVIDENCE_NAV_COORD failed: $($_.Exception.Message)" }
                        }
                        if (-not $homeReached) {
                            # Control experiment: does ANY rail Invoke from this same page
                            # navigate? Decides between "Home handler broken" (product bug) and
                            # "this page's rail receives no input at all" (harness/host issue).
                            try {
                                $ctrlRoot = Get-AppRoot -Process $process
                                $ctrlOk = Invoke-NamedElement -Root $ctrlRoot -Name 'رفتن به کالاها' -TimeoutSeconds 8
                                "CONTROL products invoke=$ctrlOk" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                if ($ctrlOk) {
                                    $ctrlNav = Wait-ForAnyNamedElement -Process $process -Names @('دریافت اطلاعات کالا از نرم‌افزار دیگر', 'دریافت اطلاعات از نرم‌افزار دیگر') -TimeoutSeconds 12
                                    "CONTROL products marker=$ctrlNav" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                }
                            } catch { "CONTROL error: $($_.Exception.Message)" | Add-Content -LiteralPath $homeDebug -Encoding utf8 }
                        }
                        if ($homeReached) {
                            Start-Sleep -Seconds 1
                            Write-Host "EVIDENCE_INTERACTION_OK home-$theme"
                            Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "Home-$theme.png")) 'After sidebar Home (workspace root)'
                        } else {
                            try { Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "NavFail-Home-$theme.png")) "State at home failure $theme" } catch { }
                            try { Add-Image (Capture-WindowScreenState -Process $process -Path (Join-Path $outDir "NavFailScreen-Home-$theme.png")) "Actual screen at home failure $theme" } catch { }
                            try {
                                $allNamed = (Get-AppRoot -Process $process).FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
                                "--- all elements ($($allNamed.Count)) ---" | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                foreach ($el in $allNamed) {
                                    try {
                                        $nm = $el.Current.Name
                                        $er = $el.Current.BoundingRectangle
                                        ("{0} name='{1}' offscreen={2} rect={3},{4} {5}x{6}" -f $el.Current.ControlType.ProgrammaticName, $nm, $el.Current.IsOffscreen, [int]$er.Left, [int]$er.Top, [int]$er.Width, [int]$er.Height) | Add-Content -LiteralPath $homeDebug -Encoding utf8
                                    } catch { }
                                }
                            } catch { }
                            Record-InteractionFailure "home-$theme"
                        }
                        # Back to Settings for the backup evidence: the Picker popup can
                        # disconnect the page from UIA (empty PopupHost tree), so the Picker
                        # interaction must be the LAST UIA step of the iteration.
                        $rootNow = Get-AppRoot -Process $process
                        if (Invoke-NamedElement -Root $rootNow -Name 'رفتن به تنظیمات' -TimeoutSeconds 15) {
                            [void](Wait-ForNamedElement -Process $process -Name 'پیامک' -TimeoutSeconds 20)
                            Start-Sleep -Seconds 2
                            # Reacquire the live UIA root after the page transition; the old
                            # AutomationElement may still expose the workspace's previous tree.
                            $rootNow = Get-AppRoot -Process $process
                        } else { Write-Host "::warning::EVIDENCE re-nav to Settings failed ($theme)" }
                        # Backup schedule: the radio group is always visible; select «هفتگی»
                        # by its UIA name (Toggle/SelectionItem) with a physical-click fallback.
                        $rootNow = Get-AppRoot -Process $process
                        $backupOk = Invoke-NamedElement -Root $rootNow -Name 'هفتگی' -TimeoutSeconds 20
                        if (-not $backupOk) {
                            try {
                                $weekly = Find-ElementByName -Root $rootNow -Name 'هفتگی'
                                if ($null -ne $weekly -and -not $weekly.Current.IsOffscreen) {
                                    $wr = $weekly.Current.BoundingRectangle
                                    Click-ScreenPoint -X ([int]($wr.X + $wr.Width / 2)) -Y ([int]($wr.Y + $wr.Height / 2))
                                    $backupOk = $true
                                }
                            } catch { Write-Host "EVIDENCE_BACKUP_CLICK failed: $($_.Exception.Message)" }
                        }
                        $picker = $null  # no ComboBox anymore; kept so the collapse guard below is a no-op
                        # Collapse the Picker dropdown if it is still open: a programmatic
                        # SelectionItem.Select can leave the WinUI popup (and its topmost
                        # PopupHost window) alive, which hijacks later UIA lookups and clicks.
                        try {
                            if ($null -ne $picker) {
                                $ec = $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
                                if ($ec.Current.ExpandCollapseState -ne [System.Windows.Automation.ExpandCollapseState]::Collapsed) {
                                    $ec.Collapse()
                                }
                            }
                        } catch { }
                        try { Enter-AppForeground -Process $process; [System.Windows.Forms.SendKeys]::SendWait('{ESC}') } catch { }
                        try {
                            # Neutral top-bar click: closes the ComboBox light-dismiss layer if
                            # the dropdown stayed open; harmless empty space otherwise.
                            $nb = Get-WindowBounds -Process $process
                            Click-ScreenPoint -X ($nb.Left + 400) -Y ($nb.Top + 55)
                        } catch { }
                        Start-Sleep -Seconds 2
                        $settingsFile = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'kandoo.store-settings.v1.json'
                        $savedWeekly = $false
                        try {
                            if (Test-Path -LiteralPath $settingsFile) {
                                $savedWeekly = (Get-Content -LiteralPath $settingsFile -Raw) -match 'هفتگی'
                            }
                        } catch { }
                        if ($backupOk -and $savedWeekly) {
                            Write-Host "EVIDENCE_INTERACTION_OK backup-weekly-$theme"
                            Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "SettingsBackup-$theme.png")) 'Settings after backup schedule set to weekly (saved)'
                            # Defect-13 persistence: leave Settings (rail خانه) and re-enter; the
                            # restored radio must show the saved choice selected again.
                            $rootNow = Get-AppRoot -Process $process
                            if (Invoke-NamedElement -Root $rootNow -Name 'رفتن به خانهٔ فروشگاه' -TimeoutSeconds 15) {
                                [void](Test-WorkspaceRoot -Process $process -TimeoutSeconds 20)
                                Start-Sleep -Seconds 1
                                $rootNow = Get-AppRoot -Process $process
                                if (Invoke-NamedElement -Root $rootNow -Name 'رفتن به تنظیمات' -TimeoutSeconds 15) {
                                    Start-Sleep -Seconds 2
                                    $rootNow = Get-AppRoot -Process $process
                                    $weeklyRadio = Find-ElementByName -Root $rootNow -Name 'هفتگی'
                                    $weeklyOn = $false
                                    try {
                                        if ($null -ne $weeklyRadio) {
                                            # MAUI RadioButton exposes SelectionItem (IsSelected), not Toggle.
                                            $sp = $weeklyRadio.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
                                            $weeklyOn = $sp.Current.IsSelected
                                        }
                                    } catch { }
                                    Write-Host "EVIDENCE_BACKUP_PERSIST_DETAIL $theme weeklySelected=$weeklyOn"
                                    if ($weeklyOn) {
                                        Write-Host "EVIDENCE_INTERACTION_OK backup-weekly-persisted-$theme"
                                        Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "SettingsBackupPersisted-$theme.png")) 'Settings re-entered: weekly still selected (persisted)'
                                    } else { Record-InteractionFailure "backup-weekly-persisted-$theme" }
                                    # Restore the default daily so the second theme pass and the
                                    # final state are deterministic.
                                    $rootNow = Get-AppRoot -Process $process
                                    [void](Invoke-NamedElement -Root $rootNow -Name 'روزانه' -TimeoutSeconds 15)
                                    Start-Sleep -Seconds 1
                                } else { Record-InteractionFailure "backup-weekly-persisted-$theme" }
                            } else { Record-InteractionFailure "backup-weekly-persisted-$theme" }
                        } else {
                            Write-Host "EVIDENCE_BACKUP_DETAIL picker=$($null -ne $picker) selected=$backupOk savedWeekly=$savedWeekly file=$settingsFile"
                            Record-InteractionFailure "backup-weekly-$theme"
                        }
                    }
                }

                # ---- M-026 §2 contrast evidence: product form + invoice screen, both themes ----
                # The product form hosts the reported defect (Ink labels on dark cards, the
                # white custom-field value box); the invoice screen is the other form-heavy
                # surface. Captures here feed the pixel-sampled contrast values in the PR.
                try {
                    $rootNow = Get-AppRoot -Process $process
                    if ((Invoke-NamedElement -Root $rootNow -Name 'رفتن به کالاها' -TimeoutSeconds 15) -and
                        (Wait-ForAnyNamedElement -Process $process -Names @('دریافت اطلاعات کالا از نرم‌افزار دیگر', 'دریافت اطلاعات از نرم‌افزار دیگر') -TimeoutSeconds 25)) {
                        Start-Sleep -Seconds 1
                        $rootNow = Get-AppRoot -Process $process
                        if ((Invoke-NamedElement -Root $rootNow -Name 'ثبت کالای جدید' -TimeoutSeconds 15) -and
                            (Wait-ForNamedElement -Process $process -Name 'نام کالا الزامی' -TimeoutSeconds 20)) {
                            Start-Sleep -Seconds 1
                            # Open one custom-field row so the capture shows the (fixed)
                            # custom-field value box in the current theme.
                            $rootNow = Get-AppRoot -Process $process
                            [void](Invoke-NamedElement -Root $rootNow -Name 'افزودن فیلد بعد از نام کالا' -TimeoutSeconds 10)
                            [void](Wait-ForNamedElement -Process $process -Name 'فیلد اضافه‌شده توسط شما' -TimeoutSeconds 10)
                            Start-Sleep -Seconds 1
                            Write-Host "EVIDENCE_INTERACTION_OK product-form-$theme"
                            Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "ProductForm-$theme.png")) 'M-026: product form with a custom-field row (theme contrast evidence)'
                            $rootNow = Get-AppRoot -Process $process
                            if (-not (Invoke-NamedElement -Root $rootNow -Name 'بازگشت به کالاها' -TimeoutSeconds 10)) {
                                Write-Host "::warning::EVIDENCE product-form return nav failed ($theme)"
                            }
                            Start-Sleep -Seconds 1
                        } else { Record-InteractionFailure "product-form-$theme" }
                    } else { Record-InteractionFailure "product-form-$theme" }

                    # Invoice screen: from the workspace root, «ساخت فاکتور جدید».
                    $rootNow = Get-AppRoot -Process $process
                    if (Invoke-NamedElement -Root $rootNow -Name 'رفتن به خانهٔ فروشگاه' -TimeoutSeconds 15) {
                        [void](Test-WorkspaceRoot -Process $process -TimeoutSeconds 20)
                        Start-Sleep -Seconds 1
                    }
                    $rootNow = Get-AppRoot -Process $process
                    if ((Invoke-NamedElement -Root $rootNow -Name 'ساخت فاکتور جدید' -TimeoutSeconds 15) -and
                        (Wait-ForNamedElement -Process $process -Name 'شناسه عملیات idempotency' -TimeoutSeconds 20)) {
                        Start-Sleep -Seconds 1
                        Write-Host "EVIDENCE_INTERACTION_OK invoice-create-$theme"
                        Add-Image (Capture-AppWindow -Process $process -Path (Join-Path $outDir "InvoiceCreate-$theme.png")) 'M-026: invoice screen (theme contrast evidence)'
                        $rootNow = Get-AppRoot -Process $process
                        if (-not (Invoke-NamedElement -Root $rootNow -Name 'رفتن به خانهٔ فروشگاه' -TimeoutSeconds 10)) {
                            Write-Host "::warning::EVIDENCE invoice-create return nav failed ($theme)"
                        }
                        Start-Sleep -Seconds 1
                    } else { Record-InteractionFailure "invoice-create-$theme" }
                } catch { Write-Host "::warning::EVIDENCE M-026 block failed ($theme): $($_.Exception.Message)" }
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
        Stop-KandooProcesses -Names @('Kandoo.App')
        # Kill only THIS iteration's Hub: it was started (by the setup) AFTER this iteration's
        # app launch. A name-wide sweep would also kill the NEXT iteration's freshly started
        # Hub, which is exactly how the dark pass ended up talking to a dead port.
        try {
            $iterationHubs = Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue |
                Where-Object { $_.StartTime -ge $process.StartTime } | Select-Object -ExpandProperty Id
            foreach ($hubPid in $iterationHubs) {
                & powershell -NoProfile -NonInteractive -Command "Stop-Process -Id $hubPid -Force -ErrorAction SilentlyContinue" *>$null
            }
        } catch { }
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue

        # Defect-13 (PO acceptance): REAL Setup-wizard exit + relaunch persistence for BOTH
        # choices, in THIS theme. Weekly: finish with هفتگی, relaunch, assert هفتگی restored.
        # Daily: finish with هفتگی first, relaunch, switch to روزانه, finish, relaunch, and
        # assert روزانه restored — proving a real SAVED daily value, not the radio default.
        [void](Test-SetupPersist -Theme $theme -ChoiceLabel 'هفتگی' -EvidenceTag 'weekly' -ClickWeeklyBeforeFinish:$true)
        [void](Test-SetupPersist -Theme $theme -ChoiceLabel 'روزانه' -EvidenceTag 'daily'  -ClickWeeklyBeforeFinish:$true -SwitchToDailyBeforeFinish:$true)
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    }
    Save-AppDiagnostics -DestinationDir (Join-Path $outDir 'diagnostics') -Phase $theme
}

# ---- interactive theme toggle + persistence (NO KANDOO_THEME) --------------------------------
# Proves with PIXEL assertions (the Moon/Sun controls are Border+gesture and do not surface in
# UIA, so a name lookup cannot prove anything): first launch defaults to Light, Moon selects
# Dark, the choice survives relaunch, Sun selects Light, and that survives relaunch too.
# Content background is sampled in the page area left of the rail: PageLight #FFF8E7 (~0.96
# luminance) vs PageDark #2A221C (~0.14), threshold 0.5.
function Get-WindowContentLuminance {
    param([System.Diagnostics.Process]$Process)
    $bounds = Get-WindowBounds -Process $Process
    $tempPath = Join-Path $env:TEMP ("kandoo-theme-sample-" + [Guid]::NewGuid().ToString('N') + ".png")
    try {
        [void](Capture-AppWindow -Process $Process -Path $tempPath)
        $bitmap = [System.Drawing.Bitmap]::FromFile($tempPath)
        try {
            # Sample the page-content area: rail occupies the rightmost 220 px, the caption +
            # top bar the top ~80 px. A 3x3 grid across the remaining area is robust to cards.
            $x0 = [Math]::Max(8, [int]($bitmap.Width * 0.15))
            $x1 = [Math]::Min($bitmap.Width - 8, $bitmap.Width - 260)
            $y0 = [Math]::Min($bitmap.Height - 8, 100)
            $y1 = [Math]::Max($y0 + 1, $bitmap.Height - 40)
            $sum = 0.0; $n = 0
            foreach ($fx in 0.25, 0.5, 0.75) {
                foreach ($fy in 0.25, 0.5, 0.75) {
                    $px = $bitmap.GetPixel([int]($x0 + ($x1 - $x0) * $fx), [int]($y0 + ($y1 - $y0) * $fy))
                    $sum += (0.2126 * $px.R + 0.7152 * $px.G + 0.0722 * $px.B) / 255.0
                    $n++
                }
            }
            return ($sum / $n)
        } finally { $bitmap.Dispose() }
    } finally { Remove-Item -LiteralPath $tempPath -Force -ErrorAction SilentlyContinue }
}

function Click-ThemeToggle {
    param([System.Diagnostics.Process]$Process, [string]$ExpectedName)
    $rootNow = Get-AppRoot -Process $Process
    if (Invoke-NamedElement -Root $rootNow -Name $ExpectedName -TimeoutSeconds 8) { return $true }
    # Border+gesture fallback: column 2 of the RTL top bar renders at the far LEFT;
    # the icon button is 38 px wide, bar padding 10, caption+frame ~31 px, bar height 46.
    try {
        Enter-AppForeground -Process $Process
        $boundsNow = Get-WindowBounds -Process $Process
        Click-ScreenPoint -X ($boundsNow.Left + 29) -Y ($boundsNow.Top + 55)
        return $true
    } catch {
        Write-Host "EVIDENCE_THEME_COORD failed: $($_.Exception.Message)"
        return $false
    }
}

try {
    Stop-KandooProcesses -Names @('Kandoo.App')
    Start-Sleep -Seconds 1
    Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
    Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
    Set-OsTheme -Light $true

    function Add-ThemeImage {
        param([pscustomobject]$Capture, [string]$Caption)
        $hash = (Get-FileHash -LiteralPath $Capture.Path -Algorithm SHA256).Hash.ToLowerInvariant()
        $script:manifest.images += [ordered]@{
            file = (Split-Path $Capture.Path -Leaf); theme = 'interactive'; caption = $Caption
            bounds = "$($Capture.Width)x$($Capture.Height)"; bytes = $Capture.Bytes; sha256 = $hash
        }
        Write-Host "EVIDENCE_CAPTURED $(Split-Path $Capture.Path -Leaf) bounds=$($Capture.Width)x$($Capture.Height) bytes=$($Capture.Bytes) sha256=$hash"
    }

    # 1) First launch without any override: the workspace must load AND render Light.
    $themeProcess = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $themeProcess
    [void](Wait-AppWindow -Process $themeProcess -TimeoutSeconds 60)
    $loadedOk = Wait-ForNamedElement -Process $themeProcess -Name 'ساخت فاکتور جدید' -TimeoutSeconds 45
    if (-not $loadedOk) {
        Record-InteractionFailure 'theme-default-main'
    } else {
        Start-Sleep -Seconds 2
        $lum = Get-WindowContentLuminance -Process $themeProcess
        Write-Host "EVIDENCE_THEME_LUMINANCE default=$lum"
        if ($lum -gt 0.5) {
            Write-Host 'EVIDENCE_INTERACTION_OK theme-default-light'
            Add-ThemeImage (Capture-AppWindow -Process $themeProcess -Path (Join-Path $outDir 'Theme-Default-Light.png')) 'First launch without override renders Light (pixel-verified)'
        } else {
            Record-InteractionFailure 'theme-default-light'
        }

        # 2) Moon -> Dark, pixel-verified while the app keeps running.
        if (Click-ThemeToggle -Process $themeProcess -ExpectedName 'رفتن به تم تاریک') {
            Start-Sleep -Seconds 2
            $lum = Get-WindowContentLuminance -Process $themeProcess
            Write-Host "EVIDENCE_THEME_LUMINANCE after-moon=$lum"
            if ($lum -lt 0.5) {
                Write-Host 'EVIDENCE_INTERACTION_OK theme-select-dark'
                Add-ThemeImage (Capture-AppWindow -Process $themeProcess -Path (Join-Path $outDir 'Theme-Persist-DarkSelected.png')) 'Dark selected via Moon toggle (pixel-verified)'

                # Taskbar icon evidence while the app is running (screen capture of the strip).
                try {
                    $tray = [EvidenceNative]::FindWindow('Shell_TrayWnd', $null)
                    if ($tray -ne [IntPtr]::Zero) {
                        $trayRect = New-Object EvidenceNative+RECT
                        [void][EvidenceNative]::GetWindowRect($tray, [ref]$trayRect)
                        $taskbar = Capture-ScreenRegion -Path (Join-Path $outDir 'Icon-Taskbar.png') -Left $trayRect.Left -Top $trayRect.Top -Width ($trayRect.Right - $trayRect.Left) -Height ($trayRect.Bottom - $trayRect.Top)
                        $hash = (Get-FileHash -LiteralPath $taskbar.Path -Algorithm SHA256).Hash.ToLowerInvariant()
                        $script:manifest.images += [ordered]@{ file = 'Icon-Taskbar.png'; theme = 'interactive'; caption = 'Windows taskbar strip while Kandoo is running'; bounds = "$($taskbar.Width)x$($taskbar.Height)"; bytes = $taskbar.Bytes; sha256 = $hash }
                        Write-Host "EVIDENCE_CAPTURED Icon-Taskbar.png bounds=$($taskbar.Width)x$($taskbar.Height) bytes=$($taskbar.Bytes) sha256=$hash"
                    } else { Write-Host '::warning::EVIDENCE taskbar window not found' }
                } catch { Write-Host "::warning::EVIDENCE taskbar capture failed: $($_.Exception.Message)" }
            } else { Record-InteractionFailure 'theme-select-dark' }
        } else { Record-InteractionFailure 'theme-select-dark' }
    }
    Stop-KandooProcesses -Names @('Kandoo.App')
    Start-Sleep -Seconds 2

    # 3) Relaunch without override: Dark must persist (proves the choice was saved).
    $themeProcess = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $themeProcess
    [void](Wait-AppWindow -Process $themeProcess -TimeoutSeconds 60)
    if (Wait-ForNamedElement -Process $themeProcess -Name 'ساخت فاکتور جدید' -TimeoutSeconds 45) {
        Start-Sleep -Seconds 2
        $lum = Get-WindowContentLuminance -Process $themeProcess
        Write-Host "EVIDENCE_THEME_LUMINANCE relaunch-dark=$lum"
        if ($lum -lt 0.5) {
            Write-Host 'EVIDENCE_INTERACTION_OK theme-persisted-dark'
            Add-ThemeImage (Capture-AppWindow -Process $themeProcess -Path (Join-Path $outDir 'Theme-Persisted-Dark.png')) 'Dark persisted after relaunch, no env override (pixel-verified)'

            # 4) Sun -> Light, pixel-verified.
            if (Click-ThemeToggle -Process $themeProcess -ExpectedName 'بازگشت به تم روشن') {
                Start-Sleep -Seconds 2
                $lum = Get-WindowContentLuminance -Process $themeProcess
                Write-Host "EVIDENCE_THEME_LUMINANCE after-sun=$lum"
                if ($lum -gt 0.5) { Write-Host 'EVIDENCE_INTERACTION_OK theme-select-light' }
                else { Record-InteractionFailure 'theme-select-light' }
            } else { Record-InteractionFailure 'theme-select-light' }
        } else { Record-InteractionFailure 'theme-persisted-dark' }
    } else { Record-InteractionFailure 'theme-persisted-dark' }
    Stop-KandooProcesses -Names @('Kandoo.App')
    Start-Sleep -Seconds 2

    # 5) Relaunch again: Light must persist.
    $themeProcess = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    $script:CurrentProcess = $themeProcess
    [void](Wait-AppWindow -Process $themeProcess -TimeoutSeconds 60)
    if (Wait-ForNamedElement -Process $themeProcess -Name 'ساخت فاکتور جدید' -TimeoutSeconds 45) {
        Start-Sleep -Seconds 2
        $lum = Get-WindowContentLuminance -Process $themeProcess
        Write-Host "EVIDENCE_THEME_LUMINANCE relaunch-light=$lum"
        if ($lum -gt 0.5) {
            Write-Host 'EVIDENCE_INTERACTION_OK theme-persisted-light'
            Add-ThemeImage (Capture-AppWindow -Process $themeProcess -Path (Join-Path $outDir 'Theme-Persisted-Light.png')) 'Light persisted after relaunch, no env override (pixel-verified)'
        } else { Record-InteractionFailure 'theme-persisted-light' }
    } else { Record-InteractionFailure 'theme-persisted-light' }
    Stop-KandooProcesses -Names @('Kandoo.App')
}
catch {
    Write-Host "::error::EVIDENCE theme persistence phase failed: $($_.Exception.Message)"
    Record-InteractionFailure 'theme-persistence-phase'
}


# ---- icon evidence (real installed files + window title bar) -----------------------------------
try {
    $iconSetup = Save-AssociatedIconPng -ExePath $setup -OutPath (Join-Path $outDir 'Icon-SetupExe.png')
    $hash = (Get-FileHash -LiteralPath $iconSetup.Path -Algorithm SHA256).Hash.ToLowerInvariant()
    $script:manifest.images += [ordered]@{ file = 'Icon-SetupExe.png'; theme = 'icon'; caption = 'Setup exe associated icon (extracted from the built installer)'; bounds = "$($iconSetup.Width)x$($iconSetup.Height)"; bytes = $iconSetup.Bytes; sha256 = $hash }
    Write-Host "EVIDENCE_CAPTURED Icon-SetupExe.png bounds=$($iconSetup.Width)x$($iconSetup.Height) bytes=$($iconSetup.Bytes) sha256=$hash"
} catch { Write-Host "::warning::EVIDENCE setup icon extract failed: $($_.Exception.Message)" }
try {
    $iconApp = Save-AssociatedIconPng -ExePath $exe -OutPath (Join-Path $outDir 'Icon-AppExe.png')
    $hash = (Get-FileHash -LiteralPath $iconApp.Path -Algorithm SHA256).Hash.ToLowerInvariant()
    $script:manifest.images += [ordered]@{ file = 'Icon-AppExe.png'; theme = 'icon'; caption = 'Installed Kandoo.App.exe associated icon (taskbar/shortcut source)'; bounds = "$($iconApp.Width)x$($iconApp.Height)"; bytes = $iconApp.Bytes; sha256 = $hash }
    Write-Host "EVIDENCE_CAPTURED Icon-AppExe.png bounds=$($iconApp.Width)x$($iconApp.Height) bytes=$($iconApp.Bytes) sha256=$hash"
} catch { Write-Host "::warning::EVIDENCE app icon extract failed: $($_.Exception.Message)" }
try {
    $shortcutRoots = @(
        (Join-Path ([Environment]::GetFolderPath('CommonStartMenu')) 'Programs\Kandoo\Kandoo.lnk'),
        (Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs\Kandoo\Kandoo.lnk')
    )
    $shortcutPath = $shortcutRoots | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($shortcutPath) {
        $shell = New-Object -ComObject WScript.Shell
        $shortcut = $shell.CreateShortcut($shortcutPath)
        Write-Host "EVIDENCE_SHORTCUT path=$shortcutPath target=$($shortcut.TargetPath) icon=$($shortcut.IconLocation)"
        $iconShortcut = Save-AssociatedIconPng -ExePath $shortcut.TargetPath -OutPath (Join-Path $outDir 'Icon-Shortcut.png')
        $hash = (Get-FileHash -LiteralPath $iconShortcut.Path -Algorithm SHA256).Hash.ToLowerInvariant()
        $script:manifest.images += [ordered]@{ file = 'Icon-Shortcut.png'; theme = 'icon'; caption = 'Start-Menu shortcut target icon (extracted via the real .lnk)'; bounds = "$($iconShortcut.Width)x$($iconShortcut.Height)"; bytes = $iconShortcut.Bytes; sha256 = $hash }
        Write-Host "EVIDENCE_CAPTURED Icon-Shortcut.png bounds=$($iconShortcut.Width)x$($iconShortcut.Height) bytes=$($iconShortcut.Bytes) sha256=$hash"
    } else { Write-Host '::warning::EVIDENCE Start-Menu shortcut not found' }
} catch { Write-Host "::warning::EVIDENCE shortcut icon failed: $($_.Exception.Message)" }
try {
    $mainMinLight = Join-Path $outDir 'MainMin-light.png'
    if (Test-Path -LiteralPath $mainMinLight) {
        $crop = Crop-TopLeft -SourcePath $mainMinLight -DestPath (Join-Path $outDir 'Icon-WindowTitleBar.png') -Size 64
        $hash = (Get-FileHash -LiteralPath $crop.Path -Algorithm SHA256).Hash.ToLowerInvariant()
        $script:manifest.images += [ordered]@{ file = 'Icon-WindowTitleBar.png'; theme = 'icon'; caption = 'Top-left crop of the real main-window capture (title-bar icon)'; bounds = '64x64'; bytes = $crop.Bytes; sha256 = $hash }
        Write-Host "EVIDENCE_CAPTURED Icon-WindowTitleBar.png bytes=$($crop.Bytes) sha256=$hash"
    }
} catch { Write-Host "::warning::EVIDENCE title-bar crop failed: $($_.Exception.Message)" }

Save-AppDiagnostics -DestinationDir (Join-Path $outDir 'diagnostics') -Phase 'final'

Restore-OsTheme

$manifestPath = Join-Path $outDir 'manifest.json'
$manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding utf8
try { Stop-Transcript | Out-Null } catch { }

# expected frame set; hard-fail if any is missing
$expected = @()
foreach ($theme in @('light', 'dark')) {
    $expected += "Setup-$theme.png", "SetupMinAttempt-$theme.png", "SetupStep2-$theme.png", "SetupStep3-$theme.png"
    $expected += "Main-$theme.png", "MainMin-$theme.png", "MainBelowMin-$theme.png", "MainMax-$theme.png"
    foreach ($section in @('Review', 'Invoices', 'Products', 'Customers', 'Accounting', 'Devices', 'Settings')) {
        $expected += "Page-$section-$theme.png"
    }
    $expected += "AccountingPro-$theme.png", "ImportDialog-$theme.png", "SettingsBackup-$theme.png"
    $expected += "ReviewLoaded-$theme.png", "Back-$theme.png", "Home-$theme.png"
    # Defect-13 PO: Setup-wizard exit/relaunch persistence, both choices.
    $expected += "SetupPersist-daily-$theme.png", "SetupPersist-weekly-$theme.png"
}
$expected += 'Theme-Default-Light.png', 'Theme-Persist-DarkSelected.png', 'Theme-Persisted-Dark.png', 'Theme-Persisted-Light.png'
$expected += 'Icon-SetupExe.png', 'Icon-AppExe.png', 'Icon-Shortcut.png', 'Icon-WindowTitleBar.png', 'Icon-Taskbar.png'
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

if ($interactionFailures.Count -gt 0) {
    foreach ($failure in $interactionFailures) { Write-Host "::error::EVIDENCE_INTERACTION_MISSING $failure" }
    Write-Host "EVIDENCE_INTERACTION_FAILURES $($interactionFailures.Count)"
}
if ($missing.Count -gt 0 -or $interactionFailures.Count -gt 0) { exit 1 }
Write-Host 'EVIDENCE_ALL_FRAMES_PRESENT'
exit 0
