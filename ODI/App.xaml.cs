using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace ODI
{
    /// <summary>
    /// Логика взаимодействия для App.xaml
    /// </summary>
    public partial class App : Application
    {
        public App()
        {
            DispatcherUnhandledException += (sender, args) =>
            {
                args.Handled = true;
                Report(args.Exception);
                Shutdown(1);
            };
            AppDomain.CurrentDomain.UnhandledException += (sender, args) => Report(args.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (sender, args) =>
            {
                Report(args.Exception);
                args.SetObserved();
            };
        }

        private static void Report(object error)
        {
            string path = null;
            try
            {
                path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ODI-" + Guid.NewGuid().ToString("N") + ".log");
                System.IO.File.WriteAllText(path, error.ToString());
            }
            catch { path = "не удалось записать журнал"; }
            MessageBox.Show("Непредвиденная ошибка ODI.\nДиагностика: " + path, "ODI", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
