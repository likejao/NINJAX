using Bloxstrap.Core;
using Bloxstrap.Models.APIs.Roblox;

namespace Bloxstrap
{
    /// <summary>
    /// The menu, the launcher and the watcher are different processes, so every access goes through the same lock.
    /// Whoever has a code can get into the server, so they're never logged.
    /// </summary>
    internal static class PrivateServerRecorder
    {
        private const string LOG_IDENT = "PrivateServerRecorder";

        public const string FileName = "PrivateServers.json";

        public static void Use(Action<PrivateServers> action)
        {
            using var ipl = new InterProcessLock("PrivateServers", TimeSpan.FromSeconds(3));

            if (!ipl.IsAcquired)
                throw new IOException("The list of private servers is in use");

            action(new(Path.Combine(Paths.Base, FileName), Paths.Backups));
        }

        /// <summary>
        /// Remembers the server if that's where Roblox is about to go, no matter if it was from the menu or from a link in the browser
        /// </summary>
        public static PrivateServer? RecordLaunch(string commandLine)
        {
            if (PrivateServerLink.Parse(commandLine) is not PrivateServerLink link)
                return null;

            PrivateServer? server = null;

            try
            {
                Use(x =>
                {
                    x.Joined(link, DateTime.UtcNow);
                    server = x.Load().Find(y => y.GetLink() == link);
                });

                App.Logger.WriteLine(LOG_IDENT, "Going to a private server");
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            return server;
        }

        public static PrivateServer? Find(string? key)
        {
            PrivateServer? server = null;

            try
            {
                if (!String.IsNullOrEmpty(key))
                    Use(x => server = x.Load().Find(y => y.GetLink().Key == key));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            return server;
        }

        /// <summary>
        /// Newer links don't say what the game is, so that's only known after getting in
        /// </summary>
        public static async Task RecordGame(string key, ActivityData activity)
        {
            string? name = null;

            try
            {
                if (UniverseDetails.LoadFromCache(activity.UniverseId) is null)
                    await UniverseDetails.FetchSingle(activity.UniverseId);

                name = UniverseDetails.LoadFromCache(activity.UniverseId)?.Data.Name;
            }
            catch (Exception ex)
            {
                // the menu gets it later
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            try
            {
                Use(x => x.SetGame(key, activity.PlaceId, activity.UniverseId, name, activity.JobId));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public static async Task<long> FetchUniverseId(long placeId)
            => (await Http.GetJson<UniverseIdResponse>($"https://apis.roblox.com/universes/v1/places/{placeId}/universe")).UniverseId;
    }
}
