using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace SmartBrightness;

internal interface IOverlay : IDisposable
{
    void Apply(Rectangle bounds, byte alpha);
    void Raise();
}

internal sealed class OverlayService(Func<IOverlay> create) : IDisposable
{
    private readonly Dictionary<string, IOverlay> windows = new();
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
                if (!windows.TryGetValue(display.Id, out var window))
                    windows.Add(display.Id, window = create());
                window.Apply(display.Bounds, alpha);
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

    public void Raise()
    {
        foreach (var window in windows.Values)
        {
            try { window.Raise(); }
            catch (Win32Exception ex) { Trace.TraceError(ex.ToString()); }
        }
    }

    private void Remove(string id)
    {
        if (windows.Remove(id, out var window))
            window.Dispose();
    }

    public void Dispose()
    {
        foreach (var window in windows.Values) window.Dispose();
        windows.Clear();
    }
}
