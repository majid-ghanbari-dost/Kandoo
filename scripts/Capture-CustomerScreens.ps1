<#
Captures the customer invoice screens (CustomerInvoicesPage + CustomerInvoiceDetailPage) in
LIGHT and DARK by driving the REAL published app with Windows UI Automation — the same
conventions as C-DESIGN's Capture-SetupScreens.ps1 (PR #100), so the repo has one way to
drive the app. Dispatch 2026-12-01, C-AND-CUST; delivery checkpoint issue #120.

What is real here
-----------------
- The published exe is launched and the REAL window is captured at its actual bounds.
- The theme is forced with KANDOO_THEME (C-DESIGN's PR #100 hook).
- The app places the first window on the requested customer screen with KANDOO_CAPTURE_SCREENS
  (CI-only harness hook, same pattern as KANDOO_FORCE_SETUP) and renders labelled synthetic
  fixtures (Decision 30). The fixture rows are synthetic/fictional rows for UI layout capture
  only (Decision 30) — not real data.
- Navigation from the list to the detail page is done by a real UIA tap on the first invoice
  card (the app then runs its real PushAsync handler). If that tap cannot be performed, the
  script falls back to launching the detail screen directly and SAYS SO in the manifest.

What is NOT real here, and must never be claimed
------------------------------------------------
The frames are real renders of the shipped pages, not compositions; nothing is drawn or
mocked. A capture that was not taken is recorded as missing with the reason, never as
captured.

Output
------
- artifacts/design-evidence/screens/CustomerInvoices-<theme>.png and
  CustomerInvoiceDetail-<theme>.png — the file names tools/ci/design-boards/board_manifest.py
  expects (slug = XAML name minus "Page.xaml"), so these count as M-017 all-screens evidence
  and also travel in the kandoo-design-evidence-app-screens artifact.
- artifacts/customer-screens/ — the same PNGs plus per-theme manifests (bytes + sha256 +
  honesty labels) and the app's own capture-progress notes, PLUS the state captures
  CustomerInvoices-banner-<theme>.png, CustomerInvoices-empty-<theme>.png,
  CustomerOtp-<theme>.png and CustomerOtp-locked-<theme>.png (M-029 §2 evidence for the
  customer phone screens). These state files travel ONLY in this artifact — they are not
  the board_manifest.py names and must not be added to design-evidence/screens.

Exit code is 0 even when a capture is missing: the step is advisory (continue-on-error in CI)
and the manifest decides evidence from what is on disk.
#>
param(
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts',
    [int]$SettleMilliseconds = 2500,
    [int]$MarkerTimeoutSeconds = 45
)

$ErrorActionPreference = 'Stop'
Write-Host '::notice::CUST_CAPTURE_START script entered'

trap {
    Write-Host "::error::CUST_CAPTURE_FATAL $($_.Exception.Message)"
    Write-Host "::error::CUST_CAPTURE_FATAL_AT $($_.InvocationInfo.PositionMessage -replace '[\r\n]+', ' | ')"
    try {
        New-Item -ItemType Directory -Force -Path (Join-Path (Get-Location) 'artifacts/customer-screens') | Out-Null
        [ordered]@{ error = $_.Exception.Message; at = "$($_.InvocationInfo.PositionMessage)" } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path (Get-Location) 'artifacts/customer-screens/customer-screens-manifest.json') -Encoding utf8
    } catch { }
    exit 0
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$appDir = if ([System.IO.Path]::IsPathRooted($AppDirectory)) { $AppDirectory } else { Join-Path $workspace $AppDirectory }
$artifactDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$outDir = Join-Path $artifactDir 'customer-screens'
$screensDir = Join-Path $artifactDir 'design-evidence/screens'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
New-Item -ItemType Directory -Force -Path $screensDir | Out-Null

$exe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    Write-Host "::error::customer screenshots not possible: $exe not found"
    exit 0
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;

public static class CustomerCaptureNative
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
[void][CustomerCaptureNative]::SetProcessDPIAware()

function Resolve-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero)
    {
        $handle = [CustomerCaptureNative]::FindVisibleWindowForProcess($Process.Id)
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

function Capture-AppWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $handle = Resolve-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw "no window handle to capture" }
    $rect = New-Object CustomerCaptureNative+RECT
    $null = [CustomerCaptureNative]::GetWindowRect($handle, [ref]$rect)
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

