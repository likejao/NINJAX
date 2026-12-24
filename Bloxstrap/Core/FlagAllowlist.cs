namespace Bloxstrap.Core
{
    /// <summary>
    /// Flags que o Roblox Player aceita localmente. Fora desta lista o Player ignora; o Studio não usa a lista.
    /// https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569
    /// </summary>
    public static class FlagAllowlist
    {
        /// <summary>Data da cópia da lista. O Roblox pode mudar a lista sem aviso.</summary>
        public const string SnapshotDate = "2026-08-01";

        public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal)
        {
            "DFIntCSGLevelOfDetailSwitchingDistance",
            "DFIntCSGLevelOfDetailSwitchingDistanceL12",
            "DFIntCSGLevelOfDetailSwitchingDistanceL23",
            "DFIntCSGLevelOfDetailSwitchingDistanceL34",
            "FFlagHandleAltEnterFullscreenManually",
            "DFFlagTextureQualityOverrideEnabled",
            "DFIntTextureQualityOverride",
            "FIntDebugForceMSAASamples",
            "DFFlagDisableDPIScale",
            "FFlagDebugGraphicsPreferD3D11",
            "FFlagDebugSkyGray",
            "DFFlagDebugPauseVoxelizer",
            "DFIntDebugFRMQualityLevelOverride",
            "FIntFRMMaxGrassDistance",
            "FIntFRMMinGrassDistance",
            "FFlagDebugGraphicsPreferVulkan",
            "FFlagDebugGraphicsPreferOpenGL",
            "FIntGrassMovementReducedMotionFactor"
        };

        public static bool IsAccepted(string name) => Names.Contains(name);
    }
}
