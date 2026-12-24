namespace Bloxstrap.Core
{
    public enum CrosshairShape
    {
        Cross,
        CrossDot,
        Dot,
        Circle,
        CircleDot
    }

    public class CrosshairConfig
    {
        public bool Enabled { get; set; } = false;
        public CrosshairShape Shape { get; set; } = CrosshairShape.Cross;
        public string Color { get; set; } = "#FF2626";
        public int Size { get; set; } = 8;
        public int Thickness { get; set; } = 2;
        public int Gap { get; set; } = 4;
        public int Opacity { get; set; } = 100;
        public bool Outline { get; set; } = true;
    }

    public readonly record struct Bar(int X, int Y, int Width, int Height);

    /// <summary>
    /// Medidas da mira em pixels inteiros, para ela não sair borrada.
    /// </summary>
    public static class CrosshairGeometry
    {
        // o arquivo de configurações pode ter sido editado à mão
        private static int Size(CrosshairConfig config) => Math.Clamp(config.Size, 1, 200);
        private static int Thickness(CrosshairConfig config) => Math.Clamp(config.Thickness, 1, 40);
        private static int Gap(CrosshairConfig config) => Math.Clamp(config.Gap, 0, 80);

        private static bool HasCross(CrosshairShape shape) => shape is CrosshairShape.Cross or CrosshairShape.CrossDot;
        private static bool HasDot(CrosshairShape shape) => shape is CrosshairShape.Dot or CrosshairShape.CrossDot or CrosshairShape.CircleDot;
        private static bool HasRing(CrosshairShape shape) => shape is CrosshairShape.Circle or CrosshairShape.CircleDot;

        public static bool UsesSize(CrosshairShape shape) => shape != CrosshairShape.Dot;
        public static bool UsesGap(CrosshairShape shape) => HasCross(shape);

        /// <summary>
        /// Lado do quadrado que cabe a mira. Tem a mesma paridade da espessura, senão um lado ficaria um pixel maior que o outro.
        /// </summary>
        public static int GetSide(CrosshairConfig config)
        {
            int radius = (UsesSize(config.Shape) ? Size(config) : 0) + (UsesGap(config.Shape) ? Gap(config) : 0);
            int side = Math.Max(2 * radius, Thickness(config));

            return side + (side - Thickness(config)) % 2;
        }

        public static int GetRingDiameter(CrosshairConfig config) => HasRing(config.Shape) ? GetSide(config) : 0;

        public static IReadOnlyList<Bar> GetBars(CrosshairConfig config)
        {
            var bars = new List<Bar>();

            int side = GetSide(config), thickness = Thickness(config);
            int middle = (side - thickness) / 2;

            if (HasCross(config.Shape))
            {
                int length = Math.Min(Size(config), side / 2);

                bars.Add(new(middle, 0, thickness, length));
                bars.Add(new(middle, side - length, thickness, length));
                bars.Add(new(0, middle, length, thickness));
                bars.Add(new(side - length, middle, length, thickness));
            }

            if (HasDot(config.Shape))
                bars.Add(new(middle, middle, thickness, thickness));

            return bars;
        }
    }
}
