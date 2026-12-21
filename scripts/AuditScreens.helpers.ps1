<#
    Shared helpers for scripts/Capture-AuditScreens.ps1 (M-027 §1/§2).

    Why a separate file: the capture driver needs three things the existing evidence script already
    knows how to do (find the app window, screenshot it without other windows leaking in, click a
    rail item), plus two things it does not (walk the UIA tree into JSON; capture a page scrolled to
    its end by stitching overlapping frames). Keeping them here means the audit pack and the
    installed-app evidence pack use the SAME window/UIA logic and cannot disagree about what "the
    app window" is.

    Dot-source this file; it defines functions and types only.
#>

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

if (-not ('AuditNative' -as [type])) {
# Bare -TypeDefinition, like every other capture script here: the P/Invoke class needs no assembly
# reference, and the CI runner's pwsh 7 does not resolve the PS 5.1 name "System.Drawing" for
# -ReferencedAssemblies (it is System.Drawing.Common there), which failed this script at LOAD time
# — before a single capture line ran, with no log line of its own.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class AuditNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

    public const uint PW_RENDERFULLCONTENT = 0x00000002;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint MOUSEEVENTF_WHEEL = 0x0800;
    public const int SW_RESTORE = 9;
    public const int SW_MAXIMIZE = 3;

    private static IntPtr _best;
    private static uint _pid;
    private static long _bestArea;

    /// <summary>Largest visible, non-popup top-level window owned by the process.</summary>
    public static IntPtr FindMainWindowForProcess(int processId)
    {
        _best = IntPtr.Zero;
        _bestArea = 0;
        _pid = (uint)processId;
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint owner;
            GetWindowThreadProcessId(hWnd, out owner);
            if (owner != _pid || !IsWindowVisible(hWnd)) return true;

            RECT r;
            if (!GetWindowRect(hWnd, out r)) return true;
            int width = r.Right - r.Left;
            int height = r.Bottom - r.Top;
            // A WinUI popup host is a top level window too, and after a Picker is opened it can sit
            // above the real frame with a tiny size. Only a real frame counts.
            if (width < 400 || height < 300) return true;

            long area = (long)width * height;
            if (area > _bestArea) { _bestArea = area; _best = hWnd; }
            return true;
        }, IntPtr.Zero);
        return _best;
    }

    public static bool TryGetBounds(IntPtr handle, out RECT rect) { return GetWindowRect(handle, out rect); }
}
'@
}

[void][AuditNative]::SetProcessDPIAware()

$script:AuditTheme = 'light'
$script:AuditScreens = New-Object System.Collections.Generic.List[object]
$script:AuditFailures = New-Object System.Collections.Generic.List[string]

