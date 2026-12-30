using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BatteryCheck.Desktop;

internal static class ArtworkChecks
{
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("Artwork check failed: " + description);
    }

    internal static void Run(string directory)
    {
        var root = Directory.CreateDirectory(Path.Combine(directory, "artwork", Path.GetRandomFileName())).FullName;
        var settings = Path.Combine(root, "settings.json");
        var source = Path.Combine(root, "투명 #1.png");
        var bad = Path.Combine(root, "broken.png");
        File.WriteAllText(bad, "invalid image");
        Check(!ArtworkFiles.TryLoad(source, out _) && !ArtworkFiles.TryLoad(bad, out _) &&
              !ArtworkFiles.TryImport(new Artwork { Path = bad }, settings), "missing and broken files");

        // One transparent pixel and one half-opaque red pixel. No external files or display required.
        byte[] pixels = [0, 0, 0, 0, 0, 0, 255, 128];
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 8)));
        using (var stream = File.Create(source)) encoder.Save(stream);
        if (!ArtworkFiles.TryLoad(source, out var image)) throw new InvalidOperationException("PNG decode failed.");
        Check(image.IsFrozen && ArtworkFiles.TryLoad(source, out var cached) && ReferenceEquals(image, cached),
            "decoded image can be reused");

        var artwork = new Artwork { Path = source, Opacity = .5 };
        Check(ArtworkFiles.TryImport(artwork, settings) && Path.GetDirectoryName(artwork.Path) == Path.Combine(root, "assets"),
            "copy artwork next to test settings");
        var copy = artwork.Path;
        File.Move(source, Path.Combine(root, "moved.png"));
        Check(!ArtworkFiles.TryLoad(source, out _) && ArtworkFiles.TryImport(artwork, settings) && artwork.Path == copy,
            "no file lock or stale cache, imported file survives and is reused");
        if (!ArtworkFiles.TryLoad(copy, out var imported)) throw new InvalidOperationException("Imported PNG decode failed.");
        foreach (var bitmap in new[] { image, imported })
        {
            var decoded = new byte[8];
            new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0).CopyPixels(decoded, 8, 0);
            Check(decoded.SequenceEqual(pixels), "PNG alpha and colors after moving the source");
        }

        var bounds = new Size(80, 80);
        Check(ArtworkLayer.Layout(artwork, bounds, imported) == new Rect(-40, 0, 160, 80), "center crop");
        var sticker = artwork with { Fit = Stretch.Uniform, Y = .75 };
        Check(ArtworkLayer.Layout(sticker, bounds, imported) == new Rect(0, 30, 80, 40), "fit and align");
        var background = artwork with { Fit = Stretch.Fill, Scale = .5, X = .25, Y = 1 };
        Check(ArtworkLayer.Layout(background, bounds, imported) == new Rect(10, 40, 40, 40), "stretch, zoom and position");
        Check(ArtworkLayer.Layout(artwork, new Size(0, 80), imported).IsEmpty, "empty preview");

        var layer = new ArtworkLayer();
        layer.Apply(artwork);
        layer.Measure(new Size(20, 10));
        layer.Arrange(new Rect(0, 0, 20, 10));
        Check(!layer.IsHitTestVisible && layer.DesiredSize == new Size(0, 0), "decoration does not consume input or space");
        var rendered = new RenderTargetBitmap(20, 10, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(layer);
        var result = new byte[20 * 10 * 4];
        rendered.CopyPixels(result, 80, 0);
        Check(result[(5 * 20 + 2) * 4 + 3] == 0 && result[(5 * 20 + 17) * 4 + 3] is >= 63 and <= 65,
            "layer opacity multiplies source alpha");

        CheckOrientation(root);
        var current = new WidgetSettings
        {
            WidgetImage = artwork with { FlipHorizontal = true, Rotation = 19 },
            OptionsImage = background with { FlipVertical = true, Rotation = 360 },
            Stickers = [sticker with { FlipHorizontal = true, FlipVertical = true, Rotation = 247 }]
        };
        var draft = current.Copy();
        draft.WidgetImage.Path = "";
        draft.OptionsImage.Scale = 2;
        draft.Stickers[0].X = 0;
        draft.Stickers.Clear();
        Check(current.WidgetImage.Path == copy && current.OptionsImage.Scale == .5 && current.Stickers.Single().X == .5,
            "cancel keeps all original layers intact");
        Check(current.Save(settings) && WidgetSettings.Load(settings).Images.SequenceEqual(current.Images),
            "settings round trip with independent layers");
        File.WriteAllText(settings, """
            {"WidgetImage":{"X":-1,"Y":2,"Scale":9,"Opacity":-1,"Fit":99,"Rotation":412},"Stickers":[null,{},{"Path":"a.png","Scale":0}]}
            """);
        var repaired = WidgetSettings.Load(settings);
        Check(repaired.WidgetImage is { X: 0, Y: 1, Scale: 3, Opacity: 0, Fit: Stretch.UniformToFill, Rotation: 360 } &&
            repaired.Stickers.Single() is { Scale: .1, Rotation: 0 }, "repair invalid saved ranges and ignore empty stickers");
        var invalid = new Artwork { X = double.NaN, Y = double.PositiveInfinity, Opacity = double.NaN,
            Scale = double.NegativeInfinity, Rotation = double.NaN };
        invalid.Normalize();
        Check(invalid == new Artwork(), "non-finite input falls back to safe defaults");
        Console.WriteLine("Image import, alpha, layout, flips, rotation, cancellation and persistence checks passed.");
    }

    private static void CheckOrientation(string root)
    {
        // Transparent, red, green and blue. Anchor this 2x2 image in the upper right of a 4x4 layer.
        byte[] pixels = [0, 0, 0, 0, 0, 0, 255, 255, 0, 255, 0, 255, 255, 0, 0, 255];
        var path = Path.Combine(root, "corners.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, pixels, 8)));
        using (var file = File.Create(path)) encoder.Save(file);
        var art = new Artwork { Path = path, X = 1, Y = 0, Scale = .5, Opacity = 1 };
        var layer = new ArtworkLayer();
        var diagonal = (art with { Rotation = 45 }).Orientation(3, 1);
        Check((diagonal.Transform(new Point(3, 1)) - new Point(3, 1)).Length < .001 &&
              (diagonal.Transform(new Point(4, 1)) - new Point(3.7071, 1.7071)).Length < .001,
              "arbitrary clockwise rotation about the image center");
        for (int mask = 0; mask < 4; mask++)
        for (int turns = 0; turns <= 4; turns++)
        {
            layer.Apply(art with { FlipHorizontal = (mask & 1) != 0, FlipVertical = (mask & 2) != 0, Rotation = 90 * turns });
            layer.Measure(new Size(4, 4));
            layer.Arrange(new Rect(0, 0, 4, 4));
            var render = new RenderTargetBitmap(4, 4, 96, 96, PixelFormats.Pbgra32);
            render.Render(layer);
            var actual = new byte[64];
            render.CopyPixels(actual, 16, 0);
            var expected = new byte[64];
            for (int i = 0; i < 4; i++)
            {
                int x = i % 2, y = i / 2;
                for (int t = 0; t < turns; t++) (x, y) = (1 - y, x);
                Array.Copy(pixels, 4 * (i ^ mask), expected, 16 * y + 4 * (2 + x), 4);
            }
            Check(actual.SequenceEqual(expected), $"flip {mask} and rotate {turns * 90} preserve alpha and target bounds");
        }
    }
}
