namespace Bloxstrap.Core
{
    public enum UpdateMode
    {
        Always,
        Ask,
        Never
    }

    public static class VersionChoice
    {
        private static readonly Regex GuidPattern = new(@"^version-[0-9a-f]{16}$");

        public static bool IsValid(string version) => GuidPattern.IsMatch(version.Trim());

        /// <param name="pinned">Versão escolhida pelo usuário, que vale mais que tudo. Vazio se não há uma.</param>
        /// <param name="installed">Vazio se o Roblox não está instalado, e aí não há o que escolher</param>
        public static string Choose(UpdateMode mode, string pinned, string installed, string latest, Func<bool> ask)
        {
            if (IsValid(pinned))
                return pinned.Trim();

            if (installed.Length == 0 || installed == latest || mode == UpdateMode.Always)
                return latest;

            return mode == UpdateMode.Ask && ask() ? latest : installed;
        }
    }
}
