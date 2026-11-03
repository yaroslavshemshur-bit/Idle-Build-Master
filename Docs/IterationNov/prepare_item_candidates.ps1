Add-Type -AssemblyName System.Drawing
$ErrorActionPreference='Stop'
$source='C:\Users\Ya\.codex\generated_images\01a1a2e0-43d0-7263-a5b7-b9e49ea03def\exec-fa25cc0e-51c8-463b-88bb-f5c053ea552b.png'
$warhornSource='C:\Users\Ya\.codex\generated_images\01a1a2e0-43d0-7263-a5b7-b9e49ea03def\exec-33a08620-110a-4837-bd18-9b56dfe29961.png'
$mailSource='C:\Users\Ya\.codex\generated_images\01a1a2e0-43d0-7263-a5b7-b9e49ea03def\exec-81fc6150-e7e8-429a-ae09-bc5c2b1f4137.png'
$out=Join-Path $PSScriptRoot 'ItemArtCandidates'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$items=@(
 @('goblin-warhorn','Гоблинский рог','Head'),@('raider-blade','Клинок налётчика','Weapon'),@('quarry-mail','Кольчуга карьера','Chest'),@('citadel-greaves','Поножи цитадели','Boots'),
 @('amber-bough','Янтарная ветвь','Weapon'),@('grove-crown','Корона рощи','Head'),@('frostguard','Морозный страж','Chest'),@('winterstep','Зимний шаг','Boots'),
 @('sunstone-edge','Клинок солнца','Weapon'),@('solar-focus','Солнечный фокус','Accessory'),@('elder-root','Древний корень','Gloves'),@('ruin-helm','Шлем руин','Head')
)
$atlas=[System.Drawing.Bitmap]::new($source)
$warhorn=[System.Drawing.Bitmap]::new($warhornSource)
$mail=[System.Drawing.Bitmap]::new($mailSource)
$sheet=[System.Drawing.Bitmap]::new(960,660)
$g=[System.Drawing.Graphics]::FromImage($sheet)
$font=[System.Drawing.Font]::new('Arial',14)
$small=[System.Drawing.Font]::new('Arial',10)
$g.Clear([System.Drawing.Color]::FromArgb(40,36,45))
$g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$qa=@()
try {
 for($i=0;$i -lt 12;$i++) {
  $col=$i%4;$row=[int][Math]::Floor($i/4)
  $srcImage=if($i -eq 0){$warhorn}elseif($i -eq 2){$mail}else{$atlas}
  if($i -eq 0 -or $i -eq 2){$x0=0;$x1=$srcImage.Width-1;$y0=0;$y1=$srcImage.Height-1}
  else {$x0=[int]($atlas.Width*$col/4);$x1=[int]($atlas.Width*($col+1)/4)-1;$y0=[int]($atlas.Height*$row/3);$y1=[int]($atlas.Height*($row+1)/3)-1}
  $l=$x1;$t=$y1;$r=$x0;$b=$y0
  for($y=$y0;$y -le $y1;$y++) {for($x=$x0;$x -le $x1;$x++) {if(($i -ne 5 -or $y -le 690) -and $srcImage.GetPixel($x,$y).A -gt 20){$l=[Math]::Min($l,$x);$t=[Math]::Min($t,$y);$r=[Math]::Max($r,$x);$b=[Math]::Max($b,$y)}}}
  if($r -lt $l){throw "Empty cell $i"}
  $pad=2;$w=$r-$l+1;$h=$b-$t+1
  $icon=[System.Drawing.Bitmap]::new($w+2*$pad,$h+2*$pad,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $ig=[System.Drawing.Graphics]::FromImage($icon)
  try {
   $ig.Clear([System.Drawing.Color]::Transparent)
   $ig.DrawImage($srcImage,[System.Drawing.Rectangle]::new($pad,$pad,$w,$h),[System.Drawing.Rectangle]::new($l,$t,$w,$h),[System.Drawing.GraphicsUnit]::Pixel)
   $icon.Save((Join-Path $out ('item_'+$items[$i][0]+'.png')),[System.Drawing.Imaging.ImageFormat]::Png)
   $bx=$col*240;$by=$row*220
   $g.FillRectangle([System.Drawing.Brushes]::SlateGray,$bx+10,$by+10,220,205)
   $g.DrawImage($icon,[System.Drawing.Rectangle]::new($bx+30,$by+20,128,128))
   $g.DrawImage($icon,[System.Drawing.Rectangle]::new($bx+167,$by+80,64,64))
   $g.DrawString($items[$i][1],$font,[System.Drawing.Brushes]::White,$bx+18,$by+160)
   $g.DrawString($items[$i][2],$small,[System.Drawing.Brushes]::White,$bx+18,$by+185)
   $g.DrawString('64 px',$small,[System.Drawing.Brushes]::White,$bx+169,$by+146)
   $qa += [pscustomobject]@{id=$items[$i][0];slot=$items[$i][2];captionRu=$items[$i][1];source=if($i -eq 0){'warhorn'}elseif($i -eq 2){'quarry-mail'}else{'atlas'};sourceBounds="$l,$t,$r,$b";fileSize="$(($w+2*$pad))x$(($h+2*$pad))";edgeMargin=$pad}
  } finally {$ig.Dispose();$icon.Dispose()}
 }
 $sheet.Save((Join-Path $out 'ApprovalBoard.png'),[System.Drawing.Imaging.ImageFormat]::Png)
 $qa | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $out 'QA.json') -Encoding utf8
} finally {$font.Dispose();$small.Dispose();$g.Dispose();$sheet.Dispose();$atlas.Dispose();$warhorn.Dispose();$mail.Dispose()}
