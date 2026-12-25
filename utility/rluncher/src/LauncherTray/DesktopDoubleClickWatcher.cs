using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Accessibility;

namespace LauncherTray;

public readonly record struct MousePosition(int X, int Y);

public sealed class DesktopDoubleClickWatcher : IDisposable
{
    private const int WhMouseLL = 14;
    private const int LeftDown = 0x201;
    private const int LeftUp = 0x202;
    private const int RightDown = 0x204;
    private const int MiddleDown = 0x207;
    private const int XButtonDown = 0x20B;
    private const int MouseMove = 0x200;
    private const int DoubleClickWidth = 36;
    private const int DoubleClickHeight = 37;
    private const uint ObjIdClient = 0xfffffffc;
    private const int ChildIdSelf = 0;
    private const int RoleSystemList = 0x21;

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseEvent
    {
        public System.Drawing.Point Point;
        public uint Data, Flags, Time;
        public IntPtr ExtraInfo;
    }

    private readonly record struct Click(System.Drawing.Point Point, uint Time, IntPtr View);
    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    private readonly HookProc _callback;
    private IntPtr _hook;
    private Click? _pressed;
    private Click? _first;
    private int _generation;
    private int _checking;

    public event Action<IntPtr>? DismissRequested;
    public event Action<MousePosition>? DoubleClicked;

    public DesktopDoubleClickWatcher()
    {
        _callback = HookCallback;
        _hook = SetWindowsHookEx(WhMouseLL, _callback, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && data != IntPtr.Zero && (message != MouseMove || _pressed.HasValue))
            HandleMouse((int)message, Marshal.PtrToStructure<MouseEvent>(data));
        return CallNextHookEx(_hook, code, message, data);
    }

    private void HandleMouse(int message, MouseEvent input)
    {
        if (message == MouseMove)
        {
            if (_pressed is Click down && !Near(down.Point, input.Point))
                _pressed = _first = null;
            return;
        }

        // 外部からファイルをドラッグできるよう、左クリックは解放位置で判定する。
        if (message is LeftUp or RightDown or MiddleDown or XButtonDown)
            DismissRequested?.Invoke(GetAncestor(WindowFromPhysicalPoint(input.Point), 2));
        if (message != LeftUp)
            Interlocked.Increment(ref _generation);
        if (message == LeftDown)
        {
            var view = DesktopView(input.Point);
            if (view != IntPtr.Zero)
            {
                _pressed = new Click(input.Point, input.Time, view);
                return;
            }
        }
        if (message != LeftUp || _pressed is not Click click ||
            !Near(click.Point, input.Point) || DesktopView(input.Point) != click.View)
        {
            _pressed = _first = null;
            return;
        }
        _pressed = null;
        if (_first is not Click first || first.View != click.View ||
            unchecked(click.Time - first.Time) > GetDoubleClickTime() || !Near(first.Point, click.Point))
        {
            _first = click;
            return;
        }

        _first = null;
        if (Interlocked.Exchange(ref _checking, 1) != 0)
            return;
        int generation = _generation;
        long queuedAt = Environment.TickCount64;
        _ = Task.Run(() =>
        {
            try
            {
                if (IsEmptyPair(first, click) && DesktopView(click.Point) == click.View &&
                    Environment.TickCount64 - queuedAt <= 1000 &&
                    generation == Volatile.Read(ref _generation))
                    DoubleClicked?.Invoke(new MousePosition(click.Point.X, click.Point.Y));
            }
            finally
            {
                Volatile.Write(ref _checking, 0);
            }
        });
    }

    private static bool Near(System.Drawing.Point a, System.Drawing.Point b) =>
        Math.Abs(a.X - b.X) * 2 <= GetSystemMetrics(DoubleClickWidth) &&
        Math.Abs(a.Y - b.Y) * 2 <= GetSystemMetrics(DoubleClickHeight);

    // 同じクラスを使うフォルダーウィンドウを除外。Explorer 再起動後も毎回現在の HWND を使う。
    private static IntPtr DesktopView(System.Drawing.Point point)
    {
        var view = WindowFromPhysicalPoint(point);
        var desktop = ClassName(view) switch
        {
            "SysListView32" => GetAncestor(view, 1),
            "SHELLDLL_DefView" => view,
            _ => IntPtr.Zero
        };
        if (desktop == IntPtr.Zero || ClassName(desktop) != "SHELLDLL_DefView" ||
            ClassName(GetAncestor(desktop, 2)) is not ("Progman" or "WorkerW"))
            return IntPtr.Zero;
        GetWindowThreadProcessId(GetShellWindow(), out uint shell);
        GetWindowThreadProcessId(view, out uint owner);
        return shell != 0 && shell == owner ? view : IntPtr.Zero;
    }

    private static string ClassName(IntPtr window)
    {
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString();
    }

    // アイコン非表示時はデスクトップ本体が直接クリックを受け取る。
    private static bool IsEmptyPair(Click first, Click second)
    {
        try
        {
            if (ClassName(first.View) == "SHELLDLL_DefView")
            {
                var icons = FindWindowEx(first.View, IntPtr.Zero, "SysListView32", null);
                return icons != IntPtr.Zero && !IsWindowVisible(icons);
            }

            var iid = typeof(IAccessible).GUID;
            if (AccessibleObjectFromWindow(first.View, ObjIdClient, ref iid, out var list) != 0 || list == null)
                return false;
            return list.get_accRole(ChildIdSelf) is RoleSystemList &&
                   list.accHitTest(first.Point.X, first.Point.Y) is ChildIdSelf &&
                   list.accHitTest(second.Point.X, second.Point.Y) is ChildIdSelf;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        Interlocked.Increment(ref _generation);
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPhysicalPoint(System.Drawing.Point point);
    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr window, uint id, ref Guid iid, out IAccessible result);
}
