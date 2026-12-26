using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static SmartBrightness.LocalizationService;

namespace SmartBrightness;

internal sealed class MonitorRows(StackPanel panel, Action<string, int> change)
{
    private readonly Dictionary<string, (Slider Slider, TextBlock Value)> rows = new();
    private bool updating;

    public void Build(IReadOnlyList<Display> displays, BrightnessController brightness)
    {
        panel.Children.Clear();
        rows.Clear();
        foreach (var display in displays)
        {
            string label = DisplayLabel(display);
            if (display.Primary && displays.Count > 1) label += " · " + Text("Primary");
            var header = new DockPanel { Margin = new Thickness(0, 12, 0, 5) };
            var percent = new TextBlock { FontWeight = FontWeights.SemiBold, FontSize = 16 };
            DockPanel.SetDock(percent, Dock.Right);
            header.Children.Add(percent);
            var glyph = new TextBlock { Text = "\uE7F4", Margin = new Thickness(0, 0, 9, 0) };
            glyph.SetResourceReference(FrameworkElement.StyleProperty, "Glyph");
            glyph.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            header.Children.Add(glyph);
            header.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = $"{display.Bounds.Width} × {display.Bounds.Height}", TextTrimming = TextTrimming.CharacterEllipsis });
            panel.Children.Add(header);
            // Applying the implicit style can coerce a new slider's value to its minimum.
            // Establish the range and restored value before subscribing to input.
            var slider = new Slider { Maximum = 100, Minimum = 10, Value = brightness.Get(display.Id),
                Margin = new Thickness(-2, 0, -2, 5) };
            AutomationProperties.SetName(slider, label + " " + Text("Brightness"));
            AutomationProperties.SetAutomationId(slider, rows.Count == 0 ? "Level" : $"Level{rows.Count + 1}");
            slider.ValueChanged += (_, _) =>
            {
                if (!updating) change(display.Id, (int)Math.Round(slider.Value));
            };
            panel.Children.Add(slider);
            rows.Add(display.Id, (slider, percent));
        }
        Update(brightness);
    }

    public void Update(BrightnessController brightness)
    {
        updating = true;
        foreach (var (id, row) in rows)
        {
            int value = brightness.Get(id);
            row.Slider.Value = value;
            row.Value.Text = value + "%";
            row.Slider.Opacity = brightness.Paused ? .55 : 1;
        }
        updating = false;
    }
}
