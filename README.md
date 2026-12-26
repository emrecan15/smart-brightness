# SmartBrightness

SmartBrightness dims the Windows desktop below the monitor's hardware minimum. It blends black over each display without changing the monitor, gamma ramp or power settings. The percentage controls the blend and is not a calibrated luminance measurement.

## Run

Use Windows 10 or 11 x64 with the .NET 10 Desktop Runtime. Exit any legacy copy first to avoid stacking two dimmers. Launch SmartBrightness.exe. Each screen starts at **50%** as in the original application.

- Left-click the tray icon or launch again to open the controls. Choose a display and adjust its brightness from 10% to 100%. Closing the panel leaves dimming active.
- Pause removes all overlays. Resume uses the selected levels, including edits made while paused.
- **Ctrl + Alt + F11** resets every screen to 100%. If that shortcut is taken, use **Reset all monitors** in the tray menu or **Reset all** in the panel. Reset also clears disconnected display levels and sets the default for new displays to 100% until exit.
- Exit from the panel or tray. No preferences are saved. The app runs locally without network access, elevated privileges or installation services.

## Build and test

From the repository root on x64 Windows with the .NET 10 SDK, run the following in PowerShell. Initial restore needs the test packages from NuGet or a populated local cache. The application itself has no third-party packages.

```powershell
dotnet restore SmartBrightness.sln
foreach ($config in 'Debug','Release') {
    dotnet build SmartBrightness.sln -c $config --no-restore -warnaserror
    dotnet test SmartBrightness.sln -c $config --no-build
}
.\SmartBrightness\bin\Release\net10.0-windows\win-x64\SmartBrightness.exe
```

Windows CI runs both configurations. The test suite includes a small real popup and requires Windows. On an interactive desktop, exit the app and run `powershell.exe -NoProfile -File .\scripts\Smoke.ps1` for an additional two-cycle check. It temporarily dims every screen, opens the panel and drives it through UI Automation. Leave focus unchanged during the order probe.

## Why the overlay changed

The original WinForms code set TopMost once on load, covered the union of all screens and overwrote the initial opacity. It never recovered from a competing topmost window. This is a plausible explanation for reports on Windows 11. The exact original incident was not reproduced.

- **Startup** uses a session-local named event to signal the first WPF dispatcher. **ApplicationLifecycleService** owns the tray, fixed reset shortcut and display, resume and TaskbarCreated notifications. WinForms supplies tray interop and process DPI initialization. The panel is WPF.
- **MonitorService** enumerates physical pixel bounds under PerMonitorV2. It prefers a [monitor interface path](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumdisplaydevicesw) and falls back to a display name. Driver or port changes can change identities. Cloned outputs sharing a desktop region cannot have independent overlays.
- **BrightnessController** stores levels in memory. Alpha is the nearest byte to `255 × (100 − brightness) / 100`, with half values rounded up. **OverlayService** reuses surviving windows, moves resized displays and destroys unused overlays. Native failures are isolated by display and retried on subsequent changes.
- **NativeOverlay** uses a black popup with [layered click-through](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows), tool-window and no-activation styles. Slider updates change constant alpha without a render loop. **NativeMethods** holds the interop declarations.
- **WindowOrderService** groups external [WinEvents](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook) in 90 ms batches. It restores topmost order with [SetWindowPos](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowpos) and SWP_NOACTIVATE, then raises visible controls. Only hook registration failure enables an eight-second fallback. Pausing or removing the last overlay stops monitoring.

## Phase 1 validation

Local Windows 11 build 26300, SDK 10.0.405. Debug and Release each passed nine tests. Coverage includes range and alpha, topology changes with synthetic displays, independent state, cleanup and failure recovery, pause/reset, event batching and a native popup's styles, hit testing, foreground preservation and destruction.

The interactive script passed twice on the final Release build. A separate topmost test popup overtook the dimmer and the dimmer recovered without changing foreground. Other checks covered second launch, PerMonitorV2 on the panel, panel order, 50 successive slider values, pause/resume, reset, a simulated WM_HOTKEY and normal exit.

| Idle sample before opening panel | Process CPU time | Working set | Private bytes |
| --- | ---: | ---: | ---: |
| 5.013 s | 0 ms | 106.8 MiB | 55.1 MiB |
| 5.004 s | 15.625 ms | 106.7 MiB | 55.1 MiB |

These short samples measure the new process only. An older standalone copy was running separately. CPU timing has finite resolution. GPU load, long-term behavior and input latency were not measured.

### Remaining physical checks

No manual compatibility pass was performed. Repeat on Windows 10 and 11 with the legacy copy closed.

- Alt+Tab, Win+D, Start, notifications, Task Manager, virtual desktop switches and borderless fullscreen. Check dimming returns on the ordinary desktop without stealing focus. Check typing, scrolling, drag-and-drop and actual mouse dragging of the slider.
- Attach, rotate, rescale, change resolution, swap primary and unplug mixed-DPI screens, including a screen left of the primary. Check coverage, selection and retained levels.
- Sleep and resume, restart Explorer, reopen the tray and use the physical emergency shortcut. Verify a single icon, correct bounds and full brightness after exit.

Secure desktops including secure UAC prompts, protected shell surfaces and exclusive fullscreen can bypass normal desktop overlays. Virtual desktops may cloak windows. Other applications can continually reassert topmost order. SmartBrightness does not bypass those restrictions.

[MIT license](LICENSE)
