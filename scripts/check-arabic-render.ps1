# Draws the installer's own Arabic sentences with GDI+ on Windows and saves the result as a PNG.
#
# Why this exists: under Wine the installer's Arabic came out with a gap after every ر, and Wine is
# not evidence about Windows either way. This runs the same text through the same text stack the
# installer uses (GDI+, Tahoma) on a real Windows machine, so the question is settled by a picture
# rather than by an opinion. The PNG is uploaded as a build artifact.

Add-Type -AssemblyName System.Drawing

$sentences = @(
    'منصة ألعاب زمان على الكمبيوتر.',
    'هيتثبت البرنامج في المجلد اللي تختاره.',
    'تقدر تغيّره من الشاشة الجاية.',
    'بياناتك - الألعاب والحفظ والسجلات - بتتخزن في مكان تاني.',
    'مش بتتمسح مع الترقية ولا مع الإزالة.'
)

$width = 520
$lineHeight = 30
$height = ($sentences.Count * $lineHeight) + 20

$bitmap = New-Object System.Drawing.Bitmap $width, $height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.Clear([System.Drawing.Color]::White)
$graphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$font = New-Object System.Drawing.Font('Tahoma', 12)
$format = New-Object System.Drawing.StringFormat
$format.FormatFlags = [System.Drawing.StringFormatFlags]::DirectionRightToLeft
$brush = [System.Drawing.Brushes]::Black

$y = 10
foreach ($sentence in $sentences) {
    $rect = New-Object System.Drawing.RectangleF 10, $y, ($width - 20), $lineHeight
    $graphics.DrawString($sentence, $font, $brush, $rect, $format)
    $y += $lineHeight
}

$graphics.Dispose()

$out = Join-Path $env:RUNNER_TEMP 'arabic-gdi.png'
if (-not $env:RUNNER_TEMP) { $out = Join-Path ([System.IO.Path]::GetTempPath()) 'arabic-gdi.png' }
# 8-bit greyscale: the page is black text on white, so this is lossless in practice and small
# enough to travel inside one annotation message, which is capped at about 4 KB of characters.
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/png' }
$encoderParams = New-Object System.Drawing.Imaging.EncoderParameters 1
$encoderParams.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::ColorDepth), [long]8
$bitmap.Save($out, $codec, $encoderParams)

# A picture that is all white proves nothing, so the ink is counted before it is accepted.
$dark = 0
for ($x = 0; $x -lt $width; $x += 2) {
    for ($yy = 0; $yy -lt $height; $yy += 2) {
        $p = $bitmap.GetPixel($x, $yy)
        if ($p.R -lt 128) { $dark++ }
    }
}
$bitmap.Dispose()

Write-Host "arabic render: $out dark pixels=$dark"
if ($dark -lt 200) { throw "the Arabic text did not draw: only $dark dark pixels" }

# The picture also travels in the run's annotations, in pieces, because artifacts need a signed-in
# download and the annotations do not. Anyone reading the run gets the image without a login.
$bytes = [System.IO.File]::ReadAllBytes($out)
$b64 = [System.Convert]::ToBase64String($bytes)
$chunk = 3500
$total = [Math]::Ceiling($b64.Length / $chunk)
for ($i = 0; $i -lt $total; $i++) {
    $start = $i * $chunk
    $len = [Math]::Min($chunk, $b64.Length - $start)
    $part = $b64.Substring($start, $len)
    Write-Host "::warning::arabic-png $($i + 1)/$total $part"
}
Write-Host "arabic png: $($bytes.Length) bytes, $total annotation piece(s)"
