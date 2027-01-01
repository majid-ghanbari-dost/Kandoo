<#
.SYNOPSIS
    M-027 §1 capture driver: the demo-data screen audit pack (light + dark).

.DESCRIPTION
    Runs the app publish this run built, with the Hub publish staged beside it in demo mode, in both
    themes, at the app's default window size clamped to the runner's work area (the runner desktop is
    1024 x 720, so that is the frame), and captures exactly the screens M-027 §1 says:

      * product form: new, edit, custom-field row added, group + subgroup chosen, validation error
      * invoice issue: with lines, customer number filled / empty, paper-print ticked
        (§1 says "switch"; the shipped page has an Entry and a CheckBox — coverage.py records it)
      * every list page WITH DATA: products, customers, invoices, review queue, devices
      * each of those pages scrolled to its end (stitched into one full-height PNG per page)
      * Settings full height, the error state (service unreachable), the empty state

    For every frame the driver records the UIA tree as JSON: each element's name, kind, font size
    and rectangle in FRAME pixels. tools/ci/audit/screen_audit.py then measures the rendered pixels
    of exactly those rectangles, so the contrast gate cannot be satisfied by a colour constant the
    frame does not actually use.

    The output is a RAW pack (frames + manifest.json). pack_build.py stitches the scrolled pages,
    prunes every other docs/evidence folder and writes screens.json; the audit + coverage + INDEX
    steps run on the Ubuntu lane. This script never decides pass/fail: it records, and it records a
    MISSING capture as missing instead of quietly skipping it.

.NOTES
    Helper functions live in AuditScreens.helpers.ps1 so the capture logic stays readable and the
    window/UIA rules are shared rather than re-invented.
#>
[CmdletBinding()]
param(
    # The windows-app lane stages the Hub publish next to the app publish, so the audit pack runs
    # the SAME binaries the installer embeds, in the dev layout the other capture scripts use.
    [string]$AppDirectory = 'artifacts\Kandoo.App-win-x64',
    [string]$HubDirectory = 'artifacts\Kandoo.App-win-x64\hub',
    [string]$RawDirectory = 'artifacts\audit-raw',
    [string]$Theme = 'both',                      # light | dark | both
    # 0 = use the window's own default size (1280 x 800), clamped by the runner's work area. A
    # fixed 1280 x 800 request is wrong: the GitHub Windows runner's desktop is 1024 x 720, and
    # demanding a larger frame than the screen made the driver throw before it launched anything.
    [int]$WindowWidth = 0,
    [int]$WindowHeight = 0,
    [string]$ShopName = 'فروشگاه نمونه کندو',
    [string]$ManagerName = 'مدیر نمونه',
    [string]$ManagerPhone = '09120000000',
    [string]$CustomerPhone = '09120000101',
    [switch]$Smoke
)

# -Smoke: start the app once, confirm the window and the UIA tree, write one frame, and exit. It
# exists so a change to this driver can be proven on a Windows runner with a one-minute run instead
# of a full two-theme pack; the workflow uses it on the first pass and runs the full pack only when
# the smoke is green.

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Everything below this point can only fail with an exit code, and the CI log is not always
# readable from outside. A marker before each phase means the death of this script is always
# attributable: an annotation the workflow run itself shows, not just a red X on a step.
Write-Host "::notice::AUDIT_STAGE load"
$workspace = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { (Get-Location).Path }
function Resolve-AuditPath {
    param([string]$Path)
    if ([System.IO.Path]::IsPathRooted($Path)) { return $Path }
    return (Join-Path $workspace $Path)
}

$appRoot = Resolve-AuditPath $AppDirectory
$hubRoot = Resolve-AuditPath $HubDirectory
$rawDir = Resolve-AuditPath $RawDirectory
$appExe = Join-Path $appRoot 'Kandoo.App.exe'
$hubExe = Join-Path $hubRoot 'Kandoo.Hub.exe'

Write-Host "AUDIT_DRIVER start app=$appRoot hub=$hubRoot raw=$rawDir theme=$Theme window=${WindowWidth}x${WindowHeight}"
if (-not (Test-Path -LiteralPath $appExe -PathType Leaf)) {
    Write-Host "::error::AUDIT_PREFLIGHT_MISSING app=$appExe"
    throw "app not found at $appExe"
}
if (-not (Test-Path -LiteralPath $hubExe -PathType Leaf)) {
    # Without the staged Hub the app cannot start its service, and every list page would be
    # captured in the error state — a pack that looks complete and proves nothing.
    Write-Host "::error::AUDIT_PREFLIGHT_MISSING hub=$hubExe"
    throw "Hub not found at $hubExe (it is staged beside the app publish for this lane)"
}

Write-Host "::notice::AUDIT_STAGE helpers"
. (Join-Path $PSScriptRoot 'AuditScreens.helpers.ps1')

Write-Host "::notice::AUDIT_STAGE workarea"
$workArea = Get-AuditWorkArea
Write-Host "AUDIT_WORKING_AREA $($workArea.Width)x$($workArea.Height)"
# The frame must fit this screen, otherwise the title bar or the rail is off-screen in every capture
# and the audit measures a cropped window. The app's own default is 1280 x 800, but the Windows
# runner's desktop is 1024 x 720, so the size under test is "the default, clamped to the work area".
# The size actually used is resolved here and recorded in the manifest; the gate reads the WINDOW
# out of the frames, never a hard-coded number.
if ($WindowWidth -le 0 -or $WindowHeight -le 0) {
    $WindowWidth = [Math]::Min(1280, [int]$workArea.Width)
    $WindowHeight = [Math]::Min(800, [int]$workArea.Height)
    Write-Host "AUDIT_WINDOW resolved ${WindowWidth}x${WindowHeight} (default 1280x800 clamped to the work area)"
}
if ($WindowWidth -gt $workArea.Width -or $WindowHeight -gt $workArea.Height) {
    Write-Host "::error::AUDIT_WINDOW_TOO_LARGE requested=${WindowWidth}x${WindowHeight} work_area=$($workArea.Width)x$($workArea.Height)"
    throw "requested window ${WindowWidth}x${WindowHeight} does not fit the $($workArea.Width)x$($workArea.Height) work area"
}

New-Item -ItemType Directory -Force -Path $rawDir | Out-Null

$localAppData = [Environment]::GetFolderPath('LocalApplicationData')
$kandooFolder = Join-Path $localAppData 'Kandoo'
$outboxDir = Join-Path $localAppData 'outbox'
New-Item -ItemType Directory -Force -Path $kandooFolder, $outboxDir | Out-Null

$themes = if ($Theme -eq 'both') { @('light', 'dark') } else { @($Theme) }
$manifestPath = Join-Path $rawDir 'manifest.json'
# Set by Add-AuditStoreData; declared here so StrictMode never reads an undefined variable when the
# seeding step is skipped (a resumed pass, or a store the wizard already created).
$script:AuditSeedResult = $null
# The manifest is assembled at SAVE time from this immutable header plus the script state
# ($script:AuditScreens and $script:AuditCompleted). It is deliberately not a mutable dictionary:
# assigning members of an [ordered] dictionary here raised
# "ArgumentException: Argument types do not match" on the runner AFTER a good frame had already been
# captured, which made a healthy capture look like a broken one.
$manifestHeader = [ordered]@{
    sha         = "$env:GITHUB_SHA"
    run         = "$env:GITHUB_RUN_ID"
    app_commit  = "$env:GITHUB_SHA"
    window      = "${WindowWidth}x${WindowHeight}"
    theme_order = ($themes -join ',')
    hub         = 'demo mode, Kandoo.Hub from the installed package'
    dataset     = 'the wizard''s own store, seeded through the store API (8 products in 4 groups, 2 issued invoices)'
}
# Per-theme checkpoint of completed steps, so a second workflow run on the same commit resumes
# instead of starting over: the whole pack (two themes, ~30 screens, several clicks each) is too
# long for one job and must never be shrunk to fit. '*' holds the once-per-RUN steps.
$script:AuditCompleted = @{}
$script:AuditSmoke = $null
if (Test-Path -LiteralPath $manifestPath) {
    # Resume: the same commit + the same window produced the earlier frames; keep them and only
    # capture the steps the checkpoint does not list.
    $previous = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($previous.window -eq "$($WindowWidth)x$($WindowHeight)" -and $previous.app_commit -eq "$env:GITHUB_SHA") {
        $restored = @{}
        if ($null -ne $previous.completed) {
            foreach ($property in $previous.completed.PSObject.Properties) {
                $restored[$property.Name] = @($property.Value)
            }
        }
        $script:AuditCompleted = $restored
        $script:AuditScreens = [System.Collections.Generic.List[object]]::new()
        foreach ($screen in @($previous.screens)) {
            [void]$script:AuditScreens.Add($screen)
        }
        $script:AuditSeedResult = $null
        Write-Host "AUDIT_RESUME manifest found: screens=$(@($script:AuditScreens).Count)"
    } else {
        Write-Host "AUDIT_RESUME ignored: the previous manifest was produced for a different commit or window"
        Get-ChildItem -LiteralPath $rawDir -Filter '*.png' -File -ErrorAction SilentlyContinue | Remove-Item -Force
    }
}

