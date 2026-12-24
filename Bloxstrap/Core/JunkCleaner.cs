namespace Bloxstrap.Core
{
    public readonly record struct CleanupResult(int Files, long Bytes);

    /// <summary>
    /// Apaga arquivos antigos dentro de uma pasta. Não segue atalhos de pasta e pula o que estiver em uso.
    /// </summary>
    public static class JunkCleaner
    {
        private static readonly EnumerationOptions Options = new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        public static CleanupResult Measure(string directory, TimeSpan minimumAge) => Run(directory, minimumAge, false);

        public static CleanupResult Clean(string directory, TimeSpan minimumAge) => Run(directory, minimumAge, true);

        private static CleanupResult Run(string directory, TimeSpan minimumAge, bool delete)
        {
            if (!Directory.Exists(directory) || new DirectoryInfo(directory).Attributes.HasFlag(FileAttributes.ReparsePoint))
                return default;

            DateTime limit = DateTime.UtcNow - minimumAge;
            int files = 0;
            long bytes = 0;

            foreach (string path in Directory.EnumerateFiles(directory, "*", Options))
            {
                try
                {
                    var info = new FileInfo(path);

                    if (info.LastWriteTimeUtc > limit)
                        continue;

                    long size = info.Length;

                    if (delete)
                        info.Delete();

                    files++;
                    bytes += size;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // em uso ou protegido
                }
            }

            return new CleanupResult(files, bytes);
        }
    }
}
