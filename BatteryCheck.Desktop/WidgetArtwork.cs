using System.Windows.Controls;

namespace BatteryCheck.Desktop;

// Both the real widget and the settings preview keep the same layer order.
public sealed class WidgetArtwork : Grid
{
    public WidgetArtwork() => IsHitTestVisible = false;

    internal void Apply(WidgetSettings settings)
    {
        int count = Math.Min(settings.Stickers.Count, WidgetSettings.MaxStickers) + 1;
        while (Children.Count < count) Children.Add(new ArtworkLayer { CornerRadius = 17 });
        if (Children.Count > count) Children.RemoveRange(count, Children.Count - count);
        var budget = new ArtworkBudget();
        ((ArtworkLayer)Children[0]).Apply(settings.WidgetImage, budget);
        for (int i = 0; i < count - 1; i++)
            ((ArtworkLayer)Children[i + 1]).Apply(settings.Stickers[i], budget);
    }
}
