Add-Type -AssemblyName System.Drawing
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$ui = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI'
$screen = [Drawing.Bitmap]::FromFile((Join-Path $repo 'Docs/UI/Verification/Screenshots/Equipment-EN-1206.png'))
$frame = [Drawing.Bitmap]::FromFile((Join-Path $ui 'EquipmentScreen/Owner/equipment_icon_back_uncommon.png'))
$items = @(
    @{label='Текущая иконка'; path=(Join-Path $ui 'EquipmentIcons/item_procedural_head.png')},
    @{label='Атака'; path=(Join-Path $PSScriptRoot 'head_strength.png')},
    @{label='Защита'; path=(Join-Path $PSScriptRoot 'head_vitality.png')},
    @{label='Скорость атаки'; path=(Join-Path $PSScriptRoot 'head_agility.png')},
    @{label='Меткость · предложение'; path=(Join-Path $PSScriptRoot 'head_dexterity.png')}
)
# Alpha bounds affect only placement in this comparison. Source PNGs stay intact.
function Get-VisibleBounds($bitmap) {
    $rect = [Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height)
    $data = $bitmap.LockBits($rect,[Drawing.Imaging.ImageLockMode]::ReadOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $bytes = [byte[]]::new($data.Stride * $data.Height)
        [Runtime.InteropServices.Marshal]::Copy($data.Scan0,$bytes,0,$bytes.Length)
        $left=$bitmap.Width; $right=-1; $top=$bitmap.Height; $bottom=-1
        for($y=0;$y -lt $bitmap.Height;$y++) {
            for($x=0;$x -lt $bitmap.Width;$x++) {
                if($bytes[$y*$data.Stride+$x*4+3] -gt 0) {
                    if($x -lt $left){$left=$x}; if($x -gt $right){$right=$x}
                    if($y -lt $top){$top=$y}; if($y -gt $bottom){$bottom=$y}
                }
            }
        }
        return [Drawing.Rectangle]::new($left,$top,$right-$left+1,$bottom-$top+1)
    } finally { $bitmap.UnlockBits($data) }
}
function Draw-Icon($g,$bitmap,$bounds,[float]$x,[float]$y,[float]$w,[float]$h) {
    $scale=[Math]::Min($w/$bounds.Width,$h/$bounds.Height)
    $dw=$bounds.Width*$scale; $dh=$bounds.Height*$scale
    $dest=[Drawing.RectangleF]::new($x+($w-$dw)/2,$y+($h-$dh)/2,$dw,$dh)
    $g.DrawImage($bitmap,$dest,$bounds,[Drawing.GraphicsUnit]::Pixel)
}
$sheet=[Drawing.Bitmap]::new(1206,1650)
$g=[Drawing.Graphics]::FromImage($sheet)
$font=[Drawing.Font]::new('Arial',19,[Drawing.FontStyle]::Bold)
$small=[Drawing.Font]::new('Arial',16)
$tan=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(222,203,184))
try {
    $g.Clear([Drawing.Color]::FromArgb(24,28,38))
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.DrawString('ГОЛОВА / существующие рисунки / согласование направления',$font,[Drawing.Brushes]::White,24,18)
    $g.DrawImage($screen,[Drawing.Rectangle]::new(0,70,1206,1174),[Drawing.Rectangle]::new(0,1245,1206,1124),[Drawing.GraphicsUnit]::Pixel)

    $g.FillRectangle($tan,22,215,1162,1015)
    for($i=0;$i -lt 5;$i++) {
        $item=$items[$i]; $bitmap=[Drawing.Bitmap]::FromFile($item.path)
        try {
            $bounds=Get-VisibleBounds $bitmap
            $x=@(27,416,807)[$i%3]; $y=if($i -lt 3){270}else{775}
            $g.DrawString($item.label,$font,[Drawing.Brushes]::Black,$x,$y-36)
            $g.DrawImage($screen,[Drawing.Rectangle]::new($x,$y,372,440),[Drawing.Rectangle]::new(416,1404,372,440),[Drawing.GraphicsUnit]::Pixel)
            $g.DrawImage($frame,[Drawing.Rectangle]::new($x+10,$y+72,153,138))
            Draw-Icon $g $bitmap $bounds ($x+19) ($y+79) 135 124
            $ex=22+$i*238
            $g.DrawString($(if($i -eq 4){'Меткость'}else{$item.label}),$small,[Drawing.Brushes]::White,$ex,1325)
            $g.DrawImage($frame,[Drawing.Rectangle]::new($ex,1368,224,202))
            Draw-Icon $g $bitmap $bounds ($ex+12) 1376 200 184
        } finally { $bitmap.Dispose() }
    }
    $g.FillRectangle($tan,802,730,380,490)
    $g.DrawString("Рисунки без перерисовки`n`nОдинаковая редкость:`nUncommon`nОдинаковые рамка и фон`n`nКарточки: 372 × 440 px`nИконка: до 135 × 124 px`nМасштаб кадра: 1:1",$small,[Drawing.Brushes]::Black,820,790)
    $g.DrawString('УВЕЛИЧЕНИЕ КРАЁВ ×1,48 / тот же фон ячейки',$font,[Drawing.Brushes]::White,24,1270)
    $g.DrawString('Подтвердить: общий визуальный язык и четвёртое семейство «Меткость».',$small,[Drawing.Brushes]::White,24,1600)
    $sheet.Save((Join-Path $PSScriptRoot 'HeadApproval.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally {
    $g.Dispose(); $sheet.Dispose(); $screen.Dispose(); $frame.Dispose()
    $font.Dispose(); $small.Dispose(); $tan.Dispose()
}
