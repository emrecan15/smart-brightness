using System;
using System.Threading;
using System.Windows;

namespace SmartBrightness;

internal static class Startup
{
    [STAThread]
    public static void Main()
    {
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\SmartBrightness.Show.8F6F0AC4", out bool first);
        if (!first)
        {
            show.Set();
            return;
        }

        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var lifetime = new ApplicationLifecycleService();
        var wait = ThreadPool.RegisterWaitForSingleObject(show, (_, _) =>
            app.Dispatcher.BeginInvoke(lifetime.Open), null, Timeout.Infinite, false);
        try { app.Run(); }
        finally { wait.Unregister(null); }
    }
}
