using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Cuts a picture of a window in two, and lets both halves slide apart
    /// </summary>
    internal static class WindowCut
    {
        private const string LOG_IDENT = "WindowCut";

        // room for the halves to go to
        private const double Space = 110;

        private static readonly Duration FlashTime = TimeSpan.FromMilliseconds(130);
        private static readonly Duration SlideTime = TimeSpan.FromMilliseconds(460);

        /// <summary>
        /// Has its own thread, so that the launch doesn't have to wait for it, nor does it stutter because of the launch.
        /// Comes back once it's safe to close the window.
        /// </summary>
        /// <param name="scene">Everything in the window, starting from its corner</param>
        /// <param name="top">Where the cut is at the top of the window</param>
        /// <param name="bottom">Where the cut is at the bottom of the window</param>
        public static void Play(Window window, FrameworkElement scene, double top, double bottom, bool softwareRender)
        {
            try
            {
                var dpi = VisualTreeHelper.GetDpi(scene);
                var size = scene.RenderSize;

                var picture = new RenderTargetBitmap(
                    (int)Math.Ceiling(size.Width * dpi.DpiScaleX), (int)Math.Ceiling(size.Height * dpi.DpiScaleY),
                    dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);

                picture.Render(scene);
                picture.Freeze();

                var corner = new Point(window.Left + (window.ActualWidth - size.Width) / 2, window.Top + (window.ActualHeight - size.Height) / 2);
                var shown = new ManualResetEventSlim();

                var thread = new Thread(() => Run(picture, corner, size, top, bottom, softwareRender, shown)) { IsBackground = true, Name = "Window cut" };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();

                shown.Wait(TimeSpan.FromMilliseconds(500));
            }
            catch (Exception ex)
            {
                // it's only for show
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static void Run(BitmapSource picture, Point corner, Size size, double top, double bottom, bool softwareRender, ManualResetEventSlim shown)
        {
            try
            {
                var dispatcher = Dispatcher.CurrentDispatcher;

                dispatcher.UnhandledException += (_, e) =>
                {
                    App.Logger.WriteException(LOG_IDENT, e.Exception);
                    e.Handled = true;
                    dispatcher.InvokeShutdown();
                };

                var left = CreateHalf(picture, size, new(0, 0), new(top, 0), new(bottom, size.Height), new(0, size.Height));
                var right = CreateHalf(picture, size, new(top, 0), new(size.Width, 0), new(size.Width, size.Height), new(bottom, size.Height));

                var flash = new Line
                {
                    X1 = Space + top, Y1 = Space, X2 = Space + bottom, Y2 = Space + size.Height,
                    Stroke = Brushes.White,
                    StrokeThickness = 3
                };

                var window = new Window
                {
                    // the ones from the app belong to the other thread
                    Style = null,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = null,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Topmost = true,
                    IsHitTestVisible = false,
                    Left = corner.X - Space,
                    Top = corner.Y - Space,
                    Width = size.Width + Space * 2,
                    Height = size.Height + Space * 2,
                    Content = new Canvas { Children = { left, right, flash } }
                };

                window.SourceInitialized += (_, _) =>
                {
                    if (softwareRender && PresentationSource.FromVisual(window) is HwndSource source)
                        source.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
                };

                window.ContentRendered += (_, _) =>
                {
                    shown.Set();

                    flash.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0, FlashTime));

                    // along the cut, and a little away from it
                    double slant = (top - bottom) / size.Height;

                    Slide(left, new(-24 - 80 * slant, 80), null);
                    Slide(right, new(24 + 80 * slant, -80), () =>
                    {
                        window.Close();
                        dispatcher.InvokeShutdown();
                    });
                };

                window.Show();
                Dispatcher.Run();
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
            finally
            {
                shown.Set();
            }
        }

        private static Image CreateHalf(BitmapSource picture, Size size, params Point[] outline)
        {
            var half = new Image
            {
                Source = picture,
                Width = size.Width,
                Height = size.Height,
                Stretch = Stretch.Fill,
                Clip = new PathGeometry(new[] { new PathFigure(outline[0], outline.Skip(1).Select(x => new LineSegment(x, false)), true) }),
                RenderTransform = new TranslateTransform()
            };

            Canvas.SetLeft(half, Space);
            Canvas.SetTop(half, Space);

            return half;
        }

        private static void Slide(Image half, Vector distance, Action? done)
        {
            var start = FlashTime.TimeSpan / 2;
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseIn };

            DoubleAnimation To(double value) => new(value, SlideTime) { BeginTime = start, EasingFunction = ease };

            // still solid for as long as it's getting going
            var fade = new DoubleAnimation(0, SlideTime - start) { BeginTime = start * 2, EasingFunction = ease };

            if (done is not null)
                fade.Completed += (_, _) => done();

            half.RenderTransform.BeginAnimation(TranslateTransform.XProperty, To(distance.X));
            half.RenderTransform.BeginAnimation(TranslateTransform.YProperty, To(distance.Y));
            half.BeginAnimation(UIElement.OpacityProperty, fade);
        }
    }
}
