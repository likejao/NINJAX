using System.Windows;
using System.Windows.Media;

using Bloxstrap.Core;

namespace Bloxstrap.UI.Elements.Overlay
{
    /// <summary>
    /// Draws the crosshair in real pixels, whatever the scale set in Windows is. Also used for the preview.
    /// </summary>
    public class CrosshairView : FrameworkElement
    {
        private const int OutlineWidth = 1;

        public static readonly DependencyProperty ConfigProperty = DependencyProperty.Register(
            nameof(Config), typeof(CrosshairConfig), typeof(CrosshairView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public CrosshairConfig? Config
        {
            get => (CrosshairConfig?)GetValue(ConfigProperty);
            set => SetValue(ConfigProperty, value);
        }

        private int Side => Config is null ? 0 : CrosshairGeometry.GetSide(Config) + 2 * OutlineWidth;

        protected override Size MeasureOverride(Size availableSize)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Size(Side / dpi.DpiScaleX, Side / dpi.DpiScaleY);
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            if (Config is null)
                return;

            var dpi = VisualTreeHelper.GetDpi(this);
            var color = Rgb.TryParse(Config.Color, out var rgb) ? Color.FromRgb(rgb.R, rgb.G, rgb.B) : Colors.White;

            context.PushTransform(new ScaleTransform(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY));
            context.PushTransform(new TranslateTransform(OutlineWidth, OutlineWidth));
            context.PushOpacity(Math.Clamp(Config.Opacity, 5, 100) / 100.0);

            // the outlines go first, so that none of them covers another part
            if (Config.Outline)
                Draw(context, Brushes.Black, OutlineWidth);

            Draw(context, new SolidColorBrush(color), 0);
        }

        private void Draw(DrawingContext context, Brush brush, int extra)
        {
            foreach (var bar in CrosshairGeometry.GetBars(Config!))
                context.DrawRectangle(brush, null, new Rect(bar.X - extra, bar.Y - extra, bar.Width + 2 * extra, bar.Height + 2 * extra));

            double diameter = CrosshairGeometry.GetRingDiameter(Config!);

            if (diameter == 0)
                return;

            double thickness = Math.Min(Config!.Thickness, diameter / 2);
            double radius = (diameter - thickness) / 2;

            context.DrawEllipse(null, new Pen(brush, thickness + 2 * extra), new Point(diameter / 2, diameter / 2), radius, radius);
        }
    }
}
