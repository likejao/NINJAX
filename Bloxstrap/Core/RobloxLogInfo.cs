namespace Bloxstrap.Core
{
    /// <summary>
    /// O que o próprio Roblox conta no registro dele sobre a placa de vídeo e a memória
    /// </summary>
    public sealed record RobloxLogInfo(string? Card, string? Renderer, int LowMemoryWarnings)
    {
        private static readonly Regex CardPattern = new(@"\[FLog::Graphics\] (?<renderer>\w+): GfxCardName (?<card>.+?) GfxCardVendor ");

        public static RobloxLogInfo Read(IEnumerable<string> lines)
        {
            string? card = null, renderer = null;
            int lowMemory = 0;

            foreach (string line in lines)
            {
                if (line.Contains("[FLog::LowMemoryWarning] Low memory warning received"))
                    lowMemory++;
                else if (card is null && CardPattern.Match(line) is { Success: true } match)
                    (card, renderer) = (match.Groups["card"].Value, match.Groups["renderer"].Value);
            }

            return new(card, renderer, lowMemory);
        }
    }
}
