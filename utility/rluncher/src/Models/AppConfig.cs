using System.Collections.ObjectModel;

namespace Launcher.Models;

/// <summary>launcher.json のルート要素。</summary>
public class AppConfig
{
    // 読み込んだ設定とディスク上の版を対応付ける。JSON には出力しない。
    internal DateTime FileStamp { get; set; }
    internal bool SaveBlocked { get; set; }

    public bool UseAcrylic { get; set; } = true;

    /// <summary>トップレベルの項目一覧。ObservableCollection なので UI が自動追従する。</summary>
    [System.Text.Json.Serialization.JsonRequired]
    public ObservableCollection<LaunchItem> Items { get; set; } = new();
}
