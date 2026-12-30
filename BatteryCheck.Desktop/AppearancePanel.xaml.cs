using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BatteryCheck.Desktop;

public partial class AppearancePanel : UserControl
{
    private static readonly (string NameKey, string Hex)[] Presets =
    [
        ("ApMint", Theme.DefaultAccent), ("ApTeal", "#23B8B2"), ("ApSky", "#67C9FA"),
        ("ApBlue", "#5A92FF"), ("ApPurple", "#9D87FB"), ("ApLilac", "#D795FA"),
        ("ApRose", "#F78DBC"), ("ApCoral", "#FA737D"), ("ApApricot", "#FF9B67"),
        ("ApYellow", "#F6CA58"), ("ApLime", "#ADDA61"), ("ApGreen", "#50C878")
    ];

    private WidgetSettings? settings;
    private int page;
    internal event Action? ArtworkChanged;

    public AppearancePanel()
    {
        InitializeComponent();
        Editor.Changed += () =>
        {
            ShowArtwork();
            ArtworkChanged?.Invoke();
        };
        Editor.SelectionChanged += ShowArtwork;
        foreach (var surface in new[] { WidgetSurface, OptionsSurface })
        {
            surface.MouseLeftButtonDown += BeginMove;
            surface.MouseMove += MoveImage;
            surface.MouseLeftButtonUp += (_, _) => surface.ReleaseMouseCapture();
            surface.SizeChanged += (_, _) => UpdateDragHint();
        }
        foreach (var (nameKey, hex) in Presets)
        {
            var name = Loc.T(nameKey);
            var swatch = new RadioButton
            {
                Style = (Style)Resources["Swatch"],
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                Tag = hex,
                ToolTip = $"{name}  {hex}"
            };
            AutomationProperties.SetName(swatch, Loc.F("ApSwatch", name, hex));
            swatch.Checked += SwatchSelected;
            ColorsGrid.Children.Add(swatch);
        }

        // These rows live only in the options window, independent of device discovery.
        for (int i = 0; i < 3; i++) AddExampleRow();
        ExampleFrame.SizeChanged += (_, _) => UpdateExampleControls();
        WidgetExample.IsVisibleChanged += (_, _) =>
        {
            if (WidgetExample.IsVisible && Window.GetWindow(this)?.Owner is MainWindow widget)
                ExampleFrame.MaxHeight = widget.MaxHeight / widget.WidgetScale.ScaleY;
            UpdateExampleControls();
        };
        UpdateExampleControls();
    }

    private void AddExampleRow()
    {
        int n = ExampleDevices.Items.Count;
        var (name, level, traits, icon) = n switch
        {
            0 => (Loc.T("ApMouse"), 82, DeviceTraits.Radio24 | DeviceTraits.Usb,
                "M 1,8 A 7,7 0 0 1 15,8 V 13 A 7,7 0 0 1 1,13 Z M 8,5 V 8"),
            1 => (Loc.T("ApHeadset"), 56, DeviceTraits.Bluetooth,
                "M 1,14 V 10 A 9,9 0 0 1 19,10 V 14 M 1,11 H 5 V 19 H 3 Q 1,19 1,17 Z M 19,11 H 15 V 19 H 17 Q 19,19 19,17 Z"),
            2 => (Loc.T("ApKeyboard"), 94, DeviceTraits.Wired | DeviceTraits.Usb,
                "M 1,1 H 21 V 15 H 1 Z M 5,5 h .3 M 9,5 h .3 M 13,5 h .3 M 17,5 h .3 M 5,8 h .3 M 9,8 h .3 M 13,8 h .3 M 17,8 h .3 M 7,11 H 15"),
            3 => (Loc.T("ApGamepad"), 68, DeviceTraits.Bluetooth | DeviceTraits.Gamepad,
                "M 5,4 H 15 Q 18,4 19,13 Q 19,18 15,15 L 13,13 H 7 L 5,15 Q 1,18 1,13 Q 2,4 5,4 Z M 4,9 H 8 M 6,7 V 11 M 13,10 H 13.5 M 15,8 H 15.5"),
            4 => (Loc.T("ApHeadsetVr"), 73, DeviceTraits.Vr | DeviceTraits.Network,
                "M 4,4 H 16 Q 19,4 19,7 V 13 Q 19,16 16,16 H 13 L 10,13 L 7,16 H 4 Q 1,16 1,13 V 7 Q 1,4 4,4 Z M 5,9 H 8 M 12,9 H 15"),
            _ => (Loc.F("ApTracker", n - 4), 30 + n * 23 % 70, DeviceTraits.Vr | DeviceTraits.Radio24,
                "M 10,1 A 9,9 0 1 1 9.99,1 M 10,6 A 4,4 0 1 1 9.99,6 M 10,1 V 4 M 3,16 L 6,14 M 17,16 L 14,14")
        };
        ExampleDevices.Items.Add(new { Name = name, Level = level, Badges = TraitBadge.For(traits), Icon = icon });
    }

