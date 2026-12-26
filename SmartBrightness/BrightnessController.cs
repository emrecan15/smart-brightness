using System;
using System.Collections.Generic;
using System.Drawing;

namespace SmartBrightness;

internal sealed record Display(string Id, string Name, Rectangle Bounds, bool Primary)
{
    public override string ToString() =>
        $"{Name} · {Bounds.Width} × {Bounds.Height}{(Primary ? " (primary)" : "")}";
}

internal sealed class BrightnessController
{
    // Keep disconnected displays for the lifetime of this session only.
    private readonly Dictionary<string, int> levels = new();
    private int defaultLevel = 50;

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
        levels.Clear();
        defaultLevel = 100;
        Paused = false;
    }
}
