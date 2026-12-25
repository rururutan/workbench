using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Launcher.Services;

public static class MenuBackdrop
{
    private const int ImmersiveDarkMode = 20;
    private const int CornerPreference = 33;
    private const int AccentPolicyAttribute = 19;
    private const int AcrylicBlurBehind = 4;

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int State, Flags;
        public uint Color;
        public int Animation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public nuint Size;
    }

    public static void Attach(Window window, Func<bool> enabled)
    {
        window.ContentRendered += (_, _) => Apply(window, enabled());
    }

    public static void Apply(Window window, bool enabled)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
            return;

        var surface = (Border)window.Content;
        int dark = ThemeService.IsDarkTheme() ? 1 : 0;
        int rounded = 2;
        DwmSetWindowAttribute(hwnd, ImmersiveDarkMode, ref dark, sizeof(int));
        DwmSetWindowAttribute(hwnd, CornerPreference, ref rounded, sizeof(int));
        bool acrylic = enabled && !SystemParameters.HighContrast;
        var color = (Color)window.FindResource("MenuBackgroundColor");
        var policy = new AccentPolicy
        {
            State = acrylic ? AcrylicBlurBehind : 0,
            Flags = 2,
            // AccentPolicy は AABBGGRR 順。テーマの背景色で文字のコントラストを保つ。
            Color = 0xAA000000u | (uint)(color.B << 16 | color.G << 8 | color.R)
        };
        int size = Marshal.SizeOf<AccentPolicy>();
        var data = new AttributeData
        {
            Attribute = AccentPolicyAttribute,
            Size = (nuint)size,
            Data = Marshal.AllocHGlobal(size)
        };
        bool applied;
        try
        {
            Marshal.StructureToPtr(policy, data.Data, false);
            applied = SetWindowCompositionAttribute(hwnd, ref data);
        }
        catch (EntryPointNotFoundException)
        {
            applied = false;
        }
        finally
        {
            Marshal.FreeHGlobal(data.Data);
        }
        if (applied && acrylic)
        {
            HwndSource.FromHwnd(hwnd)!.CompositionTarget.BackgroundColor = Colors.Transparent;
            surface.Background = Brushes.Transparent;
        }
        else
            surface.SetResourceReference(Border.BackgroundProperty, "MenuBackgroundBrush");
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref AttributeData data);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
