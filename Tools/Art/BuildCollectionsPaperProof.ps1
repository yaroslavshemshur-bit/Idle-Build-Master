param([string]$OutputDirectory = 'MAterials/UI Screens/Collections/PaperProof_R07')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$out = Join-Path $repo $OutputDirectory
[IO.Directory]::CreateDirectory($out) | Out-Null
$project = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
$cache = @{}
$fonts = [Drawing.Text.PrivateFontCollection]::new()
$fonts.AddFontFile((Join-Path $project 'Art/UI/HeroScreen/Fonts/NunitoSans-800.ttf'))
$fonts.AddFontFile((Join-Path $project 'Art/UI/HeroScreen/Fonts/RobotoCondensed-600.ttf'))
$heading = @($fonts.Families | Where-Object Name -Match 'Nunito')[0]
$body = @($fonts.Families | Where-Object Name -Match 'Roboto')[0]
if (!$heading -or !$body) { throw 'Project font families not found.' }
$ink = [Drawing.ColorTranslator]::FromHtml('#111940')
$muted = [Drawing.ColorTranslator]::FromHtml('#505475')
$green = [Drawing.ColorTranslator]::FromHtml('#23712A')
$hero = 'Art/UI/HeroScreen/Owner/'
$settings = 'Art/UI/Settings/Owner/'

