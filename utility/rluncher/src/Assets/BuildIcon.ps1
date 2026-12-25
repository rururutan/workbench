# Windows / PowerShell (STA). The generated ICO is checked in, so builds need no script.
using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, PresentationFramework
$sizes = 16,20,24,32,40,48,64,96,128,256
$blue = [LinearGradientBrush]::new([ColorConverter]::ConvertFromString('#1680F6'),
    [ColorConverter]::ConvertFromString('#24219D'), 65)
$mint = [SolidColorBrush]::new([ColorConverter]::ConvertFromString('#60FFDF'))
$letter = [Geometry]::Parse('M 7,25 L 7,7 H 15 C 24,7 24,18 18.4,19 L 23,25 H 17.5 L 13.5,19.5 H 11.5 V 25 Z M 11.5,11 V 15.5 H 15 C 18.3,15.5 18.3,11 15,11 Z')
$arrow = [Geometry]::Parse('M 21,4 H 28 V 11 L 25.6,8.6 22.8,11.4 20.6,9.2 23.4,6.4 Z')
$images = foreach ($size in $sizes) {
    $visual = [DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushTransform([ScaleTransform]::new($size/32, $size/32))
    $dc.DrawRoundedRectangle($blue, $null, [Rect]::new(1,1,30,30), 7, 7)
    $dc.DrawGeometry([Brushes]::White, $null, $letter)
    $dc.DrawGeometry($mint, $null, $arrow)
    $dc.Pop()
    $dc.Close()
    $bitmap = [RenderTargetBitmap]::new($size,$size,96,96,[PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [PngBitmapEncoder]::new()
    $encoder.Frames.Add([BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    ,$stream.ToArray()
    $stream.Dispose()
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\RLauncher.ico"))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i=0; $i -lt $sizes.Count; $i++) {
        $edge = [byte]($sizes[$i] % 256)
        $writer.Write([byte[]]@($edge,$edge,0,0))
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$images[$i].Length)
        $writer.Write([int]$offset)
        $offset += $images[$i].Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image) }
} finally { $writer.Dispose() }
