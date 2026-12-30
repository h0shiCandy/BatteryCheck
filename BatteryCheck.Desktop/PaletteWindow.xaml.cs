using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BatteryCheck.Desktop;

public partial class PaletteWindow : Window
{
    private readonly Action<string> preview;
    private double saturation;
    private double brightness;
    private bool updating = true;

    internal PaletteWindow(string initial, Action<string> preview)
    {
        InitializeComponent();
        this.preview = preview;
        var color = (Color)ColorConverter.ConvertFromString(initial);
        Original.Background = new SolidColorBrush(color);
        Original.ToolTip = initial;
        HexInput.Text = initial;
        Plane.SizeChanged += (_, _) => MoveMarker();
        LoadColor(color);
        updating = false;
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void BeginPicking(object sender, MouseButtonEventArgs e)
    {
        Plane.Focus();
        Plane.CaptureMouse();
        Pick(e.GetPosition(Plane));
    }

    private void ContinuePicking(object sender, MouseEventArgs e)
    {
        if (Plane.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            Pick(e.GetPosition(Plane));
    }

    private void EndPicking(object sender, MouseButtonEventArgs e)
    {
        if (!Plane.IsMouseCaptured) return;
        Plane.ReleaseMouseCapture();
        Pick(e.GetPosition(Plane));
    }

    private void Pick(Point position)
    {
        saturation = Math.Clamp(position.X / Plane.ActualWidth, 0, 1);
        brightness = Math.Clamp(1 - position.Y / Plane.ActualHeight, 0, 1);
        UpdateColor();
    }

    private void PlaneKeyDown(object sender, KeyEventArgs e)
    {
        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? .1 : .01;
        switch (e.Key)
        {
            case Key.Left: saturation = Math.Max(0, saturation - step); break;
            case Key.Right: saturation = Math.Min(1, saturation + step); break;
            case Key.Down: brightness = Math.Max(0, brightness - step); break;
            case Key.Up: brightness = Math.Min(1, brightness + step); break;
            default: return;
        }
        e.Handled = true;
        UpdateColor();
    }

    private void MoveMarker()
    {
        Canvas.SetLeft(Marker, saturation * Plane.ActualWidth - Marker.Width / 2);
        Canvas.SetTop(Marker, (1 - brightness) * Plane.ActualHeight - Marker.Height / 2);
        AutomationProperties.SetItemStatus(Plane, Loc.F("ApPlaneStatus", saturation, brightness));
    }

    private void HueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (updating) return;
        HueBackground.Background = new SolidColorBrush(FromHsv(Hue.Value, 1, 1));
        UpdateColor();
    }

    private void UpdateColor()
    {
        MoveMarker();
        var color = FromHsv(Hue.Value, saturation, brightness);
        string hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        updating = true;
        HexInput.Text = hex;
        updating = false;
        ValidateHex(true);
        preview(hex);
    }

    private void HexChanged(object sender, TextChangedEventArgs e)
    {
        if (updating) return;
        string hex = HexInput.Text.Trim().ToUpperInvariant();
        if (!hex.StartsWith('#')) hex = "#" + hex;
        bool valid = Theme.IsValid(hex);
        ValidateHex(valid);
        if (!valid) return;
        updating = true;
        LoadColor((Color)ColorConverter.ConvertFromString(hex));
        updating = false;
        preview(hex);
    }

    private void ValidateHex(bool valid)
    {
        ApplyColor.IsEnabled = valid;
        ErrorMessage.Visibility = valid ? Visibility.Hidden : Visibility.Visible;
    }

    private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void LoadColor(Color color)
    {
        int r = color.R, g = color.G, b = color.B;
        int max = Math.Max(r, Math.Max(g, b));
        double range = max - Math.Min(r, Math.Min(g, b));
        brightness = max / 255d;
        saturation = max == 0 ? 0 : range / max;
        // Grays have no hue. Keep the slider in place until a chromatic color is chosen.
        if (range > 0)
        {
            double sector = max == r ? (g - b) / range : max == g ? 2 + (b - r) / range : 4 + (r - g) / range;
            Hue.Value = (sector + 6) % 6 * 60;
        }
        HueBackground.Background = new SolidColorBrush(FromHsv(Hue.Value, 1, 1));
        MoveMarker();
    }

    private static Color FromHsv(double hue, double saturation, double value)
    {
        double sector = hue % 360 / 60;
        double c = value * saturation;
        double x = c * (1 - Math.Abs(sector % 2 - 1));
        byte Channel(double v) => (byte)Math.Round((v + value - c) * 255);
        var (r, g, b) = (int)sector switch
        {
            0 => (c, x, 0d),
            1 => (x, c, 0d),
            2 => (0d, c, x),
            3 => (0d, x, c),
            4 => (x, 0d, c),
            _ => (c, 0d, x)
        };
        return Color.FromRgb(Channel(r), Channel(g), Channel(b));
    }
}
