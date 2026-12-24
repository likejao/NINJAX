namespace Bloxstrap.Core
{
    /// <summary>
    /// O Roblox soma a imagem da lua ao céu em vez de pôr uma por cima da outra. Por isso a original é um JPG de fundo preto,
    /// e nada na lua consegue ficar mais escuro do que o céu atrás dela.
    /// </summary>
    public static class MoonImage
    {
        private const int Small = 512;
        private const int Large = 1024;

        /// <summary>Lado do quadrado em que a imagem é gravada</summary>
        public static int GetSize(int width, int height) => Math.Max(width, height) <= Small ? Small : Large;

        /// <summary>Como ela fica no céu, para mostrar antes de abrir o jogo</summary>
        /// <param name="pixels">BGRA, sem a opacidade multiplicada</param>
        public static byte[] AddToSky(byte[] pixels, Rgb sky)
        {
            byte[] result = new byte[pixels.Length];

            for (int i = 0; i + 3 < pixels.Length; i += 4)
            {
                int alpha = pixels[i + 3];

                result[i] = Add(sky.B, pixels[i], alpha);
                result[i + 1] = Add(sky.G, pixels[i + 1], alpha);
                result[i + 2] = Add(sky.R, pixels[i + 2], alpha);
                result[i + 3] = 255;
            }

            return result;
        }

        private static byte Add(int sky, int color, int alpha) => (byte)Math.Min(255, sky + color * alpha / 255);
    }
}
