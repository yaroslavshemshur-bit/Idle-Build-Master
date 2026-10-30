param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Resize-Portrait($img,[int]$w,[int]$h){
 $b=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($b);$g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
 $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic;$g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $a=[Drawing.Imaging.ImageAttributes]::new();$a.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
 $g.DrawImage($img,[Drawing.Rectangle]::new(0,0,$w,$h),0,0,$img.Width,$img.Height,[Drawing.GraphicsUnit]::Pixel,$a)
 $a.Dispose();$g.Dispose();return ,$b
}
$atlasPath=Join-Path $PSScriptRoot 'Atlases/atlas_enemy_portraits_v1.png'
$raw=Join-Path $PSScriptRoot 'Sources/portraits_v1_source.png'
if((Test-Path -LiteralPath $atlasPath) -or (Test-Path -LiteralPath $raw)){throw 'Output exists; use a new version.'}
foreach($d in @('Sources','Atlases','Sprites_v1')){New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot $d) -Force | Out-Null}
Copy-Item -LiteralPath $Source -Destination $raw
$src=[Drawing.Bitmap]::new($raw)
if($src.Width -ne 1536 -or $src.Height -ne 1024){throw 'Source geometry changed; inspect regions.'}
for($y=0;$y -lt $src.Height;$y++){for($x=0;$x -lt $src.Width;$x++){
 $p=$src.GetPixel($x,$y)
 if($p.A -le 8){$src.SetPixel($x,$y,[Drawing.Color]::Transparent)}
 elseif($p.A -ge 240){$src.SetPixel($x,$y,[Drawing.Color]::FromArgb(255,$p.R,$p.G,$p.B))}
}}
# Explicit regions follow the actual generated silhouettes, not the requested grid.
$regions=@(@(0,0,530,512),@(530,0,1024,512),@(1024,0,1536,512),@(0,512,530,1024),@(530,512,1050,1024))
$names=@('goblin','guard','archer','hobgoblin_guard','goblin_chieftain')
$origins=@('CharactersAndIcons.png top row, second character','CharactersAndIcons.png top row, third character','CharactersAndIcons.png top row, fourth character','Enemies/Sprites_v1/enemy_hobgoblin_guard.png','Enemies/Sprites_v1/enemy_goblin_chieftain.png')
$atlas=[Drawing.Bitmap]::new(1536,1024,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$ag=[Drawing.Graphics]::FromImage($atlas);$masters=@();$entries=@()
for($i=0;$i -lt 5;$i++){
 $r=$regions[$i];$minX=$r[2];$minY=$r[3];$maxX=-1;$maxY=-1
 for($y=$r[1];$y -lt $r[3];$y++){for($x=$r[0];$x -lt $r[2];$x++){if($src.GetPixel($x,$y).A -gt 0){
  $minX=[Math]::Min($minX,$x);$minY=[Math]::Min($minY,$y);$maxX=[Math]::Max($maxX,$x);$maxY=[Math]::Max($maxY,$y)
 }}}
 if($minX -le $r[0] -or $minY -le $r[1] -or $maxX -ge ($r[2]-1) -or $maxY -ge ($r[3]-1)){throw ('Portrait touches crop boundary: '+$names[$i])}
 $bounds=[Drawing.Rectangle]::new($minX,$minY,($maxX-$minX+1),($maxY-$minY+1))
 $crop=$src.Clone($bounds,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $scale=384.0/[Math]::Max($crop.Width,$crop.Height)
 $w=[int][Math]::Round($crop.Width*$scale);$h=[int][Math]::Round($crop.Height*$scale)
 $small=Resize-Portrait $crop $w $h
 $master=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($master);$dx=[int][Math]::Floor((512-$w)/2);$dy=[int][Math]::Floor((512-$h)/2)
 $g.DrawImageUnscaled($small,$dx,$dy);$g.Dispose()
 $file='Sprites_v1/portrait_'+$names[$i]+'.png';$master.Save((Join-Path $PSScriptRoot $file),[Drawing.Imaging.ImageFormat]::Png)
 $ax=($i%3)*512;$ay=[int][Math]::Floor($i/3)*512;$ag.DrawImageUnscaled($master,$ax,$ay)
 $entries += [ordered]@{portraitKey=$names[$i];file=$file;reference=$origins[$i];rectTopLeft=@($ax,$ay,512,512);rectUnity=@($ax,(1024-$ay-512),512,512);sourceCrop=@($minX,$minY,$crop.Width,$crop.Height);contentSize=@($w,$h);paddingLTRB=@($dx,$dy,(512-$dx-$w),(512-$dy-$h))}
 $masters+=,$master;$small.Dispose();$crop.Dispose()
}
$ag.Dispose();$atlas.Save($atlasPath,[Drawing.Imaging.ImageFormat]::Png)
$preview=[Drawing.Bitmap]::new(800,420)
$g=[Drawing.Graphics]::FromImage($preview);$g.Clear([Drawing.Color]::FromArgb(239,225,204))
$dark=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(34,42,60));$g.FillRectangle($dark,0,210,800,210)
$font=[Drawing.Font]::new('Arial',10)
for($row=0;$row -lt 2;$row++){
 $ink=if($row -eq 0){[Drawing.Brushes]::Black}else{[Drawing.Brushes]::White}
 for($i=0;$i -lt 5;$i++){
  $x=$i*160;$y=$row*210
  $g.DrawString($names[$i],$font,$ink,($x+6),($y+5))
  $small=Resize-Portrait $masters[$i] 128 128;$g.DrawImageUnscaled($small,($x+16),($y+24));$small.Dispose()
  $small=Resize-Portrait $masters[$i] 48 48;$g.DrawImageUnscaled($small,($x+32),($y+154));$small.Dispose()
  $small=Resize-Portrait $masters[$i] 64 64;$g.DrawImageUnscaled($small,($x+88),($y+144));$small.Dispose()
 }
}
$g.Dispose();$font.Dispose();$dark.Dispose();$preview.Save((Join-Path $PSScriptRoot 'portraits_v1_preview_128_48_64px.png'),[Drawing.Imaging.ImageFormat]::Png)
[ordered]@{status='for owner review; not integrated';generator='built-in imagegen with approved sprite references';atlas='Atlases/atlas_enemy_portraits_v1.png';size=@(1536,1024);grid=@(3,2);cell=@(512,512);emptyCell=@(2,1);source='Sources/portraits_v1_source.png';processing='Alpha <=8 cleared; >=240 opaque; antialias preserved. Proportional resize and centered packing. Original source preserved.';sprites=$entries;runtimeNote='UI portraits only; do not replace battle bodies. Runtime bindings postponed.'} | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'portraits_v1_manifest.json') -Encoding UTF8
foreach($b in ($masters+@($atlas,$src,$preview))){$b.Dispose()}
Write-Output 'Prepared five portraits512x512, atlas1536x1024 and preview128/48/64px.'
