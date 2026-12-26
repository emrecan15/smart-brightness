using System.Drawing;
using Xunit;

namespace SmartBrightness.Tests;

public class StartupTests
{
    private const string App = @"C:\Program Files\Smart Brightness\SmartBrightness.exe";

    private sealed class Stub : IStartupRegistration
    {
        public string? Command { get; set; }
        public bool Blocked { get; set; }
        public bool Denied { get; set; }
        public int Writes { get; private set; }
        public void Write(string? command)
        {
            if (Denied) throw new UnauthorizedAccessException();
            Writes++;
            Command = command;
        }
    }

    [Fact]
    public void RegistrationIsExplicitQuotedAndRemovable()
    {
        var stub = new Stub();
        var service = new StartupService(stub, App, _ => true);
        service.Refresh();
        Assert.Equal(0, stub.Writes);
        service.Refresh(true);
        Assert.Equal($"\"{App}\" --startup", stub.Command);
        Assert.True(service.Enabled);
        service.Refresh(false);
        Assert.Null(stub.Command);
        Assert.False(service.Enabled);
    }

    [Fact]
    public void WindowsDisableAndExternalRemovalAreRespected()
    {
        var stub = new Stub { Blocked = true, Command = $"\"{App}\" --startup" };
        var service = new StartupService(stub, App, _ => true);
        service.Refresh(true);
        Assert.False(service.Enabled);
        stub.Blocked = false;
        stub.Command = null;
        service.Refresh();
        Assert.False(service.Enabled);
        Assert.Equal(0, stub.Writes);
    }

    [Fact]
    public void StartupRejectsStaleOrTemporaryPathsAndSurvivesAccessDenial()
    {
        var stub = new Stub();
        var missing = new StartupService(stub, App, _ => false);
        missing.Refresh(true);
        Assert.True(missing.Error);
        var temp = new StartupService(stub, Path.Combine(Path.GetTempPath(), "SmartBrightness.exe"), _ => true);
        temp.Refresh(true);
        Assert.True(temp.Error);
        Assert.Equal(0, stub.Writes);
        stub.Denied = true;
        var service = new StartupService(stub, App, _ => true);
        service.Refresh(true);
        Assert.True(service.Error);
        Assert.False(service.Enabled);
    }

    [Fact]
    public void OnlyAnExplicitStartupArgumentIsSilent()
    {
        Assert.False(StartupService.IsStartup([]));
        Assert.False(StartupService.IsStartup(["--startup-test"]));
        Assert.True(StartupService.IsStartup(["--STARTUP"]));
    }

    [Fact]
    public void MovedAppOnlyRepairsTheCommandAfterExplicitOptIn()
    {
        var stub = new Stub { Command = @"C:\Old\SmartBrightness.exe --startup" };
        var service = new StartupService(stub, App, _ => true);
        service.Refresh();
        Assert.True(service.DifferentPath);
        Assert.False(service.Enabled);
        Assert.Equal(0, stub.Writes);
        service.Refresh(true);
        Assert.True(service.Enabled);
        Assert.False(service.DifferentPath);
        Assert.Equal(1, stub.Writes);
    }

    [Theory]
    [InlineData(-1850, 5)]
    [InlineData(-60, 1045)]
    [InlineData(-1919, 550)]
    [InlineData(-32, 550)]
    public void PlacementStaysInNegativeCoordinateWorkArea(int x, int y)
    {
        var work = Rectangle.FromLTRB(-1872, 48, -48, 1032);
        var p = TrayFlyout.Place(new Rectangle(x, y, 24, 24), work, 528, 300, 15);
        Assert.True(work.Contains(new Rectangle(p, new Size(528, 300))));
    }
}
