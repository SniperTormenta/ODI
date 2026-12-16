using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ODI.Models;

namespace ODI.Services
{
    /// <summary>
    /// Универсальное определение формата файла и движка установщика.
    /// </summary>
    public static class InstallerDetector
    {
        private const int SignatureRegionSize = 8 * 1024 * 1024;
        private const int BufferSize = 64 * 1024;

        public static InstallerDetectionResult Detect(string filePath, FileVersionInfo versionInfo = null)
        {
            string type = InstallerTypes.FromExtension(filePath);
            if (type == InstallerTypes.Exe) return DetectExecutable(filePath, versionInfo);
            string category = type == InstallerTypes.Inf ? "Драйверы" :
                type == InstallerTypes.Msu || type == InstallerTypes.Msp ? "Обновления" : null;
            return new InstallerDetectionResult(type, GetDefaultArguments(type), category);
        }

        public static string GetDefaultArguments(string installerType)
        {
            switch (InstallerTypes.Normalize(installerType))
            {
                case InstallerTypes.Msi: return "/qn /norestart";
                case InstallerTypes.Msp: return "/qn /norestart REINSTALL=ALL REINSTALLMODE=omus";
                case InstallerTypes.Msu: return "/quiet /norestart";
                case InstallerTypes.Burn: return "-quiet -norestart";
                case InstallerTypes.Advanced: return "/exenoui /qn /norestart";
                case InstallerTypes.Install4j: return "-q";
                case InstallerTypes.InstallBuilder: return "--mode unattended";
                case InstallerTypes.Squirrel: return "--silent";
                case InstallerTypes.Inf: return string.Empty;
                case InstallerTypes.InnoSetup: return "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-";
                case InstallerTypes.SevenZipInstaller:
                case InstallerTypes.Nsis: return "/S";
                case InstallerTypes.InstallShield: return "/s /v\"/qn\"";
                default: return string.Empty;
            }
        }

        private sealed class Signature
        {
            public string Type { get; }
            public string[] Patterns { get; }

            public Signature(string type, params string[] markers)
            {
                Type = type;
                Patterns = markers.SelectMany(m => new[] { m, Encoding.ASCII.GetString(Encoding.Unicode.GetBytes(m)) })
                    .Select(m => m.ToLowerInvariant()).ToArray();
            }
        }

        // Специфичные признаки оболочки имеют приоритет над вложенными установщиками.
        private static readonly Signature[] Rules =
        {
            new Signature(InstallerTypes.Burn, ".wixburn", "WixBundleOriginalSource"),
            new Signature(InstallerTypes.SevenZip, "7-Zip SFX", "7zS.sfx", "7zSD.sfx", ";!@Install@!UTF-8!"),
            new Signature(InstallerTypes.WinRar, "WinRAR SFX", "WinRAR self-extracting archive", "RAR SFX archive"),
            new Signature(InstallerTypes.Advanced, "Advanced Installer EXE Bootstrapper", "Advanced Installer Bootstrapper", "/exenoui"),
            new Signature(InstallerTypes.Squirrel, "Squirrel.Windows", "SquirrelSetup.log", "Squirrel Setup"),
            new Signature(InstallerTypes.Install4j, "install4j.exe", "install4j wizard", "com.install4j", "INSTALL4J_JAVA_HOME"),
            new Signature(InstallerTypes.InstallBuilder, "BitRock InstallBuilder", "VMware InstallBuilder", "InstallBuilder Installer"),
            new Signature(InstallerTypes.Qt, "Qt Installer Framework", "QInstaller::", "org.qt-project.ifw"),
            new Signature(InstallerTypes.InstallAware, "InstallAware Wizard", "InstallAware Setup"),
            new Signature(InstallerTypes.Wise, "Wise Installation Wizard", "Wise Installation System", "Wise Solutions, Inc."),
            new Signature(InstallerTypes.SetupFactory, "Setup Factory Runtime", "Setup Factory Installer"),
            new Signature(InstallerTypes.InnoSetup, "Inno Setup"),
            new Signature(InstallerTypes.Nsis, "NullsoftInst", "Nullsoft Install System"),
            new Signature(InstallerTypes.InstallShield, "InstallShield", "Flexera Software")
        };

