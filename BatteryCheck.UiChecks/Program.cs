using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Gaming.Input;
using BatteryCheck.Desktop;
using BatteryCheck;

internal static partial class Program
{
    private static void Check(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("Check failed: " + what);
    }

    private static void RunOffline(string directory, string file, Reading first, Reading second)
    {
        StartupChecks.Run();
        UpdateChecks.Run();
        var settings = new WidgetSettings { Left = 32, Top = 43, Topmost = false };
        var preference = new DeviceSetting { Visible = true };
        Check(new MainWindow.DisplayRow(preference, first with { IsCharging = true }, true).Charging == Visibility.Visible &&
              new MainWindow.DisplayRow(preference, first with { IsCharging = false, Status = "충전 안 함" }, true).Charging == Visibility.Collapsed &&
              new MainWindow.DisplayRow(preference, first, true).Charging == Visibility.Collapsed, "charge icon follows the independent flag");
        Check(!settings.ShowUnknownDevices, "new settings hide unmeasured devices");
        Check(settings.ShowDeviceTraits, "new settings show device icons");
        settings.Remember([first, second]);
        var edit = settings.Copy();
        edit.Devices.Reverse();
        edit.Devices[0].Alias = "왼발";
        edit.Devices[1].Visible = false;
        Check(settings.Devices[0].Visible && settings.Devices[1].Alias == "", "cancel leaves original intact");
        Check(edit.Save(file), "write");
        var loaded = WidgetSettings.Load(file);
        loaded.Remember([first, second with { Name = "Renamed by driver" }]);
        Check(loaded.Devices.Count == 2 && loaded.Devices[0].Id == second.Id &&
            loaded.Devices[0].Alias == "왼발" && !loaded.Devices[1].Visible, "visibility, order, ID and alias");
        Check(loaded is { ShowManualRefresh: false, Topmost: false, Left: 32, Top: 43, ShowUnknownDevices: false, ShowDeviceTraits: true },
            "window state and default device filter");
        Console.WriteLine("Settings persistence checks passed.");

        var full = first with { Id = "tracker:three", Percent = 100 };
        loaded.Remember([full]);
        var visible = loaded.VisibleReadings([full, first, second]).ToArray();
        Check(visible.Length == 2 && visible[0].Device.Percent == 0 && visible[1].Device.Percent == 100,
            "0% and 100% are both visible in preference order");
        foreach (int? invalid in new int?[] { -1, 101, null })
        {
            var unknown = second with { Percent = invalid };
            loaded.Remember([full, first, unknown]);
            foreach (bool show in new[] { false, true })
            {
                loaded.ShowUnknownDevices = show;
                Check(loaded.VisibleReadings([full, first, unknown]).Single().Device.Id == full.Id,
                    "the settings filter never changes widget visibility or admits invalid percentages");
            }
        }
        loaded.Remember([full, first, second]);
        var restored = loaded.VisibleReadings([full, first, second]).ToArray();
        Check(restored.Length == 2 && restored[0].Device.Id == second.Id && restored[0].Preference.Alias == "왼발"
            && restored[1].Device.Id == full.Id && !loaded.Devices.Single(d => d.Id == first.Id).Visible,
            "battery returns in place with alias, manually hidden device stays hidden");
        Console.WriteLine("Auto-hide checks passed.");

        var legacy = first with { Id = "vr:one", Traits = DeviceTraits.Vr };
        var standard = first with { Id = "hid:mouse", Traits = DeviceTraits.Usb | DeviceTraits.Radio24 };
        var options = new WidgetSettings
        {
            IsDark = false, AccentColor = "#005CCB", ShowThemeToggle = false, ShowDeviceTraits = false,
            DetectVr = false, ShowUnknownDevices = true
        };
        options.Remember([legacy, standard]);
        options.Devices[0].Alias = "허리";
        Check(options.Save(file), "save new options");
        options = WidgetSettings.Load(file);
        Check(options is { IsDark: false, AccentColor: "#005CCB", ShowThemeToggle: false, ShowDeviceTraits: false,
            DetectVr: false, ShowUnknownDevices: true }, "theme, icons and device filters persist");
        Check(options.VisibleReadings([legacy, standard]).Single().Device == standard, "exclude VR");
        options.DetectVr = true;
        Check(options.VisibleReadings([legacy, standard]).First().Preference.Alias == "허리", "VR label restored");
        Check(TraitBadge.For(standard.Traits).Count() == 2 && TraitBadge.For((DeviceTraits)127).Count() == 7,
            "show overlapping device badges");
        Check(TraitBadge.For(DeviceTraits.Radio24).Single() is { Label: "2.4", Description: "2.4GHz 무선" },
            "compact radio label with full tooltip");
        Check(Reading.Lookup("network:test", "Meta Quest 3") == (DeviceTraits.Network | DeviceTraits.Vr) &&
              Reading.Lookup("bluetooth:test", "Xbox Wireless Controller") == (DeviceTraits.Bluetooth | DeviceTraits.Gamepad),
              "VR on the LAN and Bluetooth gamepads");
        File.WriteAllText(file, """{"NareHost":"invalid","RefreshSeconds":60,"Devices":[{"Id":"network:nare","Name":"나래 페이셜","Alias":"페이셜","Visible":true}]}""");
        options = WidgetSettings.Load(file);
        Check(options.Devices.Single().Traits == (DeviceTraits.Network | DeviceTraits.Radio24 | DeviceTraits.Vr) &&
            options.IsDark && options.ShowThemeToggle && options.ShowDeviceTraits && options.DetectVr &&
            !options.ShowUnknownDevices && !options.ShowManualRefresh && options.Save(file) &&
            !File.ReadAllText(file).Contains("NareHost") && !File.ReadAllText(file).Contains("RefreshSeconds"), "old settings migration");
        Console.WriteLine("Theme, VR, badge and migration checks passed.");
        DisplayChecks.Run();
        ArtworkChecks.Run(directory);
        CheckLocalFiles(directory);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Contains("--readme-preview"))
        {
            ReadmePreview();
            return;
        }
        bool usbGamepad = args.Contains("--usb-gamepad");
        bool gamepad = usbGamepad || args.Contains("--gamepad");
        Check(!gamepad || args.Contains("--live"), "gamepad tests require --live");
        var directory = Path.GetFullPath(Path.Combine("obj", "ui-checks"));
        Directory.CreateDirectory(directory);
        if (args.Contains("--other-options"))
        {
            CheckOtherOptions(directory);
            return;
        }
        var file = Path.Combine(directory, "test.json");
        var first = new Reading("Tracker", "SteamVR", 30, "연결됨") { Id = "tracker:one" };
        var second = first with { Id = "tracker:two", Percent = 0 };
        if (!gamepad) RunOffline(directory, file, first, second);
        if (!args.Contains("--live")) return;

