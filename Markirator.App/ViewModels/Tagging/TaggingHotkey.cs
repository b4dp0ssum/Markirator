using Avalonia.Input;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Markirator.App.ViewModels.Tagging;

public sealed record TaggingHotkey(string Gesture, string Name, string Value)
{
    public static IReadOnlyList<TaggingHotkey> Presets { get; } = Enumerable.Range(1, 5)
        .Select(rating => new TaggingHotkey($"Ctrl+{rating}", "UserRate", rating.ToString()))
        .ToArray();

    public static TaggingHotkey[] Load(IConfiguration configuration) =>
        configuration.GetSection("ManualTagging:Hotkeys").GetChildren()
            .Select(section => new TaggingHotkey(
                section["Gesture"] ?? "", section["Name"] ?? "", section["Value"] ?? ""))
            .ToArray();

    public static bool TryParse(string text, out KeyGesture? gesture)
    {
        gesture = null;
        try
        {
            // Enum.Parse("1") means the Key.Cancel code, not the D1 key.
            var parts = text.Split('+', StringSplitOptions.TrimEntries);
            if (parts.Length > 0 && parts[^1].Length == 1 && char.IsAsciiDigit(parts[^1][0]))
                parts[^1] = "D" + parts[^1];
            var parsed = KeyGesture.Parse(string.Join("+", parts));
            if (parsed.Key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
                return false;

            // Do not intercept normal input, arrow keys, or navigation.
            if ((parsed.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0
                && !(parsed.Key >= Key.F1 && parsed.Key <= Key.F24))
                return false;

            gesture = parsed;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool SameGesture(KeyGesture left, KeyGesture right) =>
        left.Key == right.Key && left.KeyModifiers == right.KeyModifiers;
}
