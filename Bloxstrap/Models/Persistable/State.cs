namespace Bloxstrap.Models.Persistable
{
    public class State
    {
        public bool PromptWebView2Install { get; set; } = true;

        public bool ForceReinstall { get; set; } = false;

        /// <summary>O ajuste de GPU foi colocado por nós, então podemos removê-lo</summary>
        public bool GpuPreferenceApplied { get; set; } = false;

        /// <summary>O ajuste de tela cheia foi colocado por nós, então podemos removê-lo</summary>
        public bool FullscreenOptimizationsApplied { get; set; } = false;

        /// <summary>Valores do registro de antes de mexermos. null = o valor não existia</summary>
        public Dictionary<string, int?> PreviousRegistryValues { get; set; } = new();

        public WindowState SettingsWindow { get; set; } = new();
    }
}