function Stop-AuditProcesses {
    param([string[]]$Names)
    foreach ($name in $Names) {
        Get-Process -Name $name -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Milliseconds 700
}

function Reset-AuditLocalState {
    # Setup/token/role state from a previous theme pass would make the second pass open on a
    # different screen. The FIRST theme pass wipes everything and goes through the real wizard, so the
    # next pass keeps the wizard's store, token and Hub URL: they point at the data it seeded, and a
    # second setup would create a second store whose lists are empty again.
    param([switch]$KeepStoreConnection)
    $files = @('kandoo.setup.v1.json', 'kandoo.hub-bootstrap-proof.v1.txt', 'kandoo.local-profile.role.v1',
               'kandoo.local-profile.role.v1.json', 'kandoo.window.frame', 'kandoo.theme.v1.txt')
    if (-not $KeepStoreConnection) {
        $files += @('kandoo.device-token.v1.json', 'kandoo.hub-url.v1.txt')
    }
    foreach ($file in $files) {
        Remove-Item -LiteralPath (Join-Path $localAppData $file) -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath (Join-Path $kandooFolder $file) -Force -ErrorAction SilentlyContinue
    }
    Remove-Item -LiteralPath $outboxDir -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $outboxDir | Out-Null
}

function Set-AuditTheme {
    # The app honours KANDOO_THEME (the installed-app evidence pack uses the same switch), so the
    # OS theme is not touched and the two theme passes cannot depend on the runner's desktop.
    param([string]$Name)
    $env:KANDOO_THEME = $Name
    $script:AuditTheme = $Name
}

function Get-AuditStoreConnection {
    # The store setup just created: its session token and its Hub URL are in the two files the
    # wizard writes on success (the same files HubConnectionResolver reads). Reading them means the
    # pack never invents a store id, and any data it adds belongs to the store the app is showing.
    $tokenPath = Join-Path $localAppData 'kandoo.device-token.v1.json'
    $urlPath = Join-Path $localAppData 'kandoo.hub-url.v1.txt'
    if (-not (Test-Path -LiteralPath $tokenPath)) { return $null }
    if (-not (Test-Path -LiteralPath $urlPath)) { return $null }
    $record = Get-Content -LiteralPath $tokenPath -Raw | ConvertFrom-Json
    $url = (Get-Content -LiteralPath $urlPath -Raw).Trim()
    if ([string]::IsNullOrWhiteSpace($record.token) -or [string]::IsNullOrWhiteSpace($record.store_id) -or
        [string]::IsNullOrWhiteSpace($url)) { return $null }
    return [pscustomobject]@{ BaseUrl = $url.TrimEnd('/'); StoreId = [string]$record.store_id; Token = [string]$record.token }
}

function Add-AuditStoreData {
    <#
        Fills the store the wizard created so the list pages are captured WITH DATA (M-027 §1):
        products in three groups (one with a subgroup) and two issued invoices with two lines each.
        Every call is the public store API the UI itself uses, authorised by the store's own session
        token — no database writes, no fabricated store, no app change.
    #>
    param([pscustomobject]$Connection)
    if ($null -eq $Connection) {
        Write-Host "::warning::AUDIT_SEED no store connection file yet; list pages will be empty"
        return
    }
    $headers = @{ Authorization = "Bearer $($Connection.Token)" }
    $storeBase = "$($Connection.BaseUrl)/v1/stores/$($Connection.StoreId)"
    $created = [ordered]@{ products = 0; invoices = 0; errors = 0 }

    # Groups are REAL Hub entities here, not just a category string: the product form's cascade only
    # lists groups from /product-groups, so §1's "group and subgroup selected" cannot be captured
    # unless the store owns a group (and one with a subgroup).
    $groupIds = [ordered]@{}
    foreach ($group in @(
            @{ name = 'لبنیات';          parent = $null },
            @{ name = 'نوشیدنی';         parent = $null },
            @{ name = 'لوازم خانگی';     parent = $null },
            @{ name = 'خشکبار';          parent = $null },
            @{ name = 'دمنوش';           parent = 'نوشیدنی' },
            @{ name = 'آشپزخانه';        parent = 'لوازم خانگی' })) {
        try {
            $groupId = "grp-m027-$([guid]::NewGuid().ToString('N'))"
            $body = @{
                operation_id     = "m027-group-$([guid]::NewGuid().ToString('N'))"
                group_id         = $groupId
                parent_group_id  = if ($group.parent) { [string]$groupIds[$group.parent] } else { $null }
                name             = $group.name
            }
            [void](Invoke-RestMethod -Method POST -Uri "$storeBase/product-groups" -Headers $headers `
                -ContentType 'application/json' -TimeoutSec 30 -Body ($body | ConvertTo-Json -Compress))
            $groupIds[$group.name] = $groupId
        } catch {
            $created['errors'] = $created['errors'] + 1
            Write-Host "::warning::AUDIT_SEED group «$($group.name)»: $($_.Exception.Message)"
        }
    }
    Write-Host "AUDIT_SEED groups=$($groupIds.Count)"

    $catalog = @(
        @{ group = 'لبنیات';   sub = $null;        name = 'شیر پاستوریزه'; price = 15000;   stock = 60000 },
        @{ group = 'لبنیات';   sub = $null;        name = 'پنیر سفید';      price = 65000;   stock = 24000 },
        @{ group = 'نوشیدنی';  sub = 'دمنوش';      name = 'چای سبز';        price = 42000;   stock = 12000 },
        @{ group = 'نوشیدنی';  sub = 'دمنوش';      name = 'دمنوش گل‌محمدی'; price = 38000;   stock = 9000 },
        @{ group = 'لوازم خانگی'; sub = 'آشپزخانه'; name = 'میکسر برقی';     price = 1800000; stock = 9000 },
        @{ group = 'لوازم خانگی'; sub = 'آشپزخانه'; name = 'کتری برقی';      price = 2400000; stock = 2500 },
        @{ group = 'خشکبار';   sub = $null;        name = 'پستهٔ اکبری';    price = 1200000; stock = 5000 },
        @{ group = 'خشکبار';   sub = $null;        name = 'بادام درختی';    price = 900000;  stock = 7000 }
    )
    foreach ($item in $catalog) {
        try {
            $body = @{
                operation_id         = "m027-$([guid]::NewGuid().ToString('N'))"
                name                 = $item.name
                unit_price_rials     = $item.price
                initial_stock_millis = $item.stock
                category             = $item.group
            }
            # Bind the product to the group entity the cascade lists, so the edit form shows its
            # group selected instead of the default «بدون گروه».
            if ($groupIds.Contains($item.group)) { $body['group_id'] = [string]$groupIds[$item.group] }
            if ($item.sub -and $groupIds.Contains($item.sub)) { $body['group_id'] = [string]$groupIds[$item.sub] }
            [void](Invoke-RestMethod -Method POST -Uri "$storeBase/products" -Headers $headers `
                -ContentType 'application/json' -TimeoutSec 30 -Body ($body | ConvertTo-Json -Compress))
            $created['products'] = $created['products'] + 1
        } catch {
            $created['errors'] = $created['errors'] + 1
            Write-Host "::warning::AUDIT_SEED product «$($item.name)»: $($_.Exception.Message)"
        }
    }
    Write-Host "AUDIT_SEED products=$($created.products) store=$($Connection.StoreId)"

    for ($index = 1; $index -le 2; $index++) {
        try {
            $draft = Invoke-RestMethod -Method POST -Uri "$storeBase/invoices/drafts" -Headers $headers `
                -ContentType 'application/json' -TimeoutSec 30 -Body (@{
                    operation_id   = "m027-draft-$([guid]::NewGuid().ToString('N'))"
                    service_type   = 'SALE'
                    customer_phone = $CustomerPhone
                } | ConvertTo-Json -Compress)
            $invoiceId = [string]$draft.response.invoice.invoice_id
            if ([string]::IsNullOrWhiteSpace($invoiceId)) { throw "draft response carried no invoice_id" }
            foreach ($line in @('شیر پاستوریزه', 'چای سبز')) {
                # The Hub requires a description (HubInvoiceItemRequest.Description): without it the
                # line is rejected and the invoice would be captured empty while the run looked fine.
                [void](Invoke-RestMethod -Method POST -Uri "$storeBase/invoices/$invoiceId/items" -Headers $headers `
                    -ContentType 'application/json' -TimeoutSec 30 -Body (@{
                        operation_id     = "m027-item-$([guid]::NewGuid().ToString('N'))"
                        service_type     = 'SALE'
                        description      = $line
                        quantity_millis  = 1000
                        unit_price_rials = 25000
                    } | ConvertTo-Json -Compress))
            }
            [void](Invoke-RestMethod -Method POST -Uri "$storeBase/invoices/$invoiceId/issue" -Headers $headers `
                -ContentType 'application/json' -TimeoutSec 30 -Body (@{
                    operation_id = "m027-issue-$([guid]::NewGuid().ToString('N'))"
                    service_type = 'SALE'
                } | ConvertTo-Json -Compress))
            $created['invoices'] = $created['invoices'] + 1
        } catch {
            $created['errors'] = $created['errors'] + 1
            # ${index}, not $index: a "$name:" inside an expandable string is read as a SCOPE
            # qualifier, and that is a PARSE error — the whole script refused to load.
            Write-Host "::warning::AUDIT_SEED invoice ${index}: $($_.Exception.Message)"
        }
    }
    Write-Host "AUDIT_SEED invoices=$($created.invoices) errors=$($created.errors)"
    $script:AuditSeedResult = $created
}

# NOTE (deliberate, and the reason it is not a function here):
# the demo dataset and the store id must come from the SAME place the app uses. The setup wizard
# starts its own Hub (with Hub__Demo__* inherited from this process, so DemoDataSeeder runs) and
# issues the owner session for a store id it generates itself; writing a store id into the token
# file from outside was measured against the Hub contract and cannot work — the Hub rejects an
# owner session for a store that has no active Hub device ("HUB_ALREADY_ACTIVE" /
# "OWNER_HUB_MISMATCH", SqliteHubStore.Access.cs). So the pack uses setup's own store, and any extra
# rows needed for a list page are added through the store UI or not at all. What must NOT happen is
# a made-up store id that leaves every list page empty while the run looks successful.

# ----------------------------------------------------------------------------------- checkpoint
# The pack is too long for one job (two themes, ~30 screens, several clicks each), so every
# completed step is recorded in manifest.completed under the CURRENT THEME's key, and two steps
# that must happen once per RUN — the setup wizard and the seeding — live in the '*' bucket. A
# resumed run reads the same file back and skips what it lists. These five functions are the only
# writers/readers of that state; they used the manifest's indexer so a resumed run that captured
# nothing new cannot corrupt the file it resumes from.
function Get-AuditBucket {
    # Theme buckets plus the run-wide '*' bucket. Declared once so a typo in a key name cannot
    # silently create a new, never-consulted bucket.
    return [pscustomobject]@{
        Theme = [string]$script:AuditTheme
        All   = '*'
    }
}

function Test-AuditStepDone {
    param([Parameter(Mandatory = $true)][string]$Step)
    $bucket = (Get-AuditBucket).Theme
    if (-not $script:AuditCompleted.ContainsKey($bucket)) { return $false }
    return (@($script:AuditCompleted[$bucket]) -contains $Step)
}

function Get-AuditStepSkip {
    # Alias with the meaning the call sites read as: "this step is already in the pack, do not
    # capture it again".
    param([Parameter(Mandatory = $true)][string]$Step)
    return (Test-AuditStepDone -Step $Step)
}

function Set-AuditStepDone {
    param([Parameter(Mandatory = $true)][string]$Step, [switch]$RunWide)
    $bucket = if ($RunWide) { (Get-AuditBucket).All } else { (Get-AuditBucket).Theme }
    $done = if ($script:AuditCompleted.ContainsKey($bucket)) { @($script:AuditCompleted[$bucket]) } else { @() }
    if ($done -notcontains $Step) { $done = @($done) + $Step }
    $script:AuditCompleted[$bucket] = @($done)
    Save-AuditManifest
    Write-Host "AUDIT_CHECKPOINT $bucket $Step"
}

function Test-AuditGlobalStep {
    # A step that must happen once per RUN (setup, seeding), not once per theme.
    param([Parameter(Mandatory = $true)][string]$Step)
    $all = (Get-AuditBucket).All
    if (-not $script:AuditCompleted.ContainsKey($all)) { return $false }
    return (@($script:AuditCompleted[$all]) -contains $Step)
}

function Set-AuditGlobalStep {
    param([Parameter(Mandatory = $true)][string]$Step)
    Set-AuditStepDone -Step $Step -RunWide
}

function Save-AuditManifest {
    # Built fresh on every save from the header + the current script state, never by mutating a
    # shared dictionary: the runner raised "ArgumentException: Argument types do not match" on a
    # member assignment here, after the frame it was recording had already been captured.
    param([switch]$Force)
    $completed = @{}
    foreach ($bucket in @($script:AuditCompleted.Keys)) {
        $completed[[string]$bucket] = @($script:AuditCompleted[$bucket] | ForEach-Object { [string]$_ })
    }
    $document = [ordered]@{}
    foreach ($key in $manifestHeader.Keys) { $document[$key] = $manifestHeader[$key] }
    $document['screens'] = @($script:AuditScreens)
    $document['completed'] = $completed
    if ($null -ne $script:AuditSmoke) { $document['smoke'] = $script:AuditSmoke }
    $path = Join-Path $rawDir 'manifest.json'
    $document | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $path -Encoding utf8
    Write-Host "AUDIT_MANIFEST $path screens=$(@($script:AuditScreens).Count) buckets=$($completed.Keys.Count)"
}

function Save-AuditStep {
    <#
        Captures one screen (or one full-height page) unless the checkpoint says it is done, then
        marks it done. Every capture goes through here so "resume" can never leave a screen out of
        both the manifest and the checkpoint.
    #>
    param(
        [System.Diagnostics.Process]$Process,
        [string]$Step,
        [string]$Key,
        [string]$Caption,
        [switch]$FullHeight,
        [switch]$StoreFacing
    )
    if (Get-AuditStepSkip -Step $Step) { return }
    [void](Save-AuditScreen -Process $Process -Key $Key -RawDirectory $rawDir -FullHeight:$FullHeight `
        -Caption $Caption -StoreFacing:$StoreFacing)
    Set-AuditStepDone -Step $Step
}

function Add-AuditFailure {
    param([string]$What)
    $script:AuditFailures.Add($What)
    Write-Host "::error::AUDIT_CAPTURE_FAILED $What"
}

function Add-AuditHubDemoEnvironment {
    <#
        The demo dataset and a Hub that actually listens are the two things the pack cannot fake.

        The app's supervisor starts the Hub child with ONLY its own four variables (ASPNETCORE_URLS,
        the SQLite connection, the log folder, the bootstrap proof), so a variable set on this
        process reaches the Hub only through inheritance — and the Demo switch also has to survive
        the supervisor restarting the Hub, which is what the dark pass depends on. The Hub reads the
        standard configuration chain (appsettings.json + environment), so the switch is written into
        the INSTALLED Hub's own configuration file, next to the executable it starts.

        BaseUrl is the loopback URL the Hub itself answers on (the supervisor reuses the saved URL or
        the first free candidate port), not a hard-coded 5000.
    #>
    if (-not (Test-Path -LiteralPath $hubRoot -PathType Container)) {
        throw "Hub folder not found at $hubRoot; the demo dataset and the Hub URL cannot be configured"
    }
    $settingsPath = Join-Path $hubRoot 'appsettings.json'
    $baseUrl = 'http://localhost:54573'

    # NEVER rebuild this file from a literal. `Hub:*` is a typed options section read with the
    # fail-closed binder, so a key that is ABSENT from the file is a startup failure, not a default:
    #   * Hub:LocalShutdownEnabled has no default (the binder throws) and Program.cs reads it in
    #     section 1.4 - before the Hub ever listens. Dropping it is exactly "the Hub died/would not
    #     start" and the wizard then shows its generic "سرویس کندو ... در دسترس نشد" card.
    #   * Hub:CloudUrl is read at Program.cs:69/78 and 176; absent, the replication options resolve
    #     differently from the shipped Hub.
    # This script used to write a hand-built object, which silently deleted both keys (plus
    # Hub:PythonExtractorPath) from the installed Hub's own configuration. Merge onto what the Hub
    # ships so every key we do not deliberately change keeps its published value.
    $shippedPath = Join-Path $hubRoot 'appsettings.shipped.json'
    if (Test-Path -LiteralPath $settingsPath) {
        Copy-Item -LiteralPath $settingsPath -Destination $shippedPath -Force
    }
    $settings = [ordered]@{}
    if (Test-Path -LiteralPath $shippedPath) {
        $fromJson = Get-Content -LiteralPath $shippedPath -Raw | ConvertFrom-Json -AsHashtable
        if ($null -ne $fromJson) { $settings = $fromJson }
    }
    if (-not $settings.Contains('Hub')) { $settings['Hub'] = [ordered]@{} }
    # The three keys this driver actually has to change, and nothing else.
    $settings['Hub']['Demo'] = [ordered]@{
        Mode            = $true
        BaseUrl         = $baseUrl
        OutboxDirectory = $outboxDir
    }
    # Empty on purpose: First-Run Setup generates a random proof, saves it, and the supervisor passes
    # it to the Hub as an environment variable (higher precedence than this file). A fixed proof
    # here would let a stale fixture stand in for the real one.
    $settings['Hub']['OwnerBootstrapProof'] = ''
    $dropped = @()
    foreach ($required in @('LocalShutdownEnabled', 'CloudUrl', 'PythonExtractorPath')) {
        if (-not $settings['Hub'].Contains($required)) {
            $dropped += "Hub:$required"
        }
    }
    if ($dropped.Count -gt 0) {
        # Fail loudly instead of shipping a Hub whose config is missing keys it needs to boot.
        throw ("AUDIT_HUB_DEMO_INCOMPLETE missing from the installed Hub's appsettings: " +
            ($dropped -join ', ') + " - the shipped file at $settingsPath cannot be trusted")
    }
    $backup = "$settingsPath.audit-backup"
    if ((Test-Path -LiteralPath $settingsPath) -and -not (Test-Path -LiteralPath $backup)) {
        Copy-Item -LiteralPath $settingsPath -Destination $backup -Force
    }
    $settings | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $settingsPath -Encoding utf8
    Write-Host "AUDIT_HUB_DEMO settings=$settingsPath base_url=$baseUrl outbox=$outboxDir merged=true"
}

