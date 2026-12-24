using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class KeyComboStepViewModel : NotifyPropertyChangedViewModel
    {
        private readonly KeyComboViewModel _parent;
        private bool _capturing;

        public KeyComboStep Step { get; }

        public KeyComboStepViewModel(KeyComboViewModel parent, KeyComboStep step)
        {
            _parent = parent;
            Step = step;
        }

        private bool IsWait => Step.Key == 0;

        public string Text => IsWait ? String.Format(Strings.Menu_Keyboard_Delays_Ms, Step.WaitMs) : Step.Count > 1 ? $"{KeyNames.Get(Step.Key)} ×{Step.Count}" : KeyNames.Get(Step.Key);

        public string KeyName => _capturing ? Strings.Menu_Keyboard_CaptureAny : KeyNames.Get(Step.Key);

        public Visibility KeyVisibility => IsWait ? Visibility.Collapsed : Visibility.Visible;

        public Visibility WaitVisibility => IsWait ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>The arrow comes before each step, so the first one doesn't have it</summary>
        public Visibility ArrowVisibility => _parent.Steps.Count != 0 && _parent.Steps[0] == this ? Visibility.Collapsed : Visibility.Visible;

        public int Count
        {
            get => Step.Count;
            set
            {
                Step.Count = Math.Clamp(value, 1, KeyComboStep.MaxCount);
                Refresh();
            }
        }

        public int WaitMs
        {
            get => Step.WaitMs;
            set
            {
                Step.WaitMs = Math.Clamp(value, 1, KeyComboStep.MaxWait);
                Refresh();
            }
        }

        public void Refresh()
        {
            foreach (string name in new[] { nameof(Text), nameof(KeyName), nameof(Count), nameof(WaitMs), nameof(ArrowVisibility) })
                OnPropertyChanged(name);
        }

        public ICommand CaptureCommand => new RelayCommand(() => _parent.Page.Capture(
            capturing => { _capturing = capturing; OnPropertyChanged(nameof(KeyName)); },
            key => { Step.Key = key; Refresh(); },
            KeyboardConfig.IsAllowedStep));

        public ICommand MoveBackCommand => new RelayCommand(() => _parent.MoveBack(this));

        public ICommand RemoveCommand => new RelayCommand(() => _parent.RemoveStep(this));
    }

    public class KeyComboViewModel : NotifyPropertyChangedViewModel
    {
        private static readonly Dictionary<string, string> PackDescriptions = new()
        {
            ["Anti Ken"] = Strings.Menu_Keyboard_Pack_AntiKen,
            ["C Long"] = Strings.Menu_Keyboard_Pack_CLong,
            ["FZ"] = Strings.Menu_Keyboard_Pack_FZ,
            ["FX"] = Strings.Menu_Keyboard_Pack_FX,
            ["Spam de R"] = Strings.Menu_Keyboard_Pack_SpamR,
            ["Auto clique"] = Strings.Menu_Keyboard_Pack_AutoClick
        };

        private bool _capturingTrigger;
        private bool _capturingStep;
        private bool _isEditing;

        public KeyboardViewModel Page { get; }

        public KeyCombo Combo { get; }

        public ObservableCollection<KeyComboStepViewModel> Steps { get; } = new();

        public KeyComboViewModel(KeyboardViewModel page, KeyCombo combo, bool isEditing = false)
        {
            Page = page;
            Combo = combo;
            _isEditing = isEditing;

            foreach (var step in combo.Steps)
                Steps.Add(new(this, step));
        }

        public string Name
        {
            get => Combo.Name;
            set
            {
                Combo.Name = value.Trim()[..Math.Min(value.Trim().Length, KeyCombo.MaxNameLength)];
                OnPropertyChanged(nameof(Name));
                OnPropertyChanged(nameof(Description));
                OnPropertyChanged(nameof(DescriptionVisibility));
            }
        }

        public bool Enabled
        {
            get => Combo.Enabled;
            set => Combo.Enabled = value;
        }

        public string? Description => PackDescriptions.GetValueOrDefault(Combo.Name);

        public Visibility DescriptionVisibility => Description is null ? Visibility.Collapsed : Visibility.Visible;

        public Visibility NoStepsVisibility => Steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public string TriggerName => _capturingTrigger ? Strings.Menu_Keyboard_CaptureAny : Combo.Trigger == 0 ? Strings.Menu_Keyboard_Combos_NoTrigger : KeyNames.Get(Combo.Trigger);

        public static IReadOnlyDictionary<KeyComboMode, string> Modes { get; } = new Dictionary<KeyComboMode, string>
        {
            [KeyComboMode.Once] = Strings.Menu_Keyboard_Combos_Mode_Once,
            [KeyComboMode.WhileHeld] = Strings.Menu_Keyboard_Combos_Mode_WhileHeld,
            [KeyComboMode.Toggle] = Strings.Menu_Keyboard_Combos_Mode_Toggle
        };

        public KeyComboMode Mode
        {
            get => Combo.Mode;
            set
            {
                Combo.Mode = value;
                OnPropertyChanged(nameof(ModeText));
            }
        }

        public string ModeText => Modes[Combo.Mode];

        public int Interval
        {
            get => Combo.IntervalMs;
            set
            {
                Combo.IntervalMs = Math.Clamp(value, 0, KeyCombo.MaxInterval);
                OnPropertyChanged(nameof(Interval));
                OnPropertyChanged(nameof(IntervalText));
            }
        }

        public string IntervalText => String.Format(Strings.Menu_Keyboard_Delays_Ms, Combo.IntervalMs);

        public bool IsEditing
        {
            get => _isEditing;
            set
            {
                _isEditing = value;
                OnPropertyChanged(nameof(EditVisibility));
            }
        }

        public Visibility EditVisibility => _isEditing ? Visibility.Visible : Visibility.Collapsed;

        public string AddKeyText => _capturingStep ? Strings.Menu_Keyboard_CaptureAny : Strings.Menu_Keyboard_Combos_AddKey;

        public ICommand CaptureTriggerCommand => new RelayCommand(() => Page.Capture(
            capturing => { _capturingTrigger = capturing; OnPropertyChanged(nameof(TriggerName)); },
            key =>
            {
                if (key != Combo.Trigger && Page.CheckDuplicate(key))
                    Combo.Trigger = key;
            },
            KeyboardConfig.IsAllowedTrigger));

        public ICommand AddKeyCommand => new RelayCommand(() => Page.Capture(
            capturing => { _capturingStep = capturing; OnPropertyChanged(nameof(AddKeyText)); },
            key => AddStep(new() { Key = key }),
            KeyboardConfig.IsAllowedStep));

        public ICommand AddClickCommand => new RelayCommand(() => AddStep(new() { Key = 1 }));

        public ICommand AddWaitCommand => new RelayCommand(() => AddStep(new() { WaitMs = 100 }));

        public ICommand RemoveCommand => new RelayCommand(() => Page.Remove(this));

        private void AddStep(KeyComboStep step)
        {
            if (Steps.Count >= KeyCombo.MaxSteps)
            {
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Keyboard_Combos_TooMany, KeyCombo.MaxSteps), MessageBoxImage.Information);
                return;
            }

            Combo.Steps.Add(step);
            Steps.Add(new(this, step));
            OnPropertyChanged(nameof(NoStepsVisibility));
        }

        public void RemoveStep(KeyComboStepViewModel step)
        {
            Page.CancelCapture();
            Combo.Steps.Remove(step.Step);
            Steps.Remove(step);
            RefreshSteps();
        }

        public void MoveBack(KeyComboStepViewModel step)
        {
            int index = Steps.IndexOf(step);

            if (index < 1)
                return;

            Page.CancelCapture();
            Steps.Move(index, index - 1);
            Combo.Steps.RemoveAt(index);
            Combo.Steps.Insert(index - 1, step.Step);
            RefreshSteps();
        }

        public void Refresh()
        {
            foreach (string name in new[] { nameof(Enabled), nameof(Interval), nameof(IntervalText) })
                OnPropertyChanged(name);
        }

        private void RefreshSteps()
        {
            foreach (var step in Steps)
                step.Refresh();

            OnPropertyChanged(nameof(NoStepsVisibility));
        }
    }

    /// <summary>
    /// Something that has a time between its taps
    /// </summary>
    public class KeyDelayViewModel : NotifyPropertyChangedViewModel
    {
        private readonly Func<int> _get;
        private readonly Action<int> _set;
        private readonly Func<bool>? _getEnabled;
        private readonly Action<bool>? _setEnabled;

        public KeyDelayViewModel(string name, string description, int trigger, int minimum, int maximum, Func<int> get, Action<int> set, Func<bool>? getEnabled = null, Action<bool>? setEnabled = null)
        {
            Name = name;
            Description = description;
            Trigger = trigger;
            Minimum = minimum;
            Maximum = maximum;
            _get = get;
            _set = set;
            _getEnabled = getEnabled;
            _setEnabled = setEnabled;
        }

        public string Name { get; }

        public string Description { get; }

        /// <summary>What starts it, or 0 if it can't be measured by itself</summary>
        public int Trigger { get; }

        public int Minimum { get; }

        public int Maximum { get; }

        /// <summary>The slider would be impossible to aim with if it went all the way</summary>
        public int SliderMaximum => Math.Min(Maximum, 200);

        public int Value
        {
            get => _get();
            set
            {
                _set(Math.Clamp(value, Minimum, Maximum));
                OnPropertyChanged(nameof(Value));
                OnPropertyChanged(nameof(ValueText));
            }
        }

        public string ValueText => String.Format(Strings.Menu_Keyboard_Delays_Ms, Value);

        public bool Enabled
        {
            get => _getEnabled?.Invoke() ?? true;
            set
            {
                _setEnabled?.Invoke(value);
                OnPropertyChanged(nameof(Enabled));
                OnPropertyChanged(nameof(EnabledText));
                OnPropertyChanged(nameof(TileOpacity));
            }
        }

        public string EnabledText => Enabled ? Strings.Menu_Keyboard_Delays_On : Strings.Menu_Keyboard_Delays_Off;

        public double TileOpacity => Enabled ? 1 : 0.5;

        public Visibility SwitchVisibility => _setEnabled is null ? Visibility.Collapsed : Visibility.Visible;

        public Visibility MeasureVisibility => Trigger == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
