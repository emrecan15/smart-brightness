using Xunit;

namespace SmartBrightness.Tests;

public class DisplayTests
{
    private static readonly Display A = new("a", "Display 1", new(0, 0, 1920, 1080), true);
    private static readonly Display B = new("b", "Display 2", new(-1080, 0, 1080, 1920), false);
    private static readonly Display C = new("c", "Display 3", new(1920, 0, 1280, 800), false);

    [Fact]
    public void StepsClampEachConnectedDisplayAndLeaveOthersAlone()
    {
        var state = new BrightnessController();
        state.Set("a", 98);
        state.Set("b", 11);
        state.Set("c", 40);
        state.Adjust([A, B], true);
        Assert.Equal(100, state.Get("a"));
        Assert.Equal(16, state.Get("b"));
        state.Adjust([A, B], false);
        state.Adjust([A, B], false);
        Assert.Equal(90, state.Get("a"));
        Assert.Equal(10, state.Get("b"));
        Assert.Equal(40, state.Get("c"));
    }

    [Fact]
    public void LinkFollowsRemainingScreenAndPreservesDisconnectedLevels()
    {
        var values = new AppSettings { Linked = true };
        var state = new BrightnessController(values);
        state.Reconcile([A, B], values);
        state.Change([A, B], true, "b", 31);
        Assert.Equal(31, state.Get("a"));
        state.Reconcile([C, A], values);
        Assert.Equal(31, state.Get("c"));
        state.Change([C, A], true, "a", 72);
        Assert.Equal(72, state.Get("c"));
        Assert.Equal(31, state.Get("b"));
        values.Linked = false;
        state.Reconcile([A, B, C], values);
        state.Change([A, B, C], false, "a", 18);
        Assert.Equal(31, state.Get("b"));
        Assert.Equal(72, state.Get("c"));
        Assert.Equal(18, state.Get("a"));
    }

    [Fact]
    public void ReturningPrimaryCannotOverrideTheActiveLinkedLevel()
    {
        var settings = new AppSettings { Linked = true };
        var state = new BrightnessController(settings);
        state.Set("a", 10);
        state.Set("b", 86);
        state.Reconcile([A, B], settings, [B]);
        Assert.Equal(86, state.Get("a"));
        Assert.Equal(86, state.Get("b"));
    }

    [Fact]
    public void FrequentTopologyChangesDoNotCreateExtraWindowsOrChangeUnlinkedLevels()
    {
        var values = new AppSettings();
        var state = new BrightnessController(values);
        state.Set("a", 83);
        state.Set("b", 67);
        int alive = 0;
        using var overlays = new OverlayService(() =>
        {
            alive++;
            return new CountedWindow(() => alive--);
        });
        for (int i = 0; i < 250; i++)
        {
            Display[] displays = i % 2 == 0 ? [A] : [B with { Primary = true }, A with { Primary = false }];
            state.Reconcile(displays, values);
            Assert.True(overlays.Reconcile(displays, state));
            Assert.Equal(displays.Length, alive);
        }
        Assert.Equal(83, state.Get("a"));
        Assert.Equal(67, state.Get("b"));
        state.Reset();
        overlays.Reconcile([A, B], state);
        Assert.Equal(0, alive);
    }

    [Fact]
    public void NormalResetAndFactoryRestoreHaveDifferentDefaults()
    {
        var values = new AppSettings { DefaultBrightness = 37 };
        var state = new BrightnessController(values) { Paused = true };
        state.Set("a", 16);
        state.Set("b", 27);
        state.Reset();
        state.Store(values);
        Assert.False(state.Paused);
        Assert.Equal(100, values.Levels["a"]);
        Assert.Equal(100, values.Levels["b"]);
        Assert.Equal(37, values.DefaultBrightness);
        Assert.Equal(37, state.Get("new"));
        state.RestoreDefaults(values);
        state.Store(values);
        Assert.Equal(50, values.DefaultBrightness);
        Assert.Equal(50, state.Get("new"));
        Assert.All(values.Levels.Values, level => Assert.Equal(50, level));
    }

    private sealed class CountedWindow(Action release) : IOverlay
    {
        public nint Handle => 0;
        public void Apply(System.Drawing.Rectangle bounds, byte alpha) { }
        public void Raise() { }
        public void Dispose() => release();
    }
}
