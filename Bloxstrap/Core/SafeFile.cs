namespace Bloxstrap.Core
{
    /// <summary>
    /// Escrita que não deixa arquivo pela metade: grava em um temporário e troca de uma vez,
    /// e mantém uma segunda cópia para o caso de o arquivo principal estragar depois.
    /// </summary>
    public static class SafeFile
    {
        public static void Write(string path, string contents, string backupDirectory)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Directory.CreateDirectory(backupDirectory);

            string tempPath = Path.Combine(backupDirectory, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

            try
            {
                using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(contents);
                    writer.Flush();
                    stream.Flush(true);
                }

                File.Move(tempPath, path, true);

                // the backup is a second copy of what was just saved, so that restoring it doesn't lose the last change
                File.Copy(path, GetBackupPath(path, backupDirectory), true);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        public static string GetBackupPath(string path, string backupDirectory)
            => Path.Combine(backupDirectory, Path.GetFileName(path) + ".bak");
    }
}
