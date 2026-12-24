using System.Text.Encodings.Web;
using System.Text.Json.Nodes;

namespace Bloxstrap.Core
{
    /// <summary>
    /// Arquivo do aplicativo do Roblox (appStorage.json), onde ficam as opções de abrir com o Windows e de continuar na bandeja.
    /// </summary>
    public static class RobloxAppStorage
    {
        // o Roblox grava tudo como texto, até o que é ligado ou desligado
        private static readonly string[] BackgroundOptions = { "LaunchAtStartup", "MinimizeToTray" };

        private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <returns>O conteúdo novo, ou null se não há nada para mudar</returns>
        public static string? DisableBackground(string json)
        {
            JsonNode? node;

            try
            {
                node = JsonNode.Parse(json);
            }
            catch (JsonException)
            {
                return null;
            }

            if (node is not JsonObject storage || BackgroundOptions.All(x => storage[x]?.ToString() == "false"))
                return null;

            foreach (string option in BackgroundOptions)
                storage[option] = "false";

            return storage.ToJsonString(Options);
        }
    }
}
