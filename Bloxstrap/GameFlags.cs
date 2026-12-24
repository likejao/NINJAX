using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// Uses another flag profile when Roblox is opened straight into a certain game
    /// </summary>
    internal static class GameFlags
    {
        private const string LOG_IDENT = "GameFlags";

        private const string RelativePath = @"ClientSettings\ClientAppSettings.json";

        /// <summary>
        /// Has to run after the modifications were applied, since those put the usual flags there
        /// </summary>
        /// <param name="placeId">0 if it isn't known where Roblox is going</param>
        public static void Apply(string versionDirectory, long placeId)
        {
            try
            {
                string path = Path.Combine(versionDirectory, RelativePath);

                // a profile made for looks would undo the turbo mode without saying anything
                if (App.Settings.Prop.UseFastFlagManager && App.Settings.Prop.BeforeBoost is null
                    && App.Settings.Prop.GameFlagProfiles.TryGetValue(placeId, out string? profile))
                {
                    var flags = new FlagProfileStore(Paths.FlagProfiles).Load(profile);

                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    Filesystem.AssertReadOnly(path);
                    File.WriteAllText(path, JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true }));

                    App.Logger.WriteLine(LOG_IDENT, $"Using the profile '{profile}' for {placeId}");
                    return;
                }

                // leftover from another game. Roblox doesn't come with this file.
                bool hasUsualFlags = App.Settings.Prop.UseFastFlagManager && File.Exists(Path.Combine(Paths.Modifications, RelativePath));

                if (!hasUsualFlags && File.Exists(path))
                {
                    Filesystem.AssertReadOnly(path);
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Could not change the flags for this game");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
