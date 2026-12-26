using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;

namespace SmartBrightness;

internal sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool RememberBrightness { get; set; } = true;
    public int DefaultBrightness { get; set; } = 50;
    public Dictionary<string, int> Levels { get; set; } = new();
    public string Theme { get; set; } = "System";
    public string Language { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
    public bool SystemAccent { get; set; }
    public bool Linked { get; set; }
    public bool RecoverOnLaunch { get; set; }
    public Dictionary<Shortcut, BindingKey> Shortcuts { get; set; } =
        Enum.GetValues<Shortcut>().ToDictionary(action => action, BindingKey.Default);

    public void Validate()
    {
        if (Version != 1) throw new JsonException();
        if (Theme is not ("System" or "Light" or "Dark")) Theme = "System";
        if (Language != "tr") Language = "en";
        if (DefaultBrightness is < 10 or > 100) DefaultBrightness = 50;
        Shortcuts ??= new();
        var used = new HashSet<BindingKey>();
        foreach (var action in Enum.GetValues<Shortcut>())
        {
            if (!Shortcuts.TryGetValue(action, out var key) || key is not { Valid: true })
                key = BindingKey.Default(action);
            Shortcuts[action] = key.Enabled && !used.Add(key) ? key with { Enabled = false } : key;
        }
        foreach (var key in Shortcuts.Keys.ToArray())
            if (!Enum.IsDefined(key)) Shortcuts.Remove(key);
        Levels ??= new();
        foreach (var pair in Levels.ToArray())
            if (!RememberBrightness || string.IsNullOrWhiteSpace(pair.Key) || pair.Value is < 10 or > 100)
                Levels.Remove(pair.Key);
    }
}

internal sealed class SettingsService : IDisposable
{
    private readonly string path;
    private readonly DispatcherTimer delay = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly JsonSerializerOptions options = new() { WriteIndented = true };
    private string? saved;
    private bool pending, damaged, replaceBackup;
    public AppSettings Values { get; }
    public bool Failed { get; private set; }
    public event Action? StatusChanged;

    public SettingsService(string directory)
    {
        path = Path.Combine(directory, "settings.json");
        delay.Tick += (_, _) => Flush();
        var primary = Read(path);
        Values = primary ?? Read(path + ".bak") ?? new();
        if (primary != null) saved = JsonSerializer.Serialize(Values, options);
        else if (damaged || File.Exists(path + ".bak")) Schedule();
    }

    private AppSettings? Read(string file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            var result = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file)) ?? throw new JsonException();
            result.Validate();
            return result;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            damaged = true;
            return null;
        }
    }

    public void Schedule()
    {
        pending = true;
        delay.Stop();
        delay.Start();
    }

    public void Flush(bool reset = false)
    {
        delay.Stop();
        replaceBackup |= reset;
        if (!pending && !replaceBackup) return;
        string json = JsonSerializer.Serialize(Values, options);
        string temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            if (saved != json || replaceBackup)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(temp, json);
                if (replaceBackup)
                {
                    // Replace the recovery copy first. Never back up the old dimmed state on reset.
                    File.Move(temp, path + ".bak", true);
                    File.WriteAllText(temp, json);
                }
                if (File.Exists(path))
                    File.Replace(temp, path, damaged ? path + ".corrupt" : replaceBackup ? null : path + ".bak");
                else File.Move(temp, path);
                saved = json;
                replaceBackup = damaged = false;
            }
            pending = Failed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Failed = pending = true;
            try { File.Delete(temp); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
        }
        StatusChanged?.Invoke();
    }

    public void Dispose() => Flush();
}
