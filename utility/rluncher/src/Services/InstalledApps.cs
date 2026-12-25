using System.IO;
using System.Runtime.InteropServices;
using Launcher.Models;

namespace Launcher.Services;

internal static class InstalledApps
{
    private const string Prefix = @"shell:AppsFolder\";

    public static string? GetShellPath(LaunchItem item)
    {
        var args = item.Arguments?.Trim().Trim('"');
        if (args?.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) == true &&
            string.Equals(Path.GetFileName(item.Path), "explorer.exe", StringComparison.OrdinalIgnoreCase))
            return args;
        return null;
    }

    public static List<LaunchItem> Read(CancellationToken cancellation)
    {
        var apps = new List<LaunchItem>();
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!)!;
        dynamic folder = shell.NameSpace("shell:AppsFolder");
        foreach (dynamic entry in folder.Items())
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                string name = entry.Name;
                string id = entry.Path;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id))
                    continue;

                if (Path.IsPathFullyQualified(id))
                    apps.Add(new LaunchItem { Name = name, Path = id });
                else
                {
                    string target = Prefix + id;
                    apps.Add(new LaunchItem
                    {
                        Name = name,
                        Path = explorer,
                        Arguments = target.Contains(' ') ? $"\"{target}\"" : target
                    });
                }
            }
            catch (COMException)
            {
                // アンインストール中など、取得できなかった項目だけを飛ばす。
            }
        }
        return apps.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
