namespace AnTiltOte.Engine;

public readonly record struct ParsedHotkey(uint Modifiers, uint VirtualKey, string NormalizedDisplay);

/// <summary>
/// Parses human-friendly hotkey labels (e.g. "Alt+A", "Alt+Shift+A", "Shift+Q", "F9")
/// into Win32 RegisterHotKey modifiers and virtual key codes.
/// </summary>
public static class HotkeyParser
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const uint ModNoRepeat = 0x4000;

    private static readonly Dictionary<string, (uint Vk, string Display)> NamedKeys =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["F1"] = (0x70, "F1"), ["F2"] = (0x71, "F2"), ["F3"] = (0x72, "F3"),
            ["F4"] = (0x73, "F4"), ["F5"] = (0x74, "F5"), ["F6"] = (0x75, "F6"),
            ["F7"] = (0x76, "F7"), ["F8"] = (0x77, "F8"), ["F9"] = (0x78, "F9"),
            ["F10"] = (0x79, "F10"), ["F11"] = (0x7A, "F11"), ["F12"] = (0x7B, "F12"),
            ["SPACE"] = (0x20, "Space"),
            ["TAB"] = (0x09, "Tab"),
            ["ENTER"] = (0x0D, "Enter"),
            ["ESC"] = (0x1B, "Esc"),
            ["ESCAPE"] = (0x1B, "Esc"),
            ["INSERT"] = (0x2D, "Insert"),
            ["DELETE"] = (0x2E, "Delete"),
            ["HOME"] = (0x24, "Home"),
            ["END"] = (0x23, "End"),
            ["PAGEUP"] = (0x21, "PageUp"),
            ["PAGEDOWN"] = (0x22, "PageDown"),
            ["PAUSE"] = (0x13, "Pause"),
            ["SCROLLLOCK"] = (0x91, "ScrollLock"),
            ["="] = (0xBB, "="),
            ["PLUS"] = (0xBB, "="),
            ["-"] = (0xBD, "-"),
            ["MINUS"] = (0xBD, "-"),
            ["`"] = (0xC0, "`"),
            ["OEM3"] = (0xC0, "`"),
            ["["] = (0xDB, "["),
            ["]"] = (0xDD, "]")
        };

    public static bool TryParse(string? spec, out ParsedHotkey result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(spec))
        {
            return false;
        }

        string[] parts = spec.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        uint mods = ModNoRepeat;
        bool hasCtrl = false, hasAlt = false, hasShift = false;
        string? keyToken = null;

        foreach (string rawPart in parts)
        {
            string lower = rawPart.ToLowerInvariant();
            if (lower is "ctrl" or "control")
            {
                mods |= ModControl;
                hasCtrl = true;
            }
            else if (lower == "alt")
            {
                mods |= ModAlt;
                hasAlt = true;
            }
            else if (lower == "shift")
            {
                mods |= ModShift;
                hasShift = true;
            }
            else
            {
                keyToken = rawPart;
            }
        }

        if (string.IsNullOrWhiteSpace(keyToken))
        {
            return false;
        }

        uint vk;
        string keyDisplay;
        if (NamedKeys.TryGetValue(keyToken, out (uint Vk, string Display) named))
        {
            vk = named.Vk;
            keyDisplay = named.Display;
        }
        else if (keyToken.Length == 1)
        {
            char c = char.ToUpperInvariant(keyToken[0]);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            {
                vk = c;
                keyDisplay = c.ToString();
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        List<string> displayParts = [];
        if (hasCtrl) displayParts.Add("Ctrl");
        if (hasAlt) displayParts.Add("Alt");
        if (hasShift) displayParts.Add("Shift");
        displayParts.Add(keyDisplay);

        result = new ParsedHotkey(mods, vk, string.Join("+", displayParts));
        return true;
    }

    public static bool TryParseSingleVirtualKey(string? spec, out uint virtualKey)
    {
        virtualKey = 0;
        if (!TryParse(spec, out ParsedHotkey parsed))
        {
            return false;
        }
        virtualKey = parsed.VirtualKey;
        return true;
    }

    /// <summary>
    /// Checks whether a configured hold hotkey (single key like "F9" OR modifier combo like "Alt+E" / "Ctrl+F9")
    /// is currently held down.
    /// </summary>
    public static bool IsHotkeyHeld(string? spec, Func<int, bool> isKeyDown)
    {
        if (!TryParse(spec, out ParsedHotkey parsed) || parsed.VirtualKey == 0)
        {
            return false;
        }

        if (!isKeyDown((int)parsed.VirtualKey))
        {
            return false;
        }

        if ((parsed.Modifiers & ModControl) != 0 && !isKeyDown(0x11)) return false; // VK_CONTROL
        if ((parsed.Modifiers & ModAlt) != 0 && !isKeyDown(0x12)) return false;     // VK_MENU
        if ((parsed.Modifiers & ModShift) != 0 && !isKeyDown(0x10)) return false;   // VK_SHIFT
        return true;
    }
}
