using System;
using System.Collections.Generic;
using System.Windows.Threading;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness;

// A bounded debounce window prevents a stream of events from starving recovery.
internal sealed class EventBatch : IDisposable
{
    private readonly DispatcherTimer timer = new(DispatcherPriority.Background);

    public EventBatch(int milliseconds, Action run)
    {
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            run();
        };
    }

    public void Request()
    {
        if (!timer.IsEnabled) timer.Start();
    }

    public void Cancel() => timer.Stop();
    public void Dispose() => Cancel();
}

// The earliest deadline wins. Incoming traffic cannot postpone a pending
// check. A watchdog pass also satisfies any events already in the queue.
internal sealed class OrderSchedule
{
    public const int Idle = 1000;
    private long reorderAfter;
    private int followUps;
    public long Due { get; private set; } = long.MaxValue;

    public void Start(long now)
    {
        Due = now + Idle;
        reorderAfter = 0;
        followUps = 0;
    }

    public void Stop() => Due = long.MaxValue;

    public void Request(long now, bool reorder)
    {
        if (Due == long.MaxValue) return;
        long target = now + 90;
        if (reorder)
        {
            target = Math.Max(target, reorderAfter);
            if (now >= reorderAfter) reorderAfter = now + 300;
        }
        Due = Math.Min(Due, target);
    }

    public void Checked(long now, bool repaired)
    {
        if (repaired) followUps = 2;
        Due = now + (followUps > 0 ? 200 : Idle);
        if (followUps > 0) followUps--;
    }
}

internal sealed class WindowOrderService : IDisposable
{
    private const uint Foreground = 3, MinimizeEnd = 0x17, DesktopSwitch = 0x20,
        Show = 0x8002, Reorder = 0x8004, Uncloaked = 0x8018;
    private static readonly uint[] Kinds = [Foreground, MinimizeEnd, DesktopSwitch, Show, Reorder, Uncloaked];
    private readonly WinEventProc callback;
    private readonly List<nint> hooks = new();
    private readonly OrderSchedule schedule = new();
    private readonly DispatcherTimer timer = new(DispatcherPriority.Background);
    private readonly Func<bool> verify;
    private bool active;
    private bool disposed;

    public WindowOrderService(Func<bool> verify)
    {
        this.verify = verify;
        callback = OnEvent;
        timer.Tick += Tick;
    }

    public void Enable(bool enabled)
    {
        if (disposed || active == enabled) return;
        active = enabled;
        if (!active)
        {
            timer.Stop();
            schedule.Stop();
            foreach (var hook in hooks) LogFailure(UnhookWinEvent(hook));
            hooks.Clear();
            return;
        }

        schedule.Start(Environment.TickCount64);
        Arm();
        foreach (uint kind in Kinds)
        {
            const uint SkipOwnProcess = 2;
            var hook = SetWinEventHook(kind, kind, 0, callback, 0, 0, SkipOwnProcess);
            if (hook != 0) hooks.Add(hook);
            else LogFailure(false);
        }
    }

    private void Arm()
    {
        timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, schedule.Due - Environment.TickCount64));
        timer.Start();
    }

    private void Tick(object? sender, EventArgs args)
    {
        timer.Stop();
        if (!active) return;
        if (Environment.TickCount64 >= schedule.Due)
        {
            bool repaired = verify();
            if (!active) return;
            schedule.Checked(Environment.TickCount64, repaired);
        }
        Arm();
    }

    internal static bool IsRelevant(uint kind, nint hwnd, int obj, int child)
    {
        // REORDER describes a container (including the desktop or OBJID_CLIENT),
        // not necessarily the top-level window that moved.
        if (kind == Reorder) return obj is 0 or -4;
        return kind < Show || (obj == 0 && child == 0 && hwnd != 0 && GetAncestor(hwnd, 2) == hwnd);
    }

    private void OnEvent(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time)
    {
        if (!active || !IsRelevant(kind, hwnd, obj, child)) return;
        long prior = schedule.Due;
        schedule.Request(Environment.TickCount64, kind == Reorder);
        if (schedule.Due < prior) Arm();
    }

    public void Dispose()
    {
        if (disposed) return;
        Enable(false);
        timer.Tick -= Tick;
        disposed = true;
    }
}