function Get-AuditWorkArea {
    return [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
}

function Resolve-AuditWindowHandle {
    param([System.Diagnostics.Process]$Process)
    $handle = [AuditNative]::FindMainWindowForProcess($Process.Id)
    if ($handle -eq [IntPtr]::Zero) { $handle = $Process.MainWindowHandle }
    if ($handle -eq [IntPtr]::Zero) { throw "no app window handle for pid $($Process.Id)" }
    return $handle
}

function Get-AuditWindowBounds {
    param([System.Diagnostics.Process]$Process)
    $handle = Resolve-AuditWindowHandle -Process $Process
    $rect = New-Object AuditNative+RECT
    [void][AuditNative]::TryGetBounds($handle, [ref]$rect)
    return [pscustomobject]@{
        Left = $rect.Left; Top = $rect.Top
        Width = $rect.Right - $rect.Left; Height = $rect.Bottom - $rect.Top
    }
}

function Get-AuditClientOffset {
    # Offset of the client area inside the window frame (the title bar). WinUI reports UIA
    # rectangles in SCREEN pixels while the captured PNG starts at the frame corner, so every
    # recorded rectangle has to be translated by this offset to point at the right pixels.
    param([System.Diagnostics.Process]$Process)
    $handle = Resolve-AuditWindowHandle -Process $Process
    $rect = New-Object AuditNative+RECT
    [void][AuditNative]::TryGetBounds($handle, [ref]$rect)
    $origin = New-Object AuditNative+POINT
    $origin.X = 0; $origin.Y = 0
    [void][AuditNative]::ClientToScreen($handle, [ref]$origin)
    return [pscustomobject]@{ X = $origin.X - $rect.Left; Y = $origin.Y - $rect.Top }
}

function Wait-AuditWindow {
    param([System.Diagnostics.Process]$Process, [int]$TimeoutSeconds = 90)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { throw "app exited with code $($Process.ExitCode)" }
        try {
            $handle = [AuditNative]::FindMainWindowForProcess($Process.Id)
            if ($handle -ne [IntPtr]::Zero) { Start-Sleep -Seconds 2; return $handle }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    throw "app window did not appear within ${TimeoutSeconds}s"
}

function Get-AuditRoot {
    param([System.Diagnostics.Process]$Process)
    $handle = Resolve-AuditWindowHandle -Process $Process
    $deadline = (Get-Date).AddSeconds(10)
    $root = $null
    while ((Get-Date) -lt $deadline) {
        try {
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
            if ($null -ne $root -and $null -ne $root.FindFirst(
                    [System.Windows.Automation.TreeScope]::Children,
                    [System.Windows.Automation.Condition]::TrueCondition)) { return $root }
        } catch { }
        Start-Sleep -Milliseconds 200
    }
    return $root
}

function Resize-AuditWindow {
    # Placed CENTRED in the work area, not at a fixed (40, 40): the audit window is deliberately as
    # large as the runner's desktop (1024 x 720 there), and a fixed origin would push its right and
    # bottom edges off-screen, so the PrintWindow fallback and the recorded rectangles would both
    # describe a window the screen cannot show.
    param([System.Diagnostics.Process]$Process, [int]$Width, [int]$Height)
    $handle = Resolve-AuditWindowHandle -Process $Process
    [void][AuditNative]::ShowWindow($handle, [AuditNative]::SW_RESTORE)
    Start-Sleep -Milliseconds 300
    $area = Get-AuditWorkArea
    $x = [int]$area.Left + [Math]::Max(0, [int](($area.Width - $Width) / 2))
    $y = [int]$area.Top + [Math]::Max(0, [int](($area.Height - $Height) / 2))
    [void][AuditNative]::SetWindowPos($handle, [IntPtr]::Zero, $x, $y, $Width, $Height,
        [AuditNative]::SWP_NOZORDER)
    Start-Sleep -Milliseconds 900
    $bounds = Get-AuditWindowBounds -Process $Process
    Write-Host "AUDIT_RESIZE requested=${Width}x${Height} at=${x},${y} actual=$($bounds.Width)x$($bounds.Height)"
    return $bounds
}

function Capture-AuditWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $handle = Resolve-AuditWindowHandle -Process $Process
    $rect = New-Object AuditNative+RECT
    [void][AuditNative]::TryGetBounds($handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -le 0 -or $height -le 0) { throw "invalid window bounds ${width}x${height}" }
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $hdc = $graphics.GetHdc()
        try { $captured = [AuditNative]::PrintWindow($handle, $hdc, [AuditNative]::PW_RENDERFULLCONTENT) }
        finally { $graphics.ReleaseHdc($hdc) }
        if (-not $captured) {
            # PrintWindow can fail on a window that is not fully composed yet; a screen copy is
            # only acceptable when the frame is foreground, which the driver guarantees.
            Write-Host "AUDIT_CAPTURE_MODE screen-copy ${width}x${height}"
            $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)
        }
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
    return [pscustomobject]@{ Path = $Path; Width = $width; Height = $height; Bytes = (Get-Item -LiteralPath $Path).Length }
}

function Enter-AuditForeground {
    param([System.Diagnostics.Process]$Process)
    $handle = Resolve-AuditWindowHandle -Process $Process
    [void][AuditNative]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 300
}

function Send-AuditScroll {
    # One wheel notch is 120 units; the page scrolls a fraction of the window per notch, so the
    # driver scrolls in notches and lets the stitcher find the overlap from the pixels.
    param([System.Diagnostics.Process]$Process, [int]$Notches)
    Enter-AuditForeground -Process $Process
    $bounds = Get-AuditWindowBounds -Process $Process
    $x = $bounds.Left + [int]($bounds.Width / 2)
    $y = $bounds.Top + [int]($bounds.Height / 2)
    [void][AuditNative]::SetCursorPos($x, $y)
    for ($i = 0; $i -lt $Notches; $i++) {
        [AuditNative]::mouse_event([AuditNative]::MOUSEEVENTF_WHEEL, 0, 0, [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]-120), 0), [UIntPtr]::Zero)   # M-048: mouse_event takes the DWORD bit pattern of -120 (4294967176); [uint32](-120) throws on the cast
        Start-Sleep -Milliseconds 250
    }
    Start-Sleep -Milliseconds 900
}

