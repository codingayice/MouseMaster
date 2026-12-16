namespace MouseMasterStudio.Models;

public static class ActionIds
{
    // Global Entries
    public const string EnterControl = "enter_control";
    public const string EnterUiHint = "enter_ui_hint";
    public const string EnterGrid = "enter_grid";
    public const string EnterRecursive = "enter_recursive";
    public const string EnterMonitor = "enter_monitor";
    public const string EnterScrollDirect = "enter_scroll_direct";

    // Control Mode
    public const string MoveUp = "move_up";
    public const string MoveDown = "move_down";
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string SlowModifier = "slow_modifier";
    public const string FastModifier = "fast_modifier";

    public const string LeftClick = "left_click";
    public const string RightClick = "right_click";
    public const string MiddleClick = "middle_click";
    public const string DoubleClick = "double_click";
    public const string DragToggle = "drag_toggle";

    public const string EnterScrollFromActive = "enter_scroll_from_active";
    public const string SwitchUiHint = "switch_ui_hint";
    public const string SwitchGrid = "switch_grid";
    public const string SwitchRecursive = "switch_recursive";
    public const string SwitchMonitor = "switch_monitor";
    public const string ExitActive = "exit_active";

    // Scroll
    public const string ScrollUp = "scroll_up";
    public const string ScrollDown = "scroll_down";
    public const string ScrollLeft = "scroll_left";
    public const string ScrollRight = "scroll_right";

    // Hint Common
    public const string HintConfirm = "hint_confirm";
    public const string HintBack = "hint_back";
}

public sealed class StudioConfig
{
    public string ProfileName { get; set; } = "默认方案";
    public string ScrollModeType { get; set; } = "ToggleMode"; // ToggleMode | DirectKeys

    public Dictionary<string, List<string>> Bindings { get; set; } = CreateDefaultBindings();

    public bool AutoExitOnLeftClick { get; set; } = false;
    public int RecursiveDepth { get; set; } = 3; // 2..5
    public string UiHintKeys { get; set; } = "q a s d f g h j k l";
    public string IndicatorColor { get; set; } = "#FF0000";
    public string WheelIndicatorColor { get; set; } = "#F59E0B";

    public int MouseInitialVelocity { get; set; } = 180;
    public int MouseMaxVelocity { get; set; } = 650;
    public int MouseAcceleration { get; set; } = 900;
    public int SlowVelocity { get; set; } = 140;
    public int FastVelocity { get; set; } = 1350;

    public int WheelInitialVelocity { get; set; } = 1000;
    public int WheelMaxVelocity { get; set; } = 2500;
    public int WheelAcceleration { get; set; } = 800;

    public string CustomPropertiesAppend { get; set; } = "";
    public bool ManualPropertiesOverride { get; set; } = false;

    // Legacy fields (for automatic migration from v1.0 config)
    public string? MovePreset { get; set; }
    public string? ScrollPreset { get; set; }
    public string? ScrollToggleKey { get; set; }
    public string? LeftClickKey { get; set; }
    public string? RightClickKey { get; set; }
    public string? MiddleClickKey { get; set; }
    public string? DragToggleKey { get; set; }
    public string? ScrollModeKey { get; set; }
    public string? UiHintModeKey { get; set; }
    public string? GridModeKey { get; set; }
    public string? RecursiveModeKey { get; set; }
    public string? MonitorModeKey { get; set; }

    public List<string> GetKeys(string actionId) =>
        Bindings.TryGetValue(actionId, out var list) ? list : [];

    public void EnsureAllActionsPresent()
    {
        var defaults = CreateDefaultBindings();
        foreach (var kv in defaults)
        {
            if (!Bindings.ContainsKey(kv.Key))
            {
                Bindings[kv.Key] = [.. kv.Value];
            }
        }
    }

    public static Dictionary<string, List<string>> CreateDefaultBindings() => new()
    {
        [ActionIds.EnterControl] = ["Ctrl+Shift+S"],
        [ActionIds.EnterUiHint] = ["Ctrl+Shift+Space"],
        [ActionIds.EnterGrid] = ["Ctrl+Shift+G"],
        [ActionIds.EnterRecursive] = ["Ctrl+Shift+C"],
        [ActionIds.EnterMonitor] = ["Ctrl+Shift+M"],
        [ActionIds.EnterScrollDirect] = [],

        [ActionIds.MoveUp] = ["W", "Up"],
        [ActionIds.MoveDown] = ["S", "Down"],
        [ActionIds.MoveLeft] = ["A", "Left"],
        [ActionIds.MoveRight] = ["D", "Right"],
        [ActionIds.SlowModifier] = ["Alt"],
        [ActionIds.FastModifier] = ["Shift"],

        [ActionIds.LeftClick] = ["Q"],
        [ActionIds.RightClick] = ["E"],
        [ActionIds.MiddleClick] = ["Z"],
        [ActionIds.DoubleClick] = [],
        [ActionIds.DragToggle] = ["V"],

        [ActionIds.EnterScrollFromActive] = ["Space"],
        [ActionIds.SwitchUiHint] = ["F"],
        [ActionIds.SwitchGrid] = ["G"],
        [ActionIds.SwitchRecursive] = ["C"],
        [ActionIds.SwitchMonitor] = ["M"],
        [ActionIds.ExitActive] = ["Esc"],

        [ActionIds.ScrollUp] = ["W", "Up"],
        [ActionIds.ScrollDown] = ["S", "Down"],
        [ActionIds.ScrollLeft] = ["A", "Left"],
        [ActionIds.ScrollRight] = ["D", "Right"],

        [ActionIds.HintConfirm] = ["Enter"],
        [ActionIds.HintBack] = ["Esc", "BackSpace"],
    };
}
