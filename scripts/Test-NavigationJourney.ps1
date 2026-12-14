<#
M-029 §3 / PRODUCT-LOGIC §13 navigation journey (C-PLAT, T-001 item 2): automated
end-to-end coverage of the store navigation ruling against the REAL published Windows
app and the REAL published Hub with seeded demo data:

  Home → Products → new product → back (Products, filter intact) → back (Home);
  edit with a change → back (the ruled prompt «تغییرات ذخیره‌نشده دارید») → stay.

Back is parent-based, not history-based (PRODUCT-LOGIC §13): on a sub-page it returns
to the page that opened it with that page's search text/filters/selection restored; on
a top-level page it returns to Home; switching sidebar tabs builds no stack. Leaving a
form with edits asks the ruled question with «ماندن» / «خروج بدون ذخیره»; no question
when nothing changed. A red journey fails the CI build (M-029 §3).

CI-only, on an isolated Windows GitHub Actions runner; all Hub data, logs and app state
live below RUNNER_TEMP or this runner's LocalAppData/registry and are restored during
cleanup.
#>
[CmdletBinding()]
param(
    [string]$AppDirectory = 'artifacts/Kandoo.App-win-x64',
    [string]$ArtifactDirectory = 'artifacts/store-journeys/navigation',
    [int]$TimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($env:GITHUB_ACTIONS -ne 'true' -or [string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) {
    throw 'NAV_JOURNEY_CI_ONLY the navigation journey drives UI Automation against an isolated runner and refuses to run elsewhere.'
}
if (-not [System.OperatingSystem]::IsWindows()) {
    throw 'NAV_JOURNEY_WINDOWS_ONLY the journey drives Windows UI Automation.'
}

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class NavigationJourneyNative
{
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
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

$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
$appDir = if ([System.IO.Path]::IsPathRooted($AppDirectory)) { $AppDirectory } else { Join-Path $workspace $AppDirectory }
$outDir = if ([System.IO.Path]::IsPathRooted($ArtifactDirectory)) { $ArtifactDirectory } else { Join-Path $workspace $ArtifactDirectory }
$appExe = Join-Path $appDir 'Kandoo.App.exe'
if (-not (Test-Path -LiteralPath $appExe -PathType Leaf)) { throw "NAV_JOURNEY_APP_MISSING $appExe" }
$hubDir = Join-Path $appDir 'hub'
$hubExe = Join-Path $hubDir 'Kandoo.Hub.exe'
if (-not (Test-Path -LiteralPath $hubExe -PathType Leaf)) { throw "NAV_JOURNEY_HUB_MISSING $hubExe (stage the Hub next to the app first)" }

if (Test-Path -LiteralPath $outDir) { Remove-Item -LiteralPath $outDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$resultPath = Join-Path $outDir 'result.json'
$transcriptPath = Join-Path $outDir 'navigation-journey-console.log'
$transcriptStarted = $false
try { Start-Transcript -Path $transcriptPath -Force | Out-Null; $transcriptStarted = $true } catch { }

$dataRoot = Join-Path $env:RUNNER_TEMP ('kandoo-nav-journey-' + [guid]::NewGuid().ToString('N'))
$backupDirectory = Join-Path $dataRoot 'backups'
$logsDirectory = Join-Path $dataRoot 'logs'
$databasePath = Join-Path $dataRoot 'hub.db'
$registrySubKey = 'HKLM:\SOFTWARE\Kandoo'
$registryKeyExisted = Test-Path -LiteralPath $registrySubKey
$registryValueExisted = $false
$previousDataDirectory = $null
if ($registryKeyExisted) {
    try {
        $previousDataDirectory = (Get-ItemProperty -LiteralPath $registrySubKey -Name 'DataDirectory' -ErrorAction Stop).DataDirectory
        $registryValueExisted = $true
    }
    catch { $registryValueExisted = $false }
}

$localAppData = [Environment]::GetFolderPath('LocalApplicationData')
if ([string]::IsNullOrWhiteSpace($localAppData)) { throw 'NAV_JOURNEY_LOCALAPPDATA_UNAVAILABLE' }
$hubUrlFile = Join-Path $localAppData 'kandoo.hub-url.v1.txt'
$tokenFile = Join-Path $localAppData 'kandoo.device-token.v1.json'
$bootstrapFile = Join-Path $localAppData 'kandoo.hub-bootstrap-proof.v1.txt'
$stateFiles = @($hubUrlFile, $tokenFile, $bootstrapFile)
$previousState = @{}
foreach ($path in $stateFiles) {
    if (Test-Path -LiteralPath $path -PathType Leaf) { $previousState[$path] = [System.IO.File]::ReadAllBytes($path) }
}
$kandooEnvironmentNames = @('KANDOO_SCREEN', 'KANDOO_THEME', 'KANDOO_FORCE_SETUP', 'KANDOO_SCROLL', 'KANDOO_START_PAGE')
$previousKandooEnvironment = @{}
foreach ($name in $kandooEnvironmentNames) {
    $previousKandooEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, [EnvironmentVariableTarget]::Process)
}

$storeId = '01010101-0101-0101-0101-010101010101'   # Program.DemoStoreId: the seeded demo rows live here
$hubDeviceId = [guid]::NewGuid().ToString('D')
$ownerUserId = [guid]::NewGuid().ToString('D')
$bootstrapProof = [guid]::NewGuid().ToString('D')
$baseUrl = 'http://localhost:54573'

$appProcess = $null
$appProcessId = $null
$seedHub = $null
$failureMessage = $null
$testSucceeded = $false
$steps = [System.Collections.Generic.List[string]]::new()

function Write-ProgressLine {
    param([string]$Message)
    Write-Host "::notice::NAV_JOURNEY $Message"
}

function Get-AppWindowRoot {
    param([System.Diagnostics.Process]$Process)
    $Process.Refresh()
    $handle = $Process.MainWindowHandle
    if ($handle -eq [IntPtr]::Zero) { $handle = [NavigationJourneyNative]::FindVisibleWindowForProcess($Process.Id) }
    if ($handle -eq [IntPtr]::Zero) { return $null }
    try { return [System.Windows.Automation.AutomationElement]::FromHandle($handle) } catch { return $null }
}

function Get-Descendants {
    param(
        [System.Windows.Automation.AutomationElement]$Root,
        [System.Windows.Automation.ControlType]$ControlType
    )
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $ControlType)
    return $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Get-VisibleButtons {
    param([System.Windows.Automation.AutomationElement]$Root)
    $buttons = @()
    foreach ($button in (Get-Descendants -Root $Root -ControlType ([System.Windows.Automation.ControlType]::Button))) {
        try {
            if (-not $button.Current.IsOffscreen -and $button.Current.IsEnabled) {
                $buttons += [pscustomobject]@{ Name = $button.Current.Name; Element = $button }
            }
        }
        catch { }
    }
    return $buttons
}

function Find-Button {
    param([System.Windows.Automation.AutomationElement]$Root, [string]$NameFragment, [int]$WaitSeconds = 15)
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ((Get-Date) -lt $deadline) {
        $Root = Get-AppWindowRoot -Process $appProcess
        if ($null -ne $Root) {
            foreach ($button in (Get-VisibleButtons -Root $Root)) {
                if ($button.Name.IndexOf($NameFragment, [System.StringComparison]::Ordinal) -ge 0) { return $button.Element }
            }
        }
        Start-Sleep -Milliseconds 400
    }
    $available = @()
    if ($null -ne $Root) { $available = @(Get-VisibleButtons -Root $Root | ForEach-Object { $_.Name }) }
    # R-038 diagnostics: dump the FULL UIA census including off-screen/disabled buttons and
    # the visible text set — enough to tell "bar button hidden by rule" from "bar button
    # reparented off-screen" from "bar button missing from the tree entirely".
    $census = @()
    if ($null -ne $Root) {
        foreach ($button in (Get-Descendants -Root $Root -ControlType ([System.Windows.Automation.ControlType]::Button))) {
            try {
                $p = $button.Current
                $rect = $p.BoundingRectangle
                $census += ('{0}|off={1}|en={2}|id={3}|rect={4:0},{5:0},{6:0}x{7:0}' -f $p.Name, $p.IsOffscreen, $p.IsEnabled, $p.AutomationId, $rect.X, $rect.Y, $rect.Width, $rect.Height)
            } catch { }
        }
    }
    $texts = @()
    if ($null -ne $Root) { try { $texts = Get-VisibleTexts -Root $Root } catch { } }
    throw "BUTTON_NOT_FOUND fragment='$NameFragment' available=$($available -join '|') uia=[$($census -join '~')] texts=[$($texts -join '~')]"
}

function Invoke-ButtonByFragment {
    param([string]$NameFragment, [string]$Step, [int]$WaitSeconds = 15)
    $button = Find-Button -Root $null -NameFragment $NameFragment -WaitSeconds $WaitSeconds
    try { $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
    catch { throw "BUTTON_INVOKE_FAILED fragment='$NameFragment' step=$Step type=$($_.Exception.GetType().Name)" }
    Write-ProgressLine "CLICK '$NameFragment' step=$Step"
}

function Get-VisibleTexts {
    param([System.Windows.Automation.AutomationElement]$Root)
    $names = [System.Collections.Generic.List[string]]::new()
    foreach ($text in (Get-Descendants -Root $Root -ControlType ([System.Windows.Automation.ControlType]::Text))) {
        try { if (-not $text.Current.IsOffscreen -and -not [string]::IsNullOrWhiteSpace($text.Current.Name)) { $names.Add($text.Current.Name) } } catch { }
    }
    return @($names | Sort-Object -Unique)
}

function Wait-TextVisible {
    param([string]$Text, [int]$WaitSeconds = 15)
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ((Get-Date) -lt $deadline) {
        $appProcess.Refresh()
        if ($appProcess.HasExited) { throw "APP_EXITED_WAITING_FOR_TEXT code=$($appProcess.ExitCode) text='$Text'" }
        $root = Get-AppWindowRoot -Process $appProcess
        if ($null -ne $root) {
            foreach ($name in (Get-VisibleTexts -Root $root)) {
                if ($name.IndexOf($Text, [System.StringComparison]::Ordinal) -ge 0) { return $root }
            }
        }
        Start-Sleep -Milliseconds 400
    }
    $root = Get-AppWindowRoot -Process $appProcess
    $available = if ($null -ne $root) { (Get-VisibleTexts -Root $root) -join '|' } else { 'NO_WINDOW' }
    throw "TEXT_NOT_VISIBLE text='$Text' available=$available"
}

function Wait-TextGone {
    param([string]$Text, [int]$WaitSeconds = 15)
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ((Get-Date) -lt $deadline) {
        $root = Get-AppWindowRoot -Process $appProcess
        $stillThere = $false
        if ($null -ne $root) {
            foreach ($name in (Get-VisibleTexts -Root $root)) {
                if ($name.IndexOf($Text, [System.StringComparison]::Ordinal) -ge 0) { $stillThere = $true; break }
            }
        }
        if (-not $stillThere) { return }
        Start-Sleep -Milliseconds 400
    }
    throw "TEXT_STILL_VISIBLE text='$Text'"
}

function Get-VisibleEdits {
    param([System.Windows.Automation.AutomationElement]$Root)
    $edits = [System.Collections.Generic.List[System.Windows.Automation.AutomationElement]]::new()
    foreach ($edit in (Get-Descendants -Root $Root -ControlType ([System.Windows.Automation.ControlType]::Edit))) {
        try { if (-not $edit.Current.IsOffscreen -and $edit.Current.IsEnabled) { $edits.Add($edit) } } catch { }
    }
    return ,$edits.ToArray()
}

function Set-EditValue {
    param([System.Windows.Automation.AutomationElement]$Element, [string]$Value)
    try { $Element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Value); return } catch { }
    $legacy = $Element.GetCurrentPattern([System.Windows.Automation.LegacyIAccessiblePattern]::Pattern)
    $legacy.SetValue($Value)
}

function Get-EditValue {
    param([System.Windows.Automation.AutomationElement]$Element)
    return $Element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
}


try {
    New-Item -ItemType Directory -Force -Path $dataRoot, $backupDirectory, $logsDirectory | Out-Null
    New-Item -ItemType Directory -Force -Path $registrySubKey | Out-Null
    New-ItemProperty -LiteralPath $registrySubKey -Name 'DataDirectory' -Value $dataRoot -PropertyType String -Force | Out-Null

    # Boot a disposable real Hub once to seed demo data and issue an owner session. The app
    # subsequently starts its OWN child Hub from the same published folder and database.
    $seedStdout = Join-Path $outDir 'seed-hub.stdout.log'
    $seedStderr = Join-Path $outDir 'seed-hub.stderr.log'
    $seedEnvironment = @{
        ASPNETCORE_URLS = $baseUrl
        ConnectionStrings__HubSqlite = "Data Source=$databasePath;Pooling=False"
        Hub__OwnerBootstrapProof = $bootstrapProof
        Hub__LogDirectory = $logsDirectory
        Hub__LocalShutdownEnabled = 'true'
        Hub__Demo__Mode = 'true'
        Hub__Demo__BaseUrl = 'https://cloud.kandoo.invalid'
        Hub__Demo__StoreName = 'فروشگاه آزمایشی CI'
    }
    $seedHub = Start-Process -FilePath $hubExe -WorkingDirectory $hubDir -PassThru -Environment $seedEnvironment `
        -RedirectStandardOutput $seedStdout -RedirectStandardError $seedStderr
    $seedDeadline = (Get-Date).AddSeconds(45)
    $seedHealthy = $false
    while ((Get-Date) -lt $seedDeadline) {
        $seedHub.Refresh()
        if ($seedHub.HasExited) {
            $tail = @()
            if (Test-Path -LiteralPath $seedStderr) { $tail += Get-Content -LiteralPath $seedStderr -Tail 30 }
            if (Test-Path -LiteralPath $seedStdout) { $tail += Get-Content -LiteralPath $seedStdout -Tail 30 }
            throw "SEED_HUB_EXITED code=$($seedHub.ExitCode) output=$($tail -join ' / ')"
        }
        try {
            $health = Invoke-WebRequest -Uri ($baseUrl + '/health') -UseBasicParsing -TimeoutSec 3
            if ($health.StatusCode -eq 200) { $seedHealthy = $true; break }
        }
        catch { }
        Start-Sleep -Milliseconds 500
    }
    if (-not $seedHealthy) { throw 'SEED_HUB_HEALTH_TIMEOUT no 200 from the published Hub within 45 seconds.' }

    $ownerSession = Invoke-RestMethod -Uri "$baseUrl/v1/stores/$storeId/owner-sessions" -Method Post `
        -ContentType 'application/json' -TimeoutSec 15 -Body (@{
            hub_device_id = $hubDeviceId
            owner_user_id = $ownerUserId
            bootstrap_proof = $bootstrapProof
        } | ConvertTo-Json -Compress)
    if ($ownerSession.status -ne 'SESSION_ACTIVE' -or [string]::IsNullOrWhiteSpace($ownerSession.session_token)) {
        throw "SEED_OWNER_SESSION_FAILED status=$($ownerSession.status)"
    }
    [System.IO.File]::WriteAllText($tokenFile, (@{
        token = $ownerSession.session_token
        store_id = $storeId
        hub_device_id = $hubDeviceId
        owner_user_id = $ownerUserId
    } | ConvertTo-Json -Compress))
    [System.IO.File]::WriteAllText($hubUrlFile, $baseUrl)
    [System.IO.File]::WriteAllText($bootstrapFile, $bootstrapProof)

    # Keep the seeded Hub alive while the app launches. HubRuntime can adopt the
    # already-running local instance. Shutting it down here forced a second host startup
    # on the same port and left the WinUI process alive without a visible window.

    [Environment]::SetEnvironmentVariable('KANDOO_SCREEN', 'Main', [EnvironmentVariableTarget]::Process)
    [Environment]::SetEnvironmentVariable('KANDOO_THEME', 'light', [EnvironmentVariableTarget]::Process)
    [Environment]::SetEnvironmentVariable('KANDOO_START_PAGE', 'dashboard', [EnvironmentVariableTarget]::Process)
    [Environment]::SetEnvironmentVariable('KANDOO_FORCE_SETUP', $null, [EnvironmentVariableTarget]::Process)
    [Environment]::SetEnvironmentVariable('KANDOO_SCROLL', $null, [EnvironmentVariableTarget]::Process)

    # Pass the CI boot/theme flags directly to the child process. Start-Process must
    # not depend on PowerShell's ambient environment snapshot for these startup-critical values.
    $appStartEnvironment = @{
        KANDOO_START_PAGE = 'dashboard'
        KANDOO_SKIP_HUB_AUTOSTART = '1'
        KANDOO_THEME = 'light'
        KANDOO_SCREEN = 'Main'
        KANDOO_FORCE_SETUP = ''
        KANDOO_SCROLL = ''
    }
    Write-ProgressLine 'APP_START_ENV KANDOO_START_PAGE=dashboard KANDOO_THEME=light'
    $appStartInfo = @{
        FilePath = $appExe
        WorkingDirectory = $appDir
        PassThru = $true
        Environment = $appStartEnvironment
    }
    $appProcess = Start-Process @appStartInfo
    $appProcessId = $appProcess.Id
    $windowDeadline = (Get-Date).AddSeconds(45)
    $root = $null
    while ((Get-Date) -lt $windowDeadline) {
        $appProcess.Refresh()
        if ($appProcess.HasExited) { throw "APP_EXITED_ON_START code=$($appProcess.ExitCode)" }
        $root = Get-AppWindowRoot -Process $appProcess
        if ($null -ne $root) { break }
        Start-Sleep -Milliseconds 500
    }
    if ($null -eq $root) {
        $processSnapshot = @(Get-Process -ErrorAction SilentlyContinue |
            Where-Object { $_.ProcessName -match 'Kandoo|Hub' } |
            ForEach-Object { "$($_.ProcessName)|pid=$($_.Id)|exited=$($_.HasExited)|hwnd=$($_.MainWindowHandle)|title=$($_.MainWindowTitle)" })
        Write-ProgressLine "APP_PROCESS_SNAPSHOT $($processSnapshot -join ';')"
        $crashDetail = Join-Path $localAppData 'Kandoo\logs\last-crash-detail.txt'
        if (Test-Path -LiteralPath $crashDetail -PathType Leaf) {
            Copy-Item -LiteralPath $crashDetail -Destination (Join-Path $outDir 'last-crash-detail.txt') -Force
            Write-ProgressLine "APP_CRASH_DETAIL copied=$crashDetail"
        }
        throw 'APP_WINDOW_TIMEOUT no visible app window within 45 seconds.'
    }

    # Home ready: the sidebar renders the «کالاها» entry once the workspace is up.
    $null = Find-Button -Root $root -NameFragment 'کالاها' -WaitSeconds $TimeoutSeconds
    $steps.Add('HOME_READY')
    Write-ProgressLine "STEP HOME_READY pid=$appProcessId"

    # Step 1: Home -> Products (sidebar).
    Invoke-ButtonByFragment -NameFragment 'کالاها' -Step 'GO_PRODUCTS' -WaitSeconds 15
    $steps.Add('PRODUCTS_OPEN')
    $null = Find-Button -Root $null -NameFragment 'کالای جدید' -WaitSeconds $TimeoutSeconds
    Write-ProgressLine 'STEP PRODUCTS_READY'

    # PO-02/03: switching directly from Products to Accounting must not bounce through Home.
    Invoke-ButtonByFragment -NameFragment 'حسابداری' -Step 'PRODUCTS_TO_ACCOUNTING' -WaitSeconds 15
    $null = Find-Button -Root $null -NameFragment 'گزارش فروش' -WaitSeconds $TimeoutSeconds
    $steps.Add('ACCOUNTING_OPEN_FROM_PRODUCTS')
    Write-ProgressLine 'STEP ACCOUNTING_OPEN_FROM_PRODUCTS'

    Invoke-ButtonByFragment -NameFragment 'کالاها' -Step 'ACCOUNTING_TO_PRODUCTS' -WaitSeconds 15
    $null = Find-Button -Root $null -NameFragment 'کالای جدید' -WaitSeconds $TimeoutSeconds
    $steps.Add('PRODUCTS_REOPENED_FROM_ACCOUNTING')
    Write-ProgressLine 'STEP PRODUCTS_REOPENED_FROM_ACCOUNTING'

    # Step 2: apply a filter that narrows the catalog to exactly one seeded demo product
    # (ماشین لباسشویی — product tag display search hits Name). The filter must survive the
    # round trip to a sub-page and back.
    $filter = 'ماشین'
    $searchDeadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $searchEntry = $null
    while ((Get-Date) -lt $searchDeadline) {
        $appProcess.Refresh()
        if ($appProcess.HasExited) { throw "APP_EXITED_SEARCH code=$($appProcess.ExitCode)" }
        $root = Get-AppWindowRoot -Process $appProcess
        if ($null -ne $root) {
            $visibleEdits = Get-VisibleEdits -Root $root
            if ($visibleEdits.Count -ge 1) { $searchEntry = $visibleEdits[0]; break }
        }
        Start-Sleep -Milliseconds 400
    }
    if ($null -eq $searchEntry) { throw 'SEARCH_ENTRY_NOT_FOUND no editable field on the Products page.' }
    Set-EditValue -Element $searchEntry -Value $filter
    Start-Sleep -Milliseconds 800
    $steps.Add('FILTER_APPLIED')
    Write-ProgressLine "STEP FILTER_APPLIED value=$filter"

    # Step 3: open the new-product sub-page; the top bar back control must be visible there.
    Invoke-ButtonByFragment -NameFragment 'کالای جدید' -Step 'GO_NEW_PRODUCT' -WaitSeconds 15
    $null = Wait-TextVisible -Text 'ثبت کالای جدید' -WaitSeconds $TimeoutSeconds
    $null = Find-Button -Root $null -NameFragment 'بازگشت به صفحهٔ قبلی' -WaitSeconds 15
    $steps.Add('NEW_PRODUCT_OPEN')
    Write-ProgressLine 'STEP NEW_PRODUCT_READY'

    # Step 4: back on the sub-page returns to its PARENT (Products), filter intact — not Home.
    Invoke-ButtonByFragment -NameFragment 'بازگشت به صفحهٔ قبلی' -Step 'BACK_TO_PRODUCTS' -WaitSeconds 15
    $root = Get-AppWindowRoot -Process $appProcess
    $null = Find-Button -Root $root -NameFragment 'کالای جدید' -WaitSeconds $TimeoutSeconds
    $searchAfter = $null
    foreach ($edit in (Get-VisibleEdits -Root (Get-AppWindowRoot -Process $appProcess))) {
        try {
            $value = Get-EditValue -Element $edit
            if ($value -eq $filter) { $searchAfter = $value }
        }
        catch { }
    }
    if ($searchAfter -ne $filter) { throw "FILTER_NOT_INTACT expected='$filter' restored='$searchAfter'" }
    $steps.Add('BACK_PRODUCTS_FILTER_INTACT')
    Write-ProgressLine "STEP BACK_PRODUCTS_FILTER_INTACT value=$filter"

    # Step 5: back on the top-level page returns to Home.
    Invoke-ButtonByFragment -NameFragment 'بازگشت به صفحهٔ قبلی' -Step 'BACK_TO_HOME' -WaitSeconds 15
    $null = Wait-TextVisible -Text 'عملیات سریع' -WaitSeconds $TimeoutSeconds
    $steps.Add('BACK_HOME')
    Write-ProgressLine 'STEP BACK_HOME'

    # Step 6: re-enter Products and open the first row editor; the form must be preselected.
    Invoke-ButtonByFragment -NameFragment 'کالاها' -Step 'GO_PRODUCTS_2' -WaitSeconds 15
    $null = Find-Button -Root $null -NameFragment 'کالای جدید' -WaitSeconds $TimeoutSeconds
    # Clear the filter so every catalog row is visible, then pick the first edit control.
    $root = Get-AppWindowRoot -Process $appProcess
    foreach ($edit in (Get-VisibleEdits -Root $root)) { try { Set-EditValue -Element $edit -Value '' } catch { } }
    Start-Sleep -Milliseconds 800
    $editButtons = @((Get-VisibleButtons -Root (Get-AppWindowRoot -Process $appProcess)) | Where-Object { $_.Name.IndexOf('ویرایش کالای', [System.StringComparison]::Ordinal) -ge 0 })
    if ($editButtons.Count -lt 1) { throw 'NO_EDIT_BUTTON no seeded catalog row is editable from Products.' }
    $editButtons[0].Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Write-ProgressLine 'CLICK row edit step=GO_EDIT'
    $null = Wait-TextVisible -Text 'ویرایش کالا' -WaitSeconds $TimeoutSeconds
    # Presence probe for the save action row. It sits below the fold at the default window
    # size, so probe best-effort and never fail on it - edit mode is already proven by the
    # header text above and by the preselected field check in step 7. A hard Find-Button
    # here used to report BUTTON_NOT_FOUND for a button that was merely off-screen.
    try {
        $probeRoot = Get-AppWindowRoot -Process $appProcess
        $saveProbe = @((Get-VisibleButtons -Root $probeRoot) | Where-Object { $_.Name.IndexOf('ذخیره', [System.StringComparison]::Ordinal) -ge 0 })
        if ($saveProbe.Count -ge 1) { Write-ProgressLine "STEP EDIT_SAVE_VISIBLE name=$($saveProbe[0].Name)" } else { Write-ProgressLine 'STEP EDIT_SAVE_BELOW_FOLD continuing' }
    }
    catch { Write-ProgressLine "STEP EDIT_SAVE_PROBE_SKIPPED $($_.Exception.GetType().Name)" }
    $steps.Add('EDIT_OPEN')
    Write-ProgressLine 'STEP EDIT_READY'

    # Step 7: change the name, press back, expect the ruled unsaved-changes prompt.
    $root = Get-AppWindowRoot -Process $appProcess
    $nameEdit = $null
    foreach ($edit in (Get-VisibleEdits -Root $root)) {
        try {
            $value = Get-EditValue -Element $edit
            if (-not [string]::IsNullOrWhiteSpace($value) -and $value -ne $filter) { $nameEdit = $edit; break }
        }
        catch { }
    }
    if ($null -eq $nameEdit) { throw 'EDIT_NAME_NOT_FOUND no preselected text field in edit mode.' }
    $before = Get-EditValue -Element $nameEdit
    Set-EditValue -Element $nameEdit -Value ($before + ' — تغییر')
    Start-Sleep -Milliseconds 400
    Invoke-ButtonByFragment -NameFragment 'بازگشت به صفحهٔ قبلی' -Step 'EDIT_BACK' -WaitSeconds 15
    $null = Wait-TextVisible -Text 'تغییرات ذخیره‌نشده دارید' -WaitSeconds $TimeoutSeconds
    $null = Find-Button -Root $null -NameFragment 'ماندن' -WaitSeconds 15
    $null = Find-Button -Root $null -NameFragment 'خروج بدون ذخیره' -WaitSeconds 15
    $steps.Add('PROMPT_SHOWN')
    Write-ProgressLine 'STEP PROMPT_SHOWN'

    # Step 8: «ماندن» keeps the user on the form; the prompt disappears and the edit persists.
    Invoke-ButtonByFragment -NameFragment 'ماندن' -Step 'STAY' -WaitSeconds 15
    $null = Wait-TextGone -Text 'تغییرات ذخیره‌نشده دارید' -WaitSeconds $TimeoutSeconds
    $null = Wait-TextVisible -Text 'ویرایش کالا' -WaitSeconds $TimeoutSeconds
    $stillThere = $false
    $root = Get-AppWindowRoot -Process $appProcess
    foreach ($edit in (Get-VisibleEdits -Root $root)) {
        try { if (Get-EditValue -Element $edit -eq ($before + ' — تغییر')) { $stillThere = $true } } catch { }
    }
    if (-not $stillThere) { throw 'EDIT_LOST_AFTER_STAY the typed change is not on the form after «ماندن».' }
    $steps.Add('STAYED_ON_FORM')
    Write-ProgressLine 'STEP STAYED_ON_FORM'

    $testSucceeded = $true
    Write-ProgressLine "PASS steps=$($steps -join ',')"
}
catch {
    $failureMessage = $_.Exception.Message -replace '[\r\n]+', ' '
    Write-Host "::error::NAV_JOURNEY_FAILED $failureMessage"
    throw
}
finally {
    if ($null -ne $appProcess) {
        try {
            $appProcess.Refresh()
            if (-not $appProcess.HasExited) {
                [void]$appProcess.CloseMainWindow()
                if (-not $appProcess.WaitForExit(10000)) { $appProcess.Kill($true); [void]$appProcess.WaitForExit(10000) }
            }
        }
        catch { try { $appProcess.Kill($true) } catch { } }
        $appProcess.Dispose()
    }
    if ($null -ne $seedHub) {
        try { if (-not $seedHub.HasExited) { $seedHub.Kill($true); [void]$seedHub.WaitForExit(5000) } } catch { }
        $seedHub.Dispose()
    }
    Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue | ForEach-Object {
        try { $_.Kill(); [void]$_.WaitForExit(5000) } catch { }
    }

    try {
        if ($registryValueExisted) {
            New-ItemProperty -LiteralPath $registrySubKey -Name 'DataDirectory' -Value $previousDataDirectory -PropertyType String -Force | Out-Null
        }
        else {
            Remove-ItemProperty -LiteralPath $registrySubKey -Name 'DataDirectory' -ErrorAction SilentlyContinue
            if (-not $registryKeyExisted -and (Test-Path -LiteralPath $registrySubKey)) {
                Remove-Item -LiteralPath $registrySubKey -Force -ErrorAction SilentlyContinue
            }
        }
    }
    catch { Write-Host "::warning::NAV_JOURNEY_REGISTRY_RESTORE_FAILED $($_.Exception.GetType().Name)" }

    foreach ($path in $stateFiles) {
        try {
            if ($previousState.ContainsKey($path)) {
                [System.IO.File]::WriteAllBytes($path, $previousState[$path])
            }
            else {
                Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
            }
        }
        catch { Write-Host "::warning::NAV_JOURNEY_STATE_RESTORE_FAILED file=$(Split-Path $path -Leaf)" }
    }
    foreach ($name in $kandooEnvironmentNames) {
        try { [Environment]::SetEnvironmentVariable($name, $previousKandooEnvironment[$name], [EnvironmentVariableTarget]::Process) }
        catch { Write-Host "::warning::NAV_JOURNEY_ENV_RESTORE_FAILED name=$name" }
    }

    $hubLines = @()
    if (Test-Path -LiteralPath $logsDirectory -PathType Container) {
        foreach ($file in Get-ChildItem -LiteralPath $logsDirectory -Filter 'hub-*.log' -File -ErrorAction SilentlyContinue) {
            $hubLines += (Get-Content -LiteralPath $file.FullName -ErrorAction SilentlyContinue | Select-Object -Last 50 |
                ForEach-Object { "$($file.Name): $_" })
        }
    }
    foreach ($line in ($hubLines | Select-Object -Last 40)) {
        $safe = $line.Replace('%', '%25').Replace("`r", '%0D').Replace("`n", '%0A')
        Write-Host "::notice::NAV_JOURNEY_HUB_LOG $safe"
    }

    $metadata = @{
        result = if ($testSucceeded) { 'PASS' } else { 'FAIL' }
        failure = $failureMessage
        steps = @($steps)
        hub_url = $baseUrl
        store_id = $storeId
        artifact = $env:GITHUB_RUN_NAME
        captured_at_utc = (Get-Date).ToUniversalTime().ToString('O')
    }
    try { $metadata | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $resultPath -Encoding utf8 } catch { }
    if ($transcriptStarted) { try { Stop-Transcript | Out-Null } catch { } }
}
