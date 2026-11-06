param([switch]$PreviewOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
public static class IconExport {
  public static string Normalize(string source, string destination) {
    using (var original = new Bitmap(source))
    using (var bitmap = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb)) {
      using(var g=Graphics.FromImage(bitmap)) g.DrawImageUnscaled(original,0,0);
      var data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      byte[] bytes=new byte[data.Stride*data.Height]; Marshal.Copy(data.Scan0,bytes,0,bytes.Length); bitmap.UnlockBits(data);
      int left=bitmap.Width,top=bitmap.Height,right=-1,bottom=-1,zero=0,partial=0,border=0;
      for(int y=0;y<bitmap.Height;y++) for(int x=0;x<bitmap.Width;x++) {
        int a=bytes[y*data.Stride+x*4+3];
        if(a==0) zero++; else if(a<255) partial++;
        if(a>8 && (x==0 || y==0 || x==bitmap.Width-1 || y==bitmap.Height-1)) border++;
        if(a>8) {left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);}
      }
      if(right<left || zero==0) throw new Exception("Missing genuine transparency: "+source);
      int w=right-left+1,h=bottom-top+1;
      float scale=870f/Math.Max(w,h); int nw=(int)Math.Round(w*scale),nh=(int)Math.Round(h*scale);
      using(var output=new Bitmap(1024,1024,PixelFormat.Format32bppArgb)) {
        using(var g=Graphics.FromImage(output)) {
          g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
          using(var attributes=new ImageAttributes()) {attributes.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(bitmap,new Rectangle((1024-nw)/2,(1024-nh)/2,nw,nh),left,top,w,h,GraphicsUnit.Pixel,attributes);}
        }
        output.Save(destination,ImageFormat.Png);
      }
      return String.Format("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}",System.IO.Path.GetFileName(source),original.Width,original.Height,zero,partial,border,left,top,w,h);
    }
  }
  public static string Audit(string path) {
    using(var im=new Bitmap(path)) {
      if(im.Width!=1024 || im.Height!=1024 || im.PixelFormat!=PixelFormat.Format32bppArgb) throw new Exception("Wrong PNG format: "+path);
      var data=im.LockBits(new Rectangle(0,0,1024,1024),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      byte[] bytes=new byte[data.Stride*1024]; Marshal.Copy(data.Scan0,bytes,0,bytes.Length); im.UnlockBits(data);
      int zero=0,border=0,left=1024,top=1024,right=-1,bottom=-1;
      for(int y=0;y<1024;y++) for(int x=0;x<1024;x++) {
        int a=bytes[y*data.Stride+x*4+3]; if(a==0)zero++;
        if(a>0 && (x==0||y==0||x==1023||y==1023))border++;
        if(a>8){left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);}
      }
      int extent=Math.Max(right-left+1,bottom-top+1);
      if(zero==0 || border!=0 || extent<860 || extent>874)throw new Exception("Transparency/margin/size failed: "+path);
      return String.Format("{0},1024,1024,RGBA,{1},{2},{3},{4},{5},{6},PASS",System.IO.Path.GetFileName(path),zero,border,left,top,right-left+1,bottom-top+1);
    }
  }
  public static void Sheet(string[] paths,string output,int size,int columns) {
    int cellW=size+32,cellH=size+40,rows=(paths.Length+columns-1)/columns;
    using(var sheet=new Bitmap(cellW*columns,cellH*rows)) using(var g=Graphics.FromImage(sheet)) using(var font=new Font("Arial",12)) using(var brush=new SolidBrush(Color.FromArgb(80,46,28))) {
      g.Clear(Color.FromArgb(244,231,209));g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
      for(int i=0;i<paths.Length;i++) using(var im=new Bitmap(paths[i])) {
        int x=(i%columns)*cellW,y=(i/columns)*cellH;
        g.DrawImage(im,new Rectangle(x+16,y+8,size,size));
        string label=System.IO.Path.GetFileNameWithoutExtension(paths[i]).Replace("collection_","");
        g.DrawString(label,font,brush,x+16,y+size+12);
      }
      sheet.Save(output,ImageFormat.Png);
    }
  }
}
'@
$root=$PSScriptRoot
$final=Join-Path $root 'Final'
New-Item -ItemType Directory -Force -Path $final | Out-Null
$sources=@(Get-ChildItem -LiteralPath (Join-Path $root 'Generated') -Filter 'collection_*.png') + @(Get-ChildItem -LiteralPath (Join-Path $root 'Provided_B1-B8') -Filter 'collection_*.png')
$sources=@($sources | Group-Object Name | ForEach-Object { $_.Group[0] })
if(-not $PreviewOnly) {
  $audit=@('file,source_width,source_height,fully_transparent_pixels,partial_alpha_pixels,source_border_pixels,bbox_x,bbox_y,bbox_width,bbox_height')
  foreach($file in $sources) { $audit += [IconExport]::Normalize($file.FullName,(Join-Path $final $file.Name)) }
  $audit | Set-Content -LiteralPath (Join-Path $root 'alpha-audit.csv') -Encoding UTF8
}
$order=@('W1','W2','W3','W4','W5','W6','W7','W8','B1','B2','B3','B4','B5','B6','B7','B8','G1','G2','G3','G4','E1','P1','P2','P3','P4','M1','M2','M3','M4','M5','M6','M7','M8','C025','END')
$paths=@($order | ForEach-Object { $p=Join-Path $final "collection_$_.png"; if(Test-Path -LiteralPath $p){$p} })
$finalAudit=@('file,width,height,mode,fully_transparent_pixels,nontransparent_border_pixels,bbox_x,bbox_y,bbox_width,bbox_height,result')
foreach($p in $paths){$finalAudit += [IconExport]::Audit($p)}
$finalAudit | Set-Content -LiteralPath (Join-Path $root 'final-audit.csv') -Encoding UTF8
[IconExport]::Sheet($paths,(Join-Path $root 'preview.png'),224,4)
[IconExport]::Sheet($paths,(Join-Path $root 'preview_64px.png'),64,8)
Write-Output "Exported $($paths.Count)/35 icons. Final: $final"
