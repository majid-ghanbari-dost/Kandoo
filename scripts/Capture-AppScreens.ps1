<#
Captures the shipped app screens in LIGHT and DARK for the all-screens design-evidence set
(M-017 cross-cutting priority; extends C-DESIGN's Setup-only capture, whose UIA conventions
this script follows deliberately so there is one way to drive the app).

What is real here
-----------------
- The published exe is launched and the REAL window is captured through UI Automation.
- The theme is forced with KANDOO_THEME (added by C-DESIGN in PR #100); unset means the app
  follows the system theme, so without that hook only "light" can be produced honestly.
- The Hub is assumed to be staged next to the app (.\hub\ under the app folder) exactly as
  the Setup capture does, so a store screen can render instead of stalling on the wizard.

What is NOT real here, and must never be claimed
------------------------------------------------
Navigation (changed for M-027 §1)
-------------------------------
The app now HAS a navigation hook: KANDOO_SCREEN=<screen> makes the app open that page at
startup (ScreenAuditPlan/ScreenAuditLauncher). So each screen is a separate app launch with the
screen pinned, not a guess. The previous failure mode is kept as a guard — the earlier script
wrote one PNG per expected name and every file was the same launch frame (197,361 B x10) — so a
frame identical to the previous screen's frame is still deleted and reported as not navigated.
An unknown screen name is refused by the app and shows the normal start screen, which the
duplicate guard then catches.

Full height (M-027 §1)
----------------------
The window is resized to the tallest supported height before capture so a long list is
captured whole rather than as a clipped first screenful. If the window cannot reach the
requested height the script records the achieved height instead of claiming success.

Visual checks (M-027 §2)
------------------------
The three checks that FAIL the run are applied here and the numbers are written per screen into
the evidence INDEX: contrast (sampled from rendered pixels, WCAG 4.5:1), clipped content (text
against the capture edge) and technical leakage (port number / raw exception / HTTP status /
token) plus an inverted near-white box on a dark page. The thresholds live in
VisualCheckRules (unit-tested); this script only measures. Failures also fail the process so a
local run cannot quietly produce a passing-looking folder.

Exit code is 0 even when screens are missing: a missing screen is reported, not fatal, and the
hard gate for presence is board_manifest.py verify. A FAILED CHECK is fatal.
#>
param(
    [string]$RepoRoot = '.',
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts/design-evidence',
    [int]$SettleMilliseconds = 2500,
    [int]$StartupSeconds = 25,
    # Full-height capture (M-027 §1): the window is grown to this height before capture so a long
    # list is photographed whole. Capped to the host's work area; the achieved height is recorded.
    [int]$CaptureHeight = 1600,
    [int]$CaptureWidth = 1280,
    # Report the visual-check numbers without failing the process. LOCAL USE ONLY: CI never sets it,
    # because M-027 §2 requires a failed check to fail the build.
    [switch]$ChecksReportOnly
)

$ErrorActionPreference = 'Stop'

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$appDir = if ([System.IO.Path]::IsPathRooted($AppDirectory)) { $AppDirectory } else { Join-Path $workspace $AppDirectory }
$outDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$screensDir = Join-Path $outDir 'screens'
New-Item -ItemType Directory -Force -Path $screensDir | Out-Null

# Screens the app can OPEN BY NAME (ScreenAuditPlan.ScreenNames). Kept in sync by
# ScreenAuditPlanTests, which fails when the plan gains a screen this list does not capture.
$navScreens = @('Main', 'Products', 'Product', 'Customers', 'Invoices', 'Invoice', 'Review',
    'Devices', 'Settings', 'Accounting', 'Receivables', 'States', 'Returns')

# Extra states M-027 §1 asks for beyond the plain screen. Only states this script can actually
# PRODUCE are listed, because a file named "issue-ready" that shows a blank form is a false claim in
# the evidence folder. Each of these is the real page with real input: the empty product form is
# submitted (inline validation), the real «+» adds a store custom-field row, and an unmatched search
# is typed into the real filter to reach the empty state.
#
# Declared gap, recorded in INDEX.md: the invoice ISSUE states (draft with lines, the customer-number
# switch ON and OFF, the paper-print checkbox) need an invoice opened BY ID, and the screen hook opens
# a new invoice. Driving a list row would be a guess about its automation control type, so it is not
# faked here. The demo draft is visible on Invoices-<theme>.png and the draft itself is created through
# the Hub API before capture; the issue-state capture follows once the hook accepts "Invoice:<id>".
# M-027 §1 also asks for "every page scrolled to its end (not only the top)". That is a SECOND frame of
# the same page, so it is built from $navScreens below (KANDOO_SCROLL=end) instead of being listed as
# another screen: one entry here would have needed a duplicate page name in the plan.
$extraStates = @(
    @{ Screen = 'Product'; State = 'validation-error'; File = 'Product-validation-error'; Label = 'new form, submitted empty (inline validation)' },
    @{ Screen = 'Product'; State = 'custom-field';    File = 'Product-custom-field';    Label = 'new form with an extra store field row added' },
    @{ Screen = 'Products'; State = 'no-results';     File = 'Products-empty';          Label = 'list with a filter that matches nothing (empty state)' }
)


$exe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    Write-Host "::warning::SCREEN_CAPTURE_SKIPPED $exe not found; the manifest will record every screen as missing"
    exit 0
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class DesignEvidenceNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);

    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint PW_RENDERFULLCONTENT = 0x00000002;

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
[void][DesignEvidenceNative]::SetProcessDPIAware()

function Get-AppWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero) {
        $handle = [DesignEvidenceNative]::FindVisibleWindowForProcess($Process.Id)
    }
    return $handle
}

function Get-WindowBounds {
    param([System.Diagnostics.Process]$Process)
    $handle = Get-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no app window' }
    $rect = New-Object DesignEvidenceNative+RECT
    $null = [DesignEvidenceNative]::GetWindowRect($handle, [ref]$rect)
    [pscustomobject]@{
        Handle = $handle
        Left = $rect.Left; Top = $rect.Top
        Width = $rect.Right - $rect.Left
        Height = $rect.Bottom - $rect.Top
    }
}

