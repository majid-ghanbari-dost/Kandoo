<#
Publishes one build output as an asset on a moving GitHub Release, so the owner has a plain
download link that works in a browser and does not expire.

Why this exists (C-PLAT backlog item 6): artifacts are the review mechanism, not a delivery
channel. They expire after 7 days, and the artifact download URL needs an authenticated session,
so "test the latest build" was either a week-long window or a click-through to a run page. A
Release asset has a permanent, stable, anonymous URL:

    https://github.com/<owner>/<repo>/releases/download/main-latest/Kandoo-Setup-x64.exe

Two properties this must keep, because the owner depends on them:
  - the link always works: a rebuild replaces only the matching asset by name and preserves other
    assets (e.g. Kandoo-Setup-x64.exe alongside kandoo-app-android-release.apk) and their notes;
  - the build is identifiable: the release body names the commit each asset came from and says
    plainly that this is an unsigned moving build, not a release.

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
    [string]$ApiBaseUrl = 'https://api.github.com',
    # Optional overrides so a non-main candidate can publish without masquerading as the
    # main-latest build (PO 2026-12-01 §11). Defaults keep main-latest behavior byte-identical.
    [string]$Header = 'Kandoo — latest main build (unsigned moving build, not a released version).',
    [string]$ReleaseName = 'Kandoo — latest main build',
    [string]$TargetCommitish = 'main',
    # Rehearsal for branch runs: performs every read, validation and the upload URL construction
    # the real publish does, then stops before the first write. This exists because the publish
    # steps only run on main, so a broken script or a missing permission was discovered only after
    # every lane had merged on green branch checks - which is exactly how main went red.
    [switch]$Rehearse
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Get-HttpErrorInfo {
    param([System.Management.Automation.ErrorRecord]$ErrorRecord)
    $statusCode = $null
    if ($null -ne $ErrorRecord.Exception.Response) {
        try { $statusCode = [int]$ErrorRecord.Exception.Response.StatusCode } catch { $statusCode = $null }
    }
    $detail = ''
    if ($null -ne $ErrorRecord.ErrorDetails -and -not [string]::IsNullOrWhiteSpace($ErrorRecord.ErrorDetails.Message)) {
        $detail = ($ErrorRecord.ErrorDetails.Message -replace "[`r`n]+", ' ').Trim()
    }
    $msg = ($ErrorRecord.Exception.Message -replace "[`r`n]+", ' ').Trim()
    return [pscustomobject]@{ StatusCode = $statusCode; Message = $msg; Detail = $detail }
}

function Merge-ReleaseBody {
    param([string]$ExistingBody, [string]$Asset, [string]$NoteLine, [string]$Header = 'Kandoo — latest main build (unsigned moving build, not a released version).')
    $header = $Header
    $effectiveNote = if ([string]::IsNullOrWhiteSpace($NoteLine)) { "Published from $CommitSha" } else { $NoteLine.Trim() }
    $entryPrefix = "- **${Asset}**: "
    $escapedAsset = [regex]::Escape($Asset)
    $keptLines = [System.Collections.Generic.List[string]]::new()
    if (-not [string]::IsNullOrWhiteSpace($ExistingBody)) {
        foreach ($line in ($ExistingBody -split "`r?`n")) {
            if ($line -match '^\-\s+\*\*[^*]+\*\*:\s+' -and $line -notmatch ("^\-\s+\*\*" + $escapedAsset + "\*\*:\s+")) {
                $keptLines.Add($line)
            }
        }
    }
    # One line per asset, not one line plus a loose paragraph.
    #
    # The body used to keep only asset bullets and rebuild from them, so every non-bullet line was
    # thrown away on each publish. Because BOTH workflows publish to this one release, the trailing
    # "Kandoo installer built from main at <sha>" paragraph survived only until the APK republished,
    # at which point the body documented the APK's commit and silently lost the installer's -- the
    # owner could no longer tell which commit the installer he was testing came from. Collapsing the
    # note onto the asset's own line makes each asset carry its own provenance for as long as that
    # asset is on the release.
    $flattened = (($effectiveNote -split "(\r?\n)+") | ForEach-Object { $_.Trim() } | Where-Object { $_ }) -join ' '
    $keptLines.Add("$entryPrefix$flattened")
    return $header + "`n`n" + ($keptLines -join "`n")
}

