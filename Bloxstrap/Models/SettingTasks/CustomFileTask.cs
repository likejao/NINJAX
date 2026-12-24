using Bloxstrap.Models.SettingTasks.Base;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Replaces one of Roblox's files with another one chosen by the user
    /// </summary>
    public class CustomFileTask : StringBaseTask
    {
        private readonly string _path;
        private readonly Func<string, byte[]> _read;

        /// <param name="file">Where it goes inside of Roblox's folder</param>
        /// <param name="read">Gives what should be written, in case it needs to be converted</param>
        public CustomFileTask(string name, string file, Func<string, byte[]> read) : base("ModPreset", name)
        {
            _path = Path.Combine(Paths.Modifications, file);
            _read = read;

            if (File.Exists(_path))
                OriginalState = _path;
        }

        public override void Execute()
        {
            if (NewState.Length == 0)
            {
                if (File.Exists(_path))
                {
                    Filesystem.AssertReadOnly(_path);
                    File.Delete(_path);
                }

                OriginalState = "";
                return;
            }

            byte[] data = _read(NewState);

            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            Filesystem.AssertReadOnly(_path);
            File.WriteAllBytes(_path, data);

            OriginalState = _path;
        }
    }
}
