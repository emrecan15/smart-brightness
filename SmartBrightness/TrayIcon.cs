using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace SmartBrightness;

internal sealed class TrayIcon : IDisposable
{
    internal const int Callback = 0x8001;
    private readonly Icon darkInk = Load("Resources.siyahLogo.ico");
    private readonly Icon brightInk = Load("SmartBrightness.ico");
    private readonly DispatcherTimer retry = new() { Interval = TimeSpan.FromSeconds(3) };
    private Data data;
    private int retries;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Data
    {
        public int Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags;
        public Guid Guid;
        public nint Balloon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Identifier
    {
        public int Size;
        public nint Window;
        public uint Id;
        public Guid Guid;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint command, ref Data data);
    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int Shell_NotifyIconGetRect(ref Identifier id, out NativeMethods.Rect rect);

    public TrayIcon(nint window)
    {
        data = new Data { Size = Marshal.SizeOf<Data>(), Window = window, Id = 1, Flags = 7, Message = Callback };
        retry.Tick += (_, _) => Publish();
    }

    private static Icon Load(string resource)
    {
        using var stream = typeof(Startup).Assembly.GetManifestResourceStream("SmartBrightness." + resource)!;
        using var icon = new Icon(stream, 32, 32);
        return (Icon)icon.Clone();
    }

    public Rectangle Bounds
    {
        get
        {
            var id = new Identifier { Size = Marshal.SizeOf<Identifier>(), Window = data.Window, Id = data.Id };
            if (Shell_NotifyIconGetRect(ref id, out var r) == 0 && r.Right > r.Left && r.Bottom > r.Top)
                return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            return new Rectangle(System.Windows.Forms.Cursor.Position, new Size(1, 1));
        }
    }

    public void Update(string tip)
    {
        nint icon = (ThemeService.LightTaskbar ? darkInk : brightInk).Handle;
        if (data.Tip == tip && data.Icon == icon) return;
        data.Tip = tip.Length > 127 ? tip[..126] + "…" : tip;
        data.Icon = icon;
        Publish();
    }

    public void Publish()
    {
        retry.Stop();
        if (Shell_NotifyIcon(1, ref data) || Shell_NotifyIcon(0, ref data)) retries = 0;
        else if (++retries <= 5) retry.Start();
    }

    public void Dispose()
    {
        retry.Stop();
        Shell_NotifyIcon(2, ref data);
        darkInk.Dispose();
        brightInk.Dispose();
    }
}
