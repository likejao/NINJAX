namespace Bloxstrap.Core
{
    /// <summary>Tudo que o modo turbo mexe</summary>
    public class BoostValues
    {
        /// <summary>Quais opções o modo turbo já conhecia. A 1.5.4 não gravava isto.</summary>
        public int Version { get; set; } = 1;

        /// <summary>Nulo quando foi guardado por uma versão que não mexia nisto</summary>
        public bool? ActivityTracking { get; set; }

        /// <summary>Nulo pelo mesmo motivo</summary>
        public bool? FlagManager { get; set; }

        public int FramerateCap { get; set; }
        public int CpuCores { get; set; }
        public int Priority { get; set; }
        public bool HighPerformanceGpu { get; set; }
        public bool PowerPlan { get; set; }
        public bool GameMode { get; set; }
        public bool NoRecording { get; set; }
        public bool LowerBackground { get; set; }
        public bool TrimMemory { get; set; }
        public Dictionary<string, string> GameOptions { get; set; } = new();
        public Dictionary<string, string> Flags { get; set; } = new();
    }

    /// <summary>
    /// O modo turbo: liga de uma vez tudo que alivia o PC, e guarda como estava para poder desfazer
    /// </summary>
    public static class PerformanceBoost
    {
        /// <summary>Tira um limite baixo salvo no Roblox sem fazer um PC fraco esquentar à toa</summary>
        private const int FreeFramerate = 120;

        public const int CurrentVersion = 3;

        private static readonly string[] RendererFlags =
        {
            "FFlagDebugGraphicsPreferD3D11",
            "FFlagDebugGraphicsPreferVulkan",
            "FFlagDebugGraphicsPreferOpenGL",
            "FFlagDebugGraphicsDisableDirect3D11"
        };

        /// <summary>
        /// A distância em que as peças montadas trocam para a versão com menos detalhe. Zero troca sempre, então sobra
        /// menos coisa para desenhar quando a câmera gira ou o mapa passa rápido.
        /// </summary>
        private static readonly string[] DetailFlags =
        {
            "DFIntCSGLevelOfDetailSwitchingDistance",
            "DFIntCSGLevelOfDetailSwitchingDistanceL12",
            "DFIntCSGLevelOfDetailSwitchingDistanceL23",
            "DFIntCSGLevelOfDetailSwitchingDistanceL34"
        };

        public static readonly IReadOnlyList<string> ManagedFlags = GraphicsProfiles.ManagedFlags.Concat(RendererFlags).Concat(DetailFlags).ToList();

        private const string QualityOption = "SavedQualityLevel";

        public static BoostValues Raise(BoostValues current)
        {
            var flags = current.Flags
                .Where(x => !ManagedFlags.Contains(x.Key))
                .Concat(GraphicsProfiles.Get(GraphicsProfile.LowEnd))
                .Append(new("FFlagDebugGraphicsPreferD3D11", "True"))
                .Concat(DetailFlags.Select(x => new KeyValuePair<string, string>(x, "0")))
                .ToDictionary(x => x.Key, x => x.Value);

            return new BoostValues
            {
                Version = CurrentVersion,

                // cada uma destas obriga o NINJAX a ficar aberto junto com o jogo, gastando memória
                ActivityTracking = false,
                PowerPlan = false,
                LowerBackground = false,
                TrimMemory = false,

                // desligado, o Roblox abriria sem nenhuma das flags daqui
                FlagManager = true,

                FramerateCap = Math.Max(current.FramerateCap, FreeFramerate),
                Priority = Math.Max(current.Priority, 1),
                CpuCores = 0,
                HighPerformanceGpu = true,
                GameMode = true,
                NoRecording = true,
                GameOptions = new(current.GameOptions) { [QualityOption] = "1" },
                Flags = flags
            };
        }

        /// <summary>
        /// Anota o que uma versão antiga do modo turbo não anotou, porque ela não mexia
        /// </summary>
        public static BoostValues Complete(BoostValues before, BoostValues now)
        {
            // o que a versão dela já mexia não é mais escolha da pessoa, é do próprio turbo
            var added = (before.Version < 2 ? RendererFlags : Enumerable.Empty<string>()).Concat(DetailFlags);

            before.Version = CurrentVersion;
            before.ActivityTracking ??= now.ActivityTracking;
            before.FlagManager ??= now.FlagManager;

            foreach (string name in added)
            {
                if (now.Flags.TryGetValue(name, out string? value))
                    before.Flags.TryAdd(name, value);
            }

            return before;
        }

        /// <summary>
        /// O Roblox grava a qualidade e o limite no arquivo dele. Sem anotar os de antes, desfazer deixaria os do turbo lá.
        /// </summary>
        public static BoostValues RememberRoblox(BoostValues current, string? xml)
        {
            if (xml is null)
                return current;

            if (RobloxClientSettings.GetValue(xml, QualityOption) is string quality)
                current.GameOptions.TryAdd(QualityOption, quality);

            // -1 é o padrão do Roblox
            if (current.FramerateCap == 0)
                current.GameOptions.TryAdd(RobloxClientSettings.FramerateCap, RobloxClientSettings.GetValue(xml, RobloxClientSettings.FramerateCap) ?? "-1");

            return current;
        }
    }
}
