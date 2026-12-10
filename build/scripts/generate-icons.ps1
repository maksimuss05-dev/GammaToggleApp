# Run with Windows PowerShell in STA mode.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$assets = Join-Path $PSScriptRoot '../../src/GammaToggleApp/Assets'
$source = [IO.File]::ReadAllText((Join-Path $assets 'Brand.xaml'))
foreach ($name in 'GT', 'GT-Idle') {
    $xaml = $source
    if ($name -eq 'GT-Idle') {
        $xaml = $source.Replace('#80FFF2', '#ACBAC6').Replace('#66B9FF', '#92A3B5').Replace('#AE88FF', '#77889E')
    }
    $logo = [Windows.Markup.XamlReader]::Parse($xaml)['GTLogo']
    $sizes = @(16, 32, 48, 256)
    $frames = foreach ($size in $sizes) {
        $visual = New-Object Windows.Media.DrawingVisual
        $context = $visual.RenderOpen()
        $context.DrawImage($logo, [Windows.Rect]::new(0, 0, $size, $size))
        $context.Close()
        $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
        $bitmap.Render($visual)
        $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
        $buffer = New-Object IO.MemoryStream
        $encoder.Save($buffer)
        ,$buffer.ToArray()
        $buffer.Dispose()
    }
    $writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $assets "$name.ico")))
    try {
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]$sizes.Count)
        $offset = 6 + 16 * $sizes.Count
        for ($i = 0; $i -lt $sizes.Count; $i++) {
            $dimension = [byte]($sizes[$i] % 256)
            $writer.Write($dimension)
            $writer.Write($dimension)
            $writer.Write([uint16]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([int]$frames[$i].Length)
            $writer.Write([int]$offset)
            $offset += $frames[$i].Length
        }
        foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
    } finally { $writer.Dispose() }
}
