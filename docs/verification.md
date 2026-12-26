# Build and release checks

Use x64 Windows, PowerShell 7 and the .NET 10 SDK. The Windows CI workflow runs both configurations.

```powershell
dotnet restore SmartBrightness.sln
foreach ($config in 'Debug','Release') {
    dotnet build SmartBrightness.sln -c $config --no-restore -warnaserror
    dotnet test SmartBrightness.sln -c $config --no-build
}
```

The automated suite uses temporary directories, simulated registration boundaries, synthetic displays, off-screen WPF rendering and a small native test window. Test runs never write the Windows startup value.

## Interactive test

Close other SmartBrightness instances first. The smoke test dims all displays temporarily and opens windows. It directs preferences to a temporary profile, simulates tray notifications and keyboard messages, and exercises UI Automation. Leave focus unchanged during the competing-window probe. Do not change the startup switch during this test.

```powershell
powershell.exe -NoProfile -File .\scripts\Smoke.ps1
powershell.exe -NoProfile -File .\scripts\Smoke.ps1 -Stress -IdleSeconds 600
```

Use `-Executable` to test a specific installed or extracted executable. Use `-CaptureDirectory` with an existing absolute directory for app-only captures. Stress mode starts at 98% brightness, samples process and GUI counters, then exercises repeated panel opens, settings windows, brightness changes and pause cycles. Startup timing ends at the first GUI idle signal. Slider timing includes automation overhead.

## Distribution

Install Inno Setup 6 and run `./scripts/Package.ps1 -ExpectedTag v2.0.0`. Pass `-Compiler` if ISCC.exe is outside the standard locations. The script publishes an untrimmed self-contained x64 executable with native libraries extracted by the runtime. The installer, ZIP and SHA256SUMS.txt are written under `artifacts/release/2.0.0`. Compare each download with `Get-FileHash -Algorithm SHA256`.

The **Release packages** workflow accepts manual runs and version tags. It uploads workflow artifacts only. Publishing a GitHub release remains a separate manual decision. The installer and portable copy share a session-local instance signal. Exit the application before installing, updating or uninstalling. The per-user installer keeps a stable install location and preserves preferences. The uninstaller checks the exact Run command before removing it, so an unrelated portable copy retains its entry.

## Local v2.0.0 results

Windows 11 build 26300, .NET SDK 10.0.405, one physical screen. Debug and Release passed 50 tests each. Synthetic tests include 250 topology changes and two WPF monitor rows at 100%, 125% and 150% in English and Turkish.

| Sample | Working set | Private bytes | Process CPU time |
| --- | ---: | ---: | ---: |
| Phase 2, mean of two 5 s runs | 111.65 MiB | 56.2 MiB | 0 ms |
| Phase 3 Release, 600.17 s idle, end of interval | 115.7 MiB | 57.7 MiB | 203.125 ms |
| Final portable, two 5 s runs | 116.3–117.0 MiB | 58.0 MiB | 0–15.625 ms |
| Final installed, two 5 s runs | 116.4–116.8 MiB | 57.8–57.9 MiB | 0 ms |

The ten-minute run used the framework-dependent development build at 98% brightness before final registration cleanup, linked reconnect and conflict-label refinements. Working set grew from 113.3 to 115.7 MiB, private memory from 56.7 to 57.7 MiB, handles went from 979 to 973, GDI objects stayed at 26 and USER objects went from 30 to 29. Ten samples of the 16 per-process GPU engine counters reported 0% at their measurement resolution. This excludes the desktop compositor.

UI Automation increased memory use. On flyout cycles 50 and 100, working set measured 164.8 and 163.4 MiB, with 1,042 and 1,031 handles. After 5 and 20 settings open/close and pause/resume cycles it measured 189.0 and 182.9 MiB with 1,061 and 1,058 handles. These samples show no sustained increase after warmup and cannot rule out slower leaks. No forced collection or working-set trimming was used.

Both final packages passed two interactive cycles. First GUI idle took 1.29 s on first launch and 223–242 ms on repeat. Two hundred UI Automation slider changes took 411–457 ms per batch. These timings include the test harness and do not measure input-to-photon latency. The app recovered above a separate topmost popup without changing foreground. Captures were reviewed for both languages and themes. The app binaries matched across packages. The installer blocked installation while a copy was running, installed per user, reinstalled the same version, created the selected shortcuts and uninstalled cleanly. No real startup preferences were changed.

## Physical release checklist

- On Windows 10 and 11, verify physical shortcut input and conflict reporting with a second application. Check tray overflow, taskbar edges, mouse dragging, keyboard focus, Alt+Tab, Win+D, Start, notifications and Task Manager.
- Exercise fullscreen video, borderless windows, competing topmost utilities and virtual desktops. Check recovery after sleep, Explorer restart and returning from a secure desktop.
- Connect and remove physical displays. Test linked and independent levels, changing primary display, rotating and scaling at 100%, 125% and 150%, including mixed-DPI screens to the left of the primary. Compare the physical behavior with synthetic layout tests.
- In a disposable user account, enable Windows startup, sign out and back in, disable it through Windows, upgrade and uninstall. Verify settings survive and only the installed copy's startup registration is removed.

## Design limits

The tray [notification callback](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ns-shellapi-notifyicondataw) supplies icon identity and event information. It does not specify the signed [wheel delta](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mousewheel) required to distinguish scroll direction and steps. SmartBrightness does not intercept global mouse input.

Overlay recovery batches external window changes and rate-limits reorder-only events. This avoids an aggressive fight with another topmost application. The system can restrict overlays on secure desktops, protected surfaces and exclusive fullscreen applications. Startup uses a quoted per-user Run command with `--startup`. Windows controls actual startup approval. The app treats Explorer approval metadata as a read-only hint and never re-enables a missing entry without an explicit request.
