using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using ODI.Models;

namespace ODI.Views
{
    /// <summary>
    /// Диалог выбора профилей для добавления программы.
    /// </summary>
    public partial class AddToProfileDialog : Window
    {
        public ObservableCollection<ProfileCheckItem> ProfileItems { get; set; }

        /// <summary>
        /// Профили, в которые пользователь выбрал добавить программу.
        /// </summary>
        public List<Profile> SelectedProfiles { get; private set; }

        public AddToProfileDialog(IEnumerable<Profile> allProfiles, SoftwareItem softwareItem)
        {
            InitializeComponent();

            SoftwareNameText.Text = softwareItem.Name;
            SelectedProfiles = new List<Profile>();

            ProfileItems = new ObservableCollection<ProfileCheckItem>();

            foreach (var profile in allProfiles)
            {
                bool alreadyAdded = profile.Entries.Any(e => e.SoftwareItemId == softwareItem.Id);

                ProfileItems.Add(new ProfileCheckItem
                {
                    Profile = profile,
                    ProfileName = profile.Name,
                    IsChecked = false,
                    IsAlreadyAdded = alreadyAdded,
                    StatusText = alreadyAdded
                        ? $"✓ Уже добавлена ({profile.Entries.Count} программ)"
                        : $"{profile.Entries.Count} программ"
                });
            }

            ProfilesList.ItemsSource = ProfileItems;
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            SelectedProfiles = ProfileItems
                .Where(p => p.IsChecked && !p.IsAlreadyAdded)
                .Select(p => p.Profile)
                .ToList();

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    /// <summary>
    /// Вспомогательный класс для отображения профиля с чекбоксом.
    /// </summary>
    public class ProfileCheckItem : Core.ObservableObject
    {
        public Profile Profile { get; set; }
        public string ProfileName { get; set; }
        public string StatusText { get; set; }
        public bool IsAlreadyAdded { get; set; }

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set { _isChecked = value; OnPropertyChanged(); }
        }
    }
}
