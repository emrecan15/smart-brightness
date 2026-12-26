using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace SmartBrightness;

public partial class Controls : Window
{
    private readonly BrightnessController state;
    private bool updating;
    public event Action? Changed;

    internal Controls(BrightnessController state)
    {
        this.state = state;
        InitializeComponent();
        Closing += (_, e) =>
        {
            e.Cancel = true;
            Hide();
        };
        Screens.SelectionChanged += (_, _) => RefreshLevel();
        Level.ValueChanged += (_, _) =>
        {
            if (updating || Screens.SelectedItem is not Display display) return;
            state.Set(display.Id, (int)Math.Round(Level.Value));
            Update();
        };
        PauseButton.Click += (_, _) =>
        {
            state.Paused = !state.Paused;
            Update();
        };
        ResetButton.Click += (_, _) => Reset();
        ExitButton.Click += (_, _) => Application.Current.Shutdown();
    }

    public void Reset()
    {
        state.Reset();
        Update();
    }

    internal void Bind(IReadOnlyList<Display> displays)
    {
        var id = (Screens.SelectedItem as Display)?.Id;
        Screens.ItemsSource = displays;
        Screens.SelectedItem = displays.FirstOrDefault(d => d.Id == id) ?? displays.FirstOrDefault();
        RefreshLevel();
    }

    private void Update()
    {
        RefreshLevel();
        Changed?.Invoke();
    }

    private void RefreshLevel()
    {
        updating = true;
        PauseButton.Content = state.Paused ? "Resume" : "Pause";
        Level.IsEnabled = Screens.SelectedItem != null;
        if (Screens.SelectedItem is Display display)
        {
            Level.Value = state.Get(display.Id);
            Percent.Text = $"{Level.Value}%";
        }
        else Percent.Text = "—";
        updating = false;
    }
}
