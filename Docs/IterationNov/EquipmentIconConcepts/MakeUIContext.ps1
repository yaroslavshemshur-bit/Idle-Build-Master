Add-Type -AssemblyName System.Drawing
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..\..')).Path
$art = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/EquipmentIcons'
$frames = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/EquipmentScreen/Owner'
$screenshotPath = Join-Path $repo 'Docs/UI/Verification/Screenshots/Equipment-EN-1206.png'
$rows = @(
    @{slot='Weapon'; base='item_procedural_weapon.png'; concept='weapon_strength.png'; rarity='common'; x=27; y=1404},
    @{slot='Head'; base='item_procedural_head.png'; concept='head_vitality.png'; rarity='uncommon'; x=416; y=1404}
)
$sheet = [System.Drawing.Bitmap]::new(840, 1010)
$graphics = [System.Drawing.Graphics]::FromImage($sheet)
$screenshot = [System.Drawing.Bitmap]::FromFile($screenshotPath)
$font = [System.Drawing.Font]::new('Arial', 18, [System.Drawing.FontStyle]::Bold)
$ink = [System.Drawing.Brushes]::White
try {
    $graphics.Clear([System.Drawing.Color]::FromArgb(24, 28, 38))
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    for ($i = 0; $i -lt $rows.Length; $i++) {
        $row = $rows[$i]
        $top = 42 + $i * 490
        $graphics.DrawString(($row.slot + ' · current icon'), $font, $ink, 20, $top - 30)
        $theme = if ($row.slot -eq 'Head') { 'vitality' } else { 'strength' }
        $graphics.DrawString(($row.slot + ' · ' + $theme + ' concept'), $font, $ink, 440, $top - 30)
        $frame = [System.Drawing.Bitmap]::FromFile((Join-Path $frames ('equipment_icon_back_' + $row.rarity + '.png')))
        $baseline = [System.Drawing.Bitmap]::FromFile((Join-Path $art $row.base))
        $concept = [System.Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot $row.concept))
        try {
            for ($column = 0; $column -lt 2; $column++) {
                $left = 20 + $column * 420
                $source = [System.Drawing.Rectangle]::new($row.x, $row.y, 372, 440)
                $destination = [System.Drawing.Rectangle]::new($left, $top, 372, 440)
                $graphics.DrawImage($screenshot, $destination, $source, [System.Drawing.GraphicsUnit]::Pixel)
                $graphics.DrawImage($frame, [System.Drawing.Rectangle]::new($left + 10, $top + 72, 153, 138))
                $icon = if ($column -eq 0) { $baseline } else { $concept }
                $graphics.DrawImage($icon, [System.Drawing.Rectangle]::new($left + 19, $top + 79, 135, 124))
            }
        } finally {
            $frame.Dispose(); $baseline.Dispose(); $concept.Dispose()
        }
    }
    $sheet.Save((Join-Path $PSScriptRoot 'UIContextSheet.png'), [System.Drawing.Imaging.ImageFormat]::Png)
} finally {
    $font.Dispose(); $screenshot.Dispose(); $graphics.Dispose(); $sheet.Dispose()
}
