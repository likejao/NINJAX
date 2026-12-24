using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

using Bloxstrap.Core;

namespace Bloxstrap.UI.Elements.Controls
{
    /// <summary>
    /// Color that can be typed or picked from Windows' own dialog. Only valid ones ever get to the binding.
    /// </summary>
    public class ColorBox : StackPanel
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(string), typeof(ColorBox),
            new FrameworkPropertyMetadata("#FFFFFF", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((ColorBox)d).ShowValue()));

        private readonly Border _swatch = new() { Width = 32, Height = 32, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
        private readonly Wpf.Ui.Controls.TextBox _text = new() { Width = 110, Margin = new Thickness(8, 0, 0, 0) };

        public ColorBox()
        {
            Orientation = Orientation.Horizontal;

            _swatch.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorSecondaryBrush");
            _swatch.MouseLeftButtonUp += (_, _) => Pick();
            _text.LostKeyboardFocus += (_, _) => Accept();
            _text.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) Accept(); };

            Children.Add(_swatch);
            Children.Add(_text);
            ShowValue();
        }

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        private void ShowValue()
        {
            _text.Text = Value;

            if (Rgb.TryParse(Value, out var color))
                _swatch.Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        }

        private void Accept()
        {
            if (Rgb.TryParse(_text.Text, out var color))
                SetCurrentValue(ValueProperty, color.ToString());

            ShowValue();
        }

        private void Pick()
        {
            Rgb.TryParse(Value, out var current);

            using var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(current.R, current.G, current.B) };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                SetCurrentValue(ValueProperty, new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B).ToString());
        }
    }
}
