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
}
