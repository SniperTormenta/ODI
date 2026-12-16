using ODI.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ODI.Services
{
    public sealed class DeploymentStep
    {
        public SoftwareItem Source { get; }
        public string Name { get; }
        public string FilePath { get; }
        public string InstallerType { get; }
        public string Arguments { get; }
        public string Sha256 { get; }
        public bool RequireConfirmation { get; }
        public bool Interactive => !Silent || RequireConfirmation;
        public bool Silent { get; }
        public string SkipReason { get; }

        public DeploymentStep(SoftwareItem item, bool silent, string arguments = null, bool manual = false)
        {
            Source = item;
            RequireConfirmation = item.RequireConfirmation;
            Name = item.Name;
            FilePath = item.FilePath;
            Sha256 = item.Sha256;
            var format = InstallerTypes.FromExtension(FilePath);
            InstallerType = InstallerTypes.IsSystemPackage(format) ? format : InstallerTypes.Normalize(item.InstallerType);
            if (!ScannerService.IsSupportedInstallerFile(FilePath)) SkipReason = "Неподдерживаемый тип файла";
            else if (!manual && item.InstallerType == InstallerTypes.Portable) SkipReason = "Portable: ручной запуск";
            else if (!File.Exists(FilePath)) SkipReason = "Файл не найден";
            else if (format == InstallerTypes.Inf)
            {
                try
                {
                    var driver = DriverInfo.Read(FilePath);
                    SkipReason = driver == null ? "Не является INF драйвера" : driver.Warning;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                { SkipReason = ex.Message; }
            }
            if (format == InstallerTypes.Exe && InstallerTypes.IsSystemPackage(InstallerType))
                InstallerType = InstallerTypes.Exe;
            Arguments = arguments ?? item.Arguments;
            Silent = silent && (InstallerType == InstallerTypes.Inf || !string.IsNullOrWhiteSpace(Arguments));
        }

        public static List<DeploymentStep> Build(IEnumerable<SoftwareItem> selected, Profile profile, bool silent)
        {
            var items = selected.Where(i => i.IsSelected).ToDictionary(i => i.Id);
            if (profile == null)
                return items.Values.OrderBy(i => i.Priority).Select(i => new DeploymentStep(i, silent)).ToList();
            return profile.Entries.Where(e => items.ContainsKey(e.SoftwareItemId)).OrderBy(e => e.SortOrder)
                .Select(e => new DeploymentStep(items[e.SoftwareItemId], silent, e.OverrideArguments)).ToList();
        }
    }
}
