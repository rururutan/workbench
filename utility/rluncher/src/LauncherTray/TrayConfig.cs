using System.IO;
using System.Text.Json;

namespace LauncherTray;

/// <summary>launcher-tray.json (LauncherTray.exe と同ディレクトリ) の読み込み。</summary>
public sealed class TrayConfig
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string ConfigFilePath => Path.Combine(AppContext.BaseDirectory, "launcher-tray.json");

    /// <summary>Launcher.exe のフルパス。空ならこの exe と同じ場所の Launcher.exe。</summary>
    public string LauncherPath { get; set; } = string.Empty;

    /// <summary>
    /// トレーイアイコン (.ico) のパス。
    /// 空なら、この exe と同じ場所の launcher.ico (なければ埋め込みアイコン) を使う。
    /// </summary>
    public string IconPath { get; set; } = string.Empty;

    /// <summary>グローバルホットキー。</summary>
    public HotkeySpec Hotkey { get; set; } = new();

    /// <summary>起動対象の実パスを解決する。</summary>
    public string ResolveLauncherPath()
        => string.IsNullOrWhiteSpace(LauncherPath)
            ? Path.Combine(AppContext.BaseDirectory, "Launcher.exe")
            : LauncherPath;

    public static TrayConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                var config = JsonSerializer.Deserialize<TrayConfig>(File.ReadAllText(ConfigFilePath), JsonOptions);
                if (config is not null)
                {
                    config.Hotkey ??= new HotkeySpec();
                    return config;
                }
            }
        }
        catch
        {
            // 読み込みに失敗したら既定値で起動
        }
        return new TrayConfig();
    }
}

/// <summary>
/// ホットキー仕様。既定は無効 (Enabled=false)。有効化するには Enabled=true。
/// Modifiers は Ctrl/Alt/Shift/Win の + 組合せ、Key は 1 文字または F1〜F24。
/// </summary>
public sealed class HotkeySpec
{
    /// <summary>有効かどうか (既定: false = グローバルホットキーは使用しない)。</summary>
    public bool Enabled { get; set; }

    public string Modifiers { get; set; } = "Ctrl+Alt";
    public string Key { get; set; } = "L";

    /// <summary>RegisterHotKey パラメータ (修飾キーフラグ, 仮想キーコード) に変換する。</summary>
    public (uint modifiers, uint vk) ToWin32()
    {
        uint mods = 0;
        foreach (var raw in (Modifiers ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            mods |= raw.ToLowerInvariant() switch
            {
                "alt" => 0x0001u,
                "ctrl" or "control" => 0x0002u,
                "shift" => 0x0004u,
                "win" or "windows" => 0x0008u,
                _ => throw new FormatException($"不明な修飾キー: {raw}"),
            };
        }
        var key = (Key ?? "").Trim().ToUpperInvariant();
        uint vk = key.Length switch
        {
            1 when char.IsAsciiLetterOrDigit(key[0]) => key[0],
            > 1 when key[0] == 'F' && int.TryParse(key.AsSpan(1), out int n) && n is >= 1 and <= 24 => (uint)(0x6F + n),
            _ => throw new FormatException($"サポートしていないホットキー: {Key} (1 文字または F1〜F24)"),
        };
        if (mods == 0)
            throw new FormatException("修飾キー (Ctrl/Alt/Shift/Win) を 1 つ以上指定してください。");
        return (mods, vk);
    }
}
