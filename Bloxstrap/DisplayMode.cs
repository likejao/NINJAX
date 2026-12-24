using System.Runtime.InteropServices;

namespace Bloxstrap
{
    /// <summary>
    /// Resolution of the main screen
    /// </summary>
    internal readonly record struct DisplayMode(int Width, int Height, int Frequency)
    {
        private const string LOG_IDENT = "DisplayMode";

        private const int ENUM_CURRENT_SETTINGS = -1;
        private const uint CDS_FULLSCREEN = 0x4;
        private const uint DM_PELSWIDTH = 0x80000;
        private const uint DM_PELSHEIGHT = 0x100000;
        private const uint DM_DISPLAYFREQUENCY = 0x400000;

        // smaller than this and Windows itself becomes unusable
        private const int MinimumHeight = 600;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            public ushort SpecVersion, DriverVersion, Size, DriverExtra;
            public uint Fields;
            public int PositionX, PositionY;
            public uint Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string FormName;
            public ushort LogPixels;
            public uint BitsPerPixel, Width, Height, Flags, Frequency;
            public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettingsW(string? device, int mode, ref DEVMODE settings);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsW(ref DEVMODE settings, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsW(IntPtr settings, uint flags);

        public override string ToString() => $"{Width}x{Height}@{Frequency}";

        public static DisplayMode? Parse(string text)
        {
            var match = Regex.Match(text, @"^(\d{3,5})x(\d{3,5})@(\d{2,3})$");
            return match.Success ? new(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value)) : null;
        }

        private static DEVMODE CreateBuffer() => new() { Size = (ushort)Marshal.SizeOf<DEVMODE>() };

        public static DisplayMode GetCurrent()
        {
            var buffer = CreateBuffer();
            EnumDisplaySettingsW(null, ENUM_CURRENT_SETTINGS, ref buffer);
            return new((int)buffer.Width, (int)buffer.Height, (int)buffer.Frequency);
        }

        /// <returns>What the screen says it supports, from the biggest to the smallest</returns>
        public static IReadOnlyList<DisplayMode> GetAvailable()
        {
            var modes = new HashSet<DisplayMode>();
            var buffer = CreateBuffer();

            for (int i = 0; EnumDisplaySettingsW(null, i, ref buffer); i++)
            {
                if (buffer.BitsPerPixel == 32 && buffer.Height >= MinimumHeight)
                    modes.Add(new((int)buffer.Width, (int)buffer.Height, (int)buffer.Frequency));
            }

            return modes.OrderByDescending(x => x.Width).ThenByDescending(x => x.Height).ThenByDescending(x => x.Frequency).ToList();
        }

        /// <summary>
        /// Lasts until it's restored, and nothing gets saved to the registry
        /// </summary>
        public bool Apply()
        {
            // an unsupported one could leave the user with a black screen
            if (!GetAvailable().Contains(this))
            {
                App.Logger.WriteLine(LOG_IDENT, $"{this} is not supported by this screen");
                return false;
            }

            var buffer = CreateBuffer();
            buffer.Fields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
            buffer.Width = (uint)Width;
            buffer.Height = (uint)Height;
            buffer.Frequency = (uint)Frequency;

            int result = ChangeDisplaySettingsW(ref buffer, CDS_FULLSCREEN);
            App.Logger.WriteLine(LOG_IDENT, $"Changing to {this}: {result}");

            return result == 0;
        }

        public static void Restore()
        {
            int result = ChangeDisplaySettingsW(IntPtr.Zero, 0);
            App.Logger.WriteLine(LOG_IDENT, $"Going back to the normal resolution: {result}");
        }
    }
}
