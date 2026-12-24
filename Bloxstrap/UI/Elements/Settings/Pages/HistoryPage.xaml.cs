using System.Windows;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for HistoryPage.xaml
    /// </summary>
    public partial class HistoryPage
    {
        private readonly HistoryViewModel _viewModel = new();

        public HistoryPage()
        {
            DataContext = _viewModel;
            InitializeComponent();
        }

        // the page is reused, and something may have been played since the last time it was open
        private async void Page_Loaded(object sender, RoutedEventArgs e) => await _viewModel.Load();
    }
}