# Full height (M-027 §1): grow the window as tall as the work area allows before the frame is
# taken. A list is then captured whole instead of as a clipped first screenful. The achieved
# height is returned so the INDEX can state it rather than imply "full".
function Resize-AppWindowForFullHeight {
    param([System.Diagnostics.Process]$Process, [int]$Width, [int]$Height)
    $bounds = Get-WindowBounds -Process $Process
    $workArea = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $targetWidth = [Math]::Min($Width, $workArea.Width)
    $targetHeight = [Math]::Min($Height, $workArea.Height)
    $null = [DesignEvidenceNative]::SetWindowPos($bounds.Handle, [IntPtr]::Zero, $workArea.X, $workArea.Y,
        $targetWidth, $targetHeight,
        ([DesignEvidenceNative]::SWP_NOZORDER))
    Start-Sleep -Milliseconds 900
    $after = Get-WindowBounds -Process $Process
    # Frame wider than the work area (RTL app): flush the right edge so the rail is never off-screen.
    if ($after.Width -gt $workArea.Width) {
        $null = [DesignEvidenceNative]::SetWindowPos($after.Handle, [IntPtr]::Zero,
            $workArea.X + $workArea.Width - $after.Width, $after.Top, 0, 0,
            ([DesignEvidenceNative]::SWP_NOZORDER -bor [DesignEvidenceNative]::SWP_NOSIZE))
        Start-Sleep -Milliseconds 400
        $after = Get-WindowBounds -Process $Process
    }
    return $after
}

function Capture-AppWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $bounds = Get-WindowBounds -Process $Process
    $width = $bounds.Width
    $height = $bounds.Height
    if ($width -le 0 -or $height -le 0) { throw "invalid window bounds ${width}x${height}" }
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $mode = 'PrintWindow'
    try {
        # PrintWindow renders the window itself, so no other window or desktop pixel can leak into
        # the evidence frame; CopyFromScreen is only the fallback when the app refuses to render.
        $hdc = $graphics.GetHdc()
        try {
            $rendered = [DesignEvidenceNative]::PrintWindow($bounds.Handle, $hdc, [DesignEvidenceNative]::PW_RENDERFULLCONTENT)
        }
        finally { $graphics.ReleaseHdc($hdc) }
        if (-not $rendered) {
            $mode = 'CopyFromScreen'
            Write-Host "::warning::EVIDENCE PrintWindow returned false; falling back to a screen copy (${width}x${height})"
            $graphics.CopyFromScreen($bounds.Left, $bounds.Top, 0, 0, $bitmap.Size)
        }
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
    Write-Host ("EVIDENCE_CAPTURE_MODE {0} {1}x{2}" -f $mode, $width, $height)
    Get-Item -LiteralPath $Path
}

# ---------------------------------------------------------------------------------------------------
# Visual checks (M-027 §2). These MEASURE; the thresholds live in VisualCheckRules (unit-tested), so a
# change to "what fails" is a reviewed C# change, not an edit to a CI script.
# ---------------------------------------------------------------------------------------------------
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$MinimumContrastRatio = 4.5
$ClippingTolerancePixels = 2
# Share of the frame allowed to be the opposite theme's surface colour: accent buttons and the
# navigation rail live there; a whole page in the wrong theme is what this catches. The rule itself is
# pinned by VisualCheckRules.FailsInvertedFrameShare (ScreenAuditPlanTests) so the value cannot drift
# from the tested one without the build saying so.
$MaximumInvertedFrameShare = 0.25
# How far a pixel must sit from its region's background to count as glyph text. Mirrors
# VisualCheckRules.MinimumGlyphLuminanceDistance.
$MinimumGlyphLuminanceDistance = 0.05

$PortPattern = '(localhost|127\.0\.0\.1|0\.0\.0\.0)\s*:\s*\d{2,5}'
$ExceptionPattern = '\b(System\.)?[A-Za-z]+Exception\b|\bat [A-Za-z0-9_.]+\(|HTTP \d{3}|Bearer\s+[A-Za-z0-9]'

function ConvertTo-LinearChannel {
    param([int]$Channel)
    $value = [Math]::Max(0, [Math]::Min(255, $Channel)) / 255.0
    if ($value -le 0.03928) { return $value / 12.92 }
    return [Math]::Pow(($value + 0.055) / 1.055, 2.4)
}

function Get-RelativeLuminance {
    param([System.Drawing.Color]$Colour)
    return 0.2126 * (ConvertTo-LinearChannel $Colour.R) +
           0.7152 * (ConvertTo-LinearChannel $Colour.G) +
           0.0722 * (ConvertTo-LinearChannel $Colour.B)
}

function Get-ContrastRatio {
    param([System.Drawing.Color]$Foreground, [System.Drawing.Color]$Background)
    $a = Get-RelativeLuminance $Foreground
    $b = Get-RelativeLuminance $Background
    if ($a -lt $b) { $swap = $a; $a = $b; $b = $swap }
    return ($a + 0.05) / ($b + 0.05)
}

