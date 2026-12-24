using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class KeyMacroViewModel : NotifyPropertyChangedViewModel
    {
        private readonly KeyboardViewModel _parent;

        public KeyMacro Macro { get; }

        public KeyMacroViewModel(KeyboardViewModel parent, KeyMacro macro)
        {
            _parent = parent;
            Macro = macro;
        }

        public IReadOnlyDictionary<KeyMacroAction, string> Actions { get; } = new Dictionary<KeyMacroAction, string>
        {
            [KeyMacroAction.BoostTap] = Strings.Menu_Keyboard_Action_BoostTap,
            [KeyMacroAction.RapidFire] = Strings.Menu_Keyboard_Action_RapidFire,
            [KeyMacroAction.ToggleHold] = Strings.Menu_Keyboard_Action_ToggleHold,
            [KeyMacroAction.Remap] = Strings.Menu_Keyboard_Action_Remap
        };

        private bool _capturingKey;
        private bool _capturingTarget;

        public bool Enabled
        {
            get => Macro.Enabled;
            set => Macro.Enabled = value;
        }

        public string KeyName => _capturingKey ? Strings.Menu_Keyboard_Capture : KeyNames.Get(Macro.Key);

        public string TargetName => _capturingTarget ? Strings.Menu_Keyboard_Capture : Macro.TargetKey == 0 ? Strings.Menu_Keyboard_Target_Choose : KeyNames.Get(Macro.TargetKey);

        public Visibility TargetMissingVisibility => Action == KeyMacroAction.Remap && Macro.TargetKey == 0 ? Visibility.Visible : Visibility.Collapsed;

        public KeyMacroAction Action
        {
            get => Macro.Action;
            set
            {
                Macro.Action = value;

                if (value == KeyMacroAction.RapidFire)
                    Macro.IntervalMs = Math.Max(Macro.IntervalMs, KeyMacro.MinRapidFireInterval);

                foreach (string name in new[] { nameof(Action), nameof(MinInterval), nameof(Interval), nameof(IntervalText), nameof(CountVisibility), nameof(IntervalVisibility), nameof(TargetVisibility), nameof(TargetMissingVisibility) })
                    OnPropertyChanged(name);

                // it does nothing without one, so there is no reason to wait for a click
                if (value == KeyMacroAction.Remap && Macro.TargetKey == 0)
                    CaptureTarget();
            }
        }

        public double Count
        {
            get => Macro.Count;
            set
            {
                Macro.Count = (int)value;
                OnPropertyChanged(nameof(CountText));
            }
        }

        public double Interval
        {
            get => Macro.IntervalMs;
            set
            {
                Macro.IntervalMs = (int)value;
                OnPropertyChanged(nameof(IntervalText));
            }
        }

        public void Refresh()
        {
            foreach (string name in new[] { nameof(Enabled), nameof(Interval), nameof(IntervalText) })
                OnPropertyChanged(name);
        }

        public double MinInterval => Action == KeyMacroAction.RapidFire ? KeyMacro.MinRapidFireInterval : 0;

        public string CountText => String.Format(Strings.Menu_Keyboard_Count, Macro.Count);

        public string IntervalText => Macro.IntervalMs == 0 ? Strings.Menu_Keyboard_Interval_None : String.Format(Strings.Menu_Keyboard_Interval, Macro.IntervalMs);

        public Visibility CountVisibility => Action == KeyMacroAction.BoostTap ? Visibility.Visible : Visibility.Collapsed;

        public Visibility IntervalVisibility => Action is KeyMacroAction.BoostTap or KeyMacroAction.RapidFire ? Visibility.Visible : Visibility.Collapsed;

        public Visibility TargetVisibility => Action == KeyMacroAction.Remap ? Visibility.Visible : Visibility.Collapsed;

        public ICommand RemoveCommand => new RelayCommand(() => _parent.Remove(this));

        public ICommand CaptureKeyCommand => new RelayCommand(() => _parent.Capture(
            capturing => { _capturingKey = capturing; OnPropertyChanged(nameof(KeyName)); },
            key =>
            {
                if (key != Macro.Key && _parent.CheckDuplicate(key))
                    Macro.Key = key;
            }));

        public ICommand CaptureTargetCommand => new RelayCommand(CaptureTarget);

        private void CaptureTarget() => _parent.Capture(
            capturing =>
            {
                _capturingTarget = capturing;
                OnPropertyChanged(nameof(TargetName));
                OnPropertyChanged(nameof(TargetMissingVisibility));
            },
            key => Macro.TargetKey = key);
    }

    public class KeyboardViewModel : NotifyPropertyChangedViewModel
    {
        private static KeyboardConfig Config => App.Settings.Prop.Keyboard;

        private Action<bool>? _showCapturing;
        private Action<int>? _onCaptured;
        private Func<int, bool> _isAllowed = KeyboardConfig.IsAllowedKey;
        private bool _capturingPause;
        private bool _capturingNew;

        public ObservableCollection<KeyMacroViewModel> Macros { get; } = new();

        public ObservableCollection<KeyComboViewModel> Combos { get; } = new();

        public ObservableCollection<KeyDelayViewModel> Delays { get; } = new();

        public KeyboardViewModel()
        {
            Reload();
        }

        private void Reload()
        {
            Macros.Clear();
            Combos.Clear();

            foreach (var macro in Config.Macros)
                Macros.Add(new(this, macro));

            foreach (var combo in Config.Combos)
                Combos.Add(new(this, combo));

            RefreshDelays();
            NotifyLists();
        }

        private void NotifyLists()
        {
            foreach (string name in new[] { nameof(EmptyVisibility), nameof(CombosEmptyVisibility), nameof(PackButtonText) })
                OnPropertyChanged(name);
        }

        public bool Enabled
        {
            get => Config.Enabled;
            set => Config.Enabled = value;
        }

        /// <summary>
        /// Choosing something here means wanting to use it, so there's no need to also remember the main switch
        /// </summary>
        private void EnableIf(bool condition)
        {
            if (condition && !Enabled)
            {
                Enabled = true;
                OnPropertyChanged(nameof(Enabled));
            }
        }

        public bool SnapTapHorizontal
        {
            get => Config.SnapTapHorizontal;
            set
            {
                Config.SnapTapHorizontal = value;
                EnableIf(value);
            }
        }

        public bool SnapTapVertical
        {
            get => Config.SnapTapVertical;
            set
            {
                Config.SnapTapVertical = value;
                EnableIf(value);
            }
        }

        public bool BlockWindowsKey
        {
            get => Config.BlockWindowsKey;
            set
            {
                Config.BlockWindowsKey = value;
                EnableIf(value);
            }
        }

        public bool DisableStickyKeysShortcut
        {
            get => App.Settings.Prop.DisableStickyKeysShortcut;
            set => App.Settings.Prop.DisableStickyKeysShortcut = value;
        }

        public Visibility EmptyVisibility => Macros.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public string AddText => _capturingNew ? Strings.Menu_Keyboard_Capture : Strings.Menu_Keyboard_Macros_Add;

        public string PauseKeyName => _capturingPause ? Strings.Menu_Keyboard_Capture : KeyNames.Get(Config.PauseKey);

        public ICommand AddCommand => new RelayCommand(() => Capture(
            capturing => { _capturingNew = capturing; OnPropertyChanged(nameof(AddText)); },
            key =>
            {
                if (!CheckDuplicate(key))
                    return;

                var macro = new KeyMacro { Key = key };
                Config.Macros.Add(macro);
                Macros.Add(new(this, macro));
                NotifyLists();
                EnableIf(true);
            }));

        public ICommand CapturePauseKeyCommand => new RelayCommand(() => Capture(
            capturing => { _capturingPause = capturing; OnPropertyChanged(nameof(PauseKeyName)); },
            key =>
            {
                if (CheckDuplicate(key))
                    Config.PauseKey = key;
            }));

        public ICommand ClearPauseKeyCommand => new RelayCommand(() =>
        {
            Config.PauseKey = 0;
            OnPropertyChanged(nameof(PauseKeyName));
        });

        public void Remove(KeyMacroViewModel item)
        {
            CancelCapture();
            Config.Macros.Remove(item.Macro);
            Macros.Remove(item);
            NotifyLists();
        }

        public void Remove(KeyComboViewModel item)
        {
            CancelCapture();
            Config.Combos.Remove(item.Combo);
            Combos.Remove(item);
            NotifyLists();
        }

        public Visibility CombosEmptyVisibility => Combos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public ICommand AddComboCommand => new RelayCommand(() =>
        {
            CancelCapture();

            var combo = new KeyCombo { Name = String.Format(Strings.Menu_Keyboard_Combos_NewName, Config.Combos.Count + 1) };

            Config.Combos.Insert(0, combo);
            Combos.Insert(0, new(this, combo, true));
            NotifyLists();
            EnableIf(true);
        });

        public string PackButtonText => Config.Combos.Any(x => BloxFruitsPack.CreateCombos().Any(y => y.Name == x.Name)) ? Strings.Menu_Keyboard_Pack_Restore : Strings.Menu_Keyboard_Pack_Add;

        public ICommand AddPackCommand => new RelayCommand(() =>
        {
            CancelCapture();

            var conflicts = BloxFruitsPack.GetConflicts(Config);

            if (conflicts.Count != 0)
            {
                string message = String.Format(Strings.Menu_Keyboard_Pack_Conflict, String.Join(", ", conflicts.Select(KeyNames.Get)));

                if (Frontend.ShowMessageBox(message, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    return;
            }

            BloxFruitsPack.Apply(Config);
            Reload();
            EnableIf(true);
            OnPropertyChanged(nameof(PauseKeyName));
        });

        private KeyDelayViewModel? _selectedDelay;

        public KeyDelayViewModel? SelectedDelay
        {
            get => _selectedDelay;
            set
            {
                _selectedDelay = value;
                OnPropertyChanged(nameof(SelectedDelay));
                OnPropertyChanged(nameof(DelayPanelVisibility));
            }
        }

        public Visibility DelayPanelVisibility => _selectedDelay is null ? Visibility.Collapsed : Visibility.Visible;

        public Visibility DelaysEmptyVisibility => Delays.Count < 2 ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// The keys and combos may have been changed in the other tabs
        /// </summary>
        public void RefreshDelays()
        {
            int selected = _selectedDelay is null ? 0 : Delays.IndexOf(_selectedDelay);

            Delays.Clear();

            foreach (var macro in Config.Macros.Where(x => x.Action is KeyMacroAction.RapidFire or KeyMacroAction.BoostTap))
            {
                string name = KeyNames.Get(macro.Key);
                string description = String.Format(macro.Action == KeyMacroAction.RapidFire ? Strings.Menu_Keyboard_Delays_Key : Strings.Menu_Keyboard_Delays_Boost, name, macro.Count);
                int minimum = macro.Action == KeyMacroAction.RapidFire ? KeyMacro.MinRapidFireInterval : 0;

                Delays.Add(new(name, description, macro.Action == KeyMacroAction.RapidFire ? macro.Key : 0, minimum, KeyMacro.MaxInterval, () => macro.IntervalMs, x => macro.IntervalMs = x, () => macro.Enabled, x => macro.Enabled = x));
            }

            foreach (var combo in Config.Combos)
                Delays.Add(new(combo.Name, Strings.Menu_Keyboard_Delays_Combo, combo.Trigger, 0, KeyCombo.MaxInterval, () => combo.IntervalMs, x => combo.IntervalMs = x, () => combo.Enabled, x => combo.Enabled = x));

            Delays.Add(new(Strings.Menu_Keyboard_Delays_Tap_Title, Strings.Menu_Keyboard_Delays_Tap_Description, 0, 0, KeyboardConfig.MaxTap, () => Config.TapMs, x => Config.TapMs = x));

            SelectedDelay = Delays[Math.Clamp(selected, 0, Delays.Count - 1)];
            OnPropertyChanged(nameof(DelaysEmptyVisibility));
        }

        /// <summary>
        /// Shows what was changed from the delays tab
        /// </summary>
        public void RefreshFromDelays()
        {
            foreach (var macro in Macros)
                macro.Refresh();

            foreach (var combo in Combos)
                combo.Refresh();
        }

        public bool CheckDuplicate(int key)
        {
            if (Config.Macros.All(x => x.Key != key) && Config.Combos.All(x => x.Trigger != key) && Config.PauseKey != key)
                return true;

            Frontend.ShowMessageBox(String.Format(Strings.Menu_Keyboard_Duplicate, KeyNames.Get(key)), MessageBoxImage.Information);
            return false;
        }

        public bool IsCapturing => _onCaptured is not null;

        /// <param name="isAllowed">Everything but the mouse, if there isn't one</param>
        public void Capture(Action<bool> showCapturing, Action<int> onCaptured, Func<int, bool>? isAllowed = null)
        {
            CancelCapture();
            _isAllowed = isAllowed ?? KeyboardConfig.IsAllowedKey;
            _showCapturing = showCapturing;
            _onCaptured = onCaptured;
            showCapturing(true);
        }

        public void CancelCapture() => FinishCapture(0x1B);

        public void FinishCapture(int key)
        {
            var onCaptured = _onCaptured;
            var showCapturing = _showCapturing;

            _onCaptured = null;
            _showCapturing = null;

            // now for any message that may come up, and again at the end for the new key to show up
            showCapturing?.Invoke(false);

            // Esc cancels
            if (key != 0x1B && onCaptured is not null)
            {
                if (_isAllowed(key))
                    onCaptured(key);
                else
                    Frontend.ShowMessageBox(Strings.Menu_Keyboard_NotAllowed, MessageBoxImage.Information);
            }

            showCapturing?.Invoke(false);
        }
    }
}
