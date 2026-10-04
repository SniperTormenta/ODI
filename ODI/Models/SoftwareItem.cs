using System;
using System.Windows.Media;
using Newtonsoft.Json;
using ODI.Core;

namespace ODI.Models
{
    public class SoftwareItem : ObservableObject
    {
        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        private ImageSource _iconPath;
        [JsonIgnore]
        public ImageSource IconPath
        {
            get => _iconPath;
            set { _iconPath = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Уникальный идентификатор программы в мастер-каталоге.
        /// Генерируется при первом сканировании.
        /// </summary>
        public string Id { get; set; }

        private string _name;
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        private string _description;
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        private string _installerVersion;
        public string InstallerVersion
        {
            get => _installerVersion;
            set { _installerVersion = value; OnPropertyChanged(); }
        }

        private string _installedVersion;
        public string InstalledVersion
        {
            get => _installedVersion;
            set { _installedVersion = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Аргументы тихой установки (/S, /qn и т.д.)
        /// </summary>
        private string _arguments;
        public string Arguments
        {
            get => _arguments;
            set { _arguments = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Относительный путь к файлу (относительно папки с ODI.exe).
        /// Именно это значение сохраняется в Catalog.json.
        /// </summary>
        public string RelativePath { get; set; }

        /// <summary>
        /// Абсолютный путь к файлу. Вычисляется при загрузке из RelativePath.
        /// Не сохраняется в JSON.
        /// </summary>
        [JsonIgnore]
        public string FilePath { get; set; }

        /// <summary>
        /// Тип установщика (EXE, MSI, INF, InnoSetup, NSIS, InstallShield, Portable, Unknown).
        /// Используется для автоматического подбора ключей тихой установки.
        /// </summary>
        private string _installerType;
        public string InstallerType
        {
            get => _installerType;
            set { _installerType = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Приоритет установки (1–100). Программы с меньшим приоритетом ставятся первыми.
        /// По умолчанию 50. Например, рантаймы (.NET, VC++) = 10, основной софт = 50.
        /// </summary>
        private int _priority = 50;
        public int Priority
        {
            get => _priority;
            set { _priority = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Категория для группировки (Браузеры, Драйверы, Утилиты, Офис и т.д.)
        /// </summary>
        private string _category;
        public string Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); }
        }

        private bool _isMissing;
        public bool IsMissing
        {
            get => _isMissing;
            set { _isMissing = value; OnPropertyChanged(); }
        }

        private string _status = "Ожидание";
        public string Status
        {
            get => _status;
            set 
            { 
                _status = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(IsSuccess));
                OnPropertyChanged(nameof(IsError));
                OnPropertyChanged(nameof(IsInstalling));
            }
        }

        [JsonIgnore]
        public bool IsSuccess => Status?.Contains("✅") == true;

        [JsonIgnore]
        public bool IsError => Status?.Contains("❌") == true;

        [JsonIgnore]
        public bool IsInstalling => Status?.Contains("⏳") == true;

        public SoftwareItem()
        {
            if (string.IsNullOrEmpty(Id))
                Id = Guid.NewGuid().ToString("N");

            Priority = 50;
            InstallerType = InstallerTypes.Unknown;
            Category = "Без категории";
        }
    }
}
