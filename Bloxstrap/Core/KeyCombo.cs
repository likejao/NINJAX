namespace Bloxstrap.Core
{
    public enum KeyComboMode
    {
        /// <summary>Um combo por clique, que vai até o fim mesmo se soltar antes.</summary>
        Once,
        /// <summary>Recomeça enquanto o gatilho estiver segurado.</summary>
        WhileHeld,
        /// <summary>Um aperto liga, outro desliga.</summary>
        Toggle
    }

    public class KeyComboStep
    {
        public const int MaxCount = 50;
        public const int MaxWait = 5000;

        /// <summary>Tecla ou botão do mouse. 0 é uma espera.</summary>
        public int Key { get; set; }

        public int Count { get; set; } = 1;

        /// <summary>Só vale quando não há tecla.</summary>
        public int WaitMs { get; set; }
    }

    /// <summary>
    /// Vários toques em ordem com um aperto só.
    /// </summary>
    public class KeyCombo
    {
        public const int MaxSteps = 20;
        public const int MaxInterval = 1000;
        public const int MaxNameLength = 40;

        public string Name { get; set; } = "";

        public bool Enabled { get; set; } = true;

        /// <summary>Tecla ou botão do mouse que começa o combo.</summary>
        public int Trigger { get; set; }

        public KeyComboMode Mode { get; set; } = KeyComboMode.Once;

        /// <summary>Tempo entre um toque e o próximo.</summary>
        public int IntervalMs { get; set; } = 1;

        public List<KeyComboStep> Steps { get; set; } = new();
    }

    /// <summary>Rodar o combo. Para os que repetem, até chegar um StopCombo.</summary>
    public sealed record StartCombo(KeyCombo Combo) : KeyCommand;

    public sealed record StopCombo(int Trigger) : KeyCommand;

    /// <param name="Key">0 quando é só uma espera</param>
    /// <param name="WaitMs">Quanto esperar depois</param>
    public readonly record struct ComboAction(int Key, bool Down, int WaitMs);

    public static class ComboScript
    {
        /// <param name="tapMs">Quanto tempo cada toque fica apertado</param>
        public static IReadOnlyList<ComboAction> Build(KeyCombo combo, int tapMs)
        {
            var actions = new List<ComboAction>();

            foreach (var step in combo.Steps)
            {
                if (step.Key == 0)
                {
                    actions.Add(new(0, false, step.WaitMs));
                    continue;
                }

                for (int i = 0; i < step.Count; i++)
                {
                    actions.Add(new(step.Key, true, tapMs));
                    actions.Add(new(step.Key, false, combo.IntervalMs));
                }
            }

            return actions;
        }
    }

    /// <summary>
    /// Intervalo real entre os toques, que nunca é exatamente o pedido.
    /// </summary>
    public sealed class IntervalMeter
    {
        private const int Window = 50;

        private readonly Queue<double> _times = new();

        public double? AverageMs { get; private set; }

        public void Tap(double timeMs)
        {
            double? last = _times.Count == 0 ? null : _times.Last();

            // parou no meio: o intervalo seria o tempo parado
            if (timeMs - last > 2 * KeyCombo.MaxInterval)
                Reset();

            _times.Enqueue(timeMs);

            if (_times.Count > Window)
                _times.Dequeue();

            AverageMs = _times.Count < 2 ? null : (timeMs - _times.Peek()) / (_times.Count - 1);
        }

        public void Reset()
        {
            _times.Clear();
            AverageMs = null;
        }
    }
}
