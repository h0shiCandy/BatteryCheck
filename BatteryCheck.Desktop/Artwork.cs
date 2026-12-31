using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BatteryCheck.Desktop;

internal sealed record Artwork
{
    public string Path { get; set; } = "";
    public double Opacity { get; set; } = .3;
    public double X { get; set; } = .5;
    public double Y { get; set; } = .5;
    public double Scale { get; set; } = 1;
    public double Rotation { get; set; }
    public Stretch Fit { get; set; } = Stretch.UniformToFill;
    public bool FlipHorizontal { get; set; }
    public bool FlipVertical { get; set; }

    internal void Normalize()
    {
        Path ??= "";
        Opacity = double.IsFinite(Opacity) ? Math.Clamp(Opacity, 0, 1) : .3;
        X = double.IsFinite(X) ? Math.Clamp(X, 0, 1) : .5;
        Y = double.IsFinite(Y) ? Math.Clamp(Y, 0, 1) : .5;
        Scale = double.IsFinite(Scale) ? Math.Clamp(Scale, .1, 3) : 1;
        Rotation = double.IsFinite(Rotation) ? Math.Clamp(Rotation, 0, 360) : 0;
        if (Fit is not (Stretch.Uniform or Stretch.UniformToFill or Stretch.Fill))
            Fit = Stretch.UniformToFill;
    }

    internal Matrix Orientation(double centerX, double centerY)
    {
        // Flip in image coordinates, then rotate clockwise around the same center.
        var matrix = Matrix.Identity;
        if (FlipHorizontal || FlipVertical)
            matrix.ScaleAt(FlipHorizontal ? -1 : 1, FlipVertical ? -1 : 1, centerX, centerY);
        if (Rotation is > 0 and < 360)
            matrix.RotateAt(Rotation, centerX, centerY);
        return matrix;
    }
}

// The widget and its preview share frozen bitmaps. Reusing a bitmap for several
// layers should only consume its pixels once per layout.
internal sealed class ArtworkBudget(long pixels = ArtworkBudget.MaxPixels)
{
    internal const long MaxPixels = 25_000_000;
    private readonly HashSet<BitmapSource> accepted = [];
    internal bool Exceeded { get; private set; }

    internal bool CanDecode(long count)
    {
        if (count <= pixels) return true;
        Exceeded = true;
        return false;
    }

    internal bool Include(BitmapSource image)
    {
        if (accepted.Contains(image)) return true;
        long count = (long)image.PixelWidth * image.PixelHeight;
        if (!CanDecode(count)) return false;
        pixels -= count;
        accepted.Add(image);
        return true;
    }
}

internal static class ArtworkFiles
{
    private const int MaxDisplaySide = 2560;
    private const int MaxFileBytes = 48 * 1024 * 1024;
    internal const int MaxAssetBytes = 256 * 1024 * 1024;
    private sealed record Entry(DateTime Modified, long Length, WeakReference<BitmapSource> Source);
    private static readonly Dictionary<string, Entry> Cache = new(StringComparer.OrdinalIgnoreCase);

    private static bool ImageError(Exception e) => e is IOException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or FormatException or InvalidOperationException
        or OverflowException or COMException or OutOfMemoryException;

    internal static bool IsImageFile(string path) => Path.GetExtension(path).ToLowerInvariant() is
        ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".tif" or ".tiff";

    // Round the shorter side up so the estimate covers decoder rounding.
    internal static long DisplayPixels(int width, int height)
    {
        int longest = Math.Max(width, height);
        if (longest <= MaxDisplaySide) return (long)width * height;
        long shorter = ((long)Math.Min(width, height) * MaxDisplaySide + longest - 1) / longest;
        return MaxDisplaySide * shorter;
    }

