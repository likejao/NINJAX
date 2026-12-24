using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// The settings window and the watcher are different processes, so every access goes through the same lock
    /// </summary>
    internal static class PlayHistoryRecorder
    {
        private static PlayHistory Store => new(Path.Combine(Paths.Base, "PlayHistory.json"), Paths.Backups);

        public static void Record(ActivityData activity, DateTime end)
        {
            if (!App.Settings.Prop.SavePlayHistory)
                return;

            try
            {
                Use(x => x.Add(activity.UniverseId, activity.PlaceId, activity.TimeJoined.ToUniversalTime(), end.ToUniversalTime(), activity.RootActivity is not null));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("PlayHistoryRecorder::Record", "Failed to save the session");
                App.Logger.WriteException("PlayHistoryRecorder::Record", ex);
            }
        }

        public static void Use(Action<PlayHistory> action)
        {
            using var ipl = new InterProcessLock("PlayHistory", TimeSpan.FromSeconds(3));

            if (!ipl.IsAcquired)
                throw new IOException("The play history is in use");

            action(Store);
        }
    }
}
