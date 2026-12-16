using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using MouseMasterStudio.Models;
using MouseMasterStudio.Services;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;

namespace MouseMasterStudio;

public partial class SettingsWindow : Window
{
    private sealed record ActionMeta(string Id, string Title, string Hint);
    private sealed record ActionGroupMeta(string GroupTitle, ActionMeta[] Items, bool OnlyWhenToggleMode = false);

    private static readonly ActionGroupMeta[] Groups =
    [
        new("全局入口（任意时候按下呼出）",
        [
            new(ActionIds.EnterControl, "进入操盘模式", "无遮挡启动，用移动键控鼠和点击"),
            new(ActionIds.EnterUiHint, "进入 UI 控件打标", "框选按钮与链接，敲字母飞过去"),
            new(ActionIds.EnterGrid, "进入全屏两级网格", "图片/视频进度条万能定位"),
            new(ActionIds.EnterRecursive, "进入 3×3 九宫格", "r t y / f g h / v b n 快速缩进"),
            new(ActionIds.EnterMonitor, "跨双屏瞬移光标", "在多个显示器之间直接甩鼠标"),
            new(ActionIds.EnterScrollDirect, "直接进入滚动模式", "可选：跳过操盘态直接开滚"),
        ]),
        new("操盘模式：移动与微调",
        [
            new(ActionIds.MoveUp, "光标上移", "向上移动鼠标指针"),
            new(ActionIds.MoveDown, "光标下移", "向下移动鼠标指针"),
            new(ActionIds.MoveLeft, "光标左移", "向左移动鼠标指针"),
            new(ActionIds.MoveRight, "光标右移", "向右移动鼠标指针"),
            new(ActionIds.SlowModifier, "按住慢速微调", "移动时按住此键大幅降速对准小按钮"),
            new(ActionIds.FastModifier, "按住快速移动", "移动时按住此键快速跨越大半个屏幕"),
        ]),
        new("操盘模式：点击与拖拽",
        [
            new(ActionIds.LeftClick, "左键点击", "单按点击左键（连按两下即双击）"),
            new(ActionIds.RightClick, "右键点击", "弹出鼠标右键菜单"),
            new(ActionIds.MiddleClick, "中键点击", "浏览器链接上可后台新标签打开"),
            new(ActionIds.DoubleClick, "一键双击", "可选：按一次直接触发左键双击"),
            new(ActionIds.DragToggle, "拖拽开关", "按一下抓起不放，移动后再按一下松手"),
        ]),
        new("操盘模式：切换与退出",
        [
            new(ActionIds.EnterScrollFromActive, "进入/退出滚动模式", "在操盘态按一下进入滚动模式，再按一下（或按 Esc）退出"),
            new(ActionIds.SwitchUiHint, "切到 UI 控件打标", "激活状态下直接切换"),
            new(ActionIds.SwitchGrid, "切到全屏网格", "激活状态下直接切换"),
            new(ActionIds.SwitchRecursive, "切到 3×3 九宫格", "激活状态下直接切换"),
            new(ActionIds.SwitchMonitor, "切到跨双屏瞬移", "激活状态下直接切换"),
            new(ActionIds.ExitActive, "退出激活模式", "退回正常打字状态"),
        ]),
        new("滚动模式：滚屏按键",
        [
            new(ActionIds.ScrollUp, "向上滚动", "页面向上滚轮"),
            new(ActionIds.ScrollDown, "向下滚动", "页面向下滚轮"),
            new(ActionIds.ScrollLeft, "向左滚动", "页面向左横向滚动"),
            new(ActionIds.ScrollRight, "向右滚动", "页面向右横向滚动"),
        ]),
        new("打标模式通用（F / G / C / M）",
        [
            new(ActionIds.HintConfirm, "提前确认落位", "打标未敲完时直接确认当前光标位置"),
            new(ActionIds.HintBack, "逐级回退上一步", "退回上一层格子或退回操盘态"),
        ])
    ];

    private readonly ConfigService _configService;
    private readonly EngineManager _engineManager;
    private readonly DispatcherTimer _bannerTimer;
    private StudioConfig _cfg;
    private bool _loadingUi;

