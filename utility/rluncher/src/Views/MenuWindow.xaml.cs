using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Launcher.Models;
using Launcher.Services;

namespace Launcher.Views;

/// <summary>
/// メインメニューウィンドウ (コンテキストメニュー風)。
/// 左クリック: 項目 → 起動 (成功したらウィンドウを閉じる) / カテゴリ → フライアウト子ウィンドウを表示。
/// 右クリック: 項目 → 再設定ダイアログ / カテゴリ → カテゴリ設定 (名前変更)。
/// Delete: 選択項目を削除 (確認ダイアログ付き)。
/// Esc でメニューを閉じる。
/// </summary>
public partial class MenuWindow : Window
{
    private AppConfig _config;
    private readonly bool _resident;
    private readonly DispatcherTimer _focusCheck = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private IntPtr _initialForeground;
    // Explorer にフォーカスが移ってもドラッグ中はドロップ先を維持する。
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    private static bool LeftButtonDown => GetAsyncKeyState(1) < 0;
    private bool Busy => _busy || Footer.ContextMenu.IsOpen;
    private bool _busy; // モーダルダイアログ表示中 / 起動中 (Deactivated を無視する)

    public MenuWindow(AppConfig config, bool resident)
    {
        InitializeComponent();
        _config = config;
        _resident = resident;
        ShowInTaskbar = !resident;
        WindowStartupLocation = WindowStartupLocation.Manual;
        MenuBackdrop.Attach(this, () => _config.UseAcrylic);
        // タスクバー / タイトルバーのアイコン (launcher.ico → 埋め込みアイコン)
        Icon = AppIcon.Resolve();
        ItemList.ItemsSource = _config.Items;
        _ = new MenuInteraction(this, ItemList);
        _ = new MenuDrag(this, ItemList, () => _config);
        Footer.ContextMenuOpening += (_, _) => FlyoutMenuWindow.CloseFlyoutsOpenedFrom(this);
        Deactivated += (_, _) => CheckDismissal();
        _focusCheck.Tick += (_, _) =>
        {
            var foreground = ForegroundHelper.GetForegroundWindow();
            if (foreground == IntPtr.Zero || LeftButtonDown || Busy || FlyoutMenuWindow.AnyBusy)
                return;

            // 初期アクティブ化を OS が拒否した場合も、次の前面ウィンドウ変更で閉じる。
            if (foreground == new WindowInteropHelper(this).Handle || FlyoutMenuWindow.ContainsOrBusy(foreground))
                _initialForeground = IntPtr.Zero;
            else if (foreground != _initialForeground)
                Close();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
                _focusCheck.Stop();
        };
        Activated += (_, _) =>
        {
            // WPF の初期フォーカス (FocusManager.FocusedElement) 適用後に、
            // 最初の項目コンテナへ移動する (矢印キー即時操作のため)。
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(SelectFirstAndFocus));
        };
    }

    internal void CheckDismissal()
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (IsVisible && !IsActive && !LeftButtonDown && !Busy && !FlyoutMenuWindow.ActiveOrBusy)
                Close();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    public void DismissOutsideClick(IntPtr target)
    {
        if (IsVisible && !Busy && target != new WindowInteropHelper(this).Handle &&
            !FlyoutMenuWindow.ContainsOrBusy(target))
            Close();
    }

    private Size MenuSize => ((FrameworkElement)Content).RenderSize;

    private void PositionAtMouse(int x, int y)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        var p = DpiHelper.ToDip(this, x, y);
        var wa = DpiHelper.WorkAreaForPoint(this, x, y);
        var position = DpiHelper.MenuPosition(p, wa, MenuSize);
        Left = position.X;
        Top = position.Y;
    }

    public void Prepare()
    {
        new WindowInteropHelper(this).EnsureHandle();
        var content = (FrameworkElement)Content;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        content.Arrange(new Rect(content.DesiredSize));
    }

    public void Reload(AppConfig config)
    {
        try
        {
            ItemList.ItemsSource = config.Items;
            MenuBackdrop.Apply(this, config.UseAcrylic);
            _config = config;
        }
        catch
        {
            ItemList.ItemsSource = _config.Items;
            throw;
        }
    }

    public void Present(int? x, int? y)
    {
        if (!IsVisible)
            Prepare();
        if (x.HasValue && y.HasValue)
            PositionAtMouse(x.Value, y.Value);
        else
        {
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - MenuSize.Width) / 2;
            Top = area.Top + (area.Height - MenuSize.Height) / 2;
        }
        _initialForeground = ForegroundHelper.GetForegroundWindow();
        Show();
        Activate();
        if (ForegroundHelper.GetForegroundWindow() != new WindowInteropHelper(this).Handle)
            ForegroundHelper.ForceForeground(this);
        _focusCheck.Start();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_resident)
            return;
        e.Cancel = true;
        FlyoutMenuWindow.CloseAllFlyouts();
        Hide();
        ItemList.SelectedIndex = -1;
        if (ItemList.Items.Count > 0)
            ItemList.ScrollIntoView(ItemList.Items[0]);
    }

    public bool IsBusy => Busy;

    /// <summary>最初の項目を選択し、キーボードフォーカスをその項目コンテナへ移動する (Activated 時)。</summary>
    private void SelectFirstAndFocus()
    {
        if (ItemList.Items.Count == 0)
            return;
        if (ItemList.SelectedIndex < 0)
            ItemList.SelectedIndex = 0;
        // リスト本体にフォーカスすると最初の矢印キーが「リスト→項目」のフォーカス移動に
        // 消費されて無視されるようになるため、選択された項目コンテナに直接フォーカスする。
        if (ItemList.ItemContainerGenerator.ContainerFromIndex(ItemList.SelectedIndex) is UIElement itemEl)
            itemEl.Focus();
        else
            ItemList.Focus();
    }

    /// <summary>フライアウト子ウィンドウでも設定を変更するため公開する。</summary>
    public AppConfig Config => _config;

    #region ヘルパー

    /// <summary>イベント発生源を上位要素へたどり、囲んでいる ListBoxItem の LaunchItem を返す。</summary>
    private static LaunchItem? GetItemFromElement(DependencyObject? source)
    {
        var src = source;
        while (src != null && src is not ListBoxItem)
            src = VisualTreeHelper.GetParent(src);
        return (src as ListBoxItem)?.DataContext as LaunchItem;
    }

    /// <summary>指定項目の行の画面座標 Y (フライアウトのアンカー位置)。</summary>
    private double GetRowAnchorY(LaunchItem item)
    {
        if (ItemList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement row)
            return Top + row.TranslatePoint(new Point(0, 0), this).Y;
        return Top + MenuSize.Height / 2;
    }

    private void OpenFlyout(LaunchItem category)
        => FlyoutMenuWindow.Open(category, this, GetRowAnchorY(category));

    private void EditOrAddItem(LaunchItem? existing)
    {
        _busy = true;
        try
        {
            var dlg = new ItemEditDialog(existing) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                if (existing is null)
                    _config.Items.Add(dlg.Item);
                SaveConfig();
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private void AddNewCategory()
    {
        _busy = true;
        try
        {
            var dlg = new ItemEditDialog(null, categoryMode: true) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _config.Items.Add(dlg.Item);
                SaveConfig();
            }
        }
        finally
        {
            _busy = false;
        }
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

    /// <summary>起動成功時は全階層を閉じる。</summary>
    private void CloseAfterLaunch()
    {
        FlyoutMenuWindow.CloseAllFlyouts();
        Close();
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

    #endregion

    #region イベント ハンドラ

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            FlyoutMenuWindow.CloseAllFlyouts();
            Close();
            return;
        }
        if (!ItemList.IsKeyboardFocusWithin || ItemList.SelectedItem is not LaunchItem sel)
            return;
        if (e.Key == Key.Enter)
        {
            if (sel.IsFolder)
            {
                OpenFlyout(sel);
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
            // 確認ダイアログ表示中の Deactivated で閉じられないように _busy を張る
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
            if (confirmed && _config.Items.Remove(sel))
                SaveConfig();
        }
    }

    private void ItemList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (GetItemFromElement(e.OriginalSource as DependencyObject) is not LaunchItem item)
            return;
        ItemList.SelectedItem = item;
        if (item.IsFolder)
        {
            OpenFlyout(item);
            return;
        }
        // 起動失敗 MessageBox 表示中の Deactivated で閉じられないように _busy を張る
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

    private void AddButton_Click(object sender, RoutedEventArgs e)
        => EditOrAddItem(null);

    private void AddCategoryButton_Click(object sender, RoutedEventArgs e)
        => AddNewCategory();

    /// <summary>カテゴリ設定 (名前変更) ダイアログを開く。</summary>
    private void EditCategory(LaunchItem category)
    {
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

    #endregion
}

