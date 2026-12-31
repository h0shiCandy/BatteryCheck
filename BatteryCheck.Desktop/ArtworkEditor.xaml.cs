using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace BatteryCheck.Desktop;

public partial class ArtworkEditor : UserControl
{
    private WidgetSettings? draft;
    private int page, index;
    private bool updating;
    internal event Action? Changed;
    internal event Action? SelectionChanged;
    internal BitmapSource? SelectedImage => Thumbnail.Source as BitmapSource;
    internal Artwork? Selected => page switch
    {
        1 => draft?.WidgetImage,
        2 => draft?.Stickers.ElementAtOrDefault(index),
        3 => draft?.OptionsImage,
        _ => null
    };

    public ArtworkEditor() => InitializeComponent();

    internal void Open(WidgetSettings settings, int pageNumber)
    {
        draft = settings;
        page = pageNumber;
        Heading.Text = page switch { 1 => Loc.T("ApWidgetBg"), 2 => Loc.T("ApStickers"), _ => Loc.T("ApOptionsWindowBg") };
        ShowSelection();
    }

    private Artwork DefaultLayer() => page switch
    {
        2 => new() { Fit = Stretch.Uniform, Scale = .4, Opacity = .85, X = .92, Y = .85 },
        3 => new() { Opacity = .22 },
        _ => new()
    };

    private void ShowSelection()
    {
        if (draft == null) return;
        updating = true;
        var layer = Selected ?? DefaultLayer();
        int count = draft.Stickers.Count;
        Layers.Visibility = page == 2 && count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LayerNumber.Text = $"{index + 1} / {count}";
        AddLayer.IsEnabled = count < WidgetSettings.MaxStickers;
        Previous.IsEnabled = Backward.IsEnabled = index > 0;
        Next.IsEnabled = Forward.IsEnabled = index < count - 1;
        bool picked = !string.IsNullOrWhiteSpace(layer.Path);
        Filename.Text = picked ? Path.GetFileName(layer.Path) : Loc.T("ApDropImage");
        Filename.ToolTip = picked ? layer.Path : null;
        var budget = UsedPixels(layer, beforeSelectionOnly: true);
        ArtworkFiles.TryLoad(layer.Path, out var bitmap, budget);
        Thumbnail.Source = bitmap;
        ImageSymbol.Visibility = bitmap == null ? Visibility.Visible : Visibility.Collapsed;
        PickImage.Content = picked ? Loc.T("ApReplace") : Loc.T("ApSelectImage");
        ClearImage.IsEnabled = picked;
        Controls.IsEnabled = Defaults.IsEnabled = bitmap != null;
        if (picked && bitmap == null) Report(Loc.T(budget.Exceeded ? "ApPixelLimit" : "ApReadError"), true);
        else if (page == 2 && !AddLayer.IsEnabled) Report(Loc.F("ApStickerLimit", WidgetSettings.MaxStickers));
        else Report(page switch
        {
            2 when count > 0 => Loc.T("ApLayerHint"),
            2 => Loc.T("ApPngHint"),
            _ => Loc.T("ApFormats")
        });
        Alpha.Value = layer.Opacity * 100;
        Zoom.Value = layer.Scale * 100;
        Angle.Value = layer.Rotation;
        Horizontal.Value = layer.X * 100;
        Vertical.Value = layer.Y * 100;
        MirrorX.IsChecked = layer.FlipHorizontal;
        MirrorY.IsChecked = layer.FlipVertical;
        ThumbnailOrientation.Matrix = layer.Orientation(0, 0);
        (layer.Fit == Stretch.Uniform ? Contain : layer.Fit == Stretch.Fill ? StretchImage : Cover).IsChecked = true;
        updating = false;
    }

    // For a thumbnail, follow the widget's draw order. A new selection must also
    // leave enough room for all layers after it. The options page has one image.
    private ArtworkBudget UsedPixels(Artwork? replacing, bool beforeSelectionOnly)
    {
        var budget = new ArtworkBudget();
        if (page == 3 || draft == null) return budget;
        foreach (var item in draft.Stickers.Take(WidgetSettings.MaxStickers).Prepend(draft.WidgetImage))
        {
            if (ReferenceEquals(item, replacing))
            {
                if (beforeSelectionOnly) break;
                continue;
            }
            if (item.Path.Length > 0) ArtworkFiles.TryLoad(item.Path, out _, budget);
        }
        return budget;
    }

