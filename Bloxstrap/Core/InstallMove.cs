using System.Text.Json.Nodes;

namespace Bloxstrap.Core
{
    /// <summary>
    /// Leva uma instalação feita com o nome antigo do programa para a pasta nova.
    /// Só mexe no que o programa criou, e nunca sobrescreve o que já estiver no destino.
    /// </summary>
    public sealed class InstallMove
    {
        private const string VersionsEntry = "Versions";

        // these describe what's inside of the versions folder, and are wrong without it
        private static readonly string[] VersionStates = { "PlayerState.json", "StudioState.json" };

        // goes last, as the installer takes it as a sign that there's nothing left to bring
        private const string SettingsEntry = "Settings.json";

        private static readonly string[] OwnEntries =
        {
            "State.json", "PlayHistory.json",
            "Modifications", "CustomThemes", "FlagProfiles", "Integrations", "Backups", "Downloads", "Logs", VersionsEntry
        };

        private static readonly char[] Separators = { '\\', '/' };

        private readonly string _oldRoot;
        private readonly string _oldName;
        private readonly string _newRoot;
        private readonly string _newName;
        private readonly string[] _entries;

        /// <param name="extraEntries">Itens nossos cujo nome depende do idioma</param>
        public InstallMove(string oldRoot, string oldName, string newRoot, string newName, params string[] extraEntries)
        {
            _oldRoot = oldRoot.TrimEnd(Separators);
            _oldName = oldName;
            _newRoot = newRoot.TrimEnd(Separators);
            _newName = newName;
            _entries = OwnEntries.Concat(extraEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public string OldExecutable => $@"{_oldRoot}\{_oldName}.exe";

        public string NewExecutable => $@"{_newRoot}\{_newName}.exe";

        private bool IsSameFolder => _oldRoot.Equals(_newRoot, StringComparison.OrdinalIgnoreCase);

        /// <returns>O que não pôde ser levado e continua na pasta antiga</returns>
        public IReadOnlyList<string> MoveFiles(Action<string> log)
        {
            if (IsSameFolder)
                return Array.Empty<string>();

            var left = _entries.Where(x => !MoveEntry(x, log)).ToList();

            if (!left.Contains(VersionsEntry))
                left.AddRange(VersionStates.Where(x => !MoveEntry(x, log)));

            if (!MoveEntry(SettingsEntry, log))
                left.Add(SettingsEntry);

            return left;
        }

        /// <returns>O caminho novo, ou null se o arquivo não mudou de lugar</returns>
        public string? Relocate(string path)
        {
            if (path.Length <= _oldRoot.Length + 1 || !Separators.Contains(path[_oldRoot.Length]) || !path.StartsWith(_oldRoot, StringComparison.OrdinalIgnoreCase))
                return null;

            string relative = path[(_oldRoot.Length + 1)..];

            if (relative.Equals($"{_oldName}.exe", StringComparison.OrdinalIgnoreCase))
                return NewExecutable;

            string entry = relative.Split(Separators)[0];

            return !IsSameFolder && _entries.Contains(entry, StringComparer.OrdinalIgnoreCase) ? $@"{_newRoot}\{relative}" : null;
        }

        /// <summary>
        /// Corrige os caminhos guardados nas configurações, e o título da janela se ele ainda for o nome antigo
        /// </summary>
        public string RelocateJson(string json)
        {
            var node = JsonNode.Parse(json);

            if (node is JsonObject settings && settings["BootstrapperTitle"]?.ToString() == _oldName)
                settings["BootstrapperTitle"] = _newName;

            RelocateStrings(node);

            return node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? json;
        }

        private void RelocateStrings(JsonNode? node)
        {
            if (node is JsonObject obj)
            {
                foreach (string key in obj.Select(x => x.Key).ToList())
                {
                    if (GetRelocated(obj[key]) is string path)
                        obj[key] = path;
                    else
                        RelocateStrings(obj[key]);
                }
            }
            else if (node is JsonArray array)
            {
                for (int i = 0; i < array.Count; i++)
                {
                    if (GetRelocated(array[i]) is string path)
                        array[i] = path;
                    else
                        RelocateStrings(array[i]);
                }
            }
        }

        private string? GetRelocated(JsonNode? node)
            => node is JsonValue value && value.TryGetValue(out string? text) ? Relocate(text) : null;

        private bool MoveEntry(string name, Action<string> log)
        {
            string source = Path.Combine(_oldRoot, name);
            string destination = Path.Combine(_newRoot, name);

            try
            {
                if (File.Exists(source))
                    File.Move(source, destination);
                else if (Directory.Exists(source))
                    MoveDirectory(source, destination, log);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log($"{name}: {ex.Message}");
            }

            return !File.Exists(source) && !Directory.Exists(source);
        }

        private static void MoveDirectory(string source, string destination, Action<string> log)
        {
            if (!Directory.Exists(destination))
            {
                try
                {
                    Directory.Move(source, destination);
                    return;
                }
                catch (IOException ex)
                {
                    // happens between two drives, and has to be done file by file
                    log($"{source}: {ex.Message}");
                }

                Directory.CreateDirectory(destination);
            }

            foreach (string file in Directory.GetFiles(source))
            {
                try
                {
                    File.Move(file, Path.Combine(destination, Path.GetFileName(file)));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    log($"{file}: {ex.Message}");
                }
            }

            foreach (string directory in Directory.GetDirectories(source))
            {
                // what's behind a link belongs to somewhere else
                if (!File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                    MoveDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)), log);
            }

            if (!Directory.EnumerateFileSystemEntries(source).Any())
                Directory.Delete(source);
        }
    }
}
