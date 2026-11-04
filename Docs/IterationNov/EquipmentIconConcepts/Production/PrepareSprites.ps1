Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class EquipmentAlphaBounds {
    public static int[] Measure(Bitmap bitmap) {
        var data = bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try {
            byte[] bytes = new byte[data.Stride * data.Height];
            Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
            int left=bitmap.Width,right=-1,top=bitmap.Height,bottom=-1,transparent=0,partial=0,visible=0;
            for(int y=0;y<bitmap.Height;y++) for(int x=0;x<bitmap.Width;x++) {
                byte alpha=bytes[y*data.Stride+x*4+3];
                if(alpha==0){transparent++;continue;}
                visible++; if(alpha<255)partial++;
                // Ignore invisible alpha noise only when locating the contour, never rewrite RGBA.
                if(alpha>=8){if(x<left)left=x;if(x>right)right=x;if(y<top)top=y;if(y>bottom)bottom=y;}
            }
            left=Math.Max(0,left-2);top=Math.Max(0,top-2);
            right=Math.Min(bitmap.Width-1,right+2);bottom=Math.Min(bitmap.Height-1,bottom+2);
            return new int[]{left,top,right-left+1,bottom-top+1,transparent,partial,visible};
        } finally { bitmap.UnlockBits(data); }
    }
}
'@ -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives
$root = Split-Path $PSScriptRoot -Parent
$sources = Join-Path $PSScriptRoot 'Sources'
$final = Join-Path $root 'Final'
New-Item -ItemType Directory -Force -Path $sources,$final | Out-Null
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'GeneratedSources.json') -Raw | ConvertFrom-Json
$report = @()
foreach($item in $manifest) {
    $source = Join-Path $sources ($item.name + '.png')
    if(Test-Path -LiteralPath $item.path) { Copy-Item -LiteralPath $item.path -Destination $source -Force }
    elseif(!(Test-Path -LiteralPath $source)) { throw ('Source PNG not found: '+$item.name) }
    $bitmap = [Drawing.Bitmap]::FromFile($source)
    try {
        $stats = [EquipmentAlphaBounds]::Measure($bitmap)
        $left=$stats[0]; $top=$stats[1]; $transparent=$stats[4]; $partial=$stats[5]; $visible=$stats[6]
        if($transparent -eq 0 -or $visible -eq 0){throw ('Missing transparency or subject: '+$item.name)}
        $bounds=[Drawing.Rectangle]::new($left,$top,$stats[2],$stats[3])
        # Crop invisible exterior noise, keeping 2 px around alpha>=8 contour for antialiasing.
        # All RGBA inside that rectangle stays byte-for-byte unchanged; no erosion or alpha threshold.
        $cropped=$bitmap.Clone($bounds,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try { $cropped.Save((Join-Path $final ($item.name+'.png')),[Drawing.Imaging.ImageFormat]::Png) }
        finally { $cropped.Dispose() }
        $report += [pscustomobject]@{name=$item.name;width=$bounds.Width;height=$bounds.Height;sourceWidth=$bitmap.Width;sourceHeight=$bitmap.Height;transparentPixels=$transparent;antialiasedPixels=$partial;left=$left;top=$top}
    } finally { $bitmap.Dispose() }
}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'AlphaReport.json') -Encoding utf8
Write-Output ('Prepared '+$report.Count+' transparent sprites without repainting or alpha removal.')
