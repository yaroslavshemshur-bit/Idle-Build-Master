Add-Type -AssemblyName System.Drawing
$labels = @(
    'Weapon / Strength', 'Weapon / Vitality',
    'Head / Strength', 'Head / Vitality', 'Head / Agility', 'Head / Dexterity',
    'Chest / Strength', 'Chest / Dexterity', 'Chest / Vitality',
    'Gloves / Strength'
)
$files = @(
    'weapon_strength', 'weapon_vitality',
    'head_strength', 'head_vitality', 'head_agility', 'head_dexterity',
    'chest_strength', 'chest_dexterity', 'chest_vitality',
    'gloves_strength'
)
$sheet = [System.Drawing.Bitmap]::new(1500, 720)
$graphics = [System.Drawing.Graphics]::FromImage($sheet)
$graphics.Clear([System.Drawing.Color]::FromArgb(24, 28, 38))
$graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$font = [System.Drawing.Font]::new('Arial', 16, [System.Drawing.FontStyle]::Bold)
$ink = [System.Drawing.Brushes]::White
try {
    for ($i = 0; $i -lt $files.Length; $i++) {
        $image = [System.Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot ($files[$i] + '.png')))
        try {
            $x = ($i % 5) * 300
            $y = [Math]::Floor($i / 5) * 360
            $graphics.FillRectangle([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(44, 50, 64)), $x + 5, $y + 5, 290, 350)
            $graphics.DrawImage($image, [System.Drawing.Rectangle]::new($x + 20, $y + 20, 260, 260))
            $graphics.DrawString($labels[$i], $font, $ink, $x + 20, $y + 296)
        } finally { $image.Dispose() }
    }
    $sheet.Save((Join-Path $PSScriptRoot 'ContactSheet.png'), [System.Drawing.Imaging.ImageFormat]::Png)
} finally {
    $font.Dispose()
    $graphics.Dispose()
    $sheet.Dispose()
}
