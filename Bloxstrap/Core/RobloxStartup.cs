namespace Bloxstrap.Core
{
    /// <summary>
    /// O registro que o Roblox cria é o sinal de que ele abriu
    /// </summary>
    public static class RobloxStartup
    {
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan Slow = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Limit = TimeSpan.FromMinutes(3);

        /// <summary>Depois que o processo some, porque quem cria o registro pode ser outro que ele abriu</summary>
        private static readonly TimeSpan Grace = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Num PC lento, ou logo depois de ligar, isso passa fácil de 15 segundos. Só é falha se o Roblox fechar.
        /// </summary>
        /// <returns>null se ele não abriu</returns>
        public static string? WaitForLog(Func<string?> getLog, Func<bool> isRunning, Action onSlow, Action<TimeSpan> sleep)
        {
            var gone = TimeSpan.Zero;
            bool warned = false;

            for (var waited = TimeSpan.Zero; waited < Limit; waited += Step)
            {
                if (getLog() is string log)
                    return log;

                gone = isRunning() ? TimeSpan.Zero : gone + Step;

                if (gone > Grace)
                    return null;

                if (!warned && waited >= Slow)
                {
                    warned = true;
                    onSlow();
                }

                sleep(Step);
            }

            return getLog();
        }

        /// <summary>O registro de um Roblox que não foi aberto por nós</summary>
        public static string? FindLog(IEnumerable<(string Name, DateTime CreatedUtc)> files, DateTime startedUtc) =>
            files.Where(x => IsLog(x.Name, false) && x.CreatedUtc >= startedUtc.AddSeconds(-1))
                .OrderByDescending(x => x.CreatedUtc)
                .Select(x => x.Name)
                .FirstOrDefault();

        /// <summary>O Studio e o programa que envia os erros gravam na mesma pasta</summary>
        public static bool IsLog(string fileName, bool studio) =>
            !fileName.Contains("CrashHandler") && !fileName.Contains(studio ? "_Player_" : "_Studio_");
    }
}