# M-028 §1 / M-032 §2 parity (C-AND-CUST dispatch round 4): pixel evidence that the brand
# mark (the owner's golden hexagon from assets/brand/, never redrawn) renders on every
# captured customer frame. The evidence lands in the per-theme manifests as `logo_mark`
# (uia region + brand-pixel count). The brand PNG's core pixels are the orange family
# around #FE8002 (measured from the asset: ~202 core pixels at a 34x34 render), so the
# matcher targets that family - it deliberately does NOT match the CS.Honey token (#F2A900)
# used by banners/buttons, keeping the mark test specific to the logo.
function Get-FrameBrandMarkEvidence {
    param([System.Diagnostics.Process]$Process, [string]$FramePath)
    $evidence = [ordered]@{
        method       = 'none'
        uia_elements = 0
        region       = ''
        brand_pixels = 0
        ok           = $false
    }
    $bitmap = $null
    try {
        $bitmap = New-Object System.Drawing.Bitmap $FramePath
        $win = New-Object CustomerCaptureNative+RECT
        $null = [CustomerCaptureNative]::GetWindowRect((Resolve-AppWindowHandle -Process $Process), [ref]$win)

        $region = $null
        $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $Process))
        $condition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, 'لوگوی کندو')
        $marks = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
        $evidence.uia_elements = $marks.Count
        if ($marks.Count -gt 0) {
            $topmost = $null
            foreach ($mark in $marks) {
                $rect = $mark.Current.BoundingRectangle
                if ($rect.Width -le 0 -or $rect.Height -le 0) { continue }
                if ($null -eq $topmost -or $rect.Top -lt $topmost.Top) { $topmost = $rect }
            }
            if ($null -ne $topmost) {
                $evidence.method = 'uia'
                $region = [ordered]@{
                    x = [int]($topmost.Left - $win.Left)
                    y = [int]($topmost.Top - $win.Top)
                    w = [int]$topmost.Width
                    h = [int]$topmost.Height
                }
            }
        }
        if ($null -eq $region) {
            # Fallback: the header band (top 15% of the frame, at least 80 px) - the mark
            # always sits in the header row of a customer screen.
            $evidence.method = 'band-fallback'
            $region = [ordered]@{ x = 0; y = 0; w = $bitmap.Width; h = [Math]::Max(80, [int]($bitmap.Height * 0.15)) }
        }
        $evidence.region = "$($region.x),$($region.y),$($region.w),$($region.h)"

        $x1 = [Math]::Max(0, $region.x)
        $y1 = [Math]::Max(0, $region.y)
        $x2 = [Math]::Min($bitmap.Width - 1, $region.x + $region.w - 1)
        $y2 = [Math]::Min($bitmap.Height - 1, $region.y + $region.h - 1)
        $pixels = 0
        for ($y = $y1; $y -le $y2; $y++) {
            for ($x = $x1; $x -le $x2; $x++) {
                $c = $bitmap.GetPixel($x, $y)
                if ($c.R -ge 225 -and $c.G -ge 100 -and $c.G -le 160 -and $c.B -le 55) { $pixels++ }
            }
        }
        $evidence.brand_pixels = $pixels
        # 60 = the calibrated floor (a 34x34 render carries ~202 core pixels; the margin
        # absorbs antialiasing, DPI rounding and UIA rect rounding).
        $evidence.ok = ($pixels -ge 60)
    }
    catch {
        $evidence.method = "error: $($_.Exception.Message)"
    }
    finally {
        if ($null -ne $bitmap) { $bitmap.Dispose() }
    }
    return $evidence
}

