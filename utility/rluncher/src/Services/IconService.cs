using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Launcher.Models;

namespace Launcher.Services;

/// <summary>項目のアイコンを解決する (指定画像があればそれ、なければ执行程序から抽出)。</summary>
public static class IconService
{
    public static void PopulateIcons(AppConfig config)
    {
        PopulateIcons(config.Items);
    }

    /// <summary>項目一覧 (カテゴリの子項目含む) のアイコンを解決して設定する。</summary>
    public static void PopulateIcons(IEnumerable<LaunchItem> items)
    {
        foreach (var item in items)
        {
            item.IconImage = ResolveIcon(item);
            // カテゴリなら子項目も再帰的に解決する
            if (item.Children != null)
                PopulateIcons(item.Children);
        }
    }

    public static ImageSource? ResolveIcon(LaunchItem item)
    {
        try
        {
            // 1. 項目で明示的に指定されたアイコン画像
            if (!string.IsNullOrWhiteSpace(item.IconPath) && File.Exists(item.IconPath))
            {
                using var stream = File.OpenRead(item.IconPath);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }

            if (InstalledApps.GetShellPath(item) is string shellPath)
            {
                var appIcon = ExtractIcon(shellPath, shellItem: true);
                if (appIcon != null)
                    return appIcon;
            }

            // 2. 执行程序 (.exe) のアイコンを Win32 API で抽出
            //    (System.Drawing 依存を避けるため SHGetFileInfo を直接使用)
            if (!string.IsNullOrWhiteSpace(item.Path) && File.Exists(item.Path))
            {
                return ExtractIcon(item.Path, shellItem: false);
            }
        }
        catch
        {
            // アイコン解決に失敗しても起動自体は可能なので黙って無視する
        }
        return null;
    }

    private const uint SHGFI_ICON = 0x000000100;      // SHGFI_ICON (Win32 定数: 0x100)

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl,
        uint attributes, out uint received);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(IntPtr pathOrPidl, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static ImageSource? ExtractIcon(string path, bool shellItem)
    {
        const uint SHGFI_PIDL = 0x8;
        var info = new SHFILEINFO();
        IntPtr input = IntPtr.Zero;
        try
        {
            if (shellItem)
            {
                if (SHParseDisplayName(path, IntPtr.Zero, out input, 0, out _) < 0 || input == IntPtr.Zero)
                    return null;
            }
            else
                input = Marshal.StringToCoTaskMemUni(path);

            uint flags = shellItem ? SHGFI_ICON | SHGFI_PIDL : SHGFI_ICON;
            var result = SHGetFileInfo(input, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), flags);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
                return null;

            var bitmap = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return bitmap;
        }
        finally
        {
            Marshal.FreeCoTaskMem(input);
            // WPF 側はアイコンのクローンを持つため、元のハンドルは破棄してよい
            if (info.hIcon != IntPtr.Zero)
                DestroyIcon(info.hIcon);
        }
    }
}
