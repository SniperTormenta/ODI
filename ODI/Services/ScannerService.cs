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
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static List<SoftwareItem> ScanDirectory(string rootPath, bool includeSubdirectories)
        {
            var results = new List<SoftwareItem>();
            var extensions = new[] { ".exe", ".msi", ".inf" };
            var searchOption = includeSubdirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

            try
            {
                var files = Directory.EnumerateFiles(rootPath, "*.*", searchOption)
                                     .Where(f => extensions.Contains(Path.GetExtension(f).ToLower()));

                foreach (var file in files)
                {
                    var fileInfo = FileVersionInfo.GetVersionInfo(file);

                    string name = !string.IsNullOrWhiteSpace(fileInfo.ProductName)
                                  ? fileInfo.ProductName
                                  : Path.GetFileNameWithoutExtension(file);

                    string installerType = DetectInstallerType(file, fileInfo);
                    string arguments = GetDefaultArguments(installerType);

                    results.Add(new SoftwareItem
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Name = name,
                        Description = fileInfo.FileDescription ?? "Описание отсутствует",
                        InstallerVersion = fileInfo.FileVersion ?? "Неизвестно",
                        FilePath = file,
                        RelativePath = DataService.ToRelativePath(file),
                        IsSelected = false,
                        InstallerType = installerType,
                        Arguments = arguments,
                        Priority = 50,
                        Category = "Без категории",
                        IconPath = GetIconFromExe(file)
                    });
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

        /// <summary>
        /// Обработать один файл и вернуть SoftwareItem.
        /// Возвращает null, если файл не является установщиком (.exe, .msi).
        /// </summary>
        public static SoftwareItem ProcessSingleFile(string file)
        {
            var extensions = new[] { ".exe", ".msi", ".inf" };
            if (!extensions.Contains(Path.GetExtension(file).ToLower()))
                return null;

            try
            {
                var fileInfo = FileVersionInfo.GetVersionInfo(file);

                string name = !string.IsNullOrWhiteSpace(fileInfo.ProductName)
                              ? fileInfo.ProductName
                              : Path.GetFileNameWithoutExtension(file);

                string installerType = DetectInstallerType(file, fileInfo);
                string arguments = GetDefaultArguments(installerType);

                return new SoftwareItem
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = name,
                    Description = fileInfo.FileDescription ?? "Описание отсутствует",
                    InstallerVersion = fileInfo.FileVersion ?? "Неизвестно",
                    FilePath = file,
                    RelativePath = DataService.ToRelativePath(file),
                    IsSelected = false,
                    InstallerType = installerType,
                    Arguments = arguments,
                    Priority = 50,
                    Category = "Без категории",
                    IconPath = GetIconFromExe(file)
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Определить тип установщика на основе метаданных файла.
        /// </summary>
        public static string DetectInstallerType(string filePath, FileVersionInfo versionInfo = null)
        {
            string ext = Path.GetExtension(filePath).ToLower();

            if (ext == ".msi")
                return "MSI";
            
            if (ext == ".inf")
                return "INF";

            if (versionInfo == null)
            {
                try { versionInfo = FileVersionInfo.GetVersionInfo(filePath); }
                catch { return "Unknown"; }
            }

            // Собираем все текстовые метаданные для поиска
            string allMeta = string.Join(" ",
                versionInfo.FileDescription ?? "",
                versionInfo.ProductName ?? "",
                versionInfo.CompanyName ?? "",
                versionInfo.InternalName ?? "",
                versionInfo.OriginalFilename ?? "",
                versionInfo.Comments ?? ""
            ).ToLower();

            if (allMeta.Contains("inno setup") || allMeta.Contains("inno "))
                return "InnoSetup";

            if (allMeta.Contains("nullsoft") || allMeta.Contains("nsis"))
                return "NSIS";

            if (allMeta.Contains("installshield") || allMeta.Contains("flexera"))
                return "InstallShield";

            if (allMeta.Contains("wix") || allMeta.Contains("windows installer"))
                return "WiX";

            return "Unknown";
        }

        /// <summary>
        /// Получить аргументы тихой установки по типу установщика.
        /// </summary>
        public static string GetDefaultArguments(string installerType)
        {
            switch (installerType)
            {
                case "MSI":
                    return "/qn /norestart";
                case "InnoSetup":
                    return "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-";
                case "NSIS":
                    return "/S";
                case "InstallShield":
                    return "/s /v\"/qn\"";
                case "WiX":
                    return "/quiet /norestart";
                case "INF":
                    return "/install";
                default:
                    return "";
            }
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
    }
}