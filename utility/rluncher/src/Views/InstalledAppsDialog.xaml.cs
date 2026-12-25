using System.Collections.Concurrent;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Launcher.Models;
using Launcher.Services;

namespace Launcher.Views;

public partial class InstalledAppsDialog : Window
{
    private readonly CancellationTokenSource _stop = new();
    private readonly BlockingCollection<LaunchItem> _icons = new();
    private readonly HashSet<LaunchItem> _requested = new();
    private List<LaunchItem>? _apps;
    public LaunchItem? SelectedApp => AppList.SelectedItem as LaunchItem;

    public InstalledAppsDialog()
    {
        InitializeComponent();
        ThemeService.AttachDialogTitleBar(this);
        Icon = AppIcon.Resolve();
        Loaded += (_, _) =>
        {
            SearchBox.Focus();
            var token = _stop.Token;
            var worker = new Thread(() => LoadApps(token)) { IsBackground = true };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        };
        Closed += (_, _) =>
        {
            _stop.Cancel();
            _icons.CompleteAdding();
        };
    }

    private void LoadApps(CancellationToken token)
    {
        try
        {
            var apps = InstalledApps.Read(token);
            Dispatcher.InvokeAsync(() =>
            {
                _apps = apps;
                Filter();
            });
            // 表示された行だけを処理し、検索結果が一覧の末尾でも待たせない。
            foreach (var app in _icons.GetConsumingEnumerable(token))
            {
                var icon = IconService.ResolveIcon(app);
                Dispatcher.InvokeAsync(() => app.IconImage = icon);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Dispatcher.InvokeAsync(() =>
            {
                Status.Text = "一覧を取得できませんでした";
                Status.ToolTip = ex.Message;
            });
        }
    }

    private void RequestIcon(object sender, RoutedEventArgs e)
    {
        if (!_stop.IsCancellationRequested && sender is FrameworkElement { DataContext: LaunchItem item } &&
            _requested.Add(item))
            _icons.Add(item);
    }

    private void Filter()
    {
        if (_apps == null)
            return;
        string query = SearchBox.Text.Trim();
        var matches = _apps
            .Where(app => app.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || app.Arguments?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
            .OrderByDescending(app => app.Name.Equals(query, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        AppList.ItemsSource = matches;
        Status.Text = $"{matches.Count} 件";
        if (matches.Count > 0)
        {
            AppList.SelectedIndex = 0;
            AppList.ScrollIntoView(matches[0]);
        }
    }

    private void SearchChanged(object sender, RoutedEventArgs e) => Filter();

    private void SearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && AppList.ItemContainerGenerator.ContainerFromIndex(0) is UIElement row)
            e.Handled = row.Focus();
    }

    private void SelectionChanged(object sender, RoutedEventArgs e)
        => SelectButton.IsEnabled = SelectedApp != null;

    private void SelectApp(object sender, RoutedEventArgs e)
    {
        if (e is MouseButtonEventArgs mouse && mouse.ChangedButton != MouseButton.Left)
            return;
        if (SelectedApp != null)
            DialogResult = true;
    }
}
