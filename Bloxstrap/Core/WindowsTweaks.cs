namespace Bloxstrap.Core
{
    /// <summary>
    /// Edição dos valores de texto que o Windows guarda por executável, sem apagar o que já existe neles.
    /// </summary>
    public static class WindowsTweaks
    {
        public const string GpuPreferenceKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        public const string CompatLayersKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

        private const string GpuPreferenceName = "GpuPreference";
        private const string FullscreenLayer = "DISABLEDXMAXIMIZEDWINDOWEDMODE";

        /// <returns>O novo valor, ou null se não sobrou nada e o valor deve ser removido.</returns>
        public static string? SetHighPerformanceGpu(string? current, bool enabled)
        {
            var entries = (current ?? "")
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => !x.StartsWith(GpuPreferenceName + "=", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (enabled)
                entries.Insert(0, $"{GpuPreferenceName}=2");

            return entries.Count == 0 ? null : String.Join(';', entries) + ";";
        }

        /// <returns>O novo valor, ou null se não sobrou nada e o valor deve ser removido.</returns>
        public static string? SetFullscreenOptimizationsDisabled(string? current, bool disabled)
        {
            var layers = (current ?? "")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(x => x != "~" && !x.Equals(FullscreenLayer, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (disabled)
                layers.Add(FullscreenLayer);

            return layers.Count == 0 ? null : "~ " + String.Join(' ', layers);
        }
    }
}