function Asset([string]$path) {
    if (!$cache.ContainsKey($path)) {
        $source=Join-Path $project $path
        if([IO.Path]::IsPathRooted($path)){$source=$path}
        $cache[$path] = [Drawing.Bitmap]::new($source)
    }
    return $cache[$path]
}
function Surface([int]$w, [int]$h) {
    $b = [Drawing.Bitmap]::new($w,$h)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    return @{bitmap=$b; g=$g}
}
function Slice($g,[string]$path,[int]$x,[int]$y,[int]$w,[int]$h,[int]$border,[double]$edgeScale=1) {
    $img=Asset $path
    $edge=[int][Math]::Min([Math]::Min($w/2,$h/2),$border*$edgeScale)
    $sx=@(0,$border,($img.Width-$border),$img.Width)
    $sy=@(0,$border,($img.Height-$border),$img.Height)
    $dx=@($x,($x+$edge),($x+$w-$edge),($x+$w))
    $dy=@($y,($y+$edge),($y+$h-$edge),($y+$h))
    for($i=0;$i -lt 3;$i++){for($j=0;$j -lt 3;$j++){
        $dst=[Drawing.Rectangle]::new($dx[$i],$dy[$j],($dx[$i+1]-$dx[$i]),($dy[$j+1]-$dy[$j]))
        if($dst.Width -gt 0 -and $dst.Height -gt 0){$g.DrawImage($img,$dst,$sx[$i],$sy[$j],($sx[$i+1]-$sx[$i]),($sy[$j+1]-$sy[$j]),[Drawing.GraphicsUnit]::Pixel)}
    }}
}
function Icon($g,[string]$path,[int]$x,[int]$y,[int]$w,[int]$h,[bool]$dim=$false) {
    $img=Asset $path
    if($path -match 'Art/UI/(EnemyPortraits|CollectionIcons|EquipmentIcons)/'){
        $key='visible:'+ $path
        if(!$cache.ContainsKey($key)){
            $minX=$img.Width;$minY=$img.Height;$maxX=-1;$maxY=-1
            for($py=0;$py -lt $img.Height;$py++){for($px=0;$px -lt $img.Width;$px++){
                if($img.GetPixel($px,$py).A -gt 0){$minX=[Math]::Min($minX,$px);$minY=[Math]::Min($minY,$py);$maxX=[Math]::Max($maxX,$px);$maxY=[Math]::Max($maxY,$py)}
            }}
            if($maxX -ge $minX){
                $minX=[Math]::Max(0,$minX-1);$minY=[Math]::Max(0,$minY-1);$maxX=[Math]::Min($img.Width-1,$maxX+1);$maxY=[Math]::Min($img.Height-1,$maxY+1)
                $rect=[Drawing.Rectangle]::new($minX,$minY,($maxX-$minX+1),($maxY-$minY+1))
                $cache[$key]=$img.Clone($rect,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
            }else{$cache[$key]=$img.Clone()}
        }
        $img=$cache[$key]
    }
    $scale=[Math]::Min($w/[double]$img.Width,$h/[double]$img.Height)
    $iw=[int]($img.Width*$scale);$ih=[int]($img.Height*$scale)
    $rect=[Drawing.Rectangle]::new(($x+($w-$iw)/2),($y+($h-$ih)/2),$iw,$ih)
    if($dim){
        $matrix=[Drawing.Imaging.ColorMatrix]::new()
        $matrix.Matrix00=.35;$matrix.Matrix11=.35;$matrix.Matrix22=.35
        $attr=[Drawing.Imaging.ImageAttributes]::new();$attr.SetColorMatrix($matrix)
        $g.DrawImage($img,$rect,0,0,$img.Width,$img.Height,[Drawing.GraphicsUnit]::Pixel,$attr);$attr.Dispose()
    } else { $g.DrawImage($img,$rect) }
}
function Label($g,[string]$value,[int]$x,[int]$y,[int]$w,[int]$h,[int]$size=34,$color=$ink,[bool]$bold=$false,[bool]$center=$false) {
    $family=$body;if($bold){$family=$heading}
    $font=[Drawing.Font]::new($family,$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
    $brush=[Drawing.SolidBrush]::new($color)
    $format=[Drawing.StringFormat]::new()
    $format.LineAlignment=[Drawing.StringAlignment]::Center
    if($center){$format.Alignment=[Drawing.StringAlignment]::Center}
    $format.Trimming=[Drawing.StringTrimming]::None
    $g.DrawString($value,$font,$brush,[Drawing.RectangleF]::new($x,$y,$w,$h),$format)
    $format.Dispose();$brush.Dispose();$font.Dispose()
}
function Panel($g,[int]$x,[int]$y,[int]$w,[int]$h) {
    Slice $g ($settings+'settings_section_panel.png') $x $y $w $h 98 .34
}
function Button($g,[string]$caption,[int]$x,[int]$y,[int]$w,[int]$h,[bool]$gold=$true,[bool]$disabled=$false) {
    $file=$hero+'Yellow_Button.png';$border=18;$edgeScale=1.5
    if(!$gold){$file=$settings+'settings_segment_unselected.png';$border=30;$edgeScale=1}
    Slice $g $file $x $y $w $h $border $edgeScale
    if($disabled){$brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(125,215,211,204));$g.FillRectangle($brush,$x,$y,$w,$h);$brush.Dispose()}
    Label $g $caption ($x+8) ($y+3) ($w-16) ($h-6) 34 $ink $true $true
}
function Progress($g,[int]$x,[int]$y,[int]$w,[string]$caption,[double]$amount,[bool]$ready=$false) {
    Slice $g ($hero+'Combat_Bar_Back.png') $x $y $w 44 10 1.7
    $path=$hero+'Combat_Readiness_Fill.png';if($ready){$path=$hero+'Combat_HP_Fill.png'}
    # Keep both rounded caps at a fixed size; only the middle stretches.
    $fillWidth=[int](($w-12)*$amount)
    if($fillWidth -gt 0){Slice $g $path ($x+6) ($y+6) $fillWidth 32 8 1.6}
    # Small dark offset makes white counters legible over both fills.
    Label $g $caption ($x+1) ($y+2) $w 42 28 ([Drawing.Color]::Black) $true $true
    Label $g $caption $x $y $w 42 28 ([Drawing.Color]::White) $true $true
}
function BonusStrip($g,[int]$offset=0) {
    Panel $g 24 150 1158 212
    Label $g 'Бонусы коллекций' 48 160 750 46 38 $ink $true
    Label $g 'Уже получено' 48 204 700 32 27 $muted
    $state=$g.Save();$g.SetClip([Drawing.Rectangle]::new(42,244,1122,104))
    $items=@(
        @('EXP +19.61%',($hero+'Exp_icon.png'),340),
        @('VIT +6.15%',($hero+'Effect_Heart.png'),340),
        @('Ресет +2%', 'Art/UI/ResetScreen/Owner/reset_points_icon.png',340),
        @('Перенос экипировки',($hero+'Armor_icon.png'),520)
    )
    $x=42-$offset
    foreach($item in $items){
        Slice $g ($settings+'settings_row_inset.png') $x 244 $item[2] 104 40 .55
        Icon $g $item[1] ($x+18) 266 60 60
        Label $g $item[0] ($x+90) 258 ($item[2]-108) 76 31 $ink $true
        $x+=$item[2]+14
    }
    $g.Restore($state)
}
function Header($g) {
    Slice $g ($hero+'Плашка_название_нижней_панели.png') 30 12 594 120 24 1.4
    Icon $g ($hero+'Cards_Icon.png') 47 20 104 104
    Label $g 'Коллекции' 164 22 440 98 55 ([Drawing.Color]::White) $true
    Slice $g ($hero+'Currency_Holder.png') 824 40 348 70 14 1.3
    Label $g 'Завершено: 1 / 8' 836 44 322 60 30 ([Drawing.Color]::White) $false $true
}
function Filters($g,[bool]$items=$false) {
    $names=@('Все','Фарм','Предметы')
    for($i=0;$i -lt 3;$i++){
        $selected=($i -eq 0 -and !$items) -or ($i -eq 2 -and $items)
        $file='settings_segment_unselected.png';$border=30;$color=$ink
        if($selected){$file='settings_segment_selected.png';$border=17;$color=[Drawing.Color]::White}
        Slice $g ($settings+$file) (36+$i*382) 376 366 72 $border 1.1
        Label $g $names[$i] (42+$i*382) 380 354 64 35 $color $true $true
    }
}
function Footer($g,[int]$count=1) {
    Icon $g 'Resources/InfoPopup/icon_info.png' 40 1120 42 42
    Label $g "Прогресс сохраняется`nпосле ресета" 94 1110 500 66 26 $muted
    Button $g "Забрать всё · $count" 695 1103 476 76
}
function Card($g,[int]$y,[string]$name,[string]$icon,[string]$state,[string]$reward,[int]$mode,[string]$counter='', [double]$amount=0) {
    Panel $g 30 $y 1124 200
    Slice $g (Join-Path $repo 'MAterials/UI Screens/Collections/Assets/Brown_Panel.png') 48 ($y+22) 156 156 12 1.1
    Icon $g $icon 57 ($y+31) 138 138 ($mode -eq 3)
    Label $g $name 226 ($y+4) 510 72 37 $ink $true
    if($mode -eq 0 -or $mode -eq 1){
        Label $g $state 228 ($y+67) 546 48 29 $muted
        Progress $g 228 ($y+145) 494 $counter $amount ($mode -eq 1)
    } else {
        $tx=228;$color=$muted
        if($mode -eq 2 -or $mode -eq 4){Icon $g ($settings+'settings_connected_check.png') 228 ($y+97) 48 45;$tx=286;$color=$green}
        Label $g $state $tx ($y+80) (736-$tx) 108 29 $color
    }
    $rewardParts=$reward -split "`n",2
    Slice $g ($settings+'settings_row_inset.png') 750 ($y+12) 386 176 40 .55
    # A translucent inset, matching the darker reward area in the reference.
    $shade=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(15,60,39,23))
    $shape=[Drawing.Drawing2D.GraphicsPath]::new()
    $rx=754;$ry=$y+16;$rw=378;$rh=168;$d=34
    $shape.AddArc($rx,$ry,$d,$d,180,90);$shape.AddArc(($rx+$rw-$d),$ry,$d,$d,270,90)
    $shape.AddArc(($rx+$rw-$d),($ry+$rh-$d),$d,$d,0,90);$shape.AddArc($rx,($ry+$rh-$d),$d,$d,90,90)
    $shape.CloseFigure();$g.FillPath($shade,$shape);$shape.Dispose();$shade.Dispose()
    Label $g $rewardParts[0] 772 ($y+26) 344 56 29 $muted
    $rewardIcon=$hero+'Exp_icon.png'
    if($rewardParts[1] -match 'VIT'){$rewardIcon=$hero+'Effect_Heart.png'}
    Icon $g $rewardIcon 772 ($y+96) 66 66
    Label $g $rewardParts[1] 852 ($y+89) 264 86 35 $ink $true
}
function BasePanel {
    $s=Surface 1206 1190
    # Existing R01 panel background, no invented replacement texture.
    Slice $s.g ($hero+'Bottom_Back_Simple.png') 0 0 1206 1190 24 1.5
    return $s
}
function MainPanel {
    $s=BasePanel;$g=$s.g;Header $g;BonusStrip $g;Filters $g
    Card $g 464 'Зачистка окраин' 'Art/UI/EnemyPortraits/portrait_goblin.png' 'Достигнуто 3 / 5 · Получено 2' "Награда за этап 3`nEXP +3.03%" 1 '1,000 / 1,000' 1
    Card $g 674 'Страж лагеря' 'Art/UI/EnemyPortraits/portrait_hobgoblin_guard.png' 'Достигнуто 3 / 5 · Получено 3' "Следующая награда`nVIT +4.06%" 0 '172 / 1,000' .172
    Card $g 884 'Оружейный запас' 'Art/UI/CollectionIcons/collection_C004.png' 'Завершено' "Получено`nEXP +16.10%" 2
    $brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#9C8B80'))
    $g.FillRectangle($brush,1170,464,10,621);$brush.Dispose()
    $brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#6E79A0'))
    $g.FillRectangle($brush,1170,464,10,225);$brush.Dispose()
    Footer $g
    return $s
}
function ItemsPanel {
    $s=BasePanel;$g=$s.g;Header $g;BonusStrip $g 460;Filters $g $true
    $item='Art/UI/EquipmentIcons/item_hobgoblin_bulwark.png'
    Card $g 464 'Бастион хобгоблина' $item "Не найден`nНайдите предмет впервые" "Награда`nVIT +10%" 3
    Card $g 674 'Бастион хобгоблина' $item "Найден`nНаграда доступна" "Награда`nVIT +10%" 4
    Card $g 884 'Бастион хобгоблина' $item "Награда получена`nКопии в инвентаре нет" "Получено`nVIT +10%" 2
    Footer $g
    return $s
}
function DetailsPanel {
    $s=BasePanel;$g=$s.g
    Button $g 'Назад' 36 28 244 88 $false
    Label $g 'Страж лагеря' 320 18 826 110 48 $ink $true
    Panel $g 36 146 1124 918
    Slice $g (Join-Path $repo 'MAterials/UI Screens/Collections/Assets/Brown_Panel.png') 60 170 145 145 12 1.1
    Icon $g 'Art/UI/EnemyPortraits/portrait_hobgoblin_guard.png' 68 178 129 129
    Label $g "Побеждайте стражей на этапе 8`nпервой локации." 234 172 866 94 35 $ink
    Label $g 'За всё время: 172 · Достигнуто 3 / 5 · Получено 3' 234 278 866 56 29 $muted
    Progress $g 66 350 1048 '172 / 1,000' .172
    Label $g 'Получено' 66 416 980 48 36 $ink $true
    Icon $g ($hero+'Effect_Heart.png') 66 476 58 58
    Label $g 'VIT +6.15%' 144 472 410 66 36 $ink $true
    Icon $g ($hero+'Armor_icon.png') 580 476 58 58
    Label $g 'Перенос экипировки открыт' 656 474 438 66 30 $ink
    Label $g 'Этапы и награды' 66 578 980 48 36 $ink $true
    $rows=@(
        @('Этап 1 · 1 победа','VIT +1%','Получено'),
        @('Этап 2 · 10 побед','VIT +2.01%','Получено'),
        @('Этап 3 · 100 побед','VIT +3.03% · Перенос экипировки','Получено'),
        @('Этап 4 · 1,000 побед','VIT +4.06%','Впереди')
    )
    $y=642
    foreach($row in $rows){
        $pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(55,125,103,92),2);$g.DrawLine($pen,66,$y,1114,$y);$pen.Dispose()
        Label $g $row[0] 70 ($y+8) 700 44 31 $ink $true
        Label $g $row[1] 70 ($y+48) 760 44 29 $muted
        if($row[2] -eq 'Получено'){Icon $g ($settings+'settings_connected_check.png') 906 ($y+20) 38 38}
        Label $g $row[2] 954 ($y+12) 156 62 27 $muted
        $y+=100
    }
    Label $g 'Этап 5 — ниже по прокрутке' 70 1040 900 28 25 $muted
    $brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#9C8B80'));$g.FillRectangle($brush,1174,150,8,910);$brush.Dispose()
    Button $g 'Источник' 36 1104 510 76 $false
    Button $g 'Нет наград' 616 1104 554 76 $true $true
    return $s
}
function SaveSurface($s,[string]$name) {$s.bitmap.Save((Join-Path $out $name),[Drawing.Imaging.ImageFormat]::Png)}
function Board($panel,[string]$reference,[string]$title,[string]$rightTitle,[string]$note,[string]$file) {
    $s=Surface 2540 1460;$g=$s.g;$g.Clear([Drawing.ColorTranslator]::FromHtml('#E8E9EE'))
    Label $g $title 48 20 2440 70 46 $ink $true
    Label $g 'РЕФЕРЕНС' 48 100 1180 58 31 $muted $true
    Label $g $rightTitle 1290 100 1200 58 31 $muted $true
    $ref=[Drawing.Bitmap]::new((Join-Path $repo $reference))
    # Only the lower Collections panel; combat shell and navigation are outside R07.
    $crop=[Drawing.Rectangle]::new(0,880,$ref.Width,815)
    $height=[int](1206*$crop.Height/$crop.Width)
    $g.DrawImage($ref,[Drawing.Rectangle]::new(40,172,1206,$height),$crop,[Drawing.GraphicsUnit]::Pixel)
    $ref.Dispose()
    $g.DrawImage($panel.bitmap,1290,172)
    Label $g $note 48 1370 2440 70 29 $muted
    SaveSurface $s $file;$g.Dispose();$s.bitmap.Dispose()
}

