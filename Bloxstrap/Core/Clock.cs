namespace Bloxstrap.Core
{
    public enum ScreenCorner
    {
        BottomLeft,
        BottomRight,
        TopLeft,
        TopRight
    }

    public class ClockConfig
    {
        public bool Enabled { get; set; } = false;
        public bool ShowSession { get; set; } = true;
        public ScreenCorner Corner { get; set; } = ScreenCorner.BottomLeft;
        public int Size { get; set; } = 16;
    }

    public static class ClockText
    {
        /// <param name="joined">Quando entrou no jogo, ou null fora de um</param>
        public static string Format(DateTime now, DateTime? joined)
        {
            string text = now.ToString("HH:mm");

            if (joined is not DateTime start || start > now)
                return text;

            var time = now - start;
            return time.TotalHours >= 1 ? $"{text}  ·  {(int)time.TotalHours} h {time.Minutes:00} min" : $"{text}  ·  {time.Minutes} min";
        }
    }
}
