using System;
using System.Drawing;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness;

internal static class WindowStack
{
    // Walk only the part of the stack above an overlay. HWNDs can disappear or
    // move mid-walk, so bound each pass and retry on the next notification/tick.
    private const int WalkLimit = 512;
    private const uint Previous = 3; // GW_HWNDPREV
    private const uint Topmost = 8;
    private const int ExtendedStyle = -20;
    private static readonly uint ProcessId = (uint)Environment.ProcessId;

    internal static nint Blocker(nint overlay, Rectangle bounds)
    {
        if (!IsWindowVisible(overlay) || IsIconic(overlay) || (GetWindowLongW(overlay, ExtendedStyle) & Topmost) == 0)
            return overlay;

        nint cursor = overlay;
        for (int i = 0; i < WalkLimit; i++)
        {
            cursor = GetWindow(cursor, Previous);
            if (cursor == 0 || cursor == overlay) break;
            if (!IsWindowVisible(cursor) || IsIconic(cursor)) continue;
            if (GetWindowThreadProcessId(cursor, out uint owner) == 0 || owner == ProcessId) continue;
            if (!GetWindowRect(cursor, out var rect) || !Intersects(bounds, rect)) continue;
            // A window on another virtual desktop can still have WS_VISIBLE.
            if (DwmGetWindowAttribute(cursor, 14, out uint cloaked, sizeof(uint)) == 0 && cloaked != 0)
                continue;
            return cursor;
        }
        return 0;
    }

    internal static bool Intersects(Rectangle bounds, Rect rect) =>
        rect.Left < rect.Right && rect.Top < rect.Bottom &&
        rect.Left < bounds.Right && rect.Right > bounds.Left &&
        rect.Top < bounds.Bottom && rect.Bottom > bounds.Top;

    internal static bool Above(nint candidate, nint window)
    {
        nint cursor = window;
        for (int i = 0; i < WalkLimit; i++)
        {
            cursor = GetWindow(cursor, Previous);
            if (cursor == 0 || cursor == window) break;
            if (cursor == candidate) return true;
        }
        return false;
    }
}

// Keep contention local to the offending window and display. A different
// blocker (or a later, independent incident) can be repaired immediately.
internal struct RepairLimit
{
    private nint last;
    private long retryAt;
    private long? clearSince;
    private int delay;

    public bool Allow(nint blocker, long now)
    {
        if (blocker == 0)
        {
            clearSince ??= now;
            return false;
        }
        if (clearSince.HasValue && now - clearSince.Value >= 1000) last = 0;
        clearSince = null;
        if (blocker == last && now < retryAt) return false;
        delay = blocker != last || now > retryAt + 2000 ? 250 : Math.Min(delay * 2, 8000);
        last = blocker;
        retryAt = now + delay;
        return true;
    }
}
