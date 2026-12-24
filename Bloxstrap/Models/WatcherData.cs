namespace Bloxstrap.Models
{
    internal class WatcherData
    {
        public int ProcessId { get; set; }

        public string? LogFile { get; set; }

        public List<int>? AutoclosePids { get; set; }

        /// <summary>
        /// The private server that Roblox was opened to go to
        /// </summary>
        public string? PrivateServer { get; set; }
    }
}
