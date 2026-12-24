using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

using Bloxstrap.Core;

namespace Bloxstrap.UI.Elements.Overlay
{
    /// <summary>
    /// Window that sits on top of the game without ever getting its clicks or its focus.
    /// It's only as big as its content, since covering the whole screen would slow the game down.
    /// </summary>
    internal sealed class OverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x8000000;
        private const uint SWP_NOSIZE = 0x1;
        private const uint SWP_NOACTIVATE = 0x10;

        private static readonly IntPtr HWND_TOPMOST = new(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X, Y;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr window, int index, int value);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr window, ref POINT point);

        private IntPtr _handle;

        /// <param name="corner">null for the exact center</param>
        public OverlayWindow(FrameworkElement content, ScreenCorner? corner)
        {
            Corner = corner;
            Content = content;

            // Windows may not let a window be as small as this, so the content has to stick to the side that matters
            content.HorizontalAlignment = corner switch
            {
                null => HorizontalAlignment.Center,
                ScreenCorner.BottomLeft or ScreenCorner.TopLeft => HorizontalAlignment.Left,
                _ => HorizontalAlignment.Right
            };

            content.VerticalAlignment = corner switch
            {
                null => VerticalAlignment.Center,
                ScreenCorner.TopLeft or ScreenCorner.TopRight => VerticalAlignment.Top,
                _ => VerticalAlignment.Bottom
            };

            UseLayoutRounding = true;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
        }

        public ScreenCorner? Corner { get; }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            _handle = new WindowInteropHelper(this).Handle;
            SetWindowLong(_handle, GWL_EXSTYLE, GetWindowLong(_handle, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        /// <summary>
        /// Follows the game's window, which can be moved, resized or sent to another screen
        /// </summary>
        public void Follow(IntPtr gameWindow)
        {
            var origin = new POINT();

            if (!GetClientRect(gameWindow, out RECT client) || !ClientToScreen(gameWindow, ref origin))
                return;

            if (!IsVisible)
                Show();

            if (!GetWindowRect(_handle, out RECT own))
                return;

            int width = own.Right - own.Left, height = own.Bottom - own.Top;
            int margin = (int)Math.Round(12 * VisualTreeHelper.GetDpi(this).DpiScaleX);

            int x = (client.Right - width) / 2, y = (client.Bottom - height) / 2;

            if (Corner is ScreenCorner corner)
            {
                x = corner is ScreenCorner.BottomLeft or ScreenCorner.TopLeft ? margin : client.Right - width - margin;
                y = corner is ScreenCorner.TopLeft or ScreenCorner.TopRight ? margin : client.Bottom - height - margin;
            }

            SetWindowPos(_handle, HWND_TOPMOST, origin.X + x, origin.Y + y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }
}
