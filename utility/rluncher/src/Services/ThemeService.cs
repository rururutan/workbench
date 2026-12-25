using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Launcher.Services;

/// <summary>Windows のダークモード設定を検出し、WPF のリソースを切り替える。</summary>
public static class ThemeService
{
    private const int DwmUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void AttachDialogTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) => ApplyDialogTitleBar(window);
    }

    public static void ApplyDialogTitleBar(Window window)
    {
        if (window.WindowStyle == WindowStyle.None || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            return;
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;
        int dark = IsDarkTheme() && !SystemParameters.HighContrast ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
    }

    /// <summary>現在のシステムがダークモードかどうかをレジストリから判定する。</summary>
    public static bool IsDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
                return value == 0;
        }
        catch
        {
            // レジストリを読めない環境ではライトモード扱いにする
        }
        return false;
    }

    /// <summary>アプリケーション全体にテーマのリソース辞書を適用する。</summary>
    public static void ApplyTo(Application app)
    {
        var uri = new Uri(IsDarkTheme() ? "Themes/Dark.xaml" : "Themes/Light.xaml", UriKind.Relative);
        app.Resources.MergedDictionaries.Clear();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = uri });
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Launcher;component/Themes/ToolTip.xaml", UriKind.Relative)
        });
        foreach (Window window in app.Windows)
            ApplyDialogTitleBar(window);
    }

    /// <summary>システムテーマの変更 (WM_SETTINGCHANGE) を監視し、変更時にコールバックする。</summary>
    public static HwndSource WatchSystemThemeChanges(Action onChange)
    {
        var source = new HwndSource(new HwndSourceParameters("ThemeWatcher")
        {
            Width = 0,
            Height = 0,
            PositionX = -32000,
            PositionY = -32000,
            WindowStyle = 0,
        });
        source.AddHook(new HwndSourceHook(WndProc));
        _themeChangeCallback = onChange;
        return source;
    }

    private static Action? _themeChangeCallback;

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_SETTINGCHANGE = 0x001A;
        if (msg == WM_SETTINGCHANGE)
        {
            string? text = lParam != IntPtr.Zero
                ? System.Runtime.InteropServices.Marshal.PtrToStringUni(lParam)
                : null;
            // アプリテーマ変更は通常 "ImmersiveColorSet" が届くが、空・他値でも再判定する
            if (text is null or "ImmersiveColorSet")
                _themeChangeCallback?.Invoke();
        }
        return IntPtr.Zero;
    }
}
