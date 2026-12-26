using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using static SmartBrightness.LocalizationService;

namespace SmartBrightness;

public partial class SettingsWindow : Window
{
    private readonly AppSettings settings;
    private readonly StartupService startup;
    private readonly StackPanel[] pages;
    internal MonitorRows Levels { get; }
    internal event Action? PreferencesChanged;
    internal event Action? Restore;
    private bool updating;

    internal SettingsWindow(AppSettings settings, StartupService startup, Hotkeys hotkeys, Action<string, int> change)
    {
        this.settings = settings;
        this.startup = startup;
        InitializeComponent();
        Levels = new(Rows, change);
        this.hotkeys = hotkeys;
        BuildShortcuts();
        pages = [GeneralPage, DisplayPage, ShortcutsPage, AppearancePage, AboutPage];
        foreach (var tab in new[] { GeneralTab, DisplayTab, ShortcutsTab, AppearanceTab, AboutTab })
            tab.Checked += (_, _) => SelectPage((string)tab.Tag);
        GeneralTab.IsChecked = true;
        MinimizeToggle.IsChecked = settings.StartMinimized;
        RememberToggle.IsChecked = settings.RememberBrightness;
        LanguageBox.SelectedIndex = settings.Language == "tr" ? 1 : 0;
        AccentBox.SelectedIndex = settings.SystemAccent ? 0 : 1;
        (settings.Theme switch { "Dark" => DarkTheme, "Light" => LightTheme, _ => SystemTheme }).IsChecked = true;

        MinimizeToggle.Click += (_, _) => { settings.StartMinimized = MinimizeToggle.IsChecked == true; Changed(); };
        RememberToggle.Click += (_, _) => { settings.RememberBrightness = RememberToggle.IsChecked == true; Changed(); };
        LanguageBox.SelectionChanged += (_, _) => { settings.Language = LanguageBox.SelectedIndex == 1 ? "tr" : "en"; Changed(); };
        AccentBox.SelectionChanged += (_, _) => { settings.SystemAccent = AccentBox.SelectedIndex == 0; Changed(); };
        foreach (var theme in new[] { DarkTheme, LightTheme, SystemTheme })
            theme.Checked += (_, _) => { settings.Theme = theme.Name.Replace("Theme", ""); Changed(); };
        DefaultSlider.ValueChanged += (_, _) =>
        {
            if (updating) return;
            settings.DefaultBrightness = (int)Math.Round(DefaultSlider.Value);
            DefaultValue.Text = settings.DefaultBrightness + "%";
            PreferencesChanged?.Invoke();
        };
        WindowsToggle.Click += (_, _) =>
        {
            startup.Refresh(WindowsToggle.IsChecked == true);
            settings.StartWithWindows = startup.Enabled;
            Changed();
        };
        Activated += (_, _) =>
        {
            startup.Refresh();
            if (settings.StartWithWindows != startup.Enabled)
            {
                settings.StartWithWindows = startup.Enabled;
                PreferencesChanged?.Invoke();
            }
            UpdateLabels();
        };
        SourceInitialized += (_, _) => NativeMethods.RoundCorners(new WindowInteropHelper(this).Handle);
        RestoreButton.Click += (_, _) => Restore?.Invoke();
        CloseButton.Click += (_, _) => Close();
        ExitButton.Click += (_, _) => Application.Current.Shutdown();
        TitleBar.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        PreviewKeyDown += OnShortcutKey;
        Deactivated += (_, _) => EndCapture();
        RepoButton.Click += (_, _) => Visit("");
        LicenseButton.Click += (_, _) => Visit("/blob/main/LICENSE");
        UpdateLabels();
    }

    private void Visit(string path)
    {
        try { Process.Start(new ProcessStartInfo("https://github.com/emrecan15/smart-brightness" + path) { UseShellExecute = true }); }
        catch (Win32Exception) { Notice.Text = Text("LinkError"); }
    }

    private void SelectPage(string key)
    {
        EndCapture();
        PageScroll.ScrollToTop();
        foreach (var page in pages) page.Visibility = page.Name == key + "Page" ? Visibility.Visible : Visibility.Collapsed;
        Heading.SetResourceReference(TextBlock.TextProperty, key);
    }

    private void Changed()
    {
        PreferencesChanged?.Invoke();
        UpdateLabels();
    }

    internal void UpdateLabels()
    {
        updating = true;
        WindowsToggle.IsChecked = startup.Enabled;
        WindowsToggle.IsEnabled = !startup.Blocked;
        StartupNotice.Text = startup.Blocked ? Text("Blocked") : startup.Error ? Text("StartError") :
            startup.DifferentPath ? Text("Moved") : "";
        StartupNotice.Visibility = StartupNotice.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        DefaultSlider.Value = settings.DefaultBrightness;
        DefaultValue.Text = settings.DefaultBrightness + "%";
        VersionLabel.Text = Text("Version") + " " + typeof(Startup).Assembly.GetName().Version?.ToString(3);
        updating = false;
    }
}