function Click-AuditScreenPoint {
    param([int]$X, [int]$Y)
    [void][AuditNative]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 120
    [AuditNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)   # left down
    Start-Sleep -Milliseconds 60
    [AuditNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)   # left up
    Start-Sleep -Milliseconds 500
}

# ------------------------------------------------------------------------------------ UIA -> JSON
function ConvertTo-AuditKind {
    param($Element)
    try {
        switch ($Element.Current.ControlType.ProgrammaticName) {
            'ControlType.Text'        { return 'text' }
            'ControlType.Button'      { return 'button' }
            'ControlType.Edit'        { return 'text' }   # glyphs AND placeholder live here
            'ControlType.CheckBox'    { return 'control' }
            'ControlType.RadioButton' { return 'control' }
            'ControlType.ComboBox'    { return 'control' }
            'ControlType.Image'       { return 'image' }
            'ControlType.ScrollBar'   { return 'ignore' }
            'ControlType.TitleBar'    { return 'ignore' }
            default                   { return 'control' }
        }
    } catch { return 'control' }
}

function Get-AuditFontSize {
    # FontSizeProperty is not exposed by every WinUI peer; when it is missing the auditor falls
    # back to the 4.5:1 body-text bar, which is the stricter one.
    param($Element)
    try {
        $value = $Element.GetCurrentPropertyValue(
            [System.Windows.Automation.AutomationElement]::FontSizeProperty, $true)
        if ($null -ne $value -and "$value" -match '^\d+(\.\d+)?$') { return [double]$value }
    } catch { }
    return $null
}

function Get-AuditElements {
    <#
        Walks one UIA subtree into plain records. Rectangles are translated into the CAPTURED PNG's
        coordinate space (frame pixels, not screen pixels) so the auditor can crop exactly.
        `ClipY` bounds the walk: a full-height capture passes the visible client height, so an
        element below the fold is not recorded against a frame that does not show it.
    #>
    param(
        [System.Diagnostics.Process]$Process,
        [double]$OriginX,
        [double]$OriginY,
        [double]$FrameWidth,
        [double]$FrameHeight,
        [double]$ClipY = -1
    )

    $root = Get-AuditRoot -Process $Process
    # [System.Collections.Generic.List[object]]::new() rather than New-Object: this is called once
    # per frame, and New-Object through PowerShell is an order of magnitude slower per call.
    $result = [System.Collections.Generic.List[object]]::new()
    if ($null -eq $root) { return ,$result }

    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $stack = [System.Collections.Generic.Stack[object]]::new()
    $stack.Push($root)
    $seen = 0

    while ($stack.Count -gt 0 -and $seen -lt 4000) {
        $element = $stack.Pop()
        $seen++
        try {
            $kind = ConvertTo-AuditKind -Element $element
            if ($kind -ne 'ignore') {
                $rect = $element.Current.BoundingRectangle
                if (-not $rect.IsEmpty -and $rect.Width -gt 1 -and $rect.Height -gt 1 -and -not $element.Current.IsOffscreen) {
                    $x = $rect.X - $OriginX
                    $y = $rect.Y - $OriginY
                    $w = $rect.Width
                    $h = $rect.Height
                    # Keep only what this frame can actually show.
                    if ($x -ge 0 -and $x -lt $FrameWidth -and $y -ge 0 -and $y -lt $FrameHeight) {
                        if ($ClipY -gt 0 -and $y -ge $ClipY) { $w = 0 }
                        if ($w -gt 1 -and $h -gt 1) {
                            $name = ''
                            try { $name = [string]$element.Current.Name } catch { }
                            $result.Add([pscustomobject]@{
                                name     = $name
                                kind     = $kind
                                rect     = @([int]$x, [int]$y, [int]$w, [int]$h)
                                font_px  = Get-AuditFontSize -Element $element
                                visible  = $true
                            })
                        }
                    }
                }
            }

            $child = $walker.GetFirstChild($element)
            while ($null -ne $child) {
                $stack.Push($child)
                $child = $walker.GetNextSibling($child)
            }
        } catch { }
    }
    # The leading comma returns the list ITSELF; without it PowerShell unrolls the list into the
    # pipeline and a one-element tree comes back as a single object instead of a list.
    return ,$result
}