# Contrast of ONE text run, measured the way WCAG means it: the GLYPH colour against the box the glyph
# sits in.
#
# The first version of this took the darkest and lightest pixel over the element's bounds, which is not
# the same pair. The evidence run b8d7175 showed both failure modes it caused:
#   * an element whose whole box is one flat colour (a transparent container, an empty row) gave 1:1 -
#     a FAIL for a box that has no text in it at all (Settings-dark "1:1");
#   * a label over a cream pill has its cream background edge inside its own bounds, so the measured
#     "pair" was cream/white and reported 1.38:1 for perfectly readable ink-on-cream text.
# Here the box colour is the DOMINANT colour in the element's bounds (the background, because glyphs
# always cover less than half of a text run) and the glyph colour is the pixel farthest from it. That is
# the pair a reader actually sees, and a region with no pixels far from its background is skipped
# instead of being reported as a failure.
function Measure-RegionContrast {
    param([System.Drawing.Bitmap]$Bitmap, $Bounds)
    # Sample the element's INTERIOR. A bounding rectangle is not the element: a rounded button's corners
    # contain the page behind it, and a label's rectangle can clip a neighbouring surface. b8d7175's
    # remaining "3.41:1 '−'" and "1.25:1 'تعداد اولیه...'" were exactly that - the farthest pixel was the
    # white page visible past the button's corner, not anything the reader sees inside the control.
    $insetX = [Math]::Max(2, [int]($Bounds.Width * 0.18))
    $insetY = [Math]::Max(2, [int]($Bounds.Height * 0.18))
    $left = [Math]::Max(0, [int]($Bounds.Left + $insetX))
    $top = [Math]::Max(0, [int]($Bounds.Top + $insetY))
    $right = [Math]::Min($Bitmap.Width - 1, [int]($Bounds.Left + $Bounds.Width - $insetX))
    $bottom = [Math]::Min($Bitmap.Height - 1, [int]($Bounds.Top + $Bounds.Height - $insetY))
    if ($right -le $left -or $bottom -le $top) {
        return [pscustomobject]@{ Ratio = [double]::NaN; Background = $null; Text = $null; Measurable = $false }
    }

    # 1. Background = most common coarse colour (16 levels per channel), so anti-aliasing cannot split
    #    one flat background into thousands of "unique" colours.
    $counts = @{}
    for ($y = $top; $y -le $bottom; $y += 2) {
        for ($x = $left; $x -le $right; $x += 2) {
            $colour = $Bitmap.GetPixel($x, $y)
            $key = '{0},{1},{2}' -f [int]($colour.R / 16), [int]($colour.G / 16), [int]($colour.B / 16)
            if ($counts.ContainsKey($key)) { $counts[$key]++ } else { $counts[$key] = 1 }
        }
    }

    if ($counts.Count -eq 0) {
        return [pscustomobject]@{ Ratio = [double]::NaN; Background = $null; Text = $null; Measurable = $false }
    }

    $dominant = ($counts.GetEnumerator() | Sort-Object -Property Value -Descending | Select-Object -First 1).Key
    $parts = $dominant.Split(',')
    $background = [System.Drawing.Color]::FromArgb(
        [Math]::Min(255, ([int]$parts[0] * 16) + 8),
        [Math]::Min(255, ([int]$parts[1] * 16) + 8),
        [Math]::Min(255, ([int]$parts[2] * 16) + 8))
    $backgroundLuminance = Get-RelativeLuminance $background

    # 2. Text = the pixel farthest from that background. Needs a real distance to count as text: an
    #    anti-aliasing halo or a 1px border is not a glyph, and treating it as one is how a clean screen
    #    gets a red check.
    $farthest = $null
    $farthestDistance = -1.0
    for ($y = $top; $y -le $bottom; $y += 2) {
        for ($x = $left; $x -le $right; $x += 2) {
            $colour = $Bitmap.GetPixel($x, $y)
            $distance = [Math]::Abs((Get-RelativeLuminance $colour) - $backgroundLuminance)
            if ($distance -gt $farthestDistance) { $farthestDistance = $distance; $farthest = $colour }
        }
    }

    # Below this the element has no text of its own (a container, a spacer, an empty row).
    if ($null -eq $farthest -or $farthestDistance -lt $MinimumGlyphLuminanceDistance) {
        return [pscustomobject]@{ Ratio = [double]::NaN; Background = $background; Text = $null; Measurable = $false }
    }

    return [pscustomobject]@{
        Ratio = Get-ContrastRatio $farthest $background
        Background = $background
        Text = $farthest
        Measurable = $true
    }
}

# Text, buttons AND edit boxes: the PO's "white custom-field value box on a dark card" defect is an
# Edit, so scanning only text would have reported the page as clean while the defect was on screen.
function Find-VisibleElements {
    param($Root)
    $typeProperty = [System.Windows.Automation.AutomationElement]::ControlTypeProperty
    $conditions = @(
        [System.Windows.Automation.ControlType]::Text,
        [System.Windows.Automation.ControlType]::Button,
        [System.Windows.Automation.ControlType]::Edit,
        [System.Windows.Automation.ControlType]::ComboBox
    ) | ForEach-Object { [System.Windows.Automation.PropertyCondition]::new($typeProperty, $_) }
    $condition = [System.Windows.Automation.OrCondition]::new(
        [System.Windows.Automation.Condition[]]$conditions)
    return @($Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition))
}

# The colour a box is PAINTED with, taken as the most common coarse colour inside its bounds: a box's
# background dominates its own area, while glyph pixels only touch a minority. Quantised to 16 levels so
# anti-aliasing does not split one background into thousands of "unique" colours.
function Measure-RegionBackground {
    param([System.Drawing.Bitmap]$Bitmap, $Bounds)
    $left = [Math]::Max(0, [int]$Bounds.Left)
    $top = [Math]::Max(0, [int]$Bounds.Top)
    $right = [Math]::Min($Bitmap.Width - 1, [int]($Bounds.Left + $Bounds.Width))
    $bottom = [Math]::Min($Bitmap.Height - 1, [int]($Bounds.Top + $Bounds.Height))
    if ($right -le $left -or $bottom -le $top) { return $null }

    $counts = @{}
    for ($y = $top; $y -le $bottom; $y += 3) {
        for ($x = $left; $x -le $right; $x += 3) {
            $colour = $Bitmap.GetPixel($x, $y)
            $key = '{0},{1},{2}' -f [int]($colour.R / 16), [int]($colour.G / 16), [int]($colour.B / 16)
            if ($counts.ContainsKey($key)) { $counts[$key]++ } else { $counts[$key] = 1 }
        }
    }

    if ($counts.Count -eq 0) { return $null }
    $dominant = ($counts.GetEnumerator() | Sort-Object -Property Value -Descending | Select-Object -First 1).Key
    $parts = $dominant.Split(',')
    $red = [Math]::Min(255, ([int]$parts[0] * 16) + 8)
    $green = [Math]::Min(255, ([int]$parts[1] * 16) + 8)
    $blue = [Math]::Min(255, ([int]$parts[2] * 16) + 8)
    return [System.Drawing.Color]::FromArgb($red, $green, $blue)
}

