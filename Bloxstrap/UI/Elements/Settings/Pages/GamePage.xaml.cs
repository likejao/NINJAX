using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for GamePage.xaml
    /// </summary>
    public partial class GamePage
    {
        private bool _visited = false;

        public GamePage()
        {
            DataContext = new GameViewModel();
            InitializeComponent();

            // the page is kept between visits, and the turbo mode changes some of these from another one
            Unloaded += (_, _) => _visited = true;
            Loaded += (_, _) =>
            {
                if (_visited)
                    DataContext = new GameViewModel();
            };
        }
    }
}
