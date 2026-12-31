using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using static SmartBrightness.NativeMethods;
using static SmartBrightness.LocalizationService;
using Rectangle = System.Drawing.Rectangle;

namespace SmartBrightness;

public partial class TrayFlyout : Window
{
    private long dismissed = -1000;
    private Rectangle anchor;
    internal readonly nint Handle;
    internal MonitorRows Levels { get; }
    internal bool JustDismissed => Environment.TickCount64 - dismissed < 240;

    internal TrayFlyout(Action<string, int> change)
    {
        InitializeComponent();
        Levels = new(Rows, change);
        Handle = new WindowInteropHelper(this).EnsureHandle();
        MakeToolWindow(Handle);
        Deactivated += (_, _) =>
        {
            if (!IsVisible) return;
            dismissed = Environment.TickCount64;
            Hide();
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        SizeChanged += (_, _) => { if (IsVisible) Position(); };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }

    internal void Open(Rectangle icon)
    {
        anchor = icon;
        if (!IsVisible)
        {
            // Move while hidden so WPF measures against the target monitor's DPI.
            LogFailure(SetWindowPos(Handle, 0, icon.Left, icon.Top, 0, 0, SWP_NOACTIVATE | SWP_NOSIZE | SWP_NOZORDER));
            Opacity = 0;
            Show();
            UpdateLayout();
            Position();
            Opacity = 1;
        }
        Activate();
        if (Rows.Children.Count >= 2) Rows.Children[1].Focus();
    }

    internal void Reposition(Rectangle icon)
    {
        anchor = icon;
        Position();
    }

    private void Position()
    {
        var screen = System.Windows.Forms.Screen.FromRectangle(anchor);
        double scale = GetDpiForWindow(Handle) / 96d;
        if (scale <= 0) return;
        var work = screen.WorkingArea;
        MaxWidth = Math.Max(1, work.Width / scale - 20);
        double limit = Math.Clamp(work.Height / scale - 160, 70, 360);
        if (Scroller.MaxHeight != limit) Scroller.MaxHeight = limit;
        int width = (int)Math.Ceiling(ActualWidth * scale);
        int height = (int)Math.Ceiling(ActualHeight * scale);
        var p = Place(anchor, work, width, height, (int)(10 * scale));
        if (!GetWindowRect(Handle, out var current) || current.Left != p.X || current.Top != p.Y)
            LogFailure(SetWindowPos(Handle, 0, p.X, p.Y, 0, 0, SWP_NOACTIVATE | SWP_NOSIZE | SWP_NOZORDER));
    }

    internal static System.Drawing.Point Place(Rectangle icon, Rectangle work, int width, int height, int gap)
    {
        int x = icon.Left + icon.Width / 2 - width / 2;
        int y = icon.Top - height - gap;
        if (icon.Bottom <= work.Top || y < work.Top) y = icon.Bottom + gap;
        if (icon.Right <= work.Left || icon.Left >= work.Right)
        {
            x = icon.Right <= work.Left ? work.Left + gap : work.Right - width - gap;
            y = icon.Top + icon.Height / 2 - height / 2;
        }
        return new(Math.Clamp(x, work.Left + gap, Math.Max(work.Left + gap, work.Right - width - gap)),
            Math.Clamp(y, work.Top + gap, Math.Max(work.Top + gap, work.Bottom - height - gap)));
    }

    internal void Update(BrightnessController brightness, string notice, string resetTip)
    {
        Levels.Update(brightness);
        PauseIcon.Text = brightness.Paused ? "\uE768" : "\uE769";
        PauseLabel.Text = Text(brightness.Paused ? "Resume" : "Pause");
        AutomationProperties.SetName(PauseButton, PauseLabel.Text);
        ResetButton.ToolTip = resetTip;
        Notice.Text = notice;
        Notice.Visibility = notice.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