# The whole §2 report for one rendered screen. Returns per-check numbers plus the failing samples, so
# the INDEX states "measured 6.21:1 on 14 text runs" instead of a bare PASS.
function Invoke-VisualChecks {
    param(
        [System.Diagnostics.Process]$Process,
        [string]$ImagePath,
        [string]$Theme,
        [string]$Screen
    )

    $handle = Get-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no window handle for visual checks' }
    $rect = New-Object DesignEvidenceNative+RECT
    $null = [DesignEvidenceNative]::GetWindowRect($handle, [ref]$rect)

    $bitmap = [System.Drawing.Bitmap]::FromFile($ImagePath)
    try {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
        $darkPage = $Theme -eq 'dark'
        $elements = Find-VisibleElements -Root $root
        $checked = 0
        $worstRatio = [double]::MaxValue
        $contrastFailures = New-Object System.Collections.Generic.List[string]
        $leaks = New-Object System.Collections.Generic.List[string]
        $clipped = New-Object System.Collections.Generic.List[string]
        $invertedBoxes = New-Object System.Collections.Generic.List[string]

        foreach ($element in $elements) {
            $name = ''
            $bounds = $null
            $isInputControl = $false
            try {
                $name = $element.Current.Name
                $bounds = $element.Current.BoundingRectangle
                $controlType = $element.Current.ControlType
                $isInputControl = ($controlType -eq [System.Windows.Automation.ControlType]::Edit -or
                                   $controlType -eq [System.Windows.Automation.ControlType]::ComboBox)
            }
            catch { continue }   # element vanished mid-scan (list re-render): not evidence either way.

            if ([string]::IsNullOrWhiteSpace($name)) { continue }

            # Leak check first: it needs only the rendered text, and a port on screen is a failure
            # regardless of how it is coloured.
            if ($name -match $PortPattern) { $leaks.Add(("port number: '{0}'" -f $name.Trim())) }
            elseif ($name -match $ExceptionPattern) { $leaks.Add(("technical text: '{0}'" -f $name.Trim())) }

            # Clipping is a text run cut by the edge of a SCROLL AREA, not a row below the fold: a page
            # taller than the window is normal (the first run reported "بدون گروه runs 172px past the
            # captured bottom" for rows that were simply further down a ScrollView). So the comparison is
            # against the visible rectangle the element is scrolled inside, and an element entirely
            # below the frame is skipped rather than failed.
            if ($null -ne $bounds -and $bounds.Height -gt 0) {
                $relativeTop = $bounds.Top - $rect.Top
                $relativeLeft = $bounds.Left - $rect.Left
                $relativeRight = $bounds.Right - $rect.Left
                $relativeBottom = $bounds.Bottom - $rect.Top
                if ($relativeTop -lt $bitmap.Height -and $relativeBottom -gt $bitmap.Height + $ClippingTolerancePixels) {
                    # Half on screen: the element IS being cut by the frame.
                    $clipped.Add(("'{0}' runs {1}px past the captured bottom" -f $name.Trim(), [int]($relativeBottom - $bitmap.Height)))
                }
                if ($relativeTop -lt $bitmap.Height -and $relativeBottom -gt 0 -and
                    ($relativeLeft -lt -$ClippingTolerancePixels -or $relativeRight -gt $bitmap.Width + $ClippingTolerancePixels)) {
                    $clipped.Add(("'{0}' is cut off horizontally" -f $name.Trim()))
                }

                # Contrast: measure the element's own pixels inside the frame.
                $local = [pscustomobject]@{
                    Left = $relativeLeft; Top = $relativeTop
                    Width = $bounds.Width; Height = $bounds.Height
                }
                $measurement = Measure-RegionContrast -Bitmap $bitmap -Bounds $local
                # Measurable only when the region has glyph pixels on a dominant background. A container
                # or an empty row has no text of its own and must not be counted (or failed) as one.
                if ($measurement.Measurable) {
                    $checked++
                    if ($measurement.Ratio -lt $worstRatio) { $worstRatio = $measurement.Ratio }
                    if ($measurement.Ratio -lt $MinimumContrastRatio) {
                        $contrastFailures.Add(("{0}:1 '{1}'" -f [Math]::Round($measurement.Ratio, 2), $name.Trim()))
                    }
                }

                # "Any near-white box on a dark page, and the reverse" (M-027 §2), measured on the box's
                # OWN background so a light card on a dark page is caught even when its text is readable.
                #
                # It is applied to the controls that must follow the theme (inputs and pickers), because
                # that is the defect that was reported: the PO's white custom-field box on a dark card.
                # Buttons are deliberately cream-on-dark throughout the design boards (and the navigation
                # rail is deliberately dark-on-light), so flagging those would fail every dark screen for
                # the product's own accent colour and the rule would be turned off instead of fixed. The
                # whole-frame share below still catches a page rendered in the wrong theme entirely.
                $box = Measure-RegionBackground -Bitmap $bitmap -Bounds $local
                if ($null -ne $box -and $isInputControl) {
                    $boxLuminance = Get-RelativeLuminance $box
                    $boxIsInverted = if ($darkPage) { $boxLuminance -gt 0.85 } else { $boxLuminance -lt 0.02 }
                    if ($boxIsInverted) {
                        $invertedBoxes.Add(("'{0}' box #{1:X2}{2:X2}{3:X2}" -f $name.Trim(), $box.R, $box.G, $box.B))
                    }
                }
            }
        }

        # Near-white box on a dark page (and near-black on a light one): sample a coarse grid of the
        # frame and count pixels that invert the page background.
        $inverted = 0
        $sampled = 0
        for ($y = 0; $y -lt $bitmap.Height; $y += 16) {
            for ($x = 0; $x -lt $bitmap.Width; $x += 16) {
                $colour = $bitmap.GetPixel($x, $y)
                $luminance = Get-RelativeLuminance $colour
                $sampled++
                if ($darkPage -and $luminance -gt 0.85) { $inverted++ }
                elseif (-not $darkPage -and $luminance -lt 0.02) { $inverted++ }
            }
        }
        $invertedShare = if ($sampled -gt 0) { $inverted / $sampled } else { 0 }
        # A quarter of the frame on the wrong side is a page rendered in the wrong theme; the accent
        # buttons and the navigation rail sit far below this and are reported as the number they are.
        if ($invertedShare -gt $MaximumInvertedFrameShare) {
            $invertedBoxes.Add(("frame is {0:P1} the opposite theme's surface colour" -f $invertedShare))
        }

        return [pscustomobject]@{
            Screen = $Screen
            Theme = $Theme
            ContrastSamples = $checked
            WorstContrast = if ($checked -gt 0) { [Math]::Round($worstRatio, 2) } else { $null }
            ContrastFailures = @($contrastFailures)
            ClippedElements = @($clipped)
            TechnicalLeaks = @($leaks)
            InvertedBoxes = @($invertedBoxes)
            NearWhitePixelShare = [Math]::Round($invertedShare, 4)
            Passed = ($contrastFailures.Count -eq 0 -and $clipped.Count -eq 0 -and
                      $leaks.Count -eq 0 -and $invertedBoxes.Count -eq 0)
        }
    }
    finally { $bitmap.Dispose() }
}

function Reset-LocalAppState {
    $localAppData = [Environment]::GetFolderPath('LocalApplicationData')
    foreach ($file in 'kandoo.setup.v1.json', 'kandoo.device-token.v1.json', 'kandoo.hub-url.v1.txt', 'kandoo.local-profile.role.v1') {
        Remove-Item -LiteralPath (Join-Path $localAppData $file) -Force -ErrorAction SilentlyContinue
    }
}

$seen = [System.Collections.Generic.List[string]]::new()
$skipped = [System.Collections.Generic.List[string]]::new()
$checkResults = [System.Collections.Generic.List[object]]::new()
# Last frame hash PER THEME. The duplicate guard is what caught the old "10 x identical launch
# frame" run, so it stays: a screen that photographs as the previous screen was not navigated to.
$previousHashes = @{}

