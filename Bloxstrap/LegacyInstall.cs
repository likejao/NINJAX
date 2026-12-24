using System.ComponentModel;

using Microsoft.Win32;

using Bloxstrap.Core;
using Bloxstrap.Models.SettingTasks;

namespace Bloxstrap
{
    /// <summary>
    /// The program was called Bloxstrash until 1.2.0. To Windows the new name is a different program,
    /// so whoever already had it installed would start from zero, with both of them side by side.
    /// </summary>
    internal static class LegacyInstall
    {
        private const string LOG_IDENT = "LegacyInstall";

        public const string Name = "Bloxstrash";

        private const string CrashHandlerName = "RobloxCrashHandler";

        public const string UninstallKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{Name}";

        private static string TaskbarPins => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

        public static string? FindDirectory()
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallKey);

            if (key?.GetValue("InstallLocation") is string location && Directory.Exists(location))
                return location;

            // uninstalled, but the user chose to keep their settings
            string standard = Path.Combine(Paths.LocalAppData, Name);
            return File.Exists(Path.Combine(standard, "Settings.json")) ? standard : null;
        }

        /// <summary>
        /// Files that are being used can't be moved
        /// </summary>
        public static bool IsInUse
        {
            get
            {
                var running = GetRunning();
                running.ForEach(x => x.Dispose());
                return running.Count != 0;
            }
        }

        private static List<Process> GetRunning()
            => new[] { App.RobloxPlayerAppName, CrashHandlerName, App.RobloxStudioAppName, Name }
                .SelectMany(Process.GetProcessesByName)
                .Where(x => x.Id != Environment.ProcessId)
                .ToList();

        public static void Close()
        {
            foreach (var process in GetRunning())
            {
                using (process)
                {
                    try
                    {
                        string name = process.ProcessName;

                        // Studio gets to ask about unsaved work, and our own watcher closes by itself once the game is gone
                        if (name == App.RobloxPlayerAppName || name == CrashHandlerName)
                            process.Kill();
                        else
                            process.CloseMainWindow();

                        if (!process.WaitForExit(5000) && name == Name)
                        {
                            process.Kill();
                            process.WaitForExit(5000);
                        }
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"Could not close a process: {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Moves everything to the current install and removes the old program
        /// </summary>
        /// <returns>What could not be moved and is still in the old folder</returns>
        public static IReadOnlyList<string> TakeOver(string directory)
        {
            App.Logger.WriteLine(LOG_IDENT, $"Taking over from {directory}");

            var move = new InstallMove(directory, Name, Paths.Base, App.ProjectName, GetIconFolderNames());
            var left = move.MoveFiles(x => App.Logger.WriteLine(LOG_IDENT, x));

            Try("Settings", () =>
            {
                if (File.Exists(App.Settings.FileLocation))
                    File.WriteAllText(App.Settings.FileLocation, move.RelocateJson(File.ReadAllText(App.Settings.FileLocation)));
            });

            Try("Icons", () =>
            {
                var task = new ExtractIconsTask();

                if (!task.OriginalState)
                    return;

                task.NewState = true;
                task.Execute();
            });

            Try("Registry", () => MoveRegistryValues(move));

            // the shell gets its own thread, as it can take messages away from the window that is waiting for this
            var shortcuts = new Thread(() => Try("Shortcuts", () => MoveShortcuts(move)));
            shortcuts.SetApartmentState(ApartmentState.STA);
            shortcuts.Start();
            shortcuts.Join();

            Try("UninstallKey", () => ReplaceUninstallKey());

            // the old uninstaller must never run from now on, since it would take Roblox away from us
            Try("Executable", () => File.Delete(move.OldExecutable));

            Try("Folder", () =>
            {
                if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                    Directory.Delete(directory);
            });

            App.Logger.WriteLine(LOG_IDENT, left.Count == 0 ? "Everything was moved" : $"Left behind: {String.Join(", ", left)}");

            return left;
        }

        /// <summary>
        /// The icons folder is named in the language that was being used, which might not be the current one
        /// </summary>
        private static string[] GetIconFolderNames() => Locale.SupportedLocales.Keys
            .Select(x => Strings.ResourceManager.GetString("Paths.Icons", x == "nil" ? CultureInfo.InvariantCulture : new CultureInfo(x)))
            .OfType<string>()
            .Distinct()
            .ToArray();

        /// <summary>
        /// Windows remembers the chosen GPU and the compatibility options by the full path of each executable
        /// </summary>
        private static void MoveRegistryValues(InstallMove move)
        {
            foreach (string path in new[] { WindowsTweaks.GpuPreferenceKey, WindowsTweaks.CompatLayersKey })
            {
                using var key = Registry.CurrentUser.OpenSubKey(path, true);

                foreach (string name in key?.GetValueNames() ?? Array.Empty<string>())
                {
                    if (move.Relocate(name) is not string newName)
                        continue;

                    if (key!.GetValue(newName) is null)
                        key.SetValue(newName, key.GetValue(name)!, key.GetValueKind(name));

                    key.DeleteValue(name);
                }
            }
        }

        private static void MoveShortcuts(InstallMove move)
        {
            var folders = new (string Path, SearchOption Depth)[]
            {
                (Paths.Desktop, SearchOption.TopDirectoryOnly),
                (Paths.WindowsStartMenu, SearchOption.AllDirectories),
                (TaskbarPins, SearchOption.TopDirectoryOnly)
            };

            foreach (var folder in folders)
            {
                if (!Directory.Exists(folder.Path))
                    continue;

                // the taskbar finds its pins by the file name, so that one stays
                foreach (string file in Directory.GetFiles(folder.Path, "*.lnk", folder.Depth))
                    Try(Path.GetFileName(file), () => MoveShortcut(move, file, folder.Path != TaskbarPins));
            }
        }

        private static void MoveShortcut(InstallMove move, string file, bool rename)
        {
            if (!Shortcut.GetTarget(file).Equals(move.OldExecutable, StringComparison.OrdinalIgnoreCase))
                return;

            Shortcut.SetTarget(file, move.NewExecutable, move.Relocate);

            string newFile = Path.Combine(Path.GetDirectoryName(file)!, Path.GetFileName(file).Replace(Name, App.ProjectName));

            if (rename && newFile != file)
                File.Move(file, newFile, true);
        }

        private static void ReplaceUninstallKey()
        {
            using (var oldKey = Registry.CurrentUser.OpenSubKey(UninstallKey))
            using (var newKey = Registry.CurrentUser.CreateSubKey(App.UninstallKey))
            {
                if (oldKey?.GetValue("EstimatedSize") is int size)
                    newKey.SetValueSafe("EstimatedSize", size);
            }

            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        private static void Try(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine($"{LOG_IDENT}::{name}", "Failed");
                App.Logger.WriteException($"{LOG_IDENT}::{name}", ex);
            }
        }
    }
}