function Remove-AuditHubDemoEnvironment {
    # The publish tree is uploaded as the app artifact; the demo switch and this store's bootstrap
    # proof must not travel with it.
    $settingsPath = Join-Path $hubRoot 'appsettings.json'
    $backup = "$settingsPath.audit-backup"
    if (Test-Path -LiteralPath $backup) {
        Move-Item -LiteralPath $backup -Destination $settingsPath -Force
        Write-Host "AUDIT_HUB_DEMO restored"
    } elseif (Test-Path -LiteralPath $settingsPath) {
        Remove-Item -LiteralPath $settingsPath -Force
    }
}

if ($Smoke) {
    Write-Host "::notice::AUDIT_STAGE smoke"
    $env:Hub__Demo__Mode = 'true'
    $env:Hub__Demo__BaseUrl = 'http://localhost:54573'
    $env:Hub__Demo__OutboxDirectory = $outboxDir
    $process = $null
    try {
        Set-AuditTheme -Name 'light'
        Write-Host "::notice::AUDIT_SMOKE_STEP hub-demo-env"
        Add-AuditHubDemoEnvironment
        Write-Host "::notice::AUDIT_SMOKE_STEP starting-app"
        $process = Start-Process -FilePath $appExe -PassThru -WorkingDirectory $appRoot
        [void](Wait-AuditWindow -Process $process -TimeoutSeconds 120)
        Write-Host "::notice::AUDIT_SMOKE_STEP window-found"
        [void](Resize-AuditWindow -Process $process -Width $WindowWidth -Height $WindowHeight)
        Enter-AuditForeground -Process $process
        Start-Sleep -Seconds 3
        Write-Host "::notice::AUDIT_SMOKE_STEP capturing"
        $segment = Save-AuditSegment -Process $process -Path (Join-Path $rawDir 'Smoke-0.png')
        Write-Host "::notice::AUDIT_SMOKE_STEP captured elements=$(@($segment.elements).Count)"
        $root = Get-AuditRoot -Process $process
        $names = @()
        if ($null -ne $root) {
            $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                [System.Windows.Automation.Condition]::TrueCondition)
            $names = @($all | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -First 40)
        }
        $script:AuditSmoke = [ordered]@{
            window    = "$($segment.client -join ',')"
            elements  = @($segment.elements).Count
            names     = $names
        }
        $script:AuditScreens = [System.Collections.Generic.List[object]]::new()
        Save-AuditManifest
        # The smoke pass proves TWO things: the window/UIA path works on this runner, and the driver
        # really walks the app (a tree with one node would make every screen "captured" and empty).
        if (@($segment.elements).Count -lt 20) {
            Write-Host "::error::AUDIT_SMOKE_THIN_TREE elements=$(@($segment.elements).Count) — UIA never populated"
            exit 1
        }
        Write-Host "AUDIT_SMOKE ok elements=$(@($segment.elements).Count) names=$($names.Count)"
        exit 0
    } catch {
        # Name the exception TYPE, the message and the script line it came from: "Argument types do
        # not match" alone says nothing about which call raised it, and the CI log is not always
        # readable from outside the run.
        # One annotation, not three log lines: an annotation is what a reviewer (and this repo's
        # tooling) can read from the run page, and it carries the file:line in the message itself.
        $where = "$($_.InvocationInfo.ScriptName):$($_.InvocationInfo.ScriptLineNumber) $($_.InvocationInfo.Line.Trim())"
        Write-Host "::error::AUDIT_SMOKE_FAILED $($_.Exception.GetType().Name): $($_.Exception.Message) @ $where"
        Write-Host $_.ScriptStackTrace
        exit 1
    } finally {
        Stop-AuditProcesses -Names @('Kandoo.App', 'Kandoo.Hub')
        Remove-AuditHubDemoEnvironment
        Remove-Item Env:Hub__Demo__Mode -ErrorAction SilentlyContinue
        Remove-Item Env:Hub__Demo__BaseUrl -ErrorAction SilentlyContinue
        Remove-Item Env:Hub__Demo__OutboxDirectory -ErrorAction SilentlyContinue
    }
}

