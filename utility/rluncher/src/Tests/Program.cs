using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Launcher.Models;
using Launcher.Services;
using Launcher.Views;
using LauncherTray;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Config();
            foreach (var path in args.Where(arg => arg.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
            {
                ConfigService.Parse(File.ReadAllText(path), out var errors);
                Check(errors.Count == 0, string.Join(Environment.NewLine, errors));
                Console.WriteLine($"PASS {Path.GetFileName(path)}");
            }
            Hotkeys();
            Moves();
            Positions();
            if (args.Contains("--ui"))
                Windows();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
    }

    static void Reject<T>(Action test) where T : Exception
    {
        try { test(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    static void Config()
    {
        foreach (var json in new[] { "{", "{}", "{\"Items\":null}", "{\"Items\":42}" })
            Reject<JsonException>(() => ConfigService.Parse(json, out _));
        var config = ConfigService.Parse("""
            {"items":[null,{"Name":"  ","Path":"a"},{"Name":"Folder","Children":[
              {"Name":"x","Path":" "},{"Name":"Empty","Children":[]},{"Name":"","Children":[]}
            ]},{"Name":"Offline","Path":"Z:\\offline.exe"},{"Name":"Settings","Path":"ms-settings:"}]}
            """, out var errors);
        Check(config.SaveBlocked && errors.Count == 4 && errors.Any(e => e.Contains("Items[2].Children[0]")), "invalid rows");
        Check(config.Items.Count == 3 && config.Items[0].Children!.Single().Name == "Empty", "valid siblings");
        Reject<IOException>(() => ConfigService.Save(config));
        var clean = ConfigService.Parse(JsonSerializer.Serialize(config), out errors);
        Check(!clean.SaveBlocked && errors.Count == 0, "repair");
        Console.WriteLine("PASS config");
    }

    static void Hotkeys()
    {
        Check(new HotkeySpec().ToWin32() == (3u, 76u), "Ctrl+Alt+L");
        Check(new HotkeySpec { Modifiers="windows + Shift", Key="f24" }.ToWin32() == (12u,135u), "F24");
        foreach (var key in new[] { "", "あ", "F25", "F0", "Left" })
            Reject<FormatException>(() => new HotkeySpec { Key=key }.ToWin32());
        foreach (var mods in new[] { "", "Ctrl+Unknown" })
            Reject<FormatException>(() => new HotkeySpec { Modifiers=mods }.ToWin32());
        Console.WriteLine("PASS hotkeys");
    }

    static ObservableCollection<LaunchItem> Rows() =>
        new(Enumerable.Range(0, 150).Select(i => new LaunchItem { Name=$"Row {i}", Path="test.exe" }));

    static void Moves()
    {
        var rows = Rows();
        var child = Rows();
        rows[0].Children = child;
        child[0].Children = new();
        Check(MenuDrag.Move(rows, 0, child[0].Children!, 0) == -1 && rows.Count == 150, "cycle");
        Check(MenuDrag.Move(rows, 1, rows, 2) == -1, "no-op");
        Check(MenuDrag.Move(rows, 1, rows, 150) == 149 && rows.Last().Name == "Row 1", "down");
        Check(MenuDrag.Move(rows, 149, rows, 1) == 1 && rows[1].Name == "Row 1", "up");
        var folder = child[0];
        Check(MenuDrag.Move(child, 0, rows, 70) == 70 && rows[70] == folder && child.Count == 149, "folder");
        Console.WriteLine("PASS moves");
    }

    static void Positions()
    {
        var size = new Size(240, 450);
        foreach (var scale in new[] { 1, 1.25, 1.5, 1.75, 2 })
        foreach (var (x,y) in new[] { (-1920,0), (0,-1080), (0,0), (3840,320) })
        {
            var work = new Rect(x/scale, y/scale, 1920/scale, 1040/scale);
            var mouse = DpiHelper.ToDip(x+1918, y+1038, scale);
            var p = DpiHelper.MenuPosition(mouse, work, size);
            Check(Math.Abs(p.X+size.Width-work.Right)<0.001 && p.Y==mouse.Y-size.Height, "bottom right");
            var fly = DpiHelper.FlyoutPosition(new Rect(p,size), p.Y-40, work, size);
            Check(fly.X == p.X-size.Width-4 && fly.Y >= work.Top, "flyout left");
            var start = DpiHelper.MenuPosition(work.TopLeft, work, size);
            Check(start.X==work.Left && start.Y==work.Top+4, "top left");
            Check(DpiHelper.FlyoutPosition(new Rect(start,size), work.Top-30, work, size).Y==work.Top, "header");
        }
        Console.WriteLine("PASS placement: 20 scale/origin combinations");

        // 各画面の倍率を入力として指定。OS が実際に選んだ倍率の検証は実機で行う。
        foreach (var secondary in new[] { 1.0, 1.25, 1.75, 2.0 })
        foreach (var side in new[] { -1, 1 })
        {
            int origin = side < 0 ? -2560 : 3840;
            foreach (var (left, width, scale) in new[] { (0,3840,1.5), (origin,2560,secondary), (0,3840,1.5) })
            {
                var work = new Rect(DpiHelper.ToDip(left,0,scale), DpiHelper.ToDip(left+width,1400,scale));
                var pointer = DpiHelper.ToDip(left+80,100,scale);
                var p = DpiHelper.MenuPosition(pointer,work,size);
                Check(Math.Abs(p.X*scale-left-80)<.001 && Math.Abs((p.Y-4)*scale-100)<.001, "physical round trip");
                var fly = DpiHelper.FlyoutPosition(new Rect(p,size),p.Y,work,size);
                Check(fly.X>p.X && fly.Y==p.Y && work.Contains(new Rect(fly,size)), "flyout right");
            }
        }
        Console.WriteLine("PASS placement: 8 simulated mixed-scale layouts");
    }

    static void Windows()
    {
        var app = new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Dark", "ToolTip" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source=new Uri($"/Launcher;component/Themes/{name}.xaml", UriKind.Relative) });
        var config = new AppConfig { Items=Rows(), UseAcrylic=false };
        var folder = config.Items[75];
        folder.Children = Rows();
        var menu = new MenuWindow(config, true);
        try
        {
            menu.Prepare();
            var scale = VisualTreeHelper.GetDpi(menu).DpiScaleX;
            var work = SystemParameters.WorkArea;
            menu.Present((int)(work.Right*scale)-5, (int)(work.Bottom*scale)-5);
            menu.UpdateLayout();
            Console.WriteLine($"WPF scale {scale}, work {work}, menu {menu.Left},{menu.Top}");
            Check(menu.Left+menu.ActualWidth<=work.Right+1 && menu.Top+menu.ActualHeight<=work.Bottom+1, "work area");
            var list = (ListBox)menu.FindName("ItemList");
            CheckRows(list);
            list.ScrollIntoView(folder);
            list.UpdateLayout();
            var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(75);
            FlyoutMenuWindow.Open(folder,menu,menu.Top+row.TranslatePoint(new Point(),menu).Y);
            var fly = app.Windows.OfType<FlyoutMenuWindow>().Single();
            fly.UpdateLayout();
            Check(fly.Left<menu.Left && fly.Top>=work.Top && fly.Top+fly.ActualHeight<=work.Bottom+1,"flyout bounds");
            var sub = (ListBox)fly.FindName("ItemList");
            CheckRows(sub);
            var source = config.Items[1];
            int at = CheckRow(sub,75);
            MenuDrag.Move(config.Items,1,folder.Children,at);
            Check(folder.Children[75]==source && !config.Items.Contains(source),"scrolled submenu");
            Console.WriteLine("PASS parent and child: 150 rows, insertion and cross-list move");
        }
        finally { app.Shutdown(); }
    }

    static void CheckRows(ListBox list)
    {
        foreach (var i in new[] { 0, 75, 149, 60 })
            CheckRow(list,i);
        var visible = Enumerable.Range(0,list.Items.Count).Where(i =>
        {
            if (list.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem row) return false;
            double y = row.TranslatePoint(new Point(),list).Y;
            return y>=0 && y+row.ActualHeight<=list.ActualHeight;
        }).ToArray();
        Check(visible.Length>=2 && visible[0]>0 && visible[^1]<list.Items.Count-1, "scrolled viewport");
        CheckRow(list,visible[0]);
        CheckRow(list,visible[^1]);
    }

    static int CheckRow(ListBox list,int i)
    {
        list.ScrollIntoView(list.Items[i]);
        list.UpdateLayout();
        var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(i);
        var top = row.TranslatePoint(new Point(),list).Y;
        int before = MenuDrag.InsertionIndex(list,new Point(20,top+row.ActualHeight*.25),out var line);
        int after = MenuDrag.InsertionIndex(list,new Point(20,top+row.ActualHeight*.75),out var bottom);
        Check(before==i && after==i+1 && Math.Abs(line-top)<.01 && Math.Abs(bottom-top-row.ActualHeight)<.01,
            $"row {i}: {before}/{after}");
        return before;
    }
}
