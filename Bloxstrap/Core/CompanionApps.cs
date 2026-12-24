namespace Bloxstrap.Core
{
    /// <summary>
    /// Programas que a pessoa escolheu para abrir junto com o Roblox.
    /// </summary>
    public static class CompanionApps
    {
        private static readonly Regex ShortcutSuffix = new(@" - (?:Atalho|Shortcut)(?: \(\d+\))?$", RegexOptions.IgnoreCase);

        /// <summary>Do jeito que a pessoa chamaria: sem a pasta, a extensão e o que o Windows põe no nome dos atalhos</summary>
        public static string GetName(string path)
        {
            // Path.GetFileName só entende a barra do Windows quando roda nele
            string file = path[(path.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];
            string name = Path.GetFileNameWithoutExtension(file);

            if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                name = ShortcutSuffix.Replace(name, "");

            return name.Length == 0 ? file : name;
        }

        /// <summary>
        /// A janela escondida de um script do AutoHotkey se chama "caminho - AutoHotkey v2.0". Abrir o mesmo script de novo
        /// faz aparecer uma pergunta na frente do jogo.
        /// </summary>
        public static bool IsScriptWindow(string title, string path)
            => title.StartsWith(path + " - AutoHotkey", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Muitos programas são abertos por outro que fecha logo em seguida, como os scripts do AutoHotkey 2
        /// </summary>
        /// <returns>Os próprios roots e tudo que eles abriram</returns>
        public static ISet<int> WithChildren(IEnumerable<int> roots, IEnumerable<(int Id, int Parent)> processes)
        {
            var children = processes.ToLookup(x => x.Parent, x => x.Id);
            var found = new HashSet<int>();
            var pending = new Queue<int>(roots);

            while (pending.TryDequeue(out int id))
            {
                if (!found.Add(id))
                    continue;

                foreach (int child in children[id])
                    pending.Enqueue(child);
            }

            return found;
        }
    }
}