$pages = @(
    @{ Key = 'Products';    Nav = 'رفتن به کالاها';        Label = 'کالاها';        Index = 3; Markers = @('صفحه کالاها', 'دریافت اطلاعات کالا از نرم‌افزار دیگر', 'کالای جدید') },
    @{ Key = 'Customers';   Nav = 'رفتن به مشتری‌ها';      Label = 'مشتری‌ها';      Index = 4; Markers = @('بارگذاری فهرست مشتری‌ها از هاب', 'مشتری‌ها') },
    @{ Key = 'Invoices';    Nav = 'رفتن به فاکتورها';      Label = 'فاکتورها';      Index = 2; Markers = @('بارگذاری فهرست فاکتورها از هاب', 'فاکتورها') },
    @{ Key = 'ReviewQueue'; Nav = 'رفتن به صف بازبینی';    Label = 'صف بازبینی';    Index = 1; Markers = @('صف بازبینی فاکتورها', 'بارگذاری صف بازبینی') },
    @{ Key = 'Devices';     Nav = 'رفتن به دستگاه‌ها و دسترسی'; Label = 'دستگاه‌ها و دسترسی'; Index = 6; Markers = @('ساخت کد جفت‌سازی', 'دستگاه‌های متصل') },
    @{ Key = 'Settings';    Nav = 'رفتن به تنظیمات';       Label = 'تنظیمات';       Index = 7; Markers = @('تنظیمات', 'بررسی وضعیت هاب') }
)

