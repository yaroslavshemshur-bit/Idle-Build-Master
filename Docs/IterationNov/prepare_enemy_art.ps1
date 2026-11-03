Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$generated = 'C:\Users\Ya\.codex\generated_images\01a1a2e0-43d0-7263-a5b7-b9e49ea03def'
$ui = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI'
$ids = @(
 '6c32255c-606a-4bc2-807a-045081ecb2c4','86ef1d84-db18-4c04-b88b-f4da535c139a','efe802ea-32f3-4754-be22-b6b201da8029',
 'b8d51d0b-c89a-4eb1-9183-637448b8d775','75231ec7-5083-4644-b0c2-553e87f2c060','cfb4e662-c06f-48e2-8cdb-e845770aa20e',
 '6a26713d-4378-4d80-8546-377ef3a38f1f','0df5d22d-8b8a-4b61-8d71-f5207e6775b0','139d4a83-8f5d-4e65-b610-4b24a2d79cdc',
 '5428855d-e73e-406f-9781-c754fda17ff3','f410c463-9180-44b6-af70-aeac3a6f137a','39e618aa-1e7c-4c22-b5e2-4c17502ff3e8',
 'e8b9da48-3d4e-4b4f-9a29-b3f171fdffac','ac456be6-c300-4446-88ba-131530dac81d','cb0a196e-7984-4570-ace5-4abbb26a3aa5',
 '26bb278d-13fe-4279-924e-14f83275d161','da0ceef9-ec15-4bb6-9001-396379b39a5f','3bf8daeb-22a9-44f5-8067-f9f48e9a8d62',
 '55f4ec1d-d123-4cc5-85e5-87353216fced','b1a7ca82-c45d-4575-86a6-34b2519adf81','167b7b74-5d91-49bb-8853-a2c53258eb9f',
 '8f214e56-a472-4386-b6b4-c4606b1a0160','56b3faa6-196b-480a-9250-fb7743a45ec5','ed7dcfc4-6a5e-450a-b6ff-1b775f031c39'
)
$kinds = @('basic','fast','swarm','armored','elite_armored','boss')
$report = @()
for($i=0; $i -lt $ids.Count; $i++) {
 $loc = 5 + [int][Math]::Floor($i / 6)
 $kind = $kinds[$i % 6]
 $source = Join-Path $generated ('exec-' + $ids[$i] + '.png')
 $name = ('l{0:D2}_{1}' -f $loc,$kind)
 $sprite = Join-Path $ui ('EnemySprites/enemy_' + $name + '.png')
 $portrait = Join-Path $ui ('EnemyPortraits/portrait_' + $name + '.png')
 $bmp = [System.Drawing.Bitmap]::new($source)
 try {
  $left=$bmp.Width; $top=$bmp.Height; $right=-1; $bottom=-1; $edge=0
  for($y=0;$y -lt $bmp.Height;$y+=2) { for($x=0;$x -lt $bmp.Width;$x+=2) {
   if($bmp.GetPixel($x,$y).A -gt 20) { $left=[Math]::Min($left,$x);$top=[Math]::Min($top,$y);$right=[Math]::Max($right,$x);$bottom=[Math]::Max($bottom,$y) }
  }}
  if($right -lt 0) { throw "No opaque pixels: $source" }
  $width=$right-$left+1; $height=$bottom-$top+1
  $pad=2
  $scale=[Math]::Min(1.0,252.0/[Math]::Max($width,$height))
  $dw=[Math]::Max(1,[int][Math]::Round($width*$scale));$dh=[Math]::Max(1,[int][Math]::Round($height*$scale))
  $canvas=[System.Drawing.Bitmap]::new($dw+2*$pad,$dh+2*$pad,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $graphics=[System.Drawing.Graphics]::FromImage($canvas)
  try {
   $graphics.Clear([System.Drawing.Color]::Transparent)
   $graphics.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
   $graphics.PixelOffsetMode=[System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
   $src=[System.Drawing.Rectangle]::new($left,$top,$width,$height)
   $dest=[System.Drawing.Rectangle]::new($pad,$pad,$dw,$dh)
   $graphics.DrawImage($bmp,$dest,$src,[System.Drawing.GraphicsUnit]::Pixel)
   $canvas.Save($sprite,[System.Drawing.Imaging.ImageFormat]::Png)
  } finally { $graphics.Dispose();$canvas.Dispose() }
  $size=[Math]::Min($bmp.Width,[Math]::Max(256,[int]($width * 0.64)))
  $cx=[int](($left+$right)/2); $cy=[int]($top+$height*0.29)
  $sx=[Math]::Max(0,[Math]::Min($bmp.Width-$size,$cx-[int]($size/2)))
  $sy=[Math]::Max(0,[Math]::Min($bmp.Height-$size,$cy-[int]($size/2)))
  $crop=[System.Drawing.Rectangle]::new($sx,$sy,$size,$size)
  $head=$bmp.Clone($crop,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  try { $head.Save($portrait,[System.Drawing.Imaging.ImageFormat]::Png) } finally { $head.Dispose() }
  $report += [pscustomobject]@{name=$name;sourceSize="$($bmp.Width)x$($bmp.Height)";sourceAlphaBounds="$left,$top,$right,$bottom";spriteSize="$(($dw+2*$pad))x$(($dh+2*$pad))";spriteEdgeMargin=$pad;portraitCrop="$sx,$sy,$size"}
 } finally { $bmp.Dispose() }
}
$report | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'ArtQA.json') -Encoding utf8
$report | Format-Table -AutoSize
