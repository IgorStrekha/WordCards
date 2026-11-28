using Microsoft.Win32;

namespace WordCards;

/// <summary>Автозапуск через HKCU\...\Run (права администратора не нужны).</summary>
public static class Autostart
{
    const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "WordCards";

    static string ExePath => Environment.ProcessPath ?? "";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(ValueName) is string v && v.Length > 0;
    }

    public static void Set(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        if (enable) key.SetValue(ValueName, "\"" + ExePath + "\"");
        else key.DeleteValue(ValueName, false);
    }
}
