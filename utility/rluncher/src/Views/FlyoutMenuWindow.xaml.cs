using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Launcher.Models;
using Launcher.Services;

namespace Launcher.Views;

/// <summary>
/// カテゴリのフライアウト子ウィンドウ (OS のコンテキストメニュー / スタートメニューのサブメニュー風)。
/// 親ウィンドウの右側に開き、画面端では左側に反転する。
/// 左クリック = 実行 (成功したらウィンドウを閉じる) / 右クリック = 設定。
/// Delete = 選択項目を削除 (確認ダイアログ付き)。← キーでこのウィンドウだけ閉じて親に戻る。
/// 外側 (デスクトップ等) クリック = 開いているフライアウトすべてを閉じてアプリを終了。Esc = 親に戻る。
/// </summary>
public partial class FlyoutMenuWindow : Window
{
    private static readonly List<FlyoutMenuWindow> OpenFlyouts = new();

    private readonly LaunchItem _category;
    private readonly AppConfig _config;
    private readonly Window _opener;
    private readonly double _anchorY;
    private readonly Window? _rootMenu;

    private bool Busy => _busy || Footer.ContextMenu.IsOpen;
    private bool _busy;           // モーダルダイアログ表示中 (Deactivated を無視する)

    /// <summary>ネストしたフライアウトでも設定を変更するため公開する。</summary>
    public AppConfig Config => _config;

    /// <summary>開き元チェーンの一番上にあるメインメニューウィンドウ。</summary>
    public Window? RootMenu => _rootMenu;

    private FlyoutMenuWindow(LaunchItem category, Window opener, double anchorY)
    {
        InitializeComponent();
        _category = category;
        _opener = opener;
        _anchorY = anchorY;
        _rootMenu = opener switch
        {
            MenuWindow m => m,
            FlyoutMenuWindow f => f.RootMenu,
            _ => null,
        };
        _config = opener switch
        {
            FlyoutMenuWindow f => f.Config,
            MenuWindow m => m.Config,
            _ => throw new ArgumentException("開き元のウィンドウは MenuWindow または FlyoutMenuWindow である必要があります。", nameof(opener)),
        };

        Title = category.Name;
        CategoryHeader.Text = category.Name;
        CategoryHeader.ToolTip = category.Name;
        ItemList.ItemsSource = _category.Children ?? new ObservableCollection<LaunchItem>();

        // カテゴリ名の変更 (設定ダイアログ) をヘッダー / タイトルへ反映する
        _category.PropertyChanged += OnCategoryPropertyChanged;
        Closed += (_, _) => _category.PropertyChanged -= OnCategoryPropertyChanged;

        MenuBackdrop.Attach(this, () => _config.UseAcrylic);
        Deactivated += (_, _) => (_rootMenu as MenuWindow)?.CheckDismissal();
        _ = new MenuInteraction(this, ItemList);
        _ = new MenuDrag(this, ItemList, () => _config);
        Footer.ContextMenuOpening += (_, _) => FlyoutMenuWindow.CloseFlyoutsOpenedFrom(this);
        Loaded += (_, _) =>
        {
            // 初回レンダリング完了後に最初の項目を選択してフォーカスする。
            if (ItemList.Items.Count > 0 && ItemList.SelectedIndex < 0)
                ItemList.SelectedIndex = 0;
            // リスト本体にフォーカスすると最初の矢印キーが「リスト→項目」のフォーカス移動に
            // 消費されて無視されるようになるため、選択された項目コンテナに直接フォーカスする。
            if (ItemList.ItemContainerGenerator.ContainerFromIndex(ItemList.SelectedIndex) is UIElement itemEl)
                itemEl.Focus();
            else
                ItemList.Focus();
        };
    }

