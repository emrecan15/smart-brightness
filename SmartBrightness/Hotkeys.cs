using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace SmartBrightness;

internal enum Shortcut { Reset = 1, Increase, Decrease, Pause }

internal sealed record BindingKey(uint Modifiers, uint VirtualKey, bool Enabled = true)
{
    public static BindingKey Default(Shortcut action) => new(3, (uint)(0x7B - (int)action));

    [JsonIgnore]
    public bool Valid => Modifiers is 3 or 5 or 6 or 7 &&
        VirtualKey is >= 0x70 and <= 0x7A or >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x25 and <= 0x28;

    public override string ToString()
    {
        string name = VirtualKey is >= 0x30 and <= 0x39 ? ((char)VirtualKey).ToString()
            : KeyInterop.KeyFromVirtualKey((int)VirtualKey).ToString();
        return ((Modifiers & 2) != 0 ? "Ctrl + " : "") + ((Modifiers & 1) != 0 ? "Alt + " : "") +
            ((Modifiers & 4) != 0 ? "Shift + " : "") + name;
    }
}

internal interface IHotkeyRegistration
{
    bool Register(int id, BindingKey key);
    bool Remove(int id);
}

internal sealed class WindowHotkeys(nint hwnd) : IHotkeyRegistration
{
    public bool Register(int id, BindingKey key) =>
        NativeMethods.RegisterHotKey(hwnd, id, key.Modifiers | 0x4000, key.VirtualKey);
    public bool Remove(int id) => NativeMethods.UnregisterHotKey(hwnd, id);
}

internal sealed class Hotkeys : IDisposable
{
    private readonly IHotkeyRegistration registration;
    private readonly Dictionary<Shortcut, BindingKey> keys;
    private readonly Dictionary<Shortcut, int> active = new();

    public Hotkeys(AppSettings settings, IHotkeyRegistration registration)
    {
        this.registration = registration;
        keys = settings.Shortcuts;
        foreach (var action in Enum.GetValues<Shortcut>())
        {
            var key = keys[action];
            if (key.Enabled && registration.Register((int)action, key)) active.Add(action, (int)action);
        }
    }

    public BindingKey this[Shortcut action] => keys[action];
    public bool Available(Shortcut action) => active.ContainsKey(action);
    public Shortcut? Resolve(int id)
    {
        foreach (var pair in active)
            if (pair.Value == id) return pair.Key;
        return null;
    }

    public string? Change(Shortcut action, BindingKey next)
    {
        if (!next.Valid) return "InvalidKey";
        if (next.Enabled && keys.Any(p => p.Key != action && p.Value == next)) return "DuplicateKey";
        bool hadKey = active.TryGetValue(action, out int previous);
        if (next == keys[action] && hadKey == next.Enabled) return null;

        // Reserve the replacement before releasing the old combination. Use distinct IDs
        // because RegisterHotKey can retain more than one binding for the same ID.
        int id = (int)action + (previous == (int)action ? 10 : 0);
        if (next.Enabled && !registration.Register(id, next)) return "BusyKey";
        if (hadKey && !registration.Remove(previous))
        {
            if (next.Enabled) registration.Remove(id);
            return "BusyKey";
        }
        if (next.Enabled) active[action] = id;
        else active.Remove(action);
        keys[action] = next;
        return null;
    }

    public void Dispose()
    {
        foreach (int id in active.Values) NativeMethods.LogFailure(registration.Remove(id));
        active.Clear();
    }
}
