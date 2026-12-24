using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ScreenPage.xaml
    /// </summary>
    public partial class ScreenPage
    {
        public ScreenPage()
        {
            DataContext = new ScreenViewModel();
            InitializeComponent();
        }
    }
}
