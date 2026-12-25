using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace Launcher.Services;

/// <summary>
/// 物理ピクセル座標 ↔ WPF (DIP) 座標の変換。
/// DPI は対象ビジュアルの値を使い、作業エリアは
/// MonitorFromPoint / GetMonitorInfo (本機で利用可能な API) で取得する。
/// </summary>
internal static class DpiHelper
{
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public NativeRect rcMonitor;
        public NativeRect rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

    /// <summary>物理座標の点を、対象ビジュアルの DPI で DIP 座標に変換する。</summary>
    public static Point ToDip(Visual visual, int x, int y)
    {
        double s = VisualTreeHelper.GetDpi(visual).DpiScaleX;
        return ToDip(x, y, s);
    }

    internal static Point ToDip(int x, int y, double scale) => new(x / scale, y / scale);

    internal static Point MenuPosition(Point mouse, Rect work, Size size)
    {
        double top = mouse.Y + 4;
        if (top + size.Height > work.Bottom)
            top = mouse.Y - size.Height;
        return Fit(new Point(mouse.X, top), work, size);
    }

    internal static Point FlyoutPosition(Rect parent, double top, Rect work, Size size)
    {
        double right = parent.Right + 4;
        double left = right + size.Width <= work.Right ? right : parent.Left - size.Width - 4;
        return Fit(new Point(left, top), work, size);
    }

    private static Point Fit(Point p, Rect work, Size size) => new(
        Math.Clamp(p.X, work.Left, Math.Max(work.Left, work.Right - size.Width)),
        Math.Clamp(p.Y, work.Top, Math.Max(work.Top, work.Bottom - size.Height)));

    /// <summary>指定物理点を含むモニタの作業領域 (DIP)。</summary>
    public static Rect WorkAreaForPoint(Visual visual, int x, int y)
    {
        double s = VisualTreeHelper.GetDpi(visual).DpiScaleX;
        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        var h = MonitorFromPoint(new NativePoint { x = x, y = y }, MonitorDefaultToNearest);
        if (h == IntPtr.Zero || !GetMonitorInfo(h, ref info))
            return SystemParameters.WorkArea; // フォールバック: 主モニタ作業領域
        var r = info.rcWork;
        return new Rect(r.Left / s, r.Top / s, (r.Right - r.Left) / s, (r.Bottom - r.Top) / s);
    }
}
