using System.Windows;

namespace BatteryCheck.Desktop;

public partial class App : Application
{
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        instance = new Mutex(false, @"Local\BatteryCheck.Desktop.Widget", out var created);
        if (!created)
        {
            Shutdown();
            return;
        }
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        BluetoothManager.ReleaseAll();
        instance?.Dispose();
        base.OnExit(e);
    }
}