        private static readonly int Overlap = Rules.SelectMany(r => r.Patterns).Max(m => m.Length) - 1;

        // Индекс первых двух байтов: один проход по блоку вместо поиска каждой строки отдельно.
        private static readonly List<KeyValuePair<int, string>>[] Prefixes = BuildIndex();

        private static int Prefix(char a, char b) => (a << 8) | b;

        private static List<KeyValuePair<int, string>>[] BuildIndex()
        {
            var index = new List<KeyValuePair<int, string>>[65536];
            for (int i = 0; i < Rules.Length; i++)
                foreach (var pattern in Rules[i].Patterns)
                {
                    int key = Prefix(pattern[0], pattern[1]);
                    if (index[key] == null) index[key] = new List<KeyValuePair<int, string>>();
                    index[key].Add(new KeyValuePair<int, string>(i, pattern));
                }
            return index;
        }

        private static void Match(string value, ref int best)
        {
            string block = value.ToLowerInvariant();
            for (int offset = 0; offset + 1 < block.Length && best > 0; offset++)
            {
                if (block[offset] > 127 || block[offset + 1] > 127) continue;
                var candidates = Prefixes[Prefix(block[offset], block[offset + 1])];
                if (candidates == null) continue;
                foreach (var pair in candidates)
                {
                    if (pair.Key >= best) break;
                    if (offset + pair.Value.Length <= block.Length &&
                        string.CompareOrdinal(block, offset, pair.Value, 0, pair.Value.Length) == 0)
                    {
                        best = pair.Key;
                        break;
                    }
                }
            }
        }

        private static InstallerDetectionResult DetectExecutable(string filePath, FileVersionInfo versionInfo)
        {
            if (versionInfo == null)
            {
                try { versionInfo = FileVersionInfo.GetVersionInfo(filePath); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception) { }
            }
            if (versionInfo?.FileDescription == "7-Zip Installer" && versionInfo.ProductName == "7-Zip" &&
                string.Equals(versionInfo.OriginalFilename, "7zipInstall.exe", StringComparison.OrdinalIgnoreCase))
                return new InstallerDetectionResult(InstallerTypes.SevenZipInstaller,
                    GetDefaultArguments(InstallerTypes.SevenZipInstaller), "Утилиты");

            int best = Rules.Length;
            if (versionInfo != null)
                Match($"{versionInfo.FileDescription}|{versionInfo.ProductName}|{versionInfo.OriginalFilename}", ref best);
            try
            {
                using (var stream = File.OpenRead(filePath))
                {
                    ScanRegion(stream, Math.Min(stream.Length, SignatureRegionSize), ref best);
                    if (best != 0 && stream.Length > SignatureRegionSize)
                    {
                        stream.Position = Math.Max(SignatureRegionSize - Overlap, stream.Length - SignatureRegionSize);
                        ScanRegion(stream, stream.Length - stream.Position, ref best);
                    }
                }
            }
            catch (IOException) { best = Rules.Length; }
            catch (UnauthorizedAccessException) { best = Rules.Length; }
            var type = best == Rules.Length ? InstallerTypes.Exe : Rules[best].Type;
            return new InstallerDetectionResult(type, GetDefaultArguments(type), null);
        }

        private static void ScanRegion(Stream stream, long remaining, ref int best)
        {
            var bytes = new byte[BufferSize + Overlap];
            int carry = 0;
            while (remaining > 0 && best > 0)
            {
                int read = stream.Read(bytes, carry, (int)Math.Min(BufferSize, remaining));
                if (read == 0) break;
                int length = carry + read;
                Match(Encoding.ASCII.GetString(bytes, 0, length), ref best);
                carry = Math.Min(length, Overlap);
                Buffer.BlockCopy(bytes, length - carry, bytes, 0, carry);
                remaining -= read;
            }
        }
    }
}
