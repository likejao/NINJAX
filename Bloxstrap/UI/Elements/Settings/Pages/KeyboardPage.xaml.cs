using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

using Bloxstrap.Core;
using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for KeyboardPage.xaml
    /// </summary>
    public partial class KeyboardPage
    {
        private readonly KeyboardViewModel _viewModel = new();
        private readonly HashSet<Key> _held = new();
        private readonly Stopwatch _lastTap = Stopwatch.StartNew();

        // a click in the middle of a test could land on anything, so the tests get this key instead, which no keyboard has
        private const int ClickStandIn = 0x87; // F24

        private KeyboardEngine? _testEngine;
        private volatile bool _testing;
        private int _taps = 0;

        // changing something while measuring starts it over, but not for every single step of the slider
        // the usual priority comes after the keyboard, and a key being repeated would never leave any time for it
        private readonly DispatcherTimer _measureTimer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(120) };
        private readonly HashSet<int> _measuredKeys = new();
        private KeyboardEngine? _measureEngine;
        private DateTime _measureChangedAt;
        private volatile bool _measuring;
        private volatile int _measuredKey;
        private double _measured;

        public KeyboardPage()
        {
            DataContext = _viewModel;
            InitializeComponent();
            ShowResult();

            _viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(_viewModel.SelectedDelay))
                    ShowDelay();
            };

            _measureTimer.Tick += (_, _) => UpdateMeasure();
        }

        private static KeyboardConfig CreateTestConfig()
        {
            var config = App.Settings.Prop.Keyboard.Sanitize();

            foreach (var step in config.Combos.SelectMany(x => x.Steps).Where(x => x.Key is 1 or 2 or 4 or 5 or 6))
                step.Key = ClickStandIn;

            return config;
        }

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            // comes once while the page is still being put together
            if (TestPanel is null)
                return;

            _viewModel.CancelCapture();
            TestPanel.Visibility = sender == KeysTab || sender == CombosTab ? Visibility.Visible : Visibility.Collapsed;

            if (sender == DelaysTab)
            {
                _viewModel.RefreshDelays();
                _measureTimer.Start();
            }
            else
            {
                StopMeasuring();
                _viewModel.RefreshFromDelays();
            }
        }

        // some keys arrive as part of a system shortcut or of a composed character
        private static Key GetKey(KeyEventArgs e) => e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };

        private void Page_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_viewModel.IsCapturing)
            {
                e.Handled = true;
                _viewModel.FinishCapture(KeyInterop.VirtualKeyFromKey(GetKey(e)));
            }
            // these are here to be measured, not to use the page with
            else if (_measuring && _measuredKeys.Contains(KeyInterop.VirtualKeyFromKey(GetKey(e))))
            {
                e.Handled = true;
            }
        }

        private void Page_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_viewModel.IsCapturing)
                return;

            int button = e.ChangedButton switch
            {
                MouseButton.Right => 2,
                MouseButton.Middle => 4,
                MouseButton.XButton1 => 5,
                MouseButton.XButton2 => 6,
                _ => 0
            };

            // the left one still has to work on the page, so using it is a way of giving up
            if (button == 0)
            {
                _viewModel.CancelCapture();
                return;
            }

            e.Handled = true;
            _viewModel.FinishCapture(button);
        }

        private void Delay_Loaded(object sender, RoutedEventArgs e)
        {
            var tile = (RadioButton)sender;
            tile.IsChecked = tile.DataContext == _viewModel.SelectedDelay;
        }

        private void Delay_Checked(object sender, RoutedEventArgs e)
        {
            if (((RadioButton)sender).DataContext is KeyDelayViewModel delay && delay != _viewModel.SelectedDelay)
                _viewModel.SelectedDelay = delay;
        }

        private void DelayPreset_Click(object sender, RoutedEventArgs e) => SetDelay(int.Parse((string)((Button)sender).Content));

        private void DelaySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // it also moves by itself when another one is chosen, or when the number doesn't fit in it
            if (DelaySlider.IsMouseCaptureWithin || DelaySlider.IsKeyboardFocusWithin)
                SetDelay((int)DelaySlider.Value);
        }

        private void SetDelay(int value)
        {
            if (_viewModel.SelectedDelay is not KeyDelayViewModel delay || delay.Value == value)
                return;

            delay.Value = value;
            ShowDelay();
        }

        private void ShowDelay()
        {
            if (_viewModel.SelectedDelay is not KeyDelayViewModel delay || DelaySlider is null)
                return;

            DelaySlider.Minimum = delay.Minimum;
            DelaySlider.Maximum = delay.SliderMaximum;
            DelaySlider.Value = delay.Value;
            RestartMeasuring();
        }

        private void RestartMeasuring()
        {
            StopMeasureEngine();
            _measureChangedAt = DateTime.Now;
            _measured = 0;
        }

        /// <summary>
        /// Keys only turn into macros here while nothing is being written, or the number box couldn't be used
        /// </summary>
        private void UpdateMeasure()
        {
            if (_viewModel.SelectedDelay is not KeyDelayViewModel delay)
                return;

            _measuring = Window.GetWindow(this)?.IsActive == true && Keyboard.FocusedElement is not TextBox;

            string settings = JsonSerializer.Serialize(App.Settings.Prop.Keyboard);

            if (settings != _measureSettings)
            {
                _measureSettings = settings;
                RestartMeasuring();
            }

            if (_measureEngine is null && (DateTime.Now - _measureChangedAt).TotalMilliseconds > 300)
            {
                var config = CreateTestConfig();

                _measuredKeys.Clear();
                _measuredKeys.UnionWith(config.Macros.Where(x => x.Enabled).Select(x => x.Action == KeyMacroAction.Remap ? x.TargetKey : x.Key));
                _measuredKeys.UnionWith(config.Combos.Where(x => x.Enabled).SelectMany(x => x.Steps).Select(x => x.Key));

                _measureEngine = new(config, () => _measuring && KeyboardEngine.IsProcessFocused(Environment.ProcessId));
                _measureEngine.Measured += (key, interval) =>
                {
                    _measuredKey = key;
                    Volatile.Write(ref _measured, interval);
                };
            }

            double measured = Volatile.Read(ref _measured);

            MeasureText.Text = measured > 0 && _measuredKey == delay.Trigger
                ? String.Format(Strings.Menu_Keyboard_Delays_Measured, measured.ToString("0.0", Locale.CurrentCulture), Math.Round(1000 / measured))
                : String.Format(Strings.Menu_Keyboard_Delays_Measure, KeyNames.Get(delay.Trigger));
        }

        private string _measureSettings = "";

        private void StopMeasureEngine()
        {
            _measureEngine?.Dispose();
            _measureEngine = null;
        }

        private void StopMeasuring()
        {
            _measureTimer.Stop();
            _measuring = false;
            StopMeasureEngine();
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _viewModel.CancelCapture();
            StopTest();
            StopMeasuring();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            // the page is kept when another one is opened
            if (DelaysTab.IsChecked == true)
                _measureTimer.Start();
        }

        private void TestBox_GotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            StopTest();

            _testing = true;
            _testEngine = new(CreateTestConfig(), () => _testing && KeyboardEngine.IsProcessFocused(Environment.ProcessId));
        }

        private void TestBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => StopTest();

        private void StopTest()
        {
            _testing = false;
            _testEngine?.Dispose();
            _testEngine = null;

            _held.Clear();
            ShowResult();
        }

        private void TestBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Windows repeating a held key isn't a tap
            if (!e.IsRepeat)
            {
                if (_lastTap.ElapsedMilliseconds > 700)
                    _taps = 0;

                _taps++;
                _lastTap.Restart();
            }

            _held.Add(GetKey(e));
            ShowResult();
        }

        private void TestBox_PreviewKeyUp(object sender, KeyEventArgs e)
        {
            _held.Remove(GetKey(e));
            ShowResult();
        }

        private void ShowResult()
        {
            string held = _held.Count == 0 ? "-" : String.Join(" + ", _held.Select(x => KeyNames.Get(x == Key.F24 ? 1 : KeyInterop.VirtualKeyFromKey(x))));
            TestResult.Text = String.Format(Strings.Menu_Keyboard_Test_Result, _taps, held);
        }
    }
}
