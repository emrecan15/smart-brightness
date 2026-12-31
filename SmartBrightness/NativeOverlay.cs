using System.Drawing;
using static SmartBrightness.NativeMethods;

namespace SmartBrightness;

// All windows and their process-lifetime class are created on the dispatcher thread.
internal sealed class NativeOverlay : IOverlay
{
    private const string ClassName = "SmartBrightness.Dimmer";
    private static readonly WindowProc Procedure = HandleMessage;
    private static nint instance;
    public nint Handle { get; private set; }
    private Rectangle? lastBounds;
    private byte? lastAlpha;

    private static nint HandleMessage(nint hwnd, uint message, nuint wParam, nint lParam) =>
        message switch
        {
            0x0010 => 0, // WM_CLOSE: only the controller destroys these windows.
            0x0084 => -1, // HTTRANSPARENT
            0x0021 => 3, // MA_NOACTIVATE
            _ => DefWindowProc(hwnd, message, wParam, lParam)
        };

    public NativeOverlay()
    {
        if (instance == 0)
        {
            var wc = new WindowClass
            {
                Name = ClassName, Proc = Procedure, Instance = GetModuleHandle(null),
                Background = GetStockObject(4) // BLACK_BRUSH
            };
            Check(wc.Instance != 0 && wc.Background != 0 && RegisterClass(ref wc) != 0);
            instance = wc.Instance;
        }
        const uint Popup = 0x80000000;
        Handle = CreateWindowEx(WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW,
            ClassName, "", Popup, 0, 0, 0, 0, 0, 0, instance, 0);
        Check(Handle != 0);
    }

    public void Apply(Rectangle bounds, byte alpha)
    {
        if (alpha != lastAlpha)
        {
            Check(SetLayeredWindowAttributes(Handle, 0, alpha, 2)); // LWA_ALPHA
            lastAlpha = alpha;
        }
        if (bounds == lastBounds) return;
        // Topology changes only need a move/resize. Refresh verifies order separately.
        uint flags = SWP_NOACTIVATE | (lastBounds == null ? SWP_SHOWWINDOW : SWP_NOZORDER);
        Check(SetWindowPos(Handle, HWND_TOPMOST, bounds.X, bounds.Y, bounds.Width, bounds.Height, flags));
        lastBounds = bounds;
    }

    public void Raise()
    {
        if (IsIconic(Handle)) ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
        Check(SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW));
    }

    public void Dispose()
    {
        if (Handle == 0) return;
        if (!DestroyWindow(Handle))
        {
            LogFailure(false);
            LogFailure(SetLayeredWindowAttributes(Handle, 0, 0, 2));
        }
        Handle = 0;
    }
}
