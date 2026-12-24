using System.Runtime.InteropServices;
using System.Windows.Input;

namespace Bloxstrap.Utility
{
    public static class KeyNames
    {
        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyW(uint code, uint type);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetKeyNameTextW(int data, StringBuilder text, int size);

        /// <summary>
        /// The name of a key on the user's own keyboard layout
        /// </summary>
        public static string Get(int key)
        {
            switch (key)
            {
                case 0: return Strings.Menu_Keyboard_None;
                case 1: return Strings.Menu_Keyboard_Mouse_Left;
                case 2: return Strings.Menu_Keyboard_Mouse_Right;
                case 4: return Strings.Menu_Keyboard_Mouse_Middle;
                case 5 or 6: return String.Format(Strings.Menu_Keyboard_Mouse_Side, key - 1);
            }

            // letters, numbers and symbols. the high bit marks a dead key, such as the acute accent
            uint character = MapVirtualKeyW((uint)key, 2) & 0x7FFFFFFF;

            if (character > ' ' && key < 0x60 || key >= 0xBA && character > ' ')
                return Char.ToUpperInvariant((char)character).ToString();

            uint scanCode = MapVirtualKeyW((uint)key, 4);
            var name = new StringBuilder(64);

            if (scanCode != 0 && GetKeyNameTextW((int)((scanCode & 0xFF) << 16 | ((scanCode & 0xFF00) != 0 ? 1u << 24 : 0)), name, name.Capacity) > 0)
                return name.ToString();

            return KeyInterop.KeyFromVirtualKey(key).ToString();
        }
    }
}
