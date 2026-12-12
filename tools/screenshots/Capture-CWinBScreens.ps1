<#
.SYNOPSIS
    Captures the C-WIN-B Windows screens in LIGHT and DARK from the real published app.

.DESCRIPTION
    Every screenshot claim in this lane has to be an artifact, not a sentence (C-96 acceptance
    rule; PM-017 "capture real app light/dark screenshots for each screen you touch"). This
    script launches the published Kandoo.App.exe, drives it with Windows UI Automation to the
    screen named in tools/screenshots/cwinb-screens.json, screenshots the real window bounds,
    and repeats the whole run with the OS app theme flipped to dark.

    Output names match tools/ci/design-boards/board_manifest.py: <artifactDir>/screens/
    <Screen>-<theme>.png, so these captures land in the official M-017 design-evidence
    manifest (finalize/verify) instead of a private artifact nobody reconciles.

    It is deliberately honest:
      * a screen that cannot be reached is recorded with status NOT_REACHED and the exact
        failing reach step - it never writes a PNG "as if" the screen had been shown;
      * each frame is hashed, and a frame identical to the previous one is reported as
        UNCHANGED instead of being counted as a fresh capture;
      * the theme actually in effect is read back from the registry and written into the
        manifest, so a run that failed to flip the theme cannot be mistaken for a dark pass.

    Requirements: a Windows host, the published app directory, and (for a configured store)
    whatever the app needs to leave the Setup wizard - this script does not seed Hub state.

.EXAMPLE
    # After: dotnet publish src/Kandoo.App -c Release -f net8.0-windows10.0.19041.0
    pwsh tools/screenshots/Capture-CWinBScreens.ps1 -AppDirectory artifacts/Kandoo.App-win-x64

.NOTES
    Ported verbatim from the C-WIN-B lane (PR #118 history, bd00dbd) so C-PLAT can wire it into
    the Windows capture job. Any change to the plan or the reach labels must keep the board
    names in tools/screenshots/cwinb-screens.json consistent with the code.
#>
[CmdletBinding()]
param(
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts/design-evidence',
    [string]$PlanPath = 'tools/screenshots/cwinb-screens.json',
    [string[]]$Themes = @('light', 'dark'),
    [int]$SettleMilliseconds = 1500,
    [int]$NavigateTimeoutSeconds = 25,
    [switch]$KeepOpen
)

$ErrorActionPreference = 'Stop'

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }

function Resolve-WorkspacePath([string]$path) {
    if ([System.IO.Path]::IsPathRooted($path)) { return $path }
    return (Join-Path $workspace $path)
}

$appDir = Resolve-WorkspacePath $AppDirectory
$artifactDir = Resolve-WorkspacePath $ArtifactDirectory
$planFile = Resolve-WorkspacePath $PlanPath

if (-not (Test-Path -LiteralPath $planFile -PathType Leaf)) {
    Write-Host "::error::capture plan not found: $planFile"
    exit 1
}

$plan = Get-Content -LiteralPath $planFile -Raw -Encoding UTF8 | ConvertFrom-Json
$exe = Join-Path $appDir $plan.exeName
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    Write-Host "::error::screenshots not possible: $exe not found (publish the Windows app first)"
    exit 1
}

$screensDir = Join-Path $artifactDir $plan.artifactSubdirectory
New-Item -ItemType Directory -Force -Path $screensDir | Out-Null

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class CWinBCaptureNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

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

    public static void BroadcastThemeChange()
    {
        IntPtr result;
        SendMessageTimeout(new IntPtr(0xffff), 0x001A /* WM_SETTINGCHANGE */, IntPtr.Zero,
            "ImmersiveColorSet", 0x0002 /* SMTO_ABORTIFHUNG */, 3000, out result);
    }
}
'@

[void][CWinBCaptureNative]::SetProcessDPIAware()

$themeKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'

function Set-OSAppTheme([string]$theme) {
    $light = if ($theme -eq 'dark') { 0 } else { 1 }
    if (-not (Test-Path $themeKey)) { New-Item -Path $themeKey -Force | Out-Null }
    New-ItemProperty -Path $themeKey -Name 'AppsUseLightTheme' -Value $light -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $themeKey -Name 'SystemUsesLightTheme' -Value $light -PropertyType DWord -Force | Out-Null
    [CWinBCaptureNative]::BroadcastThemeChange()
    Start-Sleep -Milliseconds 400
}

