using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness;

internal static class MonitorService
{
    public static List<Display> Enumerate()
    {
        var displays = new List<Display>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int error = 0;
        bool Collect(nint monitor, nint dc, nint rect, nint data)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                error = Marshal.GetLastPInvokeError();
                return false;
            }

            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            const uint InterfaceName = 1;
            string id = info.Device;
            if (EnumDisplayDevices(info.Device, 0, ref device, InterfaceName)
                && !string.IsNullOrWhiteSpace(device.Id) && !ids.Contains(device.Id))
                id = device.Id;

            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id))
                id = $"Monitor-{monitor:X}";
            var r = info.Bounds;
            displays.Add(new Display(id, info.Device.Replace(@"\\.\DISPLAY", "Display "),
                Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), (info.Flags & 1) != 0));
            return true;
        }

        if (!EnumDisplayMonitors(0, 0, Collect, 0) || displays.Count == 0)
            throw new Win32Exception(error, "Display enumeration failed.");
        displays.Sort((a, b) => b.Primary.CompareTo(a.Primary));
        return displays;
    }
}
