using System.Collections.ObjectModel;
using System.Windows;
using Launcher.Models;
using Launcher.Services;
using Microsoft.Win32;

namespace Launcher.Views;

/// <summary>
/// 項目の新規作成 / 再設定を兼ねたダイアログ。
/// 既存項目を渡すと値を事前入力し、OK 時にその項目へ直接反映する。
/// categoryMode=true のときは名前だけのカテゴリ編集になる。
/// </summary>
public partial class ItemEditDialog : Window
{
    private readonly bool _categoryMode;

    /// <summary>編集 (または新規作成) された項目。OK で確定したとき使用する。</summary>
    public LaunchItem Item { get; }

    public ItemEditDialog(LaunchItem? existing = null, bool categoryMode = false)
    {
        InitializeComponent();
        ThemeService.AttachDialogTitleBar(this);
        Icon = AppIcon.Resolve(); // タスクバー / タイトルバーのアイコン
        _categoryMode = categoryMode;
        Item = existing ?? new LaunchItem();
        if (categoryMode && Item.Children is null)
            Item.Children = new ObservableCollection<LaunchItem>();

        Title = existing is null
            ? (categoryMode ? "新規 カテゴリの追加" : "新規項目の追加")
            : (categoryMode ? "カテゴリの名前を変更" : "項目の設定");

        NameBox.Text = Item.Name;
        PathBox.Text = Item.Path;
        ArgumentsBox.Text = Item.Arguments ?? string.Empty;
        WorkingDirectoryBox.Text = Item.WorkingDirectory ?? string.Empty;
        RunAsAdminCheck.IsChecked = Item.RunAsAdmin;
        IconPathBox.Text = Item.IconPath ?? string.Empty;

        if (categoryMode)
        {
            // カテゴリは名前だけでよいので、その他フィールドを隠す
            Width = 360;
            ChooseAppButton.Visibility = Visibility.Collapsed;
            PathLabel.Visibility = Visibility.Collapsed;
            PathRow.Visibility = Visibility.Collapsed;
            ArgsLabel.Visibility = Visibility.Collapsed;
            ArgumentsBox.Visibility = Visibility.Collapsed;
            WorkDirLabel.Visibility = Visibility.Collapsed;
            WorkDirRow.Visibility = Visibility.Collapsed;
            AdminLabel.Visibility = Visibility.Collapsed;
            RunAsAdminCheck.Visibility = Visibility.Collapsed;
            IconLabel.Visibility = Visibility.Collapsed;
            IconRow.Visibility = Visibility.Collapsed;
        }
        Loaded += (_, _) => NameBox.Focus();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "名前を入力してください。", "入力が必要",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            NameBox.Focus();
            return;
        }
        if (!_categoryMode && PathBox.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "起動するプログラムのパスを指定してください。", "入力が必要",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            PathBox.Focus();
            return;
        }

        Item.Name = name;
        Item.Path = _categoryMode ? string.Empty : PathBox.Text.Trim();
        Item.Arguments = NullIfBlank(ArgumentsBox.Text);
        Item.WorkingDirectory = NullIfBlank(WorkingDirectoryBox.Text);
        Item.RunAsAdmin = _categoryMode ? false : RunAsAdminCheck.IsChecked == true;
        Item.IconPath = _categoryMode ? null : NullIfBlank(IconPathBox.Text);
        Item.IconImage = IconService.ResolveIcon(Item);

        DialogResult = true;
    }

    private static string? NullIfBlank(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void ChooseAppButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new InstalledAppsDialog { Owner = this };
        if (picker.ShowDialog() != true || picker.SelectedApp is not LaunchItem app)
            return;

        NameBox.Text = app.Name;
        PathBox.Text = app.Path;
        ArgumentsBox.Text = app.Arguments ?? string.Empty;
        WorkingDirectoryBox.Clear();
        IconPathBox.Clear();
        RunAsAdminCheck.IsChecked = false;
        NameBox.Focus();
    }

    private void BrowsePathButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "プログラムを選択してください",
            Filter = "プログラムとショートカット|*.exe;*.bat;*.cmd;*.ps1;*.lnk|すべてのファイル|*.*",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) == true)
            PathBox.Text = dlg.FileName;
    }

    private void BrowseWorkDirButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "作業フォルダを選択してください" };
        if (dlg.ShowDialog(this) == true)
            WorkingDirectoryBox.Text = dlg.FolderName;
    }

    private void BrowseIconButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "アイコン画像を選択してください",
            Filter = "画像ファイル|*.png;*.bmp;*.jpg;*.jpeg;*.ico|すべてのファイル|*.*",
        };
        if (dlg.ShowDialog(this) == true)
            IconPathBox.Text = dlg.FileName;
    }
}
