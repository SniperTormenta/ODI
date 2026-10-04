using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using ODI.Models;

namespace ODI.Services
{
    public static class DeployService
    {
        /// <summary>
        /// Папка для логов — рядом с ODI.exe.
        /// </summary>
        private static readonly string LogDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");

        /// <summary>
        /// Таймаут установки одной программы (30 минут).
        /// Предотвращает зависание очереди из-за зависшего инсталлятора.
        /// </summary>
        private static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(30);

        /// <summary>
        /// Путь к текущему лог-файлу сессии.
        /// </summary>
        private static string _currentLogFile;

        /// <summary>
        /// Инициализировать новую сессию логирования.
        /// Вызывается один раз перед началом массовой установки.
        /// </summary>
        public static string StartSession()
        {
            if (!Directory.Exists(LogDirectory))
                Directory.CreateDirectory(LogDirectory);

            _currentLogFile = Path.Combine(LogDirectory, $"deploy_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log");

            WriteLog("═══════════════════════════════════════════════════");
            WriteLog($"  ODI Deploy Session — {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            WriteLog($"  Машина: {Environment.MachineName}");
            WriteLog($"  Пользователь: {Environment.UserName}");
            WriteLog("═══════════════════════════════════════════════════");
            WriteLog("");

            return _currentLogFile;
        }

        /// <summary>
        /// Установить одну программу асинхронно.
        /// </summary>
        public static async Task<InstallResult> InstallAsync(SoftwareItem item, bool isSilent, string overrideArguments = null)
        {
            var result = new InstallResult
            {
                SoftwareName = item.Name,
                StartTime = DateTime.Now
            };

            return await Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(item.FilePath))
                    {
                        result.Success = false;
                        result.ErrorMessage = "Файл не найден";
                        result.ExitCode = -1;
                        LogResult(result);
                        return result;
                    }

                    WriteLog($"[СТАРТ] {item.Name}");
                    WriteLog($"  Путь: {item.FilePath}");
                    string installerType = InstallerTypes.Normalize(item.InstallerType);
                    WriteLog($"  Тип: {installerType}");
                    WriteLog($"  Режим: {(isSilent ? "Тихий" : "Обычный")}");

                    ProcessStartInfo startInfo = new ProcessStartInfo
                    {
                        FileName = item.FilePath,
                        UseShellExecute = true,
                        WindowStyle = isSilent ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
                    };

                    string activeArguments = overrideArguments ?? item.Arguments;

                    if (isSilent && !string.IsNullOrWhiteSpace(activeArguments))
                    {
                        startInfo.Arguments = activeArguments;
                        WriteLog($"  Аргументы: {activeArguments}");
                    }

                    // MSI-файлы запускаются через msiexec
                    if (installerType == InstallerTypes.Msi && isSilent)
                    {
                        startInfo.FileName = "msiexec.exe";
                        startInfo.Arguments = $"/i \"{item.FilePath}\" {activeArguments}";
                        WriteLog($"  Команда: msiexec.exe {startInfo.Arguments}");
                    }
                    
                    // INF-драйверы устанавливаются через pnputil
                    if (installerType == InstallerTypes.Inf)
                    {
                        startInfo.FileName = "pnputil.exe";
                        // Если activeArguments содержит /install, используем его, иначе используем жестко заданный аргумент.
                        // Команда pnputil требует /add-driver "путь" /install
                        startInfo.Arguments = $"/add-driver \"{item.FilePath}\" /install";
                        WriteLog($"  Команда: pnputil.exe {startInfo.Arguments}");
                    }

                    using (Process process = Process.Start(startInfo))
                    {
                        if (process != null)
                        {
                            bool exited = process.WaitForExit((int)InstallTimeout.TotalMilliseconds);

                            if (!exited)
                            {
                                // Таймаут — убиваем процесс
                                try { process.Kill(); } catch { }
                                result.Success = false;
                                result.ExitCode = -999;
                                result.ErrorMessage = $"Таймаут ({InstallTimeout.TotalMinutes} мин). Процесс принудительно завершён.";
                                result.EndTime = DateTime.Now;
                                LogResult(result);
                                return result;
                            }

                            result.ExitCode = process.ExitCode;
                            result.Success = IsSuccessExitCode(process.ExitCode, installerType);
                            result.EndTime = DateTime.Now;

                            if (!result.Success)
                            {
                                result.ErrorMessage = GetExitCodeDescription(process.ExitCode, installerType);
                            }

                            LogResult(result);
                            return result;
                        }

                        result.Success = false;
                        result.ErrorMessage = "Не удалось запустить процесс";
                        result.ExitCode = -2;
                        LogResult(result);
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.ErrorMessage = ex.Message;
                    result.ExitCode = -3;
                    result.EndTime = DateTime.Now;
                    LogResult(result);
                    return result;
                }
            });
        }

        /// <summary>
        /// Проверить, является ли код выхода успешным для данного типа установщика.
        /// </summary>
        private static bool IsSuccessExitCode(int exitCode, string installerType)
        {
            // Общие успешные коды
            if (exitCode == 0) return true;
            if (exitCode == 3010) return true; // Требуется перезагрузка

            switch (installerType)
            {
                case "InnoSetup":
                    // 0 = Успех
                    return exitCode == 0;

                case "NSIS":
                    // 0 = Успех
                    return exitCode == 0;

                case "MSI":
                case "WiX":
                    // 0 = Успех, 3010 = Требуется перезагрузка, 1641 = Перезагрузка инициирована
                    return exitCode == 0 || exitCode == 3010 || exitCode == 1641;
                    
                case "INF":
                    // 0 = Успех, 259 = Драйвер добавлен, но устройство не подключено, 3010 = Перезагрузка
                    return exitCode == 0 || exitCode == 259 || exitCode == 3010;

                default:
                    return exitCode == 0 || exitCode == 3010;
            }
        }

        /// <summary>
        /// Человекочитаемое описание кода выхода.
        /// </summary>
        private static string GetExitCodeDescription(int exitCode, string installerType)
        {
            // Общие коды Windows Installer
            switch (exitCode)
            {
                case 1: return "Код 1 — Некорректные параметры";
                case 2: return "Код 2 — Пользователь отменил установку";
                case 3: return "Код 3 — Фатальная ошибка";
                case 5: return "Код 5 — Отказано в доступе (нет прав администратора?)";
                case 1602: return "Код 1602 — Установка отменена пользователем";
                case 1603: return "Код 1603 — Фатальная ошибка при установке";
                case 1618: return "Код 1618 — Другая установка уже выполняется";
                case 1619: return "Код 1619 — Пакет установки не найден";
                case 1633: return "Код 1633 — Платформа не поддерживается";
                case 1638: return "Код 1638 — Более новая версия уже установлена";
                case 3010: return "Код 3010 — Успешно, требуется перезагрузка";
                case 259:  return "Код 259 — Драйвер добавлен, но устройство не подключено (норма)";
                case -999: return "Таймаут — процесс завис";
                default: return $"Код выхода: {exitCode}";
            }
        }

        /// <summary>
        /// Записать результат установки в лог.
        /// </summary>
        private static void LogResult(InstallResult result)
        {
            string status = result.Success ? "✅ УСПЕХ" : "❌ ОШИБКА";
            string duration = result.EndTime != default
                ? $" ({(result.EndTime - result.StartTime).TotalSeconds:F1} сек)"
                : "";

            WriteLog($"  [{status}] Код: {result.ExitCode}{duration}");

            if (!result.Success && !string.IsNullOrEmpty(result.ErrorMessage))
            {
                WriteLog($"  Причина: {result.ErrorMessage}");
            }

            WriteLog("");
        }

        /// <summary>
        /// Записать строку в текущий лог-файл.
        /// </summary>
        private static void WriteLog(string message)
        {
            if (string.IsNullOrEmpty(_currentLogFile))
                return;

            try
            {
                File.AppendAllText(_currentLogFile, message + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        /// <summary>
        /// Записать финальную строку в лог по завершении сессии.
        /// </summary>
        public static void EndSession(int totalCount, int successCount, int failCount)
        {
            WriteLog("═══════════════════════════════════════════════════");
            WriteLog($"  ИТОГО: {totalCount} пакетов");
            WriteLog($"  Успешно: {successCount} | Ошибок: {failCount}");
            WriteLog($"  Завершено: {DateTime.Now:HH:mm:ss}");
            WriteLog("═══════════════════════════════════════════════════");
        }

        /// <summary>
        /// Получить путь к папке с логами.
        /// </summary>
        public static string GetLogDirectory() => LogDirectory;
    }

    /// <summary>
    /// Результат установки одной программы.
    /// </summary>
    public class InstallResult
    {
        public string SoftwareName { get; set; }
        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
    }
}
