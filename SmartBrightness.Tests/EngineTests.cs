using System.ComponentModel;
using System.Drawing;
using Xunit;

namespace SmartBrightness.Tests;

public class EngineTests
{
    private static readonly Display A = new("a", "1", new(-1080, 0, 1080, 1920), false);
    private static readonly Display B = new("b", "2", new(0, 0, 1920, 1080), true);
    private readonly BrightnessController state = new();

    [Theory]
    [InlineData(9)]
    [InlineData(101)]
    public void InvalidChangesLeavePreviousLevel(int value)
    {
        state.Set(A.Id, 42);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Set(A.Id, value));
        Assert.Equal(42, state.Get(A.Id));
    }

    [Fact]
    public void AlphaIsNearestByteAcrossWholeRange()
    {
        for (int percent = 10; percent <= 100; percent++)
        {
            double actual = BrightnessController.ToAlpha(percent) / 255d;
            Assert.InRange(Math.Abs(actual - (100 - percent) / 100d), 0, 0.50001 / 255);
        }
    }

    [Fact]
    public void ReplugAndRotationPreserveIdentityAndOnlyReplaceRemovedWindow()
    {
        var created = new List<Window>();
        using var service = new OverlayService(() =>
        {
            var window = new Window();
            created.Add(window);
            return window;
        });
        state.Set(A.Id, 10);
        state.Set(B.Id, 80);
        service.Reconcile([A, B], state);
        Assert.Equal(A.Bounds, created[0].Bounds);
        var rotated = B with { Bounds = new(-800, -600, 800, 1280), Primary = false };
        service.Reconcile([rotated, A with { Primary = true }], state);
        Assert.Equal(2, created.Count);
        Assert.Equal(rotated.Bounds, created[1].Bounds);
        Assert.Equal(51, created[1].Alpha);
        service.Reconcile([rotated], state);
        Assert.Equal(1, created[0].Disposals);
        Assert.Equal(0, created[1].Disposals);
        service.Reconcile([A, rotated], state);
        Assert.Equal(230, created[2].Alpha);
        state.Set(A.Id, 100);
        service.Reconcile([A, rotated], state);
        Assert.Equal(1, created[2].Disposals);
        service.Dispose();
        service.Dispose();
        Assert.All(created, w => Assert.Equal(1, w.Disposals));
    }

    [Fact]
    public void PauseIsReversibleAndResetIncludesDisconnectedMonitors()
    {
        Window? current = null;
        using var service = new OverlayService(() => current = new Window());
        state.Set(A.Id, 20);
        state.Set(B.Id, 90);
        service.Reconcile([A], state);
        state.Paused = true;
        service.Reconcile([A], state);
        Assert.Equal(1, current!.Disposals);
        Assert.False(service.Active);
        state.Paused = false;
        service.Reconcile([A], state);
        Assert.Equal(204, current.Alpha);
        state.Reset();
        service.Reconcile([A, B], state);
        Assert.False(service.Active);
        Assert.Equal(100, state.Get(B.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NativeFailuresAreIsolatedAndRetried(bool duringCreation)
    {
        var bad = new Window { Fail = true };
        var good = new Window();
        int attempts = 0;
        using var service = new OverlayService(() => ++attempts switch
        {
            1 => duringCreation ? throw new Win32Exception() : bad,
            2 => good,
            _ => new Window()
        });
        Assert.False(service.Reconcile([A, B], state));
        Assert.Equal(duringCreation ? 0 : 1, bad.Disposals);
        Assert.Equal(B.Bounds, good.Bounds);
        Assert.True(service.Reconcile([A, B], state));
        Assert.Equal(3, attempts);
        Assert.Equal(0, good.Disposals);
    }

    private sealed class Window : IOverlay
    {
        public nint Handle => 0;
        public bool Fail;
        public int Disposals;
        public Rectangle Bounds;
        public byte Alpha;
        public void Apply(Rectangle bounds, byte alpha)
        {
            if (Fail) throw new Win32Exception();
            (Bounds, Alpha) = (bounds, alpha);
        }
        public void Raise() { }
        public void Dispose() => Disposals++;
    }
}
