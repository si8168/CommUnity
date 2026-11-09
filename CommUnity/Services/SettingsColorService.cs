using System.Text.RegularExpressions;

namespace CommUnity;

public static class SettingsColorService
{
    private const string PreferencePrefix = "SettingsColor.";

    private static readonly string[] ColorKeys =
    [
        "SettingsBackgroundColor",
        "SettingsTextColor",
        "SettingsAccentColor",
        "SettingsDangerColor"
    ];

    public static string GetHex(string key) =>
        Preferences.Default.Get(PreferencePrefix + key, ToHex((Color)Application.Current!.Resources[key]));

    public static void ApplySavedColors()
    {
        foreach (var key in ColorKeys)
        {
            var hex = GetHex(key);
            if (IsValidHex(hex))
                Application.Current!.Resources[key] = Color.FromArgb(hex);
        }
        UpdatePlaceholderColor();
    }

    public static bool TryApplyColors(IReadOnlyDictionary<string, string> values)
    {
        if (ColorKeys.Any(key => !values.TryGetValue(key, out var hex) || !IsValidHex(hex)))
            return false;

        foreach (var key in ColorKeys)
        {
            var hex = values[key].Trim().ToUpperInvariant();
            Application.Current!.Resources[key] = Color.FromArgb(hex);
            Preferences.Default.Set(PreferencePrefix + key, hex);
        }

        UpdatePlaceholderColor();
        return true;
    }

    private static void UpdatePlaceholderColor()
    {
        var resources = Application.Current!.Resources;
        var textColor = (Color)resources["SettingsTextColor"];
        resources["SettingsPlaceholderColor"] = textColor.WithAlpha(0.5f);
    }

    private static bool IsValidHex(string? value) =>
        value is not null && Regex.IsMatch(value.Trim(), "^#[0-9a-fA-F]{6}$");

    private static string ToHex(Color color) =>
        $"#{(byte)Math.Round(color.Red * 255):X2}{(byte)Math.Round(color.Green * 255):X2}{(byte)Math.Round(color.Blue * 255):X2}";
}