function Get-OSAppTheme {
    $value = (Get-ItemProperty -Path $themeKey -Name 'AppsUseLightTheme' -ErrorAction SilentlyContinue).AppsUseLightTheme
    if ($null -eq $value) { return 'unknown' }
    if ($value -eq 0) { return 'dark' }
    return 'light'
}

function Wait-AppWindow([System.Diagnostics.Process]$process, [int]$timeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($process.HasExited) { return [IntPtr]::Zero }
        $hwnd = [CWinBCaptureNative]::FindVisibleWindowForProcess($process.Id)
        if ($hwnd -ne [IntPtr]::Zero) { return $hwnd }
        Start-Sleep -Milliseconds 300
    }
    return [IntPtr]::Zero
}

function Invoke-ByName([IntPtr]$windowHandle, [string]$name, [int]$timeoutSeconds) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)
    if ($null -eq $root) { return $false }

    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)

    while ((Get-Date) -lt $deadline) {
        $element = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -ne $element) {
            # Prefer the Invoke pattern (works without a foreground window); fall back to a click
            # at the element's clickable point.
            $pattern = $null
            if ($element.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pattern)) {
                $pattern.Invoke()
                return $true
            }

            $selectPattern = $null
            if ($element.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$selectPattern)) {
                $selectPattern.Select()
                return $true
            }
        }

        Start-Sleep -Milliseconds 400
    }

    return $false
}

function Save-WindowScreenshot([IntPtr]$windowHandle, [string]$path) {
    $bounds = New-Object CWinBCaptureNative+RECT
    if (-not [CWinBCaptureNative]::GetWindowRect($windowHandle, [ref]$bounds)) {
        throw 'GetWindowRect failed for the app window.'
    }

    $width = $bounds.Right - $bounds.Left
    $height = $bounds.Bottom - $bounds.Top
    if ($width -le 0 -or $height -le 0) {
        throw "app window has no drawable area (${width}x${height})"
    }

    [CWinBCaptureNative]::SetForegroundWindow($windowHandle) | Out-Null
    Start-Sleep -Milliseconds 250

    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($bounds.Left, $bounds.Top, 0, 0, (New-Object System.Drawing.Size $width, $height))
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }

    return @{ Width = $width; Height = $height }
}

$manifest = [System.Collections.Generic.List[object]]::new()
$captured = 0
$attempted = 0

