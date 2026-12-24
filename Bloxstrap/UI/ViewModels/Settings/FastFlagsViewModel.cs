using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;
using Bloxstrap.Enums.FlagPresets;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class FastFlagsViewModel : NotifyPropertyChangedViewModel
    {
        private Dictionary<string, object>? _preResetFlags;

        public event EventHandler? RequestPageReloadEvent;
        
        public event EventHandler? OpenFlagEditorEvent;

        private void OpenFastFlagEditor() => OpenFlagEditorEvent?.Invoke(this, EventArgs.Empty);

        public ICommand OpenFastFlagEditorCommand => new RelayCommand(OpenFastFlagEditor);

        private readonly FlagProfileStore _profileStore = new(Paths.FlagProfiles);

        public ICommand ApplyGraphicsProfileCommand => new RelayCommand<GraphicsProfile>(ApplyGraphicsProfile);
        public ICommand LoadProfileCommand => new RelayCommand(LoadProfile);
        public ICommand SaveProfileCommand => new RelayCommand(SaveProfile);
        public ICommand DeleteProfileCommand => new RelayCommand(DeleteProfile);

        public List<string> Profiles => _profileStore.List();

        private string? _selectedProfile;
        public string? SelectedProfile
        {
            get => _selectedProfile;
            set
            {
                _selectedProfile = value;
                OnPropertyChanged(nameof(SelectedProfile));
                OnPropertyChanged(nameof(HasSelectedProfile));
            }
        }

        public bool HasSelectedProfile => SelectedProfile is not null;

        public string NewProfileName { get; set; } = "";

        private void ApplyGraphicsProfile(GraphicsProfile profile)
        {
            foreach (string name in GraphicsProfiles.ManagedFlags)
                App.FastFlags.SetValue(name, null);

            foreach (var flag in GraphicsProfiles.Get(profile))
                App.FastFlags.SetValue(flag.Key, flag.Value);

            RequestPageReloadEvent?.Invoke(this, EventArgs.Empty);
        }

        private void TryProfileAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                App.Logger.WriteException("FastFlagsViewModel::TryProfileAction", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_Failed, ex.Message), MessageBoxImage.Error);
            }
        }

        private void LoadProfile() => TryProfileAction(() =>
        {
            if (SelectedProfile is not string name)
                return;

            App.FastFlags.Prop = _profileStore.Load(name);

            Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_Loaded, name), MessageBoxImage.Information);
            RequestPageReloadEvent?.Invoke(this, EventArgs.Empty);
        });

        private void SaveProfile() => TryProfileAction(() =>
        {
            string name = NewProfileName.Trim();

            if (!FlagProfileStore.IsValidName(name))
            {
                Frontend.ShowMessageBox(Strings.Menu_FastFlags_Profiles_InvalidName, MessageBoxImage.Warning);
                return;
            }

            if (_profileStore.Exists(name)
                && Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_Overwrite, name), MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            _profileStore.Save(name, App.FastFlags.Prop);

            NewProfileName = "";
            OnPropertyChanged(nameof(NewProfileName));
            OnPropertyChanged(nameof(Profiles));
            SelectedProfile = name;
        });

        private void DeleteProfile() => TryProfileAction(() =>
        {
            if (SelectedProfile is not string name
                || Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_ConfirmDelete, name), MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            _profileStore.Delete(name);

            SelectedProfile = null;
            OnPropertyChanged(nameof(Profiles));
        });

        public IReadOnlyList<string> QualityLevels { get; } = new[] { Strings.Common_Automatic }.Concat(Enumerable.Range(1, 21).Select(x => x.ToString())).ToList();

        public string SelectedQualityLevel
        {
            get => App.FastFlags.GetPreset("Rendering.QualityLevel") ?? Strings.Common_Automatic;
            set => App.FastFlags.SetPreset("Rendering.QualityLevel", value == Strings.Common_Automatic ? null : value);
        }

        public IEnumerable<RendererMode> Renderers { get; } = Enum.GetValues<RendererMode>();

        public RendererMode SelectedRenderer
        {
            get => Renderers.FirstOrDefault(x => x != RendererMode.Default && App.FastFlags.GetPreset($"Rendering.Renderer.{x}")?.ToLowerInvariant() == "true");
            set => App.FastFlags.SetPresetEnum("Rendering.Renderer", value.ToString(), "True");
        }

        public bool GraySky
        {
            get => App.FastFlags.GetPreset("Rendering.GraySky") == "True";
            set => App.FastFlags.SetPreset("Rendering.GraySky", value ? "True" : null);
        }

        public bool PauseVoxelizer
        {
            get => App.FastFlags.GetPreset("Rendering.PauseVoxelizer") == "True";
            set => App.FastFlags.SetPreset("Rendering.PauseVoxelizer", value ? "True" : null);
        }

        public bool RemoveGrass
        {
            get => App.FastFlags.GetPreset("Rendering.Grass.Max") == "0";
            set => App.FastFlags.SetPreset("Rendering.Grass", value ? "0" : null);
        }

        public bool UseFastFlagManager
        {
            get => App.Settings.Prop.UseFastFlagManager;
            set => App.Settings.Prop.UseFastFlagManager = value;
        }

        public IReadOnlyDictionary<MSAAMode, string?> MSAALevels => FastFlagManager.MSAAModes;

        public MSAAMode SelectedMSAALevel
        {
            get => MSAALevels.FirstOrDefault(x => x.Value == App.FastFlags.GetPreset("Rendering.MSAA")).Key;
            set => App.FastFlags.SetPreset("Rendering.MSAA", MSAALevels[value]);
        }

        public bool FixDisplayScaling
        {
            get => App.FastFlags.GetPreset("Rendering.DisableScaling") == "True";
            set => App.FastFlags.SetPreset("Rendering.DisableScaling", value ? "True" : null);
        }

        public IReadOnlyDictionary<TextureQuality, string?> TextureQualities => FastFlagManager.TextureQualityLevels;

        public TextureQuality SelectedTextureQuality
        {
            get => TextureQualities.Where(x => x.Value == App.FastFlags.GetPreset("Rendering.TextureQuality.Level")).FirstOrDefault().Key;
            set
            {
                if (value == TextureQuality.Default)
                {
                    App.FastFlags.SetPreset("Rendering.TextureQuality", null);
                }
                else
                {
                    App.FastFlags.SetPreset("Rendering.TextureQuality.OverrideEnabled", "True");
                    App.FastFlags.SetPreset("Rendering.TextureQuality.Level", TextureQualities[value]);
                }
            }
        }
        public bool ResetConfiguration
        {
            get => _preResetFlags is not null;

            set
            {
                if (value)
                {
                    _preResetFlags = new(App.FastFlags.Prop);
                    App.FastFlags.Prop.Clear();
                }
                else
                {
                    App.FastFlags.Prop = _preResetFlags!;
                    _preResetFlags = null;
                }

                RequestPageReloadEvent?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
