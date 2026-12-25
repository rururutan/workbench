using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Launcher.Services;

/// <summary>
/// ウィンドウをフォアグラウンド (アクティブ) に強制するヘルパー。
/// 「最後にキーボード入力を受け取ったプロセス」以外は SetForegroundWindow が拒否される
/// (フォアグラウンド ロック) ため、デスクトップ等から起動したメニューは「表示されるが
/// アクティブにならない」ことがあり、結果としてフォーカス喪失 (Deactivated) の検出が働かない。
/// → 現在のフォアグラウンド線程へ一時的に AttachThreadInput し、取得権限を得てから戻す。
/// </summary>
public static class ForegroundHelper
{
    public static void ForceForeground(Window window)
    {
        try
        {
            IntPtr self = new WindowInteropHelper(window).Handle;
            if (self == IntPtr.Zero)
                return;
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == self)
                return;

            uint selfThread = GetCurrentThreadId();
            uint fgThread = GetWindowThreadProcessId(fg, out _);
            if (fgThread != 0 && fgThread != selfThread && AttachThreadInput(selfThread, fgThread, true))
            {
                try
                {
                    BringWindowToTop(self);
                    SetForegroundWindow(self);
                }
                finally
                {
                    AttachThreadInput(selfThread, fgThread, false);
                }
            }
            else
            {
                BringWindowToTop(self);
                SetForegroundWindow(self);
            }
        }
        catch
        {
            // フォアグラウンド取得に失敗しても致命的ではない (フォーカスがデスクトップに残るだけ)
        }
    }

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
