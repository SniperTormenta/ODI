using Microsoft.Win32;
using System;
using System.Collections.Generic;

namespace ODI.Services
{
    public static class InstalledSoftwareService
    {
        // Не сопоставляем разные продукты по частичному совпадению имени.
        public static Dictionary<string, string> Read()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                if (!Environment.Is64BitOperatingSystem && view == RegistryView.Registry64) continue;
                try
                {
                    using (var root = RegistryKey.OpenBaseKey(hive, view))
                    using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (key == null) continue;
                        foreach (var id in key.GetSubKeyNames())
                        {
                            using (var entry = key.OpenSubKey(id))
                            {
                                string name = (entry?.GetValue("DisplayName") as string)?.Trim();
                                string version = entry?.GetValue("DisplayVersion") as string;
                                if (string.IsNullOrEmpty(name)) continue;
                                version = string.IsNullOrWhiteSpace(version) ? "Есть" : version;
                                if (result.TryGetValue(name, out var previous) && previous != version)
                                    version = "Несколько версий";
                                result[name] = version;
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is System.IO.IOException)
                {
                    System.Diagnostics.Trace.WriteLine(ex);
                }
            }
            return result;
        }
    }
}
