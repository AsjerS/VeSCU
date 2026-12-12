using System.Diagnostics;
using System.Drawing.Imaging;
using VeCore;
using VeSCU.ConfigDialogs;

namespace VeSCU;

internal sealed class ScreenshotContext : ApplicationContext
{
    private AppConfig _config;
    private string _encoderPath;
    private HotkeyListener _hotkeyListener;
    private readonly NotifyIcon _trayIcon;

    public ScreenshotContext(AppConfig config)
    {
        _config = config;
        _encoderPath = AppPaths.ResolveEncoder(_config.Encoder.Path)!;

        // setup hotkey
        _hotkeyListener = new HotkeyListener(
            _config.Hotkey, () => Task.Run(CaptureAndEncode)
        );

        // setup tray icon
        _trayIcon = new NotifyIcon
        {
            Text = AppInfo.Name,
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            ContextMenuStrip = CreateTrayMenu(),
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) =>
            OpenConfig();

        _trayIcon.MouseClick += (_, e) =>
            { if (e.Button == MouseButtons.Middle) ReloadConfig(); };
    }

    private void Shutdown()
    {
        _trayIcon.Dispose();
        _hotkeyListener.Dispose();
        Application.DoEvents();
        ExitThread();
    }

    private ContextMenuStrip CreateTrayMenu()
    {
        var trayMenu = new ContextMenuStrip();

        trayMenu.Items.Add("Capture Screen", null, (_, _) =>
            Task.Run(CaptureAndEncode));

        trayMenu.Items.Add("Open Encoder Configurator", null, (_, _) =>
        {
            if (ConfigDialog.Prompt<EncoderDialog, AppConfig.EncoderSection>(out var encoder))
            {
                _config.Encoder = encoder;
                _config.Save();
            }
        });

        trayMenu.Items.Add("Open Config File", null, (_, _) =>
            OpenConfig());

        trayMenu.Items.Add("Reload Config", null, (_, _) =>
            ReloadConfig());

        if (!AppPaths.IsPortable)
        {
            trayMenu.Items.Add(new ToolStripMenuItem("Start with Windows", null, (s, _) =>
                AutoStartupManager<AppInfo>.SetEnabled(((ToolStripMenuItem)s!).Checked))
            {
                CheckOnClick = true,
                Checked = AutoStartupManager<AppInfo>.IsEnabled()
            });
        }

        trayMenu.Items.Add("-");

        trayMenu.Items.Add("Exit", null, (_, _) =>
            Shutdown());

        return trayMenu;
    }

    private static void OpenConfig() =>
        Process.Start(new ProcessStartInfo(AppPaths.ConfigFile) { UseShellExecute = true });

    private void CaptureAndEncode()
    {
        try
        {
            // define screen bounds
            Rectangle bounds = (
                Screen.PrimaryScreen
                    ?? throw new InvalidOperationException("No primary screen detected.")
            ).Bounds;

            // capture screen
            using var bitmap = new Bitmap(
                bounds.Width, bounds.Height,
                PixelFormat.Format32bppRgb
            );
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(
                    bounds.X, bounds.Y,
                    0, 0,
                    bounds.Size,
                    CopyPixelOperation.SourceCopy
                );
            }

            // copy to clipboard
            if (_config.Saving.CopyToClipboard)
            {
                try
                {
                    bitmap.CopyToClipboard();
                }
                catch (Exception ex)
                {
                    _ = Task.Run(() => AppDialogs<AppInfo>.Error(ex));
                }
            }

            // define output path
            string outputPath = AppPaths.ResolveSavingPath(_config.Saving, _config.Encoder.Extension);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

            // start encoder
            using var process = new Process
            {
                StartInfo = new()
                {
                    FileName = _encoderPath,
                    Arguments = _config.Encoder.Arguments.Replace("{Output}", $"\"{outputPath}\""),
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };

            process.Start();
            process.PriorityClass = ProcessPriorityClass.BelowNormal;

            // stream image to stdin
            try
            {
                using var stdin = process.StandardInput.BaseStream;
                bitmap.WriteAs(_config.Encoder.InputFormat, stdin);
            }
            catch (Exception ex)
            {
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                throw EncoderError(error, ex);
            }

            // wait for the encoder
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw EncoderError(stderr);
            }

            InvalidOperationException EncoderError(string output, Exception? inner = null) =>
                new($"Encoder error (exit code {process.ExitCode}):\n\n{output.Trim()}", inner);
        }
        catch (Exception ex)
        {
            AppDialogs<AppInfo>.Error(ex);
        }
    }

    private void ReloadConfig()
    {
        try
        {
            // load new config
            var config = AppConfig.Load();
            if (config is null || !AppEnvironment.EnsurePrerequisites(config)) return;

            // apply new config
            _config = config;
            _encoderPath = AppPaths.ResolveEncoder(config.Encoder.Path)!;
            _hotkeyListener.Dispose();
            _hotkeyListener = new HotkeyListener(
                _config.Hotkey, () => Task.Run(CaptureAndEncode)
            );

            // celebrate
            AppDialogs<AppInfo>.Info("Configuration reloaded successfully.");
        }
        catch (Exception ex)
        {
            AppDialogs<AppInfo>.Error($"Failed to reload configuration:\n\n{ex.Message}");
        }
    }
}
