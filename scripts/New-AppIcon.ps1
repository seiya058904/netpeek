# The source uses filled SVG paths in the shared SVG / WPF path subset.
param([string]$Source, [string]$Output)
if (!$Source) { $Source=Join-Path $PSScriptRoot '..\assets\NetPeek.svg' }
if (!$Output) { $Output=Join-Path $PSScriptRoot '..\assets\NetPeek.ico' }
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
[xml]$svg = Get-Content -LiteralPath $Source -Raw -Encoding UTF8
if ($svg.svg.viewBox -ne '0 0 128 128') { throw 'Expected a 128-unit viewBox.' }
$sizes = 16,20,24,28,32,36,40,48,56,64,72,80,96,128,256
$frames = foreach ($size in $sizes) {
    $visual = New-Object Windows.Media.DrawingVisual
    $drawing = $visual.RenderOpen()
    try {
        $drawing.PushTransform((New-Object Windows.Media.ScaleTransform(($size / 128),($size / 128))))
        foreach ($path in $svg.svg.path) {
            $geometry = [Windows.Media.Geometry]::Parse($path.d)
            $drawing.DrawGeometry([Windows.Media.Brush]$path.fill, $null, $geometry)
        }
        $drawing.Pop()
    } finally { $drawing.Close() }
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = New-Object IO.MemoryStream
    try {
        $encoder.Save($stream)
        [pscustomobject]@{ Size = $size; Bytes = $stream.ToArray() }
    } finally { $stream.Dispose() }
}
$writer = New-Object IO.BinaryWriter([IO.File]::Create([IO.Path]::GetFullPath($Output)))
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $writer.Write([byte]($frame.Size % 256)); $writer.Write([byte]($frame.Size % 256))
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Bytes.Length); $writer.Write([uint32]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) { $writer.Write($frame.Bytes) }
} finally { $writer.Dispose() }
