# Regenerate the two WixUI bitmaps with the approved icon. Run in Windows PowerShell -STA.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework

function Write-InstallerBitmap([string]$Name, [string]$Markup, [int]$Left, [int]$Top, [int]$Size) {
    $view = [Windows.Markup.XamlReader]::Parse($Markup)
    $icon = [Windows.Markup.XamlReader]::Parse((Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot '..\artwork\BatteryCheck.xaml')))
    $icon.Width = $icon.Height = $Size
    [Windows.Controls.Canvas]::SetLeft($icon, $Left)
    [Windows.Controls.Canvas]::SetTop($icon, $Top)
    [void]$view.Children.Add($icon)
    $view.Measure([Windows.Size]::new($view.Width, $view.Height))
    $view.Arrange([Windows.Rect]::new(0, 0, $view.Width, $view.Height))
    $view.UpdateLayout()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($view.Width, $view.Height, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($view)
    $rgb = [Windows.Media.Imaging.FormatConvertedBitmap]::new($bitmap, [Windows.Media.PixelFormats]::Bgr24, $null, 0)
    $encoder = [Windows.Media.Imaging.BmpBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rgb))
    $file = [IO.File]::Create((Join-Path $PSScriptRoot $Name))
    try { $encoder.Save($file) } finally { $file.Dispose() }
}

# WixUI draws its localized dialog text over the white portion of the image.
$dialog = @'
<Canvas xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="493" Height="312" Background="White">
    <Canvas Width="165" Height="312" ClipToBounds="True">
        <Canvas.Background>
            <LinearGradientBrush StartPoint="0,0" EndPoint="0.7,1">
                <GradientStop Color="#102031" Offset="0"/>
                <GradientStop Color="#1C3F58" Offset="0.6"/>
                <GradientStop Color="#20628A" Offset="1"/>
            </LinearGradientBrush>
        </Canvas.Background>
        <Ellipse Width="240" Height="240" Canvas.Left="-37.5" Canvas.Top="10" Stroke="#204FBCDA" />
        <Ellipse Width="182" Height="182" Canvas.Left="-8.5" Canvas.Top="39" Stroke="#355DCDE5" />
        <Ellipse Width="134" Height="134" Canvas.Left="15.5" Canvas.Top="63" Fill="#1565C8F1" Stroke="#4064C8ED"/>
        <Ellipse Width="6" Height="6" Canvas.Left="134" Canvas.Top="54" Fill="#71E1BA"/>
        <Ellipse Width="5" Height="5" Canvas.Left="22" Canvas.Top="161" Fill="#7ECDFA"/>
        <Path Data="M -1,287 C 56,286 124,275 166,227 L 166,313 H -1 Z" Fill="#3571E1BA"/>
        <Path Data="M -1,309 C 58,272 121,309 166,269 L 166,313 H -1 Z" Fill="#7271E1BA"/>
        <TextBlock Width="165" Canvas.Top="205" FontFamily="Segoe UI" FontWeight="SemiBold" FontSize="17"
                   TextAlignment="Center" Text="Battery Check" Foreground="White"/>
    </Canvas>
</Canvas>
'@
$banner = @'
<Canvas xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="493" Height="58" Background="White">
    <Path Data="M 391,58 C 445,44 422,14 461,0 H 493 V 58 Z" Fill="#EDF7FD"/>
    <Path Data="M 422,58 C 467,41 443,12 484,0 H 493 V 58 Z" Fill="#CCF4EB"/>
</Canvas>
'@
Write-InstallerBitmap 'BrandingDialog.bmp' $dialog 35 83 95
Write-InstallerBitmap 'BrandingBanner.bmp' $banner 442 8 42
