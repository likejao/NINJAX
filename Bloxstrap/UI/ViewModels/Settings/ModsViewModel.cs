using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Microsoft.Win32;

using Windows.Win32;
using Windows.Win32.UI.Shell;
using Windows.Win32.Foundation;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Models.SettingTasks;
using Bloxstrap.AppData;
using Bloxstrap.Core;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class ModsViewModel : NotifyPropertyChangedViewModel
    {
        private void OpenModsFolder() => Process.Start("explorer.exe", Paths.Modifications);

        private readonly Dictionary<string, byte[]> FontHeaders = new()
        {
            { "ttf", new byte[4] { 0x00, 0x01, 0x00, 0x00 } },
            { "otf", new byte[4] { 0x4F, 0x54, 0x54, 0x4F } },
            { "ttc", new byte[4] { 0x74, 0x74, 0x63, 0x66 } } 
        };

        private void ManageCustomFont()
        {
            if (!String.IsNullOrEmpty(TextFontTask.NewState))
            {
                TextFontTask.NewState = "";
            }
            else
            {
                var dialog = new OpenFileDialog
                {
                    Filter = $"{Strings.Menu_FontFiles}|*.ttf;*.otf;*.ttc"
                };

                if (dialog.ShowDialog() != true)
                    return;

                string type = dialog.FileName.Substring(dialog.FileName.Length-3, 3).ToLowerInvariant();

                if (!FontHeaders.ContainsKey(type) 
                    || !FontHeaders.Any(x => File.ReadAllBytes(dialog.FileName).Take(4).SequenceEqual(x.Value)))
                {
                    Frontend.ShowMessageBox(Strings.Menu_Mods_Misc_CustomFont_Invalid, MessageBoxImage.Error);
                    return;
                }

                TextFontTask.NewState = dialog.FileName;
            }

            OnPropertyChanged(nameof(ChooseCustomFontVisibility));
            OnPropertyChanged(nameof(DeleteCustomFontVisibility));
        }

        public ICommand OpenModsFolderCommand => new RelayCommand(OpenModsFolder);

        public Visibility ChooseCustomFontVisibility => !String.IsNullOrEmpty(TextFontTask.NewState) ? Visibility.Collapsed : Visibility.Visible;

        public Visibility DeleteCustomFontVisibility => !String.IsNullOrEmpty(TextFontTask.NewState) ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ManageCustomFontCommand => new RelayCommand(ManageCustomFont);

        public ICommand OpenCompatSettingsCommand => new RelayCommand(OpenCompatSettings);

        public ModPresetTask OldAvatarBackgroundTask { get; } = new("OldAvatarBackground", @"ExtraContent\places\Mobile.rbxl", "OldAvatarBackground.rbxl");

        public ModPresetTask OldCharacterSoundsTask { get; } = new("OldCharacterSounds", new()
        {
            { @"content\sounds\action_footsteps_plastic.mp3", "Sounds.OldWalk.mp3"  },
            { @"content\sounds\action_jump.mp3",              "Sounds.OldJump.mp3"  },
            { @"content\sounds\action_get_up.mp3",            "Sounds.OldGetUp.mp3" },
            { @"content\sounds\action_falling.mp3",           "Sounds.Empty.mp3"    },
            { @"content\sounds\action_jump_land.mp3",         "Sounds.Empty.mp3"    },
            { @"content\sounds\action_swim.mp3",              "Sounds.Empty.mp3"    },
            { @"content\sounds\impact_water.mp3",             "Sounds.Empty.mp3"    }
        });

        public EmojiModPresetTask EmojiFontTask { get; } = new();

        public EnumModPresetTask<Enums.CursorType> CursorTypeTask { get; } = new("CursorType", new()
        {
            {
                Enums.CursorType.From2006, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.From2006.ArrowCursor.png"    },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.From2006.ArrowFarCursor.png" }
                }
            },
            {
                Enums.CursorType.From2013, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.From2013.ArrowCursor.png"    },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.From2013.ArrowFarCursor.png" }
                }
            },
            {
                Enums.CursorType.Dot, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.Dot.ArrowCursor.png" },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.Dot.ArrowCursor.png" }
                }
            },
            {
                Enums.CursorType.Cross, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.Cross.ArrowCursor.png" },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.Cross.ArrowCursor.png" }
                }
            },
            {
                Enums.CursorType.Ring, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.Ring.ArrowCursor.png" },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.Ring.ArrowCursor.png" }
                }
            }
        });

        public CustomCursorTask CustomCursorTask { get; }

        public ModsViewModel()
        {
            CustomCursorTask = new(CursorTypeTask);
        }

        // presets and the custom image use the same files, so choosing one of them lets go of the other
        public Enums.CursorType CursorPreset
        {
            get => CursorTypeTask.NewState;
            set
            {
                CursorTypeTask.NewState = value;

                if (value != Enums.CursorType.Default)
                    CustomCursorTask.NewState = "";

                NotifyCursorChanged();
            }
        }

        public ImageSource? CustomCursorPreview
        {
            get
            {
                try
                {
                    return String.IsNullOrEmpty(CustomCursorTask.NewState) ? null : ImageFile.Load(CustomCursorTask.NewState);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException("ModsViewModel::CustomCursorPreview", ex);
                    return null;
                }
            }
        }

        public Visibility RemoveCustomCursorVisibility => String.IsNullOrEmpty(CustomCursorTask.NewState) ? Visibility.Collapsed : Visibility.Visible;

        public ICommand ChooseCustomCursorCommand => new RelayCommand(ChooseCustomCursor);

        public ICommand RemoveCustomCursorCommand => new RelayCommand(() =>
        {
            CustomCursorTask.NewState = "";
            NotifyCursorChanged();
        });

        private void ChooseCustomCursor()
        {
            var dialog = new OpenFileDialog { Filter = "PNG|*.png" };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                ImageFile.Load(dialog.FileName);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("ModsViewModel::ChooseCustomCursor", ex);
                Frontend.ShowMessageBox(Strings.Menu_Mods_CustomCursor_Invalid, MessageBoxImage.Error);
                return;
            }

            CursorTypeTask.NewState = Enums.CursorType.Default;
            CustomCursorTask.NewState = dialog.FileName;
            NotifyCursorChanged();
        }

        private void NotifyCursorChanged()
        {
            OnPropertyChanged(nameof(CursorPreset));
            OnPropertyChanged(nameof(CustomCursorPreview));
            OnPropertyChanged(nameof(RemoveCustomCursorVisibility));
        }

        public FontModPresetTask TextFontTask { get; } = new();

        // same limit that the cursors have
        private const int MaxShiftLockSize = 64;

        public CustomFileTask DeathSoundTask { get; } = new("CustomDeathSound", @"content\sounds\oof.ogg", File.ReadAllBytes);

        public CustomFileTask ShiftLockTask { get; } = new("CustomShiftLock", @"content\textures\MouseLockedCursor.png", path =>
        {
            var image = ImageFile.Load(path);
            bool fits = image.PixelWidth <= MaxShiftLockSize && image.PixelHeight <= MaxShiftLockSize;

            return fits ? File.ReadAllBytes(path) : ImageFile.ToPng(ImageFile.FitInSquare(image, MaxShiftLockSize));
        });

        public CustomFileTask MoonTask { get; } = new("CustomMoon", @"content\sky\moon.jpg", path =>
        {
            var image = ImageFile.Load(path);
            return ImageFile.ToJpegOnBlack(image, MoonImage.GetSize(image.PixelWidth, image.PixelHeight));
        });

        // twice the size that it's shown with, for screens with a bigger scale
        private const int MoonPreviewSize = 112;

        private static readonly Rgb NightSky = new(0x12, 0x18, 0x30);

        public ImageSource? MoonPreview
        {
            get
            {
                if (MoonTask.NewState.Length == 0)
                    return null;

                try
                {
                    byte[] pixels = ImageFile.ToPixels(ImageFile.FitInSquare(ImageFile.Load(MoonTask.NewState), MoonPreviewSize));
                    return BitmapSource.Create(MoonPreviewSize, MoonPreviewSize, 96, 96, PixelFormats.Bgra32, null, MoonImage.AddToSky(pixels, NightSky), MoonPreviewSize * 4);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException("ModsViewModel::MoonPreview", ex);
                    return null;
                }
            }
        }

        public string DeathSoundName => GetName(DeathSoundTask);

        public string ShiftLockName => GetName(ShiftLockTask);

        public Visibility RemoveDeathSoundVisibility => DeathSoundTask.NewState.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public Visibility RemoveShiftLockVisibility => ShiftLockTask.NewState.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public Visibility RemoveMoonVisibility => MoonTask.NewState.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public ICommand ChooseDeathSoundCommand => new RelayCommand(() => Choose(DeathSoundTask, "OGG|*.ogg", Strings.Menu_Mods_DeathSound_Invalid, path =>
        {
            using var stream = File.OpenRead(path);
            var header = new byte[4];

            return stream.Read(header, 0, 4) == 4 && Encoding.ASCII.GetString(header) == "OggS";
        }));

        public ICommand ChooseShiftLockCommand => new RelayCommand(() => Choose(ShiftLockTask, "PNG|*.png", Strings.Menu_Mods_CustomCursor_Invalid, path => ImageFile.Load(path).PixelWidth > 0));

        public ICommand ChooseMoonCommand => new RelayCommand(() => Choose(MoonTask, "PNG, JPG|*.png;*.jpg;*.jpeg", Strings.Menu_Mods_CustomCursor_Invalid, path => ImageFile.Load(path).PixelWidth > 0));

        public ICommand RemoveMoonCommand => new RelayCommand(() => { MoonTask.NewState = ""; NotifyFilesChanged(); });

        public ICommand RemoveDeathSoundCommand => new RelayCommand(() => { DeathSoundTask.NewState = ""; NotifyFilesChanged(); });

        public ICommand RemoveShiftLockCommand => new RelayCommand(() => { ShiftLockTask.NewState = ""; NotifyFilesChanged(); });

        private static string GetName(CustomFileTask task) => task.NewState.Length == 0 || !task.Changed ? "" : Path.GetFileName(task.NewState);

        private void Choose(CustomFileTask task, string filter, string invalidMessage, Func<string, bool> isValid)
        {
            var dialog = new OpenFileDialog { Filter = filter };

            if (dialog.ShowDialog() != true)
                return;

            bool valid = false;

            try
            {
                valid = isValid(dialog.FileName);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("ModsViewModel::Choose", ex);
            }

            if (!valid)
            {
                Frontend.ShowMessageBox(invalidMessage, MessageBoxImage.Error);
                return;
            }

            task.NewState = dialog.FileName;
            NotifyFilesChanged();
        }

        private void NotifyFilesChanged()
        {
            foreach (string property in new[] { nameof(DeathSoundName), nameof(ShiftLockName), nameof(RemoveDeathSoundVisibility), nameof(RemoveShiftLockVisibility), nameof(MoonPreview), nameof(RemoveMoonVisibility) })
                OnPropertyChanged(property);
        }

        private void OpenCompatSettings()
        {
            string path = new RobloxPlayerData().ExecutablePath;

            if (File.Exists(path))
                PInvoke.SHObjectProperties(HWND.Null, SHOP_TYPE.SHOP_FILEPATH, path, "Compatibility");
            else
                Frontend.ShowMessageBox(Strings.Common_RobloxNotInstalled, MessageBoxImage.Error);

        }
    }
}
