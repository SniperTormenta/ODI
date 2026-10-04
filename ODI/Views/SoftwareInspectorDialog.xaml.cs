using System.Windows;
using ODI.Models;
using ODI.Services;

namespace ODI.Views
{
    /// <summary>
    /// Окно-инспектор для просмотра и редактирования свойств программы.
    /// Открывается двойным кликом по строке в DataGrid.
    /// </summary>
    public partial class SoftwareInspectorDialog : Window
    {
        private readonly SoftwareItem _item;

        /// <summary>
        /// True если пользователь нажал «Сохранить» и данные были изменены.
        /// </summary>
        public bool WasModified { get; private set; }

        public SoftwareInspectorDialog(SoftwareItem item)
        {
            InitializeComponent();
            _item = item;
            LoadItemData();
        }

        private void LoadItemData()
        {
            // Заголовок
            HeaderName.Text = _item.Name;
            HeaderType.Text = $"{_item.InstallerType} • {_item.Category} • Приоритет {_item.Priority}";
            AppIcon.Source = _item.IconPath;

            // Поля
            NameBox.Text = _item.Name ?? "";
            DescriptionBox.Text = _item.Description ?? "";
            ArgumentsBox.Text = _item.Arguments ?? "";
            FilePathBox.Text = _item.FilePath ?? _item.RelativePath ?? "";
            VersionBox.Text = _item.InstallerVersion ?? "";

            // Тип установщика — выбрать в ComboBox
            SelectComboItem(InstallerTypeBox, InstallerTypes.Normalize(_item.InstallerType));

            // Категория — установить текст (ComboBox IsEditable=True)
            CategoryBox.Text = _item.Category ?? "Без категории";

            // Приоритет
            PriorityBox.Text = _item.Priority.ToString();
        }

        private void SelectComboItem(System.Windows.Controls.ComboBox combo, string value)
        {
            combo.SelectedItem = value;
            if (combo.SelectedIndex < 0)
                combo.SelectedIndex = 0;
        }

        private string GetComboValue(System.Windows.Controls.ComboBox combo)
        {
            return combo.SelectedItem as string ?? InstallerTypes.Unknown;
        }

        /// <summary>
        /// Кнопка «Определить» — автоматически определить тип установщика.
        /// </summary>
        private void AutoDetectButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_item.FilePath) || !System.IO.File.Exists(_item.FilePath))
            {
                MessageBox.Show("Файл не найден. Невозможно определить тип.", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var detection = InstallerDetector.Detect(_item.FilePath);
            string detectedType = detection.InstallerType;
            string defaultArgs = detection.Arguments;

            SelectComboItem(InstallerTypeBox, detectedType);
            ArgumentsBox.Text = defaultArgs;

            HeaderType.Text = $"{detectedType} • Определено автоматически";
        }

        /// <summary>
        /// Сохранить изменения в объект SoftwareItem.
        /// </summary>
        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            // Валидация приоритета
            if (!int.TryParse(PriorityBox.Text, out int priority) || priority < 1 || priority > 100)
            {
                MessageBox.Show("Приоритет должен быть числом от 1 до 100.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                PriorityBox.Focus();
                return;
            }

            // Применяем изменения
            _item.Name = NameBox.Text.Trim();
            _item.Description = DescriptionBox.Text.Trim();
            _item.Arguments = ArgumentsBox.Text.Trim();
            _item.InstallerType = InstallerTypes.Normalize(GetComboValue(InstallerTypeBox));
            _item.Category = CategoryBox.Text.Trim();
            _item.Priority = priority;

            WasModified = true;
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
