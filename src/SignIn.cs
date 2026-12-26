using System;
using System.Windows.Forms;
using Microsoft.Win32;

// The only persistent option. No startup entry is created by default.
internal static class SignIn {
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Entry = "AirPodsMicFix";
    static string Command { get { return "\"" + Application.ExecutablePath + "\" --auto"; } }

    internal static bool Enabled {
        get {
            try {
                using (var key = Registry.CurrentUser.OpenSubKey(Run)) {
                    return key != null && String.Equals(key.GetValue(Entry) as string, Command,
                        StringComparison.OrdinalIgnoreCase);
                }
            } catch (Exception) { return false; }
        }
    }

    internal static void Set(bool enabled) {
        using (var key = Registry.CurrentUser.CreateSubKey(Run)) {
            object existing = key.GetValue(Entry);
            if (existing != null && !String.Equals(existing as string, Command, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A different startup command already exists.");
            if (enabled) key.SetValue(Entry, Command, RegistryValueKind.String);
            else key.DeleteValue(Entry, false);
        }
    }
}
