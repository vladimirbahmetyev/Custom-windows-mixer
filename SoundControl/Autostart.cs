using System;
using Microsoft.Win32;

namespace SoundControl
{
    /// <summary>Автозапуск через HKCU\...\Run (без прав администратора).</summary>
    public static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "SoundControl";

        private static string ExePath => Environment.ProcessPath ?? throw new InvalidOperationException("No process path");

        public static bool IsEnabled
        {
            get
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string v &&
                       v.Contains(ExePath, StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void Set(bool enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
                key.SetValue(ValueName, $"\"{ExePath}\"");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        /// <summary>Если exe переместили — обновить путь в реестре.</summary>
        public static void RefreshPathIfEnabled()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            if (key?.GetValue(ValueName) is string && !IsEnabled)
                Set(true);
        }
    }
}
