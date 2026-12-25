using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Windows;
using Launcher.Views;

namespace Launcher.Services;

/// <summary>常駐版と単体版で共有するメニュー。パイプは別の exe からの表示要求にのみ使う。</summary>
public sealed class MenuHost : IDisposable
{
    private const string PipeName = @"Local\Launcher_Control";
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stop = new();
    private readonly MenuWindow? _menu;
    private bool _showing;
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(2);

    public bool IsOwner => _menu != null;

    public MenuHost(bool resident)
    {
        _mutex = new Mutex(false, @"Local\Launcher_SingleInstance", out bool first);
        if (!first)
            return;

        var config = ConfigService.Load();
        IconService.PopulateIcons(config);
        _menu = new MenuWindow(config, resident);
        Application.Current.MainWindow = _menu;
        if (resident)
            _menu.Prepare();
        _ = ListenAsync(_stop.Token);
    }

    public bool UseAcrylic => _menu?.Config.UseAcrylic == true;

    public void ToggleAcrylic()
    {
        if (_menu == null)
            return;
        ReloadIfChanged(_menu);
        var config = _menu.Config;
        config.UseAcrylic = !config.UseAcrylic;
        try { ConfigService.Save(config); }
        catch
        {
            config.UseAcrylic = !config.UseAcrylic;
            throw;
        }
        MenuBackdrop.Apply(_menu, config.UseAcrylic);
    }

    private static void ReloadIfChanged(MenuWindow menu)
    {
        var current = menu.Config;
        try
        {
            if (!current.SaveBlocked && File.GetLastWriteTimeUtc(ConfigService.ConfigFilePath) == current.FileStamp)
                return;
            var config = ConfigService.ReadExisting();
            IconService.PopulateIcons(config);
            menu.Reload(config);
        }
        catch (Exception ex)
        {
            // 破損したファイルに対して毎回警告しない。一時的な読み取り失敗は次回再試行する。
            bool warn = !current.SaveBlocked;
            current.SaveBlocked = true;
            if (warn)
                MessageBox.Show($"設定を再読み込みできません。現在のメニューを維持し、保存を停止します。\n{ConfigService.ConfigFilePath}\n{ex.Message}",
                    "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public bool Show(int? x, int? y)
    {
        if (_menu == null || _showing || _menu.IsBusy || FlyoutMenuWindow.AnyOpen)
            return false;
        _showing = true;
        try
        {
            if (!_menu.IsVisible)
                ReloadIfChanged(_menu);
            _menu.Present(x, y);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "メニューを表示できませんでした", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        finally { _showing = false; }
    }

    private async Task ListenAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(stop);
                using var reader = new StreamReader(server);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(CommandTimeout);
                var parts = (await reader.ReadLineAsync(timeout.Token))?.Split(' ');
                if (parts is ["SHOW", var sx, var sy] && int.TryParse(sx, out int x) && int.TryParse(sy, out int y))
                    Show(x, y);
                else if (parts is ["SHOW"])
                    Show(null, null);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (OperationCanceledException) { /* 読み込み期限切れ。次の接続を待つ。 */ }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("Launcher_Control: {0}", ex);
                await Task.Delay(ex is IOException ? 100 : 1000);
            }
        }
    }

    public static void SendShowCommand(int? x, int? y)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(2000);
            using var writer = new StreamWriter(client);
            writer.WriteLine(x.HasValue && y.HasValue ? $"SHOW {x} {y}" : "SHOW");
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            MessageBox.Show(ex.Message, "メニューを表示できませんでした");
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        _mutex.Dispose();
    }
}
