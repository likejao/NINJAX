using System.ComponentModel;
using System.Runtime.InteropServices;

using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// Opens the programs that the user wants to have along with Roblox
    /// </summary>
    internal static class CompanionAppRunner
    {
        private const string LOG_IDENT = "CompanionAppRunner";

        /// <returns>The processes that should be closed along with Roblox</returns>
        public static List<int> OpenAll(CompanionAppMoment moment)
        {
            var closeLater = new List<int>();
            var failed = new List<string>();

            foreach (var app in App.Settings.Prop.CustomIntegrations.Where(x => x.Enabled && x.OpenAt == moment).ToList())
            {
                try
                {
                    if (IsRunning(app.Location))
                    {
                        // it was already open before Roblox was, so it isn't up to us to close it later either
                        App.Logger.WriteLine(LOG_IDENT, $"'{app.Name}' is already running");
                        continue;
                    }

                    int pid = Open(app);

                    App.Logger.WriteLine(LOG_IDENT, $"Opened '{app.Name}' (PID {pid}, moment is {moment}, autoclose is {app.AutoClose})");

                    if (moment == CompanionAppMoment.BeforeRoblox)
                        WaitUntilReady(pid);

                    if (app.AutoClose && pid != 0)
                        closeLater.Add(pid);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to open '{app.Name}': {ex.Message}");
                    failed.Add(app.Name);
                }
            }

            // otherwise they'd only find out that nothing was being recorded once they were done playing
            if (failed.Count != 0)
                Frontend.ShowBalloonTip(App.ProjectName, String.Format(Strings.Menu_Apps_Failed, String.Join(", ", failed)), System.Windows.Forms.ToolTipIcon.Warning);

            return closeLater;
        }

        /// <summary>Being started first isn't the same as being there first, since most programs take a while to show up</summary>
        private static void WaitUntilReady(int pid)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                process.WaitForInputIdle(5000);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // closed already, has no window at all or is running as administrator
            }
        }

        /// <returns>0 if Windows didn't have to start a new process for it</returns>
        public static int Open(CustomIntegration app)
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = app.Location,
                Arguments = app.LaunchArgs.Replace("\r\n", " "),
                // a shortcut already has its own, and some programs don't even open with the wrong one
                WorkingDirectory = IsShortcut(app.Location) ? "" : Path.GetDirectoryName(app.Location) ?? "",
                UseShellExecute = true
            });

            return process?.Id ?? 0;
        }

        private static bool IsShortcut(string path) => path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

        private static bool IsRunning(string path)
        {
            try
            {
                return FindRunning(path);
            }
            catch (Exception ex)
            {
                // such as a shortcut that isn't to a file. Windows knows what to do with it, so it's still worth opening.
                App.Logger.WriteException(LOG_IDENT, ex);
                return false;
            }
        }

        private static bool FindRunning(string path)
        {
            if (IsShortcut(path))
                path = Shortcut.GetTarget(path);

            if (path.EndsWith(".ahk", StringComparison.OrdinalIgnoreCase))
                return TopLevelWindow.GetAll().Any(x => x.Class == TopLevelWindow.AutoHotkeyClass && CompanionApps.IsScriptWindow(x.Title, path));

            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return false;

            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
            {
                using (process)
                {
                    try
                    {
                        if (path.Equals(process.MainModule?.FileName, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch (Win32Exception)
                    {
                        // running as administrator, so all there is to go by is the name
                        return true;
                    }
                    catch (InvalidOperationException)
                    {
                        // just closed
                    }
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Closes the programs that were opened along with Roblox, by asking them to. Killing a recorder would ruin the recording.
    /// </summary>
    internal sealed class CompanionAppCloser
    {
        private const string LOG_IDENT = "CompanionAppCloser";

        // some programs are opened by another one that closes right after, such as the scripts from AutoHotkey 2
        private static readonly TimeSpan LauncherTime = TimeSpan.FromSeconds(20);

        private readonly object _lock = new();
        private readonly Stopwatch _sinceOpened = Stopwatch.StartNew();
        private readonly DateTime _oldestStart;
        private readonly List<int> _opened = new();

        // the same number is given to another process once the first one closes, but never with the same start time
        private readonly Dictionary<int, DateTime> _processes = new();

        /// <param name="since">When the first one was opened</param>
        public CompanionAppCloser(IReadOnlyList<int> opened, DateTime? since = null)
        {
            _oldestStart = (since ?? DateTime.Now).AddSeconds(-30);
            Add(opened);
        }

        public void Add(IReadOnlyList<int> opened)
        {
            if (opened.Count == 0)
                return;

            lock (_lock)
            {
                _opened.AddRange(opened);
                _sinceOpened.Restart();

                foreach (int pid in opened)
                    Follow(pid);
            }
        }

        public void Tick()
        {
            lock (_lock)
                FollowChildren();
        }

        private void FollowChildren()
        {
            if (_opened.Count == 0 || _sinceOpened.Elapsed > LauncherTime)
                return;

            var closed = _opened.Where(x => !IsRunning(x)).ToList();

            if (closed.Count == 0)
                return;

            foreach (int pid in CompanionApps.WithChildren(closed, ProcessTree.GetAll()).Where(x => !_processes.ContainsKey(x)))
                Follow(pid);
        }

        public void Close()
        {
            lock (_lock)
                CloseAll();
        }

        private void CloseAll()
        {
            FollowChildren();

            foreach (int pid in _processes.Keys.Where(IsRunning).ToList())
            {
                var windows = TopLevelWindow.GetAll().Where(x => x.ProcessId == pid && x.CanClose).ToList();

                // what matters in a script is the window that nobody sees, and elsewhere those are mostly there for something else
                var targets = windows.Where(x => x.Class == TopLevelWindow.AutoHotkeyClass).ToList();

                if (targets.Count == 0)
                    targets = windows.Where(x => x.IsVisible).ToList();

                if (targets.Count == 0)
                    targets = windows;

                App.Logger.WriteLine(LOG_IDENT, $"Asking PID {pid} to close ({targets.Count} of {windows.Count} windows)");

                foreach (var window in targets)
                    window.Close();
            }
        }

        private void Follow(int pid)
        {
            try
            {
                using var process = Process.GetProcessById(pid);

                // nothing from Windows itself, since Explorer or the settings may well have been opened by a program too
                if (process.StartTime >= _oldestStart && !IsFromWindows(process))
                    _processes[pid] = process.StartTime;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // closed already, or not ours to touch
            }
        }

        // what runs .bat and .vbs files is the exception, as long as it's what the user had opened
        private bool IsFromWindows(Process process)
            => !_opened.Contains(process.Id)
            && process.MainModule?.FileName.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) != false;

        private bool IsRunning(int pid)
        {
            if (!_processes.TryGetValue(pid, out DateTime started))
                return false;

            try
            {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited && process.StartTime == started;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
                return false;
            }
        }
    }

    internal static class ProcessTree
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Entry
        {
            public int Size;
            public int Usage;
            public int Id;
            public IntPtr HeapId;
            public int ModuleId;
            public int Threads;
            public int ParentId;
            public int Priority;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, int processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Process32FirstW(IntPtr snapshot, ref Entry entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Process32NextW(IntPtr snapshot, ref Entry entry);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        public static List<(int Id, int Parent)> GetAll()
        {
            const uint TH32CS_SNAPPROCESS = 2;

            var processes = new List<(int, int)>();
            IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);

            if (snapshot == new IntPtr(-1))
                return processes;

            try
            {
                var entry = new Entry { Size = Marshal.SizeOf<Entry>() };

                for (bool more = Process32FirstW(snapshot, ref entry); more; more = Process32NextW(snapshot, ref entry))
                    processes.Add((entry.Id, entry.ParentId));
            }
            finally
            {
                CloseHandle(snapshot);
            }

            return processes;
        }
    }
}
