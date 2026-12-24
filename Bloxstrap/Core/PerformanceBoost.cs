namespace Bloxstrap.Core
{
    /// <summary>Tudo que o modo turbo mexe</summary>
    public class BoostValues
    {
        /// <summary>Quais opções o modo turbo já conhecia. A 1.5.4 não gravava isto.</summary>
        public int Version { get; set; } = 1;

        /// <summary>Nulo quando foi guardado por uma versão que não mexia nisto</summary>
        public bool? ActivityTracking { get; set; }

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

        public const int CurrentVersion = 2;

        private static readonly string[] RendererFlags =
        {
            "FFlagDebugGraphicsPreferD3D11",
            "FFlagDebugGraphicsPreferVulkan",
            "FFlagDebugGraphicsPreferOpenGL",
            "FFlagDebugGraphicsDisableDirect3D11"
        };

        public static readonly IReadOnlyList<string> ManagedFlags = GraphicsProfiles.ManagedFlags.Concat(RendererFlags).ToList();

        private const string QualityOption = "SavedQualityLevel";
        private const string FramerateOption = "FramerateCap";

        public static BoostValues Raise(BoostValues current)
        {
            var flags = current.Flags
                .Where(x => !ManagedFlags.Contains(x.Key))
                .Concat(GraphicsProfiles.Get(GraphicsProfile.LowEnd))
                .Append(new("FFlagDebugGraphicsPreferD3D11", "True"))
                .ToDictionary(x => x.Key, x => x.Value);

            return new BoostValues
            {
                Version = CurrentVersion,

                // cada uma destas obriga o NINJAX a ficar aberto junto com o jogo, gastando memória
                ActivityTracking = false,
                PowerPlan = false,
                LowerBackground = false,
                TrimMemory = false,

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
            before.Version = CurrentVersion;
            before.ActivityTracking ??= now.ActivityTracking;

            foreach (string name in RendererFlags)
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

            if (current.FramerateCap == 0 && RobloxClientSettings.GetValue(xml, FramerateOption) is string cap)
                current.GameOptions.TryAdd(FramerateOption, cap);

            return current;
        }
    }
}
