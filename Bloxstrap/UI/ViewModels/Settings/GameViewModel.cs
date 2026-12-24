using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    /// <summary>
    /// One field of Roblox's settings file, in the shape that each control needs
    /// </summary>
    public class GameOption : NotifyPropertyChangedViewModel
    {
        private readonly string _name;
        private readonly string? _current;
        private readonly string _on;
        private readonly string _off;
        private readonly Action _changed;

        public GameOption(string? xml, string name, Action changed, string on = "true", string off = "false")
        {
            _name = name;
            _current = xml is null ? null : RobloxClientSettings.GetValue(xml, name);
            _changed = changed;
            _on = on;
            _off = off;
        }

        /// <summary>Whether this version of Roblox has it at all</summary>
        public bool IsAvailable => _current is not null;

        private void Set(string? value)
        {
            if (value is null || value == Choice)
                return;

            App.Settings.Prop.GameOptions[_name] = value;
            Refresh();
            _changed();
        }

        public string Choice
        {
            get => App.Settings.Prop.GameOptions.TryGetValue(_name, out string? value) ? value : _current ?? "";
            set => Set(value);
        }

        public bool Switch
        {
            get => Choice == _on;
            set => Set(value ? _on : _off);
        }

        public double Number
        {
            get => double.TryParse(Choice, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
            set => Set(Math.Round(value, 3).ToString(CultureInfo.InvariantCulture));
        }

        public string NumberText => Number.ToString("0.00", Locale.CurrentCulture);

        public string PercentText => $"{Number * 100:0}%";

        public void Refresh()
        {
            foreach (string property in new[] { nameof(Choice), nameof(Switch), nameof(Number), nameof(NumberText), nameof(PercentText) })
                OnPropertyChanged(property);
        }
    }

    public class GameViewModel : NotifyPropertyChangedViewModel
    {
        private readonly List<GameOption> _options = new();

        public GameViewModel()
        {
            string? xml = null;

            try
            {
                if (RobloxClientSettings.FindFile(Paths.Roblox) is string path)
                    xml = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("GameViewModel", ex);
            }

            GameOption Create(string name, string on = "true", string off = "false")
            {
                var option = new GameOption(xml, name, NotifyReset, on, off);
                _options.Add(option);
                return option;
            }

            NotFoundVisibility = xml is null ? Visibility.Visible : Visibility.Collapsed;

            Sensitivity = Create("MouseSensitivity");
            ShiftLock = Create("ControlMode", "1", "0");
            Camera = Create("ComputerCameraMovementMode");
            InvertCamera = Create("CameraYInverted");
            Quality = Create("SavedQualityLevel");
            Fullscreen = Create("Fullscreen");
            Volume = Create("MasterVolume");
            TextSize = Create("PreferredTextSize");
            Transparency = Create("PreferredTransparency");
            ReducedMotion = Create("ReducedMotion");
            Stats = Create("PerformanceStatsVisible");
        }

        public Visibility NotFoundVisibility { get; }

        public GameOption Sensitivity { get; }
        public GameOption ShiftLock { get; }
        public GameOption Camera { get; }
        public GameOption InvertCamera { get; }
        public GameOption Quality { get; }
        public GameOption Fullscreen { get; }
        public GameOption Volume { get; }
        public GameOption TextSize { get; }
        public GameOption Transparency { get; }
        public GameOption ReducedMotion { get; }
        public GameOption Stats { get; }

        public IReadOnlyDictionary<string, string> Cameras { get; } = new Dictionary<string, string>
        {
            ["0"] = Strings.Menu_Game_Camera_Default,
            ["1"] = Strings.Menu_Game_Camera_Follow,
            ["2"] = Strings.Menu_Game_Camera_Classic,
            ["4"] = Strings.Menu_Game_Camera_Toggle
        };

        public IReadOnlyDictionary<string, string> Qualities { get; } = Enumerable.Range(0, 11)
            .ToDictionary(x => x.ToString(), x => x == 0 ? Strings.Menu_Game_Quality_Automatic : x.ToString());

        public IReadOnlyDictionary<string, string> TextSizes { get; } = new Dictionary<string, string>
        {
            ["1"] = Strings.Menu_Game_TextSize_Medium,
            ["2"] = Strings.Menu_Game_TextSize_Large,
            ["3"] = Strings.Menu_Game_TextSize_Larger,
            ["4"] = Strings.Menu_Game_TextSize_Largest
        };

        public bool CanReset => App.Settings.Prop.GameOptions.Count != 0;

        public string ResetDescription => CanReset ? String.Format(Strings.Menu_Game_Reset_Description, App.Settings.Prop.GameOptions.Count) : Strings.Menu_Game_Reset_None;

        public ICommand ResetCommand => new RelayCommand(() =>
        {
            App.Settings.Prop.GameOptions.Clear();
            _options.ForEach(x => x.Refresh());
            NotifyReset();
        });

        private void NotifyReset()
        {
            OnPropertyChanged(nameof(CanReset));
            OnPropertyChanged(nameof(ResetDescription));
        }

        public bool DisableRobloxBackground
        {
            get => App.Settings.Prop.DisableRobloxBackground;
            set => App.Settings.Prop.DisableRobloxBackground = value;
        }

        public bool AutoRejoin
        {
            get => App.Settings.Prop.AutoRejoin;
            set => App.Settings.Prop.AutoRejoin = value;
        }

        public string GameWindowTitle
        {
            get => App.Settings.Prop.GameWindowTitle;
            set => App.Settings.Prop.GameWindowTitle = value.Trim();
        }

        public IReadOnlyDictionary<UpdateMode, string> UpdateModes { get; } = new Dictionary<UpdateMode, string>
        {
            [Core.UpdateMode.Always] = Strings.Menu_Game_UpdateMode_Always,
            [Core.UpdateMode.Ask] = Strings.Menu_Game_UpdateMode_Ask,
            [Core.UpdateMode.Never] = Strings.Menu_Game_UpdateMode_Never
        };

        public UpdateMode UpdateMode
        {
            get => App.Settings.Prop.UpdateMode;
            set => App.Settings.Prop.UpdateMode = value;
        }

        public string PinnedVersion
        {
            get => App.Settings.Prop.PinnedVersion;
            set
            {
                value = value.Trim();

                if (value.Length != 0 && !VersionChoice.IsValid(value))
                    Frontend.ShowMessageBox(Strings.Menu_Game_PinnedVersion_Invalid, MessageBoxImage.Warning);
                else
                    App.Settings.Prop.PinnedVersion = value;

                OnPropertyChanged(nameof(PinnedVersion));
            }
        }
    }
}
