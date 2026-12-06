# C-SIGN (2026-12-03): Authenticode-sign the Inno Setup installer output.
#
# WHY: the owner photographed the blue Windows 11 dialog "Windows protected your PC -
# Microsoft Defender SmartScreen ... Publisher: Unknown publisher" when launching the
# downloaded Kandoo-Setup-x64.exe (kando-test01 repo, tasavir/0.png). Root cause: CI ships
# a setup.exe with no Authenticode signature. No app-code change can fix that; it needs a
# code-signing certificate supplied as repository secrets. The full decision path lives in
# packaging/HubPilot/SIGNING.md.
#
# MODES (one CI step, the script branches):
#   1. WINDOWS_CODESIGN_PFX_BASE64 set:
#      decode the PFX into RUNNER_TEMP, sign with signtool (/fd SHA256, RFC-3161 timestamp),
#      verify the result, stamp KANDOO_SETUP_SIGNED=yes. Any failure exits non-zero so a
#      configured-but-broken signing setup fails loudly instead of shipping silently.
#   2. WINDOWS_CODESIGN_PFX_BASE64 empty (advisory):
#      record an explicit UNSIGNED section in the job summary, stamp KANDOO_SETUP_SIGNED=no,
#      exit 0. The run stays green but never lies about the signature: the release-note steps
#      of the same run read the stamp.
#
# SECURITY: the PFX is written only under RUNNER_TEMP, never inside the workspace, never
# logged, and is deleted in the finally block. The password is passed to signtool and never
# echoed. The private key must live ONLY as a GitHub secret - never in the repository.

param(
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [string]$PfxBase64 = $env:WINDOWS_CODESIGN_PFX_BASE64,
    [string]$PfxPassword = $env:WINDOWS_CODESIGN_PFX_PASSWORD,
    [string]$TimestampUrl = $env:WINDOWS_CODESIGN_TIMESTAMP_URL
)

$ErrorActionPreference = 'Stop'

if (-not $TimestampUrl) { $TimestampUrl = 'http://timestamp.digicert.com' }

function Add-CiSummary {
    param([string[]]$Lines)
    if ($env:GITHUB_STEP_SUMMARY) {
        $Lines | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Encoding utf8
    }
}

function Set-SignatureStamp {
    param([string]$Value)
    # Later steps of the same run (release notes) read this stamp, so both modes must set it.
    "KANDOO_SETUP_SIGNED=$Value" | Out-File -FilePath $env:GITHUB_ENV -Append -Encoding utf8
}

if ([string]::IsNullOrWhiteSpace($PfxBase64)) {
    Set-SignatureStamp -Value 'no'
    Add-CiSummary -Lines @(
        '## Installer signature status: UNSIGNED (C-SIGN)',
        '',
        'Kandoo-Setup-x64.exe was built without a code-signing certificate, so Windows shows the blue',
        'SmartScreen dialog ("Windows protected your PC", "Publisher: Unknown publisher") when the',
        'browser-downloaded file is launched. This is a distribution-trust issue, not an app bug.',
        '',
        '| Question | Answer |',
        '| --- | --- |',
        '| Run it right now | SmartScreen: "Run anyway", or right-click the exe, Properties, "Unblock" |',
        '| Remove the blue dialog for good | buy an OV/EV code-signing certificate, then set the repo secrets WINDOWS_CODESIGN_PFX_BASE64 and WINDOWS_CODESIGN_PFX_PASSWORD |',
        '| Where is the how-to | packaging/HubPilot/SIGNING.md |'
    )
    Write-Host '::warning::INSTALLER_UNSIGNED no code-signing PFX secret is configured; Windows SmartScreen will warn on the downloaded installer (remedy: packaging/HubPilot/SIGNING.md)'
    Write-Host 'C-SIGN_MODE=advisory'
    exit 0
}

if (-not (Test-Path -LiteralPath $SetupPath -PathType Leaf)) { throw "MISSING installer to sign: $SetupPath" }

$pfxPath = Join-Path $env:RUNNER_TEMP ('kandoo-codesign-' + [guid]::NewGuid().ToString('N') + '.pfx')
try {
    [IO.File]::WriteAllBytes($pfxPath, [Convert]::FromBase64String(($PfxBase64 -replace '\s', '')))

    # windows-latest images carry the Windows SDK; take the newest x64 signtool available.
    $kitRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $tool = Get-ChildItem -Path $kitRoot -Recurse -Filter 'signtool.exe' -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1
    if (-not $tool) { throw "signtool.exe not found under $kitRoot" }
    Write-Host "C-SIGN_TOOL=$($tool.FullName)"

    & $tool sign /fd SHA256 /td SHA256 /tr $TimestampUrl /f $pfxPath /p $PfxPassword $SetupPath
    if ($LASTEXITCODE -ne 0) { throw "signtool sign failed (exit $LASTEXITCODE)" }

    $signature = Get-AuthenticodeSignature -LiteralPath $SetupPath
    $signer = if ($signature.SignerCertificate) { $signature.SignerCertificate.Subject } else { '<none>' }
    $timestamper = if ($signature.TimeStamperCertificate) { $signature.TimeStamperCertificate.Subject } else { '<none>' }
    Write-Host "C-SIGN_STATUS=$($signature.Status)"
    Write-Host "C-SIGN_SIGNER=$signer"
    Write-Host "C-SIGN_TIMESTAMP_SUBJECT=$timestamper"

    & $tool verify /pa /all $SetupPath
    if ($LASTEXITCODE -ne 0) { throw 'signtool verify rejected the signed installer' }

    $hash = (Get-FileHash -LiteralPath $SetupPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $size = (Get-Item -LiteralPath $SetupPath).Length
    Set-SignatureStamp -Value 'yes'
    Add-CiSummary -Lines @(
        '## Installer signature status: SIGNED (C-SIGN)',
        '',
        "- Signer: ``$signer``",
        "- Timestamp server: ``$TimestampUrl``",
        "- Tool: ``$($tool.FullName)``",
        "- SHA256: ``$hash`` ($size bytes)",
        '',
        'signtool verify /pa /all passed.'
    )
    Write-Host "::notice::INSTALLER_SIGNED signer=$signer"
    Write-Host "C-SIGN_SHA256=$hash"
    exit 0
}
finally {
    if (Test-Path -LiteralPath $pfxPath) { Remove-Item -LiteralPath $pfxPath -Force }
}
