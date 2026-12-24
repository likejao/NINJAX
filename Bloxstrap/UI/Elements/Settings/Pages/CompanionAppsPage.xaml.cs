using System.Windows;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for CompanionAppsPage.xaml
    /// </summary>
    public partial class CompanionAppsPage
    {
        private readonly CompanionAppsViewModel _viewModel = new(false);

        public CompanionAppsPage()
        {
            DataContext = _viewModel;
            InitializeComponent();
        }

        private void Page_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        }

        private void Page_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
                _viewModel.Add(files);
        }
    }
}