    private void ChangeExamples(object sender, RoutedEventArgs e)
    {
        if (sender == AddExample && AddExample.IsEnabled) AddExampleRow();
        else if (sender == RemoveExample && ExampleDevices.Items.Count > 1)
            ExampleDevices.Items.RemoveAt(ExampleDevices.Items.Count - 1);
        UpdateExampleControls();
    }

    private void UpdateExampleControls()
    {
        int count = ExampleDevices.Items.Count;
        ExampleCount.Text = Loc.F("ApDeviceCount", count);
        RemoveExample.IsEnabled = count > 1;
        AddExample.IsEnabled = ExampleFrame.ActualHeight < ExampleFrame.MaxHeight - .5;
        AddExample.ToolTip = AddExample.IsEnabled ? Loc.T("ApAddHint") : Loc.T("ApMaxHeight");
    }

    internal void Initialize(WidgetSettings settings)
    {
        this.settings = settings;
        (settings.IsDark ? DarkMode : LightMode).IsChecked = true;
        ShowToggle.IsChecked = settings.ShowThemeToggle;
        ShowDeviceTraits.IsChecked = settings.ShowDeviceTraits;
        ShowColor(settings.AccentColor);
        ((RadioButton)Pages.Children[0]).IsChecked = true;
    }

    private void ChangePage(object sender, RoutedEventArgs e)
    {
        int next = page + (sender == NextPage ? 1 : -1);
        if (next >= 0 && next < Pages.Children.Count)
            ((RadioButton)Pages.Children[next]).IsChecked = true;
    }

    private void PageSelected(object sender, RoutedEventArgs e)
    {
        if (settings == null) return;
        page = Pages.Children.IndexOf((RadioButton)sender);
        PrevPage.IsEnabled = page > 0;
        NextPage.IsEnabled = page < Pages.Children.Count - 1;
        PageNumber.Text = $"{page + 1} / {Pages.Children.Count}";
        ThemePage.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        Editor.Visibility = page == 0 ? Visibility.Collapsed : Visibility.Visible;
        WidgetExample.Visibility = page == 3 ? Visibility.Collapsed : Visibility.Visible;
        ExampleControls.Visibility = WidgetExample.Visibility;
        OptionsExample.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
        PreviewHeading.Text = page == 3 ? Loc.T("ApOptionsPreview") : Loc.T("ApWidgetPreview");
        if (page != 0) Editor.Open(settings, page);
        ShowArtwork();
        PageScroll.ScrollToTop();
    }

    private void ShowArtwork()
    {
        if (settings == null) return;
        ExampleArt.Apply(settings);
        ExampleOptionsArt.Apply(settings.OptionsImage);
        UpdateDragHint();
    }

