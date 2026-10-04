namespace ODI.Models
{
    /// <summary>
    /// Форматы и движки установщиков, которые видит пользователь.
    /// Названия конкретных продуктов сюда не входят.
    /// </summary>
    public static class InstallerTypes
    {
        public static readonly string[] All =
        {
            Unknown, Exe, Msi, Inf, InnoSetup, Nsis, InstallShield, Portable
        };

        public const string Unknown = "Unknown";
        public const string Exe = "EXE";
        public const string Msi = "MSI";
        public const string Inf = "INF";
        public const string InnoSetup = "InnoSetup";
        public const string Nsis = "NSIS";
        public const string InstallShield = "InstallShield";
        public const string Portable = "Portable";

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
