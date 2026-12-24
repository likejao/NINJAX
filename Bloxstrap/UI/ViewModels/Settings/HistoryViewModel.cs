using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class HistoryGame
    {
        private readonly GameRecord _record;

        public HistoryGame(GameRecord record, string? thumbnailUrl, IReadOnlyDictionary<string, string> flagProfiles)
        {
            _record = record;
            ThumbnailUrl = thumbnailUrl;
            FlagProfiles = flagProfiles;
        }

        public string Name => _record.Name ?? String.Format(Strings.Menu_History_Unknown, _record.PlaceId);

        public string Detail => String.Format(
            Strings.Menu_History_Entry,
            HistoryViewModel.FormatTime(_record.TotalSeconds),
            _record.Sessions,
            _record.LastPlayedUtc.ToLocalTime().ToString("g", Locale.CurrentCulture));

        public string? ThumbnailUrl { get; }

        /// <summary>By name, with an empty one for the usual flags</summary>
        public IReadOnlyDictionary<string, string> FlagProfiles { get; }

        public Visibility FlagProfilesVisibility => FlagProfiles.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        public string FlagProfile
        {
            get => App.Settings.Prop.GameFlagProfiles.TryGetValue(_record.PlaceId, out string? name) && FlagProfiles.ContainsKey(name) ? name : "";
            set
            {
                if (String.IsNullOrEmpty(value))
                    App.Settings.Prop.GameFlagProfiles.Remove(_record.PlaceId);
                else
                    App.Settings.Prop.GameFlagProfiles[_record.PlaceId] = value;
            }
        }

        public ICommand ShortcutCommand => new AsyncRelayCommand(async () =>
        {
            try
            {
                string name = await GameShortcutCreator.Create(_record.PlaceId, _record.UniverseId, _record.Name);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_History_Shortcut_Created, name), MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("HistoryGame::Shortcut", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_History_Shortcut_Failed, ex.Message), MessageBoxImage.Error);
            }
        });

        public ICommand PlayCommand => new RelayCommand(() => Process.Start(Paths.Process, $"-player \"roblox://experiences/start?placeId={_record.PlaceId}\""));
    }

    public class HistoryViewModel : NotifyPropertyChangedViewModel
    {
        // limit of ids per request on Roblox's side
        private const int MaxGames = 50;

        public List<HistoryGame> Games { get; private set; } = new();

        public string Summary { get; private set; } = "";

        public Visibility ClearVisibility => Games.Any() ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ClearCommand => new AsyncRelayCommand(Clear);

        public bool SavePlayHistory
        {
            get => App.Settings.Prop.SavePlayHistory;
            set => App.Settings.Prop.SavePlayHistory = value;
        }

        public static string FormatTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(seconds);
            return time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{time.Minutes} min";
        }

        public async Task Load()
        {
            const string LOG_IDENT = "HistoryViewModel::Load";

            List<GameRecord> records = new();

            try
            {
                PlayHistoryRecorder.Use(x => records = x.Load());
                Show(records);

                var missing = records.OrderByDescending(x => x.LastPlayedUtc).Take(MaxGames).Select(x => x.UniverseId).Where(x => UniverseDetails.LoadFromCache(x) is null).ToList();

                if (missing.Count == 0)
                    return;

                await UniverseDetails.FetchBulk(String.Join(',', missing));

                PlayHistoryRecorder.Use(store =>
                {
                    foreach (long id in missing)
                    {
                        if (UniverseDetails.LoadFromCache(id) is UniverseDetails details)
                            store.SetDetails(id, details.Data.Name, details.Data.RootPlaceId);
                    }

                    records = store.Load();
                });

                Show(records);
            }
            catch (Exception ex)
            {
                // without internet the saved names are still there
                App.Logger.WriteLine(LOG_IDENT, "Failed to load everything");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void Show(List<GameRecord> records)
        {
            var profiles = new Dictionary<string, string> { [""] = Strings.Menu_History_Flags_Usual };

            foreach (string name in new FlagProfileStore(Paths.FlagProfiles).List())
                profiles[name] = name;

            Games = records
                .OrderByDescending(x => x.LastPlayedUtc)
                .Take(MaxGames)
                .Select(x => new HistoryGame(x, UniverseDetails.LoadFromCache(x.UniverseId)?.Thumbnail.ImageUrl, profiles))
                .ToList();

            Summary = records.Count == 0
                ? Strings.Menu_History_Empty
                : String.Format(Strings.Menu_History_Total, FormatTime(records.Sum(x => x.TotalSeconds)), records.Count);

            OnPropertyChanged(nameof(Games));
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(ClearVisibility));
        }

        private async Task Clear()
        {
            if (Frontend.ShowMessageBox(Strings.Menu_History_Clear_Confirm, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            try
            {
                PlayHistoryRecorder.Use(x => x.Clear());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Frontend.ShowMessageBox(ex.Message, MessageBoxImage.Error);
            }

            await Load();
        }
    }
}
