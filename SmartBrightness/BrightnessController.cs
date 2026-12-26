using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace SmartBrightness;

internal sealed record Display(string Id, string Name, Rectangle Bounds, bool Primary);

internal sealed class BrightnessController
{
    private readonly Dictionary<string, int> levels = new();
    private int defaultLevel = 50;
    private bool recovering;

    public BrightnessController(AppSettings? settings = null)
    {
        if (settings == null) return;
        defaultLevel = settings.DefaultBrightness;
        recovering = settings.RecoverOnLaunch;
        if (settings.RememberBrightness)
            foreach (var pair in settings.Levels) Set(pair.Key, pair.Value);
    }

    public void Connect(string id) => levels.TryAdd(id, defaultLevel);

    public void Reconcile(IReadOnlyList<Display> displays, AppSettings settings,
        IReadOnlyList<Display>? previous = null)
    {
        if (displays.Count == 0) return;
        // A returning monitor may have an older remembered level and become primary.
        // Prefer a surviving linked display over that stale value.
        var reference = displays.FirstOrDefault(d => previous?.Any(old => old.Id == d.Id) == true)
            ?? displays.FirstOrDefault(d => levels.ContainsKey(d.Id)) ?? displays[0];
        int level = Get(reference.Id);
        foreach (var display in displays)
        {
            if (recovering) Set(display.Id, 100);
            else if (settings.Linked && displays.Count > 1) Set(display.Id, level);
            else Connect(display.Id);
        }
        if (recovering) settings.RecoverOnLaunch = recovering = false;
    }

    public void Adjust(IReadOnlyList<Display> displays, bool increase)
    {
        foreach (var display in displays)
            Set(display.Id, Math.Clamp(Get(display.Id) + (increase ? 5 : -5), 10, 100));
    }

    public void Change(IReadOnlyList<Display> displays, bool linked, string id, int value)
    {
        foreach (var display in displays)
            if (linked || display.Id == id) Set(display.Id, value);
    }

    public void Store(AppSettings settings)
    {
        defaultLevel = settings.DefaultBrightness;
        settings.Levels.Clear();
        if (settings.RememberBrightness)
            foreach (var pair in levels) settings.Levels[pair.Key] = pair.Value;
    }

    public bool Paused { get; set; }
    public int Get(string id) => levels.GetValueOrDefault(id, defaultLevel);
    public byte Alpha(string id) => Paused ? (byte)0 : ToAlpha(Get(id));

    public static byte ToAlpha(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(percent, 10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
        return (byte)(((100 - percent) * 255 + 50) / 100);
    }

    public void Set(string id, int percent)
    {
        _ = ToAlpha(percent);
        levels[id] = percent;
    }

    public void Reset()
    {
        foreach (var id in levels.Keys) levels[id] = 100;
        Paused = false;
    }

    public void RestoreDefaults(AppSettings settings)
    {
        settings.DefaultBrightness = defaultLevel = 50;
        settings.RecoverOnLaunch = false;
        foreach (var id in levels.Keys) levels[id] = defaultLevel;
        Paused = false;
    }
}
