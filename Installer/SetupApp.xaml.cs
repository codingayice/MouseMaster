using System.Windows;

namespace MouseMasterSetup;

public partial class SetupApp : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 2 && e.Args[0].Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
        {
            string targetDir = e.Args[1];
            var confirm = System.Windows.MessageBox.Show(
                $"确定要卸载 MouseMaster 并清理快捷方式吗？\n安装目录：{targetDir}",
                "卸载 MouseMaster",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );
            if (confirm == MessageBoxResult.Yes)
            {
                SetupEngine.Uninstall(targetDir);
                System.Windows.MessageBox.Show("MouseMaster 已卸载完成。", "卸载完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            Shutdown();
            return;
        }

        if (e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase)))
        {
            string defaultDir = SetupEngine.DefaultInstallDir;
            await SetupEngine.InstallAsync(defaultDir, true, true, true, true, (_, _) => { });
            Shutdown();
            return;
        }

        var win = new SetupWindow();
        MainWindow = win;
        win.Show();
    }
}
