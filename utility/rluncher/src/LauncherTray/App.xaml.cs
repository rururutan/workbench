using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;

namespace LauncherTray;

/// <summary>
/// 常駐トレイプロセス (LauncherTray)。
/// デスクトップの空所をダブルクリック / トレイアイコンの左クリックで Launcher を起動する
/// (グローバルホットキーは launcher-tray.json で有効化可能、既定は使用しない)。
/// Launcher が既に起動中なら、Launcher 側の単一インスタンス機構が「メニューを表示」に変わります。
/// </summary>
public partial class App : Application
{
    private const string MutexName = @"Local\LauncherTray_SingleInstance";

    private Launcher.Services.MenuHost? _host;
    private Mutex? _mutex;
    private HotkeyManager? _hotkey;
    private DesktopDoubleClickWatcher? _desktopWatcher;
    private TrayRunner? _tray;
    private VersionWindow? _versionWindow;
    private System.Windows.Interop.HwndSource? _themeWatcher;
    private TrayConfig _config = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // トレーイの右クリックメニュー (WinForms) をシステムテーマ (ダークモード) に追随させる
        try { System.Windows.Forms.Application.SetColorMode(System.Windows.Forms.SystemColorMode.System); } catch { }

        // テーマ (ダーク/ライト) を OS 設定に追従させる (バージョンダイアログなどの WPF ウィンドウ用)
        try { ThemeService.ApplyTo(this); } catch { /* テーマ失敗でも起動は続ける (既定色になるだけ) */ }
        _themeWatcher = ThemeService.WatchSystemThemeChanges(() =>
        {
            ThemeService.ApplyTo(this);
            foreach (Window window in Windows)
                if (window is Launcher.Views.MenuWindow or Launcher.Views.FlyoutMenuWindow)
                    Launcher.Services.MenuBackdrop.Apply(window, _host?.UseAcrylic == true);
        });

        // --- 単一インスタンス判定 ---
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // 既に常駐プロセスが動いているなら、このプロセスは即用終了
            Shutdown();
            return;
        }

        _config = TrayConfig.Load();
        var launcherPath = _config.ResolveLauncherPath();
        bool bundled = string.Equals(launcherPath, Path.Combine(AppContext.BaseDirectory, "Launcher.exe"),
            StringComparison.OrdinalIgnoreCase);
        if (bundled)
            _host = new Launcher.Services.MenuHost(resident: true);

        void RequestMenu(int? x = null, int? y = null)
        {
            if (bundled)
            {
                Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        if (_host?.IsOwner != true)
                        {
                            _host?.Dispose();
                            _host = null;
                            _host = new Launcher.Services.MenuHost(resident: true);
                        }
                        if (_host.IsOwner)
                            _host.Show(x, y);
                        else
                            _ = Task.Run(() => Launcher.Services.MenuHost.SendShowCommand(x, y));
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, "メニューを表示できませんでした", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                });
                return;
            }
            var args = x.HasValue && y.HasValue ? $"--mouse-x {x} --mouse-y {y}" : null;
            _ = Task.Run(() => LaunchLauncher(launcherPath, args));
        }

        // --- グローバルホットキー (既定: 無効) ---
        var hotkey = _config.Hotkey;

        if (hotkey.Enabled)
        {
            try
            {
                _hotkey = new HotkeyManager();
                if (!_hotkey.TryRegister(hotkey))
                    throw new InvalidOperationException("他のアプリで使用中の可能性があります。");
                _hotkey.Pressed += () => RequestMenu();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"グローバルホットキー ({hotkey.Modifiers}+{hotkey.Key}) の登録に失敗しました。\n{ex.Message}",
                    "LauncherTray", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // --- デスクトップ空所ダブルクリック (Clauncher / Orchis ランチャー風) ---
        try
        {
            _desktopWatcher = new DesktopDoubleClickWatcher();
            _desktopWatcher.DismissRequested += target =>
            {
                if (MainWindow is Launcher.Views.MenuWindow { IsVisible: true } menu)
                    Dispatcher.InvokeAsync(() => menu.DismissOutsideClick(target));
            };
            _desktopWatcher.DoubleClicked += p => RequestMenu(p.X, p.Y);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"デスクトップ ダブルクリック監視の開始に失敗しました:\n{ex.Message}", "LauncherTray",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }

        // --- トレイアイコン ---
        var tooltip = "プログラムランチャー\n(デスクトップの空所をダブルクリック / トレイ左クリックで起動)";
        try
        {
            var icon = TrayRunner.ResolveIcon(_config.IconPath);
            // 左クリック時はクリック位置 (画面座標) を渡し、メニューをマウス付近に表示させる
            _tray = new TrayRunner(tooltip, icon,
                p => RequestMenu(p?.X, p?.Y),
                () => _host,
                ShowVersion,
                Shutdown);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"トレイアイコンの作成に失敗しました:\n{ex.Message}", "LauncherTray",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    /// <summary>トレイ右クリック「バージョン表示」→ バージョン情報ダイアログを表示する (1 つまで)。</summary>
    private void ShowVersion()
    {
        if (_versionWindow is { IsLoaded: true } existing)
        {
            existing.Activate();
            return;
        }
        _versionWindow = new VersionWindow(_config.IconPath);
        _versionWindow.Closed += (_, _) => _versionWindow = null;
        _versionWindow.Show();
        _versionWindow.Activate();
    }

    private static void LaunchLauncher(string launcherPath, string? arguments = null)
    {
        try
        {
            if (!File.Exists(launcherPath))
                throw new FileNotFoundException($"Launcher が見つかりません: {launcherPath}");
            Process.Start(new ProcessStartInfo { FileName = launcherPath, Arguments = arguments ?? "", UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Launcher の起動に失敗しました:\n{ex.Message}", "LauncherTray",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        _tray?.Dispose();
        _desktopWatcher?.Dispose();
        _hotkey?.Dispose();
        _themeWatcher?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
