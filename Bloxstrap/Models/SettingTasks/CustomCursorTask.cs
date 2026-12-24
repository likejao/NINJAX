using Bloxstrap.Models.SettingTasks.Base;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Uses any image as the mouse cursor. Shares its files with the cursor presets, so it has to run after them.
    /// </summary>
    public class CustomCursorTask : StringBaseTask
    {
        // same size as the cursors that come with Roblox
        private const int CursorSize = 64;

        private static readonly string[] CursorFiles =
        {
            @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",
            @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png"
        };

        private readonly EnumBaseTask<CursorType> _presetTask;

        public override int Order => 1;

        public CustomCursorTask(EnumBaseTask<CursorType> presetTask) : base("ModPreset", "CustomCursor")
        {
            _presetTask = presetTask;

            string path = GetPath(CursorFiles[0]);

            // a cursor that isn't one of the presets
            if (presetTask.OriginalState == CursorType.Default && File.Exists(path))
                OriginalState = path;
        }

        private static string GetPath(string file) => Path.Combine(Paths.Modifications, file);

        public override void Execute()
        {
            if (!String.IsNullOrEmpty(NewState))
            {
                byte[] data = ImageFile.ToPng(ImageFile.FitInSquare(ImageFile.Load(NewState), CursorSize));

                foreach (string file in CursorFiles)
                {
                    string path = GetPath(file);

                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    Filesystem.AssertReadOnly(path);
                    File.WriteAllBytes(path, data);
                }

                OriginalState = GetPath(CursorFiles[0]);
                return;
            }

            // the preset has already put its own files there
            if (_presetTask.NewState == CursorType.Default)
            {
                foreach (string path in CursorFiles.Select(GetPath).Where(File.Exists))
                {
                    Filesystem.AssertReadOnly(path);
                    File.Delete(path);
                }
            }

            OriginalState = "";
        }
    }
}
