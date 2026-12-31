using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Xunit;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness.Tests;

[Collection("Native desktop")]
public class WindowsTests
{
    [Fact]
    public void BurstsCoalesceAndCancellationStopsPendingRecovery()
    {
        int count = 0;
        using var batch = new EventBatch(10, () => count++);
        for (int i = 0; i < 500; i++) batch.Request();
        Pump();
        Assert.Equal(1, count);
        batch.Request();
        Pump();
        Assert.Equal(2, count);
        batch.Request();
        batch.Dispose();
        Pump();
        Assert.Equal(2, count);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    [Fact]
    public void RealPopupIsTransparentNonactivatingAndDestroyed()
    {
        var displays = MonitorService.Enumerate();
        Assert.Contains(displays, d => d.Primary);
        Assert.Equal(displays.Count, displays.Select(d => d.Id).Distinct().Count());
        var point = displays[0].Bounds.Location;
        point.Offset(10, 10);
        var foreground = GetForegroundWindow();
        using var overlay = new NativeOverlay();
        var hwnd = overlay.Handle;
        var bounds = new Rectangle(point, new Size(16, 16));
        for (int i = 10; i <= 99; i++)
            overlay.Apply(bounds, BrightnessController.ToAlpha(i));
        overlay.Raise();
        Assert.True(IsWindowVisible(hwnd));
        Assert.True(GetLayeredWindowAttributes(hwnd, out _, out byte alpha, out _));
        Assert.Equal(3, alpha);
        const uint required = WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | 8;
        Assert.Equal(required, GetWindowLongW(hwnd, -20) & required);
        Assert.NotEqual(hwnd, WindowFromPoint(new Point(point.X + 1, point.Y + 1)));
        Assert.Equal(foreground, GetForegroundWindow());
        overlay.Dispose();
        Assert.False(IsWindow(hwnd));
    }

    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32")] private static extern uint GetWindowLongW(nint hwnd, int index);
    [DllImport("user32")] private static extern bool GetLayeredWindowAttributes(nint hwnd, out uint key, out byte alpha, out uint flags);
}
