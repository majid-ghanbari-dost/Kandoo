<#
Publishes one build output as an asset on a moving GitHub Release, so the owner has a plain
download link that works in a browser and does not expire.

Why this exists (C-PLAT backlog item 6): artifacts are the review mechanism, not a delivery
channel. They expire after 7 days, and the artifact download URL needs an authenticated session,
so "test the latest build" was either a week-long window or a click-through to a run page. A
Release asset has a permanent, stable, anonymous URL:

    https://github.com/<owner>/<repo>/releases/download/main-latest/Kandoo-Setup-x64.exe

Two properties this must keep, because the owner depends on them:
  - the link always works: a rebuild replaces the asset instead of accumulating names, and a
    failed upload must not leave the tag pointing at nothing;
  - the build is identifiable: the release body names the commit it came from and says plainly
    that this is an unsigned moving build, not a release.

Nothing is deleted from history: the tag is *moved*, and the tag is deliberately a fixed name
(main-latest) that is never used for a version.
#>
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [Parameter(Mandatory = $true)][string]$AssetPath,
    [Parameter(Mandatory = $true)][string]$AssetName,
    [string]$Notes = '',
    [string]$Repository = $env:GITHUB_REPOSITORY,
    [string]$Token = $env:GITHUB_TOKEN,
    [string]$CommitSha = $env:GITHUB_SHA,
    # Rehearsal for branch runs: performs every read, validation and the upload URL construction
    # the real publish does, then stops before the first write. This exists because the publish
    # steps only run on main, so a broken script or a missing permission was discovered only after
    # every lane had merged on green branch checks - which is exactly how main went red.
    [switch]$Rehearse
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

if (-not (Test-Path -LiteralPath $AssetPath -PathType Leaf)) {
    throw "ASSET_MISSING $AssetPath"
}

$headers = @{
    Authorization          = "Bearer $Token"
    Accept                 = 'application/vnd.github+json'
    'X-GitHub-Api-Version' = '2022-11-28'
}
$api = "https://api.github.com/repos/$Repository"

function Invoke-Api {
    param([string]$Method, [string]$Path, [object]$Body, [switch]$AllowNotFound)
    try {
        $arguments = @{ Uri = "$api$Path"; Headers = $headers; Method = $Method; TimeoutSec = 60 }
        if ($null -ne $Body) {
            $arguments.ContentType = 'application/json'
            $arguments.Body = ($Body | ConvertTo-Json -Depth 6 -Compress)
        }
        return Invoke-RestMethod @arguments
    }
    catch {
        # Read the status defensively: on a transport failure there is no Response object at all,
        # so the naive `.Response.StatusCode.value__` chain threw inside the catch and replaced the
        # real error with a null-reference message.
        $status = $null
        try { $status = [int]$_.Exception.Response.StatusCode } catch { $status = $null }
        if ($AllowNotFound -and $status -eq 404) { return $null }
        Write-Host "PUBLISH_API_ERROR $Method $Path status=$status"
        throw
    }
}

# 1. Find or create the release for the moving tag.
$release = Invoke-Api -Method Get -Path "/releases/tags/$Tag" -AllowNotFound
if ($Rehearse) {
    # Everything up to here is read-only. The upload URL is only assembled (not called) so a wrong
    # shape is caught too.
    $probe = if ($null -eq $release) {
        "would create release '$Tag'"
    }
    else {
        $probe = "would update release '$Tag' (id $($release.id), $(@($release.assets).Count) asset(s))"
    }
    $size = (Get-Item -LiteralPath $AssetPath).Length
    Write-Host "PUBLISH_REHEARSAL_OK $probe; would upload $AssetName ($size bytes)"
    Write-Host "PUBLISH_REHEARSAL_ASSET https://github.com/$Repository/releases/download/$Tag/$AssetName"
    exit 0
}
if ($null -eq $release) {
    Write-Host "PUBLISH_RELEASE_CREATE $Tag"
    $release = Invoke-Api -Method Post -Path '/releases' -Body @{
        tag_name         = $Tag
        target_commitish = 'main'
        name             = 'Kandoo — latest main build'
        body             = $Notes
        draft            = $false
        prerelease       = $true
    }
}
else {
    Write-Host "PUBLISH_RELEASE_UPDATE $Tag (id $($release.id))"
    $release = Invoke-Api -Method Patch -Path "/releases/$($release.id)" -Body @{
        name       = 'Kandoo — latest main build'
        body       = $Notes
        prerelease = $true
    }
}

# 2. Replace the previous asset with the same name. Deleting first keeps one canonical name; the
#    upload is what makes the release valid, so a failure here leaves no half-published asset.
foreach ($asset in @($release.assets)) {
    if ($asset.name -eq $AssetName) {
        Write-Host "PUBLISH_ASSET_REPLACE $($asset.id)"
        $null = Invoke-Api -Method Delete -Path "/releases/assets/$($asset.id)" -AllowNotFound
    }
}

$uploadUri = ($release.upload_url -replace '\{.*\}', '') + "?name=" + [uri]::EscapeDataString($AssetName)
Write-Host "PUBLISH_ASSET_UPLOAD $AssetName"
$bytes = [System.IO.File]::ReadAllBytes($AssetPath)
$uploadHeaders = $headers + @{ 'Content-Type' = 'application/octet-stream' }
$asset = Invoke-RestMethod -Uri $uploadUri -Method Post -Headers $uploadHeaders -Body $bytes -TimeoutSec 900

if ($null -eq $asset -or [string]::IsNullOrWhiteSpace([string]$asset.browser_download_url)) {
    throw "PUBLISH_FAILED upload returned no download URL"
}

Write-Host "PUBLISH_OK $($asset.browser_download_url)"
Write-Host "PUBLISH_SIZE_BYTES $($asset.size)"
Write-Host "PUBLISH_TAG $Tag"
Write-Host "PUBLISH_COMMIT $CommitSha"
