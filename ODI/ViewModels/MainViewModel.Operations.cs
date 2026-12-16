using ODI.Core;
using ODI.Models;
using ODI.Services;
using ODI.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace ODI.ViewModels
{
    public partial class MainViewModel
    {
        private CancellationTokenSource operation;
        public bool IsBusy => operation != null;
        public ICommand CancelCommand { get; private set; }

        private RelayCommand Idle(Action<object> action) => new RelayCommand(p =>
        {
            if (IsBusy) return;
            try { action(p); }
            catch (Exception ex) { Warn(ex.Message); }
        }, _ => !IsBusy);

        private async Task RunBusy(Func<CancellationToken, Task> work)
        {
            if (IsBusy) return;
            operation = new CancellationTokenSource();
            OnPropertyChanged(nameof(IsBusy));
            CommandManager.InvalidateRequerySuggested();
            try { await work(operation.Token); }
            catch (OperationCanceledException) { SystemLogText = "Отменено"; }
            catch (Exception ex) { SystemLogText = ex.Message; Warn(ex.Message); }
            finally
            {
                operation.Dispose();
                operation = null;
                OnPropertyChanged(nameof(IsBusy));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        private async Task RefreshVersions()
        {
            var versions = await Task.Run(InstalledSoftwareService.Read);
            foreach (var item in MasterCatalog)
                item.InstalledVersion = item.InstallerType != InstallerTypes.Inf && versions.TryGetValue(item.Name?.Trim() ?? "", out string version) ? version : null;
        }

        private async void ExecuteScanFolder(object parameter)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog { ShowNewFolderButton = false })
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    await Scan(dialog.SelectedPath, null, null, parameter as string == "Drivers");
        }

        private Task Scan(string root, string[] files, Profile target, bool drivers = false) => RunBusy(async token =>
        {
            var known = new HashSet<string>(MasterCatalog.Select(i => i.FilePath), StringComparer.OrdinalIgnoreCase);
            known.Add(typeof(App).Assembly.Location);
            var errors = new List<string>();
            var recursive = IncludeSubdirectories;
            OverallProgress = 0;
            SystemLogText = "Поиск установщиков…";
            var paths = await Task.Run(() => (files ?? ScannerService.Enumerate(root, recursive, errors, token))
                .Where(ScannerService.IsSupportedInstallerFile).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
            if (drivers)
            {
                SystemLogText = "Чтение описаний драйверов…";
                var candidates = await Task.Run(() => DriverCatalog.Discover(root, paths, errors, token));
                candidates.RemoveAll(c => known.Contains(c.Path));
                token.ThrowIfCancellationRequested();
                if (candidates.Count == 0)
                {
                    SystemLogText = "Новых пакетов драйверов не найдено.";
                    if (errors.Count != 0) Warn(string.Join("\n", errors.Take(10)));
                    return;
                }
                var dialog = new DriverImportDialog(candidates) { Owner = Application.Current.MainWindow };
                if (dialog.ShowDialog() != true) { SystemLogText = "Импорт отменён."; return; }
                paths = candidates.Where(c => c.Include).Select(c => c.Path).ToList();
            }
            else paths = paths.Where(known.Add).ToList();
            var added = new List<SoftwareItem>();
            for (int i = 0; i < paths.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                string path = paths[i];
                SystemLogText = $"Сканирование {i + 1}/{paths.Count}: {Path.GetFileName(path)}";
                try
                {
                    var item = await Task.Run(() => ScannerService.ProcessSingleFile(path, token));
                    if (item != null)
                    {
                        if (drivers && item.InstallerType != InstallerTypes.Inf)
                        {
                            item.Name = new DirectoryInfo(Path.GetDirectoryName(path)).Name + " · " + Path.GetFileName(path);
                            item.Category = "Драйверы";
                            item.Priority = 20;
                            item.Arguments = "";
                            item.RequireConfirmation = true;
                            item.Status = "Мастер производителя";
                        }
                        added.Add(item);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                { errors.Add(path + ": " + ex.Message); }
                OverallProgress = 100d * (i + 1) / paths.Count;
            }
            token.ThrowIfCancellationRequested();
            foreach (var item in added)
            {
                MasterCatalog.Add(item);
                target?.Entries.Add(new ProfileEntry { SoftwareItemId = item.Id, SortOrder = target.Entries.Select(e => e.SortOrder).DefaultIfEmpty(-1).Max() + 1 });
            }
            if (added.Count > 0)
            {
                DataService.SaveCatalog(MasterCatalog);
                if (target != null) DataService.SaveProfiles(UserFolders);
                RefreshDisplayList();
                await RefreshVersions();
            }
            SystemLogText = $"Добавлено: {added.Count}. Ошибок: {errors.Count}.";
            if (errors.Count > 0) Warn(string.Join("\n", errors.Take(10)));
        });

        private async void ExecuteRunManual(object parameter)
        {
            if (parameter is SoftwareItem item)
                await Deploy(new List<DeploymentStep> { new DeploymentStep(item, false, manual: true) }, false);
        }

        private async void ExecuteDeployment(object parameter)
        {
            await Deploy(DeploymentStep.Build(SoftwareList, SelectedFolder, IsSilentMode), IsSilentMode);
        }

        private Task Deploy(List<DeploymentStep> plan, bool preferSilent) => RunBusy(async token =>
        {
            if (plan.Count == 0) { SystemLogText = "Нет выбранных программ."; return; }
            var ready = plan.Where(s => s.SkipReason == null).ToList();
            var interactive = ready.Where(s => s.Interactive).ToList();
            bool mixed = preferSilent && interactive.Count > 0;
            string preview = $"Выбрано: {plan.Count}. Пропуск: {plan.Count - ready.Count}. Без SHA-256: {ready.Count(s => string.IsNullOrEmpty(s.Sha256))}.\n" +
                $"Автоматически: {ready.Count - interactive.Count}. С участием пользователя: {interactive.Count}.\n\n" +
                string.Join("\n", plan.Take(14).Select(s => $"{s.Name} — {s.SkipReason ?? (s.RequireConfirmation ? "с подтверждением" : s.Silent ? "авто" : "обычный запуск")}")) +
                (plan.Count > 14 ? $"\n… ещё {plan.Count - 14}" : "") +
                (mixed ? "\n\nДа — запускать и обычные пакеты, ожидая их завершения.\nНет — только автоматические." : "\n\nПродолжить?");
            var answer = MessageBox.Show(preview, "План запуска", mixed ? MessageBoxButton.YesNoCancel : MessageBoxButton.OKCancel,
                MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (answer == MessageBoxResult.Cancel) return;
            string log = DeployService.StartSession();
            int success = 0, failed = 0, skipped = 0;
            bool stopped = false, reboot = false;
            OverallProgress = 0;
            try
            {
                foreach (var step in plan)
                {
                    var item = step.Source;
                    if (stopped || token.IsCancellationRequested)
                    {
                        item.SetState(PackageState.Cancelled, "Отменено");
                        continue;
                    }
                    if (step.SkipReason != null || (step.Interactive && answer == MessageBoxResult.No))
                    {
                        item.SetState(PackageState.Skipped, step.SkipReason ?? "Требуется участие");
                        skipped++;
                    }
                    else
                    {
                        item.SetState(PackageState.Installing, "Выполняется…");
                        SystemLogText = $"Запуск: {step.Name}";
                        var result = await DeployService.InstallAsync(step, token);
                        if (result.Cancelled)
                        {
                            item.SetState(PackageState.Cancelled, "Отменено");
                            continue;
                        }
                        if (result.Skipped)
                        {
                            item.SetState(PackageState.Skipped, result.ErrorMessage);
                            skipped++;
                        }
                        else if (result.Success)
                        {
                            bool restart = result.ExitCode == 3010 || result.ExitCode == 1641;
                            reboot |= restart;
                            stopped = result.ExitCode == 1641;
                            item.SetState(restart ? PackageState.RebootRequired : PackageState.Success,
                                restart ? "Нужна перезагрузка" : "Успешно");
                            success++;
                            if (!stopped && !token.IsCancellationRequested && step.RequireConfirmation &&
                                !Confirm(step.Name + ": процесс завершился. Проверьте результат. Продолжить очередь?"))
                                stopped = true;
                        }
                        else
                        {
                            item.SetState(PackageState.Failed, result.ErrorMessage);
                            failed++;
                            stopped = result.ExitCode == -999;
                        }
                    }
                    OverallProgress = 100d * (success + failed + skipped) / plan.Count;
                }
            }
            finally { DeployService.EndSession(plan.Count, success, failed, skipped); }
            SystemLogText = $"Успех: {success}, ошибок: {failed}, пропуск: {skipped}, отменено: {plan.Count - success - failed - skipped}. " +
                (reboot ? "Нужна перезагрузка. " : "") + Path.GetFileName(log);
            if (DeployService.LogError != null) Warn("Журнал записан не полностью: " + DeployService.LogError);
            await RefreshVersions();
        });
    }
}
