using System;
using System.Windows.Forms;
using Microsoft.Win32;
using QYSwitcher.Core;

namespace QYSwitcher.Services
{
    internal static class Autostart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "QYSwitcher";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(ValueName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void Set(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null)
                    throw new InvalidOperationException("Не удалось открыть раздел автозапуска реестра.");
                if (enabled)
                    key.SetValue(ValueName, Settings.BuildAutostartCommand(Application.ExecutablePath), RegistryValueKind.String);
                else
                    key.DeleteValue(ValueName, false);
            }
        }
    }
}
