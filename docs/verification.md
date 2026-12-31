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

Install Inno Setup 6 and run `./scripts/Package.ps1 -ExpectedTag v2.0.1`. Pass `-Compiler` if ISCC.exe is outside the standard locations. The script publishes an untrimmed self-contained x64 executable with native libraries extracted by the runtime. The installer, ZIP and SHA256SUMS.txt are written under `artifacts/release/2.0.1`. Compare each download with `Get-FileHash -Algorithm SHA256`.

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

The system can restrict overlays on secure desktops, protected surfaces and exclusive fullscreen applications. Startup uses a quoted per-user Run command with `--startup`. Windows controls actual startup approval. The app treats Explorer approval metadata as a read-only hint and never re-enables a missing entry without an explicit request.

## v2.0.1 overlay order investigation

On Windows 11 build 26300, raising an already visible topmost popup without activation produced a single [EVENT_OBJECT_REORDER](https://learn.microsoft.com/en-us/windows/win32/winauto/event-constants) with object ID −4 (OBJID_CLIENT) and child ID 0 in each of four trials. The v2.0.0 filter required object ID 0. It also discarded reorders within one second of the previous accepted reorder and only started its eight-second fallback when hook installation failed. With healthy hooks and no subsequent foreground or show event, a missed change could therefore persist indefinitely. This reproduces the desktop failure mode. It does not establish what a particular emulator, game or shell surface does.

The revised scheduler accepts window and client reorder notifications, including parent notifications. It batches normal events for 90 ms, defers repeated reorders within a 300 ms window and never moves a pending deadline later. One dispatcher timer checks at most 1,000 ms after the previous verification while dimming is active. Actual repairs schedule two follow-up checks 200 ms apart. Closing the last overlay stops the timer and removes the hooks. Dispatcher delays and desktop transitions can extend these intervals.

Each overlay checks its own visibility and topmost style, then walks at most 512 preceding windows in the [Z order](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindow). It skips this process, hidden, minimized, empty, nonintersecting and DWM-cloaked windows. Bounds are physical pixels. The check is conservative about irregular shapes and transparent windows. It does not inspect game content. A repair uses HWND_TOPMOST and SWP_NOACTIVATE. The flyout and settings are raised only when their order requires it. The same persistent challenger on one display triggers backoff from 250 ms to 8 seconds. A different challenger or a sustained clear interval resets that limit. Continuous contention can leave content above a dimmer for longer than the idle interval.

### Comparison method

Both runs used framework-dependent x64 Release builds, one monitor, 98% brightness and isolated profiles on Windows 11 build 26300 with .NET SDK 10.0.405. The baseline was commit `3340f0d`. Both used the original ten-minute stress script with process ID logging. The revised run preceded the version bump and extraction of the unchanged event predicate for a regression test. The visible primary taskbar was within the dimmer bounds and below it in one sample per build. These samples do not rule out intermittent failures.

The extended smoke probe checks the covering window's process, class, visibility, rectangle, nonzero layered alpha and relative position, and samples foreground ownership. It re-raises the visible popup with SWP_NOACTIVATE and no show flag. Coverage here refers to desktop order and geometry. Verifying the pixels composited by a game requires a separate test.

Separate local diagnostic builds counted explicit SetWindowPos calls with both NOMOVE and NOSIZE, recorded event IDs and could temporarily ignore WinEvent callbacks. These counters and switches are absent from shipped builds. Observation used 10 ms sleeps and a 1,800 ms cutoff. The comparison excludes trials interrupted by unrelated foreground changes.

| Single-display probe | v2.0.0 | Revised |
| --- | --- | --- |
| 20 non-topmost shows already below the dimmer | 20 redundant moves | 0 redundant moves |
| 10 non-activating topmost shows | 86–116 ms | 99–118 ms |
| Same visible popup re-raised four times, 1.6 s spacing | 4 timeouts | 107–108 ms |
| Five shows with WinEvent callbacks suppressed | 5 timeouts | 273–872 ms |
| Alternating two visible popups, 350 ms between trials | 10 timeouts in 10 valid trials | 20/20 covered in 44–104 ms |

The alternating test promoted one of two visible windows without requesting activation. Of 20 baseline attempts, seven had a foreground change and three more lacked an observed overtake. All 20 revised attempts overtook the dimmer and recovered with unchanged foreground. Separately, 20 thread-local active-window switches between two ordinary windows kept both builds covered on every sample. Windows did not grant the test windows foreground, so this does not exercise physical Alt+Tab.

The callback-suppression row uses a completed five-trial run. A separate run had four recoveries and an unrelated foreground change during the fifth trial. With the same test popup deliberately reasserting order 300 ms after each recovery, one retry exceeded the 1,800 ms cutoff as backoff increased. SmartBrightness cannot guarantee precedence over another topmost process.

### Idle and UI stress measurements

| Idle metric | v2.0.0 | Revised |
| --- | ---: | ---: |
| Elapsed time | 600.141 s | 600.132 s |
| Process CPU time | 156.250 ms | 171.875 ms |
| Mean CPU as a fraction of one logical core | 0.026% | 0.029% |
| Working set (MiB) | 113.2 → 114.6 | 113.4 → 115.9 |
| Private bytes (MiB) | 56.5 → 56.8 | 56.4 → 57.8 |
| Process handles | 979 → 968 | 979 → 968 |
| GDI objects | 26 → 26 | 26 → 26 |
| USER objects | 30 → 29 | 31 → 30 |
| Maximum reported GPU engine use | 0% | 0% |

The CPU delta was 15.625 ms in ten minutes. Each build had ten samples of 16 process GPU engine counters using `Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine`. Integer percentages can hide small loads and exclude compositor work. One run per build cannot establish a long-term trend.

### Verification results

Debug and Release each passed 58 tests with zero build warnings or errors. Both standard interactive cycles passed before the version bump, including six popup show and reorder pairs with the panel hidden, open or in settings. The local x64 installer and portable ZIP were built and their SHA-256 checksums verified. The installed copy was left at v2.0.0.

After 100 flyout opens in the original stress harness, handles/GDI/USER were 1,031/32/45 on the baseline and 1,031/32/46 on the revision. Working set was 162.1 vs 167.3 MiB and private bytes were 103.1 vs 108.1 MiB. The revised ten-minute run then lost the flyout during UI Automation. A separate traced run completed both cycles and ended 20 settings and pause iterations at 1,058/36/49 and 186.5/126.8 MiB, compared with 1,058/36/47 and 185.5/126.7 MiB on the baseline. The repeat omitted the long idle period. Some interactive attempts lost the panel or detected a foreground change. The cause of those interruptions was not isolated. No game FPS benchmark was available.

The final extracted v2.0.1 portable package completed both extended stress cycles, including 100 flyout openings, 20 settings and pause iterations, and all six coverage probes without a foreground change. Show latency ranged from 105 to 114 ms and reorder latency from 89 to 104 ms.

### Additional physical checks

On Windows 10 and 11, leave the mouse idle and switch between ordinary apps, a windowed emulator and a borderless game. Check coverage before clicking the game. Repeat while moving the taskbar, revealing an auto-hidden bar, changing primary display, waking from sleep, restarting Explorer and switching virtual desktops. Check each active monitor independently, including a monitor at 100%. The tray menu should close normally, the controls should remain above their dimmers and foreground ownership should stay with the selected app. Compare game FPS only with a repeatable local benchmark.