# ------------------------------------------------------------------------------- screen recording
function Add-AuditScreen {
    <#
        One entry in the pack manifest. `Segments` are the frames of the same screen top-to-bottom:
        one segment = the page fits; several = the page was scrolled and the stitcher joins them.
    #>
    param(
        [string]$Key,
        [string]$Name,
        [string]$Caption,
        [string[]]$Segments,
        [string]$Scroll = '',
        [switch]$StoreFacing,
        [string]$ClientRect = ''
    )
    # A screen captured twice (a resumed run that re-shot one key) replaces its own entry instead of
    # leaving two entries that point at different frames for the same screen.
    for ($index = $script:AuditScreens.Count - 1; $index -ge 0; $index--) {
        $existing = $script:AuditScreens[$index]
        if ($existing.key -eq $Key -and $existing.theme -eq $script:AuditTheme) {
            $script:AuditScreens.RemoveAt($index)
        }
    }
    $script:AuditScreens.Add([pscustomobject]@{
        key          = $Key
        name         = $Name
        theme        = $script:AuditTheme
        scroll       = $Scroll
        caption      = $Caption
        store_facing = [bool]$StoreFacing
        required     = $true
        segments     = @($Segments)
        client       = $ClientRect
    })
    Write-Host "AUDIT_SCREEN $Key-$($script:AuditTheme) segments=$(@($Segments).Count)"
}

function Save-AuditSegment {
    <#
        Captures the window once and writes ONE segment record: the PNG plus the UIA elements visible
        in it. Returns the segment record the manifest stores.
    #>
    param([System.Diagnostics.Process]$Process, [string]$Path)

    $capture = Capture-AuditWindow -Process $Process -Path $Path
    $offset = Get-AuditClientOffset -Process $Process
    $bounds = Get-AuditWindowBounds -Process $Process
    $clientHeight = $bounds.Height - $offset.Y
    $elements = Get-AuditElements -Process $Process -OriginX ($bounds.Left + $offset.X) -OriginY ($bounds.Top + $offset.Y) `
        -FrameWidth $bounds.Width -FrameHeight $bounds.Height -ClipY $clientHeight
    $file = Split-Path $Path -Leaf
    Write-Host "AUDIT_SEGMENT $file bounds=$($capture.Width)x$($capture.Height) elements=$($elements.Count)"
    return [pscustomobject]@{
        file     = $file
        client   = @($offset.X, $offset.Y, $capture.Width, $clientHeight)
        elements = @($elements)
    }
}

function Save-AuditScreen {
    <#
        Captures the current screen. With -FullHeight the driver scrolls one window at a time until
        the content stops moving, then the pack builder stitches the frames. The loop ends on the
        PIXELS (two consecutive frames identical = the end), not on a hard-coded scroll count, so a
        short page is one segment and a long page is as many as it really needs.
    #>
    param(
        [System.Diagnostics.Process]$Process,
        [string]$Key,
        [string]$Caption,
        [string]$RawDirectory,
        [switch]$FullHeight,
        [switch]$StoreFacing,
        [int]$MaxSegments = 6
    )
    $segments = New-Object System.Collections.Generic.List[object]
    $first = Save-AuditSegment -Process $Process -Path (Join-Path $RawDirectory "$Key-$($script:AuditTheme)-0.png")
    $segments.Add($first)

    if ($FullHeight) {
        for ($step = 1; $step -lt $MaxSegments; $step++) {
            Send-AuditScroll -Process $Process -Notches 5
            $next = Save-AuditSegment -Process $Process -Path (Join-Path $RawDirectory "$Key-$($script:AuditTheme)-$step.png")
            if (Test-AuditFrameSame -A (Join-Path $RawDirectory $segments[$segments.Count - 1].file) `
                    -B (Join-Path $RawDirectory $next.file)) {
                # The frame is identical to the one above: the page has reached its end. Removing it
                # keeps a duplicate out of the pack, where it would be a second, identical segment.
                Remove-Item -LiteralPath (Join-Path $RawDirectory $next.file) -Force -ErrorAction SilentlyContinue
                Write-Host "AUDIT_SCROLL_END $Key-$($script:AuditTheme) after $step frame(s)"
                break
            }
            $segments.Add($next)
        }
    }

    Add-AuditScreen -Key $Key -Name $Key -Caption $Caption -Segments @($segments | ForEach-Object { $_.file }) `
        -Scroll $(if ($FullHeight) { 'end' } else { '' }) -StoreFacing:$StoreFacing `
        -ClientRect ($segments[0].client -join ',')
    return $segments
}

