namespace Bloxstrap.Core
{
    /// <summary>A hora em que um app abre. O zero é o que sempre foi, antes de dar para escolher.</summary>
    public enum CompanionAppMoment
    {
        AfterRoblox,
        BeforeRoblox,
        RobloxWindow,
        Game
    }

    /// <summary>
    /// As horas que só dá para saber acompanhando o jogo. Cada uma vale uma vez por abertura do Roblox, senão um app que
    /// a pessoa fechou voltaria a cada troca de servidor.
    /// </summary>
    public class CompanionSchedule
    {
        private readonly List<CompanionAppMoment> _pending;

        /// <param name="pending">O que faltava quando o Roblox foi reaberto por outro programa</param>
        public CompanionSchedule(IEnumerable<CompanionAppMoment>? pending = null)
        {
            _pending = (pending ?? new[] { CompanionAppMoment.RobloxWindow, CompanionAppMoment.Game }).ToList();
        }

        public IReadOnlyList<CompanionAppMoment> Pending => _pending;

        /// <summary>O NINJAX precisa continuar aberto para saber que esta hora chegou</summary>
        public static bool NeedsWatcher(CompanionAppMoment moment) => moment is CompanionAppMoment.RobloxWindow or CompanionAppMoment.Game;

        /// <returns>As horas que acabaram de chegar</returns>
        public IReadOnlyList<CompanionAppMoment> Take(bool windowShown, bool inGame)
        {
            var due = _pending.Where(x => inGame || (windowShown && x == CompanionAppMoment.RobloxWindow)).ToList();
            _pending.RemoveAll(due.Contains);
            return due;
        }
    }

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
