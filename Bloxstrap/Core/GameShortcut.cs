namespace Bloxstrap.Core
{
    public static class GameShortcut
    {
        private const int MaximumLength = 80;

        // o Windows não aceita estes, e o Linux dos testes aceitaria
        private static readonly Regex InvalidCharacters = new(@"[<>:""/\\|?*\x00-\x1F]");

        private static readonly Regex ReservedNames = new(@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$", RegexOptions.IgnoreCase);

        /// <summary>Nome do jogo sem o que não pode num nome de arquivo</summary>
        public static string GetFileName(string? gameName, long placeId)
        {
            string name = InvalidCharacters.Replace(gameName ?? "", m => m.Value == ":" ? " -" : "");

            name = Regex.Replace(name, @"\s+", " ").Trim();
            name = name[..Math.Min(name.Length, MaximumLength)].TrimEnd(' ', '.');

            return name.Length == 0 || ReservedNames.IsMatch(name) ? $"Roblox {placeId}" : name;
        }
    }
}