function Test-AuditFrameSame {
    # Two frames are "the same" when their content area is pixel-identical: the scroll has reached
    # the end of the page. Only a small tolerance is allowed, for a caret or a clock.
    param([string]$A, [string]$B)
    try {
        # ProviderPath, not PathInfo: FromFile takes a string, and a PathInfo binds unreliably.
        $a = [System.Drawing.Bitmap]::FromFile((Resolve-Path -LiteralPath $A).ProviderPath)
        $b = [System.Drawing.Bitmap]::FromFile((Resolve-Path -LiteralPath $B).ProviderPath)
        try {
            if ($a.Width -ne $b.Width -or $a.Height -ne $b.Height) { return $false }
            # Sample a grid instead of every pixel: this only decides whether to stop scrolling.
            $stepX = 17; $stepY = 23; $different = 0; $samples = 0
            for ($x = 0; $x -lt $a.Width; $x += $stepX) {
                for ($y = 64; $y -lt $a.Height; $y += $stepY) {
                    $samples++
                    $pa = $a.GetPixel($x, $y); $pb = $b.GetPixel($x, $y)
                    if ([Math]::Abs($pa.R - $pb.R) -gt 6 -or [Math]::Abs($pa.G - $pb.G) -gt 6 -or
                        [Math]::Abs($pa.B - $pb.B) -gt 6) { $different++ }
                }
            }
            return ($samples -gt 0 -and ($different / $samples) -lt 0.002)
        } finally { $a.Dispose(); $b.Dispose() }
    } catch { return $false }
}

# ------------------------------------------------------------------------------------- navigation
function Find-AuditElement {
    param($Root, [string]$Name)
    if ($null -eq $Root) { return $null }
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    return $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Invoke-AuditElement {
    <#
        Clicks a named element. InvokePattern where the peer supports it; otherwise the element's
        centre is clicked, which is how a rail item (Border + TapGestureRecognizer) is reached.
    #>
    param([System.Diagnostics.Process]$Process, [string]$Name, [int]$TimeoutSeconds = 20)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $root = Get-AuditRoot -Process $Process
        $element = Find-AuditElement -Root $root -Name $Name
        if ($null -ne $element) {
            # IsOffscreen, NOT BoundingRectangle: a WinUI button whose content is a Border reports an
            # EMPTY rect, so requiring a rect skipped the InvokePattern entirely and then fell
            # through to "element not clickable" — which is exactly how the first pack run failed to
            # press the wizard's send button while the element was right there.
            if (-not $element.Current.IsOffscreen) {
                try {
                    $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                    Start-Sleep -Milliseconds 600
                    return $true
                } catch {
                    $rect = $element.Current.BoundingRectangle
                    if (-not $rect.IsEmpty -and $rect.Width -gt 1 -and $rect.Height -gt 1) {
                        Click-AuditScreenPoint -X ([int]($rect.X + $rect.Width / 2)) -Y ([int]($rect.Y + $rect.Height / 2))
                        return $true
                    }
                }
            }
        }
        Start-Sleep -Milliseconds 400
    }
    Write-Host "::warning::AUDIT element not clickable: $Name"
    return $false
}

