namespace ODI.Models
{
    /// <summary>
    /// Форматы и движки установщиков, которые видит пользователь.
    /// Для фирменных установщиков используются отдельные правила.
    /// </summary>
    public static class InstallerTypes
    {
        public static readonly string[] All =
        {
            Unknown, Exe, Msi, Msp, Msu, Inf, InnoSetup, Nsis, InstallShield,
            Burn, Advanced, Install4j, InstallBuilder, Squirrel, Qt, InstallAware,
            Wise, SetupFactory, SevenZipInstaller, SevenZip, WinRar, Portable
        };

        public const string Unknown = "Unknown";
        public const string Exe = "EXE";
        public const string Msi = "MSI";
        public const string Inf = "INF";
        public const string InnoSetup = "InnoSetup";
        public const string Nsis = "NSIS";
        public const string InstallShield = "InstallShield";
        public const string Msp = "MSP";
        public const string Msu = "MSU";
        public const string Burn = "WiX Burn";
        public const string Advanced = "Advanced Installer";
        public const string Install4j = "install4j";
        public const string InstallBuilder = "InstallBuilder";
        public const string Squirrel = "Squirrel.Windows";
        public const string Qt = "Qt Installer Framework";
        public const string InstallAware = "InstallAware";
        public const string Wise = "Wise Installer";
        public const string SetupFactory = "Setup Factory";
        public const string SevenZipInstaller = "7-Zip Installer";
        public const string SevenZip = "7-Zip SFX";
        public const string WinRar = "WinRAR SFX";
        public const string Portable = "Portable";

        public static string FromExtension(string path)
        {
            switch (System.IO.Path.GetExtension(path)?.ToLowerInvariant())
            {
                case ".msi": return Msi;
                case ".msp": return Msp;
                case ".msu": return Msu;
                case ".inf": return Inf;
                case ".exe": return Exe;
                default: return Unknown;
            }
        }

        public static bool IsSystemPackage(string type) =>
            type == Msi || type == Msp || type == Msu || type == Inf;

        public static string Normalize(string installerType)
        {
            if (string.Equals(installerType, "GenericExe", System.StringComparison.OrdinalIgnoreCase))
                return Exe;

            if (string.Equals(installerType, "WiX", System.StringComparison.OrdinalIgnoreCase))
                return Msi;

            return string.IsNullOrWhiteSpace(installerType) ? Unknown : installerType;
        }
    }
}