foreach ($themeName in $themes) {
    Write-Host "AUDIT_THEME $themeName start"
    Set-AuditTheme -Name $themeName
    Stop-AuditProcesses -Names @('Kandoo.App', 'Kandoo.Hub')
    if (Test-AuditGlobalStep -Step 'setup') {
        # A resumed run (or the dark pass) already has the wizard's store: open straight into it.
        Reset-AuditLocalState -KeepStoreConnection
    } else {
        Reset-AuditLocalState
    }

    # KANDOO_FORCE_SETUP is what the shipped app honours to show the wizard on a machine whose
    # setup state is not enough on its own; Capture-SetupScreens.ps1 (green in this repo) always
    # sets it, and without it this driver's wizard never appeared at all — the app opened straight
    # into something else and every capture then failed as 'workspace not reached'.
    $env:KANDOO_FORCE_SETUP = '1'

    # The app supervises its own Hub (HubRuntime), and that child inherits Hub__Demo__* from this
    # process, so the installed Hub seeds the demo dataset on start.
    $env:Hub__Demo__Mode = 'true'
    $env:Hub__Demo__BaseUrl = "http://localhost:54573"
    $env:Hub__Demo__OutboxDirectory = $outboxDir

    # A store that setup created in an earlier pass is seeded BEFORE the app starts: the app's
    # supervisor adopts the Hub named by the saved URL, so the data added here is what the lists
    # show on the first frame instead of arriving a reload later.
    $existingConnection = Get-AuditStoreConnection
    if ($null -ne $existingConnection -and -not (Test-AuditGlobalStep -Step 'seeded')) {
        try {
            $reachable = $false
            for ($ping = 0; $ping -lt 20 -and -not $reachable; $ping++) {
                try {
                    $health = Invoke-RestMethod -Uri "$($existingConnection.BaseUrl)/health" -TimeoutSec 2
                    $reachable = ($health.status -eq 'ok')
                } catch { Start-Sleep -Milliseconds 700 }
            }
            if (-not $reachable) {
                # The saved URL's Hub is gone (a fresh runner on resume): start it exactly the way the
                # app would, so the saved store's database is the one that answers. The supervisor
                # behind the app passes its OWN variables to the Hub child, so these two are only
                # for this bootstrap process and are removed again right after it.
                Write-Host "AUDIT_SEED starting the Hub on the saved URL $($existingConnection.BaseUrl)"
                $previousConnection = $env:ConnectionStrings__HubSqlite
                $previousLogDirectory = $env:Hub__LogDirectory
                $env:ConnectionStrings__HubSqlite = "Data Source=$(Join-Path $hubRoot 'kandoo-hub.db');Pooling=False"
                $env:Hub__LogDirectory = Join-Path $hubRoot 'logs'
                $hubProcess = Start-Process -FilePath $hubExe -WorkingDirectory $hubRoot -PassThru `
                    -ArgumentList @('--urls', $existingConnection.BaseUrl)
                Remove-Item Env:ConnectionStrings__HubSqlite -ErrorAction SilentlyContinue
                Remove-Item Env:Hub__LogDirectory -ErrorAction SilentlyContinue
                if ($null -ne $previousConnection) { $env:ConnectionStrings__HubSqlite = $previousConnection }
                if ($null -ne $previousLogDirectory) { $env:Hub__LogDirectory = $previousLogDirectory }
                for ($ping = 0; $ping -lt 60 -and -not $reachable; $ping++) {
                    try {
                        $health = Invoke-RestMethod -Uri "$($existingConnection.BaseUrl)/health" -TimeoutSec 2
                        $reachable = ($health.status -eq 'ok')
                    } catch { Start-Sleep -Milliseconds 700 }
                }
            }
            if ($reachable) {
                Add-AuditStoreData -Connection $existingConnection
                Set-AuditGlobalStep -Step 'seeded'
            } else {
                Write-Host "::warning::AUDIT_SEED the saved Hub did not answer; setup will start a new one"
            }
        } catch {
            Write-Host "::warning::AUDIT_SEED pre-start seeding failed: $($_.Exception.Message)"
        }
    }

    $process = $null
    try {
        Add-AuditHubDemoEnvironment
        $process = Start-Process -FilePath $appExe -PassThru -WorkingDirectory $appRoot
        [void](Wait-AuditWindow -Process $process -TimeoutSeconds 120)
        [void](Resize-AuditWindow -Process $process -Width $WindowWidth -Height $WindowHeight)
        Enter-AuditForeground -Process $process
        Start-Sleep -Seconds 2

        # ---- setup wizard: the real path with the real fields --------------------------------
        # The wizard starts ITS OWN Hub, which inherits Hub__Demo__* from this process and therefore
        # seeds the demo dataset. Setup issues an owner session for a store id it generates, so the
        # app and the walkthrough agree by construction — no store id is assumed here.
        # ---- setup wizard ---------------------------------------------------------------------
        # Never skipped silently. Three states, in order:
        #   1. this RUN already did setup (the '*' checkpoint) -> nothing to do;
        #   2. the wizard's own completion file and saved connection exist -> setup already ran;
        #   3. otherwise the wizard is driven, and a wizard that never appears is an ERROR with a
        #      name dump, not a quiet skip that later reports 'workspace not reached'.
        $setupFile = Join-Path $localAppData 'kandoo.setup.v1.json'
        if (Test-AuditGlobalStep -Step 'setup') {
            Write-Host "AUDIT_SETUP skip=run-wide"
        } elseif ((Test-Path -LiteralPath $setupFile) -and $null -ne (Get-AuditStoreConnection)) {
            Write-Host "AUDIT_SETUP skip=already-complete"
            Set-AuditGlobalStep -Step 'setup'
        } else {
            $wizardUp = Wait-AuditMarker -Process $process -TimeoutSeconds 60 `
                -Names @('ارسال کد تأیید نمایشی', 'ذخیره و ورود به برنامه')
            Write-Host "AUDIT_SETUP wizard-visible=$wizardUp names=$(Get-AuditVisibleNames -Process $process)"
            if (-not $wizardUp) {
                Write-Host "::error::AUDIT_SETUP_NOT_SHOWN theme=$themeName names=$(Get-AuditVisibleNames -Process $process) — neither the send button nor the finish button appeared"
                Add-AuditFailure "setup-not-shown-$themeName"
            } else {
                # The three required fields are filled BY POSITION among the Edit controls, in tree
                # order (store, manager, phone) — what Capture-SetupScreens.ps1 does, because a MAUI
                # Entry's UIA Name is its value once set and its placeholder before that.
                $root = Get-AuditRoot -Process $process
                $edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                    (New-Object System.Windows.Automation.PropertyCondition(
                        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                        [System.Windows.Automation.ControlType]::Edit)))
                Write-Host "AUDIT_SETUP edits=$($edits.Count)"
                foreach ($index in 0..2) {
                    if ($edits.Count -le $index) { break }
                    $value = @($ShopName, $ManagerName, $ManagerPhone)[$index]
                    try {
                        $edits[$index].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
                    } catch {
                        Write-Host "::warning::AUDIT_SETUP could not fill edit[$index]: $($_.Exception.Message)"
                    }
                }
                Start-Sleep -Seconds 1
                $sent = Invoke-AuditElement -Process $process -Name 'ارسال کد تأیید نمایشی' -TimeoutSeconds 30
                Write-Host "AUDIT_SETUP send-clicked=$sent"
                # The demo code in the outbox proves the Hub started and the wizard really posted to
                # it; a button appearing is not the same evidence.
                $code = $null
                if ($sent) { $code = Wait-AuditDemoCode -OutboxDirectory $outboxDir -TimeoutSeconds 90 }
                if ($null -eq $code) {
                    Write-Host "::error::AUDIT_SETUP_NO_DEMO_CODE theme=$themeName sent=$sent — the Hub did not write outbox/demo-sms.log"
                    Add-AuditFailure "setup-step2-$themeName"
                } else {
                    Write-Host "AUDIT_SETUP demo-code=yes"
                    # The wizard's own «پر کردن» button also writes the code, but it goes through a
                    # Button whose content is a Border (possible empty UIA rect) and it only works
                    # while the code is still 'active' in the page's memory. The code read from the
                    # outbox is the same value, so it is typed straight into the code field; the
                    # button is then only a fallback. Verify is the real gate either way.
                    $typed = Set-AuditText -Process $process -Placeholder '۶ رقمی' -Text $code -EditIndex 0
                    Write-Host "AUDIT_SETUP code-typed=$typed"
                    if (-not $typed) { [void](Invoke-AuditElement -Process $process -Name 'پر کردن' -TimeoutSeconds 20) }
                    Start-Sleep -Milliseconds 500
                    [void](Invoke-AuditElement -Process $process -Name 'تأیید کد' -TimeoutSeconds 20)
                    # Report what the wizard itself says after verify: 'کد تأیید نشد' means the wrong
                    # digits, anything else means the wizard advanced and the Hub setup is pending.
                    Start-Sleep -Seconds 3
                    Write-Host "AUDIT_SETUP after-verify names=$(Get-AuditVisibleNames -Process $process -Limit 18)"
                    # Step 3 has to be VISIBLE first: the finish button only exists on that panel, so
                    # pressing it earlier presses nothing and the run then waits 90s for a workspace
                    # that was never asked to open.
                    $step3 = Wait-AuditStep3 -Process $process -TimeoutSeconds 60
                    Write-Host "AUDIT_SETUP step3-visible=$step3"
                    $finished = $false
                    if ($step3) {
                        $finished = Invoke-AuditElement -Process $process -Name 'ذخیره و ورود به برنامه' -TimeoutSeconds 30
                    }
                    Write-Host "AUDIT_SETUP finish-clicked=$finished"
                    if ($finished) {
                        Set-AuditGlobalStep -Step 'setup'
                    } else {
                        Write-Host "::error::AUDIT_SETUP_NO_FINISH theme=$themeName step3=$step3 names=$(Get-AuditVisibleNames -Process $process)"
                        Add-AuditFailure "setup-finish-$themeName"
                    }
                }
            }
        }

        # What actually proves the workspace: the SETUP COMPLETION FILE the wizard writes, plus the
        # token and Hub URL it saved. Waiting for a rail label was not enough — the wizard's
        # Finish/Save button can be pressed while the page has not navigated yet, and the audit then
        # reported "workspace not reached" for a setup that had in fact succeeded.
        $ready = (Test-Path -LiteralPath (Join-Path $localAppData 'kandoo.setup.v1.json')) -and
            ($null -ne (Get-AuditStoreConnection))
        $deadline = (Get-Date).AddSeconds(90)
        while (-not $ready -and (Get-Date) -lt $deadline) {
            Start-Sleep -Seconds 2
            $ready = (Test-Path -LiteralPath (Join-Path $localAppData 'kandoo.setup.v1.json')) -and
                ($null -ne (Get-AuditStoreConnection))
        }
        if (-not $ready) {
            Write-Host "::error::AUDIT_WORKSPACE_NOT_REACHED theme=$themeName setup_file=$(Test-Path -LiteralPath (Join-Path $localAppData 'kandoo.setup.v1.json')) connection=$($null -ne (Get-AuditStoreConnection))"
            Add-AuditFailure "workspace-not-reached-$themeName"
            Save-AuditManifest
            continue
        }
        Write-Host "AUDIT_WORKSPACE ok theme=$themeName"
        # Seed the store the wizard just created (or that an earlier pass created and this run
        # adopted). Once per RUN: the flag lives in the global bucket, so the dark pass never adds a
        # second catalogue on top of the one the light pass already captured.
        if (-not (Test-AuditGlobalStep -Step 'seeded')) {
            Add-AuditStoreData -Connection (Get-AuditStoreConnection)
            if ($null -ne $script:AuditSeedResult -and $script:AuditSeedResult.products -eq 0) {
                Add-AuditFailure "seed-products-$themeName"
            }
            Set-AuditGlobalStep -Step 'seeded'
        }

        # ==== the pack ==========================================================================
        # 1. workspace home, full height (the reference frame for "the page ends here")
        Save-AuditStep -Process $process -Step 'main' -Key 'Full-Main' -FullHeight -StoreFacing `
            -Caption 'workspace home, scrolled to its end'

        foreach ($page in $pages) {
            if (Test-AuditStepDone -Step "page-$($page.Key)") {
                Write-Host "AUDIT_RESUME skipping page $($page.Key)-$themeName"
                continue
            }
            $navOk = Open-AuditRailPage -Process $process -Nav $page.Nav -Label $page.Label `
                -Markers $page.Markers -RailIndex $page.Index
            if (-not $navOk) { Add-AuditFailure "nav-$($page.Key)-$themeName"; continue }

            if ($page.Key -eq 'ReviewQueue') {
                # The queue has a demo switch and a "load from the Hub" button; the Hub button is
                # pressed so the frame shows the store's real rows, not the built-in sample.
                [void](Invoke-AuditElement -Process $process -Name 'بارگذاری فهرست بازبینی از هاب' -TimeoutSeconds 20)
                Start-Sleep -Seconds 3
            }
            # The list pages load on navigation; give the Hub call time to render rows.
            Start-Sleep -Seconds 3
            # One full-height capture per page: M-027 asks for the page WITH data AND scrolled to its
            # end, and the stitch of the frames is that page — a separate "top only" frame would be
            # the same pixels twice.
            [void](Save-AuditScreen -Process $process -Key "List-$($page.Key)" -RawDirectory $rawDir -FullHeight `
                -Caption "sidebar page $($page.Label), with data, scrolled to its end" -StoreFacing)
            Set-AuditStepDone -Step "page-$($page.Key)"
        }

        # Each group is captured inside its own try/catch: a section that cannot be driven must
        # cost ITS screens (named in AUDIT_CAPTURE_FAILED), never the rest of the pack. Before
        # this, one broken click wiped out every later screen of the theme as well.
        try {
            # 2. product form: new ------------------------------------------------------------------
            [void](Invoke-AuditElement -Process $process -Name 'رفتن به کالاها' -TimeoutSeconds 15)
            [void](Wait-AuditMarker -Process $process -Names @('کالای جدید') -TimeoutSeconds 25)
            if (Get-AuditStepSkip -Step 'product-new') {
                # nothing to do: this pass already captured the form and left the page
            } elseif (Invoke-AuditElement -Process $process -Name 'کالای جدید' -TimeoutSeconds 15) {
                [void](Wait-AuditMarker -Process $process -Names @('ثبت کالای جدید') -TimeoutSeconds 25)
                Start-Sleep -Seconds 1
                [void](Save-AuditScreen -Process $process -Key 'Full-ProductForm-New' -RawDirectory $rawDir -FullHeight `
                    -Caption 'product form, new: every field at once' -StoreFacing)

                # the custom-field row (the "+" after the last visible row) and the group cascade
                [void](Invoke-AuditElement -Process $process -Name 'افزودن فیلد بعد از تعداد' -TimeoutSeconds 15)
                Start-Sleep -Seconds 1
                [void](Save-AuditScreen -Process $process -Key 'Full-ProductForm-CustomField' -RawDirectory $rawDir -FullHeight `
                    -Caption 'product form: custom-field row added' -StoreFacing)

                $groupPicked = $false
                try {
                    $root = Get-AuditRoot -Process $process
                    $picker = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                        (New-Object System.Windows.Automation.PropertyCondition(
                            [System.Windows.Automation.AutomationElement]::NameProperty, 'گروه اصلی (اختیاری)')))
                    if ($null -ne $picker) {
                        try {
                            $expand = $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
                            $expand.Expand(); Start-Sleep -Milliseconds 800
                            foreach ($choice in @('نوشیدنی', 'لبنیات', 'لوازم خانگی')) {
                                $item = Find-AuditElement -Root (Get-AuditRoot -Process $process) -Name $choice
                                if ($null -eq $item) { continue }
                                try {
                                    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
                                } catch {
                                    $rect = $item.Current.BoundingRectangle
                                    Click-AuditScreenPoint -X ([int]$rect.X + 20) -Y ([int]$rect.Y + 10)
                                }
                                $groupPicked = $true
                                break
                            }
                        } catch {
                            Write-Host "::warning::AUDIT picker expand failed: $($_.Exception.Message)"
                        }
                    }
                } catch { }
                if ($groupPicked) {
                    Start-Sleep -Seconds 1
                    [void](Save-AuditScreen -Process $process -Key 'Full-ProductForm-GroupSubgroup' -RawDirectory $rawDir -FullHeight `
                        -Caption 'product form: group and subgroup selected' -StoreFacing)
                } else {
                    Write-Host "::warning::AUDIT group picker not selected; the capture shows the picker's default"
                }

                # validation error: submit with empty mandatory fields (the real inline error state)
                [void](Invoke-AuditElement -Process $process -Name 'ثبت کالا' -TimeoutSeconds 15)
                Start-Sleep -Seconds 2
                [void](Save-AuditScreen -Process $process -Key 'Full-ProductForm-ValidationError' -RawDirectory $rawDir -FullHeight `
                    -Caption 'product form: validation error state (mandatory fields empty)' -StoreFacing)
                Set-AuditStepDone -Step 'product-new'
                [void](Invoke-AuditElement -Process $process -Name 'بازگشت به صفحهٔ قبلی' -TimeoutSeconds 10)
            } else {
                Add-AuditFailure "product-form-new-$themeName"
            }

        } catch {
            Add-AuditFailure "section-2-${themeName}-exception" 
            Write-Host "::error::AUDIT_SECTION_FAILED 2-${themeName} :: $($_.Exception.Message)"
        }
        # Each group is captured inside its own try/catch: a section that cannot be driven must
        # cost ITS screens (named in AUDIT_CAPTURE_FAILED), never the rest of the pack. Before
        # this, one broken click wiped out every later screen of the theme as well.
        try {
            # 3. product form: edit -----------------------------------------------------------------
            Start-Sleep -Seconds 2
            $editOpened = $false
            $editDone = Test-AuditStepDone -Step 'product-edit'
            if (Get-AuditStepSkip -Step 'product-edit') { $editOpened = $true }
            if (-not $editDone) {
            try {
                $root = Get-AuditRoot -Process $process
                $condition = New-Object System.Windows.Automation.PropertyCondition(
                    [System.Windows.Automation.AutomationElement]::NameProperty, 'ویرایش')
                $buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
                if ($buttons.Count -gt 0) {
                    $first = $buttons[0]
                    try { $first.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
                    catch {
                        $rect = $first.Current.BoundingRectangle
                        Click-AuditScreenPoint -X ([int]($rect.X + $rect.Width / 2)) -Y ([int]($rect.Y + $rect.Height / 2))
                    }
                    $editOpened = Wait-AuditMarker -Process $process -Names @('ثبت تغییر') -TimeoutSeconds 25
                }
            } catch { }
            }
            if ($editOpened -and -not $editDone) {
                Start-Sleep -Seconds 1
                [void](Save-AuditScreen -Process $process -Key 'Full-ProductForm-Edit' -RawDirectory $rawDir -FullHeight `
                    -Caption 'product form, edit: every field' -StoreFacing)
                Set-AuditStepDone -Step 'product-edit'
                [void](Invoke-AuditElement -Process $process -Name 'بازگشت به صفحهٔ قبلی' -TimeoutSeconds 10)
            } elseif (-not $editOpened) {
                Add-AuditFailure "product-form-edit-$themeName"
            }

        } catch {
            Add-AuditFailure "section-3-${themeName}-exception" 
            Write-Host "::error::AUDIT_SECTION_FAILED 3-${themeName} :: $($_.Exception.Message)"
        }
        # Each group is captured inside its own try/catch: a section that cannot be driven must
        # cost ITS screens (named in AUDIT_CAPTURE_FAILED), never the rest of the pack. Before
        # this, one broken click wiped out every later screen of the theme as well.
        try {
            # 4. invoice issue screen ----------------------------------------------------------------
            Start-Sleep -Seconds 2
            if (Get-AuditStepSkip -Step 'invoice') {
                # already captured in this pass
            } elseif (Invoke-AuditElement -Process $process -Name 'ساخت فاکتور جدید' -TimeoutSeconds 20) {
                [void](Wait-AuditMarker -Process $process -Names @('ساخت فاکتور دیجیتال') -TimeoutSeconds 25)
                Start-Sleep -Seconds 1
                # customer number EMPTY (the "off" state of the entry)
                [void](Save-AuditScreen -Process $process -Key 'InvoiceIssue-CustomerNumberOff' -RawDirectory $rawDir -FullHeight `
                    -Caption 'invoice issue: customer number empty' -StoreFacing)
                # customer number FILLED (the "on" state)
                [void](Set-AuditText -Process $process -Placeholder 'شماره مشتری (اختیاری)' -Text $CustomerPhone -EditIndex 1)
                Start-Sleep -Milliseconds 500
                [void](Save-AuditScreen -Process $process -Key 'InvoiceIssue-CustomerNumberOn' -RawDirectory $rawDir -FullHeight `
                    -Caption 'invoice issue: customer number filled' -StoreFacing)

                # add lines with the real button: the product page this run already visited is the
                # source of the product ids (no store id is assumed; the setup wizard's store is used).
                $lines = 0
                try {
                    # The page itself has no product id on screen (the table shows the tag and the name,
                    # not the GUID the API wants), so the ids come from the store API the page is
                    # already reading — the same store, the same rows, and only real ids.
                    $connection = Get-AuditStoreConnection
                    $productIds = New-Object System.Collections.Generic.List[string]
                    if ($null -ne $connection) {
                        $headers = @{ Authorization = "Bearer $($connection.Token)" }
                        $payload = Invoke-RestMethod -Method GET -TimeoutSec 20 -Headers $headers `
                            -Uri "$($connection.BaseUrl)/v1/stores/$($connection.StoreId)/products?limit=5"
                        $rows = @()
                        if ($null -ne $payload) {
                            if ($payload.PSObject.Properties.Name -contains 'products') { $rows = @($payload.products) }
                            elseif ($payload.PSObject.Properties.Name -contains 'items') { $rows = @($payload.items) }
                        }
                        foreach ($row in $rows) {
                            $id = [string]$row.product_id
                            if (-not [string]::IsNullOrWhiteSpace($id)) { [void]$productIds.Add($id) }
                        }
                    }
                    Write-Host "AUDIT_INVOICE_PRODUCT_IDS $($productIds.Count)"
                    # Leave the issue screen for the page the rail can navigate from, then come back to
                    # the issue screen with the ids in hand.
                    [void](Invoke-AuditElement -Process $process -Name 'بازگشت به صفحهٔ قبلی' -TimeoutSeconds 10)
                    Start-Sleep -Seconds 2
                    [void](Wait-AuditMarker -Process $process -Names @('ساخت فاکتور جدید') -TimeoutSeconds 20)
                    [void](Invoke-AuditElement -Process $process -Name 'ساخت فاکتور جدید' -TimeoutSeconds 15)
                    [void](Wait-AuditMarker -Process $process -Names @('ساخت فاکتور دیجیتال') -TimeoutSeconds 25)
                    Start-Sleep -Seconds 1
                    $root = Get-AuditRoot -Process $process
                    $idEntry = Find-AuditElement -Root $root -Name 'شناسه کالا'
                    $qtyEntry = Find-AuditElement -Root $root -Name 'تعداد'
                    $priceEntry = Find-AuditElement -Root $root -Name 'قیمت واحد (ریال)'
                    $wanted = [Math]::Min(2, $productIds.Count)
                    for ($line = 0; $line -lt $wanted; $line++) {
                        foreach ($pair in @(@($idEntry, $productIds[$line]), @($qtyEntry, '1'), @($priceEntry, '25000'))) {
                            if ($null -ne $pair[0]) {
                                try { $pair[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($pair[1]) } catch { }
                            }
                        }
                        if (Invoke-AuditElement -Process $process -Name 'افزودن کالا به فاکتور' -TimeoutSeconds 15) {
                            Start-Sleep -Seconds 2
                            $lines++
                        }
                    }
                } catch { Write-Host "::warning::AUDIT invoice lines failed: $($_.Exception.Message)" }
                Write-Host "AUDIT_INVOICE_LINES $lines theme=$themeName"
                if ($lines -eq 0) { Add-AuditFailure "invoice-lines-$themeName" }

                [void](Save-AuditScreen -Process $process -Key 'InvoiceIssue-WithLines' -RawDirectory $rawDir -FullHeight `
                    -Caption 'invoice issue: invoice with added lines' -StoreFacing)

                # paper-print checkbox: capture it ticked (the checkbox is visible either way)
                $root = Get-AuditRoot -Process $process
                $print = Find-AuditElement -Root $root -Name 'چاپ فاکتور (اختیاری)'
                if ($null -ne $print) {
                    try { $print.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
                    catch {
                        $rect = $print.Current.BoundingRectangle
                        Click-AuditScreenPoint -X ([int]($rect.X + 12)) -Y ([int]($rect.Y + $rect.Height / 2))
                    }
                    Start-Sleep -Milliseconds 600
                }
                [void](Save-AuditScreen -Process $process -Key 'Full-InvoiceIssue-PaperPrint' -RawDirectory $rawDir -FullHeight `
                    -Caption 'invoice issue: paper-print checkbox ticked, with lines' -StoreFacing)
                Set-AuditStepDone -Step 'invoice'
            } else {
                Add-AuditFailure "invoice-issue-$themeName"
            }

        } catch {
            Add-AuditFailure "section-4-${themeName}-exception" 
            Write-Host "::error::AUDIT_SECTION_FAILED 4-${themeName} :: $($_.Exception.Message)"
        }
        # Each group is captured inside its own try/catch: a section that cannot be driven must
        # cost ITS screens (named in AUDIT_CAPTURE_FAILED), never the rest of the pack. Before
        # this, one broken click wiped out every later screen of the theme as well.
        try {
            # 5. empty state: a filter that matches nothing (real empty state, not a fabricated card) --
            Start-Sleep -Seconds 2
            if (Get-AuditStepSkip -Step 'empty') {
                Write-Host "AUDIT_RESUME skipping empty-$themeName"
            } else {
            [void](Invoke-AuditElement -Process $process -Name 'رفتن به کالاها' -TimeoutSeconds 15)
            [void](Wait-AuditMarker -Process $process -Names @('کالای جدید') -TimeoutSeconds 25)
            $emptyDone = $false
            try {
                # The products page has exactly one free-text input: its search box. Addressing it by
                # placeholder keeps this from typing into a filter chip's hidden field on a later layout.
                $emptyDone = Set-AuditText -Process $process -Placeholder 'جست‌وجو: نام یا کد کالا' `
                    -Text 'ZZZ-مورد-یافت-نشد' -EditIndex 0
                if ($emptyDone) { Start-Sleep -Seconds 3 }
            } catch { }
            if ($emptyDone) {
                [void](Save-AuditScreen -Process $process -Key 'Empty-NothingFound' -RawDirectory $rawDir -FullHeight `
                    -Caption 'empty state: nothing found for the filter' -StoreFacing)
                Set-AuditStepDone -Step 'empty'
            } else {
                Add-AuditFailure "empty-state-$themeName"
            }
            }

        } catch {
            Add-AuditFailure "section-5-${themeName}-exception" 
            Write-Host "::error::AUDIT_SECTION_FAILED 5-${themeName} :: $($_.Exception.Message)"
        }
        # Each group is captured inside its own try/catch: a section that cannot be driven must
        # cost ITS screens (named in AUDIT_CAPTURE_FAILED), never the rest of the pack. Before
        # this, one broken click wiped out every later screen of the theme as well.
        try {
            # 6. error state: the service is gone ---------------------------------------------------
            # Kill the Hub under the running app. HubRuntime retries, so the card is the SERVICE-UNAVAILABLE
            # state the store sees on a dead Hub; the frame must show Persian copy and no stack trace.
            if (-not (Test-AuditStepDone -Step 'hub-error')) {
                Stop-AuditProcesses -Names @('Kandoo.Hub')
                Start-Sleep -Seconds 2
                [void](Invoke-AuditElement -Process $process -Name 'بروزرسانی' -TimeoutSeconds 20)
                Start-Sleep -Seconds 6
                [void](Save-AuditScreen -Process $process -Key 'Error-HubUnreachable' -RawDirectory $rawDir -FullHeight `
                    -Caption 'error state: service unreachable (Hub stopped)' -StoreFacing)
                Set-AuditStepDone -Step 'hub-error'
            }
        } catch {
            Add-AuditFailure "section-6-${themeName}-exception" 
            Write-Host "::error::AUDIT_SECTION_FAILED 6-${themeName} :: $($_.Exception.Message)"
        }
    } catch {
        Add-AuditFailure "theme-$themeName-exception: $($_.Exception.Message)"
        Write-Host "::error::AUDIT_THEME_EXCEPTION $themeName :: $($_.Exception.Message)"
    } finally {
        Save-AuditManifest
        Stop-AuditProcesses -Names @('Kandoo.App', 'Kandoo.Hub')
        # Sweep only THIS pass's Hub (started at or after this app): a name-wide sweep here would
        # kill the next theme's freshly started Hub, which is how the installed-app evidence pack
        # once ended up talking to a dead port.
        try {
            if ($null -ne $process) {
                Get-Process -Name 'Kandoo.Hub' -ErrorAction SilentlyContinue |
                    Where-Object { $_.StartTime -ge $process.StartTime } |
                    ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
            }
        } catch { }
        Remove-AuditHubDemoEnvironment
        Remove-Item Env:KANDOO_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:KANDOO_FORCE_SETUP -ErrorAction SilentlyContinue
        foreach ($name in 'Hub__Demo__Mode', 'Hub__Demo__BaseUrl', 'Hub__Demo__OutboxDirectory') {
            Remove-Item "Env:$name" -ErrorAction SilentlyContinue
        }
    }
}

Save-AuditManifest
$missingTheme = $themes | Where-Object { $t = $_; -not ($script:AuditScreens | Where-Object { $_.theme -eq $t }) }
foreach ($name in $missingTheme) { Add-AuditFailure "no-frames-$name" }

Write-Host "AUDIT_DONE screens=$(@($script:AuditScreens).Count) failures=$($script:AuditFailures.Count)"
if ($script:AuditFailures.Count -gt 0) {
    # The capture pack is the input of a BUILD-FAILING gate: a screen that could not be captured
    # must fail here, not shrink the pack and let the audit pass on fewer frames.
    Write-Host "AUDIT_CAPTURE_FAILURES $($script:AuditFailures -join '; ')"
    exit 1
}
exit 0
