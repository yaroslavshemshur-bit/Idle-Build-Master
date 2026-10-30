param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$base = $PSScriptRoot
$atlasDir = Join-Path $base 'Atlases'
$spriteDir = Join-Path $base 'Sprites_v2'
New-Item -ItemType Directory -Path $atlasDir,$spriteDir -Force | Out-Null
$rawPath = Join-Path $atlasDir 'atlas_powers_P001_P010_v2_source.png'
$atlasPath = Join-Path $atlasDir 'atlas_powers_P001_P010_v2.png'
if (Test-Path -LiteralPath $atlasPath) { throw 'v2 already exists; use a new version' }
if (Test-Path -LiteralPath $rawPath) {
 if ((Get-FileHash -LiteralPath $Source).Hash -ne (Get-FileHash -LiteralPath $rawPath).Hash) { throw 'Different source already exists' }
} else { Copy-Item -LiteralPath $Source -Destination $rawPath }
$src = [Drawing.Bitmap]::new($rawPath)
if ($src.Width -ne 1983 -or $src.Height -ne 793) { throw 'Unexpected source size; inspect before adjusting crop boundaries' }
$atlas = [Drawing.Bitmap]::new(2560,1024,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$ag = [Drawing.Graphics]::FromImage($atlas)
$ag.Clear([Drawing.Color]::Transparent)
$cuts = @(0,415,811,1206,1582,1983)
$rows = @(0,398,793)
$manifest = @()
for ($r=0; $r -lt 2; $r++) {
 if ($r -eq 1) { $cuts = @(0,415,811,1180,1582,1983) }
 for ($c=0; $c -lt 5; $c++) {
  $x0=$cuts[$c]; $x1=$cuts[$c+1]; $y0=$rows[$r]; $y1=$rows[$r+1]
  $minX=$x1; $minY=$y1; $maxX=-1; $maxY=-1; $edgeCount=0
  for ($y=$y0; $y -lt $y1; $y++) {
   for ($x=$x0; $x -lt $x1; $x++) {
    if ($src.GetPixel($x,$y).A -gt 0) {
     $minX=[Math]::Min($minX,$x); $maxX=[Math]::Max($maxX,$x)
     $minY=[Math]::Min($minY,$y); $maxY=[Math]::Max($maxY,$y)
     if ($x -eq $x0 -or $x -eq ($x1-1) -or $y -eq $y0 -or $y -eq ($y1-1)) { $edgeCount++ }
    }
   }
  }
  if ($maxX -lt 0 -or $edgeCount -gt 0) { throw "Crop intersects artwork or is empty: row=$r col=$c edges=$edgeCount" }
  $w=$maxX-$minX+1; $h=$maxY-$minY+1
  $scale=384.0/[Math]::Max($w,$h)
  $dw=[int][Math]::Round($w*$scale); $dh=[int][Math]::Round($h*$scale)
  $dx=[int][Math]::Floor((512-$dw)/2); $dy=[int][Math]::Floor((512-$dh)/2)
  $sprite=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g=[Drawing.Graphics]::FromImage($sprite)
  $g.Clear([Drawing.Color]::Transparent)
  $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
  $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
  $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
  $g.DrawImage($src,[Drawing.Rectangle]::new($dx,$dy,$dw,$dh),$minX,$minY,$w,$h,[Drawing.GraphicsUnit]::Pixel)
  $g.Dispose()
  $id='P{0:D3}' -f ($r*5+$c+1)
  $sprite.Save((Join-Path $spriteDir ("power_"+$id+".png")),[Drawing.Imaging.ImageFormat]::Png)
  $ag.DrawImageUnscaled($sprite,$c*512,$r*512)
  $manifest += [ordered]@{id=$id;file="Sprites_v2/power_$id.png";rectTopLeft=@(($c*512),($r*512),512,512);rectUnity=@(($c*512),((1-$r)*512),512,512);sourceBounds=@($minX,$minY,$w,$h);contentSize=@($dw,$dh);padding=@($dx,$dy);pivot=@(0.5,0.5)}
  $sprite.Dispose()
 }
}
$ag.Dispose()
$atlas.Save($atlasPath,[Drawing.Imaging.ImageFormat]::Png)
# Inspection only: each 512px cell shown at 64px, against light and dark UI colors.
$preview=[Drawing.Bitmap]::new(400,320)
$pg=[Drawing.Graphics]::FromImage($preview)
$pg.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$pg.Clear([Drawing.Color]::FromArgb(237,221,200))
$brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(35,43,63))
$pg.FillRectangle($brush,0,160,400,160)
for($bg=0;$bg -lt 2;$bg++){for($r=0;$r -lt 2;$r++){for($c=0;$c -lt 5;$c++){
 $pg.DrawImage($atlas,[Drawing.Rectangle]::new($c*80+8,$bg*160+$r*80+8,64,64),$c*512,$r*512,512,512,[Drawing.GraphicsUnit]::Pixel)
}}}
$pg.Dispose(); $brush.Dispose()
$preview.Save((Join-Path $base 'powers_v2_preview_64px.png'),[Drawing.Imaging.ImageFormat]::Png)
$preview.Dispose(); $atlas.Dispose(); $src.Dispose()
[ordered]@{atlas="Atlases/atlas_powers_P001_P010_v2.png";size=@(2560,1024);grid=@(5,2);cell=@(512,512);maxContent=384;minPadding=64;sourceSize=@(1983,793);sprites=$manifest} | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $base 'powers_v2_manifest.json') -Encoding UTF8
Write-Output 'Saved atlas 2560x1024, 10 PNG sprites 512x512, manifest and 64px preview. All source crop borders transparent.'

