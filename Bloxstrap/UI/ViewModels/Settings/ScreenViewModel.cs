using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class ScreenViewModel : NotifyPropertyChangedViewModel
    {
        private static CrosshairConfig Crosshair => App.Settings.Prop.Crosshair;

        private static ClockConfig Clock => App.Settings.Prop.Clock;

        public ScreenViewModel()
        {
            var resolutions = new Dictionary<string, string> { [""] = Strings.Menu_Screen_Resolution_Unchanged };

            // the fastest one of each size, or the list would be huge
            foreach (var mode in DisplayMode.GetAvailable().GroupBy(x => (x.Width, x.Height)).Select(x => x.First()))
                resolutions[mode.ToString()] = GetName(mode);

            // keep one from another screen
            if (DisplayMode.Parse(Resolution) is DisplayMode saved)
                resolutions.TryAdd(Resolution, GetName(saved));

            Resolutions = resolutions;
        }

        // 0 and 1 are how Windows says that it's whatever the screen prefers
        private static string GetName(DisplayMode mode) => $"{mode.Width} x {mode.Height}" + (mode.Frequency > 1 ? $" ({mode.Frequency} Hz)" : "");

        private void CrosshairChanged([CallerMemberName] string property = "")
        {
            OnPropertyChanged(property);
            OnPropertyChanged(property + "Text");
            OnPropertyChanged(nameof(CrosshairPreview));
        }

        /// <summary>A copy, so that the interface can tell that something changed</summary>
        public CrosshairConfig CrosshairPreview => JsonSerializer.Deserialize<CrosshairConfig>(JsonSerializer.Serialize(Crosshair))!;

        public bool CrosshairEnabled
        {
            get => Crosshair.Enabled;
            set
            {
                Crosshair.Enabled = value;
                OnPropertyChanged(nameof(CrosshairVisibility));
            }
        }

        public Visibility CrosshairVisibility => Crosshair.Enabled ? Visibility.Visible : Visibility.Collapsed;

        public IReadOnlyDictionary<CrosshairShape, string> Shapes { get; } = new Dictionary<CrosshairShape, string>
        {
            [Core.CrosshairShape.Cross] = Strings.Menu_Screen_Crosshair_Shape_Cross,
            [Core.CrosshairShape.CrossDot] = Strings.Menu_Screen_Crosshair_Shape_CrossDot,
            [Core.CrosshairShape.Dot] = Strings.Menu_Screen_Crosshair_Shape_Dot,
            [Core.CrosshairShape.Circle] = Strings.Menu_Screen_Crosshair_Shape_Circle,
            [Core.CrosshairShape.CircleDot] = Strings.Menu_Screen_Crosshair_Shape_CircleDot
        };

        public CrosshairShape CrosshairShape
        {
            get => Crosshair.Shape;
            set
            {
                Crosshair.Shape = value;
                CrosshairChanged();
                OnPropertyChanged(nameof(SizeVisibility));
                OnPropertyChanged(nameof(GapVisibility));
            }
        }

        public Visibility SizeVisibility => CrosshairGeometry.UsesSize(Crosshair.Shape) ? Visibility.Visible : Visibility.Collapsed;

        public Visibility GapVisibility => CrosshairGeometry.UsesGap(Crosshair.Shape) ? Visibility.Visible : Visibility.Collapsed;

        public string CrosshairColor
        {
            get => Crosshair.Color;
            set { Crosshair.Color = value; CrosshairChanged(); }
        }

        public int CrosshairSize
        {
            get => Crosshair.Size;
            set { Crosshair.Size = value; CrosshairChanged(); }
        }

        public int CrosshairThickness
        {
            get => Crosshair.Thickness;
            set { Crosshair.Thickness = value; CrosshairChanged(); }
        }

        public int CrosshairGap
        {
            get => Crosshair.Gap;
            set { Crosshair.Gap = value; CrosshairChanged(); }
        }

        public int CrosshairOpacity
        {
            get => Crosshair.Opacity;
            set { Crosshair.Opacity = value; CrosshairChanged(); }
        }

        public bool CrosshairOutline
        {
            get => Crosshair.Outline;
            set { Crosshair.Outline = value; CrosshairChanged(); }
        }

        public string CrosshairSizeText => String.Format(Strings.Menu_Screen_Crosshair_Size, CrosshairSize);

        public string CrosshairThicknessText => String.Format(Strings.Menu_Screen_Crosshair_Thickness, CrosshairThickness);

        public string CrosshairGapText => String.Format(Strings.Menu_Screen_Crosshair_Gap, CrosshairGap);

        public string CrosshairOpacityText => String.Format(Strings.Menu_Screen_Crosshair_Opacity, CrosshairOpacity);

        public bool ClockEnabled
        {
            get => Clock.Enabled;
            set => Clock.Enabled = value;
        }

        public bool ClockShowSession
        {
            get => Clock.ShowSession;
            set => Clock.ShowSession = value;
        }

        public IReadOnlyDictionary<ScreenCorner, string> Corners { get; } = new Dictionary<ScreenCorner, string>
        {
            [ScreenCorner.BottomLeft] = Strings.Menu_Screen_Clock_Corner_BottomLeft,
            [ScreenCorner.BottomRight] = Strings.Menu_Screen_Clock_Corner_BottomRight,
            [ScreenCorner.TopLeft] = Strings.Menu_Screen_Clock_Corner_TopLeft,
            [ScreenCorner.TopRight] = Strings.Menu_Screen_Clock_Corner_TopRight
        };

        public ScreenCorner ClockCorner
        {
            get => Clock.Corner;
            set => Clock.Corner = value;
        }

        public int ClockSize
        {
            get => Clock.Size;
            set { Clock.Size = value; OnPropertyChanged(nameof(ClockSize)); }
        }

        public int Saturation
        {
            get => App.Settings.Prop.ScreenSaturation;
            set { App.Settings.Prop.ScreenSaturation = value; ColorsChanged(); }
        }

        public int Contrast
        {
            get => App.Settings.Prop.ScreenContrast;
            set { App.Settings.Prop.ScreenContrast = value; ColorsChanged(); }
        }

        public int Temperature
        {
            get => App.Settings.Prop.ScreenTemperature;
            set { App.Settings.Prop.ScreenTemperature = value; ColorsChanged(); }
        }

        public string SaturationText => $"{Saturation}%";

        public string ContrastText => $"{Contrast}%";

        public string TemperatureText => Temperature.ToString("+0;-0;0");

        private void ColorsChanged()
        {
            foreach (string property in new[] { nameof(Saturation), nameof(Contrast), nameof(Temperature), nameof(SaturationText), nameof(ContrastText), nameof(TemperatureText) })
                OnPropertyChanged(property);
        }

        public ICommand ResetColorsCommand => new RelayCommand(() =>
        {
            App.Settings.Prop.ScreenSaturation = App.Settings.Prop.ScreenContrast = 100;
            App.Settings.Prop.ScreenTemperature = 0;
            ColorsChanged();
        });

        public ICommand TestColorsCommand { get; } = new AsyncRelayCommand(TestColors);

        private static async Task TestColors()
        {
            var colors = ScreenColors.Build(App.Settings.Prop.ScreenSaturation, App.Settings.Prop.ScreenContrast, App.Settings.Prop.ScreenTemperature);

            if (!await ScreenEffects.TestColors(colors))
                Frontend.ShowMessageBox(Strings.Menu_Screen_Colors_Test_Failed, MessageBoxImage.Warning);
        }

        public IReadOnlyDictionary<string, string> Resolutions { get; }

        public string Resolution
        {
            get => App.Settings.Prop.GameResolution;
            set => App.Settings.Prop.GameResolution = value ?? "";
        }
    }
}
