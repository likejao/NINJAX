namespace Bloxstrap.Core
{
    /// <summary>
    /// Perfis de FastFlags com nome, um JSON por perfil.
    /// </summary>
    public sealed class FlagProfileStore
    {
        private readonly string _directory;

        public FlagProfileStore(string directory) => _directory = directory;

        public static bool IsValidName(string? name)
            => !String.IsNullOrWhiteSpace(name)
            && name.Length <= 60
            && name == name.Trim()
            && !name.EndsWith('.')
            && name.All(x => Char.IsLetterOrDigit(x) || " ._-()".Contains(x))
            && !Regex.IsMatch(name, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase);

        public List<string> List()
            => Directory.Exists(_directory)
                ? Directory.GetFiles(_directory, "*.json").Select(x => Path.GetFileNameWithoutExtension(x)).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList()
                : new();

        public bool Exists(string name) => File.Exists(GetPath(name));

        public void Save(string name, IReadOnlyDictionary<string, object> flags)
        {
            var values = flags.ToDictionary(x => x.Key, x => x.Value.ToString()!);

            SafeFile.Write(
                GetPath(name),
                JsonSerializer.Serialize(values, new JsonSerializerOptions { WriteIndented = true }),
                Path.Combine(_directory, "Backups"));
        }

        public Dictionary<string, object> Load(string name)
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(GetPath(name)))
                ?? throw new JsonException("Profile is empty");

            return values.ToDictionary(x => x.Key, x => (object)(x.Value?.ToString() ?? ""));
        }

        public void Delete(string name) => File.Delete(GetPath(name));

        private string GetPath(string name)
        {
            if (!IsValidName(name))
                throw new ArgumentException("Invalid profile name", nameof(name));

            return Path.Combine(_directory, name + ".json");
        }
    }
}
