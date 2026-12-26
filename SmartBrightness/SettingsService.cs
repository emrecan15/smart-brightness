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

    public void Validate()
    {
        if (Version != 1) throw new JsonException();
        if (Theme is not ("System" or "Light" or "Dark")) Theme = "System";
        if (Language != "tr") Language = "en";
        if (DefaultBrightness is < 10 or > 100) DefaultBrightness = 50;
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
    private bool pending, damaged;
    public AppSettings Values { get; }
    public bool Failed { get; private set; }
    public event Action? StatusChanged;

    public SettingsService(string directory)
    {
        path = Path.Combine(directory, "settings.json");
        Values = Read(path) ?? Read(path + ".bak") ?? new();
        saved = damaged || !File.Exists(path) ? null : JsonSerializer.Serialize(Values, options);
        delay.Tick += (_, _) => Flush();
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
        if (!pending && !reset) return;
        string json = JsonSerializer.Serialize(Values, options);
        string temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            if (saved != json || reset)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(temp, json);
                if (File.Exists(path))
                    File.Replace(temp, path, damaged ? path + ".corrupt" : path + ".bak");
                else File.Move(temp, path);
                // A recovered backup must not reinstate pre-reset darkness.
                if (reset) File.Copy(path, path + ".bak", true);
                saved = json;
                damaged = false;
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
