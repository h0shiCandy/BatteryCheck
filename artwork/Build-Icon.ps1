# Regenerate the Windows icon from the approved WPF artwork. Not needed during normal builds.
# Run in a Windows STA PowerShell session.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework
$master = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'BatteryCheck.xaml') -Raw -Encoding UTF8
$destination = Join-Path $PSScriptRoot '..\BatteryCheck.Desktop\Assets\BatteryCheck.ico'
$sizes = 256,128,96,80,72,64,60,56,48,40,36,32,28,24,20,16

# Render at each native size, including fractional DPI scales for 16px and 32px icons.
$frames = foreach ($size in $sizes) {
    # Small sizes have individually tuned outlines and Bluetooth strokes.
    $variant = Join-Path $PSScriptRoot "sizes\$size.xaml"
    $markup = if (Test-Path -LiteralPath $variant) {
        Get-Content -LiteralPath $variant -Raw -Encoding UTF8
    } else { $master }
    $view = [Windows.Markup.XamlReader]::Parse($markup)
    $view.Measure([Windows.Size]::new($size, $size))
    $view.Arrange([Windows.Rect]::new(0, 0, $size, $size))
    $view.UpdateLayout()
    $image = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($view)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream = [IO.MemoryStream]::new()
    try {
        $png.Save($stream)
        [pscustomobject]@{ Size = $size; Bytes = $stream.ToArray() }
    } finally { $stream.Dispose() }
}

$file = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $dimension = [byte]($frame.Size % 256) # In an ICO directory 0 means 256 pixels.
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame.Bytes) }
    $writer.Flush()
    [IO.File]::WriteAllBytes($destination, $file.ToArray())
} finally { $writer.Dispose() }
