using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ODI.Models;

namespace ODI.Services
{
    public static class ScannerService
    {

        public static IEnumerable<string> Enumerate(string root, bool recursive, List<string> errors, CancellationToken token)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string dir = pending.Pop();
                string[] files;
                try
                {
                    files = Directory.GetFiles(dir);
                    if (recursive)
                        foreach (var sub in Directory.GetDirectories(dir))
                            if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) pending.Push(sub);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    errors.Add(dir + ": " + ex.Message);
                    continue;
                }
                foreach (var path in files.Where(IsSupportedInstallerFile)) yield return path;
            }
        }

        public static string Hash(string path, CancellationToken token = default)
        {
            using (var stream = File.OpenRead(path))
            using (var hash = SHA256.Create())
            {
                var buffer = new byte[131072];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    hash.TransformBlock(buffer, 0, read, buffer, 0);
                }
                hash.TransformFinalBlock(buffer, 0, 0);
                return BitConverter.ToString(hash.Hash).Replace("-", "");
            }
        }

        public static SoftwareItem ProcessSingleFile(string file, CancellationToken token = default)
        {
            if (!IsSupportedInstallerFile(file))
                return null;

            var driver = InstallerTypes.FromExtension(file) == InstallerTypes.Inf ? DriverInfo.Read(file) : null;
            if (InstallerTypes.FromExtension(file) == InstallerTypes.Inf && driver == null) return null;
            FileVersionInfo fileInfo = null;
            try { fileInfo = FileVersionInfo.GetVersionInfo(file); }
            catch { }

            string name = !string.IsNullOrWhiteSpace(fileInfo?.ProductName)
                ? fileInfo.ProductName
                : Path.GetFileNameWithoutExtension(file);

            InstallerDetectionResult detection = InstallerDetector.Detect(file, fileInfo);
            string installerType = detection.InstallerType;
            string arguments = detection.Arguments;
            string category = driver?.Category ?? detection.Category ?? DetectCategory(installerType);

            return new SoftwareItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = driver?.Name ?? name,
                Description = driver?.Description ?? fileInfo?.FileDescription ?? "Описание отсутствует",
                InstallerVersion = driver?.Version ?? fileInfo?.FileVersion ?? "Неизвестно",
                FilePath = file,
                Sha256 = Hash(file, token),
                RelativePath = DataService.ToRelativePath(file),
                IsSelected = false,
                InstallerType = installerType,
                Arguments = arguments,
                Priority = GetDefaultPriority(installerType, category),
                Category = category,
                Status = driver?.Warning ?? GetInitialStatus(installerType, arguments),
                IconPath = GetIconFromExe(file)
            };
        }

        public static string DetectInstallerType(string filePath, FileVersionInfo versionInfo = null)
        {
            return InstallerDetector.Detect(filePath, versionInfo).InstallerType;
        }

        public static string GetDefaultArguments(string installerType)
        {
            return InstallerDetector.GetDefaultArguments(installerType);
        }

        public static ImageSource GetIconFromExe(string filePath)
        {
            try
            {
                using (Icon sysIcon = Icon.ExtractAssociatedIcon(filePath))
                {
                    if (sysIcon != null)
                    {
                        ImageSource imageSource = Imaging.CreateBitmapSourceFromHIcon(
                            sysIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        imageSource.Freeze();
                        return imageSource;
                    }
                }
            }
            catch { }

            return null;
        }

        public static bool IsSupportedInstallerFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            return InstallerTypes.FromExtension(filePath) != InstallerTypes.Unknown;
        }

        private static string DetectCategory(string installerType)
        {
            switch (installerType)
            {
                case InstallerTypes.Inf:
                    return "Драйверы";
                default:
                    return "Без категории";
            }
        }

        private static int GetDefaultPriority(string installerType, string category)
        {
            if (installerType == InstallerTypes.Inf || category == "Драйверы")
                return 20;

            if (category == "Рантаймы" || category == "Система")
                return 30;

            return 50;
        }

        private static string GetInitialStatus(string installerType, string arguments)
        {
            if (installerType == InstallerTypes.Inf) return "Драйвер · PnPUtil";
            if (installerType == InstallerTypes.Portable)
                return "Portable: установка не требуется";

            if (installerType == InstallerTypes.Exe || string.IsNullOrWhiteSpace(arguments))
                return "Нужна проверка ключей";

            return "Ожидание";
        }

    }
}
