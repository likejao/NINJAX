using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Bloxstrap.Core;

namespace Bloxstrap.Utility
{
    internal static class ImageFile
    {
        /// <summary>
        /// Doesn't keep the file open, so the user can still delete or replace it
        /// </summary>
        /// <param name="maximumWidth">Bigger ones are scaled down as they're read, which saves a lot of memory</param>
        public static BitmapSource Load(string path, int maximumWidth = Int32.MaxValue)
        {
            byte[] data = File.ReadAllBytes(path);
            int width = BitmapFrame.Create(new MemoryStream(data), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;

            var image = new BitmapImage();
            image.BeginInit();
            image.StreamSource = new MemoryStream(data);
            image.CacheOption = BitmapCacheOption.OnLoad;

            if (width > maximumWidth)
                image.DecodePixelWidth = maximumWidth;

            image.EndInit();
            image.Freeze();

            int degrees = PhotoRotation.GetDegrees(data);
            return degrees == 0 ? image : Rotate(image, degrees);
        }

        private static BitmapSource Rotate(BitmapSource image, int degrees)
        {
            var (width, height) = degrees == 180 ? (image.PixelWidth, image.PixelHeight) : (image.PixelHeight, image.PixelWidth);

            var result = Draw(width, height, context =>
            {
                context.PushTransform(new RotateTransform(degrees, width / 2.0, height / 2.0));
                context.DrawImage(image, new Rect((width - image.PixelWidth) / 2.0, (height - image.PixelHeight) / 2.0, image.PixelWidth, image.PixelHeight));
            });

            result.Freeze();
            return result;
        }

        private static RenderTargetBitmap Draw(int width, int height, Action<DrawingContext> draw)
        {
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);

            using (var context = visual.RenderOpen())
                draw(context);

            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);

            return target;
        }

        /// <summary>
        /// Centers the image in a transparent square
        /// </summary>
        public static RenderTargetBitmap FitInSquare(BitmapSource image, int size)
        {
            double scale = Math.Min((double)size / image.PixelWidth, (double)size / image.PixelHeight);
            double width = image.PixelWidth * scale;
            double height = image.PixelHeight * scale;

            return Draw(size, size, context => context.DrawImage(image, new Rect((size - width) / 2, (size - height) / 2, width, height)));
        }

        /// <summary>
        /// A square with the image in the middle and black around it, for what doesn't have transparency
        /// </summary>
        public static byte[] ToJpegOnBlack(BitmapSource image, int size)
        {
            var square = new Rect(0, 0, size, size);

            var result = Draw(size, size, context =>
            {
                context.DrawRectangle(Brushes.Black, null, square);
                context.DrawImage(FitInSquare(image, size), square);
            });

            var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
            encoder.Frames.Add(BitmapFrame.Create(result));

            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }

        public static byte[] ToPng(BitmapSource image)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));

            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }

        /// <returns>Straight BGRA, from top to bottom</returns>
        public static byte[] ToPixels(BitmapSource image)
        {
            var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            byte[] pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
            converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);

            return pixels;
        }
    }
}
