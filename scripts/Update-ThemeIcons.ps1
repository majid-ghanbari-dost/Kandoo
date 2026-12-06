# C-DESIGN mission 3 (PO 2026-12-03): refresh the owner theme icons from the reference art.
#
# WHY THIS SCRIPT EXISTS: the two 64 px assets committed in ce65f7c were generated with an
# alpha threshold that silently dropped ~30% of the anti-aliased silhouette (the sun's rays
# rendered as dashes with a thinner ring; the moon lost stroke weight). The audit sandbox
# cannot push binary blobs through its tooling, so CI regenerates the assets instead:
# this script downloads the owner reference art from the kando-test01 design repo and
# rewrites the two assets with the alpha channel preserved EXACTLY (no thresholding):
#
#   assets/brand/theme-moon-64.png       moon.png resized to 64x64 (colors untouched)
#   assets/brand/theme-sun-ondark-64.png sun.png resized to 64x64, RGB flattened to #F4EBDD
#                                        (the dark-theme text color; the sun only renders on
#                                        the dark bar, the original black glyph would vanish)
#
# FAIL-SAFE: it runs inside the stage2-evidence commit step. Any failure (network down,
# raw URL moved, drawing API error) must WARN and exit 0 so the evidence flow is never
# blocked; an unchanged asset set simply produces no commit.

param(
    [string]$MoonUrl = 'https://raw.githubusercontent.com/majid-ghanbari-dost/kando-test01/main/%D8%AA%D8%B5%D8%A7%D9%88%DB%8C%D8%B1/moon.png',
    [string]$SunUrl = 'https://raw.githubusercontent.com/majid-ghanbari-dost/kando-test01/main/%D8%AA%D8%B5%D8%A7%D9%88%DB%8C%D8%B1/sun.png',
    [int]$Size = 64
)

$ErrorActionPreference = 'Stop'

try {
    Add-Type -AssemblyName System.Drawing

    if (-not (Test-Path -LiteralPath 'assets/brand' -PathType Container)) {
        throw "assets/brand folder not found (run from the repository root)"
    }

    $base = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [System.IO.Path]::GetTempPath() }
    $tmp = Join-Path $base 'theme-icons'
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null

    $moonFile = Join-Path $tmp 'moon.png'
    $sunFile = Join-Path $tmp 'sun.png'
    Invoke-WebRequest -Uri $MoonUrl -OutFile $moonFile | Out-Null
    Invoke-WebRequest -Uri $SunUrl -OutFile $sunFile | Out-Null

    function Resize-ReferenceIcon {
        param([string]$Path, [int]$TargetSize)
        $source = [System.Drawing.Image]::FromFile($Path)
        try {
            # Square reference art into a square box: the aspect ratio is preserved by
            # construction (source is square, target is square, no letterboxing needed).
            $bitmap = New-Object System.Drawing.Bitmap($TargetSize, $TargetSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $graphics.DrawImage($source, (New-Object System.Drawing.Rectangle(0, 0, $TargetSize, $TargetSize)))
            }
            finally { $graphics.Dispose() }
            return $bitmap
        }
        finally { $source.Dispose() }
    }

    function Set-FlatTint {
        # Replace RGB with a flat color, keep the alpha channel byte-for-byte. The silhouette
        # (including anti-aliased edges) is preserved exactly; only the color changes.
        param([System.Drawing.Bitmap]$Bitmap, [byte]$R, [byte]$G, [byte]$B)
        $rect = New-Object System.Drawing.Rectangle(0, 0, $Bitmap.Width, $Bitmap.Height)
        $flags = [System.Drawing.Imaging.ImageLockMode]::ReadWrite
        $format = [System.Drawing.Imaging.PixelFormat]::Format32bppArgb
        $data = $Bitmap.LockBits($rect, $flags, $format)
        try {
            $length = [Math]::Abs($data.Stride) * $data.Height
            $bytes = New-Object byte[] $length
            [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $length)
            for ($i = 0; $i -lt $length; $i += 4) {
                # Format32bppArgb, little-endian scanline: [B, G, R, A]
                $bytes[$i] = $B
                $bytes[$i + 1] = $G
                $bytes[$i + 2] = $R
            }
            [System.Runtime.InteropServices.Marshal]::Copy($bytes, 0, $data.Scan0, $length)
        }
        finally { $Bitmap.UnlockBits($data) }
    }

    # Moon: the owner art as-is (black glyph; it only shows on the light bar).
    $moon = Resize-ReferenceIcon -Path $moonFile -TargetSize $Size
    try {
        $moon.Save('assets/brand/theme-moon-64.png', [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $moon.Dispose() }

    # Sun: same silhouette, pre-tinted to the dark-theme text color #F4EBDD for the dark bar.
    $sun = Resize-ReferenceIcon -Path $sunFile -TargetSize $Size
    try {
        Set-FlatTint -Bitmap $sun -R 0xF4 -G 0xEB -B 0xDD
        $sun.Save('assets/brand/theme-sun-ondark-64.png', [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $sun.Dispose() }

    foreach ($asset in @('assets/brand/theme-moon-64.png', 'assets/brand/theme-sun-ondark-64.png')) {
        $hash = (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash.ToLowerInvariant()
        Write-Host "THEME_ICON asset=$asset bytes=$((Get-Item -LiteralPath $asset).Length) sha256=$hash"
    }
    Write-Host 'THEME_ICONS_REFRESHED'
    exit 0
}
catch {
    # Never break the evidence commit step: warn and leave the committed assets untouched.
    $message = ($_.Exception.Message -replace "[`r`n]+", ' ')
    Write-Host "::warning::THEME_ICON_REFRESH_FAILED $message"
    Write-Host 'THEME_ICONS_UNCHANGED'
    exit 0
}
