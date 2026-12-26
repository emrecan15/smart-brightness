# Run on an interactive Windows desktop after building Release. Temporarily dims all screens.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class OrderProbe {
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(uint ex, string type, string title, uint style,
        int x, int y, int w, int h, IntPtr owner, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32")] static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr hwnd, uint direction);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);
    [DllImport("user32")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    public static void CheckPanel(IntPtr panel, int pid) {
        if (!AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(panel), new IntPtr(-4)))
            throw new Exception("Panel is not PerMonitorV2");
        if (DimmerAbove(panel, pid)) throw new Exception("Panel behind dimmer");
    }
    public static void ResetMessage(IntPtr panel) {
        if (!PostMessageW(panel, 0x312, new IntPtr(1), new IntPtr(0x007A0003)))
            throw new Exception("Cannot post simulated WM_HOTKEY");
    }

    static bool DimmerAbove(IntPtr probe, int pid) {
        var name = new StringBuilder(100);
        IntPtr h = probe;
        for (int i=0; i<1000; i++) {
            h = GetWindow(h, 3); // GW_HWNDPREV
            if (h == IntPtr.Zero) break;
            int owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner == pid && IsWindowVisible(h) && GetClassName(h, name, 100)>0
                && name.ToString()=="SmartBrightness.Dimmer") return true;
        }
        return false;
    }
    public static void Verify(int pid) {
        var focus = GetForegroundWindow();
        var zero = IntPtr.Zero;
        // Tiny topmost, non-activating tool window in the test process.
        var probe = CreateWindowEx(0x08000088, "STATIC", "", 0x90000000,
            4, 4, 12, 12, zero, zero, zero, zero);
        if (probe == zero) throw new Exception("Cannot create probe");
        try {
            if (DimmerAbove(probe, pid)) throw new Exception("Probe did not overtake dimmer");
            for (int i=0; i<40 && !DimmerAbove(probe, pid); i++) System.Threading.Thread.Sleep(50);
            if (!DimmerAbove(probe, pid)) throw new Exception("Order was not restored");
            if (GetForegroundWindow()!=focus) throw new Exception("Foreground changed");
        } finally { DestroyWindow(probe); }
    }
}
'@
$exe = (Resolve-Path "$PSScriptRoot\..\SmartBrightness\bin\Release\net10.0-windows\win-x64\SmartBrightness.exe").Path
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

foreach ($cycle in 1..2) {
    $app = Start-Process -FilePath $exe -PassThru -WindowStyle Hidden
    try {
        Start-Sleep -Seconds 2
        if ($app.HasExited) { throw "Startup failed $($app.ExitCode)" }
        $app.Refresh()
        $cpu = $app.TotalProcessorTime
        $watch = [Diagnostics.Stopwatch]::StartNew()
        Start-Sleep -Seconds 5
        $app.Refresh()
        [pscustomobject]@{
            Cycle = $cycle
            WallMs = $watch.ElapsedMilliseconds
            CpuMs = ($app.TotalProcessorTime - $cpu).TotalMilliseconds
            WorkingSetMiB = [Math]::Round($app.WorkingSet64 / 1MB, 1)
            PrivateMiB = [Math]::Round($app.PrivateMemorySize64 / 1MB, 1)
        }
        [OrderProbe]::Verify($app.Id)
        Write-Output "Recovered above competing topmost window without changing foreground"
        $other = Start-Process -FilePath $exe -PassThru -WindowStyle Hidden
        if (!$other.WaitForExit(5000) -or $other.ExitCode) { throw 'Second launch failed' }
        $filter = [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $app.Id)
        $root = [System.Windows.Automation.AutomationElement]::RootElement
        for ($i = 0; $i -lt 30; $i++) {
            Start-Sleep -Milliseconds 100
            $panel = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $filter) |
                Where-Object { $_.Current.Name -eq 'SmartBrightness' } | Select-Object -First 1
            if ($panel) { break }
        }
        if (!$panel) { throw 'Second launch did not open the panel' }
        $slider = (Find-ControlById $panel Level).GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
        foreach ($value in 50..99) { $slider.SetValue($value) }
        [OrderProbe]::CheckPanel([IntPtr]$panel.Current.NativeWindowHandle, $app.Id)
        Invoke-ControlButton $panel PauseButton
        if ((Find-ControlById $panel PauseButton).Current.Name -ne 'Resume') { throw 'Pause failed' }
        Invoke-ControlButton $panel PauseButton
        if ($slider.Current.Value -ne 99) { throw 'Resume failed' }
        Invoke-ControlButton $panel ResetButton
        if ($slider.Current.Value -ne 100) { throw 'Reset failed' }
        $slider.SetValue(95)
        [OrderProbe]::ResetMessage([IntPtr]$panel.Current.NativeWindowHandle)
        Start-Sleep -Milliseconds 200
        if ($slider.Current.Value -ne 100) { throw 'Emergency reset message failed' }
        Invoke-ControlButton $panel ExitButton
        if (!$app.WaitForExit(5000) -or $app.ExitCode) { throw 'Exit failed' }
        Write-Output "Cycle $cycle passed"
    } finally {
        if (!$app.HasExited) { $app.Kill() }
        $app.Dispose()
    }
}