    /// <summary>カテゴリ名の変更をフライアウトのヘッダー / タイトルに反映する。</summary>
    private void OnCategoryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LaunchItem.Name))
            return;
        Title = _category.Name;
        CategoryHeader.Text = _category.Name;
        CategoryHeader.ToolTip = _category.Name;
    }

    /// <summary>開いているフライアウトがあるかどうか (メインメニュー側の引き継ぎ判定に使う)。</summary>
    public static bool AnyOpen => OpenFlyouts.Count > 0;

    /// <summary>開き元ウィンドウ内の指定行のアンカー位置にフライアウトを表示する。</summary>
    public static void Open(LaunchItem category, Window opener, double anchorY)
    {
        // OS コンテキストメニュー風: 同じ開き元から開いた兄弟フライアウト (とそのネスト先) を先に閉じる
        // (例: 「aa」フライアウトを開いたまま「bb」をクリック → 「aa」は閉じて「bb」が開く)
        var existing = OpenFlyouts.FirstOrDefault(f => f._opener == opener && f._category == category);
        if (existing != null)
        {
            CloseFlyoutsOpenedFrom(existing);
            existing.Activate();
            return;
        }
        CloseFlyoutsOpenedFrom(opener);

        var flyout = new FlyoutMenuWindow(category, opener, anchorY);
        OpenFlyouts.Add(flyout);
        flyout.Closed += (_, _) => OpenFlyouts.Remove(flyout);
        new System.Windows.Interop.WindowInteropHelper(flyout).EnsureHandle();
        flyout.PositionBeforeShow();
        flyout.Show();
        flyout.Activate();
    }

    internal static bool ContainsOrBusy(IntPtr target) =>
        OpenFlyouts.Any(f => f.Busy || new System.Windows.Interop.WindowInteropHelper(f).Handle == target);

    internal static bool AnyBusy => OpenFlyouts.Any(f => f.Busy);

    public static bool ActiveOrBusy => OpenFlyouts.Any(f => f.IsActive || f.Busy);

    public static void CloseAllFlyouts()
    {
        foreach (var flyout in OpenFlyouts.AsEnumerable().Reverse().ToArray())
            flyout.Close();
    }

    public static void CloseFlyoutsOpenedFrom(Window opener)
    {
        var child = OpenFlyouts.FirstOrDefault(f => f._opener == opener);
        if (child == null)
            return;
        CloseFlyoutsOpenedFrom(child);
        if (child.IsActive)
            opener.Activate();
        child.Close();
    }

    internal void ReturnToParent()
    {
        _opener.Activate();
        CloseFlyoutsOpenedFrom(_opener);
    }

    #region 配置

    /// <summary>親ウィンドウの右側に配置する。画面幅を越える場合は左側に反転する。</summary>
    private void PositionBeforeShow()
    {
        var content = (FrameworkElement)Content;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = content.DesiredSize;
        content.Arrange(new Rect(size));
        // 見出しと余白の実寸を差し引き、親のカテゴリ行と先頭行の上端を揃える。
        double top = _anchorY;
        if (ItemList.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement firstRow)
            top -= firstRow.TranslatePoint(new Point(), content).Y;

        var anchor = _opener.PointToScreen(new Point(_opener.ActualWidth / 2, _anchorY - _opener.Top));
        var work = DpiHelper.WorkAreaForPoint(_opener, (int)anchor.X, (int)anchor.Y);
        var parent = new Rect(_opener.Left, _opener.Top, _opener.ActualWidth, _opener.ActualHeight);
        var position = DpiHelper.FlyoutPosition(parent, top, work, size);
        Left = position.X;
        Top = position.Y;
    }

    #endregion

    #region ヘルパー

    /// <summary>イベント発生源を上位要素へたどり、囲んでいる ListBoxItem の LaunchItem を返す。</summary>
    private static LaunchItem? GetItemFromElement(DependencyObject? source)
    {
        var src = source;
        while (src != null && src is not ListBoxItem)
            src = VisualTreeHelper.GetParent(src);
        return (src as ListBoxItem)?.DataContext as LaunchItem;
    }

    /// <summary>指定項目の行の画面座標 Y (ネスト用フライアウトのアンカー位置)。</summary>
    private double GetRowAnchorY(LaunchItem item)
    {
        if (ItemList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement row)
            return Top + row.TranslatePoint(new Point(0, 0), this).Y;
        return Top + ActualHeight / 2;
    }

    /// <summary>項目を起動する。成功したら true。</summary>
    private static bool LaunchItemSafely(LaunchItem item)
    {
        try
        {
            LaunchService.Launch(item);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "起動に失敗しました", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    /// <summary>起動成功后、フライアウトをすべて閉じてメインメニューを閉じる (アプリ終了)。</summary>
    private void CloseAfterLaunch()
    {
        CloseAllFlyouts();
        _rootMenu?.Close();
    }

    /// <summary>カテゴリ設定 (名前変更) ダイアログを開く。</summary>
    private void EditCategory(LaunchItem category)
    {
        // _busy 中の Deactivated は無視する (ダイアログ表示中に全部閉じられないように)
        _busy = true;
        try
        {
            var dlg = new ItemEditDialog(category, categoryMode: true) { Owner = this };
            if (dlg.ShowDialog() == true)
                SaveConfig();
        }
        finally
        {
            _busy = false;
        }
    }

    private void SaveConfig()
    {
        try
        {
            ConfigService.Save(_config);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"設定の保存に失敗しました:\n{ex.Message}", "エラー",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EditOrAddItem(LaunchItem? existing)
    {
        _busy = true;
        try
        {
            var dlg = new ItemEditDialog(existing) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                if (existing is null && _category.Children is not null)
                    _category.Children.Add(dlg.Item);
                SaveConfig();
            }
        }
        finally
        {
            _busy = false;
        }
    }

    #endregion

    #region イベント ハンドラ

    private void ItemList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (GetItemFromElement(e.OriginalSource as DependencyObject) is not LaunchItem item)
            return;
        ItemList.SelectedItem = item;
        if (item.IsFolder)
        {
            Open(item, this, GetRowAnchorY(item));
            return;
        }
        // 起動失敗 MessageBox 表示中の Deactivated で全部閉じられないように _busy を張る
        _busy = true;
        bool launched = false;
        try
        {
            launched = LaunchItemSafely(item);
        }
        finally
        {
            _busy = false;
        }
        if (launched)
            CloseAfterLaunch();
    }

    private void ItemList_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (GetItemFromElement(e.OriginalSource as DependencyObject) is not LaunchItem item)
            return;
        ItemList.SelectedItem = item;
        if (item.IsFolder)
            EditCategory(item);
        else
            EditOrAddItem(item);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (!ItemList.IsKeyboardFocusWithin || ItemList.SelectedItem is not LaunchItem sel)
            return;
        if (e.Key == Key.Enter)
        {
            if (sel.IsFolder)
            {
                Open(sel, this, GetRowAnchorY(sel));
            }
            else
            {
                _busy = true;
                bool launched = false;
                try
                {
                    launched = LaunchItemSafely(sel);
                }
                finally
                {
                    _busy = false;
                }
                if (launched)
                    CloseAfterLaunch();
            }
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Delete)
        {
            FlyoutMenuWindow.CloseFlyoutsOpenedFrom(this);
            // 確認ダイアログ表示中の Deactivated で全部閉じられないように _busy を張る
            _busy = true;
            bool confirmed = false;
            try
            {
                confirmed = ConfirmDialog.ConfirmDelete(this, sel);
            }
            finally
            {
                _busy = false;
            }
            if (confirmed && _category.Children is { } children)
            {
                children.Remove(sel);
                SaveConfig();
            }
        }
    }

    private void AddItemButton_Click(object sender, RoutedEventArgs e)
        => EditOrAddItem(null);

    private void AddSubCategoryButton_Click(object sender, RoutedEventArgs e)
    {
        _busy = true;
        try
        {
            var dlg = new ItemEditDialog(null, categoryMode: true) { Owner = this };
            if (dlg.ShowDialog() == true && _category.Children is not null)
            {
                _category.Children.Add(dlg.Item);
                SaveConfig();
            }
        }
        finally
        {
            _busy = false;
        }
    }


    #endregion
}
