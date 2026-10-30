param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$atlasDir=Join-Path $PSScriptRoot 'Atlases'
$spriteDir=Join-Path $PSScriptRoot 'Sprites_v1'
New-Item -ItemType Directory -Path $atlasDir,$spriteDir -Force | Out-Null
$sourcePath=Join-Path $atlasDir 'atlas_equipment_missing_v1_source.png'
$atlasPath=Join-Path $atlasDir 'atlas_equipment_missing_v1.png'
if(Test-Path -LiteralPath $atlasPath){throw 'Output exists; use another version'}
Copy-Item -LiteralPath $Source -Destination $sourcePath
$src=[Drawing.Bitmap]::new($sourcePath)
if($src.Width -ne 2172 -or $src.Height -ne 724){throw 'Unexpected dimensions; inspect source before changing slices'}
# Remove only virtually invisible alpha noise (<= 4/255); preserve the original PNG.
for($y=0;$y -lt $src.Height;$y++){for($x=0;$x -lt $src.Width;$x++){
 if($src.GetPixel($x,$y).A -le 4){$src.SetPixel($x,$y,[Drawing.Color]::Transparent)}
}}
$ids=@('procedural-gloves','procedural-accessory','hobgoblin-bulwark')
$names=@('item_procedural_gloves','item_procedural_accessory','item_hobgoblin_bulwark')
$atlas=[Drawing.Bitmap]::new(1536,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$ag=[Drawing.Graphics]::FromImage($atlas)
$ag.Clear([Drawing.Color]::Transparent)
$entries=@()
for($c=0;$c -lt 3;$c++){
 $x0=$c*724; $x1=$x0+724; $minX=$x1;$minY=724;$maxX=-1;$maxY=-1;$edges=0
 for($y=0;$y -lt 724;$y++){for($x=$x0;$x -lt $x1;$x++){
  if($src.GetPixel($x,$y).A -gt 0){
   $minX=[Math]::Min($minX,$x);$maxX=[Math]::Max($maxX,$x);$minY=[Math]::Min($minY,$y);$maxY=[Math]::Max($maxY,$y)
   if($x -eq $x0 -or $x -eq ($x1-1) -or $y -eq 0 -or $y -eq 723){$edges++}
  }
 }}
 if($maxX -lt 0 -or $edges -gt 0){throw "Empty/clipped source cell $c"}
 $w=$maxX-$minX+1;$h=$maxY-$minY+1;$scale=384.0/[Math]::Max($w,$h)
 $dw=[int][Math]::Round($w*$scale);$dh=[int][Math]::Round($h*$scale)
 $dx=[int][Math]::Floor((512-$dw)/2);$dy=[int][Math]::Floor((512-$dh)/2)
 $sprite=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($sprite);$g.Clear([Drawing.Color]::Transparent)
 $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
 $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $g.DrawImage($src,[Drawing.Rectangle]::new($dx,$dy,$dw,$dh),$minX,$minY,$w,$h,[Drawing.GraphicsUnit]::Pixel)
 $g.Dispose()
 $sprite.Save((Join-Path $spriteDir ($names[$c]+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 $ag.DrawImageUnscaled($sprite,$c*512,0)
 $entries += [ordered]@{id=$ids[$c];file=('Sprites_v1/'+$names[$c]+'.png');rectTopLeft=@(($c*512),0,512,512);rectUnity=@(($c*512),0,512,512);pivot=@(0.5,0.5);sourceBounds=@($minX,$minY,$w,$h)}
 $sprite.Dispose()
}
$ag.Dispose();$atlas.Save($atlasPath,[Drawing.Imaging.ImageFormat]::Png)
$preview=[Drawing.Bitmap]::new(240,160)
$pg=[Drawing.Graphics]::FromImage($preview)
$pg.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$pg.Clear([Drawing.Color]::FromArgb(237,221,200))
$brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(35,43,63));$pg.FillRectangle($brush,0,80,240,80)
for($r=0;$r -lt 2;$r++){for($c=0;$c -lt 3;$c++){
 $pg.DrawImage($atlas,[Drawing.Rectangle]::new($c*80+8,$r*80+8,64,64),$c*512,0,512,512,[Drawing.GraphicsUnit]::Pixel)
}}
$pg.Dispose();$brush.Dispose();$preview.Save((Join-Path $PSScriptRoot 'equipment_v1_preview_64px.png'),[Drawing.Imaging.ImageFormat]::Png)
$preview.Dispose();$atlas.Dispose();$src.Dispose()
[ordered]@{atlas='Atlases/atlas_equipment_missing_v1.png';size=@(1536,512);grid=@(3,1);cell=@(512,512);maxContent=384;minPadding=64;sourceSize=@(2172,724);sprites=$entries} | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'equipment_v1_manifest.json') -Encoding UTF8
Write-Output 'Saved atlas1536x512, three sprites512x512, ID manifest, 64px preview. Source crops have transparent boundaries.'
