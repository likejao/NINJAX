namespace Bloxstrap.Core
{
    public enum TimeUnit
    {
        Now,
        Minutes,
        Hours,
        Yesterday,
        Days,
        Date
    }

    public static class RelativeTime
    {
        /// <summary>Quanto tempo faz, do jeito que uma pessoa diria. Quem chama escolhe as palavras.</summary>
        public static (TimeUnit Unit, int Count) Get(DateTime now, DateTime then)
        {
            var elapsed = now - then;
            int days = (now.Date - then.Date).Days;

            if (elapsed < TimeSpan.FromMinutes(1))
                return (TimeUnit.Now, 0);

            if (elapsed < TimeSpan.FromHours(1))
                return (TimeUnit.Minutes, (int)elapsed.TotalMinutes);

            if (days == 0)
                return (TimeUnit.Hours, (int)elapsed.TotalHours);

            return days switch
            {
                1 => (TimeUnit.Yesterday, 0),
                < 7 => (TimeUnit.Days, days),
                _ => (TimeUnit.Date, 0)
            };
        }
    }
}
