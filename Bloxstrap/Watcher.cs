using System.Windows;

using Bloxstrap.AppData;
using Bloxstrap.Integrations;
using Bloxstrap.Models;
using Bloxstrap.UI;

namespace Bloxstrap
{
    public class Watcher : IDisposable
    {
        // Roblox may be opened again while the previous one is still finishing up
        private readonly InterProcessLock _lock = new("Watcher", TimeSpan.FromSeconds(10));

        private readonly WatcherData? _watcherData;
        
        private readonly NotifyIconWrapper? _notifyIcon;

        private DateTime _settingsLastWrite;

        private KeyboardEngine? _keyboard;
        private string _keyboardJson = "";

        private ScreenEffects? _screen;
        private string _screenJson = "";

        private string? _gameName;

        private readonly CompanionAppCloser _companionApps;
        private readonly Core.CompanionSchedule _companionSchedule = new();

        // only for knowing when to open an app, for whoever turned activity tracking off
        private ActivityWatcher? _gameDetector;

        // the link that Roblox was opened with only has to do with the first game
        private static readonly TimeSpan LinkTime = TimeSpan.FromMinutes(3);
        private readonly Stopwatch _sinceStart = Stopwatch.StartNew();

        public readonly ActivityWatcher? ActivityWatcher;

        public readonly DiscordRichPresence? RichPresence;

        /// <summary>False when another one is already looking after Roblox</summary>
        public bool IsActive => _lock.IsAcquired && _watcherData is not null;

        /// <summary>What was still waiting for its moment to open</summary>
        public IReadOnlyList<Core.CompanionAppMoment> PendingApps => _companionSchedule.Pending;

        public Watcher()
        {
            const string LOG_IDENT = "Watcher";

            _companionApps = new(Array.Empty<int>());

            if (!_lock.IsAcquired)
            {
                App.Logger.WriteLine(LOG_IDENT, "Watcher instance already exists");
                return;
            }

            string? watcherDataArg = App.LaunchSettings.WatcherFlag.Data;

            if (String.IsNullOrEmpty(watcherDataArg))
            {
#if DEBUG
                string path = new RobloxPlayerData().ExecutablePath;
                if (!File.Exists(path))
                    throw new ApplicationException("Roblox player is not been installed");

                using var gameClientProcess = Process.Start(path);

                _watcherData = new() { ProcessId = gameClientProcess.Id };
#else
                throw new Exception("Watcher data not specified");
#endif
            }
            else
            {
                _watcherData = JsonSerializer.Deserialize<WatcherData>(Encoding.UTF8.GetString(Convert.FromBase64String(watcherDataArg)));
            }

            if (_watcherData is null)
                throw new Exception("Watcher data is invalid");

            if (_watcherData.AutoclosePids is not null)
                _companionApps = new(_watcherData.AutoclosePids, _watcherData.AutocloseSince);

            if (_watcherData.PendingApps is not null)
                _companionSchedule = new(_watcherData.PendingApps);

            if (App.Settings.Prop.EnableActivityTracking)
            {
                ActivityWatcher = new(_watcherData.LogFile);

                if (App.Settings.Prop.UseDisableAppPatch)
                {
                    ActivityWatcher.OnAppClose += delegate
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Received desktop app exit, closing Roblox");
                        using var process = Process.GetProcessById(_watcherData.ProcessId);
                        process.CloseMainWindow();
                    };
                }

                ActivityWatcher.OnGameJoin += (_, _) =>
                {
                    UpdatePrivateServer(ActivityWatcher.Data);
                    _ = UpdateGameName(ActivityWatcher.Data);
                };

                ActivityWatcher.OnGameLeave += delegate
                {
                    var activity = ActivityWatcher.History[0];
                    PlayHistoryRecorder.Record(activity, activity.TimeLeft ?? DateTime.Now);
                    _ = RejoinIfNeeded(activity);
                };

                if (App.Settings.Prop.UseDiscordRichPresence)
                    RichPresence = new(ActivityWatcher);
            }

