using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Bloxstrap
{
    /// <summary>
    /// Uses the high performance power plan while Roblox is open and puts the previous one back afterwards.
    /// The previous plan is kept on disk so that it can still be restored if we get killed halfway.
    /// </summary>
    internal static class PowerPlanSwitcher
    {
        private const string LOG_IDENT = "PowerPlanSwitcher";

        private const uint HighPerformancePersonality = 1;

        private static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        private static readonly Guid NoSubgroup = new("fea3413e-7e05-4911-9a71-700331f1c294");
        private static readonly Guid Personality = new("245d8541-3943-4422-b025-13a784f679b7");

        private static string PreviousPlanFile => Path.Combine(Paths.Backups, "PreviousPowerPlan.txt");

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr rootKey, out IntPtr scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr rootKey, in Guid scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr rootKey, in Guid scheme, in Guid subgroup, in Guid setting, out uint value);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        public static void Begin()
        {
            if (!App.Settings.Prop.HighPerformancePowerPlan)
                return;

            Try(() =>
            {
                Guid current = GetActive();

                // already on a high performance type of plan, which includes Ultimate Performance and copies of it
                if (current == HighPerformance || (PowerReadACValueIndex(IntPtr.Zero, current, NoSubgroup, Personality, out uint personality) == 0 && personality == HighPerformancePersonality))
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Already using a high performance plan ({current})");
                    return;
                }

                Directory.CreateDirectory(Paths.Backups);
                File.WriteAllText(PreviousPlanFile, current.ToString());

                try
                {
                    SetActive(HighPerformance);
                }
                catch
                {
                    File.Delete(PreviousPlanFile);
                    throw;
                }

                App.Logger.WriteLine(LOG_IDENT, $"Switched from {current} to high performance");
            });
        }

        public static void Restore() => Try(() =>
        {
            if (!File.Exists(PreviousPlanFile))
                return;

            // if the user picked another plan in the meantime, that choice wins
            if (Guid.TryParse(File.ReadAllText(PreviousPlanFile), out Guid previous) && GetActive() == HighPerformance)
            {
                SetActive(previous);
                App.Logger.WriteLine(LOG_IDENT, $"Restored {previous}");
            }

            File.Delete(PreviousPlanFile);
        });

        private static Guid GetActive()
        {
            Check(PowerGetActiveScheme(IntPtr.Zero, out IntPtr pointer));

            try
            {
                return Marshal.PtrToStructure<Guid>(pointer);
            }
            finally
            {
                LocalFree(pointer);
            }
        }

        private static void SetActive(Guid plan) => Check(PowerSetActiveScheme(IntPtr.Zero, plan));

        private static void Check(uint error)
        {
            if (error != 0)
                throw new Win32Exception((int)error);
        }

        private static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to change the power plan");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
