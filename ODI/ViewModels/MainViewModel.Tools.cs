using Microsoft.Win32;
using ODI.Core;
using ODI.Models;
using ODI.Services;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace ODI.ViewModels
{
    public partial class MainViewModel
    {
        public ICommand ExportProfilesCommand { get; private set; }
        public ICommand ImportProfilesCommand { get; private set; }
        public ICommand ExitCommand { get; private set; }
        public ICommand ResetCatalogCommand { get; private set; }
        public ICommand OpenSettingsCommand { get; private set; }
        public ICommand OpenLogsCommand { get; private set; }
        public ICommand OpenSilentKeysGuideCommand { get; private set; }
        public ICommand ShowAboutCommand { get; private set; }

        private static void Warn(string message) =>
            MessageBox.Show(message, "ODI", MessageBoxButton.OK, MessageBoxImage.Warning);

        private static bool Confirm(string message) =>
            MessageBox.Show(message, "ODI", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes;

        private void InitializeTools()
        {
            CancelCommand = new RelayCommand(_ =>
            {
                operation?.Cancel();
                SystemLogText = "Отмена запрошена. Уже запущенный процесс не прерывается.";
            }, _ => IsBusy && !operation.IsCancellationRequested);
            ExitCommand = Idle(_ => Application.Current.MainWindow.Close());
            ShowAboutCommand = Idle(_ => MessageBox.Show("ODI • Offline Deploy Installer\nАвтономная установка программ и драйверов.\nВерсия " +
                typeof(App).Assembly.GetName().Version, "О программе"));
            OpenSilentKeysGuideCommand = Idle(_ => MessageBox.Show(
                string.Join("\n", InstallerTypes.All.Select(type => type + ": " +
                    (type == InstallerTypes.Inf ? "PnPUtil" : type == InstallerTypes.Portable ? "ручной запуск" :
                    string.IsNullOrEmpty(InstallerDetector.GetDefaultArguments(type)) ? "уточните у поставщика" :
                    InstallerDetector.GetDefaultArguments(type)))) +
                "\n\nКлючи зависят от поставщика. Проверьте их в инспекторе двойным щелчком.\nПустая строка — обычный запуск. INF устанавливается через PnPUtil.", "Ключи запуска"));
            OpenLogsCommand = Idle(_ =>
            {
                var folder = Directory.CreateDirectory(DeployService.GetLogDirectory());
                Process.Start("explorer.exe", "\"" + folder.FullName + "\"");
            });
            OpenSettingsCommand = Idle(_ =>
            {
                var silent = new System.Windows.Controls.CheckBox { Content = "Предпочитать автоматическую установку", IsChecked = IsSilentMode };
                var recursive = new System.Windows.Controls.CheckBox { Content = "Сканировать подпапки", IsChecked = IncludeSubdirectories };
                var save = new System.Windows.Controls.Button { Content = "Применить", Margin = new Thickness(0, 12, 0, 0), IsDefault = true };
                var window = new Window { Title = "Параметры сеанса", Owner = Application.Current.MainWindow,
                    SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Content = new System.Windows.Controls.StackPanel { Margin = new Thickness(20), Children = { silent, recursive, save } } };
                save.Click += (sender, args) => window.DialogResult = true;
                if (window.ShowDialog() != true) return;
                IsSilentMode = silent.IsChecked == true;
                IncludeSubdirectories = recursive.IsChecked == true;
            });
            ResetCatalogCommand = Idle(_ =>
            {
                if (!Confirm("Очистить каталог и все профили? Сами установщики останутся на диске.")) return;
                MasterCatalog.Clear();
                UserFolders.Clear();
                SelectedFolder = null;
                DataService.SaveCatalog(MasterCatalog);
                DataService.SaveProfiles(UserFolders);
            });
            ExportProfilesCommand = Idle(_ =>
            {
                var dialog = new SaveFileDialog { Filter = "JSON|*.json", FileName = "ODI-profiles.json" };
                if (dialog.ShowDialog() != true) return;
                if (string.Equals(Path.GetDirectoryName(dialog.FileName), AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                    && new[] { "Catalog.json", "Profiles.json" }.Contains(Path.GetFileName(dialog.FileName), StringComparer.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Выберите другой файл, не рабочую базу.");
                DataService.Write(dialog.FileName, UserFolders);
            });
            ImportProfilesCommand = Idle(_ =>
            {
                var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
                if (dialog.ShowDialog() != true) return;
                var profiles = DataService.ReadProfiles(File.ReadAllText(dialog.FileName));
                if (profiles.SelectMany(p => p.Entries).Any(e => !MasterCatalog.Any(i => i.Id == e.SoftwareItemId)))
                    throw new InvalidDataException("Профили ссылаются на программы из другого каталога.");
                if (!Confirm($"Импортировать профили ({profiles.Count})? Существующие ID будут пропущены. Импортируйте только доверенные параметры запуска.")) return;
                foreach (var profile in profiles)
                    if (!UserFolders.Any(p => p.Id == profile.Id)) UserFolders.Add(profile);
                DataService.SaveProfiles(UserFolders);
            });
        }
    }
}
