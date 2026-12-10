<#
Generates docs/STATUS.md — the one page the owner and the PM read to find the latest buildable
product and what is in flight. Run by .github/workflows/status.yml on main after CI finishes.

M-013 §5 and TASKS/C-PLAT.md item 1 define the required content: open PRs, the last green run per
lane, tags, and the installer/APK artifact links. Two things this script is careful about:

1. **Freshness is the point.** An artifact link is only useful while it still downloads. Artifacts
   expire after 7 days, and `main` can go a day without a successful run, so every link is checked
   for expiry and the page says plainly when the installer is stale instead of presenting a dead
   link as "latest".
2. **No invented green.** A lane that has no successful run inside the artifact window is shown
   as such. The page never claims a build exists because a workflow file says it should.

Everything is read from the GitHub REST API with GITHUB_TOKEN; nothing is cached between runs.
#>
param(
    [string]$Repository = $env:GITHUB_REPOSITORY,
    [string]$Ref = 'main',
    [string]$OutputPath = 'docs/STATUS.md',
    [int]$ArtifactWindowHours = 168,
    [string]$ApiBaseUrl = 'https://api.github.com'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$headers = @{
    Authorization          = "Bearer $env:GITHUB_TOKEN"
    Accept                 = 'application/vnd.github+json'
    'X-GitHub-Api-Version' = '2022-11-28'
}

# Sections that could not be read, reported in the page instead of killing it.
$script:degraded = [System.Collections.Generic.List[string]]::new()

function Invoke-GitHubSafe {
    param([string]$Path, [string]$Label, [switch]$AllowNotFound)
    try {
        return Invoke-GitHub -Path $Path
    }
    catch {
        if ($AllowNotFound -and $null -ne $_.Exception.Response) {
            try {
                if ([int]$_.Exception.Response.StatusCode -eq 404) { return $null }
            }
            catch { }
        }
        $message = ($_.Exception.Message -replace "[`r`n]+", " ")
        Write-Host "::warning::STATUS_SECTION_UNAVAILABLE $Label : $message"
        $script:degraded.Add($Label)
        return $null
    }
}

function Invoke-GitHub {
    param([string]$Path, [string]$Method = 'Get', [object]$Body)
    $uri = "$($ApiBaseUrl.TrimEnd('/'))/repos/$Repository/$Path"
    if ($PSBoundParameters.ContainsKey('Body')) {
        # Only the commit call passes a body; the rest are plain reads.
        return Invoke-RestMethod -Uri $uri -Method $Method -Headers $headers -TimeoutSec 30 `
            -ContentType 'application/json' -Body ($Body | ConvertTo-Json -Depth 6 -Compress)
    }
    return Invoke-RestMethod -Uri $uri -Method $Method -Headers $headers -TimeoutSec 30
}

function Format-Age {
    param([datetime]$When, [datetime]$Now)
    $span = $Now - $When
    if ($span.TotalMinutes -lt 60) { return "$([int]$span.TotalMinutes) min ago" }
    if ($span.TotalHours -lt 48) { return "$([int][math]::Floor($span.TotalHours)) h $([int]($span.TotalMinutes % 60)) min ago" }
    return "$([int][math]::Floor($span.TotalDays)) d ago"
}

$now = (Get-Date).ToUniversalTime()
$shortRef = $Ref

# ---------------------------------------------------------------- latest run per workflow
# "Per lane" in the backlog means per workflow: ci.yml and kandoo-app.yml are the two lanes that
# produce a shippable thing. Runs are queried per branch so this never reports another lane's
# branch as main's state.
$workflows = Invoke-GitHubSafe -Path "actions/workflows?per_page=100" -Label 'workflow list'
$lanes = @()
foreach ($workflow in @($workflows.workflows)) {
    if ($null -eq $workflow) { continue }
    if ($workflow.state -ne 'active') { continue }
    # The page must not report itself as a build lane.
    if ($workflow.path -eq '.github/workflows/status.yml') { continue }
    $runs = Invoke-GitHubSafe -Path "actions/workflows/$($workflow.id)/runs?branch=$shortRef&per_page=20" -Label "runs for $($workflow.name)"
    if ($null -eq $runs -or -not $runs.workflow_runs -or $runs.workflow_runs.Count -eq 0) { continue }

    $latest = $runs.workflow_runs[0]
    # The green run is not always the latest (a docs push can fail, a run can be cancelled).
    $green = $runs.workflow_runs | Where-Object { $_.conclusion -eq 'success' } | Select-Object -First 1
    $lanes += [pscustomobject]@{
        Name     = $workflow.name
        Path     = $workflow.path
        Latest   = $latest
        Green    = $green
        # A workflow whose newest run is older than the artifact window is history, not status.
        # It is still listed, but marked dormant, so a month-old spike workflow cannot be read
        # as part of the current build.
        Dormant  = (((Get-Date).ToUniversalTime() - [datetime]$latest.created_at).TotalDays -gt 7)
        SortKey  = [datetime]$latest.created_at
    }
}

# Most recent activity first: the lanes that ship the product lead the table.
$lanes = @($lanes | Sort-Object -Property Dormant, @{ Expression = 'SortKey'; Descending = $true })

# ---------------------------------------------------------------- artifacts we must link
# These are the two the owner actually tests the product from (M-013 §6). The names must match the
# upload steps; a rename there surfaces here as "missing", which is the point.
$wantedArtifacts = @(
    @{ Name = 'kandoo-hub-c87-setup-exe'; Label = 'Windows installer (setup.exe)' },
    @{ Name = 'kandoo-app-c59-android-release-apk'; Label = 'Android signed APK (C-59)' },
    @{ Name = 'kandoo-hub-c87-win-x64-zip'; Label = 'Windows Hub fallback zip' }
)

$artifactRows = @()
foreach ($wanted in $wantedArtifacts) {
    $found = Invoke-GitHubSafe -Path "actions/artifacts?name=$($wanted.Name)&per_page=20" -Label "artifact $($wanted.Name)"
    $candidates = @(@($found.artifacts) | Where-Object { $null -ne $_ -and -not $_.expired })
    $pick = $candidates | Where-Object { $_.workflow_run.head_branch -eq $shortRef } |
        Sort-Object -Property created_at -Descending | Select-Object -First 1
    if (-not $pick) { $pick = $candidates | Sort-Object -Property created_at -Descending | Select-Object -First 1 }

    if ($pick) {
        $created = [datetime]$pick.created_at
        $expires = [datetime]$pick.expires_at
        $remaining = $expires - $now
        $artifactRows += [pscustomobject]@{
            Label    = $wanted.Label
            Name     = $wanted.Name
            # The API's archive_download_url requires a bearer token, which the owner does not
            # have in a browser. This URL opens the artifact page and downloads with his
            # existing GitHub session.
            Url      = "https://github.com/$Repository/actions/runs/$($pick.workflow_run.id)/artifacts/$($pick.id)"
            # The artifacts list endpoint's workflow_run object has an id but no html_url,
            # so the run link is built rather than read (it came out empty in the first run).
            RunUrl   = "https://github.com/$Repository/actions/runs/$($pick.workflow_run.id)"
            Created  = $created
            Age      = Format-Age -When $created -Now $now
            Expires  = $expires
            Fresh    = ($remaining.TotalHours -gt 12)
            SizeMb   = [math]::Round($pick.size_in_bytes / 1MB, 1)
            Sha      = ([string]$pick.workflow_run.head_sha).Substring(0, [math]::Min(7, ([string]$pick.workflow_run.head_sha).Length))
        }
    }
    else {
        $artifactRows += [pscustomobject]@{
            Label = $wanted.Label; Name = $wanted.Name; Url = $null; RunUrl = $null
            Created = $null; Age = 'not found'; Expires = $null; Fresh = $false; SizeMb = $null; Sha = $null
        }
    }
}

# ---------------------------------------------------------------- open PRs and tags
$openPrs = @(@((Invoke-GitHubSafe -Path "pulls?state=open&per_page=50" -Label 'open pull requests')) | ForEach-Object { $_ } | Where-Object { $null -ne $_ } | Sort-Object -Property created_at)
$tags = @(@((Invoke-GitHubSafe -Path 'tags?per_page=8' -Label 'tags')) | ForEach-Object { $_ } | Where-Object { $null -ne $_ })
$headCommit = Invoke-GitHubSafe -Path "commits/$shortRef" -Label 'head commit'
# C-PLAT backlog item 6: the permanent channel. Artifacts expire after 7 days and need a signed-in
# browser; a Release asset on the moving main-latest tag does not, so it is what the owner's
# "test the latest build" link must point at.
$latestRelease = Invoke-GitHubSafe -Path 'releases/tags/main-latest' -Label 'main-latest release' -AllowNotFound
$latestAssets = @()
if ($null -ne $latestRelease) { $latestAssets = @(@($latestRelease.assets) | Where-Object { $null -ne $_ }) }
if ($null -eq $headCommit) {
    # Without a head commit the page still works; it just cannot print the branch tip.
    $headCommit = [pscustomobject]@{ sha = '0000000'; html_url = "https://github.com/$Repository"; commit = [pscustomobject]@{ message = '(head unavailable)' } }
}

# ---------------------------------------------------------------- build the page
$lines = [System.Collections.Generic.List[string]]::new()
function Write-Line {
    param([string]$Text = '')
    $script:lines.Add($Text)
}

Write-Line ('# KANDOO — live status')
Write-Line ('')
Write-Line ('<!-- generated by scripts/New-StatusPage.ps1 on main; do not edit by hand -->')
Write-Line ('')
Write-Line ("**Generated:** $($now.ToString('yyyy-MM-dd HH:mm')) UTC &nbsp;·&nbsp; **branch:** ``$shortRef`` &nbsp;·&nbsp; **head:** [``$(([string]$headCommit.sha).Substring(0,7))``]($($headCommit.html_url)) — $(([string]$headCommit.commit.message).Split("`n")[0])")
Write-Line ('')

# --- the two links the owner needs, first on the page
if ($script:degraded.Count -gt 0) {
    Write-Line ('> [!WARNING]')
    Write-Line ('> This page is incomplete: the GitHub API could not be read for ' + (($script:degraded | ForEach-Object { "**$_**" } ) -join ', ') + '. The rest of the page is current.')
    Write-Line ('')
}

Write-Line ('## Test the product now')
Write-Line ('')
$installer = $artifactRows | Where-Object { $_.Name -eq 'kandoo-hub-c87-setup-exe' }
$apk = $artifactRows | Where-Object { $_.Name -eq 'kandoo-app-c59-android-release-apk' }
foreach ($item in @($installer, $apk)) {
    if (-not $item) { continue }
    if ($item.Url) {
        $note = if ($item.Fresh) { 'fresh' } else { 'EXPIRING SOON — rebuild needed' }
        Write-Line ("- **$($item.Label)** — [download]($($item.Url)) ($($item.SizeMb) MB, from ``$($item.Sha)``, built $($item.Age); $note)")
        Write-Line ("  - source run: $($item.RunUrl) &nbsp;·&nbsp; artifact expires $($item.Expires.ToString('yyyy-MM-dd HH:mm')) UTC")
    }
    else {
        Write-Line ("- **$($item.Label)** — **not available.** No unexpired ``$($item.Name)`` artifact exists. The next green ``$shortRef`` run that touches the app or packaging produces one.")
    }
}
Write-Line ('')

# --- stale warning, only when true
$staleLanes = @($lanes | Where-Object { (-not $_.Green) -and (-not $_.Dormant) })
if ($staleLanes.Count -gt 0) {
    Write-Line ('> [!WARNING]')
    Write-Line ('> These workflows have **no successful run on this branch**: ' + (($staleLanes | ForEach-Object { "``$($_.Name)``" }) -join ', ') + '.')
    Write-Line ('')
}

Write-Line ('## Permanent download links')
Write-Line ('')
Write-Line ('These come from the `main-latest` release and do not expire. **Unsigned moving build**, not a')
Write-Line ('released version: each link names the commit it was built from.')
Write-Line ('')
$wantedAssets = @(
    @{ Name = 'Kandoo-Setup-x64.exe'; Label = 'Windows installer (setup.exe)' },
    @{ Name = 'kandoo-app-android-release.apk'; Label = 'Android APK (signed, pilot)' }
)
$anyAsset = $false
foreach ($wanted in $wantedAssets) {
    $asset = $latestAssets | Where-Object { $_.name -eq $wanted.Name } | Select-Object -First 1
    if ($asset) {
        $anyAsset = $true
        $mb = [math]::Round($asset.size / 1MB, 1)
        Write-Line ("- **$($wanted.Label)** - [download]($($asset.browser_download_url)) ($mb MB, uploaded $(([datetime]$asset.created_at).ToString('yyyy-MM-dd HH:mm')) UTC)")
    }
    else {
        Write-Line ("- **$($wanted.Label)** - not published yet; the next green ``$shortRef`` run that builds it creates the asset.")
    }
}
Write-Line ('')
if (-not $anyAsset) {
    Write-Line ('> [!NOTE]')
    Write-Line ('> The `main-latest` release is created by the first green `main` run that publishes an')
    Write-Line ('> asset. Until then the artifact links below are the fallback.')
    Write-Line ('')
}

Write-Line ('## CI lanes')
Write-Line ('')
Write-Line ('| Workflow | Latest run | Result | Last green | Green head |')
Write-Line ('|---|---|---|---|---|')
foreach ($lane in $lanes) {
    $latestCell = if ($lane.Latest) { "[#$($lane.Latest.run_number)]($($lane.Latest.html_url)) $(Format-Age -When ([datetime]$lane.Latest.created_at) -Now $now)" } else { '—' }
    $result = '—'
    if ($lane.Latest) {
        if ($lane.Latest.conclusion) { $result = $lane.Latest.conclusion } else { $result = "running ($($lane.Latest.status))" }
    }
    if ($result -eq 'success') { $result = '✅ success' }
    elseif ($result -eq 'failure') { $result = '❌ failure' }
    elseif ($result -eq 'cancelled') { $result = '⏹ cancelled' }
    if ($lane.Dormant) { $result = "$result · *dormant*" }

    if ($lane.Green) {
        $greenAge = Format-Age -When ([datetime]$lane.Green.created_at) -Now $now
        $greenSha = ([string]$lane.Green.head_sha).Substring(0,7)
        $greenCell = "[#$($lane.Green.run_number)]($($lane.Green.html_url)) $greenAge"
        $shaCell = "``$greenSha``"
    }
    else {
        $greenCell = '**never**'
        $shaCell = '—'
    }
    Write-Line ("| $($lane.Name) | $latestCell | $result | $greenCell | $shaCell |")
}
Write-Line ('')

Write-Line ('## Artifacts')
Write-Line ('')
Write-Line ('| Artifact | Size | Built | From | Expires | Link |')
Write-Line ('|---|---|---|---|---|---|')
foreach ($row in $artifactRows) {
    if ($row.Url) {
        Write-Line ("| $($row.Label) | $($row.SizeMb) MB | $($row.Age) | ``$($row.Sha)`` | $($row.Expires.ToString('yyyy-MM-dd')) | [download]($($row.Url)) |")
    }
    else {
        Write-Line ("| $($row.Label) | — | — | — | — | missing |")
    }
}
Write-Line ('')
Write-Line ('Artifacts expire 7 days after they are built, so a quiet week removes the download. The installer')
Write-Line ('and the APK are rebuilt by every merge to `main` that touches `src/Kandoo.App`, `packaging/` or')
Write-Line ('`scripts/`, so in normal operation these are hours old, not days.')
Write-Line ('')

Write-Line ('## Open pull requests')
Write-Line ('')
if ($openPrs.Count -eq 0) {
    Write-Line ('No open pull requests.')
}
else {
    Write-Line ('| PR | Title | Author | Opens | Age | Checks |')
    Write-Line ('|---|---|---|---|---|---|')
    foreach ($pr in $openPrs) {
        $age = Format-Age -When ([datetime]$pr.created_at) -Now $now
        $draft = if ($pr.draft) { ' *(draft)*' } else { '' }
        # A pipe inside a PR title would break the table, so escape it before interpolating.
        $safeTitle = $pr.title.Replace('|', '\|').Replace("`n", ' ')
        $state = if ([string]::IsNullOrWhiteSpace($pr.mergeable_state)) { 'computing' } else { $pr.mergeable_state }
        Write-Line ("| [#$($pr.number)]($($pr.html_url)) | $safeTitle$draft | @$($pr.user.login) | $(([datetime]$pr.created_at).ToString('yyyy-MM-dd HH:mm')) | $age | $state |")
    }
}
Write-Line ('')

Write-Line ('## Recent tags')
Write-Line ('')
if ($tags.Count -eq 0) { Write-Line ('No tags.') }
else {
    foreach ($tag in $tags) {
        # A lightweight tag still has commit.sha; a malformed entry must not break the page.
        $sha = [string]$tag.commit.sha
        $short = if ($sha.Length -ge 7) { $sha.Substring(0,7) } else { $sha }
        Write-Line ("- ``$($tag.name)`` — ``$short``")
    }
}
Write-Line ('')

Write-Line ('## What this page is')
Write-Line ('')
Write-Line ('Generated by [``scripts/New-StatusPage.ps1``](../scripts/New-StatusPage.ps1), committed by')
Write-Line ('[``.github/workflows/status.yml``](../.github/workflows/status.yml) after a `main` CI run finishes.')
Write-Line ('Per PM-33 this is the only status document: PR descriptions carry task-level detail, tags mark')
Write-Line ('finished tasks, and there are no per-task report files.')

$content = ($lines -join "`n") + "`n"

# ---------------------------------------------------------------- write or report unchanged
if (Test-Path -LiteralPath $OutputPath) {
    $existing = Get-Content -LiteralPath $OutputPath -Raw
    # The generation timestamp always differs, so compare everything after it: an unchanged page
    # must not produce an empty commit every single run.
    $normalise = { param($text) ($text -split "`n" | Where-Object { $_ -notmatch '^\*\*Generated:' }) -join "`n" }
    if ((& $normalise $existing) -eq (& $normalise $content)) {
        Write-Host 'STATUS_PAGE_UNCHANGED'
        # An explicit exit, not `return`: a top-level `return` in a script ends it with $LASTEXITCODE
        # unset, and the runner then treated an unchanged page as a failed step. That is also why
        # the failure was intermittent: it only happened when nothing but the timestamp changed.
        exit 0
    }
}

$directory = Split-Path -Parent $OutputPath
if ($directory -and -not (Test-Path -LiteralPath $directory)) {
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
}
$content | Out-File -FilePath $OutputPath -Encoding utf8 -NoNewline
Write-Host "STATUS_PAGE_WRITTEN $OutputPath"
# Explicit, for the same reason: the last expression must not decide the exit code.
Write-Host "STATUS_PAGE_LANES $($lanes.Count) PRS $($openPrs.Count) ARTIFACTS_PRESENT $(@($artifactRows | Where-Object Url).Count)/$($artifactRows.Count)"
exit 0
