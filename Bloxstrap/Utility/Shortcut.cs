using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;
using Bloxstrap.Resources;

namespace Bloxstrap.Utility
{
    internal static class Shortcut
    {
        private static GenericTriState _loadStatus = GenericTriState.Unknown;

        public static void Create(string exePath, string exeArgs, string lnkPath)
        {
            const string LOG_IDENT = "Shortcut::Create";

            if (File.Exists(lnkPath))
                return;

            try
            {
                ShellLink.Shortcut.CreateShortcut(exePath, exeArgs, exePath, 0).WriteToFile(lnkPath);

                if (_loadStatus != GenericTriState.Successful)
                    _loadStatus = GenericTriState.Successful;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to create a shortcut for {lnkPath}!");
                App.Logger.WriteException(LOG_IDENT, ex);

                if (_loadStatus == GenericTriState.Failed)
                    return;

                _loadStatus = GenericTriState.Failed;

                Frontend.ShowMessageBox(Strings.Dialog_CannotCreateShortcuts, MessageBoxImage.Warning);
            }
        }

        /// <summary>
        /// Has Windows itself make the shortcut, replacing the one that was there
        /// </summary>
        public static void Write(string lnkPath, string target, string arguments, string icon)
        {
            var link = (IShellLinkW)new ShellLinkObject();

            link.SetPath(target);
            link.SetArguments(arguments);
            link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
            link.SetIconLocation(icon, 0);

            ((IPersistFile)link).Save(lnkPath, true);
        }

        /// <summary>
        /// The library can't read paths with accents from the shortcuts made by Windows, only from the ones made by itself
        /// </summary>
        public static string GetTarget(string lnkPath)
        {
            if (ShellLink.Shortcut.ReadFromFile(lnkPath).ExtraData?.EnvironmentVariableDataBlock?.TargetUnicode is string target)
                return Environment.ExpandEnvironmentVariables(target);

            var path = new StringBuilder(1024);
            Load(lnkPath).GetPath(path, path.Capacity, IntPtr.Zero, 0);

            return path.ToString();
        }

        /// <summary>
        /// Makes a shortcut open another program, keeping everything else about it
        /// </summary>
        public static void SetTarget(string lnkPath, string target, Func<string, string?> relocateIcon)
        {
            const uint HasLinkTargetIDList = 1;

            var shortcut = ShellLink.Shortcut.ReadFromFile(lnkPath);

            if (((uint)shortcut.LinkFlags & HasLinkTargetIDList) != 0)
            {
                // Windows keeps more in there than the library knows about, such as what the taskbar uses to group windows
                var link = Load(lnkPath);
                var icon = new StringBuilder(1024);

                link.GetIconLocation(icon, icon.Capacity, out int index);
                link.SetPath(target);

                if (relocateIcon(icon.ToString()) is string newIcon)
                    link.SetIconLocation(newIcon, index);

                ((IPersistFile)link).Save(lnkPath, true);

                if (GetTarget(lnkPath).Equals(target, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            string oldIcon = shortcut.StringData?.IconLocation ?? target;

            ShellLink.Shortcut
                .CreateShortcut(target, shortcut.StringData?.CommandLineArguments ?? "", relocateIcon(oldIcon) ?? oldIcon, shortcut.IconIndex)
                .WriteToFile(lnkPath);
        }

        private static IShellLinkW Load(string lnkPath)
        {
            const int STGM_READWRITE = 2;

            var link = (IShellLinkW)new ShellLinkObject();
            ((IPersistFile)link).Load(lnkPath, STGM_READWRITE);

            return link;
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLinkObject { }

        // the order matters, and everything up to the last method we use has to be here
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr findData, uint flags);
            void GetIDList(out IntPtr idList);
            void SetIDList(IntPtr idList);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int showCommand);
            void SetShowCmd(int showCommand);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }
    }
}
