using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class PerformanceViewModel : NotifyPropertyChangedViewModel
    {
        public IReadOnlyDictionary<int, string> FramerateCaps { get; }

        public IReadOnlyDictionary<int, string> CoreLimits { get; }

        public string JunkUsage { get; private set; } = Strings.Common_Loading;

        public ICommand CleanCommand => new AsyncRelayCommand(Clean);

        public PerformanceViewModel()
        {
            var caps = new SortedDictionary<int, string> { [0] = Strings.Menu_Performance_FramerateCap_Unchanged };

            foreach (int cap in new[] { 30, 60, 75, 120, 144, 165, 180, 240 })
                caps[cap] = $"{cap} FPS";

            // keep a value typed by hand into the settings file
            if (!caps.ContainsKey(FramerateCap))
                caps[FramerateCap] = $"{FramerateCap} FPS";

            FramerateCaps = caps;

            int total = Environment.ProcessorCount;
            var limits = new SortedDictionary<int, string> { [0] = Strings.Menu_Performance_Cores_All };

            for (int count = 2; count < total; count += 2)
                limits[count] = String.Format(Strings.Menu_Performance_Cores_Count, count, total);

            // written by hand in the settings file
            limits.TryAdd(CpuCores, String.Format(Strings.Menu_Performance_Cores_Count, CpuCores, total));

            CoreLimits = limits;

            _ = UpdateJunkUsage();
        }

        public bool IsBoosted => App.Settings.Prop.BeforeBoost is not null;

        public Visibility BoostVisibility => IsBoosted ? Visibility.Collapsed : Visibility.Visible;

        public Visibility UndoBoostVisibility => IsBoosted ? Visibility.Visible : Visibility.Collapsed;

        public ICommand BoostCommand => new RelayCommand(() =>
        {
            var before = PerformanceBoost.RememberRoblox(PerformanceTweaks.GetBoostValues(), PerformanceTweaks.ReadRobloxSettings());

            PerformanceTweaks.SetBoostValues(PerformanceBoost.Raise(before));
            App.Settings.Prop.BeforeBoost = before;
            RefreshAll();

            Frontend.ShowMessageBox(String.Format(Strings.Menu_Performance_Boost_Done, App.ProjectName), MessageBoxImage.Information);
        });

        public ICommand UndoBoostCommand => new RelayCommand(() =>
        {
            if (App.Settings.Prop.BeforeBoost is BoostValues before)
                PerformanceTweaks.SetBoostValues(before);

            App.Settings.Prop.BeforeBoost = null;
            RefreshAll();
        });

        // an empty name means every property
        private void RefreshAll() => OnPropertyChanged("");

        public int FramerateCap
        {
            get => App.Settings.Prop.FramerateCap;
            set => App.Settings.Prop.FramerateCap = value;
        }

        public bool PreferHighPerformanceGpu
        {
            get => App.Settings.Prop.PreferHighPerformanceGpu;
            set => App.Settings.Prop.PreferHighPerformanceGpu = value;
        }

        public bool DisableFullscreenOptimizations
        {
            get => App.Settings.Prop.DisableFullscreenOptimizations;
            set => App.Settings.Prop.DisableFullscreenOptimizations = value;
        }

        public IEnumerable<RobloxPriority> Priorities { get; } = Enum.GetValues<RobloxPriority>();

        public RobloxPriority Priority
        {
            get => App.Settings.Prop.RobloxPriority;
            set => App.Settings.Prop.RobloxPriority = value;
        }

        public int CpuCores
        {
            // may have come from another PC with more of them
            get => App.Settings.Prop.CpuCores < Environment.ProcessorCount ? App.Settings.Prop.CpuCores : 0;
            set => App.Settings.Prop.CpuCores = value;
        }

        public bool TrimMemoryOutOfFocus
        {
            get => App.Settings.Prop.TrimMemoryOutOfFocus;
            set => App.Settings.Prop.TrimMemoryOutOfFocus = value;
        }

        public bool CloseCrashHandler
        {
            get => App.Settings.Prop.CloseCrashHandler;
            set => App.Settings.Prop.CloseCrashHandler = value;
        }

        public bool HighPerformancePowerPlan
        {
            get => App.Settings.Prop.HighPerformancePowerPlan;
            set => App.Settings.Prop.HighPerformancePowerPlan = value;
        }

        public bool EnableGameMode
        {
            get => App.Settings.Prop.EnableGameMode;
            set => App.Settings.Prop.EnableGameMode = value;
        }

        public bool DisableGameRecording
        {
            get => App.Settings.Prop.DisableGameRecording;
            set => App.Settings.Prop.DisableGameRecording = value;
        }

        public bool DisableMouseAcceleration
        {
            get => App.Settings.Prop.DisableMouseAcceleration;
            set => App.Settings.Prop.DisableMouseAcceleration = value;
        }

        public bool KeepScreenOn
        {
            get => App.Settings.Prop.KeepScreenOn;
            set => App.Settings.Prop.KeepScreenOn = value;
        }

        public bool LowerBackgroundPriority
        {
            get => App.Settings.Prop.LowerBackgroundPriority;
            set => App.Settings.Prop.LowerBackgroundPriority = value;
        }

        public string BackgroundPrograms
        {
            get => App.Settings.Prop.BackgroundPrograms;
            set => App.Settings.Prop.BackgroundPrograms = value;
        }

        public bool AutoCleanLogs
        {
            get => App.Settings.Prop.AutoCleanLogs;
            set => App.Settings.Prop.AutoCleanLogs = value;
        }

        private static string Describe(string format, CleanupResult result)
            => String.Format(format, result.Files, (result.Bytes / 1048576d).ToString("0.0", Locale.CurrentCulture));

        private async Task UpdateJunkUsage()
        {
            try
            {
                var usage = await Task.Run(PerformanceTweaks.MeasureJunk);
                JunkUsage = Describe(Strings.Menu_Performance_Clean_Usage, usage);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("PerformanceViewModel::UpdateJunkUsage", ex);
                JunkUsage = Strings.Common_NotAvailable;
            }

            OnPropertyChanged(nameof(JunkUsage));
        }

        private async Task Clean()
        {
            if (PerformanceTweaks.IsRobloxRunning)
            {
                Frontend.ShowMessageBox(Strings.Menu_Performance_Clean_RobloxRunning, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var result = await Task.Run(PerformanceTweaks.CleanJunk);
                Frontend.ShowMessageBox(Describe(Strings.Menu_Performance_Clean_Done, result), MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("PerformanceViewModel::Clean", ex);
                Frontend.ShowMessageBox(ex.Message, MessageBoxImage.Error);
            }

            await UpdateJunkUsage();
        }
    }
}
