using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BatteryCheck.Desktop;

public partial class ScreenPanel : UserControl
{
    private WidgetSettings? draft;
    private bool updating;
    private Rect desktop;
    private int currentIndex;

    internal event Action? Changed;

    public ScreenPanel()
    {
        InitializeComponent();
        WidgetSize.Maximum = WidgetSettings.MaxScale;
        WidgetSize.Minimum = WidgetSettings.MinScale;
        MinimumLabel.Text = $"{WidgetSettings.MinScale}%";
        MaximumLabel.Text = $"{WidgetSettings.MaxScale}%";
    }

    internal void Initialize(WidgetSettings settings, IReadOnlyList<DisplayInfo> screens, DisplayInfo? current)
    {
        draft = settings;
        updating = true;
        WidgetSize.Value = Math.Clamp(settings.ScalePercent, WidgetSettings.MinScale, WidgetSettings.MaxScale);
        draft.ScalePercent = (int)WidgetSize.Value;
        UpdateScreens(screens, current);
    }

    internal void UpdateScreens(IReadOnlyList<DisplayInfo> screens, DisplayInfo? current)
    {
        if (draft == null) return;
        updating = true;
        var choices = screens.Select(screen => new Choice(screen)).ToList();
        currentIndex = choices.FindIndex(c => c.Screen.Id == current?.Id);
        if (currentIndex < 0) currentIndex = choices.FindIndex(c => c.Screen.Primary);
        if (currentIndex < 0 && choices.Count > 0) currentIndex = 0;
        int target = choices.FindIndex(c => c.Screen.Id == draft.DisplayId);
        LockDisplay.IsEnabled = choices.Count > 1;
        LockIcon.Visibility = LockDisplay.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
        draft.ValidateDisplay(screens);
        LockDisplay.IsChecked = draft.LockToDisplay;
        DisplayList.ItemsSource = choices;
        DisplayList.SelectedIndex = draft.LockToDisplay ? target : currentIndex;

        desktop = Rect.Empty;
        DisplayMap.Children.Clear();
        foreach (var choice in choices)
        {
            desktop.Union(choice.Screen.Bounds);
            var tile = new RadioButton
            {
                Content = choice.Screen.Number, Tag = choice, Style = (Style)Resources["Monitor"],
                ToolTip = $"{choice.Title}  ·  {choice.Resolution}"
            };
            AutomationProperties.SetName(tile, choice.Title);
            tile.Checked += MapSelected;
            DisplayMap.Children.Add(tile);
        }
        ArrangeMap();
        SyncSelection();
        updating = false;
    }

    private void MapSizeChanged(object sender, SizeChangedEventArgs e) => ArrangeMap();

    private void ArrangeMap()
    {
        double width = DisplayMap.ActualWidth, height = DisplayMap.ActualHeight;
        if (desktop.IsEmpty || desktop.Width <= 0 || desktop.Height <= 0 || width <= 0 || height <= 0) return;
        // One shared pixel-to-preview ratio preserves portrait screens and negative origins.
        double scale = Math.Min(width / desktop.Width, height / desktop.Height);
        double left = (width - desktop.Width * scale) / 2;
        double top = (height - desktop.Height * scale) / 2;
        foreach (RadioButton tile in DisplayMap.Children)
        {
            var bounds = ((Choice)tile.Tag).Screen.Bounds;
            Canvas.SetLeft(tile, left + (bounds.Left - desktop.Left) * scale + 3);
            Canvas.SetTop(tile, top + (bounds.Top - desktop.Top) * scale + 3);
            tile.Width = Math.Max(1, bounds.Width * scale - 6);
            tile.Height = Math.Max(1, bounds.Height * scale - 6);
        }
    }

    private void LockChanged(object sender, RoutedEventArgs e)
    {
        if (updating || draft == null) return;
        updating = true;
        draft.LockToDisplay = LockDisplay.IsEnabled && LockDisplay.IsChecked == true;
        LockDisplay.IsChecked = draft.LockToDisplay;
        if (!draft.LockToDisplay) DisplayList.SelectedIndex = currentIndex;
        SyncSelection();
        updating = false;
        Changed?.Invoke();
    }

    private void MapSelected(object sender, RoutedEventArgs e)
    {
        if (!updating && draft?.LockToDisplay == true)
            DisplayList.SelectedItem = ((RadioButton)sender).Tag;
    }

    private void DisplaySelected(object sender, SelectionChangedEventArgs e)
    {
        if (updating || draft?.LockToDisplay != true || DisplayList.SelectedItem == null) return;
        SyncSelection();
        Changed?.Invoke();
    }

    private void SyncSelection()
    {
        if (draft == null) return;
        var selected = DisplayList.SelectedItem as Choice;
        draft.DisplayId = draft.LockToDisplay ? selected?.Screen.Id ?? "" : "";
        DisplayMap.IsEnabled = DisplayList.IsEnabled = draft.LockToDisplay;
        LockHint.Text = !LockDisplay.IsEnabled
            ? Loc.T("ScSingle")
            : draft.LockToDisplay
                ? Loc.T("ScLocked")
                : Loc.T("ScFree");
        foreach (RadioButton tile in DisplayMap.Children)
            tile.IsChecked = ReferenceEquals(tile.Tag, selected);
        if (selected != null) DisplayList.ScrollIntoView(selected);
    }

    private void ReduceSize(object sender, RoutedEventArgs e) => WidgetSize.Value -= WidgetSize.TickFrequency;
    private void IncreaseSize(object sender, RoutedEventArgs e) => WidgetSize.Value += WidgetSize.TickFrequency;
    private void RestoreSize(object sender, RoutedEventArgs e) => WidgetSize.Value = 100;

    private void ScaleChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        int percent = (int)Math.Round(e.NewValue);
        ScaleLabel.Text = $"{percent}%";
        Smaller.IsEnabled = percent > WidgetSettings.MinScale;
        Larger.IsEnabled = percent < WidgetSettings.MaxScale;
        if (draft == null || updating || draft.ScalePercent == percent) return;
        draft.ScalePercent = percent;
        Changed?.Invoke();
    }

    private sealed record Choice(DisplayInfo Screen)
    {
        public string Title => Screen.Primary ? Loc.F("ScPrimary", Screen.Name) : Screen.Name;
        public string Resolution => $"{Screen.Bounds.Width:0} × {Screen.Bounds.Height:0}";
    }
}
