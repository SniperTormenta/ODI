using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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

        private static readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static event Action<string> Warning;

        public static void SaveCatalog(IEnumerable<SoftwareItem> items)
        {
            foreach (var item in items)
                item.RelativePath = ToRelativePath(item.FilePath);
            Save(CatalogPath, items);
        }

        public static void SaveProfiles(IEnumerable<Profile> profiles) => Save(ProfilesPath, profiles);
        public static List<Profile> LoadProfiles() => Load(ProfilesPath, ReadProfiles);
        public static List<SoftwareItem> LoadCatalog() => Load(CatalogPath, ReadCatalog);

        internal static List<T> Load<T>(string path, Func<string, List<T>> parse)
        {
            try
            {
                return parse(File.ReadAllText(path));
            }
            catch (FileNotFoundException) when (!File.Exists(path + ".bak")) { return new List<T>(); }
            catch (Exception ex)
            {
                Blocked.Add(path);
                if (ex is NotSupportedException || ex is UnauthorizedAccessException ||
                    (ex is IOException && !(ex is FileNotFoundException)))
                {
                    Warning?.Invoke(path + ": " + ex.Message + ". Запись отключена.");
                    return new List<T>();
                }
                try
                {
                    var backup = parse(File.ReadAllText(path + ".bak"));
                    string damaged = path + ".damaged-" + Guid.NewGuid().ToString("N");
                    if (File.Exists(path)) File.Replace(path + ".bak", path, damaged);
                    else File.Move(path + ".bak", path);
                    Blocked.Remove(path);
                    Warning?.Invoke("Восстановлена резервная копия: " + path);
                    return backup;
                }
                catch (Exception recovery)
                {
                    Warning?.Invoke($"Не удалось загрузить {path}: {ex.Message}\nРезервная копия: {recovery.Message}\nЗапись заблокирована до перезапуска.");
                    return new List<T>();
                }
            }
        }

        private static void Save(string path, object items)
        {
            if (Blocked.Count != 0)
            {
                Warning?.Invoke("Изменения не сохранены. Восстановите базу и перезапустите ODI.");
                return;
            }
            try { Write(path, items); }
            catch (Exception ex) { Warning?.Invoke($"Не удалось сохранить {path}: {ex.Message}"); }
        }

        public static void Write(string path, object items)
        {
            var json = JsonConvert.SerializeObject(new { SchemaVersion = 1, Items = items }, Formatting.Indented);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, json);
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static JArray Entries(string json)
        {
            var root = JToken.Parse(json);
            if (root is JArray legacy) return legacy;
            if (!(root is JObject obj) || obj["SchemaVersion"] == null)
                throw new InvalidDataException("Нет версии формата");
            if (obj["SchemaVersion"].ToString() != "1")
                throw new NotSupportedException("Неизвестная версия данных");
            return obj["Items"] as JArray ?? throw new InvalidDataException("Нет массива Items");
        }

        public static List<SoftwareItem> ReadCatalog(string json)
        {
            var items = new List<SoftwareItem>();
            var ids = new HashSet<string>();
            foreach (JObject row in Entries(json))
            {
                var item = row.ToObject<SoftwareItem>();
                if (string.IsNullOrWhiteSpace(item.Id)) item.Id = Guid.NewGuid().ToString("N");
                if (!ids.Add(item.Id)) throw new InvalidDataException("Повтор ID программы");
                var path = string.IsNullOrWhiteSpace(item.RelativePath) ? (string)row["FilePath"] : item.RelativePath;
                if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("Нет пути программы");
                item.FilePath = ToAbsolutePath(path);
                item.RelativePath = ToRelativePath(item.FilePath);
                item.InstallerType = InstallerTypes.Normalize(item.InstallerType);
                items.Add(item);
            }
            return items;
        }

        public static List<Profile> ReadProfiles(string json)
        {
            var rows = Entries(json);
            if (rows.Any(row => !(row is JObject) || !(row["Entries"] is JArray)))
                throw new InvalidDataException("Нет списка программ профиля");
            var profiles = rows.ToObject<List<Profile>>();
            var ids = new HashSet<string>();
            foreach (var profile in profiles)
            {
                if (profile == null || string.IsNullOrWhiteSpace(profile.Name) || profile.Entries == null)
                    throw new InvalidDataException("Некорректный профиль");
                if (string.IsNullOrWhiteSpace(profile.Id)) profile.Id = Guid.NewGuid().ToString("N");
                if (!ids.Add(profile.Id)) throw new InvalidDataException("Повтор ID профиля");
                var links = new HashSet<string>();
                foreach (var entry in profile.Entries)
                    if (string.IsNullOrWhiteSpace(entry?.SoftwareItemId) || !links.Add(entry.SoftwareItemId))
                        throw new InvalidDataException("Некорректная ссылка в профиле");
            }
            return profiles;
        }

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
                    if (relative.StartsWith("..\\")) return absolutePath;
                    if (!relative.StartsWith("."))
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
