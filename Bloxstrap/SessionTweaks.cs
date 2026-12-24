using System.ComponentModel;
using System.Runtime.InteropServices;

using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// Windows options that only change while Roblox is open. The previous values are kept on disk, so that they can
    /// still be put back if we get killed halfway.
    /// </summary>
    internal sealed class SessionTweaks
    {
        private const string LOG_IDENT = "SessionTweaks";

        private const uint SPI_GETMOUSE = 0x03;
        private const uint SPI_SETMOUSE = 0x04;
        private const uint SPI_GETSTICKYKEYS = 0x3A;
        private const uint SPI_SETSTICKYKEYS = 0x3B;
        private const uint StickyKeysOn = 0x1;
        private const uint StickyKeysHotkey = 0x4;
        private const uint ES_SYSTEM_REQUIRED = 0x1;
        private const uint ES_DISPLAY_REQUIRED = 0x2;

        public class Previous
        {
            /// <summary>Two thresholds and the acceleration switch</summary>
            public int[]? Mouse { get; set; }

            public uint? StickyKeys { get; set; }

            public bool Resolution { get; set; }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfoW(uint action, uint size, [In, Out] int[] value, uint update);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfoW(uint action, uint size, [In, Out] uint[] value, uint update);

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint state);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetWindowTextW(IntPtr window, string text);

        private static string PreviousFile => Path.Combine(Paths.Backups, "PreviousSession.json");

        // only programs whose priority we lowered ourselves
        private readonly Dictionary<int, (string Name, DateTime StartTime)> _lowered = new();
        private int _ticks = 0;

        private readonly int _processId;
        private readonly Func<string?> _getGameName;
        private readonly IdleTrimmer _idle = new();

        /// <param name="getGameName">Gives null outside of a game</param>
        public SessionTweaks(int processId, Func<string?> getGameName)
        {
            _processId = processId;
            _getGameName = getGameName;
        }

        public void Begin() => Try(() =>
        {
            var previous = new Previous();

            if (App.Settings.Prop.DisableMouseAcceleration && GetMouse() is { } mouse && mouse[2] != 0)
                previous.Mouse = mouse;

            // someone who actually uses sticky keys needs the shortcut
            if (App.Settings.Prop.DisableStickyKeysShortcut && GetStickyKeys() is uint sticky && (sticky & StickyKeysHotkey) != 0 && (sticky & StickyKeysOn) == 0)
                previous.StickyKeys = sticky;

            var resolution = DisplayMode.Parse(App.Settings.Prop.GameResolution);
            previous.Resolution = resolution is not null && resolution != DisplayMode.GetCurrent();

            if (previous.Mouse is null && previous.StickyKeys is null && !previous.Resolution)
                return;

            Directory.CreateDirectory(Paths.Backups);
            File.WriteAllText(PreviousFile, JsonSerializer.Serialize(previous));

            if (previous.Mouse is not null)
                SetMouse(new[] { 0, 0, 0 });

            if (previous.StickyKeys is uint flags)
                SetStickyKeys(flags & ~StickyKeysHotkey);

            if (previous.Resolution)
                resolution!.Value.Apply();

            App.Logger.WriteLine(LOG_IDENT, $"Applied (mouse: {previous.Mouse is not null}, sticky keys: {previous.StickyKeys is not null}, resolution: {previous.Resolution})");
        });

        /// <summary>
        /// Called about once every second while Roblox is open
        /// </summary>
        public void Tick()
        {
            if (App.Settings.Prop.KeepScreenOn)
                SetThreadExecutionState(ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);

            // programs that get opened later count too
            if (App.Settings.Prop.LowerBackgroundPriority && _ticks % 15 == 0)
                Try(LowerBackgroundPriority);

            if (App.Settings.Prop.CloseCrashHandler && _ticks % 10 == 0)
                Try(PerformanceTweaks.CloseCrashHandler);

            if (App.Settings.Prop.TrimMemoryOutOfFocus && _idle.ShouldTrim(KeyboardEngine.IsProcessFocused(_processId), DateTime.Now))
                Try(() => PerformanceTweaks.TrimMemory(_processId));

            if (App.Settings.Prop.GameWindowTitle.Length != 0)
                Try(UpdateTitle);

            _ticks++;
        }

        public void End()
        {
            foreach (var pair in _lowered)
            {
                try
                {
                    using var process = Process.GetProcessById(pair.Key);

                    // ids get reused by other programs
                    if (process.StartTime == pair.Value.StartTime && process.PriorityClass == ProcessPriorityClass.BelowNormal)
                        process.PriorityClass = ProcessPriorityClass.Normal;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
                {
                    // already closed
                }
            }

            _lowered.Clear();
            Restore();
        }

        public static void Restore() => Try(() =>
        {
            if (!File.Exists(PreviousFile))
                return;

            var previous = JsonSerializer.Deserialize<Previous>(File.ReadAllText(PreviousFile));

            // if it isn't how we left it, the user changed it and that choice wins
            if (previous?.Mouse is { Length: 3 } mouse && GetMouse() is { } current && current.All(x => x == 0))
                SetMouse(mouse);

            if (previous?.StickyKeys is uint sticky && GetStickyKeys() == (sticky & ~StickyKeysHotkey))
                SetStickyKeys(sticky);

            if (previous?.Resolution == true)
                DisplayMode.Restore();

            File.Delete(PreviousFile);
            App.Logger.WriteLine(LOG_IDENT, "Restored");
        });

        private void UpdateTitle()
        {
            string title = WindowTitle.Format(App.Settings.Prop.GameWindowTitle, _getGameName());

            using var process = Process.GetProcessById(_processId);

            // Roblox puts its own title back every now and then
            if (process.MainWindowHandle != IntPtr.Zero && process.MainWindowTitle != title)
                SetWindowTextW(process.MainWindowHandle, title);
        }

        private void LowerBackgroundPriority()
        {
            var names = App.Settings.Prop.BackgroundPrograms
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x[..^4] : x)
                .Where(x => !x.StartsWith("Roblox", StringComparison.OrdinalIgnoreCase) && !x.Equals(App.ProjectName, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (string name in names)
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    using (process)
                    {
                        try
                        {
                            if (_lowered.ContainsKey(process.Id) || process.PriorityClass != ProcessPriorityClass.Normal)
                                continue;

                            var startTime = process.StartTime;
                            process.PriorityClass = ProcessPriorityClass.BelowNormal;
                            _lowered[process.Id] = (name, startTime);

                            App.Logger.WriteLine(LOG_IDENT, $"Lowered the priority of {name} ({process.Id})");
                        }
                        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                        {
                            // closed in the meantime, or belongs to the administrator
                        }
                    }
                }
            }
        }

        private static int[] GetMouse()
        {
            var value = new int[3];
            Check(SystemParametersInfoW(SPI_GETMOUSE, 0, value, 0));
            return value;
        }

        // not saved to the user's profile, so signing out also undoes it
        private static void SetMouse(int[] value) => Check(SystemParametersInfoW(SPI_SETMOUSE, 0, value, 0));

        private static uint GetStickyKeys()
        {
            var value = new uint[] { 8, 0 };
            Check(SystemParametersInfoW(SPI_GETSTICKYKEYS, 8, value, 0));
            return value[1];
        }

        private static void SetStickyKeys(uint flags) => Check(SystemParametersInfoW(SPI_SETSTICKYKEYS, 8, new uint[] { 8, flags }, 0));

        private static void Check(bool success)
        {
            if (!success)
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        private static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to change a Windows option");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
