namespace Bloxstrap.Core
{
    /// <summary>
    /// Decide se vale a pena voltar ao servidor depois de sair dele.
    /// </summary>
    public static class RejoinPolicy
    {
        // 1 e 278 são inatividade, 277 é conexão perdida. Sair por conta própria é 285, e ser expulso é 267.
        private static readonly int[] Reasons = { 1, 277, 278 };

        // com a internet caindo o tempo todo, o jogo ficaria abrindo e fechando sem parar
        private static readonly TimeSpan MinimumSession = TimeSpan.FromMinutes(1);

        private static readonly Regex ReasonPattern = new(@"Sending disconnect with reason: (\d{1,6})");

        public static int? ParseReason(string logMessage)
        {
            var match = ReasonPattern.Match(logMessage);
            return match.Success ? int.Parse(match.Groups[1].Value) : null;
        }

        /// <param name="link">Por onde a pessoa entrou, se foi pelo link de um servidor privado</param>
        /// <returns>null quando não há como voltar para o mesmo servidor</returns>
        public static string? GetUri(long placeId, string jobId, bool isPrivate, PrivateServerLink? link)
            => link is not null ? link.LaunchUri
            : isPrivate ? null
            : $"roblox://experiences/start?placeId={placeId}&gameInstanceId={jobId}";

        public static bool ShouldRejoin(int? reason, TimeSpan timeInGame)
            => reason is int code && Reasons.Contains(code) && timeInGame >= MinimumSession;
    }
}
