using Markdig;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MdPager
{
    public class ViewerForm : Form
    {
        private readonly string _mdPath;
        private readonly WebView2 _wv = new WebView2();

        private FileSystemWatcher? _watcher;
        private System.Windows.Forms.Timer? _reloadTimer;
        private bool _webMessageHandlerRegistered = false;

        private const int WM_SETTINGCHANGE = 0x001A;
        private const int WM_THEMECHANGED = 0x031A;

        private System.Windows.Forms.Timer? _themeReloadTimer;
        private bool? _lastRenderedDarkMode;

        private const string LocalContentHost = "mdpager.local";
        private static readonly string SettingsPath =
            Path.Combine(AppContext.BaseDirectory, "MdPager.json");
        private static readonly JsonSerializerOptions SettingsJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            Converters = { new JsonStringEnumConverter() }
        };

        public ViewerForm(string mdPath)
        {
            _mdPath = mdPath;

            Text = Path.GetFileName(mdPath);

            var settings = LoadSettings();
            Width = settings.Width;
            Height = settings.Height;
            if (settings.RestoreWindowPosition)
            {
                StartPosition = FormStartPosition.Manual;
                Left = settings.X;
                Top = settings.Y;
            }

            _wv.Dock = DockStyle.Fill;
            Controls.Add(_wv);

            _themeReloadTimer = new System.Windows.Forms.Timer
            {
                Interval = 150
            };

            _themeReloadTimer.Tick += async (_, __) =>
            {
                _themeReloadTimer.Stop();

                var settings = LoadSettings();

                // Light/Dark固定ならOS変更には追従しない
                if (settings.DarkMode != DarkMode.Auto)
                    return;

                var currentDarkMode = IsSystemDarkMode();

                // 実際にモードが変わったときだけ再描画
                if (_lastRenderedDarkMode == currentDarkMode)
                    return;

                await LoadMarkdownAsync();
            };

            Shown += async (_, __) =>
            {
                await LoadMarkdownAsync();
                StartFileWatcher();
            };

            FormClosed += (_, __) =>
            {
                _watcher?.Dispose();
                _reloadTimer?.Dispose();
                _themeReloadTimer?.Dispose();
            };

            FormClosing += (_, __) => SaveWindowBounds();
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg != WM_SETTINGCHANGE &&
                m.Msg != WM_THEMECHANGED)
            {
                return;
            }

            if (IsDisposed || !IsHandleCreated)
                return;

            var settings = LoadSettings();

            if (settings.DarkMode != DarkMode.Auto)
                return;

            _themeReloadTimer?.Stop();
            _themeReloadTimer?.Start();
        }

        private static AppSettings LoadSettings()
        {
            if (!File.Exists(SettingsPath))
                return new AppSettings();

            try
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json, SettingsJsonOptions)
                    ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        private void SaveWindowBounds()
        {
            var settings = LoadSettings();

            if (!settings.RestoreWindowPosition || !settings.SaveWindowBoundsOnExit)
                return;

            // Minimized/maximized stateでは、次回通常表示に戻すための座標とサイズを保存する。
            var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            settings.X = bounds.X;
            settings.Y = bounds.Y;
            settings.Width = bounds.Width;
            settings.Height = bounds.Height;

            try
            {
                var json = JsonSerializer.Serialize(settings, SettingsJsonOptions);
                File.WriteAllText(SettingsPath, json + Environment.NewLine);
            }
            catch
            {
                // 設定ファイルが読み取り専用などの場合も、終了処理は継続する。
            }
        }

        private void StartFileWatcher()
        {
            var dir = Path.GetDirectoryName(_mdPath);
            var file = Path.GetFileName(_mdPath);

            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file))
                return;

            _reloadTimer = new System.Windows.Forms.Timer();
            _reloadTimer.Interval = 300;
            _reloadTimer.Tick += async (_, __) =>
            {
                _reloadTimer.Stop();
                await LoadMarkdownAsync();
            };

            _watcher = new FileSystemWatcher(dir, file);
            _watcher.NotifyFilter =
                NotifyFilters.LastWrite |
                NotifyFilters.Size |
                NotifyFilters.FileName;

            _watcher.Changed += OnFileChanged;
            _watcher.Created += OnFileChanged;
            _watcher.Renamed += OnFileChanged;

            _watcher.EnableRaisingEvents = true;
        }

        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            if (IsDisposed)
                return;

            BeginInvoke(() =>
            {
                _reloadTimer?.Stop();
                _reloadTimer?.Start();
            });
        }

        private static bool IsSystemDarkMode()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");

                var value = key?.GetValue("AppsUseLightTheme");

                return value is int i && i == 0;
            }
            catch
            {
                return false;
            }
        }

        private async Task LoadMarkdownAsync()
        {
            await _wv.EnsureCoreWebView2Async();

            if (!_webMessageHandlerRegistered)
            {
                _wv.CoreWebView2.WebMessageReceived += (_, e) =>
                {
                    var msg = e.TryGetWebMessageAsString();
                    if (msg == "close")
                    {
                        Close();
                        return;
                    }
                    if (msg.StartsWith("open:", StringComparison.OrdinalIgnoreCase))
                    {
                        var url = msg.Substring("open:".Length);

                        try
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = url,
                                UseShellExecute = true
                            });
                        }
                        catch
                        {
                        }

                        return;
                    }
                };

                _webMessageHandlerRegistered = true;
            }

            string md;

            try
            {
                md = await File.ReadAllTextAsync(_mdPath);
            }
            catch
            {
                return;
            }

            var pipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();

            var body = Markdown.ToHtml(md, pipeline);
            var settings = LoadSettings();
            bool dark = settings.DarkMode switch
            {
                DarkMode.Dark => true,
                DarkMode.Light => false,
                _ => IsSystemDarkMode()
            };

            _lastRenderedDarkMode = dark;

            var css = dark ? GetDarkCss() : GetLightCss();

            var html = $@"
