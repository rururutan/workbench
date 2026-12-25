using System.Windows;
using Launcher.Models;
using Launcher.Services;

namespace Launcher.Views;

/// <summary>
/// テーマ適用済みの「はい / いいえ」確認ダイアログ。
/// ネイティブ MessageBox は OS テーマに依存するため、メニューと同じ見た目にするため使用する。
/// </summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message)
    {
        InitializeComponent();
        ThemeService.AttachDialogTitleBar(this);
        Title = title;
        MessageText.Text = message;
        YesButton.Click += (_, _) => DialogResult = true;
        Loaded += (_, _) => YesButton.Focus();
    }

    /// <summary>確認ダイアログを表示し、「はい」なら true。</summary>
    public static bool Ask(Window owner, string title, string message)
    {
        var dlg = new ConfirmDialog(title, message) { Owner = owner };
        return dlg.ShowDialog() == true;
    }

    /// <summary>項目削除の確認ダイアログ (カテゴリなら子項目数も表示)。「はい」なら true。</summary>
    public static bool ConfirmDelete(Window owner, LaunchItem item)
    {
        var msg = string.Format("「{0}」を削除しますか?", item.Name);
        if (item.IsFolder)
            msg += string.Format("\n(子項目 {0} 件も削除されます)", item.Children!.Count);
        return Ask(owner, "項目を削除", msg);
    }
}
