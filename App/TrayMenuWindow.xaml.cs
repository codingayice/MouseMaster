using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using MouseMasterStudio.Services;
using Forms = System.Windows.Forms;

namespace MouseMasterStudio;

public partial class TrayMenuWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private readonly Action _onSettings;
    private readonly Action _onCheatsheet;
    private readonly Action _onOpenDir;
    private readonly Action _onRestart;
    private readonly Action _onExit;
    private readonly Action<string> _onSwitchProfile;
    private bool _isClosing;

    public TrayMenuWindow(
        IReadOnlyList<ProfileSummary> profiles,
        string activeProfileId,
        Action<string> onSwitchProfile,
        Action onSettings,
        Action onCheatsheet,
        Action onOpenDir,
        Action onRestart,
        Action onExit)
    {
        _onSwitchProfile = onSwitchProfile;
        _onSettings = onSettings;
        _onCheatsheet = onCheatsheet;
        _onOpenDir = onOpenDir;
        _onRestart = onRestart;
        _onExit = onExit;
        InitializeComponent();

        if (profiles.Count > 1)
        {
            ProfilesSection.Visibility = Visibility.Visible;
            var itemStyle = (Style)FindResource("TrayMenuItemStyle");
            foreach (var p in profiles)
            {
                bool isActive = p.Id == activeProfileId;
                var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(new TextBlock
                {
                    Text = isActive ? "\uE73E" : "",
                    FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons"),
                    FontSize = 12,
                    Width = 24,
                    VerticalAlignment = VerticalAlignment.Center
                });
                row.Children.Add(new TextBlock
                {
                    Text = p.Name,
                    FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center
                });

                string pid = p.Id;
                var btn = new System.Windows.Controls.Button { Style = itemStyle, Content = row };
                btn.Click += (_, _) => RunAndClose(() => _onSwitchProfile(pid));
                ProfilesListPanel.Children.Add(btn);
            }
        }
    }

    public void ShowAtCursor()
    {
        var cursorPx = Forms.Control.MousePosition;
        var screen = Forms.Screen.FromPoint(cursorPx);

        Left = -10000;
        Top = -10000;
        Show();
        UpdateLayout();

        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        double mouseX = cursorPx.X / scaleX;
        double mouseY = cursorPx.Y / scaleY;
        double workRight = screen.WorkingArea.Right / scaleX;
        double workBottom = screen.WorkingArea.Bottom / scaleY;
        double workLeft = screen.WorkingArea.Left / scaleX;
        double workTop = screen.WorkingArea.Top / scaleY;

        double targetX = mouseX - ActualWidth + 16;
        double targetY = mouseY - ActualHeight + 8;

        if (targetX + ActualWidth > workRight) targetX = workRight - ActualWidth;
        if (targetX < workLeft) targetX = workLeft;
        if (targetY < workTop) targetY = workTop;
        if (targetY + ActualHeight > workBottom) targetY = workBottom - ActualHeight;

        Left = targetX;
        Top = targetY;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
        Activate();
    }

    private void SafeClose()
    {
        if (_isClosing) return;
        _isClosing = true;
        try { Close(); } catch { }
    }

    private void RunAndClose(Action action)
    {
        SafeClose();
        Dispatcher.BeginInvoke(action);
    }

    private void Window_Deactivated(object? sender, EventArgs e) => SafeClose();

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) SafeClose();
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e) => RunAndClose(_onSettings);
    private void BtnCheatsheet_Click(object sender, RoutedEventArgs e) => RunAndClose(_onCheatsheet);
    private void BtnConfigDir_Click(object sender, RoutedEventArgs e) => RunAndClose(_onOpenDir);
    private void BtnRestart_Click(object sender, RoutedEventArgs e) => RunAndClose(_onRestart);
    private void BtnExit_Click(object sender, RoutedEventArgs e) => RunAndClose(_onExit);
}