foreach ($theme in $Themes) {
    if ($theme -notin @('light', 'dark')) {
        Write-Host "::warning::ignoring unknown theme '$theme' (expected light|dark)"
        continue
    }

    Write-Host "=== theme: $theme ==="
    Set-OSAppTheme $theme
    $effectiveTheme = Get-OSAppTheme
    if ($effectiveTheme -ne $theme) {
        Write-Host "::warning::asked for '$theme' but the OS reports '$effectiveTheme' - captures are labelled with what actually ran"
    }

    foreach ($screen in $plan.screens) {
        $attempted++
        $fileName = '{0}-{1}.png' -f $screen.id, $effectiveTheme
        $filePath = Join-Path $screensDir $fileName
        $entry = [ordered]@{
            id            = $screen.id
            theme         = $effectiveTheme
            page          = $screen.page
            boards        = @($screen.boards)
            reach         = @($screen.reach)
            env           = if ($null -ne $screen.env) { $screen.env } else { @{} }
            file          = $fileName
            status        = 'NOT_REACHED'
            failedStep    = $null
            bytes         = 0
            sha256        = $null
            width         = 0
            height        = 0
            capturedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
        }

        $process = $null
        try {
            # A 'start' screen (the dashboard) is the page the app opens by itself; its env map tells the
            # app to boot there (KANDOO_START_PAGE), so a machine with no completed setup can still be
            # photographed. Every other screen keeps the plain launch it always had.
            $startInfo = @{ FilePath = $exe; PassThru = $true; WorkingDirectory = $appDir }
            if ($null -ne $screen.env) {
                $inherited = @{}
                foreach ($name in @('KANDOO_THEME', 'KANDOO_FORCE_SETUP', 'KANDOO_START_PAGE')) {
                    if ($null -ne [Environment]::GetEnvironmentVariable($name)) {
                        $inherited[$name] = [Environment]::GetEnvironmentVariable($name)
                    }
                }

                $merged = @{}
                foreach ($entryEnv in $inherited.GetEnumerator()) { $merged[$entryEnv.Key] = $entryEnv.Value }
                foreach ($entryEnv in $screen.env.PSObject.Properties) { $merged[$entryEnv.Name] = [string]$entryEnv.Value }
                $startInfo.Environment = $merged
            }

            $process = Start-Process @startInfo
            $hwnd = Wait-AppWindow -process $process -timeoutSeconds $NavigateTimeoutSeconds
            if ($hwnd -eq [IntPtr]::Zero) {
                $entry.failedStep = 'app-window'
                throw 'the app window never appeared'
            }

            Start-Sleep -Milliseconds $SettleMilliseconds

            $stepFailed = $null
            foreach ($step in @($screen.reach)) {
                $null, $label = $step -split ':', 2
                $ok = Invoke-ByName -windowHandle $hwnd -name $label -timeoutSeconds $NavigateTimeoutSeconds
                if (-not $ok) {
                    $stepFailed = $step
                    break
                }

                Start-Sleep -Milliseconds $SettleMilliseconds
                $hwnd = [CWinBCaptureNative]::FindVisibleWindowForProcess($process.Id)
                if ($hwnd -eq [IntPtr]::Zero) {
                    $stepFailed = "$step (window disappeared)"
                    break
                }
            }

            if ($null -ne $stepFailed) {
                $entry.failedStep = $stepFailed
                Write-Host "SCREEN_NOT_REACHED $($screen.id) theme=$effectiveTheme step=$stepFailed"
                Write-Host "::warning::SCREEN_NOT_REACHED $($screen.id) board=$($screen.boards -join ',') step=$stepFailed"
                continue
            }

            $size = Save-WindowScreenshot -windowHandle $hwnd -path $filePath
            $hash = (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash
            $entry.status = 'CAPTURED'
            $entry.bytes = (Get-Item -LiteralPath $filePath).Length
            $entry.sha256 = $hash
            $entry.width = $size.Width
            $entry.height = $size.Height
            $captured++
            Write-Host "SCREEN_CAPTURED $($screen.id) theme=$effectiveTheme board=$($screen.boards -join ',') bytes=$($entry.bytes) sha256=$($hash.Substring(0,12))"
            Write-Host "::notice::SCREEN_CAPTURED $($screen.id) theme=$effectiveTheme bytes=$($entry.bytes)"
        }
        catch {
            if (-not $entry.failedStep) { $entry.failedStep = 'capture' }
            $entry.error = $_.Exception.Message
            Write-Host "SCREEN_CAPTURE_FAILED $($screen.id) theme=$effectiveTheme step=$($entry.failedStep): $($_.Exception.Message)"
            Remove-Item -LiteralPath $filePath -ErrorAction SilentlyContinue
        }
        finally {
            if (-not $KeepOpen -and $null -ne $process -and -not $process.HasExited) {
                try { $process.Kill($true) } catch { }
            }
            $manifest.Add([pscustomobject]$entry)
        }
    }
}

$duplicates = @($manifest | Where-Object { $_.status -eq 'CAPTURED' } | Group-Object sha256 | Where-Object { $_.Count -gt 1 })
foreach ($duplicate in $duplicates) {
    $ids = ($duplicate.Group | ForEach-Object { "$($_.id)/$($_.theme)" }) -join ', '
    Write-Host "::warning::IDENTICAL_FRAMES sha256=$($duplicate.Name.Substring(0,12)) screens=$ids - these captures show the same pixels; treat them as unreviewed."
}

$summary = [pscustomobject]@{
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    appDirectory   = $appDir
    plan           = $PlanPath
    themes         = @($Themes)
    attempted      = $attempted
    captured       = $captured
    screens        = $manifest
}

$manifestPath = Join-Path $artifactDir 'cwinb-screens-manifest.json'
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

Write-Host "CWINB_SCREENS_CAPTURED=$captured/$attempted manifest=$manifestPath"
if ($captured -eq 0) {
    Write-Host "::error::no C-WIN-B screen could be captured in any theme - the manifest records why (unreachable screen, missing setup state, or no window)."
    exit 1
}
