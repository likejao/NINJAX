using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : INavigationWindow
    {
        private Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

        /// <summary>Where to start, for when it's opened from somewhere that has to do with one of the pages</summary>
        public static Type? FirstPage { get; set; }

        public MainWindow(bool showAlreadyRunningWarning)
        {
            var viewModel = new MainWindowViewModel();

            viewModel.RequestSaveNoticeEvent += (_, _) => SettingsSavedSnackbar.Show();
            viewModel.RequestCloseWindowEvent += (_, _) => Close();

            DataContext = viewModel;
            
            InitializeComponent();

            App.Logger.WriteLine("MainWindow", "Initializing settings window");

            if (FirstPage is not null)
                RootNavigation.SelectedPageIndex = RootNavigation.Items.OfType<INavigationItem>().TakeWhile(x => x.PageType != FirstPage).Count();

            if (showAlreadyRunningWarning)
                ShowAlreadyRunningSnackbar();

            LoadState();
            ApplyBackground();
        }

        public void ApplyBackground()
        {
            BackgroundPicture.Source = null;

            string path = App.Settings.Prop.BackgroundImage;

            if (!File.Exists(path))
                return;

            try
            {
                BackgroundPicture.Source = ImageFile.Load(path, 1920);
                BackgroundPicture.Opacity = Math.Clamp(App.Settings.Prop.BackgroundImageOpacity, 0, 100) / 100.0;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("MainWindow::ApplyBackground", ex);
            }
        }

        public void LoadState()
        {
            if (_state.Left > SystemParameters.VirtualScreenWidth)
                _state.Left = 0;

            if (_state.Top > SystemParameters.VirtualScreenHeight)
                _state.Top = 0;

            if (_state.Width > 0)
                this.Width = _state.Width;

            // the default from when there were less pages, so it wasn't the user who chose it
            double[] oldDefaultHeights = { 580, 680 };

            if (_state.Height > 0 && !oldDefaultHeights.Contains(_state.Height))
                this.Height = _state.Height;

            if (_state.Left > 0 && _state.Top > 0)
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _state.Left;
                this.Top = _state.Top;
            }
        }

        private async void ShowAlreadyRunningSnackbar()
        {
            await Task.Delay(500); // wait for everything to finish loading
            AlreadyRunningSnackbar.Show();
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        /// <summary>
        /// The options change in memory right away, so what is in the file is what counts as saved
        /// </summary>
        private static bool HaveSettingsChanged()
        {
            try
            {
                var saved = JsonSerializer.Deserialize<Models.Persistable.Settings>(File.ReadAllText(App.Settings.FileLocation));

                // the list of themes picks the first one by itself
                if (saved is not null)
                    saved.SelectedCustomTheme ??= App.Settings.Prop.SelectedCustomTheme;

                return JsonSerializer.Serialize(saved) != JsonSerializer.Serialize(App.Settings.Prop);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                App.Logger.WriteException("MainWindow::HaveSettingsChanged", ex);
                return false;
            }
        }

        private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
        {
            if (App.FastFlags.Changed || App.PendingSettingTasks.Any() || HaveSettingsChanged())
            {
                var result = Frontend.ShowMessageBox(Strings.Menu_UnsavedChanges, MessageBoxImage.Warning, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    e.Cancel = true;
            }
            
            _state.Width = this.Width;
            _state.Height = this.Height;

            _state.Top = this.Top;
            _state.Left = this.Left;

            App.State.Save();
        }

        private void WpfUiWindow_Closed(object sender, EventArgs e)
        {
            if (App.LaunchSettings.TestModeFlag.Active || DataContext is MainWindowViewModel { LaunchAfterClosing: true })
                LaunchHandler.LaunchRoblox(LaunchMode.Player);
            else
                App.SoftTerminate();
        }
    }
}
