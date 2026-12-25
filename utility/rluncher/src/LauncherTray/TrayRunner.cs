using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LauncherTray;

/// <summary>
/// システムトレイアイコン。
/// 左クリック = Launcher を起動 (クリック位置を渡してメニューをマウス付近に表示) / 右クリック = メニュー (バージョン表示 / 終了)。
/// </summary>
public sealed class TrayRunner : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    /// <summary>
    /// launch の引数は「メニューの表示位置 (画面座標 = 物理ピクセル)」。
    /// null の場合 Launcher 側で既定 (画面中央) を使う。
    /// </summary>
    public TrayRunner(string tooltip, Icon icon, Action<Point?> launch, Func<Launcher.Services.MenuHost?> host, Action showVersion, Action exit)
    {
        _notifyIcon = new NotifyIcon
        {
            Text = tooltip,
            Icon = icon,
            Visible = true,
        };

        var menu = new ContextMenuStrip();
        if (host() != null)
        {
            var acrylic = new ToolStripMenuItem("メニューの背景をぼかす（アクリル）");
            menu.Opening += (_, _) => acrylic.Checked = host()?.UseAcrylic == true;
            acrylic.Click += (_, _) =>
            {
                try { host()?.ToggleAcrylic(); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "設定を保存できませんでした"); }
            };
            menu.Items.Add(acrylic);
        }
        menu.Items.Add("バージョン表示", null, (_, _) => showVersion());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => exit());
        _notifyIcon.ContextMenuStrip = menu;

        // 左クリックで起動 (Clauncher / Orchis ランチャー風)。クリック位置も一緒に渡す。
        // 注: NotifyIcon の e.X/e.Y は 0,0 になる既知の挙動があるため、
        //     クリック直後のカーソル位置 (Cursor.Position = 画面座標) を使う。
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                launch(new Point(Cursor.Position.X, Cursor.Position.Y));
        };
    }

    /// <summary>
    /// トレーイアイコンを解決する。優先度:
    /// 指定された .ico、同じフォルダーの launcher.ico、実行ファイルの順で解決する。
    /// </summary>
    public static Icon ResolveIcon(string iconPath)
    {
        foreach (var path in new[] { iconPath, Path.Combine(AppContext.BaseDirectory, "launcher.ico") })
        {
            if (!File.Exists(path))
                continue;
            try { return new Icon(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // 読めない差し替えアイコンは無視して次の候補を使う。
            }
        }
        return Icon.ExtractIcon(Environment.ProcessPath!, 0, 32) ?? (Icon)SystemIcons.Application.Clone();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