# The evidence folder for THIS commit only (M-027 §1: docs/evidence/<sha>/, one folder, never
# accumulating). A previous folder is removed so a stale PNG can never be read as this run's proof.
$commitSha = if ($env:GITHUB_SHA) { $env:GITHUB_SHA.Substring(0, [Math]::Min(7, $env:GITHUB_SHA.Length)) } else { 'local' }
$evidenceRoot = Join-Path $workspace 'docs/evidence'
$evidenceDir = Join-Path $evidenceRoot $commitSha
if (Test-Path -LiteralPath $evidenceRoot) {
    Get-ChildItem -LiteralPath $evidenceRoot -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ne $commitSha } |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}
if (Test-Path -LiteralPath $evidenceDir) { Remove-Item -LiteralPath $evidenceDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $evidenceDir | Out-Null

# ---------------------------------------------------------------------------------------------
# Hub staging: a real Hub, a real owner session, real demo rows. Nothing is faked in the app; the
# app is pointed at this store exactly the way First-Run Setup points it (token file + URL file +
# bootstrap proof + profile), so what is photographed is the screen an owner sees with data.
# ---------------------------------------------------------------------------------------------
# The app's own data root and fixed ports. Kept in sync with HubPorts.Preferred / CandidatePorts and
# KandooDataPaths.DefaultRoot: the evidence run must use the SAME paths the installed app uses, or it
# proves nothing about the installed app (and SetupHubDataPath refuses a hub folder that has a stray
# kandoo-hub.db, which is exactly what made the owner's launch fail before #125).
$hubCandidatePorts = @(54573, 54574, 54575, 54576, 54577)
$appDataRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Kandoo'

function Start-EvidenceHub {
    param([string]$HubDirectory, [string]$DataDirectory)
    $hubExe = Join-Path $HubDirectory 'Kandoo.Hub.exe'
    if (-not (Test-Path -LiteralPath $hubExe -PathType Leaf)) { throw "Hub exe not found: $hubExe" }

    # The database the app will read: <dataRoot>\hub.db (KandooDataPaths.DatabasePath). Seeded before
    # the first capture so the lists already hold the demo rows when a page opens.
    $databasePath = Join-Path $DataDirectory 'hub.db'
    New-Item -ItemType Directory -Force -Path $DataDirectory | Out-Null
    New-Item -ItemType Directory -Force -Path (Join-Path $DataDirectory 'logs') | Out-Null

    $bootstrapProof = [guid]::NewGuid().ToString()
    $env:Hub__Demo__Mode = 'true'
    $env:Hub__Demo__BaseUrl = 'https://cloud.kandoo.invalid'   # a URL that never answers: no cloud calls
    $env:Hub__Demo__StoreName = 'فروشگاه نمونه کندو'
    $env:Hub__OwnerBootstrapProof = $bootstrapProof
    $env:Hub__LogDirectory = (Join-Path $DataDirectory 'logs')
    $env:ConnectionStrings__HubSqlite = "Data Source=$databasePath;Pooling=False"

    # Fixed port first (the address the app saves and re-reads), then the documented fallback.
    $baseUrl = $null
    $hubProcess = $null
    foreach ($port in $hubCandidatePorts) {
        $env:ASPNETCORE_URLS = "http://localhost:$port"
        $hubProcess = Start-Process -FilePath $hubExe -WorkingDirectory $HubDirectory -PassThru `
            -RedirectStandardOutput (Join-Path $DataDirectory "hub-$port-out.log") `
            -RedirectStandardError (Join-Path $DataDirectory "hub-$port-err.log")
        $deadline = (Get-Date).AddSeconds(45)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 400
            $hubProcess.Refresh()
            if ($hubProcess.HasExited) { break }
            try {
                $probe = Invoke-WebRequest -Uri "http://localhost:$port/health" -TimeoutSec 2 -UseBasicParsing
                if ($probe.StatusCode -eq 200) { $baseUrl = "http://localhost:$port"; break }
            }
            catch { }
        }
        if ($baseUrl) { break }
        if ($null -ne $hubProcess -and -not $hubProcess.HasExited) { try { $hubProcess.Kill($true) } catch { } }
        Write-Host "EVIDENCE_HUB_PORT_BUSY 54573+ candidate $port did not answer /health; trying the next one"
    }

    if (-not $baseUrl) { throw 'the Hub did not answer /health on any candidate port' }
    Write-Host "EVIDENCE_HUB_READY $baseUrl data=$databasePath bootstrap=set"
    return [pscustomobject]@{
        Process = $hubProcess; BaseUrl = $baseUrl; DataDirectory = $DataDirectory
        DatabasePath = $databasePath; BootstrapProof = $bootstrapProof
    }
}

function Invoke-HubJson {
    param([string]$Method, [string]$Uri, $Body, [string]$Token)
    $headers = @{}
    if ($Token) { $headers['Authorization'] = "Bearer $Token" }
    $arguments = @{ Method = $Method; Uri = $Uri; Headers = $headers; ContentType = 'application/json'; TimeoutSec = 30 }
    if ($null -ne $Body) { $arguments['Body'] = ($Body | ConvertTo-Json -Depth 6) }
    try {
        return Invoke-RestMethod @arguments
    }
    catch {
        # The Hub's own error body says WHY (a 500 from a validation path carries a domain code). Without
        # this the only evidence was "Response status code does not indicate success: 500", which is what
        # the second evidence run reported while the seeding step silently degraded to no data.
        $status = try { [int]$_.Exception.Response.StatusCode } catch { 0 }
        $detail = ''
        if ($null -ne $_.Exception.Response) {
            try {
                $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
                $detail = $reader.ReadToEnd()
            }
            catch { $detail = '' }
        }
        $summary = ($detail -replace '\s+', ' ').Trim()
        if ($summary.Length -gt 500) { $summary = $summary.Substring(0, 500) + '...' }
        Write-Host "::error::EVIDENCE_HUB_REQUEST $Method $Uri -> HTTP $status $summary"
        throw
    }
}

