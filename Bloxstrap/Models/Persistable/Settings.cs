using System.Collections.ObjectModel;

namespace Bloxstrap.Models.Persistable
{
    public class Settings
    {
        // bloxstrap configuration
        public BootstrapperStyle BootstrapperStyle { get; set; } = BootstrapperStyle.FluentDialog;
        public BootstrapperIcon BootstrapperIcon { get; set; } = BootstrapperIcon.IconBloxstrap;
        public string BootstrapperTitle { get; set; } = App.ProjectName;
        public string BootstrapperIconCustomLocation { get; set; } = "";
        public Theme Theme { get; set; } = Theme.Dark;
        public AccentMode Accent { get; set; } = AccentMode.Red;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool DeveloperMode { get; set; } = false;
        public bool CheckForUpdates { get; set; } = true;
        public bool ConfirmLaunches { get; set; } = false;
        public string Locale { get; set; } = "nil";
        public bool UseFastFlagManager { get; set; } = true;
        public bool WPFSoftwareRender { get; set; } = false;
        public bool BackgroundUpdatesEnabled { get; set; } = false;
        public bool DebugDisableVersionPackageCleanup { get; set; } = false;
        public string? SelectedCustomTheme { get; set; } = null;
        public int DownloadThreads { get; set; } = 4;

        // integration configuration
        public bool EnableActivityTracking { get; set; } = true;
        public bool UseDiscordRichPresence { get; set; } = true;
        public bool HideRPCButtons { get; set; } = true;
        public bool ShowAccountOnRichPresence { get; set; } = false;
        public string DiscordApplicationId { get; set; } = "";
        public bool SavePlayHistory { get; set; } = true;
        public bool ShowServerDetails { get; set; } = false;
        public ObservableCollection<CustomIntegration> CustomIntegrations { get; set; } = new();

        // performance configuration
        // 0 = não mexer no limite que o usuário escolheu dentro do Roblox
        public int FramerateCap { get; set; } = 0;

        /// <summary>How everything was before the turbo mode, null while it's off</summary>
        public Core.BoostValues? BeforeBoost { get; set; } = null;
        public bool PreferHighPerformanceGpu { get; set; } = false;
        public bool DisableFullscreenOptimizations { get; set; } = false;
        public RobloxPriority RobloxPriority { get; set; } = RobloxPriority.Default;
        public bool HighPerformancePowerPlan { get; set; } = false;
        public bool DisableGameRecording { get; set; } = false;
        public bool EnableGameMode { get; set; } = false;
        public bool DisableMouseAcceleration { get; set; } = false;
        public bool KeepScreenOn { get; set; } = false;
        public bool LowerBackgroundPriority { get; set; } = false;
        public string BackgroundPrograms { get; set; } = "chrome, msedge, firefox, opera, brave, steamwebhelper, EpicGamesLauncher, OneDrive";
        public bool AutoCleanLogs { get; set; } = false;

        // keyboard configuration
        public Core.KeyboardConfig Keyboard { get; set; } = new();
        public bool DisableStickyKeysShortcut { get; set; } = false;

        // mod preset configuration
        public bool UseDisableAppPatch { get; set; } = false;

        // jogo
        /// <summary>Only what the user changed, by the name that Roblox uses</summary>
        public Dictionary<string, string> GameOptions { get; set; } = new();
        public bool DisableRobloxBackground { get; set; } = false;
        public bool AutoRejoin { get; set; } = false;
        public string GameWindowTitle { get; set; } = "";
        public Core.UpdateMode UpdateMode { get; set; } = Core.UpdateMode.Always;
        public string PinnedVersion { get; set; } = "";
        /// <summary>Flag profile to use in each game, by place id</summary>
        public Dictionary<long, string> GameFlagProfiles { get; set; } = new();

        // tela
        public Core.CrosshairConfig Crosshair { get; set; } = new();
        public Core.ClockConfig Clock { get; set; } = new();
        public int ScreenSaturation { get; set; } = 100;
        public int ScreenContrast { get; set; } = 100;
        public int ScreenTemperature { get; set; } = 0;
        public string GameResolution { get; set; } = "";

        // desempenho
        public int CpuCores { get; set; } = 0;
        public bool TrimMemoryOutOfFocus { get; set; } = false;
        public bool CloseCrashHandler { get; set; } = false;

        // aparência
        public string CustomAccent { get; set; } = "#7C3AED";
        public string BackgroundImage { get; set; } = "";
        public int BackgroundImageOpacity { get; set; } = 25;
        public bool MenuAnimations { get; set; } = true;

        private bool HasScreenEffects => Crosshair.Enabled || Clock.Enabled || !Core.ScreenColors.IsNeutral(ScreenSaturation, ScreenContrast, ScreenTemperature);

        /// <summary>
        /// Something here only works with the watcher running, even without activity tracking
        /// </summary>
        [JsonIgnore]
        public bool NeedsWatcher => HighPerformancePowerPlan || DisableMouseAcceleration || KeepScreenOn || LowerBackgroundPriority || DisableStickyKeysShortcut || Keyboard.Enabled
            || HasScreenEffects || GameResolution.Length != 0 || GameWindowTitle.Length != 0 || TrimMemoryOutOfFocus || CloseCrashHandler
            || CustomIntegrations.Any(x => x.Enabled && Core.CompanionSchedule.NeedsWatcher(x.OpenAt));
    }
}