    private void UpdateDragHint()
    {
        var surface = page == 3 ? OptionsSurface : WidgetSurface;
        if (page == 0 || Editor.SelectedImage is not { } image || Editor.Selected is not { } layer)
        {
            surface.Cursor = Cursors.Arrow;
            PreviewHint.Text = page == 0 ? Loc.T("ApExamplesHint")
                : page == 2 ? Loc.T("ApStickersHint")
                : Loc.T("ApBackgroundHint");
            return;
        }

        var box = ArtworkLayer.Layout(layer, surface.RenderSize, image);
        if (box.IsEmpty) return;
        bool horizontal = Math.Abs(surface.ActualWidth - box.Width) >= .01;
        bool vertical = Math.Abs(surface.ActualHeight - box.Height) >= .01;
        Editor.Horizontal.IsEnabled = horizontal;
        Editor.Vertical.IsEnabled = vertical;
        surface.Cursor = (horizontal, vertical) switch
        {
            (true, true) => Cursors.SizeAll, (true, false) => Cursors.SizeWE,
            (false, true) => Cursors.SizeNS, _ => Cursors.Arrow
        };
        PreviewHint.Text = (horizontal, vertical) switch
        {
            (true, true) => Loc.T("ApDrag"),
            (true, false) => Loc.T("ApDragX"),
            (false, true) => Loc.T("ApDragY"),
            _ => Loc.T("ApResizeHint")
        };
    }

    private Point dragStart, original;
    private Vector travel;

    private void BeginMove(object sender, MouseButtonEventArgs e)
    {
        if (page == 0 || Editor.SelectedImage is not { } image || Editor.Selected is not { } layer) return;
        var surface = (Grid)sender;
        if (!Editor.Horizontal.IsEnabled && !Editor.Vertical.IsEnabled) return;
        var box = ArtworkLayer.Layout(layer, surface.RenderSize, image);
        if (box.IsEmpty) return;
        travel = new(surface.ActualWidth - box.Width, surface.ActualHeight - box.Height);
        original = new(layer.X, layer.Y);
        dragStart = e.GetPosition(surface);
        surface.CaptureMouse();
        e.Handled = true;
    }

    private void MoveImage(object sender, MouseEventArgs e)
    {
        var surface = (Grid)sender;
        if (!surface.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        Vector delta = e.GetPosition(surface) - dragStart;
        Editor.MoveTo(Math.Abs(travel.X) < .01 ? original.X : original.X + delta.X / travel.X,
                      Math.Abs(travel.Y) < .01 ? original.Y : original.Y + delta.Y / travel.Y);
    }

    private void ModeChanged(object sender, RoutedEventArgs e)
    {
        if (settings == null || settings.IsDark == (sender == DarkMode)) return;
        settings.IsDark = sender == DarkMode;
        Theme.Apply(settings);
    }

    private void ToggleChanged(object sender, RoutedEventArgs e)
    {
        if (settings == null || settings.ShowThemeToggle == (ShowToggle.IsChecked == true)) return;
        settings.ShowThemeToggle = ShowToggle.IsChecked == true;
        Theme.Apply(settings);
    }

    private void DeviceTraitsChanged(object sender, RoutedEventArgs e)
    {
        if (settings != null) settings.ShowDeviceTraits = ShowDeviceTraits.IsChecked == true;
    }

    private void ShowColor(string hex)
    {
        HexLabel.Text = hex;
        foreach (RadioButton button in ColorsGrid.Children)
            button.IsChecked = string.Equals((string)button.Tag, hex, StringComparison.OrdinalIgnoreCase);
    }

    private void SetColor(string hex)
    {
        if (settings == null || string.Equals(settings.AccentColor, hex, StringComparison.OrdinalIgnoreCase)) return;
        settings.AccentColor = hex;
        ShowColor(hex);
        Theme.Apply(settings);
    }

    private void SwatchSelected(object sender, RoutedEventArgs e) => SetColor((string)((RadioButton)sender).Tag);
    private void ResetClicked(object sender, RoutedEventArgs e) => SetColor(Theme.DefaultAccent);

    private void OpenPalette(object sender, RoutedEventArgs e)
    {
        if (settings == null) return;
        string original = settings.AccentColor;
        var palette = new PaletteWindow(original, SetColor) { Owner = Window.GetWindow(this) };
        if (palette.ShowDialog() != true) SetColor(original);
    }
}
