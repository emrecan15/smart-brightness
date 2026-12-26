using System.Collections.Generic;
using System.Windows;

namespace SmartBrightness;

internal static class LocalizationService
{
    private static readonly Dictionary<string, (string En, string Tr)> Strings = new()
    {
        ["Open"] = ("Open SmartBrightness", "SmartBrightness’ı aç"),
        ["Settings"] = ("Settings", "Ayarlar"),
        ["LinkDisplays"] = ("Link displays", "Ekranları birlikte ayarla"),
        ["Shortcuts"] = ("Shortcuts", "Kısayollar"),
        ["Increase"] = ("Increase brightness", "Parlaklığı artır"),
        ["Decrease"] = ("Decrease brightness", "Parlaklığı azalt"),
        ["TogglePause"] = ("Pause or resume", "Duraklat veya sürdür"),
        ["ShortcutHint"] = ("Select a shortcut to change it. Brightness changes by 5% on all connected displays.",
            "Değiştirmek için bir kısayol seçin. Parlaklık bağlı tüm ekranlarda %5’lik adımlarla değişir."),
        ["PressKeys"] = ("Press keys…", "Tuşlara basın…"),
        ["InvalidKey"] = ("Use two or more of Ctrl, Alt and Shift with a letter, number, arrow or F1–F11. Esc cancels.",
            "Ctrl, Alt ve Shift’ten en az ikisiyle bir harf, rakam, yön tuşu veya F1–F11 kullanın. Esc ile iptal edin."),
        ["DuplicateKey"] = ("Another SmartBrightness action uses this shortcut.", "Bu kısayol SmartBrightness’ta başka bir işlem için kullanılıyor."),
        ["BusyKey"] = ("Windows or another app is using this shortcut. Choose another.", "Bu kısayol Windows veya başka bir uygulama tarafından kullanılıyor. Başka bir kısayol seçin."),
        ["Moved"] = ("Startup points to another location. Turn it on here to update the path.", "Başlangıç kaydı başka bir konumu gösteriyor. Yolu güncellemek için buradan etkinleştirin."),
        ["Pause"] = ("Pause", "Duraklat"),
        ["Resume"] = ("Resume", "Sürdür"),
        ["PauseAll"] = ("Pause dimming", "Karartmayı duraklat"),
        ["ResumeAll"] = ("Resume dimming", "Karartmayı sürdür"),
        ["Paused"] = ("Paused", "Duraklatıldı"),
        ["Reset"] = ("Reset all", "Tümünü sıfırla"),
        ["ResetAll"] = ("Reset all monitors", "Tüm ekranları sıfırla"),
        ["Exit"] = ("Exit", "Çıkış"),
        ["General"] = ("General", "Genel"),
        ["Display"] = ("Display", "Ekran"),
        ["Screen"] = ("Display {0}", "Ekran {0}"),
        ["Primary"] = ("Main display", "Ana ekran"),
        ["Appearance"] = ("Appearance", "Görünüm"),
        ["About"] = ("About", "Hakkında"),
        ["Launch"] = ("Startup", "Başlangıç"),
        ["StartWindows"] = ("Start with Windows", "Windows ile başlat"),
        ["Minimized"] = ("Start minimized", "Simge durumunda başlat"),
        ["Preferences"] = ("Preferences", "Tercihler"),
        ["Remember"] = ("Remember brightness levels", "Parlaklık düzeylerini hatırla"),
        ["Language"] = ("Language", "Dil"),
        ["English"] = ("English", "İngilizce"),
        ["Turkish"] = ("Turkish", "Türkçe"),
        ["Connected"] = ("Connected displays", "Bağlı ekranlar"),
        ["DefaultLevel"] = ("Default brightness for new displays", "Yeni ekranlar için varsayılan parlaklık"),
        ["Restore"] = ("Restore brightness defaults", "Varsayılan parlaklığa dön"),
        ["Theme"] = ("Theme", "Tema"),
        ["System"] = ("System", "Sistem"),
        ["Light"] = ("Light", "Açık"),
        ["Dark"] = ("Dark", "Koyu"),
        ["Accent"] = ("Accent color", "Vurgu rengi"),
        ["WindowsColor"] = ("Windows accent", "Windows rengi"),
        ["Ocean"] = ("Ocean blue", "Okyanus mavisi"),
        ["Version"] = ("Version", "Sürüm"),
        ["Developer"] = ("Developer", "Geliştirici"),
        ["Repo"] = ("View on GitHub", "GitHub’da görüntüle"),
        ["License"] = ("MIT license", "MIT lisansı"),
        ["Brightness"] = ("Brightness", "Parlaklık"),
        ["Close"] = ("Close", "Kapat"),
        ["HotkeyError"] = ("Shortcut unavailable. Use Reset all.", "Kısayol kullanılamıyor. Tümünü sıfırla seçeneğini kullanın."),
        ["MonitorError"] = ("Cannot detect displays. Reopen to retry.", "Ekranlar algılanamadı. Paneli yeniden açın."),
        ["DimError"] = ("Some displays could not be dimmed.", "Bazı ekranlar karartılamadı."),
        ["SaveError"] = ("Could not save preferences.", "Tercihler kaydedilemedi."),
        ["StartError"] = ("Cannot update startup. Check the app location and permissions.", "Başlangıç ayarı değiştirilemedi. Uygulama konumunu ve izinleri kontrol edin."),
        ["Blocked"] = ("Disabled in Windows Startup Apps.", "Windows başlangıç uygulamalarında devre dışı."),
        ["LinkError"] = ("Could not open the link.", "Bağlantı açılamadı.")
    };

    public static void Apply(string language)
    {
        foreach (var (key, pair) in Strings)
            Application.Current.Resources[key] = language == "tr" ? pair.Tr : pair.En;
    }

    public static string DisplayLabel(Display display) => string.Format(Text("Screen"), display.Name.Replace("Display ", ""));
    public static string Text(string key) => (string)Application.Current.Resources[key];
}