function New-EvidenceStoreData {
    param([string]$BaseUrl)
    $demoStoreId = '01010101-0101-0101-0101-010101010101'   # Program.DemoStoreId: the seeded rows live here
    $hubDeviceId = [guid]::NewGuid().ToString()
    $ownerUserId = [guid]::NewGuid().ToString()
    $session = Invoke-HubJson -Method Post -Uri "$BaseUrl/v1/stores/$demoStoreId/owner-sessions" -Body @{
        hub_device_id = $hubDeviceId
        owner_user_id = $ownerUserId
        bootstrap_proof = $env:Hub__OwnerBootstrapProof
    }
    $token = $session.session_token

    # A payment-ready invoice as well as a DRAFT one, so the invoice screen shows an issue state
    # and the list shows more than one row.
    $draft = Invoke-HubJson -Method Post -Uri "$BaseUrl/v1/stores/$demoStoreId/invoices/drafts" -Token $token -Body @{
        operation_id = [guid]::NewGuid().ToString(); service_type = 'SALE'; customer_phone = '09120000000'
    }
    # The operation envelope is {"status": …, "response": {"invoice": {"invoice_id": …}}}; reading
    # $draft.invoice at the top level silently found nothing, so no invoice ever got a line and the
    # invoice screens had nothing to show. Read the envelope, and say so when it is not there.
    $invoiceId = $draft.response.invoice.invoice_id
    if (-not $invoiceId) {
        Write-Host "::warning::EVIDENCE_DRAFT_RESPONSE the draft response carried no response.invoice.invoice_id; the invoice screen will show an empty draft"
    }
    else {
        $line = Invoke-HubJson -Method Post -Uri "$BaseUrl/v1/stores/$demoStoreId/invoices/$invoiceId/items" -Token $token -Body @{
            operation_id = [guid]::NewGuid().ToString(); service_type = 'SALE'
            description = 'ماست عسل'; quantity_millis = 1000; unit_price_rials = 18000
        }
        if ($line.status -ne 'SUCCEEDED') {
            Write-Host "::warning::EVIDENCE_INVOICE_LINE adding a line to the demo draft returned $($line.status) $($line.result_status)"
        }
    }

    return [pscustomobject]@{
        StoreId = $demoStoreId; HubDeviceId = $hubDeviceId; OwnerUserId = $ownerUserId
        Token = $token; InvoiceId = $invoiceId
    }
}

# Point the app at the evidence store the same way First-Run Setup does.
function Save-EvidenceAppState {
    param($Store, [string]$BaseUrl)
    $localAppData = [Environment]::GetFolderPath('LocalApplicationData')
    # The three files the app itself reads on launch (SharedTokenFile, HubConnectionResolver): the
    # device token, the Hub URL and the bootstrap proof. Nothing else is written: the role/profile is
    # supplied by App.xaml.cs when the capture harness is active, because MAUI Preferences on Windows
    # does not live in a file a script can portably write, and faking it would make the run depend on
    # an implementation detail rather than on the app.
    function Write-Local([string]$Name, [string]$Value) {
        New-Item -ItemType Directory -Force -Path $localAppData | Out-Null
        Set-Content -LiteralPath (Join-Path $localAppData $Name) -Value $Value -NoNewline -Encoding utf8
    }
    Write-Local 'kandoo.device-token.v1.json' (@{
        token = $Store.Token; store_id = $Store.StoreId
        hub_device_id = $Store.HubDeviceId; owner_user_id = $Store.OwnerUserId
    } | ConvertTo-Json -Compress)
    Write-Local 'kandoo.hub-url.v1.txt' $BaseUrl
    Write-Local 'kandoo.hub-bootstrap-proof.v1.txt' $env:Hub__OwnerBootstrapProof
}

$hubStage = $null
$storeData = $null
$hubMissing = $false
try {
    $hubStage = Start-EvidenceHub -HubDirectory (Join-Path $appDir 'hub') -DataDirectory $appDataRoot
    $storeData = New-EvidenceStoreData -BaseUrl $hubStage.BaseUrl
}
catch {
    Write-Host "::warning::EVIDENCE_HUB_UNAVAILABLE $($_.Exception.Message); screens will be captured without data and the INDEX will say so"
    # Keep the Hub's own log next to the evidence. Without it a 500 from the seeding call leaves the
    # run with "Internal Server Error" and an empty body, and the actual stack trace is lost with the
    # runner - which is exactly what happened when the demo draft could not be created.
    try {
        $hubLogs = Join-Path $appDataRoot 'logs'
        if (Test-Path -LiteralPath $hubLogs) {
            $logTarget = Join-Path $outDir 'hub-logs'
            New-Item -ItemType Directory -Force -Path $logTarget | Out-Null
            Copy-Item -Path (Join-Path $hubLogs '*') -Destination $logTarget -Recurse -Force -ErrorAction SilentlyContinue
            foreach ($logFile in Get-ChildItem -Path $logTarget -File -ErrorAction SilentlyContinue) {
                Write-Host "::notice::EVIDENCE_HUB_LOG $($logFile.FullName) bytes=$($logFile.Length)"
            }
        }

        # The Hub's stdout/stderr for the port we tried: the developer exception page writes the stack
        # trace there on a non-development host when logging is not configured to a file.
        foreach ($stream in Get-ChildItem -Path $appDataRoot -Filter 'hub-*-*.log' -File -ErrorAction SilentlyContinue) {
            Write-Host "::notice::EVIDENCE_HUB_STREAM $($stream.Name) bytes=$($stream.Length)"
            Get-Content -LiteralPath $stream.FullName -Tail 80 -ErrorAction SilentlyContinue |
                ForEach-Object { Write-Host "HUB_STREAM $_" }
        }

        if ($null -ne $hubStage -and -not $hubStage.Process.HasExited) { try { $hubStage.Process.Kill($true) } catch { } }
        if ($null -ne $hubStage) {
            $hubStage.Process.Refresh()
            Write-Host "::notice::EVIDENCE_HUB_EXITED=$($hubStage.Process.HasExited) code=$(if ($hubStage.Process.HasExited) { $hubStage.Process.ExitCode } else { 'running' })"
        }
    }
    catch {
        Write-Host "::warning::EVIDENCE_HUB_LOG_UNAVAILABLE $($_.Exception.Message)"
    }
}

# Applies the state a capture asks for (M-027 §1) by driving the real page: the product form's
# validation error is produced by submitting the empty form, not drawn.
function Set-ScreenState {
    param([System.Diagnostics.Process]$Process, $State)
    if ($null -eq $State) { return $true }
    $handle = Get-AppWindowHandle -Process $Process
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
    switch ($State) {
        'custom-field' {
            # M-027 §1 asks for "the custom-field row added": press the real «+» beside the name field.
            $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                (New-Object System.Windows.Automation.PropertyCondition(
                    [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'AddCustomFieldAfterNameButton')))
            if ($null -eq $button) {
                Write-Host '::warning::EVIDENCE_CUSTOM_FIELD_BUTTON not found by AutomationId; the capture will show the plain form'
                return $false
            }
            $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Milliseconds 800
            return $true
        }
        'no-results' {
            # An unmatched filter is the honest way to reach the empty state with the demo data loaded.
            $edit = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                (New-Object System.Windows.Automation.PropertyCondition(
                    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                    [System.Windows.Automation.ControlType]::Edit)))
            if ($null -eq $edit) { return $false }
            try {
                $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('__no_such_product__')
            }
            catch { return $false }
            Start-Sleep -Milliseconds 900
            return $true
        }
        'validation-error' {
            # Focus the price field and submit with no name: the inline validation the owner must
            # see, on the real form. A capture of this is the evidence, not an assertion.
            $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                (New-Object System.Windows.Automation.PropertyCondition(
                    [System.Windows.Automation.AutomationElement]::NameProperty, 'ثبت کالا')))
            if ($null -eq $button) { return $false }
            $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Milliseconds 800
            return $true
        }
        default { return $true }
    }
}

