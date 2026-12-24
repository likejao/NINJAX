namespace Bloxstrap.Core
{
    public class GameRecord
    {
        public long UniverseId { get; set; }

        public long PlaceId { get; set; }

        /// <summary>Preenchido depois, quando a página de histórico consulta o Roblox.</summary>
        public string? Name { get; set; }

        public double TotalSeconds { get; set; }

        public int Sessions { get; set; }

        public DateTime LastPlayedUtc { get; set; }
    }

    /// <summary>
    /// Tempo jogado por jogo. Fica só neste computador.
    /// </summary>
    public sealed class PlayHistory
    {
        private readonly string _path;
        private readonly string _backupDirectory;

        public PlayHistory(string path, string backupDirectory)
        {
            _path = path;
            _backupDirectory = backupDirectory;
        }

        public List<GameRecord> Load()
        {
            foreach (string path in new[] { _path, SafeFile.GetBackupPath(_path, _backupDirectory) })
            {
                try
                {
                    if (File.Exists(path) && JsonSerializer.Deserialize<List<GameRecord>>(File.ReadAllText(path)) is List<GameRecord> records)
                        return records;
                }
                catch (JsonException)
                {
                    // tenta a cópia de segurança
                }
            }

            return new();
        }

        /// <param name="continuesSession">Teleporte dentro do mesmo jogo: soma o tempo sem contar outra partida.</param>
        public void Add(long universeId, long placeId, DateTime startUtc, DateTime endUtc, bool continuesSession)
        {
            if (universeId <= 0 || endUtc <= startUtc)
                return;

            var records = Load();
            var record = records.Find(x => x.UniverseId == universeId);

            if (record is null)
            {
                record = new GameRecord { UniverseId = universeId, PlaceId = placeId };
                records.Add(record);
            }

            record.TotalSeconds += (endUtc - startUtc).TotalSeconds;
            record.LastPlayedUtc = endUtc;

            if (!continuesSession || record.Sessions == 0)
                record.Sessions++;

            Save(records);
        }

        /// <summary>Guarda nome e lugar inicial sem perder partidas gravadas nesse meio-tempo.</summary>
        public void SetDetails(long universeId, string name, long rootPlaceId)
        {
            var records = Load();

            if (records.Find(x => x.UniverseId == universeId) is not GameRecord record || (record.Name == name && record.PlaceId == rootPlaceId))
                return;

            record.Name = name;
            record.PlaceId = rootPlaceId;
            Save(records);
        }

        public void Clear()
        {
            File.Delete(_path);
            File.Delete(SafeFile.GetBackupPath(_path, _backupDirectory));
        }

        private void Save(List<GameRecord> records)
            => SafeFile.Write(_path, JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }), _backupDirectory);
    }
}
