namespace MdPager
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            if (args.Length < 1)
            {
                MessageBox.Show("Usage: MdPager.exe <path-to-md>", "MdPager");
                return;
            }

            var path = Path.GetFullPath(args[0].Trim('"'));
            if (!File.Exists(path))
            {
                MessageBox.Show($"File not found:\n{path}", "MdPager");
                return;
            }

            Application.Run(new ViewerForm(path));
        }
    }
}