using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Bloxstrap.UI.Utility
{
    internal static class ComboBoxWheel
    {
        /// <summary>
        /// By default, scrolling a page right after choosing something in a closed list changes what was chosen
        /// </summary>
        public static void Fix() => EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnWheel));

        private static void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is not ComboBox { IsDropDownOpen: false } box)
                return;

            e.Handled = true;

            // so that the page still scrolls
            if (VisualTreeHelper.GetParent(box) is UIElement parent)
                parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = box });
        }
    }
}
