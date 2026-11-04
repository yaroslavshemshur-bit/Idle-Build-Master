Add-Type -AssemblyName System.Drawing
$root=Split-Path $PSScriptRoot -Parent
$repo=(Resolve-Path -LiteralPath (Join-Path $root '../../..')).Path
$frame=[Drawing.Bitmap]::FromFile((Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/EquipmentScreen/Owner/equipment_icon_back_uncommon.png'))
$slots=@('weapon','head','chest','gloves','boots','accessory')
$slotLabels=@('Оружие','Голова','Корпус','Перчатки','Обувь','Аксессуар')
$families=@('attack','defense','attack_speed','accuracy')
$familyLabels=@('Атака','Защита','Скорость атаки','Меткость')
$colors=@('#ff3025','#18d73b','#24bfff','#ffc521')
$sheet=[Drawing.Bitmap]::new(960,1130)
$g=[Drawing.Graphics]::FromImage($sheet)
$qa=[Drawing.Bitmap]::new(1440,1270)
$q=[Drawing.Graphics]::FromImage($qa)
$font=[Drawing.Font]::new('Arial',16,[Drawing.FontStyle]::Bold)
$small=[Drawing.Font]::new('Arial',11)
function DrawFit($graphics,$bmp,[float]$x,[float]$y,[float]$w,[float]$h) {
    $s=[Math]::Min($w/$bmp.Width,$h/$bmp.Height)
    $dw=$bmp.Width*$s; $dh=$bmp.Height*$s
    $graphics.DrawImage($bmp,[Drawing.RectangleF]::new($x+($w-$dw)/2,$y+($h-$dh)/2,$dw,$dh))
}
try {
    foreach($graphics in @($g,$q)) {
        $graphics.Clear([Drawing.Color]::FromArgb(24,28,38))
        $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    }
    $g.DrawString('ЭКИПИРОВКА / 24 варианта / стиль V6',$font,[Drawing.Brushes]::White,20,12)
    $q.DrawString('ПРОВЕРКА КРАЁВ / тёмный и светлый фон / те же PNG',$font,[Drawing.Brushes]::White,20,12)
    for($c=0;$c -lt 4;$c++) {
        $brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($colors[$c]))
        try{$g.DrawString($familyLabels[$c],$font,$brush,(170+$c*192),56)}finally{$brush.Dispose()}
    }
    for($r=0;$r -lt 6;$r++) {
        $y=95+$r*165
        $g.DrawString($slotLabels[$r],$font,[Drawing.Brushes]::White,18,($y+51))
        for($c=0;$c -lt 4;$c++) {
            $name=$slots[$r]+'_'+$families[$c]
            $path=Join-Path $root ('Final/'+$name+'.png')
            if(!(Test-Path -LiteralPath $path)){continue}
            $bmp=[Drawing.Bitmap]::FromFile($path)
            try {
                $x=170+$c*192
                $g.DrawImage($frame,[Drawing.Rectangle]::new($x,$y,153,138))
                DrawFit $g $bmp ($x+9) ($y+7) 135 124
                $qx=$c*360+10; $qy=$r*200+65
                $q.DrawString($name,$small,[Drawing.Brushes]::White,$qx,($qy-22))
                $q.FillRectangle([Drawing.Brushes]::Black,$qx,$qy,170,166)
                $q.FillRectangle([Drawing.Brushes]::White,($qx+170),$qy,170,166)
                DrawFit $q $bmp ($qx+7) ($qy+7) 156 152
                DrawFit $q $bmp ($qx+177) ($qy+7) 156 152
            } finally {$bmp.Dispose()}
        }
    }
    $g.DrawString('Игровые ячейки 153 × 138 px · одинаковые рамка, фон и редкость',$small,[Drawing.Brushes]::White,20,1090)
    $sheet.Save((Join-Path $root 'EquipmentFinal-6x4.png'),[Drawing.Imaging.ImageFormat]::Png)
    $qa.Save((Join-Path $PSScriptRoot 'EdgeReview.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally {$g.Dispose();$q.Dispose();$sheet.Dispose();$qa.Dispose();$frame.Dispose();$font.Dispose();$small.Dispose()}
