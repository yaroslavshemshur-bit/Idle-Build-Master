$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../../..'))
$sourceRelative='Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen/GreenFields.png'
$source=Join-Path $repo $sourceRelative
$sourceCopy=Join-Path $PSScriptRoot 'Sources/GreenFields_v1_source.png'
$export=Join-Path $PSScriptRoot 'Sprites_v1'
if((Test-Path -LiteralPath $sourceCopy) -or (Test-Path -LiteralPath $export)){throw 'Output exists; use a new version.'}
foreach($dir in @('Sources','Sprites_v1')){New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot $dir) -Force | Out-Null}
Copy-Item -LiteralPath $source -Destination $sourceCopy
$src=[Drawing.Bitmap]::new($sourceCopy)
if($src.Width -ne 1122 -or $src.Height -ne 1402){throw 'Source dimensions changed; select crops again.'}
function Crop-Resize($img,$rect,[int]$w,[int]$h){
 $b=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $a=[Drawing.Imaging.ImageAttributes]::new();$a.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
 $g.DrawImage($img,[Drawing.Rectangle]::new(0,0,$w,$h),$rect.X,$rect.Y,$rect.Width,$rect.Height,[Drawing.GraphicsUnit]::Pixel,$a)
 $a.Dispose();$g.Dispose();return ,$b
}
$cardRect=[Drawing.Rectangle]::new(0,96,1122,748)
$stageRect=[Drawing.Rectangle]::new(2,180,1120,420)
$card=Crop-Resize $src $cardRect 768 512
$stage=Crop-Resize $src $stageRect 768 288
$card.Save((Join-Path $export 'location_01_thumbnail.png'),[Drawing.Imaging.ImageFormat]::Png)
$stage.Save((Join-Path $export 'location_01_stage_thumbnail.png'),[Drawing.Imaging.ImageFormat]::Png)
$preview=[Drawing.Bitmap]::new(416,490,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
$g=[Drawing.Graphics]::FromImage($preview);$g.Clear([Drawing.Color]::FromArgb(34,42,60))
$font=[Drawing.Font]::new('Arial',11)
$g.DrawString('Location card / 768 x 512',$font,[Drawing.Brushes]::White,16,10)
$small=Crop-Resize $card ([Drawing.Rectangle]::new(0,0,768,512)) 384 256
$g.DrawImageUnscaled($small,16,36);$small.Dispose()
$g.DrawString('Stage row / 768 x 288',$font,[Drawing.Brushes]::White,16,308)
$small=Crop-Resize $stage ([Drawing.Rectangle]::new(0,0,768,288)) 384 144
$g.DrawImageUnscaled($small,16,334);$small.Dispose();$g.Dispose();$font.Dispose()
$preview.Save((Join-Path $PSScriptRoot 'location_01_v1_preview.png'),[Drawing.Imaging.ImageFormat]::Png)
[ordered]@{locationId='location-01';status='for owner art review; not integrated';method='Deterministic crop of approved GreenFields; no image generation or content repainting';source=$sourceRelative;sourceCopy='Sources/GreenFields_v1_source.png';sourceSize=@(1122,1402);coordinateOrigin='top-left';outputs=@([ordered]@{file='Sprites_v1/location_01_thumbnail.png';size=@(768,512);crop=@(0,96,1122,748);purpose='location card'},[ordered]@{file='Sprites_v1/location_01_stage_thumbnail.png';size=@(768,288);crop=@(2,180,1120,420);purpose='stage row'});format='opaque RGB PNG';resampling='HighQualityBicubic; exact aspect ratios, no stretching';unityChecks='deferred';commits='none'} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'location_01_v1_manifest.json') -Encoding UTF8
foreach($b in @($src,$card,$stage,$preview)){$b.Dispose()}
Write-Output 'Prepared Location 1 card 768x512, stage row 768x288 and preview.'
