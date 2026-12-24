using System.Runtime.InteropServices;

using Microsoft.Win32;

using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// A summary of the PC and of the options, for whoever is helping someone from far away.
    /// Has no names, folders, accounts nor links in it.
    /// </summary>
    internal static class Diagnosis
    {
        private const string LOG_IDENT = "Diagnosis";

        // the ones that draw over games or get inside of them
        private static readonly string[] KnownOverlays =
        {
            "RTSS", "MSIAfterburner", "windhawk", "Medal", "obs64", "Discord", "Overwolf", "AMDRSServ", "RadeonSoftware",
            "NVIDIA Overlay", "nvcontainer", "GameBar", "LosslessScaling", "Steam", "Reshade", "FPSMonitor", "Lively", "wallpaper64"
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, FreePhysical, TotalPageFile, FreePageFile, TotalVirtual, FreeVirtual, FreeExtendedVirtual;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        public static string Create()
        {
            var settings = App.Settings.Prop;
            var log = ReadLog();
            string? xml = PerformanceTweaks.ReadRobloxSettings();

            return String.Format(Strings.Menu_Performance_Diagnosis_Text.Replace("\r\n", "\n"),
                App.Version,
                Get(GetWindows),
                Get(GetProcessor),
                Get(GetMemory),
                Get(GetCards),
                Get(() => DisplayMode.GetCurrent().ToString()),
                Get(GetPower),
                log is null ? "?" : $"{log.Card ?? "?"} ({log.Renderer ?? "?"})",
                log?.LowMemoryWarnings.ToString() ?? "?",
                Get(CountCrashes),
                YesNo(settings.BeforeBoost is not null),
                settings.FramerateCap,
                GetSaved(xml, RobloxClientSettings.FramerateCap),
                GetSaved(xml, "SavedQualityLevel"),
                settings.GameResolution.Length == 0 ? "-" : settings.GameResolution,
                settings.CpuCores,
                YesNo(settings.UseFastFlagManager),
                App.FastFlags.Prop.Count == 0 ? "-" : String.Join(", ", App.FastFlags.Prop.Select(x => $"{x.Key}={x.Value}")),
                Get(GetOverlays),
                Get(GetBiggest)).Replace("\n", Environment.NewLine);
        }

        private static string YesNo(bool value) => value ? Strings.Common_Yes : Strings.Common_No;

        private static string GetSaved(string? xml, string name) => xml is null ? "?" : RobloxClientSettings.GetValue(xml, name) ?? "?";

        // one thing that this PC doesn't tell shouldn't take the others with it
        private static string Get(Func<string> read)
        {
            try
            {
                string text = read();
                return text.Length == 0 ? "-" : text;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return "?";
            }
        }

        private static string GetWindows()
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            return $"{key?.GetValue("ProductName")} {key?.GetValue("DisplayVersion")} ({Environment.OSVersion.Version.Build})";
        }

        private static string GetProcessor()
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return $"{(key?.GetValue("ProcessorNameString") as string)?.Trim()} ({Environment.ProcessorCount})";
        }

        private static string GetMemory()
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            GlobalMemoryStatusEx(ref status);
            return $"{status.FreePhysical / 1073741824d:0.0} / {status.TotalPhysical / 1073741824d:0.0} GB";
        }

        private static string GetCards()
        {
            using var adapters = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            var cards = new List<string>();

            foreach (string name in adapters?.GetSubKeyNames().Where(x => x.All(Char.IsAsciiDigit)) ?? Enumerable.Empty<string>())
            {
                using var key = adapters!.OpenSubKey(name);

                if (key?.GetValue("DriverDesc") is string card)
                    cards.Add($"{card} (driver {key.GetValue("DriverVersion")}, {key.GetValue("DriverDate")})");
            }

            return String.Join("; ", cards.Distinct());
        }

        private static string GetPower()
            => System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline
                ? Strings.Menu_Performance_Diagnosis_Battery
                : Strings.Menu_Performance_Diagnosis_Plugged;

        private static string CountCrashes()
        {
            var directory = new DirectoryInfo(Path.Combine(PerformanceTweaks.LogsDirectory, "crashes", "reports"));
            return directory.Exists ? directory.GetFiles("*.dmp").Count(x => x.LastWriteTimeUtc > DateTime.UtcNow.AddDays(-1)).ToString() : "0";
        }

        private static RobloxLogInfo? ReadLog()
        {
            try
            {
                var file = new DirectoryInfo(PerformanceTweaks.LogsDirectory).GetFiles("*.log")
                    .Where(x => RobloxStartup.IsLog(x.Name, false))
                    .MaxBy(x => x.LastWriteTimeUtc);

                if (file is null)
                    return null;

                // the game may be writing to it
                using var reader = new StreamReader(file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                return RobloxLogInfo.Read(ReadLines(reader));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        private static IEnumerable<string> ReadLines(StreamReader reader)
        {
            while (reader.ReadLine() is string line)
                yield return line;
        }

        private static string GetOverlays() => String.Join(", ", KnownOverlays.Where(x => Measure(Process.GetProcessesByName(x)) != 0));

        private static string GetBiggest()
        {
            return String.Join(", ", Process.GetProcesses()
                .GroupBy(x => x.ProcessName)
                .Select(x => (Name: x.Key, Size: Measure(x)))
                .OrderByDescending(x => x.Size)
                .Take(6)
                .Select(x => $"{x.Name} {x.Size / 1048576} MB"));
        }

        private static long Measure(IEnumerable<Process> processes)
        {
            long size = 0;

            foreach (var process in processes)
            {
                using (process)
                    size += process.WorkingSet64;
            }

            return size;
        }
    }
}