    private void Report(string text, bool error = false)
    {
        Message.Text = text;
        Message.SetResourceReference(TextBlock.ForegroundProperty, error ? "CriticalBrush" : "MutedBrush");
    }

    private void Pick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.F("ApFileTitle", Heading.Text),
            Filter = Loc.T("ApFileFilter") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            SelectFile(dialog.FileName, sender == AddLayer);
    }

    private void DragFile(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void DropFile(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        foreach (var file in files)
            if (!SelectFile(file, page == 2) || page != 2) break;
        e.Handled = true;
    }

    internal bool SelectFile(string path, bool add = false)
    {
        if (draft == null) return false;
        bool adding = page == 2 && (add || Selected == null);
        if (adding && draft.Stickers.Count >= WidgetSettings.MaxStickers)
        {
            Report(Loc.F("ApStickerLimit", WidgetSettings.MaxStickers), true);
            return false;
        }
        var budget = UsedPixels(adding ? null : Selected, beforeSelectionOnly: false);
        if (budget.Exceeded || !ArtworkFiles.TryLoad(path, out _, budget))
        {
            Report(Loc.T(budget.Exceeded ? "ApPixelLimit" : "ApFileError"), true);
            return false;
        }
        if (adding)
        {
            index = draft.Stickers.Count;
            draft.Stickers.Add(DefaultLayer());
        }
        if (Selected == null) return false;
        Selected.Path = path;
        RefreshPreview();
        return true;
    }

    private void ChooseLayer(object sender, RoutedEventArgs e)
    {
        index += sender == Previous ? -1 : 1;
        ShowSelection();
        SelectionChanged?.Invoke();
    }

    private void Reorder(object sender, RoutedEventArgs e)
    {
        if (draft == null) return;
        var items = draft.Stickers;
        int next = index + (sender == Backward ? -1 : 1);
        if (next < 0 || next >= items.Count) return;
        (items[next], items[index]) = (items[index], items[next]);
        index = next;
        RefreshPreview();
    }

    private void Clear(object sender, RoutedEventArgs e)
    {
        if (draft == null) return;
        if (page == 2 && Selected != null)
        {
            draft.Stickers.RemoveAt(index);
            index = Math.Max(0, Math.Min(index, draft.Stickers.Count - 1));
        }
        else if (page == 1) draft.WidgetImage = DefaultLayer();
        else if (page == 3) draft.OptionsImage = DefaultLayer();
        RefreshPreview();
    }

    private void Reset(object sender, RoutedEventArgs e)
    {
        if (draft == null || Selected == null) return;
        var defaults = DefaultLayer() with { Path = Selected.Path };
        if (page == 1) draft.WidgetImage = defaults;
        if (page == 2) draft.Stickers[index] = defaults;
        if (page == 3) draft.OptionsImage = defaults;
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        ShowSelection();
        Changed?.Invoke();
    }

    private void FitChanged(object sender, RoutedEventArgs e)
    {
        if (updating || Selected is not { } layer) return;
        layer.Fit = sender == Cover ? Stretch.UniformToFill : sender == Contain ? Stretch.Uniform : Stretch.Fill;
        Changed?.Invoke();
    }

    internal void MoveTo(double x, double y)
    {
        if (Selected == null) return;
        updating = true;
        Horizontal.Value = Math.Round(Math.Clamp(x, 0, 1) * 100);
        Vertical.Value = Math.Round(Math.Clamp(y, 0, 1) * 100);
        updating = false;
        UpdateLayer();
    }

    private void Adjust(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateLayer();

    private void MirrorChanged(object sender, RoutedEventArgs e)
    {
        if (updating || Selected is not { } layer) return;
        layer.FlipHorizontal = MirrorX.IsChecked == true;
        layer.FlipVertical = MirrorY.IsChecked == true;
        ThumbnailOrientation.Matrix = layer.Orientation(0, 0);
        Changed?.Invoke();
    }

    private void RotateImage(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (updating || Selected is not { } layer) return;
        layer.Rotation = e.NewValue;
        ThumbnailOrientation.Matrix = layer.Orientation(0, 0);
        Changed?.Invoke();
    }

    private void UpdateLayer()
    {
        if (updating || Selected is not { } layer) return;
        layer.Opacity = Alpha.Value / 100;
        layer.Scale = Zoom.Value / 100;
        layer.X = Horizontal.Value / 100;
        layer.Y = Vertical.Value / 100;
        Changed?.Invoke();
    }
}
