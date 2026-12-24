using System.Globalization;

namespace Bloxstrap.Core
{
    public readonly record struct Rgb(byte R, byte G, byte B)
    {
        private static readonly Regex Pattern = new(@"^#?(?:[0-9a-f]{3}|[0-9a-f]{6})$", RegexOptions.IgnoreCase);

        public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

        public static bool TryParse(string? text, out Rgb color)
        {
            color = default;
            text = text?.Trim() ?? "";

            if (!Pattern.IsMatch(text))
                return false;

            text = text.TrimStart('#');

            if (text.Length == 3)
                text = String.Concat(text.Select(x => $"{x}{x}"));

            int value = int.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            color = new((byte)(value >> 16), (byte)(value >> 8), (byte)value);

            return true;
        }

        public Rgb Mix(Rgb other, double amount)
        {
            byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
            return new(Channel(R, other.R), Channel(G, other.G), Channel(B, other.B));
        }

        private double GetLuminance()
        {
            static double Linear(byte value)
            {
                double x = value / 255.0;
                return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);
        }

        /// <summary>Contraste entre duas cores, de 1 a 21. Texto precisa de pelo menos 4,5.</summary>
        public static double Contrast(Rgb a, Rgb b)
        {
            double x = a.GetLuminance() + 0.05, y = b.GetLuminance() + 0.05;
            return Math.Max(x, y) / Math.Min(x, y);
        }
    }

    /// <summary>
    /// Tons que uma cor escolhida pelo usuário precisa ter para continuar legível em qualquer tema.
    /// </summary>
    /// <param name="Fill">Fundo dos botões, igual à cor escolhida</param>
    /// <param name="OnFill">Texto em cima do botão</param>
    /// <param name="Text">A cor clareada ou escurecida até dar para ler no fundo da janela</param>
    public sealed record AccentPalette(Rgb Fill, Rgb OnFill, Rgb Text, Rgb TextHover)
    {
        private const double MinimumContrast = 4.5;

        private static readonly Rgb White = new(0xFF, 0xFF, 0xFF);
        private static readonly Rgb Black = new(0, 0, 0);
        private static readonly Rgb DarkBackground = new(0x20, 0x20, 0x20);
        private static readonly Rgb LightBackground = new(0xF3, 0xF3, 0xF3);

        public static AccentPalette From(Rgb color, bool dark)
        {
            Rgb background = dark ? DarkBackground : LightBackground, target = dark ? White : Black;

            double amount = 0;

            while (Rgb.Contrast(color.Mix(target, amount), background) < MinimumContrast)
                amount += 0.05;

            return new(
                color,
                Rgb.Contrast(White, color) >= MinimumContrast ? White : Black,
                color.Mix(target, amount),
                color.Mix(target, Math.Min(amount + 0.25, 1)));
        }
    }
}
