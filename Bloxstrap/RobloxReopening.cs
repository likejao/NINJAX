using Bloxstrap.Core;
using Bloxstrap.Models;

namespace Bloxstrap
{
    /// <summary>
    /// Some programs close Roblox and open it again by themselves, straight from its folder.
    /// Without this, the keyboard, the overlays and the history would be off from then on.
    /// </summary>
    internal static class RobloxReopening
    {
        private const string LOG_IDENT = "RobloxReopening";

        private static readonly TimeSpan Time = TimeSpan.FromMinutes(3);
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250);

        /// <param name="pendingApps">The ones that opened already aren't opened again, or one that reopens Roblox itself would never stop</param>
        public static void Follow(IReadOnlyList<CompanionAppMoment> pendingApps)
        {
            try
            {
                PerformanceTweaks.TrimOwnMemory();

                int others = CountOwn();

                for (var watch = Stopwatch.StartNew(); watch.Elapsed < Time; Thread.Sleep(Step))
                {
                    // it was opened again through us, which looks after everything, and can only update if this one is closed
                    if (CountOwn() > others)
                        return;

                    if (Find() is not (int processId, DateTime startedUtc))
                        continue;

                    App.Logger.WriteLine(LOG_IDENT, $"Roblox was opened again by something else (PID {processId})");

                    string? log = RobloxStartup.WaitForLog(
                        () => FindLog(startedUtc),
                        () => Utilities.IsProcessRunning(processId) && CountOwn() <= others,
                        () => { },
                        Thread.Sleep);

                    if (log is not null)
                        Attach(processId, log, pendingApps);

                    // if it closed right away, there may be another try
                    if (log is not null || CountOwn() > others)
                        return;
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static int CountOwn()
        {
            var processes = Process.GetProcessesByName(App.ProjectName);

            foreach (var process in processes)
                process.Dispose();

            return processes.Length;
        }

        private static (int, DateTime)? Find()
        {
            (int, DateTime)? found = null;

            foreach (var process in Process.GetProcessesByName(App.RobloxPlayerAppName))
            {
                using (process)
                {
                    try
                    {
                        if (!process.HasExited)
                            found ??= (process.Id, process.StartTime.ToUniversalTime());
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        // closed in the meantime, or it's running as admin and we aren't
                    }
                }
            }

            return found;
        }

        private static string? FindLog(DateTime startedUtc)
        {
            var directory = new DirectoryInfo(Path.Combine(Paths.Roblox, "logs"));

            if (!directory.Exists)
                return null;

            string? name = RobloxStartup.FindLog(directory.GetFiles("*.log").Select(x => (x.Name, x.CreationTimeUtc)), startedUtc);
            return name is null ? null : Path.Combine(directory.FullName, name);
        }

        private static void Attach(int processId, string log, IReadOnlyList<CompanionAppMoment> pendingApps)
        {
            using (var process = Process.GetProcessById(processId))
            {
                PerformanceTweaks.ApplyPriority(process);
                PerformanceTweaks.ApplyAffinity(process);
            }

            string data = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new WatcherData { ProcessId = processId, LogFile = log, PendingApps = pendingApps.ToList() })));

            // the new one waits for this one to close
            Process.Start(Paths.Process, $"-watcher \"{data}\"")?.Dispose();
        }
    }
}