            _notifyIcon = new(this);
        }

        public void KillRobloxProcess() => CloseProcess(_watcherData!.ProcessId, true);

        public void CloseProcess(int pid, bool force = false)
        {
            const string LOG_IDENT = "Watcher::CloseProcess";

            try
            {
                using var process = Process.GetProcessById(pid);

                App.Logger.WriteLine(LOG_IDENT, $"Killing process '{process.ProcessName}' (pid={pid}, force={force})");

                if (process.HasExited)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"PID {pid} has already exited");
                    return;
                }

                if (force)
                    process.Kill();
                else
                    process.CloseMainWindow();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"PID {pid} could not be closed");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        /// <summary>
        /// Follows the settings file, so that saving changes takes effect with the game still open
        /// </summary>
        private void FollowSettings()
        {
            const string LOG_IDENT = "Watcher::FollowSettings";

            try
            {
                DateTime lastWrite = File.GetLastWriteTimeUtc(App.Settings.FileLocation);

                if (lastWrite == _settingsLastWrite)
                    return;

                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(App.Settings.FileLocation));

                if (settings is null)
                    return;

                _settingsLastWrite = lastWrite;
                App.Settings.Prop = settings;

                UpdateKeyboard(settings.Keyboard);
                UpdateScreen(settings);
            }
            catch (Exception ex)
            {
                // it may be getting saved right now, the next try is one second away
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void OpenCompanionApps()
        {
            if (_companionSchedule.Pending.Count == 0)
                return;

            bool waitsForGame = App.Settings.Prop.CustomIntegrations.Any(x => x.Enabled && x.OpenAt == Core.CompanionAppMoment.Game);

            if (waitsForGame && ActivityWatcher is null && _gameDetector is null)
            {
                _gameDetector = new(_watcherData!.LogFile);
                _gameDetector.Start();
            }

            bool inGame = (ActivityWatcher ?? _gameDetector)?.InGame == true;
            bool windowShown = _companionSchedule.Pending.Contains(Core.CompanionAppMoment.RobloxWindow)
                && TopLevelWindow.GetAll().Any(x => x.ProcessId == _watcherData!.ProcessId && x.IsVisible && x.CanClose);

            foreach (var moment in _companionSchedule.Take(windowShown, inGame))
                _companionApps.Add(CompanionAppRunner.OpenAll(moment));
        }

        private void UpdateKeyboard(Core.KeyboardConfig config)
        {
            string json = JsonSerializer.Serialize(config);

            if (json == _keyboardJson)
                return;

            _keyboardJson = json;
            _keyboard?.Dispose();
            _keyboard = null;

            if (config.Enabled)
                _keyboard = new(config, () => KeyboardEngine.IsProcessFocused(_watcherData!.ProcessId));
        }

        private void UpdateScreen(Settings settings)
        {
            string json = JsonSerializer.Serialize(new { settings.Crosshair, settings.Clock, settings.ScreenSaturation, settings.ScreenContrast, settings.ScreenTemperature });

            if (json == _screenJson)
                return;

            _screenJson = json;

            Application.Current.Dispatcher.Invoke(() =>
            {
                _screen ??= new(_watcherData!.ProcessId, () => ActivityWatcher?.InGame == true ? ActivityWatcher.Data.TimeJoined : null);
                _screen.Configure(settings);
            });
        }

        private void UpdatePrivateServer(ActivityData activity)
        {
            var history = ActivityWatcher!.History;

            // games with more than one place, such as the seas in Blox Fruits, keep everyone together when they go from one to another
            if (activity.IsTeleport)
            {
                activity.PrivateServer = history.FirstOrDefault()?.PrivateServer;
            }
            else if (history.Count == 0 && _sinceStart.Elapsed < LinkTime && PrivateServerRecorder.Find(_watcherData!.PrivateServer) is Core.PrivateServer server)
            {
                activity.PrivateServer = server.GetLink();
                _ = PrivateServerRecorder.RecordGame(activity.PrivateServer.Key, activity);
            }

            if (activity.PrivateServer is not null)
                activity.ServerType = ServerType.Private;
        }

        /// <returns>null outside of a game</returns>
        private string? GetGameName() => ActivityWatcher?.InGame == true ? _gameName : null;

        private async Task UpdateGameName(ActivityData activity)
        {
            const string LOG_IDENT = "Watcher::UpdateGameName";

            _gameName = null;

            if (App.Settings.Prop.GameWindowTitle.Length == 0)
                return;

            try
            {
                if (UniverseDetails.LoadFromCache(activity.UniverseId) is null)
                    await UniverseDetails.FetchSingle(activity.UniverseId);

                _gameName = UniverseDetails.LoadFromCache(activity.UniverseId)?.Data.Name;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        /// <summary>
        /// Goes back to the same server after being disconnected for inactivity or by the connection
        /// </summary>
        private async Task RejoinIfNeeded(ActivityData activity)
        {
            const string LOG_IDENT = "Watcher::RejoinIfNeeded";

            var time = (activity.TimeLeft ?? DateTime.Now) - activity.TimeJoined;

            if (!App.Settings.Prop.AutoRejoin || !Core.RejoinPolicy.ShouldRejoin(ActivityWatcher!.DisconnectReason, time))
                return;

            if (Core.RejoinPolicy.GetUri(activity.PlaceId, activity.JobId, activity.ServerType == ServerType.Private, activity.PrivateServer) is not string uri)
            {
                App.Logger.WriteLine(LOG_IDENT, "There's no way back to a private server without its link");
                return;
            }

            // the server still thinks that the player is there right after the disconnection
            await Task.Delay(3000);

            // the user may have closed it by themselves, or already gone somewhere else
            if (!Utilities.IsProcessRunning(_watcherData!.ProcessId) || ActivityWatcher.InGame || ActivityWatcher.Data.PlaceId != 0)
                return;

            App.Logger.WriteLine(LOG_IDENT, $"Going back to {activity}");

            KillRobloxProcess();

            // they're going to be opened again, and that would be skipped if they were still there
            _companionApps.Close();

            Process.Start(Paths.Process, $"-player \"{uri}\"");
        }

        public async Task Run()
        {
            if (!_lock.IsAcquired || _watcherData is null)
                return;

            ActivityWatcher?.Start();

            PowerPlanSwitcher.Begin();

            var sessionTweaks = new SessionTweaks(_watcherData.ProcessId, GetGameName);
            sessionTweaks.Begin();

            DateTime closedAt;
            bool trimmed = false;

            try
            {
                while (Utilities.IsProcessRunning(_watcherData.ProcessId))
                {
                    FollowSettings();
                    sessionTweaks.Tick();
                    OpenCompanionApps();
                    _companionApps.Tick();

                    // most of the memory is only needed to open, and the game can use it better
                    if (!trimmed && _sinceStart.Elapsed > TimeSpan.FromSeconds(15))
                    {
                        PerformanceTweaks.TrimOwnMemory();
                        trimmed = true;
                    }

                    await Task.Delay(1000);
                }
            }
            finally
            {
                closedAt = DateTime.Now;
                _keyboard?.Dispose();
                Application.Current.Dispatcher.Invoke(() => _screen?.Dispose());
                sessionTweaks.End();
                PowerPlanSwitcher.Restore();
            }

            if (ActivityWatcher is not null)
            {
                // let it read the last lines of the log
                await Task.Delay(1500);

                // closing the window in the middle of a game doesn't always log that the player left
                if (ActivityWatcher.InGame)
                    PlayHistoryRecorder.Record(ActivityWatcher.Data, closedAt);
            }

            _companionApps.Close();

            if (App.LaunchSettings.TestModeFlag.Active)
                Process.Start(Paths.Process, "-settings -testmode");
        }

        public void Dispose()
        {
            App.Logger.WriteLine("Watcher::Dispose", "Disposing Watcher");

            _notifyIcon?.Dispose();
            RichPresence?.Dispose();

            GC.SuppressFinalize(this);
        }
    }
}
