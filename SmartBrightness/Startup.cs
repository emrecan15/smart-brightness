using System;
using System.Threading;
using System.Windows;

namespace SmartBrightness;

internal static class Startup
{
    [STAThread]
    public static void Main(string[] args)
    {
        bool silent = StartupService.IsStartup(args);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\SmartBrightness.Show.8F6F0AC4", out bool first);
        if (!first)
        {
            if (!silent) show.Set();
            return;
        }

        using var running = new Mutex(false, @"Local\SmartBrightness.Running.8F6F0AC4");
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("Resources/Styles.xaml", UriKind.Relative) });
        using var lifetime = new ApplicationLifecycleService(silent);
        var wait = ThreadPool.RegisterWaitForSingleObject(show, (_, _) =>
            app.Dispatcher.BeginInvoke(lifetime.Open), null, Timeout.Infinite, false);
        try { app.Run(); }
        finally { wait.Unregister(null); }
    }
}
