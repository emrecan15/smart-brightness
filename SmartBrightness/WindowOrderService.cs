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

internal sealed class WindowOrderService : IDisposable
{
    private readonly WinEventProc callback;
    private readonly List<nint> hooks = new();
    private readonly EventBatch batch;
    private readonly DispatcherTimer fallback = new();
    private bool active;
    private long lastReorder;

    public WindowOrderService(Action recover)
    {
        batch = new EventBatch(90, recover);
        callback = OnEvent;
        fallback.Interval = TimeSpan.FromSeconds(8);
        fallback.Tick += (_, _) => batch.Request();
    }

    public void Enable(bool enabled)
    {
        if (active == enabled) return;
        active = enabled;
        if (!active)
        {
            foreach (var hook in hooks) LogFailure(UnhookWinEvent(hook));
            hooks.Clear();
            fallback.Stop();
            batch.Cancel();
            return;
        }

        // FOREGROUND, MINIMIZEEND, DESKTOPSWITCH, OBJECT_SHOW, REORDER, UNCLOAKED.
        foreach (uint kind in new uint[] { 3, 0x17, 0x20, 0x8002, 0x8004, 0x8018 })
        {
            const uint SkipOwnProcess = 2;
            var hook = SetWinEventHook(kind, kind, 0, callback, 0, 0, SkipOwnProcess);
            if (hook != 0) hooks.Add(hook);
            else
            {
                LogFailure(false);
                fallback.Start();
            }
        }
    }

    private void OnEvent(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time)
    {
        if (!active || (kind >= 0x8000 && (obj != 0 || child != 0 || GetAncestor(hwnd, 2) != hwnd)))
            return;
        // Do not fight a competing utility that continuously reasserts its own Z order.
        // Foreground, show and desktop changes still get immediate batched recovery.
        if (kind == 0x8004)
        {
            long now = Environment.TickCount64;
            if (now - lastReorder < 1000) return;
            lastReorder = now;
        }
        batch.Request();
    }

    public void Dispose() => Enable(false);
}