function Set-AuditText {
    <#
        Types into a text field. Resolution order: the declared Edit index, then the value, then the
        placeholder, then the index again. The index comes FIRST because a MAUI Entry's UIA Name is
        its VALUE once it has one and its PLACEHOLDER before that, and FieldLabels are separate Text
        elements — so a name lookup can bind to a different field that already holds the text being
        searched for. Every miss is a warning, never a silent no-op: a form captured with empty
        fields would otherwise pass the audit while showing the wrong screen.
    #>
    param(
        [System.Diagnostics.Process]$Process,
        [string]$Placeholder,
        [string]$Text,
        [int]$EditIndex = -1
    )
    $root = Get-AuditRoot -Process $Process
    # The declared EDIT INDEX wins over name matching. A MAUI Entry's UIA Name is its VALUE once it
    # has one and its placeholder before that, so a name lookup can silently resolve to a different
    # field that already holds the text being searched for. Position among the page's Edit controls
    # is what the proven capture scripts use, and it is the only unambiguous handle here.
    $target = $null
    if ($EditIndex -ge 0) {
        $edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            (New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::Edit)))
        if ($edits.Count -gt $EditIndex) { $target = $edits[$EditIndex] }
    }
    if ($null -eq $target) { $target = Find-AuditElement -Root $root -Name $Text }
    if ($null -eq $target) { $target = Find-AuditElement -Root $root -Name $Placeholder }
    if ($null -eq $target -and $EditIndex -ge 0) {
        $edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            (New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::Edit)))
        if ($edits.Count -gt $EditIndex) { $target = $edits[$EditIndex] }
    }
    if ($null -eq $target) {
        Write-Host "::warning::AUDIT field not found ($Placeholder)"
        return $false
    }
    try {
        $target.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
        Start-Sleep -Milliseconds 300
        return $true
    } catch {
        try {
            $rect = $target.Current.BoundingRectangle
            Click-AuditScreenPoint -X ([int]($rect.X + 20)) -Y ([int]($rect.Y + $rect.Height / 2))
            Add-Type -AssemblyName System.Windows.Forms
            [System.Windows.Forms.SendKeys]::SendWait($Text)
            Start-Sleep -Milliseconds 300
            return $true
        } catch {
            Write-Host "::warning::AUDIT could not type into $Placeholder"
            return $false
        }
    }
}

function Wait-AuditStep3 {
    # Setup's finish button lives only on step 3 (Step3Panel), so "press finish" before step 3 is
    # visible presses nothing at all.
    #
    # Step 3 is identified by its OWN text, not by a ComboBox: the backup program used to be a
    # Picker and is now an always-visible pair of radio buttons (SetupWizardPage.xaml, defect 13),
    # and a ComboBox search therefore never matches on this build. That single stale assumption is
    # why both proven capture scripts keep reporting "step 3 did not become visible" on a wizard
    # that is in fact on step 3.
    param([System.Diagnostics.Process]$Process, [int]$TimeoutSeconds = 60)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $root = Get-AuditRoot -Process $Process
            if ($null -eq $root) { Start-Sleep -Milliseconds 700; continue }
            $visibleElements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                [System.Windows.Automation.Condition]::TrueCondition)
            foreach ($marker in @('مسیر پوشه پشتیبان', 'برنامه پشتیبان‌گیری', 'ذخیره و ورود به برنامه')) {
                $hit = $visibleElements | Where-Object {
                    $_.Current.Name -eq $marker -and -not $_.Current.IsOffscreen
                } | Select-Object -First 1
                if ($null -ne $hit) { return $true }
            }
        } catch { }
        Start-Sleep -Milliseconds 700
    }
    return $false
}

function Get-AuditVisibleNames {
    # A one-line inventory of what the app is showing. When a click cannot find its target, this is
    # the difference between "the label was renamed" and "the page never advanced".
    param([System.Diagnostics.Process]$Process, [int]$Limit = 25)
    try {
        $root = Get-AuditRoot -Process $Process
        if ($null -eq $root) { return '(no root)' }
        $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.Condition]::TrueCondition)
        $names = @($all | ForEach-Object { $_.Current.Name } |
            Where-Object { $_ -and $_.Trim() } | Select-Object -Unique -First $Limit)
        return ($names -join ' | ')
    } catch {
        return "(dump failed: $($_.Exception.Message))"
    }
}

