using ODI.Services;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ODI.Views
{
    public partial class DriverImportDialog : Window
    {
        private readonly List<DriverCandidate> candidates;
        internal DriverImportDialog(List<DriverCandidate> items)
        {
            InitializeComponent();
            candidates = items;
            Search.TextChanged += (s, e) => RefreshRows();
            ShowAll.Click += (s, e) => RefreshRows();
            RefreshRows();
        }

        private void RefreshRows()
        {
            string query = Search.Text.Trim();
            Rows.ItemsSource = candidates.Where(c => (!c.Auxiliary || ShowAll.IsChecked == true || c.Include) &&
                (c.Title.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 c.Path.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 c.Driver?.Description.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            UpdateCount();
        }

        private void UpdateCount()
        {
            int count = candidates.Count(c => c.Include);
            Summary.Text = $"Показано: {Rows.Items.Count} из {candidates.Count}. Выбрано: {count}";
            Add.IsEnabled = count > 0;
        }

        private void Selection_Click(object sender, RoutedEventArgs e) => UpdateCount();
        private void Add_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
