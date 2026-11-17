$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sourceRoot = Split-Path -Parent $PSScriptRoot
$finalRoot = Join-Path $sourceRoot 'Final-Processed'
New-Item -ItemType Directory -Force -Path $finalRoot | Out-Null
$files = @('01-combat.png','02-powers.png','03-equipment.png','04-rebirth.png')
$originalHashes = @{}
foreach($file in $files) { $originalHashes[$file] = (Get-FileHash -LiteralPath (Join-Path $sourceRoot $file) -Algorithm SHA256).Hash }
$code = @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class StoreScreenshotFinish
{
    public static double[] Process(string sourcePath, string targetPath)
    {
        using(var source = new Bitmap(sourcePath))
        using(var output = new Bitmap(source.Width,source.Height,PixelFormat.Format24bppRgb))
        {
            if(source.Width != 1080 || source.Height != 1920)
                throw new InvalidOperationException("Expected original 1080x1920 capture.");
            var rect = new Rectangle(0,0,source.Width,source.Height);
            var read = source.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            int stride=read.Stride,w=source.Width,h=source.Height;
            var input=new byte[stride*h];
            Marshal.Copy(read.Scan0,input,0,input.Length);
            source.UnlockBits(read);
            var graded=new double[input.Length];
            // Endpoint-preserving S-curve; modest saturation with a gamut limit.
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                int i=y*stride+x*3;
                double b=input[i]/255.0,g=input[i+1]/255.0,r=input[i+2]/255.0;
                b=Tone(b);g=Tone(g);r=Tone(r);
                double l=.2126*r+.7152*g+.0722*b;
                double saturation=1.035;
                saturation=Limit(l,r-l,saturation);
                saturation=Limit(l,g-l,saturation);
                saturation=Limit(l,b-l,saturation);
                graded[i]=(l+(b-l)*saturation)*255;
                graded[i+1]=(l+(g-l)*saturation)*255;
                graded[i+2]=(l+(r-l)*saturation)*255;
            }
            var pixels=new byte[input.Length];
            double total=0,max=0;
            // Very mild 3x3 Gaussian unsharp pass, capped at two channel levels.
            // No resampling, cropping, geometric changes, or replacement pixels.
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) for(int c=0;c<3;c++)
            {
                int i=y*stride+x*3+c;
                double sum=0;
                for(int dy=-1;dy<=1;dy++) for(int dx=-1;dx<=1;dx++)
                {
                    int py=Math.Max(0,Math.Min(h-1,y+dy)),px=Math.Max(0,Math.Min(w-1,x+dx));
                    int weight=(dx==0?2:1)*(dy==0?2:1);
                    sum+=graded[py*stride+px*3+c]*weight;
                }
                double detail=Math.Max(-2,Math.Min(2,.12*(graded[i]-sum/16)));
                double value=Math.Max(0,Math.Min(255,graded[i]+detail));
                // Keep an existing non-endpoint channel off new clipped endpoints.
                if(input[i]>0 && input[i]<255)value=Math.Max(1,Math.Min(254,value));
                pixels[i]=(byte)Math.Round(value,MidpointRounding.AwayFromZero);
                double delta=Math.Abs(pixels[i]-input[i]);total+=delta;max=Math.Max(max,delta);
            }
            var write=output.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format24bppRgb);
            if(write.Stride!=stride) throw new InvalidOperationException("Unexpected stride.");
            Marshal.Copy(pixels,0,write.Scan0,pixels.Length);
            output.UnlockBits(write);
            output.Save(targetPath,ImageFormat.Png);
            return new[]{total/(w*h*3),max};
        }
    }
    static double Tone(double x) => x + .075*(x-.5)*4*x*(1-x);
    static double Limit(double luminance,double chroma,double saturation)
    {
        if(chroma>0) return Math.Min(saturation,(1-luminance)/chroma);
        if(chroma<0) return Math.Min(saturation,luminance/-chroma);
        return saturation;
    }
}
'@
if(-not ('StoreScreenshotFinish' -as [type])) {
    $drawingReferences = @([System.Drawing.Bitmap].Assembly.Location,[System.Drawing.Rectangle].Assembly.Location)
    $drawingReferences += @([System.Drawing.Bitmap].GetInterfaces() | ForEach-Object { $_.Assembly.Location } | Where-Object { $_ -match 'System.Private.Windows' })
    Add-Type -TypeDefinition $code -ReferencedAssemblies @($drawingReferences | Select-Object -Unique)
}
$results = @()
foreach($file in $files) {
    $inputPath = Join-Path $sourceRoot $file
    $outputPath = Join-Path $finalRoot $file
    $difference = [StoreScreenshotFinish]::Process($inputPath,$outputPath)
    $check = [System.Drawing.Image]::FromFile($outputPath)
    $bytes = (Get-Item -LiteralPath $outputPath).Length
    if($check.Width -ne 1080 -or $check.Height -ne 1920 -or $bytes -ge 8MB) { throw "Invalid output: $file" }
    if((Get-FileHash -LiteralPath $inputPath -Algorithm SHA256).Hash -ne $originalHashes[$file]) { throw "Original changed: $file" }
    $results += [pscustomobject]@{
        file=$file; width=$check.Width; height=$check.Height; pixelFormat=$check.PixelFormat.ToString()
        bytes=$bytes;meanAbsoluteChannelChange=[Math]::Round($difference[0],3);maximumChannelChange=$difference[1]
        originalSha256=$originalHashes[$file]; outputSha256=(Get-FileHash -LiteralPath $outputPath -Algorithm SHA256).Hash
    }
    $check.Dispose()
}
$preview = [System.Drawing.Bitmap]::new(1120,560,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
$graphics = [System.Drawing.Graphics]::FromImage($preview)
$graphics.Clear([System.Drawing.Color]::FromArgb(24,29,42))
$graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$font = [System.Drawing.Font]::new('Arial',12,[System.Drawing.FontStyle]::Bold)
$labels = @('01  COMBAT & HERO','02  POWERS','03  EQUIPMENT','04  REBIRTH')
for($i=0;$i -lt 4;$i++) {
    $img=[System.Drawing.Image]::FromFile((Join-Path $finalRoot $files[$i]))
    $graphics.DrawString($labels[$i],$font,[System.Drawing.Brushes]::White,($i*280+12),14)
    $graphics.DrawImage($img,[System.Drawing.Rectangle]::new(($i*280+10),48,270,480))
    $img.Dispose()
}
$preview.Save((Join-Path $finalRoot 'preview.jpg'),[System.Drawing.Imaging.ImageFormat]::Jpeg)
$graphics.Dispose(); $preview.Dispose()

$comparison=[System.Drawing.Bitmap]::new(1104,1004,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
$graphics=[System.Drawing.Graphics]::FromImage($comparison)
$graphics.Clear([System.Drawing.Color]::FromArgb(24,29,42))
$graphics.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$graphics.DrawString('ORIGINAL',$font,[System.Drawing.Brushes]::White,12,12)
$graphics.DrawString('FINAL - SUBTLE FINISH',$font,[System.Drawing.Brushes]::White,564,12)
$before=[System.Drawing.Image]::FromFile((Join-Path $sourceRoot $files[0]))
$after=[System.Drawing.Image]::FromFile((Join-Path $finalRoot $files[0]))
$graphics.DrawImage($before,[System.Drawing.Rectangle]::new(6,38,540,960))
$graphics.DrawImage($after,[System.Drawing.Rectangle]::new(558,38,540,960))
$comparison.Save((Join-Path $finalRoot 'before-after.jpg'),[System.Drawing.Imaging.ImageFormat]::Jpeg)
$before.Dispose();$after.Dispose();$font.Dispose();$graphics.Dispose();$comparison.Dispose()

$zipPath = Join-Path $finalRoot 'Reborn-Stronger-Google-Play-Final.zip'
Compress-Archive -LiteralPath @($files | ForEach-Object { Join-Path $finalRoot $_ }) -DestinationPath $zipPath -Force
[pscustomobject]@{
    method='Deterministic pixel filters; no generative image editing'
    recipe=[pscustomobject]@{toneCurveStrength=.075;saturation=1.035;unsharpAmount=.12;unsharpGaussianKernel='1 2 1 / 2 4 2 / 1 2 1, sum 16';unsharpMaximumChannelDelta=2;geometry='Unchanged';dimensions='1080x1920';newEndpointClippingPrevented=$true}
    originalsPreserved=$true
    verification=$results
    zip='Reborn-Stronger-Google-Play-Final.zip'
} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $finalRoot 'processing-manifest.json') -Encoding utf8
$results | Format-Table file,width,height,bytes,meanAbsoluteChannelChange,maximumChannelChange

