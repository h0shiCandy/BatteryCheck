using System.Windows.Controls;

namespace BatteryCheck.Desktop;

// Both the real widget and the settings preview keep the same layer order.
public sealed class WidgetArtwork : Grid
{
    public WidgetArtwork() => IsHitTestVisible = false;

    internal void Apply(WidgetSettings settings)
    {
        int count = settings.Stickers.Count + 1;
        while (Children.Count < count) Children.Add(new ArtworkLayer { CornerRadius = 17 });
        if (Children.Count > count) Children.RemoveRange(count, Children.Count - count);
        ((ArtworkLayer)Children[0]).Apply(settings.WidgetImage);
        for (int i = 0; i < settings.Stickers.Count; i++)
            ((ArtworkLayer)Children[i + 1]).Apply(settings.Stickers[i]);
    }
}
