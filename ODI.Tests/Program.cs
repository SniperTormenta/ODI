using System;
using System.IO;
using System.Linq;
using System.Threading;
using ODI.Models;
using ODI.Services;

internal static class Program
{
    private static int passed;
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("OK " + name);
        passed++;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 0) return args.Single() == "--odi-probe" ? 0 : 1;
        if (Environment.GetEnvironmentVariable("ODI_TEST_CHILD") == "1") return 0;
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        try
        {
            string path = Path.Combine(dir.FullName, "Пример 1.exe");
            File.WriteAllText(path, new string('x', 65532) + "iNNo Setup");
            Check(InstallerDetector.Detect(path).InstallerType == InstallerTypes.InnoSetup, "signature across blocks");
            Check(InstallerDetector.Detect("demo.MSI").Arguments.Contains("/qn"), "MSI defaults");
            Check(InstallerDetector.Detect("demo.inf").InstallerType == InstallerTypes.Inf, "INF");
            var signatures = new[]
            {
                new[] { ".wixburn", "WiX Burn" },
                new[] { "Advanced Installer EXE Bootstrapper", "Advanced Installer" },
                new[] { "install4j Wizard", "install4j" },
                new[] { "BitRock InstallBuilder", "InstallBuilder" },
                new[] { "SquirrelSetup.log", "Squirrel.Windows" },
                new[] { "QInstaller::", "Qt Installer Framework" },
                new[] { "InstallAware Wizard", "InstallAware" },
                new[] { "Wise Installation Wizard", "Wise Installer" },
                new[] { "Setup Factory Runtime", "Setup Factory" },
                new[] { "7-Zip SFX", "7-Zip SFX" },
                new[] { "WinRAR self-extracting archive", "WinRAR SFX" }
            };
            foreach (var signature in signatures)
            {
                File.WriteAllText(path, new string('x', 32764) + signature[0], System.Text.Encoding.Unicode);
                Check(InstallerDetector.Detect(path).InstallerType == signature[1], "UTF16 " + signature[1]);
            }
            File.WriteAllText(path, "7-Zip SFX ... NullsoftInst");
            var archive = InstallerDetector.Detect(path);
            Check(archive.InstallerType == InstallerTypes.SevenZip && archive.Arguments == "", "SFX is not a silent installer");
            File.WriteAllText(path, "ordinary executable");
            Check(InstallerDetector.Detect(path).InstallerType == InstallerTypes.Exe, "unknown EXE fallback");
            foreach (string ext in new[] { "MSP", "MSU" })
            {
                string update = Path.ChangeExtension(path, ext);
                File.WriteAllText(update, "test");
                var package = ScannerService.ProcessSingleFile(update);
                var command = DeployService.CreateStartInfo(new DeploymentStep(package, true));
                Check(package.InstallerType == ext && command.Arguments.Contains("\"" + update + "\"") &&
                    command.Arguments.Contains("/norestart") && (ext == "MSP"
                        ? command.FileName.EndsWith("msiexec.exe") && command.Arguments.StartsWith("/p ")
                        : command.FileName.EndsWith("wusa.exe")), ext + " silent command");
                Check(!DeployService.CreateStartInfo(new DeploymentStep(package, false)).Arguments.Contains("/norestart"), ext + " normal command");
            }
            var item = DataService.ReadCatalog(@"[{ 'FilePath':'test.exe','InstallerType':'GenericExe','IsSelected':true,'Status':'old' }]").Single();
            Check(item.InstallerType == "EXE" && !item.IsSelected && item.Status != "old" && item.Id.Length > 0, "legacy migration");
            Check(DataService.ToAbsolutePath(item.RelativePath) == Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test.exe"), "relative path");
            item.FilePath = path;
            item.IsSelected = true;
            item.Sha256 = ScannerService.Hash(path);
            Check(!new DeploymentStep(item, true).Silent, "visible fallback");
            var profile = new Profile { Name = "Test" };
            profile.Entries.Add(new ProfileEntry { SoftwareItemId = item.Id, OverrideArguments = "/S" });
            var step = DeploymentStep.Build(new[] { item }, profile, true).Single();
            profile.Entries.Clear();
            item.Arguments = "changed";
            Check(step.Silent && step.Arguments == "/S", "immutable plan");
            item.RequireConfirmation = true;
            Check(new DeploymentStep(item, true).Interactive, "confirmation overrides unattended");
            var cancel = new CancellationToken(true);
            Check(DeployService.InstallAsync(step, cancel).GetAwaiter().GetResult().Cancelled, "cancel before launch");
            item.InstallerType = InstallerTypes.Portable;
            Check(new DeploymentStep(item, true).SkipReason != null && new DeploymentStep(item, false, manual:true).SkipReason == null, "portable");
            File.AppendAllText(path, "changed");
            Check(DeployService.InstallAsync(step).GetAwaiter().GetResult().ErrorMessage.Contains("SHA-256"), "changed file rejected");
            string json = Path.Combine(dir.FullName, "test.json");
            DataService.Write(json, new[] { item });
            DataService.Write(json, new[] { profile });
            Check(DataService.ReadProfiles(File.ReadAllText(json)).Single().Name == profile.Name, "profile roundtrip");
            string old = File.ReadAllText(json + ".bak");
            Check(!old.Contains("IsSelected") && DataService.ReadCatalog(old).Single().Sha256 == item.Sha256, "backup and transient fields");
            File.WriteAllText(json, "{");
            Check(DataService.Load(json, DataService.ReadCatalog).Single().Id == item.Id &&
                dir.GetFiles("*.damaged-*").Length == 1, "recover damaged JSON");
            Check(DataService.ReadCatalog(File.ReadAllText(json)).Single().Id == item.Id, "restore on disk");
            try { DataService.ReadCatalog("{'SchemaVersion':99,'Items':[]}"); return 1; }
            catch (NotSupportedException) { Check(true, "future schema rejected"); }
            Check(DeployService.IsSuccessExitCode(3010, "MSI") && !DeployService.IsSuccessExitCode(1603, "MSI"), "exit codes");
            var probe = new SoftwareItem { FilePath = typeof(Program).Assembly.Location, Arguments = "--odi-probe" };
            Environment.SetEnvironmentVariable("ODI_TEST_CHILD", "1");
            Check(DeployService.InstallAsync(new DeploymentStep(probe, true)).GetAwaiter().GetResult().Success, "EXE with arguments");
            Check(DeployService.InstallAsync(new DeploymentStep(probe, false)).GetAwaiter().GetResult().Success, "EXE normal launch");
            Environment.SetEnvironmentVariable("ODI_TEST_CHILD", null);
            var inspector = new ODI.Views.SoftwareInspectorDialog(item);
            Check(inspector.ConfirmBox.IsChecked == true, "inspector initialization");
            inspector.ArgumentsBox.Text = "";
            inspector.InstallerTypeBox.SelectedItem = InstallerTypes.Install4j;
            Check(inspector.ArgumentsBox.Text == "-q", "switch engine presets");
            inspector.ArgumentsBox.Text = "custom";
            inspector.InstallerTypeBox.SelectedItem = InstallerTypes.Burn;
            Check(inspector.ArgumentsBox.Text == "custom", "preserve custom switches");
            var window = new ODI.MainWindow();
            Check(window.DataContext is ODI.ViewModels.MainViewModel, "WPF initialization");
            Console.WriteLine($"Passed: {passed}");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { dir.Delete(true); }
    }
}
