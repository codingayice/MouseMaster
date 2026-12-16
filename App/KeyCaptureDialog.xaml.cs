using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using MouseMasterStudio.Models;

namespace MouseMasterStudio;

public partial class KeyCaptureDialog : Window
{
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLShift = 0xA0;
    private const int VkRShift = 0xA1;
    private const int VkLControl = 0xA2;
    private const int VkRControl = 0xA3;
    private const int VkLMenu = 0xA4;
    private const int VkRMenu = 0xA5;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const int VkProcessKey = 0xE5;
    private const uint MapVkVscToVkEx = 3;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    public string? CapturedBinding { get; private set; }
    public bool IsCleared { get; private set; }

    private string? _pendingSoloModifier;
    private bool _usedComboKey;
    private bool _completed;
    private bool _hooked;

    public KeyCaptureDialog(string actionDisplayName, bool showClearButton)
    {
        InitializeComponent();
        InputMethod.SetIsInputMethodEnabled(this, false);
        TxtActionTitle.Text = $"录入快捷键：{actionDisplayName}";
        BtnClear.Visibility = showClearButton ? Visibility.Visible : Visibility.Collapsed;
        Closed += Window_Closed;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_hooked)
        {
            ComponentDispatcher.ThreadPreprocessMessage += OnThreadPreprocessMessage;
            _hooked = true;
        }
        Activate();
        CaptureBox.Focus();
        Keyboard.Focus(CaptureBox);
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        if (_hooked)
        {
            ComponentDispatcher.ThreadPreprocessMessage -= OnThreadPreprocessMessage;
            _hooked = false;
        }
    }

    private void OnThreadPreprocessMessage(ref MSG msg, ref bool handled)
    {
        if (_completed || !IsVisible) return;

        bool isDown = msg.message is WmKeyDown or WmSysKeyDown;
        bool isUp = msg.message is WmKeyUp or WmSysKeyUp;
        if (!isDown && !isUp) return;

        int vk = ResolveVirtualKey((int)msg.wParam, (long)msg.lParam);
        Key key = KeyInterop.KeyFromVirtualKey(vk);
        if (key == Key.None) return;

        handled = true;
        if (isDown)
        {
            HandleKeyDownCore(key, GetWin32Modifiers());
        }
        else
        {
            HandleKeyUpCore(key);
        }
    }

    private static int ResolveVirtualKey(int wParam, long lParam)
    {
        int vk = wParam;
        uint scanCode = (uint)((lParam >> 16) & 0xFF);
        bool isExtended = (lParam & (1L << 24)) != 0;

        if (vk == VkProcessKey && scanCode != 0)
        {
            uint mapped = MapVirtualKey(scanCode, MapVkVscToVkEx);
            if (mapped != 0) vk = (int)mapped;
        }

        if (vk == VkShift && scanCode != 0)
        {
            uint mapped = MapVirtualKey(scanCode, MapVkVscToVkEx);
            if (mapped == VkRShift || mapped == VkLShift) return (int)mapped;
            return VkLShift;
        }
        if (vk == VkControl) return isExtended ? VkRControl : VkLControl;
        if (vk == VkMenu) return isExtended ? VkRMenu : VkLMenu;

        return vk;
    }

    private static ModifierKeys GetWin32Modifiers()
    {
        ModifierKeys mods = ModifierKeys.None;
        if (IsVkDown(VkLControl) || IsVkDown(VkRControl) || IsVkDown(VkControl)) mods |= ModifierKeys.Control;
        if (IsVkDown(VkLShift) || IsVkDown(VkRShift) || IsVkDown(VkShift)) mods |= ModifierKeys.Shift;
        if (IsVkDown(VkLMenu) || IsVkDown(VkRMenu) || IsVkDown(VkMenu)) mods |= ModifierKeys.Alt;
        if (IsVkDown(VkLWin) || IsVkDown(VkRWin)) mods |= ModifierKeys.Windows;
        return mods;
    }

    private static bool IsVkDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private static Key ResolveActualKey(System.Windows.Input.KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key
    };

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;
        if (_completed) return;
        Key actualKey = ResolveActualKey(e);
        if (actualKey == Key.None) return;
        HandleKeyDownCore(actualKey, Keyboard.Modifiers);
    }

    private void Window_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;
        if (_completed) return;
        Key actualKey = ResolveActualKey(e);
        if (actualKey == Key.None) return;
        HandleKeyUpCore(actualKey);
    }

    private void HandleKeyDownCore(Key actualKey, ModifierKeys mods)
    {
        if (_completed) return;

        if (actualKey == Key.Escape && mods == ModifierKeys.None)
        {
            CompleteDialog(false);
            return;
        }

        if (KeySyntax.IsModifierWpfKey(actualKey))
        {
            _pendingSoloModifier = KeySyntax.FromWpfKey(actualKey);
            _usedComboKey = false;
            TxtLiveKeys.Text = BuildModifiersPreview(mods, _pendingSoloModifier) + " + ...";
            return;
        }

        string? main = KeySyntax.FromWpfKey(actualKey);
        if (string.IsNullOrEmpty(main)) return;

        _usedComboKey = true;
        _pendingSoloModifier = null;

        var parts = GetCurrentModifierNames(mods);
        parts.Add(main);
        CapturedBinding = KeySyntax.NormalizeDisplayString(string.Join("+", parts));
        CompleteDialog(true);
    }

    private void HandleKeyUpCore(Key actualKey)
    {
        if (_completed) return;

        if (!_usedComboKey && _pendingSoloModifier != null && KeySyntax.IsModifierWpfKey(actualKey))
        {
            CapturedBinding = KeySyntax.NormalizeDisplayString(_pendingSoloModifier);
            CompleteDialog(true);
        }
    }

    private void CompleteDialog(bool result)
    {
        if (_completed) return;
        _completed = true;
        DialogResult = result;
        Close();
    }

    private static List<string> GetCurrentModifierNames(ModifierKeys mods)
    {
        var list = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) list.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Shift)) list.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Alt)) list.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Windows)) list.Add("Win");
        return list;
    }

    private static string BuildModifiersPreview(ModifierKeys mods, string? fallback)
    {
        var list = GetCurrentModifierNames(mods);
        if (list.Count == 0 && !string.IsNullOrEmpty(fallback)) list.Add(fallback);
        return string.Join(" + ", list);
    }

    private void BtnSetEsc_Click(object sender, RoutedEventArgs e)
    {
        CapturedBinding = "Esc";
        CompleteDialog(true);
    }

    private void BtnClear_Click(object sender, RoutedEventArgs e)
    {
        IsCleared = true;
        CapturedBinding = null;
        CompleteDialog(true);
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        CompleteDialog(false);
    }
}
