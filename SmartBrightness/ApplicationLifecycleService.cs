using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using static SmartBrightness.NativeMethods;
using static SmartBrightness.LocalizationService;

namespace SmartBrightness;

internal sealed class ApplicationLifecycleService : IDisposable
{
    private readonly SettingsService store = new(Path.Combine(
        Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SmartBrightness"));
    private AppSettings Settings => store.Values;
    private readonly StartupService startup = new(new RunRegistration(), Environment.ProcessPath ?? "");
    private readonly BrightnessController brightness;
    private readonly OverlayService overlays = new(() => new NativeOverlay());
    private readonly TrayFlyout flyout;
    private SettingsWindow? settingsWindow;
    private nint settingsHandle;
    private readonly WindowOrderService order;
    private readonly EventBatch topology;
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly TrayIcon tray;
    private readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly Hotkeys hotkeys;
    private IReadOnlyList<Display> displays = Array.Empty<Display>();
    private bool retry, dimError;
    private string language;
    private (string, bool) theme;

    public ApplicationLifecycleService(bool silent)
    {
        startup.Refresh();
        if (Settings.StartWithWindows != startup.Enabled)
        {
            Settings.StartWithWindows = startup.Enabled;
            store.Schedule();
        }
        language = Settings.Language;
        theme = (Settings.Theme, Settings.SystemAccent);
        LocalizationService.Apply(language);
        ThemeService.Apply(Settings);
        brightness = new(Settings);
        flyout = new TrayFlyout(ChangeLevel);
        order = new WindowOrderService(Recover);
        topology = new EventBatch(350, Refresh);
        tray = new TrayIcon(flyout.Handle);
        HwndSource.FromHwnd(flyout.Handle).AddHook(Message);
        hotkeys = new(Settings, new WindowHotkeys(flyout.Handle));
        flyout.LinkedToggle.Click += (_, _) =>
        {
            Settings.Linked = flyout.LinkedToggle.IsChecked == true;
            if (Settings.Linked && displays.Count > 1)
                brightness.Change(displays, true, displays[0].Id, brightness.Get(displays[0].Id));
            Apply();
            Save();
        };
        flyout.SettingsButton.Click += (_, _) => OpenSettings();
        flyout.PauseButton.Click += (_, _) => Pause();
        flyout.ResetButton.Click += (_, _) => Reset();
        store.StatusChanged += UpdateViews;
        menu.Items.Add("", null, (_, _) => Open());
        menu.Items.Add("", null, (_, _) => Pause());
        menu.Items.Add("", null, (_, _) => Reset());
        menu.Items.Add("", null, (_, _) => OpenSettings());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("", null, (_, _) => Application.Current.Shutdown());
        menu.Closed += (_, _) => Recover();
        Refresh();
        if (!silent && !Settings.StartMinimized) Application.Current.Dispatcher.BeginInvoke(Open);
    }

    public void Open()
    {
        if (retry) Refresh();
        flyout.Open(tray.Bounds);
        RaiseControls();
    }

    private void OpenSettings()
    {
        flyout.Hide();
        if (settingsWindow == null)
        {
            settingsWindow = new(Settings, startup, hotkeys, ChangeLevel);
            settingsWindow.Levels.Build(displays, brightness);
            settingsWindow.PreferencesChanged += PreferencesChanged;
            settingsWindow.Restore += () => Reset(restoreDefaults: true);
            settingsWindow.Closed += (_, _) =>
            {
                settingsWindow = null;
                settingsHandle = 0;
            };
            UpdateViews();
        }
        settingsWindow.Show();
        if (settingsHandle == 0) settingsHandle = new WindowInteropHelper(settingsWindow).Handle;
        settingsWindow.Activate();
        RaiseControls();
    }

    private void ShowMenu()
    {
        flyout.Hide();
        menu.Items[0].Text = Text("Open");
        menu.Items[1].Text = Text(brightness.Paused ? "ResumeAll" : "PauseAll");
        menu.Items[2].Text = Text("ResetAll");
        menu.Items[3].Text = Text("Settings");
        menu.Items[5].Text = Text("Exit");
        SetForegroundWindow(flyout.Handle);
        menu.Show(Forms.Cursor.Position);
    }

    private nint Message(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        // Release registrations while the HWND is still valid, before Application.Run returns.
        if (message == 0x0002) hotkeys.Dispose(); // WM_DESTROY
        if (message == TrayIcon.Callback)
        {
            if (lParam == 0x202) // WM_LBUTTONUP
            {
                if (flyout.IsVisible) flyout.Hide();
                else if (!flyout.JustDismissed) Open();
            }
            if (lParam == 0x205) ShowMenu();
        }
        if (message == 0x312 && hotkeys.Resolve((int)wParam) is { } action)
        {
            handled = true;
            if (settingsWindow?.CaptureRegistered(action) == true) return 0;
            switch (action)
            {
                case Shortcut.Reset: Reset(emergency: true); break;
                case Shortcut.Pause: Pause(); break;
                default:
                    Settings.RecoverOnLaunch = false;
                    brightness.Adjust(displays, action == Shortcut.Increase);
                    Apply();
                    Save();
                    break;
            }
        }
        if (taskbarCreated != 0 && message == taskbarCreated)
        {
            tray.Publish();
            topology.Request();
        }
        if (message is 0x1A or 0x320 or 0x31A) // settings, DWM color or theme
        {
            ThemeService.Apply(Settings);
            UpdateViews();
        }
        if (message is 0x7E or 0x2E0 or 0x1A ||
            (message == 0x218 && wParam is 7 or 18))
            topology.Request();
        return 0;
    }

    private void Refresh()
    {
        try
        {
            var next = MonitorService.Enumerate();
            retry = false;
            if (!next.SequenceEqual(displays))
            {
                brightness.Reconcile(next, Settings, displays);
                displays = next;
                Bind();
                Save();
            }
        }
        catch (Win32Exception ex)
        {
            Trace.TraceError(ex.ToString());
            if (!retry) topology.Request();
            retry = true;
        }
        Apply();
        Recover();
        if (flyout.IsVisible) flyout.Reposition(tray.Bounds);
    }

    private void Bind()
    {
        flyout.Levels.Build(displays, brightness);
        flyout.LinkedToggle.Visibility = displays.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        flyout.LinkedToggle.IsChecked = Settings.Linked;
        settingsWindow?.Levels.Build(displays, brightness);
    }

    private void PreferencesChanged()
    {
        if (Settings.Language != language)
        {
            language = Settings.Language;
            LocalizationService.Apply(language);
            Bind();
        }
        if (theme != (Settings.Theme, Settings.SystemAccent))
        {
            theme = (Settings.Theme, Settings.SystemAccent);
            ThemeService.Apply(Settings);
        }
        Save();
        UpdateViews();
    }

    private void Save()
    {
        brightness.Store(Settings);
        store.Schedule();
    }

    private void ChangeLevel(string id, int value)
    {
        Settings.RecoverOnLaunch = false;
        brightness.Change(displays, Settings.Linked, id, value);
        Apply();
        Save();
    }

    private void Pause()
    {
        brightness.Paused = !brightness.Paused;
        Apply();
    }

    private void Reset(bool emergency = false, bool restoreDefaults = false)
    {
        if (restoreDefaults) brightness.RestoreDefaults(Settings);
        else
        {
            brightness.Reset();
            Settings.RecoverOnLaunch |= emergency;
        }
        Apply();
        settingsWindow?.UpdateLabels();
        brightness.Store(Settings);
        store.Flush(reset: true);
    }

    private void Apply()
    {
        dimError = !overlays.Reconcile(displays, brightness);
        order.Enable(overlays.Active);
        UpdateViews();
        RaiseControls();
    }

    private void UpdateViews()
    {
        string notice = retry ? Text("MonitorError") : dimError ? Text("DimError") : store.Failed ? Text("SaveError") : "";
        var reset = hotkeys[Shortcut.Reset];
        flyout.Update(brightness, notice, hotkeys.Available(Shortcut.Reset)
            ? Text("ResetAll") + "  " + reset : reset.Enabled ? Text("HotkeyError") : Text("ResetAll"));
        if (settingsWindow != null)
        {
            settingsWindow.Levels.Update(brightness);
            settingsWindow.Notice.Text = notice;
        }
        string tip = string.Join(" · ", displays.Select(d => displays.Count == 1
            ? brightness.Get(d.Id) + "%"
            : DisplayLabel(d) + " " + brightness.Get(d.Id) + "%"));
        if (brightness.Paused) tip = Text("Paused") + " · " + tip;
        tray.Update("SmartBrightness — " + tip);
    }

    private bool Recover()
    {
        if (!overlays.Active || menu.Visible) return false;
        bool repaired = overlays.VerifyOrder(Environment.TickCount64);
        RaiseControls();
        return repaired;
    }

    private void RaiseControls()
    {
        if (!overlays.Active) return;
        bool settingsVisible = settingsHandle != 0 && settingsWindow?.IsVisible == true;
        if (settingsVisible && overlays.Covers(settingsHandle)) Raise(settingsHandle);
        if (flyout.IsVisible && (overlays.Covers(flyout.Handle) ||
            (settingsVisible && WindowStack.Above(settingsHandle, flyout.Handle)))) Raise(flyout.Handle);
        static void Raise(nint hwnd) => LogFailure(SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE));
    }

    public void Dispose()
    {
        store.StatusChanged -= UpdateViews;
        topology.Dispose();
        order.Dispose();
        overlays.Dispose();
        if (HwndSource.FromHwnd(flyout.Handle) is { } source)
        {
            source.RemoveHook(Message);
            hotkeys.Dispose();
        }
        tray.Dispose();
        menu.Dispose();
        store.Dispose();
    }
}