    public event Action? ProfilesChanged;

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
        LoadAllToUi();
    }

    public void SelectTab(int index)
    {
        switch (index)
        {
            case 1: NavKeys.IsChecked = true; break;
            case 2: NavSpeed.IsChecked = true; break;
            case 3: NavAdvanced.IsChecked = true; break;
            case 4: NavCheatsheet.IsChecked = true; break;
            default: NavGeneral.IsChecked = true; break;
        }
    }

    public void ReloadActiveProfile()
    {
        _cfg = _configService.Load();
        LoadAllToUi();
    }

    private void LoadAllToUi()
    {
        _loadingUi = true;
        try
        {
            RefreshProfilesCombo();
            ChkStartup.IsChecked = _configService.IsStartupEnabled();
            ChkAutoExit.IsChecked = _cfg.AutoExitOnLeftClick;
            TxtConfigDir.Text = _configService.DataDir;

            SelectComboTag(CmbScrollModeType, _cfg.ScrollModeType);

            SldInitVel.Value = _cfg.MouseInitialVelocity;
            SldMaxVel.Value = _cfg.MouseMaxVelocity;
            SldSlowVel.Value = _cfg.SlowVelocity;
            SldFastVel.Value = _cfg.FastVelocity;
            SldAccel.Value = _cfg.MouseAcceleration;
            SldWheelMax.Value = _cfg.WheelMaxVelocity;

            LblInitVel.Text = _cfg.MouseInitialVelocity.ToString();
            LblMaxVel.Text = _cfg.MouseMaxVelocity.ToString();
            LblSlowVel.Text = _cfg.SlowVelocity.ToString();
            LblFastVel.Text = _cfg.FastVelocity.ToString();
            LblAccel.Text = _cfg.MouseAcceleration.ToString();
            LblWheelMax.Text = _cfg.WheelMaxVelocity.ToString();

            SelectComboTag(CmbRecDepth, _cfg.RecursiveDepth.ToString());
            SelectComboTag(CmbIndicatorColor, _cfg.IndicatorColor);

            TxtUiHintKeys.Text = _cfg.UiHintKeys;
            ChkManualOverride.IsChecked = _cfg.ManualPropertiesOverride;
            TxtCustomAppend.Text = _cfg.CustomPropertiesAppend;

            RebuildKeybindingCards();
            RefreshCheatsheet();
        }
        finally
        {
            _loadingUi = false;
        }
    }

    private void RefreshProfilesCombo()
    {
        var profiles = _configService.ListProfiles();
        CmbProfiles.ItemsSource = profiles;
        CmbProfiles.SelectedItem = profiles.FirstOrDefault(p => p.Id == _configService.ActiveProfileId) ?? profiles.FirstOrDefault();
        BtnDeleteProfile.IsEnabled = profiles.Count > 1;
    }

    private void RebuildKeybindingCards()
    {
        ActionGroupsPanel.Children.Clear();
        var conflicts = ConfigService.DetectConflicts(_cfg);

        if (conflicts.Count > 0)
        {
            ConflictBanner.Visibility = Visibility.Visible;
            TxtConflictSummary.Text = "检测到同模式下存在重复按键，请留意下方黄色标记行（也可保留由先匹配规则生效）。";
        }
        else
        {
            ConflictBanner.Visibility = Visibility.Collapsed;
        }

        foreach (var group in Groups)
        {
            var header = new TextBlock
            {
                Text = group.GroupTitle,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(2, 10, 0, 6)
            };
            ActionGroupsPanel.Children.Add(header);

            var card = new Border
            {
                Style = (Style)FindResource("Win11Card"),
                Padding = new Thickness(16, 8, 16, 8)
            };
            var stack = new StackPanel();

            var visibleItems = group.Items.Where(item =>
                !(item.Id == ActionIds.EnterScrollFromActive && _cfg.ScrollModeType != "ToggleMode")
            ).ToList();

            for (int i = 0; i < visibleItems.Count; i++)
            {
                var item = visibleItems[i];
                var row = BuildActionRow(item, conflicts);
                stack.Children.Add(row);

                if (i < visibleItems.Count - 1)
                {
                    stack.Children.Add(new Separator
                    {
                        Margin = new Thickness(0, 6, 0, 6),
                        Opacity = 0.35
                    });
                }
            }

            card.Child = stack;
            ActionGroupsPanel.Children.Add(card);
        }
    }

    private UIElement BuildActionRow(ActionMeta meta, Dictionary<string, List<string>> conflicts)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        left.Children.Add(new TextBlock { Text = meta.Title, FontSize = 13.5, FontWeight = FontWeights.Medium });
        left.Children.Add(new TextBlock
        {
            Text = meta.Hint,
            FontSize = 11.5,
            Opacity = 0.72,
            Margin = new Thickness(0, 2, 0, 0)
        });

        if (conflicts.TryGetValue(meta.Id, out var cList) && cList.Count > 0)
        {
            left.Children.Add(new TextBlock
            {
                Text = "冲突：" + string.Join("、", cList.Distinct()),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(217, 119, 6)),
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
        }

        var right = new WrapPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = WpfHorizontalAlignment.Right
        };

        var keys = _cfg.GetKeys(meta.Id);
        for (int idx = 0; idx < keys.Count; idx++)
        {
            int capturedIdx = idx;
            string keyStr = keys[idx];
            var pill = new System.Windows.Controls.Button
            {
                Content = KeySyntax.ToUiLabel(keyStr),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(4, 2, 0, 2),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                ToolTip = "点击修改或清空此快捷键"
            };
            pill.Click += (_, _) => EditBindingAt(meta, capturedIdx);
            right.Children.Add(pill);
        }

        var addBtn = new System.Windows.Controls.Button
        {
            Content = keys.Count == 0 ? "+ 录入按键" : "+",
            Padding = new Thickness(keys.Count == 0 ? 10 : 8, 4, keys.Count == 0 ? 10 : 8, 4),
            Margin = new Thickness(6, 2, 0, 2),
            FontSize = 12,
            Opacity = keys.Count == 0 ? 0.75 : 0.9,
            ToolTip = "添加备选快捷键"
        };
        addBtn.Click += (_, _) => AddBinding(meta);
        right.Children.Add(addBtn);

        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private void EditBindingAt(ActionMeta meta, int index)
    {
        var dlg = new KeyCaptureDialog(meta.Title, showClearButton: true) { Owner = this };
        if (dlg.ShowDialog() != true) return;

        var list = _cfg.Bindings[meta.Id];
        if (dlg.IsCleared)
        {
            if (index >= 0 && index < list.Count) list.RemoveAt(index);
        }
        else if (!string.IsNullOrEmpty(dlg.CapturedBinding))
        {
            if (index >= 0 && index < list.Count) list[index] = dlg.CapturedBinding;
        }
        RebuildKeybindingCards();
    }

    private void AddBinding(ActionMeta meta)
    {
        var dlg = new KeyCaptureDialog(meta.Title, showClearButton: false) { Owner = this };
        if (dlg.ShowDialog() != true || string.IsNullOrEmpty(dlg.CapturedBinding)) return;

        var list = _cfg.Bindings[meta.Id];
        if (!list.Contains(dlg.CapturedBinding, StringComparer.OrdinalIgnoreCase))
        {
            list.Add(dlg.CapturedBinding);
        }
        RebuildKeybindingCards();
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
        PageAdvanced.Visibility = NavAdvanced.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageCheatsheet.Visibility = NavCheatsheet.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        BottomActionBar.Visibility = NavCheatsheet.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CmbProfiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || CmbProfiles.SelectedItem is not ProfileSummary sel) return;
        if (sel.Id == _configService.ActiveProfileId) return;

        _configService.SwitchProfile(sel.Id);
        _cfg = _configService.Load();
        LoadAllToUi();
        _ = _engineManager.RestartAsync();
        ProfilesChanged?.Invoke();
        ShowSuccessBanner($"已切换到方案「{sel.Name}」并生效");
    }

    private void BtnNewProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ProfileNameDialog("新建配置方案", "新方案") { Owner = this };
        if (dlg.ShowDialog() != true) return;
        _configService.CreateProfile(dlg.ResultName);
        _cfg = _configService.Load();
        LoadAllToUi();
        _ = _engineManager.RestartAsync();
        ProfilesChanged?.Invoke();
        ShowSuccessBanner($"已创建并启用「{dlg.ResultName}」");
    }

    private void BtnDuplicateProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ProfileNameDialog("复制当前方案为", $"{_cfg.ProfileName} - 副本") { Owner = this };
        if (dlg.ShowDialog() != true) return;
        _configService.CreateProfile(dlg.ResultName, _cfg);
        _cfg = _configService.Load();
        LoadAllToUi();
        _ = _engineManager.RestartAsync();
        ProfilesChanged?.Invoke();
        ShowSuccessBanner($"已复制创建「{dlg.ResultName}」");
    }

    private void BtnRenameProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ProfileNameDialog("重命名当前方案", _cfg.ProfileName) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        _cfg.ProfileName = dlg.ResultName;
        _configService.Save(_cfg);
        RefreshProfilesCombo();
        ProfilesChanged?.Invoke();
        ShowSuccessBanner($"已重命名为「{dlg.ResultName}」");
    }

    private void BtnDeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        _configService.DeleteProfile(_configService.ActiveProfileId);
        _cfg = _configService.Load();
        LoadAllToUi();
        _ = _engineManager.RestartAsync();
        ProfilesChanged?.Invoke();
        ShowSuccessBanner("已删除原方案并切换");
    }

    private void BtnImportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "MouseMaster 方案 (*.json)|*.json" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _configService.ImportProfile(dlg.FileName);
            _cfg = _configService.Load();
            LoadAllToUi();
            _ = _engineManager.RestartAsync();
            ProfilesChanged?.Invoke();
            ShowSuccessBanner($"已导入并切换至「{_cfg.ProfileName}」");
        }
        catch (Exception ex)
        {
            ShowSuccessBanner($"导入失败：{ex.Message}");
        }
    }

    private void BtnExportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "MouseMaster 方案 (*.json)|*.json",
            FileName = $"{_cfg.ProfileName}.json"
        };
        if (dlg.ShowDialog(this) != true) return;
        _configService.ExportProfile(_configService.ActiveProfileId, dlg.FileName);
        ShowSuccessBanner("方案已导出保存");
    }

    private void CmbScrollModeType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || ActionGroupsPanel == null) return;
        _cfg.ScrollModeType = (CmbScrollModeType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ToggleMode";
        RebuildKeybindingCards();
    }

    private void ChkStartup_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        _configService.SetStartupEnabled(ChkStartup.IsChecked == true);
        ShowSuccessBanner(ChkStartup.IsChecked == true ? "已开启开机自动启动" : "已关闭开机自动启动");
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _loadingUi || LblInitVel == null || LblMaxVel == null || LblSlowVel == null ||
            LblFastVel == null || LblAccel == null || LblWheelMax == null) return;
        LblInitVel.Text = ((int)SldInitVel.Value).ToString();
        LblMaxVel.Text = ((int)SldMaxVel.Value).ToString();
        LblSlowVel.Text = ((int)SldSlowVel.Value).ToString();
        LblFastVel.Text = ((int)SldFastVel.Value).ToString();
        LblAccel.Text = ((int)SldAccel.Value).ToString();
        LblWheelMax.Text = ((int)SldWheelMax.Value).ToString();
    }

    private void BtnSaveApply_Click(object sender, RoutedEventArgs e)
    {
        _cfg.AutoExitOnLeftClick = ChkAutoExit.IsChecked == true;
        _cfg.ScrollModeType = (CmbScrollModeType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ToggleMode";

        _cfg.MouseInitialVelocity = (int)SldInitVel.Value;
        _cfg.MouseMaxVelocity = (int)SldMaxVel.Value;
        _cfg.SlowVelocity = (int)SldSlowVel.Value;
        _cfg.FastVelocity = (int)SldFastVel.Value;
        _cfg.MouseAcceleration = (int)SldAccel.Value;
        _cfg.WheelMaxVelocity = (int)SldWheelMax.Value;

        if (int.TryParse((CmbRecDepth.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int depth))
        {
            _cfg.RecursiveDepth = depth;
        }
        _cfg.IndicatorColor = (CmbIndicatorColor.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "#FF0000";
        _cfg.UiHintKeys = string.IsNullOrWhiteSpace(TxtUiHintKeys.Text) ? "q a s d f g h j k l" : TxtUiHintKeys.Text.Trim();
        _cfg.ManualPropertiesOverride = ChkManualOverride.IsChecked == true;
        _cfg.CustomPropertiesAppend = TxtCustomAppend.Text;

        _configService.Save(_cfg);
        RefreshCheatsheet();
        _ = _engineManager.RestartAsync();

        ShowSuccessBanner(_cfg.ManualPropertiesOverride
            ? "已重启应用你本地手写的 properties 配置"
            : $"方案「{_cfg.ProfileName}」已保存并立即生效");
    }

    private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        string name = _cfg.ProfileName;
        _cfg = new StudioConfig { ProfileName = name };
        _configService.Save(_cfg);
        LoadAllToUi();
        _ = _engineManager.RestartAsync();

        ShowSuccessBanner($"方案「{name}」已恢复默认设置并生效");
    }

    private void RefreshCheatsheet()
    {
        string F(string aid) => _cfg.GetKeys(aid).Count == 0
            ? "（未绑定）"
            : string.Join(" / ", _cfg.GetKeys(aid).Select(KeySyntax.ToUiLabel));

        string scrollLine = _cfg.ScrollModeType == "ToggleMode"
            ? $"按 {F(ActionIds.EnterScrollFromActive)} 进入滚动模式，再用 {F(ActionIds.ScrollUp)} / {F(ActionIds.ScrollLeft)} / {F(ActionIds.ScrollDown)} / {F(ActionIds.ScrollRight)} 滚屏；再按 {F(ActionIds.EnterScrollFromActive)} 或 {F(ActionIds.HintBack)} 退出"
            : $"操盘态直接按 {F(ActionIds.ScrollUp)} / {F(ActionIds.ScrollLeft)} / {F(ActionIds.ScrollDown)} / {F(ActionIds.ScrollRight)} 滚屏";

        TxtCheatsheet.Text =
$"""
当前方案：{_cfg.ProfileName}

【一、全局入口（随时按）】
  进入操盘模式   ：{F(ActionIds.EnterControl)}
  UI 控件打标    ：{F(ActionIds.EnterUiHint)}
  全屏两级网格   ：{F(ActionIds.EnterGrid)}
  {_cfg.RecursiveDepth}×3 递归九宫格：{F(ActionIds.EnterRecursive)}
  跨双屏瞬移     ：{F(ActionIds.EnterMonitor)}
  直达滚动模式   ：{F(ActionIds.EnterScrollDirect)}

【二、操盘模式（激活后）】
  上下左右移动   ：{F(ActionIds.MoveUp)} / {F(ActionIds.MoveDown)} / {F(ActionIds.MoveLeft)} / {F(ActionIds.MoveRight)}
  慢速 / 快速键  ：{F(ActionIds.SlowModifier)}（慢速 {_cfg.SlowVelocity}） ｜ {F(ActionIds.FastModifier)}（快速 {_cfg.FastVelocity}）
  左 / 右 / 中键 ：{F(ActionIds.LeftClick)} / {F(ActionIds.RightClick)} / {F(ActionIds.MiddleClick)}
  双击 / 拖拽    ：{F(ActionIds.DoubleClick)} / {F(ActionIds.DragToggle)}
  滚轮方式       ：{scrollLine}
  单键切换模式   ：{F(ActionIds.SwitchUiHint)} / {F(ActionIds.SwitchGrid)} / {F(ActionIds.SwitchRecursive)} / {F(ActionIds.SwitchMonitor)}
  退出激活模式   ：{F(ActionIds.ExitActive)}

【三、打标模式通用（F / G / C / M）】
  提前确认落位   ：{F(ActionIds.HintConfirm)}
  逐级回退上一步 ：{F(ActionIds.HintBack)}
  按住 F1        ：屏幕中央弹出悬浮速查卡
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
