using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace LauncherTray;

/// <summary>
/// バージョン情報ダイアログ (トレイ右クリック「バージョン表示」)。
/// LauncherTray / 同梱 Launcher / ランタイム / OS のバージョンを表示する。
/// </summary>
public partial class VersionWindow : Window
{
    /// <param name="iconPath">ウィンドウアイコンに使う .ico のパス (空なら launcher.ico → 埋め込みアイコン)。</param>
    public VersionWindow(string iconPath)
    {
        InitializeComponent();
        Launcher.Services.ThemeService.AttachDialogTitleBar(this);

        // ウィンドウアイコンはトレイと同じソース (launcher.ico → 埋め込みアイコン) を使う
        try
        {
            using var icon = TrayRunner.ResolveIcon(iconPath);
            Icon = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        catch
        {
            // アイコン取得に失敗してもダイアログ自体は表示する
        }

        var lines = new List<string>
        {
            $"LauncherTray   {AssemblyVersion()}",
            $"Launcher       {FileVersion("Launcher.dll")}",
            $".NET ランタイム {Environment.Version}",
            $"OS             {Environment.OSVersion}",
        };
        Body.Text = string.Join(Environment.NewLine, lines);

        // トレイ (バックグラウンドプロセス) から開いた場合はフォアグラウンド ロックで
        // アクティブにならないことがある → フォーカスを取得する (Launcher 側のヘルパーを共用)
        ContentRendered += (_, _) => Launcher.Services.ForegroundHelper.ForceForeground(this);
    }

    private static string AssemblyVersion()
        => typeof(VersionWindow).Assembly.GetName().Version?.ToString() ?? "不明";

    private static string FileVersion(string fileName)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, fileName);
            if (!File.Exists(path))
                return "(同梱されていません)";
            return FileVersionInfo.GetVersionInfo(path).FileVersion ?? "不明";
        }
        catch
        {
            return "不明";
        }
    }
}
