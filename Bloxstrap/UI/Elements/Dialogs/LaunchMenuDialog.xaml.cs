using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.ViewModels.Dialogs;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Interaction logic for LaunchMenuDialog.xaml
    /// </summary>
    public partial class LaunchMenuDialog
    {
        // where the blade crosses the top and the bottom of the window. The shapes in the XAML follow these too.
        private const double BladeTop = 246;
        private const double BladeBottom = 202;

        private static readonly TimeSpan BladeTime = TimeSpan.FromMilliseconds(180);
        private static readonly TimeSpan RevealTime = TimeSpan.FromMilliseconds(420);
        private static readonly TimeSpan PageTime = TimeSpan.FromMilliseconds(280);

        private readonly LaunchMenuViewModel _viewModel = new();
        private Grid _page;

        public NextAction CloseAction = NextAction.Terminate;

        // not the option of Windows, since that one gets turned off along with everything else by whoever is after performance
        private static bool CanAnimate => App.Settings.Prop.MenuAnimations;

        public LaunchMenuDialog()
        {
            Application.Current.Resources["MenuSweepTime"] = new Duration(TimeSpan.FromMilliseconds(CanAnimate ? 240 : 0));

            DataContext = _viewModel;
            InitializeComponent();

            _page = MainPage;
            ApplyColors();

            _viewModel.CloseWindowRequest += (_, action) =>
            {
                CloseAction = action;

                // the picture would come out mirrored in languages that go from right to left
                if (action is NextAction.LaunchRoblox or NextAction.LaunchRobloxStudio && CanAnimate && FlowDirection == FlowDirection.LeftToRight)
                    WindowCut.Play(this, Scene, BladeTop, BladeBottom, App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active);

                Close();
            };
        }

        private void ApplyColors()
        {
            bool dark = App.Settings.Prop.Theme.GetFinal() == Theme.Dark;
            var fill = (Color)FindResource("SystemAccentColorSecondary");

            // the headband is black, so it needs some color behind it
            SetBrush("MenuPanelBrush", Mix(fill, dark ? Color.FromRgb(0x12, 0x12, 0x12) : Colors.White, dark ? 0.62 : 0.84));
            SetBrush("MenuRestBrush", dark ? Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x10, 0, 0, 0));
            SetBrush("MenuFillBrush", fill);
            SetBrush("MenuSweepBrush", Mix(fill, dark ? Colors.White : Colors.Black, 0.14));
            SetBrush("MenuOnFillBrush", (Color)FindResource("TextOnAccentFillColorPrimary"));
            SetBrush("MenuLinkBrush", dark ? Color.FromRgb(0x4A, 0xA3, 0xFF) : Color.FromRgb(0x0B, 0x63, 0xCE));
            SetBrush("MenuLinkHoverBrush", dark ? Color.FromRgb(0x8C, 0xC5, 0xFF) : Color.FromRgb(0x08, 0x47, 0x94));

            NameImage.Source = new BitmapImage(new Uri($"pack://application:,,,/Resources/Menu/Name{(dark ? "Dark" : "Light")}.png"));
        }

        private void SetBrush(string name, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Resources[name] = brush;
        }

        /// <param name="amount">0 is only the first one, and 1 is only the second one</param>
        private static Color Mix(Color first, Color second, double amount)
        {
            byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
            return Color.FromRgb(Channel(first.R, second.R), Channel(first.G, second.G), Channel(first.B, second.B));
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // there's no wind while nobody is looking
            Activated += (_, _) => Ninja.SetCanWave(CanAnimate);
            Deactivated += (_, _) => Ninja.SetCanWave(false);
            Ninja.SetCanWave(CanAnimate && IsActive);

            if (!CanAnimate)
                return;

            // the blade comes down, and what's to the right of it shows up from the cut
            var bladeArea = new RectangleGeometry(new Rect(0, 0, Scene.Width, 0));
            Blade.Clip = bladeArea;
            BladeLight.Clip = bladeArea;

            bladeArea.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(new Rect(0, 0, Scene.Width, Scene.Height), BladeTime)
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            });

            BladeLight.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260)) { BeginTime = BladeTime * 0.7 });

            Sweep(MainPage, true, RevealTime, BladeTime, null);
        }

        /// <summary>
        /// Everything to the left of the edge, which is where the blade is when it's at 0
        /// </summary>
        private Rect GetArea(double edge) => new(-Scene.Width, 0, Scene.Width + BladeTop + edge, Scene.Height);

        private RectangleGeometry CreateArea(double edge) => new(GetArea(edge))
        {
            Transform = new SkewTransform(-Math.Atan((BladeTop - BladeBottom) / Scene.Height) * 180 / Math.PI, 0)
        };

        /// <summary>
        /// Shows or hides a page with an edge that goes across it with the same slant as the blade
        /// </summary>
        private void Sweep(Grid page, bool show, TimeSpan time, TimeSpan delay, Action? done)
        {
            if (!CanAnimate)
            {
                page.Clip = null;
                done?.Invoke();
                return;
            }

            double distance = Scene.Width - BladeBottom;
            double start = show ? 0 : distance;

            // changed their mind halfway through
            if (page.Clip is RectangleGeometry current)
                start = current.Rect.Right - BladeTop;

            var area = CreateArea(start);
            page.Clip = area;

            var animation = new RectAnimation(GetArea(show ? distance : 0), time)
            {
                BeginTime = delay,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            animation.Completed += (_, _) =>
            {
                // another one may have started since then
                if (page.Clip != area)
                    return;

                page.Clip = null;
                done?.Invoke();
            };

            area.BeginAnimation(RectangleGeometry.RectProperty, animation);
        }

        private void ShowPage(Grid page)
        {
            if (page == _page)
                return;

            var previous = _page;
            _page = page;

            // the main page is always under the other ones
            if (page == MainPage)
            {
                page.Visibility = Visibility.Visible;
                Sweep(previous, false, PageTime, TimeSpan.Zero, HideOtherPages);
                return;
            }

            if (CanAnimate && page.Visibility != Visibility.Visible)
                page.Clip = CreateArea(0);

            page.Visibility = Visibility.Visible;

            // putting the page together takes a while, and it would skip the beginning if it didn't wait for that
            Dispatcher.BeginInvoke(() =>
            {
                if (_page == page)
                    Sweep(page, true, PageTime, TimeSpan.Zero, HideOtherPages);
            }, DispatcherPriority.Loaded);
        }

        // otherwise the keyboard would still go there
        private void HideOtherPages()
        {
            foreach (var page in new[] { MainPage, ServersPage, AppsPage }.Where(x => x != _page))
                page.Visibility = Visibility.Hidden;
        }

        private void FocusLater(IInputElement element) => Dispatcher.BeginInvoke(() => Keyboard.Focus(element), DispatcherPriority.Input);

        private void ServersLink_Click(object sender, RoutedEventArgs e)
        {
            string? clipboard = null;

            try
            {
                clipboard = Clipboard.GetText();
            }
            catch (COMException ex)
            {
                // some other program is using it
                App.Logger.WriteException("LaunchMenuDialog::ServersLink_Click", ex);
            }

            _viewModel.LoadServers(clipboard);
            ShowPage(ServersPage);

            FocusLater(LinkBox.Text.Length == 0 ? LinkBox : JoinButton);
        }

        private void AppsLink_Click(object sender, RoutedEventArgs e) => ShowPage(AppsPage);

        private void Back_Click(object sender, RoutedEventArgs e) => GoBack();

        private void GoBack()
        {
            FocusLater(_page == ServersPage ? ServersLink : AppsLink);
            ShowPage(MainPage);
        }

        // the link that was just clicked goes away
        private void Undo_Click(object sender, RoutedEventArgs e) => FocusLater(LinkBox);

        private void LinkBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.SourceDataObject.GetData(DataFormats.UnicodeText, true) is not string text)
                return;

            // pasting is all it takes. If it's not a link then it still goes to the box, for them to see what it was.
            if (Core.PrivateServerLink.Parse(text) is Core.PrivateServerLink link)
            {
                e.CancelCommand();
                LinkBox.Text = LaunchMenuViewModel.GetLinkText(text);
                Dispatcher.BeginInvoke(() => _viewModel.Join(link), DispatcherPriority.Background);
            }
            else
            {
                Dispatcher.BeginInvoke(() => _viewModel.TryJoin(LinkBox.Text), DispatcherPriority.Background);
            }
        }

        private void LinkBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;

            e.Handled = true;
            _viewModel.TryJoin(LinkBox.Text);
        }

        private void NameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is not true)
                return;

            var box = (TextBox)sender;

            Dispatcher.BeginInvoke(() =>
            {
                box.Focus();
                box.SelectAll();
            }, DispatcherPriority.Input);
        }

        private void NameBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Enter or Key.Escape))
                return;

            // it would also go back to the main page
            e.Handled = true;
            FinishRenaming(sender, e.Key == Key.Enter);
        }

        private void NameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => FinishRenaming(sender, true);

        private static void FinishRenaming(object box, bool save) => (((TextBox)box).DataContext as PrivateServerViewModel)?.FinishRenaming(save);

        private void LaunchButton_MouseEnter(object sender, MouseEventArgs e) => ChangeWind(2.2);

        private void LaunchButton_MouseLeave(object sender, MouseEventArgs e) => ChangeWind(1);

        private void ChangeWind(double strength) => Ninja.BeginAnimation(WavingNinja.WindProperty, new DoubleAnimation(strength, TimeSpan.FromMilliseconds(500)));

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            if (_page == MainPage)
                Close();
            else
                GoBack();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files)
                return;

            _viewModel.Apps.Add(files);
            ShowPage(AppsPage);
            Activate();
        }
    }
}
