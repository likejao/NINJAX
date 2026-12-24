using System.Windows.Media;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// Keeps the icons of the games on disk, so that the menu doesn't have to wait for them every time
    /// </summary>
    internal static class GameIconCache
    {
        private const int Size = 128;

        // games change their icons for events
        private static readonly TimeSpan MaximumAge = TimeSpan.FromDays(3);

        private static string GetPath(long universeId) => Path.Combine(Paths.GameIcons, $"{universeId}.png");

        public static bool IsFresh(long universeId) => DateTime.UtcNow - File.GetLastWriteTimeUtc(GetPath(universeId)) < MaximumAge;

        /// <returns>null if it hasn't been downloaded yet</returns>
        public static ImageSource? Load(long universeId)
        {
            try
            {
                string path = GetPath(universeId);
                return File.Exists(path) ? ImageFile.Load(path, Size) : null;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException)
            {
                App.Logger.WriteException("GameIconCache::Load", ex);
                return null;
            }
        }

        public static async Task Download(long universeId, string url)
        {
            byte[] data = await App.HttpClient.GetByteArrayAsync(url);

            Directory.CreateDirectory(Paths.GameIcons);
            await File.WriteAllBytesAsync(GetPath(universeId), data);
        }
    }
}
