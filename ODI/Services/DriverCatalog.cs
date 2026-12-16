using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ODI.Services
{
    internal sealed class DriverCandidate
    {
        public bool Include { get; set; }
        public string Kind { get; set; }
        public string Title { get; set; }
        public string Version { get; set; }
        public string Note { get; set; }
        public string Path { get; set; }
        public string Relative { get; set; }
        public DriverInfo Driver { get; set; }
        public string Details => Path + (Driver == null ? "" : "\n" + Driver.Description.Split('\n')[0]);
        public bool Auxiliary { get; set; }
    }

    internal static class DriverCatalog
    {
        private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
        private static readonly string[] Launchers = { "setup.exe", "install.exe", "kminstall.exe" };

        public static List<DriverCandidate> Discover(string root, List<string> files, List<string> errors, CancellationToken token)
        {
            var result = new List<DriverCandidate>();
            var packageFolders = new HashSet<string>(files.Where(p => IgnoreCase.Equals(Path.GetExtension(p), ".inf") ||
                Launchers.Contains(Path.GetFileName(p), IgnoreCase)).Select(Path.GetDirectoryName), IgnoreCase);
            var hashes = new HashSet<string>(IgnoreCase);
            string prefix = root.TrimEnd('\\') + "\\";
            foreach (string path in files)
            {
                token.ThrowIfCancellationRequested();
                string extension = Path.GetExtension(path).ToLowerInvariant();
                string file = Path.GetFileName(path);
                string relative = path.Substring(prefix.Length);
                if (extension == ".inf")
                {
                    try
                    {
                        var driver = DriverInfo.Read(path);
                        if (driver == null) continue;
                        bool duplicate = !hashes.Add(ScannerService.Hash(path, token));
                        result.Add(new DriverCandidate
                        {
                            Path = path, Relative = relative, Driver = driver, Title = driver.Name,
                            Kind = driver.Category == "Драйверы" ? driver.DeviceClass : driver.Category,
                            Version = driver.Version, Note = driver.Warning ?? (duplicate ? "Повтор INF" : driver.Platforms),
                            Auxiliary = driver.Category == "Драйверы" || duplicate
                        });
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    { errors.Add(path + ": " + ex.Message); }
                    continue;
                }
                if (extension != ".exe" && extension != ".msi") continue;
                string dir = Path.GetDirectoryName(path);
                bool main = Launchers.Contains(file, IgnoreCase);
                bool nested = false;
                for (var parent = Directory.GetParent(dir); parent != null && parent.FullName.Length >= root.Length; parent = parent.Parent)
                    if (packageFolders.Contains(parent.FullName)) { nested = true; break; }
                bool auxiliary = nested || (!main && packageFolders.Contains(dir)) ||
                    file.StartsWith("uninstall", StringComparison.OrdinalIgnoreCase) ||
                    file.StartsWith("vcredist", StringComparison.OrdinalIgnoreCase) ||
                    file.StartsWith("coinst", StringComparison.OrdinalIgnoreCase);
                if (extension == ".msi" && file.IndexOf("TWAIN", StringComparison.OrdinalIgnoreCase) >= 0)
                    auxiliary = false;
                result.Add(new DriverCandidate
                {
                    Path = path, Relative = relative, Kind = extension == ".msi" ? "Пакет MSI" : "Мастер EXE",
                    Title = main ? new DirectoryInfo(dir).Name + " · " + file : file,
                    Note = auxiliary ? "Компонент" : "Обычный запуск", Auxiliary = auxiliary
                });
            }
            return result.OrderBy(x => x.Auxiliary).ThenBy(x => x.Kind).ThenBy(x => x.Relative).ToList();
        }
    }
}
