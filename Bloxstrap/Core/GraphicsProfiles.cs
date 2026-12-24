namespace Bloxstrap.Core
{
    public enum GraphicsProfile
    {
        LowEnd,
        Balanced,
        Quality
    }

    /// <summary>
    /// Conjuntos prontos feitos só com flags aceitas pelo Roblox Player.
    /// </summary>
    public static class GraphicsProfiles
    {
        /// <summary>Flags controladas pelos perfis. Aplicar um perfil limpa estas e não toca nas outras.</summary>
        public static readonly IReadOnlyList<string> ManagedFlags = new[]
        {
            "DFFlagTextureQualityOverrideEnabled",
            "DFIntTextureQualityOverride",
            "FIntDebugForceMSAASamples",
            "DFIntDebugFRMQualityLevelOverride",
            "FFlagDebugSkyGray",
            "DFFlagDebugPauseVoxelizer",
            "FIntFRMMaxGrassDistance",
            "FIntFRMMinGrassDistance",
            "DFFlagDisableDPIScale"
        };

        public static IReadOnlyDictionary<string, string> Get(GraphicsProfile profile) => profile switch
        {
            GraphicsProfile.LowEnd => new Dictionary<string, string>
            {
                { "DFFlagTextureQualityOverrideEnabled", "True" },
                { "DFIntTextureQualityOverride", "0" },
                { "FIntDebugForceMSAASamples", "1" },
                { "DFIntDebugFRMQualityLevelOverride", "1" },
                { "FFlagDebugSkyGray", "True" },
                { "DFFlagDebugPauseVoxelizer", "True" },
                { "FIntFRMMaxGrassDistance", "0" },
                { "FIntFRMMinGrassDistance", "0" }
            },
            GraphicsProfile.Balanced => new Dictionary<string, string>
            {
                { "DFFlagTextureQualityOverrideEnabled", "True" },
                { "DFIntTextureQualityOverride", "1" },
                { "FIntDebugForceMSAASamples", "1" },
                { "FIntFRMMaxGrassDistance", "0" },
                { "FIntFRMMinGrassDistance", "0" }
            },
            GraphicsProfile.Quality => new Dictionary<string, string>
            {
                { "DFFlagTextureQualityOverrideEnabled", "True" },
                { "DFIntTextureQualityOverride", "3" },
                { "FIntDebugForceMSAASamples", "4" },
                { "DFFlagDisableDPIScale", "True" }
            },
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };
    }
}
