using System.Windows;
using System.Windows.Interop;
using Launcher.Services;

namespace Launcher;

public partial class App : Application
{
    private MenuHost? _host;
    private HwndSource? _themeWatcher;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        int? x = null;
        int? y = null;
        for (int i = 0; i + 1 < e.Args.Length; i++)
        {
            if (e.Args[i] == "--mouse-x" && int.TryParse(e.Args[i + 1], out int mx))
                x = mx;
            if (e.Args[i] == "--mouse-y" && int.TryParse(e.Args[i + 1], out int my))
                y = my;
        }

        ThemeService.ApplyTo(this);
        _themeWatcher = ThemeService.WatchSystemThemeChanges(() => ThemeService.ApplyTo(this));
        _host = new MenuHost(resident: false);
        if (!_host.IsOwner)
        {
            MenuHost.SendShowCommand(x, y);
            Shutdown();
            return;
        }
        if (!_host.Show(x, y))
            Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        _themeWatcher?.Dispose();
        base.OnExit(e);
    }
}
