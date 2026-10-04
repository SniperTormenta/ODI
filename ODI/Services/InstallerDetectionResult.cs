namespace ODI.Services
{
    public sealed class InstallerDetectionResult
    {
        public InstallerDetectionResult(string installerType, string arguments, string category)
        {
            InstallerType = installerType;
            Arguments = arguments ?? string.Empty;
            Category = category;
        }

        public string InstallerType { get; }
        public string Arguments { get; }
        public string Category { get; }
    }
}