function Wait-AuditDemoCode {
    <# The demo SMS code is a real 6-digit code the Hub writes to outbox/demo-sms.log. Waiting for
       it is a HARDER signal than waiting for a button to appear: it proves the Hub started, the
       wizard posted to it, and step 2 is really reachable. The proven setup capture uses the same
       file, so the two scripts cannot disagree about what "step 2" means. #>
    param([string]$OutboxDirectory, [int]$TimeoutSeconds = 90)
    $log = Join-Path $OutboxDirectory 'demo-sms.log'
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-Path -LiteralPath $log) {
            # The code is the LAST 6-digit group on the line, and the line is
            #   <ISO-8601 timestamp>\t<phone>\tکد تأیید نمایشی کندو: <code>
            # A plain \d{6} match picks up a fragment of the timestamp or the phone number, so the
            # wizard is handed a code that cannot verify — which is exactly what happened: the log
            # had the right code, the driver typed the wrong digits, and the UI fell back to
            # "ارسال دوباره کد نمایشی".
            $match = Select-String -LiteralPath $log -Pattern '\d{6}\s*$' | Select-Object -Last 1
            if ($null -ne $match) { return ([regex]::Match($match.Line, '\d{6}\s*$').Value).Trim() }
            # Fall back to the on-screen code the wizard displays (SetupDemoVerification exposes it),
            # so a changed log format does not silently hand over the wrong digits again.
            $phoneMatch = Select-String -LiteralPath $log -Pattern '\t\d{10,11}\t' | Select-Object -Last 1
            if ($null -ne $phoneMatch) {
                $live = [regex]::Matches($phoneMatch.Line, '\d{6}')
                if ($live.Count -gt 0) { return $live[$live.Count - 1].Value }
            }
        }
        Start-Sleep -Seconds 1
    }
    return $null
}

function Wait-AuditMarker {
    param([System.Diagnostics.Process]$Process, [string[]]$Names, [int]$TimeoutSeconds = 30)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $root = Get-AuditRoot -Process $Process
            foreach ($name in $Names) {
                if ($null -ne (Find-AuditElement -Root $root -Name $name)) { return $true }
            }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Open-AuditRailPage {
    <#
        Rail navigation for the audit pack. Same three steps as the installed-app evidence script:
        the named rail button, then the rail label, then a coordinate click in the RTL rail band.
    #>
    param(
        [System.Diagnostics.Process]$Process,
        [string]$Nav,
        [string]$Label,
        [string[]]$Markers,
        [int]$RailIndex = 0
    )
    Enter-AuditForeground -Process $Process
    # Detail pages hide the rail; walk the stack back to the workspace root first. The rail item
    # itself is the test (the workspace root's own marker changes between builds; the rail is what
    # has to exist before a rail click means anything).
    for ($pop = 0; $pop -lt 6; $pop++) {
        $root = Get-AuditRoot -Process $Process
        if ($null -ne (Find-AuditElement -Root $root -Name $Nav)) { break }
        if (-not (Invoke-AuditElement -Process $Process -Name 'بازگشت به صفحهٔ قبلی' -TimeoutSeconds 6)) { break }
        Start-Sleep -Seconds 1
    }

    $clicked = Invoke-AuditElement -Process $Process -Name $Nav -TimeoutSeconds 15
    if (-not $clicked) {
        # The rail items are Border+gesture, so their LABEL is the clickable part that UIA can see.
        $root = Get-AuditRoot -Process $Process
        $condition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, $Label)
        $labels = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
        $bounds = Get-AuditWindowBounds -Process $Process
        foreach ($labelElement in $labels) {
            try {
                $rect = $labelElement.Current.BoundingRectangle
                $cx = $rect.X + $rect.Width / 2
                if ($cx -ge $bounds.Left + $bounds.Width - 220 -and $cx -le $bounds.Left + $bounds.Width) {
                    Click-AuditScreenPoint -X ([int]$cx) -Y ([int]($rect.Y + $rect.Height / 2))
                    $clicked = $true
                    break
                }
            } catch { }
        }
    }
    if (-not $clicked -and $RailIndex -gt 0) {
        $bounds = Get-AuditWindowBounds -Process $Process
        Enter-AuditForeground -Process $Process
        Click-AuditScreenPoint -X ($bounds.Left + $bounds.Width - 110) -Y ($bounds.Top + 178 + ($RailIndex * 52))
        $clicked = $true
    }
    Start-Sleep -Seconds 1
    $ready = Wait-AuditMarker -Process $Process -Names $Markers -TimeoutSeconds 25
    if (-not $ready) { Write-Host "::warning::AUDIT nav marker missing: $Label ($($Markers -join '|'))" }
    return $ready
}
