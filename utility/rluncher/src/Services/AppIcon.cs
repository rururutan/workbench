using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Launcher.Services;

public static class AppIcon
{
    // null の場合、WPF が実行ファイルのアイコンを使用する。
    public static ImageSource? Resolve()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "launcher.ico");
        if (!File.Exists(local))
            return null;
        try
        {
            using var stream = File.OpenRead(local);
            var icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            icon.Freeze();
            return icon;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            return null;
        }
    }
}
