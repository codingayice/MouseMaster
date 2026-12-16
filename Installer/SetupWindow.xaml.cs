using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MouseMasterSetup;

public partial class SetupWindow : Window
{
    private bool _installed;

    public SetupWindow()
    {
        InitializeComponent();
        TxtInstallDir.Text = SetupEngine.DefaultInstallDir;
    }

    private void BtnBrowse_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new Forms.FolderBrowserDialog
        {
            Description = "选择 MouseMaster 安装位置",
            SelectedPath = TxtInstallDir.Text
        };
        if (dlg.ShowDialog() == Forms.DialogResult.OK)
        {
            TxtInstallDir.Text = Path.Combine(dlg.SelectedPath, "MouseMaster");
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private async void BtnInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_installed)
        {
            Close();
            return;
        }

        string installDir = TxtInstallDir.Text.Trim();
        if (string.IsNullOrWhiteSpace(installDir))
        {
            LblStatus.Text = "请填写有效的安装路径";
            return;
        }

        BtnInstall.IsEnabled = false;
        BtnBrowse.IsEnabled = false;
        BtnCancel.IsEnabled = false;

        try
        {
            await SetupEngine.InstallAsync(
                installDir,
                ChkDesktop.IsChecked == true,
                ChkStartMenu.IsChecked == true,
                ChkStartup.IsChecked == true,
                ChkLaunchAfter.IsChecked == true,
                (pct, msg) => Dispatcher.Invoke(() =>
                {
                    PrgInstall.Value = pct;
                    LblStatus.Text = msg;
                })
            );

            _installed = true;
            LblStatus.Text = "✓ 安装完成！已创建快捷方式并添加到系统托盘。";
            BtnInstall.Content = "完成";
            BtnInstall.IsEnabled = true;
        }
        catch (Exception ex)
        {
            LblStatus.Text = $"安装失败：{ex.Message}";
            BtnInstall.IsEnabled = true;
            BtnBrowse.IsEnabled = true;
            BtnCancel.IsEnabled = true;
        }
    }
}

public static class SetupEngine
{
    private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MouseMaster";
    private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppId = "MouseMaster";

    public static string DefaultInstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "MouseMaster"
    );

    public static async Task InstallAsync(
        string installDir,
        bool createDesktopShortcut,
        bool createStartMenuShortcut,
        bool enableStartup,
        bool launchAfter,
        Action<int, string> progress)
    {
        await Task.Run(() =>
        {
            progress(15, "正在停止旧版进程并清理残留...");
            KillIfRunning("MouseMasterStudio");
            KillIfRunning("MouseMaster");
            KillIfRunning("mousemaster-core");
            CleanupLegacyInstall();
            Thread.Sleep(400);

            progress(35, "正在解压 MouseMaster 程序文件...");
            Directory.CreateDirectory(installDir);
            ExtractEmbeddedPayload(installDir);

            progress(65, "正在生成卸载程序与系统注册信息...");
            string mainExe = Path.Combine(installDir, "MouseMaster.exe");
            string uninstallExe = Path.Combine(installDir, "Uninstall.exe");
            string? selfExe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe) &&
                !selfExe.Equals(uninstallExe, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfExe, uninstallExe, true);
            }

            RegisterUninstall(installDir, mainExe, uninstallExe);

            progress(85, "正在配置快捷方式与开机自启...");
            if (createDesktopShortcut)
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktop, "MouseMaster.lnk"), mainExe, "", installDir);
            }

            if (createStartMenuShortcut)
            {
                string startMenu = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "MouseMaster"
                );
                Directory.CreateDirectory(startMenu);
                CreateShortcut(Path.Combine(startMenu, "MouseMaster.lnk"), mainExe, "", installDir);
                CreateShortcut(Path.Combine(startMenu, "卸载 MouseMaster.lnk"), uninstallExe, $"--uninstall \"{installDir}\"", installDir);
            }

            using var runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true)
                ?? Registry.CurrentUser.CreateSubKey(RunRegPath, true);
            if (enableStartup)
            {
                runKey.SetValue(AppId, $"\"{mainExe}\" --minimized");
            }
            else
            {
                runKey.DeleteValue(AppId, false);
            }

            progress(100, "安装完成！");
            if (launchAfter && File.Exists(mainExe))
            {
                Process.Start(new ProcessStartInfo(mainExe) { WorkingDirectory = installDir, UseShellExecute = true });
            }
        });
    }

    public static void Uninstall(string installDir)
    {
        KillIfRunning("MouseMaster");
        KillIfRunning("mousemaster-core");
        Thread.Sleep(400);

        using (var runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
        {
            runKey?.DeleteValue(AppId, false);
        }
        Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false);

        string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "MouseMaster.lnk");
        if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

        string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "MouseMaster");
        if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);

        if (Directory.Exists(installDir))
        {
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 2 127.0.0.1 >nul & rmdir /s /q \"{installDir}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }
    }

    private static void ExtractEmbeddedPayload(string installDir)
    {
        var asm = Assembly.GetExecutingAssembly();
        string? resName = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("payload.zip", StringComparison.OrdinalIgnoreCase));
        if (resName == null) throw new InvalidOperationException("找不到内嵌安装包 payload.zip");

        using var stream = asm.GetManifestResourceStream(resName)!;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        zip.ExtractToDirectory(installDir, overwriteFiles: true);
    }

    private static void CleanupLegacyInstall()
    {
        try
        {
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            string legacyVbsLnk = Path.Combine(startup, "MouseMaster.lnk");
            if (File.Exists(legacyVbsLnk)) File.Delete(legacyVbsLnk);

            using (var runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
            {
                runKey?.DeleteValue("MouseMasterStudio", false);
            }
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MouseMasterStudio", false);

            string oldDesktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "MouseMaster Studio.lnk");
            if (File.Exists(oldDesktop)) File.Delete(oldDesktop);

            string oldStartMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "MouseMaster Studio");
            if (Directory.Exists(oldStartMenu)) Directory.Delete(oldStartMenu, true);

            string oldInstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MouseMasterStudio");
            if (Directory.Exists(oldInstallDir)) Directory.Delete(oldInstallDir, true);
        }
        catch { }
    }

    private static void RegisterUninstall(string installDir, string mainExe, string uninstallExe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath, true);
        key.SetValue("DisplayName", "MouseMaster");
        key.SetValue("DisplayVersion", "1.0.0");
        key.SetValue("Publisher", "Local Custom Build");
        key.SetValue("DisplayIcon", mainExe);
        key.SetValue("InstallLocation", installDir);
        key.SetValue("UninstallString", $"\"{uninstallExe}\" --uninstall \"{installDir}\"");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", 64000, RegistryValueKind.DWord);
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string workDir)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")!;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic sc = shell.CreateShortcut(shortcutPath);
        sc.TargetPath = targetPath;
        if (!string.IsNullOrEmpty(arguments)) sc.Arguments = arguments;
        sc.WorkingDirectory = workDir;
        sc.IconLocation = $"{targetPath},0";
        sc.Save();
    }

    private static void KillIfRunning(string procName)
    {
        foreach (var p in Process.GetProcessesByName(procName))
        {
            try
            {
                p.Kill(true);
                p.WaitForExit(1500);
            }
            catch { }
            finally
            {
                p.Dispose();
            }
        }
    }
}
