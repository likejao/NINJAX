using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Dialogs
{
    internal class PrivateServerViewModel : NotifyPropertyChangedViewModel
    {
        private readonly LaunchMenuViewModel _menu;
        private bool _isRenaming;

        public PrivateServerViewModel(LaunchMenuViewModel menu, PrivateServer server)
        {
            _menu = menu;
            Server = server;
            LoadIcon();
        }

        public PrivateServer Server { get; }

        public string Key => Server.GetLink().Key;

        public string Title => Server.Name ?? Server.GameName ?? Strings.LaunchMenu_PrivateServer_Title;

        public string Detail
        {
            get
            {
                string time = FormatTime(Server.LastJoinedUtc.ToLocalTime());

                // the game is already the title when the server has no name of its own
                return Server.Name is not null && Server.GameName is not null
                    ? String.Format(Strings.LaunchMenu_PrivateServer_GameAndTime, Server.GameName, time)
                    : time;
            }
        }

        private static string FormatTime(DateTime then)
        {
            var (unit, count) = RelativeTime.Get(DateTime.Now, then);

            return unit switch
            {
                TimeUnit.Now => Strings.Common_Time_Now,
                TimeUnit.Minutes => String.Format(Strings.Common_Time_Minutes, count),
                TimeUnit.Hours => String.Format(Strings.Common_Time_Hours, count),
                TimeUnit.Yesterday => Strings.Common_Time_Yesterday,
                TimeUnit.Days => String.Format(Strings.Common_Time_Days, count),
                _ => then.ToString("d", Locale.CurrentCulture)
            };
        }

        public ImageSource? Icon { get; private set; }

        public Visibility NoIconVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;

        private void LoadIcon()
        {
            if (Server.UniverseId != 0)
                Icon = GameIconCache.Load(Server.UniverseId);
        }

        /// <summary>After finding out what the game is</summary>
        public void Refresh()
        {
            LoadIcon();

            foreach (string name in new[] { nameof(Title), nameof(Detail), nameof(Icon), nameof(NoIconVisibility) })
                OnPropertyChanged(name);
        }

        public ICommand JoinCommand => new RelayCommand(() => _menu.Join(Server.GetLink()));

        public ICommand RemoveCommand => new RelayCommand(() => _menu.Remove(this));

        public ICommand RenameCommand => new RelayCommand(() =>
        {
            NewName = Title;
            OnPropertyChanged(nameof(NewName));
            IsRenaming = true;
        });

        public string NewName { get; set; } = "";

        public bool IsRenaming
        {
            get => _isRenaming;
            private set
            {
                _isRenaming = value;
                OnPropertyChanged(nameof(RenameVisibility));
                OnPropertyChanged(nameof(TextVisibility));
            }
        }

        public Visibility RenameVisibility => _isRenaming ? Visibility.Visible : Visibility.Collapsed;

        public Visibility TextVisibility => _isRenaming ? Visibility.Collapsed : Visibility.Visible;

        public void FinishRenaming(bool save)
        {
            if (!_isRenaming)
                return;

            IsRenaming = false;

            if (!save || NewName.Trim() == Title)
                return;

            // giving it the name of the game is the same as not giving it one
            _menu.Rename(this, NewName.Trim() == Server.GameName ? "" : NewName);
        }
    }
}
