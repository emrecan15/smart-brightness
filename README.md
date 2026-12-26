# SmartBrightness

SmartBrightness dims the Windows desktop below the monitor's hardware minimum. It blends black over each display without changing the monitor, gamma ramp or power settings. The percentage controls the blend and is not a calibrated luminance measurement.

## Run

Use Windows 10 or 11 x64 with the .NET 10 Desktop Runtime. Exit any legacy copy first to avoid stacking two dimmers. Launch SmartBrightness.exe. Each screen starts at **50%** as in the original application.

- Left-click the tray icon to toggle the brightness flyout. A second normal launch opens the same panel. Adjust each display from 10% to 100%. Escape or clicking outside closes the panel and leaves dimming active.
- Pause removes all overlays. Resume uses the selected levels, including edits made while paused. Pause applies to the current session.
- **Ctrl + Alt + F11** resets every screen and the new-display default to 100%. The tray menu and flyout also offer this reset. It clears remembered levels for disconnected displays, cancels the pending save and refreshes both settings and backup immediately. Use **Settings → Display → Restore brightness defaults** to return to 50%.
- Open **Settings** with the gear or the tray menu. Use **General** for startup, language and memory, **Display** for monitor levels, **Appearance** for System, Light or Dark mode and accent, and **About** for the developer, version and project links. Exit from Settings or the tray. Normal operation is offline. Opening a project link launches the default browser.

## Preferences and startup

SettingsService reads `%LocalAppData%\SmartBrightness\settings.json` before creating overlays. Schema 1 includes startup preferences, the new-display default, monitor levels, language, theme and accent choice. Initial language follows Windows UI language for Turkish and falls back to English. The default theme follows Windows with an ocean blue accent. With remembering enabled, disconnected screens retain their levels by monitor ID. Turning remembering off keeps current levels until exit and starts the next session at the configured default.

Slider changes take effect immediately. Disk writes coalesce for 450 ms and flush on graceful exit. A same-directory temporary file replaces the previous settings atomically. If parsing fails, the app attempts `settings.json.bak` and then defaults. A damaged primary is preserved as `settings.json.corrupt` on replacement.

**Start with Windows** is off by default. The switch controls a single [per-user Run value](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys) named SmartBrightness under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. It points to the quoted executable with `--startup`, which launches silently even when **Start minimized** is off. Enable it from a permanent application location. Re-register manually after moving the executable. The app never restores registration from JSON alone. It reads Explorer's optional StartupApproved metadata as a best-effort indicator of Windows-side disablement and never writes it. Windows controls the actual launch.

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

Windows CI runs both configurations. The test suite includes a small real popup and requires Windows. On an interactive desktop, exit the app and run `powershell.exe -NoProfile -File .\scripts\Smoke.ps1` for an additional two-cycle check. It temporarily dims every screen, opens the panel and drives it through UI Automation. Leave focus unchanged during testing. The script gives the child process a temporary LocalAppData directory. For PNG captures pass `-CaptureDirectory` followed by an existing absolute directory outside Git tracking. Registration tests use a stub and the interactive test leaves the Windows startup switch untouched.

## Why the overlay changed

The original WinForms code set TopMost once on load, covered the union of all screens and overwrote the initial opacity. It never recovered from a competing topmost window. This is a plausible explanation for reports on Windows 11. The exact original incident was not reproduced.

