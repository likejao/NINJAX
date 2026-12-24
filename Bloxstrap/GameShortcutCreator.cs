using System.Windows.Media.Imaging;

using Bloxstrap.Core;
using Bloxstrap.Models.APIs.Roblox;

namespace Bloxstrap
{
    /// <summary>
    /// Puts a shortcut on the desktop that opens a game directly, with the game's own icon
    /// </summary>
    internal static class GameShortcutCreator
    {
        private const string LOG_IDENT = "GameShortcutCreator";

        private static readonly int[] SmallSizes = { 16, 24, 32, 48 };

        /// <returns>The name that the shortcut ended up with</returns>
        public static async Task<string> Create(long placeId, long universeId, string? gameName)
        {
            string name = GameShortcut.GetFileName(gameName, placeId);
            string icon = Paths.Application;

            try
            {
                icon = await DownloadIcon(placeId, universeId);
            }
            catch (Exception ex)
            {
                // still works, just with our own icon
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            Shortcut.Write(Path.Combine(Paths.Desktop, name + ".lnk"), Paths.Application, $"-player \"roblox://experiences/start?placeId={placeId}\"", icon);

            App.Logger.WriteLine(LOG_IDENT, $"Created a shortcut to {placeId} with the icon {icon}");

            return name;
        }

        private static async Task<string> DownloadIcon(long placeId, long universeId)
        {
            var response = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>(
                $"https://thumbnails.roblox.com/v1/games/icons?universeIds={universeId}&returnPolicy=PlaceHolder&size=256x256&format=Png&isCircular=false");

            string url = response.Data.FirstOrDefault()?.ImageUrl ?? throw new InvalidHTTPResponseException("Roblox did not give an icon");
            byte[] data = await App.HttpClient.GetByteArrayAsync(url);

            var image = BitmapFrame.Create(new MemoryStream(data), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

            byte[] icon = IcoWriter.Write(
                SmallSizes.Select(x => (x, ImageFile.ToPixels(ImageFile.FitInSquare(image, x)))),
                ImageFile.ToPng(ImageFile.FitInSquare(image, 256)));

            string path = Path.Combine(Paths.GameIcons, $"{placeId}.ico");

            Directory.CreateDirectory(Paths.GameIcons);
            await File.WriteAllBytesAsync(path, icon);

            return path;
        }
    }
}
