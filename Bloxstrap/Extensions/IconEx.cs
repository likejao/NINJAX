using System.Drawing;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Media;

namespace Bloxstrap.Extensions
{
    public static class IconEx
    {
        public static Icon GetSized(this Icon icon, int width, int height) => new(icon, new Size(width, height));

        // the first frame is usually the smallest one, which looks blurry when it gets stretched
        private static BitmapFrame GetFrame(Stream stream, int minSize)
        {
            var frames = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames
                .OrderBy(x => x.PixelWidth)
                .ThenByDescending(x => x.Format.BitsPerPixel)
                .ToList();

            return frames.FirstOrDefault(x => x.PixelWidth >= minSize) ?? frames.First(x => x.PixelWidth == frames[^1].PixelWidth);
        }

        /// <param name="minSize">The biggest size available is used by default. Small places look better with one made for them.</param>
        public static ImageSource GetImageSource(this Icon icon, bool handleException = true, int minSize = Int32.MaxValue)
        {
            using MemoryStream stream = new();
            icon.Save(stream);
            stream.Seek(0, SeekOrigin.Begin);

            if (handleException)
            {
                try
                {
                    return GetFrame(stream, minSize);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException("IconEx::GetImageSource", ex);
                    Frontend.ShowMessageBox(string.Format(Strings.Dialog_IconLoadFailed, ex.Message));
                    return BootstrapperIcon.IconBloxstrap.GetIcon().GetImageSource(false);
                }
            }
            else
            {
                return GetFrame(stream, minSize);
            }
        }
    }
}
