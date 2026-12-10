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
This script does NOT click through the workspace. There is no navigation hook in the app that
says "open ProductsPage" on a CI machine, and the earlier capture script proved the failure
mode: it wrote one PNG per expected screen name and every file was the same launch frame
(197,361 B x10). So each screen is captured ONLY when the frame actually differs from the
previous one; otherwise the file is deleted and the screen is reported as not navigated.

Because of that, this script alone cannot produce dark-mode evidence for screens that need
navigation. Its output is always the honest subset, and manifest status is decided on disk
(png exists / does not), never on this script's opinion.

Exit code is 0 even when screens are missing: the capture step is advisory, and the hard gate
is board_manifest.py verify, which fails the run on any missing evidence item.
#>
param(
    [string]$RepoRoot = '.',
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts/design-evidence',
    [int]$SettleMilliseconds = 2500,
    [int]$StartupSeconds = 25
)

$ErrorActionPreference = 'Stop'

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$appDir = if ([System.IO.Path]::IsPathRooted($AppDirectory)) { $AppDirectory } else { Join-Path $workspace $AppDirectory }
$outDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$screensDir = Join-Path $outDir 'screens'
New-Item -ItemType Directory -Force -Path $screensDir | Out-Null

$testedScreens = @('Setup', 'Role-Select', 'Review', 'Invoice', 'Invoices', 'Product', 'Products',
    'Settings', 'Devices', 'States', 'Accounting', 'Customers', 'Return', 'Receivables')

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

function Capture-AppWindow {
    param([System.Diagnostics.Process]$Process, [string]$Path)
    $handle = Get-AppWindowHandle -Process $Process
    if ($handle -eq [IntPtr]::Zero) { throw 'no app window to capture' }
    $rect = New-Object DesignEvidenceNative+RECT
    $null = [DesignEvidenceNative]::GetWindowRect($handle, [ref]$rect)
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

function Reset-LocalAppState {
    $localAppData = [Environment]::GetFolderPath('LocalApplicationData')
    foreach ($file in 'kandoo.setup.v1.json', 'kandoo.device-token.v1.json', 'kandoo.hub-url.v1.txt', 'kandoo.local-profile.role.v1') {
        Remove-Item -LiteralPath (Join-Path $localAppData $file) -Force -ErrorAction SilentlyContinue
    }
}

$seen = [System.Collections.Generic.List[string]]::new()
$skipped = [System.Collections.Generic.List[string]]::new()

foreach ($theme in @('light', 'dark')) {
    Get-Process -Name 'Kandoo.App' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Reset-LocalAppState

    $env:KANDOO_THEME = $theme
    $process = Start-Process -FilePath $exe -PassThru -WorkingDirectory $appDir
    try {
        $deadline = (Get-Date).AddSeconds($StartupSeconds)
        while ((Get-Date) -lt $deadline) {
            $process.Refresh()
            if ($process.HasExited) { throw "app exited with code $($process.ExitCode)" }
            if ((Get-AppWindowHandle -Process $process) -ne [IntPtr]::Zero) { break }
            Start-Sleep -Milliseconds 500
        }
        Start-Sleep -Seconds 3

        # Probe the same launch frame repeatedly: if the pixels never change, the app did not
        # navigate and this theme can honestly produce at most one screen.
        $previousHash = $null
        $first = $true
        foreach ($screen in $testedScreens) {
            $path = Join-Path $screensDir ("{0}-{1}.png" -f $screen, $theme)
            try {
                $file = Capture-AppWindow -Process $process -Path $path
            }
            catch {
                $skipped.Add("$screen/$theme (capture failed: $($_.Exception.Message))")
                continue
            }
            $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
            if (-not $first -and $hash -eq $previousHash) {
                # Same frame: this screen was never navigated to. Do not keep a duplicate.
                Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue
                $skipped.Add("$screen/$theme (identical frame; no navigation hook)")
                continue
            }
            $previousHash = $hash
            $first = $false
            $seen.Add(("{0}-{1} {2}B sha256={3}" -f $screen, $theme, $file.Length, $hash.Substring(0, 12)))
            Write-Host ("SCREEN_CAPTURED {0}/{1} bytes={2} sha256={3}" -f $screen, $theme, $file.Length, $hash.Substring(0, 12))
            Start-Sleep -Milliseconds $SettleMilliseconds
        }
    }
    catch {
        Write-Host "::warning::SCREEN_CAPTURE ${theme} failed: $(($_.Exception.Message -replace '[\r\n]+', ' '))"
    }
    finally {
        if ($null -ne $process -and -not $process.HasExited) { try { $process.Kill($true) } catch { } }
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
    }
}

$report = [pscustomobject]@{
    captured = $seen
    skipped  = $skipped
    themes   = @('light', 'dark')
    note     = 'Real app window captured via UI Automation. A screen is kept only if its frame differed from the previous one; duplicates were deleted, not renamed. Screens listed under skipped were NOT captured.'
}
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outDir 'capture-report.json') -Encoding utf8
Write-Host "::notice::DESIGN_SCREENS_CAPTURED=$($seen.Count) SKIPPED=$($skipped.Count)"
exit 0
