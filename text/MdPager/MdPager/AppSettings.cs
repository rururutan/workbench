namespace MdPager
{
    public enum DarkMode
    {
        Auto,
        Light,
        Dark
    }

    public class AppSettings
    {
        public int Width { get; set; } = 1000;
        public int Height { get; set; } = 800;
        public bool RestoreWindowPosition { get; set; } = false;
        public int X { get; set; } = 100;
        public int Y { get; set; } = 100;
        public bool SaveWindowBoundsOnExit { get; set; } = false;
        public DarkMode DarkMode { get; set; } = DarkMode.Auto;
    }
}
