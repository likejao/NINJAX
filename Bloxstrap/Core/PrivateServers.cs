namespace Bloxstrap.Core
{
    public class PrivateServer
    {
        public string Code { get; set; } = "";

        public long PlaceId { get; set; }

        public bool IsShareCode { get; set; }

        /// <summary>O que a pessoa escolheu. null enquanto ela não mudar.</summary>
        public string? Name { get; set; }

        /// <summary>0 até entrar nele pela primeira vez, porque o link novo não diz qual é o jogo</summary>
        public long UniverseId { get; set; }

        public string? GameName { get; set; }

        /// <summary>Lugar em que o link deu da última vez. 0 enquanto não se sabe.</summary>
        public long GamePlaceId { get; set; }

        /// <summary>Muda toda vez que o servidor esvazia, mas serve para notar dois links que levam ao mesmo lugar</summary>
        public string? LastJobId { get; set; }

        public DateTime LastJoinedUtc { get; set; }

        public PrivateServerLink GetLink() => new(PlaceId, Code, IsShareCode);
    }

    /// <summary>
    /// Servidores em que a pessoa entrou por link. Fica só neste computador.
    /// </summary>
    public sealed class PrivateServers
    {
        public const int Maximum = 40;

        private const int MaximumNameLength = 60;

        private readonly string _path;
        private readonly string _backupDirectory;

        public PrivateServers(string path, string backupDirectory)
        {
            _path = path;
            _backupDirectory = backupDirectory;
        }

        /// <returns>Do mais recente para o mais antigo</returns>
        public List<PrivateServer> Load()
        {
            foreach (string path in new[] { _path, SafeFile.GetBackupPath(_path, _backupDirectory) })
            {
                try
                {
                    if (File.Exists(path) && JsonSerializer.Deserialize<List<PrivateServer>>(File.ReadAllText(path)) is List<PrivateServer> servers)
                        return servers.Where(x => x?.Code is { Length: > 0 }).OrderByDescending(x => x.LastJoinedUtc).ToList();
                }
                catch (JsonException)
                {
                    // tenta a cópia de segurança
                }
            }

            return new();
        }

        public void Joined(PrivateServerLink link, DateTime nowUtc)
        {
            var servers = Load();

            if (Find(servers, link.Key) is not PrivateServer server)
            {
                server = new PrivateServer { PlaceId = link.PlaceId, Code = link.Code, IsShareCode = link.IsShareCode };
                servers.Add(server);
            }

            server.LastJoinedUtc = nowUtc;

            // quem ganhou nome é o que a pessoa quer guardar
            while (servers.Count > Maximum)
                servers.Remove(servers.OrderBy(x => x.Name is not null).ThenBy(x => x.LastJoinedUtc).First());

            Save(servers);
        }

        public void SetGame(string key, long placeId, long universeId, string? gameName, string? jobId)
        {
            var servers = Load();

            if (Find(servers, key) is not PrivateServer server)
                return;

            server.GamePlaceId = placeId;
            server.UniverseId = universeId;
            server.GameName = gameName ?? server.GameName;
            server.LastJobId = String.IsNullOrEmpty(jobId) ? null : jobId;

            var same = servers.FindAll(x => x != server && server.LastJobId is not null && x.LastJobId == server.LastJobId);

            foreach (var other in same)
            {
                server.Name ??= other.Name;
                servers.Remove(other);
            }

            Save(servers);
        }

        /// <param name="name">Vazio volta a mostrar o nome do jogo</param>
        public void Rename(string key, string name)
        {
            var servers = Load();

            if (Find(servers, key) is not PrivateServer server)
                return;

            name = name.Trim();
            server.Name = name.Length == 0 ? null : name[..Math.Min(name.Length, MaximumNameLength)];

            Save(servers);
        }

        public void Remove(string key)
        {
            var servers = Load();

            if (servers.RemoveAll(x => x.GetLink().Key == key) != 0)
                Save(servers);
        }

        /// <summary>Desfaz o Remove</summary>
        public void Restore(PrivateServer server)
        {
            var servers = Load();

            if (Find(servers, server.GetLink().Key) is not null)
                return;

            servers.Add(server);
            Save(servers);
        }

        private static PrivateServer? Find(List<PrivateServer> servers, string key) => servers.Find(x => x.GetLink().Key == key);

        private void Save(List<PrivateServer> servers)
            => SafeFile.Write(_path, JsonSerializer.Serialize(servers, new JsonSerializerOptions { WriteIndented = true }), _backupDirectory);
    }
}
