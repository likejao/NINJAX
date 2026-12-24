using System.ComponentModel;
using System.Runtime.InteropServices;

using Microsoft.Win32;

using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// Applies the options from the performance page right before Roblox starts.
    /// None of them are important enough to stop the game from opening, so failures are only logged.
    /// </summary>
    internal static class PerformanceTweaks
    {
        private static readonly TimeSpan OldLogAge = TimeSpan.FromDays(7);

        public static string LogsDirectory => Path.Combine(Paths.Roblox, "logs");

        public static bool IsPlayerRunning => Process.GetProcessesByName(App.RobloxPlayerAppName).Length != 0;

        public static bool IsRobloxRunning
            => Process.GetProcessesByName(App.RobloxPlayerAppName).Length != 0 || Process.GetProcessesByName(App.RobloxStudioAppName).Length != 0;

        public static void ClosePlayer()
        {
            foreach (var process in Process.GetProcessesByName(App.RobloxPlayerAppName))
            {
                using (process)
                {
                    Try("ClosePlayer", () =>
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                    });
                }
            }
        }

        public static void Apply(string executablePath)
        {
            Try("GameOptions", ApplyGameOptions);
            Try("Background", DisableBackground);

            Try("GpuPreference", () => App.State.Prop.GpuPreferenceApplied = ApplyRegistryValue(
                WindowsTweaks.GpuPreferenceKey, executablePath,
                App.Settings.Prop.PreferHighPerformanceGpu, App.State.Prop.GpuPreferenceApplied,
                WindowsTweaks.SetHighPerformanceGpu));

            Try("FullscreenOptimizations", () => App.State.Prop.FullscreenOptimizationsApplied = ApplyRegistryValue(
                WindowsTweaks.CompatLayersKey, executablePath,
                App.Settings.Prop.DisableFullscreenOptimizations, App.State.Prop.FullscreenOptimizationsApplied,
                WindowsTweaks.SetFullscreenOptimizationsDisabled));

            // background recording keeps the encoder running even when nobody is going to watch it
            Try("GameRecording", () =>
            {
                ApplyRegistryNumber(@"System\GameConfigStore", "GameDVR_Enabled", App.Settings.Prop.DisableGameRecording, 0);
                ApplyRegistryNumber(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", App.Settings.Prop.DisableGameRecording, 0);
            });

            Try("GameMode", () => ApplyRegistryNumber(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", App.Settings.Prop.EnableGameMode, 1));

            App.State.Save();

            if (App.Settings.Prop.AutoCleanLogs)
            {
                Try("AutoCleanLogs", () =>
                {
                    var result = JunkCleaner.Clean(LogsDirectory, OldLogAge);
                    App.Logger.WriteLine("PerformanceTweaks::AutoCleanLogs", $"Deleted {result.Files} files ({result.Bytes} bytes)");
                });
            }
        }

        public static void ApplyPriority(Process process) => Try("Priority", () =>
        {
            if (App.Settings.Prop.RobloxPriority == RobloxPriority.Default)
                return;

            process.PriorityClass = App.Settings.Prop.RobloxPriority == RobloxPriority.High ? ProcessPriorityClass.High : ProcessPriorityClass.AboveNormal;
            process.Refresh();

            App.Logger.WriteLine("PerformanceTweaks::Priority", $"Set to {process.PriorityClass}");
        });

        public static BoostValues GetBoostValues() => new()
        {
            Version = PerformanceBoost.CurrentVersion,
            ActivityTracking = App.Settings.Prop.EnableActivityTracking,
            FlagManager = App.Settings.Prop.UseFastFlagManager,
            FramerateCap = App.Settings.Prop.FramerateCap,
            CpuCores = App.Settings.Prop.CpuCores,
            Priority = (int)App.Settings.Prop.RobloxPriority,
            HighPerformanceGpu = App.Settings.Prop.PreferHighPerformanceGpu,
            PowerPlan = App.Settings.Prop.HighPerformancePowerPlan,
            GameMode = App.Settings.Prop.EnableGameMode,
            NoRecording = App.Settings.Prop.DisableGameRecording,
            LowerBackground = App.Settings.Prop.LowerBackgroundPriority,
            TrimMemory = App.Settings.Prop.TrimMemoryOutOfFocus,
            GameOptions = new(App.Settings.Prop.GameOptions),
            Flags = PerformanceBoost.ManagedFlags.Where(x => App.FastFlags.GetValue(x) is not null).ToDictionary(x => x, x => App.FastFlags.GetValue(x)!)
        };

        public static void SetBoostValues(BoostValues values)
        {
            App.Settings.Prop.EnableActivityTracking = values.ActivityTracking ?? App.Settings.Prop.EnableActivityTracking;
            App.Settings.Prop.UseFastFlagManager = values.FlagManager ?? App.Settings.Prop.UseFastFlagManager;
            App.Settings.Prop.FramerateCap = values.FramerateCap;
            App.Settings.Prop.CpuCores = values.CpuCores;
            App.Settings.Prop.RobloxPriority = (RobloxPriority)values.Priority;
            App.Settings.Prop.PreferHighPerformanceGpu = values.HighPerformanceGpu;
            App.Settings.Prop.HighPerformancePowerPlan = values.PowerPlan;
            App.Settings.Prop.EnableGameMode = values.GameMode;
            App.Settings.Prop.DisableGameRecording = values.NoRecording;
            App.Settings.Prop.LowerBackgroundPriority = values.LowerBackground;
            App.Settings.Prop.TrimMemoryOutOfFocus = values.TrimMemory;
            App.Settings.Prop.GameOptions = new(values.GameOptions);

            foreach (string name in PerformanceBoost.ManagedFlags)
                App.FastFlags.SetValue(name, values.Flags.GetValueOrDefault(name));
        }

        /// <summary>
        /// Gives the new parts of the turbo mode to who turned it on in an older version
        /// </summary>
        public static void UpdateBoost()
        {
            if (App.Settings.Prop.BeforeBoost is not BoostValues before || before.Version >= PerformanceBoost.CurrentVersion)
                return;

            var now = GetBoostValues();

            App.Settings.Prop.BeforeBoost = PerformanceBoost.Complete(before, now);
            SetBoostValues(PerformanceBoost.Raise(now));

            App.Settings.Save();
            App.FastFlags.Save();
        }

        public static string? ReadRobloxSettings()
        {
            try
            {
                return RobloxClientSettings.FindFile(Paths.Roblox) is string path ? File.ReadAllText(path) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("PerformanceTweaks::ReadRobloxSettings", ex);
                return null;
            }
        }

        public static CleanupResult MeasureJunk() => Sum(
            JunkCleaner.Measure(LogsDirectory, TimeSpan.Zero),
            JunkCleaner.Measure(Paths.RobloxTemp, TimeSpan.Zero));

        public static CleanupResult CleanJunk() => Sum(
            JunkCleaner.Clean(LogsDirectory, TimeSpan.Zero),
            JunkCleaner.Clean(Paths.RobloxTemp, TimeSpan.Zero));

        private static CleanupResult Sum(CleanupResult a, CleanupResult b) => new(a.Files + b.Files, a.Bytes + b.Bytes);

        /// <returns>Whether the value is currently there because of us</returns>
        private static bool ApplyRegistryValue(string keyPath, string valueName, bool wanted, bool appliedByUs, Func<string?, bool, string?> edit)
        {
            // never touch something the user configured through Windows
            if (!wanted && !appliedByUs)
                return false;

            using var key = Registry.CurrentUser.CreateSubKey(keyPath);

            string? current = key.GetValue(valueName) as string;
            string? updated = edit(current, wanted);

            if (updated == current)
                return wanted;

            if (updated is null)
                key.DeleteValue(valueName, false);
            else
                key.SetValue(valueName, updated);

            App.Logger.WriteLine("PerformanceTweaks::ApplyRegistryValue", $"{keyPath}: '{current}' -> '{updated}'");

            return wanted;
        }

        /// <summary>
        /// Sets a number while the option is on, and puts the old one back once it's turned off
        /// </summary>
        private static void ApplyRegistryNumber(string keyPath, string valueName, bool wanted, int target)
        {
            var saved = App.State.Prop.PreviousRegistryValues;
            string id = $@"{keyPath}\{valueName}";

            if (!wanted && !saved.ContainsKey(id))
                return;

            using var key = Registry.CurrentUser.CreateSubKey(keyPath);
            int? current = key.GetValue(valueName) as int?;

            if (wanted)
            {
                if (current == target)
                    return;

                saved.TryAdd(id, current);
                key.SetValue(valueName, target, RegistryValueKind.DWord);
                App.Logger.WriteLine("PerformanceTweaks::ApplyRegistryNumber", $"{id}: {current} -> {target}");
                return;
            }

            // only if nobody changed it after us
            if (current == target)
            {
                if (saved[id] is int previous)
                    key.SetValue(valueName, previous, RegistryValueKind.DWord);
                else
                    key.DeleteValue(valueName, false);

                App.Logger.WriteLine("PerformanceTweaks::ApplyRegistryNumber", $"{id}: restored to {saved[id]}");
            }

            saved.Remove(id);
        }

        /// <summary>
        /// Writes the options from the game page and the framerate limit into Roblox's own settings file
        /// </summary>
        private static void ApplyGameOptions()
        {
            const string LOG_IDENT = "PerformanceTweaks::ApplyGameOptions";

            var values = new Dictionary<string, string>(App.Settings.Prop.GameOptions);

            if (App.Settings.Prop.FramerateCap != 0)
                values["FramerateCap"] = App.Settings.Prop.FramerateCap.ToString();

            if (values.Count == 0)
                return;

            // Roblox rewrites this file when it closes
            if (IsPlayerRunning)
            {
                App.Logger.WriteLine(LOG_IDENT, "Roblox is already running, skipping");
                return;
            }

            string? path = RobloxClientSettings.FindFile(Paths.Roblox);

            if (path is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Roblox has not created its settings file yet");
                return;
            }

            if (new FileInfo(path).IsReadOnly)
            {
                App.Logger.WriteLine(LOG_IDENT, "The settings file was locked by the user, leaving it alone");
                return;
            }

            string xml = File.ReadAllText(path);
            string updated = RobloxClientSettings.Apply(xml, values, out var missing);

            if (missing.Count != 0)
                App.Logger.WriteLine(LOG_IDENT, $"This version of Roblox doesn't have: {String.Join(", ", missing)}");

            if (updated == xml)
                return;

            // only the very first one is what the user had before us
            string original = Path.Combine(Paths.Backups, Path.GetFileName(path) + ".original");
            Directory.CreateDirectory(Paths.Backups);

            if (!File.Exists(original))
                File.Copy(path, original);

            SafeFile.Write(path, updated, Paths.Backups);
            App.Logger.WriteLine(LOG_IDENT, $"Applied {String.Join(", ", values.Select(x => $"{x.Key}={x.Value}"))}");
        }

        /// <summary>
        /// Stops Roblox from opening with Windows and from staying in the tray after its window is closed
        /// </summary>
        private static void DisableBackground()
        {
            const string LOG_IDENT = "PerformanceTweaks::DisableBackground";

            if (!App.Settings.Prop.DisableRobloxBackground || IsPlayerRunning)
                return;

            string path = Path.Combine(Paths.Roblox, "LocalStorage", "appStorage.json");

            if (File.Exists(path) && RobloxAppStorage.DisableBackground(File.ReadAllText(path)) is string updated)
            {
                SafeFile.Write(path, updated, Paths.Backups);
                App.Logger.WriteLine(LOG_IDENT, "Turned off in Roblox's options");
            }

            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);

            foreach (string name in key?.GetValueNames() ?? Array.Empty<string>())
            {
                if (key!.GetValue(name) is string command && command.Contains($"{App.RobloxPlayerAppName}.exe", StringComparison.OrdinalIgnoreCase))
                {
                    key.DeleteValue(name);
                    App.Logger.WriteLine(LOG_IDENT, $"Removed '{name}' from the programs that open with Windows");
                }
            }
        }

        public static void ApplyAffinity(Process process) => Try("Affinity", () =>
        {
            int cores = App.Settings.Prop.CpuCores;

            if (cores <= 0 || cores >= Environment.ProcessorCount)
                return;

            process.ProcessorAffinity = (IntPtr)((1L << cores) - 1);
            App.Logger.WriteLine("PerformanceTweaks::Affinity", $"Limited to {cores} of {Environment.ProcessorCount} processors");
        });

        private const uint PROCESS_SET_QUOTA = 0x100;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int processId);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool EmptyWorkingSet(IntPtr process);

        /// <summary>
        /// Lets go of the memory that the game isn't using right now. It comes back by itself as it's needed.
        /// </summary>
        public static void TrimMemory(int processId)
        {
            // asks for as little as possible, and doesn't hold on to it
            IntPtr handle = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, false, processId);

            if (handle == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                if (!EmptyWorkingSet(handle))
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                App.Logger.WriteLine("PerformanceTweaks::TrimMemory", $"Trimmed the memory of process {processId}");
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        public static void TrimOwnMemory() => Try("TrimOwnMemory", () => TrimMemory(Environment.ProcessId));

        public static void CloseCrashHandler()
        {
            // Studio uses the same program, and there it can save someone's work
            if (Process.GetProcessesByName(App.RobloxStudioAppName).Length != 0)
                return;

            foreach (var process in Process.GetProcessesByName("RobloxCrashHandler"))
            {
                using (process)
                {
                    process.Kill();
                    App.Logger.WriteLine("PerformanceTweaks::CloseCrashHandler", $"Closed {process.Id}");
                }
            }
        }

        private static void Try(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine($"PerformanceTweaks::{name}", "Failed to apply");
                App.Logger.WriteException($"PerformanceTweaks::{name}", ex);
            }
        }
    }
}