function Find-TextElement {
    param($Root, [string]$Name)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Wait-TextVisible {
    param([System.Diagnostics.Process]$Process, [string]$Name, [int]$TimeoutSeconds)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { return $false }
        $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $Process))
        $element = Find-TextElement -Root $root -Name $Name
        if ($null -ne $element -and -not $element.Current.IsOffscreen -and $element.Current.BoundingRectangle.Height -gt 0) {
            return $true
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Click-Element {
    param($Element, [string]$Tag)
    try {
        $pattern = $Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $pattern.Invoke()
        Write-Host "CUST_CAPTURE_CLICK $Tag via InvokePattern"
        return $true
    } catch { }
    try {
        $legacy = $Element.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
        $legacy.DoDefaultAction()
        Write-Host "CUST_CAPTURE_CLICK $Tag via LegacyIAccessible"
        return $true
    } catch { }
    Write-Host "::warning::CUST_CAPTURE_CLICK $Tag failed on both patterns; detail falls back to direct placement"
    return $false
}

$progressFile = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'kandoo.customer-capture-progress.txt'

# The twelve evidence files this script must produce (pinned by CustomerInvoiceDarkModeTests):
# the two M-017 screens x theme at the board_manifest names, plus the four customer-phone
# screen states x theme for the M-029 §2 checklist (state files stay in the customer artifact).
$expectedEvidence = @(
    'CustomerInvoices-light.png',
    'CustomerInvoices-dark.png',
    'CustomerInvoiceDetail-light.png',
    'CustomerInvoiceDetail-dark.png',
    'CustomerInvoices-banner-light.png',
    'CustomerInvoices-banner-dark.png',
    'CustomerInvoices-empty-light.png',
    'CustomerInvoices-empty-dark.png',
    'CustomerOtp-light.png',
    'CustomerOtp-dark.png',
    'CustomerOtp-locked-light.png',
    'CustomerOtp-locked-dark.png'
)

$all = @()
foreach ($theme in @('light', 'dark')) {
    $record = [ordered]@{
        theme      = $theme
        mode       = 'real app window driven by Windows UI Automation (scripts/Capture-CustomerScreens.ps1); frames are real renders of the shipped pages, not compositions'
        fixtures   = 'synthetic/fictional rows for UI layout capture only (Decision 30) - not real data'
        theme_tokens = 'light = board values verbatim (M-016); dark = UiThemePalette.Dark slots (M-017)'
        files      = @()
        navigation = 'planned: UIA tap on the first invoice card'
        warnings   = @()
    }

    $process = $null
    try {
        Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1
        Remove-Item -LiteralPath $progressFile -Force -ErrorAction SilentlyContinue

        $env:KANDOO_THEME = $theme
        $env:KANDOO_CAPTURE_SCREENS = 'invoices'
        $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
        $null = Wait-AppWindow -Process $process -TimeoutSeconds 60
        if (-not (Wait-TextVisible -Process $process -Name 'فاکتور ۱۰۰۱' -TimeoutSeconds $MarkerTimeoutSeconds)) {
            $record.warnings += 'list marker (فاکتور ۱۰۰۱) not visible; the list capture may show the wrong screen'
        }
        Start-Sleep -Milliseconds $SettleMilliseconds

        # 1) The invoices list in this theme.
        $evidenceName = "CustomerInvoices-$theme.png"
        $file1 = Capture-AppWindow -Process $process -Path (Join-Path $screensDir $evidenceName)
        Copy-Item -LiteralPath $file1.FullName -Destination (Join-Path $outDir $evidenceName) -Force
        $logo1 = Get-FrameBrandMarkEvidence -Process $process -FramePath $file1.FullName
        Write-Host ("::notice::CUST_LOGO_EVIDENCE {0} method={1} region={2} pixels={3}" -f $evidenceName, $logo1.method, $logo1.region, $logo1.brand_pixels)
        if (-not $logo1.ok) { Write-Host "::error::CUST_LOGO_MARK_MISSING $evidenceName (method=$($logo1.method) pixels=$($logo1.brand_pixels))" }
        $record.files += [ordered]@{ name = $evidenceName; bytes = $file1.Length; sha256 = (Get-FileHash -LiteralPath $file1.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); logo_mark = $logo1 }

        # 2) Navigate to the detail page with a real UIA tap on the first invoice card.
        $root = [System.Windows.Automation.AutomationElement]::FromHandle((Resolve-AppWindowHandle -Process $process))
        $card = Find-TextElement -Root $root -Name 'فاکتور ۱۰۰۱'
        $navigated = $false
        if ($null -ne $card -and (Click-Element -Element $card -Tag 'invoice-card')) {
            $navigated = Wait-TextVisible -Process $process -Name 'اقلام' -TimeoutSeconds $MarkerTimeoutSeconds
        }
        if ($navigated) {
            Start-Sleep -Milliseconds $SettleMilliseconds
        } else {
            $record.navigation = 'UIA tap on the invoice card did not reach the detail page; falling back to direct placement (still the real app window)'
            $record.warnings += 'detail reached via KANDOO_CAPTURE_SCREENS=detail placement, not via the card tap'
            if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
            Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
            $env:KANDOO_CAPTURE_SCREENS = 'detail'
            $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
            $null = Wait-AppWindow -Process $process -TimeoutSeconds 60
            if (-not (Wait-TextVisible -Process $process -Name 'اقلام' -TimeoutSeconds $MarkerTimeoutSeconds)) {
                $record.warnings += 'detail marker (اقلام) not visible; the detail capture may show the wrong screen'
            }
            Start-Sleep -Milliseconds $SettleMilliseconds
        }

        # 3) The invoice detail in this theme.
        $evidenceName = "CustomerInvoiceDetail-$theme.png"
        $file2 = Capture-AppWindow -Process $process -Path (Join-Path $screensDir $evidenceName)
        Copy-Item -LiteralPath $file2.FullName -Destination (Join-Path $outDir $evidenceName) -Force
        $logo2 = Get-FrameBrandMarkEvidence -Process $process -FramePath $file2.FullName
        Write-Host ("::notice::CUST_LOGO_EVIDENCE {0} method={1} region={2} pixels={3}" -f $evidenceName, $logo2.method, $logo2.region, $logo2.brand_pixels)
        if (-not $logo2.ok) { Write-Host "::error::CUST_LOGO_MARK_MISSING $evidenceName (method=$($logo2.method) pixels=$($logo2.brand_pixels))" }
        $record.files += [ordered]@{ name = $evidenceName; bytes = $file2.Length; sha256 = (Get-FileHash -LiteralPath $file2.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); logo_mark = $logo2 }

        # 4) The remaining customer phone screen states (M-029 §2 evidence): banner,
        #    empty, login and locked — each a real app window at its own placement.
        #    These state files stay in artifacts/customer-screens only (see header).
        $stateCaptures = @(
            @{ placement = 'banner'; name = "CustomerInvoices-banner-$theme.png"; marker = 'فاکتور جدید' },
            @{ placement = 'empty';  name = "CustomerInvoices-empty-$theme.png";  marker = 'هنوز فاکتوری ندارید' },
            @{ placement = 'login';  name = "CustomerOtp-$theme.png";             marker = 'ورود به کندو' },
            @{ placement = 'locked'; name = "CustomerOtp-locked-$theme.png";      marker = 'تعداد دفعات دریافت کد تمام شد' }
        )
        foreach ($state in $stateCaptures) {
            if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
            Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
            $env:KANDOO_CAPTURE_SCREENS = $state.placement
            $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
            $null = Wait-AppWindow -Process $process -TimeoutSeconds 60
            if (-not (Wait-TextVisible -Process $process -Name $state.marker -TimeoutSeconds $MarkerTimeoutSeconds)) {
                $record.warnings += "$($state.placement) marker ($($state.marker)) not visible; the capture may show the wrong screen"
            }
            Start-Sleep -Milliseconds $SettleMilliseconds
            $fileState = Capture-AppWindow -Process $process -Path (Join-Path $outDir $state.name)
            $logoState = Get-FrameBrandMarkEvidence -Process $process -FramePath $fileState.FullName
            Write-Host ("::notice::CUST_LOGO_EVIDENCE {0} method={1} region={2} pixels={3}" -f $state.name, $logoState.method, $logoState.region, $logoState.brand_pixels)
            if (-not $logoState.ok) { Write-Host "::error::CUST_LOGO_MARK_MISSING $($state.name) (method=$($logoState.method) pixels=$($logoState.brand_pixels))" }
            $record.files += [ordered]@{ name = $state.name; bytes = $fileState.Length; sha256 = (Get-FileHash -LiteralPath $fileState.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); logo_mark = $logoState }
        }
    }
    catch {
        $record.warnings += "capture error: $($_.Exception.Message)"
    }
    finally {
        if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:KANDOO_CAPTURE_SCREENS -ErrorAction SilentlyContinue
    }

    if (Test-Path -LiteralPath $progressFile) {
        $record.app_progress = @(Get-Content -LiteralPath $progressFile)
        Get-Content -LiteralPath $progressFile | ForEach-Object { Write-Host "::notice::CUST_CAPTURE_PROGRESS $_" }
    }
    $recordFile = Join-Path $outDir "customer-screens-$theme-manifest.json"
    $record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $recordFile -Encoding utf8
    if ($record.warnings.Count -gt 0) { Write-Host "::warning::customer-screens-$theme warnings: $($record.warnings -join ' | ')" }
    $all += $record
}

$summary = [ordered]@{
    expected   = $expectedEvidence
    captured   = @($all | ForEach-Object { $_.files | ForEach-Object { $_.name } })
    count      = @($all | ForEach-Object { $_.files }).Count
    themes     = @('light', 'dark')
    mode       = 'real app window driven by Windows UI Automation (scripts/Capture-CustomerScreens.ps1); frames are real renders of the shipped pages, not compositions'
    fixtures   = 'synthetic/fictional rows for UI layout capture only (Decision 30) - not real data'
    theme_tokens = 'light = board values verbatim (M-016); dark = UiThemePalette.Dark slots (M-017)'
    logo_evidence = 'per-frame logo_mark fields in customer-screens-<theme>-manifest.json (M-028 §1 / M-032 §2 parity): UIA region of the topmost لوگوی کندو mark plus the brand-orange pixel count inside it (core family #FE8002, floor 60; a 34x34 render carries ~202). CUST_LOGO_EVIDENCE notice lines carry the same numbers into the job log; CUST_LOGO_MARK_MISSING marks a frame whose mark did not render.'
    note       = 'Invoices/Detail names match tools/ci/design-boards/board_manifest.py (slug = XAML name minus "Page.xaml"); the -banner/-empty/locked state files and CustomerOtp-<theme>.png travel only in this customer artifact. A capture that was not taken is missing, never captured.'
}
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outDir 'customer-screens-manifest.json') -Encoding utf8
Write-Host "::notice::CUST_CAPTURE_DONE count=$($summary.count)/12"
