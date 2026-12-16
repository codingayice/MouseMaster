using System.Windows.Input;

namespace MouseMasterStudio.Models;

public static class KeySyntax
{
    public sealed record ParsedBinding(IReadOnlyList<string> Modifiers, string MainKey, bool IsModifierOnly);

    private static readonly Dictionary<string, string> ModifierNormalize = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = "leftctrl",
        ["lctrl"] = "leftctrl",
        ["leftctrl"] = "leftctrl",
        ["rctrl"] = "rightctrl",
        ["rightctrl"] = "rightctrl",
        ["shift"] = "leftshift",
        ["lshift"] = "leftshift",
        ["leftshift"] = "leftshift",
        ["rshift"] = "rightshift",
        ["rightshift"] = "rightshift",
        ["alt"] = "leftalt",
        ["lalt"] = "leftalt",
        ["leftalt"] = "leftalt",
        ["ralt"] = "rightalt",
        ["rightalt"] = "rightalt",
        ["win"] = "leftwin",
        ["lwin"] = "leftwin",
        ["leftwin"] = "leftwin",
        ["rwin"] = "rightwin",
        ["rightwin"] = "rightwin",
    };

    private static readonly Dictionary<string, string> KeyNormalize = new(StringComparer.OrdinalIgnoreCase)
    {
        ["up"] = "uparrow",
        ["uparrow"] = "uparrow",
        ["down"] = "downarrow",
        ["downarrow"] = "downarrow",
        ["left"] = "leftarrow",
        ["leftarrow"] = "leftarrow",
        ["right"] = "rightarrow",
        ["rightarrow"] = "rightarrow",
        ["delete"] = "del",
        ["del"] = "del",
        ["escape"] = "esc",
        ["esc"] = "esc",
        ["return"] = "enter",
        ["enter"] = "enter",
        ["back"] = "backspace",
        ["backspace"] = "backspace",
        ["space"] = "space",
        ["tab"] = "tab",
        ["capslock"] = "capslock",
        ["home"] = "home",
        ["end"] = "end",
        ["pageup"] = "pageup",
        ["pgup"] = "pageup",
        ["pagedown"] = "pagedown",
        ["pgdn"] = "pagedown",
        ["insert"] = "insert",
        ["ins"] = "insert",
        ["pause"] = "pause",
        ["printscreen"] = "printscreen",
        ["menu"] = "menu",
        ["numlock"] = "numlock",
        ["scrolllock"] = "scrolllock",
        ["plus"] = "plus",
        ["="] = "plus",
        ["minus"] = "minus",
        ["-"] = "minus",
        ["\\"] = "backslash",
        ["backslash"] = "backslash",
        ["`"] = "`",
        ["grave"] = "`",
        [";"] = ";",
        [","] = ",",
        ["."] = ".",
        ["/"] = "/",
        ["["] = "[",
        ["]"] = "]",
        ["'"] = "'",
    };

    private static readonly Dictionary<string, string> PrettyDisplay = new(StringComparer.OrdinalIgnoreCase)
    {
        ["leftctrl"] = "Ctrl",
        ["rightctrl"] = "RCtrl",
        ["leftshift"] = "Shift",
        ["rightshift"] = "RShift",
        ["leftalt"] = "Alt",
        ["rightalt"] = "RAlt",
        ["leftwin"] = "Win",
        ["rightwin"] = "RWin",
        ["uparrow"] = "↑",
        ["downarrow"] = "↓",
        ["leftarrow"] = "←",
        ["rightarrow"] = "→",
        ["up"] = "↑",
        ["down"] = "↓",
        ["left"] = "←",
        ["right"] = "→",
        ["space"] = "Space",
        ["enter"] = "Enter",
        ["esc"] = "Esc",
        ["backspace"] = "BackSpace",
        ["tab"] = "Tab",
        ["del"] = "Del",
        ["capslock"] = "CapsLock",
        ["pageup"] = "PgUp",
        ["pagedown"] = "PgDn",
        ["backslash"] = "\\",
        ["minus"] = "-",
        ["plus"] = "+",
    };

    public static ParsedBinding? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var rawParts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (rawParts.Length == 0) return null;

        var mods = new List<string>();
        for (int i = 0; i < rawParts.Length - 1; i++)
        {
            if (ModifierNormalize.TryGetValue(rawParts[i], out var mmMod))
            {
                if (!mods.Contains(mmMod)) mods.Add(mmMod);
            }
            else
            {
                return null;
            }
        }

        string last = rawParts[^1];
        if (ModifierNormalize.TryGetValue(last, out var modAsMain) && mods.Count == 0)
        {
            return new ParsedBinding(Array.Empty<string>(), modAsMain, true);
        }

        string normalizedKey = NormalizeKeyToken(last);
        if (string.IsNullOrEmpty(normalizedKey)) return null;
        return new ParsedBinding(mods, normalizedKey, false);
    }

    public static string NormalizeKeyToken(string token)
    {
        if (KeyNormalize.TryGetValue(token, out var mapped)) return mapped;
        if (ModifierNormalize.TryGetValue(token, out var mod)) return mod;
        return token.ToLowerInvariant();
    }

    public static string NormalizeDisplayString(string text)
    {
        var p = Parse(text);
        if (p == null) return text.Trim();
        var parts = p.Modifiers.Select(ToCanonicalName).ToList();
        parts.Add(ToCanonicalName(p.MainKey));
        return string.Join("+", parts);
    }

    private static string ToCanonicalName(string mmToken) => mmToken switch
    {
        "leftctrl" => "Ctrl",
        "rightctrl" => "RightCtrl",
        "leftshift" => "Shift",
        "rightshift" => "RightShift",
        "leftalt" => "Alt",
        "rightalt" => "RightAlt",
        "leftwin" => "Win",
        "rightwin" => "RightWin",
        "uparrow" => "Up",
        "downarrow" => "Down",
        "leftarrow" => "Left",
        "rightarrow" => "Right",
        "space" => "Space",
        "enter" => "Enter",
        "esc" => "Esc",
        "backspace" => "BackSpace",
        "tab" => "Tab",
        "del" => "Del",
        "capslock" => "CapsLock",
        "pageup" => "PageUp",
        "pagedown" => "PageDown",
        "home" => "Home",
        "end" => "End",
        "insert" => "Insert",
        "backslash" => "\\",
        "minus" => "-",
        "plus" => "=",
        _ => mmToken.Length == 1 ? mmToken.ToUpperInvariant() : char.ToUpperInvariant(mmToken[0]) + mmToken[1..]
    };

    public static string ToUiLabel(string binding)
    {
        var p = Parse(binding);
        if (p == null) return binding;
        var parts = p.Modifiers.Select(m => PrettyDisplay.GetValueOrDefault(m, m)).ToList();
        parts.Add(PrettyDisplay.GetValueOrDefault(p.MainKey, p.MainKey.ToUpperInvariant()));
        return string.Join(" + ", parts);
    }

    public static string ToComboPress(string binding, IEnumerable<string>? forbiddenBareModifiers = null)
    {
        var p = Parse(binding);
        if (p == null) return string.Empty;

        if (p.Modifiers.Count > 0)
        {
            return $"_{{{string.Join(" ", p.Modifiers)}}} +{p.MainKey}";
        }

        if (p.IsModifierOnly)
        {
            return $"+{p.MainKey}";
        }

        var forbidden = forbiddenBareModifiers?
            .Select(m => NormalizeKeyToken(m))
            .Distinct()
            .ToList() ?? [];

        return forbidden.Count > 0
            ? $"^{{{string.Join(" ", forbidden)}}} +{p.MainKey}"
            : $"+{p.MainKey}";
    }

    public static string ToComboRelease(string binding)
    {
        var p = Parse(binding);
        if (p == null) return string.Empty;
        if (p.Modifiers.Count == 0) return $"-{p.MainKey}";
        return string.Join(" | ", p.Modifiers.Select(m => $"-{m}").Prepend($"-{p.MainKey}"));
    }

    public static string ToConditionHeld(string binding)
    {
        var p = Parse(binding);
        if (p == null) return string.Empty;
        if (p.Modifiers.Count == 0) return $"_{{{p.MainKey}}}";
        return $"_{{{string.Join(" ", p.Modifiers.Append(p.MainKey))}}}";
    }

    public static string ToComboTap(string binding, IEnumerable<string>? forbiddenBareModifiers = null)
    {
        var p = Parse(binding);
        if (p == null) return string.Empty;

        string press = ToComboPress(binding, forbiddenBareModifiers);
        return string.IsNullOrEmpty(press) ? string.Empty : $"{press} -{p.MainKey}";
    }

    public static string BuildComboOrList(IEnumerable<string> bindings, IEnumerable<string>? forbiddenBareModifiers = null)
    {
        var items = bindings
            .Select(b => ToComboPress(b, forbiddenBareModifiers))
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
        return items.Count == 0 ? "none" : string.Join(" | ", items);
    }

    public static string BuildTapOrList(IEnumerable<string> bindings, IEnumerable<string>? forbiddenBareModifiers = null)
    {
        var items = bindings
            .Select(b => ToComboTap(b, forbiddenBareModifiers))
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
        return items.Count == 0 ? "none" : string.Join(" | ", items);
    }

    public static string BuildReleaseOrList(IEnumerable<string> bindings)
    {
        var items = bindings
            .Select(ToComboRelease)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
        return items.Count == 0 ? "none" : string.Join(" | ", items);
    }

    public static string? FromWpfKey(Key key)
    {
        if (key is >= Key.A and <= Key.Z) return key.ToString();
        if (key is >= Key.D0 and <= Key.D9) return ((int)(key - Key.D0)).ToString();
        if (key is >= Key.F1 and <= Key.F24) return key.ToString();
        if (key is >= Key.NumPad0 and <= Key.NumPad9) return "NumPad" + (key - Key.NumPad0);

        return key switch
        {
            Key.Space => "Space",
            Key.Return => "Enter",
            Key.Escape => "Esc",
            Key.Back => "BackSpace",
            Key.Tab => "Tab",
            Key.Delete => "Del",
            Key.Insert => "Insert",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            Key.Up => "Up",
            Key.Down => "Down",
            Key.Left => "Left",
            Key.Right => "Right",
            Key.Capital => "CapsLock",
            Key.Pause => "Pause",
            Key.Snapshot => "PrintScreen",
            Key.Apps => "Menu",
            Key.Oem3 => "`",
            Key.OemMinus => "-",
            Key.OemPlus => "=",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            Key.Oem5 => "\\",
            Key.Oem1 => ";",
            Key.Oem7 => "'",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.Oem2 => "/",
            Key.Multiply => "NumPadMultiply",
            Key.Add => "NumPadAdd",
            Key.Subtract => "NumPadSubtract",
            Key.Decimal => "NumPadDecimal",
            Key.Divide => "NumPadDivide",
            Key.LeftCtrl => "Ctrl",
            Key.RightCtrl => "RightCtrl",
            Key.LeftShift => "Shift",
            Key.RightShift => "RightShift",
            Key.LeftAlt => "Alt",
            Key.RightAlt => "RightAlt",
            Key.LWin => "Win",
            Key.RWin => "RightWin",
            _ => null
        };
    }

    public static bool IsModifierWpfKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or
        Key.LeftShift or Key.RightShift or
        Key.LeftAlt or Key.RightAlt or
        Key.LWin or Key.RWin;
}
