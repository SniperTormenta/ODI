using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ODI.Models;
using ODI.ViewModels;

namespace ODI
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Closing += (sender, args) =>
            {
                if (DataContext is MainViewModel vm && vm.IsBusy)
                {
                    args.Cancel = true;
                    MessageBox.Show("Дождитесь завершения операции или нажмите «Отменить».");
                }
            };
            DataContext = new MainViewModel(); // Подключение MVVM
        }

        /// <summary>
        /// Обработчик двойного клика по строке DataGrid — открывает инспектор.
        /// </summary>
        private void DataGridRow_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGridRow row && row.DataContext is SoftwareItem item)
            {
                var viewModel = DataContext as MainViewModel;
                if (viewModel?.OpenInspectorCommand?.CanExecute(item) == true)
                {
                    viewModel.OpenInspectorCommand.Execute(item);
                }
            }
        }

        private void DataGrid_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;
        }

        private void DataGrid_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                var viewModel = DataContext as MainViewModel;
                viewModel?.HandleDroppedFiles(files);
            }
        }
    }
}
