using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class BloxstrapViewModel : NotifyPropertyChangedViewModel
    {
        public bool UpdateCheckingEnabled
        {
            get => App.Settings.Prop.CheckForUpdates;
            set => App.Settings.Prop.CheckForUpdates = value;
        }

        public Visibility UpdateCheckingVisibility => App.CanSelfUpdate ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>By folder, since that is the only thing that is never repeated</summary>
        public IReadOnlyDictionary<string, string> ImportSources { get; } = ConfigImporter.GetSources().ToDictionary(x => x.Directory, x => x.Name);

        public string? ImportFolder { get; set; } = ConfigImporter.GetSources().FirstOrDefault()?.Directory;

        public Visibility ImportVisibility => ImportSources.Count != 0 ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ImportCommand => new RelayCommand(Import);

        private void Import()
        {
            if (ConfigImporter.GetSources().FirstOrDefault(x => x.Directory == ImportFolder) is not ImportSource source)
                return;

            string message = source.IsForeign
                ? String.Format(Strings.Menu_Bloxstrap_Import_ConfirmPartial, source.Name)
                : String.Format(Strings.Menu_Bloxstrap_Import_Confirm, source.Directory);

            if (Frontend.ShowMessageBox(message, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            try
            {
                ConfigImporter.Import(source);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                App.Logger.WriteException("BloxstrapViewModel::Import", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Bloxstrap_Import_Failed, ex.Message), MessageBoxImage.Error);
                return;
            }

            // every page already read the old settings, starting over is the only reliable way of showing the new ones
            Frontend.ShowMessageBox(Strings.Menu_Bloxstrap_Import_Done, MessageBoxImage.Information);
            App.SoftTerminate();
        }

        public bool ShouldExportConfig { get; set; } = true;

        public bool ShouldExportLogs { get; set; } = true;

        public ICommand ExportDataCommand => new RelayCommand(ExportData);

        private void ExportData()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");

            var dialog = new SaveFileDialog 
            { 
                FileName = $"ninjax-export-{timestamp}.zip",
                Filter = $"{Strings.FileTypes_ZipArchive}|*.zip" 
            };

            if (dialog.ShowDialog() != true)
                return;

            using var memStream = new MemoryStream();
            using var zipStream = new ZipOutputStream(memStream);

            if (ShouldExportConfig)
            {
                var files = new List<string>()
                {
                    App.Settings.FileLocation,
                    App.State.FileLocation,
                    App.FastFlags.FileLocation
                };

                AddFilesToZipStream(zipStream, files, "Config/");
            }

            if (ShouldExportLogs && Directory.Exists(Paths.Logs))
            {
                var files = Directory.GetFiles(Paths.Logs)
                    .Where(x => !x.Equals(App.Logger.FileLocation, StringComparison.OrdinalIgnoreCase));

                AddFilesToZipStream(zipStream, files, "Logs/");
            }

            zipStream.CloseEntry();
            zipStream.Finish();
            memStream.Position = 0;

            // OpenWrite would leave the end of a bigger file that was already there
            using var outputStream = File.Create(dialog.FileName);
            memStream.CopyTo(outputStream);

            Process.Start("explorer.exe", $"/select,\"{dialog.FileName}\"");
        }

        private void AddFilesToZipStream(ZipOutputStream zipStream, IEnumerable<string> files, string directory)
        {
            const string LOG_IDENT = "BloxstrapViewModel::AddFilesToZipStream";

            foreach (string file in files)
            {
                if (!File.Exists(file))
                    continue;

                try
                {
                    using FileStream fileStream = File.OpenRead(file);

                    var entry = new ZipEntry(directory + Path.GetFileName(file));
                    entry.DateTime = DateTime.Now;

                    zipStream.PutNextEntry(entry);

                    fileStream.CopyTo(zipStream);
                }
                catch (IOException ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to open '{file}'");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }
        }
    }
}
