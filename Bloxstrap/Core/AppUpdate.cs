using System.Security.Cryptography;

namespace Bloxstrap.Core
{
    /// <summary>
    /// As decisões da atualização do próprio NINJAX, que vem dos lançamentos do GitHub
    /// </summary>
    public static class AppUpdate
    {
        private static readonly string[] MenuFlags = { "-preferences", "-menu", "-settings" };

        public static bool IsNewer(string current, string tag) =>
            Parse(tag) is Version published && Parse(current) is Version installed && published > installed;

        /// <param name="digest">O "sha256:..." que o GitHub informa junto com o arquivo</param>
        public static bool IsIntact(Stream file, long size, string? digest)
        {
            if (file.Length == 0 || file.Length != size)
                return false;

            const string prefix = "sha256:";

            if (digest is null || !digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;

            using var sha256 = SHA256.Create();
            return Convert.ToHexString(sha256.ComputeHash(file)).Equals(digest[prefix.Length..], StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Como abrir a versão nova para ela continuar de onde esta parou
        /// </summary>
        /// <param name="args">Como esta foi aberta</param>
        /// <param name="studio">Nulo quando ainda não dá para saber se é o jogo ou o Studio</param>
        /// <param name="link">O que seria passado para o Roblox. Pode ter sido escolhido no menu, e aí não está em <paramref name="args"/></param>
        public static List<string> GetArguments(string[] args, bool? studio, string link)
        {
            var result = new List<string> { "-upgrade" };
            string? studioFile = null;

            for (int i = 0; i < args.Length; i++)
            {
                string flag = args[i];
                string? value = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[i + 1] : null;

                if (!flag.StartsWith('-'))
                {
                    if (flag.StartsWith("version-"))
                        result.AddRange(new[] { "-version", flag });

                    continue;
                }

                if (flag == "-studio")
                    studioFile = value;
                else if (flag != "-player" && flag != "-upgrade" && !MenuFlags.Contains(flag))
                    result.AddRange(value is null ? new[] { flag } : new[] { flag, value });

                if (value is not null)
                    i++;
            }

            if (studio is null)
                return result;

            result.Add(studio.Value ? "-studio" : "-player");

            string? target = studio.Value ? studioFile : link;

            if (!String.IsNullOrEmpty(target))
                result.Add(target);

            return result;
        }

        private static Version? Parse(string text) =>
            Version.TryParse(text.TrimStart('v'), out var version) ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0)) : null;
    }
}
