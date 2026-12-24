using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using Wpf.Ui.Common;

namespace Bloxstrap.UI.Elements.Controls
{
    /// <summary>
    /// The big buttons of the launch menu. BorderBrush is the color that sweeps over it with the mouse on top.
    /// </summary>
    public class MenuButton : Button
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(SymbolRegular), typeof(MenuButton));

        public static readonly DependencyProperty IconFilledProperty = DependencyProperty.Register(nameof(IconFilled), typeof(bool), typeof(MenuButton));

        public bool IconFilled
        {
            get => (bool)GetValue(IconFilledProperty);
            set => SetValue(IconFilledProperty, value);
        }

        public SymbolRegular Icon
        {
            get => (SymbolRegular)GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);

            // rounded corners for what moves inside of it too
            Clip = new RectangleGeometry(new Rect(sizeInfo.NewSize), 6, 6);
        }
    }
}
