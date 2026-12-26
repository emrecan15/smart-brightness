using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static SmartBrightness.LocalizationService;

namespace SmartBrightness;

public partial class SettingsWindow
{
    private readonly Hotkeys hotkeys;
    private readonly Dictionary<Shortcut, (Button Key, CheckBox Toggle)> editors = new();
    private Shortcut? capturing;

    private void BuildShortcuts()
    {
        Add(Shortcut.Increase, "Increase");
        Add(Shortcut.Decrease, "Decrease");
        Add(Shortcut.Pause, "TogglePause");
        Add(Shortcut.Reset, "ResetAll");

        void Add(Shortcut action, string label)
        {
            var row = new DockPanel { Margin = new Thickness(8, 5, 0, 5) };
            var toggle = new CheckBox { Padding = new Thickness(8) };
            var button = new Button { MinWidth = 155, Padding = new Thickness(5, 7, 5, 7) };
            var title = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            title.SetResourceReference(TextBlock.TextProperty, label);
            AutomationProperties.SetLabeledBy(toggle, title);
            AutomationProperties.SetAutomationId(toggle, action + "Toggle");
            AutomationProperties.SetAutomationId(button, action + "Binding");
            DockPanel.SetDock(toggle, Dock.Right);
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(toggle);
            row.Children.Add(button);
            row.Children.Add(title);
            Bindings.Children.Add(row);
            editors.Add(action, (button, toggle));
            button.Click += (_, _) =>
            {
                EndCapture();
                button.Focus();
                capturing = action;
                button.Content = Text("PressKeys");
                ShortcutStatus.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                ShortcutStatus.Text = Text("InvalidKey");
            };
            button.LostKeyboardFocus += (_, _) => { if (capturing == action) EndCapture(); };
            toggle.Click += (_, _) => Commit(action, hotkeys[action] with { Enabled = toggle.IsChecked == true });
        }
    }

    private void EndCapture(string? error = null)
    {
        capturing = null;
        foreach (var (action, editor) in editors)
        {
            var key = hotkeys[action];
            editor.Toggle.IsChecked = key.Enabled;
            editor.Key.Content = key.ToString();
            bool unavailable = key.Enabled && !hotkeys.Available(action);
            editor.Key.SetResourceReference(Control.ForegroundProperty, unavailable ? "Warning" : "AccentBrush");
            editor.Key.ToolTip = unavailable ? Text("BusyKey") : Text("InvalidKey");
            if (unavailable) error ??= "BusyKey";
        }
        ShortcutStatus.SetResourceReference(TextBlock.ForegroundProperty, "Warning");
        ShortcutStatus.Text = error == null ? "" : Text(error);
    }

    private void Commit(Shortcut action, BindingKey key)
    {
        string? error = hotkeys.Change(action, key);
        EndCapture(error);
        if (error == null) Changed();
    }

    internal bool CaptureRegistered(Shortcut action)
    {
        if (capturing is not { } target) return false;
        Commit(target, hotkeys[action]);
        // Emergency recovery remains available even during capture.
        return action != Shortcut.Reset;
    }

    private void OnShortcutKey(object sender, KeyEventArgs e)
    {
        if (capturing is not { } action)
        {
            if (e.Key == Key.Escape && !LanguageBox.IsDropDownOpen && !AccentBox.IsDropDownOpen) Close();
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab) return;
        e.Handled = true;
        if (key == Key.Escape) { EndCapture(); return; }
        if (e.IsRepeat || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift) return;
        Commit(action, new BindingKey((uint)Keyboard.Modifiers, (uint)KeyInterop.VirtualKeyFromKey(key)));
    }
}
