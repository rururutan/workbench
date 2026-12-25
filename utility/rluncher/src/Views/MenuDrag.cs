using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Launcher.Models;
using Launcher.Services;

namespace Launcher.Views;

internal sealed class MenuDrag
{
    private const string Format = "RLauncher.MenuItem";
    // 兄弟カテゴリの展開で移動元ウィンドウが閉じても、ドロップまで移動元を保持する。
    private sealed record DragSource(ObservableCollection<LaunchItem> Items, LaunchItem Item);
    private static DragSource? _source;
    private readonly DispatcherTimer _hover = new();
    private ListBoxItem? _pending;
    private readonly Window _window;
    private readonly ListBox _list;
    private readonly Func<AppConfig> _config;
    private LaunchItem? _pressed;
    private Point _origin;
    private ListBoxItem? _folder;
    private InsertionLine? _line;
    private ScrollViewer? _scroll;
    private long _lastScroll;
    private ObservableCollection<LaunchItem> Items => (ObservableCollection<LaunchItem>)_list.ItemsSource;

    public MenuDrag(Window window, ListBox list, Func<AppConfig> config)
    {
        _window = window;
        _list = list;
        _config = config;
        _hover.Tick += OpenHoveredFolder;
        list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if (e.OriginalSource is ScrollViewer scroll)
                _scroll = scroll;
        }));
        list.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _origin = e.GetPosition(list);
            _pressed = RowAt(_origin)?.DataContext as LaunchItem;
        };
        list.PreviewMouseMove += StartDrag;
        window.PreviewMouseLeftButtonUp += (_, e) =>
        {
            // ドロップやキャンセル後に通常の起動処理へ進ませない。
            if (RowAt(e.GetPosition(list))?.DataContext is LaunchItem row && row != _pressed)
                e.Handled = true;
            _pressed = null;
        };
        window.IsVisibleChanged += (_, _) =>
        {
            _pressed = null;
            ClearLine();
        };
        window.AllowDrop = true;
        window.PreviewDragEnter += DragOver;
        window.PreviewDragOver += DragOver;
        window.PreviewDragLeave += (_, _) => ClearLine();
        window.PreviewDrop += Drop;
    }

    private ListBoxItem? RowAt(Point point)
    {
        if (_list.InputHitTest(point) is not DependencyObject hit)
            return null;
        return ItemsControl.ContainerFromElement(_list, hit) as ListBoxItem;
    }

    private void StartDrag(object sender, MouseEventArgs e)
    {
        if (_pressed == null || e.LeftButton != MouseButtonState.Pressed || _source != null)
            return;
        var delta = e.GetPosition(_list) - _origin;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        e.Handled = true;
        _source = new DragSource(Items, _pressed);
        try
        {
            Mouse.Capture(null);
            DragDrop.DoDragDrop(_list, new DataObject(Format, "move"), DragDropEffects.Move);
        }
        finally
        {
            _source = null;
            _pressed = null;
            ClearLine();
        }
    }

    internal static bool ContainsList(LaunchItem item, ObservableCollection<LaunchItem> target) =>
        item.Children == target || item.Children?.Any(child => ContainsList(child, target)) == true;

    private bool CanDrop(DragEventArgs e) =>
        _source is { } source && e.Data.GetDataPresent(Format) && !ContainsList(source.Item, Items);

    private void TrackFolder(ListBoxItem? row)
    {
        if (row == _pending)
            return;
        _hover.Stop();
        _pending = row;
        if (row != null)
        {
            _hover.Interval = TimeSpan.FromMilliseconds(SystemParameters.MenuShowDelay);
            _hover.Start();
        }
    }

    private void OpenHoveredFolder(object? sender, EventArgs e)
    {
        _hover.Stop();
        if (!_window.IsVisible || _source == null ||
            _pending is not { DataContext: LaunchItem { Children: { } children } category } row ||
            ContainsList(_source.Item, children))
            return;

        double anchor = _window.Top + row.TranslatePoint(new Point(), _window).Y;
        FlyoutMenuWindow.Open(category, _window, anchor);
    }

    private int InsertionIndex(Point point, out double y) => InsertionIndex(_list, point, out y);

    internal static int InsertionIndex(ListBox list, Point point, out double y)
    {
        y = list.ActualHeight;
        int afterLast = list.Items.Count;
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (list.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem row)
                continue;
            double top = row.TranslatePoint(new Point(), list).Y;
            if (point.Y < top + row.ActualHeight / 2)
            {
                y = top;
                return i;
            }
            y = top + row.ActualHeight;
            afterLast = i + 1;
            if (point.Y <= y)
                return i + 1;
        }
        // 仮想化中は最終生成行の下にも未生成の項目が続く。
        return afterLast;
    }

    private static DragDropEffects FileEffect(DragEventArgs e)
    {
        // パスを登録するだけなので Explorer に Move を返さない。
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return DragDropEffects.None;
        if ((e.AllowedEffects & DragDropEffects.Link) != 0)
            return DragDropEffects.Link;
        return e.AllowedEffects & DragDropEffects.Copy;
    }

    private void AddFiles(DragEventArgs e)
    {
        var effect = FileEffect(e);
        if (effect == DragDropEffects.None || e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
            return;

        var point = e.GetPosition(_list);
        var category = RowAt(point)?.DataContext as LaunchItem;
        var target = category?.Children ?? Items;
        int index = target == Items ? InsertionIndex(point, out _) : target.Count;
        var added = new List<LaunchItem>();
        foreach (var path in paths)
        {
            if (!File.Exists(path))
                continue;
            // .lnk 自体を起動し、ショートカットに設定された引数と作業フォルダを保つ。
            string name = Path.GetFileNameWithoutExtension(path);
            var item = new LaunchItem
            {
                Name = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(path) : name,
                Path = path
            };
            item.IconImage = IconService.ResolveIcon(item);
            added.Add(item);
        }
        if (added.Count == 0)
            return;
        for (int i = 0; i < added.Count; i++)
            target.Insert(index + i, added[i]);
        try
        {
            ConfigService.Save(_config());
        }
        catch (Exception ex)
        {
            foreach (var item in added)
                target.Remove(item);
            MessageBox.Show(_window, ex.Message, "項目を保存できませんでした");
            return;
        }

        e.Effects = effect;
        _pressed = null;
        _window.Activate();
        if (target == Items)
        {
            FlyoutMenuWindow.CloseFlyoutsOpenedFrom(_window);
            _list.SelectedItem = added[0];
            _list.ScrollIntoView(added[0]);
        }
        else if (category != null && _list.ItemContainerGenerator.ContainerFromItem(category) is ListBoxItem row)
        {
            _list.SelectedItem = category;
            FlyoutMenuWindow.Open(category, _window, _window.Top + row.TranslatePoint(new Point(), _window).Y);
        }
    }

    private void DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (_source == null)
            e.Effects = FileEffect(e);
        else
            e.Effects = CanDrop(e) ? DragDropEffects.Move : DragDropEffects.None;
        if (e.Effects == DragDropEffects.None)
        {
            ClearLine();
            return;
        }
        var point = e.GetPosition(_list);
        if (point.Y >= 0 && point.Y <= _list.ActualHeight && _scroll != null && Environment.TickCount64 - _lastScroll >= 100)
        {
            if (point.Y < 10)
                _scroll.LineUp();
            else if (point.Y > _list.ActualHeight - 10)
                _scroll.LineDown();
            _lastScroll = Environment.TickCount64;
        }
        var row = RowAt(point);
        if (_source == null && row?.DataContext is LaunchItem { IsFolder: true })
        {
            if (_folder != row)
            {
                ClearLine();
                _folder = row;
                row.SetResourceReference(Control.BackgroundProperty, "MenuHoverBrush");
            }
            return;
        }
        if (_folder != null)
            ClearLine();
        if (_source != null)
            TrackFolder(row?.DataContext is LaunchItem { IsFolder: true } ? row : null);
        InsertionIndex(point, out double y);
        if (_line == null)
        {
            _line = new InsertionLine(_list);
            AdornerLayer.GetAdornerLayer(_list)?.Add(_line);
        }
        _line.Y = Math.Clamp(y, 1, Math.Max(1, _list.ActualHeight - 1));
        _line.InvalidateVisual();
    }

    private void ClearLine()
    {
        TrackFolder(null);
        _folder?.ClearValue(Control.BackgroundProperty);
        _folder = null;
        if (_line == null)
            return;
        AdornerLayer.GetAdornerLayer(_list)?.Remove(_line);
        _line = null;
    }

    private void Drop(object sender, DragEventArgs e)
    {
        ClearLine();
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (_source == null)
        {
            AddFiles(e);
            return;
        }
        if (!CanDrop(e))
            return;
        var item = _source.Item;
        var from = _source.Items;
        int oldIndex = from.IndexOf(item);
        if (oldIndex < 0)
            return;
        int index = Move(from, oldIndex, Items, InsertionIndex(e.GetPosition(_list), out _));
        if (index < 0)
            return;
        try
        {
            ConfigService.Save(_config());
        }
        catch (Exception ex)
        {
            Items.RemoveAt(index);
            from.Insert(oldIndex, item);
            MessageBox.Show(_window, ex.Message, "並べ替えを保存できませんでした");
            return;
        }
        e.Effects = DragDropEffects.Move;
        _list.SelectedItem = item;
        _list.ScrollIntoView(item);
        FlyoutMenuWindow.CloseFlyoutsOpenedFrom(_window);
        _window.Activate();
    }

    internal static int Move(ObservableCollection<LaunchItem> from, int oldIndex,
        ObservableCollection<LaunchItem> target, int index)
    {
        var item = from[oldIndex];
        if (from == target)
        {
            if (oldIndex < index)
                index--;
            if (oldIndex == index)
                return -1;
            from.Move(oldIndex, index);
        }
        else
        {
            if (ContainsList(item, target))
                return -1;
            from.RemoveAt(oldIndex);
            target.Insert(index, item);
        }
        return index;
    }

    private sealed class InsertionLine : Adorner
    {
        public double Y { get; set; }

        public InsertionLine(UIElement element) : base(element) => IsHitTestVisible = false;

        protected override void OnRender(DrawingContext context)
        {
            context.DrawLine(new Pen(SystemColors.HighlightBrush, 2),
                new Point(4, Y), new Point(AdornedElement.RenderSize.Width - 4, Y));
        }
    }
}
