namespace Bloxstrap.Core
{
    public static class WindowTitle
    {
        private static readonly Regex GamePattern = new(@"\{(jogo|game)\}", RegexOptions.IgnoreCase);

        /// <param name="game">null fora de um jogo</param>
        public static string Format(string template, string? game) => GamePattern.Replace(template, _ => game ?? "Roblox");
    }
}