        var app = new Application();
        string live = Path.Combine(directory, usbGamepad ? "usb-gamepad.json" : gamepad ? "gamepad.json" : "live.json");
        Check(new WidgetSettings { Topmost = false, DetectVr = !gamepad }.Save(live), "reset test settings");
        var window = new MainWindow(live) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        using var timeout = new System.Threading.Timer(_ => Environment.Exit(2), null, 100000, Timeout.Infinite);
        window.Loaded += async (_, _) =>
        {
            try
            {
                Console.WriteLine("Window loaded.");
                await Task.Delay(200);
                await WaitForMonitor(window, 1);
                if (gamepad)
                {
                    if (usbGamepad) await CheckUsbGamepad(window, live, directory);
                    else await CheckGamepad(window, live, directory);
                    return;
                }
                var button = (Button)window.FindName("Refresh");
                Check(button.Visibility == Visibility.Collapsed && window.FindName("ScanTime") == null &&
                    window.FindName("Interval") == null, "no widget footer or refresh button by default");
                var list = (ItemsControl)window.FindName("Batteries");
                Console.WriteLine($"Monitoring ready, visible rows: {list.Items.Count}");
                Snapshot(window, Path.Combine(directory, "widget.png"));
                DisplayChecks.Live(window);
                var themeButton = (Button)window.FindName("ThemeToggle");
                themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!WidgetSettings.Load(live).IsDark, "widget switches theme");
                await Task.Delay(100);
                Snapshot(window, Path.Combine(directory, "widget-light.png"));
                themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var snapshot = WidgetSettings.Load(live);
                Check(window.Readings.All(r => snapshot.Devices.Any(d => d.Id == r.Id)), "auto discovery");
                int expected = snapshot.Devices.Count(d => d.Visible &&
                    window.Readings.Any(r => r.Id == d.Id && r.Percent is >= 0 and <= 100));
                Check(list.Items.Count == expected, "widget shows only enabled devices with a valid percentage");
                CheckCaptions(list, true, snapshot.VisibleReadings(window.Readings).Select(r => r.Device.Traits).ToArray());
                CheckLongAlias(list);
                CheckFilters();
                // Keep the editor and screenshots testable on a PC with no peripherals.
                if (snapshot.Devices.Count < 2)
                    snapshot.Remember([first with { Name = "테스트 장치 1" }, second with { Name = "테스트 장치 2" }]);
                bool originalVisibility = snapshot.Devices[0].Visible;
                var dialog = new SettingsWindow(snapshot, window.Readings) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false, Owner = window };
                Exception? error = null;
                dialog.Loaded += async (_, _) =>
                {
                    try
                    {
                        Console.WriteLine("Dialog loaded.");
                        await Task.Delay(300);
                        var rows = (ItemsControl)dialog.FindName("DeviceList");
                        var unknown = (CheckBox)dialog.FindName("ShowUnknownDevices");
                        Check(unknown.IsChecked == false && rows.Items.Count == window.Readings.Count(r => r.Percent is >= 0 and <= 100),
                            "settings initially list all measured devices");
                        Snapshot(dialog, Path.Combine(directory, "settings-default.png"));
                        unknown.IsChecked = true;
                        Check(rows.Items.Count == snapshot.Devices.Count, "unmeasured and disconnected devices shown");
                        await Task.Delay(100);
                        Snapshot(dialog, Path.Combine(directory, "settings.png"));
                        var vr = (CheckBox)dialog.FindName("DetectVr");
                        vr.IsChecked = false;
                        Check(rows.Items.Count == snapshot.Devices.Count(d => !d.Traits.HasFlag(DeviceTraits.Vr)) &&
                            !((BluetoothPanel)dialog.FindName("BluetoothView")).DetectVr, "hidden VR rows");
                        vr.IsChecked = true;
                        Check(rows.Items.Count == snapshot.Devices.Count, "all settings restored");
                        await CheckPages(dialog, directory, snapshot);
                        dialog.UpdateLayout();
                        var row = (FrameworkElement)rows.ItemContainerGenerator.ContainerFromIndex(0);
                        Children<TextBox>(row).First().Text = "실측 장비";
                        Children<CheckBox>(row).First().IsChecked = !originalVisibility;
                        ((Button)dialog.FindName("SaveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    catch (Exception ex) { error = ex; dialog.Close(); }
                };
                var saved = dialog.ShowDialog();
                if (error != null) throw error;
                Check(saved == true && snapshot.Devices[0].Visible != originalVisibility &&
                    snapshot.Devices[0].Alias == "실측 장비", "settings controls");
                Check(snapshot.Save(file) && WidgetSettings.Load(file) is { ShowUnknownDevices: true, ShowDeviceTraits: false },
                    "saving the dialog retains the unknown devices and icon switches");
                Theme.Apply(WidgetSettings.Load(live));
                CheckPersonalization(window, directory, live);
                await CheckManualRefresh(window, directory, live);
                CheckLanguagesAndReset(window, directory, live);
                Console.WriteLine("Widget, live settings and manual refresh checks passed.");
            }
            catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; }
            finally { window.Close(); }
        };
        app.Run(window);
        Check(window.Monitoring.IsCompletedSuccessfully, "all monitoring stopped cleanly");
        Console.WriteLine("Monitor shutdown passed.");
    }

    private static async Task WaitForMonitor(MainWindow window, int expected)
    {
        for (int i = 0; i < 200 && (window.IsRefreshing || window.CompletedRefreshes < expected); i++)
            await Task.Delay(100);
        Check(window.CompletedRefreshes == expected && !window.IsRefreshing && !window.Monitoring.IsCompleted,
            "monitor active after initial reports");
    }

    // A receiver can look wired to XInput and return a synthetic full battery.
    private static async Task CheckUsbGamepad(MainWindow window, string file, string directory)
    {
        const string name = "게임패드 1", status = "USB 감지 · 잔량 미제공";
        for (int i = 0; i < 30 && !window.Readings.Any(r => r.Id == "xinput:0" && r.Traits.HasFlag(DeviceTraits.Usb)); i++)
            await Task.Delay(200);
        var pad = window.Readings.Single(r => r.Id.StartsWith("xinput:", StringComparison.Ordinal));
        Check(pad is { Id: "xinput:0", Name: name, Status: status, Percent: null } &&
            pad.Traits == (DeviceTraits.Usb | DeviceTraits.Gamepad), $"USB gamepad status and badges ({pad.Status}, {pad.Traits})");
        Check(!window.Batteries.Items.Cast<MainWindow.DisplayRow>().Any(r => r.Device.Id == pad.Id),
            "no meter for a USB pad with unavailable battery");
        var dialog = new SettingsWindow(WidgetSettings.Load(file), window.Readings, file)
            { Opacity = 0, ShowActivated = false, ShowInTaskbar = false, Owner = window };
        try
        {
            dialog.Show();
            await Task.Delay(200);
            var rows = dialog.DeviceList;
            Check(dialog.ShowUnknownDevices.IsChecked == false && !Children<TextBlock>(rows).Any(t => t.Text == name),
                "USB gamepad hidden in measured devices");
            dialog.ShowUnknownDevices.IsChecked = true;
            dialog.UpdateLayout();
            var caption = Children<TextBlock>(rows).Single(t => t.Text == name);
            caption.BringIntoView();
            await Task.Delay(100);
            Check(caption.IsVisible && Children<TextBlock>(rows).Any(t =>
                t.IsVisible && t.Text == status && t.DataContext == caption.DataContext), "USB pad and status rendered in one row");
            Snapshot(dialog, Path.Combine(directory, "usb-gamepad-settings.png"));
            Console.WriteLine($"USB gamepad passed: {name}, {status}, no widget meter.");
        }
        finally { dialog.Close(); }
    }

    // Live fixture: one wireless Xbox pad. Wired controllers can also report a synthetic full battery.
    private static async Task CheckGamepad(MainWindow window, string file, string directory)
    {
        const string name = "Xbox Wireless Controller";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var paired = await BluetoothManager.QueryAsync(timeout.Token);
        var connected = paired.Devices.Where(d => d.Name == name && d.Connected == true).ToArray();
        Check(connected.Length == 1, $"expected one connected Bluetooth {name}, got {connected.Length}");
        var key = connected[0].Key;
        Check(key.StartsWith("bluetooth:", StringComparison.Ordinal), "existing Bluetooth key");

        var observed = "";
        for (int attempt = 0; attempt < 50; attempt++)
        {
            var pads = Gamepad.Gamepads.Where(p => p.IsWireless).ToArray();
            observed = $"{pads.Length} wireless WGI gamepads, no valid report";
            if (pads.Length == 1 && pads[0].TryGetBatteryReport() is
                { RemainingCapacityInMilliwattHours: int remaining, FullChargeCapacityInMilliwattHours: int full }
                && full > 0 && remaining >= 0 && remaining <= full)
            {
                int expected = (int)Math.Round(100d * remaining / full, MidpointRounding.AwayFromZero);
                observed = $"Windows.Gaming.Input {remaining}/{full} ({expected}%)";
                if (window.Readings.Any(r => r.Id == key && r.Percent == expected &&
                    r.Connection.Contains("Windows.Gaming.Input", StringComparison.Ordinal)))
                {
                    CheckGamepadRow(window, file, key, name, expected);
                    Snapshot(window, Path.Combine(directory, "widget-gamepad.png"));
                    Console.WriteLine($"Live gamepad passed: {name}, Windows.Gaming.Input {remaining}/{full}, widget {expected}%, one Bluetooth row.");
                    return;
                }
            }
            await Task.Delay(200);
        }
        var actual = window.Readings.FirstOrDefault(r => r.Id == key);
        throw new InvalidOperationException($"{name}: {observed}, widget {actual?.Connection} {actual?.Percent?.ToString() ?? "unknown"}.");
    }

    private static void CheckGamepadRow(MainWindow window, string file, string key, string name, int expected)
    {
        var readings = window.Readings;
        var device = readings.Single(r => r.Id == key);
        Check(device.Name == name && device.Traits.HasFlag(DeviceTraits.Bluetooth | DeviceTraits.Gamepad),
            "the paired Bluetooth device retains both traits");
        Check(readings.Count(r => r.Name == name) == 1 &&
            readings.Count(r => r.Traits.HasFlag(DeviceTraits.Gamepad) && WidgetSettings.HasBattery(r)) == 1,
            "no duplicate endpoint or second measured gamepad");
        var list = window.Batteries;
        window.UpdateLayout();
        var row = list.Items.Cast<MainWindow.DisplayRow>().Single(r => r.Device.Traits.HasFlag(DeviceTraits.Gamepad));
        Check(row.Device == device, "widget uses the Bluetooth row");
        var container = (FrameworkElement)list.ItemContainerGenerator.ContainerFromItem(row);
        var level = Children<TextBlock>(container).Single(t => t.Name == "Level");
        var caption = Children<TextBlock>(container).Single(t => t.Name == "DeviceName");
        Check(level.IsVisible && level.ActualWidth > 0 && level.Text == $"{expected}%" &&
            caption.IsVisible && caption.Text == name, "rendered gamepad name and battery percentage");

        var saved = WidgetSettings.Load(file);
        var copy = saved.Copy();
        var pad = copy.Devices.Single(d => d.Id == key);
        pad.Alias = "테스트 패드";
        pad.Visible = false;
        Check(!copy.VisibleReadings(readings).Any(r => r.Device.Id == key), "hide the merged pad");
        pad.Visible = true;
        Check(copy.VisibleReadings(readings).Single(r => r.Device.Id == key).Preference.Alias == pad.Alias &&
            saved.VisibleReadings(readings).Single(r => r.Device.Id == key).Preference.Alias == "",
            "show the same pad again with its alias, leaving the original settings intact");
    }

    private static void CheckPersonalization(MainWindow window, string directory, string live)
    {
        var screens = WidgetPlacement.Screens();
        var original = window.Placement.Current()!;
        var background = Path.Combine(directory, "gradient.png");
        var sticker = Path.Combine(directory, "star.png");
        void Fixture(string file, Brush brush, Geometry shape)
        {
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen()) drawing.DrawGeometry(brush, null, shape);
            var pixels = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            pixels.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(pixels));
            using var output = File.Create(file);
            encoder.Save(output);
        }
        Fixture(background, new LinearGradientBrush(Colors.CornflowerBlue, Colors.DarkOrchid, 32),
            new RectangleGeometry(new Rect(0, 0, 128, 128)));
        Fixture(sticker, Brushes.Gold, Geometry.Parse("M64,4 L81,45 126,49 92,78 102,122 64,99 26,122 36,78 2,49 47,45 Z"));
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        foreach (bool save in new[] { false, true })
        {
            Exception? error = null;
            _ = window.Dispatcher.InvokeAsync(() =>
            {
                var dialog = window.OwnedWindows.OfType<SettingsWindow>().Single();
                try
                {
                    dialog.ScreenTab.IsChecked = true;
                    var screen = dialog.ScreenView;
                    Snapshot(dialog, Path.Combine(directory, "displays.png"));
                    Check(screen.LockDisplay.IsEnabled == (screens.Count > 1), "lock availability");
                    if (screens.Count > 1)
                    {
                        screen.LockDisplay.IsChecked = true;
                        screen.DisplayList.SelectedIndex = screens[0].Id == original.Id ? 1 : 0;
                        Check(window.Placement.Current()?.Id != original.Id, "live display selection");
                        Snapshot(dialog, Path.Combine(directory, "display-lock.png"));
                    }
                    dialog.UpdateScreens([original], original);
                    Check(!screen.LockDisplay.IsEnabled && screen.LockDisplay.IsChecked == false &&
                          !screen.DisplayList.IsEnabled, "single display disables lock and chooser");
                    Snapshot(dialog, Path.Combine(directory, "display-single.png"));
                    dialog.UpdateScreens(screens, original);
                    screen.WidgetSize.Value = 0;
                    Check(window.WidgetScale.ScaleX == .8 && !screen.Smaller.IsEnabled, "readable minimum");
                    Snapshot(window, Path.Combine(directory, "widget-min.png"));
                    CheckLongAlias(window.Batteries);
                    screen.WidgetSize.Value = 200;
                    Snapshot(window, Path.Combine(directory, "widget-max.png"));
                    CheckLongAlias(window.Batteries);
                    Click(screen.ResetSize);
                    Check(window.WidgetScale.ScaleX == 1, "scale reset");
                    screen.WidgetSize.Value = 125;
                    Check(window.WidgetScale.ScaleX == 1.25, "scale preview");
                    dialog.AppearanceTab.IsChecked = true;
                    var view = dialog.AppearanceView;
                    var editor = view.Editor;
                    Click(view.NextPage);
                    Snapshot(dialog, Path.Combine(directory, "image-empty.png"));
                    Check(view.PrevPage.IsEnabled && editor.SelectFile(background), "choose widget background");
                    editor.Alpha.Value = 38;
                    editor.Zoom.Value = 135;
                    editor.Angle.Value = 17;
                    editor.MirrorX.IsChecked = true;
                    Check(editor.Selected is { FlipHorizontal: true, FlipVertical: false, Rotation: 17 }, "mirror and rotate background");
                    Check(editor.Selected is { Opacity: .38, Scale: 1.35 }, "alpha and zoom");
                    Snapshot(dialog, Path.Combine(directory, "image-background.png"));
                    Click(view.NextPage);
                    Check(editor.SelectFile(sticker) && editor.SelectFile(sticker, true), "add two stickers");
                    editor.MoveTo(.1, .24);
                    editor.Zoom.Value = 18;
                    editor.Angle.Value = 131;
                    editor.MirrorY.IsChecked = true;
                    Click(editor.Backward);
                    Check(editor.Selected is { X: .1, Y: .24, FlipHorizontal: false, FlipVertical: true } &&
                        window.Wallpaper.Children.Count == 3, "order, placement and independent vertical flip");
                    Click(editor.Next);
                    Check(editor.MirrorX.IsChecked == false && editor.MirrorY.IsChecked == false && editor.Angle.Value == 0, "separate sticker orientation");
                    editor.Angle.Value = 42;
                    editor.Alpha.Value = 56;
                    Snapshot(dialog, Path.Combine(directory, "image-layers.png"));
                    Check(view.ExampleDevices.Items.Count == 3 && view.ExampleControls.IsVisible, "fresh preview on each opening");
                    int liveCount = window.Batteries.Items.Count;
                    var artwork = editor.Selected! with { };
                    double normalHeight = view.ExampleArt.ActualHeight;
                    for (int count = 4; count <= 8; count++)
                    {
                        Click(view.AddExample);
                        Check(view.ExampleDevices.Items.Count == count, "one preview row per click");
                    }
                    Snapshot(dialog, Path.Combine(directory, "preview-tall.png"));
                    Check(view.ExampleArt.ActualHeight > normalHeight && view.ExampleArt.ActualHeight == view.WidgetSurface.ActualHeight &&
                          editor.Selected == artwork && window.Batteries.Items.Count == liveCount, "artwork follows preview height without changing settings or devices");
                    Click(editor.ClearImage);
                    Check(window.Wallpaper.Children.Count == 2, "remove one layer");
                    Click(view.NextPage);
                    Check(!view.NextPage.IsEnabled && editor.SelectFile(background), "last page");
                    Check(editor.Angle.Minimum == 0 && editor.Angle.Maximum == 360 && editor.Angle.Value == 0, "full rotation range");
                    editor.Angle.Value = 360;
                    editor.StretchImage.IsChecked = true;
                    editor.MirrorX.IsChecked = editor.MirrorY.IsChecked = true;
                    Click(editor.Defaults);
                    Check(editor.Selected is { FlipHorizontal: false, FlipVertical: false, Rotation: 0 } && editor.Angle.Value == 0, "reset orientation");
                    editor.Angle.Value = 265;
                    editor.StretchImage.IsChecked = true;
                    editor.MirrorX.IsChecked = editor.MirrorY.IsChecked = true;
                    Snapshot(dialog, Path.Combine(directory, "image-options.png"));
                    Check(!view.ExampleControls.IsVisible, "hide example controls for options wallpaper");
                    Click(view.PrevPage);
                    Check(view.ExampleDevices.Items.Count == 8, "preview count survives page changes");
                    for (int i = 0; i < 5; i++) Click(view.RemoveExample);
                    dialog.UpdateLayout();
                    Check(view.ExampleDevices.Items.Count == 3 && view.ExampleArt.ActualHeight == normalHeight, "restore original preview");
                    Click(view.AddExample);
                    Check(editor.Selected is { X: .1, Y: .24 } && editor.MirrorY.IsChecked == true && editor.Angle.Value == 131, "page retains draft");
                    if (save) Click(dialog.SaveButton);
                    else dialog.Close();
                }
                catch (Exception ex) { error = ex; dialog.Close(); }
            });
            Click(window.Options);
            if (error != null) throw error;
            var result = WidgetSettings.Load(live);
            Check(window.Placement.Current()?.Id == original.Id, "restored display");
            if (!save)
                Check(result.ScalePercent == 100 && result.Images.All(a => a.Path == "" && a.Rotation == 0) &&
                    window.WidgetScale.ScaleX == 1 && window.Wallpaper.Children.Count == 1, "cancel live changes");
            else
                Check(result.ScalePercent == 125 && result.Stickers.Count == 1 && result.OptionsImage.Fit == Stretch.Fill &&
                    result.WidgetImage is { FlipHorizontal: true, FlipVertical: false, Rotation: 17 } &&
                    result.OptionsImage is { FlipHorizontal: true, FlipVertical: true, Rotation: 265 } &&
                    result.Stickers[0] is { FlipHorizontal: false, FlipVertical: true, Rotation: 131 } &&
                    result.WidgetImage.Path == result.OptionsImage.Path && result.Images.All(i => File.Exists(i.Path)
                        && Path.GetDirectoryName(i.Path) == Path.Combine(directory, "assets")), "dialog imports and persists");
        }
        Console.WriteLine("Screen options, scaling, artwork pages, layers, live preview, cancel and save passed.");
    }

    private static async Task CheckManualRefresh(MainWindow window, string directory, string file)
    {
        var button = (Button)window.FindName("Refresh");
        Exception? error = null;
        _ = window.Dispatcher.InvokeAsync(async () =>
        {
            var options = window.OwnedWindows.OfType<SettingsWindow>().Single();
            try
            {
                var toggle = (CheckBox)options.FindName("ShowManualRefresh");
                var refresh = (Button)options.FindName("RefreshNow");
                Check(toggle.IsChecked == false && refresh.Visibility == Visibility.Collapsed &&
                    options.FindName("Intervals") == null, "manual controls initially off, no interval selector");
                toggle.IsChecked = true;
                ((CheckBox)options.FindName("ShowUnknownDevices")).IsChecked = true;
                await Task.Delay(150);
                Check(refresh.Visibility == Visibility.Visible, "settings refresh action enabled");
                Snapshot(options, Path.Combine(directory, "settings-refresh.png"));
                var editor = Children<TextBox>((ItemsControl)options.FindName("DeviceList")).FirstOrDefault();
                if (editor != null)
                {
                    editor.Text = "모니터링 테스트";
                    options.UpdateReadings(window.Readings.Select(r => r with { Percent = null }).ToArray());
                    options.UpdateLayout();
                    Check(Children<TextBox>(options.DeviceList).Contains(editor) && editor.Text == "모니터링 테스트",
                        "battery loss preserves active editor when unmeasured devices are visible");
                    options.UpdateReadings(window.Readings);
                }
                refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!refresh.IsEnabled && window.IsRefreshing, "no overlapping requests");
                await WaitForMonitor(window, 2);
                Check(refresh.IsEnabled && (editor == null || editor.Text == "모니터링 테스트"), "manual refresh retains edits");
                ((CheckBox)options.FindName("DetectVr")).IsChecked = false;
                ((Button)options.FindName("SaveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            catch (Exception ex) { error = ex; options.Close(); }
        });
        ((Button)window.FindName("Options")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (error != null) throw error;
        await WaitForMonitor(window, 3);
        Check(WidgetSettings.Load(file) is { ShowManualRefresh: true, DetectVr: false } &&
            button.Visibility == Visibility.Visible, "widget refresh enabled on save");
        Check(window.Readings.All(r => !r.Traits.HasFlag(DeviceTraits.Vr) &&
            !r.Id.StartsWith("vr:") && r.Id != "network:nare"), "VR monitoring disabled");
        Snapshot(window, Path.Combine(directory, "widget-refresh.png"));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await WaitForMonitor(window, 4);
        var active = window.Monitoring;
        await Task.Delay(13500);
        Check(!active.IsCompleted && active == window.Monitoring && window.CompletedRefreshes == 4,
            "background monitoring does not restart the full scan on a timer");
    }

    private static readonly string[] LanguageCodes = ["ko", "zh", "ja", "en"];

    private static void CheckLanguageChoices(ComboBox choices, string language) =>
        Check(choices.SelectedValuePath == "Tag" && Equals(choices.SelectedValue, language) &&
            choices.Items.Cast<ComboBoxItem>().Select(item => (string)item.Tag).SequenceEqual(LanguageCodes),
            "active language and four ordered choices");

    // Use an isolated dialog, a mock release and an in-memory startup switch.
    // No desktop monitor, registry access or installer process is needed.
    private static void CheckOtherOptions(string directory)
    {
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var current = ReleaseUpdater.CurrentVersion;
        var newer = new Version(current.Major, current.Minor + 1, 0);
        bool startup = false;
        int writes = 0;
        var registration = new StartupRegistration(() => startup, enabled => { startup = enabled; writes++; });
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        string updates = Path.Combine(directory, "updates", Path.GetRandomFileName());
        string file = Path.Combine(Directory.CreateDirectory(updates).FullName, "settings.json");
        foreach (int minutes in new[] { 4, 5, 1440, 1441 })
        {
            File.WriteAllText(file, $$"""{"Topmost":false,"UpdateIntervalMinutes":{{minutes}}}""");
            var loaded = WidgetSettings.Load(file);
            Check(!loaded.Topmost && loaded.UpdateIntervalMinutes == (minutes is 5 or 1440 ? minutes : 60),
                "valid interval boundaries and fallback for out-of-range settings");
        }
        File.WriteAllText(file, """{"Topmost":false}""");
        Check(new WidgetSettings() is { ShowUpdateIndicator: true, UpdateIntervalMinutes: 60, EnableNarePolling: false } &&
            WidgetSettings.Load(file) is { Topmost: false, ShowUpdateIndicator: true, UpdateIntervalMinutes: 60, EnableNarePolling: false },
            "hourly update indicator with new and legacy settings");
        SettingsWindow Edit(string language, Version version, Func<SettingsWindow, Task> action)
        {
            using var client = UpdateChecks.Client(version);
            var preferences = WidgetSettings.Load(file) with { IsDark = language is "ko" or "ja" };
            Check(preferences.Language == language, "reopen with saved language");
            Loc.Apply(language);
            Theme.Apply(preferences);
            var dialog = new SettingsWindow(preferences, [], file, updater: new ReleaseUpdater(client, updates), startup: registration)
                { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
            var reported = new List<Version>();
            dialog.ReleaseChecked += reported.Add;
            async Task CheckRelease()
            {
                for (int i = 0; i < 100 && !dialog.CheckUpdateButton.IsEnabled; i++) await Task.Delay(20);
                dialog.UpdateLayout();
                Check(reported.Count == 1 && reported[0] == version, "each successful check reports the release once");
                reported.Clear();
                Check(dialog.CheckUpdateButton.IsEnabled && dialog.CurrentVersion.Text == $"v{current}" &&
                    dialog.InstallUpdateButton.IsVisible == (version > current),
                    $"stable version check ({dialog.CurrentVersion.Text}, {dialog.UpdateStatus.Text}, {dialog.InstallUpdateButton.Visibility})");
            }
            Exception? error = null;
            dialog.Loaded += async (_, _) =>
            {
                try
                {
                    Check(dialog.StartWithWindows.IsChecked == startup && dialog.StartWithWindows.IsEnabled, "startup registration read");
                    dialog.OtherTab.IsChecked = true;
                    await CheckRelease();
                    CheckLanguageChoices(dialog.LanguageChoices, language);
                    Check(dialog.ShowUpdateIndicator.IsVisible && dialog.ShowUpdateIndicator.IsEnabled &&
                        dialog.ShowUpdateIndicator.IsChecked == preferences.ShowUpdateIndicator, "indicator preference restored");
                    if (!preferences.ShowUpdateIndicator && version > current)
                    {
                        Click(dialog.CheckUpdateButton);
                        await CheckRelease();
                    }
                    await action(dialog);
                }
                catch (Exception ex) { error = ex; }
                finally { if (dialog.IsVisible) dialog.Close(); }
            };
            bool accepted = dialog.ShowDialog() == true;
            if (error != null) throw error;
            // Persist accepted drafts the same way as the owner, without starting a widget.
            if (accepted) Check((dialog.ResetAllRequested ? new WidgetSettings() : preferences).Save(file), "save accepted options");
            return dialog;
        }
        async Task CheckPicker(SettingsWindow dialog, ComboBox choices, string name, string language)
        {
            var original = choices.SelectedValue;
            Check(choices.IsVisible && choices.IsEnabled && !choices.IsDropDownOpen, $"{name} list starts closed");
            var popup = (Popup)choices.Template.FindName("PART_Popup", choices);
            var toggle = (ToggleButton)choices.Template.FindName("OpenList", choices);
            popup.Opened += (_, _) =>
            {
                // A popup has a separate presentation source from its invisible test window.
                if (PresentationSource.FromVisual(popup.Child)?.RootVisual is UIElement root) root.Opacity = 0;
            };
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ContextIdle);
            Check(choices.IsDropDownOpen && popup.IsOpen && popup.Child.IsVisible, $"open {name} list");
            var panel = (FrameworkElement)popup.Child;
            Check(Math.Abs(panel.ActualWidth - choices.ActualWidth) < 1 &&
                choices.Items.Cast<ComboBoxItem>().All(item => item.IsVisible && item.ActualHeight > 0),
                $"{name} popup width and rendered rows");
            SnapshotPopup(dialog, panel, Path.Combine(directory, $"{name}-list-{language}.png"));
            choices.IsDropDownOpen = false;
            Check(!choices.IsDropDownOpen && toggle.IsChecked == false && Equals(choices.SelectedValue, original),
                $"close without changing {name}");
        }
        var labels = new HashSet<string>();
        for (int i = 0; i < LanguageCodes.Length; i++)
        {
            string language = LanguageCodes[i], next = LanguageCodes[(i + 1) % LanguageCodes.Length];
            Edit(language, newer, async dialog =>
            {
                // ComboBox defers opening until its own Loaded event has run.
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ContextIdle);
                Check(dialog.UpdateStatus.Text == Loc.F("UpdateAvailable", newer), "localized update recommendation");
                Check(dialog.NarePolling.IsChecked == false, "Nare HTTP disabled by default");
                dialog.WidgetTab.IsChecked = true;
                dialog.UpdateLayout();
                Check(dialog.NarePolling.IsVisible && dialog.NarePolling.IsEnabled, "independent Nare switch");
                dialog.NarePolling.IsChecked = true;
                dialog.DetectVr.IsChecked = false;
                Check(!dialog.NarePolling.IsEnabled, "VR disabled blocks Nare polling");
                dialog.DetectVr.IsChecked = true;
                Snapshot(dialog, Path.Combine(directory, $"nare-{language}.png"));
                dialog.OtherTab.IsChecked = true;
                dialog.DeleteDataButton.BringIntoView();
                Click(dialog.DeleteDataButton);
                Check(dialog.ResetConfirmation.IsVisible && !dialog.SaveButton.IsEnabled &&
                    dialog.ResetHeading.Text == Loc.T("DeleteConfirm") &&
                    (string)dialog.ConfirmResetButton.Content == Loc.T("DeleteAndExit"), "localized data deletion warning");
                Snapshot(dialog, Path.Combine(directory, $"delete-{language}.png"));
                Click(dialog.CancelResetButton);
                Check(!dialog.DeleteDataRequested && dialog.SaveButton.IsEnabled, "abort deletion");
                Click(dialog.ResetAllButton);
                Check(dialog.ResetHeading.Text == Loc.T("ResetConfirm"), "ordinary reset still preserves files");
                Click(dialog.CancelResetButton);
                dialog.LanguageChoices.BringIntoView();
                var label = System.Windows.Automation.AutomationProperties.GetName(dialog.ShowUpdateIndicator);
                Check(label == Loc.T("ShowUpdateIndicator") && labels.Add(label) &&
                    dialog.ShowUpdateIndicator.Content is TextBlock text && text.Text == label, "translated update indicator label");
                Snapshot(dialog, Path.Combine(directory, $"update-{language}.png"));
                await CheckPicker(dialog, dialog.LanguageChoices, "language", language);
                await CheckPicker(dialog, dialog.UpdateInterval, "interval", language);
                dialog.UpdateInterval.SelectedValue = 0;
                dialog.CustomIntervalMinutes.Text = "17";
                Snapshot(dialog, Path.Combine(directory, $"custom-interval-{language}.png"));
                dialog.LanguageChoices.SelectedValue = next;
                dialog.StartWithWindows.IsChecked = true;
                dialog.UpdateInterval.SelectedValue = 15;
                dialog.ShowUpdateIndicator.IsChecked = false;
                Check(!dialog.UpdateInterval.IsEnabled, "indicator switch disables interval selection");
                Click(Children<Button>(dialog).Single(b => b.IsCancel && b.IsVisible));
            });
            var unchanged = WidgetSettings.Load(file);
            Check(unchanged.Language == language && Loc.Language == language && unchanged.UpdateIntervalMinutes == 60 &&
                !unchanged.EnableNarePolling,
                "cancel language and interval changes");
            Edit(language, current, dialog =>
            {
                dialog.LanguageChoices.SelectedValue = next;
                Click(dialog.SaveButton);
                return Task.CompletedTask;
            });
            Check(WidgetSettings.Load(file).Language == next, "save selected language");
        }
        Check(!startup && writes == 0 && WidgetSettings.Load(file).ShowUpdateIndicator, "cancel keeps startup and indicator settings");
        Edit("ko", current, dialog =>
        {
            Check(dialog.UpdateStatus.Text == Loc.T("UpToDate"), "current version status");
            var interval = dialog.UpdateInterval;
            int[] values = [5, 15, 30, 60, 180, 360, 720, 1440, 0];
            Check(interval.IsEnabled && Equals(interval.SelectedValue, 60) && interval.Items.Count == values.Length,
                "default update interval and preset count");
            for (int i = 0; i < values.Length; i++)
            {
                interval.SelectedIndex = i;
                Check(Equals(interval.SelectedValue, values[i]), "ordered interval presets and custom choice");
            }
            dialog.UpdateLayout();
            var custom = dialog.CustomIntervalMinutes;
            Check(custom.IsVisible && custom.IsEnabled, "custom interval editor");
            foreach (string invalid in new[] { "", "4", "1441", "9.5", "abc" })
            {
                custom.Text = invalid;
                Click(dialog.SaveButton);
                Check(dialog.IsVisible && dialog.SaveError.IsVisible && !string.IsNullOrWhiteSpace(dialog.SaveError.Text),
                    "invalid minutes block saving");
            }
            custom.Text = "17";
            dialog.NarePolling.IsChecked = true;
            Click(dialog.SaveButton);
            return Task.CompletedTask;
        });
        Check(WidgetSettings.Load(file) is { UpdateIntervalMinutes: 17, EnableNarePolling: true },
            "save valid custom interval and Nare opt-in");
        Edit("ko", current, dialog =>
        {
            Check(Equals(dialog.UpdateInterval.SelectedValue, 0) && dialog.CustomIntervalMinutes.Text == "17",
                "reopen with custom interval");
            dialog.StartWithWindows.IsChecked = true;
            dialog.ShowUpdateIndicator.IsChecked = false;
            Check(!dialog.UpdateInterval.IsEnabled && !dialog.CustomIntervalMinutes.IsEnabled, "disable both interval controls");
            Click(dialog.SaveButton);
            return Task.CompletedTask;
        });
        Check(startup && writes == 1 && WidgetSettings.Load(file) is { ShowUpdateIndicator: false, UpdateIntervalMinutes: 17 },
            "save startup and retain interval when indicator is off");
        var saved = Edit("ko", newer, async dialog =>
        {
            Check(dialog.ShowUpdateIndicator.IsChecked == false && dialog.InstallUpdateButton.IsEnabled,
                "manual update available with the widget indicator disabled");
            Click(dialog.InstallUpdateButton);
            for (int i = 0; i < 200 && dialog.IsVisible; i++) await Task.Delay(20);
        });
        Check(saved.DialogResult == true && File.Exists(saved.VerifiedInstaller?.Path) && writes == 1 &&
            !WidgetSettings.Load(file).ShowUpdateIndicator, "verified update handoff keeps indicator off without redundant startup writes");
        var reset = Edit("ko", new Version(0, 0, 0), dialog =>
        {
            Check(dialog.UpdateStatus.Text == Loc.F("AheadOfRelease", new Version(0, 0, 0)), "no downgrade");
            Click(dialog.ResetAllButton);
            Click(dialog.ConfirmResetButton);
            return Task.CompletedTask;
        });
        Check(reset.ResetAllRequested && !startup && writes == 2 &&
            WidgetSettings.Load(file) is { ShowUpdateIndicator: true, UpdateIntervalMinutes: 60, EnableNarePolling: false },
            "reset disables startup and restores the hourly update indicator");
        File.Delete(saved.VerifiedInstaller!.Path);
        File.Delete(file);
        Directory.Delete(updates);
        Console.WriteLine("Other options, four languages, startup and indicator settings, release events and manual update passed.");
        CheckUpdateIndicator(directory);
        CheckDeleteAndExit(directory);
    }

    private static void CheckLanguagesAndReset(MainWindow window, string directory, string file)
    {
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Edit(Action<SettingsWindow> action)
        {
            Exception? error = null;
            _ = window.Dispatcher.InvokeAsync(() =>
            {
                var dialog = window.OwnedWindows.OfType<SettingsWindow>().Single();
                try { action(dialog); }
                catch (Exception ex) { error = ex; dialog.Close(); }
            });
            Click(window.Options);
            if (error != null) throw error;
        }
        var saved = WidgetSettings.Load(file);
        var languages = LanguageCodes;
        var names = new HashSet<string>();
        var red = Color.FromRgb(196, 44, 64);
        for (int i = 0; i < languages.Length; i++)
        {
            string code = languages[i];
            Check(Loc.Language == code && WidgetSettings.Load(file).Language == code, "language applied without restart");
            Check(names.Add(Loc.T("OtherTab")) && (string)window.Options.ToolTip == Loc.T("Options"),
                "translated tab and widget tooltip");
            if (code != "ko")
                Check(Loc.DeviceText("충전 중") != "충전 중" &&
                    Loc.DeviceName("VR 컨트롤러 오른쪽 2", "vr:test") != "VR 컨트롤러 오른쪽 2", "translate generated device details");
            Edit(dialog =>
            {
                void Capture(string part) => Snapshot(dialog, Path.Combine(directory, $"{part}-{code}.png"));
                Capture("widget-settings");
                dialog.AppearanceTab.IsChecked = true;
                Capture("theme");
                Click(dialog.AppearanceView.NextPage);
                Click(dialog.AppearanceView.NextPage);
                Capture("overlays");
                dialog.ScreenTab.IsChecked = true;
                Capture("screen");
                dialog.OtherTab.IsChecked = true;
                Capture("other");
                var choices = dialog.LanguageChoices;
                CheckLanguageChoices(choices, code);
                Check(((SolidColorBrush)dialog.ResetAllButton.Background).Color == red, "fixed reset color");
                Click(dialog.ResetAllButton);
                Capture("reset");
                Check(dialog.ResetConfirmation.IsVisible && !dialog.SaveButton.IsEnabled &&
                    ((SolidColorBrush)dialog.ConfirmResetButton.Background).Color == red, "confirmation protects reset");
                Click(dialog.CancelResetButton);
                Check(!dialog.ResetConfirmation.IsVisible && !dialog.ResetAllRequested, "abort reset");
                if (i == languages.Length - 1)
                {
                    choices.SelectedValue = languages[0];
                    dialog.Close();
                    return;
                }
                choices.SelectedValue = languages[i + 1];
                if (code == "zh")
                {
                    dialog.AppearanceView.LightMode.IsChecked = true;
                    ((RadioButton)dialog.AppearanceView.ColorsGrid.Children[3]).IsChecked = true;
                }
                Click(dialog.SaveButton);
            });
        }
        Check(Loc.Language == "en" && WidgetSettings.Load(file).Images.SequenceEqual(saved.Images),
            "cancel language change and preserve user artwork");
        Edit(dialog =>
        {
            dialog.OtherTab.IsChecked = true;
            Click(dialog.ResetAllButton);
            Click(dialog.ConfirmResetButton);
        });
        var clean = WidgetSettings.Load(file);
        Check(clean is { Language: "ko", ScalePercent: 100, LockToDisplay: false, Topmost: true,
              IsDark: true, DetectVr: true, AccentColor: Theme.DefaultAccent, ShowManualRefresh: false,
              ShowUnknownDevices: false, Left: null, Top: null } && clean.Stickers.Count == 0 &&
              clean.Images.All(a => a.Path == "") && clean.Devices.All(d => d.Alias == "") &&
              saved.Images.All(a => File.Exists(a.Path)) && window.WidgetScale.ScaleY == 1 &&
              Loc.Language == "ko", "reset settings while retaining original and imported files");
        Console.WriteLine("Four languages, reset confirmation, cancellation and full reset passed.");
    }

    private static void CheckFilters()
    {
        var zero = new Reading("Mouse", "USB", 0, "") { Id = "hid:zero", DefaultVisible = false };
        var vr = zero with { Id = "vr:full", Percent = 100, Traits = DeviceTraits.Vr };
        Reading[] readings = [zero, vr, zero with { Id = "low", Percent = -1 }, zero with { Id = "high", Percent = 101 },
            zero with { Id = "unknown", Percent = null, DefaultVisible = true }, vr with { Id = "vr:unknown", Percent = null }];
        var settings = new WidgetSettings();
        settings.Remember([.. readings, zero with { Id = "missing" }]);
        var dialog = new SettingsWindow(settings, readings);
        var list = (ItemsControl)dialog.FindName("DeviceList");
        var show = (CheckBox)dialog.FindName("ShowUnknownDevices");
        var detect = (CheckBox)dialog.FindName("DetectVr");
        var measured = list.Items.Cast<object>().ToArray();
        show.IsChecked = true;
        var all = list.Items.Cast<object>().ToArray();
        Check(all.Length == 7 && measured.SequenceEqual(all.Take(2)), "0 and 100 in settings despite disabled widget switches");
        detect.IsChecked = false;
        Check(list.Items.Cast<object>().SequenceEqual(new[] { all[0], all[2], all[3], all[4], all[6] }),
            "show unknown preserves VR exclusion");
        show.IsChecked = false;
        Check(list.Items.Count == 1 && list.Items[0] == all[0], "both filters applied");
        detect.IsChecked = true;
        Check(list.Items.Cast<object>().SequenceEqual(measured), "restoring VR preserves battery filter");
        settings.Devices[0].Alias = "편집 중";
        var keyboard = zero with { Id = "new", Name = "Keyboard", Percent = 87 };
        dialog.UpdateReadings([zero with { Percent = 31 }, keyboard]);
        Check(list.Items.Count == 2 && list.Items[0] == measured[0] && settings.Devices[0].Alias == "편집 중" &&
            settings.Devices[^1].Id == keyboard.Id, "monitor adds and removes settings rows without losing drafts");
        dialog.UpdateReadings(readings);
        Check(list.Items.Cast<object>().SequenceEqual(measured), "reconnection restores original settings rows");
        dialog.Close();

        var offline = new SettingsWindow(settings with { ShowUnknownDevices = true, DetectVr = false }, []);
        var toggle = (CheckBox)offline.FindName("ShowUnknownDevices");
        var devices = (ItemsControl)offline.FindName("DeviceList");
        Check(toggle.IsChecked == true && devices.Items.Count == settings.Devices.Count(d => !d.Traits.HasFlag(DeviceTraits.Vr)),
            "restore saved filters with no connected devices");
        toggle.IsChecked = false;
        Check(!devices.HasItems && ((TextBlock)offline.FindName("EmptyNotice")).Visibility == Visibility.Visible,
            "empty state when no battery levels are available");
        offline.Close();
    }

    private static async Task CheckPages(SettingsWindow dialog, string directory, WidgetSettings snapshot)
    {
        T Find<T>(string name) where T : class => (T)dialog.FindName(name);
        void Choose(string name) => Find<RadioButton>(name).IsChecked = true;
        Check(Find<RadioButton>("WidgetTab").IsChecked == true && dialog.FindName("NareAddress") == null,
            "widget page first and no host override");
        var bluetooth = Find<BluetoothPanel>("BluetoothView");
        Check(!bluetooth.IsMonitoring, "Bluetooth starts idle");
        Choose("BluetoothTab");
        await Task.Delay(250);
        for (int i = 0; i < 90 && bluetooth.IsRefreshing; i++) await Task.Delay(100);
        Check(bluetooth.IsMonitoring && !bluetooth.IsRefreshing && BluetoothManager.SessionCount == 0,
            "viewing Bluetooth starts polling but doesn't connect");
        Console.WriteLine("Bluetooth panel: " + ((TextBlock)bluetooth.FindName("Power")).Text);
        Snapshot(dialog, Path.Combine(directory, "bluetooth.png"));
        void CheckAdapterAlignment()
        {
            dialog.UpdateLayout();
            var card = bluetooth.AdapterCard;
            foreach (var item in new FrameworkElement[] { bluetooth.PowerPill, bluetooth.AdapterIcon, bluetooth.WindowsSettingsButton })
            {
                double middle = item.TranslatePoint(new Point(0, item.ActualHeight / 2), card).Y;
                Check(item.ActualHeight > 0 && Math.Abs(middle - card.ActualHeight / 2) <= 1, $"adapter alignment: {item.Name}");
            }
        }
        CheckAdapterAlignment();
        var originalStatus = bluetooth.Power.Text;
        var originalDetails = bluetooth.Capabilities.Text;
        bluetooth.Power.Text = Loc.T("BtPowerOn");
        bluetooth.Capabilities.Text = originalDetails + "\n" + originalDetails;
        CheckAdapterAlignment();
        bluetooth.Power.Text = originalStatus;
        bluetooth.Capabilities.Text = originalDetails;
        Console.WriteLine("Bluetooth adapter card alignment passed.");
        Choose("AppearanceTab");
        await Task.Delay(120);
        Check(!bluetooth.IsMonitoring, "Bluetooth stops polling on exit");
        var appearance = Find<AppearancePanel>("AppearanceView");
        var showTraits = (CheckBox)appearance.FindName("ShowDeviceTraits");
        var examples = (ItemsControl)appearance.FindName("ExampleDevices");
        DeviceTraits[] traits = [DeviceTraits.Radio24 | DeviceTraits.Usb, DeviceTraits.Bluetooth, DeviceTraits.Wired | DeviceTraits.Usb];
        Check(showTraits.IsChecked == true && snapshot.ShowDeviceTraits, "device icons enabled in preview");
        CheckCaptions(examples, true, traits);
        Snapshot(dialog, Path.Combine(directory, "appearance.png"));
        showTraits.IsChecked = false;
        Check(!snapshot.ShowDeviceTraits && snapshot.ShowThemeToggle, "device icon toggle is independent of theme toggle");
        ((RadioButton)appearance.FindName("LightMode")).IsChecked = true;
        ((CheckBox)appearance.FindName("ShowToggle")).IsChecked = false;
        var swatches = (Panel)appearance.FindName("ColorsGrid");
        ((RadioButton)swatches.Children[4]).IsChecked = true;
        Check(!snapshot.IsDark && !snapshot.ShowThemeToggle && snapshot.AccentColor != Theme.DefaultAccent, "customization controls");
        await Task.Delay(120);
        CheckCaptions(examples, false, traits);
        Snapshot(dialog, Path.Combine(directory, "appearance-light.png"));
        string preview = snapshot.AccentColor;
        var palette = new PaletteWindow(preview, value =>
        {
            snapshot.AccentColor = preview = value;
            Theme.Apply(snapshot);
        }) { Owner = dialog, Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        Exception? error = null;
        palette.Loaded += async (_, _) =>
        {
            try
            {
                var hex = (TextBox)palette.FindName("HexInput");
                var apply = (Button)palette.FindName("ApplyColor");
                hex.Text = "#000";
                Check(!apply.IsEnabled, "reject incomplete hex");
                hex.Text = "#1C68DB";
                Check(apply.IsEnabled && preview == "#1C68DB", "valid hex preview");
                await Task.Delay(120);
                Snapshot(palette, Path.Combine(directory, "palette.png"));
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            catch (Exception e) { error = e; palette.Close(); }
        };
        var result = palette.ShowDialog();
        if (error != null) throw error;
        Check(result == true, "palette applies selection");
        Choose("WidgetTab");
        await Task.Delay(100);
        Check(Find<CheckBox>("ShowUnknownDevices").IsChecked == true, "unknown filter preserved across tabs");
        Snapshot(dialog, Path.Combine(directory, "settings-light.png"));
        Console.WriteLine("Page navigation, Bluetooth, VR, theme and palette passed.");
    }

    private static void CheckLongAlias(ItemsControl list)
    {
        var original = list.ItemsSource;
        var preference = new DeviceSetting { Alias = new string('가', 40) };
        var reading = new Reading("Tracker", "SteamVR", 100, "연결됨") { Traits = (DeviceTraits)127 };
        try
        {
            double previous = 0;
            foreach (bool show in new[] { true, false })
            {
                list.ItemsSource = new[] { new MainWindow.DisplayRow(preference, reading, show) };
                CheckCaptions(list, show, [reading.Traits]);
                var name = Children<TextBlock>(list).Single(b => b.Name == "DeviceName");
                var percent = Children<TextBlock>(list).Single(b => b.Name == "Level");
                var icons = Children<ItemsControl>(list).Single(c => c.Name == "TraitIcons");
                Check(name.Text == preference.Alias && name.ActualWidth > previous, "alias uses available space");
                Check(percent.Text == "100%" && percent.ActualWidth > 0, "percentage stays visible");
                if (show)
                {
                    double start = icons.TranslatePoint(new Point(), name).X;
                    Check(Math.Abs(name.ActualWidth - start) <= 1 &&
                        start + icons.ActualWidth <= percent.TranslatePoint(new Point(), name).X + 1,
                        "icons follow the alias without overlapping the percentage");
                }
                previous = name.ActualWidth;
            }
        }
        finally { list.ItemsSource = original; }
    }

    private static void CheckCaptions(ItemsControl list, bool enabled, DeviceTraits[] traits)
    {
        list.UpdateLayout();
        var captions = Children<DeviceCaption>(list).ToArray();
        Check(captions.Length == traits.Length, "one device caption per row");
        for (int i = 0; i < captions.Length; i++)
        {
            var name = (TextBlock)captions[i].FindName("DeviceName");
            var icons = (ItemsControl)captions[i].FindName("TraitIcons");
            Check(name.Visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(name.Text), "device name remains visible");
            var badges = TraitBadge.For(traits[i]).ToArray();
            if (enabled && badges.Length > 0)
                Check(icons.Visibility == Visibility.Visible && icons.Items.Cast<TraitBadge>().SequenceEqual(badges),
                    "all device traits shown beside the name");
            else
                Check(icons.Visibility == Visibility.Collapsed || (enabled && !icons.HasItems), "no visible trait icons");
        }
    }

    private static IEnumerable<T> Children<T>(DependencyObject root) where T : DependencyObject
    {
        for (int n = 0; n < VisualTreeHelper.GetChildrenCount(root); n++)
        {
            var child = VisualTreeHelper.GetChild(root, n);
            if (child is T match) yield return match;
            foreach (var nested in Children<T>(child)) yield return nested;
        }
    }

    private static void ReadmePreview()
    {
        // Keep the window off-screen and unloaded so monitoring never starts.
        _ = new Application();
        var widget = new MainWindow(Path.Combine("obj", Path.GetRandomFileName()));
        VisualTreeHelper.SetRootDpi(widget, new DpiScale(2, 2));
        TextOptions.SetTextFormattingMode(widget, TextFormattingMode.Ideal);
        widget.Notice.Visibility = Visibility.Collapsed;
        static MainWindow.DisplayRow Sample(string name, string kind, int level, DeviceTraits traits, bool charging = false) =>
            new(new DeviceSetting(), new Reading(name, "", level, "") { Kind = kind, Traits = traits, IsCharging = charging }, true);
        widget.Batteries.ItemsSource = new[]
        {
            Sample("무선 마우스", "mouse", 86, DeviceTraits.Radio24 | DeviceTraits.Usb),
            Sample("헤드셋", "headset", 64, DeviceTraits.Bluetooth, true),
            Sample("게임패드", "gamepad", 22, DeviceTraits.Bluetooth | DeviceTraits.Gamepad),
            Sample("허리 트래커", "tracker", 75, DeviceTraits.Vr | DeviceTraits.Radio24)
        };
        var content = (FrameworkElement)widget.Content;
        content.Measure(new Size(widget.Width, double.PositiveInfinity));
        content.Arrange(new Rect(0, 0, widget.Width, content.DesiredSize.Height));
        content.UpdateLayout();
        Directory.CreateDirectory("docs");
        RenderPng(content, content.RenderSize, 2, Path.Combine("docs", "widget.png"));
    }

    // Popup renders in its own HWND. Use its actual location to include it in the WPF preview.
    private static void SnapshotPopup(Window window, FrameworkElement popup, string path)
    {
        var body = (FrameworkElement)window.Content;
        var location = body.PointFromScreen(popup.PointToScreen(new Point()));
        var bounds = Rect.Union(new Rect(body.RenderSize), new Rect(location, popup.RenderSize));
        var preview = new DrawingVisual();
        using (var drawing = preview.RenderOpen())
        {
            drawing.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
            drawing.DrawRectangle(new VisualBrush(body), null, new Rect(body.RenderSize));
            drawing.DrawRectangle(new VisualBrush(popup), null, new Rect(location, popup.RenderSize));
            drawing.Pop();
        }
        RenderPng(preview, bounds.Size, 1, path);
    }

    private static void Snapshot(Window window, string path)
    {
        window.UpdateLayout();
        var content = (FrameworkElement)window.Content;
        // The root's unscaled layout size can differ from the real viewport.
        if (window is MainWindow widget)
        {
            var bounds = content.TransformToAncestor(widget).TransformBounds(new Rect(content.RenderSize));
            var dpi = VisualTreeHelper.GetDpi(widget);
            Console.WriteLine($"Widget {widget.WidgetScale.ScaleX:P0} content {bounds.Width:F1} × {bounds.Height:F1}, viewport {window.ActualWidth:F1} × {window.ActualHeight:F1}.");
            Check(bounds.Right <= window.ActualWidth + 2 / dpi.DpiScaleX &&
                  bounds.Bottom <= window.ActualHeight + 2 / dpi.DpiScaleY, "scaled content fits the window");
        }
        RenderPng(content, new Size(window.ActualWidth, window.ActualHeight), 1, path);
    }

    private static void RenderPng(Visual content, Size size, int scale, string path)
    {
        var image = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale),
            (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        image.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(path);
        encoder.Save(output);
    }
}
