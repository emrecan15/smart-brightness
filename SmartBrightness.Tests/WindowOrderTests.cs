using System.Drawing;
using System.Windows.Threading;
using Xunit;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness.Tests;

[Collection("Native desktop")]
public class WindowOrderTests
{
    private static readonly Display Left = new("left", "1", new(-1080, 0, 1080, 1920), false);
    private static readonly Display Main = new("main", "2", new(0, 0, 1920, 1080), true);

    [Fact]
    public void ClientReordersAreRelevantEvenWhenTheContainerIsNotATopLevelWindow()
    {
        const uint reorder = 0x8004, show = 0x8002;
        Assert.True(WindowOrderService.IsRelevant(reorder, 0, -4, 0));
        Assert.True(WindowOrderService.IsRelevant(reorder, 0, 0, 0));
        Assert.False(WindowOrderService.IsRelevant(reorder, 0, -8, 0));
        Assert.False(WindowOrderService.IsRelevant(show, 0, -4, 0));
        Assert.False(WindowOrderService.IsRelevant(show, 0, 0, 0));
        Assert.True(WindowOrderService.IsRelevant(0x20, 0, 0, 0));
    }

    [Fact]
    public void NoEventsStillChecksWithinOneSecondThenSettlesAfterRepair()
    {
        var schedule = new OrderSchedule();
        schedule.Start(0);
        Assert.Equal(1000, schedule.Due);
        schedule.Checked(1000, true);
        Assert.Equal(1200, schedule.Due);
        schedule.Checked(1200, false);
        Assert.Equal(1400, schedule.Due);
        schedule.Checked(1400, false);
        Assert.Equal(2400, schedule.Due);
        schedule.Stop();
        schedule.Request(1500, false);
        Assert.Equal(long.MaxValue, schedule.Due);
    }

    [Fact]
    public void SuppressedReorderIsDeferredAndBurstsCannotStarveTheCheck()
    {
        var schedule = new OrderSchedule();
        schedule.Start(0);
        schedule.Request(0, true);
        Assert.Equal(90, schedule.Due);
        schedule.Checked(90, false);
        schedule.Request(100, true);
        Assert.Equal(300, schedule.Due);
        for (int t = 101; t < 300; t++) schedule.Request(t, true);
        Assert.Equal(300, schedule.Due);
        schedule.Checked(300, false);
        schedule.Request(320, true);
        schedule.Checked(410, false);
        schedule.Request(420, true);
        schedule.Request(421, false);
        Assert.Equal(511, schedule.Due);
    }

    [Fact]
    public void CorrectOrderAndBrightnessChangesDoNotMutateZOrder()
    {
        var window = new Probe(1);
        var state = new BrightnessController();
        using var service = new OverlayService(() => window, (_, _) => 0);
        for (int i = 0; i < 300; i++)
        {
            state.Set(Main.Id, 10 + i % 90);
            service.Reconcile([Main], state);
            Assert.False(service.VerifyOrder(i * 1000));
        }
        Assert.Equal(0, window.Raises);
        Assert.False(window.Disposed);
    }

    [Fact]
    public void TaskbarsAndSpanningWindowsOnlyRepairOverlappingDisplays()
    {
        var bar = new Rect { Left = -1080, Top = 1880, Right = 0, Bottom = 1920 };
        var left = new Probe(1);
        var main = new Probe(2);
        var queue = new Queue<Probe>([left, main]);
        using var service = new OverlayService(queue.Dequeue,
            (_, bounds) => WindowStack.Intersects(bounds, bar) ? 42 : 0);
        service.Reconcile([Left, Main], new());
        Assert.True(service.VerifyOrder(0));
        Assert.Equal(1, left.Raises);
        Assert.Equal(0, main.Raises);
        bar = new Rect { Left = -100, Top = 0, Right = 600, Bottom = 300 };
        Assert.True(service.VerifyOrder(1000));
        Assert.Equal(2, left.Raises);
        Assert.Equal(1, main.Raises);
        bar.Right = bar.Left;
        Assert.False(service.VerifyOrder(2000));
    }

    [Fact]
    public void RepeatedCompetitionBacksOffWithoutBlockingADifferentWindow()
    {
        var window = new Probe(1);
        nint opponent = 17;
        using var service = new OverlayService(() => window, (_, _) => opponent);
        service.Reconcile([Main], new());
        for (int t = 0; t <= 10000; t += 10) service.VerifyOrder(t);
        Assert.InRange(window.Raises, 1, 6);
        opponent = 18;
        Assert.True(service.VerifyOrder(10001));
        Assert.False(service.VerifyOrder(10002));
        Assert.True(service.VerifyOrder(20000));
    }

    [Fact]
    public void StableOrderEndsContentionCooldownForTheSameTaskbar()
    {
        var limit = new RepairLimit();
        foreach (int time in new[] { 0, 250, 750, 1750, 3750 })
            Assert.True(limit.Allow(42, time));
        Assert.False(limit.Allow(42, 3900));
        Assert.False(limit.Allow(0, 4000));
        Assert.False(limit.Allow(0, 5000));
        Assert.True(limit.Allow(42, 5100));
    }

    [Fact]
    public void WatchdogRecoversDemotionWithoutInputAndStopsOnPauseResetAndDispose()
    {
        var state = new BrightnessController();
        var screen = Main with { Bounds = new Rectangle(10, 10, 12, 12) };
        NativeOverlay? popup = null;
        using var service = new OverlayService(() => popup = new NativeOverlay());
        int checks = 0;
        using var order = new WindowOrderService(() =>
        {
            checks++;
            return service.VerifyOrder(Environment.TickCount64);
        });
        void Apply()
        {
            Assert.True(service.Reconcile([screen], state));
            order.Enable(service.Active);
        }
        Apply();
        var handle = popup!.Handle;
        // A same-process move is not signalled by our SKIPOWNPROCESS hooks.
        Assert.True(SetWindowPos(handle, -2, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE));
        Assert.Equal(0u, GetWindowLongW(handle, -20) & 8u);
        Pump(1300);
        Assert.True(checks > 0);
        Assert.Equal(8u, GetWindowLongW(handle, -20) & 8u);
        state.Paused = true;
        Apply();
        Assert.Equal(0, popup.Handle);
        int paused = checks;
        Pump(1100);
        Assert.Equal(paused, checks);
        state.Paused = false;
        Apply();
        Pump(1150);
        Assert.True(checks > paused);
        state.Set(screen.Id, 100);
        Apply();
        int stopped = checks;
        Pump(1100);
        Assert.Equal(stopped, checks);
        state.Set(screen.Id, 50);
        Apply();
        order.Dispose();
        Pump(1100);
        Assert.Equal(stopped, checks);
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle)
            { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    private sealed class Probe(nint handle) : IOverlay
    {
        public nint Handle => handle;
        public int Raises;
        public bool Disposed;
        public void Apply(Rectangle bounds, byte alpha) { }
        public void Raise() => Raises++;
        public void Dispose() => Disposed = true;
    }
}