<!doctype html>
<html>
<head>
<meta charset='utf-8'>
<meta name='viewport' content='width=device-width, initial-scale=1'>
<title>{EscapeHtml(Path.GetFileName(_mdPath))}</title>
<style>
{css}
</style>
</head>
<body>
{body}
<script>
let lastSearchText = '';

document.addEventListener('click', function(e) {{
  const a = e.target.closest('a');
  if (!a || !a.href) return;

  e.preventDefault();
  chrome.webview.postMessage('open:' + a.href);
}});

document.addEventListener('keydown', function(e) {{
  const tag = document.activeElement?.tagName?.toLowerCase();
  if (tag === 'input' || tag === 'textarea' || document.activeElement?.isContentEditable) {{
    return;
  }}

  if (e.key === 'Escape' || e.key === 'Enter' || e.key === 'q' || e.key === 'Q') {{
    e.preventDefault();
    chrome.webview.postMessage('close');
    return;
  }}

  if (e.key === 'j' || e.key === 'J') {{
    e.preventDefault();
    window.scrollBy({{ top: 80, behavior: 'auto' }});
    return;
  }}

  if (e.key === 'k' || e.key === 'K') {{
    e.preventDefault();
    window.scrollBy({{ top: -80, behavior: 'auto' }});
    return;
  }}

  if (e.key === '/') {{
    e.preventDefault();
    searchNext();
    return;
  }}

  if (e.key === 'n' || e.key === 'N') {{
    e.preventDefault();
    searchAgain(e.shiftKey || e.key === 'N');
    return;
  }}
}});

function searchNext() {{
  const text = prompt('Search:', lastSearchText);
  if (!text) return;

  lastSearchText = text;
  window.find(text, false, false, true, false, true, false);
}}

function searchAgain(reverse) {{
  if (!lastSearchText) {{
    searchNext();
    return;
  }}

  window.find(lastSearchText, false, reverse, true, false, true, false);
}}
</script>
</body>
</html>";

            var baseDir = Path.GetDirectoryName(_mdPath);

            if (!string.IsNullOrEmpty(baseDir))
            {
                _wv.CoreWebView2.ClearVirtualHostNameToFolderMapping(
                    LocalContentHost);

                _wv.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    LocalContentHost,
                    baseDir,
                    CoreWebView2HostResourceAccessKind.Allow);

                html = html.Replace(
                    "<head>",
                    $"<head>\n<base href='https://{LocalContentHost}/'>");
            }

            _wv.NavigateToString(html);
            _wv.Focus();
        }

        private static string EscapeHtml(string s)
            => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                .Replace("\"", "&quot;").Replace("'", "&#39;");

        private static string GetLightCss() => @"
body {
  font-family: system-ui, -apple-system, Segoe UI, sans-serif;
  margin: 24px;
  line-height: 1.55;
  color: #24292f;
  background: #ffffff;
}
pre {
  overflow: auto;
  padding: 12px;
  background: #f6f8fa;
  border-radius: 8px;
}
code {
  font-family: ui-monospace, SFMono-Regular, Consolas, monospace;
}
img {
  max-width: 100%;
}
table {
  border-collapse: collapse;
}
th, td {
  border: 1px solid #ddd;
  padding: 6px 10px;
}
a {
  color: #0969da;
}
";

        private static string GetDarkCss() => @"
body {
  font-family: system-ui, -apple-system, Segoe UI, sans-serif;
  margin: 24px;
  line-height: 1.55;
  color: #d0d7de;
  background: #0d1117;
}
pre {
  overflow: auto;
  padding: 12px;
  background: #161b22;
  border-radius: 8px;
}
code {
  font-family: ui-monospace, SFMono-Regular, Consolas, monospace;
}
img {
  max-width: 100%;
}
table {
  border-collapse: collapse;
}
th, td {
  border: 1px solid #30363d;
  padding: 6px 10px;
}
a {
  color: #58a6ff;
}
";
    }
}
