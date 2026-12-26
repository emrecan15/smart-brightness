using Xunit;

namespace SmartBrightness.Tests;

public class HotkeyTests
{
    private sealed class Registry : IHotkeyRegistration
    {
        public Dictionary<int, BindingKey> Active { get; } = new();
        public BindingKey? Reserved { get; set; }
        public int Attempts { get; private set; }

        public bool Register(int id, BindingKey key)
        {
            Attempts++;
            return key != Reserved && !Active.ContainsValue(key) && Active.TryAdd(id, key);
        }

        public bool Remove(int id) => Active.Remove(id);
    }

    [Theory]
    [InlineData(0, 65)]
    [InlineData(2, 65)]
    [InlineData(8, 65)]
    [InlineData(3, 123)] // F12
    [InlineData(7, 0)]
    public void InvalidCombinationsDoNotReachWindows(int modifiers, int code)
    {
        var registry = new Registry();
        using var service = new Hotkeys(new(), registry);
        Assert.Equal("InvalidKey", service.Change(Shortcut.Reset, new((uint)modifiers, (uint)code)));
        Assert.Equal(4, registry.Attempts);
        Assert.Equal(Shortcut.Reset, service.Resolve(1));
        Assert.Equal(new BindingKey(3, 0x7A), registry.Active[1]);
    }

    [Fact]
    public void ExternalAndInternalConflictsKeepPreviousBinding()
    {
        var registry = new Registry { Reserved = new(6, 65) };
        using var service = new Hotkeys(new(), registry);
        var original = service[Shortcut.Increase];
        Assert.Equal("DuplicateKey", service.Change(Shortcut.Increase, service[Shortcut.Pause]));
        Assert.Equal(4, registry.Attempts);
        Assert.Equal("BusyKey", service.Change(Shortcut.Increase, registry.Reserved));
        Assert.Equal(original, registry.Active[2]);
        Assert.Equal(original, service[Shortcut.Increase]);
        Assert.Equal(Shortcut.Increase, service.Resolve(2));
    }

    [Fact]
    public void ReplacementDoesNotLeakRegistrationsOrDispatchQueuedOldIds()
    {
        var registry = new Registry();
        var service = new Hotkeys(new(), registry);
        BindingKey custom = new(6, 66);
        Assert.Null(service.Change(Shortcut.Reset, custom));
        Assert.Null(service.Resolve(1));
        Assert.Null(service.Change(Shortcut.Reset, custom));
        Assert.Equal(5, registry.Attempts);
        Assert.Equal(4, registry.Active.Count);
        Assert.Null(service.Change(Shortcut.Reset, custom with { Enabled = false }));
        Assert.False(service.Available(Shortcut.Reset));
        Assert.Equal(3, registry.Active.Count);
        Assert.Null(service.Change(Shortcut.Reset, custom));
        Assert.True(service.Available(Shortcut.Reset));
        service.Dispose();
        service.Dispose();
        Assert.Empty(registry.Active);
    }

    [Fact]
    public void StartupConflictCanBeReassignedWithoutDisturbingOtherActions()
    {
        var registry = new Registry { Reserved = BindingKey.Default(Shortcut.Increase) };
        using var service = new Hotkeys(new(), registry);
        Assert.False(service.Available(Shortcut.Increase));
        Assert.Null(service.Resolve(2));
        Assert.True(service.Available(Shortcut.Reset));
        Assert.Null(service.Change(Shortcut.Increase, new(3, 65)));
        Assert.Equal(4, registry.Active.Count);
    }

    [Fact]
    public void MalformedAndDuplicateEntriesCannotDisplaceEmergencyDefault()
    {
        var values = new AppSettings();
        values.Shortcuts[Shortcut.Reset] = new(0, 0);
        values.Shortcuts[Shortcut.Decrease] = BindingKey.Default(Shortcut.Reset);
        values.Shortcuts[Shortcut.Pause] = null!;
        values.Validate();
        var registry = new Registry();
        using var service = new Hotkeys(values, registry);
        Assert.True(service.Available(Shortcut.Reset));
        Assert.True(service.Available(Shortcut.Pause));
        Assert.False(service.Available(Shortcut.Decrease));
        Assert.Equal(3, registry.Attempts);
    }
}
