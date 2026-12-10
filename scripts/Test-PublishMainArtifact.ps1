<#
Self-contained loopback HTTP smoke test for scripts/Publish-MainArtifact.ps1 and
scripts/New-StatusPage.ps1. Exercises release creation, concurrent 422 create-race recovery,
multi-asset note preservation, same-name asset replacement, 403 error annotation, and 404
main-latest status rendering without touching GitHub.
#>
$ErrorActionPreference = 'Stop'

$publishScript = Join-Path $PSScriptRoot 'Publish-MainArtifact.ps1'
$statusScript = Join-Path $PSScriptRoot 'New-StatusPage.ps1'
$pwshExe = (Get-Process -Id $PID).Path

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("kandoo-pubtest-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null

function Send-JsonResponse {
    param(
        [System.Net.HttpListenerResponse]$Response,
        [int]$StatusCode,
        [object]$Body
    )
    $Response.StatusCode = $StatusCode
    if ($StatusCode -ne 204) {
        $json = if ($Body -is [string]) { $Body } else { $Body | ConvertTo-Json -Depth 10 -Compress }
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($json)
        $Response.ContentType = 'application/json; charset=utf-8'
        $Response.ContentLength64 = $bytes.Length
        $Response.OutputStream.Write($bytes, 0, $bytes.Length)
    }
    $Response.Close()
}

function Invoke-PwshUnderMockServer {
    param(
        [scriptblock]$BuildArgumentList,
        [hashtable]$Environment,
        [scriptblock]$Handler
    )
    $tcp = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
    $tcp.Start()
    $port = ([System.Net.IPEndPoint]$tcp.LocalEndpoint).Port
    $tcp.Stop()

    $baseUrl = "http://127.0.0.1:$port"
    $listener = [System.Net.HttpListener]::new()
    $listener.Prefixes.Add("$baseUrl/")
    $listener.Start()

    try {
        [string[]]$argumentList = & $BuildArgumentList $baseUrl
        $psi = [System.Diagnostics.ProcessStartInfo]::new($pwshExe)
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        foreach ($arg in $argumentList) { $null = $psi.ArgumentList.Add($arg) }
        foreach ($key in $Environment.Keys) { $psi.Environment[$key] = [string]$Environment[$key] }

        $proc = [System.Diagnostics.Process]::Start($psi)
        $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
        $stderrTask = $proc.StandardError.ReadToEndAsync()

        $deadline = [datetime]::UtcNow.AddSeconds(45)
        $pending = $listener.GetContextAsync()
        while (-not $proc.HasExited) {
            if ([datetime]::UtcNow -gt $deadline) {
                try { $proc.Kill($true) } catch { }
                throw 'Mock HTTP server timed out waiting for child pwsh process.'
            }
            if ($pending.Wait(25)) {
                $ctx = $pending.Result
                & $Handler $ctx $baseUrl
                $pending = $listener.GetContextAsync()
            }
        }
        $proc.WaitForExit()
        while ($pending.IsCompleted) {
            $ctx = $pending.Result
            & $Handler $ctx $baseUrl
            $pending = $listener.GetContextAsync()
        }

        return [pscustomobject]@{
            ExitCode = $proc.ExitCode
            StdOut   = $stdoutTask.GetAwaiter().GetResult()
            StdErr   = $stderrTask.GetAwaiter().GetResult()
        }
    }
    finally {
        if ($listener.IsListening) { $listener.Stop() }
        $listener.Close()
    }
}

try {
    # ---------------------------------------------------------------- Test 1: create + upload
    $setupFile = Join-Path $tempDir 'Kandoo-Setup-x64.exe'
    [System.IO.File]::WriteAllBytes($setupFile, [System.Text.Encoding]::ASCII.GetBytes('MZ-SYNTHETIC-INSTALLER'))

    $state1 = @{ Created = $false; Uploaded = 0L; TagMovedTo = '' }
    $res1 = Invoke-PwshUnderMockServer `
        -BuildArgumentList { param($u) @('-NoProfile', '-NonInteractive', '-File', $publishScript, '-Tag', 'main-latest', '-AssetPath', $setupFile, '-AssetName', 'Kandoo-Setup-x64.exe', '-Notes', 'Kandoo installer built from main at 1111111.', '-ApiBaseUrl', $u) } `
        -Environment @{ GITHUB_TOKEN = 'test-token'; GITHUB_REPOSITORY = 'majid-ghanbari-dost/Kandoo'; GITHUB_SHA = '1111111222222333333444444555555666666777' } `
        -Handler {
            param($ctx, $baseUrl)
            $req = $ctx.Request
            $res = $ctx.Response
            $path = $req.Url.AbsolutePath
            if ($req.HttpMethod -eq 'GET' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/releases/tags/main-latest') {
                if (-not $state1.Created) {
                    Send-JsonResponse -Response $res -StatusCode 404 -Body @{ message = 'Not Found' }
                }
                else {
                    Send-JsonResponse -Response $res -StatusCode 200 -Body @{
                        id         = 101
                        upload_url = "$baseUrl/upload/101{?name,label}"
                        body       = 'created'
                        assets     = @()
                    }
                }
            }
            elseif ($req.HttpMethod -eq 'POST' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/releases') {
                $state1.Created = $true
                Send-JsonResponse -Response $res -StatusCode 201 -Body @{
                    id         = 101
                    upload_url = "$baseUrl/upload/101{?name,label}"
                    body       = 'created'
                    assets     = @()
                }
            }
            elseif ($req.HttpMethod -eq 'POST' -and $path -eq '/upload/101') {
                $ms = [System.IO.MemoryStream]::new()
                $req.InputStream.CopyTo($ms)
                $state1.Uploaded = $ms.Length
                Send-JsonResponse -Response $res -StatusCode 201 -Body @{
                    id                   = 1
                    name                 = 'Kandoo-Setup-x64.exe'
                    size                 = $ms.Length
                    browser_download_url = "$baseUrl/download/main-latest/Kandoo-Setup-x64.exe"
                }
            }
            elseif ($req.HttpMethod -eq 'PATCH' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/git/refs/tags/main-latest') {
                $reader = [System.IO.StreamReader]::new($req.InputStream, [System.Text.Encoding]::UTF8)
                $patchObj = $reader.ReadToEnd() | ConvertFrom-Json
                $state1.TagMovedTo = [string]$patchObj.sha
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{ object = @{ sha = [string]$patchObj.sha; type = 'commit' } }
            }
            else {
                Send-JsonResponse -Response $res -StatusCode 500 -Body @{ error = "unexpected $($req.HttpMethod) $path" }
            }
        }

    if ($res1.ExitCode -ne 0) { throw "Test 1 failed (exit $($res1.ExitCode)):`n$($res1.StdOut)`n$($res1.StdErr)" }
    if ($res1.StdOut -notmatch 'PUBLISH_OK http://127\.0\.0\.1:\d+/download/main-latest/Kandoo-Setup-x64\.exe') {
        throw "Test 1 missing PUBLISH_OK:`n$($res1.StdOut)"
    }
    if ($state1.Uploaded -ne 22) { throw "Test 1 uploaded byte mismatch: $($state1.Uploaded)" }
    if ($state1.TagMovedTo -ne '1111111222222333333444444555555666666777') {
        throw "Test 1 tag ref not moved to GITHUB_SHA, got: '$($state1.TagMovedTo)'"
    }
    if (-not $res1.StdOut.Contains('PUBLISH_TAG_MOVED')) { throw "Test 1 missing PUBLISH_TAG_MOVED:`n$($res1.StdOut)" }
    Write-Host 'TEST1_PASS create-and-upload-and-tag-move'

    # ---------------------------------------------------------------- Test 2: 422 create race + preserve other asset note + replace own asset
    $apkFile = Join-Path $tempDir 'kandoo-app-c59-android-release.apk'
    [System.IO.File]::WriteAllBytes($apkFile, [System.Text.Encoding]::ASCII.GetBytes('PK-SYNTHETIC-APK'))

    $state2 = @{ GetCount = 0; DeletedIds = [System.Collections.Generic.List[int]]::new(); PatchedBody = ''; UploadedSize = 0L; TagRefCreated = '' }
    $res2 = Invoke-PwshUnderMockServer `
        -BuildArgumentList { param($u) @('-NoProfile', '-NonInteractive', '-File', $publishScript, '-Tag', 'main-latest', '-AssetPath', $apkFile, '-AssetName', 'kandoo-app-android-release.apk', '-Notes', 'Kandoo Android build from main at abcdef1.', '-ApiBaseUrl', $u) } `
        -Environment @{ GITHUB_TOKEN = 'test-token'; GITHUB_REPOSITORY = 'majid-ghanbari-dost/Kandoo'; GITHUB_SHA = 'abcdef1234567890abcdef1234567890abcdef12' } `
        -Handler {
            param($ctx, $baseUrl)
            $req = $ctx.Request
            $res = $ctx.Response
            $path = $req.Url.AbsolutePath
            if ($req.HttpMethod -eq 'GET' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/releases/tags/main-latest') {
                $state2.GetCount++
                if ($state2.GetCount -eq 1) {
                    Send-JsonResponse -Response $res -StatusCode 404 -Body @{ message = 'Not Found' }
                }
                else {
                    Send-JsonResponse -Response $res -StatusCode 200 -Body @{
                        id         = 101
                        upload_url = "$baseUrl/upload/101{?name,label}"
                        body       = "Kandoo — latest main build`n`n- **Kandoo-Setup-x64.exe**: Kandoo installer built from main at 1111111."
                        assets     = @(
                            @{ id = 1; name = 'Kandoo-Setup-x64.exe' },
                            @{ id = 2; name = 'kandoo-app-android-release.apk' }
                        )
                    }
                }
            }
            elseif ($req.HttpMethod -eq 'POST' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/releases') {
                Send-JsonResponse -Response $res -StatusCode 422 -Body @{ message = 'Validation Failed'; errors = @(@{ code = 'already_exists' }) }
            }
            elseif ($req.HttpMethod -eq 'PATCH' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/releases/101') {
                $reader = [System.IO.StreamReader]::new($req.InputStream, [System.Text.Encoding]::UTF8)
                $patchObj = $reader.ReadToEnd() | ConvertFrom-Json
                $state2.PatchedBody = [string]$patchObj.body
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{
                    id         = 101
                    upload_url = "$baseUrl/upload/101{?name,label}"
                    body       = $patchObj.body
                    assets     = @(
                        @{ id = 1; name = 'Kandoo-Setup-x64.exe' },
                        @{ id = 2; name = 'kandoo-app-android-release.apk' }
                    )
                }
            }
            elseif ($req.HttpMethod -eq 'DELETE' -and $path -match '^/repos/majid-ghanbari-dost/Kandoo/releases/assets/(\d+)$') {
                $state2.DeletedIds.Add([int]$Matches[1])
                Send-JsonResponse -Response $res -StatusCode 204 -Body ''
            }
            elseif ($req.HttpMethod -eq 'POST' -and $path -eq '/upload/101') {
                $ms = [System.IO.MemoryStream]::new()
                $req.InputStream.CopyTo($ms)
                $state2.UploadedSize = $ms.Length
                Send-JsonResponse -Response $res -StatusCode 201 -Body @{
                    id                   = 3
                    name                 = 'kandoo-app-android-release.apk'
                    size                 = $ms.Length
                    browser_download_url = "$baseUrl/download/main-latest/kandoo-app-android-release.apk"
                }
            }
            elseif ($req.HttpMethod -eq 'PATCH' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/git/refs/tags/main-latest') {
                # Ref never existed or was cleaned up: the publisher must fall back to creating it.
                Send-JsonResponse -Response $res -StatusCode 404 -Body @{ message = 'Not Found' }
            }
            elseif ($req.HttpMethod -eq 'POST' -and $path -eq '/repos/majid-ghanbari-dost/Kandoo/git/refs') {
                $reader = [System.IO.StreamReader]::new($req.InputStream, [System.Text.Encoding]::UTF8)
                $createObj = $reader.ReadToEnd() | ConvertFrom-Json
                $state2.TagRefCreated = [string]$createObj.sha
                Send-JsonResponse -Response $res -StatusCode 201 -Body @{ object = @{ sha = [string]$createObj.sha; type = 'commit' } }
            }
            else {
                Send-JsonResponse -Response $res -StatusCode 500 -Body @{ error = "unexpected $($req.HttpMethod) $path" }
            }
        }

    if ($res2.ExitCode -ne 0) { throw "Test 2 failed (exit $($res2.ExitCode)):`n$($res2.StdOut)`n$($res2.StdErr)" }
    if ($state2.DeletedIds.Count -ne 1 -or $state2.DeletedIds[0] -ne 2) {
        throw "Test 2 expected only asset 2 deleted, got: $($state2.DeletedIds -join ',')"
    }
    if (-not $state2.PatchedBody.Contains('- **Kandoo-Setup-x64.exe**:') -or -not $state2.PatchedBody.Contains('- **kandoo-app-android-release.apk**:')) {
        throw "Test 2 release body did not preserve both asset lines: $($state2.PatchedBody)"
    }
    # Each asset must keep its OWN provenance. Both workflows publish to this one release, so if a
    # note ever escapes its bullet the other asset's commit is lost on the next publish: the owner
    # could no longer tell which commit the installer he is testing came from.
    if (-not $state2.PatchedBody.Contains('Kandoo installer built from main at 1111111')) {
        throw "Test 2 lost the installer's own provenance line: $($state2.PatchedBody)"
    }
    $bodyLines = @($state2.PatchedBody -split "`r?`n" | Where-Object { $_ -match '^- \*\*' })
    if ($bodyLines.Count -ne 2) {
        throw "Test 2 expected exactly one line per asset, got $($bodyLines.Count): $($state2.PatchedBody)"
    }
    foreach ($bodyLine in $bodyLines) {
        if (($bodyLine -split '(?<=\*\*): ').Count -ne 2) {
            throw "Test 2 asset line is not a single entry: $bodyLine"
        }
    }
    if ($state2.UploadedSize -ne 16) { throw "Test 2 uploaded byte mismatch: $($state2.UploadedSize)" }
    if ($state2.TagRefCreated -ne 'abcdef1234567890abcdef1234567890abcdef12') {
        throw "Test 2 tag ref create-fallback did not POST GITHUB_SHA, got: '$($state2.TagRefCreated)'"
    }
    if (-not $res2.StdOut.Contains('PUBLISH_TAG_MOVED')) { throw "Test 2 missing PUBLISH_TAG_MOVED:`n$($res2.StdOut)" }
    Write-Host 'TEST2_PASS race-recovery-and-body-merge-and-tag-create-fallback'

    # ---------------------------------------------------------------- Test 3: 403 emits ::error:: annotation
    $res3 = Invoke-PwshUnderMockServer `
        -BuildArgumentList { param($u) @('-NoProfile', '-NonInteractive', '-File', $publishScript, '-Tag', 'main-latest', '-AssetPath', $setupFile, '-AssetName', 'Kandoo-Setup-x64.exe', '-ApiBaseUrl', $u) } `
        -Environment @{ GITHUB_TOKEN = 'test-token'; GITHUB_REPOSITORY = 'majid-ghanbari-dost/Kandoo'; GITHUB_SHA = '1111111222222333333444444555555666666777' } `
        -Handler {
            param($ctx, $baseUrl)
            $req = $ctx.Request
            $res = $ctx.Response
            if ($req.HttpMethod -eq 'GET') {
                Send-JsonResponse -Response $res -StatusCode 404 -Body @{ message = 'Not Found' }
            }
            else {
                Send-JsonResponse -Response $res -StatusCode 403 -Body @{ message = 'Resource not accessible by integration' }
            }
        }

    if ($res3.ExitCode -eq 0) { throw 'Test 3 expected non-zero exit on 403' }
    if (-not $res3.StdOut.Contains('::error::PUBLISH_MAIN_ARTIFACT_FAILED') -or -not $res3.StdOut.Contains('status=403')) {
        throw "Test 3 missing ::error:: status=403 annotation:`n$($res3.StdOut)"
    }
    Write-Host 'TEST3_PASS error-annotation-on-403'

    # ---------------------------------------------------------------- Test 4: New-StatusPage handles 404 main-latest cleanly
    $statusOut = Join-Path $tempDir 'STATUS.md'
    $res4 = Invoke-PwshUnderMockServer `
        -BuildArgumentList { param($u) @('-NoProfile', '-NonInteractive', '-File', $statusScript, '-Repository', 'majid-ghanbari-dost/Kandoo', '-Ref', 'main', '-OutputPath', $statusOut, '-ApiBaseUrl', $u) } `
        -Environment @{ GITHUB_TOKEN = 'test-token'; GITHUB_REPOSITORY = 'majid-ghanbari-dost/Kandoo' } `
        -Handler {
            param($ctx, $baseUrl)
            $path = $ctx.Request.Url.AbsolutePath
            $res = $ctx.Response
            if ($path -eq '/repos/majid-ghanbari-dost/Kandoo/actions/workflows') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{ workflows = @() }
            }
            elseif ($path -eq '/repos/majid-ghanbari-dost/Kandoo/actions/artifacts') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{ artifacts = @() }
            }
            elseif ($path -eq '/repos/majid-ghanbari-dost/Kandoo/pulls') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body '[]'
            }
            elseif ($path -eq '/repos/majid-ghanbari-dost/Kandoo/tags') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body '[]'
            }
            elseif ($path -eq '/repos/majid-ghanbari-dost/Kandoo/commits/main') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{
                    sha      = 'abcdef1234567890'
                    html_url = 'https://github.com/majid-ghanbari-dost/Kandoo/commit/abcdef1'
                    commit   = @{ message = 'test head' }
                }
            }
            else {
                Send-JsonResponse -Response $res -StatusCode 404 -Body @{ message = 'Not Found' }
            }
        }

    if ($res4.ExitCode -ne 0) { throw "Test 4 failed (exit $($res4.ExitCode)):`n$($res4.StdOut)`n$($res4.StdErr)" }
    $rendered = Get-Content -LiteralPath $statusOut -Raw
    if ($rendered.Contains('This page is incomplete')) {
        throw "Test 4 unexpected incomplete warning when main-latest is 404:`n$rendered"
    }
    if (-not $rendered.Contains('> [!NOTE]')) {
        throw "Test 4 missing main-latest note:`n$rendered"
    }
    Write-Host 'TEST4_PASS status-page-404-clean'

    # ---------------------------------------------------------------- Test 5: -Rehearse performs read-only check without any write
    $state5 = @{ WriteAttempted = $false }
    $res5 = Invoke-PwshUnderMockServer `
        -BuildArgumentList { param($u) @('-NoProfile', '-NonInteractive', '-File', $publishScript, '-Tag', 'main-latest', '-AssetPath', $setupFile, '-AssetName', 'Kandoo-Setup-x64.exe', '-Notes', 'Kandoo installer built from branch.', '-ApiBaseUrl', $u, '-Rehearse') } `
        -Environment @{ GITHUB_TOKEN = 'test-token'; GITHUB_REPOSITORY = 'majid-ghanbari-dost/Kandoo'; GITHUB_SHA = '1111111222222333333444444555555666666777' } `
        -Handler {
            param($ctx, $baseUrl)
            $req = $ctx.Request
            $res = $ctx.Response
            if ($req.HttpMethod -eq 'GET' -and $req.Url.AbsolutePath -eq '/repos/majid-ghanbari-dost/Kandoo/releases/tags/main-latest') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{
                    id         = 101
                    upload_url = "$baseUrl/upload/101{?name,label}"
                    body       = "Kandoo — latest main build`n`n- **kandoo-app-android-release.apk**: APK note."
                    assets     = @(@{ id = 2; name = 'kandoo-app-android-release.apk' })
                }
            }
            elseif ($req.HttpMethod -eq 'GET' -and $req.Url.AbsolutePath -eq '/repos/majid-ghanbari-dost/Kandoo/git/refs/tags/main-latest') {
                Send-JsonResponse -Response $res -StatusCode 200 -Body @{ object = @{ sha = '8ac4217000000000000000000000000000000000'; type = 'commit' } }
            }
            else {
                $state5.WriteAttempted = $true
                Send-JsonResponse -Response $res -StatusCode 500 -Body @{ error = "rehearse must not issue $($req.HttpMethod)" }
            }
        }

    if ($res5.ExitCode -ne 0) { throw "Test 5 failed (exit $($res5.ExitCode)):`n$($res5.StdOut)`n$($res5.StdErr)" }
    if ($state5.WriteAttempted) { throw 'Test 5 rehearsal issued a non-GET request' }
    if (-not $res5.StdOut.Contains('PUBLISH_REHEARSAL_OK')) { throw "Test 5 missing PUBLISH_REHEARSAL_OK:`n$($res5.StdOut)" }
    if (-not $res5.StdOut.Contains('PUBLISH_REHEARSAL_BODY_LINES 2')) { throw "Test 5 expected 2 merged body lines:`n$($res5.StdOut)" }
    if (-not $res5.StdOut.Contains("PUBLISH_REHEARSAL_TAG would move tag ref 'main-latest' from 8ac4217000000000000000000000000000000000 to 1111111222222333333444444555555666666777")) {
        throw "Test 5 missing PUBLISH_REHEARSAL_TAG move probe:`n$($res5.StdOut)"
    }
    Write-Host 'TEST5_PASS rehearse-read-only'
}
catch {
    Write-Host "::error::TEST_PUBLISH_MAIN_ARTIFACT_FAILED $(($_.Exception.Message -replace "[`r`n]+", ' '))"
    throw
}
finally {
    if (Test-Path -LiteralPath $tempDir) { Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue }
}