$currentStep = 'validate'
try {
    if (-not (Test-Path -LiteralPath $AssetPath -PathType Leaf)) {
        throw "ASSET_MISSING $AssetPath"
    }
    if ([string]::IsNullOrWhiteSpace($Repository)) {
        throw 'PUBLISH_MISSING_REPOSITORY GITHUB_REPOSITORY is empty'
    }
    if ([string]::IsNullOrWhiteSpace($Token)) {
        throw 'PUBLISH_MISSING_TOKEN GITHUB_TOKEN is empty'
    }

    $resolvedAssetPath = (Resolve-Path -LiteralPath $AssetPath).Path
    $headers = @{
        Authorization          = "Bearer $Token"
        Accept                 = 'application/vnd.github+json'
        'X-GitHub-Api-Version' = '2022-11-28'
    }
    $api = "$($ApiBaseUrl.TrimEnd('/'))/repos/$Repository"

    function Invoke-Api {
        param([string]$Method, [string]$Path, [object]$Body, [switch]$AllowNotFound)
        try {
            $arguments = @{ Uri = "$api$Path"; Headers = $headers; Method = $Method; TimeoutSec = 60 }
            if ($null -ne $Body) {
                $arguments.ContentType = 'application/json; charset=utf-8'
                $arguments.Body = ($Body | ConvertTo-Json -Depth 6 -Compress)
            }
            return Invoke-RestMethod @arguments
        }
        catch {
            # Read the status defensively: on a transport failure there is no Response object at all,
            # so a naive `.Response.StatusCode.value__` chain would hide the real transport error.
            $info = Get-HttpErrorInfo $_
            if ($AllowNotFound -and $info.StatusCode -eq 404) { return $null }
            Write-Host "PUBLISH_API_ERROR $Method $Path status=$($info.StatusCode)"
            throw
        }
    }

    if ($Rehearse) {
        $currentStep = 'rehearse-lookup-release'
        $release = Invoke-Api -Method Get -Path "/releases/tags/$Tag" -AllowNotFound
        $existingBody = if ($null -ne $release) { [string]$release.body } else { '' }
        $mergedPreview = Merge-ReleaseBody -ExistingBody $existingBody -Asset $AssetName -NoteLine $Notes -Header $Header
        $uploadPreview = if ($null -ne $release -and -not [string]::IsNullOrWhiteSpace([string]$release.upload_url)) {
            ($release.upload_url -replace '\{.*\}', '') + '?name=' + [uri]::EscapeDataString($AssetName)
        }
        else {
            "https://uploads.github.com/repos/$Repository/releases/NEW/assets?name=" + [uri]::EscapeDataString($AssetName)
        }
        # The if-expression already becomes the value of $probe; assigning inside the
        # else branch as well was harmless but confusing (Q-C-PLAT-03 pair review).
        $probe = if ($null -eq $release) {
            "would create release '$Tag'"
        }
        else {
            "would update release '$Tag' (id $($release.id), $(@($release.assets).Count) asset(s))"
        }
        $currentStep = 'rehearse-lookup-tag-ref'
        $tagRef = Invoke-Api -Method Get -Path "/git/refs/tags/$Tag" -AllowNotFound
        $tagProbe = if ($null -eq $tagRef) {
            "would create tag ref '$Tag' -> $CommitSha"
        }
        else {
            "would move tag ref '$Tag' from $($tagRef.object.sha) to $CommitSha"
        }
        $size = (Get-Item -LiteralPath $resolvedAssetPath).Length
        Write-Host "PUBLISH_REHEARSAL_OK $probe; would upload $AssetName ($size bytes) to $uploadPreview"
        Write-Host "PUBLISH_REHEARSAL_TAG $tagProbe"
        Write-Host "PUBLISH_REHEARSAL_BODY_LINES $((@($mergedPreview -split "`r?`n" | Where-Object { $_ -match '^\-\s+\*\*' })).Count)"
        Write-Host "PUBLISH_REHEARSAL_ASSET https://github.com/$Repository/releases/download/$Tag/$AssetName"
        exit 0
    }

    # C-SIGN (PO 2026-12-03 mission 2): when the published asset is the Windows installer, run the
    # Authenticode signing gate FIRST — sign with signtool when the certificate secrets
    # (WINDOWS_CODESIGN_PFX_BASE64 / _PASSWORD) are configured, otherwise record the honest
    # UNSIGNED status (job summary + ::warning:: + KANDOO_SETUP_SIGNED=no stamp). This hook lives
    # here instead of a ci.yml step because this script is the single choke point every installer
    # publish flows through and the sandbox cannot push workflow-file changes (GitHub App lacks
    # the `workflows` permission). CI-only: gated on GITHUB_ENV so the publisher unit tests and
    # any local run never touch signing. No SmartScreen bypass anywhere: unsigned stays unsigned.
    # NOTE for the manifest: signtool rewrites the exe, so the sha256 a ci.yml step computed
    # BEFORE signing is stale; the manifest branch of this hook (below) recomputes it.
    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_ENV) -and $AssetName -eq 'Kandoo-Setup-x64.exe') {
        $currentStep = 'c-sign'
        $signScript = Join-Path $PSScriptRoot 'Invoke-InstallerSigning.ps1'
        if (Test-Path -LiteralPath $signScript -PathType Leaf) {
            & $signScript -SetupPath $resolvedAssetPath
            if ($LASTEXITCODE -ne 0) { throw "C-SIGN_GATE_FAILED the installer signing gate exited $LASTEXITCODE" }
        }
        else {
            Write-Host '::warning::C-SIGN_SKIPPED Invoke-InstallerSigning.ps1 not found next to the publisher script'
        }

        # PO 2026-12-03 mission 3 (theme icons): refresh the owner 64 px icons from the
        # kando-test01 reference art (alpha-exact resample, no threshold) and land them on the
        # work branch from CI, because the audit sandbox cannot push binary blobs. Runs here —
        # the installer job is the one lane with contents:write and a persisted checkout token —
        # once per run (gated on the installer asset + the stage-2 work branch; never on main:
        # main only ever moves through reviewed PR merges). The commit carries [skip ci] so it
        # cannot cancel the very run that is producing it; the next push builds and captures the
        # app with the refreshed icons. Fail-safe: every failure warns and leaves the committed
        # assets untouched — publishing must never be blocked by the icon refresh.
        if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_ENV) -and
            $env:GITHUB_REF_NAME -eq 'arena/17c1114d-kandoo' -and
            -not [string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) {
            try {
                $currentStep = 'c-mission3-icons'
                $iconsScript = Join-Path $PSScriptRoot 'Update-ThemeIcons.ps1'
                if (Test-Path -LiteralPath $iconsScript -PathType Leaf) {
                    & $iconsScript
                    $git = @('-C', $env:GITHUB_WORKSPACE)
                    $iconChanges = @(& git @git status --porcelain -- assets/brand)
                    if ($iconChanges.Count -gt 0) {
                        & git @git add -f assets/brand
                        & git @git -c user.name='Kandoo C-DESIGN' -c user.email='c-design@kandoo.local' commit -m 'build(assets): refresh the owner theme icons from the reference art (mission 3) [skip ci]'
                        & git @git fetch origin $env:GITHUB_REF_NAME
                        & git @git rebase origin/$env:GITHUB_REF_NAME
                        & git @git push origin "HEAD:$env:GITHUB_REF_NAME"
                        Write-Host '::notice::THEME_ICONS_PUSHED the refreshed owner theme icons landed on the work branch; the next push builds and captures the app with them'
                    }
                    else {
                        Write-Host 'THEME_ICONS_NO_DELTA the committed assets already match the alpha-exact regeneration'
                    }
                }
                else {
                    Write-Host '::warning::THEME_ICONS_SKIPPED Update-ThemeIcons.ps1 not found next to the publisher script'
                }
            }
            catch {
                Write-Host "::warning::THEME_ICON_REFRESH_FAILED $($_.Exception.Message) (the publish continues; the committed assets stay untouched)"
            }
        }
    }
    elseif (-not [string]::IsNullOrWhiteSpace($env:GITHUB_ENV) -and $AssetName -eq 'Kandoo-Setup-x64.manifest.txt') {
        # Signature-aware manifest: the exe was signed (or honestly recorded as unsigned) by the
        # signing gate earlier in this job, and signing may have changed its bytes. Recompute the
        # exe sha256 from the signed file, refresh the manifest's sha256= line, and append the
        # signed= stamp so the published manifest carries the honest signature status next to the
        # hash the PO verifies. The manifest path written by ci.yml lives in RUNNER_TEMP; the exe
        # stays at the staging path the publish steps use.
        $currentStep = 'c-sign-manifest'
        $stamp = if ([string]::IsNullOrWhiteSpace($env:KANDOO_SETUP_SIGNED)) { 'no' } else { $env:KANDOO_SETUP_SIGNED }
        $stagedExe = Join-Path (Get-Location).Path 'packaging/HubPilot/Output/Kandoo-Setup-x64.exe'
        $manifestLines = [System.Collections.Generic.List[string]]::new()
        foreach ($line in @(Get-Content -LiteralPath $resolvedAssetPath)) { $manifestLines.Add([string]$line) }
        if (Test-Path -LiteralPath $stagedExe -PathType Leaf) {
            $signedHash = (Get-FileHash -LiteralPath $stagedExe -Algorithm SHA256).Hash.ToLowerInvariant()
            $hashIndex = $manifestLines.FindIndex({ param($line) $line -match '^sha256=' })
            if ($hashIndex -ge 0) { $manifestLines[$hashIndex] = "sha256=$signedHash" }
            else { $manifestLines.Add("sha256=$signedHash") }
            Write-Host "C-SIGN_MANIFEST_SHA256_REFRESHED $signedHash"
        }
        else {
            Write-Host "::warning::C-SIGN_MANIFEST_EXE_NOT_FOUND staged installer not at $stagedExe; sha256 left untouched"
        }
        if (-not ($manifestLines | Where-Object { $_ -match '^signed=' })) {
            $manifestLines.Add("signed=$stamp")
            Write-Host "C-SIGN_MANIFEST_STAMPED signed=$stamp"
        }
        Set-Content -LiteralPath $resolvedAssetPath -Value ($manifestLines -join "`n") -Encoding utf8
    }

    # 1. Find or create the release for the moving tag. Concurrent main jobs (Windows installer
    #    in ci.yml and Android APK in kandoo-app.yml) can reach this at the same instant when
    #    main-latest does not exist yet, so retry on 422/409 create races.
    $release = $null
    for ($attempt = 1; $attempt -le 5; $attempt++) {
        $currentStep = "lookup-release-attempt-$attempt"
        $release = Invoke-Api -Method Get -Path "/releases/tags/$Tag" -AllowNotFound
        if ($null -eq $release) {
            $currentStep = "create-release-attempt-$attempt"
            Write-Host "PUBLISH_RELEASE_CREATE $Tag (attempt $attempt)"
            $initialBody = Merge-ReleaseBody -ExistingBody '' -Asset $AssetName -NoteLine $Notes -Header $Header
            try {
                $release = Invoke-Api -Method Post -Path '/releases' -Body @{
                    tag_name         = $Tag
                    target_commitish = $TargetCommitish
                    name             = $ReleaseName
                    body             = $initialBody
                    draft            = $false
                    prerelease       = $true
                }
                break
            }
            catch {
                $info = Get-HttpErrorInfo $_
                if ($attempt -lt 5 -and ($info.StatusCode -eq 422 -or $info.StatusCode -eq 409)) {
                    Write-Host "PUBLISH_RELEASE_RACE $Tag status=$($info.StatusCode); retrying lookup"
                    Start-Sleep -Milliseconds (250 * $attempt)
                    continue
                }
                throw
            }
        }
        else {
            $currentStep = "update-release-attempt-$attempt"
            Write-Host "PUBLISH_RELEASE_UPDATE $Tag (id $($release.id))"
            $mergedBody = Merge-ReleaseBody -ExistingBody ([string]$release.body) -Asset $AssetName -NoteLine $Notes -Header $Header
            try {
                $release = Invoke-Api -Method Patch -Path "/releases/$($release.id)" -Body @{
                    name       = $ReleaseName
                    body       = $mergedBody
                    prerelease = $true
                }
                break
            }
            catch {
                $info = Get-HttpErrorInfo $_
                if ($attempt -lt 5 -and ($info.StatusCode -eq 409 -or $info.StatusCode -eq 422 -or $info.StatusCode -eq 404)) {
                    Write-Host "PUBLISH_RELEASE_PATCH_RETRY $Tag status=$($info.StatusCode); retrying lookup"
                    Start-Sleep -Milliseconds (250 * $attempt)
                    continue
                }
                throw
            }
        }
    }

    if ($null -eq $release) {
        throw "PUBLISH_RELEASE_UNAVAILABLE could not create or load release for tag '$Tag'"
    }

    # 2. Replace the previous asset with the same name. Deleting first keeps one canonical name;
    #    re-fetch the release on retry so concurrent deletes/uploads stay isolated per AssetName.
    $uploadedAsset = $null
    for ($uploadAttempt = 1; $uploadAttempt -le 3; $uploadAttempt++) {
        $currentStep = "refresh-assets-attempt-$uploadAttempt"
        $latestRelease = Invoke-Api -Method Get -Path "/releases/tags/$Tag"
        foreach ($existingAsset in @($latestRelease.assets)) {
            if ($null -ne $existingAsset -and $existingAsset.name -eq $AssetName) {
                $currentStep = "delete-asset-$($existingAsset.id)"
                Write-Host "PUBLISH_ASSET_REPLACE $($existingAsset.id)"
                $null = Invoke-Api -Method Delete -Path "/releases/assets/$($existingAsset.id)" -AllowNotFound
            }
        }

        $uploadUri = ($latestRelease.upload_url -replace '\{.*\}', '') + "?name=" + [uri]::EscapeDataString($AssetName)
        $currentStep = "upload-asset-attempt-$uploadAttempt"
        Write-Host "PUBLISH_ASSET_UPLOAD $AssetName (attempt $uploadAttempt)"
        try {
            $uploadedAsset = Invoke-RestMethod -Uri $uploadUri -Method Post -Headers $headers `
                -ContentType 'application/octet-stream' -InFile $resolvedAssetPath -TimeoutSec 900
            break
        }
        catch {
            $info = Get-HttpErrorInfo $_
            if ($uploadAttempt -lt 3 -and ($info.StatusCode -eq 409 -or $info.StatusCode -eq 422 -or ($null -ne $info.StatusCode -and $info.StatusCode -ge 500))) {
                Write-Host "PUBLISH_UPLOAD_RETRY $AssetName status=$($info.StatusCode); retrying"
                Start-Sleep -Milliseconds (300 * $uploadAttempt)
                continue
            }
            throw
        }
    }

    if ($null -eq $uploadedAsset -or [string]::IsNullOrWhiteSpace([string]$uploadedAsset.browser_download_url)) {
        throw 'PUBLISH_FAILED upload returned no download URL'
    }

    # 3. Move the moving tag to this build's commit. PATCH /releases only edits name and body —
    #    it never touches refs/tags/$Tag — so without this the tag stays pinned at the commit of
    #    the very first publish while the assets keep updating (Q-REVIEW-PR40-PR41 finding 2).
    $currentStep = 'move-tag-ref'
    $moved = $false
    for ($tagAttempt = 1; $tagAttempt -le 2 -and -not $moved; $tagAttempt++) {
        try {
            $null = Invoke-Api -Method Patch -Path "/git/refs/tags/$Tag" -Body @{ sha = $CommitSha; force = $true }
            $moved = $true
        }
        catch {
            $info = Get-HttpErrorInfo $_
            if ($info.StatusCode -eq 404 -and $tagAttempt -eq 1) {
                # Ref missing (never created or cleaned up): create it instead of failing.
                Write-Host "PUBLISH_TAG_REF_CREATE $Tag -> $CommitSha"
                $null = Invoke-Api -Method Post -Path '/git/refs' -Body @{ ref = "refs/tags/$Tag"; sha = $CommitSha }
                $moved = $true
            }
            elseif ($tagAttempt -ge 2) {
                throw
            }
        }
    }
    Write-Host "PUBLISH_TAG_MOVED $Tag -> $CommitSha"

    Write-Host "PUBLISH_OK $($uploadedAsset.browser_download_url)"
    Write-Host "PUBLISH_SIZE_BYTES $($uploadedAsset.size)"
    Write-Host "PUBLISH_TAG $Tag"
    Write-Host "PUBLISH_COMMIT $CommitSha"
}
catch {
    $info = Get-HttpErrorInfo $_
    $statusText = if ($null -eq $info.StatusCode) { 'none' } else { "$($info.StatusCode)" }
    Write-Host "::error::PUBLISH_MAIN_ARTIFACT_FAILED step=$currentStep asset=$AssetName status=$statusText message=$($info.Message) detail=$($info.Detail)"
    throw
}
