using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using ODI.Models;

namespace ODI.Services
{
    /// <summary>
    /// Универсальное определение формата файла и движка установщика.
    /// Названия конкретных программ и их правила здесь не хранятся.
    /// </summary>
    public static class InstallerDetector
    {
        private const int SignatureRegionSize = 8 * 1024 * 1024;
        private const int BufferSize = 64 * 1024;

        public static InstallerDetectionResult Detect(string filePath, FileVersionInfo versionInfo = null)
        {
            string extension = Path.GetExtension(filePath).ToLowerInvariant();

            switch (extension)
            {
                case ".msi":
                    return new InstallerDetectionResult(InstallerTypes.Msi, GetDefaultArguments(InstallerTypes.Msi), null);
                case ".inf":
                    return new InstallerDetectionResult(InstallerTypes.Inf, GetDefaultArguments(InstallerTypes.Inf), "Драйверы");
                case ".exe":
                    return DetectExecutable(filePath);
                default:
                    return new InstallerDetectionResult(InstallerTypes.Unknown, string.Empty, null);
            }
        }

        public static string GetDefaultArguments(string installerType)
        {
            switch (InstallerTypes.Normalize(installerType))
            {
                case InstallerTypes.Msi: return "/qn /norestart";
                case InstallerTypes.Inf: return "/install";
                case InstallerTypes.InnoSetup: return "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-";
                case InstallerTypes.Nsis: return "/S";
                case InstallerTypes.InstallShield: return "/s /v\"/qn\"";
                default: return string.Empty;
            }
        }

        private static InstallerDetectionResult DetectExecutable(string filePath)
        {
            if (ContainsSignature(filePath, "Inno Setup Setup Data") || ContainsSignature(filePath, "Inno Setup"))
                return CreateEngineResult(InstallerTypes.InnoSetup);

            if (ContainsSignature(filePath, "NullsoftInst") || ContainsSignature(filePath, "Nullsoft Install System"))
                return CreateEngineResult(InstallerTypes.Nsis);

            if (ContainsSignature(filePath, "InstallShield") || ContainsSignature(filePath, "Flexera Software"))
                return CreateEngineResult(InstallerTypes.InstallShield);

            return new InstallerDetectionResult(InstallerTypes.Exe, string.Empty, null);
        }

        private static InstallerDetectionResult CreateEngineResult(string installerType)
        {
            return new InstallerDetectionResult(installerType, GetDefaultArguments(installerType), null);
        }

        private static bool ContainsSignature(string filePath, string signature)
        {
            if (string.IsNullOrEmpty(signature) || !File.Exists(filePath))
                return false;

            byte[] pattern = Encoding.ASCII.GetBytes(signature.ToLowerInvariant());

            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, BufferSize, FileOptions.SequentialScan))
                {
                    if (ContainsInRegion(stream, 0, Math.Min(stream.Length, SignatureRegionSize), pattern))
                        return true;

                    return stream.Length > SignatureRegionSize &&
                           ContainsInRegion(stream, stream.Length - SignatureRegionSize, SignatureRegionSize, pattern);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            return false;
        }

        private static bool ContainsInRegion(FileStream stream, long offset, long length, byte[] pattern)
        {
            stream.Seek(offset, SeekOrigin.Begin);
            byte[] buffer = new byte[BufferSize + pattern.Length - 1];
            int carry = 0;
            long remaining = length;

            while (remaining > 0)
            {
                int read = stream.Read(buffer, carry, (int)Math.Min(BufferSize, remaining));
                if (read == 0)
                    break;

                int available = carry + read;
                if (ContainsIgnoreCase(buffer, available, pattern))
                    return true;

                carry = Math.Min(pattern.Length - 1, available);
                Buffer.BlockCopy(buffer, available - carry, buffer, 0, carry);
                remaining -= read;
            }

            return false;
        }

        private static bool ContainsIgnoreCase(byte[] buffer, int length, byte[] pattern)
        {
            for (int i = 0; i <= length - pattern.Length; i++)
            {
                int j = 0;
                while (j < pattern.Length && ToLowerAscii(buffer[i + j]) == pattern[j])
                    j++;

                if (j == pattern.Length)
                    return true;
            }

            return false;
        }

        private static byte ToLowerAscii(byte value)
        {
            return value >= (byte)'A' && value <= (byte)'Z'
                ? (byte)(value + ('a' - 'A'))
                : value;
        }
    }
}
