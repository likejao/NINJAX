using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bloxstrap.UI.Elements.Controls
{
    /// <summary>
    /// The logo with the ends of its headband moving in the wind.
    /// They're drawn in thin slices, and each one goes up and down a little after the one before it, like in a flag.
    /// </summary>
    public class WavingNinja : FrameworkElement
    {
        /// <summary>How strong the wind is</summary>
        public static readonly DependencyProperty WindProperty = DependencyProperty.Register(nameof(Wind), typeof(double), typeof(WavingNinja), new PropertyMetadata(1.0));

        public double Wind
        {
            get => (double)GetValue(WindProperty);
            set => SetValue(WindProperty, value);
        }

        // in pixels of the picture. The knot is where the headband ends start from.
        private const int Knot = 406;
        private const int SliceWidth = 6;
        private const int Overlap = 8; // more than a pixel on the screen, or what's behind would show up in between them

        private const double Reach = 9; // how far the tip goes, up and down
        private const double Waves = 3.4; // radians from the knot to the tip
        private const double Speed = 4.2; // radians per second

        private readonly BitmapSource _picture;
        private readonly BitmapSource _head;
        private readonly List<(int X, BitmapSource Picture)> _slices = new();

        private bool _isWaving;
        private TimeSpan _lastFrame;
        private double _phase;
        private double _time;

        public WavingNinja()
        {
            _picture = new BitmapImage(new Uri("pack://application:,,,/Resources/Menu/Ninja.png"));
            _head = new CroppedBitmap(_picture, new Int32Rect(0, 0, Knot + Overlap, _picture.PixelHeight));

            for (int x = Knot; x < _picture.PixelWidth; x += SliceWidth)
                _slices.Add((x, new CroppedBitmap(_picture, new Int32Rect(x, 0, Math.Min(SliceWidth + Overlap, _picture.PixelWidth - x), _picture.PixelHeight))));

            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

            // the picture is always the same way around, even in languages that go from right to left
            FlowDirection = FlowDirection.LeftToRight;

            IsVisibleChanged += (_, _) => UpdateWaving();
            Unloaded += (_, _) => UpdateWaving();
        }

        /// <summary>Whether it's allowed to move</summary>
        public bool CanWave { get; private set; }

        public void SetCanWave(bool value)
        {
            CanWave = value;
            UpdateWaving();
        }

        private void UpdateWaving()
        {
            bool shouldWave = CanWave && IsVisible;

            if (shouldWave == _isWaving)
                return;

            _isWaving = shouldWave;
            _lastFrame = TimeSpan.Zero;

            if (shouldWave)
                CompositionTarget.Rendering += OnFrame;
            else
                CompositionTarget.Rendering -= OnFrame;
        }

        private void OnFrame(object? sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;

            // it's called more than once for the same frame sometimes
            if (now == _lastFrame)
                return;

            double elapsed = _lastFrame == TimeSpan.Zero ? 0 : Math.Min((now - _lastFrame).TotalSeconds, 0.1);

            _lastFrame = now;
            _time += elapsed;
            _phase += elapsed * Speed * (0.6 + 0.4 * Wind);

            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            double scale = RenderSize.Width / _picture.PixelWidth;
            double height = _picture.PixelHeight * scale;

            context.DrawImage(_head, new Rect(0, 0, _head.PixelWidth * scale, height));

            // never the same strength for long
            double strength = Reach * Wind * (0.75 + 0.25 * Math.Sin(_time * 1.1));

            foreach (var (x, picture) in _slices)
            {
                double distance = (double)(x - Knot) / (_picture.PixelWidth - Knot);
                double offset = Math.Sin(_phase - distance * Waves) * Math.Pow(distance, 1.3) * strength;

                context.DrawImage(picture, new Rect(x * scale, offset * scale, picture.PixelWidth * scale, height));
            }
        }
    }
}
