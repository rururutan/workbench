using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Launcher.Models;

namespace Launcher.Services;

/// <summary>項目に設定されたプログラムを起動する。</summary>
public static class LaunchService
{
    /// <summary>UAC 昇格がユーザーにキャンセルされた場合の Win32 エラーコード。</summary>
    private const int ERROR_CANCELLED = 1223;

    public static void Launch(LaunchItem item)
    {
        var path = item.Path?.Trim();
        if (string.IsNullOrEmpty(path))
            throw new InvalidOperationException("プログラムが設定されていません。右クリックで設定を編集してください。");

        var psi = new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true,
            WorkingDirectory = ResolveWorkingDirectory(item, path),
        };
        if (!string.IsNullOrWhiteSpace(item.Arguments))
            psi.Arguments = item.Arguments;
        if (item.RunAsAdmin)
            psi.Verb = "runas";

        try
        {
            Process.Start(psi);
        }
        catch (Win32Exception ex) when (item.RunAsAdmin && ex.NativeErrorCode == ERROR_CANCELLED)
        {
            throw new InvalidOperationException("管理者権限での実行がキャンセルされました。");
        }
    }

    /// <summary>カレントディレクトリを解決する。未設定なら执行程序のフォルダを使う。</summary>
    private static string? ResolveWorkingDirectory(LaunchItem item, string path)
    {
        if (!string.IsNullOrWhiteSpace(item.WorkingDirectory))
        {
            var dir = item.WorkingDirectory;
            if (Directory.Exists(dir))
                return dir;
        }

        // フォルダパスやコマンドそのものもそのまま渡せるよう、ファイル存在時のみ親フォルダを使う
        try
        {
            if (File.Exists(path))
                return Path.GetDirectoryName(path);
        }
        catch
        {
            // 無効なパス文字列でも shell 起動は試行する
        }
        return null;
    }
}