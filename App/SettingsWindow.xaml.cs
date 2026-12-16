using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MouseMasterStudio.Models;
using MouseMasterStudio.Services;

namespace MouseMasterStudio;

public partial class SettingsWindow : Window
{
    private static readonly string[] SingleKeyChoices =
        ["q", "e", "z", "x", "c", "v", "f", "g", "m", "r", "t", "enter"];

    private static readonly string[] EntryKeyChoices =
        ["space", "s", "g", "c", "m", "f", "x", "q", "e", "z", "a", "d"];

    private static readonly string[] ScrollToggleChoices =
        ["space", "r", "t", "x", "tab", "b", "n", "k", "j"];

    private readonly ConfigService _configService;
    private readonly EngineManager _engineManager;
    private readonly DispatcherTimer _bannerTimer;
    private StudioConfig _cfg;
    private bool _loadingUi;

    public SettingsWindow(ConfigService configService, EngineManager engineManager)
    {
        _configService = configService;
        _engineManager = engineManager;
        _cfg = _configService.Load();

        _bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.8) };
        _bannerTimer.Tick += (_, _) =>
        {
            _bannerTimer.Stop();
            SaveInfoBar.Visibility = Visibility.Collapsed;
        };

        InitializeComponent();
        PopulateCombos();
        LoadConfigToUi(_cfg);
        RefreshCheatsheet();
    }

    public void SelectTab(int index)
    {
        switch (index)
        {
            case 1: NavKeys.IsChecked = true; break;
            case 2: NavSpeed.IsChecked = true; break;
            case 3: NavCheatsheet.IsChecked = true; break;
            default: NavGeneral.IsChecked = true; break;
        }
    }

    private void ShowSuccessBanner(string message)
    {
        _bannerTimer.Stop();
        TxtSaveBanner.Text = message;
        SaveInfoBar.Visibility = Visibility.Visible;
        _bannerTimer.Start();
    }

    private void BtnCloseBanner_Click(object sender, RoutedEventArgs e)
    {
        _bannerTimer.Stop();
        SaveInfoBar.Visibility = Visibility.Collapsed;
    }

    private void PopulateCombos()
    {
        foreach (var cmb in new[] { CmbLeftClick, CmbRightClick, CmbMiddleClick, CmbDragToggle })
        {
            cmb.ItemsSource = SingleKeyChoices;
        }
        foreach (var cmb in new[] { CmbScrollEntry, CmbUiEntry, CmbGridEntry, CmbRecEntry, CmbMonEntry })
        {
            cmb.ItemsSource = EntryKeyChoices;
        }
        CmbScrollToggle.ItemsSource = ScrollToggleChoices;
    }

    private void LoadConfigToUi(StudioConfig cfg)
    {
        _loadingUi = true;
        try
        {
            ChkStartup.IsChecked = _configService.IsStartupEnabled();
            ChkAutoExit.IsChecked = cfg.AutoExitOnLeftClick;
            TxtConfigDir.Text = _configService.DataDir;

            SelectComboTag(CmbMovePreset, cfg.MovePreset);
            SelectComboTag(CmbScrollPreset, cfg.ScrollPreset);
            CmbScrollToggle.SelectedItem = cfg.ScrollToggleKey;
            CardScrollToggle.Visibility = cfg.ScrollPreset == "ToggleMode" ? Visibility.Visible : Visibility.Collapsed;

            CmbLeftClick.SelectedItem = cfg.LeftClickKey;
            CmbRightClick.SelectedItem = cfg.RightClickKey;
            CmbMiddleClick.SelectedItem = cfg.MiddleClickKey;
            CmbDragToggle.SelectedItem = cfg.DragToggleKey;

            CmbScrollEntry.SelectedItem = cfg.ScrollModeKey;
            CmbUiEntry.SelectedItem = cfg.UiHintModeKey;
            CmbGridEntry.SelectedItem = cfg.GridModeKey;
            CmbRecEntry.SelectedItem = cfg.RecursiveModeKey;
            CmbMonEntry.SelectedItem = cfg.MonitorModeKey;

            SldInitVel.Value = cfg.MouseInitialVelocity;
            SldMaxVel.Value = cfg.MouseMaxVelocity;
            SldAccel.Value = cfg.MouseAcceleration;
            SldWheelMax.Value = cfg.WheelMaxVelocity;

            LblInitVel.Text = cfg.MouseInitialVelocity.ToString();
            LblMaxVel.Text = cfg.MouseMaxVelocity.ToString();
            LblAccel.Text = cfg.MouseAcceleration.ToString();
            LblWheelMax.Text = cfg.WheelMaxVelocity.ToString();
        }
        finally
        {
            _loadingUi = false;
        }
    }

    private static string FormatKey(string k) => k.Equals("space", StringComparison.OrdinalIgnoreCase) ? "Space" : k.ToUpperInvariant();

    private static void SelectComboTag(System.Windows.Controls.ComboBox cmb, string tag)
    {
        foreach (ComboBoxItem item in cmb.Items)
        {
            if (item.Tag?.ToString() == tag)
            {
                cmb.SelectedItem = item;
                return;
            }
        }
        if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageGeneral == null) return;
        PageGeneral.Visibility = NavGeneral.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageKeys.Visibility = NavKeys.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageSpeed.Visibility = NavSpeed.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageCheatsheet.Visibility = NavCheatsheet.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        BottomActionBar.Visibility = NavCheatsheet.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CmbScrollPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || CardScrollToggle == null) return;
        var tag = (CmbScrollPreset.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ToggleMode";
        CardScrollToggle.Visibility = tag == "ToggleMode" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChkStartup_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        _configService.SetStartupEnabled(ChkStartup.IsChecked == true);
        ShowSuccessBanner(ChkStartup.IsChecked == true ? "已开启开机自动启动" : "已关闭开机自动启动");
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _loadingUi || LblInitVel == null || LblMaxVel == null || LblAccel == null || LblWheelMax == null) return;
        LblInitVel.Text = ((int)SldInitVel.Value).ToString();
        LblMaxVel.Text = ((int)SldMaxVel.Value).ToString();
        LblAccel.Text = ((int)SldAccel.Value).ToString();
        LblWheelMax.Text = ((int)SldWheelMax.Value).ToString();
    }

    private void BtnSaveApply_Click(object sender, RoutedEventArgs e)
    {
        _cfg.MovePreset = (CmbMovePreset.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "WASD";
        _cfg.ScrollPreset = (CmbScrollPreset.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ToggleMode";
        _cfg.ScrollToggleKey = CmbScrollToggle.SelectedItem?.ToString() ?? "space";

        _cfg.LeftClickKey = CmbLeftClick.SelectedItem?.ToString() ?? "q";
        _cfg.RightClickKey = CmbRightClick.SelectedItem?.ToString() ?? "e";
        _cfg.MiddleClickKey = CmbMiddleClick.SelectedItem?.ToString() ?? "z";
        _cfg.DragToggleKey = CmbDragToggle.SelectedItem?.ToString() ?? "v";
        _cfg.AutoExitOnLeftClick = ChkAutoExit.IsChecked == true;

        _cfg.ScrollModeKey = CmbScrollEntry.SelectedItem?.ToString() ?? "s";
        _cfg.UiHintModeKey = CmbUiEntry.SelectedItem?.ToString() ?? "space";
        _cfg.GridModeKey = CmbGridEntry.SelectedItem?.ToString() ?? "g";
        _cfg.RecursiveModeKey = CmbRecEntry.SelectedItem?.ToString() ?? "c";
        _cfg.MonitorModeKey = CmbMonEntry.SelectedItem?.ToString() ?? "m";

        _cfg.MouseInitialVelocity = (int)SldInitVel.Value;
        _cfg.MouseMaxVelocity = (int)SldMaxVel.Value;
        _cfg.MouseAcceleration = (int)SldAccel.Value;
        _cfg.WheelMaxVelocity = (int)SldWheelMax.Value;

        _configService.Save(_cfg);
        LoadConfigToUi(_cfg);
        RefreshCheatsheet();
        _engineManager.Restart();

        ShowSuccessBanner("设置已保存并立即生效");
    }

    private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        _cfg = new StudioConfig();
        _configService.Save(_cfg);
        LoadConfigToUi(_cfg);
        RefreshCheatsheet();
        _engineManager.Restart();

        ShowSuccessBanner("已恢复默认设置并生效");
    }

    private void RefreshCheatsheet()
    {
        string moveDesc = _cfg.MovePreset switch
        {
            "IJKL" => "I / K / J / L（以及方向键）",
            "ArrowsOnly" => "方向键 ↑ ↓ ← →",
            _ => "W / S / A / D（以及方向键）"
        };
        string moveKeysShort = _cfg.MovePreset switch
        {
            "IJKL" => "I / J / K / L",
            "ArrowsOnly" => "方向键",
            _ => "W / A / S / D"
        };
        string scrollDesc = _cfg.ScrollPreset == "ToggleMode"
            ? $"激活后按 {FormatKey(_cfg.ScrollToggleKey)} 进入滚动模式（光标变琥珀色），直接用 {moveKeysShort} 滚屏；按 Esc 退回"
            : "在操盘模式下直接按 K / J / H / L 滚屏";

        TxtCheatsheet.Text =
$"""
【一、5 个模式入口（任何时候可按）】
  Ctrl + Shift + {FormatKey(_cfg.ScrollModeKey),-6}  →  隐形操盘 & 滚轮模式（无遮挡，直接控制鼠标）
  Ctrl + Shift + {FormatKey(_cfg.UiHintModeKey),-6}  →  UI 控件打标（精准框选按钮和链接）
  Ctrl + Shift + {FormatKey(_cfg.GridModeKey),-6}  →  全屏两级网格（图片/进度条万能兜底）
  Ctrl + Shift + {FormatKey(_cfg.RecursiveModeKey),-6}  →  3×3 递归九宫格（r t y / f g h / v b n）
  Ctrl + Shift + {FormatKey(_cfg.MonitorModeKey),-6}  →  跨双屏甩光标

【二、激活后单键控制（S 模式 & 选完标签落地后）】
  移动光标   ：{moveDesc}
  滚轮滚动   ：{scrollDesc}
  左键点击   ：{FormatKey(_cfg.LeftClickKey)}  （{(_cfg.AutoExitOnLeftClick ? "点完自动退出" : "留在模式内，连按两次=双击")}）
  右键点击   ：{FormatKey(_cfg.RightClickKey)}
  中键点击   ：{FormatKey(_cfg.MiddleClickKey)}
  拖拽开关   ：{FormatKey(_cfg.DragToggleKey)}  （按一下抓起变绿，移过去后再按一下松手）

【三、单键切换模式 & 帮助退出】
  F / G / C / M   →  在当前模式下直接切换：控件打标 / 网格 / 九宫格 / 双屏
  按住 F1         →  屏幕中央弹出悬浮速查卡
  Enter           →  打标时提前确认当前位置并落位
  Esc / BackSpace →  在子模式/九宫格中逐级回退上一步；回到操盘态后再按 Esc 退出
""";
    }

    private void BtnOpenConfigDir_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", _configService.DataDir) { UseShellExecute = true });
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }
}