- **Startup** uses a session-local named event to signal the first WPF dispatcher. **ApplicationLifecycleService** owns the tray, fixed reset shortcut and display, resume and TaskbarCreated notifications. **TrayIcon** uses the shell's [icon rectangle](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shell_notifyicongetrect) with cursor fallback. WinForms provides the tray menu, screen geometry and process DPI initialization. **TrayFlyout** and the on-demand **SettingsWindow** share WPF monitor rows, resource dictionaries, ThemeService and LocalizationService.
- **MonitorService** enumerates physical pixel bounds under PerMonitorV2. It prefers a [monitor interface path](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumdisplaydevicesw) and falls back to a display name. Driver or port changes can change identities. Cloned outputs sharing a desktop region cannot have independent overlays.
- **BrightnessController** stores levels in memory. Alpha is the nearest byte to `255 × (100 − brightness) / 100`, with half values rounded up. **OverlayService** reuses surviving windows, moves resized displays and destroys unused overlays. Native failures are isolated by display and retried on subsequent changes.
- **NativeOverlay** uses a black popup with [layered click-through](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows), tool-window and no-activation styles. Slider updates change constant alpha without a render loop. **NativeMethods** holds the interop declarations.
- **WindowOrderService** groups external [WinEvents](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook) in 90 ms batches. It restores topmost order with [SetWindowPos](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowpos) and SWP_NOACTIVATE, then raises visible controls. Only hook registration failure enables an eight-second fallback. Pausing or removing the last overlay stops monitoring.

## Phase 2 validation

Windows 11 build 26300 with .NET SDK 10.0.405. Debug and Release each passed 29 tests. In addition to Phase 1 checks, the suite covers JSON recovery and atomic replacement, pending saves, disconnected displays, reset, startup registration and negative-coordinate positioning. Off-screen WPF tests render two synthetic monitor rows at 100%, 125% and 150% in both languages.

Two interactive Release cycles verified the startup argument, second instance, flyout tool-window style, repeated open/close via simulated tray messages, Escape and arrow messages, 50 slider updates, pause/resume, simulated emergency reset, panel order, competing topmost popup, settings tabs, live theme and language changes, restoration after restart and clean exit. Window captures on one physical display were reviewed in English and Turkish. No screenshots are tracked.

| Idle sample before opening flyout | Process CPU time | Working set | Private bytes |
| --- | ---: | ---: | ---: |
| 5.005 s | 0 ms | 111.6 MiB | 56.1 MiB |
| 5.010 s | 0 ms | 111.7 MiB | 56.3 MiB |

The working set increased about 4.9 MiB over Phase 1. Zero recorded CPU time during these short intervals is subject to timer resolution. The samples do not establish long-term CPU or memory usage.

## Phase 1 validation

Local Windows 11 build 26300, SDK 10.0.405. Debug and Release each passed nine tests. Coverage includes range and alpha, topology changes with synthetic displays, independent state, cleanup and failure recovery, pause/reset, event batching and a native popup's styles, hit testing, foreground preservation and destruction.

The interactive script passed twice on the final Release build. A separate topmost test popup overtook the dimmer and the dimmer recovered without changing foreground. Other checks covered second launch, PerMonitorV2 on the panel, panel order, 50 successive slider values, pause/resume, reset, a simulated WM_HOTKEY and normal exit.

| Idle sample before opening panel | Process CPU time | Working set | Private bytes |
| --- | ---: | ---: | ---: |
| 5.013 s | 0 ms | 106.8 MiB | 55.1 MiB |
| 5.004 s | 15.625 ms | 106.7 MiB | 55.1 MiB |

These short samples measure the new process only. An older standalone copy was running separately. CPU timing has finite resolution. GPU load, long-term behavior and input latency were not measured.

### Remaining physical checks

Repeat on Windows 10 and 11 with the legacy copy closed. Check actual login startup, Windows-side disabling, system theme changes, physical clicks on the tray icon and outside the flyout, and taskbar placement and overflow. No real startup registration was modified by the automated checks.

- Alt+Tab, Win+D, Start, notifications, Task Manager, virtual desktop switches and borderless fullscreen. Check dimming returns on the ordinary desktop without stealing focus. Check typing, scrolling, drag-and-drop and actual mouse dragging of the slider.
- Attach, rotate, rescale, change resolution, swap primary and unplug mixed-DPI screens, including a screen left of the primary. Check coverage, selection and retained levels.
- Sleep and resume, restart Explorer, reopen the tray and use the physical emergency shortcut. Verify a single icon, correct bounds and full brightness after exit.

Secure desktops including secure UAC prompts, protected shell surfaces and exclusive fullscreen can bypass normal desktop overlays. Virtual desktops may cloak windows. Other applications can continually reassert topmost order. SmartBrightness does not bypass those restrictions.

[MIT license](LICENSE)
