namespace Bloxstrap.Core
{
    /// <summary>
    /// Diz quando soltar a memória do jogo. Fazer isso cedo ou com frequência daria travadas ao voltar para ele.
    /// </summary>
    public sealed class IdleTrimmer
    {
        private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan NextDelay = TimeSpan.FromMinutes(5);

        private DateTime? _next;

        public bool ShouldTrim(bool focused, DateTime now)
        {
            if (focused)
            {
                _next = null;
                return false;
            }

            _next ??= now + FirstDelay;

            if (now < _next)
                return false;

            _next = now + NextDelay;
            return true;
        }
    }
}
