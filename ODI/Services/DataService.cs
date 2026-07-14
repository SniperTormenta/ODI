using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using ODI.Models;

namespace ODI.Services
{
    public static class DataService
    {
        /// <summary>
        /// Базовая директория приложения (папка, где лежит ODI.exe).
        /// Все относительные пути считаются от неё.
        /// </summary>
        private static readonly string BaseDirectory = AppDomain.CurrentDomain.BaseDirectory;

        private static readonly string CatalogPath = Path.Combine(BaseDirectory, "Catalog.json");
        private static readonly string ProfilesPath = Path.Combine(BaseDirectory, "Profiles.json");

        // ────────────────────────────────────────────
        //  КАТАЛОГ (мастер-список всех программ)
        // ────────────────────────────────────────────

        /// <summary>
        /// Сохранить мастер-каталог. Абсолютные пути конвертируются в относительные.
        /// </summary>
        public static void SaveCatalog(IEnumerable<SoftwareItem> items)
        {
            try
            {
                // Перед сохранением — пересчитываем RelativePath из FilePath
                foreach (var item in items)
                {
                    if (!string.IsNullOrEmpty(item.FilePath))
                    {
                        item.RelativePath = ToRelativePath(item.FilePath);
                    }
                }

                string json = JsonConvert.SerializeObject(items, Formatting.Indented);
                File.WriteAllText(CatalogPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DataService] Ошибка сохранения каталога: {ex.Message}");
            }
        }

        /// <summary>
        /// Загрузить мастер-каталог. Относительные пути конвертируются в абсолютные.
        /// </summary>
        public static List<SoftwareItem> LoadCatalog()
        {
            if (!File.Exists(CatalogPath))
                return new List<SoftwareItem>();

            try
            {
                string json = File.ReadAllText(CatalogPath);
                var items = JsonConvert.DeserializeObject<List<SoftwareItem>>(json) ?? new List<SoftwareItem>();

                foreach (var item in items)
                {
                    // Конвертируем относительный путь в абсолютный
                    if (!string.IsNullOrEmpty(item.RelativePath))
                    {
                        item.FilePath = ToAbsolutePath(item.RelativePath);
                    }

                    // Обратная совместимость: если RelativePath пуст, но FilePath есть (старый формат)
                    if (string.IsNullOrEmpty(item.RelativePath) && !string.IsNullOrEmpty(item.FilePath))
                    {
                        item.RelativePath = ToRelativePath(item.FilePath);
                    }

                    // Если Id пуст (старый формат) — генерируем новый
                    if (string.IsNullOrEmpty(item.Id))
                    {
                        item.Id = Guid.NewGuid().ToString("N");
                    }
                }

                return items;
            }
            catch
            {
                return new List<SoftwareItem>();
            }
        }

        // ────────────────────────────────────────────
        //  ПРОФИЛИ (виртуальные папки со ссылками)
        // ────────────────────────────────────────────

        /// <summary>
        /// Сохранить все профили.
        /// </summary>
        public static void SaveProfiles(IEnumerable<Profile> profiles)
        {
            try
            {
                string json = JsonConvert.SerializeObject(profiles, Formatting.Indented);
                File.WriteAllText(ProfilesPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DataService] Ошибка сохранения профилей: {ex.Message}");
            }
        }

        /// <summary>
        /// Загрузить все профили.
        /// </summary>
        public static List<Profile> LoadProfiles()
        {
            if (!File.Exists(ProfilesPath))
                return new List<Profile>();

            try
            {
                string json = File.ReadAllText(ProfilesPath);
                return JsonConvert.DeserializeObject<List<Profile>>(json) ?? new List<Profile>();
            }
            catch
            {
                return new List<Profile>();
            }
        }

        // ────────────────────────────────────────────
        //  УТИЛИТЫ ПУТЕЙ
        // ────────────────────────────────────────────

        /// <summary>
        /// Конвертировать абсолютный путь в относительный (относительно BaseDirectory).
        /// Например: E:\Software\chrome.exe → .\Software\chrome.exe
        /// Если файл вне базовой директории — сохраняет абсолютный путь как есть.
        /// </summary>
        public static string ToRelativePath(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath))
                return absolutePath;

            try
            {
                var baseUri = new Uri(BaseDirectory.TrimEnd('\\') + "\\");
                var fileUri = new Uri(absolutePath);

                var relativeUri = baseUri.MakeRelativeUri(fileUri);
                if (!relativeUri.IsAbsoluteUri)
                {
                    string relative = Uri.UnescapeDataString(relativeUri.ToString()).Replace('/', '\\');
                    if (!relative.StartsWith("..") && !relative.StartsWith("."))
                    {
                        relative = ".\\" + relative;
                    }
                    return relative;
                }
            }
            catch { }

            // Файл вне базовой директории (например на другом диске) — сохраняем абсолютный путь
            return absolutePath;
        }

        /// <summary>
        /// Конвертировать относительный путь в абсолютный.
        /// Например: .\Software\chrome.exe → E:\Software\chrome.exe
        /// Если путь уже абсолютный — возвращает как есть.
        /// </summary>
        public static string ToAbsolutePath(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
                return relativePath;

            // Если путь уже абсолютный (например, C:\... или D:\...)
            if (Path.IsPathRooted(relativePath) && !relativePath.StartsWith("."))
                return relativePath;

            try
            {
                return Path.GetFullPath(Path.Combine(BaseDirectory, relativePath));
            }
            catch
            {
                return relativePath;
            }
        }
    }
}