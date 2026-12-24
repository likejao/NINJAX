using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using CommunityToolkit.Mvvm.Input;

using Microsoft.Win32;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class CompanionAppViewModel : NotifyPropertyChangedViewModel
    {
        private readonly CompanionAppsViewModel _list;
        private bool _isEditing;

        public CompanionAppViewModel(CompanionAppsViewModel list, CustomIntegration app)
        {
            _list = list;
            Model = app;
            Icon = LoadIcon(app.Location);
        }

        public CustomIntegration Model { get; }

        public string Name
        {
            get => Model.Name;
            set
            {
                Model.Name = value.Trim().Length == 0 ? CompanionApps.GetName(Model.Location) : value.Trim();
                OnPropertyChanged(nameof(Name));
                _list.OnChanged();
            }
        }

        public string Location
        {
            get => Model.Location;
            set
            {
                // pasted from the option of Windows to copy a path, which puts these around it
                Model.Location = value.Trim().Trim('"');
                Icon = LoadIcon(Model.Location);

                foreach (string name in new[] { nameof(Location), nameof(Icon), nameof(NoIconVisibility), nameof(Detail), nameof(IsMissing) })
                    OnPropertyChanged(name);

                _list.OnChanged();
            }
        }

        public string LaunchArgs
        {
            get => Model.LaunchArgs;
            set
            {
                Model.LaunchArgs = value;
                _list.OnChanged();
            }
        }

        public bool Enabled
        {
            get => Model.Enabled;
            set
            {
                Model.Enabled = value;
                _list.OnChanged();
            }
        }

        public bool AutoClose
        {
            get => Model.AutoClose;
            set
            {
                Model.AutoClose = value;
                _list.OnChanged();
            }
        }

        public static IReadOnlyList<KeyValuePair<CompanionAppMoment, string>> Moments { get; } = new KeyValuePair<CompanionAppMoment, string>[]
        {
            new(CompanionAppMoment.BeforeRoblox, Strings.Menu_Apps_OpenAt_Before),
            new(CompanionAppMoment.AfterRoblox, Strings.Menu_Apps_OpenAt_After),
            new(CompanionAppMoment.RobloxWindow, Strings.Menu_Apps_OpenAt_Window),
            new(CompanionAppMoment.Game, Strings.Menu_Apps_OpenAt_Game)
        };

        public CompanionAppMoment OpenAt
        {
            get => Model.OpenAt;
            set
            {
                Model.OpenAt = value;
                _list.OnChanged();
            }
        }

        // some of the ones that come from other programs are only the name of something that Windows knows where to find
        public bool IsMissing => Path.IsPathFullyQualified(Location) && !File.Exists(Location) && !Directory.Exists(Location);

        public string Detail => IsMissing ? Strings.Menu_Apps_Missing : Location;

        public ImageSource? Icon { get; private set; }

        public Visibility NoIconVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;

        public bool IsEditing
        {
            get => _isEditing;
            set
            {
                _isEditing = value;
                OnPropertyChanged(nameof(EditVisibility));
            }
        }

        public Visibility EditVisibility => _isEditing ? Visibility.Visible : Visibility.Collapsed;

        public ICommand RemoveCommand => new RelayCommand(() => _list.Remove(this));

        public ICommand BrowseCommand => new RelayCommand(() =>
        {
            if (CompanionAppsViewModel.Browse(false) is [string path])
                Location = path;
        });

        public ICommand OpenCommand => new RelayCommand(() =>
        {
            try
            {
                CompanionAppRunner.Open(Model);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("CompanionAppViewModel::Open", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Apps_OpenFailed, Name, ex.Message), MessageBoxImage.Warning);
            }
        });

        /// <summary>The one that Explorer shows, which for a script is the icon of whatever opens it</summary>
        private static ImageSource? LoadIcon(string path)
        {
            try
            {
                using var icon = File.Exists(path) ? System.Drawing.Icon.ExtractAssociatedIcon(path) : null;

                if (icon is null)
                    return null;

                var image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or Win32Exception or System.Runtime.InteropServices.COMException)
            {
                App.Logger.WriteException("CompanionAppViewModel::LoadIcon", ex);
                return null;
            }
        }
    }

    /// <summary>
    /// The apps that open along with Roblox, for both the settings and the launch menu
    /// </summary>
    public class CompanionAppsViewModel : NotifyPropertyChangedViewModel
    {
        private readonly bool _saveRightAway;

        /// <param name="saveRightAway">For where there isn't a save button</param>
        public CompanionAppsViewModel(bool saveRightAway)
        {
            _saveRightAway = saveRightAway;

            foreach (var app in Models)
                Apps.Add(new(this, app));
        }

        public event EventHandler? Changed;

        private static ObservableCollection<CustomIntegration> Models => App.Settings.Prop.CustomIntegrations;

        public ObservableCollection<CompanionAppViewModel> Apps { get; } = new();

        public Visibility EmptyVisibility => Apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public ICommand AddCommand => new RelayCommand(() => Add(Browse(true)));

        /// <returns>What the user chose, which is nothing if they gave up</returns>
        public static string[] Browse(bool several)
        {
            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.Menu_AllFiles}|*.*",
                Multiselect = several,
                // what the shortcut opens may need the options that are written in it
                DereferenceLinks = false
            };

            return dialog.ShowDialog() == true ? dialog.FileNames : Array.Empty<string>();
        }

        public void Add(IEnumerable<string> paths)
        {
            foreach (string path in paths)
            {
                if (Apps.FirstOrDefault(x => x.Location.Equals(path, StringComparison.OrdinalIgnoreCase)) is CompanionAppViewModel existing)
                {
                    existing.Enabled = true;
                    existing.OnPropertyChanged(nameof(existing.Enabled));
                    continue;
                }

                var app = new CustomIntegration { Name = CompanionApps.GetName(path), Location = path, AutoClose = false };

                Models.Add(app);
                Apps.Add(new(this, app));
            }

            OnChanged();
        }

        public void Remove(CompanionAppViewModel app)
        {
            Models.Remove(app.Model);
            Apps.Remove(app);
            OnChanged();
        }

        public void OnChanged()
        {
            OnPropertyChanged(nameof(EmptyVisibility));

            if (_saveRightAway)
            {
                // the settings window may have been open in the meantime, and only this part of it is ours to change
                var apps = Models;

                App.Settings.Load(false);
                App.Settings.Prop.CustomIntegrations = apps;
                App.Settings.Save();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
