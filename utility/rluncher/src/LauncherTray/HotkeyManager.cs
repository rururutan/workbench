using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LauncherTray;

/// <summary>
/// グローバルホットキー (RegisterHotKey)。非表示メッセージウィンドウに登録し、
/// ホットキー押下で Pressed イベントが発生する。キーが他アプリで使用中なら TryRegister が false。
/// </summary>
public sealed class HotkeyManager : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x1AC1;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly Window _messageWindow;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _registered;

    /// <summary>ホットキー押下で発生する。</summary>
    public event Action? Pressed;

    public HotkeyManager()
    {
        // WM_HOTKEY を受け取るための非表示ウィンドウ
        // (ShutdownMode=OnExplicitShutdown なので非表示化してもアプリは終了しない)
        _messageWindow = new Window
        {
            Width = 0,
            Height = 0,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0,
        };
        _messageWindow.Show();
        _messageWindow.Hide();
        _hwnd = new WindowInteropHelper(_messageWindow).EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    /// <summary>ホットキーを登録する。他アプリで使用中 (または登録失敗) なら false を返す。</summary>
    public bool TryRegister(HotkeySpec spec)
    {
        if (_hwnd == IntPtr.Zero)
            return false;
        var (mods, vk) = spec.ToWin32();
        _registered = RegisterHotKey(_hwnd, HotkeyId, mods, vk);
        return _registered;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt64() == HotkeyId)
        {
            Pressed?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_registered && _hwnd != IntPtr.Zero)
            UnregisterHotKey(_hwnd, HotkeyId);
        _source?.RemoveHook(WndProc);
        _messageWindow.Close();
    }
}
