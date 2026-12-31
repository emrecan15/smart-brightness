using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace SmartBrightness;

internal interface IOverlay : IDisposable
{
    nint Handle { get; }
    void Apply(Rectangle bounds, byte alpha);
    void Raise();
}

internal sealed class OverlayService(Func<IOverlay> create, Func<nint, Rectangle, nint>? findBlocker = null) : IDisposable
{
    private sealed class Entry(IOverlay window)
    {
        public readonly IOverlay Window = window;
        public Rectangle Bounds;
        public RepairLimit Limit;
    }

    private readonly Func<nint, Rectangle, nint> blocker = findBlocker ?? WindowStack.Blocker;
    private readonly Dictionary<string, Entry> windows = new();
    public bool Active => windows.Count > 0;

    public bool Reconcile(IReadOnlyList<Display> displays, BrightnessController brightness)
    {
        foreach (string id in windows.Keys.ToArray())
            if (brightness.Alpha(id) == 0 || !displays.Any(d => d.Id == id))
                Remove(id);

        bool success = true;
        foreach (var display in displays)
        {
            byte alpha = brightness.Alpha(display.Id);
            if (alpha == 0) continue;

            try
            {
                if (!windows.TryGetValue(display.Id, out var entry))
                    windows.Add(display.Id, entry = new Entry(create()));
                entry.Window.Apply(display.Bounds, alpha);
                if (entry.Bounds != display.Bounds) entry.Limit = default;
                entry.Bounds = display.Bounds;
            }
            catch (Win32Exception ex)
            {
                Trace.TraceError(ex.ToString());
                Remove(display.Id);
                success = false;
            }
        }
        return success;
    }

    public bool VerifyOrder(long now)
    {
        bool repaired = false;
        foreach (var entry in windows.Values)
        {
            if (!entry.Limit.Allow(blocker(entry.Window.Handle, entry.Bounds), now)) continue;
            try
            {
                entry.Window.Raise();
                repaired = true;
            }
            catch (Win32Exception ex) { Trace.TraceError(ex.ToString()); }
        }
        return repaired;
    }

    public bool Covers(nint control)
    {
        foreach (var entry in windows.Values)
            if (WindowStack.Above(entry.Window.Handle, control)) return true;
        return false;
    }

    private void Remove(string id)
    {
        if (windows.Remove(id, out var entry))
            entry.Window.Dispose();
    }

    public void Dispose()
    {
        foreach (var entry in windows.Values) entry.Window.Dispose();
        windows.Clear();
    }
}
