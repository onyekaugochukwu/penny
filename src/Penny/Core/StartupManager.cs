using System;
using Microsoft.Win32;

namespace Penny
{
    /// <summary>"Start with Windows" via the per-user Run key (no admin rights needed).</summary>
    public static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Penny";

        public static void Apply(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                                ?? Registry.CurrentUser.CreateSubKey(RunKey);
                if (enabled)
                {
                    string exe = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exe)) key.SetValue(ValueName, $"\"{exe}\" --startup");
                }
                else if (key.GetValue(ValueName) != null)
                {
                    key.DeleteValue(ValueName, false);
                }
            }
            catch (Exception ex) { App.LogCrash(ex); }
        }
    }
}
