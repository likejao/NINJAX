using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;
using Bloxstrap.UI.Elements.About;
using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.ViewModels.Dialogs
{
    internal class LaunchMenuViewModel : NotifyPropertyChangedViewModel
    {
        private const string LOG_IDENT = "LaunchMenuViewModel";

        private readonly DispatcherTimer _undoTimer = new() { Interval = TimeSpan.FromSeconds(8) };
        private PrivateServer? _removed;

        private string _link = "";

        public event EventHandler<NextAction>? CloseWindowRequest;

        public LaunchMenuViewModel()
        {
            _undoTimer.Tick += (_, _) => SetRemoved(null);
            Apps.Changed += (_, _) => OnPropertyChanged(nameof(AppsText));
        }

        public string Version => String.Format(Strings.Menu_About_Version, App.Version);

        public ICommand LaunchSettingsCommand => new RelayCommand(() => CloseWindowRequest?.Invoke(this, NextAction.LaunchSettings));

        public ICommand LaunchRobloxCommand => new RelayCommand(() => CloseWindowRequest?.Invoke(this, NextAction.LaunchRoblox));

        public ICommand LaunchRobloxStudioCommand => new RelayCommand(() => CloseWindowRequest?.Invoke(this, NextAction.LaunchRobloxStudio));

        public ICommand LaunchAboutCommand => new RelayCommand(() => new MainWindow().ShowDialog());

        #region Apps that open along with Roblox

        public CompanionAppsViewModel Apps { get; } = new(true);

        public string AppsText
        {
            get
            {
                int count = App.Settings.Prop.CustomIntegrations.Count(x => x.Enabled);
                return count == 0 ? Strings.LaunchMenu_Apps : String.Format(Strings.LaunchMenu_Apps_Count, count);
            }
        }

        public ICommand MoreAppOptionsCommand => new RelayCommand(() =>
        {
            Elements.Settings.MainWindow.FirstPage = typeof(Elements.Settings.Pages.CompanionAppsPage);
            CloseWindowRequest?.Invoke(this, NextAction.LaunchSettings);
        });

        #endregion

        #region Private servers

        public ObservableCollection<PrivateServerViewModel> Servers { get; } = new();

        public Visibility NoServersVisibility => Servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public string Link
        {
            get => _link;
            set
            {
                _link = value;
                SetHint(Strings.LaunchMenu_PrivateServer_Hint, false);
            }
        }

        public string Hint { get; private set; } = Strings.LaunchMenu_PrivateServer_Hint;

        public bool IsHintError { get; private set; }

        private void SetHint(string text, bool isError)
        {
            Hint = text;
            IsHintError = isError;
            OnPropertyChanged(nameof(Hint));
            OnPropertyChanged(nameof(IsHintError));
        }

        public ICommand JoinLinkCommand => new RelayCommand(() => TryJoin(Link));

        /// <summary>Just the link, when it was copied along with the rest of a message</summary>
        public static string GetLinkText(string text)
            => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(x => PrivateServerLink.Parse(x) is not null) ?? text.Trim();

        /// <returns>false if it's not the link of a private server</returns>
        public bool TryJoin(string? text)
        {
            if (PrivateServerLink.Parse(text) is PrivateServerLink link)
            {
                Join(link);
                return true;
            }

            if (!String.IsNullOrWhiteSpace(text))
                SetHint(Strings.LaunchMenu_PrivateServer_Invalid, true);

            return false;
        }

        public void Join(PrivateServerLink link)
        {
            // it gets added to the list along the way, just like when it comes from the browser
            App.LaunchSettings.RobloxLaunchArgs = link.LaunchUri;
            CloseWindowRequest?.Invoke(this, NextAction.LaunchRoblox);
        }

        public void LoadServers(string? clipboard)
        {
            var servers = new List<PrivateServer>();

            Use(x => servers = x.Load());

            Servers.Clear();

            foreach (var server in servers)
                Servers.Add(new(this, server));

            OnPropertyChanged(nameof(NoServersVisibility));

            _link = "";

            // someone probably just sent it. If it's in the list already, clicking on it there is easier.
            if (PrivateServerLink.Parse(clipboard) is PrivateServerLink link && servers.All(x => x.GetLink() != link))
            {
                _link = GetLinkText(clipboard!);
                SetHint(Strings.LaunchMenu_PrivateServer_Found, false);
            }
            else
            {
                SetHint(Strings.LaunchMenu_PrivateServer_Hint, false);
            }

            OnPropertyChanged(nameof(Link));

            _ = LoadGames();
        }

        /// <summary>
        /// Whatever is missing from the list, such as the servers that were never joined with the activity tracking on
        /// </summary>
        private async Task LoadGames()
        {
            try
            {
                foreach (var server in Servers.Where(x => x.Server.UniverseId == 0 && x.Server.PlaceId != 0).ToList())
                    server.Server.UniverseId = await PrivateServerRecorder.FetchUniverseId(server.Server.PlaceId);

                var pending = Servers.Where(x => x.Server.UniverseId != 0 && (x.Server.GameName is null || !GameIconCache.IsFresh(x.Server.UniverseId))).ToList();

                if (pending.Count == 0)
                    return;

                await UniverseDetails.FetchBulk(String.Join(',', pending.Select(x => x.Server.UniverseId).Distinct()));

                foreach (var game in pending.GroupBy(x => x.Server.UniverseId))
                {
                    if (UniverseDetails.LoadFromCache(game.Key) is not UniverseDetails details)
                        continue;

                    if (!String.IsNullOrEmpty(details.Thumbnail.ImageUrl))
                        await GameIconCache.Download(game.Key, details.Thumbnail.ImageUrl);

                    foreach (var item in game)
                    {
                        var server = item.Server;

                        if (server.GameName != details.Data.Name)
                        {
                            server.GameName = details.Data.Name;
                            Use(x => x.SetGame(item.Key, server.GamePlaceId != 0 ? server.GamePlaceId : server.PlaceId, server.UniverseId, server.GameName, server.LastJobId));
                        }

                        item.Refresh();
                    }
                }
            }
            catch (Exception ex)
            {
                // works without it, just not as pretty
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public void Rename(PrivateServerViewModel server, string name)
        {
            Use(x =>
            {
                x.Rename(server.Key, name);
                server.Server.Name = x.Load().Find(y => y.GetLink().Key == server.Key)?.Name;
            });

            server.Refresh();
        }

        public void Remove(PrivateServerViewModel server)
        {
            Use(x => x.Remove(server.Key));

            Servers.Remove(server);
            OnPropertyChanged(nameof(NoServersVisibility));

            SetRemoved(server.Server);
        }

        public string RemovedText { get; private set; } = "";

        public Visibility UndoVisibility => _removed is null ? Visibility.Collapsed : Visibility.Visible;

        public ICommand UndoRemoveCommand => new RelayCommand(() =>
        {
            if (_removed is not PrivateServer server)
                return;

            Use(x => x.Restore(server));

            // back to where it was
            int index = Servers.TakeWhile(x => x.Server.LastJoinedUtc > server.LastJoinedUtc).Count();
            Servers.Insert(index, new(this, server));
            OnPropertyChanged(nameof(NoServersVisibility));

            SetRemoved(null);
        });

        private void SetRemoved(PrivateServer? server)
        {
            _removed = server;
            _undoTimer.Stop();

            if (server is not null)
            {
                RemovedText = String.Format(Strings.LaunchMenu_PrivateServer_Removed, new PrivateServerViewModel(this, server).Title);
                OnPropertyChanged(nameof(RemovedText));
                _undoTimer.Start();
            }

            OnPropertyChanged(nameof(UndoVisibility));
        }

        private static void Use(Action<PrivateServers> action)
        {
            try
            {
                PrivateServerRecorder.Use(action);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        #endregion
    }
}
