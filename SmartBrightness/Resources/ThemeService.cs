using Microsoft.Win32;
using System;
using System.Windows;
using System.Windows.Media;

namespace SmartBrightness;

internal static class ThemeService
{
    private static ResourceDictionary? palette;
    public static bool LightTaskbar { get; private set; }
    private static bool ReadLight(string key)
    {
        try
        {
            using var preferences = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return preferences?.GetValue(key) is not 0;
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return true;
        }
    }

    public static void Apply(AppSettings settings)
    {
        var resources = Application.Current.Resources;
        LightTaskbar = ReadLight("SystemUsesLightTheme");
        bool light = settings.Theme == "Light" || settings.Theme == "System" && ReadLight("AppsUseLightTheme");
        var uri = new Uri(light ? "Resources/Light.xaml" : "Resources/Dark.xaml", UriKind.Relative);
        if (palette?.Source != uri)
        {
            if (palette != null) resources.MergedDictionaries.Remove(palette);
            palette = new ResourceDictionary { Source = uri };
            resources.MergedDictionaries.Add(palette);
        }
        Color accent = settings.SystemAccent ? SystemColors.AccentColor :
            light ? Color.FromRgb(0, 104, 157) : Color.FromRgb(90, 202, 251);
        accent.A = 255;
        // Limit accent luminance for legibility on both surfaces.
        double luminance = (accent.R * .299 + accent.G * .587 + accent.B * .114);
        double target = light ? Math.Min(115, luminance) : Math.Max(175, luminance);
        byte Adjust(byte value) => (byte)Math.Clamp(value + target - luminance, 0, 255);
        var color = Color.FromRgb(Adjust(accent.R), Adjust(accent.G), Adjust(accent.B));
        resources["AccentBrush"] = new SolidColorBrush(color);
        resources["Tint"] = new SolidColorBrush(Color.FromArgb(30, color.R, color.G, color.B));
    }
}
