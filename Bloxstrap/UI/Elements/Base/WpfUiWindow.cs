using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;

using Bloxstrap.Core;

namespace Bloxstrap.UI.Elements.Base
{
    public abstract class WpfUiWindow : UiWindow
    {
        private readonly IThemeService _themeService = new ThemeService();

        public WpfUiWindow()
        {
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            const int customThemeIndex = 2; // index for CustomTheme merged dictionary

            _themeService.SetTheme(App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Dark ? ThemeType.Dark : ThemeType.Light);

            if (App.Settings.Prop.Accent == AccentMode.System)
                _themeService.SetSystemAccent();
            else
                ApplyAccent(App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Dark);

            // there doesn't seem to be a way to query the name for merged dictionaries
            var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/Style/{Enum.GetName(App.Settings.Prop.Theme.GetFinal())}.xaml") };
            Application.Current.Resources.MergedDictionaries[customThemeIndex] = dict;

#if QA_BUILD
            this.BorderBrush = System.Windows.Media.Brushes.Red;
            this.BorderThickness = new Thickness(4);
#endif
        }

        private static void ApplyAccent(bool dark)
        {
            // buttons and switches, what's written on them, links and other text, links under the mouse
            var palette = App.Settings.Prop.Accent == AccentMode.Custom && Rgb.TryParse(App.Settings.Prop.CustomAccent, out var custom)
                ? AccentPalette.From(custom, dark)
                : dark
                    ? new AccentPalette(new(0xE6, 0, 0), new(0xFF, 0xFF, 0xFF), new(0xFF, 0x6B, 0x6B), new(0xFF, 0x9C, 0x9C))
                    : new AccentPalette(new(0xC8, 0, 0), new(0xFF, 0xFF, 0xFF), new(0xB0, 0, 0), new(0x7A, 0, 0));

            static Color ToColor(Rgb x, byte alpha = 0xFF) => Color.FromArgb(alpha, x.R, x.G, x.B);

            Accent.Apply(ToColor(palette.Fill), ToColor(palette.TextHover), ToColor(palette.Fill), ToColor(palette.Text));

            // the library only looks at how bright the color is, and would write in black on top of the red
            var resources = Application.Current.Resources;
            resources["TextOnAccentFillColorPrimary"] = ToColor(palette.OnFill);
            resources["TextOnAccentFillColorSecondary"] = ToColor(palette.OnFill, 0xB3);
            resources["TextOnAccentFillColorDisabled"] = ToColor(palette.OnFill, 0x87);
            resources["TextOnAccentFillColorSelectedText"] = ToColor(palette.OnFill);
            resources["AccentTextFillColorDisabled"] = dark ? Color.FromArgb(0x5D, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x5C, 0x00, 0x00, 0x00);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            if (App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active)
            {
                if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
                    hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            }

            base.OnSourceInitialized(e);
        }

        protected void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Utilities.ShellExecute(e.Uri.AbsoluteUri);
        }
    }
}