    internal static bool TryLoad(string path, [NotNullWhen(true)] out BitmapSource? image,
        ArtworkBudget? budget = null)
    {
        image = null;
        try
        {
            // Require a drive path. Neither settings nor the file picker may open a URI or UNC share.
            if (!Path.IsPathFullyQualified(path) || path[1] != ':' || path.AsSpan(2).Contains(':') ||
                !IsImageFile(path)) return false;
            var file = new FileInfo(path);
            AppDataFiles.EnsureLocalDirectory(file.DirectoryName!);
            if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
                file.Length is <= 0 or > MaxFileBytes) return false;
            lock (Cache)
            {
                if (Cache.TryGetValue(file.FullName, out var cached) &&
                    cached.Modified == file.LastWriteTimeUtc && cached.Length == file.Length &&
                    cached.Source.TryGetTarget(out var target))
                {
                    if (budget != null && !budget.Include(target)) return false;
                    image = target;
                    return true;
                }
            }

            // Inspect the first frame before allocating a full raster. OnLoad detaches the
            // result from the source file so it can be renamed or removed after selection.
            using var stream = file.OpenRead();
            if (stream.Length is <= 0 or > MaxFileBytes) return false;
            var header = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            int width = header.PixelWidth, height = header.PixelHeight;
            if (width is <= 0 or > 16384 || height is <= 0 or > 16384 || (long)width * height > 50_000_000)
                return false;
            if (budget != null && !budget.CanDecode(DisplayPixels(width, height))) return false;
            stream.Position = 0;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            if (width >= height && width > MaxDisplaySide) bitmap.DecodePixelWidth = MaxDisplaySide;
            else if (height > MaxDisplaySide) bitmap.DecodePixelHeight = MaxDisplaySide;
            bitmap.EndInit();
            bitmap.Freeze();
            if (budget != null && !budget.Include(bitmap)) return false;
            lock (Cache)
            {
                const int maxEntries = 2 * (WidgetSettings.MaxStickers + 2);
                if (Cache.Count >= maxEntries)
                {
                    foreach (var key in Cache.Keys.Where(k => !Cache[k].Source.TryGetTarget(out _)).ToArray())
                        Cache.Remove(key);
                    if (Cache.Count >= maxEntries) Cache.Remove(Cache.Keys.First());
                }
                Cache[file.FullName] = new(file.LastWriteTimeUtc, file.Length, new(bitmap));
            }
            image = bitmap;
            return true;
        }
        catch (Exception e) when (ImageError(e)) { return false; }
    }

    internal static bool HasSpace(long incoming, IEnumerable<long> existing)
    {
        if (incoming is <= 0 or > MaxFileBytes) return false;
        long remaining = MaxAssetBytes - incoming;
        foreach (long length in existing)
        {
            if (length > remaining) return false;
            remaining -= length;
        }
        return true;
    }

    internal static bool TryImport(Artwork artwork, string? settingsFile)
    {
        string? partial = null;
        try
        {
            if (!TryLoad(artwork.Path, out _)) return false;
            string parent = settingsFile == null
                ? AppDataFiles.Root
                : Path.GetDirectoryName(Path.GetFullPath(settingsFile))!;
            string assets = Path.Combine(parent, "assets");
            var file = new FileInfo(artwork.Path);
            if (string.Equals(file.DirectoryName, assets, StringComparison.OrdinalIgnoreCase)) return true;
            AppDataFiles.EnsureLocalDirectory(assets);
            Directory.CreateDirectory(assets);
            AppDataFiles.EnsureLocalDirectory(assets);
            using var source = file.OpenRead();
            if (!HasSpace(source.Length, new DirectoryInfo(assets).EnumerateFiles().Select(f => f.Length)))
                return false;
            string destination = Path.Combine(assets, file.Name);
            if (File.Exists(destination))
                destination = Path.Combine(assets, $"{Path.GetFileNameWithoutExtension(file.Name)}-{Guid.NewGuid():N}{file.Extension}");
            using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                partial = destination;
                source.CopyTo(output);
            }
            partial = null;
            artwork.Path = destination;
            return true;
        }
        catch (Exception e) when (ImageError(e)) { return false; }
        finally
        {
            if (partial != null)
                try { File.Delete(partial); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}

// No intrinsic size or input handling. The surrounding grid determines the drawing area.
public sealed class ArtworkLayer : FrameworkElement
{
    private Artwork artwork = new();
    private BitmapSource? image;
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(ArtworkLayer),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public ArtworkLayer() => IsHitTestVisible = false;

    internal void Apply(Artwork value, ArtworkBudget? budget = null)
    {
        if (image != null && artwork.Path == value.Path)
        {
            if (budget != null && !budget.Include(image)) image = null;
            else if (artwork == value) return;
        }
        else if (value.Path.Length == 0) image = null;
        else ArtworkFiles.TryLoad(value.Path, out image, budget);
        artwork = value with { };
        artwork.Normalize();
        InvalidateVisual();
    }

    internal static Rect Layout(Artwork artwork, Size bounds, BitmapSource image)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return Rect.Empty;
        double width = bounds.Width, height = bounds.Height;
        if (artwork.Fit != Stretch.Fill)
        {
            double sx = width / image.PixelWidth, sy = height / image.PixelHeight;
            double ratio = artwork.Fit == Stretch.Uniform ? Math.Min(sx, sy) : Math.Max(sx, sy);
            width = image.PixelWidth * ratio;
            height = image.PixelHeight * ratio;
        }
        width *= artwork.Scale;
        height *= artwork.Scale;
        return new Rect((bounds.Width - width) * artwork.X, (bounds.Height - height) * artwork.Y, width, height);
    }

    protected override void OnRender(DrawingContext context)
    {
        if (image == null || artwork.Opacity <= 0) return;
        Rect target = Layout(artwork, RenderSize, image);
        if (target.IsEmpty) return;
        context.PushClip(new RectangleGeometry(new Rect(RenderSize), CornerRadius, CornerRadius));
        context.PushOpacity(artwork.Opacity);
        var transform = artwork.Orientation(target.X + target.Width / 2, target.Y + target.Height / 2);
        if (!transform.IsIdentity) context.PushTransform(new MatrixTransform(transform));
        context.DrawImage(image, target);
        if (!transform.IsIdentity) context.Pop();
        context.Pop();
        context.Pop();
    }
}
