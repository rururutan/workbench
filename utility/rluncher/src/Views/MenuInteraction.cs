using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Launcher.Models;

namespace Launcher.Views;

internal sealed class MenuInteraction
{
    private readonly Window _window;
    private readonly ListBox _list;
    private readonly DispatcherTimer _timer = new();
    private ListBoxItem? _pending;

    public MenuInteraction(Window window, ListBox list)
    {
        _window = window;
        _list = list;
        _timer.Tick += OnHover;
        list.PreviewMouseMove += OnMove;
        list.MouseLeave += (_, _) => Cancel();
        window.PreviewMouseDown += (_, _) => Cancel();
        window.PreviewKeyDown += OnKey;
        window.IsVisibleChanged += (_, _) => Cancel();
        list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if (e.VerticalChange != 0)
            {
                Cancel();
                FlyoutMenuWindow.CloseFlyoutsOpenedFrom(window);
            }
        }));
    }

    private void Cancel()
    {
        _timer.Stop();
        _pending = null;
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Released || e.RightButton != MouseButtonState.Released)
            return;
        var row = ItemsControl.ContainerFromElement(_list, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (row == _pending)
            return;
        Cancel();
        if (row?.DataContext is not LaunchItem item)
            return;
        _list.SelectedItem = item;
        if (_window.IsActive)
            row.Focus();
        _pending = row;
        _timer.Interval = TimeSpan.FromMilliseconds(SystemParameters.MenuShowDelay);
        _timer.Start();
    }

    private void OnHover(object? sender, EventArgs e)
    {
        _timer.Stop();
        if (_pending is not { IsMouseOver: true, DataContext: LaunchItem item } row ||
            !_window.IsVisible || !_window.IsEnabled || _list.SelectedItem != item)
            return;
        if (item.IsFolder)
            FlyoutMenuWindow.Open(item, _window, _window.Top + row.TranslatePoint(new Point(), _window).Y);
        else
        {
            FlyoutMenuWindow.CloseFlyoutsOpenedFrom(_window);
            _window.Activate();
            row.Focus();
        }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        Cancel();
        if (e.Key is Key.Left or Key.Escape && _window is FlyoutMenuWindow flyout)
        {
            e.Handled = true;
            flyout.ReturnToParent();
            return;
        }
        if (!_list.IsKeyboardFocusWithin || _list.Items.Count == 0)
            return;
        if (e.Key is Key.Up or Key.Down)
        {
            FlyoutMenuWindow.CloseFlyoutsOpenedFrom(_window);
            int count = _list.Items.Count;
            int index = _list.SelectedIndex;
            int next = e.Key == Key.Down ? (index + 1) % count : (index <= 0 ? count - 1 : index - 1);
            _list.SelectedIndex = next;
            _list.ScrollIntoView(_list.SelectedItem);
            _list.UpdateLayout();
            if (_list.ItemContainerGenerator.ContainerFromIndex(next) is ListBoxItem row)
                row.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Right && _list.SelectedItem is LaunchItem { IsFolder: true } item &&
                 _list.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem anchor)
        {
            FlyoutMenuWindow.Open(item, _window, _window.Top + anchor.TranslatePoint(new Point(), _window).Y);
            e.Handled = true;
        }
    }
}
