namespace Bloxstrap.Core
{
    public enum KeyMacroAction
    {
        /// <summary>Um aperto vira vários.</summary>
        BoostTap,
        /// <summary>Repete enquanto a tecla estiver segurada.</summary>
        RapidFire,
        /// <summary>Um aperto segura, outro solta.</summary>
        ToggleHold,
        /// <summary>Vira outra tecla.</summary>
        Remap
    }

    public class KeyMacro
    {
        public const int MaxCount = 50;
        public const int MaxInterval = 200;
        public const int MinRapidFireInterval = 1;

        public int Key { get; set; }

        public bool Enabled { get; set; } = true;

        public KeyMacroAction Action { get; set; } = KeyMacroAction.BoostTap;

        public int Count { get; set; } = 20;

        public int IntervalMs { get; set; } = 0;

        public int TargetKey { get; set; }
    }

    public class KeyboardConfig
    {
        public bool Enabled { get; set; } = false;

        /// <summary>Liga e desliga tudo com o jogo aberto. 0 = nenhuma.</summary>
        public int PauseKey { get; set; } = 0x77; // F8

        public bool BlockWindowsKey { get; set; } = false;

        public bool SnapTapHorizontal { get; set; } = false;

        public bool SnapTapVertical { get; set; } = false;

        public List<KeyMacro> Macros { get; set; } = new();

        public List<KeyCombo> Combos { get; set; } = new();

        /// <summary>Quanto tempo cada toque das repetições e dos combos fica apertado.</summary>
        public int TapMs { get; set; } = 1;

        public const int MaxTap = 100;

        /// <summary>Teclas do sistema que não podem virar macro, para ninguém ficar preso no jogo.</summary>
        public static bool IsAllowedKey(int key)
            => key is >= 0x08 and <= 0xFE
            && key is not (0x1B or 0x5B or 0x5C or 0x5D)                  // Esc, Windows, menu
            && key is not (0x11 or 0x12 or >= 0xA2 and <= 0xA5);          // Ctrl, Alt

        /// <summary>Um combo também pode começar pelo botão do meio ou pelos laterais do mouse. Sem os outros dois não dá para jogar.</summary>
        public static bool IsAllowedTrigger(int key) => IsAllowedKey(key) || key is 4 or 5 or 6;

        public static bool IsAllowedStep(int key) => IsAllowedTrigger(key) || key is 1 or 2;

        /// <summary>Cópia sem valores impossíveis, já que o arquivo pode ser editado à mão.</summary>
        public KeyboardConfig Sanitize()
        {
            var clean = SanitizeKeys();

            // uma macro de tecla vem antes de um combo no mesmo gatilho
            var taken = clean.Macros.Where(x => x.Enabled).Select(x => x.Key).Append(clean.PauseKey).ToHashSet();

            clean.TapMs = Math.Clamp(TapMs, 0, MaxTap);
            clean.Combos = (Combos ?? new())
                .Where(x => x?.Steps is not null && IsAllowedTrigger(x.Trigger) && !taken.Contains(x.Trigger))
                .Select(SanitizeCombo)
                .Where(x => x.Steps.Any(y => y.Key != 0))
                .OrderByDescending(x => x.Enabled)
                .GroupBy(x => x.Trigger)
                .Select(x => x.First())
                .ToList();

            return clean;
        }

        private static KeyCombo SanitizeCombo(KeyCombo combo) => new()
        {
            Name = (combo.Name ?? "")[..Math.Min(combo.Name?.Length ?? 0, KeyCombo.MaxNameLength)],
            Enabled = combo.Enabled,
            Trigger = combo.Trigger,
            Mode = Enum.IsDefined(combo.Mode) ? combo.Mode : KeyComboMode.Once,
            IntervalMs = Math.Clamp(combo.IntervalMs, 0, KeyCombo.MaxInterval),
            Steps = combo.Steps
                .Where(x => x is not null && (x.Key == 0 ? x.WaitMs > 0 : IsAllowedStep(x.Key)))
                .Take(KeyCombo.MaxSteps)
                .Select(x => new KeyComboStep { Key = x.Key, Count = Math.Clamp(x.Count, 1, KeyComboStep.MaxCount), WaitMs = Math.Clamp(x.WaitMs, 0, KeyComboStep.MaxWait) })
                .ToList()
        };

