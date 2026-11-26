using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AbDoSmartTyper.Core.Services;

/// <summary>
/// Configures automatic execution on Windows user login via the Registry Run key.
/// </summary>
public static class WindowsStartupService
{
    private const string AppName = "AbDoSmartTyper";
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsStartupEnabled()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: false);
            return key?.GetValue(AppName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static bool SetStartup(bool enable)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true);
            if (key == null) return false;

            if (enable)
            {
                using var process = Process.GetCurrentProcess();
                string? exePath = process.MainModule?.FileName;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key.SetValue(AppName, $"\"{exePath}\" --minimized");
                    return true;
                }
            }
            else
            {
                if (key.GetValue(AppName) != null)
                {
                    key.DeleteValue(AppName);
                }
                return true;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }
}
