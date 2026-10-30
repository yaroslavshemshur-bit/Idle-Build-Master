param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$ad=Join-Path $PSScriptRoot 'Atlases';$sd=Join-Path $PSScriptRoot 'Sprites_v1'
New-Item -ItemType Directory -Path $ad,$sd -Force | Out-Null
$out=Join-Path $ad 'atlas_equipment_completion_v1.png'
if(Test-Path -LiteralPath $out){throw 'Output exists'}
$raw=Join-Path $ad 'atlas_equipment_completion_v1_source.png'
Copy-Item -LiteralPath $Source -Destination $raw
$b=[Drawing.Bitmap]::new($raw)
if($b.Width -ne 1254 -or $b.Height -ne 1254){throw 'Unexpected dimensions'}
for($y=0;$y -lt 1254;$y++){for($x=0;$x -lt 1254;$x++){if($b.GetPixel($x,$y).A -le 4){$b.SetPixel($x,$y,[Drawing.Color]::Transparent)}}}
$ids=@('procedural-weapon','procedural-head','procedural-chest','procedural-boots')
$names=@('item_procedural_weapon','item_procedural_head','item_procedural_chest','item_procedural_boots')
$a=[Drawing.Bitmap]::new(1024,1024,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$ag=[Drawing.Graphics]::FromImage($a);$ag.Clear([Drawing.Color]::Transparent)
$entries=@()
for($i=0;$i -lt 4;$i++){
 $c=$i%2;$r=[int][Math]::Floor($i/2)
 $x0=if($c -eq 0){0}else{647};$x1=if($c -eq 0){647}else{1254};$y0=$r*627;$y1=$y0+627
 $minX=$x1;$minY=$y1;$maxX=-1;$maxY=-1;$edge=0
 for($y=$y0;$y -lt $y1;$y++){for($x=$x0;$x -lt $x1;$x++){if($b.GetPixel($x,$y).A -gt 0){
  $minX=[Math]::Min($minX,$x);$maxX=[Math]::Max($maxX,$x);$minY=[Math]::Min($minY,$y);$maxY=[Math]::Max($maxY,$y)
  if($x -eq $x0 -or $x -eq ($x1-1) -or $y -eq $y0 -or $y -eq ($y1-1)){$edge++}
 }}}
 if($maxX -lt 0 -or $edge -gt 0){throw "Crop intersects artwork: $i"}
 $w=$maxX-$minX+1;$h=$maxY-$minY+1;$scale=384.0/[Math]::Max($w,$h)
 $dw=[int][Math]::Round($w*$scale);$dh=[int][Math]::Round($h*$scale);$dx=[int][Math]::Floor((512-$dw)/2);$dy=[int][Math]::Floor((512-$dh)/2)
 $s=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($s);$g.Clear([Drawing.Color]::Transparent)
 $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy;$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic;$g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $g.DrawImage($b,[Drawing.Rectangle]::new($dx,$dy,$dw,$dh),$minX,$minY,$w,$h,[Drawing.GraphicsUnit]::Pixel);$g.Dispose()
 for($y=0;$y -lt 512;$y++){for($x=0;$x -lt 512;$x++){if(($x -lt 64 -or $x -ge 448 -or $y -lt 64 -or $y -ge 448) -and $s.GetPixel($x,$y).A -ne 0){throw 'Invalid transparent margins'}}}
 $s.Save((Join-Path $sd ($names[$i]+'.png')),[Drawing.Imaging.ImageFormat]::Png);$ag.DrawImageUnscaled($s,$c*512,$r*512);$s.Dispose()
 $entries += [ordered]@{id=$ids[$i];file=('Sprites_v1/'+$names[$i]+'.png');rectTopLeft=@(($c*512),($r*512),512,512);rectUnity=@(($c*512),((1-$r)*512),512,512);pivot=@(.5,.5);sourceBounds=@($minX,$minY,$w,$h)}
}
$ag.Dispose();$a.Save($out,[Drawing.Imaging.ImageFormat]::Png);$a.Dispose();$b.Dispose()
[ordered]@{atlas='Atlases/atlas_equipment_completion_v1.png';size=@(1024,1024);grid=@(2,2);cell=@(512,512);maxContent=384;minPadding=64;sourceSize=@(1254,1254);sprites=$entries} | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'equipment_completion_v1_manifest.json') -Encoding UTF8
# Inspect all seven items together, each full sprite cell displayed at64px.
$all=@('item_procedural_weapon','item_procedural_head','item_procedural_chest','item_procedural_gloves','item_procedural_boots','item_procedural_accessory','item_hobgoblin_bulwark')
$p=[Drawing.Bitmap]::new(560,160);$pg=[Drawing.Graphics]::FromImage($p);$pg.Clear([Drawing.Color]::FromArgb(237,221,200))
$brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(35,43,63));$pg.FillRectangle($brush,0,80,560,80);$brush.Dispose()
$pg.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
for($i=0;$i -lt 7;$i++){
 $s=[Drawing.Bitmap]::new((Join-Path $sd ($all[$i]+'.png')))
 for($r=0;$r -lt 2;$r++){$pg.DrawImage($s,[Drawing.Rectangle]::new($i*80+8,$r*80+8,64,64),0,0,512,512,[Drawing.GraphicsUnit]::Pixel)}
 $s.Dispose()
}
$pg.Dispose();$p.Save((Join-Path $PSScriptRoot 'equipment_all7_preview_64px.png'),[Drawing.Imaging.ImageFormat]::Png);$p.Dispose()
Write-Output 'Verified: four 512x512 sprites, 64px alpha-zero margins, 1024x1024 atlas. All-seven preview saved.'
