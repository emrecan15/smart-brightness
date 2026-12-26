using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness;

internal sealed class ApplicationLifecycleService : IDisposable
{
    private readonly BrightnessController brightness = new();
    private readonly OverlayService overlays = new(() => new NativeOverlay());
    private readonly Controls controls;
    private readonly WindowOrderService order;
    private readonly EventBatch topology;
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly Forms.NotifyIcon tray = new();
    private readonly Icon icon;
    private readonly nint hwnd;
    private readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly bool hotkey;
    private IReadOnlyList<Display> displays = Array.Empty<Display>();
    private bool retry;

    public ApplicationLifecycleService()
    {
        controls = new Controls(brightness);
        order = new WindowOrderService(Recover);
        topology = new EventBatch(350, Refresh);
        hwnd = new WindowInteropHelper(controls).EnsureHandle();
        HwndSource.FromHwnd(hwnd).AddHook(Message);
        hotkey = RegisterHotKey(hwnd, 1, 0x4003, 0x7A); // Ctrl+Alt+F11, no repeat
        controls.Hint.Text = hotkey ? "Ctrl + Alt + F11 resets all monitors."
            : "Shortcut unavailable. Right-click the tray icon to reset all monitors.";
        controls.Changed += Apply;

        using var stream = typeof(Startup).Assembly.GetManifestResourceStream("SmartBrightness.Resources.siyahLogo.ico")!;
        using var resource = new Icon(stream);
        icon = (Icon)resource.Clone();
        menu.Items.Add("Open SmartBrightness", null, (_, _) => Open());
        menu.Items.Add("Reset all monitors", null, (_, _) => controls.Reset());
        menu.Items.Add("Exit", null, (_, _) => Application.Current.Shutdown());
        menu.Closed += (_, _) => Recover();
        tray.Icon = icon;
        tray.Text = "SmartBrightness";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) Open();
        };
        tray.Visible = true;
        Refresh();
    }

    public void Open()
    {
        if (retry) Refresh();
        controls.Show();
        controls.Activate();
        RaiseControls();
    }

    private nint Message(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == 0x312 && wParam == 1) controls.Reset(); // WM_HOTKEY
        if (taskbarCreated != 0 && message == taskbarCreated)
        {
            // NotifyIcon also listens for this broadcast.
            tray.Visible = false;
            tray.Visible = true;
            topology.Request();
        }
        if (message is 0x7E or 0x2E0 or 0x1A || // DISPLAYCHANGE, DPICHANGED, SETTINGCHANGE
            (message == 0x218 && wParam is 7 or 18)) // resume
            topology.Request();
        return 0;
    }

    private void Refresh()
    {
        try
        {
            displays = MonitorService.Enumerate();
            retry = false;
            controls.Bind(displays);
            Apply();
            Recover();
        }
        catch (Win32Exception ex)
        {
            Trace.TraceError(ex.ToString());
            controls.Error.Text = "Display detection failed. Reopen to retry.";
            if (!retry) topology.Request();
            retry = true;
        }
    }

    private void Apply()
    {
        bool ok = overlays.Reconcile(displays, brightness);
        if (!retry)
            controls.Error.Text = ok ? "" : "Some displays could not be dimmed. Adjust brightness to retry.";
        order.Enable(overlays.Active);
        RaiseControls();
    }

    private void Recover()
    {
        if (menu.Visible) return;
        overlays.Raise();
        RaiseControls();
    }

    private void RaiseControls()
    {
        if (controls.IsVisible)
            LogFailure(SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE));
    }

    public void Dispose()
    {
        topology.Dispose();
        order.Dispose();
        overlays.Dispose();
        if (HwndSource.FromHwnd(hwnd) is { } source)
        {
            source.RemoveHook(Message);
            if (hotkey) LogFailure(UnregisterHotKey(hwnd, 1));
        }
        tray.Visible = false;
        tray.Dispose();
        menu.Dispose();
        icon.Dispose();
    }
}
