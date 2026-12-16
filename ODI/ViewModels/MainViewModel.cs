using ODI.Core;
using ODI.Models;
using ODI.Services;
using ODI.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace ODI.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        // ────────────────────────────────────────────
        //  МАСТЕР-КАТАЛОГ (все программы)
        // ────────────────────────────────────────────

        /// <summary>
        /// Полный мастер-каталог всех программ на флешке.
        /// </summary>
        private ObservableCollection<SoftwareItem> _masterCatalog;
        public ObservableCollection<SoftwareItem> MasterCatalog
        {
            get => _masterCatalog;
            set { _masterCatalog = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Отображаемый список — зависит от выбранного профиля.
        /// Если выбран "Все программы" — равен MasterCatalog.
        /// Если выбран конкретный профиль — только программы из этого профиля.
        /// </summary>
        private ObservableCollection<SoftwareItem> _softwareList;
        public ObservableCollection<SoftwareItem> SoftwareList
        {
            get => _softwareList;
            set { _softwareList = value; OnPropertyChanged(); }
        }

        // ────────────────────────────────────────────
        //  ПРОФИЛИ
        // ────────────────────────────────────────────

        private ObservableCollection<Profile> _userFolders;
        public ObservableCollection<Profile> UserFolders
        {
            get => _userFolders;
            set { _userFolders = value; OnPropertyChanged(); }
        }

        private Profile _selectedFolder;
        public Profile SelectedFolder
        {
            get => _selectedFolder;
            set
            {
                _selectedFolder = value;
                OnPropertyChanged();
                RefreshDisplayList();
            }
        }

        /// <summary>
        /// True когда выбран "Все программы" (SelectedFolder == null).
        /// </summary>
        private bool _isShowingAllPrograms = true;
        public bool IsShowingAllPrograms
        {
            get => _isShowingAllPrograms;
            set { _isShowingAllPrograms = value; OnPropertyChanged(); }
        }

        // ────────────────────────────────────────────
        //  СВОЙСТВА UI
        // ────────────────────────────────────────────

        private string _selectedFolderTitle = "Все программы (0)";
        public string SelectedFolderTitle
        {
            get => _selectedFolderTitle;
            set { _selectedFolderTitle = value; OnPropertyChanged(); }
        }

        private bool _includeSubdirectories = true;
        public bool IncludeSubdirectories
        {
            get => _includeSubdirectories;
            set { _includeSubdirectories = value; OnPropertyChanged(); }
        }

        private double _overallProgress;
        public double OverallProgress
        {
            get => _overallProgress;
            set { _overallProgress = value; OnPropertyChanged(); }
        }

        private string _systemLogText = "Ожидание загрузки базы...";
        public string SystemLogText
        {
            get => _systemLogText;
            set { _systemLogText = value; OnPropertyChanged(); }
        }

        private bool _isSilentMode = true;
        public bool IsSilentMode
        {
            get => _isSilentMode;
            set { _isSilentMode = value; OnPropertyChanged(); }
        }

        private string _searchQuery = "";
        public string SearchQuery
        {
            get => _searchQuery;
            set
            {
                _searchQuery = value;
                OnPropertyChanged();
                RefreshDisplayList();
            }
        }

        public int SelectedCount => SoftwareList.Count(item => item.IsSelected);

        public bool IsAllSelected
        {
            get => SoftwareList.Count > 0 && SoftwareList.All(x => x.IsSelected);
            set
            {
                foreach (var item in SoftwareList)
                {
                    item.IsSelected = value;
                }
                OnPropertyChanged();
            }
        }

        // ────────────────────────────────────────────
        //  КОМАНДЫ
        // ────────────────────────────────────────────

        public ICommand ScanFolderCommand { get; }
        public ICommand StartDeploymentCommand { get; }
        public ICommand RunManualCommand { get; }
        public ICommand OpenLocationCommand { get; }
        public ICommand AddToFolderCommand { get; }
        public ICommand RemoveFromFolderCommand { get; }
        public ICommand RelinkFileCommand { get; }
        public ICommand DeleteFromDbCommand { get; }
        public ICommand AuditDatabaseCommand { get; }
        public ICommand ClearMissingFilesCommand { get; }

        // Профили
        public ICommand SelectMasterFolderCommand { get; }
        public ICommand CreateFolderCommand { get; }
        public ICommand DeleteFolderCommand { get; }
        public ICommand RenameFolderCommand { get; }
        public ICommand CloneFolderCommand { get; }

        // Выбор
        public ICommand SelectAllCommand { get; }
        public ICommand DeselectAllCommand { get; }

        // Инспектор
        public ICommand OpenInspectorCommand { get; }

        // ────────────────────────────────────────────
        //  КОНСТРУКТОР
        // ────────────────────────────────────────────

        public MainViewModel()
        {
            MasterCatalog = new ObservableCollection<SoftwareItem>();
            SoftwareList = new ObservableCollection<SoftwareItem>();
            UserFolders = new ObservableCollection<Profile>();

            // Основные команды
            ScanFolderCommand = Idle(ExecuteScanFolder);
            StartDeploymentCommand = Idle(ExecuteDeployment);
            RunManualCommand = Idle(ExecuteRunManual);
            OpenLocationCommand = Idle(ExecuteOpenLocation);
            AddToFolderCommand = Idle(ExecuteAddToFolder);
            RemoveFromFolderCommand = Idle(ExecuteRemoveFromFolder);
            RelinkFileCommand = Idle(ExecuteRelinkFile);
            DeleteFromDbCommand = Idle(ExecuteDeleteFromDb);
            AuditDatabaseCommand = Idle(ExecuteAuditDatabase);
            ClearMissingFilesCommand = Idle(ExecuteClearMissingFiles);

            // Профили
            SelectMasterFolderCommand = Idle(ExecuteSelectMasterFolder);
            CreateFolderCommand = Idle(ExecuteCreateFolder);
            DeleteFolderCommand = Idle(ExecuteDeleteFolder);
            RenameFolderCommand = Idle(ExecuteRenameFolder);
            CloneFolderCommand = Idle(ExecuteCloneFolder);

            // Выбор
            SelectAllCommand = Idle(ExecuteSelectAll);
            DeselectAllCommand = Idle(ExecuteDeselectAll);

            // Инспектор
            OpenInspectorCommand = Idle(ExecuteOpenInspector);

            DataService.Warning += Warn;
            InitializeTools();
            LoadDatabaseAsync();
        }

        // ────────────────────────────────────────────
        //  ЗАГРУЗКА ДАННЫХ
        // ────────────────────────────────────────────

        private async void LoadDatabaseAsync()
        {
            SystemLogText = "Загрузка базы данных...";

            // Загружаем мастер-каталог
            var loadedItems = DataService.LoadCatalog();
            foreach (var item in loadedItems)
            {
                MasterCatalog.Add(item);
            }

            // Загружаем профили
            var loadedProfiles = DataService.LoadProfiles();
            foreach (var profile in loadedProfiles)
            {
                UserFolders.Add(profile);
            }

            // По умолчанию показываем "Все программы"
            RefreshDisplayList();
            SystemLogText = "Готов. Выберите программы для установки.";

            // Загружаем иконки в фоне
            var snapshot = MasterCatalog.ToList();
            await RunBusy(async token =>
            {
                await RefreshVersions();
                foreach (var item in snapshot)
                {
                    token.ThrowIfCancellationRequested();
                    item.IsMissing = !System.IO.File.Exists(item.FilePath);
                    if (item.IsMissing) item.Status = "Файл не найден";
                    else item.IconPath = await Task.Run(() => ScannerService.GetIconFromExe(item.FilePath));
                }
            });
        }

        // ────────────────────────────────────────────
        //  ОТОБРАЖЕНИЕ (переключение профиля / "Все")
        // ────────────────────────────────────────────

        /// <summary>
        /// Обновить SoftwareList на основе текущего SelectedFolder.
        /// </summary>
        private void RefreshDisplayList()
        {
            SoftwareList.Clear();

            if (SelectedFolder == null)
            {
                // "Все программы"
                IsShowingAllPrograms = true;
                foreach (var item in MasterCatalog)
                    SoftwareList.Add(item);

                SelectedFolderTitle = $"Все программы ({MasterCatalog.Count})";
            }
            else
            {
                // Конкретный профиль — показать только привязанные программы
                IsShowingAllPrograms = false;

                var entries = SelectedFolder.Entries
                    .OrderBy(e => e.SortOrder)
                    .ToList();

                foreach (var entry in entries)
                {
                    var item = MasterCatalog.FirstOrDefault(x => x.Id == entry.SoftwareItemId);
                    if (item != null)
                        SoftwareList.Add(item);
                }
            }

            // Применяем фильтр поиска
            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                var query = SearchQuery.ToLower();
                var filteredItems = SoftwareList.Where(x => 
                    (x.Name?.ToLower().Contains(query) == true) || 
                    (x.Description?.ToLower().Contains(query) == true) ||
                    (x.Category?.ToLower().Contains(query) == true)
                ).ToList();

                SoftwareList.Clear();
                foreach (var item in filteredItems)
                    SoftwareList.Add(item);
            }

            if (SelectedFolder == null)
            {
                SelectedFolderTitle = $"Все программы ({SoftwareList.Count})";
            }
            else
            {
                SelectedFolderTitle = $"{SelectedFolder.Name} ({SoftwareList.Count})";
            }

            // Обновляем состояние чекбокса "Выбрать всё"
            OnPropertyChanged(nameof(IsAllSelected));
            OnPropertyChanged(nameof(SelectedCount));

            // Подписываемся на изменения элементов, чтобы обновлять IsAllSelected
            foreach (var item in SoftwareList)
            {
                item.PropertyChanged -= Item_PropertyChanged;
                item.PropertyChanged += Item_PropertyChanged;
            }
        }

        private void Item_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SoftwareItem.IsSelected))
            {
                OnPropertyChanged(nameof(IsAllSelected));
                OnPropertyChanged(nameof(SelectedCount));
            }
        }

        // ────────────────────────────────────────────
        //  КОМАНДЫ: ПРОФИЛИ
        // ────────────────────────────────────────────

        /// <summary>
        /// Клик на "Все программы" — сбросить выбранный профиль.
        /// </summary>
        private void ExecuteSelectMasterFolder(object parameter)
        {
            SelectedFolder = null;
        }

        /// <summary>
        /// Создать новый профиль.
        /// </summary>
        private void ExecuteCreateFolder(object parameter)
        {
            string name = PromptForInput("Создание профиля", "Введите имя нового профиля:", "Новый профиль");
            if (string.IsNullOrWhiteSpace(name))
                return;

            var profile = new Profile { Name = name };
            UserFolders.Add(profile);
            DataService.SaveProfiles(UserFolders);
            SystemLogText = $"Профиль '{name}' создан.";
        }

        /// <summary>
        /// Удалить выбранный профиль.
        /// </summary>
        private void ExecuteDeleteFolder(object parameter)
        {
            var target = (parameter as Profile) ?? SelectedFolder;
            if (target == null) return;

            var result = System.Windows.MessageBox.Show(
                $"Удалить профиль '{target.Name}'?\n\nПрограммы из мастер-каталога останутся нетронутыми.",
                "Удаление профиля",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                UserFolders.Remove(target);
                if (SelectedFolder == target)
                    SelectedFolder = null;

                DataService.SaveProfiles(UserFolders);
                SystemLogText = $"Профиль '{target.Name}' удалён.";
            }
        }

        /// <summary>
        /// Переименовать выбранный профиль.
        /// </summary>
        private void ExecuteRenameFolder(object parameter)
        {
            var target = (parameter as Profile) ?? SelectedFolder;
            if (target == null) return;

            string newName = PromptForInput("Переименование", "Новое имя профиля:", target.Name);
            if (string.IsNullOrWhiteSpace(newName))
                return;

            target.Name = newName;
            DataService.SaveProfiles(UserFolders);
            RefreshDisplayList();
            SystemLogText = $"Профиль переименован в '{newName}'.";
        }

        /// <summary>
        /// Клонировать профиль со всеми его ссылками.
        /// </summary>
        private void ExecuteCloneFolder(object parameter)
        {
            var source = (parameter as Profile) ?? SelectedFolder;
            if (source == null) return;

            var clone = new Profile
            {
                Name = source.Name + " (копия)",
                Description = source.Description,
                Entries = source.Entries
                    .Select(e => new ProfileEntry
                    {
                        SoftwareItemId = e.SoftwareItemId,
                        SortOrder = e.SortOrder,
                        OverrideArguments = e.OverrideArguments
                    })
                    .ToList()
            };

            UserFolders.Add(clone);
            DataService.SaveProfiles(UserFolders);
            SystemLogText = $"Профиль '{source.Name}' клонирован.";
        }

        // ────────────────────────────────────────────
        //  КОМАНДЫ: КАТАЛОГ
        // ────────────────────────────────────────────

        private void ExecuteOpenLocation(object parameter)
        {
            if (parameter is SoftwareItem item && System.IO.File.Exists(item.FilePath))
            {
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{item.FilePath}\"");
            }
        }

        /// <summary>
        /// Добавить программу(ы) в профиль через диалог выбора.
        /// </summary>
        private void ExecuteAddToFolder(object parameter)
        {
            if (!(parameter is SoftwareItem item))
                return;

            if (UserFolders.Count == 0)
            {
                System.Windows.MessageBox.Show(
                    "Сначала создайте хотя бы один профиль.\nМеню → Профили → Создать новый профиль...",
                    "Нет профилей",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
                return;
            }

            // Собираем все выбранные программы (или только ту, на которую кликнули)
            var itemsToAdd = SoftwareList.Where(x => x.IsSelected).ToList();
            if (!itemsToAdd.Contains(item))
                itemsToAdd = new List<SoftwareItem> { item };

            var dialog = new AddToProfileDialog(UserFolders, item);
            dialog.Owner = System.Windows.Application.Current.MainWindow;

            if (dialog.ShowDialog() == true && dialog.SelectedProfiles.Count > 0)
            {
                int totalAdded = 0;

                foreach (var profile in dialog.SelectedProfiles)
                {
                    foreach (var sw in itemsToAdd)
                    {
                        if (!profile.Entries.Any(e => e.SoftwareItemId == sw.Id))
                        {
                            profile.Entries.Add(new ProfileEntry
                            {
                                SoftwareItemId = sw.Id,
                                SortOrder = profile.Entries.Select(e => e.SortOrder).DefaultIfEmpty(-1).Max() + 1
                            });
                            totalAdded++;
                        }
                    }
                }

                DataService.SaveProfiles(UserFolders);

                string profileNames = string.Join(", ", dialog.SelectedProfiles.Select(p => p.Name));
                SystemLogText = $"Добавлено {totalAdded} программ в: {profileNames}";
            }
        }

        /// <summary>
        /// Убрать программу из текущего профиля (не из мастер-каталога!).
        /// </summary>
        private void ExecuteRemoveFromFolder(object parameter)
        {
            if (!(parameter is SoftwareItem item))
                return;

            if (IsShowingAllPrograms)
            {
                System.Windows.MessageBox.Show(
                    "Из мастер-каталога программы нельзя 'Убрать'.\nИспользуйте 'Удалить из БД' для полного удаления.",
                    "Запрещено",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            var itemsToProcess = SoftwareList.Where(x => x.IsSelected).ToList();
            if (!itemsToProcess.Contains(item))
                itemsToProcess = new List<SoftwareItem> { item };

            if (SelectedFolder != null)
            {
                int removedCount = 0;
                foreach (var sw in itemsToProcess)
                {
                    var entry = SelectedFolder.Entries.FirstOrDefault(e => e.SoftwareItemId == sw.Id);
                    if (entry != null)
                    {
                        SelectedFolder.Entries.Remove(entry);
                        SoftwareList.Remove(sw);
                        removedCount++;
                    }
                }

                if (removedCount > 0)
                {
                    DataService.SaveProfiles(UserFolders);
                    SelectedFolderTitle = $"{SelectedFolder.Name} ({SoftwareList.Count})";
                    SystemLogText = $"Убрано программ из профиля: {removedCount}.";
                }
            }
        }

        private async void ExecuteRelinkFile(object parameter)
        {
            if (parameter is SoftwareItem item)
            {
                using (var dialog = new System.Windows.Forms.OpenFileDialog())
                {
                    dialog.Title = $"Укажите новый путь для: {item.Name}";
                    dialog.Filter = "Установщики (*.exe;*.msi;*.msp;*.msu;*.inf)|*.exe;*.msi;*.msp;*.msu;*.inf";

                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        var path = dialog.FileName;
                        if (!ScannerService.IsSupportedInstallerFile(path)) return;
                        string hash = null;
                        await RunBusy(async token => hash = await Task.Run(() => ScannerService.Hash(path, token)));
                        if (hash == null) return;
                        if (hash != item.Sha256 && !Confirm("Принять новый SHA-256 для " + path + "? Проверьте источник и ключи запуска.")) return;
                        item.Sha256 = hash;
                        item.FilePath = path;
                        item.RelativePath = DataService.ToRelativePath(dialog.FileName);
                        item.IsMissing = false;
                        item.SetState(PackageState.Ready, "Связь восстановлена");

                        item.IconPath = ScannerService.GetIconFromExe(item.FilePath);

                        DataService.SaveCatalog(MasterCatalog);
                        SystemLogText = $"Путь для '{item.Name}' успешно обновлён.";
                    }
                }
            }
        }

        private void ExecuteDeleteFromDb(object parameter)
        {
            if (!(parameter is SoftwareItem item))
                return;

            var itemsToProcess = SoftwareList.Where(x => x.IsSelected).ToList();
            if (!itemsToProcess.Contains(item))
                itemsToProcess = new List<SoftwareItem> { item };

            string msg = itemsToProcess.Count > 1
                ? $"Вы уверены, что хотите полностью удалить {itemsToProcess.Count} программ из базы данных?\n\nФизические файлы на флешке останутся нетронутыми.\nПрограммы будут также убраны из всех профилей."
                : $"Вы уверены, что хотите полностью удалить '{item.Name}' из базы данных?\n\nФизический файл на флешке останется нетронутым.\nПрограмма будет также убрана из всех профилей.";

            var result = System.Windows.MessageBox.Show(
                msg,
                "Удаление из БД",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                foreach (var sw in itemsToProcess)
                {
                    // Убрать из всех профилей
                    foreach (var profile in UserFolders)
                    {
                        profile.Entries.RemoveAll(e => e.SoftwareItemId == sw.Id);
                    }

                    // Убрать из мастер-каталога
                    MasterCatalog.Remove(sw);
                    SoftwareList.Remove(sw);
                }

                DataService.SaveCatalog(MasterCatalog);
                DataService.SaveProfiles(UserFolders);

                RefreshDisplayList();
                SystemLogText = $"Удалено программ из базы: {itemsToProcess.Count}.";
            }
        }

        // ────────────────────────────────────────────
        //  КОМАНДЫ: ВЫБОР
        // ────────────────────────────────────────────

        private void ExecuteSelectAll(object parameter)
        {
            IsAllSelected = true;
            SystemLogText = $"Выбрано: {SoftwareList.Count} программ.";
        }

        private void ExecuteDeselectAll(object parameter)
        {
            IsAllSelected = false;
            SystemLogText = "Выбор снят.";
        }

        // ────────────────────────────────────────────
        //  КОМАНДЫ: ИНСПЕКТОР
        // ────────────────────────────────────────────

        /// <summary>
        /// Открыть окно-инспектор для редактирования программы.
        /// Вызывается двойным кликом по строке или через контекстное меню.
        /// </summary>
        private void ExecuteOpenInspector(object parameter)
        {
            if (!(parameter is SoftwareItem item))
                return;

            var dialog = new SoftwareInspectorDialog(item);
            dialog.Owner = System.Windows.Application.Current.MainWindow;

            if (dialog.ShowDialog() == true && dialog.WasModified)
            {
                DataService.SaveCatalog(MasterCatalog);
                SystemLogText = $"Программа '{item.Name}' обновлена.";
            }
        }

        // ────────────────────────────────────────────
        //  DRAG & DROP
        // ────────────────────────────────────────────

        public async void HandleDroppedFiles(string[] files)
        {
            if (!IsBusy) await Scan(null, files, SelectedFolder);
        }

        private void ExecuteAuditDatabase(object parameter)
        {
            int missingCount = 0;
            int orphanedLinksCount = 0;

            // 1. Проверяем физическое наличие файлов
            foreach (var item in MasterCatalog)
            {
                if (!System.IO.File.Exists(item.FilePath))
                {
                    item.IsMissing = true;
                    item.Status = "Файл не найден";
                    missingCount++;
                }
                else
                {
                    if (item.IsMissing)
                    {
                        item.IsMissing = false;
                        item.SetState(PackageState.Ready, "Ожидание");
                    }
                }
            }

            // 2. Ищем "мертвые" ссылки в профилях
            foreach (var profile in UserFolders)
            {
                var invalidEntries = profile.Entries
                    .Where(e => !MasterCatalog.Any(m => m.Id == e.SoftwareItemId))
                    .ToList();

                foreach (var invalidEntry in invalidEntries)
                {
                    profile.Entries.Remove(invalidEntry);
                    orphanedLinksCount++;
                }
            }

            if (orphanedLinksCount > 0)
            {
                DataService.SaveProfiles(UserFolders);
            }

            RefreshDisplayList();
            SystemLogText = $"Проверка завершена. Не найдено файлов: {missingCount}. Удалено мертвых ссылок: {orphanedLinksCount}.";
        }

        private void ExecuteClearMissingFiles(object parameter)
        {
            var missingItems = MasterCatalog.Where(x => x.IsMissing).ToList();

            if (missingItems.Count == 0)
            {
                System.Windows.MessageBox.Show("Нет отсутствующих файлов для удаления.", "Очистка", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                return;
            }

            var result = System.Windows.MessageBox.Show(
                $"Удалить {missingItems.Count} записей об отсутствующих программах из базы данных?",
                "Очистка базы данных",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                foreach (var item in missingItems)
                {
                    // Удаляем из профилей
                    foreach (var profile in UserFolders)
                    {
                        profile.Entries.RemoveAll(e => e.SoftwareItemId == item.Id);
                    }
                    
                    MasterCatalog.Remove(item);
                }

                DataService.SaveCatalog(MasterCatalog);
                DataService.SaveProfiles(UserFolders);
                RefreshDisplayList();

                SystemLogText = $"Очистка завершена. Удалено записей: {missingItems.Count}.";
            }
        }

        // ────────────────────────────────────────────
        //  УТИЛИТЫ
        // ────────────────────────────────────────────

        /// <summary>
        /// Простой диалог ввода текста (на базе InputBox из WinForms).
        /// </summary>
        private string PromptForInput(string title, string message, string defaultValue = "")
        {
            try
            {
                return Microsoft.VisualBasic.Interaction.InputBox(message, title, defaultValue);
            }
            catch
            {
                return defaultValue;
            }
        }
    }
}
