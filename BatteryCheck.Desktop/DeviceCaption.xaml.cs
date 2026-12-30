using System.Windows;
using System.Windows.Controls;

namespace BatteryCheck.Desktop;

public partial class DeviceCaption : UserControl
{
    public static readonly DependencyProperty ShowTraitsProperty = DependencyProperty.Register(
        nameof(ShowTraits), typeof(bool), typeof(DeviceCaption), new PropertyMetadata(true));

    public bool ShowTraits
    {
        get => (bool)GetValue(ShowTraitsProperty);
        set => SetValue(ShowTraitsProperty, value);
    }

    public DeviceCaption() => InitializeComponent();
}
