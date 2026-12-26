using Xunit;

namespace SmartBrightness.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("SmartBrightness-").FullName;
    private string FileName => Path.Combine(directory, "settings.json");
    public void Dispose() => Directory.Delete(directory, true);

    [Fact]
    public void MissingFileUsesSafeDefaultsWithoutWriting()
    {
        using var store = new SettingsService(directory);
        Assert.False(store.Values.StartWithWindows);
        Assert.True(store.Values.StartMinimized);
        Assert.Equal(50, new BrightnessController(store.Values).Get("new"));
        Assert.False(File.Exists(FileName));
    }

    [Theory]
    [InlineData("broken JSON")]
    [InlineData("null")]
    [InlineData("{\"Version\":42}")]
    public void UnreadableDataIsPreservedWhenReplaced(string json)
    {
        File.WriteAllText(FileName, json);
        using var store = new SettingsService(directory);
        Assert.Equal(50, store.Values.DefaultBrightness);
        store.Values.Language = "tr";
        store.Schedule();
        store.Flush();
        Assert.Equal(json, File.ReadAllText(FileName + ".corrupt"));
    }

    [Fact]
    public void RejectsInvalidPreferencesAndKeepsValidDisplays()
    {
        File.WriteAllText(FileName, """
            {"Theme":"Blue","Language":"it","DefaultBrightness":9,
             "Levels":{"a":9,"b":101,"c":10,"d":100,"":55}}
            """);
        using var store = new SettingsService(directory);
        Assert.Equal("System", store.Values.Theme);
        Assert.Equal("en", store.Values.Language);
        Assert.Equal(50, store.Values.DefaultBrightness);
        Assert.Equal(2, store.Values.Levels.Count);
        Assert.Equal(10, store.Values.Levels["c"]);
        Assert.Equal(100, store.Values.Levels["d"]);
    }

    [Fact]
    public void PendingPreferencesRoundTripOnShutdown()
    {
        using (var store = new SettingsService(directory))
        {
            var values = store.Values;
            values.Theme = "Dark";
            values.Language = "tr";
            values.StartWithWindows = true;
            values.StartMinimized = false;
            values.SystemAccent = true;
            for (int value = 10; value <= 78; value++)
            {
                values.DefaultBrightness = value;
                store.Schedule();
            }
            Assert.False(File.Exists(FileName));
        }
        using var next = new SettingsService(directory);
        Assert.Equal("Dark", next.Values.Theme);
        Assert.Equal("tr", next.Values.Language);
        Assert.True(next.Values.StartWithWindows);
        Assert.False(next.Values.StartMinimized);
        Assert.True(next.Values.SystemAccent);
        Assert.Equal(78, next.Values.DefaultBrightness);
        Assert.Single(Directory.GetFiles(directory));
    }

    [Fact]
    public void ReplacementRetainsPriorRevisionAndRecoversAfterCorruption()
    {
        using var store = new SettingsService(directory);
        foreach (var level in new[] { 35, 42, 42 })
        {
            store.Values.DefaultBrightness = level;
            store.Schedule();
            store.Flush();
        }
        Assert.Equal(2, Directory.GetFiles(directory).Length);
        File.WriteAllText(FileName, "{");
        using var next = new SettingsService(directory);
        Assert.Equal(35, next.Values.DefaultBrightness);
    }

    [Theory]
    [InlineData(true, 32)]
    [InlineData(false, 71)]
    public void RememberChoiceControlsRestorationIncludingDisconnectedDisplays(bool remember, int expected)
    {
        using (var store = new SettingsService(directory))
        {
            var state = new BrightnessController();
            state.Set("disconnected", 32);
            state.Connect("current");
            store.Values.DefaultBrightness = 71;
            store.Values.RememberBrightness = remember;
            state.Store(store.Values);
            Assert.Equal(50, state.Get("current"));
            Assert.Equal(71, state.Get("new"));
            store.Schedule();
        }
        using var next = new SettingsService(directory);
        var restored = new BrightnessController(next.Values);
        Assert.Equal(expected, restored.Get("disconnected"));
        Assert.Equal(71, restored.Get("new"));
        if (!remember) Assert.Empty(next.Values.Levels);
    }

    [Fact]
    public void ResetSupersedesQueuedChangesAndOldBackup()
    {
        using (var store = new SettingsService(directory))
        {
            var state = new BrightnessController();
            state.Set("old", 15);
            state.Store(store.Values);
            store.Schedule();
            store.Flush();
            state.Set("old", 10);
            state.Store(store.Values);
            store.Schedule();
            state.Reset();
            store.Values.DefaultBrightness = 100;
            state.Store(store.Values);
            store.Flush(reset: true);
        }
        foreach (var damaged in new[] { false, true })
        {
            if (damaged) File.WriteAllText(FileName, "{");
            using var next = new SettingsService(directory);
            Assert.Equal(100, new BrightnessController(next.Values).Get("old"));
        }
    }

    [Fact]
    public void FailedWriteIsRetriedWithoutLosingPendingState()
    {
        File.WriteAllText(FileName, "{}");
        using var store = new SettingsService(FileName);
        store.Values.DefaultBrightness = 60;
        store.Schedule();
        store.Flush();
        Assert.True(store.Failed);
        File.Delete(FileName);
        store.Flush();
        Assert.False(store.Failed);
        using var restored = new SettingsService(FileName);
        Assert.Equal(60, restored.Values.DefaultBrightness);
    }

    [Fact]
    public void LegacySettingsGainHotkeysAndPreserveDisconnectedScreens()
    {
        File.WriteAllText(FileName, """
            {"Version":1,"Language":"tr","DefaultBrightness":43,"Levels":{"disconnected":25}}
            """);
        using (var store = new SettingsService(directory))
        {
            Assert.Equal(new BindingKey(3, 0x7A), store.Values.Shortcuts[Shortcut.Reset]);
            Assert.False(store.Values.Linked);
            store.Values.Shortcuts[Shortcut.Pause] = new(6, 71, false);
            store.Values.Linked = true;
            store.Schedule();
        }
        using var next = new SettingsService(directory);
        Assert.Equal(new BindingKey(6, 71, false), next.Values.Shortcuts[Shortcut.Pause]);
        Assert.Equal(25, next.Values.Levels["disconnected"]);
        Assert.True(next.Values.Linked);
        Assert.Equal("tr", next.Values.Language);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void EmergencyRecoveryWorksWithEitherFileAndMemorySetting(bool remember, bool corrupt)
    {
        Display screen = new("a", "Display 1", new(0, 0, 1024, 768), true);
        using (var store = new SettingsService(directory))
        {
            store.Values.RememberBrightness = remember;
            store.Values.DefaultBrightness = 33;
            var state = new BrightnessController(store.Values);
            state.Set("a", 10);
            state.Store(store.Values);
            store.Schedule();
            store.Flush();
            state.Set("a", 15);
            state.Store(store.Values);
            store.Schedule();
            state.Reset();
            store.Values.RecoverOnLaunch = true;
            state.Store(store.Values);
            store.Flush(reset: true);
        }
        if (corrupt) File.WriteAllText(FileName, "damaged");
        using (var next = new SettingsService(directory))
        {
            var state = new BrightnessController(next.Values);
            state.Reconcile([], next.Values);
            Assert.True(next.Values.RecoverOnLaunch);
            state.Reconcile([screen], next.Values);
            Assert.Equal(100, state.Get("a"));
            Assert.False(next.Values.RecoverOnLaunch);
            Assert.Equal(33, state.Get("new"));
            state.Store(next.Values);
            next.Schedule();
        }
        using var later = new SettingsService(directory);
        Assert.Equal(remember ? 100 : 33, new BrightnessController(later.Values).Get("a"));
    }

    [Fact]
    public void NormalResetWithRememberOffOnlyAffectsCurrentSession()
    {
        using (var store = new SettingsService(directory))
        {
            store.Values.DefaultBrightness = 63;
            store.Values.RememberBrightness = false;
            var state = new BrightnessController(store.Values);
            state.Set("a", 12);
            state.Reset();
            state.Store(store.Values);
            Assert.Equal(100, state.Get("a"));
            store.Schedule();
        }
        using var next = new SettingsService(directory);
        Assert.Equal(63, new BrightnessController(next.Values).Get("a"));
        Assert.Empty(next.Values.Levels);
    }
}