        private KeyboardConfig SanitizeKeys() => new()
        {
            Enabled = Enabled,
            PauseKey = IsAllowedKey(PauseKey) ? PauseKey : 0,
            BlockWindowsKey = BlockWindowsKey,
            SnapTapHorizontal = SnapTapHorizontal,
            SnapTapVertical = SnapTapVertical,
            Macros = (Macros ?? new())
                .Where(x => x is not null && IsAllowedKey(x.Key) && Enum.IsDefined(x.Action) && (x.Action != KeyMacroAction.Remap || IsAllowedKey(x.TargetKey)))
                .GroupBy(x => x.Key)
                .Select(x => x.First())
                .Select(x => new KeyMacro
                {
                    Key = x.Key,
                    Enabled = x.Enabled,
                    Action = x.Action,
                    TargetKey = x.TargetKey,
                    Count = Math.Clamp(x.Count, 1, KeyMacro.MaxCount),
                    IntervalMs = Math.Clamp(x.IntervalMs, x.Action == KeyMacroAction.RapidFire ? KeyMacro.MinRapidFireInterval : 0, KeyMacro.MaxInterval)
                })
                .ToList()
        };
    }

    public readonly record struct KeyStroke(int Key, bool Down);

    public abstract record KeyCommand;

    /// <summary>Enviar agora, nesta ordem.</summary>
    public sealed record SendStrokes(params KeyStroke[] Strokes) : KeyCommand;

    /// <summary>Vários toques com intervalo. Count 0 = até soltar.</summary>
    public sealed record StartTaps(int Key, int Count, int IntervalMs) : KeyCommand;

    /// <summary>Encerra o StartTaps da mesma tecla e a deixa solta.</summary>
    public sealed record StopTaps(int Key) : KeyCommand;

    /// <summary>
    /// Decide o que cada tecla física vira. Não fala com o Windows: recebe eventos e devolve comandos.
    /// </summary>
    public sealed class KeyboardRules
    {
        private sealed class Captured
        {
            public Captured(KeyMacro? macro, KeyCombo? combo) => (Macro, Combo) = (macro, combo);
            public KeyMacro? Macro { get; }
            public KeyCombo? Combo { get; }
            public bool Released { get; set; }
        }

        private sealed class SnapPair
        {
            public SnapPair(int first, int second) => (First, Second) = (first, second);
            public int First { get; }
            public int Second { get; }

            /// <summary>Segurada pela pessoa, mas solta para o jogo.</summary>
            public int Suppressed { get; set; }
            public HashSet<int> Physical { get; } = new();
            public int Other(int key) => key == First ? Second : First;
        }

        private readonly KeyboardConfig _config;
        private readonly Dictionary<int, KeyMacro> _macros;
        private readonly Dictionary<int, KeyCombo> _combos;
        private readonly Dictionary<int, SnapPair> _snap = new();
        private readonly Dictionary<int, Captured> _captured = new();
        private readonly HashSet<int> _toggled = new();
        private readonly HashSet<int> _toggledCombos = new();
        private readonly HashSet<int> _swallowed = new();

        public bool Paused { get; private set; }

        public KeyboardRules(KeyboardConfig config)
        {
            _config = config.Sanitize();
            _macros = _config.Macros.Where(x => x.Enabled).ToDictionary(x => x.Key);
            _combos = _config.Combos.Where(x => x.Enabled).ToDictionary(x => x.Trigger);

            void AddPair(int first, int second)
            {
                // uma macro na mesma tecla tem prioridade
                if (new[] { first, second }.Any(x => _macros.ContainsKey(x) || _combos.ContainsKey(x)))
                    return;

                var pair = new SnapPair(first, second);
                _snap[first] = pair;
                _snap[second] = pair;
            }

            if (_config.SnapTapHorizontal)
                AddPair('A', 'D');

            if (_config.SnapTapVertical)
                AddPair('W', 'S');
        }

        /// <param name="active">A janela certa está em foco.</param>
        /// <param name="modifier">Ctrl, Alt ou Windows segurados: atalhos passam sem mudança.</param>
        /// <returns>true se a tecla original não deve chegar ao programa.</returns>
        public bool Process(int key, bool down, bool active, bool modifier, List<KeyCommand> output)
        {
            // soltar sempre é tratado, mesmo fora do jogo, senão algo ficaria preso
            if (!down)
                return ProcessUp(key, active, output);

            if (_captured.ContainsKey(key) || _swallowed.Contains(key))
                return true; // repetição automática do Windows

            if (!active)
                return false;

            if (key == _config.PauseKey && !modifier)
            {
                Paused = !Paused;
                _swallowed.Add(key);

                if (Paused)
                    ReleaseAll(output);

                return true;
            }

            if (Paused)
                return false;

            if (_config.BlockWindowsKey && (key is 0x5B or 0x5C))
            {
                _swallowed.Add(key);
                return true;
            }

            if (_macros.TryGetValue(key, out var macro))
                return !modifier && StartMacro(macro, output);

            if (_combos.TryGetValue(key, out var combo))
                return !modifier && StartComboMacro(combo, output);

            return _snap.TryGetValue(key, out var pair) && SnapDown(pair, key, output);
        }

        /// <summary>Gatilhos que são botões do mouse, para nem ligar no mouse quando não há nenhum</summary>
        public bool UsesMouse => _combos.Keys.Any(x => x is 4 or 5 or 6);

