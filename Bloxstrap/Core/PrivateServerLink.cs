namespace Bloxstrap.Core
{
    /// <summary>
    /// Link de servidor privado, em qualquer formato que o Roblox já usou. Só o código é aproveitado e o endereço é montado de novo,
    /// então nada do que vier colado junto chega à linha de comando.
    /// </summary>
    /// <param name="PlaceId">0 nos links de compartilhamento, que não dizem qual é o jogo</param>
    public sealed record PrivateServerLink(long PlaceId, string Code, bool IsShareCode)
    {
        private const string CodePattern = @"([A-Za-z0-9_-]{6,128})(?![^&+\s#""'<>)])";

        // nada antes de "roblox.com" além de um subdomínio, senão "fakeroblox.com" passaria
        private const string Site = @"(?<![\w-])(?:[\w-]+\.)*roblox\.com/(?:[a-z]{2}(?:-[a-z]{2,4})?/)?";

        private static readonly Regex SharePattern = new($@"(?:{Site}share(?:-links)?/?|roblox://navigation/share_links/?)\?([^\s#""'<>]+)", RegexOptions.IgnoreCase);
        private static readonly Regex GamePagePattern = new($@"{Site}games/(\d{{1,18}})(?:/[^\s?#]*)?\?([^\s#""'<>]+)", RegexOptions.IgnoreCase);
        private static readonly Regex LaunchPattern = new(@"^(?:roblox://|roblox-player:.*request=RequestPrivateGame)", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex ShareCodePattern = new($"(?:^|&)code={CodePattern}", RegexOptions.IgnoreCase);
        private static readonly Regex ServerTypePattern = new("(?:^|&)type=Server(?:&|$)", RegexOptions.IgnoreCase);
        private static readonly Regex LinkCodePattern = new($"(?:^|[?&/])(?:privateServerLinkCode|linkCode)={CodePattern}", RegexOptions.IgnoreCase);
        private static readonly Regex PlaceIdPattern = new(@"(?:^|[?&/])placeId=(\d{1,18})(?!\d)", RegexOptions.IgnoreCase);

        /// <summary>O mesmo servidor sempre dá a mesma chave</summary>
        public string Key => IsShareCode ? $"share:{Code}" : $"{PlaceId}:{Code}";

        public string LaunchUri => IsShareCode
            ? $"roblox://navigation/share_links?code={Code}&type=Server"
            : $"roblox://experiences/start?placeId={PlaceId}&linkCode={Code}";

        /// <summary>
        /// Aceita o link sozinho ou no meio de uma mensagem, e também o que o site manda para abrir o Roblox
        /// </summary>
        public static PrivateServerLink? Parse(string? text)
        {
            if (String.IsNullOrWhiteSpace(text) || text.Length > 8192)
                return null;

            text = text.Trim();

            // às vezes um link vem codificado dentro de outro
            for (int i = 0; i < 3; i++)
            {
                if (ParseDecoded(text) is PrivateServerLink link)
                    return link;

                string decoded = Uri.UnescapeDataString(text);

                if (decoded == text)
                    break;

                text = decoded;
            }

            return null;
        }

        private static PrivateServerLink? ParseDecoded(string text)
        {
            foreach (Match match in SharePattern.Matches(text))
            {
                string query = match.Groups[1].Value;

                if (ServerTypePattern.IsMatch(query) && ShareCodePattern.Match(query) is { Success: true } code)
                    return new(0, code.Groups[1].Value, true);
            }

            foreach (Match match in GamePagePattern.Matches(text))
            {
                if (LinkCodePattern.Match(match.Groups[2].Value) is { Success: true } code)
                    return new(long.Parse(match.Groups[1].Value), code.Groups[1].Value, false);
            }

            if (LaunchPattern.IsMatch(text) && PlaceIdPattern.Match(text) is { Success: true } place && LinkCodePattern.Match(text) is { Success: true } linkCode)
                return new(long.Parse(place.Groups[1].Value), linkCode.Groups[1].Value, false);

            return null;
        }
    }
}
