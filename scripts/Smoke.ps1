# Run on an interactive Windows desktop after building Release. Temporarily dims all screens.
param([string]$CaptureDirectory, [string]$Executable, [switch]$Stress, [int]$IdleSeconds = 5)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class OrderProbe {
    [DllImport("user32")] public static extern uint GetGuiResources(IntPtr process, uint kind);
    public static void Hotkey(IntPtr hwnd, int id) {
        PostMessageW(hwnd, 0x312, new IntPtr(id), new IntPtr(((0x7B-id)<<16)|3));
    }
    [DllImport("user32")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr hwnd, out System.Drawing.Rectangle rect);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(uint ex, string type, string title, uint style,
        int x, int y, int w, int h, IntPtr owner, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32")] static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr hwnd, uint direction);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte alpha, out uint flags);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string title);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);
    [DllImport("user32")] static extern uint GetWindowLongW(IntPtr hwnd, int index);
    public static void CheckToolWindow(IntPtr hwnd) {
        uint style = GetWindowLongW(hwnd, -20);
        if ((style & 0x40080) != 0x80) throw new Exception("Flyout is not a tool window");
    }
    [DllImport("user32")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    public static void Key(IntPtr panel, int key) {
        PostMessageW(panel, 0x100, new IntPtr(key), new IntPtr(1));
        PostMessageW(panel, 0x101, new IntPtr(key), new IntPtr(0xC0000001));
    }
    public static void TrayClick(IntPtr panel) {
        PostMessageW(panel, 0x8001, new IntPtr(1), new IntPtr(0x202));
    }
    public static void CheckPanel(IntPtr panel, int pid) {
        if (!IsWindowVisible(panel)) throw new Exception("Panel was dismissed");
        if (!AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(panel), new IntPtr(-4)))
            throw new Exception("Panel is not PerMonitorV2");
        if (DimmerAbove(panel, pid)) throw new Exception("Panel behind dimmer");
    }
    public static void WaitForDimming(int pid, bool expected) {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        do {
            bool present = false;
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "SmartBrightness.Dimmer", null)) != IntPtr.Zero) {
                int owner;
                GetWindowThreadProcessId(h, out owner);
                if (owner == pid && IsWindowVisible(h)) { present = true; break; }
            }
            if (present == expected) return;
            System.Threading.Thread.Sleep(20);
        } while (clock.ElapsedMilliseconds < 2000);
        throw new Exception("Timed out waiting for dimming state " + expected);
    }
    public static void ResetMessage(IntPtr panel) {
        if (!PostMessageW(panel, 0x312, new IntPtr(1), new IntPtr(0x007A0003)))
            throw new Exception("Cannot post simulated WM_HOTKEY");
    }

    static bool DimmerAbove(IntPtr probe, int pid, bool requireBounds = false) {
        var name = new StringBuilder(100);
        IntPtr h = probe;
        for (int i=0; i<1000; i++) {
            h = GetWindow(h, 3); // GW_HWNDPREV
            if (h == IntPtr.Zero) break;
            int owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner != pid || !IsWindowVisible(h) || GetClassName(h, name, 100)==0
                || name.ToString()!="SmartBrightness.Dimmer") continue;
            if (!requireBounds) return true;
            System.Drawing.Rectangle a, b; // GetWindowRect returns left/top/right/bottom
            uint key, flags;
            byte alpha;
            if (GetWindowRect(h, out a) && GetWindowRect(probe, out b) &&
                a.X <= b.X && a.Y <= b.Y && a.Width >= b.Width && a.Height >= b.Height &&
                GetLayeredWindowAttributes(h, out key, out alpha, out flags) &&
                (flags & 2) != 0 && alpha > 0) return true;
        }
        return false;
    }
    static long WaitForCoverage(IntPtr probe, int pid, IntPtr focus) {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        if (DimmerAbove(probe, pid, true)) throw new Exception("Probe did not overtake dimmer");
        while (!DimmerAbove(probe, pid, true)) {
            if (GetForegroundWindow()!=focus) throw new Exception("Foreground changed during recovery");
            if (clock.ElapsedMilliseconds > 1800) throw new Exception("No covering dimmer after 1800 ms");
            System.Threading.Thread.Sleep(10);
        }
        if (GetForegroundWindow()!=focus) throw new Exception("Foreground changed");
        return clock.ElapsedMilliseconds;
    }
    public static string Verify(int pid) {
        var focus = GetForegroundWindow();
        var zero = IntPtr.Zero;
        // Tiny topmost, non-activating tool window in the test process.
        var probe = CreateWindowEx(0x08000088, "STATIC", "", 0x90000000,
            4, 4, 12, 12, zero, zero, zero, zero);
        if (probe == zero) throw new Exception("Cannot create probe");
        try {
            long shown = WaitForCoverage(probe, pid, focus);
            // Reorder the same visible popup without SHOW, activation or input.
            System.Threading.Thread.Sleep(300);
            if (!SetWindowPos(probe, new IntPtr(-1), 0, 0, 0, 0, 0x13)) throw new Exception("Reorder failed");
            long reordered = WaitForCoverage(probe, pid, focus);
            return "Coverage latency (ms): show=" + shown + ", reorder=" + reordered;
        } finally { DestroyWindow(probe); }
    }
}
'@ -ReferencedAssemblies System.Drawing
[void][OrderProbe]::SetProcessDpiAwarenessContext([IntPtr](-4))
if (!$Executable) { $Executable = "$PSScriptRoot\..\SmartBrightness\bin\Release\net10.0-windows\win-x64\SmartBrightness.exe" }
$exe = (Resolve-Path -LiteralPath $Executable).Path
if (Get-Process SmartBrightness -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
    throw 'Exit the Release build before testing.'
}
$existing = $null
if ([Threading.EventWaitHandle]::TryOpenExisting('Local\SmartBrightness.Show.8F6F0AC4', [ref]$existing)) {
    $existing.Dispose()
    throw 'Another WPF instance is running.'
}

