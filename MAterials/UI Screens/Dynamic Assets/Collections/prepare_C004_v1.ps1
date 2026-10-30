param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Resize-Icon($img,[int]$w,[int]$h){
 $b=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
 $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $a=[Drawing.Imaging.ImageAttributes]::new();$a.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
 $g.DrawImage($img,[Drawing.Rectangle]::new(0,0,$w,$h),0,0,$img.Width,$img.Height,[Drawing.GraphicsUnit]::Pixel,$a)
 $a.Dispose();$g.Dispose();return ,$b
}
$out=Join-Path $PSScriptRoot 'Sprites_v1/collection_C004.png'
$raw=Join-Path $PSScriptRoot 'Sources/collection_C004_v1_source.png'
if((Test-Path -LiteralPath $out) -or (Test-Path -LiteralPath $raw)){throw 'Existing output; use a new version.'}
foreach($d in @('Sources','Sprites_v1')){New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot $d) -Force | Out-Null}
Copy-Item -LiteralPath $Source -Destination $raw
$src=[Drawing.Bitmap]::new($raw)
$minX=$src.Width;$minY=$src.Height;$maxX=-1;$maxY=-1
for($y=0;$y -lt $src.Height;$y++){for($x=0;$x -lt $src.Width;$x++){
 $p=$src.GetPixel($x,$y)
 if($p.A -le 8){$src.SetPixel($x,$y,[Drawing.Color]::Transparent);continue}
 if($p.A -ge 240){$src.SetPixel($x,$y,[Drawing.Color]::FromArgb(255,$p.R,$p.G,$p.B))}
 $minX=[Math]::Min($minX,$x);$minY=[Math]::Min($minY,$y);$maxX=[Math]::Max($maxX,$x);$maxY=[Math]::Max($maxY,$y)
}}
$bounds=[Drawing.Rectangle]::new($minX,$minY,($maxX-$minX+1),($maxY-$minY+1))
$crop=$src.Clone($bounds,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$scale=384.0/[Math]::Max($crop.Width,$crop.Height)
$w=[int][Math]::Round($crop.Width*$scale);$h=[int][Math]::Round($crop.Height*$scale)
$scaled=Resize-Icon $crop $w $h
$master=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g=[Drawing.Graphics]::FromImage($master)
$dx=[int][Math]::Floor((512-$w)/2);$dy=[int][Math]::Floor((512-$h)/2)
$g.DrawImageUnscaled($scaled,$dx,$dy);$g.Dispose();$master.Save($out,[Drawing.Imaging.ImageFormat]::Png)
$preview=[Drawing.Bitmap]::new(320,360)
$g=[Drawing.Graphics]::FromImage($preview);$g.Clear([Drawing.Color]::FromArgb(239,225,204))
$brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(34,42,60));$g.FillRectangle($brush,0,180,320,180)
$font=[Drawing.Font]::new('Arial',11)
for($r=0;$r -lt 2;$r++){
 $ink=if($r -eq 0){[Drawing.Brushes]::Black}else{[Drawing.Brushes]::White}
 $g.DrawString('64 px',$font,$ink,25,($r*180+10));$g.DrawString('128 px',$font,$ink,158,($r*180+10))
 $small=Resize-Icon $master 64 64;$g.DrawImageUnscaled($small,24,($r*180+70));$small.Dispose()
 $small=Resize-Icon $master 128 128;$g.DrawImageUnscaled($small,152,($r*180+38));$small.Dispose()
}
$g.Dispose();$brush.Dispose();$font.Dispose()
$preview.Save((Join-Path $PSScriptRoot 'collection_C004_v1_preview_64_128px.png'),[Drawing.Imaging.ImageFormat]::Png)
[ordered]@{id='C004';name='Weapon Stockpile';generator='built-in imagegen';status='awaiting owner review; not integrated';file='Sprites_v1/collection_C004.png';size=@(512,512);source='Sources/collection_C004_v1_source.png';sourceSize=@($src.Width,$src.Height);sourceCrop=@($minX,$minY,$crop.Width,$crop.Height);contentSize=@($w,$h);paddingLTRB=@($dx,$dy,(512-$dx-$w),(512-$dy-$h));processing='Source unchanged; alpha <=8 cleared, >=240 made opaque, contour alpha retained; proportional bicubic resize and centered packing';prompt='collection_C004_v1_prompt.txt';preview='collection_C004_v1_preview_64_128px.png';unityChecks='deferred by owner';commits='none'} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'collection_C004_v1_manifest.json') -Encoding UTF8
foreach($b in @($src,$crop,$scaled,$master,$preview)){$b.Dispose()}
Write-Output 'Saved C004 master 512x512, original source, manifest and 64/128px preview.'
