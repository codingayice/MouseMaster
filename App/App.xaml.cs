using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows;
using MouseMasterStudio.Services;
using Forms = System.Windows.Forms;

namespace MouseMasterStudio;

public partial class App : System.Windows.Application
{
    private const string MutexName = "Global\\MouseMaster_Client_Mutex";
    private const string ShowEventName = "Global\\MouseMaster_ShowWindow_Event";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private Forms.NotifyIcon? _trayIcon;
    private ConfigService? _configService;
    private EngineManager? _engineManager;
    private SettingsWindow? _settingsWindow;
    private volatile bool _isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, MutexName, out bool createdNew);
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        if (!createdNew)
        {
            _showEvent.Set();
            Shutdown();
            return;
        }

        _configService = new ConfigService();
        var cfg = _configService.Load();
        _configService.Save(cfg);

        _engineManager = new EngineManager(_configService);
        _engineManager.StatusChanged += (running, _) =>
        {
            if (_isExiting || _trayIcon == null) return;
            try
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (_trayIcon != null && !_isExiting)
                    {
                        _trayIcon.Text = running ? "MouseMaster" : "MouseMaster（等待恢复）";
                    }
                });
            }
            catch { }
        };
        _engineManager.Start();

        SetupTrayIcon();
        ListenForSecondInstance();

        bool silent = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (!silent)
        {
            _trayIcon?.ShowBalloonTip(
                2500,
                "MouseMaster 已在后台运行",
                "按 Ctrl+Shift+S 开始键盘控鼠；右键右下角托盘图标可打开设置。",
                Forms.ToolTipIcon.Info
            );
        }
    }

    private void ListenForSecondInstance()
    {
        var thread = new Thread(() =>
        {
            while (!_isExiting)
            {
                if (_showEvent?.WaitOne(500) == true && !_isExiting)
                {
                    Dispatcher.Invoke(() => OpenSettings(0));
                }
            }
        })
        {
            IsBackground = true
        };
        thread.Start();
    }

    private void SetupTrayIcon()
    {
        Icon? icon = null;
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("MouseMasterStudio.app.ico");
            if (stream != null) icon = new Icon(stream);
        }
        catch { }
        icon ??= SystemIcons.Application;

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "MouseMaster",
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(() => OpenSettings(0));
        _trayIcon.MouseUp += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Right)
            {
                Dispatcher.Invoke(ShowTrayMenu);
            }
        };
    }

    private TrayMenuWindow? _trayMenu;

    private void ShowTrayMenu()
    {
        if (_trayMenu != null && _trayMenu.IsVisible)
        {
            _trayMenu.Close();
            _trayMenu = null;
            return;
        }

        if (_configService == null) return;

        _trayMenu = new TrayMenuWindow(
            profiles: _configService.ListProfiles(),
            activeProfileId: _configService.ActiveProfileId,
            onSwitchProfile: id =>
            {
                _configService.SwitchProfile(id);
                _ = _engineManager?.RestartAsync();
                _settingsWindow?.ReloadActiveProfile();
            },
            onSettings: () => OpenSettings(0),
            onCheatsheet: () => OpenSettings(4),
            onOpenDir: () =>
            {
                Process.Start(new ProcessStartInfo("explorer.exe", _configService.DataDir) { UseShellExecute = true });
            },
            onRestart: RestartSelf,
            onExit: ExitCompletely
        );
        _trayMenu.Closed += (_, _) => _trayMenu = null;
        _trayMenu.ShowAtCursor();
    }

    public void OpenSettings(int tabIndex = 0)
    {
        if (_configService == null || _engineManager == null) return;

        if (_settingsWindow == null || !_settingsWindow.IsLoaded)
        {
            _settingsWindow = new SettingsWindow(_configService, _engineManager);
        }

        _settingsWindow.SelectTab(tabIndex);
        if (!_settingsWindow.IsVisible) _settingsWindow.Show();
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
        _settingsWindow.Topmost = true;
        _settingsWindow.Topmost = false;
    }

    private void RestartSelf()
    {
        _ = _engineManager?.RestartAsync();
        _trayIcon?.ShowBalloonTip(1500, "MouseMaster", "已重新加载生效", Forms.ToolTipIcon.Info);
    }

    public void ExitCompletely()
    {
        _isExiting = true;
        _showEvent?.Set();
        _engineManager?.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        Shutdown();
    }
}