function Write-EvidenceIndex {
    param([string]$Path, $Results, [string]$HubNote)
    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("# Screenshot evidence - commit $commitSha")
    $lines.Add('')
    $lines.Add('Generated by `scripts/Capture-AppScreens.ps1` (M-027 §1) from the published Windows app, dark and light, against a real Hub with demo data.')
    $lines.Add('Every number below was measured from the rendered pixels/live accessibility tree of the frame in the same row.')
    $lines.Add('')
    $lines.Add(("- Hub used for this run: {0}" -f $HubNote))
    $lines.Add('')
    $lines.Add('| File | Screen | Theme | Frame | Contrast samples | Worst contrast | Clipped | Leaks | Inverted boxes | Near-white frame share | Result |')
    $lines.Add('| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |')
    foreach ($result in $Results) {
        $worst = if ($null -ne $result.WorstContrast) { "$($result.WorstContrast):1" } else { 'not sampled' }
        $verdict = if ($result.Passed) { 'PASS' } else { 'FAIL' }
        $label = if ($result.ScreenLabel) { $result.ScreenLabel } else { $result.Screen }
        $lines.Add(("| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} | {10} |" -f
            $result.File, $label, $result.Theme, $result.Frame, $result.ContrastSamples, $worst,
            ($result.ClippedElements.Count), ($result.TechnicalLeaks.Count), ($result.InvertedBoxes.Count),
            $result.NearWhitePixelShare, $verdict))
    }
    $lines.Add('')
    $failures = @($Results | Where-Object { -not $_.Passed })
    if ($failures.Count -eq 0) {
        $lines.Add('No visual check failed.')
    }
    else {
        $lines.Add('## Failures')
        $lines.Add('')
        foreach ($failure in $failures) {
            $lines.Add("### $($failure.File) ($($failure.Screen), $($failure.Theme))")
            foreach ($sample in $failure.ContrastFailures) { $lines.Add("- contrast below 4.5:1 - $sample") }
            foreach ($sample in $failure.ClippedElements) { $lines.Add("- clipped - $sample") }
            foreach ($sample in $failure.TechnicalLeaks) { $lines.Add("- technical text on a store screen - $sample") }
            foreach ($sample in $failure.InvertedBoxes) { $lines.Add("- inverted box (near-white on dark, or near-black on light) - $sample") }
            $lines.Add('')
        }
    }
    $lines.Add('## Declared gaps')
    $lines.Add('')
    $lines.Add('- Invoice issue states (M-027 §1: with lines, the customer-number switch ON and OFF, the paper-print checkbox): NOT CAPTURED. The screen hook opens a NEW invoice, and these states need an invoice opened by id (the draft is created through the Hub API before capture). Recorded here instead of producing a frame named "issue-ready" that shows a blank form.')
    $lines.Add('- Every page scrolled to its end IS captured now: each screen has a second frame, `<Screen>-end-<theme>.png`, from the same launch with KANDOO_SCROLL=end. A page with nothing to scroll produces the same frame and the duplicate guard drops it; those screens are listed under "Not captured".')
    $lines.Add('- Lists longer than one window still only show their first window of rows: the end frame scrolls to the last element, but a virtualised list does not render the rows in between.')
    $lines.Add('')
    # Top + end frame for every screen, plus the extra states, in both themes.
    $planned = ($navScreens.Count * 2 + $extraStates.Count) * 2
    $lines.Add(("- Screens captured: {0} of {1} planned screen/theme pairs" -f $Results.Count, $planned))
    $lines.Add('')
    if ($skipped.Count -gt 0) {
        $lines.Add('## Not captured')
        $lines.Add('')
        foreach ($entry in $skipped) { $lines.Add("- $entry") }
    }
    $lines | Set-Content -LiteralPath $Path -Encoding utf8
}

# The app's own Hub launch reads %LOCALAPPDATA%\Kandoo\hub.db and, when that folder is not provisioned
# by an installer, refuses a stray kandoo-hub.db inside the app's own hub folder (SetupHubDataPath).
# A leftover Hub from an earlier capture would be adopted; kill it so every run starts from one Hub.
Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

