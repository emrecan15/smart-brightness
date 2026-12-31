using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SmartBrightness;

internal static class NativeMethods
{
    internal const uint WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20,
        WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
    internal const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40,
        SWP_NOMOVE = 2, SWP_NOSIZE = 1, SWP_NOZORDER = 4;
    internal static readonly nint HWND_TOPMOST = -1;

    internal static void Check(bool ok)
    {
        if (!ok) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    internal static void LogFailure(bool ok)
    {
        if (!ok) Trace.TraceWarning(new Win32Exception(Marshal.GetLastPInvokeError()).Message);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct WindowClass
    {
        public uint Style;
        public WindowProc Proc;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background, Menu;
        public string Name;
    }

    internal delegate nint WindowProc(nint hwnd, uint message, nuint wParam, nint lParam);
    internal delegate void WinEventProc(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time);
    internal delegate bool MonitorProc(nint monitor, nint dc, nint rect, nint data);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MonitorInfo
    {
        public int Size;
        public Rect Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    private const string User = "user32.dll";
    [DllImport(User, SetLastError = true)]
    internal static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc callback, nint data);
    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport(User, CharSet = CharSet.Unicode)]
    internal static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint GetModuleHandle(string? name);
    [DllImport("gdi32.dll")]
    internal static extern nint GetStockObject(int index);
    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern ushort RegisterClass(ref WindowClass wc);
    [DllImport(User, CharSet = CharSet.Unicode)]
    internal static extern nint DefWindowProc(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint CreateWindowEx(uint extended, string type, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);
    [DllImport(User, SetLastError = true)]
    internal static extern bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);
    [DllImport(User, SetLastError = true)]
    internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport(User, SetLastError = true)]
    internal static extern bool DestroyWindow(nint hwnd);
    [DllImport(User, SetLastError = true)]
    internal static extern nint SetWinEventHook(uint min, uint max, nint module, WinEventProc callback,
        uint process, uint thread, uint flags);
    [DllImport(User, SetLastError = true)]
    internal static extern bool UnhookWinEvent(nint hook);
    [DllImport(User)]
    internal static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern uint RegisterWindowMessage(string name);
    [DllImport(User, SetLastError = true)]
    internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport(User, SetLastError = true)]
    internal static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport(User)]
    internal static extern uint GetDpiForWindow(nint hwnd);
    [DllImport(User)]
    internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport(User, SetLastError = true)]
    internal static extern uint GetWindowLongW(nint hwnd, int index);
    [DllImport(User)]
    internal static extern nint GetWindow(nint hwnd, uint command);
    [DllImport(User)]
    internal static extern bool IsWindowVisible(nint hwnd);
    [DllImport(User)]
    internal static extern bool IsIconic(nint hwnd);
    [DllImport(User)]
    internal static extern bool ShowWindow(nint hwnd, int command);
    [DllImport(User)]
    internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport(User)]
    internal static extern bool GetWindowRect(nint hwnd, out Rect bounds);
    [DllImport("dwmapi.dll")]
    internal static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out uint value, int size);
    [DllImport(User, SetLastError = true)]
    private static extern uint SetWindowLongW(nint hwnd, int index, uint value);
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    internal static void RoundCorners(nint hwnd)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        int round = 2;
        _ = DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
    }

    internal static void MakeToolWindow(nint hwnd)
    {
        uint style = GetWindowLongW(hwnd, -20);
        uint old = SetWindowLongW(hwnd, -20, (style | WS_EX_TOOLWINDOW) & ~0x40000u);
        LogFailure(old != 0 || Marshal.GetLastPInvokeError() == 0);
        RoundCorners(hwnd);
    }
}
