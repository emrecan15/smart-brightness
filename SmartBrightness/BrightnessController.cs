using System;
using System.Collections.Generic;
using System.Drawing;

namespace SmartBrightness;

internal sealed record Display(string Id, string Name, Rectangle Bounds, bool Primary);

internal sealed class BrightnessController
{
    private readonly Dictionary<string, int> levels = new();
    private int defaultLevel = 50;

    public BrightnessController(AppSettings? settings = null)
    {
        if (settings == null) return;
        defaultLevel = settings.DefaultBrightness;
        if (settings.RememberBrightness)
            foreach (var pair in settings.Levels) Set(pair.Key, pair.Value);
    }

    public void Connect(string id) => levels.TryAdd(id, defaultLevel);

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

    public void Reset(int level = 100)
    {
        _ = ToAlpha(level);
        levels.Clear();
        defaultLevel = level;
        Paused = false;
    }
}