$main=MainPanel
$items=ItemsPanel
$details=DetailsPanel
SaveSurface $main 'R07_List_Paper.png'
SaveSurface $items 'R07_ItemStates_Paper.png'
SaveSurface $details 'R07_Details_Paper.png'
Board $main 'MAterials/UI Screens/Collections/Collections_All_Mockup.png' 'R07 · Список коллекций: сравнение оформления' 'ОБНОВЛЁННАЯ БУМАЖНАЯ СБОРКА' 'Без Unity. Кнопки в карточках убраны. Награда занимает правую область с затемнением. Коричневая панель предоставлена владельцем.' 'R07_01_List_Comparison.png'
Board $items 'MAterials/UI Screens/Collections/Collections_Items_States_Mockup.png' 'R07 · Предметы: проверка трёх состояний' 'ТРИ СОСТОЯНИЯ ОДНОЙ КОЛЛЕКЦИИ' 'Справа один и тот же предмет в разных состояниях для сравнения, не единый игровой список. Лента бонусов прокручена вправо.' 'R07_02_States_Comparison.png'
Board $details 'MAterials/UI Screens/Collections/Collections_All_Mockup.png' 'R07 · Детали: применение того же оформления' 'ДЕТАЛИ · ПРЕДЛОЖЕНИЕ' 'Отдельного референса деталей нет: слева общий образец стиля. Справа предложение на тех же ассетах, без запуска Unity.' 'R07_03_Details_Comparison.png'

# Show every bonus including the last cell, without changing the in-panel viewport.
$ribbon=Surface 1620 390;$ribbon.g.Clear([Drawing.ColorTranslator]::FromHtml('#E8E9EE'))
Label $ribbon.g 'Горизонтальная лента · полный состав' 32 8 1540 60 36 $ink $true
$strip=Surface 1206 1190;BonusStrip $strip.g 0
$ribbon.g.DrawImage($strip.bitmap,[Drawing.Rectangle]::new(20,80,1206,126),[Drawing.Rectangle]::new(0,236,1206,126),[Drawing.GraphicsUnit]::Pixel)
$strip.g.Clear([Drawing.Color]::Transparent);BonusStrip $strip.g 460
$ribbon.g.DrawImage($strip.bitmap,[Drawing.Rectangle]::new(390,225,1206,126),[Drawing.Rectangle]::new(0,236,1206,126),[Drawing.GraphicsUnit]::Pixel)
SaveSurface $ribbon 'R07_04_BonusScroll_Positions.png'
foreach($s in @($main,$items,$details,$ribbon,$strip)){$s.g.Dispose();$s.bitmap.Dispose()}
foreach($img in $cache.Values){$img.Dispose()};$fonts.Dispose()
Write-Output $out
