using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace Launcher.Models;

/// <summary>
/// ランチャー項目 1 件分の設定。Children で親子構造 (カテゴリ) を持てる。
/// INotifyPropertyChanged を実装し、設定ダイアログでの名前変更・アイコン変更などを UI へ自動反映する。
/// </summary>
public class LaunchItem : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private string _path = string.Empty;
    private string? _arguments;
    private string? _workingDirectory;
    private bool _runAsAdmin;
    private string? _iconPath;
    private ObservableCollection<LaunchItem>? _children;
    private ImageSource? _iconImage;

    /// <summary>表示名。</summary>
    public string Name
    {
        get => _name;
        set { if (_name == value) return; _name = value; RaiseFor(nameof(Name), nameof(TooltipText)); }
    }

    /// <summary>起動対象のプログラムパス (.exe / .bat / .lnk / URL など)。カテゴリのときは空でもよい。</summary>
    public string Path
    {
        get => _path;
        set { if (_path == value) return; _path = value; RaiseFor(nameof(Path), nameof(TooltipText)); }
    }

    /// <summary>起動引数。</summary>
    public string? Arguments
    {
        get => _arguments;
        set { if (_arguments == value) return; _arguments = value; RaiseFor(nameof(Arguments), nameof(TooltipText)); }
    }

    /// <summary>カレントディレクトリ (作業フォルダ)。空なら程序パスのフォルダ、なければ既定値。</summary>
    public string? WorkingDirectory
    {
        get => _workingDirectory;
        set { if (_workingDirectory == value) return; _workingDirectory = value; RaiseFor(nameof(WorkingDirectory), nameof(TooltipText)); }
    }

    /// <summary>true の場合、UAC を経由して管理者権限で起動する。</summary>
    public bool RunAsAdmin
    {
        get => _runAsAdmin;
        set { if (_runAsAdmin == value) return; _runAsAdmin = value; RaiseFor(nameof(RunAsAdmin), nameof(TooltipText)); }
    }

    /// <summary>アイコン画像の絶対パス。空なら执行程序からアイコンを自動抽出する。</summary>
    public string? IconPath
    {
        get => _iconPath;
        set { if (_iconPath == value) return; _iconPath = value; RaiseFor(nameof(IconPath)); }
    }

    /// <summary>子項目 (カテゴリ)。null でなければカテゴリであり、左クリックでフライアウト子ウィンドウを開く。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObservableCollection<LaunchItem>? Children
    {
        get => _children;
        set { if (ReferenceEquals(_children, value)) return; _children = value; RaiseFor(nameof(Children), nameof(IsFolder)); }
    }

    /// <summary>表示用のアイコン (シリアライズ対象外)。</summary>
    [JsonIgnore]
    public ImageSource? IconImage
    {
        get => _iconImage;
        set { if (ReferenceEquals(_iconImage, value)) return; _iconImage = value; RaiseFor(nameof(IconImage)); }
    }

    /// <summary>カテゴリかどうか (シリアライズ対象外)。</summary>
    [JsonIgnore]
    public bool IsFolder => Children != null;

    /// <summary>ツールチップ表示用の文字列 (シリアライズ対象外)。</summary>
    [JsonIgnore]
    public string TooltipText
    {
        get
        {
            // 長い名称は UI 上でエラipsis 表示されるため、ツールチップで全名を見られるようにする
            var parts = new List<string> { Name };
            if (!string.IsNullOrWhiteSpace(Path)) parts.Add(Path);
            if (!string.IsNullOrWhiteSpace(Arguments)) parts.Add($"引数: {Arguments}");
            if (!string.IsNullOrWhiteSpace(WorkingDirectory)) parts.Add($"カレント: {WorkingDirectory}");
            if (RunAsAdmin) parts.Add("管理者権限で実行");
            if (IsFolder) parts.Add($"カテゴリ (子項目 {Children!.Count} 件)");
            return string.Join("\n", parts);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void RaiseFor(string primary, params string[] others)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(primary));
        foreach (var name in others)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}