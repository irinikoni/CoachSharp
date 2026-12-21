namespace CoachSharp.Core.Win32;

/// <summary>
/// Parses global shortcut strings (for example <c>"Ctrl+Alt+O"</c> or <c>"Ctrl+Shift+F9"</c>)
/// into base Win32 <c>RegisterHotKey</c> modifier flags and a virtual-key code.
/// </summary>
/// <remarks>
/// Returned <c>mods</c> excludes <see cref="MOD_NOREPEAT"/> so callers can verify exact modifier
/// flags and OR in <see cref="MOD_NOREPEAT"/> when calling Win32 <c>RegisterHotKey</c>.
/// </remarks>
public static class HotkeyParser
{
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    /// <summary>
    /// Attempts to parse a hotkey specification requiring at least one modifier
    /// (<c>Ctrl</c>/<c>Control</c>, <c>Alt</c>, <c>Shift</c>, <c>Win</c>) and exactly one key
    /// (<c>A</c>-<c>Z</c>, <c>0</c>-<c>9</c>, or <c>F1</c>-<c>F12</c>).
    /// </summary>
    public static bool TryParse(string? text, out uint mods, out uint vk)
    {
        mods = 0;
        vk = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Split('+');
        if (parts.Length < 2)
            return false;

        uint parsedMods = 0;
        uint parsedVk = 0;

        foreach (var rawPart in parts)
        {
            var token = rawPart.Trim();
            if (token.Length == 0)
                return false;

            if (TryParseModifier(token, out uint modBit))
            {
                if ((parsedMods & modBit) != 0)
                    return false;
                parsedMods |= modBit;
                continue;
            }

            if (parsedVk != 0 || !TryParseKey(token, out uint keyVk))
                return false;

            parsedVk = keyVk;
        }

        if (parsedMods == 0 || parsedVk == 0)
            return false;

        mods = parsedMods;
        vk = parsedVk;
        return true;
    }

    private static bool TryParseModifier(string token, out uint modBit)
    {
        if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("Control", StringComparison.OrdinalIgnoreCase))
        {
            modBit = MOD_CONTROL;
            return true;
        }
        if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase))
        {
            modBit = MOD_ALT;
            return true;
        }
        if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase))
        {
            modBit = MOD_SHIFT;
            return true;
        }
        if (token.Equals("Win", StringComparison.OrdinalIgnoreCase))
        {
            modBit = MOD_WIN;
            return true;
        }
        modBit = 0;
        return false;
    }

    private static bool TryParseKey(string token, out uint vk)
    {
        if (token.Length == 1)
        {
            char c = char.ToUpperInvariant(token[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                vk = c;
                return true;
            }
            vk = 0;
            return false;
        }

        if (token[0] is 'F' or 'f')
        {
            if (token.Length == 2 && token[1] is >= '1' and <= '9')
            {
                vk = 0x70u + (uint)(token[1] - '1');
                return true;
            }
            if (token.Length == 3 && token[1] == '1' && token[2] is >= '0' and <= '2')
            {
                vk = 0x79u + (uint)(token[2] - '0');
                return true;
            }
        }

        vk = 0;
        return false;
    }
}
