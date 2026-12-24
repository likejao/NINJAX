namespace Bloxstrap.Core
{
    /// <summary>
    /// Combos e repetições usados no PvP do Blox Fruits. No jogo: 1 a 4 trocam o item da mão, Z X C V F são os golpes dele,
    /// R é o Flash Step (Soru), E é a Observação (Ken) e T é a habilidade da raça.
    /// </summary>
    public static class BloxFruitsPack
    {
        private const int LeftButton = 1, Mouse4 = 5, Mouse5 = 6, CapsLock = 0x14, F6 = 0x75, LeftShift = 0xA0;

        public static List<KeyMacro> CreateKeys()
        {
            static KeyMacro Repeat(char key, int intervalMs) => new() { Key = key, Action = KeyMacroAction.RapidFire, IntervalMs = intervalMs };

            return new() { Repeat('Z', 1), Repeat('X', 2), Repeat('C', 3), Repeat('F', 1), Repeat('T', 3), Repeat('E', 5) };
        }

        public static List<KeyCombo> CreateCombos()
        {
            static List<KeyComboStep> Steps(params (int Key, int Count)[] steps) => steps.Select(x => new KeyComboStep { Key = x.Key, Count = x.Count }).ToList();

            return new()
            {
                // bate para gastar a esquiva e emenda o C do item 1
                new() { Name = "Anti Ken", Trigger = Mouse4, IntervalMs = 10, Steps = Steps((LeftButton, 1), ('1', 1), ('C', 1)) },

                // o F da fruta aproxima antes do C do item 1
                new() { Name = "C Long", Trigger = LeftShift, Enabled = false, Steps = Steps(('F', 1), ('1', 1), ('C', 1)) },

                // com a Portal, Quantum Leap e Portal Dash
                new() { Name = "FZ", Trigger = CapsLock, Mode = KeyComboMode.WhileHeld, IntervalMs = 10, Steps = Steps(('F', 1), ('F', 1), ('Z', 1), ('Z', 1)) },

                // com a Portal, Quantum Leap e Parallel Escape
                new() { Name = "FX", Trigger = 'G', Steps = Steps(('F', 3), ('X', 9)) },

                new() { Name = "Spam de R", Trigger = Mouse5, Mode = KeyComboMode.WhileHeld, IntervalMs = 10, Steps = Steps(('R', 1)) },

                new() { Name = "Auto clique", Trigger = F6, Mode = KeyComboMode.Toggle, Enabled = false, IntervalMs = 50, Steps = Steps((LeftButton, 1)) }
            };
        }

        /// <returns>As teclas que a pessoa já usa para outra coisa e que o pacote trocaria</returns>
        public static IReadOnlyList<int> GetConflicts(KeyboardConfig config)
        {
            var keys = CreateKeys().Select(x => x.Key).ToHashSet();
            var combos = CreateCombos();
            var triggers = combos.Select(x => x.Trigger).ToHashSet();
            var names = combos.Select(x => x.Name).ToHashSet();

            return config.Macros.Where(x => triggers.Contains(x.Key) || keys.Contains(x.Key) && x.Action != KeyMacroAction.RapidFire).Select(x => x.Key)
                .Concat(config.Combos.Where(x => !names.Contains(x.Name) && (triggers.Contains(x.Trigger) || keys.Contains(x.Trigger))).Select(x => x.Trigger))
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// Põe tudo do jeito padrão. O que usa outras teclas não é tocado.
        /// </summary>
        public static void Apply(KeyboardConfig config)
        {
            var macros = CreateKeys();
            var combos = CreateCombos();

            var taken = macros.Select(x => x.Key).Concat(combos.Select(x => x.Trigger)).ToHashSet();
            var names = combos.Select(x => x.Name).ToHashSet();

            config.Macros.RemoveAll(x => taken.Contains(x.Key));
            config.Combos.RemoveAll(x => taken.Contains(x.Trigger) || names.Contains(x.Name));

            config.Macros.AddRange(macros);
            config.Combos.AddRange(combos);

            if (taken.Contains(config.PauseKey))
                config.PauseKey = 0;
        }
    }
}
