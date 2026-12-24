namespace Bloxstrap.Core
{
    public enum HeavyOption
    {
        Quality,
        Antialiasing,
        Textures
    }

    /// <summary>
    /// Acha o que está forçando o gráfico para cima. Brilho e partícula cobrem a tela várias vezes, e aí cada uma destas
    /// opções multiplica o trabalho da placa.
    /// </summary>
    public static class GraphicsLoad
    {
        private const string QualityFlag = "DFIntDebugFRMQualityLevelOverride";
        private const string AntialiasingFlag = "FIntDebugForceMSAASamples";
        private const string TextureSwitchFlag = "DFFlagTextureQualityOverrideEnabled";
        private const string TextureFlag = "DFIntTextureQualityOverride";

        // a flag vai de 1 a 21 e a barra do menu do Roblox de 1 a 10
        private const int HeavyQuality = 15;
        private const int HeavySlider = 8;
        private const int LightQuality = 7;

        /// <param name="savedQuality">A barra do menu do Roblox, que só vale sem a flag. Zero é o automático.</param>
        public static IReadOnlyList<HeavyOption> Find(IReadOnlyDictionary<string, string> flags, string? savedQuality)
        {
            var found = new List<HeavyOption>();

            if (GetNumber(flags, QualityFlag) is int quality ? quality >= HeavyQuality : int.TryParse(savedQuality, out int slider) && slider >= HeavySlider)
                found.Add(HeavyOption.Quality);

            if (GetNumber(flags, AntialiasingFlag) >= 4)
                found.Add(HeavyOption.Antialiasing);

            if (GetNumber(flags, TextureFlag) >= 3 && flags.TryGetValue(TextureSwitchFlag, out string? enabled) && enabled.Equals("True", StringComparison.OrdinalIgnoreCase))
                found.Add(HeavyOption.Textures);

            return found;
        }

        /// <summary>Um meio-termo para quem não quer o modo turbo. O que já era leve fica como está.</summary>
        public static Dictionary<string, string> Lighten(IReadOnlyDictionary<string, string> flags)
        {
            var light = new Dictionary<string, string>(flags);

            if (!(GetNumber(flags, QualityFlag) < LightQuality))
                light[QualityFlag] = LightQuality.ToString();

            if (GetNumber(flags, AntialiasingFlag) > 1)
                light[AntialiasingFlag] = "1";

            if (GetNumber(flags, TextureFlag) >= 3)
                light[TextureFlag] = "1";

            return light;
        }

        private static int? GetNumber(IReadOnlyDictionary<string, string> flags, string name)
            => flags.TryGetValue(name, out string? text) && int.TryParse(text, out int value) ? value : null;
    }
}
