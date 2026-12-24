using System.Text.Json.Nodes;

using Microsoft.Win32;

using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <param name="Name">What the user knows it by</param>
    /// <param name="IsForeign">The settings file has other fields and other meanings, so only a part of it can be used</param>
    internal sealed record ImportSource(string Name, string Directory, string SettingsFile, bool IsForeign);

    /// <summary>
    /// Brings settings, mods and themes over from another launcher. The original is never changed.
    /// </summary>
    internal static class ConfigImporter
    {
        private sealed record Launcher(string Name, string? UninstallKey)
        {
            public string Root { get; init; } = Paths.LocalAppData;
            public string SettingsFile { get; init; } = "Settings.json";
            public bool IsForeign { get; init; } = false;
        }

        private const string UninstallKeys = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";

        // Corestrap kept using the key from when it was called Bloxstrap
        private static readonly Launcher[] Launchers =
        {
            new(LegacyInstall.Name, LegacyInstall.UninstallKey),
            new("Corestrap", UninstallKeys + "Bloxstrap"),
            new("Bloxstrap", UninstallKeys + "Bloxstrap"),
            new("Fishstrap", UninstallKeys + "Fishstrap") { IsForeign = true },
            new("Froststrap", null) { IsForeign = true, Root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) },
            new("Voidstrap", UninstallKeys + "Voidstrap") { IsForeign = true, SettingsFile = @"Config\AppSettings.json" }
        };

        // these work the same way as we do, so Roblox can be handed over to them
        private static IEnumerable<Launcher> Relatives => Launchers.Where(x => !x.IsForeign || x.Name == "Fishstrap");

        private static IEnumerable<string> GetDirectories(Launcher launcher)
        {
            using var key = launcher.UninstallKey is null ? null : Registry.CurrentUser.OpenSubKey(launcher.UninstallKey);

            if (key?.GetValue("InstallLocation") is string location && Directory.Exists(location))
                yield return location;

            string standard = Path.Combine(launcher.Root, launcher.Name);

            if (Directory.Exists(standard))
                yield return standard;
        }

        public static string? GetUpstreamExecutable() => Relatives
            .SelectMany(launcher => GetDirectories(launcher).Select(directory => Path.Combine(directory, launcher.Name + ".exe")))
            .FirstOrDefault(File.Exists);

        /// <returns>Everything that can be imported from, starting with what is the most similar to us</returns>
        public static IReadOnlyList<ImportSource> GetSources() => Launchers
            .SelectMany(launcher => GetDirectories(launcher)
                .Where(x => File.Exists(Path.Combine(x, launcher.SettingsFile)))
                .Select(x => new ImportSource(launcher.Name, x, Path.Combine(x, launcher.SettingsFile), launcher.IsForeign)))
            .DistinctBy(x => x.Directory, StringComparer.OrdinalIgnoreCase)
            .ToList();

        public static IEnumerable<string> GetPackageCaches()
            => Launchers.SelectMany(GetDirectories).Distinct().Prepend(Paths.Roblox).Select(x => Path.Combine(x, "Downloads"));

        public static void Import(ImportSource source)
        {
            const string LOG_IDENT = "ConfigImporter::Import";

            App.Logger.WriteLine(LOG_IDENT, $"Importing from {source.Name} ({source.Directory})");

            string json = File.ReadAllText(source.SettingsFile);
            var settings = source.IsForeign ? Merge(ForeignSettings.Convert(json)) : JsonSerializer.Deserialize<Settings>(json);

            if (settings is null)
                throw new JsonException("Settings file is empty");

            if (Launchers.Any(x => x.Name == settings.BootstrapperTitle))
                settings.BootstrapperTitle = App.ProjectName;

            // the language was picked by the user just now, either in the installer or in here
            if (App.Settings.Prop.Locale != "nil")
                settings.Locale = App.Settings.Prop.Locale;

            if (source.IsForeign)
            {
                CopyForeignFiles(source.Directory);
            }
            else
            {
                CopyDirectory(Path.Combine(source.Directory, "Modifications"), Paths.Modifications);
                CopyDirectory(Path.Combine(source.Directory, "CustomThemes"), Paths.CustomThemes);
                CopyDirectory(Path.Combine(source.Directory, "FlagProfiles"), Paths.FlagProfiles);

                const string history = "PlayHistory.json";

                if (File.Exists(Path.Combine(source.Directory, history)) && !File.Exists(Path.Combine(Paths.Base, history)))
                    File.Copy(Path.Combine(source.Directory, history), Path.Combine(Paths.Base, history));
            }

            App.Settings.Prop = settings;
            App.Settings.Save();
            App.FastFlags.Load(false);

            App.Logger.WriteLine(LOG_IDENT, "Finished importing");
        }

        /// <summary>
        /// Puts the options that we got on top of the current ones
        /// </summary>
        private static Settings? Merge(JsonObject changes)
        {
            var current = JsonSerializer.SerializeToNode(App.Settings.Prop)!.AsObject();

            ForeignSettings.Merge(current, changes);

            return current.Deserialize<Settings>();
        }

        private static void CopyForeignFiles(string directory)
        {
            foreach (string name in new[] { "Modifications", "VoidstrapMods" })
            {
                string mods = Path.Combine(directory, name);
                string state = Path.Combine(directory, "State.json");

                foreach (string folder in ForeignMods.GetSharedFolders(mods))
                    CopyDirectory(folder, Path.Combine(Paths.Modifications, Path.GetFileName(folder)));

                if (!File.Exists(state))
                    continue;

                foreach (string mod in ForeignMods.GetModFolders(mods, File.ReadAllText(state)))
                {
                    foreach (string folder in ForeignMods.GetSharedFolders(mod))
                        CopyDirectory(folder, Path.Combine(Paths.Modifications, Path.GetFileName(folder)));
                }
            }

            foreach (string name in new[] { "CustomThemes", "Themes" })
                CopyDirectory(Path.Combine(directory, name), Paths.CustomThemes);

            foreach (string name in new[] { "SavedFlagProfiles", @"Backups\FlagProfiles" })
                CopyFlagProfiles(Path.Combine(directory, name));
        }

        private static void CopyFlagProfiles(string directory)
        {
            const string LOG_IDENT = "ConfigImporter::CopyFlagProfiles";

            if (!Directory.Exists(directory))
                return;

            var store = new FlagProfileStore(Paths.FlagProfiles);

            foreach (string file in Directory.GetFiles(directory))
            {
                string name = file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(file);

                try
                {
                    var flags = JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));

                    // one with the same name here is something that the user made
                    if (flags is not null && FlagProfileStore.IsValidName(name) && !store.Exists(name))
                        store.Save(name, flags);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Skipping {name}: {ex.Message}");
                }
            }
        }

        private static void CopyDirectory(string source, string destination)
        {
            if (!Directory.Exists(source))
                return;

            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                // leftovers that would end up being copied into Roblox
                if (file.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
                    continue;

                string target = Path.Combine(destination, Path.GetRelativePath(source, file));

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                Filesystem.AssertReadOnly(target);
                File.Copy(file, target, true);
            }
        }
    }
}
