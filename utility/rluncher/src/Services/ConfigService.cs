using System.Collections.ObjectModel;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using Launcher.Models;

namespace Launcher.Services;

/// <summary>launcher.json の読み書きを担当する。</summary>
public static class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        // 日本語をエスケープせずそのまま出力し、手編集しやすくする
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>設定ファイルのパス (exe と同じフォルダ)。</summary>
    public static string ConfigFilePath => Path.Combine(AppContext.BaseDirectory, "launcher.json");

    /// <summary>設定を読み込む。ファイルが無ければ既定値を作成して保存する。</summary>
    public static AppConfig Load()
    {
        try
        {
            try
            {
                var config = ReadExisting(out var errors);
                if (errors.Count > 0)
                    MessageBox.Show($"不正な項目を除いて表示します。修正するまで保存は停止します。\n{ConfigFilePath}\n{Describe(errors)}",
                        "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                return config;
            }
            catch (FileNotFoundException)
            {
                var defaults = CreateDefaults();
                Save(defaults);
                return defaults;
            }
        }
        catch (Exception ex)
        {
            var fallback = CreateDefaults();
            fallback.SaveBlocked = true;
            MessageBox.Show($"設定を読み込めません。今回は既定の設定で起動し、変更の保存を停止します。\n{ConfigFilePath}\n{ex.Message}",
                "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
            return fallback;
        }
    }

    internal static AppConfig ReadExisting()
    {
        var config = ReadExisting(out var errors);
        if (errors.Count > 0)
            throw new JsonException(Describe(errors));
        return config;
    }

    private static AppConfig ReadExisting(out List<string> errors)
    {
        using var stream = File.OpenRead(ConfigFilePath);
        using var reader = new StreamReader(stream);
        var config = Parse(reader.ReadToEnd(), out errors);
        config.FileStamp = File.GetLastWriteTimeUtc(stream.SafeFileHandle);
        return config;
    }

    internal static AppConfig Parse(string json, out List<string> errors)
    {
        var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
        if (config?.Items == null)
            throw new JsonException("Items に項目の配列を指定してください。");
        errors = new();
        Validate(config.Items, "Items", errors);
        config.SaveBlocked = errors.Count > 0;
        return config;
    }

    private static string Describe(List<string> errors) =>
        string.Join("\n", errors.Take(5)) + (errors.Count > 5 ? $"\nほか {errors.Count - 5} 件" : "");

    // 読み込み時は表示用のコピーだけから不正な行を除く。保存前の検証では変更しない。
    private static void Validate(ObservableCollection<LaunchItem> items, string path, List<string>? errors)
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            string? error = item == null ? "項目が null です。" :
                string.IsNullOrWhiteSpace(item.Name) ? "名前が空です。" :
                item.Children == null && string.IsNullOrWhiteSpace(item.Path) ? "起動先が空です。" : null;
            if (error != null)
            {
                string message = $"{path}[{i}] {error}";
                if (errors == null)
                    throw new JsonException(message);
                errors.Add(message);
                items.RemoveAt(i);
            }
            else if (item?.Children != null)
                Validate(item.Children, $"{path}[{i}].Children", errors);
        }
    }

    /// <summary>設定を保存する。</summary>
    public static void Save(AppConfig config)
    {
        if (config.SaveBlocked)
            throw new IOException("設定ファイルの読み込みに失敗したため保存できません。");
        Validate(config.Items, "Items", null);
        var temp = ConfigFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(config, JsonOptions));
            var stamp = File.GetLastWriteTimeUtc(temp);
            File.Move(temp, ConfigFilePath, overwrite: true);
            config.FileStamp = stamp;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static AppConfig CreateDefaults()
    {
        var windows = Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows";
        return new AppConfig
        {
            Items = new ObservableCollection<LaunchItem>
            {
                new()
                {
                    Name = "メモ帳",
                    Path = Path.Combine(windows, "System32", "notepad.exe"),
                },
                new()
                {
                    Name = "エクスプローラー",
                    Path = Path.Combine(windows, "explorer.exe"),
                    Arguments = @"%USERPROFILE%",
                },
                new()
                {
                    Name = "PowerShell",
                    Path = Path.Combine(windows, "System32", "WindowsPowerShell", "v1.0", "powershell.exe"),
                },
                new()
                {
                    Name = "システム ツール",
                    Children = new ObservableCollection<LaunchItem>
                    {
                        new()
                        {
                            Name = "コマンド プロンプト",
                            Path = Path.Combine(windows, "System32", "cmd.exe"),
                        },
                        new()
                        {
                            Name = "タスク マネージャー",
                            Path = Path.Combine(windows, "System32", "Taskmgr.exe"),
                        },
                    },
                },
            },
        };
    }
}
