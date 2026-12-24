namespace Bloxstrap.Models
{
    internal class WatcherData
    {
        public int ProcessId { get; set; }

        public string? LogFile { get; set; }

        public List<int>? AutoclosePids { get; set; }

        /// <summary>
        /// When the first of them was opened, which may be well before Roblox was
        /// </summary>
        public DateTime? AutocloseSince { get; set; }

        /// <summary>
        /// What was still left to open when Roblox was reopened by something else
        /// </summary>
        public List<Core.CompanionAppMoment>? PendingApps { get; set; }

        /// <summary>
        /// The private server that Roblox was opened to go to
        /// </summary>
        public string? PrivateServer { get; set; }
    }
}
