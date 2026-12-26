using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace SmartBrightness;

internal interface IStartupRegistration
{
    string? Command { get; }
    bool Blocked { get; }
    void Write(string? command);
}

internal sealed class RunRegistration : IStartupRegistration
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "SmartBrightness";
    public string? Command
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Run);
            return key?.GetValue(Name) as string;
        }
    }

    public bool Blocked
    {
        get
        {
            // Explorer's optional approval metadata is a read-only hint. Never change it.
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            return key?.GetValue(Name) is byte[] { Length: > 0 } data && (data[0] & 1) != 0;
        }
    }

    public void Write(string? command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Run);
        if (command == null) key.DeleteValue(Name, false);
        else key.SetValue(Name, command, RegistryValueKind.String);
    }
}

internal sealed class StartupService(IStartupRegistration registration, string executable, Func<string, bool>? exists = null)
{
    public const string Switch = "--startup";
    public static bool IsStartup(string[] args) =>
        Array.Exists(args, a => string.Equals(a, Switch, StringComparison.OrdinalIgnoreCase));

    public bool Enabled { get; private set; }
    public bool Blocked { get; private set; }
    public bool Error { get; private set; }
    public bool DifferentPath { get; private set; }
    private string Command => $"\"{executable}\" {Switch}";

    // Only a direct user action passes a value. Reading preferences never registers anything.
    public void Refresh(bool? requested = null)
    {
        Error = false;
        try
        {
            Blocked = registration.Blocked;
            if (requested == false) registration.Write(null);
            if (requested == true && !Blocked)
            {
                if (!Path.IsPathFullyQualified(executable) || !(exists ?? File.Exists)(executable) ||
                    executable.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetTempPath()) + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(executable).Equals("SmartBrightness.exe", StringComparison.OrdinalIgnoreCase) ||
                    Command.Length > 260)
                    Error = true;
                else registration.Write(Command);
            }
            string? current = registration.Command;
            bool matches = string.Equals(current, Command, StringComparison.OrdinalIgnoreCase);
            Enabled = !Blocked && matches;
            DifferentPath = !matches && !string.IsNullOrEmpty(current);
        }
        catch (Exception ex) when (ex is IOException or SecurityException or UnauthorizedAccessException)
        {
            Error = true;
            Enabled = false;
        }
    }
}
