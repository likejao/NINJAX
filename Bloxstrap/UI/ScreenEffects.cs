using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

using Bloxstrap.Core;
using Bloxstrap.UI.Elements.Overlay;

namespace Bloxstrap.UI
{
    /// <summary>
    /// Crosshair, clock and screen colors. All of it goes away as soon as another window gets the focus.
    /// Has to be used from the interface's thread.
    /// </summary>
    internal sealed class ScreenEffects : IDisposable
    {
        private const string LOG_IDENT = "ScreenEffects";

        [DllImport("Magnification.dll")]
        private static extern bool MagInitialize();

        [DllImport("Magnification.dll")]
        private static extern bool MagUninitialize();

        [DllImport("Magnification.dll")]
        private static extern bool MagSetFullscreenColorEffect([In] float[] matrix);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

        private readonly int _processId;
        private readonly Func<DateTime?> _getJoinTime;
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        private readonly TextBlock _clockText = new() { Foreground = Brushes.White, FontWeight = FontWeights.Medium };

        private OverlayWindow? _crosshair;
        private OverlayWindow? _clock;
        private float[]? _colors;
        private bool _colorsActive;
        private bool _colorsFailed;
        private bool _showSession;

        public ScreenEffects(int processId, Func<DateTime?> getJoinTime)
        {
            _processId = processId;
            _getJoinTime = getJoinTime;
            _timer.Tick += (_, _) => SafeUpdate();
        }

        public void Configure(Settings settings)
        {
            CloseWindows();

            if (settings.Crosshair.Enabled)
                _crosshair = new(new CrosshairView { Config = settings.Crosshair }, null);

            if (settings.Clock.Enabled)
            {
                _clockText.FontSize = Math.Clamp(settings.Clock.Size, 8, 72);

                _clock = new(new Border
                {
                    Child = _clockText,
                    Padding = new Thickness(10, 4, 10, 4),
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0))
                }, settings.Clock.Corner);
            }

            _showSession = settings.Clock.ShowSession;

            bool neutral = ScreenColors.IsNeutral(settings.ScreenSaturation, settings.ScreenContrast, settings.ScreenTemperature);
            _colors = neutral ? null : ScreenColors.Build(settings.ScreenSaturation, settings.ScreenContrast, settings.ScreenTemperature);

            // makes it get applied again with the new values
            SetColors(false);

            _timer.IsEnabled = _crosshair is not null || _clock is not null || _colors is not null;
            SafeUpdate();
        }

        /// <summary>
        /// The keyboard and everything else that is running along with the game shouldn't stop because of this
        /// </summary>
        private void SafeUpdate()
        {
            try
            {
                Update();
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                _timer.Stop();
                CloseWindows();
            }
        }

        private void Update()
        {
            IntPtr window = GetForegroundWindow();
            GetWindowThreadProcessId(window, out int processId);

            bool focused = processId == _processId;

            SetColors(focused);

            if (_clock is not null && focused)
                _clockText.Text = ClockText.Format(DateTime.Now, _showSession ? _getJoinTime() : null);

            foreach (var overlay in new[] { _crosshair, _clock })
            {
                if (focused)
                    overlay?.Follow(window);
                else if (overlay?.IsVisible == true)
                    overlay.Hide();
            }
        }

        /// <summary>
        /// Shows the colors for a moment, without needing the game
        /// </summary>
        public static async Task<bool> TestColors(float[] colors)
        {
            try
            {
                if (!MagInitialize() || !MagSetFullscreenColorEffect(colors))
                    return false;

                await Task.Delay(5000);

                return true;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return false;
            }
            finally
            {
                try { MagUninitialize(); } catch (Exception) { /* same reason as above */ }
            }
        }

        private void SetColors(bool active)
        {
            active &= _colors is not null && !_colorsFailed;

            if (active == _colorsActive)
                return;

            try
            {
                // Windows takes it off by itself once this is uninitialized, or if we get killed
                if (active)
                    _colorsFailed = !MagInitialize() || !MagSetFullscreenColorEffect(_colors!);
                else
                    MagUninitialize();
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                _colorsFailed = true;
            }

            if (active)
                App.Logger.WriteLine(LOG_IDENT, _colorsFailed ? "This Windows doesn't let the colors be changed" : "Changed the colors of the screen");

            _colorsActive = active && !_colorsFailed;
        }

        private void CloseWindows()
        {
            _crosshair?.Close();
            _clock?.Close();
            _crosshair = _clock = null;

            // the same text can't be inside of two windows
            if (_clockText.Parent is Border border)
                border.Child = null;
        }

        public void Dispose()
        {
            _timer.Stop();
            SetColors(false);
            CloseWindows();
        }
    }
}
