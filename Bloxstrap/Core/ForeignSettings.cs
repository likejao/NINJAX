using System.Text.Encodings.Web;
using System.Text.Json.Nodes;

namespace Bloxstrap.Core
{
    /// <summary>
    /// Configurações de outros derivados do Bloxstrap. Os nomes são parecidos, mas os números das listas mudam de um para o outro,
    /// então só vem o que com certeza quer dizer a mesma coisa.
    /// </summary>
    public static class ForeignSettings
    {
        private const int MaximumDownloads = 8;

        private const string Programs = "CustomIntegrations";

        /// <summary>Nome lá e nome aqui</summary>
        private static readonly (string Theirs, string Ours)[] Switches =
        {
            ("EnableActivityTracking", "EnableActivityTracking"),
            ("UseDiscordRichPresence", "UseDiscordRichPresence"),
            ("HideRPCButtons", "HideRPCButtons"),
            ("ShowAccountOnRichPresence", "ShowAccountOnRichPresence"),
            ("ShowServerDetails", "ShowServerDetails"),
            ("UseDisableAppPatch", "UseDisableAppPatch"),
            ("ConfirmLaunches", "ConfirmLaunches"),
            ("UseFastFlagManager", "UseFastFlagManager"),
            ("AutoRejoin", "AutoRejoin"),
            ("AutoCloseCrashHandler", "CloseCrashHandler"),
            ("DisableCrash", "CloseCrashHandler")
        };

        private static readonly string[] DownloadLimits = { "MaxThreadDownload", "MaxConcurrentDownloads" };

        public static JsonObject Convert(string json)
        {
            var result = new JsonObject();

            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var settings = document.RootElement;

            if (settings.ValueKind != JsonValueKind.Object)
                return result;

            foreach (var (theirs, ours) in Switches)
            {
                if (settings.TryGetProperty(theirs, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    result[ours] = value.GetBoolean();
            }

            if (settings.TryGetProperty("UpdateRoblox", out var update) && update.ValueKind == JsonValueKind.False)
                result["UpdateMode"] = (int)UpdateMode.Never;

            foreach (string name in DownloadLimits)
            {
                if (settings.TryGetProperty(name, out var limit) && limit.ValueKind == JsonValueKind.Number && limit.TryGetInt32(out int downloads))
                    result["DownloadThreads"] = Math.Clamp(downloads, 1, MaximumDownloads);
            }

            if (settings.TryGetProperty(Programs, out var integrations) && integrations.ValueKind == JsonValueKind.Array)
            {
                var list = new JsonArray();

                foreach (var integration in integrations.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
                {
                    string location = GetText(integration, "Location");

                    if (location.Length == 0)
                        continue;

                    list.Add(new JsonObject
                    {
                        ["Name"] = GetText(integration, "Name"),
                        ["Location"] = location,
                        ["LaunchArgs"] = GetText(integration, "LaunchArgs"),
                        ["AutoClose"] = integration.TryGetProperty("AutoClose", out var close) && close.ValueKind == JsonValueKind.True
                    });
                }

                result[Programs] = list;
            }

            return result;
        }

        /// <summary>
        /// Põe o que veio de fora por cima do que já existe. Os programas se somam, porque apagar os que o usuário tem aqui seria uma surpresa.
        /// </summary>
        public static void Merge(JsonObject settings, JsonObject changes)
        {
            foreach (var change in changes)
            {
                if (change.Key == Programs && change.Value is JsonArray theirs && settings[Programs] is JsonArray ours)
                {
                    foreach (var program in theirs.Where(x => !ours.Any(y => IsSameProgram(x, y))).ToList())
                        ours.Add(program?.DeepClone());
                }
                else
                {
                    settings[change.Key] = change.Value?.DeepClone();
                }
            }
        }

        private static bool IsSameProgram(JsonNode? a, JsonNode? b)
            => String.Equals(a?["Location"]?.ToString(), b?["Location"]?.ToString(), StringComparison.OrdinalIgnoreCase);

        private static string GetText(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    }

    /// <summary>
    /// O Froststrap guarda cada mod numa pasta própria e junta tudo na hora de abrir o jogo.
    /// </summary>
    public static class ForeignMods
    {
        // o que existe na pasta do próprio Roblox, e por isso não é o nome de um mod
        private static readonly string[] RobloxFolders = { "content", "PlatformContent", "ExtraContent", "ClientSettings", "shaders", "ssl" };

        public static IReadOnlyList<string> GetSharedFolders(string directory)
            => RobloxFolders.Select(x => Path.Combine(directory, x)).Where(Directory.Exists).ToList();

        /// <returns>As pastas dos mods ligados, da menos para a mais importante</returns>
        public static IReadOnlyList<string> GetModFolders(string directory, string stateJson)
        {
            try
            {
                using var document = JsonDocument.Parse(stateJson);

                if (!document.RootElement.TryGetProperty("Mods", out var mods) || mods.ValueKind != JsonValueKind.Array)
                    return Array.Empty<string>();

                return mods.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.Object && IsEnabledForPlayer(x))
                    .Select(x => (Name: GetName(x), Priority: x.TryGetProperty("Priority", out var p) && p.TryGetInt32(out int priority) ? priority : 0))
                    .Where(x => IsPlainName(x.Name) && Directory.Exists(Path.Combine(directory, x.Name)))
                    .OrderBy(x => x.Priority)
                    .Select(x => Path.Combine(directory, x.Name))
                    .ToList();
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                return Array.Empty<string>();
            }
        }

        private static string GetName(JsonElement mod) => mod.TryGetProperty("FolderName", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString()! : "";

        private static bool IsPlainName(string name) => name.Length != 0 && name.Trim('.').Length != 0 && name.IndexOfAny(new[] { '/', '\\', ':' }) == -1;

        // Both é 0 e Studio é 2 quando gravado como número
        private static bool IsEnabledForPlayer(JsonElement mod)
            => mod.TryGetProperty("Enabled", out var enabled) && enabled.ValueKind == JsonValueKind.True
                && !(mod.TryGetProperty("Target", out var target) && target.ToString() is "Studio" or "2");
    }
}
