using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ODI.Models;

namespace ODI.Services
{
    public static class ScannerService
    {
        private static readonly string[] SupportedExtensions = { ".exe", ".msi", ".inf" };

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static List<SoftwareItem> ScanDirectory(string rootPath, bool includeSubdirectories)
        {
            var results = new List<SoftwareItem>();
            var searchOption = includeSubdirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

            try
            {
                var files = Directory.EnumerateFiles(rootPath, "*.*", searchOption)
                                     .Where(IsSupportedInstallerFile);

                foreach (var file in files)
                {
                    var item = ProcessSingleFile(file);
                    if (item != null)
                        results.Add(item);
                }
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("Нет доступа к некоторым папкам.", "Ошибка прав", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сканировании: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            return results;
        }

        public static SoftwareItem ProcessSingleFile(string file)
        {
            if (!IsSupportedInstallerFile(file))
                return null;

            FileVersionInfo fileInfo = null;
            try { fileInfo = FileVersionInfo.GetVersionInfo(file); }
            catch { }

            string name = !string.IsNullOrWhiteSpace(fileInfo?.ProductName)
                ? fileInfo.ProductName
                : Path.GetFileNameWithoutExtension(file);

            InstallerDetectionResult detection = InstallerDetector.Detect(file, fileInfo);
            string installerType = detection.InstallerType;
            string arguments = detection.Arguments;
            string category = detection.Category ?? DetectCategory(installerType);

            return new SoftwareItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                Description = fileInfo?.FileDescription ?? "Описание отсутствует",
                InstallerVersion = fileInfo?.FileVersion ?? "Неизвестно",
                FilePath = file,
                RelativePath = DataService.ToRelativePath(file),
                IsSelected = false,
                InstallerType = installerType,
                Arguments = arguments,
                Priority = GetDefaultPriority(installerType, category),
                Category = category,
                Status = GetInitialStatus(installerType, arguments),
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
                        DestroyIcon(sysIcon.Handle);
                        imageSource.Freeze();
                        return imageSource;
                    }
                }
            }
            catch { }

            return null;
        }

        private static bool IsSupportedInstallerFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            string extension = Path.GetExtension(filePath);
            return SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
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
            if (installerType == InstallerTypes.Portable)
                return "Portable: установка не требуется";

            if (installerType == InstallerTypes.Exe || string.IsNullOrWhiteSpace(arguments))
                return "Нужна проверка ключей";

            return "Ожидание";
        }

    }
}
