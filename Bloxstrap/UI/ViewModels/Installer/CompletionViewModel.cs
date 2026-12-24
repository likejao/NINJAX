using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Resources;

using Microsoft.Win32;

namespace Bloxstrap.UI.ViewModels.Installer
{
    public class CompletionViewModel
    {
        // Roblox only comes already installed when everything was moved from Bloxstrash
        public string Text => App.IsPlayerInstalled ? Strings.Installer_Completion_Legacy_Text : Strings.Installer_Completion_Text;

        public string LaunchTitle => App.IsPlayerInstalled ? Strings.LaunchMenu_LaunchRoblox : Strings.Installer_Completion_Launch_Title;

        public ICommand LaunchSettingsCommand => new RelayCommand(LaunchSettings);

        public ICommand LaunchRobloxCommand => new RelayCommand(LaunchRoblox);

        public event EventHandler<NextAction>? CloseWindowRequest;

        private void LaunchSettings() => CloseWindowRequest?.Invoke(this, NextAction.LaunchSettings);

        private void LaunchRoblox() => CloseWindowRequest?.Invoke(this, NextAction.LaunchRoblox);
    }
}
