namespace Bloxstrap.Core
{
    /// <summary>
    /// Arquivo de configurações que o próprio Roblox grava (o mesmo que o menu do jogo altera).
    /// </summary>
    public static class RobloxClientSettings
    {
        private static readonly Regex FileNamePattern = new(@"^GlobalBasicSettings_(\d+)\.xml$", RegexOptions.IgnoreCase);

        /// <summary>Encontra o arquivo mais novo, ignorando o do Studio.</summary>
        public static string? FindFile(string robloxDirectory)
        {
            if (!Directory.Exists(robloxDirectory))
                return null;

            return Directory.GetFiles(robloxDirectory, "GlobalBasicSettings_*.xml")
                .Select(path => (path, match: FileNamePattern.Match(Path.GetFileName(path))))
                .Where(x => x.match.Success)
                .OrderByDescending(x => int.Parse(x.match.Groups[1].Value))
                .Select(x => x.path)
                .FirstOrDefault();
        }

        private static Regex GetPattern(string name) => new($@"<(?<type>bool|int|float|token) name=""{Regex.Escape(name)}"">(?<value>[^<]*)</\k<type>>");

        /// <returns>null se esta versão do Roblox não tem o campo</returns>
        public static string? GetValue(string xml, string name)
        {
            var match = GetPattern(name).Match(xml);
            return match.Success ? match.Groups["value"].Value : null;
        }

        /// <summary>Troca só os valores pedidos. O resto do arquivo sai idêntico.</summary>
        /// <param name="missing">Campos que não existem no arquivo; nenhum deles é inventado</param>
        public static string Apply(string xml, IReadOnlyDictionary<string, string> values, out List<string> missing)
        {
            missing = new();

            foreach (var pair in values)
            {
                var value = GetPattern(pair.Key).Match(xml).Groups["value"];

                if (value.Success)
                    xml = xml[..value.Index] + pair.Value + xml[(value.Index + value.Length)..];
                else
                    missing.Add(pair.Key);
            }

            return xml;
        }
    }
}
