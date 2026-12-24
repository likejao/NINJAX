using System.Runtime.InteropServices;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// A window of any program, including the ones that aren't being shown
    /// </summary>
    internal sealed class TopLevelWindow
    {
        public const string AutoHotkeyClass = "AutoHotkey";

        // made by Windows for the use of text boxes, closing them doesn't close the program
        private static readonly string[] HelperClasses = { "IME", "MSCTFIME UI" };

        private delegate bool EnumProc(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(IntPtr window, StringBuilder name, int length);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int InternalGetWindowText(IntPtr window, StringBuilder text, int length);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint command);

        [DllImport("user32.dll")]
        private static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        private readonly IntPtr _handle;

        private TopLevelWindow(IntPtr handle)
        {
            const uint GW_OWNER = 4;

            _handle = handle;

            GetWindowThreadProcessId(handle, out int processId);
            ProcessId = processId;

            var text = new StringBuilder(1024);
            GetClassNameW(handle, text, text.Capacity);
            Class = text.ToString();

            IsVisible = IsWindowVisible(handle);
            CanClose = GetWindow(handle, GW_OWNER) == IntPtr.Zero && !HelperClasses.Contains(Class);
        }

        public int ProcessId { get; }

        public string Class { get; }

        public bool IsVisible { get; }

        public bool CanClose { get; }

        public string Title
        {
            get
            {
                // doesn't ask the program itself, which could be frozen
                var text = new StringBuilder(1024);
                InternalGetWindowText(_handle, text, text.Capacity);
                return text.ToString();
            }
        }

        public static List<TopLevelWindow> GetAll()
        {
            var windows = new List<TopLevelWindow>();

            EnumWindows((window, _) =>
            {
                windows.Add(new(window));
                return true;
            }, IntPtr.Zero);

            return windows;
        }

        /// <summary>The same as clicking on the X</summary>
        public void Close()
        {
            const uint WM_CLOSE = 0x10;
            PostMessageW(_handle, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