        private bool StartComboMacro(KeyCombo combo, List<KeyCommand> output)
        {
            _captured[combo.Trigger] = new Captured(null, combo);

            if (combo.Mode == KeyComboMode.Toggle && !_toggledCombos.Add(combo.Trigger))
            {
                _toggledCombos.Remove(combo.Trigger);
                output.Add(new StopCombo(combo.Trigger));
            }
            else
            {
                output.Add(new StartCombo(combo));
            }

            return true;
        }

        private static void End(Captured captured, List<KeyCommand> output)
        {
            if (captured.Macro is not null)
                EndMacro(captured.Macro, output);
            else if (captured.Combo?.Mode == KeyComboMode.WhileHeld)
                output.Add(new StopCombo(captured.Combo.Trigger));
        }

        private bool StartMacro(KeyMacro macro, List<KeyCommand> output)
        {
            _captured[macro.Key] = new Captured(macro, null);

            switch (macro.Action)
            {
                case KeyMacroAction.BoostTap when macro.IntervalMs == 0:
                    // o último toque fica segurado junto com o dedo, para golpes que carregam continuarem funcionando
                    var strokes = new List<KeyStroke>(macro.Count * 2);

                    for (int i = 1; i < macro.Count; i++)
                    {
                        strokes.Add(new(macro.Key, true));
                        strokes.Add(new(macro.Key, false));
                    }

                    strokes.Add(new(macro.Key, true));
                    output.Add(new SendStrokes(strokes.ToArray()));
                    break;

                case KeyMacroAction.BoostTap:
                    output.Add(new StartTaps(macro.Key, macro.Count, macro.IntervalMs));
                    break;

                case KeyMacroAction.RapidFire:
                    output.Add(new StartTaps(macro.Key, 0, macro.IntervalMs));
                    break;

                case KeyMacroAction.ToggleHold:
                    bool hold = _toggled.Add(macro.Key);

                    if (!hold)
                        _toggled.Remove(macro.Key);

                    output.Add(new SendStrokes(new KeyStroke(macro.Key, hold)));
                    break;

                case KeyMacroAction.Remap:
                    output.Add(new SendStrokes(new KeyStroke(macro.TargetKey, true)));
                    break;
            }

            return true;
        }

        private static void EndMacro(KeyMacro macro, List<KeyCommand> output)
        {
            switch (macro.Action)
            {
                case KeyMacroAction.BoostTap when macro.IntervalMs == 0:
                    output.Add(new SendStrokes(new KeyStroke(macro.Key, false)));
                    break;

                case KeyMacroAction.BoostTap or KeyMacroAction.RapidFire:
                    output.Add(new StopTaps(macro.Key));
                    break;

                case KeyMacroAction.Remap:
                    output.Add(new SendStrokes(new KeyStroke(macro.TargetKey, false)));
                    break;
            }
        }

        private bool ProcessUp(int key, bool active, List<KeyCommand> output)
        {
            if (_swallowed.Remove(key))
                return true;

            if (_captured.Remove(key, out var captured))
            {
                if (!captured.Released)
                    End(captured, output);

                return true;
            }

            return _snap.TryGetValue(key, out var pair) && SnapUp(pair, key, active && !Paused, output);
        }

        private static bool SnapDown(SnapPair pair, int key, List<KeyCommand> output)
        {
            if (!pair.Physical.Add(key))
                return pair.Suppressed == key;

            int other = pair.Other(key);

            if (!pair.Physical.Contains(other))
                return false;

            pair.Suppressed = other;
            output.Add(new SendStrokes(new KeyStroke(other, false), new KeyStroke(key, true)));
            return true;
        }

        private static bool SnapUp(SnapPair pair, int key, bool active, List<KeyCommand> output)
        {
            pair.Physical.Remove(key);

            if (pair.Suppressed == key)
            {
                pair.Suppressed = 0;
                return true; // o jogo já a viu ser solta
            }

            if (pair.Suppressed == 0)
                return false;

            int other = pair.Suppressed;
            pair.Suppressed = 0;

            if (!active)
                return false;

            output.Add(new SendStrokes(new KeyStroke(key, false), new KeyStroke(other, true)));
            return true;
        }

        /// <summary>Solta tudo que as macros estavam segurando. Usado ao sair do jogo, pausar ou fechar.</summary>
        public void ReleaseAll(List<KeyCommand> output)
        {
            foreach (var captured in _captured.Values.Where(x => !x.Released))
            {
                captured.Released = true;
                End(captured, output);
            }

            foreach (int key in _toggled)
                output.Add(new SendStrokes(new KeyStroke(key, false)));

            foreach (int trigger in _toggledCombos)
                output.Add(new StopCombo(trigger));

            _toggled.Clear();
            _toggledCombos.Clear();

            foreach (var pair in _snap.Values)
            {
                pair.Suppressed = 0;
                pair.Physical.Clear();
            }
        }
    }
}
