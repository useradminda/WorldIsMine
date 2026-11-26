param(
    [string]$Root = 'F:\MyProject\WorldIsMine\Assets\headImg'
)

Add-Type -AssemblyName System.Drawing

function Get-AlphaBounds([System.Drawing.Bitmap]$Bitmap) {
    $minX = $Bitmap.Width; $minY = $Bitmap.Height; $maxX = -1; $maxY = -1
    for ($y = 0; $y -lt $Bitmap.Height; $y++) {
        for ($x = 0; $x -lt $Bitmap.Width; $x++) {
            if ($Bitmap.GetPixel($x, $y).A -gt 10) {
                if ($x -lt $minX) { $minX = $x }; if ($x -gt $maxX) { $maxX = $x }
                if ($y -lt $minY) { $minY = $y }; if ($y -gt $maxY) { $maxY = $y }
            }
        }
    }
    if ($maxX -lt 0) { return $null }
    return @{ X = $minX; Y = $minY; W = ($maxX - $minX + 1); H = ($maxY - $minY + 1) }
}

function New-Avatar([string]$Source, [string]$Destination, [bool]$IsHero) {
    $src = [System.Drawing.Bitmap]::FromFile($Source)
    try {
        $b = Get-AlphaBounds $src
        if ($null -eq $b) { return }
        $fraction = if ($IsHero) { 0.56 } else { 0.62 }
        $cropH = [Math]::Max(1, [int]($b.H * $fraction))
        $cropW = [Math]::Max(1, [int]($cropH * 0.92))
        $cx = $b.X + ($b.W / 2)
        $cy = $b.Y + ($cropH / 2)
        $cropX = [int]($cx - $cropW / 2)
        $cropY = [int]($cy - $cropH / 2)
        if ($cropX -lt 0) { $cropX = 0 }; if ($cropY -lt 0) { $cropY = 0 }
        if ($cropX + $cropW -gt $src.Width) { $cropX = $src.Width - $cropW }
        if ($cropY + $cropH -gt $src.Height) { $cropY = $src.Height - $cropH }
        $crop = New-Object System.Drawing.Rectangle($cropX, $cropY, $cropW, $cropH)

        $out = New-Object System.Drawing.Bitmap(256, 256, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($out)
        try {
            $g.Clear([System.Drawing.Color]::Transparent)
            $g.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
            $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
            $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $pad = 8
            $dest = New-Object System.Drawing.Rectangle($pad, $pad, (256 - 2*$pad), (256 - 2*$pad))
            $g.DrawImage($src, $dest, $crop, [System.Drawing.GraphicsUnit]::Pixel)
        } finally { $g.Dispose() }
        $dir = Split-Path -Parent $Destination
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $out.Save($Destination, [System.Drawing.Imaging.ImageFormat]::Png)
        $out.Dispose()
    } finally { $src.Dispose() }
}

$generated = @()
$styleRoot = Get-ChildItem -LiteralPath $Root -Directory | Where-Object {
    (Test-Path (Join-Path $_.FullName 'Hero')) -and (Test-Path (Join-Path $_.FullName 'Hero_Q'))
} | Select-Object -First 1
if ($null -eq $styleRoot) { throw 'Could not locate the style-generation folder.' }
$stylePath = $styleRoot.FullName
$sets = @(
    @{ Name='Hero'; IsHero=$true; Realistic=Join-Path $stylePath 'Hero'; Chibi=Join-Path $stylePath 'Hero_Q'; OutR=Join-Path $stylePath 'Avatar_Realistic\Hero'; OutQ=Join-Path $stylePath 'Avatar_Q\Hero' },
    @{ Name='Soldier'; IsHero=$false; Realistic=Join-Path $stylePath 'Soldier'; Chibi=Join-Path $stylePath 'Soldier_Q'; OutR=Join-Path $stylePath 'Avatar_Realistic\Soldier'; OutQ=Join-Path $stylePath 'Avatar_Q\Soldier' }
)

foreach ($set in $sets) {
    $realisticFiles = Get-ChildItem -LiteralPath $set.Realistic -File -Filter '*.png' | Where-Object { $_.Name -like '*_illustrated.png' }
    foreach ($f in $realisticFiles) {
        $dest = Join-Path $set.OutR ($f.BaseName -replace '_illustrated$','_avatar_realistic.png')
        New-Avatar $f.FullName $dest $set.IsHero
        $generated += $dest
    }
    $chibiFiles = Get-ChildItem -LiteralPath $set.Chibi -File -Filter '*.png' | Where-Object { $_.Name -like '*_q_ai*.png' }
    foreach ($f in $chibiFiles) {
        $dest = Join-Path $set.OutQ ($f.BaseName -replace '_q_ai(_sample)?$','_avatar_q.png')
        New-Avatar $f.FullName $dest $set.IsHero
        $generated += $dest
    }
    $rootIllustrated = Join-Path $stylePath ("{0}1_1_illustrated.png" -f $set.Name)
    if (Test-Path -LiteralPath $rootIllustrated) {
        $rootDest = Join-Path $set.OutR ("{0}1_1_avatar_realistic.png" -f $set.Name)
        if (-not (Test-Path -LiteralPath $rootDest)) {
            New-Avatar $rootIllustrated $rootDest $set.IsHero
            $generated += $rootDest
        }
    }
}

Write-Output ("Generated {0} avatar PNGs" -f $generated.Count)
$generated | Sort-Object
