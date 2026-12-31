# SmartBrightness

SmartBrightness dims each Windows display below its hardware minimum. A transparent black layer softens bright apps in dark rooms without changing monitor settings, gamma or color temperature. Mouse and keyboard input pass through the layer.

![SmartBrightness flyout](docs/flyout.png)

## Install

For **Windows 10 and 11, x64**. Both builds include the .NET desktop runtime. Choose one from [Releases](https://github.com/emrecan15/smart-brightness/releases).

- **Installer** — Run `SmartBrightness-Setup-<version>-x64.exe` to install for your account. The installer adds a Start menu shortcut and offers a desktop shortcut. Exit SmartBrightness before upgrading. Uninstall from Windows Settings to remove the app and its startup entry. Your preferences stay on disk.
- **Portable** — Extract `SmartBrightness-Portable-<version>-x64.zip` and run `SmartBrightness.exe`. Keep the folder in a stable location if you enable startup. Disable startup before moving or deleting the folder.

Exit any original WinForms copy first. It can run separately and double the dimming. The installer does not remove standalone copies.

## Use

Left-click the tray icon to adjust brightness from **10% to 100%**. The first launch starts at 50%. Click outside or press Escape to close the flyout. Right-click the tray icon for pause, reset, settings and exit.

Each display has its own slider. With multiple displays, turn on **Link displays** to match the main screen and move all connected sliders together. Unplugged screens keep their saved levels. Pause temporarily removes dimming.

### Default shortcuts

| Keys | Action |
| --- | --- |
| Ctrl + Alt + F10 | Increase every connected display by 5 percentage points |
| Ctrl + Alt + F9 | Decrease every connected display by 5 percentage points |
| Ctrl + Alt + F8 | Pause or resume dimming |
| **Ctrl + Alt + F11** | **Emergency reset to 100%** |

With linking off, each display changes from its own level. In **Settings → Shortcuts**, select a combination to change it or use its switch to disable it. A conflicting replacement leaves the previous shortcut in place.

![Keyboard shortcut settings](docs/shortcuts.png)

### Recovery and preferences

If the screen is too dark, use the emergency shortcut or right-click the tray icon and choose **Reset all monitors**. Both set current and remembered levels to 100% without changing your default for new displays. The emergency shortcut also starts the next session at 100%, even when remembering levels is off. Deliberate brightness adjustments cancel this one-time recovery. **Settings → Display → Restore brightness defaults** returns the default and all levels to 50%.

English and Turkish, system/light/dark themes and optional Windows startup are available in Settings. Both builds share `%LocalAppData%\SmartBrightness\settings.json`. When remembering is off, regular launches use the configured default. Startup runs silently in the tray. The app operates offline.

## Compatibility

Software dimming changes perceived brightness. It cannot guarantee coverage of secure desktops, protected Windows surfaces or exclusive fullscreen applications. Some topmost windows can compete for position. Mirrored screens sharing one desktop area cannot be dimmed independently. Tray wheel control is omitted because Windows does not supply a reliable wheel delta through the notification icon callback.

[Build and verification](docs/verification.md) · [MIT license](LICENSE)
