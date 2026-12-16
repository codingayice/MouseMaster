using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using MouseMasterStudio.Models;

namespace MouseMasterStudio.Services;

public sealed record ProfileSummary(string Id, string Name, string FilePath);

public sealed class AppState
{
    public string ActiveProfileId { get; set; } = "default";
}

public sealed class ConfigService
{
    private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRegName = "MouseMaster";

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public string DataDir { get; }
    public string ProfilesDir => Path.Combine(DataDir, "profiles");
    public string AppStatePath => Path.Combine(DataDir, "app-state.json");
    public string LegacyConfigJsonPath => Path.Combine(DataDir, "studio-config.json");
    public string PropertiesPath => Path.Combine(DataDir, "mousemaster.properties");

    public string ActiveProfileId { get; private set; } = "default";

    public ConfigService()
    {
        DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MouseMaster"
        );
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(ProfilesDir);
        InitializeProfiles();
    }

    private void InitializeProfiles()
    {
        if (File.Exists(AppStatePath))
        {
            try
            {
                var st = JsonSerializer.Deserialize<AppState>(File.ReadAllText(AppStatePath, Encoding.UTF8));
                if (!string.IsNullOrWhiteSpace(st?.ActiveProfileId))
                {
                    ActiveProfileId = st.ActiveProfileId;
                }
            }
            catch { }
        }

        string activePath = GetProfilePath(ActiveProfileId);
        if (File.Exists(activePath)) return;

        var existing = Directory.GetFiles(ProfilesDir, "*.json");
        if (existing.Length > 0)
        {
            ActiveProfileId = Path.GetFileNameWithoutExtension(existing[0]);
            SaveAppState();
            return;
        }

        StudioConfig initial = new();
        if (File.Exists(LegacyConfigJsonPath))
        {
            try
            {
                var legacy = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(LegacyConfigJsonPath, Encoding.UTF8));
                if (legacy != null)
                {
                    initial = MigrateLegacyIfNeeded(legacy);
                }
            }
            catch { }
        }

        ActiveProfileId = "default";
        SaveProfile(ActiveProfileId, initial);
        SaveAppState();
    }

    private static StudioConfig MigrateLegacyIfNeeded(StudioConfig c)
    {
        if (c.Bindings != null && c.Bindings.Count > 0 && c.MovePreset == null && c.LeftClickKey == null)
        {
            c.EnsureAllActionsPresent();
            return c;
        }

        // Convert legacy v1.0 flat properties if present
        var b = StudioConfig.CreateDefaultBindings();

        if (c.MovePreset == "ArrowsOnly")
        {
            b[ActionIds.MoveUp] = ["Up"];
            b[ActionIds.MoveDown] = ["Down"];
            b[ActionIds.MoveLeft] = ["Left"];
            b[ActionIds.MoveRight] = ["Right"];
            b[ActionIds.ScrollUp] = ["Up"];
            b[ActionIds.ScrollDown] = ["Down"];
            b[ActionIds.ScrollLeft] = ["Left"];
            b[ActionIds.ScrollRight] = ["Right"];
        }
        else if (c.MovePreset == "IJKL")
        {
            b[ActionIds.MoveUp] = ["I", "Up"];
            b[ActionIds.MoveDown] = ["K", "Down"];
            b[ActionIds.MoveLeft] = ["J", "Left"];
            b[ActionIds.MoveRight] = ["L", "Right"];
        }

        if (!string.IsNullOrWhiteSpace(c.LeftClickKey)) b[ActionIds.LeftClick] = [KeySyntax.NormalizeDisplayString(c.LeftClickKey)];
        if (!string.IsNullOrWhiteSpace(c.RightClickKey)) b[ActionIds.RightClick] = [KeySyntax.NormalizeDisplayString(c.RightClickKey)];
        if (!string.IsNullOrWhiteSpace(c.MiddleClickKey)) b[ActionIds.MiddleClick] = [KeySyntax.NormalizeDisplayString(c.MiddleClickKey)];
        if (!string.IsNullOrWhiteSpace(c.DragToggleKey)) b[ActionIds.DragToggle] = [KeySyntax.NormalizeDisplayString(c.DragToggleKey)];
        if (!string.IsNullOrWhiteSpace(c.ScrollToggleKey)) b[ActionIds.EnterScrollFromActive] = [KeySyntax.NormalizeDisplayString(c.ScrollToggleKey)];

        if (!string.IsNullOrWhiteSpace(c.ScrollModeKey)) b[ActionIds.EnterControl] = [$"Ctrl+Shift+{KeySyntax.NormalizeDisplayString(c.ScrollModeKey)}"];
        if (!string.IsNullOrWhiteSpace(c.UiHintModeKey)) b[ActionIds.EnterUiHint] = [$"Ctrl+Shift+{KeySyntax.NormalizeDisplayString(c.UiHintModeKey)}"];
        if (!string.IsNullOrWhiteSpace(c.GridModeKey)) b[ActionIds.EnterGrid] = [$"Ctrl+Shift+{KeySyntax.NormalizeDisplayString(c.GridModeKey)}"];
        if (!string.IsNullOrWhiteSpace(c.RecursiveModeKey)) b[ActionIds.EnterRecursive] = [$"Ctrl+Shift+{KeySyntax.NormalizeDisplayString(c.RecursiveModeKey)}"];
        if (!string.IsNullOrWhiteSpace(c.MonitorModeKey)) b[ActionIds.EnterMonitor] = [$"Ctrl+Shift+{KeySyntax.NormalizeDisplayString(c.MonitorModeKey)}"];

        c.ScrollModeType = c.ScrollPreset == "KJHL" ? "DirectKeys" : "ToggleMode";
        if (c.ScrollModeType == "DirectKeys")
        {
            b[ActionIds.ScrollUp] = ["K"];
            b[ActionIds.ScrollDown] = ["J"];
            b[ActionIds.ScrollLeft] = ["H"];
            b[ActionIds.ScrollRight] = ["L"];
        }

        c.Bindings = b;
        c.MovePreset = null;
        c.ScrollPreset = null;
        c.ScrollToggleKey = null;
        c.LeftClickKey = null;
        c.RightClickKey = null;
        c.MiddleClickKey = null;
        c.DragToggleKey = null;
        c.ScrollModeKey = null;
        c.UiHintModeKey = null;
        c.GridModeKey = null;
        c.RecursiveModeKey = null;
        c.MonitorModeKey = null;
        c.EnsureAllActionsPresent();
        return c;
    }

    private string GetProfilePath(string id) => Path.Combine(ProfilesDir, $"{id}.json");

    private void SaveAppState()
    {
        File.WriteAllText(AppStatePath, JsonSerializer.Serialize(new AppState { ActiveProfileId = ActiveProfileId }, JsonOpts), Encoding.UTF8);
    }

    public List<ProfileSummary> ListProfiles()
    {
        var list = new List<ProfileSummary>();
        foreach (var file in Directory.GetFiles(ProfilesDir, "*.json").OrderBy(f => f))
        {
            string id = Path.GetFileNameWithoutExtension(file);
            string name = id;
            try
            {
                var cfg = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(file, Encoding.UTF8));
                if (!string.IsNullOrWhiteSpace(cfg?.ProfileName)) name = cfg.ProfileName;
            }
            catch { }
            list.Add(new ProfileSummary(id, name, file));
        }
        return list;
    }

    public StudioConfig Load() => LoadProfile(ActiveProfileId);

    public StudioConfig LoadProfile(string id)
    {
        string path = GetProfilePath(id);
        if (File.Exists(path))
        {
            try
            {
                var cfg = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(path, Encoding.UTF8));
                if (cfg != null)
                {
                    cfg = MigrateLegacyIfNeeded(cfg);
                    return cfg;
                }
            }
            catch { }
        }
        var fresh = new StudioConfig();
        SaveProfile(id, fresh);
        return fresh;
    }

    public void Save(StudioConfig cfg) => SaveProfile(ActiveProfileId, cfg);

    public void SaveProfile(string id, StudioConfig cfg)
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(ProfilesDir);
        cfg.EnsureAllActionsPresent();
        File.WriteAllText(GetProfilePath(id), JsonSerializer.Serialize(cfg, JsonOpts), Encoding.UTF8);
        if (id == ActiveProfileId && !cfg.ManualPropertiesOverride)
        {
            File.WriteAllText(PropertiesPath, BuildProperties(cfg), new UTF8Encoding(false));
        }
    }

    public void SwitchProfile(string id)
    {
        if (!File.Exists(GetProfilePath(id))) return;
        ActiveProfileId = id;
        SaveAppState();
        var cfg = LoadProfile(id);
        if (!cfg.ManualPropertiesOverride)
        {
            File.WriteAllText(PropertiesPath, BuildProperties(cfg), new UTF8Encoding(false));
        }
    }

    public string CreateProfile(string name, StudioConfig? cloneFrom = null)
    {
        string id = MakeSafeId(name);
        var cfg = cloneFrom != null
            ? JsonSerializer.Deserialize<StudioConfig>(JsonSerializer.Serialize(cloneFrom))!
            : new StudioConfig();
        cfg.ProfileName = name.Trim();
        ActiveProfileId = id;
        SaveProfile(id, cfg);
        SaveAppState();
        return id;
    }

    public void DeleteProfile(string id)
    {
        var profiles = ListProfiles();
        if (profiles.Count <= 1) return;
        string path = GetProfilePath(id);
        if (File.Exists(path)) File.Delete(path);
        if (ActiveProfileId == id)
        {
            var next = ListProfiles().First();
            SwitchProfile(next.Id);
        }
    }

    public string ImportProfile(string sourceJsonPath)
    {
        var cfg = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(sourceJsonPath, Encoding.UTF8))
            ?? throw new InvalidOperationException("配置文件格式无效。");
        cfg = MigrateLegacyIfNeeded(cfg);
        string baseName = string.IsNullOrWhiteSpace(cfg.ProfileName)
            ? Path.GetFileNameWithoutExtension(sourceJsonPath)
            : cfg.ProfileName;
        return CreateProfile(baseName, cfg);
    }

    public void ExportProfile(string id, string destPath)
    {
        var cfg = LoadProfile(id);
        File.WriteAllText(destPath, JsonSerializer.Serialize(cfg, JsonOpts), Encoding.UTF8);
    }

    private string MakeSafeId(string name)
    {
        var clean = new string(name.Trim().Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray()).ToLowerInvariant();
        if (string.IsNullOrEmpty(clean)) clean = "profile";
        string candidate = clean;
        int n = 2;
        while (File.Exists(GetProfilePath(candidate)))
        {
            candidate = $"{clean}_{n++}";
        }
        return candidate;
    }

    public bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegPath, false);
        return key?.GetValue(AppRegName) is string s && !string.IsNullOrWhiteSpace(s);
    }

    public void SetStartupEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true)
            ?? Registry.CurrentUser.CreateSubKey(RunRegPath, true);
        if (enabled)
        {
            var exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MouseMaster.exe");
            key.SetValue(AppRegName, $"\"{exePath}\" --minimized");
        }
        else
        {
            key.DeleteValue(AppRegName, false);
        }
    }

    public static readonly Dictionary<string, string> ActionLabels = new()
    {
        [ActionIds.EnterControl] = "进入操盘模式",
        [ActionIds.EnterUiHint] = "进入 UI 控件打标",
        [ActionIds.EnterGrid] = "进入全屏网格",
        [ActionIds.EnterRecursive] = "进入递归九宫格",
        [ActionIds.EnterMonitor] = "跨多屏瞬移",
        [ActionIds.EnterScrollDirect] = "直接进入滚动模式",
        [ActionIds.MoveUp] = "光标上移",
        [ActionIds.MoveDown] = "光标下移",
        [ActionIds.MoveLeft] = "光标左移",
        [ActionIds.MoveRight] = "光标右移",
        [ActionIds.SlowModifier] = "按住慢速微调",
        [ActionIds.FastModifier] = "按住快速移动",
        [ActionIds.LeftClick] = "左键点击",
        [ActionIds.RightClick] = "右键点击",
        [ActionIds.MiddleClick] = "中键点击",
        [ActionIds.DoubleClick] = "一键双击",
        [ActionIds.DragToggle] = "拖拽开关",
        [ActionIds.EnterScrollFromActive] = "进入滚动模式",
        [ActionIds.SwitchUiHint] = "切到 UI 控件打标",
        [ActionIds.SwitchGrid] = "切到全屏网格",
        [ActionIds.SwitchRecursive] = "切到递归九宫格",
        [ActionIds.SwitchMonitor] = "切到跨多屏瞬移",
        [ActionIds.ExitActive] = "退出激活模式",
        [ActionIds.ScrollUp] = "向上滚动",
        [ActionIds.ScrollDown] = "向下滚动",
        [ActionIds.ScrollLeft] = "向左滚动",
        [ActionIds.ScrollRight] = "向右滚动",
        [ActionIds.HintConfirm] = "打标确认落位",
        [ActionIds.HintBack] = "打标回退上一步",
    };

    public static Dictionary<string, List<string>> DetectConflicts(StudioConfig c)
    {
        var result = new Dictionary<string, List<string>>();

        void CheckScope(IEnumerable<string> actionIds)
        {
            var byKey = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var aid in actionIds)
            {
                foreach (var k in c.GetKeys(aid))
                {
                    var norm = KeySyntax.NormalizeDisplayString(k);
                    if (!byKey.TryGetValue(norm, out var list))
                    {
                        list = [];
                        byKey[norm] = list;
                    }
                    if (!list.Contains(aid)) list.Add(aid);
                }
            }

            foreach (var kv in byKey.Where(x => x.Value.Count > 1))
            {
                foreach (var aid in kv.Value)
                {
                    var others = kv.Value
                        .Where(o => o != aid)
                        .Select(o => $"{ActionLabels.GetValueOrDefault(o, o)} ({KeySyntax.ToUiLabel(kv.Key)})");
                    if (!result.TryGetValue(aid, out var msgs))
                    {
                        msgs = [];
                        result[aid] = msgs;
                    }
                    msgs.AddRange(others);
                }
            }
        }

        CheckScope([
            ActionIds.EnterControl, ActionIds.EnterUiHint, ActionIds.EnterGrid,
            ActionIds.EnterRecursive, ActionIds.EnterMonitor, ActionIds.EnterScrollDirect
        ]);

        var controlIds = new List<string>
        {
            ActionIds.MoveUp, ActionIds.MoveDown, ActionIds.MoveLeft, ActionIds.MoveRight,
            ActionIds.SlowModifier, ActionIds.FastModifier,
            ActionIds.LeftClick, ActionIds.RightClick, ActionIds.MiddleClick, ActionIds.DoubleClick,
            ActionIds.DragToggle, ActionIds.SwitchUiHint, ActionIds.SwitchGrid,
            ActionIds.SwitchRecursive, ActionIds.SwitchMonitor, ActionIds.ExitActive
        };
        if (c.ScrollModeType == "ToggleMode")
        {
            controlIds.Add(ActionIds.EnterScrollFromActive);
        }
        else
        {
            controlIds.AddRange([ActionIds.ScrollUp, ActionIds.ScrollDown, ActionIds.ScrollLeft, ActionIds.ScrollRight]);
        }
        CheckScope(controlIds);

        if (c.ScrollModeType == "ToggleMode")
        {
            CheckScope([
                ActionIds.ScrollUp, ActionIds.ScrollDown, ActionIds.ScrollLeft, ActionIds.ScrollRight,
                ActionIds.LeftClick, ActionIds.RightClick, ActionIds.MiddleClick, ActionIds.DoubleClick,
                ActionIds.SwitchUiHint, ActionIds.SwitchGrid, ActionIds.SwitchRecursive, ActionIds.SwitchMonitor,
                ActionIds.HintBack
            ]);
        }

        CheckScope([ActionIds.HintConfirm, ActionIds.HintBack]);
        return result;
    }

    public static string BuildProperties(StudioConfig c)
    {
        c.EnsureAllActionsPresent();
        bool isToggleWheel = c.ScrollModeType == "ToggleMode";

        string enterControl = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterControl));
        string enterUiHint = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterUiHint));
        string enterGrid = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterGrid));
        string enterRec = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterRecursive));
        string enterMon = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterMonitor));
        string enterScrollDir = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterScrollDirect));

        // Modifiers permitted on bare move/scroll keys (so slow/fast hold keys work!)
        string[] forbiddenOnBare = ["leftctrl"];

        string mUpStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.MoveUp), forbiddenOnBare);
        string mDownStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.MoveDown), forbiddenOnBare);
        string mLeftStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.MoveLeft), forbiddenOnBare);
        string mRightStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.MoveRight), forbiddenOnBare);
        string mUpStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.MoveUp));
        string mDownStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.MoveDown));
        string mLeftStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.MoveLeft));
        string mRightStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.MoveRight));

        string sUpStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.ScrollUp), forbiddenOnBare);
        string sDownStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.ScrollDown), forbiddenOnBare);
        string sLeftStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.ScrollLeft), forbiddenOnBare);
        string sRightStart = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.ScrollRight), forbiddenOnBare);
        string sUpStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.ScrollUp));
        string sDownStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.ScrollDown));
        string sLeftStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.ScrollLeft));
        string sRightStop = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.ScrollRight));

        string[] actionForbidden = ["leftctrl", "leftshift"];
        string leftClickPress = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.LeftClick), actionForbidden);
        string leftClickRelease = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.LeftClick));
        string rightClickPress = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.RightClick), actionForbidden);
        string rightClickRelease = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.RightClick));
        string midClickPress = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.MiddleClick), actionForbidden);
        string midClickRelease = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.MiddleClick));
        string dblClickCombo = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.DoubleClick), actionForbidden);

        string dragDown = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.DragToggle), actionForbidden);
        string dragUp = KeySyntax.BuildReleaseOrList(c.GetKeys(ActionIds.DragToggle));

        string toScrollFromActive = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.EnterScrollFromActive), actionForbidden);
        string toScrollTap = KeySyntax.BuildTapOrList(c.GetKeys(ActionIds.EnterScrollFromActive), actionForbidden);
        string enterScrollDirTap = KeySyntax.BuildTapOrList(c.GetKeys(ActionIds.EnterScrollDirect));
        string swUi = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.SwitchUiHint), actionForbidden);
        string swGrid = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.SwitchGrid), actionForbidden);
        string swRec = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.SwitchRecursive), actionForbidden);
        string swMon = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.SwitchMonitor), actionForbidden);

        string exitActive = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.ExitActive));
        string hintConfirm = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.HintConfirm), actionForbidden);
        string hintBack = KeySyntax.BuildComboOrList(c.GetKeys(ActionIds.HintBack));

        string maxVelExpr = c.MouseMaxVelocity.ToString();
        var slowKeys = c.GetKeys(ActionIds.SlowModifier).Select(KeySyntax.ToConditionHeld).Where(s => !string.IsNullOrEmpty(s)).ToList();
        var fastKeys = c.GetKeys(ActionIds.FastModifier).Select(KeySyntax.ToConditionHeld).Where(s => !string.IsNullOrEmpty(s)).ToList();
        if (slowKeys.Count > 0) maxVelExpr += $" | {string.Join(" | ", slowKeys)} -> {c.SlowVelocity}";
        if (fastKeys.Count > 0) maxVelExpr += $" | {string.Join(" | ", fastKeys)} -> {c.FastVelocity}";

        string uiHintKeys = string.IsNullOrWhiteSpace(c.UiHintKeys) ? "q a s d f g h j k l" : c.UiHintKeys.Trim();
        int recDepth = Math.Clamp(c.RecursiveDepth, 2, 5);

        string afterHintIdle = c.AutoExitOnLeftClick && leftClickRelease != "none"
            ? $"{exitActive} | {leftClickRelease}"
            : exitActive;

        string scrollModeIdle = c.AutoExitOnLeftClick && leftClickRelease != "none"
            ? $"{exitActive} | {leftClickRelease}"
            : exitActive;

        string FmtCheatsheet(string aid) =>
            c.GetKeys(aid).Count == 0 ? "-" : string.Join(" / ", c.GetKeys(aid).Select(KeySyntax.ToUiLabel));

        var sb = new StringBuilder();
        sb.AppendLine($"# Generated by MouseMaster (Profile: {c.ProfileName})");
        sb.AppendLine($@"
key-alias.uihintkey.us-qwerty={uiHintKeys}
key-alias.hintkey.us-qwerty=q w e r t a s d f g z x c v b y u i o p h j k l ; n m , . /
key-alias.extendedhintkey.us-qwerty=1 2 3 4 5 6 7 8 9 0 q w e r t y u i o p a s d f g h j k l ; z x c v b n m , . /
key-alias.hint2key.us-qwerty=q w e r u i o p a s d f j k l ; z x c v m , . /
key-alias.recursivehintkey.us-qwerty=r t y f g h v b n
key-alias.monitorkey.us-qwerty=a s d f g h j k l

screen-alias.largescreen= \
    3440x1440-100% \
    3840x1600-100% \
    3840x2160-100% \
    5120x1440-100% \
    6016x3384-200%
screen-alias.mediumscreen= \
    2560x1440-100% \
    2560x1600-100% \
    3840x2160-150% \
    4480x2520-200% \
    5120x2880-200%
screen-alias.smallscreen= \
    1366x768-100% \
    1920x1080-125% \
    1920x1080-150% \
    2880x1800-200% \
    2940x1912-200% \
    3024x1964-200% \
    3840x2160-300%

key-alias.mousefollowshintkey.us-qwerty=`
key-alias.leftclickkey.us-qwerty=l
key-alias.rightclickkey.us-qwerty=r
key-alias.middleclickkey.us-qwerty=m
key-alias.mousedownkey.us-qwerty=i
key-alias.mouseupkey.us-qwerty=u
key-alias.cheatsheet.us-qwerty=f1

idle-mode.push-mode-to-history-stack=true");
        if (enterControl != "none") sb.AppendLine($"idle-mode.to.scroll-mode={enterControl}");
        if (enterUiHint != "none") sb.AppendLine($"idle-mode.to.ui-hint-mode={enterUiHint}");
        if (enterGrid != "none") sb.AppendLine($"idle-mode.to.hint1-mode={enterGrid}");
        if (enterRec != "none") sb.AppendLine($"idle-mode.to.recursive-hint1-mode={enterRec}");
        if (enterMon != "none") sb.AppendLine($"idle-mode.to.monitor-mode={enterMon}");
        if (enterScrollDir != "none") sb.AppendLine($"idle-mode.to.wheel-mode={enterScrollDirTap}");

        if (scrollModeIdle != "none")
        {
            sb.AppendLine($"scroll-mode.to.idle-mode={scrollModeIdle}");
        }

        sb.AppendLine($@"
_base-mode.mouse.initial-velocity={c.MouseInitialVelocity}
_base-mode.mouse.max-velocity={maxVelExpr}
_base-mode.mouse.acceleration={c.MouseAcceleration}
_base-mode.start-move.up=+uparrow
_base-mode.start-move.down=+downarrow
_base-mode.start-move.left=+leftarrow
_base-mode.start-move.right=+rightarrow
_base-mode.stop-move.up=-uparrow
_base-mode.stop-move.down=-downarrow
_base-mode.stop-move.left=-leftarrow
_base-mode.stop-move.right=-rightarrow

_base-mode.noop.eatleftshift=+leftshift
_base-mode.press.left=_{{leftshift}} +leftclickkey | _{{leftshift}} +mousedownkey
_base-mode.release.left=_{{leftshift}} -leftclickkey | _{{leftshift}} +mouseupkey
_base-mode.press.right=_{{leftshift}} +rightclickkey
_base-mode.release.right=_{{leftshift}} -rightclickkey
_base-mode.press.middle=^{{leftctrl}} _{{leftshift}} +middleclickkey
_base-mode.release.middle=_{{leftshift}} -middleclickkey

_base-mode.indicator.enabled=true
click-burst-animation.duration-millis=500
click-burst-animation.overlap=true
click-rest-animation.duration-millis=260
_base-mode.start.click-burst-animation=+isleftmousepressing | +ismiddlemousepressing | +isrightmousepressing \
  | ^{{clickburstanimation}} -isleftmousepressing | ^{{clickburstanimation}} -ismiddlemousepressing \
  | ^{{clickburstanimation}} -isrightmousepressing
_base-mode.stop.click-burst-animation=_{{clickburstanimation ismousepressing | clickburstanimation ismoving}} wait-250
_base-mode.start.click-rest-animation=-clickburstanimation
virtual-key.indicating=released
_base-mode.macro.indicating=^{{indicating}} #{{*}}-0 -> #indicating
idle-mode.macro.indicating=_{{indicating}} #{{*}}-0 -> ~indicating
pop-in-animation.duration-millis=220
_base-mode.start.pop-in-animation=^{{indicating}} #{{*}}-0
pop-out-animation.duration-millis=160
idle-mode.start.pop-out-animation=_{{indicating}} ^{{clickburstanimation}} #{{*}}-0
idle-mode.stop.click-rest-animation=_{{indicating}} #{{*}}-0
idle-mode.indicator=_base-mode.indicator
idle-mode.indicator.enabled=false | _{{clickburstanimation}} -> true | _{{popoutanimation}} -> true
_base-mode.indicator.size=26 \
  | _{{popinanimation}} -> 0% 4; 55% 32 exponential-out-4; 100% 26 smootherstep \
  | _{{clickrestanimation}} -> 0% current; 80ms 26 0.7; 140ms 32 exponential-out-3; 200ms 26 2; \
    230ms 27.5 exponential-out-3; 100% 26 2 \
  | _{{clickburstanimation}} -> 0% 30; 100% 180 exponential-out-10 \
  | _{{popoutanimation}} -> 0% current; 30% 30 smootherstep; 100% 4 2
_base-mode.indicator.follow=true \
  | _{{clickburstanimation}} -> false \
  | _{{clickburstanimation ismousepressing}} -> true
_base-mode.indicator.z=-1 \
  | _{{clickburstanimation}} -> 0 \
  | _{{clickburstanimation ismousepressing}} -> -1
_base-mode.indicator.stroke-thickness=1 \
  | _{{popinanimation}} -> 0% 4; 100% 1 exponential-out-4 \
  | _{{clickrestanimation}} -> 0% current; 80ms 1 0.7 \
  | _{{clickburstanimation}} -> 0% 30; 100% 0 exponential-out-10 \
  | _{{popoutanimation}} -> 0% current; 30% current; 100% 4 2
_base-mode.indicator.stroke-opacity=1 \
  | _{{clickrestanimation}} -> 0% current; 80ms 1 0.7 \
  | _{{clickburstanimation}} -> 0% 1; 250ms 1; 500ms 0 0.7 \
  | _{{popoutanimation}} -> 0% current; 70% current; 100% 0
_base-mode.indicator.fill-opacity=0.2 \
  | _{{popinanimation}} -> 0% 0; 100% 0.2 \
  | _{{clickrestanimation}} -> 0% current; 80ms 0.2 0.7 \
  | _{{clickburstanimation}} -> 0 \
  | _{{popoutanimation}} -> 0% current; 100% 0 2
shadow-fade-animation.duration-millis=200
_base-mode.start.shadow-fade-animation=^{{ismousepressing}} -iswheeling
_base-mode.stop.shadow-fade-animation=+iswheeling | +ismousepressing
_base-mode.indicator.shadow-color=#000000 \
  | _{{shadowfadeanimation}} -> 0% current \
  | _{{iswheeling}} -> {c.WheelIndicatorColor} \
  | _{{isleftmousepressing}} -> #00FF00 \
  | _{{ismiddlemousepressing}} -> #FF00FF \
  | _{{isrightmousepressing}} -> #00FFFF
_base-mode.indicator.shadow-opacity=0 \
  | _{{shadowfadeanimation}} -> 0% current; 100% 0 \
  | _{{ismousepressing | iswheeling}} ^{{clickburstanimation clickrestanimation}} -> 1 \
  | _{{clickrestanimation ismousepressing | clickrestanimation iswheeling}} ^{{clickburstanimation}} -> 0% 0; 80ms 1 step
_base-mode.indicator.fill-color={c.IndicatorColor} \
  | _{{iswheeling}} -> {c.WheelIndicatorColor} \
  | _{{clickburstanimation}} -> 0% current \
  | _{{isleftmousepressing}} -> #00FF00 \
  | _{{ismiddlemousepressing}} -> #FF00FF \
  | _{{isrightmousepressing}} -> #00FFFF \
  | _{{popoutanimation}} -> 0% current
_base-mode.indicator.stroke-color={c.IndicatorColor} \
  | _{{iswheeling}} -> {c.WheelIndicatorColor} \
  | _{{clickburstanimation}} -> 0% current \
  | _{{isleftmousepressing}} -> #00FF00 \
  | _{{ismiddlemousepressing}} -> #FF00FF \
  | _{{isrightmousepressing}} -> #00FFFF \
  | _{{popoutanimation}} -> 0% current");

        // _hint-base-mode
        sb.AppendLine($@"
_hint-base-mode=_base-mode
_hint-base-mode.noop.eatconfirm={hintConfirm}
_hint-base-mode.overlay.transition-duration-millis=200
_hint-base-mode.overlay.fade-duration-millis=100
_hint-base-mode.indicator.fill-opacity=0
_hint-base-mode.indicator.stroke-opacity=0 | _{{clickburstanimation}} -> 0% 1; 250ms 1; 500ms 0 0.7
_hint-base-mode.macro.indicating=_{{indicating}} #{{*}}-0 -> ~indicating
_hint-base-mode.start.pop-in-animation=none
virtual-key.mousefollowshint=pressed
_hint-base-mode.overlay.mouse-follows-target=true | ^{{mousefollowshint}} -> false
_hint-base-mode.overlay.target-follows-overlay-center=true | ^{{mousefollowshint}} -> false
_hint-base-mode.macro.followhint=^{{mousefollowshint}} +mousefollowshintkey -> #mousefollowshint
_hint-base-mode.macro.unfollowhint=_{{mousefollowshint}} +mousefollowshintkey -> ~mousefollowshint");

        // _recursive-hint-mode (2..5 configurable depth)
        sb.AppendLine($@"
_recursive-hint-mode=_hint-base-mode _recursive-hint-style-mode
_recursive-hint-mode.overlay.area=last-selected-hint-cell
_recursive-hint-mode.overlay.grid-max-row-count=3
_recursive-hint-mode.overlay.grid-max-column-count=3
_recursive-hint-mode.overlay.grid-cell-sizing=fit
_recursive-hint-mode.overlay.selection-keys=recursivehintkey
_recursive-hint-mode.select=^{{leftshift}} +recursivehintkey
virtual-key.showrecursivehintkeys=pressed
_recursive-hint-style-mode.overlay.font-name=Segoe UI
_recursive-hint-style-mode.overlay.font-color=#FFFFFF
_recursive-hint-style-mode.overlay.font-weight=thin
_recursive-hint-style-mode.overlay.selected-font-color=#FFFFFF
_recursive-hint-style-mode.overlay.box-color=#000000
_recursive-hint-style-mode.overlay.box-opacity=0.2
_recursive-hint-style-mode.overlay.box-border-color=#FFFFFF
_recursive-hint-style-mode.overlay.box-border-thickness=1
_recursive-hint-style-mode.overlay.box-border-opacity=0.4
_recursive-hint-style-mode.overlay.font-opacity=1 | ^{{showrecursivehintkeys}} -> 0
_recursive-hint-style-mode.overlay.font-shadow-opacity=1
_recursive-hint-style-mode.overlay.font-shadow-blur-radius=10
_recursive-hint-mode.overlay.subdecoration-max-row-count=3
_recursive-hint-mode.overlay.subdecoration-max-column-count=3
_recursive-hint-mode.overlay.subdecoration-label-keys=recursivehintkey
_recursive-hint-style-mode.overlay.subdecoration-font-name=Segoe UI
_recursive-hint-style-mode.overlay.subdecoration-font-color=#FFFFFF
_recursive-hint-style-mode.overlay.subdecoration-font-weight=thin
_recursive-hint-style-mode.overlay.subdecoration-box-border-opacity=0
_recursive-hint-style-mode.overlay.decoration-max-row-count=1
_recursive-hint-style-mode.overlay.decoration-max-column-count=1
_recursive-hint-style-mode.overlay.decoration-label-override=plus
_recursive-hint-style-mode.overlay.decoration-font-name=Segoe UI
_recursive-hint-style-mode.overlay.decoration-font-color=#FFFFFF
_recursive-hint-style-mode.overlay.decoration-font-weight=thin
_recursive-hint-style-mode.overlay.decoration-font-opacity=0 | ^{{showrecursivehintkeys}} -> 1
_recursive-hint-style-mode.overlay.decoration-font-shadow-opacity=1
_recursive-hint-style-mode.overlay.decoration-font-vertical-alignment=middle
_recursive-hint-style-mode.overlay.subdecoration-label-override=^{{showrecursivehintkeys}} -> .
_recursive-hint-style-mode.overlay.subdecoration-font-vertical-alignment=middle");
        if (enterControl != "none") sb.AppendLine($"_recursive-hint-mode.to.scroll-mode={enterControl}");
        if (enterGrid != "none") sb.AppendLine($"_recursive-hint-mode.to.hint1-mode={enterGrid}");
        if (enterUiHint != "none") sb.AppendLine($"_recursive-hint-mode.to.ui-hint-mode={enterUiHint}");
        if (enterMon != "none") sb.AppendLine($"_recursive-hint-mode.to.monitor-mode={enterMon}");

        int[] fontSizes = [60, 20, 7, 3, 2];
        int[] subSizes = [20, 7, 3, 2, 1];
        int[] subSizesAlt = [40, 14, 6, 4, 2];
        int[] decoSizes = [60, 20, 10, 5, 4];

        for (int level = 1; level <= recDepth; level++)
        {
            sb.AppendLine($"recursive-hint{level}-mode=_recursive-hint-mode");
            if (level == 1)
            {
                sb.AppendLine("recursive-hint1-mode.overlay.area=active-screen");
                sb.AppendLine("recursive-hint1-mode.overlay.area-center=active-screen-center");
            }
            else
            {
                sb.AppendLine("recursive-hint" + level + "-mode.overlay.box-width-percent=1");
                sb.AppendLine("recursive-hint" + level + "-mode.overlay.box-height-percent=1");
                sb.AppendLine("recursive-hint" + level + "-mode.overlay.box-horizontal-padding=0");
                sb.AppendLine("recursive-hint" + level + "-mode.overlay.box-vertical-padding=0");
                sb.AppendLine("recursive-hint" + level + "-mode.overlay.box-border-radius=0");
            }

            sb.AppendLine($"recursive-hint{level}-mode.overlay.font-size={fontSizes[level - 1]}");
            if (level >= 2 && level <= 3)
            {
                sb.AppendLine($"recursive-hint{level}-mode.overlay.font-shadow-blur-radius={(level == 2 ? 3 : 1)}");
            }
            if (level >= 4)
            {
                sb.AppendLine($"recursive-hint{level}-mode.overlay.font-shadow-opacity=0");
                sb.AppendLine($"recursive-hint{level}-mode.overlay.subdecoration-font-opacity=0");
                if (level == 5) sb.AppendLine($"recursive-hint{level}-mode.overlay.font-opacity=0");
            }
            else
            {
                sb.AppendLine($"recursive-hint{level}-mode.overlay.subdecoration-font-size={subSizes[level - 1]} | ^{{showrecursivehintkeys}} -> {subSizesAlt[level - 1]}");
            }
            sb.AppendLine($"recursive-hint{level}-mode.overlay.decoration-font-size={decoSizes[level - 1]}");

            if (hintBack != "none")
            {
                if (level == 1)
                {
                    sb.AppendLine($"recursive-hint1-mode.to.previous-mode-from-history-stack={hintBack}");
                }
                else
                {
                    sb.AppendLine($"recursive-hint{level}-mode.to.recursive-hint{level - 1}-mode={hintBack}");
                }
            }

            if (level < recDepth)
            {
                if (hintConfirm != "none") sb.AppendLine($"recursive-hint{level}-mode.to.after-hint-mode={hintConfirm}");
                sb.AppendLine($"recursive-hint{level}-mode.to.recursive-hint{level + 1}-mode=^{{leftshift}} +recursivehintkey");
            }
            else
            {
                string finishRec = hintConfirm != "none"
                    ? $"^{{leftshift}} +recursivehintkey | {hintConfirm}"
                    : "^{leftshift} +recursivehintkey";
                sb.AppendLine($"recursive-hint{level}-mode.to.after-hint-mode={finishRec}");
            }
        }

        // _action-mode
        sb.AppendLine();
        sb.AppendLine("_action-mode=_base-mode");
        sb.AppendLine("_action-mode.push-mode-to-history-stack=true");
        if (isToggleWheel && toScrollFromActive != "none")
        {
            sb.AppendLine($"_action-mode.noop.eatscrolltoggle={toScrollFromActive}");
        }
        if (mUpStart != "none") sb.AppendLine($"_action-mode.start-move.up={mUpStart}");
        if (mDownStart != "none") sb.AppendLine($"_action-mode.start-move.down={mDownStart}");
        if (mLeftStart != "none") sb.AppendLine($"_action-mode.start-move.left={mLeftStart}");
        if (mRightStart != "none") sb.AppendLine($"_action-mode.start-move.right={mRightStart}");
        if (mUpStop != "none") sb.AppendLine($"_action-mode.stop-move.up={mUpStop}");
        if (mDownStop != "none") sb.AppendLine($"_action-mode.stop-move.down={mDownStop}");
        if (mLeftStop != "none") sb.AppendLine($"_action-mode.stop-move.left={mLeftStop}");
        if (mRightStop != "none") sb.AppendLine($"_action-mode.stop-move.right={mRightStop}");

        sb.AppendLine($"_action-mode.wheel.initial-velocity={c.WheelInitialVelocity}");
        sb.AppendLine($"_action-mode.wheel.max-velocity={c.WheelMaxVelocity}");
        sb.AppendLine($"_action-mode.wheel.acceleration={c.WheelAcceleration}");
        if (!isToggleWheel)
        {
            if (sUpStart != "none") sb.AppendLine($"_action-mode.start-wheel.up={sUpStart}");
            if (sDownStart != "none") sb.AppendLine($"_action-mode.start-wheel.down={sDownStart}");
            if (sLeftStart != "none") sb.AppendLine($"_action-mode.start-wheel.left={sLeftStart}");
            if (sRightStart != "none") sb.AppendLine($"_action-mode.start-wheel.right={sRightStart}");
            if (sUpStop != "none") sb.AppendLine($"_action-mode.stop-wheel.up={sUpStop}");
            if (sDownStop != "none") sb.AppendLine($"_action-mode.stop-wheel.down={sDownStop}");
            if (sLeftStop != "none") sb.AppendLine($"_action-mode.stop-wheel.left={sLeftStop}");
            if (sRightStop != "none") sb.AppendLine($"_action-mode.stop-wheel.right={sRightStop}");
        }

        string pressLeftAll = string.Join(" | ", new[] { leftClickPress, dragDown, "_{leftshift} +leftclickkey", "_{leftshift} +mousedownkey" }.Where(s => s != "none"));
        string releaseLeftAll = string.Join(" | ", new[] { leftClickRelease, "_{leftshift} -leftclickkey", "_{leftshift} +mouseupkey" }.Where(s => s != "none"));
        string pressRightAll = string.Join(" | ", new[] { rightClickPress, "_{leftshift} +rightclickkey" }.Where(s => s != "none"));
        string releaseRightAll = string.Join(" | ", new[] { rightClickRelease, "_{leftshift} -rightclickkey" }.Where(s => s != "none"));
        string pressMidAll = string.Join(" | ", new[] { midClickPress, "^{leftctrl} _{leftshift} +middleclickkey" }.Where(s => s != "none"));
        string releaseMidAll = string.Join(" | ", new[] { midClickRelease, "_{leftshift} -middleclickkey" }.Where(s => s != "none"));

        sb.AppendLine($"_action-mode.press.left={pressLeftAll}");
        sb.AppendLine($"_action-mode.release.left={releaseLeftAll}");
        sb.AppendLine($"_action-mode.press.right={pressRightAll}");
        sb.AppendLine($"_action-mode.release.right={releaseRightAll}");
        sb.AppendLine($"_action-mode.press.middle={pressMidAll}");
        sb.AppendLine($"_action-mode.release.middle={releaseMidAll}");
        if (dblClickCombo != "none")
        {
            sb.AppendLine($"_action-mode.macro.doubleclick={dblClickCombo} -> @press.left wait-30 @release.left wait-60 @press.left wait-30 @release.left");
        }

        if (isToggleWheel && toScrollFromActive != "none")
        {
            sb.AppendLine($"_action-mode.to.wheel-mode={toScrollTap}");
        }
        if (swUi != "none" || enterUiHint != "none")
        {
            sb.AppendLine($"_action-mode.to.ui-hint-mode={string.Join(" | ", new[] { swUi, enterUiHint }.Where(s => s != "none"))}");
        }
        if (swGrid != "none" || enterGrid != "none")
        {
            sb.AppendLine($"_action-mode.to.hint1-mode={string.Join(" | ", new[] { swGrid, enterGrid }.Where(s => s != "none"))}");
        }
        if (swRec != "none" || enterRec != "none")
        {
            sb.AppendLine($"_action-mode.to.recursive-hint1-mode={string.Join(" | ", new[] { swRec, enterRec }.Where(s => s != "none"))}");
        }
        if (swMon != "none" || enterMon != "none")
        {
            sb.AppendLine($"_action-mode.to.monitor-mode={string.Join(" | ", new[] { swMon, enterMon }.Where(s => s != "none"))}");
        }
        if (dragUp != "none")
        {
            sb.AppendLine($"_action-mode.to.drag-mode={dragUp}");
        }

        sb.AppendLine("scroll-mode=_action-mode");

        bool emitWheelMode = (isToggleWheel && toScrollFromActive != "none") || enterScrollDir != "none";
        if (emitWheelMode)
        {
            // wheel-mode
            sb.AppendLine("wheel-mode=_base-mode");
            sb.AppendLine("wheel-mode.push-mode-to-history-stack=true");
            string wheelEatToggle = string.Join(" | ", new[] { toScrollFromActive, enterScrollDir }.Where(s => s != "none").Distinct());
            if (!string.IsNullOrEmpty(wheelEatToggle))
            {
                sb.AppendLine($"wheel-mode.noop.eatscrolltoggle={wheelEatToggle}");
            }
            sb.AppendLine("wheel-mode.indicator=_base-mode.indicator");
            sb.AppendLine($"wheel-mode.indicator.fill-color={c.WheelIndicatorColor}");
            sb.AppendLine($"wheel-mode.indicator.stroke-color={c.WheelIndicatorColor}");
            sb.AppendLine($"wheel-mode.wheel.initial-velocity={c.WheelInitialVelocity}");
            sb.AppendLine($"wheel-mode.wheel.max-velocity={c.WheelMaxVelocity}");
            sb.AppendLine($"wheel-mode.wheel.acceleration={c.WheelAcceleration}");
            if (sUpStart != "none") sb.AppendLine($"wheel-mode.start-wheel.up={sUpStart}");
            if (sDownStart != "none") sb.AppendLine($"wheel-mode.start-wheel.down={sDownStart}");
            if (sLeftStart != "none") sb.AppendLine($"wheel-mode.start-wheel.left={sLeftStart}");
            if (sRightStart != "none") sb.AppendLine($"wheel-mode.start-wheel.right={sRightStart}");
            if (sUpStop != "none") sb.AppendLine($"wheel-mode.stop-wheel.up={sUpStop}");
            if (sDownStop != "none") sb.AppendLine($"wheel-mode.stop-wheel.down={sDownStop}");
            if (sLeftStop != "none") sb.AppendLine($"wheel-mode.stop-wheel.left={sLeftStop}");
            if (sRightStop != "none") sb.AppendLine($"wheel-mode.stop-wheel.right={sRightStop}");
            sb.AppendLine($"wheel-mode.press.left={pressLeftAll}");
            sb.AppendLine($"wheel-mode.release.left={releaseLeftAll}");
            sb.AppendLine($"wheel-mode.press.right={pressRightAll}");
            sb.AppendLine($"wheel-mode.release.right={releaseRightAll}");
            sb.AppendLine($"wheel-mode.press.middle={pressMidAll}");
            sb.AppendLine($"wheel-mode.release.middle={releaseMidAll}");
            if (dblClickCombo != "none")
            {
                sb.AppendLine($"wheel-mode.macro.doubleclick={dblClickCombo} -> @press.left wait-30 @release.left wait-60 @press.left wait-30 @release.left");
            }
            if (swUi != "none" || enterUiHint != "none")
            {
                sb.AppendLine($"wheel-mode.to.ui-hint-mode={string.Join(" | ", new[] { swUi, enterUiHint }.Where(s => s != "none"))}");
            }
            if (swGrid != "none" || enterGrid != "none")
            {
                sb.AppendLine($"wheel-mode.to.hint1-mode={string.Join(" | ", new[] { swGrid, enterGrid }.Where(s => s != "none"))}");
            }
            if (swRec != "none" || enterRec != "none")
            {
                sb.AppendLine($"wheel-mode.to.recursive-hint1-mode={string.Join(" | ", new[] { swRec, enterRec }.Where(s => s != "none"))}");
            }
            if (swMon != "none" || enterMon != "none")
            {
                sb.AppendLine($"wheel-mode.to.monitor-mode={string.Join(" | ", new[] { swMon, enterMon }.Where(s => s != "none"))}");
            }
            string wheelExitAll = string.Join(" | ", new[] { hintBack, toScrollTap, enterScrollDirTap }.Where(s => s != "none").Distinct());
            if (!string.IsNullOrEmpty(wheelExitAll))
            {
                sb.AppendLine($"wheel-mode.to.previous-mode-from-history-stack={wheelExitAll}");
            }
        }

        if (dragUp != "none")
        {
            // drag-mode
            sb.AppendLine("drag-mode=_action-mode");
            if (dragDown != "none")
            {
                sb.AppendLine($"drag-mode.to.scroll-mode={dragUp}");
            }
            sb.AppendLine($"drag-mode.to.idle-mode={exitActive}");
            sb.AppendLine($"drag-mode.release.left={string.Join(" | ", new[] { exitActive, dragDown, leftClickRelease, "_{leftshift} -leftclickkey", "_{leftshift} +mouseupkey" }.Where(s => s != "none"))}");
        }

        // hint1, hint2, ui-hint, after-hint, monitor
        sb.AppendLine("hint1-mode=_hint-base-mode _hint-style-mode");
        sb.AppendLine("hint1-mode.overlay.area=active-screen");
        sb.AppendLine("hint1-mode.overlay.area-center=active-screen-center");
        sb.AppendLine("hint1-mode.overlay.grid-cell-sizing=fit");
        sb.AppendLine("hint1-mode.overlay.grid-max-column-count=25 | _{mediumscreen | largescreen} -> 40");
        sb.AppendLine("hint1-mode.overlay.grid-max-row-count=30 | _{smallscreen} -> 20 | _{mediumscreen | largescreen} -> 40");
        sb.AppendLine("hint1-mode.overlay.group-row-count=6 | _{smallscreen} -> 5 | _{mediumscreen | largescreen} -> 4");
        sb.AppendLine("hint1-mode.overlay.group-column-count=5 | _{mediumscreen | largescreen} -> 10");
        sb.AppendLine("hint1-mode.overlay.selection-keys=hintkey | _{mediumscreen | largescreen} -> extendedhintkey");
        sb.AppendLine("hint1-mode.select=^{leftshift} +extendedhintkey");
        sb.AppendLine("hint1-mode.deselect=+backspace");
        if (enterRec != "none") sb.AppendLine($"hint1-mode.to.recursive-hint1-mode={enterRec}");
        if (enterControl != "none") sb.AppendLine($"hint1-mode.to.scroll-mode={enterControl}");
        if (enterUiHint != "none") sb.AppendLine($"hint1-mode.to.ui-hint-mode={enterUiHint}");
        if (enterMon != "none") sb.AppendLine($"hint1-mode.to.monitor-mode={enterMon}");
        if (hintBack != "none") sb.AppendLine($"hint1-mode.to.previous-mode-from-history-stack={hintBack}");
        if (hintConfirm != "none") sb.AppendLine($"hint1-mode.to.after-hint-mode={hintConfirm}");
        sb.AppendLine("hint1-mode.to.hint2-mode=^{leftshift} +extendedhintkey");

        sb.AppendLine($@"
_hint-style-mode.overlay.font-name=Segoe UI
_hint-style-mode.overlay.font-size=10 | _{{smallscreen}} -> 12
_hint-style-mode.overlay.font-color=#FFFFFF
_hint-style-mode.overlay.selected-font-opacity=0.5
_hint-style-mode.overlay.box-color=#000000
_hint-style-mode.overlay.box-border-color=#FFFFFF
_hint-style-mode.overlay.box-border-opacity=0.6
_hint-style-mode.overlay.prefix-in-background=true
_hint-style-mode.overlay.group-box-enabled=true
_hint-style-mode.overlay.prefix-font-name=Segoe UI
_hint-style-mode.overlay.prefix-font-weight=light
_hint-style-mode.overlay.prefix-font-size=100 | _{{smallscreen}} -> 80 | _{{mediumscreen | largescreen}} -> 60
_hint-style-mode.overlay.prefix-font-color=#FFD93D
_hint-style-mode.overlay.prefix-selected-font-color=#CCCCCC
_hint-style-mode.overlay.prefix-font-opacity=0.8
_hint-style-mode.overlay.prefix-font-shadow-opacity=0
_hint-style-mode.overlay.group-box-border-color=#FFD93D
_hint-style-mode.overlay.group-box-border-opacity=0.7

hint2-mode=_hint-base-mode _hint-style-mode
hint2-mode.overlay.area=last-selected-hint-cell
hint2-mode.overlay.area-center=last-selected-hint
hint2-mode.overlay.grid-cell-sizing=fit
hint2-mode.overlay.grid-max-row-count=3
hint2-mode.overlay.grid-max-column-count=8
hint2-mode.overlay.group-row-count=3
hint2-mode.overlay.group-column-count=8
hint2-mode.overlay.selection-keys=hint2key
hint2-mode.select=^{{leftshift}} +hint2key
hint2-mode.deselect=+backspace
hint2-mode.overlay.fade-enabled=false
hint2-mode.overlay.font-size=6
hint2-mode.overlay.prefix-in-background=false
hint2-mode.overlay.group-box-enabled=false
hint2-mode.overlay.box-width-percent=1
hint2-mode.overlay.box-height-percent=1
hint2-mode.overlay.box-horizontal-padding=0
hint2-mode.overlay.box-vertical-padding=0
hint2-mode.overlay.box-border-radius=0");
        if (enterRec != "none") sb.AppendLine($"hint2-mode.to.recursive-hint1-mode={enterRec}");
        if (enterControl != "none") sb.AppendLine($"hint2-mode.to.scroll-mode={enterControl}");
        if (enterUiHint != "none") sb.AppendLine($"hint2-mode.to.ui-hint-mode={enterUiHint}");
        if (enterMon != "none") sb.AppendLine($"hint2-mode.to.monitor-mode={enterMon}");
        if (hintBack != "none") sb.AppendLine($"hint2-mode.to.hint1-mode={hintBack}");
        sb.AppendLine("hint2-mode.to.after-hint-mode=" + (hintConfirm != "none" ? $"^{{leftshift}} +hint2key | {hintConfirm}" : "^{leftshift} +hint2key"));

        sb.AppendLine(@"
ui-hint-mode=_hint-base-mode _ui-hint-style-mode
ui-hint-mode.overlay.type=ui-vision
ui-hint-mode.overlay.area=active-window
ui-hint-mode.overlay.selection-keys=uihintkey
ui-hint-mode.select=^{leftshift} +uihintkey
ui-hint-mode.deselect=+backspace
ui-hint-mode.overlay.mouse-follows-target=true
ui-hint-mode.overlay.target-follows-overlay-center=false");
        if (enterRec != "none") sb.AppendLine($"ui-hint-mode.to.recursive-hint1-mode={enterRec}");
        if (enterControl != "none") sb.AppendLine($"ui-hint-mode.to.scroll-mode={enterControl}");
        if (enterGrid != "none") sb.AppendLine($"ui-hint-mode.to.hint1-mode={enterGrid}");
        if (enterMon != "none") sb.AppendLine($"ui-hint-mode.to.monitor-mode={enterMon}");
        sb.AppendLine("ui-hint-mode.to.previous-mode-from-history-stack=" + (hintBack != "none" ? $"{hintBack} | _{{isoverlayempty}}" : "_{isoverlayempty}"));
        sb.AppendLine("ui-hint-mode.to.after-hint-mode=" + (hintConfirm != "none" ? $"^{{leftshift}} +uihintkey | {hintConfirm}" : "^{leftshift} +uihintkey"));

        sb.AppendLine(@"
_ui-hint-style-mode.overlay.font-name=Segoe UI
_ui-hint-style-mode.overlay.font-size=8
_ui-hint-style-mode.overlay.font-weight=bold
_ui-hint-style-mode.overlay.font-color=#FFFFFF
_ui-hint-style-mode.overlay.font-shadow-opacity=0
_ui-hint-style-mode.overlay.font-spacing-percent=0.0
_ui-hint-style-mode.overlay.selected-font-opacity=0.5
_ui-hint-style-mode.overlay.box-color=across-screen per-pixel top-to-bottom #EF4444 #F97316 #EAB308 #84CC16 #22C55E #14B8A6 #06B6D4 #3B82F6 #8B5CF6 #D946EF
_ui-hint-style-mode.overlay.box-opacity=1
_ui-hint-style-mode.overlay.box-border-color=#FFFFFF
_ui-hint-style-mode.overlay.box-border-opacity=1
_ui-hint-style-mode.overlay.box-border-radius=2
_ui-hint-style-mode.overlay.box-border-thickness=1
_ui-hint-style-mode.overlay.box-horizontal-padding=2.5
_ui-hint-style-mode.overlay.box-vertical-padding=0
_ui-hint-style-mode.overlay.ui-element-box-border-color=across-screen per-pixel top-to-bottom #EF4444 #F97316 #EAB308 #84CC16 #22C55E #14B8A6 #06B6D4 #3B82F6 #8B5CF6 #D946EF
_ui-hint-style-mode.overlay.ui-element-box-border-opacity=1
_ui-hint-style-mode.overlay.ui-element-box-border-thickness=2
_ui-hint-style-mode.overlay.ui-element-box-border-radius=1.5
_ui-hint-style-mode.overlay.ui-element-box-horizontal-padding=2
_ui-hint-style-mode.overlay.ui-element-box-vertical-padding=2
_ui-hint-style-mode.overlay.background-color=#000000
_ui-hint-style-mode.overlay.background-opacity=0.15

after-hint-mode=_action-mode");
        if (afterHintIdle != "none") sb.AppendLine($"after-hint-mode.to.idle-mode={afterHintIdle}");

        sb.AppendLine(@"
monitor-mode=_hint-base-mode
monitor-mode.overlay.area=all-screens
monitor-mode.overlay.grid-max-row-count=1
monitor-mode.overlay.grid-max-column-count=1
monitor-mode.overlay.selection-keys=monitorkey
monitor-mode.select=^{leftshift} +monitorkey
monitor-mode.overlay.mouse-follows-target=true
monitor-mode.overlay.target-follows-overlay-center=false");
        if (enterRec != "none") sb.AppendLine($"monitor-mode.to.recursive-hint1-mode={enterRec}");
        if (enterControl != "none") sb.AppendLine($"monitor-mode.to.scroll-mode={enterControl}");
        if (enterGrid != "none") sb.AppendLine($"monitor-mode.to.hint1-mode={enterGrid}");
        if (enterUiHint != "none") sb.AppendLine($"monitor-mode.to.ui-hint-mode={enterUiHint}");
        if (hintBack != "none") sb.AppendLine($"monitor-mode.to.previous-mode-from-history-stack={hintBack}");
        sb.AppendLine("monitor-mode.to.after-hint-mode=" + (hintConfirm != "none" ? $"^{{leftshift}} +monitorkey | {hintConfirm}" : "^{leftshift} +monitorkey"));
        sb.AppendLine($@"monitor-mode.overlay.font-name=Segoe UI
monitor-mode.overlay.font-size=120
monitor-mode.overlay.font-color=#FFFFFF
monitor-mode.overlay.box-horizontal-padding=50
monitor-mode.overlay.box-color=#000000
monitor-mode.overlay.box-opacity=0.2
monitor-mode.overlay.box-border-color=#FFFFFF
monitor-mode.overlay.box-border-radius=20
monitor-mode.overlay.box-border-thickness=2
monitor-mode.overlay.box-border-opacity=1.0

_base-mode.noop.eatcheatsheet=+cheatsheet
_base-mode.cheatsheet-indicator.enabled=false | _{{cheatsheet}} -> true
_base-mode.cheatsheet-indicator.follow=false
_base-mode.cheatsheet-indicator.position=active-screen-center
_base-mode.cheatsheet-indicator.shape=rectangle
_base-mode.cheatsheet-indicator.text-style-sheet=\
td {{ color: #A9B1D6; }} \
.title {{ font-family: 'Segoe UI', 'Helvetica Neue'; font-size: x-large; font-weight: 600; color: #C0CAF5; \
padding-bottom: 8px; border-bottom: 1px solid rgba(122, 162, 247, 0.6); }} \
.end {{ border-bottom: 1px solid rgba(122, 162, 247, 0.6); }} \
.section {{ color: #7AA2F7; padding-right: 20px; }} \
.key {{ color: #E0AF68; padding-right: 28px; }}
_base-mode.cheatsheet-indicator.text=<table cellpadding=14><tr><td>\
<table cellspacing=0 cellpadding=0>\
<tr><td colspan=3 align=center class=title>MouseMaster ({c.ProfileName})\
<tr><td>&nbsp;\
<tr><td class=section>ENTRIES<td class=key>{FmtCheatsheet(ActionIds.EnterControl)}<td>control\
<tr><td><td class=key>{FmtCheatsheet(ActionIds.EnterUiHint)}<td>ui elements\
<tr><td><td class=key>{FmtCheatsheet(ActionIds.EnterGrid)}<td>grid\
<tr><td><td class=key>{FmtCheatsheet(ActionIds.EnterRecursive)}<td>3x3 grid\
<tr><td><td class=key>{FmtCheatsheet(ActionIds.EnterMonitor)}<td>monitor\
<tr><td>&nbsp;\
<tr><td class=section>MOVE<td class=key>{FmtCheatsheet(ActionIds.MoveUp)} {FmtCheatsheet(ActionIds.MoveLeft)} {FmtCheatsheet(ActionIds.MoveDown)} {FmtCheatsheet(ActionIds.MoveRight)}<td>up left down right\
<tr><td>&nbsp;\
<tr><td class=section>CLICK<td class=key>{FmtCheatsheet(ActionIds.LeftClick)} / {FmtCheatsheet(ActionIds.RightClick)} / {FmtCheatsheet(ActionIds.MiddleClick)} / {FmtCheatsheet(ActionIds.DragToggle)}<td>left right mid drag\
<tr><td>&nbsp;\
<tr><td class=section>SCROLL<td class=key>{(isToggleWheel ? $"{FmtCheatsheet(ActionIds.EnterScrollFromActive)} then {FmtCheatsheet(ActionIds.ScrollUp)}" : $"{FmtCheatsheet(ActionIds.ScrollUp)} {FmtCheatsheet(ActionIds.ScrollLeft)} {FmtCheatsheet(ActionIds.ScrollDown)} {FmtCheatsheet(ActionIds.ScrollRight)}")}<td>scroll\
<tr><td>&nbsp;\
<tr><td class=section>OTHER<td class=key>{FmtCheatsheet(ActionIds.HintConfirm)} / {FmtCheatsheet(ActionIds.HintBack)}<td>confirm / back\
<tr><td colspan=3 class=end>&nbsp;\
</table></table>
_base-mode.cheatsheet-indicator.font-name=Consolas
_base-mode.cheatsheet-indicator.font-size=9
_base-mode.cheatsheet-indicator.border-radius=14
_base-mode.cheatsheet-indicator.fill-color=#1A1B26
_base-mode.cheatsheet-indicator.fill-opacity=0.95
_base-mode.cheatsheet-indicator.stroke-thickness=1
_base-mode.cheatsheet-indicator.stroke-color=#FFFFFF
_base-mode.cheatsheet-indicator.stroke-opacity=0.14");

        if (!string.IsNullOrWhiteSpace(c.CustomPropertiesAppend))
        {
            sb.AppendLine();
            sb.AppendLine("# === Custom User Rules ===");
            sb.AppendLine(c.CustomPropertiesAppend.Trim());
        }

        return sb.ToString();
    }
}
