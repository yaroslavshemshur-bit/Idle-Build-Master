Add-Type -AssemblyName System.Drawing
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$ui=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI'
$kinds=@('basic','fast','swarm','armored','elite_armored','boss')
$sheet=[System.Drawing.Bitmap]::new(1200,1600)
$g=[System.Drawing.Graphics]::FromImage($sheet)
try {
 $g.Clear([System.Drawing.Color]::FromArgb(32,29,35))
 $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $font=[System.Drawing.Font]::new('Arial',15)
 for($row=0;$row -lt 4;$row++) {
  $loc=5+$row
  $bg=[System.Drawing.Image]::FromFile((Join-Path $ui ('ContentExpansion/location{0:D2}_background.png' -f $loc)))
  try {
   $cropSize=[Math]::Min($bg.Width,$bg.Height)
   $src=[System.Drawing.Rectangle]::new([int](($bg.Width-$cropSize)/2),$bg.Height-$cropSize,$cropSize,$cropSize)
   $g.DrawImage($bg,[System.Drawing.Rectangle]::new(0,$row*400,1200,400),$src,[System.Drawing.GraphicsUnit]::Pixel)
  } finally {$bg.Dispose()}
  for($col=0;$col -lt 6;$col++) {
   $kind=$kinds[$col]
   $path=Join-Path $ui ('EnemySprites/enemy_l{0:D2}_{1}.png' -f $loc,$kind)
   $sprite=[System.Drawing.Image]::FromFile($path)
   try {$g.DrawImage($sprite,[System.Drawing.Rectangle]::new($col*200+45,$row*400+180,110,110))} finally {$sprite.Dispose()}
   $g.FillRectangle([System.Drawing.Brushes]::DarkSlateGray,$col*200+5,$row*400+295,190,30)
   $g.DrawString(('L{0:D2} {1}' -f $loc,$kind),$font,[System.Drawing.Brushes]::White,$col*200+10,$row*400+299)
  }
 }
 $sheet.Save((Join-Path $PSScriptRoot 'CombatScaleReview.png'),[System.Drawing.Imaging.ImageFormat]::Png)
} finally {$g.Dispose();$sheet.Dispose()}