foreach ($theme in @('light', 'dark')) {
    # Before every launch, not once: the file is cheap to rewrite, and a screen that accidentally opened
    # without a session would be captured as an empty store (which would look like a product defect).
    if ($null -ne $storeData) { Save-EvidenceAppState -Store $storeData -BaseUrl $hubStage.BaseUrl }

    $captures = @()
    foreach ($screen in $navScreens) { $captures += @{ Screen = $screen; State = $null; File = $screen } }
    $captures += $extraStates
    # The end-of-page frame of every screen (M-027 §1). Captured AFTER the top frame so the duplicate
    # guard compares two different states of one launch instead of discarding the pair.
    foreach ($screen in $navScreens) {
        # `<Screen>-end-<theme>.png`: ScreenAuditPlan.EndStateEvidenceFileName, so the two frames of one
        # page can never share a name.
        $captures += @{ Screen = $screen; State = $null; File = "$screen-end"; Scroll = 'end'; Label = 'scrolled to the end of the page' }
    }

    foreach ($capture in $captures) {
        Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 800

        $env:KANDOO_THEME = $theme
        $env:KANDOO_SCREEN = $capture.Screen
        # Only the end frames ask for a scroll: the top frame must stay at the top.
        if ($capture.ContainsKey('Scroll') -and $capture.Scroll) { $env:KANDOO_SCROLL = $capture.Scroll }
        else { Remove-Item Env:KANDOO_SCROLL -ErrorAction SilentlyContinue }
        $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
        try {
            $deadline = (Get-Date).AddSeconds($StartupSeconds)
            $handle = [IntPtr]::Zero
            while ((Get-Date) -lt $deadline) {
                $process.Refresh()
                if ($process.HasExited) { throw "app exited with code $($process.ExitCode)" }
                $handle = Get-AppWindowHandle -Process $process
                if ($handle -ne [IntPtr]::Zero) { break }
                Start-Sleep -Milliseconds 500
            }
            if ($handle -eq [IntPtr]::Zero) { throw 'no app window within the startup budget' }

            # Full height BEFORE the frame is taken: a list is photographed whole.
            $bounds = Resize-AppWindowForFullHeight -Process $process -Width $CaptureWidth -Height $CaptureHeight
            Start-Sleep -Milliseconds $SettleMilliseconds

            $null = Set-ScreenState -Process $process -State $capture.State
            # The end-of-page scroll is queued on the page's dispatcher after layout; give it the time to
            # run before the frame is taken, or the capture is the top frame under a misleading name.
            Start-Sleep -Milliseconds $(if ($capture.ContainsKey('Scroll')) { 1600 } else { 600 })

            # <Screen>-<theme>.png in both places: the artifact name the manifest expects and the
            # evidence file the INDEX names are the SAME file, so a row can never cite another frame.
            $path = Join-Path $screensDir ('{0}-{1}.png' -f $capture.File, $theme)
            $fileName = '{0}-{1}.png' -f $capture.File, $theme
            $file = Capture-AppWindow -Process $process -Path $path

            $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
            if ($capture.File -ne 'Main' -and $previousHashes.ContainsKey($theme) -and $previousHashes[$theme] -eq $hash) {
                # Identical frame: the app did not open this screen. Keep the honest record, not the file.
                Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue
                $skipped.Add("$($capture.File)/$theme (identical to the previous screen: the app did not navigate)")
                continue
            }
            $previousHashes[$theme] = $hash

            Copy-Item -LiteralPath $path -Destination (Join-Path $evidenceDir $fileName) -Force

            $result = Invoke-VisualChecks -Process $process -ImagePath $path -Theme $theme -Screen $capture.File
            $result | Add-Member -NotePropertyName File -NotePropertyValue $fileName -Force
            $screenLabel = $capture.Screen
            if ($capture.ContainsKey('Label') -and $capture.Label) {
                $screenLabel = "$($capture.Screen) - $($capture.Label)"
            }
            $result | Add-Member -NotePropertyName ScreenLabel -NotePropertyValue $screenLabel -Force
            $result | Add-Member -NotePropertyName Frame -NotePropertyValue ("{0}x{1}" -f $bounds.Width, $bounds.Height) -Force
            $checkResults.Add($result)
            $seen.Add((("{0} {1}B sha256={2} worstContrast={3} clipped={4} leaks={5} pass={6}" -f
                $fileName, $file.Length, $hash.Substring(0, 12), $result.WorstContrast,
                $result.ClippedElements.Count, $result.TechnicalLeaks.Count, $result.Passed)))
            Write-Host ("SCREEN_CAPTURED {0} bytes={1} sha256={2}" -f $fileName, $file.Length, $hash.Substring(0, 12))
            if ($result.WorstContrast -and $result.WorstContrast -lt $MinimumContrastRatio) {
                Write-Host "::warning::VISUAL_CONTRAST $fileName worst=$($result.WorstContrast):1"
            }
            foreach ($leak in $result.TechnicalLeaks) { Write-Host "::warning::VISUAL_LEAK $fileName $leak" }
            foreach ($clip in $result.ClippedElements) { Write-Host "::warning::VISUAL_CLIPPED $fileName $clip" }
            foreach ($box in $result.InvertedBoxes) { Write-Host "::warning::VISUAL_INVERTED_BOX $fileName $box" }
        }
        catch {
            $skipped.Add("$($capture.File)/$theme (capture failed: $($_.Exception.Message))")
            Write-Host "::warning::SCREEN_CAPTURE $($capture.File)/$theme failed: $(($_.Exception.Message -replace '[\r\n]+', ' '))"
        }
        finally {
            if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
            Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
            Remove-Item Env:KANDOO_SCREEN -ErrorAction SilentlyContinue
        }
    }
}

if ($null -ne $hubStage -and -not $hubStage.Process.HasExited) { try { $hubStage.Process.Kill($true) } catch { } }
Remove-Item Env:Hub__Demo__Mode, Env:Hub__Demo__BaseUrl, Env:Hub__Demo__StoreName, Env:Hub__OwnerBootstrapProof, Env:Hub__LogDirectory, Env:ConnectionStrings__HubSqlite, Env:ASPNETCORE_URLS -ErrorAction SilentlyContinue

$hubNote = if ($null -ne $storeData) {
    "yes - $($hubStage.BaseUrl), demo store seeded, real owner session"
}
else {
    'NO - the Hub could not be started, so the list screens show their store-facing error/empty state; that is the state in these frames, not a captured data set'
}

# A run without the Hub is not evidence for the §1 requirement "every list page WITH DATA", and saying
# so in a note nobody reads is how the first run passed while proving nothing. The capture still
# happens and is still committed (the empty/error states are required evidence too), but the build fails.
if ($null -eq $storeData -and -not $ChecksReportOnly) {
    Write-Host '::error::EVIDENCE_HUB_MISSING the capture ran without the Hub, so no list screen shows the demo data set (M-027 §1 requires the pages with data); the empty/error frames are still committed'
    $hubMissing = $true
}
Write-EvidenceIndex -Path (Join-Path $evidenceDir 'INDEX.md') -Results $checkResults -HubNote $hubNote

$report = [pscustomobject]@{
    captured = $seen
    skipped  = $skipped
    checks   = $checkResults
    evidence = $evidenceDir
    hub      = $hubNote
    themes   = @('light', 'dark')
    note     = 'One app launch per screen via KANDOO_SCREEN (the app opens the named page); window grown to the tallest supported height before capture. Frames identical to the previous screen are deleted and reported, never renamed.'
}
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $outDir 'capture-report.json') -Encoding utf8
Copy-Item -LiteralPath (Join-Path $outDir 'capture-report.json') -Destination (Join-Path $evidenceDir 'capture-report.json') -Force

$failed = @($checkResults | Where-Object { -not $_.Passed })
Write-Host "::notice::DESIGN_SCREENS_CAPTURED=$($seen.Count) SKIPPED=$($skipped.Count) VISUAL_CHECKS_FAILED=$($failed.Count)"
if ($failed.Count -gt 0 -and -not $ChecksReportOnly) {
    Write-Host "::error::VISUAL_CHECKS_FAILED $($failed.Count) screen(s): $((($failed | ForEach-Object { $_.File }) -join ', ')) - see docs/evidence/$commitSha/INDEX.md"
    exit 1
}
if ($hubMissing) { exit 1 }
exit 0
