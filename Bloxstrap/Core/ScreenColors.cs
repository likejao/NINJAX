namespace Bloxstrap.Core
{
    /// <summary>
    /// Matriz de cores da tela, no formato da API de lupa do Windows: 5 linhas de 5, em que a linha é o canal que entra,
    /// a coluna é o que sai e a última linha é somada ao resultado.
    /// </summary>
    public static class ScreenColors
    {
        // quanto cada canal pesa no brilho que a gente enxerga
        private static readonly float[] Weights = { 0.2126f, 0.7152f, 0.0722f };

        // com a temperatura no máximo, o vermelho sobe e o azul desce isto
        private const float MaximumWarmth = 0.25f;

        public static bool IsNeutral(int saturation, int contrast, int temperature) => saturation == 100 && contrast == 100 && temperature == 0;

        /// <param name="saturation">Em porcentagem. 0 é preto e branco e 100 é o normal.</param>
        /// <param name="contrast">Em porcentagem, com 100 no normal</param>
        /// <param name="temperature">De -100 (azulado) a 100 (amarelado)</param>
        public static float[] Build(int saturation, int contrast, int temperature)
        {
            float s = Math.Clamp(saturation, 0, 300) / 100f;
            float c = Math.Clamp(contrast, 50, 200) / 100f;
            float t = Math.Clamp(temperature, -100, 100) / 100f * MaximumWarmth;

            float[] gains = { 1 + t, 1, 1 - t };
            float[] matrix = new float[25];

            for (int input = 0; input < 3; input++)
            {
                for (int output = 0; output < 3; output++)
                    matrix[input * 5 + output] = (Weights[input] * (1 - s) + (input == output ? s : 0)) * c * gains[output];

                // gira em torno do cinza médio, para não clarear nem escurecer tudo
                matrix[20 + input] = 0.5f * (1 - c);
            }

            matrix[18] = 1;
            matrix[24] = 1;

            return matrix;
        }
    }
}
