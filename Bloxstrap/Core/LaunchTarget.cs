namespace Bloxstrap.Core
{
    public static class LaunchTarget
    {
        private static readonly Regex PlaceIdPattern = new(@"placeId(?:=|%3D)(\d{1,18})", RegexOptions.IgnoreCase);

        /// <returns>O jogo que o link abre, ou null se ele só abre o aplicativo</returns>
        public static long? GetPlaceId(string commandLine)
        {
            var match = PlaceIdPattern.Match(commandLine);
            return match.Success ? long.Parse(match.Groups[1].Value) : null;
        }
    }
}
