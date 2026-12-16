using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ODI.Services
{
    // Только чтение описания. Выбор подходящего устройства и проверка подписи остаются за Windows.
    internal sealed class DriverInfo
    {
        public string DeviceClass { get; private set; }
        public string Version { get; private set; }
        public string Name { get; private set; }
        public string Description { get; private set; }
        public string Platforms { get; private set; }
        public string Category => DeviceClass.Equals("Printer", StringComparison.OrdinalIgnoreCase) ? "Принтеры" :
            DeviceClass.Equals("Image", StringComparison.OrdinalIgnoreCase) ? "Сканеры и камеры" : "Драйверы";
        public string Warning { get; private set; }

        private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
        private static readonly Regex Platform = new Regex(@"^nt(x86|amd64|arm64|arm|ia64)(?:\.|$)", RegexOptions.IgnoreCase);

        public static DriverInfo Read(string path)
        {
            if (IgnoreCase.Equals(Path.GetFileName(path), "autorun.inf")) return null;
            var version = new Dictionary<string, string>(IgnoreCase);
            var strings = new Dictionary<string, string>(IgnoreCase);
            var sections = new HashSet<string>(IgnoreCase);
            bool genericSection = false;
            var models = new HashSet<string>(IgnoreCase);
            var architectures = new HashSet<string>(IgnoreCase);
            string section = "";
            foreach (var raw in File.ReadLines(path, Encoding.Default))
            {
                string line = raw.Split(';')[0].Trim();
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().Trim('"');
                string value = line.Substring(eq + 1).Trim().Trim('"');
                if (IgnoreCase.Equals(section, "Version")) version[key] = value;
                else if (IgnoreCase.Equals(section, "Strings")) strings[key] = value;
                else if (IgnoreCase.Equals(section, "Manufacturer"))
                {
                    var fields = value.Split(',').Select(f => f.Trim().Trim('"')).ToArray();
                    if (fields.Length == 1) genericSection = true;
                    sections.Add(fields[0]);
                    foreach (var field in fields.Skip(1))
                    {
                        sections.Add(fields[0] + "." + field);
                        var match = Platform.Match(field);
                        if (!match.Success) { genericSection = true; continue; }
                        string cpu = match.Groups[1].Value.ToLowerInvariant();
                        architectures.Add(cpu == "amd64" ? "x64" : cpu);
                    }
                }
                else if (sections.Contains(section))
                {
                    if (section.IndexOf('.') < 0) genericSection = true;
                    models.Add(key);
                }
            }
            if (!version.TryGetValue("Signature", out var signature) ||
                !(IgnoreCase.Equals(signature, "$Windows NT$") || IgnoreCase.Equals(signature, "$Chicago$")) ||
                !version.TryGetValue("Class", out var deviceClass) || string.IsNullOrWhiteSpace(deviceClass))
                return null;

            string Resolve(string input) => Regex.Replace(input ?? "", "%([^%]+)%",
                m => strings.TryGetValue(m.Groups[1].Value, out var text) ? text : m.Value);
            version.TryGetValue("Provider", out var provider);
            version.TryGetValue("DriverVer", out var driverVer);
            string[] names = models.Select(Resolve).Where(n => n.Length > 0 && !n.StartsWith("%")).Distinct(IgnoreCase).ToArray();
            var folder = new FileInfo(path).Directory;
            string label = folder.Name;
            if (Regex.IsMatch(label, @"^(32bit|64bit|arm64|x86|x64|inf|inf install|printer driver|scanner|spl)$", RegexOptions.IgnoreCase))
                label = folder.Parent?.Name ?? label;
            string title = names.Length == 1 ? names[0] : label + " · " + Path.GetFileNameWithoutExtension(path);
            string platforms = architectures.Count == 0 ? "не указана" : string.Join("/", architectures);
            if (genericSection && architectures.Count != 0 && !architectures.Contains("x86"))
                platforms += " + общая секция";
            string cat = version.TryGetValue("CatalogFile", out var catalog) ? Resolve(catalog) : null;
            return new DriverInfo
            {
                DeviceClass = deviceClass,
                Name = title + " [" + deviceClass + " · " + platforms + "]",
                Version = driverVer?.Split(',').Last().Trim() ?? "Неизвестно",
                Description = $"{Resolve(provider)} · {deviceClass} · {driverVer} · {platforms}\n" + string.Join(", ", names),
                Platforms = platforms,
                Warning = !string.IsNullOrEmpty(cat) && !cat.Contains("%") && !File.Exists(Path.Combine(folder.FullName, Path.GetFileName(cat)))
                    ? "Не найден " + cat : null
            };
        }
    }
}
