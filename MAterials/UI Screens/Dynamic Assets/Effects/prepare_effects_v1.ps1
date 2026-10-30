param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
public static class EffectPixels {
 public static void Normalize(Bitmap b) {
  for(int y=0;y<b.Height;y++) for(int x=0;x<b.Width;x++) {
   Color p=b.GetPixel(x,y);
   if(p.A<=8) b.SetPixel(x,y,Color.Transparent);
   else if(p.A>=240) b.SetPixel(x,y,Color.FromArgb(255,p.R,p.G,p.B));
  }
 }
 public static int[] Bounds(Bitmap b, int left, int right) {
  int x0=right,y0=b.Height,x1=-1,y1=-1;
  for(int y=0;y<b.Height;y++) for(int x=left;x<right;x++) if(b.GetPixel(x,y).A>0) {
   x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);
  }
  return new int[]{x0,y0,x1-x0+1,y1-y0+1};
 }
 public static int[] Alpha(Bitmap b) {
  int transparent=0,opaque=0,partial=0,interiorPartial=0;
  for(int y=0;y<b.Height;y++) for(int x=0;x<b.Width;x++) {
   int a=b.GetPixel(x,y).A;
   if(a==0) transparent++; else if(a==255) opaque++; else {
    partial++; bool inside=true;
    for(int dy=-2;dy<=2 && inside;dy++) for(int dx=-2;dx<=2;dx++) {
     if(x+dx<0||y+dy<0||x+dx>=b.Width||y+dy>=b.Height||b.GetPixel(x+dx,y+dy).A==0) {inside=false;break;}
    }
    if(inside) interiorPartial++;
   }
  }
  return new int[]{transparent,opaque,partial,interiorPartial};
 }
}
'@
function Resize-Image($img,[int]$w,[int]$h) {
 $b=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
 $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $attr=[Drawing.Imaging.ImageAttributes]::new()
 $attr.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
 $g.DrawImage($img,[Drawing.Rectangle]::new(0,0,$w,$h),0,0,$img.Width,$img.Height,[Drawing.GraphicsUnit]::Pixel,$attr)
 $attr.Dispose();$g.Dispose();return ,$b
}
$atlasPath=Join-Path $PSScriptRoot 'Atlases/atlas_effect_symbols_v2.png'
if(Test-Path -LiteralPath $atlasPath){throw 'Output exists; create a new version.'}
foreach($dir in @('Atlases','Masters_v2','Sprites_v2')){New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot $dir) -Force | Out-Null}
$sourcePath=Join-Path $PSScriptRoot 'Atlases/atlas_effect_symbols_v2_source.png'
if(Test-Path -LiteralPath $sourcePath){throw 'Source copy exists.'}
Copy-Item -LiteralPath $Source -Destination $sourcePath
$src=[Drawing.Bitmap]::new($sourcePath)
$originalAlpha=[EffectPixels]::Alpha($src)
[EffectPixels]::Normalize($src)
$atlas=[Drawing.Bitmap]::new(1024,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$ag=[Drawing.Graphics]::FromImage($atlas)
$names=@('effect_stun','effect_block_to_damage')
$ids=@('P005.stun','item.hobgoblin-bulwark')
$entries=@();$masters=@();$exports=@()
for($c=0;$c -lt 2;$c++) {
 $left=[int]($c*$src.Width/2);$right=[int](($c+1)*$src.Width/2)
 $bounds=[EffectPixels]::Bounds($src,$left,$right)
 if($bounds[0] -le $left -or $bounds[1] -le 0 -or ($bounds[0]+$bounds[2]) -ge $right -or ($bounds[1]+$bounds[3]) -ge $src.Height){throw 'Source touches cell boundary; inspect manually.'}
 $crop=$src.Clone([Drawing.Rectangle]::new($bounds[0],$bounds[1],$bounds[2],$bounds[3]),[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $scale=384.0/[Math]::Max($crop.Width,$crop.Height)
 $scaled=Resize-Image $crop ([int][Math]::Round($crop.Width*$scale)) ([int][Math]::Round($crop.Height*$scale))
 $master=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $g=[Drawing.Graphics]::FromImage($master)
 $g.DrawImageUnscaled($scaled,[int][Math]::Floor((512-$scaled.Width)/2),[int][Math]::Floor((512-$scaled.Height)/2));$g.Dispose()
 $master.Save((Join-Path $PSScriptRoot ('Masters_v2/'+$names[$c]+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 $export=Resize-Image $master 256 256
 $export.Save((Join-Path $PSScriptRoot ('Sprites_v2/'+$names[$c]+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 $ag.DrawImageUnscaled($master,$c*512,0)
 $mb=[EffectPixels]::Bounds($master,0,512)
 $padding=@($mb[0],$mb[1],(512-$mb[0]-$mb[2]),(512-$mb[1]-$mb[3]))
 if(($padding | Measure-Object -Minimum).Minimum -lt 64){throw 'Padding failed.'}
 $entries += [ordered]@{id=$ids[$c];master=('Masters_v2/'+$names[$c]+'.png');export=('Sprites_v2/'+$names[$c]+'.png');rectTopLeft=@(($c*512),0,512,512);rectUnity=@(($c*512),0,512,512);pivot=@(0.5,0.5);sourceBounds=$bounds;masterBounds=$mb;paddingLTRB=$padding;alphaCountsTransparentOpaquePartialInteriorPartial=[EffectPixels]::Alpha($master)}
 $masters+=,$master;$exports+=,$export;$crop.Dispose();$scaled.Dispose()
}
$ag.Dispose();$atlas.Save($atlasPath,[Drawing.Imaging.ImageFormat]::Png)
# Actual-size samples: columns 32px, 48px; rows light, dark. Labels belong only to preview.
$preview=[Drawing.Bitmap]::new(360,208)
$pg=[Drawing.Graphics]::FromImage($preview);$pg.Clear([Drawing.Color]::FromArgb(239,225,204))
$dark=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(34,42,60));$pg.FillRectangle($dark,0,104,360,104)
$font=[Drawing.Font]::new('Arial',11)
for($r=0;$r -lt 2;$r++) {
 $brush=if($r -eq 0){[Drawing.Brushes]::Black}else{[Drawing.Brushes]::White}
 $pg.DrawString('32 px', $font,$brush,12,($r*104+8));$pg.DrawString('48 px',$font,$brush,184,($r*104+8))
 for($c=0;$c -lt 2;$c++) {
  $small=Resize-Image $exports[$c] 32 32;$pg.DrawImageUnscaled($small,(20+$c*72),($r*104+44));$small.Dispose()
  $small=Resize-Image $exports[$c] 48 48;$pg.DrawImageUnscaled($small,(188+$c*80),($r*104+36));$small.Dispose()
 }
}
$pg.Dispose();$font.Dispose();$dark.Dispose()
$preview.Save((Join-Path $PSScriptRoot 'effects_v2_preview_32_48px.png'),[Drawing.Imaging.ImageFormat]::Png)
$manifest=[ordered]@{generator='built-in imagegen';status='prepared for owner review; not integrated';atlas='Atlases/atlas_effect_symbols_v2.png';size=@(1024,512);grid=@(2,1);cell=@(512,512);exportSize=@(256,256);maxContent=384;minPadding=64;sourceSize=@($src.Width,$src.Height);sourceAlphaCounts=$originalAlpha;alphaProcessing='Source preserved byte-for-byte. Alpha <=8 cleared, >=240 made opaque; intermediate contour alpha preserved. Proportional bicubic resize and centered packing.';sprites=$entries}
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'effects_v2_manifest.json') -Encoding UTF8
$manifest | ConvertTo-Json -Depth 8
foreach($b in ($masters+$exports+@($src,$atlas,$preview))){$b.Dispose()}
