$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public static class PowerSlotPackaging {
    public static void Export(string source, string output) {
        using (var input = new Bitmap(source)) {
            int x0=0, x1=input.Width-1, y0=0, y1=input.Height-1;
            while(input.GetPixel(x0,input.Height/2).A<250) x0++;
            while(input.GetPixel(x1,input.Height/2).A<250) x1--;
            while(input.GetPixel(input.Width/2,y0).A<250) y0++;
            while(input.GetPixel(input.Width/2,y1).A<250) y1--;
            using(var result = new Bitmap(1608,408,PixelFormat.Format32bppArgb)) {
                using(var g=Graphics.FromImage(result)) {
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(input,new Rectangle(4,4,1600,400),new Rectangle(x0,y0,x1-x0+1,y1-y0+1),GraphicsUnit.Pixel);
                }
                // Crop to the main rounded silhouette; remove exterior generator scraps.
                const double radius=43;
                for(int y=0;y<408;y++) for(int x=0;x<1608;x++) {
                    double qx=Math.Abs(x+0.5-804)-(800-radius);
                    double qy=Math.Abs(y+0.5-204)-(200-radius);
                    double d=Math.Sqrt(Math.Pow(Math.Max(qx,0),2)+Math.Pow(Math.Max(qy,0),2))+Math.Min(Math.Max(qx,qy),0)-radius;
                    double coverage=Math.Max(0,Math.Min(1,0.5-d));
                    var c=result.GetPixel(x,y);
                    int a=(int)Math.Round(c.A*coverage);
                    result.SetPixel(x,y,a==0?Color.Transparent:Color.FromArgb(a,c.R,c.G,c.B));
                }
                result.Save(output,ImageFormat.Png);
            }
        }
    }
    public static void Preview(string[] files,string output) {
        using(var result=new Bitmap(840,6*224)) using(var g=Graphics.FromImage(result)) {
            g.Clear(Color.FromArgb(37,42,50));
            for(int i=0;i<files.Length;i++) using(var sprite=new Bitmap(files[i]))
                g.DrawImage(sprite,new Rectangle(16,i*224+10,808,205));
            result.Save(output,ImageFormat.Jpeg);
        }
    }
    public static string Check(string path) {
        using(var im=new Bitmap(path)) {
            int clear=0, partial=0, opaque=0;
            for(int y=0;y<im.Height;y++) for(int x=0;x<im.Width;x++) {
                int a=im.GetPixel(x,y).A;
                if(a==0)clear++; else if(a==255)opaque++; else partial++;
                if((x<3||y<3||x>=im.Width-3||y>=im.Height-3)&&a!=0)
                    throw new Exception("Exterior pixel in "+path);
            }
            if(clear==0||opaque==0)throw new Exception("Invalid alpha "+path);
            return "1608x408 RGBA; transparent="+clear+"; antialiased="+partial+"; opaque="+opaque+"; exterior clear";
        }
    }
}
'@
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'generation.json') -Raw | ConvertFrom-Json
$files = @()
$checks = @()
foreach($variant in $manifest.variants) {
    $target = Join-Path $PSScriptRoot $variant.file
    [PowerSlotPackaging]::Export($variant.generated_path,$target)
    $files += $target
    $checks += [PSCustomObject]@{file=$variant.file;result=[PowerSlotPackaging]::Check($target)}
}
[PowerSlotPackaging]::Preview([string[]]$files,(Join-Path $PSScriptRoot 'preview.jpg'))
$checks | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'verification.json') -Encoding UTF8
$checks | Format-Table -AutoSize