function Find-ControlById($window, $id) {
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    $control = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    if (!$control) { throw "Missing control $id" }
    return $control
}
function Invoke-ControlButton($window, $id) {
    $button = Find-ControlById $window $id
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 150
}

function Save-WindowImage($window, $name) {
    if (!$CaptureDirectory) { return }
    Start-Sleep -Milliseconds 400
    $handle = [IntPtr]$window.Current.NativeWindowHandle
    $rect = [Drawing.Rectangle]::Empty
    if (![OrderProbe]::GetWindowRect($handle, [ref]$rect)) { throw 'Cannot read window bounds' }
    Write-Output "$name $rect"
    $bitmap = [Drawing.Bitmap]::new(($rect.Width - $rect.X), ($rect.Height - $rect.Y))
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    try {
        if (![OrderProbe]::PrintWindow($handle, $dc, 2)) { throw 'Capture failed' }
    } finally { $graphics.ReleaseHdc($dc); $graphics.Dispose() }
    $bitmap.Save((Join-Path $CaptureDirectory "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}
function Find-AppWindow($id) {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 100
        $match = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $filter) |
            Where-Object { $_.Current.AutomationId -eq $id } | Select-Object -First 1
        if ($match -and [OrderProbe]::IsWindowVisible([IntPtr]$match.Current.NativeWindowHandle)) { return $match }
    }
    throw "Missing window $id during $stage"
}
function Select-Option($window, $id) {
    $option = Find-ControlById $window $id
    $option.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 200
}
function Write-Usage($stage) {
    $app.Refresh()
    Write-Output ("{0}: handles={1}, GDI={2}, USER={3}, WS={4:N1} MiB, private={5:N1} MiB, CPU={6} ms" -f $stage,
        $app.HandleCount, [OrderProbe]::GetGuiResources($app.Handle, 0), [OrderProbe]::GetGuiResources($app.Handle, 1),
        ($app.WorkingSet64 / 1MB), ($app.PrivateMemorySize64 / 1MB), ($app.TotalProcessorTime - $cpu).TotalMilliseconds)
}
$profileRoot = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$directory = [IO.Directory]::CreateDirectory((Join-Path $profileRoot 'SmartBrightness'))
$file = Join-Path $directory.FullName 'settings.json'
$initial = if ($Stress) { 98 } else { 50 }
@{Language='en';Theme='Light';DefaultBrightness=$initial} | ConvertTo-Json | Set-Content $file -Encoding ASCII
$original = $env:LOCALAPPDATA
try {
$env:LOCALAPPDATA = $profileRoot
foreach ($cycle in 1..2) {
    $stage = "startup $cycle"
    $launch = [Diagnostics.Stopwatch]::StartNew()
    $app = Start-Process -FilePath $exe -ArgumentList '--startup' -PassThru -WindowStyle Hidden
    try {
        if (!$app.WaitForInputIdle(10000)) { throw 'Startup timeout' }
        Write-Output "Launch to first GUI idle: $($launch.ElapsedMilliseconds) ms"
        Start-Sleep -Seconds 2
        if ($app.HasExited) { throw "Startup failed $($app.ExitCode)" }
        $app.Refresh()
        $cpu = $app.TotalProcessorTime
        $watch = [Diagnostics.Stopwatch]::StartNew()
        Write-Usage 'Idle start'
        $remaining = if ($cycle -eq 1) { $IdleSeconds } else { 5 }
        while ($remaining -gt 0) {
            $seconds = [Math]::Min($remaining, 60)
            Start-Sleep -Seconds $seconds
            $remaining -= $seconds
            Write-Usage "Idle $([int]$watch.Elapsed.TotalSeconds)s"
        }
        $app.Refresh()
        [pscustomobject]@{
            Cycle = $cycle
            WallMs = $watch.ElapsedMilliseconds
            CpuMs = ($app.TotalProcessorTime - $cpu).TotalMilliseconds
            WorkingSetMiB = [Math]::Round($app.WorkingSet64 / 1MB, 1)
            PrivateMiB = [Math]::Round($app.PrivateMemorySize64 / 1MB, 1)
        }
        $filter = [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $app.Id)
        $root = [System.Windows.Automation.AutomationElement]::RootElement
        if ($root.FindAll([System.Windows.Automation.TreeScope]::Children, $filter) |
            Where-Object { $_.Current.AutomationId -eq 'TrayFlyout' }) { throw 'Startup was not silent' }
        [OrderProbe]::Verify($app.Id)
        Write-Output "Recovered above competing topmost window without changing foreground"
        $other = Start-Process -FilePath $exe -PassThru -WindowStyle Hidden
        if (!$other.WaitForExit(5000) -or $other.ExitCode) { throw 'Second launch failed' }
        $panel = Find-AppWindow TrayFlyout
        $handle = [IntPtr]$panel.Current.NativeWindowHandle
        [OrderProbe]::CheckToolWindow($handle)
        [OrderProbe]::Key($handle, 27)
        Start-Sleep -Milliseconds 300
        $count = if ($Stress -and $cycle -eq 1) { 101 } else { 4 }
        foreach ($iteration in 1..$count) {
            $stage = "flyout $iteration"
            if ([OrderProbe]::IsWindowVisible($handle)) { throw 'Flyout failed to dismiss' }
            [OrderProbe]::TrayClick($handle)
            $panel = Find-AppWindow TrayFlyout
            if ($iteration % 25 -eq 0) { Write-Usage "Flyout $iteration" }
            if ($iteration -lt $count) {
                [OrderProbe]::TrayClick($handle)
                Start-Sleep -Milliseconds 300
            }
        }
        Save-WindowImage $panel "flyout-$cycle"
        $slider = (Find-ControlById $panel Level).GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
        if ($cycle -eq 1 -and $slider.Current.Value -ne $initial) { throw 'Incorrect first-run brightness' }
        if ($cycle -eq 2 -and $slider.Current.Value -ne 65) { throw 'Level not restored' }
        $before = $slider.Current.Value
        [OrderProbe]::Key($handle, 39)
        Start-Sleep -Milliseconds 150
        if ($slider.Current.Value -ne ($before + 1)) { throw 'Arrow key failed' }
        $slider.SetValue(85)
        [OrderProbe]::Hotkey($handle, 2)
        Start-Sleep -Milliseconds 150
        if ($slider.Current.Value -ne 90) { throw 'Increase failed' }
        [OrderProbe]::Hotkey($handle, 3)
        Start-Sleep -Milliseconds 150
        if ($slider.Current.Value -ne 85) { throw 'Decrease failed' }
        $adjust = [Diagnostics.Stopwatch]::StartNew()
        foreach ($i in 1..200) { $slider.SetValue(80 + (($i-1) % 20)) }
        Write-Output "200 UI Automation slider changes in $($adjust.ElapsedMilliseconds) ms"
        if ($Stress -and $cycle -eq 1) {
            foreach ($i in 1..20) {
                $stage = "settings and pause $i"
                [OrderProbe]::Hotkey($handle, 4)
                [OrderProbe]::WaitForDimming($app.Id, $false)
                [OrderProbe]::Hotkey($handle, 4)
                [OrderProbe]::WaitForDimming($app.Id, $true)
                [OrderProbe]::CheckPanel($handle, $app.Id)
                Invoke-ControlButton $panel SettingsButton
                $window = Find-AppWindow SettingsWindow
                Invoke-ControlButton $window CloseButton
                Start-Sleep -Milliseconds 150
                [OrderProbe]::TrayClick($handle)
                $panel = Find-AppWindow TrayFlyout
                if ($i % 5 -eq 0) { Write-Usage "Settings and pause $i" }
            }
        }
        $stage = "panel controls"
        [OrderProbe]::Verify($app.Id)
        [OrderProbe]::CheckPanel([IntPtr]$panel.Current.NativeWindowHandle, $app.Id)
        Invoke-ControlButton $panel PauseButton
        [OrderProbe]::WaitForDimming($app.Id, $false)
        if ((Find-ControlById $panel PauseButton).Current.Name -notin 'Resume',('S' + [char]252 + 'rd' + [char]252 + 'r')) { throw 'Pause failed' }
        Invoke-ControlButton $panel PauseButton
        [OrderProbe]::WaitForDimming($app.Id, $true)
        if ($slider.Current.Value -ne 99) { throw 'Resume failed' }
        Invoke-ControlButton $panel ResetButton
        [OrderProbe]::WaitForDimming($app.Id, $false)
        if ($slider.Current.Value -ne 100) { throw 'Reset failed' }
        $slider.SetValue(95)
        [OrderProbe]::ResetMessage([IntPtr]$panel.Current.NativeWindowHandle)
        Start-Sleep -Milliseconds 200
        if ($slider.Current.Value -ne 100) { throw 'Emergency reset message failed' }
        $slider.SetValue(65)
        Invoke-ControlButton $panel SettingsButton
        $settings = Find-AppWindow SettingsWindow
        [OrderProbe]::Verify($app.Id)
        [OrderProbe]::CheckPanel([IntPtr]$settings.Current.NativeWindowHandle, $app.Id)
        Save-WindowImage $settings "general-$cycle"
        Select-Option $settings DisplayTab
        $default = (Find-ControlById $settings DefaultSlider).GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
        if ($default.Current.Value -ne $initial) { throw 'Reset changed configured default' }
        $displayLevel = (Find-ControlById $settings Level).GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
        if ($displayLevel.Current.Value -ne 65) { throw 'Settings changed active brightness' }
        Save-WindowImage $settings "display-$cycle"
        Select-Option $settings ShortcutsTab
        Save-WindowImage $settings "shortcuts-$cycle"
        $switch = (Find-ControlById $settings IncreaseToggle).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        $switch.Toggle()
        Start-Sleep -Milliseconds 150
        if ($switch.Current.ToggleState -ne 'Off') { throw 'Disable shortcut failed' }
        $switch.Toggle()
        Start-Sleep -Milliseconds 150
        if ($switch.Current.ToggleState -ne 'On') { throw 'Enable shortcut failed' }
        Select-Option $settings AppearanceTab
        Select-Option $settings DarkTheme
        Save-WindowImage $settings "appearance-$cycle"
        Select-Option $settings AboutTab
        Save-WindowImage $settings "about-$cycle"
        if ($cycle -eq 1) {
            Select-Option $settings GeneralTab
            $language = Find-ControlById $settings LanguageBox
            $language.SetFocus()
            [OrderProbe]::Key([IntPtr]$settings.Current.NativeWindowHandle, 35)
            Start-Sleep -Milliseconds 300
            if ((Find-ControlById $settings GeneralTab).Current.Name -ne 'Genel') { throw 'Language did not update' }
        }
        Invoke-ControlButton $settings ExitButton
        if (!$app.WaitForExit(5000) -or $app.ExitCode) { throw 'Exit failed' }
        Write-Output "Cycle $cycle passed"
        if ($cycle -eq 1) {
            $stored = Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($stored.Theme -ne 'Dark') { throw 'Theme not saved' }
            if ($stored.Language -ne 'tr') { throw 'Language not saved' }
        }
    } finally {
        if (!$app.HasExited) { $app.Kill() }
        $app.Dispose()
    }
}
} finally {
    $env:LOCALAPPDATA = $original
    foreach ($name in 'settings.json','settings.json.bak') {
        $item = Join-Path $directory.FullName $name
        if (Test-Path -LiteralPath $item) { Remove-Item -LiteralPath $item }
    }
    [IO.Directory]::Delete($directory.FullName)
    if (!(Get-ChildItem -Force -LiteralPath $profileRoot)) { [IO.Directory]::Delete($profileRoot) }
}
